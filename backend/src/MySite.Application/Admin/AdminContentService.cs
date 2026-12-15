using MySite.Application.Content;
using MySite.Contracts.Admin;
using MySite.Domain.Content;

namespace MySite.Application.Admin;

/// <summary>
/// The administration panel's content scenarios: validate the whole resource, persist it as one
/// operation and answer with the stored state. The admin list keeps the public order but includes
/// drafts and has no pagination.
/// </summary>
public sealed class AdminContentService : IAdminContentService
{
    private readonly IAdminContentStore _store;
    private readonly TimeProvider _timeProvider;

    public AdminContentService(IAdminContentStore store, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _store = store;
        _timeProvider = timeProvider;
    }

    public async Task<AdminProfileResponse?> GetProfileAsync(CancellationToken cancellationToken)
    {
        var profile = await _store.GetProfileAsync(cancellationToken);

        return profile is null ? null : MapProfile(profile);
    }

    public async Task<AdminContentResult<AdminProfileResponse>> SaveProfileAsync(
        SaveAdminProfileRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = AdminContentValidator.ValidateProfile(request);
        if (errors.Count > 0)
        {
            return AdminContentResults.Invalid<AdminProfileResponse>(errors);
        }

        var draft = new ProfileDraft(ToProfileTexts(request.Translations!));
        var saved = await _store.SaveProfileAsync(draft, Now(), cancellationToken);

        return AdminContentResults.Success(MapProfile(saved));
    }

    public async Task<AdminProjectListResponse> ListProjectsAsync(CancellationToken cancellationToken)
    {
        var projects = await _store.ListProjectsAsync(cancellationToken);

        return new AdminProjectListResponse([.. projects.Select(MapProject)]);
    }

    public async Task<AdminContentResult<AdminProjectResponse>> GetProjectAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var project = await _store.GetProjectAsync(id, cancellationToken);

        return project is null
            ? AdminContentResults.NotFound<AdminProjectResponse>()
            : AdminContentResults.Success(MapProject(project));
    }

    public async Task<AdminContentResult<AdminProjectResponse>> CreateProjectAsync(
        CreateAdminProjectRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = AdminContentValidator.ValidateProject(request.Link, request.Stack, request.Translations);
        if (errors.Count > 0)
        {
            return AdminContentResults.Invalid<AdminProjectResponse>(errors);
        }

        // A new portfolio project is always a draft; publishing is an explicit later change.
        var draft = ToProjectDraft(
            request.Link!, request.Year, request.SortOrder, isPublished: false, request.Stack, request.Translations);
        var outcome = await _store.CreateProjectAsync(draft, Now(), cancellationToken);

        return ToProjectResult(outcome);
    }

    public async Task<AdminContentResult<AdminProjectResponse>> ReplaceProjectAsync(
        Guid id, SaveAdminProjectRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = AdminContentValidator.ValidateProject(request.Link, request.Stack, request.Translations);
        if (errors.Count > 0)
        {
            return AdminContentResults.Invalid<AdminProjectResponse>(errors);
        }

        var draft = ToProjectDraft(
            request.Link!, request.Year, request.SortOrder, request.IsPublished, request.Stack, request.Translations);
        var outcome = await _store.ReplaceProjectAsync(id, draft, Now(), cancellationToken);

        return ToProjectResult(outcome);
    }

    public Task<bool> DeleteProjectAsync(Guid id, CancellationToken cancellationToken) =>
        _store.DeleteProjectAsync(id, cancellationToken);

    private DateTime Now() => _timeProvider.GetUtcNow().UtcDateTime;

    private static AdminContentResult<AdminProjectResponse> ToProjectResult(AdminWriteOutcome outcome) =>
        outcome.Status switch
        {
            AdminWriteStatus.Success => AdminContentResults.Success(MapProject(outcome.Entity!)),
            AdminWriteStatus.NotFound => AdminContentResults.NotFound<AdminProjectResponse>(),
            _ => AdminContentResults.Conflict<AdminProjectResponse>(
                "link", "A portfolio project with this link already exists.")
        };

    private static IReadOnlyList<ProfileText> ToProfileTexts(
        IReadOnlyDictionary<string, AdminProfileTranslation?> translations) =>
        [.. translations.Select(pair =>
        {
            var text = pair.Value!;
            return new ProfileText(Locale.From(pair.Key), text.Headline, text.About);
        })];

    private static ProjectDraft ToProjectDraft(
        string link,
        int year,
        int sortOrder,
        bool isPublished,
        IReadOnlyList<string?>? stack,
        IReadOnlyDictionary<string, AdminProjectTranslation?>? translations)
    {
        var texts = translations!
            .Select(pair =>
            {
                var text = pair.Value!;
                return new ProjectText(Locale.From(pair.Key), text.Title, text.Summary);
            })
            .ToList();
        var stackNames = stack?.Select(name => name!).ToList() ?? [];

        return new ProjectDraft(link, year, sortOrder, isPublished, texts, stackNames);
    }

    private static AdminProfileResponse MapProfile(OwnerProfile profile)
    {
        var translations = new Dictionary<string, AdminProfileTranslation>(StringComparer.Ordinal);

        foreach (var translation in profile.Translations)
        {
            translations[translation.Locale.Value] =
                new AdminProfileTranslation(translation.Headline, translation.About);
        }

        return new AdminProfileResponse(translations);
    }

    private static AdminProjectResponse MapProject(Project project)
    {
        var translations = new Dictionary<string, AdminProjectTranslation>(StringComparer.Ordinal);

        foreach (var translation in project.Translations)
        {
            translations[translation.Locale.Value] =
                new AdminProjectTranslation(translation.Title, translation.Summary);
        }

        var stack = project.Stack
            .OrderBy(item => item.Position)
            .Select(item => item.Name)
            .ToList();

        return new AdminProjectResponse(
            project.Id,
            project.Link,
            project.Year,
            project.SortOrder,
            project.IsPublished,
            stack,
            translations,
            project.CreatedAtUtc,
            project.UpdatedAtUtc);
    }
}
