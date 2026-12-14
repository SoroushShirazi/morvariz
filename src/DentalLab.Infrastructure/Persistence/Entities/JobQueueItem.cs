// M03 foundation: durable job row (ADR-0011). State machine enforced by JobRunner:
// Queued -> Running -> Done | (Failed -> Queued... -> DeadLetter). Lease/RowVersion make
// concurrent runners safe; multi-instance hardening later. Infrastructure-owned, platform schema.

namespace DentalLab.Infrastructure.Persistence.Entities;

public enum JobState
{
    Queued = 0,
    Running = 1,
    Done = 2,
    Failed = 3,
    DeadLetter = 4
}

public sealed class JobQueueItem
{
    public Guid Id { get; set; }
    public string JobType { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = "{}";
    public Guid TenantId { get; set; }
    public string ActorKind { get; set; } = "system";
    public string? ActorId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public JobState State { get; set; }
    public int Attempts { get; set; }
    public int MaxAttempts { get; set; }
    /// <summary>Runner drain order: higher first, then oldest. Neutral (50)
    /// unless the producer opts into Critical/Bulk explicitly.</summary>
    public int Priority { get; set; }
    public DateTimeOffset? NotBeforeUtc { get; set; }
    public DateTimeOffset? NextAttemptUtc { get; set; }
    public string? LastError { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
