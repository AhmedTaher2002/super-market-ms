namespace Supermarket.Domain.Entities;

public class Installation
{
    public int Id { get; set; }
    public Guid PublicId { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Supermarket";
    public int? SuperAdminUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class License
{
    public int Id { get; set; }
    public int SeatCount { get; set; } = 10;
    public int? UpdatedByUserId { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? Note { get; set; }
}

public class LicenseEvent
{
    public int Id { get; set; }
    public string Kind { get; set; } = "";
    public string? Before { get; set; }
    public string? After { get; set; }
    public int? ActorUserId { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
    public string? Note { get; set; }
}

public class BusinessSetting
{
    public int Id { get; set; }
    public string LegalName { get; set; } = "";
    public string TradeName { get; set; } = "";
    public string Currency { get; set; } = "EGP";
    public decimal DefaultTaxRate { get; set; } = 14m;
    public bool AllowNegativeStock { get; set; }
    public bool ShadowModeEnabled { get; set; }
    public string DefaultLanguage { get; set; } = "ar";
}
