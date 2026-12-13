using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Abstractions;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;

namespace Supermarket.Api.Controllers;

[ApiController]
[Route("api/v1/stock")]
[Authorize(Policy = "Staff")]
public class StockController(SupermarketDb db, ICurrentUser me) : ControllerBase
{
    public record AdjustRequest(int ProductId, decimal? CountedQuantity, decimal? Delta, string Reason, int? WarehouseId = null);

    /// <summary>Stock count correction. Records the reason and the quantity after, never just overwrites the number.</summary>
    [HttpPost("adjust")]
    [Authorize(Policy = "OwnerOrAbove")]
    public async Task<IActionResult> Adjust(AdjustRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Reason))
            return Problem(statusCode: 400, title: "السبب مطلوب", detail: "كل تسوية مخزون تحتاج سبباً مكتوباً.");
        if (req.CountedQuantity is null && req.Delta is null)
            return Problem(statusCode: 400, title: "لا توجد كمية", detail: "أدخل الكمية المعدودة أو الفرق.");
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == req.ProductId);
        if (product is null) return NotFound();
        var warehouseId = req.WarehouseId is int chosen ? chosen : await db.DefaultWarehouseIdAsync();

        // The balance is read from the database rather than from whatever the context happens to be holding: an
        // adjustment is worked out against the real shelf, and the write is one conditional statement, so a sale
        // that lands at the same moment is added to rather than overwritten.
        var current = await db.StockOnHands.AsNoTracking()
            .Where(s => s.ProductId == req.ProductId && s.WarehouseId == warehouseId)
            .Select(s => (decimal?)s.Quantity).FirstOrDefaultAsync() ?? 0m;

        var delta = req.CountedQuantity is decimal counted ? counted - current : req.Delta!.Value;
        if (current + delta < 0)
            return Problem(statusCode: 409, title: "تسوية سالبة", detail: $"الرصيد الحالي {current:0.###}، والفرق {delta:0.###}.");

        var after = await StockLedger.AddAsync(db, req.ProductId, warehouseId, delta, null);
        db.StockMovements.Add(new StockMovement
        {
            ProductId = req.ProductId,
            WarehouseId = warehouseId,
            Kind = StockMovementKinds.Adjustment,
            QuantityDelta = delta,
            QuantityAfter = after,
            Note = req.Reason,
            CreatedBy = me.Username
        });
        await db.SaveChangesAsync();
        return Ok(new { productId = req.ProductId, quantity = after, delta });
    }

    [HttpGet("movements")]
    public async Task<IActionResult> Movements([FromQuery] int? productId, [FromQuery] int take = 100)
    {
        if (!me.IsSuperAdmin && !me.IsOwner && !me.Permissions.Contains("inventory.view"))
            return Problem(statusCode: 403, title: "لا تملك صلاحية عرض المخزون");
        var query = db.StockMovements.AsNoTracking();
        if (productId is int id) query = query.Where(m => m.ProductId == id);
        var rows = await query.OrderByDescending(m => m.Id).Take(Math.Clamp(take, 1, 500))
            .Select(m => new { m.Id, m.ProductId, m.WarehouseId, m.Kind, m.QuantityDelta, m.QuantityAfter, m.Reference, m.Note, m.CreatedBy, m.CreatedAt })
            .ToListAsync();
        return Ok(rows);
    }
}
