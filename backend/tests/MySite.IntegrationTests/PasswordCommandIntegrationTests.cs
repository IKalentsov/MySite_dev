using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySite.Application;
using MySite.Application.Admin;
using MySite.Infrastructure.Postgres;
using MySite.Web.Password;
using Xunit;

namespace MySite.IntegrationTests;

/// <summary>
/// The password command against real PostgreSQL through the production DI composition: it creates
/// or replaces the single owner account, rejects a too-short password, prints no secret and
/// revokes every previous session.
/// </summary>
[Collection(PostgresCollectionDefinition.Name)]
public sealed class PasswordCommandIntegrationTests : IAsyncLifetime
{
    private const string FirstPassword = "ephemeral-password-one";
    private const string SecondPassword = "ephemeral-password-two";

    private readonly PostgresContainerFixture _fixture;
    private ServiceProvider? _provider;

    public PasswordCommandIntegrationTests(PostgresContainerFixture fixture)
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
    public async Task CommandCreatesOneAccountPrintsNoPasswordAndAChangeRevokesSessions()
    {
        var ct = TestContext.Current.CancellationToken;

        var (exitCode, output, error) = await RunCommandAsync(FirstPassword);
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain(FirstPassword, output, StringComparison.Ordinal);
        Assert.DoesNotContain(FirstPassword, error, StringComparison.Ordinal);
        Assert.Empty(error);

        await using (var context = _fixture.CreateContext())
        {
            Assert.Equal(1, await context.OwnerAccounts.CountAsync(ct));
        }

        var firstLogin = await AuthAsync((auth, _) => auth.LoginAsync(FirstPassword, ct));
        Assert.True(firstLogin.Succeeded);

        var (secondExitCode, secondOutput, _) = await RunCommandAsync(SecondPassword);
        Assert.Equal(0, secondExitCode);
        Assert.DoesNotContain(SecondPassword, secondOutput, StringComparison.Ordinal);

        await using (var context = _fixture.CreateContext())
        {
            Assert.Equal(1, await context.OwnerAccounts.CountAsync(ct));
            Assert.Equal(0, await context.AdminSessions.CountAsync(ct));
        }

        Assert.False((await AuthAsync((auth, _) => auth.LoginAsync(FirstPassword, ct))).Succeeded);
        var secondLogin = await AuthAsync((auth, _) => auth.LoginAsync(SecondPassword, ct));
        Assert.True(secondLogin.Succeeded);
        Assert.Null(await AuthAsync((auth, _) => auth.ValidateSessionAsync(firstLogin.Token, ct)));
    }

    [Fact]
    public async Task TooShortPasswordIsRejectedWithExitCodeOneAndNoSecretInOutput()
    {
        var ct = TestContext.Current.CancellationToken;
        const string ShortPassword = "too-short";

        var (exitCode, output, error) = await RunCommandAsync(ShortPassword);

        Assert.Equal(1, exitCode);
        Assert.Contains("at least 12", error, StringComparison.Ordinal);
        Assert.DoesNotContain(ShortPassword, output, StringComparison.Ordinal);
        Assert.DoesNotContain(ShortPassword, error, StringComparison.Ordinal);

        await using var context = _fixture.CreateContext();
        Assert.Equal(0, await context.OwnerAccounts.CountAsync(ct));
    }

    private async Task<(int ExitCode, string Output, string Error)> RunCommandAsync(string password)
    {
        await using var scope = _provider!.CreateAsyncScope();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = await PasswordCommand.RunAsync(
            scope.ServiceProvider,
            [PasswordCommand.Verb],
            _ => Task.FromResult<string?>(password),
            output,
            error,
            TestContext.Current.CancellationToken);

        return (exitCode, output.ToString(), error.ToString());
    }

    private async Task<T> AuthAsync<T>(Func<IAdminAuthService, CancellationToken, Task<T>> action)
    {
        await using var scope = _provider!.CreateAsyncScope();
        return await action(
            scope.ServiceProvider.GetRequiredService<IAdminAuthService>(),
            TestContext.Current.CancellationToken);
    }
}
