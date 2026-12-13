using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Abstractions;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;

namespace Supermarket.Api.Controllers;

/// <summary>Moving stock between the warehouses of one shop. There is no approval step: it is one shop, the person doing
/// it is responsible for it, and the ledger shows exactly who moved what, from where, to where, and when.</summary>
[ApiController]
[Route("api/v1/transfers")]
[Authorize(Policy = "Staff")]
public class TransfersController(SupermarketDb db, ICurrentUser me) : ControllerBase
{
    public record TransferLineRequest(int ProductId, decimal Quantity);
    public record TransferRequest(int FromWarehouseId, int ToWarehouseId, string? Note, List<TransferLineRequest> Lines);

    private bool CanTransfer => me.IsSuperAdmin || me.IsOwner || me.Permissions.Contains("transfers.create");

    /// <summary>Owner and Super Admin hold every permission by role; everyone else needs the key on their token.</summary>
    private bool Can(string permission) => me.IsSuperAdmin || me.IsOwner || me.Permissions.Contains(permission);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int take = 50)
    {
        if (!Can("inventory.view")) return Problem(statusCode: 403, title: "لا تملك صلاحية عرض المخزون");
        var rows = await db.StockTransfers.AsNoTracking().OrderByDescending(t => t.Id).Take(Math.Clamp(take, 1, 200))
            .Select(t => new
            {
                t.Id, t.Number, t.FromWarehouseId, t.ToWarehouseId, t.Note, t.CreatedAt, t.CreatedBy,
                lineCount = t.Lines.Count, totalQuantity = t.Lines.Sum(l => l.Quantity)
            }).ToListAsync();

        var ids = rows.Select(r => r.FromWarehouseId).Concat(rows.Select(r => r.ToWarehouseId)).Distinct().ToList();
        var names = await db.Warehouses.AsNoTracking().Where(w => ids.Contains(w.Id))
            .Select(w => new { w.Id, w.Name }).ToListAsync();
        return Ok(rows.Select(r => new
        {
            r.Id, r.Number, r.Note, r.CreatedAt, r.CreatedBy, r.lineCount, r.totalQuantity,
            fromWarehouseId = r.FromWarehouseId,
            fromWarehouse = names.FirstOrDefault(n => n.Id == r.FromWarehouseId)?.Name ?? "",
            toWarehouseId = r.ToWarehouseId,
            toWarehouse = names.FirstOrDefault(n => n.Id == r.ToWarehouseId)?.Name ?? ""
        }));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Detail(int id)
    {
        if (!Can("inventory.view")) return Problem(statusCode: 403, title: "لا تملك صلاحية عرض المخزون");
        var transfer = await db.StockTransfers.AsNoTracking().Include(t => t.Lines).FirstOrDefaultAsync(t => t.Id == id);
        if (transfer is null) return NotFound();
        var ids = transfer.Lines.Select(l => l.ProductId).ToList();
        var products = await db.Products.AsNoTracking().Where(p => ids.Contains(p.Id))
            .Select(p => new { p.Id, p.Sku, p.Name, p.Unit }).ToListAsync();
        return Ok(new
        {
            transfer.Id, transfer.Number, transfer.FromWarehouseId, transfer.ToWarehouseId, transfer.Note,
            transfer.CreatedAt, transfer.CreatedBy,
            lines = transfer.Lines.Select(l => new
            {
                l.ProductId, l.Quantity,
                sku = products.FirstOrDefault(p => p.Id == l.ProductId)?.Sku ?? "",
                name = products.FirstOrDefault(p => p.Id == l.ProductId)?.Name ?? "",
                unit = products.FirstOrDefault(p => p.Id == l.ProductId)?.Unit ?? ""
            })
        });
    }

    [HttpPost]
    public async Task<IActionResult> Create(TransferRequest req)
    {
        if (!CanTransfer) return Problem(statusCode: 403, title: "لا تملك صلاحية التحويل بين المستودعات");
        if (req.FromWarehouseId == req.ToWarehouseId)
            return Problem(statusCode: 400, title: "نفس المستودع", detail: "اختر مستودعين مختلفين.");
        if (req.Lines is null || req.Lines.Count == 0)
            return Problem(statusCode: 400, title: "لا توجد بنود", detail: "أضف صنفاً واحداً على الأقل للتحويل.");

        var from = await db.Warehouses.FirstOrDefaultAsync(w => w.Id == req.FromWarehouseId);
        var to = await db.Warehouses.FirstOrDefaultAsync(w => w.Id == req.ToWarehouseId);
        if (from is null || to is null) return Problem(statusCode: 404, title: "مستودع غير موجود");
        if (!from.IsActive || !to.IsActive) return Problem(statusCode: 409, title: "مستودع موقوف", detail: "لا يمكن التحويل من أو إلى مستودع موقوف.");

        // One line per product: two lines for the same product are the same movement, and checking them apart would
        // let a transfer pass that the source cannot actually cover.
        var wanted = req.Lines
            .GroupBy(l => l.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToList();
        if (wanted.Any(w => w.Quantity <= 0))
            return Problem(statusCode: 400, title: "كمية غير صحيحة", detail: "كل كمية يجب أن تكون أكبر من صفر.");

        var productIds = wanted.Select(w => w.ProductId).ToList();
        var products = await db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name }).ToListAsync();
        foreach (var line in wanted)
        {
            var name = products.FirstOrDefault(p => p.Id == line.ProductId)?.Name;
            if (name is null) return Problem(statusCode: 404, title: "صنف غير موجود", detail: $"الصنف {line.ProductId} غير موجود.");
            var available = await db.StockOnHands.AsNoTracking()
                .Where(s => s.ProductId == line.ProductId && s.WarehouseId == from.Id)
                .Select(s => s.Quantity).FirstOrDefaultAsync();
            if (available < line.Quantity)
                return Problem(statusCode: 409, title: "رصيد غير كافٍ في المستودع المصدر",
                    detail: $"{name}: المتاح {available:0.###}، المطلوب {line.Quantity:0.###}.");
        }

        // Both ends of every line move in one transaction: a transfer that half-posts would take stock out of one
        // warehouse and never put it in the other.
        await using var transaction = await db.Database.BeginTransactionAsync();
        var at = DateTimeOffset.UtcNow;
        var transfer = new StockTransfer
        {
            Number = DocumentNumber.Temporary(),
            FromWarehouseId = from.Id,
            ToWarehouseId = to.Id,
            Note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim(),
            CreatedAt = at,
            CreatedBy = me.Username,
            Lines = wanted.Select(w => new StockTransferLine { ProductId = w.ProductId, Quantity = w.Quantity }).ToList()
        };
        db.StockTransfers.Add(transfer);

        var movements = new List<StockMovement>();
        foreach (var line in wanted)
        {
            var sourceAfter = await StockLedger.TryTakeAsync(db, line.ProductId, from.Id, line.Quantity);
            if (sourceAfter is null)
            {
                await transaction.RollbackAsync();
                return Problem(statusCode: 409, title: "رصيد غير كافٍ في المستودع المصدر",
                    detail: $"الصنف {line.ProductId} لم يعد رصيده يكفي، ربما نقله جهاز آخر في اللحظة نفسها.");
            }
            var lastCost = await db.StockOnHands.AsNoTracking()
                .Where(s => s.ProductId == line.ProductId && s.WarehouseId == from.Id)
                .Select(s => (decimal?)s.LastCost).FirstOrDefaultAsync();
            movements.Add(new StockMovement
            {
                ProductId = line.ProductId, WarehouseId = from.Id, Kind = StockMovementKinds.TransferOut,
                QuantityDelta = -line.Quantity, QuantityAfter = sourceAfter.Value,
                Note = to.Name, CreatedBy = me.Username
            });

            var targetAfter = await StockLedger.AddAsync(db, line.ProductId, to.Id, line.Quantity, lastCost);
            movements.Add(new StockMovement
            {
                ProductId = line.ProductId, WarehouseId = to.Id, Kind = StockMovementKinds.TransferIn,
                QuantityDelta = line.Quantity, QuantityAfter = targetAfter,
                Note = from.Name, CreatedBy = me.Username
            });
        }
        db.StockMovements.AddRange(movements);

        await db.SaveChangesAsync();
        transfer.Number = DocumentNumber.For("T", at, transfer.Id);
        foreach (var movement in movements) movement.Reference = transfer.Number;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok(new { transfer.Id, transfer.Number, transfer.FromWarehouseId, transfer.ToWarehouseId, lines = wanted.Count });
    }
}
