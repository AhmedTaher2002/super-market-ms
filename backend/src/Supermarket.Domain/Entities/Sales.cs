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
    public int? CustomerId { get; set; }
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
    public decimal Discount { get; set; }
    public decimal LineTotal { get; set; }
}
