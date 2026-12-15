namespace MySite.Application.Admin;

/// <summary>Sets or replaces the single owner password and revokes every existing session.</summary>
public sealed class AdminAccountService : IAdminAccountService
{
    public const int MinPasswordLength = 12;

    private readonly IAdminAuthStore _store;
    private readonly TimeProvider _timeProvider;
    private readonly IAdminUnitOfWork _unitOfWork;

    public AdminAccountService(
        IAdminAuthStore store, TimeProvider timeProvider, IAdminUnitOfWork unitOfWork)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        _store = store;
        _timeProvider = timeProvider;
        _unitOfWork = unitOfWork;
    }

    public async Task<PasswordSetResult> SetPasswordAsync(
        string? password, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < MinPasswordLength)
        {
            return PasswordSetResult.Failure(
                $"The password must be at least {MinPasswordLength} characters long.");
        }

        var credential = PasswordHasher.Hash(password);

        await using var transaction = await _unitOfWork.BeginAsync(cancellationToken);
        await _store.LockAccountAsync(cancellationToken);
        await _store.SetPasswordAsync(credential, _timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return PasswordSetResult.Success();
    }
}
