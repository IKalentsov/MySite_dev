using Microsoft.EntityFrameworkCore;
using MySite.Application.Admin;
using MySite.Contracts.Admin;
using MySite.Domain.Content;
using MySite.Infrastructure.Postgres.Persistence;
using Npgsql;

namespace MySite.Infrastructure.Postgres.Persistence.Repositories;

/// <summary>
/// Persists the administration panel's content changes and answers its reads as contracts. Each
/// write method is one business operation inside the transaction the use case owns, through the
/// domain methods that own the entity rules. Reads project only the columns the contract needs
/// inside the query. The database's unique indexes are the final guard of the singleton profile and
/// of the project link.
/// </summary>
internal sealed class AdminContentRepository : IAdminContentStore
{
    private const string ProjectLinkIndex = "ix_projects_link";
    private const string ProfileLockSql = "SELECT pg_advisory_xact_lock(742560914)";

    private readonly MySiteDbContext _context;

    public AdminContentRepository(MySiteDbContext context)
    {
        _context = context;
    }

    public async Task<AdminProfileResponse?> GetProfileAsync(CancellationToken cancellationToken)
    {
        var row = await _context.OwnerProfiles
            .AsNoTracking()
            .OrderBy(profile => profile.CreatedAtUtc)
            .Select(profile => new ProfileReadRow(
                profile.Translations
                    .Select(translation => new ProfileTranslationReadRow(
                        translation.Locale, translation.Headline, translation.About))
                    .ToList()))
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        var translations = new Dictionary<string, AdminProfileTranslation>(StringComparer.Ordinal);

        foreach (var translation in row.Translations)
        {
            translations[translation.Locale.Value] =
                new AdminProfileTranslation(translation.Headline, translation.About);
        }

        return new AdminProfileResponse(translations);
    }

    public async Task<OwnerProfile> SaveProfileAsync(
        ProfileDraft draft, DateTime updatedAtUtc, CancellationToken cancellationToken)
    {
        // Serialise profile creation and updates; the singleton unique index is the final guard.
        await _context.Database.ExecuteSqlRawAsync(ProfileLockSql, cancellationToken);

        var updated = DatabaseTime.FromUtc(updatedAtUtc);

        var profile = await _context.OwnerProfiles
            .Include(existing => existing.Translations)
            .OrderBy(existing => existing.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (profile is null)
        {
            profile = OwnerProfile.Create(Guid.NewGuid(), updated, updated);
            profile.ReplaceTexts(draft.Texts);
            _context.OwnerProfiles.Add(profile);
        }
        else
        {
            var knownTranslationIds = profile.Translations.Select(translation => translation.Id).ToHashSet();
            profile.ReplaceTexts(draft.Texts);
            profile.MarkUpdated(updated);

            // Rows the domain creates are unknown to the change tracker; attach them as added, or
            // EF would issue an UPDATE for a key that does not exist yet.
            foreach (var translation in profile.Translations.Where(row => !knownTranslationIds.Contains(row.Id)))
            {
                _context.Add(translation);
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        return profile;
    }

    public async Task<IReadOnlyList<AdminProjectResponse>> ListProjectsAsync(
        CancellationToken cancellationToken)
    {
        var rows = await _context.Projects
            .AsNoTracking()
            .OrderByDescending(project => project.Year)
            .ThenBy(project => project.SortOrder)
            .ThenBy(project => project.Id)
            .Select(project => new ProjectReadRow(
                project.Id,
                project.Link,
                project.Year,
                project.SortOrder,
                project.IsPublished,
                project.CreatedAtUtc,
                project.UpdatedAtUtc,
                project.Translations
                    .Select(translation => new ProjectTranslationReadRow(
                        translation.Locale, translation.Title, translation.Summary))
                    .ToList(),
                project.Stack
                    .OrderBy(item => item.Position)
                    .Select(item => item.Name)
                    .ToList()))
            .ToListAsync(cancellationToken);

        return [.. rows.Select(MapProject)];
    }

    public async Task<AdminProjectResponse?> GetProjectAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var row = await _context.Projects
            .AsNoTracking()
            .Where(project => project.Id == id)
            .Select(project => new ProjectReadRow(
                project.Id,
                project.Link,
                project.Year,
                project.SortOrder,
                project.IsPublished,
                project.CreatedAtUtc,
                project.UpdatedAtUtc,
                project.Translations
                    .Select(translation => new ProjectTranslationReadRow(
                        translation.Locale, translation.Title, translation.Summary))
                    .ToList(),
                project.Stack
                    .OrderBy(item => item.Position)
                    .Select(item => item.Name)
                    .ToList()))
            .FirstOrDefaultAsync(cancellationToken);

        return row is null ? null : MapProject(row);
    }

    public async Task<AdminWriteOutcome> CreateProjectAsync(
        ProjectDraft draft, DateTime utcNow, CancellationToken cancellationToken)
    {
        var now = DatabaseTime.FromUtc(utcNow);
        var project = Project.Create(
            Guid.NewGuid(), draft.Link, draft.Year, draft.SortOrder, draft.IsPublished, now, now);
        project.ReplaceTexts(draft.Texts);
        project.ReplaceStack(draft.Stack);
        _context.Projects.Add(project);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsProjectLinkConflict(exception))
        {
            _context.ChangeTracker.Clear();
            return AdminWriteOutcome.LinkConflict();
        }

        return AdminWriteOutcome.Success(project);
    }

    public async Task<AdminWriteOutcome> ReplaceProjectAsync(
        Guid id, ProjectDraft draft, DateTime utcNow, CancellationToken cancellationToken)
    {
        var now = DatabaseTime.FromUtc(utcNow);

        var project = await _context.Projects
            .Include(existing => existing.Translations)
            .Include(existing => existing.Stack)
            .FirstOrDefaultAsync(existing => existing.Id == id, cancellationToken);

        if (project is null)
        {
            return AdminWriteOutcome.NotFound();
        }

        var knownTranslationIds = project.Translations.Select(translation => translation.Id).ToHashSet();
        var knownStackIds = project.Stack.Select(item => item.Id).ToHashSet();

        project.ChangeLink(draft.Link);
        project.Update(draft.Year, draft.SortOrder, draft.IsPublished, now);
        project.ReplaceTexts(draft.Texts);
        project.ReplaceStack(draft.Stack);

        foreach (var translation in project.Translations.Where(row => !knownTranslationIds.Contains(row.Id)))
        {
            _context.Add(translation);
        }

        foreach (var item in project.Stack.Where(row => !knownStackIds.Contains(row.Id)))
        {
            _context.Add(item);
        }

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsProjectLinkConflict(exception))
        {
            _context.ChangeTracker.Clear();
            return AdminWriteOutcome.LinkConflict();
        }

        return AdminWriteOutcome.Success(project);
    }

    public async Task<bool> DeleteProjectAsync(Guid id, CancellationToken cancellationToken)
    {
        var project = await _context.Projects
            .FirstOrDefaultAsync(existing => existing.Id == id, cancellationToken);

        if (project is null)
        {
            return false;
        }

        _context.Projects.Remove(project);
        await _context.SaveChangesAsync(cancellationToken);

        return true;
    }

    private static AdminProjectResponse MapProject(ProjectReadRow row)
    {
        var translations = new Dictionary<string, AdminProjectTranslation>(StringComparer.Ordinal);

        foreach (var translation in row.Translations)
        {
            translations[translation.Locale.Value] =
                new AdminProjectTranslation(translation.Title, translation.Summary);
        }

        return new AdminProjectResponse(
            row.Id,
            row.Link,
            row.Year,
            row.SortOrder,
            row.IsPublished,
            row.Stack,
            translations,
            row.CreatedAtUtc,
            row.UpdatedAtUtc);
    }

    private static bool IsProjectLinkConflict(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ProjectLinkIndex
        };

}