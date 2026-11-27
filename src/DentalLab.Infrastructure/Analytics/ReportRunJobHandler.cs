// Feature 44: durable scheduled-report handler. The queue supplies the tenant;
// the handler opens an explicit tenant scope before touching data and rebuilds
// the actor context from live membership state inside ReportRunService.
// Retries are bounded by the existing JobRunner; execution is idempotent per
// schedule cycle.

using System.Text.Json;
using DentalLab.Application.Analytics;
using DentalLab.Application.Queue;
using DentalLab.Application.Tenancy;
using DentalLab.Domain.Common;

namespace DentalLab.Infrastructure.Analytics;

public sealed class ReportRunJobHandler(
    ReportRunService runs, ITenantScope tenantScope) : IJobHandler
{
    public string JobType => ReportRunService.JobType;

    public async Task<Result> ExecuteAsync(
        string payloadJson, Guid tenantId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
            return Result.Fail(Errors.Validation("A tenant is required for report execution."));
        Payload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<Payload>(
                payloadJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException)
        {
            return Result.Fail(Errors.Validation("The report execution payload is malformed."));
        }
        if (payload is null || payload.ReportId == Guid.Empty || payload.MembershipId == Guid.Empty)
            return Result.Fail(Errors.Validation("The report execution payload is incomplete."));
        // The queue supplies the tenant; open an explicit scope before any
        // query so tenant-filtered reads resolve to this tenant (monitors run
        // scope-free and must never set it; single-tenant handlers must).
        using var scope = tenantScope.BeginScope(tenantId);
        return await runs.RunScheduledAsync(
            tenantId, payload.ReportId, payload.ScheduleId, payload.MembershipId, payload.DueAtUtc, cancellationToken);
    }

    private sealed record Payload(
        Guid ReportId, Guid ScheduleId, Guid MembershipId, DateTimeOffset DueAtUtc);
}
