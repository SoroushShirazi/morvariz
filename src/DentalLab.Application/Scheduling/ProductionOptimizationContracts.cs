// Module 05: advanced production optimization contracts (routing, calendars,
// capacity, optimization runs, simulations, proposals, planning queries).

namespace DentalLab.Application.Scheduling;

// ---------------------------------------------------------------------------
// Production routing (configurable, versioned templates)
// ---------------------------------------------------------------------------

public sealed record RoutingMaterialRequirementInput(
    Guid ItemId, decimal Quantity, string? Unit, string? LotPolicy);

public sealed record RoutingOperationInput(
    string Key,
    string Name,
    string? Description,
    Guid? RequiredWorkcellId,
    string? RequiredWorkcellCategory,
    Guid? RequiredEquipmentId,
    Guid? RequiredSkillId,
    int EstimatedMinutes,
    int SetupMinutes,
    int CleanupMinutes,
    bool CanInterrupt,
    bool RequiresTechnician,
    string? Priority,
    bool QualityCheckpoint,
    IReadOnlyList<string>? PredecessorKeys,
    IReadOnlyList<RoutingMaterialRequirementInput>? Materials);

public sealed record RoutingOperationDefinition(
    string Key,
    string Name,
    string? Description,
    Guid? RequiredWorkcellId,
    string? RequiredWorkcellCategory,
    Guid? RequiredEquipmentId,
    Guid? RequiredSkillId,
    int EstimatedMinutes,
    int SetupMinutes,
    int CleanupMinutes,
    bool CanInterrupt,
    bool RequiresTechnician,
    string? Priority,
    bool QualityCheckpoint,
    IReadOnlyList<string> PredecessorKeys,
    IReadOnlyList<RoutingMaterialRequirementDefinition> Materials);

public sealed record RoutingMaterialRequirementDefinition(
    Guid ItemId, decimal Quantity, string Unit, string LotPolicy);

public sealed record RoutingCreateInput(
    string Code, string Name, string ProductCategory, string? Description,
    IReadOnlyList<RoutingOperationInput> Operations);

public sealed record RoutingDraftUpdateInput(
    string Name, string ProductCategory, string? Description,
    IReadOnlyList<RoutingOperationInput> Operations);

public sealed record RoutingVersionSummaryView(
    Guid VersionId, int VersionNumber, string Status, string SnapshotHash,
    string? VersionNotes, string CreatedAtUtc, string? PublishedAtUtc);

public sealed record RoutingVersionDetailsView(
    Guid VersionId, Guid RoutingId, string RoutingCode, string RoutingName,
    string ProductCategory, int VersionNumber, string Status, string SnapshotHash,
    string? VersionNotes, IReadOnlyList<RoutingOperationDefinition> Operations,
    string CreatedAtUtc, string? PublishedAtUtc);

public sealed record RoutingSummaryView(
    Guid RoutingId, string Code, string Name, string ProductCategory,
    string? Description, string Status, Guid? CurrentPublishedVersionId,
    int? PublishedVersionNumber, int? DraftVersionNumber, int VersionCount,
    int OperationCount, string UpdatedAtUtc);

public sealed record RoutingDetailsView(
    Guid RoutingId, string Code, string Name, string ProductCategory,
    string? Description, string Status, Guid? CurrentPublishedVersionId,
    RoutingVersionDetailsView? Published, RoutingVersionDetailsView? Draft,
    IReadOnlyList<RoutingVersionSummaryView> Versions, string CreatedAtUtc, string UpdatedAtUtc);

public sealed record ApplyRoutingRequest(Guid? RoutingId, Guid? RoutingVersionId, bool? ConfirmManualTasksExist = null);

public sealed record AppliedRoutingView(
    Guid SnapshotId, Guid CaseId, Guid RoutingId, Guid RoutingVersionId,
    string RoutingCode, string RoutingName, string ProductCategory, int VersionNumber,
    bool Reused, IReadOnlyList<Guid> TaskIds, string AppliedAtUtc);

// ---------------------------------------------------------------------------
// Operating calendars, workcell profiles, manual unavailability
// ---------------------------------------------------------------------------

public sealed record CalendarShiftInput(
    int DayOfWeek, int StartMinute, int EndMinute,
    int? BreakStartMinute, int? BreakEndMinute);

public sealed record CalendarExceptionInput(
    DateOnly Date, string Kind,
    int? StartMinute, int? EndMinute,
    int? BreakStartMinute, int? BreakEndMinute, string? Reason);

public sealed record CalendarUpsertInput(
    Guid? BranchId, string ScopeKind, Guid? ScopeId, string Name,
    string TimeZoneId, bool? IsActive,
    IReadOnlyList<CalendarShiftInput> Shifts,
    IReadOnlyList<CalendarExceptionInput> Exceptions);

public sealed record CalendarShiftView(
    Guid ShiftId, int DayOfWeek, int StartMinute, int EndMinute,
    int? BreakStartMinute, int? BreakEndMinute, bool IsActive);

public sealed record CalendarExceptionView(
    Guid ExceptionId, DateOnly Date, string Kind,
    int? StartMinute, int? EndMinute, int? BreakStartMinute, int? BreakEndMinute,
    string? Reason);

public sealed record CalendarView(
    Guid CalendarId, Guid? BranchId, string ScopeKind, Guid? ScopeId, string Name,
    string TimeZoneId, bool IsActive, IReadOnlyList<CalendarShiftView> Shifts,
    IReadOnlyList<CalendarExceptionView> Exceptions, string UpdatedAtUtc, string RowVersion);

public sealed record WorkcellProfileInput(int Capacity, string? CapacityUnit, string? Notes);

public sealed record WorkcellProfileView(
    Guid WorkcellId, string WorkcellName, string? WorkcellCategory, Guid? BranchId,
    bool IsActive, int Capacity, string CapacityUnit, string? Notes, string UpdatedAtUtc);

public sealed record ResourceUnavailabilityInput(
    string ResourceKind, Guid ResourceId, DateTimeOffset StartUtc, DateTimeOffset EndUtc,
    string Reason);

public sealed record ResourceUnavailabilityView(
    Guid BlockId, string ResourceKind, Guid ResourceId, string? ResourceName,
    DateTimeOffset StartUtc, DateTimeOffset EndUtc, string Reason, string CreatedAtUtc);

// ---------------------------------------------------------------------------
// Optimization runs and result model
// ---------------------------------------------------------------------------

public sealed record OptimizationWeights(
    int Lateness = 5, int MaxLateness = 3, int CompletionTime = 2,
    int WorkloadBalance = 3, int Disruption = 2)
{
    public static readonly OptimizationWeights Default = new();
}

public sealed record OptimizationWeightsInput(
    int? Lateness, int? MaxLateness, int? CompletionTime,
    int? WorkloadBalance, int? Disruption);

public sealed record OptimizationRunRequest(
    Guid? BranchId,
    int? HorizonDays,
    DateTimeOffset? HorizonStartUtc,
    int? DefaultDurationMinutes,
    string? PriorityPolicy,
    OptimizationWeightsInput? Weights,
    string? IdempotencyKey,
    bool? PreserveLockedFromActive = null);

public static class OptimizationPolicies
{
    public const string DueDateFirst = "DueDateFirst";
    public const string PriorityFirst = "PriorityFirst";
    public const string Balanced = "Balanced";
    public static readonly string[] All = [DueDateFirst, PriorityFirst, Balanced];
    public static bool IsKnown(string? value) => value is DueDateFirst or PriorityFirst or Balanced;
}

public sealed record OptimizationAllocationView(
    Guid TaskId,
    Guid CaseId,
    string CaseNumber,
    string TaskTitle,
    string TaskKind,
    string TaskPriority,
    string? OperationKey,
    string? OperationName,
    Guid WorkcellId,
    string WorkcellName,
    Guid? TechnicianMembershipId,
    string? TechnicianName,
    Guid? EquipmentId,
    string? EquipmentName,
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtc,
    int SetupMinutes,
    int ProcessingMinutes,
    int CleanupMinutes,
    int Minutes,
    DateTimeOffset? DueAtUtc,
    int LatenessMinutes,
    string DurationSource,
    bool Locked,
    bool IsManual,
    string? ManualReason,
    string Explanation);

public sealed record OptimizationUnscheduledView(
    Guid TaskId,
    Guid CaseId,
    string CaseNumber,
    string TaskTitle,
    string Code,
    string Detail,
    DateTimeOffset? DueAtUtc,
    Guid? RelatedResourceId);

public sealed record OptimizationWorkloadRow(
    string ResourceType, Guid ResourceId, string Name, int AllocatedMinutes, int TaskCount);

public sealed record OptimizationCapacityRow(
    Guid WorkcellId, string WorkcellName, int Capacity,
    int AvailableMinutes, int PlannedMinutes, int ReservedMinutes, int ActualMinutes,
    int RemainingMinutes, int OverloadedMinutes, double? PlannedUtilizationPercent);

public sealed record OptimizationObjectiveMetrics(
    int LateCount, int TotalLatenessMinutes, int MaxLatenessMinutes,
    int MakespanMinutes, int TotalOccupiedMinutes, int TotalSetupMinutes,
    int TotalProcessingMinutes, int TotalCleanupMinutes,
    int WorkloadSpreadMinutes, int DisruptionCount,
    long WeightedObjectiveCost, string OptimalityNote);

public sealed record OptimizationResult(
    string Status,
    string AlgorithmName,
    string AlgorithmVersion,
    string PriorityPolicy,
    DateTimeOffset HorizonStartUtc,
    DateTimeOffset HorizonEndUtc,
    IReadOnlyList<OptimizationAllocationView> Allocations,
    IReadOnlyList<OptimizationUnscheduledView> Unscheduled,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> AppliedHardConstraints,
    OptimizationWeights Weights,
    OptimizationObjectiveMetrics Metrics,
    IReadOnlyList<OptimizationWorkloadRow> Workload,
    IReadOnlyList<OptimizationCapacityRow> Capacity,
    long DurationMs);

public sealed record OptimizationRunView(
    Guid RunId, Guid OrgId, Guid? BranchId, string Status,
    string AlgorithmName, string AlgorithmVersion, string PriorityPolicy,
    int DefaultDurationMinutes, int HorizonDays,
    DateTimeOffset HorizonStartUtc, DateTimeOffset HorizonEndUtc,
    string InputHash, OptimizationWeights Weights,
    IReadOnlyList<string> AppliedConstraints,
    Guid? ProposalPlanId, Guid? ProposalVersionId,
    string? ProposalVersionStatus, string? ProposalPlanStatus,
    int? ScheduledCount, int? UnscheduledCount, int? LateCount,
    string? ErrorCode, string? ErrorMessage, bool CancelRequested,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc,
    long? DurationMs, Guid? DecidedByMembershipId, DateTimeOffset? DecidedAtUtc,
    string? DecisionNote, DateTimeOffset? PublishedAtUtc, Guid? PublishedByMembershipId,
    Guid? SupersededByRunId, string RowVersion);

public sealed record OptimizationRunResultView(
    Guid RunId, string Status, string? ErrorCode, string? ErrorMessage,
    OptimizationResult? Result, string? ProposalVersionStatus, string RowVersion);

public sealed record OptimizationDecisionRequest(string? Note, string? ExpectedRowVersion);

// ---------------------------------------------------------------------------
// Simulations / what-if scenarios
// ---------------------------------------------------------------------------

public static class SimulationScenarioTypes
{
    public const string AdditionalUrgentCase = "AdditionalUrgentCase";
    public const string EquipmentDowntime = "EquipmentDowntime";
    public const string TechnicianAbsence = "TechnicianAbsence";
    public const string DemandIncrease = "DemandIncrease";
    public const string MaterialShortage = "MaterialShortage";
    public const string Custom = "Custom";
    public static readonly string[] All =
        [AdditionalUrgentCase, EquipmentDowntime, TechnicianAbsence, DemandIncrease, MaterialShortage, Custom];
    public static bool IsKnown(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

public sealed record SimulationMaterialShortageInput(Guid ItemId, decimal? AvailableQuantity);

public sealed record SimulationVirtualTaskInput(
    string Title,
    int EstimatedMinutes,
    DateTimeOffset? DueAtUtc,
    string? Priority,
    Guid? RequiredWorkcellId,
    string? RequiredWorkcellCategory,
    Guid? RequiredSkillId,
    Guid? RequiredEquipmentId,
    bool? CanInterrupt,
    int? SetupMinutes,
    int? CleanupMinutes,
    IReadOnlyList<RoutingMaterialRequirementInput>? Materials,
    Guid? CaseId);

public sealed record SimulationRequest(
    string Name,
    string ScenarioType,
    Guid? BaseRunId,
    Guid? BranchId,
    int? HorizonDays,
    DateTimeOffset? HorizonStartUtc,
    int? DefaultDurationMinutes,
    string? PriorityPolicy,
    OptimizationWeightsInput? Weights,
    IReadOnlyList<Guid>? ExcludeEquipmentIds,
    IReadOnlyList<Guid>? ExcludeWorkcellIds,
    IReadOnlyList<Guid>? AbsentMembershipIds,
    IReadOnlyList<SimulationMaterialShortageInput>? MaterialShortages,
    IReadOnlyList<SimulationVirtualTaskInput>? AdditionalTasks);

public sealed record SimulationTaskChangeView(
    Guid TaskId, Guid CaseId, string CaseNumber, string TaskTitle, string ChangeType,
    OptimizationAllocationView? Before, OptimizationAllocationView? After,
    OptimizationUnscheduledView? AfterUnscheduled, string Impact);

public sealed record SimulationComparisonView(
    OptimizationObjectiveMetrics BaselineMetrics,
    OptimizationObjectiveMetrics ScenarioMetrics,
    int LateCountDelta, int TotalLatenessDelta, int MakespanDelta,
    int ScheduledDelta, int UnscheduledDelta,
    IReadOnlyList<SimulationTaskChangeView> AffectedTasks,
    IReadOnlyList<string> AffectedCases,
    IReadOnlyList<string> DisplacedTaskTitles,
    IReadOnlyList<string> ResourceConflicts);

public sealed record SimulationResultEnvelope(
    OptimizationResult BaselineResult,
    OptimizationResult ScenarioResult,
    SimulationComparisonView Comparison,
    string BaselineSource);

public sealed record SimulationSummaryView(
    Guid SimulationId, Guid OrgId, Guid? BranchId, string Name, string ScenarioType,
    string Status, Guid? BaseRunId, string InputHash, DateTimeOffset CreatedAtUtc,
    long? DurationMs, int? ScenarioScheduledCount, int? ScenarioUnscheduledCount,
    int? LateCountDelta, int? MakespanDelta, string RowVersion);

public sealed record SimulationDetailsView(
    SimulationSummaryView Summary, SimulationRequest Request,
    SimulationResultEnvelope? Result, OptimizationWeights Weights);

public sealed record OptimizationRunListResponse(IReadOnlyList<OptimizationRunView> Items, int Total);

// ---------------------------------------------------------------------------
// Schedule review / manual adjustment
// ---------------------------------------------------------------------------

public sealed record ScheduleDetailView(
    OptimizationRunView Run,
    OptimizationResult? Result,
    bool IsActiveSchedule,
    IReadOnlyList<ScheduleExecutionStateView> ExecutionStates,
    IReadOnlyList<OptimizationRunView> PriorVersions);

public sealed record ScheduleExecutionStateView(
    Guid TaskId, string TaskStatus, string? TaskStatusNote,
    Guid? ActualAssignedMembershipId, string? ActualAssignedName,
    DateTimeOffset? ActualStartedAtUtc, DateTimeOffset? ActualCompletedAtUtc,
    bool IsOverdue);

public sealed record ProposalAllocationMoveRequest(
    Guid WorkcellId, DateTimeOffset StartUtc,
    Guid? TechnicianMembershipId, bool ClearTechnician,
    Guid? EquipmentId, bool ClearEquipment,
    bool? Lock, string Reason, string? ExpectedRowVersion);

public sealed record ProposalAllocationReassignRequest(
    Guid? TechnicianMembershipId, bool ClearTechnician,
    string Reason, string? ExpectedRowVersion);

public sealed record ProposalHoldRequest(string Reason, string? ExpectedRowVersion);

// ---------------------------------------------------------------------------
// Planning workspace queries (overview, backlog, resources, capacity, insights)
// ---------------------------------------------------------------------------

public sealed record PlanningTaskView(
    Guid TaskId, Guid CaseId, string CaseNumber, string Title, string Kind, string Status,
    string Priority, string? StatusNote, DateOnly? DueDate, DateTimeOffset? DueAtUtc,
    Guid? AssignedMembershipId, string? AssignedName, bool IsOverdue,
    Guid? RequiredSkillId, string? RequiredSkillName,
    Guid? RequiredWorkcellId, string? RequiredWorkcellName, string? RequiredWorkcellCategory,
    Guid? RequiredEquipmentId, string? RequiredEquipmentName,
    int? PlannedMinutes, int SetupMinutes, int CleanupMinutes,
    bool CanInterrupt, bool RequiresTechnician,
    string? RoutingVersionId, string? OperationKey, string? OperationName,
    int? EffectiveMinutes, string DurationSource,
    IReadOnlyList<PlanningTaskMaterialView> MaterialRequirements,
    string MaterialReadiness, string? BlockedCode = null);

public sealed record PlanningTaskMaterialView(
    Guid ItemId, string Sku, string Name, string Unit, decimal RequiredQuantity,
    string LotPolicy, decimal AvailableQuantity, bool Covered, string? Note);

public sealed record PlanningAtRiskCaseView(
    Guid CaseId, string CaseNumber, DateOnly? DueDate, string CaseStatus,
    int OpenTasks, int OverdueOpenTasks, int ScheduledLateTasks,
    DateTimeOffset? LatestPlannedEndUtc, IReadOnlyList<string> ReasonCodes);

public sealed record PlanningRecentChangeView(
    DateTimeOffset OccurredAtUtc, Guid CaseId, string CaseNumber, string Action,
    string? Detail);

public sealed record PlanningOverviewView(
    Guid OrgId, Guid? BranchId, DateTimeOffset GeneratedAtUtc, DateOnly BusinessDate,
    int OpenTasks, int InProgressTasks, int BlockedTasks, int OverdueOpenTasks,
    int UnassignedOpenTasks, int AcceptedCasesInProduction, int OverdueCases, int DueSoonCases,
    int PendingProposalCount, Guid? ActiveScheduleRunId, DateTimeOffset? ActiveSchedulePublishedAtUtc,
    int ActiveScheduledTasks, int ActiveUnscheduledTasks, int ActiveLateTasks,
    IReadOnlyList<PlanningTaskView> BlockedTaskPreviews,
    IReadOnlyList<PlanningAtRiskCaseView> AtRiskCases,
    IReadOnlyList<OptimizationCapacityRow> Capacity,
    IReadOnlyList<ProductionInsightView> Insights,
    IReadOnlyList<PlanningRecentChangeView> RecentChanges);

public sealed record PlanningBacklogView(
    Guid OrgId, Guid? BranchId, DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<PlanningTaskView> Items, int Total);

public sealed record PlanningWorkcellResourceView(
    Guid WorkcellId, string Name, string? Code, string? Category, Guid? BranchId, bool IsActive,
    int Capacity, string CapacityUnit, string? ProfileNotes,
    IReadOnlyList<string> EquipmentNames,
    CalendarView? Calendar, CalendarView? EffectiveCalendar, string EffectiveCalendarSource,
    int AvailableMinutesInWindow, int PlannedMinutesInWindow, int ReservedMinutesInWindow,
    int ActualMinutesInWindow, double? PlannedUtilizationPercent);

public sealed record PlanningEquipmentResourceView(
    Guid EquipmentId, string Name, string? Category, Guid? BranchId,
    bool Available, string AvailabilityState, string AvailabilitySummary,
    IReadOnlyList<string> WorkcellNames, IReadOnlyList<string> BlockingReasons,
    int PlannedMinutesInWindow, CalendarView? Calendar);

public sealed record PlanningTechnicianResourceView(
    Guid MembershipId, string DisplayName, Guid? BranchId, bool IsActive,
    IReadOnlyList<string> Skills, bool HasVerifiedSkillEvidence,
    bool UnavailableNow, IReadOnlyList<string> UnavailabilityReasons,
    int PlannedMinutesInWindow, int TaskCountInWindow, CalendarView? Calendar);

public sealed record PlanningResourcesView(
    Guid OrgId, Guid? BranchId, DateTimeOffset GeneratedAtUtc,
    DateTimeOffset WindowStartUtc, DateTimeOffset WindowEndUtc,
    IReadOnlyList<PlanningWorkcellResourceView> Workcells,
    IReadOnlyList<PlanningEquipmentResourceView> Equipment,
    IReadOnlyList<PlanningTechnicianResourceView> Technicians,
    IReadOnlyList<CalendarView> Calendars,
    IReadOnlyList<string> Notes);

public sealed record ProductionCapacityView(
    Guid OrgId, Guid? BranchId, DateTimeOffset FromUtc, DateTimeOffset ToUtc,
    IReadOnlyList<OptimizationCapacityRow> Workcells,
    IReadOnlyList<ProductionCapacityResourceRow> Technicians,
    IReadOnlyList<ProductionCapacityResourceRow> Equipment);

public sealed record ProductionCapacityResourceRow(
    Guid ResourceId, string Name, string ResourceType, int AvailableMinutes,
    int PlannedMinutes, int ReservedMinutes, int ActualMinutes,
    int RemainingMinutes, int OverloadedMinutes, double? PlannedUtilizationPercent);

public sealed record ProductionInsightEvidenceView(string Label, string Value);

public sealed record ProductionInsightView(
    string Code, string Category, string Severity, string Condition,
    string? ResourceType, Guid? ResourceId, string? ResourceName,
    string Period, IReadOnlyList<ProductionInsightEvidenceView> Evidence,
    IReadOnlyList<string> AffectedCases, IReadOnlyList<Guid> AffectedTaskIds,
    string OperationalImpact, string? SuggestedAction);

// ---------------------------------------------------------------------------
// Internal snapshot model (stored verbatim in OptimizationRun.InputJson and
// hashed for stale-proposal detection; deterministic ordering).
// ---------------------------------------------------------------------------

public sealed record PlanningInterval(DateTimeOffset StartUtc, DateTimeOffset EndUtc);

public sealed record PlanningShiftInput(
    int DayOfWeek, int StartMinute, int EndMinute,
    int? BreakStartMinute, int? BreakEndMinute);

public sealed record PlanningCalendarExceptionInput(
    DateOnly Date, string Kind, int? StartMinute, int? EndMinute,
    int? BreakStartMinute, int? BreakEndMinute);

public sealed record PlanningCalendar(
    Guid CalendarId, Guid? BranchId, string ScopeKind, Guid? ScopeId, string TimeZoneId,
    IReadOnlyList<PlanningShiftInput> Shifts,
    IReadOnlyList<PlanningCalendarExceptionInput> Exceptions);

public sealed record PlanningTaskMaterial(
    Guid ItemId, string ItemSku, string ItemName, string ItemUnit,
    decimal Quantity, string Unit, string LotPolicy);

public sealed record PlanningTask(
    Guid TaskId, Guid CaseId, string CaseNumber, string Title, string Kind,
    string TaskStatus, string TaskPriority, int TaskPriorityRank, int CasePriorityRank,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? DueAtUtc,
    Guid? PreferredTechnicianMembershipId, Guid? RequiredSkillId,
    Guid? RequiredWorkcellId, string? RequiredWorkcellCategory,
    Guid? RequiredEquipmentId, int? PlannedMinutes, int SetupMinutes, int CleanupMinutes,
    bool CanInterrupt, bool RequiresTechnician,
    string? RoutingVersionId, string? OperationKey, string? OperationName,
    string? BlockedCode, string? BlockedDetail,
    IReadOnlyList<PlanningTaskMaterial> Materials);

public sealed record PlanningWorkcell(
    Guid WorkcellId, string Name, string? Code, string? Category, Guid? BranchId,
    bool IsActive, int Capacity, string CapacityUnit,
    IReadOnlyList<PlanningInterval> Unavailable);

public sealed record PlanningEquipment(
    Guid EquipmentId, string Name, string? Category, Guid? BranchId,
    bool Available, string AvailabilityState, string? UnavailableCode, string? UnavailableDetail,
    IReadOnlyList<Guid> WorkcellIds, IReadOnlyList<PlanningInterval> Unavailable);

public sealed record PlanningTechnician(
    Guid MembershipId, string DisplayName, Guid? BranchId, bool IsActive,
    IReadOnlyList<Guid> SkillIds, bool HasVerifiedSkillEvidence,
    IReadOnlyList<PlanningInterval> Unavailable,
    IReadOnlyList<PlanningTechnicianSkill>? VerifiedSkills = null,
    IReadOnlyList<PlanningTechnicianCertification>? Certifications = null,
    IReadOnlyList<Guid>? EligibleWorkcellIds = null,
    IReadOnlyList<PlanningTechnicianEquipmentAuthorization>? EquipmentAuthorizations = null,
    string? OperationalStatus = null,
    string? QualificationVersionHash = null);

public sealed record PlanningTechnicianSkill(
    Guid SkillId, int LevelOrdinal, string Status, DateTimeOffset? EffectiveFromUtc,
    DateTimeOffset? ExpiresAtUtc, string? Restrictions);

public sealed record PlanningTechnicianCertification(
    Guid CertificationTypeId, string Status, DateOnly? ExpiryDate, string? Restrictions);

public sealed record PlanningTechnicianEquipmentAuthorization(
    Guid EquipmentId, string Operation, DateTimeOffset? ValidUntilUtc);

public sealed record PlanningQualificationRequirementSkill(
    Guid SkillId, int MinLevelOrdinal, IReadOnlyList<Guid> EquivalentSkillIds);

public sealed record PlanningQualificationRequirement(
    Guid RequirementId, string Name, string Mode, int? MinLevelOrdinal,
    IReadOnlyList<PlanningQualificationRequirementSkill> Skills,
    Guid? RequiredCertificationTypeId, bool RequireCurrentCertification,
    bool RequireEquipmentAuthorization, bool RequireWorkcenterAssignment,
    string? OperationKey, string? OperationName, Guid? WorkcellId, Guid? EquipmentId);

public sealed record PlanningDependency(Guid TaskId, Guid DependsOnTaskId);

public sealed record PlanningMaterialAvailability(
    Guid ItemId, string Sku, string Name, string Unit, bool IsActive,
    decimal OnHand, decimal Reserved, decimal Available);

public sealed record ProductionOptimizationInput(
    Guid OrgId,
    Guid? BranchId,
    DateTimeOffset HorizonStartUtc,
    DateTimeOffset HorizonEndUtc,
    int HorizonDays,
    string PriorityPolicy,
    int DefaultDurationMinutes,
    OptimizationWeights Weights,
    IReadOnlyList<PlanningTask> Tasks,
    IReadOnlyList<PlanningDependency> Dependencies,
    IReadOnlyList<PlanningWorkcell> Workcells,
    IReadOnlyList<PlanningEquipment> Equipment,
    IReadOnlyList<PlanningTechnician> Technicians,
    IReadOnlyList<PlanningCalendar> Calendars,
    IReadOnlyList<PlanningMaterialAvailability> Materials,
    IReadOnlyList<string> BuildWarnings,
    IReadOnlyList<PlanningQualificationRequirement>? QualificationRequirements = null);

public static class PlanningHardConstraints
{
    public static readonly string[] All =
    [
        "task-must-be-open-and-case-accepted",
        "dependencies-finish-to-start",
        "no-dependency-cycles",
        "workcell-active-and-branch-scoped",
        "workcell-capacity-parallel-slots",
        "technician-active-qualified-and-available",
        "technician-verified-proficiency-certifications-and-equipment-qualification",
        "equipment-available-and-linked-to-workcell",
        "operating-calendar-shifts-breaks-and-exceptions",
        "task-fits-single-working-segment-respecting-breaks",
        "resource-exclusive-booking-technician-and-equipment",
        "material-availability-without-reservation",
        "quality-holds-and-blocked-tasks-excluded",
        "planning-horizon-bound",
    ];
}
