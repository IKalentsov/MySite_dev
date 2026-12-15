using Microsoft.EntityFrameworkCore.Storage;
using MySite.Application.Admin;

namespace MySite.Infrastructure.Postgres.Persistence;

/// <summary>Starts the database transaction that an admin use case owns.</summary>
internal sealed class AdminUnitOfWork : IAdminUnitOfWork
{
    private readonly MySiteDbContext _context;

    public AdminUnitOfWork(MySiteDbContext context)
    {
        _context = context;
    }

    public async Task<IAdminTransaction> BeginAsync(CancellationToken cancellationToken) =>
        new AdminTransaction(await _context.Database.BeginTransactionAsync(cancellationToken));

    private sealed class AdminTransaction : IAdminTransaction
    {
        private readonly IDbContextTransaction _transaction;

        public AdminTransaction(IDbContextTransaction transaction)
        {
            _transaction = transaction;
        }

        public Task CommitAsync(CancellationToken cancellationToken) =>
            _transaction.CommitAsync(cancellationToken);

        public ValueTask DisposeAsync() => _transaction.DisposeAsync();
    }
}
