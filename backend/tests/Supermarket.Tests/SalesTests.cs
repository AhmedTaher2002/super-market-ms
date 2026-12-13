using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Supermarket.Api.Controllers;
using Supermarket.Application.Abstractions;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;
using Xunit;

namespace Supermarket.Tests;

public class SalesTests
{
    /// <summary>The permissions a real role holds, not an empty set: the controllers now check them.</summary>
    private sealed class FakeUser(string role = "Cashier") : ICurrentUser
    {
        public int? UserId => 1;
        public string? Username => "cashier1";
        public string? Role => role;
        public IReadOnlyCollection<string> Permissions => Supermarket.Api.Security.RoleDefaults.For(role);
        public bool IsSuperAdmin => role == "SuperAdmin";
        public bool IsOwner => role == "Owner";
    }

    private static async Task<(SupermarketDb db, int productId, string barcode)> SeedAsync(SqliteConnection connection, decimal stock)
    {
        var db = new SupermarketDb(new DbContextOptionsBuilder<SupermarketDb>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        db.CurrentActor = "cashier1"; db.CurrentRole = "Cashier";
        var product = new Product { Sku = "P1", Name = "لبن", SearchNameNormalized = "لبن", BasePrice = 12.5m, Cost = 9m };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        db.ProductBarcodes.Add(new ProductBarcode { ProductId = product.Id, Value = "6221001", Unit = "piece", QuantityInUnit = 1 });
        db.StockOnHands.Add(new StockOnHand { ProductId = product.Id, Quantity = stock, LastCost = 9m });
        await db.SaveChangesAsync();
        return (db, product.Id, "6221001");
    }

    [Fact]
    public async Task Scanning_a_barcode_sells_at_shelf_price_and_takes_stock()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var (db, productId, barcode) = await SeedAsync(connection, 10);
        await using var _ = db;

        var controller = new SalesController(db, new FakeUser());
        var result = await controller.Create(new SalesController.SaleRequest(null, PaymentMethods.Cash, 50m, 0m,
            new List<SalesController.SaleLineRequest> { new(barcode, null, 2m, null, 0m) }));

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(25m, ok.Value!.GetType().GetProperty("Total")!.GetValue(ok.Value));
        Assert.Equal(25m, ok.Value.GetType().GetProperty("Change")!.GetValue(ok.Value));
        var stock = await db.StockOnHands.AsNoTracking().SingleAsync(s => s.ProductId == productId);
        Assert.Equal(8m, stock.Quantity);
        var sale = await db.Sales.Include(s => s.Lines).SingleAsync();
        Assert.StartsWith("S-", sale.Number);
        Assert.Equal(12.5m, sale.Lines.Single().UnitPrice);
    }

    [Fact]
    public async Task Selling_more_than_stock_is_refused_and_nothing_is_written()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var (db, productId, barcode) = await SeedAsync(connection, 3);
        await using var _ = db;

        var controller = new SalesController(db, new FakeUser());
        var result = await controller.Create(new SalesController.SaleRequest(null, PaymentMethods.Cash, 100m, 0m,
            new List<SalesController.SaleLineRequest> { new(barcode, null, 4m, null, 0m) }));

        var problem = Assert.IsType<ObjectResult>(result);
        Assert.Equal(409, problem.StatusCode);
        Assert.False(await db.Sales.AnyAsync());
        var stock = await db.StockOnHands.AsNoTracking().SingleAsync(s => s.ProductId == productId);
        Assert.Equal(3m, stock.Quantity);
    }

    [Fact]
    public async Task Two_lines_of_the_same_product_cannot_add_up_past_stock()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var (db, _, barcode) = await SeedAsync(connection, 5);
        await using var _ = db;

        var controller = new SalesController(db, new FakeUser());
        var result = await controller.Create(new SalesController.SaleRequest(null, PaymentMethods.Cash, 200m, 0m,
            new List<SalesController.SaleLineRequest> { new(barcode, null, 3m, null, 0m), new(barcode, null, 3m, null, 0m) }));

        var problem = Assert.IsType<ObjectResult>(result);
        Assert.Equal(409, problem.StatusCode);
        Assert.False(await db.Sales.AnyAsync());
    }

    [Fact]
    public async Task Cash_short_of_the_total_is_refused_and_credit_needs_a_customer()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var (db, productId, barcode) = await SeedAsync(connection, 10);
        await using var _ = db;

        var controller = new SalesController(db, new FakeUser());
        var short1 = await controller.Create(new SalesController.SaleRequest(null, PaymentMethods.Cash, 20m, 0m,
            new List<SalesController.SaleLineRequest> { new(barcode, null, 2m, null, 0m) }));
        Assert.Equal(400, Assert.IsType<ObjectResult>(short1).StatusCode);

        var credit = await controller.Create(new SalesController.SaleRequest(null, PaymentMethods.Credit, 0m, 0m,
            new List<SalesController.SaleLineRequest> { new(barcode, null, 1m, null, 0m) }));
        Assert.Equal(400, Assert.IsType<ObjectResult>(credit).StatusCode);

        var unknownBarcode = await controller.Create(new SalesController.SaleRequest(null, PaymentMethods.Cash, 100m, 0m,
            new List<SalesController.SaleLineRequest> { new("0000000000", null, 1m, null, 0m) }));
        Assert.Equal(404, Assert.IsType<ObjectResult>(unknownBarcode).StatusCode);

        Assert.False(await db.Sales.AnyAsync());
        Assert.Equal(10m, (await db.StockOnHands.AsNoTracking().SingleAsync(s => s.ProductId == productId)).Quantity);
    }
}
