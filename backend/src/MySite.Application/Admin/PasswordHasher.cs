using System.Security.Cryptography;

namespace MySite.Application.Admin;

/// <summary>
/// Salted PBKDF2-HMAC-SHA256 password hashing using the platform implementation. The derived key
/// and the salt are compared and stored, the plain-text password is never kept.
/// </summary>
internal static class PasswordHasher
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 210_000;

    private static readonly PasswordCredential Dummy = new(
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(HashSize)),
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(SaltSize)),
        Iterations);

    internal static PasswordCredential Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);

        return new(Convert.ToBase64String(hash), Convert.ToBase64String(salt), Iterations);
    }

    internal static bool Verify(string password, PasswordCredential stored)
    {
        var salt = Convert.FromBase64String(stored.Salt);
        var expected = Convert.FromBase64String(stored.Hash);
        var actual = Rfc2898DeriveBytes.Pbkdf2(
            password, salt, stored.Iterations, HashAlgorithmName.SHA256, expected.Length);

        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    /// <summary>Spends the same KDF effort when there is no account, so timing does not reveal it.</summary>
    internal static void VerifyDummy(string password) => _ = Verify(password, Dummy);
}
