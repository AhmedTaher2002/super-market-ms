using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Search;
using Supermarket.Domain.Entities;

namespace Supermarket.Infrastructure.Persistence;

/// <summary>
/// The platform default catalogue: the Egyptian everyday grocery, household and personal-care
/// items every new installation starts with. It runs once, while setup creates the first account,
/// and never touches an installation that already has products.
/// Barcodes come from Open Food Facts (ODbL) and Egyptian retailer listings. Prices are demo values:
/// no real shelf price can be sourced for a default catalogue, so each item gets a plausible Egyptian
/// pound cost inside its category's band, with a sell price above it. They are deterministic, so the
/// same catalogue always prices the same way, and a shop that loads it gets a till it can actually use.
/// </summary>
public static class DefaultCatalogLoader
{
    public const string ResourceName = "Supermarket.Infrastructure.DefaultCatalog.default-catalog.json";

    /// <summary>Every SKU the platform catalogue ships with starts with this, so a loaded catalogue is recognisable.</summary>
    public const string Prefix = "SM-";

    private sealed class CatalogFile
    {
        public string? Licence { get; set; }
        public List<CategoryRow> Categories { get; set; } = new();
        public List<ProductRow> Products { get; set; } = new();
    }

    private sealed class CategoryRow
    {
        public string Key { get; set; } = "";
        public string Name { get; set; } = "";
    }

    private sealed class ProductRow
    {
        public string Sku { get; set; } = "";
        public string Name { get; set; } = "";
        public string? NameAr { get; set; }
        public string? Brand { get; set; }
        public string Category { get; set; } = "";
        public string Unit { get; set; } = "piece";
        public decimal Qty { get; set; } = 1m;
        public int Core { get; set; }
        public string Barcode { get; set; } = "";
    }

    public readonly record struct Result(int Categories, int Added, int Skipped, int Barcodes);

    /// <summary>Plausible Egyptian pound cost range per category: everyday groceries, not shelf-edge truth.</summary>
    private static readonly Dictionary<string, (decimal Min, decimal Max)> CostBands = new(StringComparer.OrdinalIgnoreCase)
    {
        ["dairy"] = (8m, 45m),
        ["beverages"] = (5m, 40m),
        ["snacks"] = (4m, 30m),
        ["canned"] = (8m, 40m),
        ["dry"] = (10m, 80m),
        ["personal"] = (15m, 120m),
        ["cleaning"] = (15m, 90m),
        ["bakery"] = (5m, 25m),
        ["frozen"] = (20m, 90m),
        ["paper"] = (12m, 70m),
        ["baby"] = (30m, 200m),
        ["other"] = (5m, 120m)
    };

    /// <summary>Stable 0..1 from the SKU, so the same product is always priced the same.</summary>
    private static decimal Fraction(string sku, int salt)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (var ch in sku)
            {
                hash ^= ch;
                hash *= 16777619;
            }
            hash ^= (uint)salt * 2654435761u;
            hash *= 16777619;
            return (hash % 10000) / 10000m;
        }
    }

    /// <summary>Cost inside the category band, sell price 22-42% above it, both rounded to 25 piastres.</summary>
    private static (decimal Cost, decimal Sell) PriceFor(ProductRow row)
    {
        var band = CostBands.TryGetValue(row.Category ?? "", out var b) ? b : CostBands["other"];
        var cost = band.Min + Fraction(row.Sku, 1) * (band.Max - band.Min);
        cost = Math.Round(cost * 4m, MidpointRounding.AwayFromZero) / 4m;
        if (cost <= 0m) cost = band.Min;
        var sell = cost * (1.22m + Fraction(row.Sku, 7) * 0.20m);
        sell = Math.Round(sell * 4m, MidpointRounding.AwayFromZero) / 4m;
        if (sell <= cost) sell = cost + 1m;
        return (cost, sell);
    }

    public static async Task<Result> LoadAsync(
        SupermarketDb db, string createdBy = "setup", CancellationToken ct = default)
    {
        // Idempotent: an installation that already carries the platform catalogue is left alone, and a
        // shop that typed a few products of its own before the catalogue arrived keeps them, because the
        // merge below skips any SKU or barcode that is already on file.
        if (await db.Products.AnyAsync(p => p.Sku.StartsWith(Prefix), ct))
            return new Result(0, 0, 0, 0);
        var knownSkus = (await db.Products.Select(p => p.Sku).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var knownBarcodes = (await db.ProductBarcodes.Select(b => b.Value).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        await using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Default catalogue resource '{ResourceName}' is missing from the build.");
        var file = await JsonSerializer.DeserializeAsync<CatalogFile>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }, ct) ?? throw new InvalidOperationException("Default catalogue resource could not be parsed.");

        var categoryIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in file.Categories)
        {
            var name = row.Name.Trim();
            if (name.Length == 0) continue;
            var normalized = ArabicText.Normalize(name);
            var existing = await db.Categories.FirstOrDefaultAsync(c => c.NameNormalized == normalized, ct);
            if (existing is null)
            {
                existing = new Category { Name = name, NameNormalized = normalized, IsActive = true, CreatedBy = createdBy };
                db.Categories.Add(existing);
            }
            categoryIds[row.Key] = existing.Id;
        }
        await db.SaveChangesAsync(ct);

        var pending = new List<(Product Product, ProductRow Row)>();
        var skipped = 0;
        foreach (var row in file.Products)
        {
            var name = (row.Name ?? "").Trim();
            if (name.Length == 0 || string.IsNullOrWhiteSpace(row.Barcode)) continue;
            if (knownSkus.Contains(row.Sku) || knownBarcodes.Contains(row.Barcode.Trim())) { skipped++; continue; }
            knownSkus.Add(row.Sku);
            knownBarcodes.Add(row.Barcode.Trim());
            var (cost, sell) = PriceFor(row);
            var product = new Product
            {
                Sku = row.Sku,
                Name = name,
                SearchNameNormalized = ArabicText.Normalize(name),
                CategoryId = categoryIds.TryGetValue(row.Category, out var id) ? id : null,
                Unit = string.IsNullOrWhiteSpace(row.Unit) ? "piece" : row.Unit,
                BasePrice = sell,
                Cost = cost,
                IsWeighed = false,
                IsActive = true,
                CreatedBy = createdBy
            };
            db.Products.Add(product);
            pending.Add((product, row));
        }
        await db.SaveChangesAsync(ct);

        var barcodes = 0;
        foreach (var (product, row) in pending)
        {
            db.ProductBarcodes.Add(new ProductBarcode
            {
                ProductId = product.Id,
                Value = row.Barcode.Trim(),
                Unit = string.IsNullOrWhiteSpace(row.Unit) ? "piece" : row.Unit,
                QuantityInUnit = row.Qty <= 0 ? 1m : row.Qty
            });
            barcodes++;
        }
        await db.SaveChangesAsync(ct);

        return new Result(categoryIds.Count, pending.Count, skipped, barcodes);
    }

    public readonly record struct NameRepair(int CategoriesFixed, int NamesFixed, int Unchanged, int NotFound);

    /// <summary>Puts the real names back after they were lost on the way into the database. Only the name and its
    /// search form are touched: price, category, stock and anything the shop created itself stay exactly as they are.
    /// A name is rewritten only when it is visibly damaged (its non-ASCII characters were replaced by '?') or when the
    /// catalogue now carries an Arabic name for a row that has none.</summary>
    public static async Task<NameRepair> RepairNamesAsync(SupermarketDb db, CancellationToken ct = default)
    {
        await using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Default catalogue resource '{ResourceName}' is missing from the build.");
        var file = await JsonSerializer.DeserializeAsync<CatalogFile>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }, ct) ?? throw new InvalidOperationException("Default catalogue resource could not be parsed.");

        static bool HasArabic(string s) => s.Any(ch => ch >= '\u0600' && ch <= '\u06ff');
        static string AsDamaged(string name) => new(name.Select(ch => ch <= 127 ? ch : '?').ToArray());

        int categoriesFixed = 0, namesFixed = 0, unchanged = 0, notFound = 0;

        var categories = await db.Categories.ToListAsync(ct);
        foreach (var row in file.Categories)
        {
            var wanted = row.Name.Trim();
            if (wanted.Length == 0) continue;
            var damaged = AsDamaged(wanted);
            var hit = categories.FirstOrDefault(c => c.Name == wanted) ?? categories.FirstOrDefault(c => c.Name == damaged);
            if (hit is null) { notFound++; continue; }
            if (hit.Name == wanted) { unchanged++; continue; }
            hit.Name = wanted;
            hit.NameNormalized = ArabicText.Normalize(wanted);
            categoriesFixed++;
        }

        var products = await db.Products.Where(p => p.Sku.StartsWith(Prefix)).ToListAsync(ct);
        var bySku = products.ToDictionary(p => p.Sku, StringComparer.OrdinalIgnoreCase);
        foreach (var row in file.Products)
        {
            var wanted = row.Name.Trim();
            if (wanted.Length == 0) continue;
            if (!bySku.TryGetValue(row.Sku, out var product)) { notFound++; continue; }
            if (product.Name == wanted) { unchanged++; continue; }
            var damagedNow = product.Name.Contains('?') && product.Name == AsDamaged(wanted);
            var gainsArabic = HasArabic(wanted) && !HasArabic(product.Name);
            if (!damagedNow && !gainsArabic) { unchanged++; continue; }
            product.Name = wanted;
            product.SearchNameNormalized = ArabicText.Normalize(wanted);
            namesFixed++;
        }

        await db.SaveChangesAsync(ct);
        return new NameRepair(categoriesFixed, namesFixed, unchanged, notFound);
    }
}
