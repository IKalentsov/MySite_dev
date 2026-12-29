using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using Microsoft.EntityFrameworkCore;
using MySite.Application.Content.Seeding;
using MySite.Domain.Content;

namespace MySite.Infrastructure.Postgres.Persistence.Repositories;

/// <summary>Evaluates and optionally writes a validated seed plan inside one transaction.</summary>
internal sealed class ContentSeedWriter : IContentSeedWriter
{
    private static readonly JsonSerializerOptions DisplayOptions = new()
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    };

    private readonly MySiteDbContext _context;

    /// <summary>Creates the writer with the specified database context.</summary>
    /// <param name="context">The database context used to read and persist entities.</param>
    public ContentSeedWriter(MySiteDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<ContentSeedOutcome> SeedAsync(
        ContentSeedPlan plan, CancellationToken cancellationToken)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        // --- Profile (singleton) ---
        var profile = await _context.OwnerProfiles
            .Include(p => p.Translations)
            .OrderBy(p => p.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var details = new List<string>();
        foreach (var locale in Locale.All)
        {
            var old = profile?.Translations.SingleOrDefault(t => t.Locale == locale);
            var next = plan.Profile.Texts.SingleOrDefault(t => t.Locale == locale);
            Compare(details, $"Profile {locale.Value}.headline", old?.Headline, next?.Headline);
            Compare(details, $"Profile {locale.Value}.about", old?.About, next?.About);
        }

        var profileUpdated = profile is not null && details.Count > 0;

        // --- Projects (identity by link) ---
        var projects = await _context.Projects
            .Include(p => p.Translations)
            .Include(p => p.Stack)
            .ToListAsync(cancellationToken);

        var additions = new List<ProjectSeed>();
        var updates = new List<(Project Stored, ProjectSeed Seed)>();
        foreach (var seed in plan.Projects)
        {
            var stored = projects.Find(p => string.Equals(p.Link, seed.Link, StringComparison.Ordinal));
            if (stored is null)
            {
                details.Add($"{seed.Link} created");
                additions.Add(seed);
            }
            else if (CompareProject(details, stored, seed))
            {
                updates.Add((stored, seed));
            }
            else
            {
                details.Add($"{seed.Link} unchanged");
            }
        }

        var planLinks = plan.Projects.Select(p => p.Link).ToHashSet(StringComparer.Ordinal);
        var absentLinks = projects
            .Where(p => !planLinks.Contains(p.Link))
            .Select(p => p.Link)
            .OrderBy(l => l, StringComparer.Ordinal)
            .ToList();

        var outcome = new ContentSeedOutcome(
            profile is null,
            profileUpdated,
            additions.Count,
            updates.Count,
            plan.Projects.Count - additions.Count - updates.Count,
            absentLinks)
        {
            Details = details
        };

        if (plan.Mode == SeedMode.Preview)
        {
            return outcome with { Status = SeedContentStatus.Previewed };
        }

        if (plan.Mode != SeedMode.Confirmed && (profileUpdated || updates.Count > 0))
        {
            return outcome with { Status = SeedContentStatus.ConfirmationRequired };
        }

        var now = DateTime.UtcNow;
        if (profile is null)
        {
            profile = OwnerProfile.Create(Guid.NewGuid(), now, now);
            profile.ReplaceTexts(plan.Profile.Texts);
            _context.OwnerProfiles.Add(profile);
        }
        else if (profileUpdated)
        {
            ReplaceProfile(profile, plan.Profile.Texts, now);
        }

        foreach (var seed in additions)
        {
            var project = Project.Create(Guid.NewGuid(), seed.Link, seed.Year, seed.SortOrder, seed.IsPublished, now, now);
            project.ReplaceTexts(seed.Texts);
            project.ReplaceStack(seed.Stack);
            _context.Projects.Add(project);
        }

        foreach (var (stored, seed) in updates)
        {
            ReplaceProject(stored, seed, now);
        }

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return outcome;
    }

    private static bool CompareProject(List<string> details, Project project, ProjectSeed seed)
    {
        var before = details.Count;
        Compare(details, $"{seed.Link} year", project.Year, seed.Year);
        Compare(details, $"{seed.Link} sortOrder", project.SortOrder, seed.SortOrder);
        Compare(details, $"{seed.Link} isPublished", project.IsPublished, seed.IsPublished);

        foreach (var locale in Locale.All)
        {
            var old = project.Translations.SingleOrDefault(t => t.Locale == locale);
            var next = seed.Texts.SingleOrDefault(t => t.Locale == locale);
            Compare(details, $"{seed.Link} {locale.Value}.title", old?.Title, next?.Title);
            Compare(details, $"{seed.Link} {locale.Value}.summary", old?.Summary, next?.Summary);
        }

        var stack = project.Stack.OrderBy(s => s.Position).Select(s => s.Name).ToArray();
        if (!stack.SequenceEqual(seed.Stack, StringComparer.Ordinal))
        {
            var previous = JsonSerializer.Serialize(stack, DisplayOptions);
            var nextStack = JsonSerializer.Serialize(seed.Stack, DisplayOptions);
            details.Add($"{seed.Link} stack: {previous} -> {nextStack}");
        }

        return details.Count != before;
    }

    private static void Compare<T>(List<string> details, string field, T previous, T next)
    {
        if (!EqualityComparer<T>.Default.Equals(previous, next))
        {
            details.Add($"{field}: {JsonSerializer.Serialize(previous, DisplayOptions)} -> {JsonSerializer.Serialize(next, DisplayOptions)}");
        }
    }

    /// <summary>Replaces the profile's texts and attaches any newly created translations.</summary>
    private void ReplaceProfile(
        OwnerProfile profile, IReadOnlyList<ProfileText> texts, DateTime updatedAtUtc)
    {
        var knownTranslationIds = profile.Translations.Select(t => t.Id).ToHashSet();

        profile.ReplaceTexts(texts);
        profile.MarkUpdated(updatedAtUtc);

        // A row the domain creates is not known to the change tracker. Without an explicit Add,
        // EF treats it as an existing row and issues an UPDATE that matches nothing.
        profile.Translations
            .Where(t => !knownTranslationIds.Contains(t.Id))
            .ToList()
            .ForEach(t => _context.Add(t));
    }

    /// <summary>Replaces the project's data and attaches any newly created translations or stack items.</summary>
    private void ReplaceProject(Project project, ProjectSeed seed, DateTime updatedAtUtc)
    {
        var knownTranslationIds = project.Translations.Select(t => t.Id).ToHashSet();
        var knownStackItemIds = project.Stack.Select(i => i.Id).ToHashSet();

        project.Update(seed.Year, seed.SortOrder, seed.IsPublished, updatedAtUtc);
        project.ReplaceTexts(seed.Texts);
        project.ReplaceStack(seed.Stack);

        // Rows the domain creates are not known to the change tracker; attach them explicitly as
        // added, or EF will UPDATE a key that does not exist yet.
        project.Translations
            .Where(t => !knownTranslationIds.Contains(t.Id))
            .ToList()
            .ForEach(t => _context.Add(t));

        project.Stack
            .Where(i => !knownStackItemIds.Contains(i.Id))
            .ToList()
            .ForEach(i => _context.Add(i));
    }
}
