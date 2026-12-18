// Module 05: durable background job handler for optimization runs. The queue
// supplies the tenant; the handler opens an explicit tenant scope before
// touching tenant-filtered data and delegates idempotent execution.

using System.Text.Json;
using DentalLab.Application.Queue;
using DentalLab.Application.Scheduling;
using DentalLab.Application.Tenancy;
using DentalLab.Domain.Common;

namespace DentalLab.Infrastructure.Scheduling;

public sealed class ProductionOptimizationJobHandler(
    ProductionOptimizationExecutor executor, ITenantScope tenantScope) : IJobHandler
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string JobType => ProductionOptimizationJobTypes.Run;

    public async Task<Result> ExecuteAsync(
        string payloadJson, Guid tenantId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
            return Result.Fail(Errors.Validation("A tenant is required for optimization execution."));
        ProductionOptimizationJobPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<ProductionOptimizationJobPayload>(payloadJson, Json);
        }
        catch (JsonException)
        {
            return Result.Fail(Errors.Validation("The optimization execution payload is malformed."));
        }
        if (payload is null || payload.RunId == Guid.Empty)
            return Result.Fail(Errors.Validation("The optimization execution payload is incomplete."));
        using var scope = tenantScope.BeginScope(tenantId);
        return await executor.ExecuteRunAsync(tenantId, payload.RunId, cancellationToken);
    }
}
