namespace Supermarket.Domain.Entities;

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string NameNormalized { get; set; } = "";
    public int? ParentId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? CreatedBy { get; set; }
}

public class Product
{
    public int Id { get; set; }
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public string SearchNameNormalized { get; set; } = "";
    public int? CategoryId { get; set; }
    public string Unit { get; set; } = "piece";
    public decimal BasePrice { get; set; }
    public decimal Cost { get; set; }
    public decimal? TareWeightGrams { get; set; }
    public bool IsWeighed { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? CreatedBy { get; set; }
}

public class ProductBarcode
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string Value { get; set; } = "";
    public string Unit { get; set; } = "piece";
    public decimal QuantityInUnit { get; set; } = 1m;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class Supplier
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string SearchNameNormalized { get; set; } = "";
    public string? Phone { get; set; }
    public decimal OverReceiptTolerancePercent { get; set; } = 0m;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class SupplierProduct
{
    public int Id { get; set; }
    public int SupplierId { get; set; }
    public int ProductId { get; set; }
    public string SupplierItemCode { get; set; } = "";
    public string? SupplierBarcode { get; set; }
    public decimal PackSize { get; set; } = 1m;
    public decimal? LastPrice { get; set; }
}

public class Customer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string SearchNameNormalized { get; set; } = "";
    public string? Phone { get; set; }
    public decimal CreditLimit { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
