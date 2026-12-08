using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Supermarket.Application.Abstractions;
using Supermarket.Domain.Entities;

namespace Supermarket.Infrastructure.Identity;

public class TokenIssuer(IConfiguration config) : ITokenIssuer
{
    public string CreateAccessToken(User user, IEnumerable<string> permissions, out DateTimeOffset expiresAt)
    {
        var minutes = int.TryParse(config["Jwt:AccessMinutes"], out var m) ? m : 15;
        expiresAt = DateTimeOffset.UtcNow.AddMinutes(minutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new("name", user.Username),
            new("role", user.RoleCode),
            new("fullName", user.FullName)
        };
        claims.AddRange(permissions.Distinct().Select(p => new Claim("perm", p)));
        var keyText = config["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key is missing");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyText));
        var token = new JwtSecurityToken(
            issuer: "supermarket",
            audience: "supermarket",
            claims: claims,
            expires: expiresAt.UtcDateTime,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string CreateRefreshToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)).Replace("+", "").Replace("/", "").Replace("=", "");

    public string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
