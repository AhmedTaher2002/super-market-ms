using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Supermarket.Api.Controllers;
using Supermarket.Application.Abstractions;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Identity;
using Supermarket.Infrastructure.Persistence;
using Xunit;

namespace Supermarket.Tests;

/// <summary>P0 fixes (2026-12-09): security locks, report filters, dashboard, no-shift sales.</summary>
public class P0FixesTests
{
    private sealed class FakeUser : ICurrentUser
    {
        public int? UserId => 1;
        public string? Username => "owner1";
        public string? Role => "Owner";
        public IReadOnlyCollection<string> Permissions => Array.Empty<string>();
        public bool IsSuperAdmin => false;
        public bool IsOwner => true;
    }

    private static async Task<SupermarketDb> NewDbAsync(SqliteConnection connection)
    {
        var db = new SupermarketDb(new DbContextOptionsBuilder<SupermarketDb>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        db.CurrentActor = "owner1"; db.CurrentRole = "Owner";
        return db;
    }

    private static async Task<(int productId, string barcode)> SeedProductAsync(SupermarketDb db, decimal stock, decimal price)
    {
        var product = new Product { Sku = "P1", Name = "أرز", SearchNameNormalized = "ارز", BasePrice = price, Cost = 6m };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        db.ProductBarcodes.Add(new ProductBarcode { ProductId = product.Id, Value = "6221002", Unit = "piece", QuantityInUnit = 1 });
        db.StockOnHands.Add(new StockOnHand { ProductId = product.Id, Quantity = stock, LastCost = 6m });
        await db.SaveChangesAsync();
        return (product.Id, "6221002");
    }

    private static IConfiguration Config(params (string key, string value)[] values)
    {
        var dict = values.ToDictionary(v => v.key, v => v.value);
        dict["Jwt:Key"] = "test-only-key-0123456789abcdef0123456789";
        return new ConfigurationBuilder().AddInMemoryCollection(dict!).Build();
    }

    [Fact]
    public async Task Setup_returns_503_when_setup_token_is_empty()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var db = await NewDbAsync(connection);
        var auth = new AuthController(db, new PasswordHasher(), new TokenIssuer(Config(("Setup:Token", ""))),
            new FakeUser(), Config(("Setup:Token", "")), NullLogger<AuthController>.Instance);
        var result = await auth.Setup(new AuthController.SetupRequest("admin", "Passw0rd!234", "Admin", null));
        var obj = Assert.IsType<ObjectResult>(result);
        Assert.Equal(503, obj.StatusCode);
    }

    [Fact]
    public async Task Setup_returns_403_when_setup_token_is_wrong()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var db = await NewDbAsync(connection);
        var cfg = Config(("Setup:Token", "secret-token"));
        var auth = new AuthController(db, new PasswordHasher(), new TokenIssuer(cfg),
            new FakeUser(), cfg, NullLogger<AuthController>.Instance);
        var result = await auth.Setup(new AuthController.SetupRequest("admin", "Passw0rd!234", "Admin", "wrong"));
        var obj = Assert.IsType<ObjectResult>(result);
        Assert.Equal(403, obj.StatusCode);
    }

    [Fact]
    public async Task Sale_without_a_shift_has_null_shift_id()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var db = await NewDbAsync(connection);
        var (_, barcode) = await SeedProductAsync(db, 10, 15m);
        var sales = new SalesController(db, new FakeUser());
        var result = await sales.Create(new SalesController.SaleRequest(null, PaymentMethods.Cash, 45m, 0m,
            new List<SalesController.SaleLineRequest> { new(barcode, null, 3m, null, 0m) }));
        Assert.IsType<OkObjectResult>(result);
        var sale = await db.Sales.AsNoTracking().FirstAsync();
        Assert.Null(sale.ShiftId);
    }

    [Fact]
    public async Task Sales_summary_filters_by_cashier_and_warehouse()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var db = await NewDbAsync(connection);
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        db.Sales.AddRange(
            new Sale { Number = "S-1", SoldAtUnix = now, WarehouseId = 1, CashierName = "ahmed", Total = 100m, Paid = 100m, Status = "Completed" },
            new Sale { Number = "S-2", SoldAtUnix = now, WarehouseId = 2, CashierName = "mona", Total = 50m, Paid = 50m, Status = "Completed" });
        await db.SaveChangesAsync();

        var reports = new ReportsController(db);
        var all = Assert.IsType<OkObjectResult>(await reports.SalesSummary(null, null, null, null, null));
        Assert.Equal(2, (int)JsonDocument.Parse(JsonSerializer.Serialize(all.Value)).RootElement.GetProperty("count").GetInt32());
        var filtered = Assert.IsType<OkObjectResult>(await reports.SalesSummary(null, null, 1, "ahmed", null));
        var root = JsonDocument.Parse(JsonSerializer.Serialize(filtered.Value)).RootElement;
        Assert.Equal(1, root.GetProperty("count").GetInt32());
        Assert.Equal(100m, root.GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task Top_products_rejects_an_inverted_date_range()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var db = await NewDbAsync(connection);
        var reports = new ReportsController(db);
        var result = await reports.TopProducts(DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow);
        Assert.Equal(400, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Fact]
    public async Task Dashboard_returns_today_totals_in_cairo()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var db = await NewDbAsync(connection);
        var (_, barcode) = await SeedProductAsync(db, 10, 15m);
        var sales = new SalesController(db, new FakeUser());
        Assert.IsType<OkObjectResult>(await sales.Create(new SalesController.SaleRequest(null, PaymentMethods.Cash, 45m, 0m,
            new List<SalesController.SaleLineRequest> { new(barcode, null, 3m, null, 0m) })));

        var reports = new ReportsController(db);
        var result = Assert.IsType<OkObjectResult>(await reports.Dashboard());
        var root = JsonDocument.Parse(JsonSerializer.Serialize(result.Value)).RootElement;
        Assert.Equal(1, root.GetProperty("today").GetProperty("count").GetInt32());
        Assert.Equal(45m, root.GetProperty("today").GetProperty("total").GetDecimal());
        Assert.Equal(1, root.GetProperty("top5").GetArrayLength());
        Assert.True(root.TryGetProperty("alerts", out _));
    }
}
