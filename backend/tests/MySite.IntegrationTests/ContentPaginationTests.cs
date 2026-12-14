using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySite.Application;
using MySite.Application.Content;
using MySite.Contracts.Content;
using MySite.Domain.Content;
using MySite.Infrastructure.Postgres;
using Xunit;

namespace MySite.IntegrationTests;

/// <summary>
/// The full read use case against PostgreSQL: the page is built from projects that can be shown,
/// the cursor carries every sort key, and walking every page visits each project exactly once.
/// </summary>
[Collection(PostgresCollectionDefinition.Name)]
public sealed class ContentPaginationTests : IAsyncLifetime
{
    private static readonly int[] HiddenRowsPageSizes = [2, 2, 1];

    private readonly PostgresContainerFixture _fixture;
    private ServiceProvider? _provider;

    public ContentPaginationTests(PostgresContainerFixture fixture)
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
    public async Task WalksAllPagesWithoutGapsOrDuplicatesThroughHiddenRows()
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

        var pages = await WalkAsync(Locale.Ru, pageSize: 2);

        Assert.Equal(3, pages.Count);
        Assert.Equal(HiddenRowsPageSizes, pages.Select(page => page.Items.Count));
        string[][] expectedTitlesPerPage = [["V1", "V2"], ["V3", "V4"], ["V5"]];
        AssertPages(pages, expectedTitlesPerPage);
        Assert.True(pages[0].HasMore);
        Assert.NotNull(pages[0].NextCursor);
        Assert.True(pages[1].HasMore);
        Assert.NotNull(pages[1].NextCursor);
        Assert.False(pages[2].HasMore);
        Assert.Null(pages[2].NextCursor);

        var allTitles = pages.SelectMany(page => page.Items).Select(item => item.Title).ToList();
        Assert.Equal(allTitles.Count, allTitles.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task WalksAcrossSortOrderIdTiesAndYearChangesExactlyOnce()
    {
        await ContentTestData.AddProjectsAsync(
            _fixture,
            new(ContentTestData.Id(3), 2026, 1, "2026-s1-id3"),
            new(ContentTestData.Id(1), 2026, 1, "2026-s1-id1"),
            new(ContentTestData.Id(2), 2026, 2, "2026-s2-id2"),
            new(ContentTestData.Id(5), 2026, 2, "2026-s2-id5"),
            new(ContentTestData.Id(4), 2025, 1, "2025-s1-id4"),
            new(ContentTestData.Id(6), 2025, 2, "2025-s2-id6"),
            new(ContentTestData.Id(7), 2024, 1, "2024-s1-id7"));

        var pages = await WalkAsync(Locale.Ru, pageSize: 1);

        string[] expectedOrder =
        [
            "2026-s1-id1",
            "2026-s1-id3",
            "2026-s2-id2",
            "2026-s2-id5",
            "2025-s1-id4",
            "2025-s2-id6",
            "2024-s1-id7"
        ];
        string[] actualOrder = [.. pages.SelectMany(page => page.Items).Select(item => item.Title)];
        Assert.Equal(expectedOrder, actualOrder, StringComparer.Ordinal);
        Assert.All(pages.Take(pages.Count - 1), page => Assert.True(page.HasMore));
        Assert.All(pages.Take(pages.Count - 1), page => Assert.NotNull(page.NextCursor));
        Assert.False(pages[^1].HasMore);
        Assert.Null(pages[^1].NextCursor);
    }

    [Fact]
    public async Task ReturnsAnEmptyPageAndFinishesWhenEverythingIsHidden()
    {
        await ContentTestData.AddProjectsAsync(
            _fixture,
            new(ContentTestData.Id(1), 2026, 1),
            new(ContentTestData.Id(2), 2026, 2, "Unpublished", IsPublished: false),
            new(ContentTestData.Id(3), 2026, 3, EnTitle: "OnlyEn"));

        var page = await GetFirstPageAsync(Locale.Ru, pageSize: 2);

        Assert.Empty(page.Items);
        Assert.Null(page.NextCursor);
        Assert.False(page.HasMore);
    }

    [Fact]
    public async Task ShowsFallbackAndRequestedTranslationsWhileWalkingPages()
    {
        await ContentTestData.AddProjectsAsync(
            _fixture,
            new(ContentTestData.Id(1), 2026, 1, "Both-RU", "Both-EN"),
            new(ContentTestData.Id(2), 2026, 2, "OnlyRu-RU"),
            new(ContentTestData.Id(3), 2026, 3, EnTitle: "OnlyEn-EN"));

        var pages = await WalkAsync(Locale.En, pageSize: 1);

        string[] expected = ["Both-EN", "OnlyRu-RU", "OnlyEn-EN"];
        string[] actual = [.. pages.SelectMany(page => page.Items).Select(item => item.Title)];
        Assert.Equal(expected, actual, StringComparer.Ordinal);
    }

    private async Task<PaginatedProjectsResponse> GetFirstPageAsync(Locale locale, int pageSize) =>
        await GetProjectsAsync(locale, null, pageSize);

    private async Task<List<PaginatedProjectsResponse>> WalkAsync(Locale locale, int pageSize)
    {
        var pages = new List<PaginatedProjectsResponse>();
        string? cursor = null;

        do
        {
            ProjectCursor? parsedCursor = null;

            if (cursor is not null)
            {
                Assert.True(ProjectCursor.TryParse(cursor, out parsedCursor));
            }

            var page = await GetProjectsAsync(locale, parsedCursor, pageSize);
            pages.Add(page);
            cursor = page.NextCursor;

            Assert.True(pages.Count <= 100, "Pagination did not terminate.");
        }
        while (cursor is not null);

        return pages;
    }

    private async Task<PaginatedProjectsResponse> GetProjectsAsync(
        Locale locale, ProjectCursor? cursor, int pageSize)
    {
        await using var scope = _provider!.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IContentService>();

        return await service.GetProjectsAsync(
            locale, cursor, pageSize, TestContext.Current.CancellationToken);
    }

    private static void AssertPages(
        List<PaginatedProjectsResponse> pages, string[][] expectedTitlesPerPage)
    {
        Assert.Equal(pages.Count, expectedTitlesPerPage.Length);

        for (var index = 0; index < pages.Count; index++)
        {
            Assert.Equal(
                expectedTitlesPerPage[index],
                pages[index].Items.Select(item => item.Title),
                StringComparer.Ordinal);
        }
    }
}
