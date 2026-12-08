namespace Supermarket.Application.Abstractions;

public interface ICurrentUser
{
    int? UserId { get; }
    string? Username { get; }
    string? Role { get; }
    IReadOnlyCollection<string> Permissions { get; }
    bool IsSuperAdmin { get; }
    bool IsOwner { get; }
}
