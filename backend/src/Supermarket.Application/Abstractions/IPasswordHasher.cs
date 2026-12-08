namespace Supermarket.Application.Abstractions;

public interface IPasswordHasher
{
    (string Hash, string Salt, int Iterations) Hash(string password);
    bool Verify(string password, string hash, string salt, int iterations);
}
