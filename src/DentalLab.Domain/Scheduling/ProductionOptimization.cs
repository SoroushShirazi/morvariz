// Module 05: advanced production optimization domain.
// These rows store configuration (routings, calendars, capacities), immutable
// routing snapshots, planning metadata keyed to real production tasks, and the
// auditable optimization/simulation history. Execution state stays in Cases.

namespace DentalLab.Domain.Scheduling;

public static class ProductionRoutingStatuses
{
    public const string Draft = "Draft";
    public const string Published = "Published";
    public const string Archived = "Archived";
}

public sealed class ProductionRouting
{
    public Guid RoutingId { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ProductCategory { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Status { get; set; } = ProductionRoutingStatuses.Draft;
    public Guid? CurrentPublishedVersionId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ProductionRoutingVersion
{
    public Guid VersionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid RoutingId { get; set; }
    public int VersionNumber { get; set; }
    public string Status { get; set; } = ProductionRoutingStatuses.Draft;
    /// <summary>JSON array of validated RoutingOperationDefinition rows.</summary>
    public string OperationsJson { get; set; } = "[]";
    public string SnapshotHash { get; set; } = string.Empty;
    public string? VersionNotes { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Immutable per-case routing snapshot captured when operations are
/// materialized into real production tasks. Later routing edits never rewrite it.</summary>
public sealed class CaseRoutingSnapshot
{
    public Guid SnapshotId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid RoutingId { get; set; }
    public Guid RoutingVersionId { get; set; }
    public string RoutingCode { get; set; } = string.Empty;
    public string RoutingName { get; set; } = string.Empty;
    public string ProductCategory { get; set; } = string.Empty;
    public int VersionNumber { get; set; }
    public string SnapshotJson { get; set; } = "{}";
    public Guid AppliedByMembershipId { get; set; }
    public DateTimeOffset AppliedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Scheduling metadata attached to an existing ProductionTask. It
/// never changes task status; actual execution remains owned by ProductionService.</summary>
public sealed class TaskPlanningDetail
{
    public Guid TaskId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid? RoutingVersionId { get; set; }
    public string? OperationKey { get; set; }
    public string? OperationName { get; set; }
    public Guid? RequiredWorkcellId { get; set; }
    public string? RequiredWorkcellCategory { get; set; }
    public Guid? RequiredEquipmentId { get; set; }
    public Guid? RequiredSkillId { get; set; }
    public int? PlannedMinutes { get; set; }
    public int SetupMinutes { get; set; }
    public int CleanupMinutes { get; set; }
    public bool CanInterrupt { get; set; }
    public bool RequiresTechnician { get; set; } = true;
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class CalendarScopeKinds
{
    public const string Organization = "Organization";
    public const string Workcell = "Workcell";
    public const string Equipment = "Equipment";
    public const string Membership = "Membership";
    public static readonly string[] All = [Organization, Workcell, Equipment, Membership];
    public static bool IsKnown(string? value) => value is Organization or Workcell or Equipment or Membership;
}

public static class CalendarExceptionKinds
{
    public const string Closed = "Closed";
    public const string Open = "Open";
    public const string Custom = "Custom";
    public static readonly string[] All = [Closed, Open, Custom];
    public static bool IsKnown(string? value) => value is Closed or Open or Custom;
}

public sealed class ProductionCalendar
{
    public Guid CalendarId { get; set; }
    public Guid OrgId { get; set; }
    /// <summary>Branch-specific default when ScopeKind=Organization; otherwise optional.</summary>
    public Guid? BranchId { get; set; }
    public string ScopeKind { get; set; } = CalendarScopeKinds.Organization;
    public Guid? ScopeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string TimeZoneId { get; set; } = "UTC";
    public bool IsActive { get; set; } = true;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CalendarShift
{
    public Guid ShiftId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CalendarId { get; set; }
    /// <summary>0=Sunday .. 6=Saturday.</summary>
    public int DayOfWeek { get; set; }
    /// <summary>Local minutes after midnight; end exclusive, end &gt; start.</summary>
    public int StartMinute { get; set; }
    public int EndMinute { get; set; }
    public int? BreakStartMinute { get; set; }
    public int? BreakEndMinute { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class CalendarException
{
    public Guid ExceptionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CalendarId { get; set; }
    public DateOnly Date { get; set; }
    public string Kind { get; set; } = CalendarExceptionKinds.Closed;
    public int? StartMinute { get; set; }
    public int? EndMinute { get; set; }
    public int? BreakStartMinute { get; set; }
    public int? BreakEndMinute { get; set; }
    public string? Reason { get; set; }
}

public static class UnavailabilityResourceKinds
{
    public const string Workcell = "Workcell";
    public const string Equipment = "Equipment";
    public const string Membership = "Membership";
    public static readonly string[] All = [Workcell, Equipment, Membership];
    public static bool IsKnown(string? value) => value is Workcell or Equipment or Membership;
}

public sealed class ResourceUnavailability
{
    public Guid BlockId { get; set; }
    public Guid OrgId { get; set; }
    public string ResourceKind { get; set; } = UnavailabilityResourceKinds.Workcell;
    public Guid ResourceId { get; set; }
    public DateTimeOffset StartUtc { get; set; }
    public DateTimeOffset EndUtc { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Planning capacity for an existing Workcell. Capacity is parallel
/// operation slots; capacity minutes = working minutes x Capacity.</summary>
public sealed class WorkcellProfile
{
    public Guid WorkcellId { get; set; }
    public Guid OrgId { get; set; }
    public int Capacity { get; set; } = 1;
    public string CapacityUnit { get; set; } = "parallel-slots";
    public string? Notes { get; set; }
    public Guid UpdatedByMembershipId { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class OptimizationRunStatuses
{
    public const string Queued = "Queued";
    public const string Running = "Running";
    public const string Proposed = "Proposed";
    public const string UnderReview = "UnderReview";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Published = "Published";
    public const string Superseded = "Superseded";
    public const string Failed = "Failed";
    public const string Cancelled = "Cancelled";
}

public sealed class OptimizationRun
{
    public Guid RunId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public string Status { get; set; } = OptimizationRunStatuses.Queued;
    public string AlgorithmName { get; set; } = string.Empty;
    public string AlgorithmVersion { get; set; } = string.Empty;
    public string PriorityPolicy { get; set; } = "DueDateFirst";
    public int DefaultDurationMinutes { get; set; } = 60;
    public DateTimeOffset HorizonStartUtc { get; set; }
    public DateTimeOffset HorizonEndUtc { get; set; }
    public int HorizonDays { get; set; } = 7;
    public string InputHash { get; set; } = string.Empty;
    public string InputJson { get; set; } = "{}";
    public string ConstraintsJson { get; set; } = "[]";
    public string WeightsJson { get; set; } = "{}";
    public string? IdempotencyKey { get; set; }
    public Guid RequestedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public long? DurationMs { get; set; }
    public string? ResultJson { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
    public bool CancelRequested { get; set; }
    public Guid? ProposalPlanId { get; set; }
    public Guid? ProposalVersionId { get; set; }
    public Guid? DecidedByMembershipId { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public string? DecisionNote { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
    public Guid? PublishedByMembershipId { get; set; }
    public Guid? SupersededByRunId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class SimulationStatuses
{
    public const string Completed = "Completed";
    public const string Failed = "Failed";
}

/// <summary>One active published production schedule per organization (or
/// branch scope). RowVersion + composite key serialize concurrent publishes;
/// the previous active run is superseded in the same save.</summary>
public sealed class ProductionScheduleActivation
{
    public Guid OrgId { get; set; }
    /// <summary>BranchId or Guid.Empty for the org-wide scope.</summary>
    public Guid BranchKey { get; set; }
    public Guid? BranchId { get; set; }
    public Guid ActiveRunId { get; set; }
    public Guid ActivePlanId { get; set; }
    public Guid ActiveVersionId { get; set; }
    public DateTimeOffset PublishedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class OptimizationSimulation
{
    public Guid SimulationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ScenarioType { get; set; } = "Custom";
    public Guid? BaseRunId { get; set; }
    public string Status { get; set; } = SimulationStatuses.Completed;
    public string InputHash { get; set; } = string.Empty;
    public string ScenarioJson { get; set; } = "{}";
    public string InputJson { get; set; } = "{}";
    public string? ResultJson { get; set; }
    public long? DurationMs { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
