using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;

namespace Supermarket.Api.Controllers;

[ApiController]
[Route("api/v1/reports")]
[Authorize(Policy = "Staff")]
public class ReportsController(SupermarketDb db) : ControllerBase
{
    [HttpGet("sales-summary")]
    public async Task<IActionResult> SalesSummary([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] int? warehouseId = null, [FromQuery] string? cashier = null, [FromQuery] int? tillId = null)
    {
        var start = from ?? DateTimeOffset.UtcNow.Date.AddDays(-6);
        var end = to ?? DateTimeOffset.UtcNow;
        if (end <= start) return Problem(statusCode: 400, title: "نطاق زمني غير صحيح");

        var startUnix = start.ToUnixTimeSeconds();
        var endUnix = end.ToUnixTimeSeconds();
        var sales = db.Sales.AsNoTracking().Where(s => s.SoldAtUnix >= startUnix && s.SoldAtUnix <= endUnix && s.Status == "Completed");
        sales = ApplySaleFilters(sales, warehouseId, cashier, tillId);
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
            .Where(x => x.s.SoldAtUnix >= startUnix && x.s.SoldAtUnix <= endUnix && x.s.Status == "Completed"
                && (warehouseId == null || x.s.WarehouseId == warehouseId)
                && (string.IsNullOrWhiteSpace(cashier) || (x.s.CashierName != null && x.s.CashierName.Contains(cashier)))
                && (tillId == null || x.s.TillId == tillId))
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
    public async Task<IActionResult> TopProducts([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, [FromQuery] int take = 20,
        [FromQuery] int? warehouseId = null, [FromQuery] string? cashier = null, [FromQuery] int? tillId = null)
    {
        var start = from ?? DateTimeOffset.UtcNow.Date.AddDays(-29);
        var end = to ?? DateTimeOffset.UtcNow;
        if (end <= start) return Problem(statusCode: 400, title: "نطاق زمني غير صحيح");
        var startUnix = start.ToUnixTimeSeconds();
        var endUnix = end.ToUnixTimeSeconds();
        var rows = await db.SaleLines.AsNoTracking()
            .Join(db.Sales.AsNoTracking(), l => l.SaleId, s => s.Id, (l, s) => new { l, s })
            .Where(x => x.s.SoldAtUnix >= startUnix && x.s.SoldAtUnix <= endUnix && x.s.Status == "Completed"
                && (warehouseId == null || x.s.WarehouseId == warehouseId)
                && (string.IsNullOrWhiteSpace(cashier) || (x.s.CashierName != null && x.s.CashierName.Contains(cashier)))
                && (tillId == null || x.s.TillId == tillId))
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

    private static IQueryable<Sale> ApplySaleFilters(IQueryable<Sale> sales, int? warehouseId, string? cashier, int? tillId)
    {
        if (warehouseId is int w) sales = sales.Where(s => s.WarehouseId == w);
        if (!string.IsNullOrWhiteSpace(cashier)) sales = sales.Where(s => s.CashierName != null && s.CashierName.Contains(cashier));
        if (tillId is int t) sales = sales.Where(s => s.TillId == t);
        return sales;
    }

    private static TimeZoneInfo CairoZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time"); }
    }

    /// <summary>Real dashboard: today in Africa/Cairo (not UTC), last 7 days, top 5 products and alerts.
    /// No shift KPIs — shifts were abolished by the owner's decision. No "pending transfers" alert —
    /// transfers execute immediately by design. No FEFO/expiry alert — no expiry data exists yet.</summary>
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        var tz = CairoZone();
        var nowCairo = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var todayStartUtc = TimeZoneInfo.ConvertTimeToUtc(nowCairo.Date, tz);
        var todayEndUtc = todayStartUtc.AddDays(1);
        var yesterdayStartUtc = todayStartUtc.AddDays(-1);
        var todayStartUnix = new DateTimeOffset(todayStartUtc).ToUnixTimeSeconds();
        var todayEndUnix = new DateTimeOffset(todayEndUtc).ToUnixTimeSeconds();
        var yesterdayStartUnix = new DateTimeOffset(yesterdayStartUtc).ToUnixTimeSeconds();

        var today = db.Sales.AsNoTracking()
            .Where(s => s.SoldAtUnix >= todayStartUnix && s.SoldAtUnix < todayEndUnix && s.Status == "Completed");
        var todayCount = await today.CountAsync();
        var todayTotals = await today.GroupBy(_ => 1).Select(g => new
        {
            total = g.Sum(s => s.Total),
            cash = g.Where(s => s.PaymentMethod == "Cash").Sum(s => s.Total),
            card = g.Where(s => s.PaymentMethod == "Card").Sum(s => s.Total),
            credit = g.Where(s => s.PaymentMethod == "Credit").Sum(s => s.Total)
        }).FirstOrDefaultAsync();
        var yesterdayTotal = await db.Sales.AsNoTracking()
            .Where(s => s.SoldAtUnix >= yesterdayStartUnix && s.SoldAtUnix < todayStartUnix && s.Status == "Completed")
            .SumAsync(s => (decimal?)s.Total) ?? 0m;
        var todayTotal = todayTotals?.total ?? 0m;
        decimal? changeVsYesterdayPct = yesterdayTotal == 0
            ? null
            : Math.Round((todayTotal - yesterdayTotal) / yesterdayTotal * 100m, 1);

        var weekStartUnix = todayStartUnix - 6 * 86400;
        // Group by Cairo calendar day, not UTC day: SoldAtUnix is UTC-based, and Cairo is
        // UTC+2, so a UTC-day group puts late-night Cairo sales on the wrong bar and the
        // zero-filled chart below would end yesterday. Shifting by the Cairo offset makes
        // the bar's dayUnix the Cairo date (dayUnix 20796 == 2026-12-09, matching cairoDate).
        var cairoOffsetSeconds = (long)tz.GetUtcOffset(nowCairo).TotalSeconds;
        var weekRows = await db.Sales.AsNoTracking()
            .Where(s => s.SoldAtUnix >= weekStartUnix && s.SoldAtUnix < todayEndUnix && s.Status == "Completed")
            .GroupBy(s => (s.SoldAtUnix + cairoOffsetSeconds) / 86400).OrderBy(g => g.Key)
            .Select(g => new { dayUnix = g.Key, count = g.Count(), total = g.Sum(s => s.Total) }).ToListAsync();
        // Always 7 bars (Cairo days), zero-filled: the chart must show the whole week, not only days with sales.
        var todayDayUnix = (todayStartUnix + cairoOffsetSeconds) / 86400;
        var byDay = Enumerable.Range(0, 7).Select(i =>
        {
            var dayUnix = todayDayUnix - 6 + i;
            var row = weekRows.FirstOrDefault(r => r.dayUnix == dayUnix);
            return new { dayUnix, count = row?.count ?? 0, total = row?.total ?? 0m };
        }).ToList();

        var topRows = await TopProductRows(DateTimeOffset.UtcNow.AddDays(-29), DateTimeOffset.UtcNow, 5);

        var low = await db.StockOnHands.AsNoTracking()
            .Join(db.Products.AsNoTracking(), s => s.ProductId, p => p.Id, (s, p) => new { s, p })
            .Where(x => x.p.IsActive && x.s.Quantity <= 5)
            .OrderBy(x => x.s.Quantity).Take(5)
            .Select(x => new { productId = x.p.Id, x.p.Sku, x.p.Name, x.p.Unit, quantity = x.s.Quantity }).ToListAsync();
        var lowCount = await db.StockOnHands.AsNoTracking()
            .Join(db.Products.AsNoTracking(), s => s.ProductId, p => p.Id, (s, p) => new { s, p })
            .Where(x => x.p.IsActive && x.s.Quantity <= 5).CountAsync();
        var neverStockedCount = await db.Products.AsNoTracking()
            .Where(p => p.IsActive && !db.StockOnHands.Any(s => s.ProductId == p.Id)).CountAsync();

        return Ok(new
        {
            asOf = DateTimeOffset.UtcNow,
            cairoDate = nowCairo.ToString("yyyy-MM-dd"),
            today = new
            {
                total = todayTotal,
                count = todayCount,
                avgBasket = todayCount == 0 ? 0m : Math.Round(todayTotal / todayCount, 2),
                cash = todayTotals?.cash ?? 0m,
                card = todayTotals?.card ?? 0m,
                credit = todayTotals?.credit ?? 0m,
                yesterdayTotal,
                changeVsYesterdayPct
            },
            byDay,
            top5 = topRows,
            alerts = new { lowStockCount = lowCount, lowStockTop5 = low, neverStockedCount }
        });
    }

    private async Task<object> TopProductRows(DateTimeOffset from, DateTimeOffset to, int take)
    {
        var startUnix = from.ToUnixTimeSeconds();
        var endUnix = to.ToUnixTimeSeconds();
        var rows = await db.SaleLines.AsNoTracking()
            .Join(db.Sales.AsNoTracking(), l => l.SaleId, s => s.Id, (l, s) => new { l, s })
            .Where(x => x.s.SoldAtUnix >= startUnix && x.s.SoldAtUnix <= endUnix && x.s.Status == "Completed")
            .GroupBy(x => x.l.ProductId)
            .Select(g => new
            {
                productId = g.Key,
                quantity = g.Sum(x => x.l.Quantity),
                revenue = g.Sum(x => x.l.LineTotal)
            })
            .OrderByDescending(x => x.revenue).Take(Math.Clamp(take, 1, 100)).ToListAsync();
        var ids = rows.Select(r => r.productId).ToList();
        var names = await db.Products.AsNoTracking().Where(p => ids.Contains(p.Id))
            .Select(p => new { p.Id, p.Name, p.Sku }).ToListAsync();
        return rows.Select(r => new
        {
            r.productId, r.quantity, r.revenue,
            name = names.FirstOrDefault(n => n.Id == r.productId)?.Name ?? "",
            sku = names.FirstOrDefault(n => n.Id == r.productId)?.Sku ?? ""
        }).ToList();
    }

    [HttpGet("low-stock")]
    public async Task<IActionResult> LowStock([FromQuery] decimal threshold = 5, [FromQuery] int take = 100)
    {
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
