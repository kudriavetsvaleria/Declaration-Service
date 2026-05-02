using System.Security.Cryptography;
using System.Text;

namespace DeclarationService.Application.Security;

/// <summary>
/// PBKDF2-based password hashing with HMAC-SHA256.
/// Format stored in DB: Base64(salt):Base64(hash)
/// </summary>
public static class PasswordHasher
{
    private const int SaltBytes        = 16;
    private const int HashBytes        = 32;
    private const int Iterations       = 100_000;
    private static readonly HashAlgorithmName Algorithm = HashAlgorithmName.SHA256;

    public static string Hash(string password)
    {
        if (string.IsNullOrEmpty(password))
            throw new ArgumentException("Password cannot be empty.", nameof(password));

        byte[] salt = new byte[SaltBytes];
        using (var rng = RandomNumberGenerator.Create())
            rng.GetBytes(salt);

        using var pbkdf2 = new Rfc2898DeriveBytes(password, salt, Iterations, Algorithm);
        return $"{Convert.ToBase64String(salt)}:{Convert.ToBase64String(pbkdf2.GetBytes(HashBytes))}";
    }

    public static bool Verify(string password, string storedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(storedHash))
            return false;

        var parts = storedHash.Split(':');
        if (parts.Length != 2)
            return VerifyLegacy(password, storedHash);

        try
        {
            byte[] salt            = Convert.FromBase64String(parts[0]);
            byte[] storedHashBytes = Convert.FromBase64String(parts[1]);
            using var pbkdf2 = new Rfc2898DeriveBytes(password, salt, Iterations, Algorithm);
            return CryptographicOperations.FixedTimeEquals(pbkdf2.GetBytes(HashBytes), storedHashBytes);
        }
        catch
        {
            return false;
        }
    }

    // Legacy SHA256 hashes from early versions — read-only, never written.
    private static bool VerifyLegacy(string password, string hash)
    {
        try
        {
            using var sha256 = SHA256.Create();
            var computed = Convert.ToBase64String(sha256.ComputeHash(Encoding.UTF8.GetBytes(password)));
            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(computed),
                Encoding.UTF8.GetBytes(hash));
        }
        catch
        {
            return false;
        }
    }
}
