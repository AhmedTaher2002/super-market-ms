using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Abstractions;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;

namespace Supermarket.Api.Controllers;

/// <summary>Purchasing and receiving: order from a supplier, receive against it, keep stock and cost current.</summary>
[ApiController]
[Route("api/v1")]
[Authorize(Policy = "Staff")]
public class PurchasingController(SupermarketDb db, ICurrentUser me) : ControllerBase
{
    public record OrderLine(int ProductId, decimal Quantity, decimal UnitCost);
    public record OrderRequest(int SupplierId, string? Notes, List<OrderLine> Lines);
    public record ReceiptLine(int ProductId, decimal Quantity, decimal UnitCost, string? SupplierBarcode);
    public record ReceiptRequest(int? PurchaseOrderId, int SupplierId, string? Notes, List<ReceiptLine> Lines, int? WarehouseId = null);

    /// <summary>Owner and Super Admin hold every permission by role; everyone else needs the key on their token.</summary>
    private bool Can(string permission) => me.IsSuperAdmin || me.IsOwner || me.Permissions.Contains(permission);

    [HttpGet("purchase-orders")]
    public async Task<IActionResult> Orders([FromQuery] string? status, [FromQuery] int take = 50)
    {
        if (!Can("purchasing.view")) return Problem(statusCode: 403, title: "لا تملك صلاحية عرض المشتريات");
        var query = db.PurchaseOrders.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(o => o.Status == status);
        var rows = await query.OrderByDescending(o => o.Id).Take(Math.Clamp(take, 1, 200))
            .Select(o => new { o.Id, o.Number, o.SupplierId, o.Status, o.OrderedAt, lineCount = o.Lines.Count })
            .ToListAsync();
        return Ok(rows);
    }

    [HttpGet("purchase-orders/{id:int}")]
    public async Task<IActionResult> Order(int id)
    {
        if (!Can("purchasing.view")) return Problem(statusCode: 403, title: "لا تملك صلاحية عرض المشتريات");
        var order = await db.PurchaseOrders.AsNoTracking().Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == id);
        if (order is null) return NotFound();
        return Ok(new
        {
            order.Id, order.Number, order.SupplierId, order.Status, order.OrderedAt, order.Notes,
            lines = order.Lines.Select(l => new { l.Id, l.ProductId, l.Quantity, l.UnitCost, l.ReceivedQuantity })
        });
    }

    [HttpPost("purchase-orders")]
    public async Task<IActionResult> CreateOrder(OrderRequest req)
    {
        if (!Can("purchasing.order")) return Problem(statusCode: 403, title: "لا تملك صلاحية أوامر الشراء");
        if (req.Lines is null || req.Lines.Count == 0)
            return Problem(statusCode: 400, title: "لا توجد بنود", detail: "أمر الشراء يحتاج بنداً واحداً على الأقل.");
        if (!await db.Suppliers.AnyAsync(s => s.Id == req.SupplierId && s.IsActive))
            return Problem(statusCode: 400, title: "مورد غير موجود");
        foreach (var line in req.Lines)
        {
            if (line.Quantity <= 0) return Problem(statusCode: 400, title: "كمية غير صحيحة", detail: "الكمية يجب أن تكون أكبر من صفر.");
            if (!await db.Products.AnyAsync(p => p.Id == line.ProductId))
                return Problem(statusCode: 400, title: "منتج غير موجود", detail: $"المنتج {line.ProductId} غير موجود.");
        }

        var orderedAt = DateTimeOffset.UtcNow;
        var order = new PurchaseOrder
        {
            Number = DocumentNumber.Temporary(),
            OrderedAt = orderedAt,
            SupplierId = req.SupplierId,
            Status = PurchaseOrderStatus.Ordered,
            Notes = req.Notes,
            CreatedBy = me.Username,
            Lines = req.Lines.Select(l => new PurchaseOrderLine { ProductId = l.ProductId, Quantity = l.Quantity, UnitCost = l.UnitCost }).ToList()
        };
        db.PurchaseOrders.Add(order);
        await db.SaveChangesAsync();
        order.Number = DocumentNumber.For("PO", orderedAt, order.Id);
        await db.SaveChangesAsync();
        return Ok(new { order.Id, order.Number, order.Status });
    }

    [HttpPost("purchase-orders/{id:int}/cancel")]
    public async Task<IActionResult> CancelOrder(int id)
    {
        if (!Can("purchasing.order")) return Problem(statusCode: 403, title: "لا تملك صلاحية أوامر الشراء");
        var order = await db.PurchaseOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == id);
        if (order is null) return NotFound();
        if (order.Lines.Any(l => l.ReceivedQuantity > 0))
            return Problem(statusCode: 409, title: "لا يمكن الإلغاء", detail: "تم استلام كميات من هذا الأمر بالفعل.");
        order.Status = PurchaseOrderStatus.Cancelled;
        await db.SaveChangesAsync();
        return Ok(new { order.Id, order.Status });
    }

    [HttpGet("goods-receipts")]
    public async Task<IActionResult> Receipts([FromQuery] int take = 50)
    {
        if (!Can("purchasing.view")) return Problem(statusCode: 403, title: "لا تملك صلاحية عرض المشتريات");
        var rows = await db.GoodsReceipts.AsNoTracking().OrderByDescending(r => r.Id).Take(Math.Clamp(take, 1, 200))
            .Select(r => new { r.Id, r.Number, r.SupplierId, r.PurchaseOrderId, r.ReceivedAt, lineCount = r.Lines.Count })
            .ToListAsync();
        return Ok(rows);
    }

    /// <summary>Receive goods. Over-receipt beyond the supplier's tolerance is refused, not silently accepted.</summary>
    [HttpPost("goods-receipts")]
    public async Task<IActionResult> Receive(ReceiptRequest req)
    {
        if (!Can("purchasing.receive")) return Problem(statusCode: 403, title: "لا تملك صلاحية استلام البضاعة");
        if (req.Lines is null || req.Lines.Count == 0)
            return Problem(statusCode: 400, title: "لا توجد بنود", detail: "إذن الاستلام يحتاج بنداً واحداً على الأقل.");
        var supplier = await db.Suppliers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == req.SupplierId);
        if (supplier is null) return Problem(statusCode: 400, title: "مورد غير موجود");

        PurchaseOrder? order = null;
        if (req.PurchaseOrderId is int orderId)
        {
            order = await db.PurchaseOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == orderId);
            if (order is null) return Problem(statusCode: 400, title: "أمر شراء غير موجود");
            if (order.Status == PurchaseOrderStatus.Cancelled)
                return Problem(statusCode: 409, title: "أمر ملغى", detail: "لا يمكن الاستلام على أمر شراء ملغى.");
        }

        foreach (var line in req.Lines)
        {
            if (line.Quantity <= 0) return Problem(statusCode: 400, title: "كمية غير صحيحة", detail: "الكمية يجب أن تكون أكبر من صفر.");
            if (!await db.Products.AnyAsync(p => p.Id == line.ProductId))
                return Problem(statusCode: 400, title: "منتج غير موجود", detail: $"المنتج {line.ProductId} غير موجود.");

            if (order is not null)
            {
                var poLine = order.Lines.FirstOrDefault(l => l.ProductId == line.ProductId);
                if (poLine is null)
                    return Problem(statusCode: 400, title: "بند غير موجود في أمر الشراء", detail: $"المنتج {line.ProductId} ليس ضمن أمر الشراء {order.Number}.");
                var allowed = poLine.Quantity * (1 + supplier.OverReceiptTolerancePercent / 100m);
                if (poLine.ReceivedQuantity + line.Quantity > allowed)
                    return Problem(statusCode: 409, title: "استلام زائد عن المسموح",
                        detail: $"المنتج {line.ProductId}: المطلوب {poLine.Quantity}، المستلم {poLine.ReceivedQuantity}، المسموح حتى {allowed:0.##} (سماحية المورد {supplier.OverReceiptTolerancePercent}%).");
            }
        }

        // The receipt, the order's received quantities and every stock movement it causes are one transaction.
        await using var transaction = await db.Database.BeginTransactionAsync();
        var receivedAt = DateTimeOffset.UtcNow;
        var receipt = new GoodsReceipt
        {
            Number = DocumentNumber.Temporary(),
            PurchaseOrderId = req.PurchaseOrderId,
            SupplierId = req.SupplierId,
            ReceivedBy = me.Username,
            Notes = req.Notes,
            Lines = req.Lines.Select(l => new GoodsReceiptLine { ProductId = l.ProductId, Quantity = l.Quantity, UnitCost = l.UnitCost, SupplierBarcode = l.SupplierBarcode }).ToList()
        };
        db.GoodsReceipts.Add(receipt);

        var receiptWarehouseId = req.WarehouseId is int chosenWarehouse ? chosenWarehouse : await db.DefaultWarehouseIdAsync();

        var movements = new List<StockMovement>();
        foreach (var line in req.Lines)
        {
            var poLine = order?.Lines.FirstOrDefault(l => l.ProductId == line.ProductId);
            if (poLine is not null) poLine.ReceivedQuantity += line.Quantity;

            // One conditional statement adds the quantity, so two receipts that arrive together cannot overwrite
            // each other's total.
            var after = await StockLedger.AddAsync(db, line.ProductId, receiptWarehouseId, line.Quantity,
                line.UnitCost > 0 ? line.UnitCost : null);
            movements.Add(new StockMovement
            {
                ProductId = line.ProductId,
                WarehouseId = receiptWarehouseId,
                Kind = StockMovementKinds.Receipt,
                QuantityDelta = line.Quantity,
                QuantityAfter = after,
                CreatedBy = me.Username
            });

            var product = await db.Products.FirstOrDefaultAsync(p => p.Id == line.ProductId);
            if (product is not null && line.UnitCost > 0) product.Cost = line.UnitCost;
        }
        db.StockMovements.AddRange(movements);

        if (order is not null)
        {
            order.Status = order.Lines.All(l => l.ReceivedQuantity >= l.Quantity)
                ? PurchaseOrderStatus.Received
                : PurchaseOrderStatus.PartiallyReceived;
        }

        await db.SaveChangesAsync();
        receipt.Number = DocumentNumber.For("GR", receivedAt, receipt.Id);
        foreach (var movement in movements) movement.Reference = receipt.Number;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok(new { receipt.Id, receipt.Number, orderStatus = order?.Status });
    }

    [HttpGet("stock")]
    public async Task<IActionResult> Stock([FromQuery] string? q, [FromQuery] int? warehouseId, [FromQuery] bool onlyPositive = true, [FromQuery] int take = 100)
    {
        if (!Can("inventory.view")) return Problem(statusCode: 403, title: "لا تملك صلاحية عرض المخزون");
        var wid = warehouseId ?? await db.DefaultWarehouseIdAsync();
        var query = db.StockOnHands.AsNoTracking().Where(s => s.WarehouseId == wid)
            .Join(db.Products.AsNoTracking(), s => s.ProductId, p => p.Id, (s, p) => new { s, p });
        if (onlyPositive) query = query.Where(x => x.s.Quantity > 0);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var n = Supermarket.Application.Search.ArabicText.Normalize(q);
            query = query.Where(x => x.p.SearchNameNormalized.Contains(n) || x.p.Sku.Contains(q));
        }
        var rows = await query.OrderBy(x => x.p.Name).Take(Math.Clamp(take, 1, 500))
            .Select(x => new { productId = x.p.Id, x.p.Sku, x.p.Name, x.p.Unit, quantity = x.s.Quantity, lastCost = x.s.LastCost, x.s.WarehouseId, x.s.UpdatedAt })
            .ToListAsync();
        return Ok(rows);
    }
}
