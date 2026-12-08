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
