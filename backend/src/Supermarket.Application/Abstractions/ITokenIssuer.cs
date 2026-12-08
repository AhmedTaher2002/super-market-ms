using Supermarket.Domain.Entities;

namespace Supermarket.Application.Abstractions;

public interface ITokenIssuer
{
    string CreateAccessToken(User user, IEnumerable<string> permissions, out DateTimeOffset expiresAt);
    string CreateRefreshToken();
    string HashToken(string token);
}
