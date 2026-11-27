// M03 foundation: durable job row (ADR-0011). State machine enforced by JobRunner:
// Queued -> Running -> Done | (Failed -> Queued... -> DeadLetter). Leased claims
// (LockedBy + LockedUntilUtc, INITIATIVE 4) make concurrent runners safe and let
// any runner reclaim a crashed worker's expired lease; RowVersion remains the
// optimistic-concurrency arbiter on every state transition.
// Infrastructure-owned, platform schema.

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
    /// <summary>Lease owner: the runner instance id that holds the current
    /// claim (see <c>JobRunner.RunnerId</c>). Null while Queued. Any runner may
    /// reclaim the row once <see cref="LockedUntilUtc"/> has passed — the
    /// previous owner is presumed crashed.</summary>
    public string? LockedBy { get; set; }
    /// <summary>Lease expiry (UTC). While Running and in the future, only the
    /// recorded <see cref="LockedBy"/> owner may touch the row. A live owner
    /// extends it with a heartbeat; expiry makes the row reclaimable.</summary>
    public DateTimeOffset? LockedUntilUtc { get; set; }
    /// <summary>First Running transition of the current execution chain;
    /// operator triage for stuck-job detection (see monitoring doc).</summary>
    public DateTimeOffset? StartedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
