using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Search;
using Supermarket.Domain.Entities;

namespace Supermarket.Infrastructure.Persistence;

/// <summary>
/// A week of trading for a development database: goods arrive from a supplier, stock moves, and about ninety invoices
/// are rung across the week in cash, card and credit, with a few customers buying on account.
///
/// It exists so the screenshots and anyone opening the app see a shop that looks lived in rather than an empty one.
/// It is called only from the Development branch of startup, never in production, and it does nothing at all to a
/// database that has already sold something.
/// </summary>
public static class DemoSales
{
    public sealed record Result(int Invoices, int Lines, decimal Revenue, int CreditInvoices);

    private const string SupplierName = "شركة النيل للتوريدات الغذائية";
    private static readonly string[] CreditCustomers =
    [
        "بقالة الحاج سيد", "مطعم الشرق", "مخبز التوفيق", "كافيتيريا النادي"
    ];

    public static async Task<Result> EnsureAsync(SupermarketDb db, int days = 7, int invoices = 90, CancellationToken ct = default)
    {
        // A shop that has already sold something keeps its own history.
        if (await db.Sales.AnyAsync(ct)) return new Result(0, 0, 0m, 0);

        var warehouseId = await db.DefaultWarehouseIdAsync(ct);

        // A fresh development database has no products until someone loads the platform catalogue, which normally
        // happens during first-run setup. Trading needs something to sell, so load it here when it is missing.
        if (!await db.Products.AnyAsync(ct)) await DefaultCatalogLoader.LoadAsync(db, "demo-seed", ct);

        var products = await db.Products.Where(p => p.IsActive && p.BasePrice > 0)
            .OrderBy(p => p.Id).Take(60).ToListAsync(ct);
        if (products.Count == 0) return new Result(0, 0, 0m, 0);

        var random = new Random(20261213);
        var now = DateTimeOffset.UtcNow;
        var openedAt = now.AddDays(-days);

        // ---------- the goods arrive ----------
        var supplier = await db.Suppliers.FirstOrDefaultAsync(s => s.Name == SupplierName, ct);
        if (supplier is null)
        {
            supplier = new Supplier
            {
                Name = SupplierName,
                SearchNameNormalized = ArabicText.Normalize(SupplierName),
                Phone = "01001234567",
                OverReceiptTolerancePercent = 2m
            };
            db.Suppliers.Add(supplier);
            await db.SaveChangesAsync(ct);
        }

        var order = new PurchaseOrder
        {
            Number = $"PO-{openedAt:yyyyMMdd}-0001",
            SupplierId = supplier.Id,
            Status = PurchaseOrderStatus.Received,
            OrderedAt = openedAt.AddDays(-1),
            Notes = "توريد بداية الأسبوع",
            CreatedBy = "demo-seed"
        };
        db.PurchaseOrders.Add(order);
        await db.SaveChangesAsync(ct);

        var receipt = new GoodsReceipt
        {
            Number = $"GR-{openedAt:yyyyMMdd}-0001",
            PurchaseOrderId = order.Id,
            SupplierId = supplier.Id,
            ReceivedAt = openedAt,
            ReceivedBy = "owner",
            Notes = "استلام مطابق لأمر الشراء",
            Lines = new List<GoodsReceiptLine>()
        };
        db.GoodsReceipts.Add(receipt);
        await db.SaveChangesAsync(ct);

        foreach (var product in products)
        {
            var quantity = random.Next(90, 160);
            var unitCost = product.Cost > 0 ? product.Cost : Math.Round(product.BasePrice * 0.78m, 2);

            order.Lines.Add(new PurchaseOrderLine { PurchaseOrderId = order.Id, ProductId = product.Id, Quantity = quantity, UnitCost = unitCost, ReceivedQuantity = quantity });
            receipt.Lines.Add(new GoodsReceiptLine { GoodsReceiptId = receipt.Id, ProductId = product.Id, Quantity = quantity, UnitCost = unitCost });

            db.StockOnHands.Add(new StockOnHand
            {
                ProductId = product.Id, WarehouseId = warehouseId, Quantity = quantity, LastCost = unitCost, UpdatedAt = openedAt
            });
            db.StockMovements.Add(new StockMovement
            {
                ProductId = product.Id, WarehouseId = warehouseId, Kind = StockMovementKinds.Receipt,
                QuantityDelta = quantity, QuantityAfter = quantity, Reference = receipt.Number,
                Note = SupplierName, CreatedBy = "owner", CreatedAt = openedAt
            });
        }
        await db.SaveChangesAsync(ct);

        // ---------- the customers who buy on account ----------
        var credit = new List<Customer>();
        foreach (var name in CreditCustomers)
        {
            var customer = await db.Customers.FirstOrDefaultAsync(c => c.Name == name, ct);
            if (customer is null)
            {
                customer = new Customer
                {
                    Name = name,
                    SearchNameNormalized = ArabicText.Normalize(name),
                    Phone = $"010{random.Next(10000000, 99999999)}",
                    CreditLimit = random.Next(2, 6) * 500m
                };
                db.Customers.Add(customer);
                await db.SaveChangesAsync(ct);
            }
            credit.Add(customer);
        }

        // ---------- the week's trading ----------
        var sold = 0;
        var lines = 0;
        var revenue = 0m;
        var creditInvoices = 0;
        var sequence = 0;
        var stock = await db.StockOnHands.Where(s => s.WarehouseId == warehouseId)
            .ToDictionaryAsync(s => s.ProductId, ct);

        for (var day = 0; day < days; day++)
        {
            // Trading starts at eight in the morning and runs to ten at night; the busiest hour is the evening.
            var perDay = invoices / days + (day < invoices % days ? 1 : 0);
            for (var i = 0; i < perDay; i++)
            {
                var hour = random.NextDouble() < 0.45 ? random.Next(17, 22) : random.Next(8, 17);
                var at = new DateTimeOffset(openedAt.AddDays(day).Date.AddHours(hour).AddMinutes(random.Next(0, 60)), TimeSpan.Zero);
                if (at > now) at = now.AddMinutes(-random.Next(5, 240));

                var lineCount = random.Next(1, 6);
                var saleLines = new List<SaleLine>();
                var subtotal = 0m;
                var used = new HashSet<int>();

                for (var l = 0; l < lineCount; l++)
                {
                    var product = products[random.Next(products.Count)];
                    if (!used.Add(product.Id)) continue;
                    var available = stock.TryGetValue(product.Id, out var row) ? row.Quantity : 0m;
                    var quantity = product.IsWeighed ? Math.Round((decimal)random.NextDouble() * 2.5m + 0.25m, 3) : random.Next(1, 4);
                    if (quantity > available) continue;

                    var lineTotal = Math.Round(product.BasePrice * quantity, 2);
                    saleLines.Add(new SaleLine
                    {
                        ProductId = product.Id,
                        Quantity = quantity,
                        UnitPrice = product.BasePrice,
                        UnitCost = product.Cost > 0 ? product.Cost : null,
                        Discount = 0m,
                        LineTotal = lineTotal
                    });
                    subtotal += lineTotal;
                    row!.Quantity -= quantity;
                }

                if (saleLines.Count == 0) continue;

                var isCredit = random.NextDouble() < 0.12;
                var method = isCredit ? PaymentMethods.Credit
                    : random.NextDouble() < 0.7 ? PaymentMethods.Cash : PaymentMethods.Card;
                var total = Math.Round(subtotal, 2);
                var paid = method == PaymentMethods.Credit ? 0m : Math.Ceiling(total / 5m) * 5m;

                sequence++;
                var number = $"S-{at:yyyyMMdd}-{sequence:D4}";
                var sale = new Sale
                {
                    Number = number,
                    SoldAt = at,
                    SoldAtUnix = at.ToUnixTimeSeconds(),
                    WarehouseId = warehouseId,
                    CustomerId = isCredit ? credit[random.Next(credit.Count)].Id : null,
                    CashierName = random.NextDouble() < 0.5 ? "cashier" : "owner",
                    Subtotal = total,
                    Discount = 0m,
                    Total = total,
                    Paid = paid,
                    Change = Math.Round(paid - total, 2),
                    PaymentMethod = method,
                    Status = "Completed",
                    Lines = saleLines
                };
                db.Sales.Add(sale);
                if (isCredit) creditInvoices++;

                foreach (var line in saleLines)
                {
                    db.StockMovements.Add(new StockMovement
                    {
                        ProductId = line.ProductId,
                        WarehouseId = warehouseId,
                        Kind = StockMovementKinds.Sale,
                        QuantityDelta = -line.Quantity,
                        QuantityAfter = stock[line.ProductId].Quantity,
                        Reference = number,
                        CreatedBy = sale.CashierName,
                        CreatedAt = at
                    });
                }

                sold++;
                lines += saleLines.Count;
                revenue += total;
            }
        }

        await db.SaveChangesAsync(ct);
        return new Result(sold, lines, Math.Round(revenue, 2), creditInvoices);
    }
}
