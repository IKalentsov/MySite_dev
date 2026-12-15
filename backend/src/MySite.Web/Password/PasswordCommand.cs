using System.Data.Common;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MySite.Application.Admin;

namespace MySite.Web.Password;

/// <summary>
/// The "password" command that sets or replaces the single owner password. The password is read
/// from the terminal without echo or from redirected stdin, never from an argument, and it is
/// never printed. A successful run revokes every existing session.
/// </summary>
public static class PasswordCommand
{
    /// <summary>The verb that triggers this command.</summary>
    public const string Verb = "password";

    /// <summary>Returns true when the first argument is the password verb.</summary>
    /// <param name="args">The command-line arguments passed to the application.</param>
    public static bool IsRequested(string[] args) =>
        args.Length > 0 && string.Equals(args[0], Verb, StringComparison.Ordinal);

    /// <summary>Runs the password command.</summary>
    /// <param name="services">The service provider to resolve the account scenario from.</param>
    /// <param name="args">The full command-line arguments.</param>
    /// <param name="readPassword">Reads the password from the terminal or redirected input.</param>
    /// <param name="output">The standard output.</param>
    /// <param name="error">The error output.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Zero on success, one on invalid input, two on a database failure.</returns>
    public static async Task<int> RunAsync(
        IServiceProvider services,
        string[] args,
        Func<CancellationToken, Task<string?>> readPassword,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(readPassword);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        if (args.Length > 1)
        {
            await error.WriteLineAsync(
                "The 'password' command takes no arguments: the password is read from the terminal or redirected stdin, never from the command line.",
                cancellationToken);
            return 1;
        }

        var password = await readPassword(cancellationToken);
        if (password is null)
        {
            await error.WriteLineAsync("No password was provided.", cancellationToken);
            return 1;
        }

        try
        {
            var service = services.GetRequiredService<IAdminAccountService>();
            var result = await service.SetPasswordAsync(password, cancellationToken);

            if (!result.Succeeded)
            {
                await error.WriteLineAsync(result.Error ?? "The password was rejected.", cancellationToken);
                return 1;
            }

            await output.WriteLineAsync(
                "Owner password set. All existing sessions have been revoked.", cancellationToken);
            return 0;
        }
        catch (DbUpdateException exception)
        {
            return await ReportDatabaseFailureAsync(exception, error, cancellationToken);
        }
        catch (DbException exception)
        {
            return await ReportDatabaseFailureAsync(exception, error, cancellationToken);
        }
    }

    /// <summary>Reads the password without echo, or one line from redirected stdin.</summary>
    /// <param name="cancellationToken">Stops waiting for redirected input.</param>
    public static async Task<string?> ReadPasswordAsync(CancellationToken cancellationToken)
    {
        if (Console.IsInputRedirected)
        {
            return await Console.In.ReadLineAsync(cancellationToken);
        }

        await Console.Error.WriteAsync("New owner password: ", cancellationToken);
        var buffer = new StringBuilder();

        while (true)
        {
            var key = Console.ReadKey(intercept: true);

            if (key.Key == ConsoleKey.Enter)
            {
                await Console.Error.WriteLineAsync(ReadOnlyMemory<char>.Empty, cancellationToken);
                return buffer.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (buffer.Length > 0)
                {
                    buffer.Length--;
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                buffer.Append(key.KeyChar);
            }
        }
    }

    private static async Task<int> ReportDatabaseFailureAsync(
        Exception exception, TextWriter error, CancellationToken cancellationToken)
    {
        await error.WriteLineAsync(
            $"The password could not be saved to the database: {exception.Message}", cancellationToken);
        return 2;
    }
}