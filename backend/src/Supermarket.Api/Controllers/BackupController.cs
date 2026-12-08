using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Abstractions;
using Supermarket.Infrastructure.Persistence;

namespace Supermarket.Api.Controllers;

[ApiController]
[Route("api/v1/backups")]
[Authorize(Policy = "OwnerOrAbove")]
public class BackupController(SupermarketDb db, IBackupService backups, ICurrentUser me) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List()
    {
        var rows = await db.BackupRecords.AsNoTracking().OrderByDescending(b => b.Id).Take(100)
            .Select(b => new { b.Id, b.PublicId, b.Type, b.Mode, b.SizeBytes, b.Status, b.ErrorMessage, b.FileName, b.CreatedAt })
            .ToListAsync();
        var retention = await db.AuditRetentionSettings.AsNoTracking().FirstOrDefaultAsync();
        return Ok(new { backups = rows, retention });
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromQuery] string type = "Manual")
    {
        var record = await backups.CreateAsync(me.UserId, type, HttpContext.RequestAborted);
        return Ok(new { record.Id, record.Status, record.SizeBytes, record.FileName, record.CreatedAt, record.ErrorMessage });
    }

    [HttpPost("verify")]
    public async Task<IActionResult> Verify() => Ok(new { result = await backups.VerifyAsync() });

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var record = await db.BackupRecords.FirstOrDefaultAsync(b => b.Id == id);
        if (record is null) return NotFound();
        db.BackupRecords.Remove(record);
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPut("retention")]
    public async Task<IActionResult> SetRetention([FromBody] RetentionRequest req)
    {
        var setting = await db.AuditRetentionSettings.FirstOrDefaultAsync();
        if (setting is null) { setting = new Domain.Entities.AuditRetentionSetting(); db.AuditRetentionSettings.Add(setting); }
        setting.Mode = req.Mode == "Forever" ? "Forever" : "Days";
        setting.Days = Math.Clamp(req.Days, 1, 3650);
        await db.SaveChangesAsync();
        return Ok(new { setting.Mode, setting.Days });
    }

    public record RetentionRequest(string Mode, int Days);
}
