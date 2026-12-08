namespace Supermarket.Domain.Entities;

public static class StockMovementKinds
{
    public const string Receipt = "Receipt";
    public const string Sale = "Sale";
    public const string Adjustment = "Adjustment";
    public const string TransferOut = "TransferOut";
    public const string TransferIn = "TransferIn";
}

/// <summary>Every change to stock leaves a row here, so a count can always be explained later.</summary>
public class StockMovement
{
    public int Id { get; set; }
    public int ProductId { get; set; }

    /// <summary>The warehouse the movement happened in. A balance per warehouse is the sum of that warehouse's
    /// movements, so this column is what keeps a quantity explainable once there is more than one place.</summary>
    public int WarehouseId { get; set; }
    public string Kind { get; set; } = StockMovementKinds.Adjustment;
    public decimal QuantityDelta { get; set; }
    public decimal QuantityAfter { get; set; }
    public string? Reference { get; set; }
    public string? Note { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
