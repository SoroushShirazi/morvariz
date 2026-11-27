// Phase 30: scheduling contracts. Durations are explicit planner assumptions
// (`assumptionMinutes`); no standard operation time is configured in the
// product, and the engine never invents one.

namespace DentalLab.Application.Scheduling;

public sealed record SchedulingPlanInput(
    string Name,
    Guid? BranchId,
    int AssumptionMinutes,
    int WindowStartMinute,
    int WindowEndMinute,
    int HorizonDays,
    int[] Workdays);

public sealed record SchedulingAllocationView(
    Guid AllocationId,
    Guid TaskId,
    Guid CaseId,
    string CaseNumber,
    string TaskTitle,
    string TaskStatus,
    string WorkcellId,
    string WorkcellName,
    string StartUtc,
    string EndUtc,
    int Minutes,
    bool Locked,
    bool IsManual,
    string DurationSource,
    int LatenessMinutes);

public sealed record SchedulingUnscheduledView(
    Guid TaskId,
    Guid CaseId,
    string CaseNumber,
    string TaskTitle,
    string Code,
    string Detail,
    string? DueDate);

public sealed record SchedulingVersionView(
    Guid VersionId,
    int VersionNumber,
    string Status,
    int AssumptionMinutes,
    int WindowStartMinute,
    int WindowEndMinute,
    string Workdays,
    int HorizonDays,
    string SolverStatus,
    string AlgorithmVersion,
    int ScheduledCount,
    int UnscheduledCount,
    int TardinessMinutes,
    int MakespanMinutes,
    string? Notes,
    string CreatedAtUtc,
    string? PublishedAtUtc,
    string RowVersion);

public sealed record SchedulingPlanView(
    Guid PlanId,
    string Name,
    string Status,
    Guid? BranchId,
    Guid? CurrentVersionId,
    string CreatedAtUtc,
    string UpdatedAtUtc,
    string RowVersion,
    SchedulingVersionView? Version,
    IReadOnlyList<SchedulingAllocationView> Allocations,
    IReadOnlyList<SchedulingUnscheduledView> Unscheduled,
    IReadOnlyList<string> Warnings,
    string DataSource,
    string RefreshMode);

public sealed record SchedulingPlanSummary(
    Guid PlanId,
    string Name,
    string Status,
    Guid? BranchId,
    int VersionNumber,
    int ScheduledCount,
    int UnscheduledCount,
    string SolverStatus,
    string UpdatedAtUtc);

public sealed record SchedulingMoveRequest(
    Guid WorkcellId,
    string StartUtc,
    bool Lock,
    string? Reason,
    string? ExpectedRowVersion);

public sealed record SchedulingDecisionInput(string Decision, string? Note, string? ExpectedRowVersion = null);

public sealed record SchedulingScenarioRequest(
    string Name,
    Guid[] ExcludeWorkcellIds,
    int? AssumptionMinutes);

public sealed record SchedulingScenarioResult(
    string Name,
    string Status,
    int ScheduledCount,
    int UnscheduledCount,
    int TardinessMinutes,
    int MakespanMinutes,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<SchedulingUnscheduledView> Unscheduled,
    int BaselineTardinessMinutes,
    int BaselineUnscheduledCount);

public sealed record SchedulingVarianceRow(
    Guid TaskId,
    Guid CaseId,
    string CaseNumber,
    string TaskTitle,
    string? PlannedStartUtc,
    string? PlannedEndUtc,
    string? ActualStartUtc,
    string? ActualEndUtc,
    string? PlannedWorkcellName,
    string? ActualWorkcellName,
    int? StartDeviationMinutes,
    int? EndDeviationMinutes,
    string State);
