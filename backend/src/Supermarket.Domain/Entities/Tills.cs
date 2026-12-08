namespace Supermarket.Domain.Entities;

/// <summary>A till: the drawer a person stands at and rings sales on. Several devices can work one shop, each with its
/// own cashbox and its own shift, all sharing the same stock. A till is never its own inventory and never its own
/// branch; at most it may be pinned to the warehouse it usually takes stock from.</summary>
public class Till
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int? WarehouseId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? CreatedBy { get; set; }
}

/// <summary>One person's stint on one till. It opens with the float that was in the drawer, and closes with the figure
/// that was counted. What the drawer should have held is worked out from the float plus the cash sales rung on that
/// till during the shift, and the difference against the count is stored, never swallowed. A shift left open
/// overnight stays open and keeps showing as open; nothing rolls it over.</summary>
public class Shift
{
    public int Id { get; set; }
    public int TillId { get; set; }
    public string OpenedBy { get; set; } = "";
    public DateTimeOffset OpenedAt { get; set; } = DateTimeOffset.UtcNow;
    public long OpenedAtUnix { get; set; }
    public decimal OpeningFloat { get; set; }
    public string? ClosedBy { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public decimal? CountedCash { get; set; }
    public decimal? ExpectedCash { get; set; }
    public decimal? Difference { get; set; }
    public string? Note { get; set; }
    /// <summary>Open or Closed. Only one shift per till may be Open at a time.</summary>
    public string Status { get; set; } = ShiftStatus.Open;
}

public static class ShiftStatus
{
    public const string Open = "Open";
    public const string Closed = "Closed";
}
