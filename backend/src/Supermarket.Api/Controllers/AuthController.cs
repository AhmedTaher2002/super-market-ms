using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Supermarket.Api.Security;
using Supermarket.Application.Abstractions;
using Supermarket.Domain.Constants;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;

namespace Supermarket.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController(SupermarketDb db, IPasswordHasher hasher, ITokenIssuer tokens, ICurrentUser me, IConfiguration cfg, ILogger<AuthController> log) : ControllerBase
{
    public record SetupRequest(string Username, string Password, string FullName, string? SetupToken);
    public record LoginRequest(string UsernameOrEmail, string Password);
    public record RefreshRequest(string RefreshToken);
    private record SessionResult(string AccessToken, DateTimeOffset AccessExpiresAt, string RefreshToken, object User, string[] Permissions);

    [HttpGet("setup/status")]
    [AllowAnonymous]
    public async Task<IActionResult> SetupStatus()
    {
        var hasSuperAdmin = await db.Users.IgnoreQueryFilters().AnyAsync(u => u.RoleCode == Roles.SuperAdmin);
        var hasOwner = await db.Users.IgnoreQueryFilters().AnyAsync(u => u.RoleCode == Roles.Owner);
        return Ok(new { needsSuperAdmin = !hasSuperAdmin, needsOwner = hasSuperAdmin && !hasOwner });
    }

    [HttpPost("setup")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Setup(SetupRequest req)
    {
        if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.RoleCode == Roles.SuperAdmin))
            return Problem(statusCode: 409, title: "تم الإعداد بالفعل", detail: "يوجد حساب Super Admin بالفعل.");

        var expected = cfg["Setup:Token"];
        if (!string.IsNullOrEmpty(expected) && req.SetupToken != expected)
            return Problem(statusCode: 403, title: "رمز الإعداد غير صحيح", detail: "تحقق من رمز الإعداد في إعدادات الخادم.");

        if (string.IsNullOrWhiteSpace(req.Username) || req.Password is null || req.Password.Length < 8)
            return Problem(statusCode: 400, title: "بيانات غير مكتملة", detail: "اسم المستخدم مطلوب، وكلمة المرور 8 أحرف على الأقل.");

        var (hash, salt, iterations) = hasher.Hash(req.Password);
        var user = new User
        {
            Username = req.Username.Trim(),
            FullName = string.IsNullOrWhiteSpace(req.FullName) ? "Super Admin" : req.FullName.Trim(),
            RoleCode = Roles.SuperAdmin,
            PasswordHash = hash,
            PasswordSalt = salt,
            Iterations = iterations,
            CreatedBy = "setup"
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var installation = new Installation { Name = "Supermarket", SuperAdminUserId = user.Id };
        db.Installations.Add(installation);
        db.LicenseEvents.Add(new LicenseEvent { Kind = "InstallationCreated", After = installation.PublicId.ToString(), ActorUserId = user.Id });
        await db.SaveChangesAsync();

        // Every new installation starts with the platform default catalogue. A failure here must never
        // block the first sign-in, so it is contained.
        try { await DefaultCatalogLoader.LoadAsync(db, "setup"); }
        catch (Exception ex) { log.LogError(ex, "Default catalogue could not be loaded during setup."); }

        return Ok(await SessionAsync(user));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(LoginRequest req)
    {
        var key = (req.UsernameOrEmail ?? "").Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == key || (u.Email != null && u.Email.ToLower() == key));
        if (user is null) return GenericFailure();

        // A locked account answers exactly like a wrong password. Saying "this account exists and is locked" is an
        // account-enumeration oracle; the lock still reaches the audit log for the owner.
        if (user.LockedUntil is { } until && until > DateTimeOffset.UtcNow)
        {
            log.LogWarning("Sign-in refused for a locked account: user {UserId}", user.Id);
            return GenericFailure();
        }

        if (!user.IsActive) return GenericFailure();

        if (!hasher.Verify(req.Password ?? "", user.PasswordHash, user.PasswordSalt, user.Iterations))
        {
            user.FailedAttempts++;
            if (user.FailedAttempts >= 5)
            {
                user.LockedUntil = DateTimeOffset.UtcNow.AddMinutes(5);
                user.FailedAttempts = 0;
            }
            await db.SaveChangesAsync();
            return GenericFailure();
        }

        user.FailedAttempts = 0;
        user.LockedUntil = null;
        user.LastLoginAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();
        return Ok(await SessionAsync(user));
    }

    /// <summary>The public demo entry signs in here: the account and its password live in the
    /// deployment's configuration (Demo:Session), so the page that calls this carries no credential.
    /// Answers 404 while the switch is off, so a deployment without a demo behaves as if it does not exist.</summary>
    [HttpPost("demo-session")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> DemoSession()
    {
        if (!string.Equals(cfg["Demo:Session:Enabled"], "true", StringComparison.OrdinalIgnoreCase))
            return NotFound();
        var username = cfg["Demo:Session:Username"];
        var password = cfg["Demo:Session:Password"];
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return NotFound();

        var key = username.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == key || (u.Email != null && u.Email.ToLower() == key));
        if (user is null || !user.IsActive || !hasher.Verify(password, user.PasswordHash, user.PasswordSalt, user.Iterations))
        {
            log.LogWarning("Demo session refused: the configured demo account could not sign in.");
            return Problem(statusCode: 503, title: "Demo session is unavailable.");
        }

        user.LastLoginAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();
        return Ok(await SessionAsync(user));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Refresh(RefreshRequest req)
    {
        var hash = tokens.HashToken(req.RefreshToken ?? "");
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash);
        if (stored is null) return GenericFailure();

        if (stored.RevokedAt is not null)
        {
            var family = await db.RefreshTokens.Where(t => t.FamilyId == stored.FamilyId && t.RevokedAt == null).ToListAsync();
            foreach (var t in family) t.RevokedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
            log.LogWarning("Refresh token reuse detected for user {UserId}", stored.UserId);
            return Problem(statusCode: 401, title: "الجلسة منتهية", detail: "أعد تسجيل الدخول.");
        }

        if (stored.ExpiresAt < DateTimeOffset.UtcNow) return GenericFailure();

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == stored.UserId);
        if (user is null || !user.IsActive) return GenericFailure();

        stored.RevokedAt = DateTimeOffset.UtcNow;
        var session = await SessionAsync(user, stored.FamilyId);
        stored.ReplacedByTokenHash = tokens.HashToken(session.RefreshToken);
        await db.SaveChangesAsync();
        return Ok(session);
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        if (me.UserId is { } id)
        {
            var open = await db.RefreshTokens.Where(t => t.UserId == id && t.RevokedAt == null).ToListAsync();
            foreach (var t in open) t.RevokedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        }
        return NoContent();
    }

    public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

    /// <summary>Change your own password. Other sessions are signed out; this one gets fresh tokens back.</summary>
    [HttpPost("change-password")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest req)
    {
        if (me.UserId is not { } id) return Unauthorized();
        if (string.IsNullOrWhiteSpace(req.NewPassword) || req.NewPassword.Length < 8)
            return Problem(statusCode: 400, title: "كلمة المرور قصيرة", detail: "كلمة المرور الجديدة يجب أن تكون ٨ أحرف على الأقل.");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return Unauthorized();

        if (!hasher.Verify(req.CurrentPassword ?? "", user.PasswordHash, user.PasswordSalt, user.Iterations))
            return Problem(statusCode: 400, title: "كلمة المرور الحالية غير صحيحة", detail: "تحقق من كلمة المرور الحالية وأعد المحاولة.");

        if (hasher.Verify(req.NewPassword, user.PasswordHash, user.PasswordSalt, user.Iterations))
            return Problem(statusCode: 400, title: "كلمة المرور الجديدة مطابقة للحالية", detail: "اختر كلمة مرور مختلفة.");

        var (hash, salt, iterations) = hasher.Hash(req.NewPassword);
        user.PasswordHash = hash;
        user.PasswordSalt = salt;
        user.Iterations = iterations;

        var open = await db.RefreshTokens.Where(t => t.UserId == id && t.RevokedAt == null).ToListAsync();
        foreach (var t in open) t.RevokedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();

        log.LogInformation("Password changed for user {UserId}", id);
        return Ok(await SessionAsync(user));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me()
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == me.UserId);
        if (user is null) return Unauthorized();
        var permissions = await EffectivePermissionsAsync(user);
        var hidden = await db.HiddenScreens.Where(h => (h.Scope == "User" && h.ScopeValue == user.Id.ToString()) || (h.Scope == "Role" && h.ScopeValue == user.RoleCode)).Select(h => h.ScreenKey).ToListAsync();
        var licence = await db.Licenses.FirstOrDefaultAsync();
        var activeUsers = await db.Users.CountAsync(u => u.IsActive);
        return Ok(new
        {
            user = new { user.Id, user.Username, user.Email, user.FullName, user.RoleCode, user.LastLoginAt },
            permissions,
            hiddenScreens = hidden,
            licence = new { seats = licence?.SeatCount ?? 0, activeUsers, canManage = me.IsSuperAdmin }
        });
    }

    private async Task<SessionResult> SessionAsync(User user, string? familyId = null)
    {
        var permissions = await EffectivePermissionsAsync(user);
        var access = tokens.CreateAccessToken(user, permissions, out var expiresAt);
        var refresh = tokens.CreateRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = tokens.HashToken(refresh),
            FamilyId = familyId ?? Guid.NewGuid().ToString("N"),
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(7),
            CreatedByIp = HttpContext.Connection.RemoteIpAddress?.ToString()
        });
        await db.SaveChangesAsync();
        return new SessionResult(access, expiresAt, refresh,
            new { user.Id, user.Username, user.FullName, user.RoleCode }, permissions);
    }

    private async Task<string[]> EffectivePermissionsAsync(User user)
    {
        if (user.RoleCode == Roles.SuperAdmin)
            return RoleDefaults.For(user.RoleCode).Distinct().OrderBy(x => x).ToArray();

        var ceiling = await db.PermissionCeilings.Select(c => c.PermissionKey).ToListAsync();
        var grants = await db.UserPermissions.Where(p => p.UserId == user.Id).Select(p => p.PermissionKey).ToListAsync();
        return RoleDefaults.For(user.RoleCode).Concat(grants).Where(ceiling.Contains).Distinct().OrderBy(x => x).ToArray();
    }

    /// <summary>One answer for every credential failure: wrong password, unknown user, inactive account, locked
    /// account. 401, because the caller is not authenticated, and never a message that tells the cases apart.</summary>
    private IActionResult GenericFailure() =>
        Problem(statusCode: 401, title: "تعذر تسجيل الدخول", detail: "تحقق من بيانات الدخول.");
}
