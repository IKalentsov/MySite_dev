using MySite.Domain.Identity;

namespace MySite.Application.Admin;

/// <summary>
/// Signs the single owner in and out. A successful sign-in creates a new server-side session with
/// an opaque random token; only the token's hash is stored. The session's lifetime is absolute and
/// every revoked, expired or unknown token answers the same way: no session.
/// </summary>
public sealed class AdminAuthService : IAdminAuthService
{
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(12);

    private readonly IAdminAuthStore _store;
    private readonly TimeProvider _timeProvider;

    public AdminAuthService(IAdminAuthStore store, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _store = store;
        _timeProvider = timeProvider;
    }

    public async Task<AdminLoginResult> LoginAsync(string? password, CancellationToken cancellationToken)
    {
        var account = await _store.GetAccountAsync(cancellationToken);

        if (account is null || string.IsNullOrEmpty(password))
        {
            PasswordHasher.VerifyDummy(password ?? string.Empty);
            return AdminLoginResult.Invalid();
        }

        var stored = new PasswordCredential(
            account.PasswordHash, account.PasswordSalt, account.PasswordIterations);

        if (!PasswordHasher.Verify(password, stored))
        {
            return AdminLoginResult.Invalid();
        }

        // PostgreSQL timestamptz keeps microseconds; answer with the value the row actually stores.
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        var now = new DateTime(
            utcNow.Ticks - (utcNow.Ticks % TimeSpan.TicksPerMicrosecond), utcNow.Kind);
        var token = AdminToken.Create();
        var session = AdminSession.Create(
            account.Id, AdminToken.Hash(token), now, now.Add(SessionLifetime));

        await _store.CreateSessionAsync(session, cancellationToken);

        return AdminLoginResult.Success(token, session.ExpiresAtUtc);
    }

    public async Task LogoutAsync(string? token, CancellationToken cancellationToken)
    {
        var hash = AdminToken.HashOrNull(token);
        if (hash is null)
        {
            return;
        }

        var session = await _store.FindSessionAsync(hash, cancellationToken);
        if (session is not null)
        {
            await _store.RevokeSessionAsync(session.Id, cancellationToken);
        }
    }

    public async Task<DateTime?> ValidateSessionAsync(string? token, CancellationToken cancellationToken)
    {
        var hash = AdminToken.HashOrNull(token);
        if (hash is null)
        {
            return null;
        }

        var session = await _store.FindSessionAsync(hash, cancellationToken);
        if (session is null)
        {
            return null;
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;

        return session.ExpiresAtUtc > now ? session.ExpiresAtUtc : null;
    }
}