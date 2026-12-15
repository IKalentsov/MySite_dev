using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySite.Application;
using MySite.Application.Admin;
using MySite.Infrastructure.Postgres;
using Xunit;

namespace MySite.IntegrationTests;

/// <summary>
/// Owner credentials and sessions against real PostgreSQL: one salted KDF record, a hashed opaque
/// session, a password change that revokes every previous session, and the session lifetime.
/// </summary>
[Collection(PostgresCollectionDefinition.Name)]
public sealed class AdminAuthIntegrationTests : IAsyncLifetime
{
    private const string FirstPassword = "first-ephemeral-password";
    private const string SecondPassword = "second-ephemeral-password";

    private readonly PostgresContainerFixture _fixture;
    private ServiceProvider? _provider;

    public AdminAuthIntegrationTests(PostgresContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async ValueTask InitializeAsync()
    {
        await _fixture.ResetAsync();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["ConnectionStrings:DefaultConnection"] = _fixture.ConnectionString
            })
            .Build();

        var services = new ServiceCollection();
        services.AddApplication();
        services.AddInfrastructure(configuration);
        _provider = services.BuildServiceProvider();
    }

    public async ValueTask DisposeAsync()
    {
        if (_provider is not null)
        {
            await _provider.DisposeAsync();
        }
    }

    [Fact]
    public async Task PasswordChangeKeepsOneAccountAndRevokesEveryPreviousSession()
    {
        var ct = TestContext.Current.CancellationToken;

        var setFirst = await AccountAsync((account, _) => account.SetPasswordAsync(FirstPassword, ct));
        Assert.True(setFirst.Succeeded);

        var firstLogin = await AuthAsync((auth, _) => auth.LoginAsync(FirstPassword, ct));
        Assert.True(firstLogin.Succeeded);
        var firstToken = firstLogin.Token!;
        Assert.NotNull(await AuthAsync((auth, _) => auth.ValidateSessionAsync(firstToken, ct)));

        await using (var context = _fixture.CreateContext())
        {
            var stored = await context.OwnerAccounts.AsNoTracking().SingleAsync(ct);
            Assert.False(string.Equals(FirstPassword, stored.PasswordHash, StringComparison.Ordinal));
            Assert.DoesNotContain(FirstPassword, stored.PasswordHash, StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(stored.PasswordSalt));
            Assert.True(stored.PasswordIterations >= 200_000);
            Assert.Equal(1, await context.AdminSessions.CountAsync(ct));
            var session = await context.AdminSessions.AsNoTracking().SingleAsync(ct);
            Assert.False(string.Equals(firstToken, session.TokenHash, StringComparison.Ordinal));
            Assert.Equal(64, session.TokenHash.Length);
            Assert.Equal(session.CreatedAtUtc.AddHours(3), session.ExpiresAtUtc);
            Assert.Equal(session.CreatedAtUtc, session.UpdatedAtUtc);
        }

        var setSecond = await AccountAsync((account, _) => account.SetPasswordAsync(SecondPassword, ct));
        Assert.True(setSecond.Succeeded);

        await using (var context = _fixture.CreateContext())
        {
            Assert.Equal(1, await context.OwnerAccounts.CountAsync(ct));
        }

        Assert.Null(await AuthAsync((auth, _) => auth.ValidateSessionAsync(firstToken, ct)));
        var oldPassword = await AuthAsync((auth, _) => auth.LoginAsync(FirstPassword, ct));
        Assert.False(oldPassword.Succeeded);
        var newPassword = await AuthAsync((auth, _) => auth.LoginAsync(SecondPassword, ct));
        Assert.True(newPassword.Succeeded);
        Assert.NotNull(await AuthAsync((auth, _) => auth.ValidateSessionAsync(newPassword.Token, ct)));
    }

    [Fact]
    public async Task LoginDuringPasswordChangeNeverLeavesAValidSessionForTheOldPassword()
    {
        var ct = TestContext.Current.CancellationToken;
        var previousPassword = "concurrent-previous-password-1";
        await AccountAsync((account, _) => account.SetPasswordAsync(previousPassword, ct));

        for (var iteration = 0; iteration < 3; iteration++)
        {
            var nextPassword = $"concurrent-next-password-{iteration + 1}";
            var start = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            async Task<MySite.Application.Admin.AdminLoginResult> LoginAsync()
            {
                await start.Task;
                await using var scope = _provider!.CreateAsyncScope();
                var auth = scope.ServiceProvider.GetRequiredService<IAdminAuthService>();
                return await auth.LoginAsync(previousPassword, ct);
            }

            async Task ChangePasswordAsync()
            {
                await start.Task;
                await using var scope = _provider!.CreateAsyncScope();
                var account = scope.ServiceProvider.GetRequiredService<IAdminAccountService>();
                var changed = await account.SetPasswordAsync(nextPassword, ct);
                Assert.True(changed.Succeeded);
            }

            var loginTask = LoginAsync();
            var changeTask = ChangePasswordAsync();
            start.SetResult(true);
            await Task.WhenAll(loginTask, changeTask);
            var login = await loginTask;

            if (login.Succeeded)
            {
                Assert.Null(await AuthAsync((auth, _) => auth.ValidateSessionAsync(login.Token, ct)));
            }

            Assert.False((await AuthAsync((auth, _) => auth.LoginAsync(previousPassword, ct))).Succeeded);
            Assert.True((await AuthAsync((auth, _) => auth.LoginAsync(nextPassword, ct))).Succeeded);

            previousPassword = nextPassword;
        }
    }

    [Fact]
    public async Task ShortPasswordIsRejectedAndLeavesTheAccountAndSessionsIntact()
    {
        var ct = TestContext.Current.CancellationToken;
        await AccountAsync((account, _) => account.SetPasswordAsync(FirstPassword, ct));
        var login = await AuthAsync((auth, _) => auth.LoginAsync(FirstPassword, ct));

        var rejected = await AccountAsync((account, _) => account.SetPasswordAsync("short-pass", ct));

        Assert.False(rejected.Succeeded);
        Assert.NotNull(rejected.Error);
        Assert.NotNull(await AuthAsync((auth, _) => auth.ValidateSessionAsync(login.Token, ct)));
        Assert.True((await AuthAsync((auth, _) => auth.LoginAsync(FirstPassword, ct))).Succeeded);

        await using var context = _fixture.CreateContext();
        Assert.Equal(1, await context.OwnerAccounts.CountAsync(ct));
    }

    [Fact]
    public async Task LoginFailsWhenNoOwnerAccountExists()
    {
        var ct = TestContext.Current.CancellationToken;

        var result = await AuthAsync((auth, _) => auth.LoginAsync(FirstPassword, ct));

        Assert.False(result.Succeeded);
        Assert.Null(result.Token);
        await using var context = _fixture.CreateContext();
        Assert.Equal(0, await context.AdminSessions.CountAsync(ct));
    }

    [Fact]
    public async Task KnownTokenIsRejectedAfterLogout()
    {
        var ct = TestContext.Current.CancellationToken;
        await AccountAsync((account, _) => account.SetPasswordAsync(FirstPassword, ct));
        var login = await AuthAsync((auth, _) => auth.LoginAsync(FirstPassword, ct));
        Assert.NotNull(await AuthAsync((auth, _) => auth.ValidateSessionAsync(login.Token, ct)));

        await AuthVoidAsync((auth, _) => auth.LogoutAsync(login.Token, ct));

        Assert.Null(await AuthAsync((auth, _) => auth.ValidateSessionAsync(login.Token, ct)));
        await using var context = _fixture.CreateContext();
        Assert.Equal(0, await context.AdminSessions.CountAsync(ct));
    }

    private async Task<T> AccountAsync<T>(Func<IAdminAccountService, CancellationToken, Task<T>> action)
    {
        await using var scope = _provider!.CreateAsyncScope();
        return await action(
            scope.ServiceProvider.GetRequiredService<IAdminAccountService>(),
            TestContext.Current.CancellationToken);
    }

    private async Task AuthVoidAsync(Func<IAdminAuthService, CancellationToken, Task> action)
    {
        await using var scope = _provider!.CreateAsyncScope();
        await action(
            scope.ServiceProvider.GetRequiredService<IAdminAuthService>(),
            TestContext.Current.CancellationToken);
    }

    private async Task<T> AuthAsync<T>(Func<IAdminAuthService, CancellationToken, Task<T>> action)
    {
        await using var scope = _provider!.CreateAsyncScope();
        return await action(
            scope.ServiceProvider.GetRequiredService<IAdminAuthService>(),
            TestContext.Current.CancellationToken);
    }
}
