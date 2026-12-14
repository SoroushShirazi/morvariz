// M03 foundation: integration-event envelope contract (ADR-0010, matches domain-events.md).
// Handlers must be idempotent and order-tolerant (INV-012); the relay guarantees at-least-once only.

using DentalLab.Domain.Common;

namespace DentalLab.Application.Events;

public interface IIntegrationEvent
{
    Guid EventId { get; }
    string EventName { get; }
    int EventVersion { get; }
    Guid TenantId { get; }
    Guid CorrelationId { get; }
    DateTimeOffset OccurredAtUtc { get; }
}

public interface IIntegrationEventHandler<in TEvent> where TEvent : IIntegrationEvent
{
    Task HandleAsync(TEvent @event, CancellationToken cancellationToken);
}

/// <summary>Pure envelope guard shared by writers and tests. No IO.
/// TenantId.Empty is accepted ONLY for AuditRecorded pre-org security events (register/failed
/// logins have no organization yet); every business event must carry a tenant (INV-001).
/// Org reads still exclude tenantless rows via the global filter — this carve-out never leaks data.</summary>
public static class IntegrationEventGuard
{
    public static Result Validate(IIntegrationEvent @event)
    {
        if (@event is null) return Result.Fail(Errors.Validation("Event must not be null."));
        if (@event.EventId == Guid.Empty) return Result.Fail(Errors.Validation("EventId is required."));
        if (string.IsNullOrWhiteSpace(@event.EventName)) return Result.Fail(Errors.Validation("EventName is required."));
        if (@event.TenantId == Guid.Empty && @event is not Audit.AuditRecorded)
            return Result.Fail(Errors.Validation("TenantId is required."));
        if (@event.CorrelationId == Guid.Empty) return Result.Fail(Errors.Validation("CorrelationId is required."));
        return Result.Ok();
    }
}
