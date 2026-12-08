using Microsoft.EntityFrameworkCore;
using Supermarket.Domain.Entities;

namespace Supermarket.Application.Abstractions;

public interface ISupermarketDbContext
{
    DbSet<User> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Permission> Permissions { get; }
    DbSet<UserPermission> UserPermissions { get; }
    DbSet<PermissionCeiling> PermissionCeilings { get; }
    DbSet<HiddenScreen> HiddenScreens { get; }
    DbSet<Installation> Installations { get; }
    DbSet<License> Licenses { get; }
    DbSet<LicenseEvent> LicenseEvents { get; }
    DbSet<BusinessSetting> BusinessSettings { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<BackupRecord> BackupRecords { get; }
    DbSet<AuditRetentionSetting> AuditRetentionSettings { get; }
    DbSet<Category> Categories { get; }
    DbSet<Product> Products { get; }
    DbSet<ProductBarcode> ProductBarcodes { get; }
    DbSet<Supplier> Suppliers { get; }
    DbSet<SupplierProduct> SupplierProducts { get; }
    DbSet<Customer> Customers { get; }
    DbSet<PurchaseOrder> PurchaseOrders { get; }
    DbSet<PurchaseOrderLine> PurchaseOrderLines { get; }
    DbSet<GoodsReceipt> GoodsReceipts { get; }
    DbSet<GoodsReceiptLine> GoodsReceiptLines { get; }
    DbSet<StockOnHand> StockOnHands { get; }
    DbSet<Sale> Sales { get; }
    DbSet<SaleLine> SaleLines { get; }
    DbSet<StockMovement> StockMovements { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
