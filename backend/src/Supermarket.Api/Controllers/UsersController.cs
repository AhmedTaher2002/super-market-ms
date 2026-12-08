using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Abstractions;
using Supermarket.Domain.Constants;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;

namespace Supermarket.Api.Controllers;

/// <summary>Owner/Administrator staff management. Seats are counted against active users; the ceiling caps every grant.</summary>
[ApiController]
[Route("api/v1/users")]
[Authorize(Policy = "OwnerOrAbove")]
public class UsersController(SupermarketDb db, IPasswordHasher hasher, ICurrentUser me) : ControllerBase
{
    public record CreateUserRequest(string Username, string Password, string FullName, string RoleCode, string? Email);
    public record UpdateUserRequest(string FullName, string? Email, bool IsActive, string? RoleCode);
    public record PermissionsRequest(string[] Keys);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? q)
    {
        var query = db.Users.AsNoTracking().Where(u => u.RoleCode != Roles.SuperAdmin);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(u => u.Username.Contains(q) || u.FullName.Contains(q) || (u.Email != null && u.Email.Contains(q)));
        var users = await query.OrderBy(u => u.FullName).Select(u => new { u.Id, u.Username, u.Email, u.FullName, u.RoleCode, u.IsActive, u.LastLoginAt, u.CreatedAt }).ToListAsync();
        var licence = await db.Licenses.FirstOrDefaultAsync();
        var active = await db.Users.CountAsync(u => u.IsActive);
        return Ok(new { users, seats = licence?.SeatCount ?? 0, activeUsers = active });
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateUserRequest req)
    {
        var role = req.RoleCode?.Trim() ?? "";
        if (!Roles.Business.Contains(role) || role == Roles.Owner)
            return Problem(statusCode: 400, title: "دور غير صالح", detail: "اختر دوراً من أدوار المنشأة، والمالك يُنشأ من حساب المزوّد.");

        if (string.IsNullOrWhiteSpace(req.Username) || req.Password is null || req.Password.Length < 8)
            return Problem(statusCode: 400, title: "بيانات غير مكتملة", detail: "اسم المستخدم مطلوب، وكلمة المرور 8 أحرف على الأقل.");

        var licence = await db.Licenses.FirstOrDefaultAsync();
        var active = await db.Users.CountAsync(u => u.IsActive);
        if (licence is not null && active >= licence.SeatCount)
            return Problem(statusCode: 409, title: "لا توجد مقاعد متاحة",
                detail: $"المقاعد المتاحة {licence.SeatCount} والمستخدمون النشطون {active}. اطلب زيادة المقاعد من المزوّد أو أوقف حساباً.");

        if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.Username.ToLower() == req.Username.Trim().ToLower()))
            return Problem(statusCode: 409, title: "اسم المستخدم مستخدم بالفعل", detail: "اختر اسم مستخدم آخر.");

        var (hash, salt, iterations) = hasher.Hash(req.Password);
        var user = new User
        {
            Username = req.Username.Trim(),
            Email = string.IsNullOrWhiteSpace(req.Email) ? null : req.Email.Trim(),
            FullName = string.IsNullOrWhiteSpace(req.FullName) ? req.Username.Trim() : req.FullName.Trim(),
            RoleCode = role,
            PasswordHash = hash,
            PasswordSalt = salt,
            Iterations = iterations,
            CreatedBy = me.Username
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return Ok(new { user.Id, user.Username, user.FullName, user.RoleCode, user.IsActive });
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateUserRequest req)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return NotFound();
        if (user.RoleCode is Roles.SuperAdmin or Roles.Owner)
            return Problem(statusCode: 403, title: "غير مسموح", detail: "لا يمكن تعديل حساب المزوّد أو المالك من هنا.");

        if (!string.IsNullOrWhiteSpace(req.RoleCode) && req.RoleCode != user.RoleCode)
        {
            if (!Roles.Business.Contains(req.RoleCode) || req.RoleCode == Roles.Owner)
                return Problem(statusCode: 400, title: "دور غير صالح", detail: "اختر دوراً من أدوار المنشأة.");
            user.RoleCode = req.RoleCode;
        }

        if (req.IsActive && !user.IsActive)
        {
            var licence = await db.Licenses.FirstOrDefaultAsync();
            var active = await db.Users.CountAsync(u => u.IsActive);
            if (licence is not null && active >= licence.SeatCount)
                return Problem(statusCode: 409, title: "لا توجد مقاعد متاحة", detail: $"المقاعد {licence.SeatCount} والمستخدمون النشطون {active}.");
        }

        user.FullName = string.IsNullOrWhiteSpace(req.FullName) ? user.FullName : req.FullName.Trim();
        user.Email = string.IsNullOrWhiteSpace(req.Email) ? null : req.Email.Trim();
        user.IsActive = req.IsActive;
        if (!user.IsActive)
        {
            var open = await db.RefreshTokens.Where(t => t.UserId == user.Id && t.RevokedAt == null).ToListAsync();
            foreach (var t in open) t.RevokedAt = DateTimeOffset.UtcNow;
        }
        await db.SaveChangesAsync();
        return Ok(new { user.Id, user.Username, user.FullName, user.RoleCode, user.IsActive });
    }

    [HttpGet("{id:int}/permissions")]
    public async Task<IActionResult> GetPermissions(int id)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return NotFound();
        var ceiling = await db.PermissionCeilings.Select(c => c.PermissionKey).ToListAsync();
        var granted = await db.UserPermissions.Where(p => p.UserId == id).Select(p => p.PermissionKey).ToListAsync();
        var effective = user.RoleCode == Roles.SuperAdmin
            ? Supermarket.Api.Security.RoleDefaults.For(user.RoleCode)
            : Supermarket.Api.Security.RoleDefaults.For(user.RoleCode).Concat(granted).Where(ceiling.Contains).ToArray();
        return Ok(new { userId = id, roleCode = user.RoleCode, granted, effective, ceiling });
    }

    [HttpPut("{id:int}/permissions")]
    public async Task<IActionResult> SetPermissions(int id, PermissionsRequest req)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return NotFound();
        if (user.RoleCode == Roles.SuperAdmin)
            return Problem(statusCode: 403, title: "غير مسموح", detail: "صلاحيات حساب المزوّد لا تُعدّل من هنا.");

        var ceiling = await db.PermissionCeilings.Select(c => c.PermissionKey).ToListAsync();
        var mine = me.Permissions;
        var requested = req.Keys.Distinct().ToArray();
        var outsideCeiling = requested.Where(k => !ceiling.Contains(k)).ToArray();
        if (outsideCeiling.Length > 0)
            return Problem(statusCode: 403, title: "خارج حدود الصلاحيات المسموحة",
                detail: $"هذه الصلاحيات غير مشمولة في حدود الحساب: {string.Join(", ", outsideCeiling)}");
        var notMine = requested.Where(k => !mine.Contains(k)).ToArray();
        if (notMine.Length > 0 && !me.IsOwner)
            return Problem(statusCode: 403, title: "غير مسموح", detail: $"لا يمكنك منح صلاحية لا تملكها: {string.Join(", ", notMine)}");

        var existing = await db.UserPermissions.Where(p => p.UserId == id).ToListAsync();
        db.UserPermissions.RemoveRange(existing.Where(p => !requested.Contains(p.PermissionKey)));
        var keep = existing.Select(p => p.PermissionKey).ToHashSet();
        db.UserPermissions.AddRange(requested.Where(k => !keep.Contains(k)).Select(k => new UserPermission { UserId = id, PermissionKey = k, GrantedByUserId = me.UserId }));
        await db.SaveChangesAsync();
        return Ok(new { userId = id, granted = requested });
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Deactivate(int id)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return NotFound();
        if (user.RoleCode is Roles.SuperAdmin or Roles.Owner)
            return Problem(statusCode: 403, title: "غير مسموح", detail: "لا يمكن إيقاف حساب المزوّد أو المالك.");
        user.IsActive = false;
        var open = await db.RefreshTokens.Where(t => t.UserId == id && t.RevokedAt == null).ToListAsync();
        foreach (var t in open) t.RevokedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();
        return NoContent();
    }
}
