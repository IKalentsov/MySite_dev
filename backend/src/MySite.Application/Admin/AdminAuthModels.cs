namespace MySite.Application.Admin;

/// <summary>The salted password KDF result as it is stored.</summary>
/// <param name="Hash">The Base64-encoded derived key.</param>
/// <param name="Salt">The Base64-encoded random salt.</param>
/// <param name="Iterations">The number of KDF iterations.</param>
public sealed record PasswordCredential(string Hash, string Salt, int Iterations);

/// <summary>The result of an owner sign-in attempt.</summary>
/// <param name="Succeeded">Whether a session was created.</param>
/// <param name="Token">The opaque session token, only on success.</param>
/// <param name="ExpiresAtUtc">The absolute session expiry, only on success.</param>
public sealed record AdminLoginResult(bool Succeeded, string? Token, DateTime? ExpiresAtUtc)
{
    public static AdminLoginResult Invalid() => new(false, null, null);

    public static AdminLoginResult Success(string token, DateTime expiresAtUtc) => new(true, token, expiresAtUtc);
}

/// <summary>The result of setting the owner password.</summary>
/// <param name="Succeeded">Whether the password was stored.</param>
/// <param name="Error">A message for the operator when the password was rejected.</param>
public sealed record PasswordSetResult(bool Succeeded, string? Error)
{
    public static PasswordSetResult Success() => new(true, null);

    public static PasswordSetResult Failure(string error) => new(false, error);
}
