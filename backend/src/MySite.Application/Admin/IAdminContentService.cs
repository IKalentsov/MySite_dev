using MySite.Contracts.Admin;

namespace MySite.Application.Admin;

/// <summary>
/// The administration panel's content use cases. They answer in the admin API's shapes and know
/// nothing about HTTP or the database.
/// </summary>
public interface IAdminContentService
{
    Task<AdminProfileResponse?> GetProfileAsync(CancellationToken cancellationToken);

    Task<AdminContentResult<AdminProfileResponse>> SaveProfileAsync(
        SaveAdminProfileRequest request, CancellationToken cancellationToken);

    Task<AdminProjectListResponse> ListProjectsAsync(CancellationToken cancellationToken);

    Task<AdminContentResult<AdminProjectResponse>> GetProjectAsync(
        Guid id, CancellationToken cancellationToken);

    Task<AdminContentResult<AdminProjectResponse>> CreateProjectAsync(
        CreateAdminProjectRequest request, CancellationToken cancellationToken);

    Task<AdminContentResult<AdminProjectResponse>> ReplaceProjectAsync(
        Guid id, SaveAdminProjectRequest request, CancellationToken cancellationToken);

    Task<bool> DeleteProjectAsync(Guid id, CancellationToken cancellationToken);
}
