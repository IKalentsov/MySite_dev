using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySite.Application;
using MySite.Application.Content.Seeding;
using MySite.Domain.Content;
using MySite.Infrastructure.Postgres;
using MySite.Web.Seeding;
using Xunit;

namespace MySite.IntegrationTests;

/// <summary>
/// The seed path against a real PostgreSQL container: the service and the writer together, with
/// the production DI composition and the project's own migration, no in-memory substitute.
/// </summary>
[Collection(PostgresCollectionDefinition.Name)]
public sealed class SeedContentTests : IAsyncLifetime
{
    private const string ConnectionStringKey = "ConnectionStrings:DefaultConnection";

    private readonly PostgresContainerFixture _fixture;

    public SeedContentTests(PostgresContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async ValueTask InitializeAsync() => await _fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task FirstRunCreatesTheProfileAndTheProjects()
    {
        var result = await SeedAsync(SeedFiles.TwoProjects());

        Assert.Equal(SeedContentStatus.Seeded, result.Status);
        Assert.Empty(result.Errors);

        var outcome = result.Outcome!;
        Assert.True(outcome.ProfileCreated);
        Assert.False(outcome.ProfileUpdated);
        Assert.Equal(2, outcome.ProjectsCreated);
        Assert.Equal(0, outcome.ProjectsUpdated);
        Assert.Equal(0, outcome.ProjectsUnchanged);
        Assert.Empty(outcome.AbsentProjectLinks);

        var snapshot = await SnapshotAsync();
        Assert.Equal(1, snapshot.Profiles);
        Assert.Equal(2, snapshot.ProfileTranslations);
        Assert.Equal(2, snapshot.Projects);
        Assert.Equal(3, snapshot.ProjectTranslations);
        Assert.Equal(3, snapshot.StackItems);
    }

    [Fact]
    public async Task LongLinksRemainDistinctOnRepeatAndDuplicatesAreRejected()
    {
        var link = "https://example.com/" + System.Security.Cryptography.RandomNumberGenerator.GetHexString(8192);
        var json = SeedFiles.TwoProjects()
            .Replace(SeedFiles.FirstLink, link, StringComparison.Ordinal)
            .Replace(SeedFiles.SecondLink, link + "b", StringComparison.Ordinal);

        Assert.Equal(2, (await SeedAsync(json)).Outcome!.ProjectsCreated);
        var first = await ReadProjectAsync(link);
        Assert.Equal(2, (await SeedAsync(json)).Outcome!.ProjectsUnchanged);
        Assert.Equal(first.Id, (await ReadProjectAsync(link)).Id);
        Assert.Equal(link, first.Link);
        Assert.Equal(link + "b", (await ReadProjectAsync(link + "b")).Link);

        var duplicate = await SeedAsync(json.Replace(link + "b", link, StringComparison.Ordinal));
        Assert.Equal(SeedContentStatus.Invalid, duplicate.Status);
        Assert.Contains($"Duplicate project link '{link}'.", duplicate.Errors, StringComparer.Ordinal);
    }

    [Theory]
    [InlineData("https://EXAMPLE.com/one")]
    [InlineData("https://example.com/one/")]
    public async Task SeedKeepsDistinctLinkSpellings(string other)
    {
        var json = SeedFiles.TwoProjects().Replace(SeedFiles.SecondLink, other, StringComparison.Ordinal);
        Assert.Equal(2, (await SeedAsync(json)).Outcome!.ProjectsCreated);
        Assert.Equal(2, (await SeedAsync(json)).Outcome!.ProjectsUnchanged);
        Assert.NotEqual((await ReadProjectAsync(SeedFiles.FirstLink)).Id, (await ReadProjectAsync(other)).Id);
    }

    [Fact]
    public async Task SecondRunChangesNothing()
    {
        var json = SeedFiles.TwoProjects();
        await SeedAsync(json);
        var before = await SnapshotAsync();

        var result = await SeedAsync(json);
        var after = await SnapshotAsync();

        Assert.Equal(before, after);

        var outcome = result.Outcome!;
        Assert.False(outcome.ProfileCreated);
        Assert.False(outcome.ProfileUpdated);
        Assert.Equal(0, outcome.ProjectsCreated);
        Assert.Equal(0, outcome.ProjectsUpdated);
        Assert.Equal(2, outcome.ProjectsUnchanged);
        Assert.Empty(outcome.AbsentProjectLinks);
    }

    [Fact]
    public async Task AddedLocaleIsWrittenAndRemovedLocaleIsDeleted()
    {
        await SeedAsync(SeedFiles.OneProject(includeEnglish: false));
        Assert.Equal(1, (await SnapshotAsync()).ProjectTranslations);

        var added = await SeedAsync(SeedFiles.OneProject(includeEnglish: true));
        Assert.Equal(1, added.Outcome!.ProjectsUpdated);
        Assert.Equal(2, (await SnapshotAsync()).ProjectTranslations);

        var english = (await ReadProjectAsync(SeedFiles.FirstLink)).TranslationFor(Locale.En);
        Assert.NotNull(english);
        Assert.Equal("First project", english.Title);

        var removed = await SeedAsync(SeedFiles.OneProject(includeEnglish: false));
        Assert.Equal(1, removed.Outcome!.ProjectsUpdated);
        Assert.Equal(1, (await SnapshotAsync()).ProjectTranslations);
        var afterRemoval = await ReadProjectAsync(SeedFiles.FirstLink);
        Assert.DoesNotContain(afterRemoval.Translations, translation => translation.Locale.Equals(Locale.En));
        var fallback = afterRemoval.TranslationFor(Locale.En);
        Assert.NotNull(fallback);
        Assert.Equal(Locale.Ru, fallback.Locale);
    }

    [Fact]
    public async Task StackGrowsAndShrinks()
    {
        await SeedAsync(SeedFiles.OneProjectWithStack("a", "b"));
        Assert.Equal(2, (await SnapshotAsync()).StackItems);

        var grown = await SeedAsync(SeedFiles.OneProjectWithStack("a", "b", "c", "d"));
        Assert.Equal(1, grown.Outcome!.ProjectsUpdated);
        Assert.Equal(4, (await SnapshotAsync()).StackItems);

        var grownProject = await ReadProjectAsync(SeedFiles.FirstLink);
        string[] expectedStack = ["a", "b", "c", "d"];
        string[] grownNames = [.. grownProject.Stack.OrderBy(item => item.Position).Select(item => item.Name)];
        Assert.Equal(expectedStack, grownNames);

        var shrunk = await SeedAsync(SeedFiles.OneProjectWithStack("b"));
        Assert.Equal(1, shrunk.Outcome!.ProjectsUpdated);
        Assert.Equal(1, (await SnapshotAsync()).StackItems);

        var onlyItem = Assert.Single((await ReadProjectAsync(SeedFiles.FirstLink)).Stack);
        Assert.Equal("b", onlyItem.Name);
        Assert.Equal(0, onlyItem.Position);
    }

    [Fact]
    public async Task ProjectMissingFromTheFileIsReportedAndKept()
    {
        await SeedAsync(SeedFiles.TwoProjects());

        var result = await SeedAsync(SeedFiles.OneProject(includeEnglish: true));
        var outcome = result.Outcome!;

        Assert.Equal(1, outcome.ProjectsUnchanged);
        var absent = Assert.Single(outcome.AbsentProjectLinks);
        Assert.Equal(SeedFiles.SecondLink, absent);

        var snapshot = await SnapshotAsync();
        Assert.Equal(2, snapshot.Projects);
        Assert.Equal(3, snapshot.ProjectTranslations);
    }

    [Fact]
    public async Task PreviewAndRefusalLeaveEvenNewProjectsUnwrittenUntilConfirmed()
    {
        await SeedAsync(SeedFiles.OneProject(includeEnglish: false));
        var before = await SnapshotAsync();
        var json = SeedFiles.TwoProjects().Replace("ru headline", "changed", StringComparison.Ordinal);

        var preview = await SeedAsync(json, SeedMode.Preview);
        Assert.Equal(SeedContentStatus.Previewed, preview.Status);
        Assert.Contains(preview.Outcome!.Details, line => line.Contains("ru.headline", StringComparison.Ordinal));
        Assert.Contains(preview.Outcome.Details, line => line.Contains("en.title", StringComparison.Ordinal));
        Assert.Contains(preview.Outcome.Details, line => line.Contains("stack", StringComparison.Ordinal));
        Assert.Equal(0, await RunCommandAsync(json, "--preview"));
        Assert.Equal(before, await SnapshotAsync());
        Assert.Equal(1, await RunCommandAsync(json));
        Assert.Equal(before, await SnapshotAsync());
        Assert.Equal(1, await RunCommandAsync(json, "--preview", "--confirm"));
        Assert.Equal(before, await SnapshotAsync());
        var applied = await SeedAsync(json, SeedMode.Confirmed);
        Assert.Equal(SeedContentStatus.Seeded, applied.Status);
        Assert.Equal(preview.Outcome.Details, applied.Outcome!.Details);
        Assert.Equal(preview.Outcome.ProjectsCreated, applied.Outcome.ProjectsCreated);
        Assert.Equal(preview.Outcome.ProjectsUpdated, applied.Outcome.ProjectsUpdated);
        var after = await SnapshotAsync();
        Assert.Equal(2, after.Projects);
        Assert.Equal(3, after.ProjectTranslations);
        Assert.Equal(3, after.StackItems);
        Assert.Equal(0, await RunCommandAsync(json));
        Assert.Equal(after, await SnapshotAsync());
    }

    [Fact]
    public async Task ProfileChangeAloneRequiresConfirmation()
    {
        var json = SeedFiles.TwoProjects();
        await SeedAsync(json);
        var changed = json.Replace("ru headline", "new headline", StringComparison.Ordinal);

        Assert.Equal(1, await RunCommandAsync(changed));
        Assert.Equal(0, await RunCommandAsync(json));
        Assert.Equal(0, await RunCommandAsync(changed, "--confirm"));
        Assert.Equal(0, await RunCommandAsync(changed));
        Assert.Equal(1, await RunCommandAsync(json));
    }

    [Fact]
    public async Task StackReorderingAloneRequiresConfirmation()
    {
        await SeedAsync(SeedFiles.OneProjectWithStack("a", "b"));
        var reordered = SeedFiles.OneProjectWithStack("b", "a");
        Assert.Equal(1, await RunCommandAsync(reordered));
        Assert.Equal(0, await RunCommandAsync(reordered, "--confirm"));
        var project = await ReadProjectAsync(SeedFiles.FirstLink);
        Assert.Equal(["b", "a"], project.Stack.OrderBy(item => item.Position).Select(item => item.Name), StringComparer.Ordinal);
    }

    [Fact]
    public async Task InvalidSecondProjectPreventsAllWritesEvenWhenConfirmed()
    {
        await SeedAsync(SeedFiles.OneProject(includeEnglish: false));
        var before = await SnapshotAsync();
        var invalid = SeedFiles.TwoProjects().Replace(SeedFiles.SecondLink, SeedFiles.FirstLink, StringComparison.Ordinal);
        Assert.Equal(1, await RunCommandAsync(invalid, "--confirm"));
        Assert.Equal(before, await SnapshotAsync());
    }

    [Fact]
    public async Task ChangedLinkCreatesAnotherProjectAndKeepsTheOriginal()
    {
        var json = SeedFiles.OneProject(includeEnglish: true);
        Assert.Equal(0, await RunCommandAsync(json));
        var original = await ReadProjectAsync(SeedFiles.FirstLink);
        var moved = json.Replace(SeedFiles.FirstLink, SeedFiles.SecondLink, StringComparison.Ordinal);
        Assert.Equal(0, await RunCommandAsync(moved, "--preview"));
        Assert.Equal(1, (await SnapshotAsync()).Projects);
        Assert.Equal(0, await RunCommandAsync(moved));
        Assert.Equal(original.Id, (await ReadProjectAsync(SeedFiles.FirstLink)).Id);
        Assert.NotEqual(original.Id, (await ReadProjectAsync(SeedFiles.SecondLink)).Id);
    }

    private async Task<int> RunCommandAsync(string json, params string[] options)
    {
        var file = Path.GetTempFileName();
        try
        {
            var token = TestContext.Current.CancellationToken;
            await File.WriteAllTextAsync(file, json, token);
            await using var provider = CreateProvider();
            await using var scope = provider.CreateAsyncScope();
            return await SeedCommand.RunAsync(scope.ServiceProvider, ["seed", "--file", file, .. options], token);
        }
        finally
        {
            File.Delete(file);
        }
    }

    private ServiceProvider CreateProvider()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                [ConnectionStringKey] = _fixture.ConnectionString
            })
            .Build();

        var services = new ServiceCollection();
        services.AddApplication();
        services.AddInfrastructure(configuration);

        return services.BuildServiceProvider();
    }

    private async Task<SeedContentResult> SeedAsync(string json, SeedMode mode = SeedMode.Confirmed)
    {
        await using var provider = CreateProvider();
        await using var scope = provider.CreateAsyncScope();

        var service = scope.ServiceProvider.GetRequiredService<ISeedContentService>();

        return await service.SeedAsync(json, mode, TestContext.Current.CancellationToken);
    }

    private async Task<DatabaseSnapshot> SnapshotAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var context = _fixture.CreateContext();

        return new DatabaseSnapshot(
            await context.OwnerProfiles.CountAsync(cancellationToken),
            await context.Set<OwnerProfileTranslation>().CountAsync(cancellationToken),
            await context.Projects.CountAsync(cancellationToken),
            await context.Set<ProjectTranslation>().CountAsync(cancellationToken),
            await context.Set<ProjectStackItem>().CountAsync(cancellationToken),
            await context.OwnerProfiles
                .Select(profile => profile.UpdatedAtUtc)
                .SingleAsync(cancellationToken));
    }

    private async Task<Project> ReadProjectAsync(string link)
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var context = _fixture.CreateContext();

        return await context.Projects
            .AsNoTracking()
            .Include(project => project.Translations)
            .Include(project => project.Stack)
            .SingleAsync(project => project.Link == link, cancellationToken);
    }

    private sealed record DatabaseSnapshot(
        int Profiles,
        int ProfileTranslations,
        int Projects,
        int ProjectTranslations,
        int StackItems,
        DateTime ProfileUpdatedAtUtc);
}
