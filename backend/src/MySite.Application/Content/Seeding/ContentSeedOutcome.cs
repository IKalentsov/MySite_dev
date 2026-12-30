namespace MySite.Application.Content.Seeding;

/// <summary>Describes the proposed or applied changes.</summary>
public sealed record ContentSeedOutcome(
    bool ProfileCreated,
    bool ProfileUpdated,
    int ProjectsCreated,
    int ProjectsUpdated,
    int ProjectsUnchanged,
    IReadOnlyList<string> AbsentProjectLinks)
{
    public SeedContentStatus Status { get; init; } = SeedContentStatus.Seeded;

    public IReadOnlyList<string> Details { get; init; } = [];
}
