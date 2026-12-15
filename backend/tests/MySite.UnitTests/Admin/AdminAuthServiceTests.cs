using MySite.Application.Admin;
using MySite.Domain.Identity;
using NSubstitute;
using Xunit;

namespace MySite.UnitTests.Admin;

/// <summary>
/// Owner sign-in and session rules with a substituted store: PBKDF2 credential round-trip, opaque
/// token hashing, the absolute 12-hour expiry, revocation on sign-out and the unified failure.
/// </summary>
public sealed class AdminAuthServiceTests
{
    private const string Password = "correct-horse-battery";
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 0, 0, 0, TimeSpan.Zero);

    private readonly IAdminAuthStore _store = Substitute.For<IAdminAuthStore>();
    private readonly FixedTimeProvider _time = new(Start);

    [Fact]
    public async Task SetPasswordStoresOnlyASaltedDerivedKey()
    {
        PasswordCredential? captured = null;
        _store.SetPasswordAsync(
                Arg.Do<PasswordCredential>(credential => captured = credential),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OwnerAccount.Create(
                Guid.NewGuid(), "placeholder", "placeholder", 1, Start.UtcDateTime, Start.UtcDateTime)));

        var account = new AdminAccountService(_store, _time, new TestUnitOfWork());
        var result = await account.SetPasswordAsync(Password, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.NotNull(captured);
        Assert.False(string.Equals(Password, captured.Hash, StringComparison.Ordinal));
        Assert.DoesNotContain(Password, captured.Salt, StringComparison.Ordinal);
        Assert.NotEmpty(captured.Salt);
        Assert.True(captured.Iterations >= 200_000);
        Assert.False(string.Equals(Password, captured.Hash, StringComparison.Ordinal));

        var second = new AdminAccountService(_store, _time, new TestUnitOfWork());
        await second.SetPasswordAsync(Password, TestContext.Current.CancellationToken);
        await _store.Received(2).SetPasswordAsync(
            Arg.Any<PasswordCredential>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("short")]
    [InlineData("12345678901")]
    [InlineData("            ")]
    [InlineData(null)]
    public async Task PasswordShorterThanTwelveCharactersIsRejected(string? password)
    {
        var account = new AdminAccountService(_store, _time, new TestUnitOfWork());

        var result = await account.SetPasswordAsync(password, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        await _store.DidNotReceiveWithAnyArgs().SetPasswordAsync(default!, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task SuccessfulLoginCreatesAHashedTwelveHourSession()
    {
        var credential = await CredentialForAsync(Password);
        _store.GetAccountAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<OwnerAccount?>(AccountWith(credential)));

        AdminSession? captured = null;
        _store.CreateSessionAsync(Arg.Any<AdminSession>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                captured = call.Arg<AdminSession>();
                return Task.FromResult(captured);
            });

        var service = new AdminAuthService(_store, _time, new TestUnitOfWork());
        var result = await service.LoginAsync(Password, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Token);
        Assert.Equal(Start.UtcDateTime.AddHours(12), result.ExpiresAtUtc);
        Assert.NotNull(captured);
        Assert.False(string.Equals(result.Token, captured.TokenHash, StringComparison.Ordinal));
        Assert.Equal(64, captured.TokenHash.Length);
        Assert.Equal(Start.UtcDateTime, captured.CreatedAtUtc);
        Assert.Equal(Start.UtcDateTime.AddHours(12), captured.ExpiresAtUtc);
    }

    [Fact]
    public async Task WrongPasswordIsRejectedWithoutCreatingASession()
    {
        var credential = await CredentialForAsync(Password);
        _store.GetAccountAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<OwnerAccount?>(AccountWith(credential)));

        var service = new AdminAuthService(_store, _time, new TestUnitOfWork());
        var result = await service.LoginAsync("not-the-password", TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Null(result.Token);
        await _store.DidNotReceiveWithAnyArgs().CreateSessionAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task LoginWithoutAnAccountFailsTheSameWay()
    {
        _store.GetAccountAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<OwnerAccount?>(null));

        var service = new AdminAuthService(_store, _time, new TestUnitOfWork());
        var result = await service.LoginAsync(Password, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Null(result.Token);
        await _store.DidNotReceiveWithAnyArgs().CreateSessionAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task SessionIsValidUntilItsAbsoluteExpiryAndNeverExtended()
    {
        var session = AdminSession.Create(
            Guid.NewGuid(), new string('A', 64), Start.UtcDateTime, Start.UtcDateTime.AddHours(12));
        _store.FindSessionAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AdminSession?>(session));

        var service = new AdminAuthService(_store, _time, new TestUnitOfWork());

        Assert.Equal(session.ExpiresAtUtc, await service.ValidateSessionAsync("token", TestContext.Current.CancellationToken));

        _time.Now = Start.AddHours(11);
        Assert.Equal(session.ExpiresAtUtc, await service.ValidateSessionAsync("token", TestContext.Current.CancellationToken));

        _time.Now = Start.AddHours(12);
        Assert.Null(await service.ValidateSessionAsync("token", TestContext.Current.CancellationToken));
        await _store.DidNotReceiveWithAnyArgs().CreateSessionAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UnknownOrEmptyTokenIsRejected()
    {
        _store.FindSessionAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AdminSession?>(null));

        var service = new AdminAuthService(_store, _time, new TestUnitOfWork());

        Assert.Null(await service.ValidateSessionAsync("forged", TestContext.Current.CancellationToken));
        Assert.Null(await service.ValidateSessionAsync(null, TestContext.Current.CancellationToken));
        Assert.Null(await service.ValidateSessionAsync("  ", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task LogoutRevokesTheStoredSession()
    {
        var token = "opaque-session-token";
        var session = AdminSession.Create(
            Guid.NewGuid(), TokenHash(token), Start.UtcDateTime, Start.UtcDateTime.AddHours(12));
        _store.FindSessionAsync(TokenHash(token), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AdminSession?>(session));

        var service = new AdminAuthService(_store, _time, new TestUnitOfWork());
        await service.LogoutAsync(token, TestContext.Current.CancellationToken);

        await _store.Received(1).RevokeSessionAsync(session.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LogoutWithAnUnknownTokenDoesNothing()
    {
        _store.FindSessionAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AdminSession?>(null));

        var service = new AdminAuthService(_store, _time, new TestUnitOfWork());
        await service.LogoutAsync("unknown", TestContext.Current.CancellationToken);

        await _store.DidNotReceiveWithAnyArgs().RevokeSessionAsync(Guid.Empty, TestContext.Current.CancellationToken);
    }

    private async Task<PasswordCredential> CredentialForAsync(string password)
    {
        PasswordCredential? captured = null;
        _store.SetPasswordAsync(
                Arg.Do<PasswordCredential>(credential => captured = credential),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OwnerAccount.Create(
                Guid.NewGuid(), "placeholder", "placeholder", 1, Start.UtcDateTime, Start.UtcDateTime)));

        var account = new AdminAccountService(_store, _time, new TestUnitOfWork());
        await account.SetPasswordAsync(password, TestContext.Current.CancellationToken);

        return captured!;
    }

    private static OwnerAccount AccountWith(PasswordCredential credential) =>
        OwnerAccount.Create(
            Guid.NewGuid(),
            credential.Hash,
            credential.Salt,
            credential.Iterations,
            Start.UtcDateTime,
            Start.UtcDateTime);

    private static string TokenHash(string token) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));
}