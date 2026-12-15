using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MySite.Application.Admin;
using MySite.Web.Password;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace MySite.UnitTests.Web;

/// <summary>
/// The password command's contract without a database: no password as an argument, no password in
/// the output, exit codes, and delegation to the account scenario.
/// </summary>
public sealed class PasswordCommandTests
{
    private const string Secret = "ephemeral-test-password";

    [Fact]
    public async Task SuccessfulRunPrintsNeitherPasswordAndReturnsZero()
    {
        var service = Substitute.For<IAdminAccountService>();
        service.SetPasswordAsync(Secret, Arg.Any<CancellationToken>())
            .Returns(PasswordSetResult.Success());
        var (exitCode, output, error, readCalls) = await RunAsync(service, [PasswordCommand.Verb], Secret);

        Assert.Equal(0, exitCode);
        Assert.Equal(1, readCalls);
        Assert.DoesNotContain(Secret, output, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, error, StringComparison.Ordinal);
        Assert.Contains("revoked", output, StringComparison.OrdinalIgnoreCase);
        await service.Received(1).SetPasswordAsync(Secret, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PasswordAsACommandLineArgumentIsRejectedBeforeReading()
    {
        var service = Substitute.For<IAdminAccountService>();
        var (exitCode, _, error, readCalls) = await RunAsync(
            service, [PasswordCommand.Verb, Secret], "unused-password-value");

        Assert.Equal(1, exitCode);
        Assert.Equal(0, readCalls);
        Assert.DoesNotContain(Secret, error, StringComparison.Ordinal);
        await service.DidNotReceiveWithAnyArgs().SetPasswordAsync(default!, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RejectedPasswordReturnsOneWithTheReasonAndNoSecret()
    {
        var service = Substitute.For<IAdminAccountService>();
        service.SetPasswordAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(PasswordSetResult.Failure("The password must be at least 12 characters long."));
        var (exitCode, output, error, _) = await RunAsync(service, [PasswordCommand.Verb], Secret);

        Assert.Equal(1, exitCode);
        Assert.Contains("at least 12", error, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, output, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MissingInputReturnsOne()
    {
        var service = Substitute.For<IAdminAccountService>();
        var (exitCode, _, error, _) = await RunAsync(service, [PasswordCommand.Verb], null);

        Assert.Equal(1, exitCode);
        Assert.Contains("No password", error, StringComparison.Ordinal);
        await service.DidNotReceiveWithAnyArgs().SetPasswordAsync(default!, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DatabaseFailureReturnsTwo()
    {
        var service = Substitute.For<IAdminAccountService>();
        service.SetPasswordAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateException("database is down"));
        var (exitCode, _, error, _) = await RunAsync(service, [PasswordCommand.Verb], Secret);

        Assert.Equal(2, exitCode);
        Assert.DoesNotContain(Secret, error, StringComparison.Ordinal);
    }

    private static async Task<(int ExitCode, string Output, string Error, int ReadCalls)> RunAsync(
        IAdminAccountService service, string[] args, string? input)
    {
        var services = new ServiceCollection();
        services.AddSingleton(service);
        await using var provider = services.BuildServiceProvider();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var readCalls = 0;

        var exitCode = await PasswordCommand.RunAsync(
            provider,
            args,
            _ =>
            {
                readCalls++;
                return Task.FromResult(input);
            },
            output,
            error,
            TestContext.Current.CancellationToken);

        return (exitCode, output.ToString(), error.ToString(), readCalls);
    }
}
