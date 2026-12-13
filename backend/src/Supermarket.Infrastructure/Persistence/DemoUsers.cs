using Microsoft.EntityFrameworkCore;
using Supermarket.Application.Abstractions;
using Supermarket.Domain.Entities;
using Supermarket.Domain.Constants;

namespace Supermarket.Infrastructure.Persistence;

/// <summary>
/// The three accounts a demo needs: the platform owner, the shop owner and a cashier. Development only:
/// a production installation gets the roles and permissions and nothing else, and its first account is
/// made by the person through the first-run screen.
/// </summary>
public static class DemoUsers
{
    public const string Password = "Passw0rd!";

    private static readonly (string Username, string FullName, string Role)[] Accounts =
    [
        ("superadmin", "مدير المنصة", Roles.SuperAdmin),
        ("owner", "صاحب السوق", Roles.Owner),
        ("cashier", "كاشير الفرع", Roles.Cashier)
    ];

    public static async Task EnsureAsync(SupermarketDb db, IPasswordHasher hasher, CancellationToken ct = default)
    {
        var existing = await db.Users.IgnoreQueryFilters().Select(u => u.Username).ToListAsync(ct);

        foreach (var (username, fullName, role) in Accounts)
        {
            if (existing.Contains(username)) continue;

            var (hash, salt, iterations) = hasher.Hash(Password);
            db.Users.Add(new User
            {
                Username = username,
                FullName = fullName,
                RoleCode = role,
                PasswordHash = hash,
                PasswordSalt = salt,
                Iterations = iterations,
                IsActive = true,
                CreatedBy = "demo-seed"
            });
        }

        await db.SaveChangesAsync(ct);
    }
}
