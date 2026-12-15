using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using MySite.Application;
using MySite.Infrastructure.Postgres;
using Microsoft.Extensions.Options;
using MySite.Web.Configuration;
using MySite.Web.Controllers;
using MySite.Web.HealthChecks;

namespace MySite.Web;

/// <summary>Composes the application: the web surface and the infrastructure behind it.</summary>
public static class DependencyInjectionExtension
{
    /// <summary>Adds everything the application needs to run.</summary>
    /// <param name="services">The collection the registrations are added to.</param>
    /// <param name="configuration">The configuration the layers below read from.</param>
    /// <returns>The same collection, so registrations can be chained.</returns>
    public static IServiceCollection AddProgramDependencies(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddApplication().AddWebDependencies(configuration).AddInfrastructure(configuration);

        return services;
    }

    /// <summary>Adds the transport: controllers, the OpenAPI document and the health probes.</summary>
    /// <param name="services">The collection the registrations are added to.</param>
    /// <param name="configuration">The configuration the login rate limit is read from.</param>
    /// <returns>The same collection, so registrations can be chained.</returns>
    public static IServiceCollection AddWebDependencies(
        this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddControllers();
        services.AddOpenApi();

        // One error shape for the whole API, in the RFC 7807 form.
        services.AddProblemDetails();

        // Sign-in settings are bound to a typed options object, validated at start-up. The limit
        // is a setting so a test host can raise it for the non-rate-limit scenarios.
        services.AddOptions<AdminLoginOptions>()
            .Bind(configuration.GetSection(AdminLoginOptions.SectionName))
            .Validate(
                loginOptions => loginOptions.LoginAttemptsPerMinute >= 1,
                "Admin:LoginAttemptsPerMinute must be at least 1.")
            .ValidateOnStart();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AdminAuthController.LoginRateLimitPolicy, httpContext =>
            {
                var loginOptions = httpContext.RequestServices
                    .GetRequiredService<IOptions<AdminLoginOptions>>().Value;

                return RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = loginOptions.LoginAttemptsPerMinute,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });
            options.OnRejected = async (rejection, cancellationToken) =>
            {
                var response = rejection.HttpContext.Response;
                response.StatusCode = StatusCodes.Status429TooManyRequests;

                await response.WriteAsJsonAsync(
                    new ProblemDetails
                    {
                        Type = "https://tools.ietf.org/html/rfc6585#section-4",
                        Title = "Too Many Requests",
                        Status = StatusCodes.Status429TooManyRequests,
                        Detail = "Too many sign-in attempts. Try again later."
                    },
                    options: null,
                    contentType: "application/problem+json",
                    cancellationToken: cancellationToken);
            };
        });

        // Liveness answers whether the process is up; readiness answers whether it can serve traffic.
        // The route filters on the tag, so a further readiness check is added by tagging it.
        services.AddHealthChecks()
            .AddCheck(HealthCheckNames.Self, () => HealthCheckResult.Healthy(), tags: [HealthCheckTags.Live])
            .AddCheck<PostgresHealthCheck>(HealthCheckNames.Postgres, tags: [HealthCheckTags.Ready]);

        return services;
    }
}