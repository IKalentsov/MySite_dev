using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;
using MySite.Application.Admin;

namespace MySite.Web.Middleware;

/// <summary>
/// The single authentication mechanism of the admin API. Every route under
/// <c>/api/v1/admin</c> needs a valid owner session bearer token; only the sign-in request is
/// anonymous. A missing, expired, revoked, forged or malformed token answers the same
/// RFC 7807 401. The backend never trusts a cookie: the token travels only in the Authorization
/// header.
/// </summary>
public sealed class AdminSessionMiddleware
{
    /// <summary>The item key under which the validated session expiry is stored.</summary>
    public const string ExpiresAtItemKey = "AdminSessionExpiresAtUtc";

    /// <summary>The item key under which the validated bearer token is stored.</summary>
    public const string TokenItemKey = "AdminSessionToken";

    private const string AdminPrefix = "/api/v1/admin";
    private const string SessionRoute = "/api/v1/admin/session";
    private const string BearerPrefix = "Bearer ";

    private readonly RequestDelegate _next;

    /// <summary>Creates the middleware.</summary>
    /// <param name="next">The next stage of the request pipeline.</param>
    public AdminSessionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    /// <summary>Rejects admin requests without a valid session and passes the rest through.</summary>
    /// <param name="context">The current request.</param>
    /// <param name="auth">Checks whether a session token is valid.</param>
    public async Task InvokeAsync(HttpContext context, IAdminAuthService auth)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(auth);

        var path = context.Request.Path;

        if (!path.StartsWithSegments(AdminPrefix, StringComparison.OrdinalIgnoreCase)
            || IsSignIn(context, path))
        {
            await _next(context);
            return;
        }

        var token = ReadBearerToken(context.Request.Headers.Authorization);
        var expiresAtUtc = await auth.ValidateSessionAsync(token, context.RequestAborted);

        if (expiresAtUtc is null || token is null)
        {
            await WriteUnauthorizedAsync(context);
            return;
        }

        context.Items[ExpiresAtItemKey] = expiresAtUtc.Value;
        context.Items[TokenItemKey] = token;

        await _next(context);
    }

    /// <summary>Reads an opaque bearer token from an Authorization header value.</summary>
    /// <param name="authorization">The header value.</param>
    /// <returns>The token, or null when the header is not exactly one bearer token.</returns>
    public static string? ReadBearerToken(StringValues authorization)
    {
        if (authorization.Count != 1 || authorization[0] is not { } value)
        {
            return null;
        }

        if (!value.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var token = value[BearerPrefix.Length..].Trim();

        return token.Length == 0 ? null : token;
    }

    private static bool IsSignIn(HttpContext context, PathString path) =>
        HttpMethods.IsPost(context.Request.Method)
        && string.Equals(path.Value, SessionRoute, StringComparison.OrdinalIgnoreCase);

    private static async Task WriteUnauthorizedAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;

        var problem = new ProblemDetails
        {
            Type = "https://tools.ietf.org/html/rfc9110#section-15.5.2",
            Title = "Unauthorized",
            Status = StatusCodes.Status401Unauthorized,
            Detail = "A valid owner session is required."
        };

        await context.Response.WriteAsJsonAsync(
            problem, options: null, contentType: "application/problem+json", cancellationToken: context.RequestAborted);
    }
}