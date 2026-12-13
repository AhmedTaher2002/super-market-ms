using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Abstractions;
using Supermarket.Infrastructure.Persistence;

namespace Supermarket.Api.Controllers;

/// <summary>Read-only audit trail plus a chain integrity check. Nobody can edit or delete audit rows through the API.</summary>
[ApiController]
[Route("api/v1/audit")]
[Authorize(Policy = "Staff")]
public class AuditController(SupermarketDb db, ICurrentUser me) : ControllerBase
{
    /// <summary>The activity log names who did what, so reading it is a permission of its own.</summary>
    private bool Can(string permission) => me.IsSuperAdmin || me.IsOwner || me.Permissions.Contains(permission);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] string? user, [FromQuery] string? action, [FromQuery] string? entity, [FromQuery] int page = 1, [FromQuery] int size = 50)
    {
        if (!Can("admin.audit")) return Problem(statusCode: 403, title: "لا تملك صلاحية عرض سجل النشاط");
        size = Math.Clamp(size, 1, 200);
        var q = db.AuditLogs.AsNoTracking().AsQueryable();
        if (from is { } f) q = q.Where(a => a.CreatedAt >= f);
        if (to is { } t) q = q.Where(a => a.CreatedAt <= t);
        if (!string.IsNullOrWhiteSpace(user)) q = q.Where(a => a.Username != null && a.Username.Contains(user));
        if (!string.IsNullOrWhiteSpace(action)) q = q.Where(a => a.Action == action);
        if (!string.IsNullOrWhiteSpace(entity)) q = q.Where(a => a.EntityType == entity);
        var total = await q.CountAsync();
        var rows = await q.OrderByDescending(a => a.Id).Skip((Math.Max(page, 1) - 1) * size).Take(size)
            .Select(a => new { a.Id, a.CreatedAt, a.Username, a.RoleCode, a.Action, a.EntityType, a.EntityId, a.Summary, a.CorrelationId })
            .ToListAsync();
        return Ok(new { total, page, size, rows });
    }

    [HttpGet("verify")]
    public async Task<IActionResult> Verify()
    {
        if (!Can("admin.audit")) return Problem(statusCode: 403, title: "لا تملك صلاحية عرض سجل النشاط");
        var rows = await db.AuditLogs.AsNoTracking().OrderBy(a => a.Id).ToListAsync();
        var prev = "genesis";
        var checkedCount = 0;
        foreach (var row in rows)
        {
            var payload = $"{prev}|{row.UserId}|{row.Action}|{row.EntityType}|{row.EntityId}|{row.Summary}|{row.DetailsJson}|{row.CreatedAt:O}";
            var expected = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
            if (row.PrevHash != prev || row.Hash != expected)
                return Ok(new { ok = false, brokenAtId = row.Id, checkedCount, total = rows.Count });
            prev = row.Hash;
            checkedCount++;
        }
        return Ok(new { ok = true, checkedCount, total = rows.Count, head = prev });
    }
}
