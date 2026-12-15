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
    private readonly IAdminUnitOfWork _unitOfWork;

    public AdminAuthService(
        IAdminAuthStore store, TimeProvider timeProvider, IAdminUnitOfWork unitOfWork)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        _store = store;
        _timeProvider = timeProvider;
        _unitOfWork = unitOfWork;
    }

    public async Task<AdminLoginResult> LoginAsync(string? password, CancellationToken cancellationToken)
    {
        // The account lock and the session insert share one transaction: a password change either
        // happened before this sign-in (so the old password no longer verifies) or after it (so
        // the new session is revoked with all the others).
        await using var transaction = await _unitOfWork.BeginAsync(cancellationToken);
        await _store.LockAccountAsync(cancellationToken);

        var account = await _store.GetAccountAsync(cancellationToken);

        if (account is null || string.IsNullOrEmpty(password))
        {
            await transaction.CommitAsync(cancellationToken);
            PasswordHasher.VerifyDummy(password ?? string.Empty);
            return AdminLoginResult.Invalid();
        }

        var stored = new PasswordCredential(
            account.PasswordHash, account.PasswordSalt, account.PasswordIterations);

        if (!PasswordHasher.Verify(password, stored))
        {
            await transaction.CommitAsync(cancellationToken);
            return AdminLoginResult.Invalid();
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var token = AdminToken.Create();
        var session = AdminSession.Create(
            account.Id, AdminToken.Hash(token), now, now.Add(SessionLifetime));
        var saved = await _store.CreateSessionAsync(session, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return AdminLoginResult.Success(token, saved.ExpiresAtUtc);
    }

    public async Task LogoutAsync(string? token, CancellationToken cancellationToken)
    {
        var hash = AdminToken.HashOrNull(token);
        if (hash is null)
        {
            return;
        }

        await using var transaction = await _unitOfWork.BeginAsync(cancellationToken);
        var session = await _store.FindSessionAsync(hash, cancellationToken);

        if (session is not null)
        {
            await _store.RevokeSessionAsync(session.Id, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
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
