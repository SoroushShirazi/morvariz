// Module 08: durable CAPA maintenance scan job handler.

using System.Text.Json;
using DentalLab.Application.Capa;
using DentalLab.Application.Queue;
using DentalLab.Application.Tenancy;
using DentalLab.Domain.Common;

namespace DentalLab.Infrastructure.Capa;

public sealed class CapaMaintenanceJobHandler(
    CapaMaintenanceService service, ITenantScope tenantScope) : IJobHandler
{
    private sealed record Payload(Guid? OrgId, Guid? ActorMembershipId);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string JobType => CapaJobTypes.MaintenanceScan;

    public async Task<Result> ExecuteAsync(string payloadJson, Guid tenantId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
            return Result.Fail(Errors.Validation("A tenant is required for CAPA maintenance."));
        Payload? payload = null;
        if (!string.IsNullOrWhiteSpace(payloadJson))
        {
            try { payload = JsonSerializer.Deserialize<Payload>(payloadJson, Json); }
            catch (JsonException) { return Result.Fail(Errors.Validation("The CAPA maintenance payload is malformed.")); }
        }
        var orgId = payload?.OrgId ?? tenantId;
        if (orgId != tenantId)
            return Result.Fail(Errors.Forbidden("CAPA maintenance may only scan its tenant."));
        using var scope = tenantScope.BeginScope(tenantId);
        var outcome = await service.ScanAsync(tenantId, payload?.ActorMembershipId ?? Guid.Empty, cancellationToken);
        return outcome.IsSuccess ? Result.Ok() : Result.Fail(outcome.Error!);
    }
}
