using Microsoft.EntityFrameworkCore;
using MySite.Application.Admin;
using MySite.Domain.Identity;

namespace MySite.Infrastructure.Postgres.Persistence.Repositories;

/// <summary>Persists the single owner account and the owner's sessions.</summary>
internal sealed class AdminAuthRepository : IAdminAuthStore
{
    private const string AccountLockSql = "SELECT pg_advisory_xact_lock(742560913)";

    private readonly MySiteDbContext _context;

    public AdminAuthRepository(MySiteDbContext context)
    {
        _context = context;
    }

    public async Task LockAccountAsync(CancellationToken cancellationToken) =>
        await _context.Database.ExecuteSqlRawAsync(AccountLockSql, cancellationToken);

    public async Task<OwnerAccount?> GetAccountAsync(CancellationToken cancellationToken) =>
        await _context.OwnerAccounts
            .AsNoTracking()
            .OrderBy(account => account.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<OwnerAccount> SetPasswordAsync(
        PasswordCredential credential, DateTime utcNow, CancellationToken cancellationToken)
    {
        var now = DatabaseTime.FromUtc(utcNow);

        var account = await _context.OwnerAccounts
            .OrderBy(existing => existing.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (account is null)
        {
            account = OwnerAccount.Create(
                Guid.NewGuid(), credential.Hash, credential.Salt, credential.Iterations, now, now);
            _context.OwnerAccounts.Add(account);
        }
        else
        {
            account.ChangePassword(credential.Hash, credential.Salt, credential.Iterations, now);
        }

        // A new password ends every previous sign-in.
        await _context.AdminSessions.ExecuteDeleteAsync(cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        return account;
    }

    public async Task<AdminSession> CreateSessionAsync(
        AdminSession session, CancellationToken cancellationToken)
    {
        _context.AdminSessions.Add(session);
        await _context.SaveChangesAsync(cancellationToken);

        // Read the row back so the answer carries the timestamp precision the database stored.
        return await _context.AdminSessions
            .AsNoTracking()
            .SingleAsync(stored => stored.Id == session.Id, cancellationToken);
    }

    public async Task<AdminSession?> FindSessionAsync(
        string tokenHash, CancellationToken cancellationToken) =>
        await _context.AdminSessions
            .AsNoTracking()
            .SingleOrDefaultAsync(session => session.TokenHash == tokenHash, cancellationToken);

    public async Task RevokeSessionAsync(Guid sessionId, CancellationToken cancellationToken) =>
        await _context.AdminSessions
            .Where(session => session.Id == sessionId)
            .ExecuteDeleteAsync(cancellationToken);
}
