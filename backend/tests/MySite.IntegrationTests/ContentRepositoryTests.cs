using MySite.Application.Content;
using MySite.Domain.Content;
using MySite.Infrastructure.Postgres.Persistence.Repositories;
using Xunit;

namespace MySite.IntegrationTests;

/// <summary>
/// The public project read against a real PostgreSQL container: ordering, locale fallback,
/// projection, filtering and the keyset filter all happen in SQL and are checked there.
/// </summary>
[Collection(PostgresCollectionDefinition.Name)]
public sealed class ContentRepositoryTests : IAsyncLifetime
{
    private readonly PostgresContainerFixture _fixture;

    public ContentRepositoryTests(PostgresContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async ValueTask InitializeAsync() => await _fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task OrdersByYearDescendingThenSortOrderAscendingThenIdAscending()
    {
        await ContentTestData.AddProjectsAsync(
            _fixture,
            new(ContentTestData.Id(1), 2024, 1, "2024"),
            new(ContentTestData.Id(2), 2025, 1, "2025"),
            new(ContentTestData.Id(30), 2026, 1, "2026-s1"),
            new(ContentTestData.Id(10), 2026, 2, "2026-s2-id10"),
            new(ContentTestData.Id(5), 2026, 2, "2026-s2-id5"));

        var items = await ReadAsync(Locale.Ru, pageSize: 10);

        string[] expectedTitles = ["2026-s1", "2026-s2-id5", "2026-s2-id10", "2025", "2024"];
        Assert.Equal(expectedTitles, items.Select(item => item.Project.Title), StringComparer.Ordinal);
        Assert.Equal(new ProjectCursor(2026, 1, ContentTestData.Id(30)), items[0].Cursor);
        Assert.Equal(new ProjectCursor(2026, 2, ContentTestData.Id(5)), items[1].Cursor);
    }

    [Fact]
    public async Task ProjectsTheRequestedLocaleWithFallbackToRussianAndSkipsProjectsWithNoText()
    {
        await ContentTestData.AddProjectsAsync(
            _fixture,
            new(ContentTestData.Id(1), 2026, 1, "Both-RU", "Both-EN", Stack: ["first", "second", "third"]),
            new(ContentTestData.Id(2), 2026, 2, "OnlyRu-RU"),
            new(ContentTestData.Id(3), 2026, 3, EnTitle: "OnlyEn-EN"),
            new(ContentTestData.Id(4), 2026, 4));

        var russian = await ReadAsync(Locale.Ru, pageSize: 10);

        string[] expectedRussian = ["Both-RU", "OnlyRu-RU"];
        Assert.Equal(expectedRussian, russian.Select(item => item.Project.Title), StringComparer.Ordinal);
        Assert.Equal("Both-RU summary", russian[0].Project.Summary);

        var english = await ReadAsync(Locale.En, pageSize: 10);

        string[] expectedEnglish = ["Both-EN", "OnlyRu-RU", "OnlyEn-EN"];
        Assert.Equal(expectedEnglish, english.Select(item => item.Project.Title), StringComparer.Ordinal);
        Assert.Equal("Both-EN summary", english[0].Project.Summary);
        Assert.Equal("OnlyRu-RU summary", english[1].Project.Summary);

        string[] expectedStack = ["first", "second", "third"];
        Assert.Equal(expectedStack, english[0].Project.Stack, StringComparer.Ordinal);
    }

    [Fact]
    public async Task KeysetFilterContinuesWithinTheSameSortOrderAndMovesToTheNextSortOrder()
    {
        await ContentTestData.AddProjectsAsync(
            _fixture,
            new(ContentTestData.Id(3), 2026, 1, "s1-id3"),
            new(ContentTestData.Id(1), 2026, 1, "s1-id1"),
            new(ContentTestData.Id(2), 2026, 2, "s2-id2"),
            new(ContentTestData.Id(5), 2026, 2, "s2-id5"));

        var afterSortOrderTie = await ReadAsync(
            Locale.Ru, new ProjectCursor(2026, 1, ContentTestData.Id(3)), 10);

        string[] expectedAfterTie = ["s2-id2", "s2-id5"];
        Assert.Equal(
            expectedAfterTie, afterSortOrderTie.Select(item => item.Project.Title), StringComparer.Ordinal);

        var afterIdTie = await ReadAsync(
            Locale.Ru, new ProjectCursor(2026, 2, ContentTestData.Id(2)), 10);

        string[] expectedAfterIdTie = ["s2-id5"];
        Assert.Equal(expectedAfterIdTie, afterIdTie.Select(item => item.Project.Title), StringComparer.Ordinal);
    }

    [Fact]
    public async Task KeysetFilterMovesToOlderYearsAndStopsWhenNothingIsOlder()
    {
        await ContentTestData.AddProjectsAsync(
            _fixture,
            new(ContentTestData.Id(1), 2026, 1, "2026"),
            new(ContentTestData.Id(2), 2025, 1, "2025"),
            new(ContentTestData.Id(3), 2024, 1, "2024"));

        var after2026 = await ReadAsync(
            Locale.Ru, new ProjectCursor(2026, 1, ContentTestData.Id(1)), 10);

        string[] expectedOlderYears = ["2025", "2024"];
        Assert.Equal(expectedOlderYears, after2026.Select(item => item.Project.Title), StringComparer.Ordinal);

        var afterOldest = await ReadAsync(
            Locale.Ru, new ProjectCursor(2024, 1, ContentTestData.Id(3)), 10);

        Assert.Empty(afterOldest);
    }

    [Fact]
    public async Task ExcludesHiddenProjectsBeforeApplyingTheLimit()
    {
        await ContentTestData.AddProjectsAsync(
            _fixture,
            new(ContentTestData.Id(1), 2026, 1),
            new(ContentTestData.Id(2), 2026, 2, "V1"),
            new(ContentTestData.Id(3), 2026, 3, "V2"),
            new(ContentTestData.Id(4), 2026, 4, EnTitle: "OnlyEn"),
            new(ContentTestData.Id(5), 2026, 5, "V3"),
            new(ContentTestData.Id(6), 2026, 6, "V4"),
            new(ContentTestData.Id(7), 2026, 7),
            new(ContentTestData.Id(8), 2026, 8, "V5"),
            new(ContentTestData.Id(9), 2026, 9),
            new(ContentTestData.Id(10), 2026, 10, "Unpublished", IsPublished: false));

        var rows = await ReadAsync(Locale.Ru, pageSize: 2);

        string[] expectedFirstThree = ["V1", "V2", "V3"];
        Assert.Equal(expectedFirstThree, rows.Select(item => item.Project.Title), StringComparer.Ordinal);
    }

    [Fact]
    public async Task ReturnsAnEmptyListWhenNoProjectIsVisibleInTheLocale()
    {
        await ContentTestData.AddProjectsAsync(
            _fixture,
            new(ContentTestData.Id(1), 2026, 1),
            new(ContentTestData.Id(2), 2026, 2, "Unpublished", IsPublished: false),
            new(ContentTestData.Id(3), 2026, 3, EnTitle: "OnlyEn"));

        var russian = await ReadAsync(Locale.Ru);

        Assert.Empty(russian);

        var english = await ReadAsync(Locale.En);

        string[] expectedEnglish = ["OnlyEn"];
        Assert.Equal(expectedEnglish, english.Select(item => item.Project.Title), StringComparer.Ordinal);
    }

    [Fact]
    public async Task ReturnsAnEmptyListWhenThereAreNoProjects()
    {
        Assert.Empty(await ReadAsync(Locale.Ru));
    }

    private async Task<IReadOnlyList<ProjectListItem>> ReadAsync(
        Locale locale, ProjectCursor? cursor = null, int pageSize = 20)
    {
        await using var context = _fixture.CreateContext();
        var repository = new ContentRepository(context);

        return await repository.GetPublishedProjectsAsync(
            locale, cursor, pageSize, TestContext.Current.CancellationToken);
    }
}
