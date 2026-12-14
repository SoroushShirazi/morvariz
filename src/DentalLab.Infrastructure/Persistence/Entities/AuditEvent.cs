// M04: audit sink row (C21). Append-only: no update/delete path exists in any repository.
// EventId unique = exactly-once effect for relayed audit delivery (INV-012).

namespace DentalLab.Infrastructure.Persistence.Entities;

public sealed class AuditEvent
{
    public Guid Id { get; set; }
    public Guid EventId { get; set; }
    public Guid TenantId { get; set; }
    public string ActorKind { get; set; } = string.Empty;
    public string ActorId { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string ResourceKind { get; set; } = string.Empty;
    public string ResourceId { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;
    public string? Detail { get; set; }
    public string? Reason { get; set; }
    public Guid CorrelationId { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
}
