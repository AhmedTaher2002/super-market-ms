using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Security;
using Supermarket.Domain.Entities;

namespace Supermarket.Infrastructure.Persistence;

/// <summary>Seeds only what the system needs to run: the permission registry, the licence row, settings and the ceiling.</summary>
public static class Seeder
{
    public static async Task EnsureAsync(SupermarketDb db, CancellationToken ct = default)
    {
        var existing = await db.Permissions.Select(p => p.Key).ToListAsync(ct);
        foreach (var def in PermissionCatalog.All.Where(d => !existing.Contains(d.Key)))
            db.Permissions.Add(new Permission { Key = def.Key, Area = def.Area, LabelAr = def.LabelAr });

        if (!await db.PermissionCeilings.AnyAsync(ct))
            foreach (var def in PermissionCatalog.All)
                db.PermissionCeilings.Add(new PermissionCeiling { PermissionKey = def.Key });

        if (!await db.Licenses.AnyAsync(ct))
            db.Licenses.Add(new License { SeatCount = 10, Note = "Default trial licence" });

        if (!await db.BusinessSettings.AnyAsync(ct))
            db.BusinessSettings.Add(new BusinessSetting { LegalName = "", TradeName = "", DefaultTaxRate = 14m });

        if (!await db.AuditRetentionSettings.AnyAsync(ct))
            db.AuditRetentionSettings.Add(new AuditRetentionSetting { Mode = "Days", Days = 365 });

        // A sale takes its stock from a warehouse, so a shop that has none cannot sell at all. A new installation
        // therefore always starts with the default warehouse; renaming it is a normal edit, losing it is not.
        if (!await db.Warehouses.AnyAsync(ct))
            db.Warehouses.Add(new Warehouse { Code = "MAIN", Name = "المخزن الرئيسي", IsDefault = true, CreatedBy = "setup" });

        await db.SaveChangesAsync(ct);
    }
}
