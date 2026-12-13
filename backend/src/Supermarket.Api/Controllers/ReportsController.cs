using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Abstractions;
using Supermarket.Infrastructure.Persistence;

namespace Supermarket.Api.Controllers;

[ApiController]
[Route("api/v1/reports")]
[Authorize(Policy = "Staff")]
public class ReportsController(SupermarketDb db, ICurrentUser me) : ControllerBase
{
    /// <summary>Owner and Super Admin hold every permission by role; everyone else needs the key on their token.</summary>
    private bool Can(string permission) => me.IsSuperAdmin || me.IsOwner || me.Permissions.Contains(permission);

    [HttpGet("sales-summary")]
    public async Task<IActionResult> SalesSummary([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to)
    {
        if (!Can("reports.sales")) return Problem(statusCode: 403, title: "لا تملك صلاحية تقارير المبيعات");
        var start = from ?? DateTimeOffset.UtcNow.Date.AddDays(-6);
        var end = to ?? DateTimeOffset.UtcNow;
        if (end <= start) return Problem(statusCode: 400, title: "نطاق زمني غير صحيح");

        var startUnix = start.ToUnixTimeSeconds();
        var endUnix = end.ToUnixTimeSeconds();
        var sales = db.Sales.AsNoTracking().Where(s => s.SoldAtUnix >= startUnix && s.SoldAtUnix <= endUnix && s.Status == "Completed");
        var count = await sales.CountAsync();
        var totals = await sales.GroupBy(_ => 1).Select(g => new
        {
            total = g.Sum(s => s.Total),
            discount = g.Sum(s => s.Discount),
            cash = g.Where(s => s.PaymentMethod == "Cash").Sum(s => s.Total),
            card = g.Where(s => s.PaymentMethod == "Card").Sum(s => s.Total),
            credit = g.Where(s => s.PaymentMethod == "Credit").Sum(s => s.Total)
        }).FirstOrDefaultAsync();

        var byDay = await sales.GroupBy(s => s.SoldAtUnix / 86400).OrderBy(g => g.Key)
            .Select(g => new { dayUnix = g.Key, count = g.Count(), total = g.Sum(s => s.Total) }).ToListAsync();

        // Cost is the snapshot taken on each sale line when it was sold, so this margin never moves when a
        // product price changes later. A line sold before any cost was on record counts as "unknown", and the
        // response says how many such lines there are instead of quietly reporting a 100% margin.
        var lineAgg = await db.SaleLines.AsNoTracking()
            .Join(db.Sales.AsNoTracking(), l => l.SaleId, s => s.Id, (l, s) => new { l, s })
            .Where(x => x.s.SoldAtUnix >= startUnix && x.s.SoldAtUnix <= endUnix && x.s.Status == "Completed")
            .GroupBy(_ => 1)
            .Select(g => new
            {
                revenue = g.Sum(x => x.l.LineTotal),
                cost = g.Sum(x => x.l.UnitCost == null ? 0m : x.l.UnitCost.Value * x.l.Quantity),
                linesWithoutCost = g.Count(x => x.l.UnitCost == null)
            }).FirstOrDefaultAsync();

        return Ok(new
        {
            from = start, to = end, count,
            total = totals?.total ?? 0, discount = totals?.discount ?? 0,
            cash = totals?.cash ?? 0, card = totals?.card ?? 0, credit = totals?.credit ?? 0,
            cost = lineAgg?.cost ?? 0, profit = (lineAgg?.revenue ?? 0) - (lineAgg?.cost ?? 0),
            linesWithoutCost = lineAgg?.linesWithoutCost ?? 0,
            costComplete = (lineAgg?.linesWithoutCost ?? 0) == 0,
            byDay
        });
    }

    [HttpGet("top-products")]
    public async Task<IActionResult> TopProducts([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, [FromQuery] int take = 20)
    {
        if (!Can("reports.sales")) return Problem(statusCode: 403, title: "لا تملك صلاحية تقارير المبيعات");
        var start = from ?? DateTimeOffset.UtcNow.Date.AddDays(-29);
        var end = to ?? DateTimeOffset.UtcNow;
        var startUnix = start.ToUnixTimeSeconds();
        var endUnix = end.ToUnixTimeSeconds();
        var rows = await db.SaleLines.AsNoTracking()
            .Join(db.Sales.AsNoTracking(), l => l.SaleId, s => s.Id, (l, s) => new { l, s })
            .Where(x => x.s.SoldAtUnix >= startUnix && x.s.SoldAtUnix <= endUnix && x.s.Status == "Completed")
            .GroupBy(x => x.l.ProductId)
            .Select(g => new
            {
                productId = g.Key,
                quantity = g.Sum(x => x.l.Quantity),
                revenue = g.Sum(x => x.l.LineTotal),
                cost = g.Sum(x => x.l.UnitCost == null ? 0m : x.l.UnitCost.Value * x.l.Quantity),
                linesWithoutCost = g.Count(x => x.l.UnitCost == null)
            })
            .OrderByDescending(x => x.revenue).Take(Math.Clamp(take, 1, 100)).ToListAsync();

        var ids = rows.Select(r => r.productId).ToList();
        var names = await db.Products.AsNoTracking().Where(p => ids.Contains(p.Id))
            .Select(p => new { p.Id, p.Name, p.Sku }).ToListAsync();
        return Ok(rows.Select(r => new
        {
            r.productId, r.quantity, r.revenue, r.cost, profit = r.revenue - r.cost,
            costKnown = r.linesWithoutCost == 0,
            name = names.FirstOrDefault(n => n.Id == r.productId)?.Name ?? "",
            sku = names.FirstOrDefault(n => n.Id == r.productId)?.Sku ?? ""
        }));
    }

    [HttpGet("low-stock")]
    public async Task<IActionResult> LowStock([FromQuery] decimal threshold = 5, [FromQuery] int take = 100)
    {
        if (!Can("reports.inventory")) return Problem(statusCode: 403, title: "لا تملك صلاحية تقارير المخزون");
        var rows = await db.StockOnHands.AsNoTracking()
            .Join(db.Products.AsNoTracking(), s => s.ProductId, p => p.Id, (s, p) => new { s, p })
            .Where(x => x.p.IsActive && x.s.Quantity <= threshold)
            .OrderBy(x => x.s.Quantity).Take(Math.Clamp(take, 1, 500))
            .Select(x => new { productId = x.p.Id, x.p.Sku, x.p.Name, x.p.Unit, quantity = x.s.Quantity })
            .ToListAsync();

        var neverStocked = await db.Products.AsNoTracking()
            .Where(p => p.IsActive && !db.StockOnHands.Any(s => s.ProductId == p.Id))
            .OrderBy(p => p.Name).Take(Math.Clamp(take, 1, 500))
            .Select(p => new { productId = p.Id, p.Sku, p.Name, p.Unit, quantity = 0m })
            .ToListAsync();

        return Ok(new { threshold, low = rows, neverStocked });
    }
}
