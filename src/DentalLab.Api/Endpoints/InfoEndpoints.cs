// M03 foundation: the only business-surface endpoint of the scaffold — service identity.
// Returns REAL runtime data (assembly version, environment, framework, UTC clock). No fake domain data.

using System.Reflection;
using System.Runtime.Versioning;
using DentalLab.Api.Middleware;
using DentalLab.Domain.Common;

namespace DentalLab.Api.Endpoints;

public static class InfoEndpoints
{
    public static IEndpointRouteBuilder MapInfo(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/info", (IHostEnvironment env, IClock clock) =>
            {
                var assembly = Assembly.GetExecutingAssembly();
                return Results.Ok(new
                {
                    service = "DentalLab.Api",
                    version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                        ?? assembly.GetName().Version?.ToString() ?? "unknown",
                    environment = env.EnvironmentName,
                    framework = Assembly.GetEntryAssembly()
                        ?.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName ?? "unknown",
                    utcNow = clock.UtcNow
                });
            })
            .WithName("GetServiceInfo")
            .WithTags("Platform")
            .WithSummary("Service identity and runtime info (scaffold probe).")
            .Produces(StatusCodes.Status200OK);

        return app;
    }
}
