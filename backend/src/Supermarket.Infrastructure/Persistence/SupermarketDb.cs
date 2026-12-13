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
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductBarcode> ProductBarcodes => Set<ProductBarcode>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<SupplierProduct> SupplierProducts => Set<SupplierProduct>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();
    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
    public DbSet<GoodsReceiptLine> GoodsReceiptLines => Set<GoodsReceiptLine>();
    public DbSet<StockOnHand> StockOnHands => Set<StockOnHand>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleLine> SaleLines => Set<SaleLine>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<StockTransfer> StockTransfers => Set<StockTransfer>();
    public DbSet<StockTransferLine> StockTransferLines => Set<StockTransferLine>();
    public DbSet<Till> Tills => Set<Till>();
    public DbSet<Shift> Shifts => Set<Shift>();

    /// <summary>The warehouse stock goes to when nothing else is chosen: receipts, adjustments and sales all fall back
    /// to it. It is the row every existing balance was moved into when warehouses were introduced.</summary>
    /// <summary>A database with no default warehouse answers 0, the unassigned bucket, instead of throwing: a
    /// missing default warehouse is a configuration gap, and it must not turn a sale into a 500.</summary>
    public async Task<int> DefaultWarehouseIdAsync(CancellationToken ct = default) =>
        await Warehouses.Where(w => w.IsDefault).Select(w => (int?)w.Id).FirstOrDefaultAsync(ct) ?? 0;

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
        b.Entity<Product>(e =>
        {
            e.HasIndex(x => x.Sku).IsUnique();
            e.HasIndex(x => x.SearchNameNormalized);
            e.Property(x => x.BasePrice).HasPrecision(18, 4);
            e.Property(x => x.Cost).HasPrecision(18, 4);
        });
        b.Entity<Category>(e => e.HasIndex(x => x.NameNormalized));
        b.Entity<ProductBarcode>(e =>
        {
            e.HasIndex(x => x.Value).IsUnique();
            e.Property(x => x.QuantityInUnit).HasPrecision(18, 4);
        });
        b.Entity<Supplier>(e => e.HasIndex(x => x.SearchNameNormalized));
        b.Entity<SupplierProduct>(e =>
        {
            e.HasIndex(x => new { x.SupplierId, x.SupplierItemCode }).IsUnique();
            e.HasIndex(x => new { x.SupplierId, x.SupplierBarcode });
            e.Property(x => x.PackSize).HasPrecision(18, 4);
            e.Property(x => x.LastPrice).HasPrecision(18, 4);
        });
        b.Entity<Customer>(e => e.HasIndex(x => x.SearchNameNormalized));
        b.Entity<PurchaseOrder>(e =>
        {
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.SupplierId);
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Status).HasMaxLength(32);
        });
        b.Entity<PurchaseOrderLine>(e =>
        {
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.Property(x => x.UnitCost).HasPrecision(18, 4);
            e.Property(x => x.ReceivedQuantity).HasPrecision(18, 4);
            e.HasIndex(x => new { x.PurchaseOrderId, x.ProductId });
        });
        b.Entity<GoodsReceipt>(e =>
        {
            e.HasIndex(x => x.Number).IsUnique();
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.GoodsReceiptId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<GoodsReceiptLine>(e =>
        {
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.Property(x => x.UnitCost).HasPrecision(18, 4);
        });
        b.Entity<StockMovement>(e =>
        {
            e.HasIndex(x => new { x.ProductId, x.CreatedAt });
            e.Property(x => x.QuantityDelta).HasPrecision(18, 4);
            e.Property(x => x.QuantityAfter).HasPrecision(18, 4);
            e.Property(x => x.Kind).HasMaxLength(16);
        });
        b.Entity<Sale>(e =>
        {
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.SoldAt);
            e.HasIndex(x => x.SoldAtUnix);
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.SaleId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Subtotal).HasPrecision(18, 4);
            e.Property(x => x.Discount).HasPrecision(18, 4);
            e.Property(x => x.Total).HasPrecision(18, 4);
            e.Property(x => x.Paid).HasPrecision(18, 4);
            e.Property(x => x.Change).HasPrecision(18, 4);
            e.Property(x => x.PaymentMethod).HasMaxLength(16);
        });
        b.Entity<SaleLine>(e =>
        {
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.Property(x => x.UnitPrice).HasPrecision(18, 4);
            e.Property(x => x.UnitCost).HasPrecision(18, 4);
            e.Property(x => x.Discount).HasPrecision(18, 4);
            e.Property(x => x.LineTotal).HasPrecision(18, 4);
            e.HasIndex(x => x.SaleId);
        });
        b.Entity<StockOnHand>(e =>
        {
            e.HasIndex(x => new { x.ProductId, x.WarehouseId }).IsUnique();
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.Property(x => x.LastCost).HasPrecision(18, 4);
        });
        b.Entity<Warehouse>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.IsDefault);
        });
        b.Entity<StockTransfer>(e =>
        {
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.CreatedAt);
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.TransferId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<StockTransferLine>(e =>
        {
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.HasIndex(x => x.TransferId);
        });
        b.Entity<Till>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.IsActive);
            // A till may be pinned to the warehouse it usually takes stock from, and a warehouse that a till points at
            // cannot be deleted out from under it.
            e.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Shift>(e =>
        {
            e.Property(x => x.OpeningFloat).HasPrecision(18, 4);
            e.Property(x => x.CountedCash).HasPrecision(18, 4);
            e.Property(x => x.ExpectedCash).HasPrecision(18, 4);
            e.Property(x => x.Difference).HasPrecision(18, 4);
            e.HasIndex(x => new { x.TillId, x.Status });
            e.HasIndex(x => x.OpenedAtUnix);
            // A shift belongs to a till; the till cannot be removed while shifts hang off it.
            e.HasOne<Till>().WithMany().HasForeignKey(x => x.TillId).OnDelete(DeleteBehavior.Restrict);
        });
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
