// Runs a diagnostic integration activity write in a fresh DI scope so the row
// commits independently of the request's unit of work (see IIntegrationActivityLog).
// A failure here is swallowed on purpose: telemetry must never break traffic.

using DentalLab.Application.Integration;
using DentalLab.Application.Integration.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.Infrastructure.Integration;

public sealed class ScopedIntegrationActivityLog(IServiceScopeFactory scopes) : IIntegrationActivityLog
{
    public async Task LogAsync(
        Guid orgId, Guid? partnerId, string kind, string? endpoint, string? method,
        string outcome, int? httpStatus, long? durationMs, string? errorCategory,
        string? correlationId, CancellationToken ct = default)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IntegrationActivityService>();
            await service.LogAsync(orgId, partnerId, kind, endpoint, method, outcome,
                httpStatus, durationMs, errorCategory, correlationId, ct);
        }
        catch (Exception)
        {
            // Best-effort diagnostics: never break or mask the caller's response.
        }
    }
}
