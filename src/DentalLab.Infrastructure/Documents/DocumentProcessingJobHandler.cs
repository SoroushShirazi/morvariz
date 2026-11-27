// MP24: durable job handler. The queue supplies the tenant; the handler opens
// an explicit tenant scope before any query and delegates to the application
// processor. Retries are bounded by the existing JobRunner.

using System.Text.Json;
using DentalLab.Application.Documents;
using DentalLab.Application.Queue;
using DentalLab.Application.Tenancy;
using DentalLab.Domain.Common;

namespace DentalLab.Infrastructure.Documents;

public sealed class DocumentProcessingJobHandler(
    DocumentProcessingService processor, ITenantScope tenantScope) : IJobHandler
{
    public string JobType => "document.process";

    public async Task<Result> ExecuteAsync(
        string payloadJson, Guid tenantId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
            return Result.Fail(Errors.Validation("A tenant is required for document processing."));
        DocumentProcessPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<DocumentProcessPayload>(
                payloadJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException)
        {
            return Result.Fail(Errors.Validation("The document processing payload is malformed."));
        }
        if (payload is null || payload.DocumentId == Guid.Empty)
            return Result.Fail(Errors.Validation("The document processing payload has no document."));
        using var scope = tenantScope.BeginScope(tenantId);
        return await processor.ProcessAsync(
            tenantId, payload.DocumentId, payload.TriggeredByMembershipId, cancellationToken);
    }

    private sealed record DocumentProcessPayload(
        Guid DocumentId, Guid AssetId, string? ContentHash, Guid? TriggeredByMembershipId);
}
