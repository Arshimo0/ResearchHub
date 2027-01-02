using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using ResearchHub.Application.Auth;

namespace ResearchHub.Infrastructure.Auth;

public class PasswordHasher : IPasswordHasher
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private static readonly HashAlgorithmName Algorithm = HashAlgorithmName.SHA256;

    private readonly int _iterations;

    public PasswordHasher(IOptions<PasswordHashingSettings> settings)
    {
        _iterations = Math.Max(1, settings.Value.Iterations);
    }

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, _iterations, Algorithm, HashSize);

        return $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}.{_iterations}";
    }

    public bool Verify(string password, string hash)
    {
        var parts = hash.Split('.');
        if (parts.Length != 3 || !int.TryParse(parts[2], out var iterations) || iterations < 1)
            return false;

        byte[] salt;
        byte[] storedHash;
        try
        {
            salt = Convert.FromBase64String(parts[0]);
            storedHash = Convert.FromBase64String(parts[1]);
        }
        catch (FormatException)
        {
            return false;
        }

        // An empty salt or hash would let any password through, so refuse anything that is not the shape we write.
        if (salt.Length != SaltSize || storedHash.Length != HashSize)
            return false;

        var computed = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, Algorithm, HashSize);

        return CryptographicOperations.FixedTimeEquals(computed, storedHash);
    }

    public bool NeedsRehash(string hash)
    {
        var parts = hash.Split('.');

        return parts.Length == 3 && int.TryParse(parts[2], out var iterations) && iterations < _iterations;
    }
}