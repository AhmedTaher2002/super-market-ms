using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Search;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;

namespace Supermarket.Api.Controllers;

/// <summary>
/// Temporary, token-guarded seeding of the throwaway demo database so barcode latency can be measured
/// from inside the host (the demo database only accepts connections from this datacenter).
/// Disabled whenever Seed:Token is empty.
/// </summary>
[ApiController]
[Route("api/v1/admin")]
[AllowAnonymous]
public class SeedDemoController(IConfiguration cfg, IWebHostEnvironment env) : ControllerBase
{
    /// <summary>These endpoints exist to measure a throwaway demo database and to reset it. They are not part of the
    /// product: they answer only on the development path, and only when a token is configured for them.</summary>
    private bool Disabled(out string? expected)
    {
        expected = cfg["Seed:Token"];
        return !env.IsDevelopment() || string.IsNullOrWhiteSpace(expected);
    }

    /// <summary>Compares in constant time: a token that is checked byte by byte leaks its prefix in the timing.</summary>
    private static bool TokenMatches(string expected, string? provided) =>
        provided is not null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(expected));

    /// <summary>Clears the installation so first-run setup is open again. Token-guarded, same switch as seeding.</summary>
    [HttpPost("reset-setup")]
    public async Task<IActionResult> ResetSetup([FromHeader(Name = "X-Seed-Token")] string? token)
    {
        if (Disabled(out var expected) || !TokenMatches(expected!, token)) return NotFound();

        var connection = cfg.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connection)) return Problem(statusCode: 500, title: "Connection string missing");
        var options = new DbContextOptionsBuilder<SupermarketDb>()
            .UseSqlServer(connection, o => o.CommandTimeout(120)).Options;
        await using var db = new SupermarketDb(options) { CurrentActor = "reset-setup", CurrentRole = "Owner" };

        var before = new
        {
            users = await db.Users.CountAsync(),
            installations = await db.Installations.CountAsync(),
            licenceEvents = await db.LicenseEvents.CountAsync(),
            auditLogs = await db.AuditLogs.CountAsync(),
            refreshTokens = await db.RefreshTokens.CountAsync()
        };

        await db.Database.ExecuteSqlRawAsync("DELETE FROM RefreshTokens");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM AuditLogs");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM LicenseEvents");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM Installations");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM Users");

        var after = new
        {
            users = await db.Users.CountAsync(),
            installations = await db.Installations.CountAsync(),
            licenceEvents = await db.LicenseEvents.CountAsync(),
            auditLogs = await db.AuditLogs.CountAsync(),
            refreshTokens = await db.RefreshTokens.CountAsync()
        };
        return Ok(new { before, after });
    }

    [HttpPost("seed-demo")]
    public async Task<IActionResult> Seed([FromHeader(Name = "X-Seed-Token")] string? token, [FromQuery] int count = 50000, [FromQuery] int lookups = 1000)
    {
        if (Disabled(out var expected) || !TokenMatches(expected!, token)) return NotFound();
        var connection = cfg.GetConnectionString("Demo");
        if (string.IsNullOrWhiteSpace(connection))
            return Problem(statusCode: 500, title: "Demo connection string missing");

        var options = new DbContextOptionsBuilder<SupermarketDb>()
            .UseSqlServer(connection, o => o.CommandTimeout(180)).Options;
        await using var db = new SupermarketDb(options) { CurrentActor = "seed-demo", CurrentRole = "Owner" };

        if (!await db.Database.CanConnectAsync())
            return Problem(statusCode: 503, title: "Demo database unreachable");

        var migrate = Stopwatch.StartNew();
        await db.Database.MigrateAsync();
        migrate.Stop();

        var existing = await db.Products.CountAsync();
        if (existing > 0)
            return Conflict(new { message = "Demo database already seeded", products = existing });

        var categories = new[] { "بقالة", "ألبان", "مخبوزات", "مشروبات", "منظفات", "مجمدات", "لحوم", "خضار وفاكهة" };
        var names = new[]
        {
            "أرز مصري", "سكر ناعم", "شاي عالي الجودة", "لبن كامل الدسم", "جبنة بيضاء", "خبز توست", "مكرونة", "زيت ذرة",
            "مياه معدنية", "عصير برتقال", "صابون غسيل", "منظف أرضيات", "بسكويت", "شيبسي", "تونة", "فول مدمس",
            "صلصة طماطم", "دقيق فاخر", "زبدة", "عسل نحل", "قهوة سادة", "حلاوة طحينية", "مخلل", "عدس",
            "فاصوليا", "لوبيا", "حمص", "شعرية", "نسكافيه", "كاكاو", "جيلاتين", "كسترد"
        };
        var units = new[] { "piece", "kg", "gram", "liter", "pack" };

        var cats = categories.Select(c => new Category { Name = c, NameNormalized = ArabicText.Normalize(c) }).ToList();
        db.Categories.AddRange(cats);
        await db.SaveChangesAsync();

        var random = new Random(20261208);
        var insert = Stopwatch.StartNew();
        var barcodeSeq = 6220000000000L;
        var inserted = 0;
        while (inserted < count)
        {
            var take = Math.Min(2000, count - inserted);
            var batch = new List<Product>(take);
            for (var i = 0; i < take; i++)
            {
                var index = inserted + i;
                var name = $"{names[random.Next(names.Length)]} {random.Next(1, 60)}";
                batch.Add(new Product
                {
                    Sku = $"DEMO-{index + 1:D6}",
                    Name = name,
                    SearchNameNormalized = ArabicText.Normalize(name),
                    CategoryId = cats[random.Next(cats.Count)].Id,
                    Unit = units[random.Next(units.Length)],
                    BasePrice = Math.Round((decimal)(random.NextDouble() * 200 + 5), 2),
                    Cost = Math.Round((decimal)(random.NextDouble() * 150 + 3), 2),
                    IsWeighed = random.Next(10) == 0,
                    CreatedBy = "seed-demo"
                });
            }
            db.Products.AddRange(batch);
            await db.SaveChangesAsync();
            db.ProductBarcodes.AddRange(batch.Select(p => new ProductBarcode
            {
                ProductId = p.Id, Value = (barcodeSeq++).ToString(), Unit = p.Unit, QuantityInUnit = 1m
            }));
            await db.SaveChangesAsync();
            inserted += take;
            db.ChangeTracker.Clear();
        }
        insert.Stop();

        var codes = await db.ProductBarcodes.AsNoTracking().OrderBy(b => b.Id).Skip(100).Take(lookups).Select(b => b.Value).ToListAsync();
        try { await db.Database.ExecuteSqlRawAsync("DBCC DROPCLEANBUFFERS"); }
        catch (Exception ex) { Console.WriteLine($"buffer drop skipped: {ex.GetType().Name}"); }

        var timings = new List<double>(codes.Count);
        var lookupSw = Stopwatch.StartNew();
        foreach (var code in codes)
        {
            var t = Stopwatch.StartNew();
            var hit = await db.ProductBarcodes.AsNoTracking()
                .Join(db.Products.AsNoTracking(), b => b.ProductId, p => p.Id, (b, p) => new { b.Value, p.Name, p.BasePrice })
                .FirstOrDefaultAsync(x => x.Value == code);
            t.Stop();
            if (hit is null) continue;
            timings.Add(t.Elapsed.TotalMilliseconds);
        }
        lookupSw.Stop();
        timings.Sort();
        double Pct(double p) => timings.Count == 0 ? 0 : timings[(int)Math.Min(timings.Count - 1, Math.Floor(p * timings.Count))];

        return Ok(new
        {
            products = await db.Products.CountAsync(),
            barcodes = await db.ProductBarcodes.CountAsync(),
            migrationSeconds = Math.Round(migrate.Elapsed.TotalSeconds, 1),
            insertSeconds = Math.Round(insert.Elapsed.TotalSeconds, 1),
            lookups = timings.Count,
            totalLookupSeconds = Math.Round(lookupSw.Elapsed.TotalSeconds, 2),
            medianMs = Math.Round(Pct(0.50), 2),
            p95Ms = Math.Round(Pct(0.95), 2),
            p99Ms = Math.Round(Pct(0.99), 2),
            maxMs = Math.Round(timings.Count == 0 ? 0 : timings[^1], 2),
            meanMs = Math.Round(timings.Count == 0 ? 0 : timings.Average(), 2)
        });
    }
}
