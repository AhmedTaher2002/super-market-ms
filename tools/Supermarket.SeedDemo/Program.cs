using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;

// Seeds a throwaway demo catalog into an existing database and measures barcode lookup latency.
// Usage: dotnet run -- "<connection string>" [productCount] [lookups]
// It refuses to run if products already exist, so it can never pile a second catalog on top of a real one.

var connection = args.Length > 0 ? args[0] : Environment.GetEnvironmentVariable("SEED_CONNECTION") ?? "";
if (string.IsNullOrWhiteSpace(connection))
{
    Console.Error.WriteLine("No connection string. Pass it as the first argument or set SEED_CONNECTION.");
    return 2;
}
var productCount = args.Length > 1 ? int.Parse(args[1]) : 50000;
var lookups = args.Length > 2 ? int.Parse(args[2]) : 1000;

var options = new DbContextOptionsBuilder<SupermarketDb>()
    .UseSqlServer(connection, o => o.CommandTimeout(180))
    .Options;

await using var db = new SupermarketDb(options);
db.CurrentActor = "seed-demo";
db.CurrentRole = "SupermarketOwner";

if (!await db.Database.CanConnectAsync())
{
    Console.Error.WriteLine("Cannot reach the database.");
    return 3;
}

var existing = await db.Products.CountAsync();
if (existing > 0)
{
    Console.Error.WriteLine($"Refusing to seed: {existing} products already exist in this database.");
    return 4;
}

var categories = new[] { "بقالة", "ألبان", "مخبوزات", "مشروبات", "منظفات", "مجمدات", "لحوم", "خضار وفاكهة" };
var names = new[]
{
    "أرز مصري", "سكر ناعم", "شاي عالي الجودة", "لبن كامل الدسم", "جبنة بيضاء", "خبز توست", "مكرونة", "زيت ذرة",
    "مياه معدنية", "عصير برتقال", "صابون غسيل", "منظف أرضيات", "بسكويت", "شيبسي", "تونة", "فول مدمس",
    "صلصة طماطم", "دقيق فاخر", "زبدة", "عسل نحل", "قهوة سادة", "حلاوة طحينية", "مخلل", "عدس",
    "فاصوليا", "لوبيا", "حمص", "شعرية", "نسكافيه", "كاكاو", "جيلاتين", "كسترد"
};
var units = new[] { "piece", "kg", "gram", "liter", "pack" };

var random = new Random(20261208);
var categoriesToAdd = categories.Select(c => new Category { Name = c, NameNormalized = Supermarket.Application.Search.ArabicText.Normalize(c) }).ToList();
db.Categories.AddRange(categoriesToAdd);
await db.SaveChangesAsync();

Console.WriteLine($"Seeding {productCount} products into {categories.Length} categories...");
var sw = Stopwatch.StartNew();
const int batchSize = 2000;
var barcodeSeq = 6220000000000L;
var inserted = 0;

while (inserted < productCount)
{
    var take = Math.Min(batchSize, productCount - inserted);
    var batch = new List<Product>(take);
    for (var i = 0; i < take; i++)
    {
        var index = inserted + i;
        var name = $"{names[random.Next(names.Length)]} {random.Next(1, 60)}";
        batch.Add(new Product
        {
            Sku = $"DEMO-{index + 1:D6}",
            Name = name,
            SearchNameNormalized = Supermarket.Application.Search.ArabicText.Normalize(name),
            CategoryId = categoriesToAdd[random.Next(categoriesToAdd.Count)].Id,
            Unit = units[random.Next(units.Length)],
            BasePrice = Math.Round((decimal)(random.NextDouble() * 200 + 5), 2),
            Cost = Math.Round((decimal)(random.NextDouble() * 150 + 3), 2),
            IsWeighed = random.Next(10) == 0,
            CreatedBy = "seed-demo"
        });
    }
    db.Products.AddRange(batch);
    await db.SaveChangesAsync();

    var barcodes = batch.Select((p, i) => new ProductBarcode
    {
        ProductId = p.Id,
        Value = (barcodeSeq++).ToString(),
        Unit = p.Unit,
        QuantityInUnit = 1m
    }).ToList();
    db.ProductBarcodes.AddRange(barcodes);
    await db.SaveChangesAsync();

    inserted += take;
    Console.Write($"\r  {inserted}/{productCount}");
}
db.ChangeTracker.Clear();
Console.WriteLine($"\nInserted in {sw.Elapsed.TotalSeconds:0.0}s.");

var codes = await db.ProductBarcodes.AsNoTracking().OrderBy(b => b.Id).Skip(100).Take(lookups).Select(b => b.Value).ToListAsync();
await db.Database.ExecuteSqlRawAsync("DBCC DROPCLEANBUFFERS");
var timings = new List<double>(codes.Count);
var lookupSw = Stopwatch.StartNew();
foreach (var code in codes)
{
    var t = Stopwatch.StartNew();
    var hit = await db.ProductBarcodes.AsNoTracking()
        .Join(db.Products.AsNoTracking(), b => b.ProductId, p => p.Id, (b, p) => new { b.Value, p.Name })
        .FirstOrDefaultAsync(x => x.Value == code);
    t.Stop();
    if (hit is null) Console.Error.WriteLine($"missing {code}");
    timings.Add(t.Elapsed.TotalMilliseconds);
}
lookupSw.Stop();

timings.Sort();
double Pct(double p) => timings.Count == 0 ? 0 : timings[(int)Math.Min(timings.Count - 1, Math.Floor(p * timings.Count))];
Console.WriteLine($"Barcode lookups: {timings.Count} over {lookupSw.Elapsed.TotalSeconds:0.0}s");
Console.WriteLine($"  median {Pct(0.50):0.00} ms · p95 {Pct(0.95):0.00} ms · p99 {Pct(0.99):0.00} ms · max {timings[^1]:0.00} ms");
Console.WriteLine($"  products now in database: {await db.Products.CountAsync()}, barcodes: {await db.ProductBarcodes.CountAsync()}");
return 0;
