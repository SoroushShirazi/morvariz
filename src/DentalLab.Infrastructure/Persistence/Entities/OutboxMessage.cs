// M03 foundation: transactional outbox row (ADR-0010). Written in the SAME transaction as the
// business change; published afterwards by OutboxRelay. Infrastructure-owned table (platform schema),
// NOT a business aggregate root — business ARs arrive with their slices (M04+).
//
// Concurrency: RowVersion is the single-flight guard. A relay claims a due row by UPDATE-ing
// NextAttemptUtc (the lease expiry) BEFORE invoking handlers; the loser of a cross-host race gets
// DbUpdateConcurrencyException and skips. NextAttemptUtc therefore means "not due before this
// instant" for both backoff and lease — no extra columns, no migration.

namespace DentalLab.Infrastructure.Persistence.Entities;

public sealed class OutboxMessage
{
    public Guid Id { get; set; }
    public Guid EventId { get; set; }
    public string EventName { get; set; } = string.Empty;
    public int EventVersion { get; set; }
    public string EventClrType { get; set; } = string.Empty;
    public Guid TenantId { get; set; }
    public Guid CorrelationId { get; set; }
    public string PayloadJson { get; set; } = "{}";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? DispatchedAtUtc { get; set; }
    public DateTimeOffset? NextAttemptUtc { get; set; }
    public int DispatchAttempts { get; set; }
    public bool IsDeadLetter { get; set; }
    public string? LastError { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
