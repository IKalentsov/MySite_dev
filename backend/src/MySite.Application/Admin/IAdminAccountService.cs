namespace MySite.Application.Admin;

/// <summary>Sets or replaces the single owner password.</summary>
public interface IAdminAccountService
{
    Task<PasswordSetResult> SetPasswordAsync(string? password, CancellationToken cancellationToken);
}
