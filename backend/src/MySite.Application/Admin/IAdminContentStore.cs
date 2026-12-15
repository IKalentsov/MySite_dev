using MySite.Contracts.Admin;
using MySite.Domain.Content;

namespace MySite.Application.Admin;

/// <summary>
/// Persists the administration panel's content changes and answers its reads as contracts. Each
/// write is one atomic operation of a single use case: a profile or a project together with its
/// translations and stack. The surrounding transaction belongs to the use case.
/// </summary>
public interface IAdminContentStore
{
    Task<AdminProfileResponse?> GetProfileAsync(CancellationToken cancellationToken);

    Task<OwnerProfile> SaveProfileAsync(
        ProfileDraft draft, DateTime updatedAtUtc, CancellationToken cancellationToken);

    Task<IReadOnlyList<AdminProjectResponse>> ListProjectsAsync(CancellationToken cancellationToken);

    Task<AdminProjectResponse?> GetProjectAsync(Guid id, CancellationToken cancellationToken);

    Task<AdminWriteOutcome> CreateProjectAsync(
        ProjectDraft draft, DateTime utcNow, CancellationToken cancellationToken);

    Task<AdminWriteOutcome> ReplaceProjectAsync(
        Guid id, ProjectDraft draft, DateTime utcNow, CancellationToken cancellationToken);

    Task<bool> DeleteProjectAsync(Guid id, CancellationToken cancellationToken);
}
