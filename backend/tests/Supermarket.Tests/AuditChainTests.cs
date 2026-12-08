using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;
using Xunit;

namespace Supermarket.Tests;

public class AuditChainTests
{
    private static SupermarketDb NewDb(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<SupermarketDb>().UseSqlite(connection).Options;
        var db = new SupermarketDb(options);
        db.Database.EnsureCreated();
        return db;
    }

    [Fact]
    public async Task Every_write_is_chained_and_the_chain_verifies()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var db = NewDb(connection);

        db.CurrentActor = "tester";
        db.CurrentRole = "Owner";
        db.Users.Add(new User { Username = "first", FullName = "First", RoleCode = "Cashier", PasswordHash = "h", PasswordSalt = "s", Iterations = 1 });
        await db.SaveChangesAsync();
        db.Users.Add(new User { Username = "second", FullName = "Second", RoleCode = "Cashier", PasswordHash = "h", PasswordSalt = "s", Iterations = 1 });
        await db.SaveChangesAsync();

        var rows = await db.AuditLogs.OrderBy(a => a.Id).ToListAsync();
        Assert.True(rows.Count >= 2);
        Assert.Equal("genesis", rows[0].PrevHash);
        for (var i = 1; i < rows.Count; i++)
            Assert.Equal(rows[i - 1].Hash, rows[i].PrevHash);
        Assert.All(rows, r => Assert.Equal(64, r.Hash.Length));
        Assert.All(rows, r => Assert.Equal("tester", r.Username));
    }

    [Fact]
    public async Task Tampering_with_a_row_is_detected_by_recomputing_the_chain()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var db = NewDb(connection);

        db.Users.Add(new User { Username = "a", FullName = "A", RoleCode = "Cashier", PasswordHash = "h", PasswordSalt = "s", Iterations = 1 });
        await db.SaveChangesAsync();

        var row = await db.AuditLogs.OrderBy(a => a.Id).FirstAsync();
        var payload = $"genesis|{row.UserId}|{row.Action}|{row.EntityType}|{row.EntityId}|{row.Summary}|{row.DetailsJson}|{row.CreatedAt:O}";
        Assert.True(ExpectedHash("genesis", row) == row.Hash, $"stored={row.Hash} payload={payload} created={row.CreatedAt:O}");

        row.Summary = "edited by hand";
        await db.SaveChangesAsync();

        var reloaded = await db.AuditLogs.OrderBy(a => a.Id).FirstAsync();
        Assert.NotEqual(ExpectedHash("genesis", reloaded), reloaded.Hash);
    }

    private static string ExpectedHash(string prev, AuditLog row)
    {
        var payload = $"{prev}|{row.UserId}|{row.Action}|{row.EntityType}|{row.EntityId}|{row.Summary}|{row.DetailsJson}|{row.CreatedAt:O}";
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(payload)));
    }
}
