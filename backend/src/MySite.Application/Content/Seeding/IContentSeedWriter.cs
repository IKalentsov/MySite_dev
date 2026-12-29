namespace MySite.Application.Content.Seeding;

/// <summary>Compares a validated plan against storage and applies it when authorized.</summary>
public interface IContentSeedWriter
{
    /// <summary>Evaluates the plan and performs any authorized writes in one transaction.</summary>
    /// <param name="plan">The validated seed plan to apply.</param>
    /// <param name="cancellationToken">Cancels the write when the caller disconnects.</param>
    /// <returns>Describes what the operation created, updated, or left unchanged.</returns>
    Task<ContentSeedOutcome> SeedAsync(ContentSeedPlan plan, CancellationToken cancellationToken);
}
