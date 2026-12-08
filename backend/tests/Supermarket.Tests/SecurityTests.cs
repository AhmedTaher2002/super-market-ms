using Supermarket.Application.Security;
using Supermarket.Domain.Constants;
using Supermarket.Infrastructure.Identity;
using Supermarket.Api.Security;
using Xunit;

namespace Supermarket.Tests;

public class SecurityTests
{
    [Fact]
    public void Hasher_roundtrips_and_rejects_wrong_password()
    {
        var hasher = new PasswordHasher();
        var (hash, salt, iterations) = hasher.Hash("Passw0rd!234");
        Assert.True(hasher.Verify("Passw0rd!234", hash, salt, iterations));
        Assert.False(hasher.Verify("passw0rd!234", hash, salt, iterations));
    }

    [Fact]
    public void Every_role_default_permission_exists_in_the_catalogue()
    {
        foreach (var role in Roles.All)
            foreach (var key in RoleDefaults.For(role))
                Assert.Contains(key, PermissionCatalog.Keys);
    }

    [Fact]
    public void Super_admin_holds_every_permission_and_a_cashier_holds_none_of_the_admin_ones()
    {
        Assert.Equal(PermissionCatalog.Keys.OrderBy(k => k), RoleDefaults.For(Roles.SuperAdmin).OrderBy(k => k));
        var cashier = RoleDefaults.For(Roles.Cashier);
        Assert.DoesNotContain("admin.users", cashier);
        Assert.DoesNotContain("owner.settings", cashier);
        Assert.Contains("pos.sell", cashier);
    }

    [Fact]
    public void Permission_labels_are_arabic_only()
    {
        foreach (var definition in PermissionCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(definition.LabelAr));
            Assert.DoesNotContain(definition.LabelAr, new[] { "Permission", "View", "Edit" });
            Assert.Matches(@"[\u0600-\u06FF]", definition.LabelAr);
        }
    }

    [Fact]
    public void Permission_keys_are_unique()
    {
        Assert.Equal(PermissionCatalog.Keys.Length, PermissionCatalog.Keys.Distinct().Count());
    }
}
