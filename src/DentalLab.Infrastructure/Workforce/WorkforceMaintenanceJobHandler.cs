// Module 06: durable maintenance scan job handler (expiry/renewal reminders,
// development reminders, coverage risk notification, schedule revalidation).

using System.Text.Json;
using DentalLab.Application.Queue;
using DentalLab.Application.Tenancy;
using DentalLab.Application.Workforce;
using DentalLab.Domain.Common;

namespace DentalLab.Infrastructure.Workforce;

public sealed class WorkforceMaintenanceJobHandler(
    WorkforceMaintenanceService service, ITenantScope tenantScope) : IJobHandler
{
    private sealed record Payload(Guid? OrgId, Guid? ActorMembershipId);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string JobType => WorkforceJobTypes.MaintenanceScan;

    public async Task<Result> ExecuteAsync(string payloadJson, Guid tenantId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
            return Result.Fail(Errors.Validation("A tenant is required for workforce maintenance."));
        Payload? payload = null;
        if (!string.IsNullOrWhiteSpace(payloadJson))
        {
            try { payload = JsonSerializer.Deserialize<Payload>(payloadJson, Json); }
            catch (JsonException) { return Result.Fail(Errors.Validation("The workforce maintenance payload is malformed.")); }
        }
        var orgId = payload?.OrgId ?? tenantId;
        if (orgId != tenantId)
            return Result.Fail(Errors.Forbidden("Workforce maintenance may only scan its tenant."));
        using var scope = tenantScope.BeginScope(tenantId);
        var outcome = await service.ScanAsync(tenantId, payload?.ActorMembershipId ?? Guid.Empty, cancellationToken);
        return outcome.IsSuccess ? Result.Ok() : Result.Fail(outcome.Error!);
    }
}
