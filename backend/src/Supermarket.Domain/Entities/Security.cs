namespace Supermarket.Domain.Entities;

public class Permission
{
    public int Id { get; set; }
    public string Key { get; set; } = "";
    public string Area { get; set; } = "";
    public string LabelAr { get; set; } = "";
}

public class UserPermission
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string PermissionKey { get; set; } = "";
    public int? GrantedByUserId { get; set; }
    public DateTimeOffset GrantedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>The set of permission keys the Owner is allowed to grant. Written by the Super Admin only.</summary>
public class PermissionCeiling
{
    public int Id { get; set; }
    public string PermissionKey { get; set; } = "";
}

public class HiddenScreen
{
    public int Id { get; set; }
    public string Scope { get; set; } = "User"; // User | Role
    public string ScopeValue { get; set; } = "";
    public string ScreenKey { get; set; } = "";
}
