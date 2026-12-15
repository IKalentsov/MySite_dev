using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MySite.Application.Admin;
using MySite.Contracts.Admin;
using MySite.Web.Middleware;

namespace MySite.Web.Controllers;

/// <summary>The owner's session: sign in, check the current session and sign out.</summary>
[ApiController]
[Route("api/v1/admin/session")]
public sealed class AdminAuthController : ControllerBase
{
    /// <summary>The named rate-limiting policy applied to the sign-in request.</summary>
    public const string LoginRateLimitPolicy = "admin-login";

    private readonly IAdminAuthService _auth;

    /// <summary>Creates the controller.</summary>
    /// <param name="auth">Runs the owner sign-in, sign-out and session-check scenarios.</param>
    public AdminAuthController(IAdminAuthService auth)
    {
        _auth = auth;
    }

    /// <summary>Signs the owner in and returns an opaque session token and its absolute expiry.</summary>
    /// <param name="request">The password to check.</param>
    /// <param name="cancellationToken">Cancels the operation when the caller disconnects.</param>
    /// <response code="200">The session token and its expiry.</response>
    /// <response code="401">The password is not valid. The answer does not say why.</response>
    /// <response code="429">Too many sign-in attempts from this client.</response>
    [HttpPost]
    [EnableRateLimiting(LoginRateLimitPolicy)]
    [ProducesResponseType<AdminLoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AdminLoginResponse>> Login(
        [FromBody] AdminLoginRequest? request, CancellationToken cancellationToken)
    {
        var result = await _auth.LoginAsync(request?.Password ?? string.Empty, cancellationToken);

        if (!result.Succeeded || result.Token is null || result.ExpiresAtUtc is null)
        {
            return Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Unauthorized",
                detail: "The password is not valid.");
        }

        return Ok(new AdminLoginResponse(result.Token, result.ExpiresAtUtc.Value));
    }

    /// <summary>Returns the absolute expiry of the current session.</summary>
    /// <param name="cancellationToken">Cancels the operation when the caller disconnects.</param>
    /// <response code="200">The session is valid.</response>
    /// <response code="401">The session is missing, expired or revoked.</response>
    [HttpGet]
    [ProducesResponseType<AdminSessionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public ActionResult<AdminSessionResponse> GetSession(CancellationToken cancellationToken)
    {
        _ = cancellationToken;

        if (HttpContext.Items[AdminSessionMiddleware.ExpiresAtItemKey] is DateTime expiresAtUtc)
        {
            return Ok(new AdminSessionResponse(expiresAtUtc));
        }

        return Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "Unauthorized",
            detail: "A valid owner session is required.");
    }

    /// <summary>Revokes the current session on the server.</summary>
    /// <param name="cancellationToken">Cancels the operation when the caller disconnects.</param>
    /// <response code="204">The session is revoked.</response>
    /// <response code="401">The session is missing, expired or revoked.</response>
    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var token = HttpContext.Items[AdminSessionMiddleware.TokenItemKey] as string;
        await _auth.LogoutAsync(token, cancellationToken);

        return NoContent();
    }
}
