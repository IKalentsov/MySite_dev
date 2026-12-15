using MySite.Application.Content;
using MySite.Contracts.Content;
using MySite.Domain.Content;
using Xunit;

namespace MySite.UnitTests.Content;

public sealed class ContentServiceTests
{
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task RequestsDefaultPageSizeWhenPageSizeIsZero()
    {
        var items = Items(21);
        var repository = new FakeContentRepository(items);
        var service = new ContentService(repository);

        var result = await service.GetProjectsAsync(Locale.Ru, null, 0, Token);

        Assert.Equal(20, repository.RequestedPageSize);
        Assert.Equal(20, result.Items.Count);
        Assert.True(result.HasMore);
        Assert.Equal(items[19].Cursor.ToString(), result.NextCursor);
    }

    [Fact]
    public async Task CapsPageSizeAboveMaximumAtHundred()
    {
        var items = Items(101);
        var repository = new FakeContentRepository(items);
        var service = new ContentService(repository);

        var result = await service.GetProjectsAsync(Locale.Ru, null, 101, Token);

        Assert.Equal(100, repository.RequestedPageSize);
        Assert.Equal(100, result.Items.Count);
        Assert.True(result.HasMore);
        Assert.Equal(items[99].Cursor.ToString(), result.NextCursor);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    public async Task KeepsPageSizeWithinTheAcceptedBounds(int pageSize)
    {
        var items = Items(101);
        var repository = new FakeContentRepository(items);
        var service = new ContentService(repository);

        var result = await service.GetProjectsAsync(Locale.Ru, null, pageSize, Token);

        Assert.Equal(pageSize, repository.RequestedPageSize);
        Assert.Equal(pageSize, result.Items.Count);
        Assert.Equal(items[pageSize - 1].Cursor.ToString(), result.NextCursor);
    }

    [Fact]
    public async Task ReturnsNoMoreWhenThereIsNoExtraRow()
    {
        var items = Items(2);
        var repository = new FakeContentRepository(items);
        var service = new ContentService(repository);

        var result = await service.GetProjectsAsync(Locale.Ru, null, 2, Token);

        Assert.Equal([items[0].Project, items[1].Project], result.Items);
        Assert.False(result.HasMore);
        Assert.Null(result.NextCursor);
    }

    [Fact]
    public async Task PointsNextCursorAtTheLastShownItemAndDropsTheExtraRow()
    {
        var items = Items(3);
        var repository = new FakeContentRepository(items);
        var service = new ContentService(repository);

        var result = await service.GetProjectsAsync(Locale.Ru, null, 2, Token);

        Assert.Equal([items[0].Project, items[1].Project], result.Items);
        Assert.True(result.HasMore);
        Assert.Equal(items[1].Cursor.ToString(), result.NextCursor);
    }

    [Fact]
    public async Task EmptyResultHasNoCursorAndNoMorePages()
    {
        var repository = new FakeContentRepository([]);
        var service = new ContentService(repository);

        var result = await service.GetProjectsAsync(Locale.En, null, 20, Token);

        Assert.Empty(result.Items);
        Assert.Null(result.NextCursor);
        Assert.False(result.HasMore);
    }

    [Fact]
    public async Task PassesLocaleAndCursorToTheRepository()
    {
        var items = Items(1);
        var repository = new FakeContentRepository(items);
        var service = new ContentService(repository);
        var cursor = new ProjectCursor(2025, 7, Guid.Parse("6f9619ff-8b86-d011-b42d-00c04fc964ff"));

        var result = await service.GetProjectsAsync(Locale.En, cursor, 5, Token);

        Assert.Equal(Locale.En, repository.RequestedLocale);
        Assert.Equal(cursor, repository.RequestedCursor);
        Assert.Equal([items[0].Project], result.Items);
    }

    [Fact]
    public async Task HomeProfileEchoesTheDefaultLocaleWhenTheRequestedOneIsMissing()
    {
        var profile = OwnerProfile.Create(Guid.NewGuid(), DateTime.UnixEpoch, DateTime.UnixEpoch);
        profile.ReplaceTexts([new ProfileText(Locale.Ru, "ru headline", "ru about")]);
        var repository = new FakeContentRepository([], profile);
        var service = new ContentService(repository);

        var home = await service.GetHomeAsync(Locale.En, null, 20, Token);

        Assert.Equal(Locale.En, repository.RequestedLocale);
        Assert.NotNull(home.Profile);
        Assert.Equal("ru", home.Profile.Locale);
        Assert.Equal("ru headline", home.Profile.Headline);
        Assert.Equal("ru about", home.Profile.About);
        Assert.Empty(home.Projects.Items);
    }

    [Fact]
    public async Task ProfileIsNullWhenNeitherLocaleHasText()
    {
        var profile = OwnerProfile.Create(Guid.NewGuid(), DateTime.UnixEpoch, DateTime.UnixEpoch);
        profile.ReplaceTexts([new ProfileText(Locale.En, "en headline", "en about")]);
        var repository = new FakeContentRepository([], profile);
        var service = new ContentService(repository);

        Assert.Null(await service.GetProfileAsync(Locale.Ru, Token));
    }

    private static List<ProjectListItem> Items(int count)
    {
        var items = new List<ProjectListItem>(count);

        for (var index = 0; index < count; index++)
        {
            var id = new Guid(index, 0, 0, new byte[8]);
            var cursor = new ProjectCursor(2026, index, id);
            var project = new ProjectResponse(
                $"Project {index}", $"Summary {index}", ["stack"], $"https://example.com/{index}", 2026);
            items.Add(new ProjectListItem(project, cursor));
        }

        return items;
    }

    private sealed class FakeContentRepository : IContentRepository
    {
        private readonly IReadOnlyList<ProjectListItem> _items;
        private readonly OwnerProfile? _profile;

        public FakeContentRepository(IReadOnlyList<ProjectListItem> items, OwnerProfile? profile = null)
        {
            _items = items;
            _profile = profile;
        }

        public int? RequestedPageSize { get; private set; }

        public Locale? RequestedLocale { get; private set; }

        public ProjectCursor? RequestedCursor { get; private set; }

        public Task<OwnerProfile?> GetProfileAsync(CancellationToken cancellationToken) =>
            Task.FromResult(_profile);

        public Task<IReadOnlyList<ProjectListItem>> GetPublishedProjectsAsync(
            Locale locale, ProjectCursor? cursor, int pageSize, CancellationToken cancellationToken)
        {
            RequestedLocale = locale;
            RequestedCursor = cursor;
            RequestedPageSize = pageSize;

            IReadOnlyList<ProjectListItem> page = _items.Take(pageSize + 1).ToList();
            return Task.FromResult(page);
        }
    }
}
