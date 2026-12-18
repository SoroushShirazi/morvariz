// Module 09: durable costing maintenance scan job handler.

using System.Text.Json;
using DentalLab.Application.Costing;
using DentalLab.Application.Queue;
using DentalLab.Application.Tenancy;
using DentalLab.Domain.Common;

namespace DentalLab.Infrastructure.Costing;

public sealed class CostingMaintenanceJobHandler(
    CostingMaintenanceService service, ITenantScope tenantScope) : IJobHandler
{
    private sealed record Payload(Guid? OrgId, Guid? ActorMembershipId);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public string JobType => CostingJobTypes.MaintenanceScan;

    public async Task<Result> ExecuteAsync(string payloadJson, Guid tenantId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty) return Result.Fail(Errors.Validation("A tenant is required for costing maintenance."));
        Payload? payload = null;
        if (!string.IsNullOrWhiteSpace(payloadJson))
        {
            try { payload = JsonSerializer.Deserialize<Payload>(payloadJson, Json); }
            catch (JsonException) { return Result.Fail(Errors.Validation("The costing maintenance payload is malformed.")); }
        }
        var orgId = payload?.OrgId ?? tenantId;
        if (orgId != tenantId) return Result.Fail(Errors.Forbidden("Costing maintenance may only scan its tenant."));
        using var scope = tenantScope.BeginScope(tenantId);
        var outcome = await service.ScanInternalAsync(tenantId, payload?.ActorMembershipId ?? Guid.Empty, cancellationToken);
        return outcome.IsSuccess ? Result.Ok() : Result.Fail(outcome.Error!);
    }
}
