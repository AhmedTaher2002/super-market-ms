using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Abstractions;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;

namespace Supermarket.Api.Controllers;

/// <summary>The drawers in the shop. Several devices can ring sales for one shop, each with its own cashbox, all sharing
/// the same stock. A till holds a shift: it opens with the float in the drawer, and closes with what was counted, and
/// the gap between the two is written down.</summary>
[ApiController]
[Route("api/v1")]
[Authorize(Policy = "Staff")]
public class TillsController(SupermarketDb db, ICurrentUser me) : ControllerBase
{
    public record TillRequest(string Code, string Name, int? WarehouseId);
    public record TillPatch(string? Name, int? WarehouseId, bool? IsActive);
    public record OpenShiftRequest(decimal OpeningFloat);
    public record CloseShiftRequest(decimal CountedCash, string? Note);

    private bool CanEdit => me.IsSuperAdmin || me.IsOwner || me.Permissions.Contains("warehouses.edit");

    /// <summary>Owner and Super Admin hold every permission by role; everyone else needs the key on their token.</summary>
    private bool Can(string permission) => me.IsSuperAdmin || me.IsOwner || me.Permissions.Contains(permission);

    /// <summary>Every till with the shift that is open on it right now, if any, and the cash rung on it so far.</summary>
    [HttpGet("tills")]
    public async Task<IActionResult> Tills()
    {
        var tills = await db.Tills.AsNoTracking().OrderBy(t => t.Name).ToListAsync();
        var warehouses = await db.Warehouses.AsNoTracking().ToDictionaryAsync(w => w.Id, w => w.Name);
        var open = await db.Shifts.AsNoTracking().Where(s => s.Status == ShiftStatus.Open).ToListAsync();
        var openIds = open.Select(s => s.Id).ToList();
        var cash = await db.Sales.AsNoTracking()
            .Where(s => s.ShiftId != null && openIds.Contains(s.ShiftId.Value)
                        && s.PaymentMethod == PaymentMethods.Cash && s.Status == "Completed")
            .GroupBy(s => s.ShiftId!.Value)
            .Select(g => new { ShiftId = g.Key, Total = g.Sum(x => x.Total) })
            .ToDictionaryAsync(x => x.ShiftId, x => x.Total);

        return Ok(tills.Select(t =>
        {
            var shift = open.FirstOrDefault(s => s.TillId == t.Id);
            var soFar = shift is null ? 0m : cash.GetValueOrDefault(shift.Id);
            return new
            {
                t.Id, t.Code, t.Name, t.WarehouseId, t.IsActive,
                warehouseName = t.WarehouseId is int wid && warehouses.TryGetValue(wid, out var wn) ? wn : null,
                openShift = shift is null ? null : new
                {
                    shift.Id, shift.OpenedBy, shift.OpenedAt, shift.OpeningFloat,
                    cashSales = soFar,
                    expectedNow = shift.OpeningFloat + soFar
                }
            };
        }));
    }

    [HttpPost("tills")]
    public async Task<IActionResult> CreateTill(TillRequest req)
    {
        if (!CanEdit) return Problem(statusCode: 403, title: "لا تملك صلاحية تعديل الخزن");
        var code = (req.Code ?? "").Trim();
        var name = (req.Name ?? "").Trim();
        if (code.Length == 0 || name.Length == 0)
            return Problem(statusCode: 400, title: "بيانات ناقصة", detail: "رمز الخزنة واسمها مطلوبان.");
        if (await db.Tills.AnyAsync(t => t.Code == code))
            return Problem(statusCode: 409, title: "الرمز مستخدم بالفعل", detail: code);
        if (req.WarehouseId is int wid && !await db.Warehouses.AnyAsync(w => w.Id == wid && w.IsActive))
            return Problem(statusCode: 404, title: "مستودع غير موجود", detail: $"المستودع {wid} غير موجود أو موقوف.");

        var till = new Till { Code = code, Name = name, WarehouseId = req.WarehouseId, CreatedBy = me.Username };
        db.Tills.Add(till);
        await db.SaveChangesAsync();
        return Ok(new { till.Id, till.Code, till.Name, till.WarehouseId, till.IsActive });
    }

    [HttpPatch("tills/{id:int}")]
    public async Task<IActionResult> PatchTill(int id, TillPatch req)
    {
        if (!CanEdit) return Problem(statusCode: 403, title: "لا تملك صلاحية تعديل الخزن");
        var till = await db.Tills.FirstOrDefaultAsync(t => t.Id == id);
        if (till is null) return NotFound();
        if (!string.IsNullOrWhiteSpace(req.Name)) till.Name = req.Name.Trim();
        if (req.WarehouseId is int wid)
        {
            if (!await db.Warehouses.AnyAsync(w => w.Id == wid && w.IsActive))
                return Problem(statusCode: 404, title: "مستودع غير موجود", detail: $"المستودع {wid} غير موجود أو موقوف.");
            till.WarehouseId = wid;
        }
        if (req.IsActive is bool active)
        {
            if (!active && await db.Shifts.AnyAsync(s => s.TillId == id && s.Status == ShiftStatus.Open))
                return Problem(statusCode: 409, title: "الخزنة عليها وردية مفتوحة",
                    detail: "أغلق الوردية المفتوحة أولاً، ثم أوقف الخزنة.");
            till.IsActive = active;
        }
        await db.SaveChangesAsync();
        return Ok(new { till.Id, till.Code, till.Name, till.WarehouseId, till.IsActive });
    }

    /// <summary>Opens a shift on a till with the float that is in the drawer. One till carries one open shift at a time.</summary>
    [HttpPost("tills/{id:int}/shifts")]
    public async Task<IActionResult> OpenShift(int id, OpenShiftRequest req)
    {
        if (!Can("pos.session")) return Problem(statusCode: 403, title: "لا تملك صلاحية فتح الوردية");
        var till = await db.Tills.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);
        if (till is null) return Problem(statusCode: 404, title: "خزنة غير موجودة", detail: $"الخزنة {id} غير موجودة.");
        if (!till.IsActive) return Problem(statusCode: 409, title: "خزنة موقوفة", detail: till.Name);
        if (req.OpeningFloat < 0) return Problem(statusCode: 400, title: "مبلغ غير صحيح", detail: "النقدية الافتتاحية لا تكون سالبة.");

        var open = await db.Shifts.FirstOrDefaultAsync(s => s.TillId == id && s.Status == ShiftStatus.Open);
        if (open is not null)
            return Problem(statusCode: 409, title: "الخزنة عليها وردية مفتوحة بالفعل",
                detail: $"الوردية مفتوحة باسم {open.OpenedBy} منذ {open.OpenedAt:yyyy-MM-dd HH:mm}.");

        var now = DateTimeOffset.UtcNow;
        var shift = new Shift
        {
            TillId = id, OpenedBy = me.Username, OpenedAt = now, OpenedAtUnix = now.ToUnixTimeSeconds(),
            OpeningFloat = Math.Round(req.OpeningFloat, 2), Status = ShiftStatus.Open
        };
        db.Shifts.Add(shift);
        await db.SaveChangesAsync();
        return Ok(new { shift.Id, shift.TillId, shift.OpenedBy, shift.OpenedAt, shift.OpeningFloat, shift.Status });
    }

    /// <summary>Closes a shift with the counted cash. What the drawer should have held is float plus the cash sales
    /// rung on that till during the shift; the difference is stored with the shift so it can be explained later.</summary>
    [HttpPost("shifts/{id:int}/close")]
    public async Task<IActionResult> CloseShift(int id, CloseShiftRequest req)
    {
        if (!Can("pos.session")) return Problem(statusCode: 403, title: "لا تملك صلاحية إغلاق الوردية");
        var shift = await db.Shifts.FirstOrDefaultAsync(s => s.Id == id);
        if (shift is null) return NotFound();
        if (shift.Status != ShiftStatus.Open)
            return Problem(statusCode: 409, title: "الوردية مغلقة بالفعل", detail: $"أُغلقت في {shift.ClosedAt:yyyy-MM-dd HH:mm}.");
        if (req.CountedCash < 0) return Problem(statusCode: 400, title: "مبلغ غير صحيح", detail: "النقدية المعدودة لا تكون سالبة.");

        var cashSales = await db.Sales.AsNoTracking()
            .Where(s => s.ShiftId == id && s.PaymentMethod == PaymentMethods.Cash && s.Status == "Completed")
            .SumAsync(s => (decimal?)s.Total) ?? 0m;

        var expected = Math.Round(shift.OpeningFloat + cashSales, 2);
        shift.ExpectedCash = expected;
        shift.CountedCash = Math.Round(req.CountedCash, 2);
        shift.Difference = Math.Round(shift.CountedCash.Value - expected, 2);
        shift.ClosedBy = me.Username;
        shift.ClosedAt = DateTimeOffset.UtcNow;
        shift.Note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
        shift.Status = ShiftStatus.Closed;
        await db.SaveChangesAsync();

        return Ok(new
        {
            shift.Id, shift.TillId, shift.OpenedBy, shift.OpenedAt, shift.ClosedBy, shift.ClosedAt,
            shift.OpeningFloat, cashSales, shift.ExpectedCash, shift.CountedCash, shift.Difference, shift.Note, shift.Status
        });
    }

    /// <summary>Closed shifts, newest first, with the till they were on.</summary>
    [HttpGet("shifts")]
    public async Task<IActionResult> Shifts([FromQuery] int take = 30)
    {
        var rows = await db.Shifts.AsNoTracking().OrderByDescending(s => s.Id).Take(Math.Clamp(take, 1, 200)).ToListAsync();
        var tills = await db.Tills.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name);
        var ids = rows.Select(s => s.Id).ToList();
        var cash = await db.Sales.AsNoTracking()
            .Where(s => s.ShiftId != null && ids.Contains(s.ShiftId.Value)
                        && s.PaymentMethod == PaymentMethods.Cash && s.Status == "Completed")
            .GroupBy(s => s.ShiftId!.Value)
            .Select(g => new { ShiftId = g.Key, Total = g.Sum(x => x.Total) })
            .ToDictionaryAsync(x => x.ShiftId, x => x.Total);

        return Ok(rows.Select(s => new
        {
            s.Id, s.TillId,
            tillName = tills.GetValueOrDefault(s.TillId),
            s.OpenedBy, s.OpenedAt, s.Note, s.ClosedBy, s.ClosedAt,
            s.OpeningFloat, cashSales = cash.GetValueOrDefault(s.Id),
            s.ExpectedCash, s.CountedCash, s.Difference, s.Status
        }));
    }
}
