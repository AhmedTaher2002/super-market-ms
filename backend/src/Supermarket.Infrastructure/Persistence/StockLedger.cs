using Microsoft.EntityFrameworkCore;
using Supermarket.Domain.Entities;

namespace Supermarket.Infrastructure.Persistence;

/// <summary>
/// Stock is changed with one conditional statement, not by reading a balance and writing it back. Read-then-write
/// lets two requests that arrive together both pass a check and both post, which is how a shop sells the same last
/// unit twice or loses a receipt; the WHERE clause here is the check and the update at the same time.
/// </summary>
public static class StockLedger
{
    /// <summary>Takes the quantity from one warehouse. Returns the balance after the take, or null when the warehouse
    /// does not hold that much, in which case nothing was written.</summary>
    public static async Task<decimal?> TryTakeAsync(SupermarketDb db, int productId, int warehouseId, decimal quantity, CancellationToken ct = default)
    {
        if (quantity <= 0) return null;
        var now = DateTimeOffset.UtcNow;
        var taken = await db.StockOnHands
            .Where(s => s.ProductId == productId && s.WarehouseId == warehouseId && s.Quantity >= quantity)
            .ExecuteUpdateAsync(set => set
                .SetProperty(x => x.Quantity, x => x.Quantity - quantity)
                .SetProperty(x => x.UpdatedAt, now), ct);
        if (taken == 0) return null;
        return await db.StockOnHands.AsNoTracking()
            .Where(s => s.ProductId == productId && s.WarehouseId == warehouseId)
            .Select(s => s.Quantity).FirstAsync(ct);
    }

    /// <summary>Adds the quantity to one warehouse, creating the balance row the first time. Returns the balance after.</summary>
    public static async Task<decimal> AddAsync(SupermarketDb db, int productId, int warehouseId, decimal quantity,
        decimal? lastCost, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var updated = await db.StockOnHands
            .Where(s => s.ProductId == productId && s.WarehouseId == warehouseId)
            .ExecuteUpdateAsync(set => set
                .SetProperty(x => x.Quantity, x => x.Quantity + quantity)
                .SetProperty(x => x.UpdatedAt, now), ct);

        if (updated == 0)
        {
            // First time this product is in this warehouse. The row is added to the context and saved with the rest.
            db.StockOnHands.Add(new StockOnHand
            {
                ProductId = productId, WarehouseId = warehouseId, Quantity = quantity,
                LastCost = lastCost ?? 0m, UpdatedAt = now
            });
            return quantity;
        }

        if (lastCost is decimal cost)
            await db.StockOnHands
                .Where(s => s.ProductId == productId && s.WarehouseId == warehouseId)
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.LastCost, cost), ct);

        return await db.StockOnHands.AsNoTracking()
            .Where(s => s.ProductId == productId && s.WarehouseId == warehouseId)
            .Select(s => s.Quantity).FirstAsync(ct);
    }
}
