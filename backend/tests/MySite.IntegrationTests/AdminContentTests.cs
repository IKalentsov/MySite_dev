using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySite.Application;
using MySite.Application.Admin;
using MySite.Application.Content;
using MySite.Contracts.Admin;
using MySite.Contracts.Content;
using MySite.Domain.Content;
using MySite.Infrastructure.Postgres;
using Xunit;

namespace MySite.IntegrationTests;

/// <summary>
/// The admin content scenarios against a real PostgreSQL container through the production DI
/// composition: profile created on the first save, full project replacement, translations and
/// stack, link conflicts, deletion, ordering and what the public read then answers.
/// </summary>
[Collection(PostgresCollectionDefinition.Name)]
public sealed class AdminContentTests : IAsyncLifetime
{
    private readonly PostgresContainerFixture _fixture;
    private ServiceProvider? _provider;

    public AdminContentTests(PostgresContainerFixture fixture)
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
    public async Task FirstProfileSaveCreatesItAndLaterSavesUpdateItInPlace()
    {
        var empty = await ScopedAsync((service, ct) => service.GetProfileAsync(ct));
        Assert.Null(empty);

        var created = await ScopedAsync((service, ct) =>
            service.SaveProfileAsync(ProfileRequest("Первый заголовок", "Первый текст"), ct));
        Assert.Equal(AdminContentStatus.Success, created.Status);
        Assert.Equal("Первый заголовок", created.Value!.Translations["ru"].Headline);

        var updated = await ScopedAsync((service, ct) => service.SaveProfileAsync(
            ProfileRequest("Новый заголовок", "Новый текст", "New headline", "New about"), ct));
        Assert.Equal(AdminContentStatus.Success, updated.Status);
        Assert.Equal("Новый заголовок", updated.Value!.Translations["ru"].Headline);
        Assert.Equal("New headline", updated.Value.Translations["en"].Headline);

        await using var context = _fixture.CreateContext();
        var ct = TestContext.Current.CancellationToken;
        Assert.Equal(1, await context.OwnerProfiles.CountAsync(ct));
        Assert.Equal(2, await context.Set<OwnerProfileTranslation>().CountAsync(ct));
        Assert.Equal("Новый текст", await context.OwnerProfiles.SelectMany(p => p.Translations)
            .Where(t => t.Locale == Locale.Ru).Select(t => t.About).SingleAsync(ct));

        var publicRu = await PublicProfileAsync(Locale.Ru);
        var publicEn = await PublicProfileAsync(Locale.En);
        Assert.Equal("Новый заголовок", publicRu!.Headline);
        Assert.Equal("New headline", publicEn!.Headline);
        Assert.Equal("en", publicEn.Locale);
    }

    [Fact]
    public async Task ConcurrentFirstProfileSavesKeepOneProfileAndTheLastSaveWins()
    {
        var ct = TestContext.Current.CancellationToken;
        const string FirstHeadline = "Первый конкурентный заголовок";
        const string SecondHeadline = "Второй конкурентный заголовок";
        var start = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var completionOrder = new List<string>();

        async Task SaveAsync(string headline)
        {
            await start.Task;
            await using var scope = _provider!.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<IAdminContentService>();
            var result = await service.SaveProfileAsync(
                ProfileRequest(ruHeadline: headline, ruAbout: "Текст о себе"), ct);
            Assert.Equal(AdminContentStatus.Success, result.Status);
            lock (completionOrder)
            {
                completionOrder.Add(headline);
            }
        }

        var first = SaveAsync(FirstHeadline);
        var second = SaveAsync(SecondHeadline);
        start.SetResult(true);
        await Task.WhenAll(first, second);

        Assert.Equal(2, completionOrder.Count);

        await using var context = _fixture.CreateContext();
        Assert.Equal(1, await context.OwnerProfiles.CountAsync(ct));
        var storedHeadline = await context.Set<OwnerProfileTranslation>()
            .Where(translation => translation.Locale == Locale.Ru)
            .Select(translation => translation.Headline)
            .SingleAsync(ct);
        Assert.Equal(completionOrder[^1], storedHeadline);

        var readBack = await ScopedAsync((service, token) => service.GetProfileAsync(token));
        Assert.Equal(completionOrder[^1], readBack!.Translations["ru"].Headline);
    }

    [Fact]
    public async Task InvalidProfileSaveDoesNotChangeTheStoredProfile()
    {
        await ScopedAsync((service, ct) => service.SaveProfileAsync(ProfileRequest(), ct));

        var invalid = await ScopedAsync((service, ct) => service.SaveProfileAsync(
            ProfileRequest("   ", "Текст", "Headline only", null), ct));

        Assert.Equal(AdminContentStatus.ValidationFailed, invalid.Status);
        Assert.True(invalid.Errors.ContainsKey("translations.ru.headline"));

        await using var context = _fixture.CreateContext();
        var ct = TestContext.Current.CancellationToken;
        Assert.Equal(1, await context.Set<OwnerProfileTranslation>().CountAsync(ct));
        var about = await context.Set<OwnerProfileTranslation>().Select(t => t.About).SingleAsync(ct);
        Assert.Equal("Текст о себе", about);

        var after = await ScopedAsync((service, ct) => service.GetProfileAsync(ct));
        Assert.Single(after!.Translations);
        Assert.Equal("Заголовок", after.Translations["ru"].Headline);
    }

    [Fact]
    public async Task NewProjectIsADraftUntilPublishedAndUnpublishingKeepsItInAdmin()
    {
        var created = await ScopedAsync((service, ct) => service.CreateProjectAsync(NewProject(), ct));
        Assert.Equal(AdminContentStatus.Success, created.Status);
        var draft = created.Value!;
        Assert.False(draft.IsPublished);
        Assert.Equal(["ru"], draft.Translations.Keys, StringComparer.Ordinal);
        Assert.Equal(["C#", "PostgreSQL"], draft.Stack, StringComparer.Ordinal);

        var publicBefore = await PublicProjectsAsync(Locale.Ru);
        Assert.Empty(publicBefore.Items);
        var adminProject = await ScopedAsync((service, ct) => service.GetProjectAsync(draft.Id, ct));
        Assert.Equal(AdminContentStatus.Success, adminProject.Status);
        var list = await ScopedAsync((service, ct) => service.ListProjectsAsync(ct));
        Assert.Single(list.Items);

        var published = await ScopedAsync((service, ct) => service.ReplaceProjectAsync(
            draft.Id, Replace(draft, isPublished: true, translations: TwoTranslations("Опубликован", "Published")), ct));
        Assert.Equal(AdminContentStatus.Success, published.Status);
        Assert.True(published.Value!.IsPublished);

        var publicRu = await PublicProjectsAsync(Locale.Ru);
        var item = Assert.Single(publicRu.Items);
        Assert.Equal("Опубликован", item.Title);
        Assert.Equal(draft.Id, published.Value.Id);

        var publicEn = await PublicProjectsAsync(Locale.En);
        Assert.Equal("Published", Assert.Single(publicEn.Items).Title);

        var unpublished = await ScopedAsync((service, ct) => service.ReplaceProjectAsync(
            draft.Id, Replace(published.Value, isPublished: false), ct));
        Assert.Equal(AdminContentStatus.Success, unpublished.Status);
        Assert.False(unpublished.Value!.IsPublished);
        Assert.Empty((await PublicProjectsAsync(Locale.Ru)).Items);
        Assert.Single((await ScopedAsync((service, ct) => service.ListProjectsAsync(ct))).Items);
    }

    [Fact]
    public async Task FullReplacementChangesEveryFieldReplacesTranslationsAndKeepsStackOrder()
    {
        var created = await ScopedAsync((service, ct) => service.CreateProjectAsync(
            NewProject(link: "https://example.com/first", stack: ["one", "two"]), ct));

        var replacement = Replace(
            created.Value!,
            isPublished: true,
            link: "https://example.com/moved",
            year: 2024,
            sortOrder: 7,
            stack: ["three", "one", "two"],
            translations: TwoTranslations("Переименован", "Renamed"));
        var updated = await ScopedAsync((service, ct) => service.ReplaceProjectAsync(created.Value!.Id, replacement, ct));

        Assert.Equal(AdminContentStatus.Success, updated.Status);
        var project = updated.Value!;
        Assert.Equal(created.Value!.Id, project.Id);
        Assert.Equal("https://example.com/moved", project.Link);
        Assert.Equal(2024, project.Year);
        Assert.Equal(7, project.SortOrder);
        Assert.True(project.IsPublished);
        Assert.Equal(["three", "one", "two"], project.Stack, StringComparer.Ordinal);
        Assert.Equal("Переименован", project.Translations["ru"].Title);
        Assert.Equal("Renamed", project.Translations["en"].Title);

        await using var context = _fixture.CreateContext();
        var ct = TestContext.Current.CancellationToken;
        var stored = await context.Projects.AsNoTracking().Include(p => p.Translations).Include(p => p.Stack)
            .SingleAsync(p => p.Id == project.Id, ct);
        Assert.Equal(2, stored.Translations.Count);
        string[] expectedOrder = ["three", "one", "two"];
        Assert.Equal(expectedOrder, stored.Stack.OrderBy(i => i.Position).Select(i => i.Name), StringComparer.Ordinal);

        var publicEn = await PublicProjectsAsync(Locale.En);
        Assert.Equal("Renamed", Assert.Single(publicEn.Items).Title);

        var reuseOldLink = await ScopedAsync((service, ct) => service.CreateProjectAsync(
            NewProject(link: "https://example.com/first"), ct));
        Assert.Equal(AdminContentStatus.Success, reuseOldLink.Status);
    }

    [Fact]
    public async Task RemovingEnglishDeletesItsRowsAndPublicEnglishFallsBackToRussian()
    {
        var created = await ScopedAsync((service, ct) => service.CreateProjectAsync(
            NewProject(translations: TwoTranslations("Только русский", "English gone")), ct));
        var published = await ScopedAsync((service, ct) => service.ReplaceProjectAsync(
            created.Value!.Id, Replace(created.Value, isPublished: true), ct));
        Assert.Equal("English gone", Assert.Single((await PublicProjectsAsync(Locale.En)).Items).Title);

        var withoutEnglish = Replace(
            published.Value!,
            translations: new Dictionary<string, AdminProjectTranslation?>(StringComparer.Ordinal)
            {
                ["ru"] = new("Только русский", "Описание")
            });
        var updated = await ScopedAsync((service, ct) => service.ReplaceProjectAsync(published.Value!.Id, withoutEnglish, ct));

        Assert.Equal(AdminContentStatus.Success, updated.Status);
        Assert.Equal(["ru"], updated.Value!.Translations.Keys, StringComparer.Ordinal);

        await using (var context = _fixture.CreateContext())
        {
            var ct = TestContext.Current.CancellationToken;
            Assert.Equal(1, await context.Set<ProjectTranslation>().CountAsync(ct));
        }

        var english = Assert.Single((await PublicProjectsAsync(Locale.En)).Items);
        Assert.Equal("Только русский", english.Title);
    }

    [Fact]
    public async Task LinkConflictLeavesTheWholeProjectUnchanged()
    {
        var first = await ScopedAsync((service, ct) => service.CreateProjectAsync(
            NewProject(link: "https://example.com/a", ruTitle: "A"), ct));
        var second = await ScopedAsync((service, ct) => service.CreateProjectAsync(
            NewProject(link: "https://example.com/b", ruTitle: "B", stack: ["x"]), ct));

        var conflict = await ScopedAsync((service, ct) => service.ReplaceProjectAsync(
            second.Value!.Id,
            Replace(second.Value, link: "https://example.com/a", isPublished: true, stack: ["y", "z"],
                translations: TwoTranslations("Изменён", "Changed")),
            ct));

        Assert.Equal(AdminContentStatus.Conflict, conflict.Status);
        Assert.True(conflict.Errors.ContainsKey("link"));

        var after = await ScopedAsync((service, ct) => service.GetProjectAsync(second.Value!.Id, ct));
        Assert.Equal("https://example.com/b", after.Value!.Link);
        Assert.False(after.Value.IsPublished);
        Assert.Equal("B", after.Value.Translations["ru"].Title);
        Assert.Equal(["x"], after.Value.Stack, StringComparer.Ordinal);
        Assert.Single(after.Value.Translations);

        var createConflict = await ScopedAsync((service, ct) => service.CreateProjectAsync(
            NewProject(link: "https://example.com/a"), ct));
        Assert.Equal(AdminContentStatus.Conflict, createConflict.Status);
        Assert.Equal(2, (await ScopedAsync((service, ct) => service.ListProjectsAsync(ct))).Items.Count);
        Assert.Equal(first.Value!.Id, first.Value.Id);
    }

    [Fact]
    public async Task InvalidProjectSaveChangesNothing()
    {
        var created = await ScopedAsync((service, ct) => service.CreateProjectAsync(NewProject(), ct));
        var project = created.Value!;

        var invalid = await ScopedAsync((service, ct) => service.ReplaceProjectAsync(
            project.Id,
            Replace(project, isPublished: true, link: "not-a-link", stack: ["ok", " "],
                translations: TwoTranslations("Валидно", "Partial")),
            ct));

        Assert.Equal(AdminContentStatus.ValidationFailed, invalid.Status);
        Assert.True(invalid.Errors.ContainsKey("link"));
        Assert.True(invalid.Errors.ContainsKey("stack[1]"));

        var after = await ScopedAsync((service, ct) => service.GetProjectAsync(project.Id, ct));
        Assert.Equal(project.Link, after.Value!.Link);
        Assert.False(after.Value.IsPublished);
        Assert.Equal(project.Stack, after.Value.Stack, StringComparer.Ordinal);
        Assert.Equal(project.Translations["ru"].Title, after.Value.Translations["ru"].Title);
        Assert.Single(after.Value.Translations);
    }

    [Fact]
    public async Task DeleteRemovesTheProjectWithTranslationsAndStackAndAnswersNotFoundAfterwards()
    {
        var created = await ScopedAsync((service, ct) => service.CreateProjectAsync(
            NewProject(translations: TwoTranslations("Удалить", "Delete")), ct));
        var id = created.Value!.Id;
        await ScopedAsync((service, ct) => service.ReplaceProjectAsync(id, Replace(created.Value, isPublished: true), ct));

        var deleted = await ScopedAsync((service, ct) => service.DeleteProjectAsync(id, ct));

        Assert.True(deleted);
        await using (var context = _fixture.CreateContext())
        {
            var ct = TestContext.Current.CancellationToken;
            Assert.Equal(0, await context.Projects.CountAsync(ct));
            Assert.Equal(0, await context.Set<ProjectTranslation>().CountAsync(ct));
            Assert.Equal(0, await context.Set<ProjectStackItem>().CountAsync(ct));
        }

        Assert.Empty((await PublicProjectsAsync(Locale.Ru)).Items);
        Assert.Equal(AdminContentStatus.NotFound,
            (await ScopedAsync((service, ct) => service.GetProjectAsync(id, ct))).Status);
        Assert.False(await ScopedAsync((service, ct) => service.DeleteProjectAsync(id, ct)));
    }

    [Fact]
    public async Task AdminListUsesThePublicOrderIncludingDrafts()
    {
        var older = await ScopedAsync((service, ct) => service.CreateProjectAsync(
            NewProject(link: "https://example.com/2024"), ct));
        await ScopedAsync((service, ct) => service.ReplaceProjectAsync(older.Value!.Id,
            Replace(older.Value, year: 2024, sortOrder: 1), ct));
        // Create with explicit years and sort orders through the replace scenario.
        var second = await ScopedAsync((service, ct) => service.CreateProjectAsync(
            NewProject(link: "https://example.com/2026"), ct));
        await ScopedAsync((service, ct) => service.ReplaceProjectAsync(second.Value!.Id,
            Replace(second.Value, year: 2026, sortOrder: 5), ct));
        var third = await ScopedAsync((service, ct) => service.CreateProjectAsync(
            NewProject(link: "https://example.com/2025"), ct));
        await ScopedAsync((service, ct) => service.ReplaceProjectAsync(third.Value!.Id,
            Replace(third.Value, year: 2025, sortOrder: 1), ct));
        var fourth = await ScopedAsync((service, ct) => service.CreateProjectAsync(
            NewProject(link: "https://example.com/2026-top"), ct));
        await ScopedAsync((service, ct) => service.ReplaceProjectAsync(fourth.Value!.Id,
            Replace(fourth.Value, year: 2026, sortOrder: 1), ct));

        var list = await ScopedAsync((service, ct) => service.ListProjectsAsync(ct));

        Assert.Equal(4, list.Items.Count);
        int?[] expectedYears = [2026, 2026, 2025, 2024];
        Assert.Equal(expectedYears, list.Items.Select(item => (int?)item.Year));
        Assert.Equal(1, list.Items[0].SortOrder);
        Assert.Equal(5, list.Items[1].SortOrder);
        Assert.False(list.Items[0].IsPublished);

        // Once every project is published, the admin order equals the public order.
        foreach (var item in list.Items)
        {
            await ScopedAsync((service, ct) => service.ReplaceProjectAsync(
                item.Id, Replace(item, isPublished: true), ct));
        }

        var adminLinks = (await ScopedAsync((service, ct) => service.ListProjectsAsync(ct))).Items.Select(i => i.Link).ToList();
        var publicLinks = (await PublicProjectsAsync(Locale.Ru)).Items.Select(i => i.Link).ToList();
        Assert.Equal(adminLinks, publicLinks, StringComparer.Ordinal);
    }

    private async Task<T> ScopedAsync<T>(
        Func<IAdminContentService, CancellationToken, Task<T>> action)
    {
        await using var scope = _provider!.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAdminContentService>();
        return await action(service, TestContext.Current.CancellationToken);
    }

    private async Task<OwnerProfileResponse?> PublicProfileAsync(Locale locale)
    {
        await using var scope = _provider!.CreateAsyncScope();
        var content = scope.ServiceProvider.GetRequiredService<IContentService>();
        return await content.GetProfileAsync(locale, TestContext.Current.CancellationToken);
    }

    private async Task<PaginatedProjectsResponse> PublicProjectsAsync(Locale locale)
    {
        await using var scope = _provider!.CreateAsyncScope();
        var content = scope.ServiceProvider.GetRequiredService<IContentService>();
        return await content.GetProjectsAsync(locale, null, 100, TestContext.Current.CancellationToken);
    }

    private static SaveAdminProfileRequest ProfileRequest(
        string ruHeadline = "Заголовок",
        string ruAbout = "Текст о себе",
        string? enHeadline = null,
        string? enAbout = null)
    {
        var translations = new Dictionary<string, AdminProfileTranslation?>(StringComparer.Ordinal)
        {
            ["ru"] = new(ruHeadline, ruAbout)
        };

        if (enHeadline is not null || enAbout is not null)
        {
            translations["en"] = new(enHeadline ?? string.Empty, enAbout ?? string.Empty);
        }

        return new SaveAdminProfileRequest(translations);
    }

    private static CreateAdminProjectRequest NewProject(
        string link = "https://example.com/new",
        string ruTitle = "Новый проект",
        string ruSummary = "Описание нового проекта",
        string[]? stack = null,
        IReadOnlyDictionary<string, AdminProjectTranslation?>? translations = null) =>
        new(
            link,
            2026,
            1,
            stack ?? ["C#", "PostgreSQL"],
            translations ?? new Dictionary<string, AdminProjectTranslation?>(StringComparer.Ordinal)
            {
                ["ru"] = new(ruTitle, ruSummary)
            });

    private static Dictionary<string, AdminProjectTranslation?> TwoTranslations(string ruTitle, string enTitle) =>
        new(StringComparer.Ordinal)
        {
            ["ru"] = new(ruTitle, ruTitle + " описание"),
            ["en"] = new(enTitle, enTitle + " summary")
        };

    private static SaveAdminProjectRequest Replace(
        AdminProjectResponse current,
        bool? isPublished = null,
        string? link = null,
        int? year = null,
        int? sortOrder = null,
        string[]? stack = null,
        IReadOnlyDictionary<string, AdminProjectTranslation?>? translations = null)
    {
        var texts = translations is null
            ? current.Translations.ToDictionary(
                pair => pair.Key,
                pair => (AdminProjectTranslation?)pair.Value,
                StringComparer.Ordinal)
            : translations.ToDictionary(
                pair => pair.Key,
                pair => pair.Value,
                StringComparer.Ordinal);

        return new SaveAdminProjectRequest(
            link ?? current.Link,
            year ?? current.Year,
            sortOrder ?? current.SortOrder,
            isPublished ?? current.IsPublished,
            [.. stack ?? current.Stack],
            texts);
    }
}