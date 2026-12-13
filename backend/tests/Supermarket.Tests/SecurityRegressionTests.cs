using System.Collections;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Supermarket.Api.Controllers;
using Supermarket.Api.Security;
using Supermarket.Application.Abstractions;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Identity;
using Supermarket.Infrastructure.Persistence;
using Xunit;

namespace Supermarket.Tests;

/// <summary>
/// Regression tests for the security findings of the December 2026 audit. Each one fails against the code as it was
/// and passes against the fix, so a later refactor that reopens the hole is caught here rather than in production.
/// </summary>
public class SecurityRegressionTests
{
    private sealed class FakeUser(string role = "Cashier", params string[] extra) : ICurrentUser
    {
        public int? UserId => 1;
        public string? Username => "tester";
        public string? Role => role;
        public IReadOnlyCollection<string> Permissions => [.. RoleDefaults.For(role), .. extra];
        public bool IsSuperAdmin => role == "SuperAdmin";
        public bool IsOwner => role == "Owner";
    }

    private sealed class FakeEnv(string name) : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Supermarket.Api";
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static async Task<SupermarketDb> NewDbAsync(SqliteConnection connection, decimal price = 12.5m, decimal stock = 10m)
    {
        var db = new SupermarketDb(new DbContextOptionsBuilder<SupermarketDb>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        db.CurrentActor = "tester";
        db.CurrentRole = "Cashier";
        var product = new Product { Sku = "P1", Name = "لبن", SearchNameNormalized = "لبن", BasePrice = price, Cost = 9m };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        db.ProductBarcodes.Add(new ProductBarcode { ProductId = product.Id, Value = "6221001", Unit = "piece", QuantityInUnit = 1 });
        db.StockOnHands.Add(new StockOnHand { ProductId = product.Id, Quantity = stock, LastCost = 9m });
        await db.SaveChangesAsync();
        return db;
    }

    private static int Status(IActionResult result) => Assert.IsAssignableFrom<ObjectResult>(result).StatusCode!.Value;

    [Fact]
    public async Task A_cashier_cannot_sell_at_a_price_other_than_the_shelf_price()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var db = await NewDbAsync(connection);
        await using var _ = db;

        var controller = new SalesController(db, new FakeUser("Cashier"));
        var result = await controller.Create(new SalesController.SaleRequest(null, PaymentMethods.Cash, 1m, 0m,
            [new SalesController.SaleLineRequest("6221001", null, 1m, 1m, 0m)]));

        Assert.Equal(403, Status(result));
        Assert.False(await db.Sales.AnyAsync());
    }

    [Fact]
    public async Task A_holder_of_the_price_override_permission_can_sell_at_another_price()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var db = await NewDbAsync(connection);
        await using var _ = db;

        var controller = new SalesController(db, new FakeUser("Cashier", "sales.price-override"));
        var result = await controller.Create(new SalesController.SaleRequest(null, PaymentMethods.Cash, 1m, 0m,
            [new SalesController.SaleLineRequest("6221001", null, 1m, 1m, 0m)]));

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(1m, (await db.Sales.SingleAsync()).Total);
    }

    [Fact]
    public async Task A_cashier_cannot_take_a_discount_above_the_approval_threshold()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var db = await NewDbAsync(connection);
        await using var _ = db;

        var controller = new SalesController(db, new FakeUser("Cashier"));
        // 10% of a 12.50 line is above the 5% default, and a cashier holds no approval permission.
        var result = await controller.Create(new SalesController.SaleRequest(null, PaymentMethods.Cash, 12m, 0m,
            [new SalesController.SaleLineRequest("6221001", null, 1m, null, 1.25m)]));
        Assert.Equal(403, Status(result));

        // An invoice-level discount is measured the same way.
        var invoice = await controller.Create(new SalesController.SaleRequest(null, PaymentMethods.Cash, 10m, 5m,
            [new SalesController.SaleLineRequest("6221001", null, 1m, null, 0m)]));
        Assert.Equal(403, Status(invoice));
        Assert.False(await db.Sales.AnyAsync());
    }

    [Fact]
    public async Task A_small_discount_inside_the_threshold_needs_no_approval()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var db = await NewDbAsync(connection);
        await using var _ = db;

        var controller = new SalesController(db, new FakeUser("Cashier"));
        var result = await controller.Create(new SalesController.SaleRequest(null, PaymentMethods.Cash, 12.5m, 0m,
            [new SalesController.SaleLineRequest("6221001", null, 1m, null, 0.5m)]));

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(12m, (await db.Sales.SingleAsync()).Total);
    }

    [Fact]
    public async Task A_cashier_cannot_write_the_catalogue_or_the_customers()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var db = await NewDbAsync(connection);
        await using var _ = db;

        var catalog = new CatalogController(db, new FakeUser("Cashier"));
        Assert.Equal(403, Status(await catalog.CreateProduct(new CatalogController.ProductRequest("X1", "صنف", null, "piece", 5m, 3m, false, null))));
        Assert.Equal(403, Status(await catalog.CreateSupplier(new CatalogController.SupplierRequest("مورد", null, 0m))));
        Assert.Equal(403, Status(await catalog.CreateCustomer(new CatalogController.CustomerRequest("عميل", null, 0m))));
        Assert.Equal(403, Status(await catalog.CreateCategory(new CatalogController.CategoryRequest("قسم", null))));
        Assert.False(await db.Suppliers.AnyAsync());
        Assert.False(await db.Customers.AnyAsync());
    }

    [Fact]
    public async Task A_cashier_cannot_receive_goods_or_read_the_profit_reports()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var db = await NewDbAsync(connection);
        await using var _ = db;

        var supplier = new Supplier { Name = "مورد", SearchNameNormalized = "مورد" };
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync();
        var product = await db.Products.FirstAsync();

        var purchasing = new PurchasingController(db, new FakeUser("Cashier"));
        var receive = await purchasing.Receive(new PurchasingController.ReceiptRequest(null, supplier.Id, null,
            [new PurchasingController.ReceiptLine(product.Id, 5m, 8m, null)]));
        Assert.Equal(403, Status(receive));
        Assert.Empty(db.GoodsReceipts);

        var reports = new ReportsController(db, new FakeUser("Cashier"));
        Assert.Equal(403, Status(await reports.SalesSummary(null, null)));
        Assert.Equal(403, Status(await reports.TopProducts(null, null, 10)));
        Assert.Equal(403, Status(await reports.LowStock(5m, 10)));

        var audit = new AuditController(db, new FakeUser("Cashier"));
        Assert.Equal(403, Status(await audit.List(null, null, null, null, null, 1, 50)));
    }

    [Fact]
    public async Task A_credit_sale_needs_a_limit_and_stays_inside_it()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var db = await NewDbAsync(connection);
        await using var _ = db;

        var noLimit = new Customer { Name = "بلا حد", SearchNameNormalized = "بلا حد", CreditLimit = 0m };
        var small = new Customer { Name = "حد صغير", SearchNameNormalized = "حد صغير", CreditLimit = 20m };
        db.Customers.AddRange(noLimit, small);
        await db.SaveChangesAsync();

        var controller = new SalesController(db, new FakeUser("Cashier", "sales.credit"));
        var refused = await controller.Create(new SalesController.SaleRequest(noLimit.Id, PaymentMethods.Credit, 0m, 0m,
            [new SalesController.SaleLineRequest("6221001", null, 1m, null, 0m)]));
        Assert.Equal(409, Status(refused));

        var first = await controller.Create(new SalesController.SaleRequest(small.Id, PaymentMethods.Credit, 0m, 0m,
            [new SalesController.SaleLineRequest("6221001", null, 1m, null, 0m)]));
        Assert.IsType<OkObjectResult>(first);

        // 12.50 of 20 used; another 12.50 would take the balance to 25.
        var overLimit = await controller.Create(new SalesController.SaleRequest(small.Id, PaymentMethods.Credit, 0m, 0m,
            [new SalesController.SaleLineRequest("6221001", null, 1m, null, 0m)]));
        Assert.Equal(409, Status(overLimit));

        var withOverride = new SalesController(db, new FakeUser("Cashier", "sales.credit", "customers.credit-override"));
        var approved = await withOverride.Create(new SalesController.SaleRequest(small.Id, PaymentMethods.Credit, 0m, 0m,
            [new SalesController.SaleLineRequest("6221001", null, 1m, null, 0m)]));
        Assert.IsType<OkObjectResult>(approved);
    }

    [Fact]
    public async Task A_cashier_cannot_sell_at_all_without_the_selling_permission()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var db = await NewDbAsync(connection);
        await using var _ = db;

        // The Auditor role can read everything and sell nothing.
        var controller = new SalesController(db, new FakeUser("Auditor"));
        var result = await controller.Create(new SalesController.SaleRequest(null, PaymentMethods.Cash, 20m, 0m,
            [new SalesController.SaleLineRequest("6221001", null, 1m, null, 0m)]));
        Assert.Equal(403, Status(result));
    }

    [Fact]
    public async Task A_failed_sign_in_is_401_and_says_nothing_about_the_account()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var db = await NewDbAsync(connection);
        await using var _ = db;

        var hasher = new PasswordHasher();
        var (hash, salt, iterations) = hasher.Hash("Passw0rd!234");
        db.Users.Add(new User { Username = "owner", FullName = "Owner", RoleCode = "Owner", PasswordHash = hash, PasswordSalt = salt, Iterations = iterations });
        await db.SaveChangesAsync();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Key"] = "0123456789abcdef0123456789abcdef" })
            .Build();
        var controller = new AuthController(db, hasher, new TokenIssuer(config), new FakeUser("Owner"), config,
            NullLogger<AuthController>.Instance);

        var wrongPassword = await controller.Login(new AuthController.LoginRequest("owner", "not-the-password"));
        var unknownUser = await controller.Login(new AuthController.LoginRequest("nobody-here", "not-the-password"));
        Assert.Equal(401, Status(wrongPassword));
        Assert.Equal(401, Status(unknownUser));

        // The two answers must be indistinguishable to a caller who is guessing usernames.
        var a = (ProblemDetails)((ObjectResult)wrongPassword).Value!;
        var b = (ProblemDetails)((ObjectResult)unknownUser).Value!;
        Assert.Equal(a.Title, b.Title);
        Assert.Equal(a.Detail, b.Detail);
    }

    [Fact]
    public async Task The_demo_seed_endpoints_do_not_answer_outside_development()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Seed:Token"] = "a-token" })
            .Build();

        var production = new SeedDemoController(config, new FakeEnv("Production"));
        Assert.IsType<NotFoundResult>(await production.ResetSetup("a-token"));
        Assert.IsType<NotFoundResult>(await production.Seed("a-token", 10, 10));

        var developmentWrongToken = new SeedDemoController(config, new FakeEnv("Development"));
        Assert.IsType<NotFoundResult>(await developmentWrongToken.ResetSetup("the-wrong-token"));

        var noTokenConfigured = new SeedDemoController(
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build(),
            new FakeEnv("Development"));
        Assert.IsType<NotFoundResult>(await noTokenConfigured.ResetSetup(""));
    }

    [Fact]
    public async Task The_last_unit_can_only_be_taken_once_whatever_the_caller_read_before()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var db = await NewDbAsync(connection, stock: 1m);
        await using var _ = db;
        var product = await db.Products.FirstAsync();

        // Two contexts, neither of which has seen the other's take: this is the shape of two tills ringing the last
        // unit at the same moment. The second one must be refused by the database, not by a check that read first.
        var other = new SupermarketDb(new DbContextOptionsBuilder<SupermarketDb>().UseSqlite(connection).Options);
        await using var __ = other;

        Assert.Equal(0m, await StockLedger.TryTakeAsync(db, product.Id, 0, 1m));
        Assert.Null(await StockLedger.TryTakeAsync(other, product.Id, 0, 1m));
        Assert.Equal(0m, (await db.StockOnHands.AsNoTracking().SingleAsync()).Quantity);
    }

    [Fact]
    public async Task A_document_number_comes_from_the_row_and_cannot_repeat()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var db = await NewDbAsync(connection);
        await using var _ = db;

        var controller = new SalesController(db, new FakeUser("Cashier"));
        for (var i = 0; i < 3; i++)
            Assert.IsType<OkObjectResult>(await controller.Create(new SalesController.SaleRequest(null, PaymentMethods.Cash, 20m, 0m,
                [new SalesController.SaleLineRequest("6221001", null, 1m, null, 0m)])));

        var numbers = await db.Sales.AsNoTracking().OrderBy(s => s.Id).Select(s => s.Number).ToListAsync();
        Assert.Equal(3, numbers.Distinct().Count());
        Assert.All(numbers, n => Assert.StartsWith("S-", n));
        Assert.DoesNotContain(numbers, n => n.StartsWith("tmp-"));
        var movements = await db.StockMovements.AsNoTracking().ToListAsync();
        Assert.All(movements, m => Assert.Contains(m.Reference, numbers));
    }
}
