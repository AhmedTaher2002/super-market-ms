using System.Security.Cryptography;
using Supermarket.Application.Abstractions;

namespace Supermarket.Infrastructure.Identity;

/// <summary>PBKDF2-SHA256, 210,000 iterations, 16-byte salt, constant-time compare.</summary>
public class PasswordHasher : IPasswordHasher
{
    private const int DefaultIterations = 210_000;

    public (string Hash, string Salt, int Iterations) Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, DefaultIterations, HashAlgorithmName.SHA256, 32);
        return (Convert.ToBase64String(hash), Convert.ToBase64String(salt), DefaultIterations);
    }

    public bool Verify(string password, string hash, string salt, int iterations)
    {
        if (string.IsNullOrEmpty(hash) || string.IsNullOrEmpty(salt)) return false;
        var computed = Rfc2898DeriveBytes.Pbkdf2(password, Convert.FromBase64String(salt), iterations <= 0 ? DefaultIterations : iterations, HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(computed, Convert.FromBase64String(hash));
    }
}
