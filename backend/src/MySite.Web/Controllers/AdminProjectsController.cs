using Microsoft.AspNetCore.Mvc;
using MySite.Application.Admin;
using MySite.Contracts.Admin;
using MySite.Web.Mapping;

namespace MySite.Web.Controllers;

/// <summary>Portfolio projects in the administration panel, including drafts.</summary>
[ApiController]
[Route("api/v1/admin/projects")]
public sealed class AdminProjectsController : ControllerBase
{
    private readonly IAdminContentService _content;

    /// <summary>Creates the controller.</summary>
    /// <param name="content">Runs the admin content scenarios.</param>
    public AdminProjectsController(IAdminContentService content)
    {
        _content = content;
    }

    /// <summary>Returns every stored project, drafts included, in the public order.</summary>
    /// <param name="cancellationToken">Cancels the operation when the caller disconnects.</param>
    /// <response code="200">All projects, ordered by year descending, sort order, then identifier.</response>
    /// <response code="401">A valid owner session is required.</response>
    [HttpGet]
    [ProducesResponseType<AdminProjectListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AdminProjectListResponse>> List(CancellationToken cancellationToken) =>
        Ok(await _content.ListProjectsAsync(cancellationToken));

    /// <summary>Creates a new portfolio project. A new project is always an unpublished draft.</summary>
    /// <param name="request">The complete project content.</param>
    /// <param name="cancellationToken">Cancels the operation when the caller disconnects.</param>
    /// <response code="201">The created draft.</response>
    /// <response code="400">The content is invalid; nothing was created.</response>
    /// <response code="401">A valid owner session is required.</response>
    /// <response code="409">Another portfolio project already uses this link.</response>
    [HttpPost]
    [ProducesResponseType<AdminProjectResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminProjectResponse>> Create(
        [FromBody] CreateAdminProjectRequest? request, CancellationToken cancellationToken)
    {
        if (request is null)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Validation failed",
                detail: "A project request body is required.");
        }

        var result = await _content.CreateProjectAsync(request, cancellationToken);

        if (result.Status != AdminContentStatus.Success || result.Value is null)
        {
            return AdminResultMapping.ToActionResult(this, result);
        }

        var created = result.Value;

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Returns one project with all its translations and its ordered stack.</summary>
    /// <param name="id">The project's stable identifier.</param>
    /// <param name="cancellationToken">Cancels the operation when the caller disconnects.</param>
    /// <response code="200">The stored project.</response>
    /// <response code="401">A valid owner session is required.</response>
    /// <response code="404">No project has this identifier.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<AdminProjectResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminProjectResponse>> GetById(
        Guid id, CancellationToken cancellationToken) =>
        AdminResultMapping.ToActionResult(this, await _content.GetProjectAsync(id, cancellationToken));

    /// <summary>Replaces a project, its translations and its stack as one resource.</summary>
    /// <param name="id">The project's stable identifier.</param>
    /// <param name="request">The complete project content.</param>
    /// <param name="cancellationToken">Cancels the operation when the caller disconnects.</param>
    /// <response code="200">The stored project after the save.</response>
    /// <response code="400">The content is invalid; nothing was changed.</response>
    /// <response code="401">A valid owner session is required.</response>
    /// <response code="404">No project has this identifier.</response>
    /// <response code="409">Another portfolio project already uses this link.</response>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<AdminProjectResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminProjectResponse>> Replace(
        Guid id, [FromBody] SaveAdminProjectRequest? request, CancellationToken cancellationToken)
    {
        if (request is null)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Validation failed",
                detail: "A project request body is required.");
        }

        var result = await _content.ReplaceProjectAsync(id, request, cancellationToken);

        return AdminResultMapping.ToActionResult(this, result);
    }

    /// <summary>Deletes a project together with its translations and stack.</summary>
    /// <param name="id">The project's stable identifier.</param>
    /// <param name="cancellationToken">Cancels the operation when the caller disconnects.</param>
    /// <response code="204">The project is deleted.</response>
    /// <response code="401">A valid owner session is required.</response>
    /// <response code="404">No project has this identifier.</response>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await _content.DeleteProjectAsync(id, cancellationToken);

        return deleted
            ? NoContent()
            : Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Not Found",
                detail: "The requested resource does not exist.");
    }
}