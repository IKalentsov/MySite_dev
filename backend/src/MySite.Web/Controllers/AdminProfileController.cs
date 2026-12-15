using Microsoft.AspNetCore.Mvc;
using MySite.Application.Admin;
using MySite.Contracts.Admin;
using MySite.Web.Mapping;

namespace MySite.Web.Controllers;

/// <summary>The owner profile in the administration panel: every translation, editable as one resource.</summary>
[ApiController]
[Route("api/v1/admin/profile")]
public sealed class AdminProfileController : ControllerBase
{
    private readonly IAdminContentService _content;

    /// <summary>Creates the controller.</summary>
    /// <param name="content">Runs the admin content scenarios.</param>
    public AdminProfileController(IAdminContentService content)
    {
        _content = content;
    }

    /// <summary>Returns the profile with all translations, or 404 when it has not been created yet.</summary>
    /// <param name="cancellationToken">Cancels the operation when the caller disconnects.</param>
    /// <response code="200">The stored profile with every translation.</response>
    /// <response code="401">A valid owner session is required.</response>
    /// <response code="404">The profile has not been created yet.</response>
    [HttpGet]
    [ProducesResponseType<AdminProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminProfileResponse>> GetProfile(CancellationToken cancellationToken)
    {
        var profile = await _content.GetProfileAsync(cancellationToken);

        return profile is null ? AdminResultMapping.NotFound<AdminProfileResponse>(this) : Ok(profile);
    }

    /// <summary>Replaces the profile with the given translations; the first save creates it.</summary>
    /// <param name="request">The complete profile content.</param>
    /// <param name="cancellationToken">Cancels the operation when the caller disconnects.</param>
    /// <response code="200">The stored profile after the save.</response>
    /// <response code="400">The content is invalid; nothing was changed.</response>
    /// <response code="401">A valid owner session is required.</response>
    [HttpPut]
    [ProducesResponseType<AdminProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AdminProfileResponse>> SaveProfile(
        [FromBody] SaveAdminProfileRequest? request, CancellationToken cancellationToken)
    {
        if (request is null)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Validation failed",
                detail: "A profile request body is required.");
        }

        var result = await _content.SaveProfileAsync(request, cancellationToken);

        return AdminResultMapping.ToActionResult(this, result);
    }
}