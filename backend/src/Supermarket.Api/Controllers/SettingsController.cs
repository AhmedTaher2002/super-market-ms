using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Supermarket.Infrastructure.Persistence;

namespace Supermarket.Api.Controllers;

/// <summary>Business identity and operating defaults. Owner only: these are the supermarket's own numbers.</summary>
[ApiController]
[Route("api/v1/settings")]
[Authorize(Policy = "OwnerOrAbove")]
public class SettingsController(SupermarketDb db) : ControllerBase
{
    public record SettingsRequest(string LegalName, string TradeName, string Currency, decimal DefaultTaxRate,
        bool AllowNegativeStock, bool ShadowModeEnabled, string DefaultLanguage);

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var s = await db.BusinessSettings.AsNoTracking().FirstOrDefaultAsync();
        var installation = await db.Installations.AsNoTracking().FirstOrDefaultAsync();
        return Ok(new { settings = s, installation = installation is null ? null : new { installation.PublicId, installation.Name, installation.CreatedAt } });
    }

    [HttpPut]
    public async Task<IActionResult> Put(SettingsRequest req)
    {
        var s = await db.BusinessSettings.FirstOrDefaultAsync();
        if (s is null) { s = new Domain.Entities.BusinessSetting(); db.BusinessSettings.Add(s); }
        s.LegalName = req.LegalName?.Trim() ?? "";
        s.TradeName = req.TradeName?.Trim() ?? "";
        s.Currency = string.IsNullOrWhiteSpace(req.Currency) ? "EGP" : req.Currency.Trim().ToUpperInvariant();
        s.DefaultTaxRate = req.DefaultTaxRate is < 0 or > 100 ? 14m : req.DefaultTaxRate;
        s.AllowNegativeStock = req.AllowNegativeStock;
        s.ShadowModeEnabled = req.ShadowModeEnabled;
        s.DefaultLanguage = req.DefaultLanguage == "en" ? "en" : "ar";
        await db.SaveChangesAsync();
        return Ok(s);
    }
}
