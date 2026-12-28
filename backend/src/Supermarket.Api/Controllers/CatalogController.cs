using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Abstractions;
using Supermarket.Application.Search;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;

namespace Supermarket.Api.Controllers;

/// <summary>Master data: categories, products, barcodes, suppliers, customers. The first business slice.</summary>
[ApiController]
[Route("api/v1")]
[Authorize(Policy = "Staff")]
public class CatalogController(SupermarketDb db, ICurrentUser me) : ControllerBase
{
    public record CategoryRequest(string Name, int? ParentId);
    public record ProductRequest(string Sku, string Name, int? CategoryId, string Unit, decimal BasePrice, decimal Cost, bool IsWeighed, decimal? TareWeightGrams);
    public record BarcodeRequest(string Value, string Unit, decimal QuantityInUnit);
    public record SupplierRequest(string Name, string? Phone, decimal OverReceiptTolerancePercent);
    public record CustomerRequest(string Name, string? Phone, decimal CreditLimit);
    public record SupplierProductRequest(int SupplierId, int ProductId, string SupplierItemCode, string? SupplierBarcode, decimal PackSize, decimal? LastPrice);

    /// <summary>Owner and Super Admin hold every permission by role; everyone else needs the key on their token.
    /// Reading the catalogue needs the matching view key, writing it needs the matching edit key.</summary>
    private bool Can(string permission) => me.IsSuperAdmin || me.IsOwner || me.Permissions.Contains(permission);

    /// <summary>Loads the platform default catalogue into this installation. Idempotent: a second run adds nothing.</summary>
    [HttpPost("catalog/default")]
    public async Task<IActionResult> LoadDefaultCatalogue()
    {
        if (!me.IsSuperAdmin && !me.IsOwner && !me.Permissions.Contains("products.import"))
            return Problem(statusCode: 403, title: "لا تملك صلاحية الاستيراد",
                detail: "تحتاج صلاحية استيراد المنتجات لتحميل الكتالوج الافتراضي.");

        var result = await DefaultCatalogLoader.LoadAsync(db, me.Username ?? "catalog");
        return Ok(new
        {
            added = result.Added,
            skipped = result.Skipped,
            barcodes = result.Barcodes,
            categories = result.Categories,
            message = result.Added == 0 && result.Skipped == 0
                ? "الكتالوج الافتراضي محمّل بالفعل."
                : $"تمت إضافة {result.Added} منتج، وتم تخطي {result.Skipped} موجود مسبقاً."
        });
    }

    [HttpGet("categories")]
    public async Task<IActionResult> Categories([FromQuery] string? q)
    {
        if (!Can("products.view")) return Problem(statusCode: 403, title: "لا تملك صلاحية عرض المنتجات");
        var query = db.Categories.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var n = ArabicText.Normalize(q);
            query = query.Where(c => c.NameNormalized.Contains(n));
        }
        return Ok(await query.OrderBy(c => c.Name).Select(c => new { c.Id, c.Name, c.ParentId, c.IsActive }).ToListAsync());
    }

    [HttpPost("categories")]
    public async Task<IActionResult> CreateCategory(CategoryRequest req)
    {
        if (!Can("products.edit")) return Problem(statusCode: 403, title: "لا تملك صلاحية تعديل المنتجات");
        if (string.IsNullOrWhiteSpace(req.Name)) return Problem(statusCode: 400, title: "الاسم مطلوب");
        var category = new Category { Name = req.Name.Trim(), NameNormalized = ArabicText.Normalize(req.Name), ParentId = req.ParentId, CreatedBy = me.Username };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        return Ok(new { category.Id, category.Name });
    }

    [HttpGet("products")]
    public async Task<IActionResult> Products([FromQuery] string? q, [FromQuery] string? price = null, [FromQuery] int page = 1, [FromQuery] int size = 50)
    {
        if (!Can("products.view")) return Problem(statusCode: 403, title: "لا تملك صلاحية عرض المنتجات");
        size = Math.Clamp(size, 1, 200);
        var query = db.Products.AsNoTracking().Where(p => p.IsActive);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var n = ArabicText.Normalize(q);
            query = query.Where(p => p.SearchNameNormalized.Contains(n) || p.Sku.Contains(q));
        }
        // A product with no price can be stocked and counted but not sold, so the list has to be able to show
        // exactly those. price=unpriced / price=priced filter on it; the unfiltered count always comes back.
        var unpriced = await query.CountAsync(p => p.BasePrice <= 0);
        if (string.Equals(price, "unpriced", StringComparison.OrdinalIgnoreCase)) query = query.Where(p => p.BasePrice <= 0);
        else if (string.Equals(price, "priced", StringComparison.OrdinalIgnoreCase)) query = query.Where(p => p.BasePrice > 0);
        var total = await query.CountAsync();
        var rows = await query.OrderBy(p => p.Name).Skip((Math.Max(page, 1) - 1) * size).Take(size)
            .Select(p => new { p.Id, p.Sku, p.Name, p.CategoryId, p.Unit, p.BasePrice, p.Cost, p.IsWeighed }).ToListAsync();
        return Ok(new { total, unpriced, page, size, rows });
    }

    public record ProductPriceRequest(decimal? BasePrice, decimal? Cost);

    /// <summary>Set the selling price and cost on one product. This is how the 2,600 catalogue items that ship
    /// with no price become sellable, so it is allowed to anyone who may edit products.</summary>
    [HttpPatch("products/{id:int}")]
    public async Task<IActionResult> UpdateProductPrice(int id, ProductPriceRequest req)
    {
        if (!me.IsSuperAdmin && !me.IsOwner && !me.Permissions.Contains("products.edit"))
            return Problem(statusCode: 403, title: "لا تملك صلاحية تعديل المنتجات");
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id);
        if (product is null) return NotFound();
        if (req.BasePrice is decimal price)
        {
            if (price < 0) return Problem(statusCode: 400, title: "سعر غير صحيح", detail: "السعر لا يكون سالباً.");
            product.BasePrice = Math.Round(price, 2);
        }
        if (req.Cost is decimal cost)
        {
            if (cost < 0) return Problem(statusCode: 400, title: "تكلفة غير صحيحة", detail: "التكلفة لا تكون سالبة.");
            product.Cost = Math.Round(cost, 2);
        }
        await db.SaveChangesAsync();
        return Ok(new { product.Id, product.Sku, product.Name, product.BasePrice, product.Cost });
    }

    /// <summary>Repairs catalogue names in place. It exists because names that travel through a non-Unicode literal
    /// arrive as '?', and because the catalogue now carries Arabic names the first load did not have.</summary>
    [HttpPost("catalog/default/names")]
    public async Task<IActionResult> RepairCatalogNames()
    {
        if (!me.IsSuperAdmin && !me.IsOwner && !me.Permissions.Contains("products.import"))
            return Problem(statusCode: 403, title: "لا تملك صلاحية تعديل المنتجات");
        var r = await DefaultCatalogLoader.RepairNamesAsync(db);
        return Ok(new
        {
            categoriesFixed = r.CategoriesFixed, namesFixed = r.NamesFixed, unchanged = r.Unchanged, notFound = r.NotFound,
            message = $"تم إصلاح {r.NamesFixed} اسم صنف و{r.CategoriesFixed} قسم. لم تتغير الأسعار ولا الأقسام ولا الأرصدة."
        });
    }

    [HttpPost("products")]
    public async Task<IActionResult> CreateProduct(ProductRequest req)
    {
        if (!Can("products.edit")) return Problem(statusCode: 403, title: "لا تملك صلاحية تعديل المنتجات");
        if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.Sku))
            return Problem(statusCode: 400, title: "بيانات ناقصة", detail: "اسم المنتج والرمز مطلوبان.");
        if (await db.Products.AnyAsync(p => p.Sku == req.Sku.Trim()))
            return Problem(statusCode: 409, title: "الرمز مستخدم بالفعل", detail: req.Sku);
        var product = new Product
        {
            Sku = req.Sku.Trim(), Name = req.Name.Trim(), SearchNameNormalized = ArabicText.Normalize(req.Name),
            CategoryId = req.CategoryId, Unit = string.IsNullOrWhiteSpace(req.Unit) ? "piece" : req.Unit,
            BasePrice = req.BasePrice, Cost = req.Cost, IsWeighed = req.IsWeighed, TareWeightGrams = req.TareWeightGrams,
            CreatedBy = me.Username
        };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return Ok(new { product.Id, product.Sku, product.Name });
    }

    [HttpPost("products/{id:int}/barcodes")]
    public async Task<IActionResult> AddBarcode(int id, BarcodeRequest req)
    {
        if (!Can("products.edit")) return Problem(statusCode: 403, title: "لا تملك صلاحية تعديل المنتجات");
        if (!await db.Products.AnyAsync(p => p.Id == id)) return NotFound();
        if (string.IsNullOrWhiteSpace(req.Value)) return Problem(statusCode: 400, title: "الباركود مطلوب");
        if (await db.ProductBarcodes.AnyAsync(b => b.Value == req.Value.Trim()))
            return Problem(statusCode: 409, title: "الباركود مستخدم بالفعل", detail: req.Value);
        var barcode = new ProductBarcode { ProductId = id, Value = req.Value.Trim(), Unit = req.Unit ?? "piece", QuantityInUnit = req.QuantityInUnit <= 0 ? 1m : req.QuantityInUnit };
        db.ProductBarcodes.Add(barcode);
        await db.SaveChangesAsync();
        return Ok(new { barcode.Id, barcode.Value });
    }

    /// <summary>A scan resolves on the barcode first. A catalogue imported without barcodes (or a label the scanner
    /// cannot read) falls back to the SKU, so the till is never dead because a product was never labelled.</summary>
    public record PosHit(string kind, string Value, string Unit, decimal QuantityInUnit, int productId, string Sku, string Name, decimal price, bool IsWeighed);

    /// <summary>One scan, one round trip. A prefix table for scale labels comes with the POS slice; today this is the unique seek.</summary>
    [HttpGet("pos/resolve")]
    public async Task<IActionResult> Resolve([FromQuery] string value)
    {
        if (!Can("products.view") && !Can("pos.sell")) return Problem(statusCode: 403, title: "لا تملك صلاحية عرض المنتجات");
        if (string.IsNullOrWhiteSpace(value)) return Problem(statusCode: 400, title: "قيمة فارغة");
        var code = value.Trim();
        var hit = await db.ProductBarcodes.AsNoTracking()
            .Join(db.Products.AsNoTracking(), b => b.ProductId, p => p.Id, (b, p) => new { b, p })
            .Where(x => x.b.Value == code && x.p.IsActive)
            .Select(x => new PosHit("barcode", x.b.Value, x.b.Unit, x.b.QuantityInUnit, x.p.Id, x.p.Sku, x.p.Name, x.p.BasePrice, x.p.IsWeighed))
            .FirstOrDefaultAsync();
        if (hit is null)
        {
            hit = await db.Products.AsNoTracking()
                .Where(p => p.IsActive && p.Sku == code)
                .Select(p => new PosHit("sku", p.Sku, "piece", 1m, p.Id, p.Sku, p.Name, p.BasePrice, p.IsWeighed))
                .FirstOrDefaultAsync();
        }
        return hit is null ? NotFound(new { code = "barcode_not_found", value = code }) : Ok(hit);
    }

    [HttpGet("suppliers")]
    public async Task<IActionResult> Suppliers([FromQuery] string? q)
    {
        if (!Can("suppliers.view")) return Problem(statusCode: 403, title: "لا تملك صلاحية عرض الموردين");
        var query = db.Suppliers.AsNoTracking().Where(s => s.IsActive);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var n = ArabicText.Normalize(q);
            query = query.Where(s => s.SearchNameNormalized.Contains(n));
        }
        return Ok(await query.OrderBy(s => s.Name).Select(s => new { s.Id, s.Name, s.Phone, s.OverReceiptTolerancePercent }).ToListAsync());
    }

    [HttpPost("suppliers")]
    public async Task<IActionResult> CreateSupplier(SupplierRequest req)
    {
        if (!Can("suppliers.edit")) return Problem(statusCode: 403, title: "لا تملك صلاحية تعديل الموردين");
        if (string.IsNullOrWhiteSpace(req.Name)) return Problem(statusCode: 400, title: "اسم المورد مطلوب");
        var supplier = new Supplier { Name = req.Name.Trim(), SearchNameNormalized = ArabicText.Normalize(req.Name), Phone = req.Phone, OverReceiptTolerancePercent = req.OverReceiptTolerancePercent };
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync();
        return Ok(new { supplier.Id, supplier.Name });
    }

    [HttpPost("supplier-products")]
    public async Task<IActionResult> LinkSupplierProduct(SupplierProductRequest req)
    {
        if (!Can("suppliers.edit")) return Problem(statusCode: 403, title: "لا تملك صلاحية تعديل الموردين");
        if (!await db.Suppliers.AnyAsync(s => s.Id == req.SupplierId)) return NotFound();
        if (!await db.Products.AnyAsync(p => p.Id == req.ProductId)) return NotFound();
        if (await db.SupplierProducts.AnyAsync(x => x.SupplierId == req.SupplierId && x.SupplierItemCode == req.SupplierItemCode))
            return Problem(statusCode: 409, title: "كود المورد مستخدم بالفعل لهذا المورد");
        var link = new SupplierProduct { SupplierId = req.SupplierId, ProductId = req.ProductId, SupplierItemCode = req.SupplierItemCode, SupplierBarcode = req.SupplierBarcode, PackSize = req.PackSize <= 0 ? 1m : req.PackSize, LastPrice = req.LastPrice };
        db.SupplierProducts.Add(link);
        await db.SaveChangesAsync();
        return Ok(new { link.Id });
    }

    [HttpGet("customers")]
    public async Task<IActionResult> Customers([FromQuery] string? q)
    {
        if (!Can("customers.view")) return Problem(statusCode: 403, title: "لا تملك صلاحية عرض العملاء");
        var query = db.Customers.AsNoTracking().Where(c => c.IsActive);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var n = ArabicText.Normalize(q);
            query = query.Where(c => c.SearchNameNormalized.Contains(n));
        }
        return Ok(await query.OrderBy(c => c.Name).Select(c => new { c.Id, c.Name, c.Phone, c.CreditLimit }).ToListAsync());
    }

    [HttpPost("customers")]
    public async Task<IActionResult> CreateCustomer(CustomerRequest req)
    {
        if (!Can("customers.edit")) return Problem(statusCode: 403, title: "لا تملك صلاحية تعديل العملاء");
        if (string.IsNullOrWhiteSpace(req.Name)) return Problem(statusCode: 400, title: "اسم العميل مطلوب");
        var customer = new Customer { Name = req.Name.Trim(), SearchNameNormalized = ArabicText.Normalize(req.Name), Phone = req.Phone, CreditLimit = req.CreditLimit };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();
        return Ok(new { customer.Id, customer.Name });
    }
}
