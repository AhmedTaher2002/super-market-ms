using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Abstractions;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;

namespace Supermarket.Api.Controllers;

/// <summary>The places stock sits. One shop can keep several - a shop floor and a back store - and exactly one of them
/// is the default that everything falls back to when nobody picks a warehouse.</summary>
[ApiController]
[Route("api/v1/warehouses")]
[Authorize(Policy = "Staff")]
public class WarehousesController(SupermarketDb db, ICurrentUser me) : ControllerBase
{
    public record WarehouseRequest(string Code, string Name);
    public record WarehousePatch(string? Name, bool? IsActive, bool? IsDefault);

    private bool CanEdit => me.IsSuperAdmin || me.IsOwner || me.Permissions.Contains("warehouses.edit");

    [HttpGet]
    public async Task<IActionResult> List() =>
        Ok(await db.Warehouses.AsNoTracking()
            .OrderByDescending(w => w.IsDefault).ThenBy(w => w.Name)
            .Select(w => new { w.Id, w.Code, w.Name, w.IsDefault, w.IsActive })
            .ToListAsync());

    [HttpPost]
    public async Task<IActionResult> Create(WarehouseRequest req)
    {
        if (!CanEdit) return Problem(statusCode: 403, title: "لا تملك صلاحية تعديل المستودعات");
        var code = (req.Code ?? "").Trim();
        var name = (req.Name ?? "").Trim();
        if (code.Length == 0 || name.Length == 0)
            return Problem(statusCode: 400, title: "بيانات ناقصة", detail: "رمز المستودع واسمه مطلوبان.");
        if (await db.Warehouses.AnyAsync(w => w.Code == code))
            return Problem(statusCode: 409, title: "الرمز مستخدم بالفعل", detail: code);

        // The first warehouse created becomes the default, so a fresh install always has one to fall back to.
        var isFirst = !await db.Warehouses.AnyAsync();
        var warehouse = new Warehouse { Code = code, Name = name, IsDefault = isFirst, CreatedBy = me.Username };
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();
        return Ok(new { warehouse.Id, warehouse.Code, warehouse.Name, warehouse.IsDefault, warehouse.IsActive });
    }

    [HttpPatch("{id:int}")]
    public async Task<IActionResult> Patch(int id, WarehousePatch req)
    {
        if (!CanEdit) return Problem(statusCode: 403, title: "لا تملك صلاحية تعديل المستودعات");
        var warehouse = await db.Warehouses.FirstOrDefaultAsync(w => w.Id == id);
        if (warehouse is null) return NotFound();

        if (!string.IsNullOrWhiteSpace(req.Name)) warehouse.Name = req.Name.Trim();

        if (req.IsDefault == true && !warehouse.IsDefault)
        {
            foreach (var other in await db.Warehouses.Where(w => w.IsDefault).ToListAsync()) other.IsDefault = false;
            warehouse.IsDefault = true;
            warehouse.IsActive = true;
        }

        if (req.IsActive is bool active)
        {
            if (!active)
            {
                if (warehouse.IsDefault)
                    return Problem(statusCode: 409, title: "المستودع الافتراضي لا يُوقف",
                        detail: "عيّن مستودعاً آخر افتراضياً أولاً، ثم أوقف هذا المستودع.");
                var holding = await db.StockOnHands.AnyAsync(s => s.WarehouseId == id && s.Quantity > 0);
                if (holding)
                    return Problem(statusCode: 409, title: "المستودع فيه رصيد",
                        detail: "انقل الرصيد إلى مستودع آخر قبل إيقافه.");
            }
            warehouse.IsActive = active;
        }

        await db.SaveChangesAsync();
        return Ok(new { warehouse.Id, warehouse.Code, warehouse.Name, warehouse.IsDefault, warehouse.IsActive });
    }
}
