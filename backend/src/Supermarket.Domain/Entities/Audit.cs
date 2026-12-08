namespace Supermarket.Domain.Entities;

/// <summary>Append-only, hash chained. Each row's hash covers the previous row's hash.</summary>
public class AuditLog
{
    public int Id { get; set; }
    public int? UserId { get; set; }
    public string? Username { get; set; }
    public string? RoleCode { get; set; }
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string EntityId { get; set; } = "";
    public string Summary { get; set; } = "";
    public string? DetailsJson { get; set; }
    public string PrevHash { get; set; } = "";
    public string Hash { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? CorrelationId { get; set; }
}

public class BackupRecord
{
    public int Id { get; set; }
    public Guid PublicId { get; set; } = Guid.NewGuid();
    public string Mode { get; set; } = "Logical";
    public string Type { get; set; } = "Manual";
    public long SizeBytes { get; set; }
    public string Sha256 { get; set; } = "";
    public string Status { get; set; } = "Running";
    public string? ErrorMessage { get; set; }
    public string FileName { get; set; } = "";
    public int? CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class AuditRetentionSetting
{
    public int Id { get; set; }
    public string Mode { get; set; } = "Days";
    public int Days { get; set; } = 365;
}
