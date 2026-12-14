using Microsoft.EntityFrameworkCore;
using MySite.Application.Content;
using MySite.Contracts.Content;
using MySite.Domain.Content;

namespace MySite.Infrastructure.Postgres.Persistence.Repositories;

public class ContentRepository : IContentRepository
{
    private readonly MySiteDbContext _context;

    public ContentRepository(MySiteDbContext context)
    {
        _context = context;
    }

    public async Task<OwnerProfile?> GetProfileAsync(CancellationToken cancellationToken)
    {
        return await _context.OwnerProfiles
            .AsNoTracking()
            .Include(ownerProfile => ownerProfile.Translations)
            .OrderBy(ownerProfile => ownerProfile.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProjectListItem>> GetPublishedProjectsAsync(
        Locale locale, ProjectCursor? cursor, int pageSize, CancellationToken cancellationToken)
    {
        var query = _context.Projects
            .AsNoTracking()
            .Where(project => project.IsPublished)
            .Where(project => project.Translations.Any(
                translation => translation.Locale == locale || translation.Locale == Locale.Default));

        // Keyset filter for the public order (year DESC, sort_order ASC, id ASC). The cursor carries
        // all three keys, so each further page starts immediately after the last shown project.
        if (cursor is not null)
        {
            var cursorYear = cursor.Year;
            var cursorSortOrder = cursor.SortOrder;
            var cursorId = cursor.Id;

            query = query.Where(
                project =>
                    (project.Year < cursorYear)
                    || (project.Year == cursorYear && project.SortOrder > cursorSortOrder)
                    || (project.Year == cursorYear
                        && project.SortOrder == cursorSortOrder
                        && project.Id > cursorId));
        }

        // Project in SQL: only the chosen translation, the ordered stack and the keyset keys are
        // selected. Fetching one extra row lets the caller tell whether a further page exists.
        var projects = await query
            .OrderByDescending(project => project.Year)
            .ThenBy(project => project.SortOrder)
            .ThenBy(project => project.Id)
            .Take(pageSize + 1)
            .Select(project => new ProjectListItem(
                new ProjectResponse(
                    project.Translations
                        .Where(translation => translation.Locale == locale || translation.Locale == Locale.Default)
                        .OrderBy(translation => translation.Locale == locale ? 0 : 1)
                        .Select(translation => translation.Title)
                        .First(),
                    project.Translations
                        .Where(translation => translation.Locale == locale || translation.Locale == Locale.Default)
                        .OrderBy(translation => translation.Locale == locale ? 0 : 1)
                        .Select(translation => translation.Summary)
                        .First(),
                    project.Stack
                        .OrderBy(item => item.Position)
                        .Select(item => item.Name)
                        .ToList(),
                    project.Link,
                    project.Year),
                new ProjectCursor(project.Year, project.SortOrder, project.Id)))
            .ToListAsync(cancellationToken);

        return [.. projects];
    }
}
