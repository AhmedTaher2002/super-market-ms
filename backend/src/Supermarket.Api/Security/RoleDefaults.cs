using Supermarket.Application.Security;
using Supermarket.Domain.Constants;

namespace Supermarket.Api.Security;

/// <summary>Default permissions per role. The ceiling the Super Admin sets caps everything except the Super Admin itself.</summary>
public static class RoleDefaults
{
    private static readonly string[] All = PermissionCatalog.Keys;
    private static readonly string[] Manager = ["reports.dashboard", "reports.sales", "reports.inventory", "reports.profit", "sales.view", "inventory.view", "products.view", "finance.view", "finance.profit", "customers.view", "suppliers.view", "purchasing.view", "cash.view", "admin.audit"];
    private static readonly string[] Accountant = ["finance.view", "finance.profit", "finance.expense", "cash.view", "cash.manage", "cash.move", "reports.dashboard", "reports.sales", "reports.profit", "sales.view", "sales.payment", "customers.view", "customers.payment", "suppliers.view", "suppliers.edit", "purchasing.view", "purchasing.payment", "admin.audit"];
    private static readonly string[] WarehouseManager = ["products.view", "products.edit", "inventory.view", "inventory.approve", "stock.adjust", "stock.count", "stock.count-approve", "warehouses.edit", "transfers.create", "transfers.approve", "transfers.ship", "transfers.receive", "purchasing.view", "purchasing.receive", "reports.inventory"];
    private static readonly string[] WarehouseEmployee = ["products.view", "inventory.view", "stock.count", "transfers.create", "transfers.ship", "transfers.receive", "purchasing.receive"];
    private static readonly string[] Cashier = ["pos.sell", "pos.session", "sales.view", "sales.return", "sales.payment", "customers.view", "products.view", "inventory.view"];
    private static readonly string[] Purchasing = ["suppliers.view", "suppliers.edit", "purchasing.view", "purchasing.order", "purchasing.receive", "purchasing.invoice", "purchasing.return", "products.view", "inventory.view"];
    private static readonly string[] Auditor = ["admin.audit", "reports.dashboard", "reports.sales", "reports.inventory", "reports.profit", "sales.view", "inventory.view", "products.view", "finance.view", "customers.view", "suppliers.view", "purchasing.view", "cash.view"];

    public static string[] For(string role) => role switch
    {
        Roles.SuperAdmin => All,
        Roles.Owner => All,
        Roles.Administrator => All,
        Roles.GeneralManager => Manager,
        Roles.Accountant => Accountant,
        Roles.WarehouseManager => WarehouseManager,
        Roles.WarehouseEmployee => WarehouseEmployee,
        Roles.Cashier => Cashier,
        Roles.PurchasingEmployee => Purchasing,
        Roles.Auditor => Auditor,
        _ => []
    };
}
