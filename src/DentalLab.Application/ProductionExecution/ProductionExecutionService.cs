// Phase 34: read-only cross-domain execution readiness and workbench.
// Production, scheduling, equipment, inventory, quality and identity remain the
// owners of their facts. This service evaluates their current source records
// and explains the result; it never copies a source state into a new authority
// and it never posts a stock, equipment or quality change.

using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Equipment;
using DentalLab.Application.Enterprise.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Application.Scheduling.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Quality;
using CaseEntity = DentalLab.Domain.Cases.Case;

namespace DentalLab.Application.ProductionExecution;

public sealed class ProductionExecutionService(
    ICaseStore cases,
    IProductionTaskStore tasks,
    ITaskDependencyStore dependencies,
    ITaskChecklistStore checklist,
    IProductionOperationStore operations,
    ISkillStore skills,
    IMembershipStore memberships,
    ISchedulingStore scheduling,
    IWorkcellStore workcells,
    IQualityHoldStore holds,
    IQualityInspectionStore inspections,
    ICaseHistoryStore caseHistory,
    IStockMovementStore movements,
    IProductionMaterialRequirementStore materialRequirements,
    IInventoryItemStore inventoryItems,
    IStockLocationStore stockLocations,
    InventoryService inventory,
    InventoryIntelligenceService inventoryIntelligence,
    EquipmentCenterService equipment,
    IClock clock)
{
    private sealed record TaskEvaluation(
        ProductionTask Task, CaseEntity Case, ExecutionReadinessResult Readiness,
        ExecutionScheduleSummary? Schedule, IReadOnlyList<ProductionOperation> Operations,
        IReadOnlyList<TaskChecklistItem> Checklist, IReadOnlyList<TaskDependency> Dependencies,
        IReadOnlyList<QualityHold> Holds,
        IReadOnlyList<ExecutionMaterialRequirementView> Materials,
        IReadOnlyList<ReservationDetails> Reservations,
        IReadOnlyList<MaterialIssueDetails> Issues);

    private static string NormalizeStage(string? stage) =>
        string.Equals(stage, ExecutionReadinessStage.Execution, StringComparison.OrdinalIgnoreCase)
            ? ExecutionReadinessStage.Execution : ExecutionReadinessStage.Preparation;

    private static ExecutionScheduleSummary ToScheduleSummary(CurrentScheduleAllocation row) => new(
        row.Allocation.AllocationId, row.PlanId, row.PlanName, row.PlanStatus, row.VersionId,
        row.VersionNumber, row.VersionStatus, row.Allocation.WorkcellId, row.Allocation.WorkcellName,
        row.Allocation.StartUtc, row.Allocation.EndUtc, row.Allocation.Minutes,
        row.Allocation.Locked, row.Allocation.IsManual, row.Allocation.DurationSource);

    private static ExecutionReadinessDimension Dimension(string key, string status, string summary,
        string sourceDomain, string? sourceReference = null, string? requiredAction = null,
        params string[] details) =>
        new(key, status, summary, sourceDomain, sourceReference, requiredAction, details);

    private async Task<Result<TaskEvaluation>> EvaluateAsync(
        MembershipContext ctx, Guid taskId, string stage, CancellationToken ct)
    {
        if (!ctx.Has("tasks.read")) return Result<TaskEvaluation>.Fail(Errors.Forbidden());
        var task = await tasks.GetAsync(taskId, ct);
        if (task is null || task.OrgId != ctx.OrgId)
            return Result<TaskEvaluation>.Fail(Errors.NotFound("production-task", taskId.ToString()));
        var kase = await cases.GetAsync(task.CaseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<TaskEvaluation>.Fail(Errors.NotFound("case", task.CaseId.ToString()));
        if (ctx.BranchId.HasValue && kase.BranchId.HasValue && kase.BranchId != ctx.BranchId)
            return Result<TaskEvaluation>.Fail(Errors.Forbidden());

        var dimensions = new List<ExecutionReadinessDimension>();
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        // Production identity and task state.
        if (kase.Status != CaseStatus.Accepted)
            dimensions.Add(Dimension("production", ExecutionReadinessStatus.Blocked,
                $"Case is {kase.Status}; production requires an accepted case.", "case",
                kase.CaseId.ToString(), "Restore an accepted case state through Case management."));
        else if (task.Status is ProductionTaskStatus.Completed or ProductionTaskStatus.Cancelled)
            dimensions.Add(Dimension("production", ExecutionReadinessStatus.Blocked,
                $"Task is {task.Status}; it cannot be prepared or executed.", "production-task",
                task.TaskId.ToString(), "Open a new task through the production workflow."));
        else if (task.Status == ProductionTaskStatus.Blocked)
            dimensions.Add(Dimension("production", ExecutionReadinessStatus.Blocked,
                $"Task is blocked: {task.StatusNote ?? "no reason recorded"}.", "production-task",
                task.TaskId.ToString(), "Resolve the task blocker through the production owner."));
        else
            dimensions.Add(Dimension("production", ExecutionReadinessStatus.Pass,
                $"Case is accepted and task is {task.Status}.", "case/production-task",
                task.TaskId.ToString()));

        // Dependencies.
        var depEdges = await dependencies.ListByTaskAsync(ctx.OrgId, task.TaskId, ct);
        var depDetails = new List<string>();
        var depBlocked = false;
        foreach (var edge in depEdges)
        {
            var dep = await tasks.GetAsync(edge.DependsOnTaskId, ct);
            if (dep is null || dep.OrgId != ctx.OrgId)
            {
                depBlocked = true;
                depDetails.Add($"Dependency {edge.DependsOnTaskId} no longer resolves.");
            }
            else if (dep.Status != ProductionTaskStatus.Completed)
            {
                depBlocked = true;
                depDetails.Add($"{dep.Title} ({dep.Status})");
            }
        }
        dimensions.Add(depBlocked
            ? Dimension("dependencies", ExecutionReadinessStatus.Blocked,
                "One or more predecessor tasks are not complete.", "production-task",
                task.TaskId.ToString(), "Complete predecessor tasks through the production workflow.",
                depDetails.ToArray())
            : Dimension("dependencies", ExecutionReadinessStatus.Pass,
                depEdges.Count == 0 ? "No predecessor tasks." : "All predecessor tasks are complete.",
                "production-task", task.TaskId.ToString()));

        // Current published schedule allocation (Phase 30 owns the plan).
        // Branch-scoped members only see their own branch's plans (plus org-wide).
        var allocation = await scheduling.FindCurrentAllocationForTaskAsync(ctx.OrgId, task.TaskId, ct, ctx.BranchId);
        var schedule = allocation is null ? null : ToScheduleSummary(allocation);
        if (allocation is null)
        {
            dimensions.Add(stage == ExecutionReadinessStage.Execution
                ? Dimension("schedule", ExecutionReadinessStatus.Blocked,
                    "No current published schedule allocation exists for this task.", "scheduling",
                    task.TaskId.ToString(), "Publish or revise the allocation through Production Scheduling.")
                : Dimension("schedule", ExecutionReadinessStatus.Warning,
                    "No current published schedule allocation exists for this task.", "scheduling",
                    task.TaskId.ToString(), "Create or publish an allocation through Production Scheduling."));
        }
        else if (allocation.Allocation.CaseId != task.CaseId)
        {
            dimensions.Add(Dimension("schedule", ExecutionReadinessStatus.Blocked,
                "The current allocation references a different case.", "scheduling",
                allocation.Allocation.AllocationId.ToString(),
                "Revalidate and correct the allocation through Production Scheduling."));
        }
        else if (allocation.Allocation.EndUtc < clock.UtcNow)
        {
            dimensions.Add(Dimension("schedule", ExecutionReadinessStatus.Warning,
                "The planned allocation window has elapsed; revalidate the schedule before execution.",
                "scheduling", allocation.Allocation.AllocationId.ToString(),
                "Request a revised allocation through Production Scheduling.",
                $"Planned {allocation.Allocation.StartUtc:O} – {allocation.Allocation.EndUtc:O}",
                $"Workcell {allocation.Allocation.WorkcellName}"));
        }
        else
        {
            dimensions.Add(Dimension("schedule", ExecutionReadinessStatus.Pass,
                "A current published allocation exists.", "scheduling",
                allocation.Allocation.AllocationId.ToString(),
                details: [$"Plan {allocation.PlanName} v{allocation.VersionNumber}",
                    $"Workcell {allocation.Allocation.WorkcellName}",
                    $"Planned {allocation.Allocation.StartUtc:O} – {allocation.Allocation.EndUtc:O}"]));
        }

        var opRows = await operations.ListForTaskAsync(ctx.OrgId, task.TaskId, ct);
        var checklistRows = await checklist.ListByTaskAsync(ctx.OrgId, task.TaskId, ct);
        var activeHolds = new List<QualityHold>();
        activeHolds.AddRange(await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.Case, task.CaseId, ct));
        activeHolds.AddRange(await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.Task, task.TaskId, ct));

        // Traveler is an unmaterialized dependency in the current repository.
        dimensions.Add(stage == ExecutionReadinessStage.Execution
            ? Dimension("traveler", ExecutionReadinessStatus.Unknown,
                "No Digital Manufacturing Traveler domain exists; execution release/instruction version cannot be verified.",
                "traveler", null, "Provide a Traveler integration contract before claiming execution readiness.")
            : Dimension("traveler", ExecutionReadinessStatus.NotApplicable,
                "Traveler release is not evaluated for preparation in the current release.", "traveler"));

        // Planned material requirements are now a production/planning source;
        // availability, lots, reservations and issues remain Inventory facts.
        var linkedMovements = opRows.Where(o => o.MovementId.HasValue)
            .Select(o => o.MovementId!.Value).Distinct().Count();
        var materialEvaluation = await EvaluateMaterialsAsync(ctx, task, kase, stage,
            linkedMovements, ct);
        dimensions.Add(materialEvaluation.Dimension);

        // Equipment eligibility comes only from Phase 32.
        var equipmentOp = opRows.Where(o => o.EquipmentId.HasValue
                && o.Status != ProductionOperationStatus.Done
                && o.Status != ProductionOperationStatus.Skipped)
            .OrderBy(o => o.CreatedAtUtc).FirstOrDefault();
        if (equipmentOp?.EquipmentId is not Guid equipmentId)
        {
            dimensions.Add(Dimension("equipment", ExecutionReadinessStatus.NotApplicable,
                "No equipment requirement is recorded on a pending operation.", "equipment"));
        }
        else if (!ctx.Has("equipment.read"))
        {
            dimensions.Add(Dimension("equipment", ExecutionReadinessStatus.Unknown,
                "Equipment eligibility cannot be evaluated without equipment.read.", "equipment",
                equipmentId.ToString(), "Grant source equipment read permission or review through Equipment."));
        }
        else
        {
            var eligibility = await equipment.EvaluateEligibilityAsync(ctx, equipmentId,
                equipmentOp.Type, task.AssignedMembershipId, ct);
            if (eligibility.IsFailure)
            {
                dimensions.Add(Dimension("equipment", ExecutionReadinessStatus.Unknown,
                    $"Equipment eligibility could not be evaluated: {eligibility.Error.Code}.", "equipment",
                    equipmentId.ToString(), "Review the equipment record and retry."));
            }
            else
            {
                var value = eligibility.Value;
                var status = value.Decision switch
                {
                    EligibilityDecisions.Eligible => ExecutionReadinessStatus.Pass,
                    EligibilityDecisions.Unknown => ExecutionReadinessStatus.Unknown,
                    EligibilityDecisions.RequiresReview => ExecutionReadinessStatus.Warning,
                    _ => ExecutionReadinessStatus.Blocked
                };
                var details = value.Reasons.Select(r => $"{r.Code}: {r.Message}").ToList();
                dimensions.Add(Dimension("equipment", status,
                    $"Equipment eligibility: {value.Decision}.", "equipment", equipmentId.ToString(),
                    status == ExecutionReadinessStatus.Blocked ? "Resolve the equipment restriction through Equipment." : null,
                    details.ToArray()));
            }
        }

        // Operator authorization / existing skill gates.
        if (!ctx.Has("tasks.update"))
        {
            dimensions.Add(Dimension("operator", stage == ExecutionReadinessStage.Execution
                    ? ExecutionReadinessStatus.Blocked : ExecutionReadinessStatus.Warning,
                "The current actor lacks tasks.update for production execution.", "identity",
                ctx.MembershipId.ToString(), "Grant source production permission or assign an authorized operator."));
        }
        else if (!task.AssignedMembershipId.HasValue)
        {
            dimensions.Add(Dimension("operator", ExecutionReadinessStatus.Warning,
                "The task is unassigned; the current actor must hold the source production permission.",
                "identity", task.TaskId.ToString(), "Assign an operator when policy requires it."));
        }
        else
        {
            var member = await memberships.GetAsync(task.AssignedMembershipId.Value, ct);
            if (member is null || member.OrgId != ctx.OrgId || member.Status != MembershipStatus.Active)
            {
                dimensions.Add(Dimension("operator", ExecutionReadinessStatus.Blocked,
                    "The assigned operator is missing, inactive, or outside this organization.", "identity",
                    task.AssignedMembershipId.Value.ToString(), "Reassign an active member through the task workflow."));
            }
            else if (task.RequiredSkillId.HasValue)
            {
                var skill = await skills.GetAsync(task.RequiredSkillId.Value, ct);
                var grants = await skills.ListMemberSkillsAsync(ctx.OrgId, member.MembershipId, ct);
                if (skill is null || skill.OrgId != ctx.OrgId || grants.All(g => g.SkillId != skill.SkillId))
                    dimensions.Add(Dimension("operator", ExecutionReadinessStatus.Blocked,
                        $"The assigned operator does not hold the required '{skill?.Name ?? "unknown"}' skill.",
                        "identity", member.MembershipId.ToString(),
                        "Grant verified skill evidence or reassign through the task workflow."));
                else
                    dimensions.Add(Dimension("operator", ExecutionReadinessStatus.Pass,
                        "Assigned operator is active and holds the required skill.", "identity",
                        member.MembershipId.ToString()));
            }
            else
            {
                dimensions.Add(Dimension("operator", ExecutionReadinessStatus.Pass,
                    "Assigned operator is active and organization-authorized.", "identity",
                    member.MembershipId.ToString()));
            }
        }
        if (task.RequiredSkillId.HasValue && !task.AssignedMembershipId.HasValue)
        {
            dimensions.Add(Dimension("qualification", ExecutionReadinessStatus.Blocked,
                "The task requires a skill but has no assigned operator; qualification cannot be verified.",
                "identity", task.TaskId.ToString(), "Assign an operator holding the required skill."));
        }

        // Workcell comes from the scheduling allocation and the enterprise registry.
        if (allocation is null)
        {
            dimensions.Add(Dimension("workcell", ExecutionReadinessStatus.NotApplicable,
                "No current allocation exists, so no workcell is evaluated.", "scheduling"));
        }
        else
        {
            var workcell = await workcells.GetAsync(allocation.Allocation.WorkcellId, ct);
            if (workcell is null || workcell.OrgId != ctx.OrgId || !workcell.IsActive)
            {
                dimensions.Add(Dimension("workcell", ExecutionReadinessStatus.Blocked,
                    "The allocated workcell is missing or inactive.", "enterprise", allocation.Allocation.WorkcellId.ToString(),
                    "Choose an active workcell through Production Scheduling."));
            }
            else if (workcell.BranchId.HasValue && kase.BranchId.HasValue && workcell.BranchId != kase.BranchId)
            {
                dimensions.Add(Dimension("workcell", ExecutionReadinessStatus.Blocked,
                    "The allocated workcell belongs to a different branch.", "enterprise",
                    workcell.WorkcellId.ToString(), "Correct the allocation branch through Production Scheduling."));
            }
            else
            {
                dimensions.Add(Dimension("workcell", ExecutionReadinessStatus.Pass,
                    $"Workcell {workcell.Name} is active and branch-compatible.", "enterprise",
                    workcell.WorkcellId.ToString()));
            }
        }

        // Quality holds are an absolute veto owned by Quality Management.
        if (activeHolds.Count > 0)
            dimensions.Add(Dimension("quality", ExecutionReadinessStatus.Blocked,
                "An active quality hold applies to this case or task.", "quality",
                string.Join(",", activeHolds.Select(h => h.HoldId)),
                "Resolve the hold through Quality Management; inventory status cannot override it.",
                activeHolds.Select(h => $"{h.ScopeKind}: {h.Reason}").ToArray()));
        else
            dimensions.Add(Dimension("quality", ExecutionReadinessStatus.Pass,
                "No active quality hold applies to the case or task.", "quality"));

        dimensions.Add(Dimension("data-integrity", ExecutionReadinessStatus.Pass,
            "Case, task, allocation, operation and quality references resolved for this evaluation.",
            "orchestration", task.TaskId.ToString()));

        var blockers = dimensions.Where(d => d.Status == ExecutionReadinessStatus.Blocked)
            .Select(d => $"{d.Key}: {d.Summary}").ToList();
        var warnings = dimensions.Where(d => d.Status is ExecutionReadinessStatus.Warning
            or ExecutionReadinessStatus.NotApplicable)
            .Select(d => $"{d.Key}: {d.Summary}").ToList();
        var missing = dimensions.Where(d => d.Status == ExecutionReadinessStatus.Unknown)
            .Select(d => $"{d.Key}: {d.Summary}").ToList();
        var decision = ExecutionReadinessPolicy.Decide(dimensions);
        var result = new ExecutionReadinessResult(task.TaskId, task.CaseId, kase.CaseNumber,
            task.Title, task.Status.ToString(), kase.BranchId, stage, decision, clock.UtcNow,
            dimensions, blockers, warnings, missing);
        return Result<TaskEvaluation>.Ok(new TaskEvaluation(task, kase, result, schedule,
            opRows, checklistRows, depEdges, activeHolds,
            materialEvaluation.Materials, materialEvaluation.Reservations,
            materialEvaluation.Issues));
    }

    public async Task<Result<ExecutionReadinessResult>> GetTaskReadinessAsync(
        MembershipContext ctx, Guid taskId, string? stage, CancellationToken ct = default)
    {
        var normalized = NormalizeStage(stage);
        var evaluated = await EvaluateAsync(ctx, taskId, normalized, ct);
        return evaluated.IsSuccess
            ? Result<ExecutionReadinessResult>.Ok(evaluated.Value.Readiness)
            : Result<ExecutionReadinessResult>.Fail(evaluated.Error);
    }

    public async Task<Result<ExecutionQueueResult>> GetQueueAsync(
        MembershipContext ctx, string? scope, string? status, int page, int pageSize,
        CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<ExecutionQueueResult>.Fail(Errors.Forbidden());
        var normalizedScope = string.Equals(scope, "all", StringComparison.OrdinalIgnoreCase) ? "all" : "me";
        if (!string.IsNullOrWhiteSpace(status)
            && !Enum.TryParse<ProductionTaskStatus>(status, true, out _))
            return Result<ExecutionQueueResult>.Fail(Errors.Validation("Unknown task status filter."));
        var pageSizeSafe = pageSize is < 1 or > 50 ? 25 : pageSize;
        var pageSafe = page < 1 ? 1 : page;
        if ((long)(pageSafe - 1) * pageSizeSafe > 500)
            return Result<ExecutionQueueResult>.Fail(Errors.Validation(
                "The requested page is too deep; narrow the status filter instead."));
        // Fetch window sized to the requested page (floor 100 preserves the
        // established first-page result set); totals come from the database,
        // not from the fetched window.
        var take = Math.Min(Math.Max(100, pageSafe * pageSizeSafe), 500);
        var rows = new List<ProductionTask>();
        var total = 0;
        var statuses = string.IsNullOrWhiteSpace(status)
            ? new[] { "Open", "InProgress" }
            : new[] { status };
        foreach (var s in statuses)
        {
            var result = await tasks.SearchAsync(ctx.OrgId, null,
                normalizedScope == "me" ? ctx.MembershipId : null, false, s, null,
                false, DateOnly.FromDateTime(clock.UtcNow.UtcDateTime), null, "due", 1, take,
                ct, false, ctx.BranchId);
            total += result.Total;
            rows.AddRange(result.Items);
        }
        var unique = rows.GroupBy(t => t.TaskId).Select(g => g.First())
            .OrderBy(t => t.DueDate ?? DateOnly.MaxValue).ThenBy(t => t.CreatedAtUtc).ToList();
        var slice = unique.Skip((pageSafe - 1) * pageSizeSafe).Take(pageSizeSafe).ToList();
        var output = new List<ExecutionQueueRow>();
        foreach (var task in slice)
        {
            var evaluated = await EvaluateAsync(ctx, task.TaskId, ExecutionReadinessStage.Preparation, ct);
            if (evaluated.IsFailure) continue;
            var e = evaluated.Value;
            var firstBlocker = e.Readiness.Dimensions.FirstOrDefault(d => d.Status == ExecutionReadinessStatus.Blocked);
            var firstWarning = e.Readiness.Dimensions.FirstOrDefault(d => d.Status == ExecutionReadinessStatus.Warning);
            output.Add(new ExecutionQueueRow(e.Task.TaskId, e.Task.CaseId, e.Case.CaseNumber,
                e.Task.Title, e.Task.Status.ToString(), e.Task.Priority.ToString(), e.Task.DueDate,
                e.Task.AssignedMembershipId, e.Case.BranchId, e.Readiness.Decision,
                e.Readiness.Blockers.Count, e.Readiness.Warnings.Count,
                firstBlocker?.Summary, firstWarning?.Summary, e.Schedule?.StartUtc,
                e.Schedule?.EndUtc, e.Schedule?.WorkcellName, e.Readiness.EvaluatedAtUtc));
        }
        return Result<ExecutionQueueResult>.Ok(new ExecutionQueueResult(output, total,
            pageSafe, pageSizeSafe, clock.UtcNow,
            ["Only current published schedule allocations are used.",
                "Material and Traveler dimensions are preparation NotApplicable until those sources exist.",
                "Workbench is bounded to the first 100 open/in-progress tasks."],
            ["execution.note.publishedScheduleOnly",
                "execution.note.materialTravelerNA",
                "execution.note.workbenchBounded"]));
    }

    public async Task<Result<ExecutionWorkspace>> GetWorkspaceAsync(
        MembershipContext ctx, Guid taskId, string? stage, CancellationToken ct = default)
    {
        var evaluated = await EvaluateAsync(ctx, taskId, NormalizeStage(stage), ct);
        if (evaluated.IsFailure) return Result<ExecutionWorkspace>.Fail(evaluated.Error);
        var e = evaluated.Value;
        var holdViews = e.Holds.Select(h => new ExecutionQualityHoldView(h.HoldId,
            h.ScopeKind.ToString(), h.Reason, h.Status.ToString(), h.CreatedAtUtc)).ToList();
        var dependencyViews = new List<ExecutionDependencyView>();
        foreach (var edge in e.Dependencies)
        {
            var dep = await tasks.GetAsync(edge.DependsOnTaskId, ct);
            dependencyViews.Add(new ExecutionDependencyView(edge.DependsOnTaskId, dep?.Title,
                dep?.Status.ToString(), dep?.Status == ProductionTaskStatus.Completed));
        }
        var timeline = await BuildTimelineAsync(ctx, e, ct);
        var notes = new List<string>
        {
            "Readiness is a point-in-time evaluation of authoritative source records.",
            "Material requirements are production/planning facts; stock, lots, reservations and issues are Inventory facts.",
            "Traveler execution readiness is not available until a Traveler release/attempt source exists.",
            "Planned schedule values are not actual execution facts.",
            "Actual usage is shown only through authoritative Inventory issues/movements and operation records."
        };
        return Result<ExecutionWorkspace>.Ok(new ExecutionWorkspace(e.Task.TaskId, e.Task.CaseId,
            e.Case.CaseNumber, e.Case.Status.ToString(), e.Task.Title, e.Task.Status.ToString(),
            e.Task.Priority.ToString(), e.Task.AssignedMembershipId, e.Task.RequiredSkillId,
            e.Task.DueDate, e.Case.BranchId, e.Readiness, e.Schedule,
            e.Operations.Select(o => new ExecutionOperationView(o.OperationId, o.Type,
                o.Status.ToString(), o.EquipmentId, o.OperatorMembershipId, o.StartedAtUtc,
                o.CompletedAtUtc, o.Outcome, o.MovementId, o.CreatedAtUtc)).ToList(),
            e.Checklist.Select(c => new ExecutionChecklistView(c.ItemId, c.Text, c.IsDone,
                c.Position, c.DoneAtUtc)).ToList(),
            dependencyViews, holdViews, e.Materials, timeline, notes,
            ["execution.note.readinessPointInTime",
                "execution.note.materialPlanning",
                "execution.note.travelerUnavailable",
                "execution.note.plannedNotActual",
                "execution.note.actualUsageInventory"]));
    }

    public async Task<Result<IReadOnlyList<ExecutionExceptionRow>>> GetExceptionsAsync(
        MembershipContext ctx, int limit, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read"))
            return Result<IReadOnlyList<ExecutionExceptionRow>>.Fail(Errors.Forbidden());
        var cap = limit is < 1 or > 100 ? 50 : limit;
        // Single pass over open/in-progress tasks: each candidate is evaluated
        // once here. (Previously this went through GetQueueAsync — which fully
        // evaluates up to 50 tasks — and then evaluated every row a second time.)
        var candidates = new List<ProductionTask>();
        foreach (var s in new[] { "Open", "InProgress" })
        {
            var result = await tasks.SearchAsync(ctx.OrgId, null, null, false, s, null,
                false, DateOnly.FromDateTime(clock.UtcNow.UtcDateTime), null, "due", 1, 100,
                ct, false, ctx.BranchId);
            candidates.AddRange(result.Items);
        }
        var output = new List<ExecutionExceptionRow>();
        foreach (var task in candidates
            .GroupBy(t => t.TaskId).Select(g => g.First())
            .OrderBy(t => t.DueDate ?? DateOnly.MaxValue).ThenBy(t => t.CreatedAtUtc))
        {
            var evaluated = await EvaluateAsync(ctx, task.TaskId, ExecutionReadinessStage.Preparation, ct);
            if (evaluated.IsFailure) continue;
            var e = evaluated.Value;
            foreach (var dimension in e.Readiness.Dimensions.Where(d =>
                         d.Status is ExecutionReadinessStatus.Blocked or ExecutionReadinessStatus.Unknown))
            {
                output.Add(new ExecutionExceptionRow(e.Task.TaskId, e.Task.CaseId, e.Case.CaseNumber,
                    e.Task.Title, dimension.Key, dimension.Status, dimension.Summary,
                    dimension.SourceDomain, dimension.SourceReference, dimension.RequiredAction,
                    e.Readiness.EvaluatedAtUtc));
                if (output.Count >= cap) break;
            }
            if (output.Count >= cap) break;
        }
        return Result<IReadOnlyList<ExecutionExceptionRow>>.Ok(output);
    }

    public async Task<Result<ExecutionOverview>> GetOverviewAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<ExecutionOverview>.Fail(Errors.Forbidden());
        var queue = await GetQueueAsync(ctx, "all", null, 1, 50, ct);
        if (queue.IsFailure) return Result<ExecutionOverview>.Fail(queue.Error);
        var counts = queue.Value.Items.GroupBy(r => r.Decision).ToDictionary(g => g.Key, g => g.Count());
        var blocking = queue.Value.Items.Sum(r => r.BlockerCount);
        var exceptions = queue.Value.Items.Sum(r => r.BlockerCount);
        return Result<ExecutionOverview>.Ok(new ExecutionOverview(queue.Value.Items.Count,
            counts.GetValueOrDefault(ExecutionReadinessDecision.Ready),
            counts.GetValueOrDefault(ExecutionReadinessDecision.ReadyWithWarnings),
            counts.GetValueOrDefault(ExecutionReadinessDecision.Blocked),
            counts.GetValueOrDefault(ExecutionReadinessDecision.Unknown),
            queue.Value.Items.Count(r => r.TaskStatus == "InProgress"),
            blocking, exceptions, clock.UtcNow,
            ["Counts are based on the first 50 open/in-progress tasks.",
                "Blockers are current source-domain facts, not a cached projection.",
                "No OEE, throughput or utilization metric is calculated."],
            ["execution.note.countsFirst50",
                "execution.note.blockersFacts",
                "execution.note.noOee"]));
    }

    private sealed record MaterialEvaluation(
        ExecutionReadinessDimension Dimension,
        IReadOnlyList<ExecutionMaterialRequirementView> Materials,
        IReadOnlyList<ReservationDetails> Reservations,
        IReadOnlyList<MaterialIssueDetails> Issues);

    private async Task<MaterialEvaluation> EvaluateMaterialsAsync(
        MembershipContext ctx, ProductionTask task, CaseEntity kase, string stage,
        int linkedMovements, CancellationToken ct)
    {
        var rows = await materialRequirements.ListByTaskAsync(ctx.OrgId, task.TaskId, true, ct);
        if (rows.Count == 0)
        {
            var dimension = stage == ExecutionReadinessStage.Execution
                ? Dimension("materials", ExecutionReadinessStatus.Unknown,
                    "No planned material requirements are recorded; material readiness cannot be asserted for execution.",
                    "production/inventory", null,
                    "Record material requirements on the task or confirm that no material is required.",
                    $"Actual linked movements found: {linkedMovements}.")
                : Dimension("materials", ExecutionReadinessStatus.NotApplicable,
                    "No planned material requirements are recorded; preparation does not assert material availability.",
                    "production/inventory", null,
                    details: [$"Actual linked movements found: {linkedMovements}."]);
            return new MaterialEvaluation(dimension, [], [], []);
        }
        if (!ctx.Has("inventory.read"))
        {
            var restricted = rows.Take(50).Select(r => new ExecutionMaterialRequirementView(
                r.RequirementId, r.ItemId, "—", "Inventory access required", r.Quantity, r.Unit,
                r.LotPolicy.ToString(), r.Status.ToString(), "Unknown", 0m, 0m, 0m, 0m, 0, null,
                [], [], "inventory.read is required to verify availability, lots and reservations.",
                r.CreatedAtUtc)).ToList();
            return new MaterialEvaluation(Dimension("materials", ExecutionReadinessStatus.Unknown,
                "Material requirements exist but inventory.read is missing; availability cannot be verified.",
                "inventory", string.Join(",", rows.Select(r => r.RequirementId)),
                "Grant source inventory read permission or review material through Inventory."),
                restricted, [], []);
        }

        var allLocations = await stockLocations.ListAsync(ctx.OrgId, true, ct);
        var scopedLocations = kase.BranchId is Guid branch
            ? allLocations.Where(l => l.BranchId == branch).ToList()
            : allLocations;
        var scopedLocationIds = scopedLocations.Select(l => l.LocationId).ToHashSet();
        var quarantineIds = scopedLocations.Where(l => l.IsQuarantine)
            .Select(l => l.LocationId).ToHashSet();

        var reservations = new List<ReservationDetails>();
        var issues = new List<MaterialIssueDetails>();
        var inventoryFailure = false;
        var reservationResult = await inventory.SearchReservationsAsync(ctx, null,
            task.CaseId, task.TaskId, "Active", 1, 200, ct);
        if (reservationResult.IsSuccess) reservations.AddRange(reservationResult.Value.Items);
        else inventoryFailure = true;
        var issueResult = await inventoryIntelligence.SearchIssuesAsync(ctx, null, null,
            task.CaseId, task.TaskId, "Issued", 1, 200, ct);
        if (issueResult.IsSuccess) issues.AddRange(issueResult.Value.Items);
        else inventoryFailure = true;

        var views = new List<ExecutionMaterialRequirementView>();
        var details = new List<string>();
        var blockedCount = 0;
        var shown = rows.Take(50).ToList();
        foreach (var row in shown)
        {
            var item = await inventoryItems.GetAsync(row.ItemId, ct);
            var itemFound = item is not null && item.OrgId == ctx.OrgId;
            var itemActive = itemFound && item!.IsActive
                && item.ItemStatus == InventoryItemStatus.Active;
            var unitMatches = itemFound && string.Equals(item!.Unit, row.Unit,
                StringComparison.OrdinalIgnoreCase);
            var stockAvailable = 0m;
            var eligibleLotCount = 0;
            DateOnly? earliestExpiry = null;
            if (itemFound && unitMatches)
            {
                var balances = await inventory.BalancesAsync(ctx, row.ItemId, null, ct);
                if (balances.IsSuccess)
                {
                    stockAvailable = balances.Value
                        .Where(b => scopedLocationIds.Contains(b.LocationId)
                            && !quarantineIds.Contains(b.LocationId))
                        .Sum(b => Math.Max(0m, b.Available));
                }
                else inventoryFailure = true;
                var lotTracked = item!.TrackingMode == InventoryTrackingMode.Lot
                    || item.RequiresExpiry;
                if (lotTracked)
                {
                    var lots = await inventoryIntelligence.SearchLotsAsync(ctx, row.ItemId,
                        null, null, null, 1, 200, ct);
                    if (lots.IsSuccess)
                    {
                        var eligible = lots.Value.Items.Where(l =>
                            string.Equals(l.Status, InventoryLotStatus.Accepted.ToString(),
                                StringComparison.OrdinalIgnoreCase)
                            && !l.IsExpired && !l.ExpiryUnknown && !l.HasActiveQualityHold)
                            .Select(l => new
                            {
                                Lot = l,
                                Available = l.Locations
                                    .Where(p => scopedLocationIds.Contains(p.LocationId)
                                        && !p.IsQuarantineLocation)
                                    .Sum(p => Math.Max(0m, p.Available))
                            })
                            .Where(x => x.Available > 0)
                            .ToList();
                        eligibleLotCount = eligible.Count;
                        stockAvailable = eligible.Sum(x => x.Available);
                        earliestExpiry = eligible
                            .Where(x => x.Lot.ExpiryDate.HasValue)
                            .Select(x => x.Lot.ExpiryDate)
                            .Min();
                    }
                    else inventoryFailure = true;
                }
            }
            var itemReservations = reservations.Where(r => r.ItemId == row.ItemId).ToList();
            var itemIssues = issues.Where(i => i.ItemId == row.ItemId).ToList();
            var reservedForTask = itemReservations.Sum(r => Math.Max(0m, r.RemainingQty));
            var issuedForTask = itemIssues.Sum(i => Math.Max(0m, i.RemainingQuantity));
            var coverage = MaterialReadinessPolicy.Evaluate(new MaterialCoverageInput(
                row.Quantity, stockAvailable, reservedForTask, issuedForTask, itemFound,
                unitMatches, item?.TrackingMode == InventoryTrackingMode.Lot,
                row.LotPolicy.ToString(), eligibleLotCount, itemActive));
            if (!coverage.Covered) blockedCount++;
            views.Add(new ExecutionMaterialRequirementView(row.RequirementId, row.ItemId,
                item?.Sku ?? "?", item?.Name ?? "?", row.Quantity, row.Unit,
                row.LotPolicy.ToString(), row.Status.ToString(), coverage.Code, stockAvailable,
                reservedForTask, issuedForTask, coverage.Coverage, eligibleLotCount,
                earliestExpiry, itemReservations.Select(r => r.ReservationId).Distinct().ToList(),
                itemIssues.Select(i => i.IssueId).Distinct().ToList(),
                coverage.Covered ? null : coverage.Summary, row.CreatedAtUtc));
            details.Add($"{item?.Sku ?? row.ItemId.ToString()} — required {row.Quantity:0.####} " +
                $"{row.Unit}; available {stockAvailable:0.####}; reserved {reservedForTask:0.####}; " +
                $"issued {issuedForTask:0.####}; eligible lots {eligibleLotCount}; " +
                $"lot policy {row.LotPolicy}.");
        }
        if (rows.Count > shown.Count)
            details.Add($"{rows.Count - shown.Count} further active requirement(s) are not evaluated in this response.");

        ExecutionReadinessDimension materialDimension;
        if (inventoryFailure)
        {
            materialDimension = Dimension("materials", ExecutionReadinessStatus.Unknown,
                "Inventory availability could not be fully evaluated; material readiness is unknown.",
                "inventory", string.Join(",", shown.Select(r => r.RequirementId)),
                "Retry after Inventory is available; do not start execution on unverified material.",
                details.ToArray());
        }
        else if (blockedCount > 0)
        {
            materialDimension = Dimension("materials", ExecutionReadinessStatus.Blocked,
                $"{blockedCount} of {shown.Count} active material requirement(s) are not covered.",
                "production/inventory", string.Join(",", shown.Select(r => r.RequirementId)),
                "Reserve or issue eligible material through Inventory, or correct the requirement.",
                details.ToArray());
        }
        else
        {
            materialDimension = Dimension("materials", ExecutionReadinessStatus.Pass,
                $"{shown.Count} active material requirement(s) are covered by eligible stock, task reservations or issued material.",
                "production/inventory", string.Join(",", shown.Select(r => r.RequirementId)),
                details: details.ToArray());
        }
        return new MaterialEvaluation(materialDimension, views,
            reservations.GroupBy(r => r.ReservationId).Select(g => g.First()).ToList(),
            issues.GroupBy(i => i.IssueId).Select(g => g.First()).ToList());
    }

    private async Task<List<ExecutionTimelineEntry>> BuildTimelineAsync(
        MembershipContext ctx, TaskEvaluation e, CancellationToken ct)
    {
        var output = new List<ExecutionTimelineEntry>();
        void Add(string type, string domain, string reference, string summary,
            Guid? actor, DateTimeOffset at) =>
            output.Add(new ExecutionTimelineEntry(type, domain, reference, summary, actor, at));

        Add("TaskCreated", "production-task", e.Task.TaskId.ToString(),
            $"Task created: {e.Task.Title}", e.Task.CreatedByMembershipId, e.Task.CreatedAtUtc);
        if (e.Task.StartedAtUtc is { } started)
            Add("TaskStarted", "production-task", e.Task.TaskId.ToString(), "Task started", null, started);
        if (e.Task.CompletedAtUtc is { } completed)
            Add("TaskCompleted", "production-task", e.Task.TaskId.ToString(),
                e.Task.StatusNote ?? "Task completed", null, completed);

        foreach (var op in e.Operations)
        {
            Add("OperationCreated", "production-operation", op.OperationId.ToString(),
                $"{op.Type} planned", op.CreatedByMembershipId, op.CreatedAtUtc);
            if (op.StartedAtUtc is { } opStarted)
                Add("OperationStarted", "production-operation", op.OperationId.ToString(),
                    $"{op.Type} started", op.OperatorMembershipId, opStarted);
            if (op.CompletedAtUtc is { } opCompleted)
                Add("OperationCompleted", "production-operation", op.OperationId.ToString(),
                    $"{op.Type}: {op.Outcome ?? "completed"}", op.OperatorMembershipId, opCompleted);
            if (op.MovementId is { } movementId)
            {
                var movement = await movements.GetAsync(movementId, ct);
                if (movement is not null && movement.OrgId == ctx.OrgId)
                    Add("ActualMaterialMovement", "inventory", movement.MovementId.ToString(),
                        $"{movement.Type} {movement.Quantity:0.####} {movement.Unit}" +
                        (movement.Lot is null ? "" : $" lot {movement.Lot}"),
                        movement.ActorMembershipId, movement.CreatedAtUtc);
            }
        }

        foreach (var requirement in e.Materials)
            Add("MaterialRequirementRecorded", "production",
                requirement.RequirementId.ToString(),
                $"{requirement.Sku}: required {requirement.RequiredQuantity:0.####} {requirement.Unit} ({requirement.LotPolicy})",
                null, requirement.CreatedAtUtc);
        foreach (var reservation in e.Reservations)
            Add("MaterialReserved", "inventory", reservation.ReservationId.ToString(),
                $"{reservation.Quantity:0.####} reserved for {reservation.ItemSku}" +
                (string.IsNullOrWhiteSpace(reservation.Lot) ? "" : $" lot {reservation.Lot}") +
                $" at {reservation.LocationName}",
                null, reservation.CreatedAtUtc);
        foreach (var issue in e.Issues)
        {
            Add("MaterialIssued", "inventory", issue.IssueId.ToString(),
                $"{issue.Quantity:0.####} {issue.Unit} issued of {issue.ItemSku}" +
                (string.IsNullOrWhiteSpace(issue.LotNumber) ? "" : $" lot {issue.LotNumber}"),
                issue.IssuedByMembershipId, issue.IssuedAtUtc);
            foreach (var tx in issue.Transactions)
            {
                var eventType = tx.Kind switch
                {
                    nameof(MaterialIssueTransactionKind.Consumption) => "MaterialConsumed",
                    nameof(MaterialIssueTransactionKind.ReturnToStock) => "MaterialReturned",
                    nameof(MaterialIssueTransactionKind.ReturnToQuarantine) => "MaterialReturned",
                    nameof(MaterialIssueTransactionKind.Waste) => "MaterialWasted",
                    _ => "MaterialTransaction"
                };
                Add(eventType, "inventory", tx.TransactionId.ToString(),
                    $"{tx.Quantity:0.####} {tx.Unit}: {tx.Reason}", tx.ActorMembershipId,
                    tx.CreatedAtUtc);
            }
        }

        if (e.Schedule is not null)
        {
            var allocationRow = await scheduling.FindCurrentAllocationForTaskAsync(ctx.OrgId, e.Task.TaskId, ct, ctx.BranchId);
            Add("ScheduleAllocationPublished", "scheduling", e.Schedule.AllocationId.ToString(),
                $"Planned {e.Schedule.WorkcellName}: {e.Schedule.StartUtc:O} – {e.Schedule.EndUtc:O}",
                null, allocationRow?.PublishedAtUtc ?? e.Task.CreatedAtUtc);
        }

        foreach (var hold in e.Holds)
            Add("QualityHoldApplied", "quality", hold.HoldId.ToString(),
                $"{hold.ScopeKind}: {hold.Reason}", hold.CreatedByMembershipId, hold.CreatedAtUtc);

        var caseInspections = await inspections.ListForCaseAsync(ctx.OrgId, e.Task.CaseId, ct);
        foreach (var inspection in caseInspections.Where(i => i.TaskId == e.Task.TaskId || i.TaskId == null))
            Add($"Inspection{inspection.Verdict}", "quality", inspection.InspectionId.ToString(),
                inspection.Reason ?? $"Inspection {inspection.Verdict}",
                inspection.InspectorMembershipId, inspection.CreatedAtUtc);

        var events = await caseHistory.ListEventsAsync(ctx.OrgId, e.Task.CaseId, ct);
        foreach (var evt in events.Take(200))
            Add(evt.Action, "case", evt.CaseEventId.ToString(),
                evt.Detail ?? evt.Reason ?? evt.Action, evt.ActorMembershipId, evt.CreatedAtUtc);

        return output.OrderBy(x => x.OccurredAtUtc).Take(300).ToList();
    }
}
