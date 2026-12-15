namespace MySite.Application.Admin;

/// <summary>Sets or replaces the single owner password and revokes every existing session.</summary>
public sealed class AdminAccountService : IAdminAccountService
{
    public const int MinPasswordLength = 12;

    private readonly IAdminAuthStore _store;
    private readonly TimeProvider _timeProvider;

    public AdminAccountService(IAdminAuthStore store, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _store = store;
        _timeProvider = timeProvider;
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
        await _store.SetPasswordAsync(credential, _timeProvider.GetUtcNow().UtcDateTime, cancellationToken);

        return PasswordSetResult.Success();
    }
}
