// Module 05: ports for advanced production optimization configuration,
// immutable planning snapshots, optimization/simulation history and bounded
// read models over existing production/equipment/inventory/workforce tables.
// No new business entities duplicate existing domain ownership.

using DentalLab.Domain.Cases;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Scheduling;

namespace DentalLab.Application.Scheduling.Ports;

public sealed record PlanningTaskSourceRow(
    Guid TaskId, Guid OrgId, Guid CaseId, string CaseNumber, Guid CaseClinicId, Guid? CaseBranchId,
    string CaseStatus, DateOnly? CaseDueDate, int CasePriorityRank, string Title, string? Notes,
    string Kind, string TaskStatus, int TaskPriorityRank, DateOnly? DueDate,
    Guid? AssignedMembershipId, Guid? RequiredSkillId, string? StatusNote, Guid CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc,
    bool ActiveQualityHold, TaskPlanningDetail? PlanningDetail,
    IReadOnlyList<ProductionMaterialRequirement> Materials);

public sealed record PlanningDependencySourceRow(
    Guid TaskId, Guid DependsOnTaskId, string PredecessorTitle,
    string PredecessorStatus, string PredecessorCaseNumber);

public sealed record PlanningWorkcellSourceRow(
    Guid WorkcellId, Guid OrgId, Guid? BranchId, string Name, string? Code, string? Category,
    bool IsActive, int Capacity, string CapacityUnit, string? ProfileNotes);

public sealed record PlanningMemberRow(
    Guid MembershipId, Guid UserId, string DisplayName, Guid? BranchId, string Status,
    IReadOnlyList<Guid> SkillIds, IReadOnlyList<string> SkillNames, int VerifiedEvidenceCount,
    IReadOnlyList<LeaveRequest> ApprovedLeaves);

public sealed record PlanningMemberSkillRow(Guid MembershipId, Guid SkillId, string SkillName);

public sealed record PlanningTaskStateRow(
    Guid TaskId, Guid CaseId, string CaseNumber, string Title, string Status, string? StatusNote,
    Guid? AssignedMembershipId, DateOnly? DueDate, DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc);

public sealed record PlanningQualityHoldRow(Guid ScopeId, string ScopeKind);
public sealed record PlanningRecentEventRow(
    DateTimeOffset OccurredAtUtc, Guid CaseId, string CaseNumber, string Action, string? Detail);

public sealed record PlanningOverviewFacts(
    int OpenTasks, int InProgressTasks, int BlockedTasks, int OverdueOpenTasks, int UnassignedOpenTasks,
    int AcceptedCasesInProduction, int OverdueCases, int DueSoonCases,
    IReadOnlyList<PlanningTaskSourceRow> BlockedTaskSamples,
    IReadOnlyList<PlanningTaskSourceRow> OverdueTaskSamples);

public sealed record PlanningDependencyStateRow(
    Guid TaskId, Guid DependsOnTaskId, string PredecessorTitle, string PredecessorStatus);

public interface IProductionOptimizationStore
{
    // Routings
    Task<ProductionRouting?> GetRoutingAsync(Guid orgId, Guid routingId, CancellationToken ct = default);
    Task<ProductionRouting?> FindRoutingByCodeAsync(Guid orgId, string code, Guid? exceptId = null, CancellationToken ct = default);
    Task<List<ProductionRouting>> ListRoutingsAsync(Guid orgId, CancellationToken ct = default);
    Task AddRoutingAsync(ProductionRouting routing, CancellationToken ct = default);
    Task UpdateRoutingAsync(ProductionRouting routing, CancellationToken ct = default);
    Task<List<ProductionRoutingVersion>> ListRoutingVersionsAsync(Guid orgId, Guid routingId, CancellationToken ct = default);
    Task<ProductionRoutingVersion?> GetRoutingVersionAsync(Guid orgId, Guid versionId, CancellationToken ct = default);
    Task<ProductionRoutingVersion?> FindPublishedRoutingForCategoryAsync(Guid orgId, string category, CancellationToken ct = default);
    Task AddRoutingVersionAsync(ProductionRoutingVersion version, CancellationToken ct = default);
    Task UpdateRoutingVersionAsync(ProductionRoutingVersion version, CancellationToken ct = default);
    Task<List<string>> GetCaseProductCategoriesAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<List<Guid>> ValidateSkillIdsAsync(Guid orgId, IReadOnlyCollection<Guid> skillIds, CancellationToken ct = default);
    Task<List<Guid>> ValidateWorkcellIdsAsync(Guid orgId, IReadOnlyCollection<Guid> workcellIds, CancellationToken ct = default);
    Task<List<Guid>> ValidateEquipmentIdsAsync(Guid orgId, IReadOnlyCollection<Guid> equipmentIds, CancellationToken ct = default);

    // Case routing snapshots + task planning metadata
    Task<CaseRoutingSnapshot?> GetCaseRoutingSnapshotAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task AddCaseRoutingSnapshotAsync(CaseRoutingSnapshot snapshot, CancellationToken ct = default);
    Task<TaskPlanningDetail?> GetTaskPlanningDetailAsync(Guid orgId, Guid taskId, CancellationToken ct = default);
    Task<List<TaskPlanningDetail>> ListTaskPlanningDetailsForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task AddTaskPlanningDetailAsync(TaskPlanningDetail detail, CancellationToken ct = default);
    Task UpdateTaskPlanningDetailAsync(TaskPlanningDetail detail, CancellationToken ct = default);

    // Calendars / profiles / manual unavailability
    Task<List<ProductionCalendar>> ListCalendarsAsync(Guid orgId, bool activeOnly = false, CancellationToken ct = default);
    Task<ProductionCalendar?> GetCalendarAsync(Guid orgId, Guid calendarId, CancellationToken ct = default);
    Task AddCalendarAsync(ProductionCalendar calendar, CancellationToken ct = default);
    Task UpdateCalendarAsync(ProductionCalendar calendar, CancellationToken ct = default);
    Task<List<CalendarShift>> ListCalendarShiftsAsync(Guid orgId, IReadOnlyCollection<Guid>? calendarIds = null, CancellationToken ct = default);
    Task<List<CalendarException>> ListCalendarExceptionsAsync(Guid orgId, IReadOnlyCollection<Guid>? calendarIds = null, CancellationToken ct = default);
    Task ReplaceCalendarShiftsAsync(Guid orgId, Guid calendarId, IReadOnlyList<CalendarShift> shifts, CancellationToken ct = default);
    Task ReplaceCalendarExceptionsAsync(Guid orgId, Guid calendarId, IReadOnlyList<CalendarException> exceptions, CancellationToken ct = default);
    Task<List<WorkcellProfile>> ListWorkcellProfilesAsync(Guid orgId, CancellationToken ct = default);
    Task<WorkcellProfile?> GetWorkcellProfileAsync(Guid orgId, Guid workcellId, CancellationToken ct = default);
    Task UpsertWorkcellProfileAsync(WorkcellProfile profile, CancellationToken ct = default);
    Task<List<ResourceUnavailability>> ListUnavailabilityAsync(Guid orgId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default);
    Task AddUnavailabilityAsync(ResourceUnavailability block, CancellationToken ct = default);
    Task<ResourceUnavailability?> GetUnavailabilityAsync(Guid orgId, Guid blockId, CancellationToken ct = default);
    Task RemoveUnavailabilityAsync(ResourceUnavailability block, CancellationToken ct = default);

    // Planning source reads (existing owning tables; read-only)
    Task<List<PlanningTaskSourceRow>> GetSchedulableTaskSourcesAsync(Guid orgId, Guid? branchId, CancellationToken ct = default);
    Task<List<PlanningDependencySourceRow>> GetDependenciesForTasksAsync(Guid orgId, IReadOnlyCollection<Guid> taskIds, CancellationToken ct = default);
    Task<List<PlanningDependencyStateRow>> GetDependencyPredecessorsAsync(Guid orgId, Guid taskId, CancellationToken ct = default);
    Task<List<PlanningWorkcellSourceRow>> GetWorkcellsAsync(Guid orgId, Guid? branchId = null, CancellationToken ct = default);
    Task<List<PlanningMemberRow>> GetTechnicianSourcesAsync(Guid orgId, Guid? branchId, DateOnly fromDate, DateOnly toDate, CancellationToken ct = default);
    Task<PlanningOverviewFacts> GetOverviewFactsAsync(Guid orgId, Guid? branchId, DateOnly today, CancellationToken ct = default);
    Task<List<PlanningTaskStateRow>> GetTaskStatesAsync(Guid orgId, IReadOnlyCollection<Guid> taskIds, CancellationToken ct = default);
    Task<List<PlanningRecentEventRow>> GetRecentProductionEventsAsync(Guid orgId, Guid? branchId, int take, CancellationToken ct = default);
    Task<List<PlanningMemberSkillRow>> GetSkillNamesAsync(Guid orgId, IReadOnlyCollection<Guid> skillIds, CancellationToken ct = default);
    Task<List<Guid>> GetMemberUserIdsForPermissionAsync(Guid orgId, string permission, CancellationToken ct = default);
    Task<Guid?> GetUserIdForMembershipAsync(Guid orgId, Guid membershipId, CancellationToken ct = default);
    Task<List<PlanningInventoryItemRow>> GetInventoryItemsAsync(Guid orgId, IReadOnlyCollection<Guid> itemIds, CancellationToken ct = default);

    // Optimization runs
    Task<OptimizationRun?> GetRunAsync(Guid orgId, Guid runId, CancellationToken ct = default);
    Task<OptimizationRun?> ReloadRunAsync(Guid orgId, Guid runId, CancellationToken ct = default);
    Task<OptimizationRun?> FindRunByIdempotencyKeyAsync(Guid orgId, string key, CancellationToken ct = default);
    Task<List<OptimizationRun>> ListRunsAsync(Guid orgId, Guid? branchId, int take, CancellationToken ct = default);
    Task<List<OptimizationRun>> ListPublishedRunsAsync(Guid orgId, Guid? branchId, CancellationToken ct = default);
    Task<List<OptimizationRun>> ListPublishedAndSupersededRunsAsync(Guid orgId, Guid? branchId, int take, CancellationToken ct = default);
    Task<int> CountPendingRunsAsync(Guid orgId, Guid? branchId, CancellationToken ct = default);
    Task AddRunAsync(OptimizationRun run, CancellationToken ct = default);
    Task UpdateRunAsync(OptimizationRun run, CancellationToken ct = default);
    Task<int> CountPublishedRunsAsync(Guid orgId, CancellationToken ct = default);

    // Active schedule activation pointer (one per org/branch scope)
    Task<ProductionScheduleActivation?> GetActivationAsync(Guid orgId, Guid branchKey, CancellationToken ct = default);
    Task AddActivationAsync(ProductionScheduleActivation activation, CancellationToken ct = default);
    Task UpdateActivationAsync(ProductionScheduleActivation activation, CancellationToken ct = default);
    Task<List<ScheduleAllocation>> ListPublishedAllocationsExcludingAsync(
        Guid orgId, Guid? branchId, IReadOnlyCollection<Guid> excludeVersionIds, CancellationToken ct = default);
    Task<List<PlanningCaseRow>> GetAcceptedCasesAsync(Guid orgId, Guid? branchId, CancellationToken ct = default);

    // Simulations
    Task<OptimizationSimulation?> GetSimulationAsync(Guid orgId, Guid simulationId, CancellationToken ct = default);
    Task<List<OptimizationSimulation>> ListSimulationsAsync(Guid orgId, Guid? branchId, int take, CancellationToken ct = default);
    Task AddSimulationAsync(OptimizationSimulation simulation, CancellationToken ct = default);
    Task UpdateSimulationAsync(OptimizationSimulation simulation, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}

public sealed record PlanningInventoryItemRow(
    Guid ItemId, string Sku, string Name, string Unit, bool IsActive);

public sealed record PlanningCaseRow(
    Guid CaseId, string CaseNumber, DateOnly? DueDate, string Status, Guid? BranchId, string Priority);
