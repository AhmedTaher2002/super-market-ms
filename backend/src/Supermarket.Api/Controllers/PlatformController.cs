using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Abstractions;
using Supermarket.Application.Security;
using Supermarket.Domain.Constants;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;

namespace Supermarket.Api.Controllers;

/// <summary>Super Admin only: the vendor above the business. Seats, permission ceiling, the Owner account.</summary>
[ApiController]
[Route("api/v1/platform")]
[Authorize(Policy = "SuperAdmin")]
public class PlatformController(SupermarketDb db, IPasswordHasher hasher, ICurrentUser me) : ControllerBase
{
    public record LicenseRequest(int SeatCount, string? Note);
    public record CeilingRequest(string[] Keys);
    public record OwnerRequest(string Username, string Password, string FullName, string? Email);

    [HttpGet("license")]
    public async Task<IActionResult> GetLicense()
    {
        var licence = await db.Licenses.FirstOrDefaultAsync();
        var active = await db.Users.IgnoreQueryFilters().CountAsync(u => u.IsActive && !u.IsDeleted);
        var events = await db.LicenseEvents.OrderByDescending(e => e.Id).Take(20).ToListAsync();
        return Ok(new { seats = licence?.SeatCount ?? 0, activeUsers = active, note = licence?.Note, updatedAt = licence?.UpdatedAt, events });
    }

    [HttpPut("license")]
    public async Task<IActionResult> SetLicense(LicenseRequest req)
    {
        if (req.SeatCount < 1 || req.SeatCount > 10000)
            return Problem(statusCode: 400, title: "عدد غير صالح", detail: "عدد المقاعد بين 1 و10000.");

        var active = await db.Users.IgnoreQueryFilters().CountAsync(u => u.IsActive && !u.IsDeleted);
        if (req.SeatCount < active)
        {
            var over = await db.Users.IgnoreQueryFilters().Where(u => u.IsActive && !u.IsDeleted).OrderByDescending(u => u.CreatedAt).Select(u => u.Username).Take(active - req.SeatCount).ToListAsync();
            return Problem(statusCode: 409, title: "العدد أقل من المستخدمين النشطين",
                detail: $"المستخدمون النشطون {active}. أوقف {active - req.SeatCount} حساباً أولاً: {string.Join(", ", over)}");
        }

        var licence = await db.Licenses.FirstOrDefaultAsync();
        var before = licence?.SeatCount.ToString();
        if (licence is null) { licence = new License(); db.Licenses.Add(licence); }
        licence.SeatCount = req.SeatCount;
        licence.Note = req.Note;
        licence.UpdatedByUserId = me.UserId;
        licence.UpdatedAt = DateTimeOffset.UtcNow;
        db.LicenseEvents.Add(new LicenseEvent { Kind = "SeatsChanged", Before = before, After = req.SeatCount.ToString(), ActorUserId = me.UserId, Note = req.Note });
        await db.SaveChangesAsync();
        return Ok(new { seats = licence.SeatCount });
    }

    [HttpGet("permission-ceiling")]
    public async Task<IActionResult> GetCeiling()
    {
        var allowed = await db.PermissionCeilings.Select(c => c.PermissionKey).ToListAsync();
        var catalogue = PermissionCatalog.All.Select(p => new { p.Key, p.Area, p.LabelAr, allowed = allowed.Contains(p.Key) });
        return Ok(new { allowed, catalogue });
    }

    [HttpPut("permission-ceiling")]
    public async Task<IActionResult> SetCeiling(CeilingRequest req)
    {
        var keys = req.Keys.Where(PermissionCatalog.Keys.Contains).Distinct().ToArray();
        var current = await db.PermissionCeilings.ToListAsync();
        db.PermissionCeilings.RemoveRange(current);
        db.PermissionCeilings.AddRange(keys.Select(k => new PermissionCeiling { PermissionKey = k }));
        db.LicenseEvents.Add(new LicenseEvent { Kind = "CeilingChanged", Before = current.Count.ToString(), After = keys.Length.ToString(), ActorUserId = me.UserId });
        await db.SaveChangesAsync();
        return Ok(new { allowed = keys });
    }

    [HttpPost("owner")]
    public async Task<IActionResult> CreateOwner(OwnerRequest req)
    {
        if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.RoleCode == Roles.Owner))
            return Problem(statusCode: 409, title: "يوجد مالك بالفعل", detail: "لا يمكن إنشاء أكثر من مالك واحد.");

        var licence = await db.Licenses.FirstOrDefaultAsync();
        var active = await db.Users.IgnoreQueryFilters().CountAsync(u => u.IsActive && !u.IsDeleted);
        if (licence is not null && active >= licence.SeatCount)
            return Problem(statusCode: 409, title: "لا توجد مقاعد متاحة", detail: $"المقاعد {licence.SeatCount} والمستخدمون النشطون {active}. ارفع عدد المقاعد أو أوقف حساباً.");

        if (string.IsNullOrWhiteSpace(req.Username) || req.Password is null || req.Password.Length < 8)
            return Problem(statusCode: 400, title: "بيانات غير مكتملة", detail: "اسم المستخدم مطلوب، وكلمة المرور 8 أحرف على الأقل.");

        var (hash, salt, iterations) = hasher.Hash(req.Password);
        var owner = new User
        {
            Username = req.Username.Trim(),
            Email = req.Email?.Trim(),
            FullName = req.FullName?.Trim() ?? "Owner",
            RoleCode = Roles.Owner,
            PasswordHash = hash,
            PasswordSalt = salt,
            Iterations = iterations,
            CreatedBy = me.Username
        };
        db.Users.Add(owner);
        await db.SaveChangesAsync();
        db.LicenseEvents.Add(new LicenseEvent { Kind = "OwnerCreated", After = owner.Username, ActorUserId = me.UserId });
        await db.SaveChangesAsync();
        return Ok(new { owner.Id, owner.Username, owner.FullName, owner.RoleCode });
    }

    [HttpGet("settings")]
    public async Task<IActionResult> Settings()
    {
        var installation = await db.Installations.FirstOrDefaultAsync();
        var business = await db.BusinessSettings.FirstOrDefaultAsync();
        return Ok(new
        {
            installation = installation is null ? null : new { installation.PublicId, installation.Name, installation.CreatedAt },
            business
        });
    }
}
