using MySite.Contracts.Content;
using MySite.Domain.Content;

namespace MySite.Application.Content;

/// <summary>
/// Decides what the public page contains: which projects are shown, which text they show, and
/// where the next page of projects begins. It knows nothing about HTTP.
/// </summary>
public sealed class ContentService : IContentService
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    private readonly IContentRepository _content;

    /// <summary>Creates the use case.</summary>
    /// <param name="content">Reads the stored content.</param>
    public ContentService(IContentRepository content)
    {
        _content = content;
    }

    /// <inheritdoc />
    public async Task<HomeResponse> GetHomeAsync(
        Locale locale, ProjectCursor? cursor, int pageSize, CancellationToken cancellationToken)
    {
        var profile = await GetProfileAsync(locale, cancellationToken);
        var projects = await GetProjectsAsync(locale, cursor, pageSize, cancellationToken);

        return new HomeResponse(profile, projects);
    }

    /// <inheritdoc />
    public async Task<OwnerProfileResponse?> GetProfileAsync(
        Locale locale, CancellationToken cancellationToken)
    {
        var profile = await _content.GetProfileAsync(cancellationToken);
        var translation = profile?.TranslationFor(locale);

        return translation is null
            ? null
            : new OwnerProfileResponse(translation.Locale.Value, translation.Headline, translation.About);
    }

    /// <inheritdoc />
    public async Task<PaginatedProjectsResponse> GetProjectsAsync(
        Locale locale, ProjectCursor? cursor, int pageSize, CancellationToken cancellationToken)
    {
        var size = ClampPageSize(pageSize);

        // The repository answers with projects that can actually be shown in this locale, already
        // ordered and paged in SQL. It returns one row more than the page: that row says whether a
        // further page exists, without a second query and without counting the table.
        var projects = await _content.GetPublishedProjectsAsync(locale, cursor, size, cancellationToken);

        var hasMore = projects.Count > size;
        var page = hasMore ? projects.Take(size).ToList() : [.. projects];

        var items = page.Select(item => item.Project).ToList();

        // The cursor points at the last shown project and carries every sort key, so a page ends
        // exactly after its last item and the next one continues without gaps or duplicates.
        var last = page.Count > 0 ? page[^1] : null;
        var nextCursor = hasMore && last is not null
            ? last.Cursor.ToString()
            : null;

        return new PaginatedProjectsResponse(items, nextCursor, hasMore);
    }

    private static int ClampPageSize(int value)
    {
        if (value <= 0)
        {
            return DefaultPageSize;
        }

        return Math.Min(value, MaxPageSize);
    }
}
