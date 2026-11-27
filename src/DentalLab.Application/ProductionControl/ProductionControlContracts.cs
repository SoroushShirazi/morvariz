// Phase 29: Production Control Tower read contracts. The tower is a read-only
// operational composition over the authoritative case, production-task and
// quality-hold records. Every metric carries its basis, window and limitations;
// no stage, capacity, target or risk score is invented.

namespace DentalLab.Application.ProductionControl;

public sealed record ControlScope(
    Guid OrgId,
    Guid? BranchId,
    DateOnly BusinessDate,
    DateTimeOffset PeriodFromUtc,
    DateTimeOffset PeriodToUtc,
    int DueSoonDays);

public sealed record ControlMetric(
    string Key,
    string Label,
    long Value,
    string Unit,
    string Basis,
    string Window,
    string Availability,
    string? Limitation,
    string Drilldown);

public sealed record ControlFlowRow(
    string Status,
    int Count,
    int Overdue,
    int Unassigned,
    int OldestAgeDays,
    int Total,
    string Unit);

public sealed record ControlQueueRow(
    string Key,
    Guid? MembershipId,
    int Total,
    int Overdue,
    int Blocked,
    int OldestAgeDays);

public sealed record ControlWorkItem(
    Guid TaskId,
    Guid CaseId,
    string CaseNumber,
    string CaseStatus,
    string TaskTitle,
    string Kind,
    string Status,
    string Priority,
    Guid? AssignedMembershipId,
    DateOnly? DueDate,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StartedAtUtc,
    int AgeDays,
    string? StatusNote,
    Guid? BranchId,
    IReadOnlyList<string> Reasons);

public sealed record ControlBlockerRow(
    Guid HoldId,
    string ScopeKind,
    Guid ScopeId,
    Guid? CaseId,
    string? CaseNumber,
    string Reason,
    DateTimeOffset CreatedAtUtc,
    int AgeDays);

public sealed record ControlBranchRow(
    Guid? BranchId,
    string Name,
    int Open,
    int Waiting,
    int Active,
    int Blocked,
    int Overdue,
    int DueSoon,
    int CompletedInPeriod,
    bool Accessible);

public sealed record ControlRecentRow(
    string Kind,
    Guid? CaseId,
    string? CaseNumber,
    string? Title,
    DateTimeOffset AtUtc);

public sealed record ControlTrendPoint(
    DateOnly Date,
    int CompletedTasks,
    int AcceptedCases);

public sealed record ControlDataQuality(
    int MissingDueDateCases,
    int MissingBranchCases,
    int UnassignedOpenTasks,
    int MissingDueDateOpenTasks,
    IReadOnlyList<string> Codes);

public sealed record ProductionControlOverview(
    ControlScopeView Scope,
    int DueSoonDays,
    int PeriodDays,
    IReadOnlyList<ControlMetric> Metrics,
    IReadOnlyList<ControlFlowRow> Flow,
    IReadOnlyList<ControlQueueRow> Queues,
    IReadOnlyList<ControlWorkItem> Attention,
    IReadOnlyList<ControlBlockerRow> Blockers,
    IReadOnlyList<ControlBranchRow> Branches,
    IReadOnlyList<ControlRecentRow> Recent,
    IReadOnlyList<ControlTrendPoint> Trend,
    string TrendNote,
    ControlDataQuality DataQuality,
    DateTimeOffset GeneratedAtUtc,
    string DataSource,
    string RefreshMode,
    string DefinitionVersion,
    string TimeZone);

public sealed record ControlScopeView(Guid OrgId, Guid? BranchId, DateOnly BusinessDate);

public sealed record ControlWorkItemPage(
    IReadOnlyList<ControlWorkItem> Items,
    int Total,
    int Page,
    int PageSize,
    string State,
    int DueSoonDays,
    DateTimeOffset GeneratedAtUtc,
    string DataSource);

public sealed record ControlCaseRow(
    Guid CaseId,
    string CaseNumber,
    string Status,
    string Priority,
    DateOnly? DueDate,
    Guid? BranchId,
    string? BranchName,
    int OpenTaskCount,
    int TotalTaskCount,
    int AgeDays);

public sealed record ControlCasePage(
    IReadOnlyList<ControlCaseRow> Items,
    int Total,
    int Page,
    int PageSize,
    string State,
    DateTimeOffset GeneratedAtUtc,
    string DataSource);

public sealed record ControlExport(
    string FileName,
    string ContentType,
    byte[] Content,
    int Rows,
    string Grain,
    string State);
