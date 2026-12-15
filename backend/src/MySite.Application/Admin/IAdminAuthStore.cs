using MySite.Domain.Identity;

namespace MySite.Application.Admin;

/// <summary>Stores the single owner account and the owner's sessions.</summary>
public interface IAdminAuthStore
{
    Task<OwnerAccount?> GetAccountAsync(CancellationToken cancellationToken);

    /// <summary>Creates or replaces the single owner account and revokes every existing session.</summary>
    Task<OwnerAccount> SetPasswordAsync(
        PasswordCredential credential, DateTime utcNow, CancellationToken cancellationToken);

    Task CreateSessionAsync(AdminSession session, CancellationToken cancellationToken);

    Task<AdminSession?> FindSessionAsync(string tokenHash, CancellationToken cancellationToken);

    Task RevokeSessionAsync(Guid sessionId, CancellationToken cancellationToken);
}
