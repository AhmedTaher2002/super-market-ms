using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Abstractions;
using Supermarket.Domain.Entities;

namespace Supermarket.Infrastructure.Persistence;

public class SupermarketDb(DbContextOptions<SupermarketDb> options) : DbContext(options), ISupermarketDbContext
{
    private static readonly SemaphoreSlim ChainLock = new(1, 1);
    public string? CurrentActor { get; set; }
    public string? CurrentRole { get; set; }
    public int? CurrentUserId { get; set; }
    public string? CorrelationId { get; set; }

    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserPermission> UserPermissions => Set<UserPermission>();
    public DbSet<PermissionCeiling> PermissionCeilings => Set<PermissionCeiling>();
    public DbSet<HiddenScreen> HiddenScreens => Set<HiddenScreen>();
    public DbSet<Installation> Installations => Set<Installation>();
    public DbSet<License> Licenses => Set<License>();
    public DbSet<LicenseEvent> LicenseEvents => Set<LicenseEvent>();
    public DbSet<BusinessSetting> BusinessSettings => Set<BusinessSetting>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<BackupRecord> BackupRecords => Set<BackupRecord>();
    public DbSet<AuditRetentionSetting> AuditRetentionSettings => Set<AuditRetentionSetting>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.HasIndex(x => x.Username).IsUnique();
            e.HasIndex(x => x.Email).IsUnique();
            e.HasQueryFilter(x => !x.IsDeleted);
        });
        b.Entity<Permission>(e => e.HasIndex(x => x.Key).IsUnique());
        b.Entity<PermissionCeiling>(e => e.HasIndex(x => x.PermissionKey).IsUnique());
        b.Entity<UserPermission>(e => e.HasIndex(x => new { x.UserId, x.PermissionKey }).IsUnique());
        b.Entity<HiddenScreen>(e => e.HasIndex(x => new { x.Scope, x.ScopeValue, x.ScreenKey }).IsUnique());
        b.Entity<RefreshToken>(e => e.HasIndex(x => x.TokenHash).IsUnique());
        b.Entity<AuditLog>(e => e.HasIndex(x => x.CreatedAt));
        b.Entity<BackupRecord>(e => e.HasIndex(x => x.CreatedAt));
        b.Entity<BusinessSetting>(e => e.Property(x => x.DefaultTaxRate).HasPrecision(9, 4));
        base.OnModelCreating(b);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        var pending = BuildAuditRows();
        if (pending.Count == 0) return await base.SaveChangesAsync(ct);

        await ChainLock.WaitAsync(ct);
        try
        {
            var last = await AuditLogs.OrderByDescending(x => x.Id).Select(x => x.Hash).FirstOrDefaultAsync(ct) ?? "genesis";
            foreach (var row in pending)
            {
                row.PrevHash = last;
                row.Hash = ComputeHash(last, row);
                last = row.Hash;
                AuditLogs.Add(row);
            }
            return await base.SaveChangesAsync(ct);
        }
        finally { ChainLock.Release(); }
    }

    private List<AuditLog> BuildAuditRows()
    {
        ChangeTracker.DetectChanges();
        var rows = new List<AuditLog>();
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is AuditLog || entry.State is EntityState.Unchanged or EntityState.Detached) continue;
            var type = entry.Entity.GetType().Name;
            if (type is "Permission" or "AuditRetentionSetting") continue;
            var id = entry.Properties.FirstOrDefault(p => p.Metadata.Name == "Id")?.CurrentValue?.ToString() ?? "";
            var action = entry.State switch
            {
                EntityState.Added => "Create",
                EntityState.Modified => "Update",
                EntityState.Deleted => "Delete",
                _ => "Change"
            };
            var details = entry.State == EntityState.Modified
                ? string.Join(",", entry.Properties.Where(p => p.IsModified).Select(p => p.Metadata.Name))
                : null;
            rows.Add(new AuditLog
            {
                UserId = CurrentUserId,
                Username = CurrentActor,
                RoleCode = CurrentRole,
                Action = action,
                EntityType = type,
                EntityId = id,
                Summary = $"{action} {type} #{id}",
                DetailsJson = details,
                CorrelationId = CorrelationId
            });
        }
        return rows;
    }

    private static string ComputeHash(string prev, AuditLog row)
    {
        var payload = $"{prev}|{row.UserId}|{row.Action}|{row.EntityType}|{row.EntityId}|{row.Summary}|{row.DetailsJson}|{row.CreatedAt:O}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
    }
}
