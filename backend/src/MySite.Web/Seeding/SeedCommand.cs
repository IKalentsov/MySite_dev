using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MySite.Application.Content.Seeding;

namespace MySite.Web.Seeding;

/// <summary>Implements the "seed" command that reads a content file and previews or applies it.</summary>
public static class SeedCommand
{
    /// <summary>The verb that triggers this command.</summary>
    public const string Verb = "seed";

    /// <summary>Returns true when the first argument is the seed verb.</summary>
    /// <param name="args">The command-line arguments passed to the application.</param>
    /// <returns>True if the seed command is requested.</returns>
    public static bool IsRequested(string[] args)
    {
        return args.Length > 0 && string.Equals(args[0], Verb, StringComparison.Ordinal);
    }

    /// <summary>Runs the seed command: reads a file and previews or applies it.</summary>
    /// <param name="services">The service provider for resolving dependencies.</param>
    /// <param name="args">The full command-line arguments (verb + options).</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Zero on success, a non-zero exit code on failure.</returns>
    public static async Task<int> RunAsync(
        IServiceProvider services, string[] args, CancellationToken cancellationToken)
    {
        var mode = args switch
        {
            [Verb, "--file", _] => SeedMode.CreateOnly,
            [Verb, "--file", _, "--preview"] or [Verb, "--preview", "--file", _] => SeedMode.Preview,
            [Verb, "--file", _, "--confirm"] or [Verb, "--confirm", "--file", _] => SeedMode.Confirmed,
            _ => (SeedMode?)null
        };

        if (mode is null)
        {
            await Console.Error.WriteLineAsync("Usage: seed --file <path> [--preview | --confirm]", cancellationToken);
            return 1;
        }

        var filePath = string.Equals(args[1], "--file", StringComparison.Ordinal) ? args[2] : args[3];
        string json;

        try
        {
            json = await File.ReadAllTextAsync(filePath, cancellationToken);
        }
        catch (IOException exception)
        {
            await Console.Error.WriteLineAsync(
                $"Cannot read file '{filePath}': {exception.Message}.", cancellationToken);
            return 1;
        }
        catch (UnauthorizedAccessException exception)
        {
            await Console.Error.WriteLineAsync(
                $"Access denied to file '{filePath}': {exception.Message}.", cancellationToken);
            return 1;
        }

        var fullFilePath = Path.GetFullPath(filePath);

        try
        {
            var service = services.GetRequiredService<ISeedContentService>();
            var result = await service.SeedAsync(json, mode.Value, cancellationToken);

            if (result.Status == SeedContentStatus.Invalid)
            {
                foreach (var error in result.Errors)
                {
                    await Console.Error.WriteLineAsync(error, cancellationToken);
                }

                return 1;
            }

            var outcome = result.Outcome!;

            var action = result.Status == SeedContentStatus.Seeded ? "Applied" : "Preview (no writes)";
            await Console.Out.WriteLineAsync($"{action} from '{fullFilePath}'.", cancellationToken);
            string profileStatus;

            if (outcome.ProfileCreated)
            {
                profileStatus = "Profile: created.";
            }
            else if (outcome.ProfileUpdated)
            {
                profileStatus = "Profile: updated.";
            }
            else
            {
                profileStatus = "Profile: unchanged.";
            }

            await Console.Out.WriteLineAsync(profileStatus, cancellationToken);

            await Console.Out.WriteLineAsync(
                $"Projects: created {Count(outcome.ProjectsCreated)}, updated {Count(outcome.ProjectsUpdated)}, unchanged {Count(outcome.ProjectsUnchanged)}.", cancellationToken);

            foreach (var detail in outcome.Details)
            {
                await Console.Out.WriteLineAsync(detail, cancellationToken);
            }

            var gaps = result.TranslationGaps;
            if (gaps.Count == 0)
            {
                await Console.Out.WriteLineAsync("Translation gaps (deliberate): none", cancellationToken);
            }
            else
            {
                await Console.Out.WriteLineAsync(
                    "Translation gaps (deliberate): " + string.Join("; ", gaps), cancellationToken);
            }

            var absent = outcome.AbsentProjectLinks;
            if (absent.Count == 0)
            {
                await Console.Out.WriteLineAsync("Projects in the database but not in the file: none", cancellationToken);
            }
            else
            {
                await Console.Out.WriteLineAsync(
                    "Projects in the database but not in the file: " + string.Join("; ", absent), cancellationToken);
            }

            if (result.Status == SeedContentStatus.ConfirmationRequired)
            {
                await Console.Error.WriteLineAsync("No changes saved. Review the plan and rerun with --confirm to overwrite.", cancellationToken);
                return 1;
            }

            return 0;
        }
        catch (DbUpdateException exception)
        {
            return await ReportDatabaseFailureAsync(exception, cancellationToken);
        }
        catch (DbException exception)
        {
            return await ReportDatabaseFailureAsync(exception, cancellationToken);
        }
    }

    private static async Task<int> ReportDatabaseFailureAsync(
        Exception exception, CancellationToken cancellationToken)
    {
        await Console.Error.WriteLineAsync(
            $"The seed failed while accessing the database: {exception.Message}.", cancellationToken);
        return 2;
    }

    private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);
}
