using Microsoft.EntityFrameworkCore;
using MySite.Application.Admin;
using MySite.Domain.Content;
using Npgsql;

namespace MySite.Infrastructure.Postgres.Persistence.Repositories;

/// <summary>
/// Persists the administration panel's content changes. Each public method is one atomic business
/// operation: one SaveChanges inside one transaction, through the domain methods that own the
/// entity rules. The database's unique index on the project link is the final arbiter of a
/// conflict, so two concurrent saves cannot both win.
/// </summary>
internal sealed class AdminContentRepository : IAdminContentStore
{
    private const string ProjectLinkIndex = "ix_projects_link";

    private readonly MySiteDbContext _context;

    public AdminContentRepository(MySiteDbContext context)
    {
        _context = context;
    }

    public async Task<OwnerProfile?> GetProfileAsync(CancellationToken cancellationToken) =>
        await _context.OwnerProfiles
            .AsNoTracking()
            .Include(profile => profile.Translations)
            .OrderBy(profile => profile.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<OwnerProfile> SaveProfileAsync(
        ProfileDraft draft, DateTime updatedAtUtc, CancellationToken cancellationToken)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        var profile = await _context.OwnerProfiles
            .Include(existing => existing.Translations)
            .OrderBy(existing => existing.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (profile is null)
        {
            profile = OwnerProfile.Create(Guid.NewGuid(), updatedAtUtc, updatedAtUtc);
            profile.ReplaceTexts(draft.Texts);
            _context.OwnerProfiles.Add(profile);
        }
        else
        {
            var knownTranslationIds = profile.Translations.Select(translation => translation.Id).ToHashSet();
            profile.ReplaceTexts(draft.Texts);
            profile.MarkUpdated(updatedAtUtc);

            // Rows the domain creates are unknown to the change tracker; attach them as added, or
            // EF would issue an UPDATE for a key that does not exist yet.
            foreach (var translation in profile.Translations.Where(row => !knownTranslationIds.Contains(row.Id)))
            {
                _context.Add(translation);
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return profile;
    }

    public async Task<IReadOnlyList<Project>> ListProjectsAsync(CancellationToken cancellationToken) =>
        await _context.Projects
            .AsNoTracking()
            .Include(project => project.Translations)
            .Include(project => project.Stack)
            .OrderByDescending(project => project.Year)
            .ThenBy(project => project.SortOrder)
            .ThenBy(project => project.Id)
            .ToListAsync(cancellationToken);

    public async Task<Project?> GetProjectAsync(Guid id, CancellationToken cancellationToken) =>
        await _context.Projects
            .AsNoTracking()
            .Include(project => project.Translations)
            .Include(project => project.Stack)
            .FirstOrDefaultAsync(project => project.Id == id, cancellationToken);

    public async Task<AdminWriteOutcome> CreateProjectAsync(
        ProjectDraft draft, DateTime utcNow, CancellationToken cancellationToken)
    {
        var project = Project.Create(
            Guid.NewGuid(), draft.Link, draft.Year, draft.SortOrder, draft.IsPublished, utcNow, utcNow);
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
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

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
        project.Update(draft.Year, draft.SortOrder, draft.IsPublished, utcNow);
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
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsProjectLinkConflict(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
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

    private static bool IsProjectLinkConflict(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ProjectLinkIndex
        };
}
