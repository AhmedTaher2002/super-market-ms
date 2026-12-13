using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Supermarket.Api.Security;
using Supermarket.Application.Abstractions;
using Supermarket.Infrastructure.Backup;
using Supermarket.Infrastructure.Identity;
using Supermarket.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;

builder.Services.AddDbContext<SupermarketDb>(o =>
{
    if (string.Equals(cfg["Database:Provider"], "Sqlite", StringComparison.OrdinalIgnoreCase))
        o.UseSqlite(cfg.GetConnectionString("Default") ?? "Data Source=supermarket.db");
    else
        o.UseSqlServer(cfg.GetConnectionString("Default") ?? throw new InvalidOperationException("ConnectionStrings:Default is missing"));
});
builder.Services.AddScoped<ISupermarketDbContext>(sp => sp.GetRequiredService<SupermarketDb>());
builder.Services.AddSingleton<IPasswordHasher, PasswordHasher>();
builder.Services.AddSingleton<ITokenIssuer, TokenIssuer>();
builder.Services.AddScoped<IBackupService, BackupService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<HttpCurrentUser>();
builder.Services.AddScoped<ICurrentUser>(sp => sp.GetRequiredService<HttpCurrentUser>());

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    var key = cfg["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key is missing");
    if (key.Length < 32) throw new InvalidOperationException("Jwt:Key must be at least 32 characters");
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = "supermarket",
        ValidAudience = "supermarket",
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
        ClockSkew = TimeSpan.FromSeconds(30)
    };
});
builder.Services.AddAuthorization(o =>
{
    o.AddPolicy("SuperAdmin", p => p.RequireRole("SuperAdmin"));
    o.AddPolicy("OwnerOrAbove", p => p.RequireRole("SuperAdmin", "Owner"));
    o.AddPolicy("Staff", p => p.RequireRole("SuperAdmin", "Owner", "Administrator", "GeneralManager", "Accountant", "WarehouseManager", "WarehouseEmployee", "Cashier", "PurchasingEmployee", "Auditor"));
});
builder.Services.AddRateLimiter(o =>
{
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
    o.RejectionStatusCode = 429;
});
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.Use(async (ctx, next) =>
{
    var db = ctx.RequestServices.GetRequiredService<SupermarketDb>();
    var user = ctx.RequestServices.GetRequiredService<ICurrentUser>();
    db.CurrentActor = user.Username;
    db.CurrentRole = user.Role;
    db.CurrentUserId = user.UserId;
    db.CorrelationId = ctx.TraceIdentifier;
    await next();
});
app.UseAuthorization();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapControllers();
app.MapGet("/health/live", () => Results.Ok(new { status = "live", at = DateTimeOffset.UtcNow }));
app.MapGet("/health/ready", async (SupermarketDb db) =>
{
    var ok = await db.Database.CanConnectAsync();
    if (!ok) return Results.StatusCode(503);
    // SQLite is created with EnsureCreated and keeps no migration history, so it has nothing to report here.
    if (db.Database.IsSqlite()) return Results.Ok(new { status = "ready", provider = "sqlite" });
    // The deploy has to be able to answer "is the schema current?" without opening the database panel, because
    // this host does not run migrations on boot. Pending is the list of migrations the database has not seen yet.
    var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
    var applied = (await db.Database.GetAppliedMigrationsAsync()).Count();
    return Results.Ok(new { status = pending.Count == 0 ? "ready" : "schema-behind", applied, pending });
});
app.MapFallbackToFile("index.html");

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<SupermarketDb>();
    if (cfg.GetValue("Database:AutoMigrate", false))
    {
        if (db.Database.IsSqlite()) await db.Database.EnsureCreatedAsync();
        else await db.Database.MigrateAsync();
    }
    await Seeder.EnsureAsync(db);

    // Demo accounts exist only on the development path. A production installation seeds roles and
    // permissions and nothing else, and its first account comes from the first-run screen.
    if (app.Environment.IsDevelopment())
    {
        var hasher = scope.ServiceProvider.GetRequiredService<Supermarket.Application.Abstractions.IPasswordHasher>();
        await DemoUsers.EnsureAsync(db, hasher);
    }
}

app.Run();
