namespace Supermarket.Domain.Entities;

/// <summary>A place stock physically sits. Every balance and every movement names one, so a quantity can always be
/// traced to where it is. Exactly one warehouse is the default: it takes the stock that arrives without a choice
/// being made, and it is where all existing balances live from the day this was introduced.</summary>
public class Warehouse
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? CreatedBy { get; set; }
}

/// <summary>A movement of stock between two warehouses of the same shop. It posts immediately: the source loses the
/// quantity and the destination gains it in one transaction, each side with its own ledger row, so the two ends can
/// always be explained separately and nothing is left half-moved.</summary>
public class StockTransfer
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public int FromWarehouseId { get; set; }
    public int ToWarehouseId { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? CreatedBy { get; set; }
    public List<StockTransferLine> Lines { get; set; } = new();
}

public class StockTransferLine
{
    public int Id { get; set; }
    public int TransferId { get; set; }
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
}
