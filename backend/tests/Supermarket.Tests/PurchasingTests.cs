using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Supermarket.Api.Controllers;
using Supermarket.Application.Abstractions;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;
using Xunit;

namespace Supermarket.Tests;

public class PurchasingTests
{
    /// <summary>The permissions a real role holds, not an empty set: the controllers now check them.</summary>
    private sealed class FakeUser(string role = "PurchasingEmployee") : ICurrentUser
    {
        public int? UserId => 1;
        public string? Username => "tester";
        public string? Role => role;
        public IReadOnlyCollection<string> Permissions => Supermarket.Api.Security.RoleDefaults.For(role);
        public bool IsSuperAdmin => role == "SuperAdmin";
        public bool IsOwner => role == "Owner";
    }

    private static async Task<SupermarketDb> NewDbAsync(SqliteConnection connection)
    {
        var db = new SupermarketDb(new DbContextOptionsBuilder<SupermarketDb>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        db.CurrentActor = "tester";
        db.CurrentRole = "WarehouseManager";
        return db;
    }

    private static async Task<(SupermarketDb db, int productId, int supplierId, int orderId)> SeedAsync(SqliteConnection connection, decimal ordered, decimal tolerance)
    {
        var db = await NewDbAsync(connection);
        var supplier = new Supplier { Name = "مورد", SearchNameNormalized = "مورد", OverReceiptTolerancePercent = tolerance };
        var product = new Product { Sku = "P1", Name = "سكر", SearchNameNormalized = "سكر", BasePrice = 10, Cost = 7 };
        db.Suppliers.Add(supplier);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var controller = new PurchasingController(db, new FakeUser());
        var created = await controller.CreateOrder(new PurchasingController.OrderRequest(supplier.Id, null,
            new List<PurchasingController.OrderLine> { new(product.Id, ordered, 7m) }));
        var ok = Assert.IsType<OkObjectResult>(created);
        var orderId = (int)ok.Value!.GetType().GetProperty("Id")!.GetValue(ok.Value)!;
        return (db, product.Id, supplier.Id, orderId);
    }

    [Fact]
    public async Task Receipt_within_tolerance_updates_stock_and_closes_the_order()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var (db, productId, supplierId, orderId) = await SeedAsync(connection, ordered: 10, tolerance: 5);
        await using var _ = db;

        var controller = new PurchasingController(db, new FakeUser());
        var result = await controller.Receive(new PurchasingController.ReceiptRequest(orderId, supplierId, null,
            new List<PurchasingController.ReceiptLine> { new(productId, 10.4m, 7.5m, null) }));

        Assert.IsType<OkObjectResult>(result);
        var stock = await db.StockOnHands.AsNoTracking().SingleAsync(s => s.ProductId == productId);
        Assert.Equal(10.4m, stock.Quantity);
        Assert.Equal(7.5m, stock.LastCost);
        var order = await db.PurchaseOrders.Include(o => o.Lines).SingleAsync(o => o.Id == orderId);
        Assert.Equal(PurchaseOrderStatus.Received, order.Status);
        var product = await db.Products.SingleAsync(p => p.Id == productId);
        Assert.Equal(7.5m, product.Cost);
    }

    [Fact]
    public async Task Receipt_beyond_tolerance_is_refused_and_changes_nothing()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var (db, productId, supplierId, orderId) = await SeedAsync(connection, ordered: 10, tolerance: 5);
        await using var _ = db;

        var controller = new PurchasingController(db, new FakeUser());
        var result = await controller.Receive(new PurchasingController.ReceiptRequest(orderId, supplierId, null,
            new List<PurchasingController.ReceiptLine> { new(productId, 11m, 7m, null) }));

        var problem = Assert.IsType<ObjectResult>(result);
        Assert.Equal(409, problem.StatusCode);
        Assert.False(await db.StockOnHands.AnyAsync());
        Assert.False(await db.GoodsReceipts.AnyAsync());
        var order = await db.PurchaseOrders.Include(o => o.Lines).SingleAsync(o => o.Id == orderId);
        Assert.Equal(0m, order.Lines.Single().ReceivedQuantity);
        Assert.Equal(PurchaseOrderStatus.Ordered, order.Status);
    }

    [Fact]
    public async Task Partial_receipts_accumulate_and_the_second_over_receipt_is_refused()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var (db, productId, supplierId, orderId) = await SeedAsync(connection, ordered: 10, tolerance: 0);
        await using var _ = db;

        var controller = new PurchasingController(db, new FakeUser());
        var first = await controller.Receive(new PurchasingController.ReceiptRequest(orderId, supplierId, null,
            new List<PurchasingController.ReceiptLine> { new(productId, 6m, 7m, null) }));
        Assert.IsType<OkObjectResult>(first);
        var order = await db.PurchaseOrders.Include(o => o.Lines).SingleAsync(o => o.Id == orderId);
        Assert.Equal(PurchaseOrderStatus.PartiallyReceived, order.Status);

        var second = await controller.Receive(new PurchasingController.ReceiptRequest(orderId, supplierId, null,
            new List<PurchasingController.ReceiptLine> { new(productId, 5m, 7m, null) }));
        var problem = Assert.IsType<ObjectResult>(second);
        Assert.Equal(409, problem.StatusCode);

        var third = await controller.Receive(new PurchasingController.ReceiptRequest(orderId, supplierId, null,
            new List<PurchasingController.ReceiptLine> { new(productId, 4m, 7m, null) }));
        Assert.IsType<OkObjectResult>(third);
        var stock = await db.StockOnHands.AsNoTracking().SingleAsync(s => s.ProductId == productId);
        Assert.Equal(10m, stock.Quantity);
        var closed = await db.PurchaseOrders.Include(o => o.Lines).SingleAsync(o => o.Id == orderId);
        Assert.Equal(PurchaseOrderStatus.Received, closed.Status);
    }
}
