using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MySite.Domain.Content;
using Xunit;

namespace MySite.IntegrationTests;

internal sealed record NewProject(
    Guid Id,
    int Year,
    int SortOrder,
    string? RuTitle = null,
    string? EnTitle = null,
    bool IsPublished = true,
    string[]? Stack = null);

internal static class ContentTestData
{
    private static readonly DateTime Now = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    internal static Guid Id(int value) =>
        new($"00000000-0000-0000-0000-{value.ToString("D12", CultureInfo.InvariantCulture)}");

    internal static async Task AddProjectsAsync(
        PostgresContainerFixture fixture, params NewProject[] projects)
    {
        await using var context = fixture.CreateContext();

        foreach (var spec in projects)
        {
            var project = Project.Create(
                spec.Id,
                $"https://example.com/{spec.Id:N}",
                spec.Year,
                spec.SortOrder,
                spec.IsPublished,
                Now,
                Now);

            var texts = new List<ProjectText>();

            if (spec.RuTitle is not null)
            {
                texts.Add(new ProjectText(Locale.Ru, spec.RuTitle, spec.RuTitle + " summary"));
            }

            if (spec.EnTitle is not null)
            {
                texts.Add(new ProjectText(Locale.En, spec.EnTitle, spec.EnTitle + " summary"));
            }

            project.ReplaceTexts(texts);
            project.ReplaceStack(spec.Stack ?? []);

            context.Projects.Add(project);
            context.Set<ProjectTranslation>().AddRange(project.Translations);
            context.Set<ProjectStackItem>().AddRange(project.Stack);
        }

        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
