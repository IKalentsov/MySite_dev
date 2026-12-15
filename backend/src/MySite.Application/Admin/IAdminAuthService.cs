namespace MySite.Application.Admin;

/// <summary>The owner sign-in, sign-out and session-check scenarios.</summary>
public interface IAdminAuthService
{
    Task<AdminLoginResult> LoginAsync(string? password, CancellationToken cancellationToken);

    Task LogoutAsync(string? token, CancellationToken cancellationToken);

    /// <summary>Returns the session's absolute expiry, or null when the session is not valid.</summary>
    Task<DateTime?> ValidateSessionAsync(string? token, CancellationToken cancellationToken);
}
