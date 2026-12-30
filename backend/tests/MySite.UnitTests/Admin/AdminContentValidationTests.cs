using MySite.Application.Admin;
using MySite.Contracts.Admin;
using MySite.Domain.Content;
using NSubstitute;
using Xunit;

namespace MySite.UnitTests.Admin;

/// <summary>
/// The admin write scenarios' rules at the use-case boundary: one validator for both locales,
/// absent English allowed, partial English rejected, the same limits as seed, and no write when
/// the input is invalid. The store is a substitute; no database is involved.
/// </summary>
public sealed class AdminContentValidationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 0, 0, 0, TimeSpan.Zero);

    private readonly IAdminContentStore _store = Substitute.For<IAdminContentStore>();
    private readonly AdminContentService _service;

    public AdminContentValidationTests()
    {
        _service = new AdminContentService(_store, new FixedTimeProvider(Now), new TestUnitOfWork());
    }

    [Fact]
    public async Task ProfileWithoutEnglishIsValidAndStoresOnlyRussian()
    {
        ProfileDraft? captured = null;
        _store.SaveProfileAsync(
                Arg.Do<ProfileDraft>(draft => captured = draft),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(ProfileFrom(call.Arg<ProfileDraft>())));

        var result = await _service.SaveProfileAsync(ProfileRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(AdminContentStatus.Success, result.Status);
        Assert.NotNull(captured);
        var text = Assert.Single(captured.Texts);
        Assert.Equal(Locale.Ru, text.Locale);
        Assert.Equal("Заголовок", text.Headline);
        Assert.Equal("Текст", text.About);
        Assert.NotNull(result.Value);
        Assert.Equal(["ru"], result.Value.Translations.Keys, StringComparer.Ordinal);
        Assert.Equal("Заголовок", result.Value.Translations["ru"].Headline);
        await _store.Received(1).SaveProfileAsync(
            Arg.Any<ProfileDraft>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PartialEnglishTranslationIsRejectedWithoutWriting()
    {
        var request = new SaveAdminProfileRequest(
            new Dictionary<string, AdminProfileTranslation?>(StringComparer.Ordinal)
            {
                ["ru"] = new("Заголовок", "Текст"),
                ["en"] = new("Headline", " ")
            });

        var result = await _service.SaveProfileAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(AdminContentStatus.ValidationFailed, result.Status);
        Assert.True(result.Errors.ContainsKey("translations.en.about"));
        await _store.DidNotReceiveWithAnyArgs().SaveProfileAsync(default!, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task MissingRussianTranslationIsRejected()
    {
        var request = new SaveAdminProfileRequest(
            new Dictionary<string, AdminProfileTranslation?>(StringComparer.Ordinal)
            {
                ["en"] = new("Headline", "About")
            });

        var result = await _service.SaveProfileAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(AdminContentStatus.ValidationFailed, result.Status);
        Assert.True(result.Errors.ContainsKey("translations.ru"));
        await _store.DidNotReceiveWithAnyArgs().SaveProfileAsync(default!, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UnknownLocaleIsRejectedByKey()
    {
        var request = new SaveAdminProfileRequest(
            new Dictionary<string, AdminProfileTranslation?>(StringComparer.Ordinal)
            {
                ["ru"] = new("Заголовок", "Текст"),
                ["de"] = new("Titel", "Text")
            });

        var result = await _service.SaveProfileAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(AdminContentStatus.ValidationFailed, result.Status);
        Assert.True(result.Errors.ContainsKey("translations.de"));
        await _store.DidNotReceiveWithAnyArgs().SaveProfileAsync(default!, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task EmptyRussianHeadlineIsRejectedByField()
    {
        var result = await _service.SaveProfileAsync(
            ProfileRequest(headline: "   "), TestContext.Current.CancellationToken);

        Assert.Equal(AdminContentStatus.ValidationFailed, result.Status);
        Assert.True(result.Errors.ContainsKey("translations.ru.headline"));
        await _store.DidNotReceiveWithAnyArgs().SaveProfileAsync(default!, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AboutHasNoArbitraryMaximum()
    {
        _store.SaveProfileAsync(Arg.Any<ProfileDraft>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(ProfileFrom(call.Arg<ProfileDraft>())));

        var about = new string('a', 5000);
        var result = await _service.SaveProfileAsync(ProfileRequest(about: about), TestContext.Current.CancellationToken);

        Assert.Equal(AdminContentStatus.Success, result.Status);
        Assert.Equal(about, result.Value!.Translations["ru"].About);
    }

    [Theory]
    [InlineData("headline", 200, true)]
    [InlineData("headline", 201, false)]
    [InlineData("title", 200, true)]
    [InlineData("title", 201, false)]
    [InlineData("summary", 500, true)]
    [InlineData("summary", 501, false)]
    [InlineData("link", 500, true)]
    [InlineData("link", 501, true)]
    [InlineData("link", 8192, true)]
    [InlineData("stack", 100, true)]
    [InlineData("stack", 101, false)]
    public async Task ContentLimitsMatchSeedAtTheBoundary(string field, int length, bool accepted)
    {
        var value = string.Equals(field, "link", StringComparison.Ordinal)
            ? "https://example.com/" + new string('a', length - "https://example.com/".Length)
            : new string('x', length);

        _store.SaveProfileAsync(Arg.Any<ProfileDraft>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(ProfileFrom(call.Arg<ProfileDraft>())));
        _store.CreateProjectAsync(Arg.Any<ProjectDraft>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(AdminWriteOutcome.Success(ProjectFrom(call.Arg<ProjectDraft>()))));

        string? errorKey;

        if (string.Equals(field, "headline", StringComparison.Ordinal))
        {
            var profile = await _service.SaveProfileAsync(
                ProfileRequest(headline: value), TestContext.Current.CancellationToken);
            errorKey = profile.Errors.Keys.FirstOrDefault();
            Assert.Equal(accepted, profile.Status == AdminContentStatus.Success);
        }
        else
        {
            var request = field switch
            {
                "title" => ProjectRequest(translations: RuProjectTranslations(title: value)),
                "summary" => ProjectRequest(translations: RuProjectTranslations(summary: value)),
                "link" => ProjectRequest(link: value),
                _ => ProjectRequest(stack: [value])
            };
            var project = await _service.CreateProjectAsync(request, TestContext.Current.CancellationToken);
            errorKey = project.Errors.Keys.FirstOrDefault();
            Assert.Equal(accepted, project.Status == AdminContentStatus.Success);
        }

        Assert.Equal(accepted, errorKey is null);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ftp://example.com/one")]
    [InlineData("javascript:alert(1)")]
    [InlineData("mailto:owner@example.com")]
    [InlineData("/relative/path")]
    [InlineData("example.com/one")]
    public async Task InvalidLinkIsRejectedByField(string link)
    {
        var result = await _service.CreateProjectAsync(
            ProjectRequest(link: link), TestContext.Current.CancellationToken);

        Assert.Equal(AdminContentStatus.ValidationFailed, result.Status);
        Assert.True(result.Errors.ContainsKey("link"));
        await _store.DidNotReceiveWithAnyArgs().CreateProjectAsync(default!, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task EmptyStackItemIsRejectedByIndex()
    {
        var result = await _service.CreateProjectAsync(
            ProjectRequest(stack: ["a", " "]), TestContext.Current.CancellationToken);

        Assert.Equal(AdminContentStatus.ValidationFailed, result.Status);
        Assert.True(result.Errors.ContainsKey("stack[1]"));
        await _store.DidNotReceiveWithAnyArgs().CreateProjectAsync(default!, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task StackOrderIsKeptAsTheOwnerSubmittedIt()
    {
        ProjectDraft? captured = null;
        _store.CreateProjectAsync(
                Arg.Do<ProjectDraft>(draft => captured = draft),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(AdminWriteOutcome.Success(ProjectFrom(call.Arg<ProjectDraft>()))));

        var result = await _service.CreateProjectAsync(
            ProjectRequest(stack: ["c", "b", "a"]), TestContext.Current.CancellationToken);

        Assert.Equal(AdminContentStatus.Success, result.Status);
        Assert.NotNull(captured);
        Assert.Equal(["c", "b", "a"], captured.Stack, StringComparer.Ordinal);
        Assert.Equal(["c", "b", "a"], result.Value!.Stack, StringComparer.Ordinal);
    }

    [Fact]
    public async Task NewProjectIsAlwaysADraft()
    {
        ProjectDraft? captured = null;
        _store.CreateProjectAsync(
                Arg.Do<ProjectDraft>(draft => captured = draft),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(AdminWriteOutcome.Success(ProjectFrom(call.Arg<ProjectDraft>()))));

        var result = await _service.CreateProjectAsync(ProjectRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(AdminContentStatus.Success, result.Status);
        Assert.NotNull(captured);
        Assert.False(captured.IsPublished);
        Assert.False(result.Value!.IsPublished);
    }

    [Fact]
    public async Task LinkConflictIsReturnedAsAConflictOnTheLinkField()
    {
        _store.CreateProjectAsync(Arg.Any<ProjectDraft>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(AdminWriteOutcome.LinkConflict()));

        var result = await _service.CreateProjectAsync(ProjectRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(AdminContentStatus.Conflict, result.Status);
        Assert.True(result.Errors.ContainsKey("link"));
    }

    [Fact]
    public async Task MissingStackIsRejectedInsteadOfClearingAnExistingStack()
    {
        var request = new CreateAdminProjectRequest(
            "https://example.com/one",
            2026,
            1,
            Stack: null,
            new Dictionary<string, AdminProjectTranslation?>(StringComparer.Ordinal)
            {
                ["ru"] = new("Проект", "Описание")
            });

        var result = await _service.CreateProjectAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(AdminContentStatus.ValidationFailed, result.Status);
        Assert.True(result.Errors.ContainsKey("stack"));
        await _store.DidNotReceiveWithAnyArgs().CreateProjectAsync(default!, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UnknownProjectIdIsNotFound()
    {
        _store.GetProjectAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AdminProjectResponse?>(null));

        var result = await _service.GetProjectAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);

        Assert.Equal(AdminContentStatus.NotFound, result.Status);
    }

    private static SaveAdminProfileRequest ProfileRequest(string headline = "Заголовок", string about = "Текст") =>
        new(new Dictionary<string, AdminProfileTranslation?>(StringComparer.Ordinal)
        {
            ["ru"] = new(headline, about)
        });

    private static Dictionary<string, AdminProjectTranslation?> RuProjectTranslations(
        string title = "Проект", string summary = "Описание") =>
        new(StringComparer.Ordinal) { ["ru"] = new(title, summary) };

    private static CreateAdminProjectRequest ProjectRequest(
        string link = "https://example.com/one",
        IReadOnlyList<string?>? stack = null,
        IReadOnlyDictionary<string, AdminProjectTranslation?>? translations = null) =>
        new(
            link,
            2026,
            1,
            stack ?? ["a", "b"],
            translations ?? RuProjectTranslations());

    private static OwnerProfile ProfileFrom(ProfileDraft draft)
    {
        var now = Now.UtcDateTime;
        var profile = OwnerProfile.Create(Guid.NewGuid(), now, now);
        profile.ReplaceTexts(draft.Texts);
        return profile;
    }

    private static Project ProjectFrom(ProjectDraft draft)
    {
        var now = Now.UtcDateTime;
        var project = Project.Create(
            Guid.NewGuid(), draft.Link, draft.Year, draft.SortOrder, draft.IsPublished, now, now);
        project.ReplaceTexts(draft.Texts);
        project.ReplaceStack(draft.Stack);
        return project;
    }
}