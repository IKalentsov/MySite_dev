namespace MySite.Contracts.Admin;

/// <summary>The owner's sign-in request. The password is checked against the stored KDF result.</summary>
/// <param name="Password">The owner's plain-text password. Never logged and never echoed back.</param>
public sealed record AdminLoginRequest(string? Password);

/// <summary>The result of a successful sign-in.</summary>
/// <param name="Token">An opaque session token. Sent as a bearer token to the admin API only.</param>
/// <param name="ExpiresAtUtc">The absolute expiry of the session, in UTC.</param>
public sealed record AdminLoginResponse(string Token, DateTime ExpiresAtUtc);

/// <summary>The state of the current owner session.</summary>
/// <param name="ExpiresAtUtc">The absolute expiry of the session, in UTC.</param>
public sealed record AdminSessionResponse(DateTime ExpiresAtUtc);
