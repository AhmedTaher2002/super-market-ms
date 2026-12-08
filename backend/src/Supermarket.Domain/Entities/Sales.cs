namespace Supermarket.Domain.Entities;

public static class PaymentMethods
{
    public const string Cash = "Cash";
    public const string Card = "Card";
    public const string Credit = "Credit";
}

public class Sale
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public DateTimeOffset SoldAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>SoldAt as Unix seconds. Reports filter and group on this because it is indexable and comparable on every provider.</summary>
    public long SoldAtUnix { get; set; }
    /// <summary>The warehouse the sale was rung in. Stock left from here, so a sale always names where it came from.</summary>
    public int WarehouseId { get; set; }
    public int? CustomerId { get; set; }
    /// <summary>The till the sale was rung on, when the till said which one it is. Cash attribution to a shift hangs
    /// off this, so a sale that names no till still sells normally - it simply is not counted in any drawer.</summary>
    public int? TillId { get; set; }
    /// <summary>The open shift on that till at the moment of the sale. Null when the till had no shift open.</summary>
    public int? ShiftId { get; set; }
    public string? CashierName { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
    public decimal Paid { get; set; }
    public decimal Change { get; set; }
    public string PaymentMethod { get; set; } = PaymentMethods.Cash;
    public string Status { get; set; } = "Completed";
    public List<SaleLine> Lines { get; set; } = new();
}

public class SaleLine
{
    public int Id { get; set; }
    public int SaleId { get; set; }
    public int ProductId { get; set; }
    public string? Barcode { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }

    /// <summary>The product cost at the moment of the sale, copied here so a later price change never rewrites history.
    /// Null means no cost was on record when the line was sold, which reads as "margin unknown", not "free".</summary>
    public decimal? UnitCost { get; set; }
    public decimal Discount { get; set; }
    public decimal LineTotal { get; set; }
}
