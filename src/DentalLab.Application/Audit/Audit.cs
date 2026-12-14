// M04: audit pipeline. Writes go through the outbox IN THE SAME unit of work as the mutation
// (single DbContext), so audit can never claim success for a rolled-back operation. The relay
// delivers to AuditLogHandler exactly like any consumer (dedupe by EventId).

using DentalLab.Application.Events;

namespace DentalLab.Application.Audit;

public sealed record AuditRecorded(
    Guid EventId,
    string EventName,
    int EventVersion,
    Guid TenantId,
    Guid CorrelationId,
    DateTimeOffset OccurredAtUtc,
    string ActorKind,
    string ActorId,
    string Action,
    string ResourceKind,
    string ResourceId,
    string Outcome,
    string? Detail,
    string? Reason) : IIntegrationEvent
{
    public static AuditRecorded Create(
        Guid tenantId, string actorKind, string actorId, string action,
        string resourceKind, string resourceId, string outcome,
        string? detail = null, string? reason = null, Guid? correlationId = null) => new(
            Guid.NewGuid(), "audit.recorded", 1, tenantId, correlationId ?? Guid.NewGuid(),
            DateTimeOffset.UtcNow, actorKind, actorId, action, resourceKind, resourceId,
            outcome, detail, reason);
}

public interface IAuditWriter
{
    Task WriteAsync(
        Guid tenantId, string actorKind, string actorId, string action,
        string resourceKind, string resourceId, string outcome,
        string? detail = null, string? reason = null, Guid? correlationId = null,
        CancellationToken ct = default);
}
