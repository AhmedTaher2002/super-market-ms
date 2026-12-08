namespace Supermarket.Domain.Entities;

public static class PurchaseOrderStatus
{
    public const string Draft = "Draft";
    public const string Ordered = "Ordered";
    public const string PartiallyReceived = "PartiallyReceived";
    public const string Received = "Received";
    public const string Cancelled = "Cancelled";
}

public class PurchaseOrder
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public int SupplierId { get; set; }
    public string Status { get; set; } = PurchaseOrderStatus.Ordered;
    public DateTimeOffset OrderedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? Notes { get; set; }
    public string? CreatedBy { get; set; }
    public List<PurchaseOrderLine> Lines { get; set; } = new();
}

public class PurchaseOrderLine
{
    public int Id { get; set; }
    public int PurchaseOrderId { get; set; }
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal ReceivedQuantity { get; set; }
}

public class GoodsReceipt
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public int? PurchaseOrderId { get; set; }
    public int SupplierId { get; set; }
    public DateTimeOffset ReceivedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? ReceivedBy { get; set; }
    public string? Notes { get; set; }
    public List<GoodsReceiptLine> Lines { get; set; } = new();
}

public class GoodsReceiptLine
{
    public int Id { get; set; }
    public int GoodsReceiptId { get; set; }
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public string? SupplierBarcode { get; set; }
}

public class StockOnHand
{
    public int Id { get; set; }
    public int ProductId { get; set; }

    /// <summary>Which warehouse this balance belongs to. A balance is one row per product per warehouse.</summary>
    public int WarehouseId { get; set; }
    public decimal Quantity { get; set; }
    public decimal LastCost { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
