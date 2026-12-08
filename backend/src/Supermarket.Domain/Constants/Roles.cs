namespace Supermarket.Domain.Constants;

/// <summary>Roles live in one place, mirrored by the frontend. SuperAdmin is the vendor account, not a business role.</summary>
public static class Roles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Owner = "Owner";
    public const string Administrator = "Administrator";
    public const string GeneralManager = "GeneralManager";
    public const string Accountant = "Accountant";
    public const string WarehouseManager = "WarehouseManager";
    public const string WarehouseEmployee = "WarehouseEmployee";
    public const string Cashier = "Cashier";
    public const string PurchasingEmployee = "PurchasingEmployee";
    public const string Auditor = "Auditor";

    public static readonly string[] All = [SuperAdmin, Owner, Administrator, GeneralManager, Accountant, WarehouseManager, WarehouseEmployee, Cashier, PurchasingEmployee, Auditor];
    public static readonly string[] Business = [Owner, Administrator, GeneralManager, Accountant, WarehouseManager, WarehouseEmployee, Cashier, PurchasingEmployee, Auditor];
}
