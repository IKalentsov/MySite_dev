namespace MySite.Application.Admin;

/// <summary>
/// The transaction boundary of an admin use case. The use case decides when a business operation
/// begins and commits; the infrastructure supplies the concrete transaction.
/// </summary>
public interface IAdminUnitOfWork
{
    /// <summary>Begins a transaction and returns the handle that owns its commit.</summary>
    Task<IAdminTransaction> BeginAsync(CancellationToken cancellationToken);
}

/// <summary>A transaction started by a use case. Disposing without a commit rolls it back.</summary>
public interface IAdminTransaction : IAsyncDisposable
{
    /// <summary>Commits the transaction.</summary>
    Task CommitAsync(CancellationToken cancellationToken);
}
