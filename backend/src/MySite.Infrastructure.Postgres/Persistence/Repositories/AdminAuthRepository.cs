using Microsoft.EntityFrameworkCore;
using MySite.Application.Admin;
using MySite.Domain.Identity;

namespace MySite.Infrastructure.Postgres.Persistence.Repositories;

/// <summary>Persists the single owner account and the owner's sessions.</summary>
internal sealed class AdminAuthRepository : IAdminAuthStore
{
    private readonly MySiteDbContext _context;

    public AdminAuthRepository(MySiteDbContext context)
    {
        _context = context;
    }

    public async Task<OwnerAccount?> GetAccountAsync(CancellationToken cancellationToken) =>
        await _context.OwnerAccounts
            .AsNoTracking()
            .OrderBy(account => account.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<OwnerAccount> SetPasswordAsync(
        PasswordCredential credential, DateTime utcNow, CancellationToken cancellationToken)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        // Serialise concurrent password commands so the single-account invariant also holds on an
        // empty database: the transaction-scoped advisory lock is released on commit or rollback.
        await _context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(742560913)", cancellationToken);

        var account = await _context.OwnerAccounts
            .OrderBy(existing => existing.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (account is null)
        {
            account = OwnerAccount.Create(
                Guid.NewGuid(), credential.Hash, credential.Salt, credential.Iterations, utcNow, utcNow);
            _context.OwnerAccounts.Add(account);
        }
        else
        {
            account.ChangePassword(credential.Hash, credential.Salt, credential.Iterations, utcNow);
        }

        // A new password ends every previous sign-in.
        await _context.AdminSessions.ExecuteDeleteAsync(cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return account;
    }

    public async Task CreateSessionAsync(AdminSession session, CancellationToken cancellationToken)
    {
        _context.AdminSessions.Add(session);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<AdminSession?> FindSessionAsync(
        string tokenHash, CancellationToken cancellationToken) =>
        await _context.AdminSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(session => session.TokenHash == tokenHash, cancellationToken);

    public async Task RevokeSessionAsync(Guid sessionId, CancellationToken cancellationToken) =>
        await _context.AdminSessions
            .Where(session => session.Id == sessionId)
            .ExecuteDeleteAsync(cancellationToken);
}
