using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using MySite.Infrastructure.Postgres.Persistence;
using MySite.Web;
using MySite.Web.HealthChecks;
using MySite.Web.Middleware;
using MySite.Web.Password;
using MySite.Web.Seeding;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProgramDependencies(builder.Configuration);

var app = builder.Build();

if (args is ["migrate"])
{
    await using var scope = app.Services.CreateAsyncScope();
    var database = scope.ServiceProvider.GetRequiredService<MySiteDbContext>();
    await database.Database.MigrateAsync();
    return 0;
}

if (SeedCommand.IsRequested(args))
{
    await using var scope = app.Services.CreateAsyncScope();
    return await SeedCommand.RunAsync(scope.ServiceProvider, args, CancellationToken.None);
}

if (PasswordCommand.IsRequested(args))
{
    await using var scope = app.Services.CreateAsyncScope();
    return await PasswordCommand.RunAsync(
        scope.ServiceProvider,
        args,
        PasswordCommand.ReadPasswordAsync,
        Console.Out,
        Console.Error,
        CancellationToken.None);
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<AdminSessionMiddleware>();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();

app.MapControllers();

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains(HealthCheckTags.Live)
});

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains(HealthCheckTags.Ready)
});

await app.RunAsync();
return 0;

/// <summary>The application entry point, exposed as a partial type for the HTTP test host.</summary>
public partial class Program
{
    /// <summary>Creates the marker type; the application itself is started from the entry point.</summary>
    protected Program()
    {
    }
}