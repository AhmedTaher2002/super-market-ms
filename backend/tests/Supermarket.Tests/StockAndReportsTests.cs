using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Supermarket.Api.Controllers;
using Supermarket.Application.Abstractions;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;
using Xunit;

namespace Supermarket.Tests;

public class StockAndReportsTests
{
    private sealed class FakeUser(string role = "Owner") : ICurrentUser
    {
        public int? UserId => 1;
        public string? Username => "owner1";
        public string? Role => role;
        public IReadOnlyCollection<string> Permissions => Supermarket.Api.Security.RoleDefaults.For(role);
        public bool IsSuperAdmin => role == "SuperAdmin";
        public bool IsOwner => role == "Owner";
    }

    private static async Task<(SupermarketDb db, int productId, string barcode)> SeedAsync(SqliteConnection connection, decimal stock, decimal price)
    {
        var db = new SupermarketDb(new DbContextOptionsBuilder<SupermarketDb>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        db.CurrentActor = "owner1"; db.CurrentRole = "Owner";
        var product = new Product { Sku = "P1", Name = "أرز", SearchNameNormalized = "ارز", BasePrice = price, Cost = 6m };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        db.ProductBarcodes.Add(new ProductBarcode { ProductId = product.Id, Value = "6221002", Unit = "piece", QuantityInUnit = 1 });
        db.StockOnHands.Add(new StockOnHand { ProductId = product.Id, Quantity = stock, LastCost = 6m });
        await db.SaveChangesAsync();
        return (db, product.Id, "6221002");
    }

    [Fact]
    public async Task A_sale_and_an_adjustment_both_leave_a_movement_row()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var (db, productId, barcode) = await SeedAsync(connection, 10, 15m);
        await using var _ = db;

        var sales = new SalesController(db, new FakeUser());
        Assert.IsType<OkObjectResult>(await sales.Create(new SalesController.SaleRequest(null, PaymentMethods.Cash, 45m, 0m,
            new List<SalesController.SaleLineRequest> { new(barcode, null, 3m, null, 0m) })));

        var stock = new StockController(db, new FakeUser());
        var adjusted = await stock.Adjust(new StockController.AdjustRequest(productId, 6m, null, "جرد أسبوعي"));
        Assert.IsType<OkObjectResult>(adjusted);

        var movements = await db.StockMovements.Where(m => m.ProductId == productId).OrderBy(m => m.Id).ToListAsync();
        Assert.Equal(2, movements.Count);
        Assert.Equal(StockMovementKinds.Sale, movements[0].Kind);
        Assert.Equal(-3m, movements[0].QuantityDelta);
        Assert.Equal(7m, movements[0].QuantityAfter);
        Assert.Equal(StockMovementKinds.Adjustment, movements[1].Kind);
        Assert.Equal(-1m, movements[1].QuantityDelta);
        Assert.Equal(6m, movements[1].QuantityAfter);
        Assert.Equal("جرد أسبوعي", movements[1].Note);
    }

    [Fact]
    public async Task Adjustment_needs_a_reason_and_cannot_go_negative()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var (db, productId, _) = await SeedAsync(connection, 4, 10m);
        await using var __ = db;

        var stock = new StockController(db, new FakeUser());
        var noReason = await stock.Adjust(new StockController.AdjustRequest(productId, 5m, null, "  "));
        Assert.Equal(400, Assert.IsType<ObjectResult>(noReason).StatusCode);

        var negative = await stock.Adjust(new StockController.AdjustRequest(productId, null, -9m, "تلف"));
        Assert.Equal(409, Assert.IsType<ObjectResult>(negative).StatusCode);

        Assert.False(await db.StockMovements.AnyAsync());
        Assert.Equal(4m, (await db.StockOnHands.AsNoTracking().SingleAsync()).Quantity);
    }

    [Fact]
    public async Task Sales_summary_totals_by_payment_method_and_day()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var (db, _, barcode) = await SeedAsync(connection, 20, 10m);
        await using var ___ = db;

        var sales = new SalesController(db, new FakeUser());
        Assert.IsType<OkObjectResult>(await sales.Create(new SalesController.SaleRequest(null, PaymentMethods.Cash, 40m, 0m,
            new List<SalesController.SaleLineRequest> { new(barcode, null, 2m, null, 0m) })));
        Assert.IsType<OkObjectResult>(await sales.Create(new SalesController.SaleRequest(null, PaymentMethods.Card, 30m, 5m,
            new List<SalesController.SaleLineRequest> { new(barcode, null, 3m, null, 0m) })));

        var reports = new ReportsController(db, new FakeUser());
        var ok = Assert.IsType<OkObjectResult>(await reports.SalesSummary(null, null));
        var value = ok.Value!;
        Assert.Equal(2, (int)value.GetType().GetProperty("count")!.GetValue(value)!);
        Assert.Equal(45m, (decimal)value.GetType().GetProperty("total")!.GetValue(value)!);
        Assert.Equal(20m, (decimal)value.GetType().GetProperty("cash")!.GetValue(value)!);
        Assert.Equal(25m, (decimal)value.GetType().GetProperty("card")!.GetValue(value)!);
        Assert.Equal(5m, (decimal)value.GetType().GetProperty("discount")!.GetValue(value)!);
    }

    [Fact]
    public async Task Low_stock_lists_what_is_below_the_threshold_and_what_was_never_stocked()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var (db, _, _) = await SeedAsync(connection, 2, 10m);
        await using var ____ = db;
        var other = new Product { Sku = "P2", Name = "شاي", SearchNameNormalized = "شاي", BasePrice = 20m };
        db.Products.Add(other);
        await db.SaveChangesAsync();

        var reports = new ReportsController(db, new FakeUser());
        var ok = Assert.IsType<OkObjectResult>(await reports.LowStock(5m, 50));
        var value = ok.Value!;
        var low = (System.Collections.IEnumerable)value.GetType().GetProperty("low")!.GetValue(value)!;
        var never = (System.Collections.IEnumerable)value.GetType().GetProperty("neverStocked")!.GetValue(value)!;
        Assert.Single(low);
        Assert.Single(never);
    }
}
