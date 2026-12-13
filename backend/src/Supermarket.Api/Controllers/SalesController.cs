using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Abstractions;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;

namespace Supermarket.Api.Controllers;

/// <summary>POS: scan or pick, pay, and the stock and receipt come out of the same transaction.</summary>
[ApiController]
[Route("api/v1")]
[Authorize(Policy = "Staff")]
public class SalesController(SupermarketDb db, ICurrentUser me) : ControllerBase
{
    public record SaleLineRequest(string? Barcode, int? ProductId, decimal Quantity, decimal? UnitPrice, decimal Discount, bool? FreeLine = null);
    public record SaleRequest(int? CustomerId, string PaymentMethod, decimal Paid, decimal Discount, List<SaleLineRequest> Lines, int? WarehouseId = null, int? TillId = null);

    /// <summary>Owner and Super Admin hold every permission by role; everyone else needs the key on their token.</summary>
    private bool Can(string permission) => me.IsSuperAdmin || me.IsOwner || me.Permissions.Contains(permission);

    /// <summary>BR-T-3: a discount above this share of the line, or of the invoice, needs the approval permission.</summary>
    private const decimal DiscountApprovalThresholdPercent = 5m;

    [HttpGet("sales")]
    public async Task<IActionResult> Sales([FromQuery] int take = 50)
    {
        if (!Can("sales.view")) return Problem(statusCode: 403, title: "لا تملك صلاحية عرض الفواتير");
        var rows = await db.Sales.AsNoTracking().OrderByDescending(s => s.Id).Take(Math.Clamp(take, 1, 200))
            .Select(s => new { s.Id, s.Number, s.SoldAt, s.Total, s.Paid, s.Change, s.PaymentMethod, s.Status, lineCount = s.Lines.Count })
            .ToListAsync();
        return Ok(rows);
    }

    [HttpGet("sales/{id:int}")]
    public async Task<IActionResult> Sale(int id)
    {
        if (!Can("sales.view")) return Problem(statusCode: 403, title: "لا تملك صلاحية عرض الفواتير");
        var sale = await db.Sales.AsNoTracking().Include(s => s.Lines).FirstOrDefaultAsync(s => s.Id == id);
        if (sale is null) return NotFound();
        return Ok(new
        {
            sale.Id, sale.Number, sale.SoldAt, sale.Subtotal, sale.Discount, sale.Total, sale.Paid, sale.Change,
            sale.PaymentMethod, sale.Status, sale.CashierName, sale.WarehouseId,
            lines = sale.Lines.Select(l => new { l.Id, l.ProductId, l.Barcode, l.Quantity, l.UnitPrice, l.UnitCost, l.Discount, l.LineTotal,
                lineCost = l.UnitCost is null ? (decimal?)null : Math.Round(l.UnitCost.Value * l.Quantity, 2) })
        });
    }

    [HttpPost("sales")]
    public async Task<IActionResult> Create(SaleRequest req)
    {
        if (!Can("pos.sell")) return Problem(statusCode: 403, title: "لا تملك صلاحية البيع على نقطة البيع");
        if (req.Lines is null || req.Lines.Count == 0)
            return Problem(statusCode: 400, title: "السلة فارغة", detail: "لا يمكن إتمام بيع بلا بنود.");
        var method = string.IsNullOrWhiteSpace(req.PaymentMethod) ? PaymentMethods.Cash : req.PaymentMethod;
        if (method is not (PaymentMethods.Cash or PaymentMethods.Card or PaymentMethods.Credit))
            return Problem(statusCode: 400, title: "طريقة دفع غير معروفة", detail: method);

        var lines = new List<SaleLine>();
        decimal subtotal = 0;
        // The till can ring a sale against any warehouse; when it does not say, the default one is used.
        var saleWarehouseId = await db.DefaultWarehouseIdAsync();
        if (req.WarehouseId is int chosen)
        {
            var warehouse = await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == chosen);
            if (warehouse is null) return Problem(statusCode: 404, title: "مستودع غير موجود", detail: $"المستودع {chosen} غير موجود.");
            if (!warehouse.IsActive) return Problem(statusCode: 409, title: "مستودع موقوف", detail: warehouse.Name);
            saleWarehouseId = warehouse.Id;
        }

        // A till may say which drawer it is. When it does, the sale is stamped with the till and with the shift that is
        // open on it, so the drawer's count can be checked against the cash that actually came in. No open shift is not
        // a reason to refuse a sale: the sale still happens, it is simply not counted in any drawer.
        int? saleTillId = null, saleShiftId = null;
        if (req.TillId is int tillId)
        {
            var till = await db.Tills.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tillId);
            if (till is null) return Problem(statusCode: 404, title: "خزنة غير موجودة", detail: $"الخزنة {tillId} غير موجودة.");
            if (!till.IsActive) return Problem(statusCode: 409, title: "خزنة موقوفة", detail: till.Name);
            saleTillId = till.Id;
            saleShiftId = await db.Shifts.AsNoTracking()
                .Where(sh => sh.TillId == till.Id && sh.Status == ShiftStatus.Open)
                .Select(sh => (int?)sh.Id).FirstOrDefaultAsync();
        }

        foreach (var item in req.Lines)
        {
            if (item.Quantity <= 0) return Problem(statusCode: 400, title: "كمية غير صحيحة", detail: "الكمية يجب أن تكون أكبر من صفر.");

            Product? product = null;
            if (!string.IsNullOrWhiteSpace(item.Barcode))
            {
                var barcode = item.Barcode.Trim();
                product = await db.ProductBarcodes.AsNoTracking()
                    .Where(b => b.Value == barcode)
                    .Join(db.Products.AsNoTracking(), b => b.ProductId, p => p.Id, (b, p) => p)
                    .FirstOrDefaultAsync();
                if (product is null) return Problem(statusCode: 404, title: "باركود غير معروف", detail: barcode);
            }
            else if (item.ProductId is int productId)
            {
                product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId);
                if (product is null) return Problem(statusCode: 404, title: "منتج غير موجود", detail: $"المنتج {productId} غير موجود.");
            }
            else return Problem(statusCode: 400, title: "بند بلا منتج", detail: "كل بند يحتاج باركود أو رقم منتج.");

            if (!product.IsActive) return Problem(statusCode: 409, title: "منتج موقوف", detail: product.Name);

            var stock = await db.StockOnHands.AsNoTracking().FirstOrDefaultAsync(s => s.ProductId == product.Id && s.WarehouseId == saleWarehouseId);
            var available = stock?.Quantity ?? 0m;
            var alreadyInCart = lines.Where(l => l.ProductId == product.Id).Sum(l => l.Quantity);
            if (available - alreadyInCart < item.Quantity)
                return Problem(statusCode: 409, title: "رصيد غير كافٍ",
                    detail: $"{product.Name}: المتاح {available - alreadyInCart:0.###}، المطلوب {item.Quantity:0.###}.");

            // The shelf price is the price. A caller may send another one only with the price-override permission:
            // a number that arrives from the till is not authority to change what the product sells for, and a
            // negative one is never a price.
            var unitPrice = item.UnitPrice ?? product.BasePrice;
            if (unitPrice < 0) return Problem(statusCode: 400, title: "سعر غير صحيح", detail: "سعر البند لا يكون سالباً.");
            if (unitPrice != product.BasePrice && !Can("sales.price-override"))
                return Problem(statusCode: 403, title: "لا تملك صلاحية تعديل السعر",
                    detail: $"سعر «{product.Name}» على الرف {product.BasePrice:0.##}، ولا يمكن بيعه بـ {unitPrice:0.##} بدون صلاحية تعديل السعر.");

            // Zero means "price not set", not "free". A product that ships with no price can be stocked
            // and counted, but it cannot be sold until someone sets a price. A deliberately free line is
            // allowed only with an explicit flag from the caller and the price-override permission, so a
            // zero on a sale line always means an authorised free line and never a missing price.
            if (unitPrice <= 0m)
            {
                var canOverride = me.IsSuperAdmin || me.IsOwner || me.Permissions.Contains("sales.price-override");
                var freeAuthorised = item.FreeLine == true && canOverride && unitPrice == 0m;
                if (!freeAuthorised)
                    return Problem(statusCode: 409, title: "سعر غير محدد",
                        detail: $"الصنف «{product.Name}» بلا سعر بيع، ولا يمكن بيعه بهذا الشكل. حدّد سعره من شاشة المنتجات ثم أعد المحاولة. السطر المجاني يحتاج اعتماد صلاحية «تعديل السعر».");
            }

            var gross = Math.Round(unitPrice * item.Quantity, 2);
            if (item.Discount < 0) return Problem(statusCode: 400, title: "خصم غير صحيح", detail: "الخصم لا يكون سالباً.");
            if (item.Discount > 0 && gross > 0 && item.Discount * 100m / gross > DiscountApprovalThresholdPercent && !Can("sales.discount-approve"))
                return Problem(statusCode: 403, title: "الخصم يحتاج اعتماداً",
                    detail: $"خصم {item.Discount:0.##} على «{product.Name}» يتجاوز {DiscountApprovalThresholdPercent:0.#}% ويحتاج صلاحية اعتماد الخصم.");
            var lineTotal = gross - item.Discount;
            if (lineTotal < 0) return Problem(statusCode: 400, title: "خصم أكبر من قيمة البند", detail: product.Name);

            subtotal += lineTotal;
            lines.Add(new SaleLine
            {
                ProductId = product.Id,
                Barcode = item.Barcode?.Trim(),
                Quantity = item.Quantity,
                UnitPrice = unitPrice,
                UnitCost = product.Cost > 0m ? product.Cost : null,
                Discount = item.Discount,
                LineTotal = lineTotal
            });
        }

        if (req.Discount < 0) return Problem(statusCode: 400, title: "خصم غير صحيح", detail: "الخصم لا يكون سالباً.");
        if (req.Discount > 0 && subtotal > 0 && req.Discount * 100m / subtotal > DiscountApprovalThresholdPercent && !Can("sales.discount-approve"))
            return Problem(statusCode: 403, title: "الخصم يحتاج اعتماداً",
                detail: $"خصم {req.Discount:0.##} على إجمالي {subtotal:0.##} يتجاوز {DiscountApprovalThresholdPercent:0.#}% ويحتاج صلاحية اعتماد الخصم.");
        var total = Math.Round(subtotal - req.Discount, 2);
        if (total < 0) return Problem(statusCode: 400, title: "خصم أكبر من الإجمالي");
        if (method != PaymentMethods.Credit && req.Paid < total)
            return Problem(statusCode: 400, title: "المبلغ المدفوع أقل من الإجمالي", detail: $"الإجمالي {total:0.##}، المدفوع {req.Paid:0.##}.");
        if (method == PaymentMethods.Credit)
        {
            if (req.CustomerId is null) return Problem(statusCode: 400, title: "بيع آجل بلا عميل", detail: "البيع الآجل يحتاج عميلاً مسجلاً.");
            if (!Can("sales.credit")) return Problem(statusCode: 403, title: "لا تملك صلاحية البيع الآجل");
            var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == req.CustomerId);
            if (customer is null) return Problem(statusCode: 404, title: "عميل غير موجود");

            // BR-C-2: a credit sale needs a customer whose limit is above zero. The customer type with its
            // AllowCredit flag is not modelled yet, so the limit is the only signal the record carries.
            if (customer.CreditLimit <= 0)
                return Problem(statusCode: 409, title: "العميل لا يشتري بالأجل", detail: $"حد الائتمان للعميل «{customer.Name}» صفر.");

            // BR-C-3: a sale that takes the balance over the limit is refused unless a holder of the override
            // permission approves it. The balance is every completed credit invoice this customer has.
            var outstanding = await db.Sales.AsNoTracking()
                .Where(s => s.CustomerId == customer.Id && s.PaymentMethod == PaymentMethods.Credit && s.Status == "Completed")
                .SumAsync(s => (decimal?)s.Total) ?? 0m;
            if (outstanding + total > customer.CreditLimit && !Can("customers.credit-override"))
                return Problem(statusCode: 409, title: "تجاوز حد الائتمان",
                    detail: $"رصيد «{customer.Name}» {outstanding:0.##} والحد {customer.CreditLimit:0.##}، وهذه الفاتورة {total:0.##}. التحصيل أو اعتماد تجاوز الحد مطلوب.");
        }

        // The invoice, its lines and every stock movement it causes are one transaction. A sale that half-posts would
        // leave the shelf and the receipt disagreeing, and there is no way to repair that afterwards.
        await using var transaction = await db.Database.BeginTransactionAsync();

        var soldAt = DateTimeOffset.UtcNow;
        var sale = new Sale
        {
            Number = DocumentNumber.Temporary(),
            SoldAt = soldAt,
            SoldAtUnix = soldAt.ToUnixTimeSeconds(),
            CustomerId = req.CustomerId,
            WarehouseId = saleWarehouseId,
            TillId = saleTillId,
            ShiftId = saleShiftId,
            CashierName = me.Username,
            Subtotal = Math.Round(subtotal, 2),
            Discount = req.Discount,
            Total = total,
            Paid = method == PaymentMethods.Credit ? 0 : req.Paid,
            Change = method == PaymentMethods.Credit ? 0 : Math.Round(req.Paid - total, 2),
            PaymentMethod = method,
            Lines = lines
        };
        db.Sales.Add(sale);

        var movements = new List<StockMovement>();
        foreach (var line in lines)
        {
            var after = await StockLedger.TryTakeAsync(db, line.ProductId, saleWarehouseId, line.Quantity);
            if (after is null)
            {
                await transaction.RollbackAsync();
                return Problem(statusCode: 409, title: "رصيد غير كافٍ",
                    detail: $"الصنف {line.ProductId} لم يعد رصيده يكفي لإتمام البيع، ربما باعه جهاز آخر في اللحظة نفسها.");
            }
            movements.Add(new StockMovement
            {
                ProductId = line.ProductId,
                WarehouseId = saleWarehouseId,
                Kind = StockMovementKinds.Sale,
                QuantityDelta = -line.Quantity,
                QuantityAfter = after.Value,
                CreatedBy = me.Username
            });
        }
        db.StockMovements.AddRange(movements);

        await db.SaveChangesAsync();

        sale.Number = DocumentNumber.For("S", soldAt, sale.Id);
        foreach (var movement in movements) movement.Reference = sale.Number;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(new { sale.Id, sale.Number, sale.Subtotal, sale.Discount, sale.Total, sale.Paid, sale.Change, sale.PaymentMethod });
    }
}
