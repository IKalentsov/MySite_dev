using Microsoft.AspNetCore.Mvc;
using MySite.Application.Admin;

namespace MySite.Web.Mapping;

/// <summary>Turns an admin use-case answer into the HTTP response the contract states.</summary>
internal static class AdminResultMapping
{
    internal static ActionResult<T> ToActionResult<T>(ControllerBase controller, AdminContentResult<T> result)
    {
        ArgumentNullException.ThrowIfNull(controller);
        ArgumentNullException.ThrowIfNull(result);

        if (result.Status == AdminContentStatus.Success)
        {
            return controller.Ok(result.Value);
        }

        if (result.Status == AdminContentStatus.NotFound)
        {
            return controller.Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Not Found",
                detail: "The requested resource does not exist.");
        }

        if (result.Status == AdminContentStatus.Conflict)
        {
            return ValidationProblem<T>(result.Errors, StatusCodes.Status409Conflict, "Conflict");
        }

        return ValidationProblem<T>(
            result.Errors, StatusCodes.Status400BadRequest, "Validation failed");
    }

    internal static ActionResult<T> NotFound<T>(ControllerBase controller) =>
        controller.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Not Found",
            detail: "The requested resource does not exist.");

    private static ActionResult<T> ValidationProblem<T>(
        IReadOnlyDictionary<string, string[]> errors,
        int statusCode,
        string title)
    {
        var problem = new ValidationProblemDetails(
            errors.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal))
        {
            Status = statusCode,
            Title = title
        };

        // ValidationProblem(details) always answers 400; the conflict case needs its own status code.
        return new ObjectResult(problem)
        {
            StatusCode = statusCode,
            ContentTypes = { "application/problem+json" }
        };
    }
}