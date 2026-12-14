// Phase 30: finite-capacity production scheduling. A plan holds draft/published
// versions; a version stores the planning assumptions and the resulting
// allocations. Allocations reference real production tasks and real workcells;
// this domain never executes or completes production work.

namespace DentalLab.Domain.Scheduling;

public sealed class SchedulePlan
{
    public Guid PlanId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>Draft | InReview | Approved | Published | Active | Superseded | Cancelled.</summary>
    public string Status { get; set; } = "Draft";
    public Guid? CurrentVersionId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ScheduleVersion
{
    public Guid VersionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid PlanId { get; set; }
    public int VersionNumber { get; set; }
    /// <summary>Draft | Approved | Published | Superseded.</summary>
    public string Status { get; set; } = "Draft";
    /// <summary>Explicit planner assumption; no standard durations are configured.</summary>
    public int AssumptionMinutes { get; set; }
    /// <summary>Local daily window start/end in minutes after midnight (UTC plan clock).</summary>
    public int WindowStartMinute { get; set; } = 480;
    public int WindowEndMinute { get; set; } = 1020;
    /// <summary>Comma-separated DayOfWeek numbers (0=Sunday).</summary>
    public string Workdays { get; set; } = "1,2,3,4,5";
    public int HorizonDays { get; set; } = 14;
    public string SolverStatus { get; set; } = string.Empty;
    public string AlgorithmVersion { get; set; } = string.Empty;
    public int ScheduledCount { get; set; }
    public int UnscheduledCount { get; set; }
    public int TardinessMinutes { get; set; }
    public int MakespanMinutes { get; set; }
    public string? Notes { get; set; }
    public string ResultJson { get; set; } = "{}";
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public Guid? DecidedByMembershipId { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ScheduleAllocation
{
    public Guid AllocationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid VersionId { get; set; }
    public Guid TaskId { get; set; }
    public Guid CaseId { get; set; }
    public Guid WorkcellId { get; set; }
    public string WorkcellName { get; set; } = string.Empty;
    public DateTimeOffset StartUtc { get; set; }
    public DateTimeOffset EndUtc { get; set; }
    public int Minutes { get; set; }
    public Guid? SequencedAfterTaskId { get; set; }
    /// <summary>plan-assumption | historical-median.</summary>
    public string DurationSource { get; set; } = "plan-assumption";
    public bool Locked { get; set; }
    public bool IsManual { get; set; }
    public string? ManualReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

