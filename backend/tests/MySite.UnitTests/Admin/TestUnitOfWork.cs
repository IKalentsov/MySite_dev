using MySite.Application.Admin;

namespace MySite.UnitTests.Admin;

/// <summary>A unit of work that starts immediately-committable transactions for substituted stores.</summary>
internal sealed class TestUnitOfWork : IAdminUnitOfWork
{
    public Task<IAdminTransaction> BeginAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IAdminTransaction>(new TestTransaction());

    private sealed class TestTransaction : IAdminTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
