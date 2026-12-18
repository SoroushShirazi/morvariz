// Module 05: deterministic resource-constrained production optimization engine.
//
// Scheduling algorithm: priority-dispatch list scheduling with calendar-aware
// interval placement (a real feasibility heuristic). Tasks are ordered by the
// configured policy (DueDateFirst / PriorityFirst / Balanced), then each ready
// task is placed in the earliest feasible working interval that satisfies
// dependencies, workcell capacity, technician qualification/availability,
// required equipment availability, operating calendars/breaks and cumulative
// material coverage. It never claims mathematical optimality.

using System.Diagnostics;
using DentalLab.Domain.Scheduling;

namespace DentalLab.Application.Scheduling;

public static class ProductionOptimizationEngine
{
    public const string AlgorithmName = "priority-list-resource-constrained";
    public const string AlgorithmVersion = "prod-opt-v1";
    public const int MaxHorizonDays = 31;
    public const int MaxTasks = 500;

    private const string OptimalityNote =
        "Deterministic priority-list heuristic; feasible with respect to the enforced hard constraints when Status=Feasible, but not proven mathematically optimal.";

    public static IReadOnlyList<string> ValidateInput(ProductionOptimizationInput input)
    {
        var issues = new List<string>();
        if (!OptimizationPolicies.IsKnown(input.PriorityPolicy))
            issues.Add("PriorityPolicy must be DueDateFirst, PriorityFirst or Balanced.");
        if (input.DefaultDurationMinutes is < 5 or > 1440)
            issues.Add("Default duration must be 5-1440 minutes.");
        if (input.HorizonEndUtc <= input.HorizonStartUtc)
            issues.Add("Planning horizon end must be after its start.");
        if (input.HorizonDays is < 1 or > MaxHorizonDays)
            issues.Add($"Planning horizon must be 1-{MaxHorizonDays} days.");
        if (input.HorizonEndUtc - input.HorizonStartUtc > TimeSpan.FromDays(MaxHorizonDays + 1))
            issues.Add($"Horizon window cannot exceed {MaxHorizonDays} days.");
        if (input.Tasks.Count > MaxTasks)
            issues.Add($"At most {MaxTasks} tasks can be optimized in one run.");
        var w = input.Weights;
        foreach (var (name, value) in new[]
                 {
                     ("Lateness", w.Lateness), ("MaxLateness", w.MaxLateness),
                     ("CompletionTime", w.CompletionTime), ("WorkloadBalance", w.WorkloadBalance),
                     ("Disruption", w.Disruption),
                 })
            if (value is < 0 or > 10) issues.Add($"Objective weight '{name}' must be 0-10.");
        var ids = new HashSet<Guid>();
        foreach (var t in input.Tasks)
        {
            if (t.TaskId == Guid.Empty) { issues.Add("Task id cannot be empty."); continue; }
            if (!ids.Add(t.TaskId)) issues.Add($"Duplicate task id {t.TaskId}.");
            if (t.PlannedMinutes is < 1 or > 1440) issues.Add($"Task {t.TaskId} planned minutes must be 1-1440.");
            if (t.SetupMinutes is < 0 or > 480 || t.CleanupMinutes is < 0 or > 480)
                issues.Add($"Task {t.TaskId} setup/cleanup minutes must be 0-480.");
            if (t.Materials.Any(m => m.Quantity <= 0m))
                issues.Add($"Task {t.TaskId} material quantities must be positive.");
        }
        return issues;
    }

    public static OptimizationResult Schedule(
        ProductionOptimizationInput input, CancellationToken ct = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var warnings = new List<string>();
        var warningSet = new HashSet<string>(StringComparer.Ordinal);
        void Warn(string message)
        {
            if (warningSet.Add(message)) warnings.Add(message);
        }
        foreach (var w in input.BuildWarnings ?? []) Warn(w);
        if (input.Tasks.Count == 0)
            Warn("No open production tasks were in scope for this optimization run.");

        var tasksById = new Dictionary<Guid, PlanningTask>();
        foreach (var t in input.Tasks) tasksById.TryAdd(t.TaskId, t);
        var taskList = tasksById.Values.OrderBy(t => t.TaskId).ToList();
        var cycleNodes = FindCycleNodes(taskList, input.Dependencies);
        if (cycleNodes.Count > 0)
            Warn($"Dependency cycle detected among {cycleNodes.Count} task(s); cyclic tasks cannot be scheduled until the graph is repaired.");
        var deps = input.Dependencies
            .Where(d => tasksById.ContainsKey(d.TaskId) && tasksById.ContainsKey(d.DependsOnTaskId))
            .GroupBy(d => d.TaskId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.DependsOnTaskId).Distinct().ToList());
        var successors = input.Dependencies
            .Where(d => tasksById.ContainsKey(d.TaskId) && tasksById.ContainsKey(d.DependsOnTaskId))
            .GroupBy(d => d.DependsOnTaskId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.TaskId).Distinct().ToList());

        var allocations = new List<OptimizationAllocationView>();
        var unscheduled = new List<OptimizationUnscheduledView>();
        var placed = new HashSet<Guid>();
        var failed = new HashSet<Guid>();
        var earliestFailureCode = new Dictionary<Guid, string>();

        void Fail(PlanningTask task, string code, string detail, Guid? related = null)
        {
            if (failed.Add(task.TaskId))
            {
                unscheduled.Add(new OptimizationUnscheduledView(
                    task.TaskId, task.CaseId, task.CaseNumber, task.Title, code, detail,
                    task.DueAtUtc, related));
            }
        }

        var availability = BuildAvailabilityIndex(input, Warn);
        var workcells = input.Workcells.Where(w => w.IsActive).ToDictionary(w => w.WorkcellId);
        var equipmentById = input.Equipment.ToDictionary(e => e.EquipmentId);
        var techById = input.Technicians.ToDictionary(t => t.MembershipId);
        var materialsById = input.Materials.ToDictionary(m => m.ItemId);
        var materialUsed = new Dictionary<Guid, decimal>();
        var workcellBookings = new Dictionary<Guid, List<CalendarSegment>>();
        var techBookings = new Dictionary<Guid, List<CalendarSegment>>();
        var equipmentBookings = new Dictionary<Guid, List<CalendarSegment>>();
        var workcellLoad = new Dictionary<Guid, int>();
        var techLoad = new Dictionary<Guid, int>();
        var placedEnds = new Dictionary<Guid, DateTimeOffset>();

        // Hard-blocked tasks and cyclic tasks are reported immediately with explanations.
        foreach (var task in taskList.OrderBy(t => t.TaskId))
        {
            if (cycleNodes.Contains(task.TaskId))
            {
                Fail(task, "dependency-cycle",
                    "A dependency cycle prevents ordering this task; resolve the task dependency graph before scheduling.");
                continue;
            }
            if (!string.IsNullOrWhiteSpace(task.BlockedCode))
            {
                Fail(task, task.BlockedCode!,
                    string.IsNullOrWhiteSpace(task.BlockedDetail) ? DescribeBlock(task.BlockedCode!) : task.BlockedDetail!);
            }
        }

        var remaining = taskList
            .Where(t => !failed.Contains(t.TaskId))
            .ToDictionary(t => t.TaskId);

        // Cascade dependencies of already-failed tasks.
        bool CascadeFailures()
        {
            var progressed = false;
            foreach (var task in remaining.Values.OrderBy(t => t.TaskId).ToList())
            {
                foreach (var pred in deps.GetValueOrDefault(task.TaskId, []))
                {
                    if (!failed.Contains(pred)) continue;
                    var predTask = tasksById[pred];
                    var code = earliestFailureCode.TryGetValue(pred, out var c) ? c : "unscheduled";
                    Fail(task, "dependency-blocked",
                        $"Required predecessor '{predTask.Title}' could not be scheduled ({code}).");
                    remaining.Remove(task.TaskId);
                    earliestFailureCode[task.TaskId] = "dependency-blocked";
                    progressed = true;
                    break;
                }
            }
            return progressed;
        }
        while (CascadeFailures()) { }

        var guard = 0;
        while (remaining.Count > 0 && guard++ <= MaxTasks * 4)
        {
            ct.ThrowIfCancellationRequested();
            var ready = remaining.Values
                .Where(t => deps.GetValueOrDefault(t.TaskId, []).All(pred => placed.Contains(pred)))
                .ToList();
            if (ready.Count == 0)
            {
                // Any remaining task depends on an unplaced predecessor.
                foreach (var task in remaining.Values.OrderBy(t => t.TaskId).ToList())
                {
                    var missingPred = deps.GetValueOrDefault(task.TaskId, [])
                        .FirstOrDefault(p => !placed.Contains(p));
                    Fail(task, "dependency-blocked",
                        missingPred != Guid.Empty
                            ? $"Required predecessor '{tasksById[missingPred].Title}' is not scheduled."
                            : "A dependency cycle prevents ordering this task.");
                    remaining.Remove(task.TaskId);
                }
                break;
            }

            var next = OrderReady(ready, input).First();
            var placement = TryPlaceTask(next, input, availability, workcells, equipmentById, techById,
                materialsById, materialUsed, workcellBookings, techBookings, equipmentBookings,
                workcellLoad, techLoad, placedEnds, deps, tasksById, out var failureCode, out var failureDetail,
                out var failureRelated);
            if (placement is null)
            {
                Fail(next, failureCode ?? "no-capacity", failureDetail ?? "No feasible resource/time slot was found.",
                    failureRelated);
                earliestFailureCode[next.TaskId] = failureCode ?? "no-capacity";
                remaining.Remove(next.TaskId);
                while (CascadeFailures()) { }
                continue;
            }

            allocations.Add(placement);
            placed.Add(next.TaskId);
            placedEnds[next.TaskId] = placement.EndUtc;
            remaining.Remove(next.TaskId);
            workcellBookings.TryAdd(placement.WorkcellId, []);
            workcellBookings[placement.WorkcellId].Add(new CalendarSegment(placement.StartUtc, placement.EndUtc));
            if (placement.TechnicianMembershipId is { } techId)
            {
                techBookings.TryAdd(techId, []);
                techBookings[techId].Add(new CalendarSegment(placement.StartUtc, placement.EndUtc));
                techLoad[techId] = techLoad.GetValueOrDefault(techId) + placement.Minutes;
            }
            if (placement.EquipmentId is { } equipId)
            {
                equipmentBookings.TryAdd(equipId, []);
                equipmentBookings[equipId].Add(new CalendarSegment(placement.StartUtc, placement.EndUtc));
            }
            workcellLoad[placement.WorkcellId] = workcellLoad.GetValueOrDefault(placement.WorkcellId) + placement.Minutes;
            foreach (var m in next.Materials)
                materialUsed[m.ItemId] = materialUsed.GetValueOrDefault(m.ItemId) + m.Quantity;
        }

        allocations = allocations
            .OrderBy(a => a.StartUtc).ThenBy(a => a.EndUtc)
            .ThenBy(a => a.WorkcellName, StringComparer.Ordinal)
            .ThenBy(a => a.TaskId)
            .ToList();
        unscheduled = unscheduled
            .OrderByDescending(u => u.DueAtUtc ?? DateTimeOffset.MaxValue)
            .ThenBy(u => u.CaseNumber, StringComparer.Ordinal)
            .ThenBy(u => u.TaskTitle, StringComparer.Ordinal)
            .ThenBy(u => u.TaskId)
            .ToList();
        var metrics = ComputeMetrics(input, allocations, unscheduled, workcellLoad, techLoad, taskList.Count);
        var workload = BuildWorkloadRows(input, allocations);
        var capacity = BuildCapacityRows(input, availability, allocations);
        var status = allocations.Count == 0 && unscheduled.Count > 0
            ? "Infeasible"
            : unscheduled.Count > 0 && allocations.Count > 0
                ? "PartiallyFeasible"
                : "Feasible";
        stopwatch.Stop();
        return new OptimizationResult(
            status, AlgorithmName, AlgorithmVersion, input.PriorityPolicy,
            input.HorizonStartUtc, input.HorizonEndUtc, allocations, unscheduled,
            warnings, PlanningHardConstraints.All, input.Weights, metrics, workload, capacity,
            (long)Math.Ceiling(stopwatch.Elapsed.TotalMilliseconds));
    }

    public static ResourceAvailabilityIndex BuildAvailabilityIndex(
        ProductionOptimizationInput input, Action<string>? warn = null)
    {
        return new ResourceAvailabilityIndex(input, warn);
    }

    private static IEnumerable<PlanningTask> OrderReady(
        IReadOnlyList<PlanningTask> ready, ProductionOptimizationInput input)
    {
        var list = ready.ToList();
        switch (input.PriorityPolicy)
        {
            case OptimizationPolicies.PriorityFirst:
                return list.OrderByDescending(t => t.TaskPriorityRank)
                    .ThenByDescending(t => t.CasePriorityRank)
                    .ThenBy(t => t.DueAtUtc ?? DateTimeOffset.MaxValue)
                    .ThenBy(t => t.CreatedAtUtc).ThenBy(t => t.TaskId);
            case OptimizationPolicies.Balanced:
                var start = input.HorizonStartUtc;
                return list.OrderBy(t => t.DueAtUtc is null
                        ? long.MaxValue
                        : (long)(t.DueAtUtc.Value - start).TotalMinutes
                          - Math.Max(1, t.PlannedMinutes ?? input.DefaultDurationMinutes))
                    .ThenByDescending(t => t.TaskPriorityRank)
                    .ThenByDescending(t => t.CasePriorityRank)
                    .ThenBy(t => t.CreatedAtUtc).ThenBy(t => t.TaskId);
            default:
                return list.OrderBy(t => t.DueAtUtc ?? DateTimeOffset.MaxValue)
                    .ThenByDescending(t => t.TaskPriorityRank)
                    .ThenByDescending(t => t.CasePriorityRank)
                    .ThenBy(t => t.CreatedAtUtc).ThenBy(t => t.TaskId);
        }
    }

    private static OptimizationAllocationView? TryPlaceTask(
        PlanningTask task, ProductionOptimizationInput input, ResourceAvailabilityIndex availability,
        IReadOnlyDictionary<Guid, PlanningWorkcell> workcells,
        IReadOnlyDictionary<Guid, PlanningEquipment> equipmentById,
        IReadOnlyDictionary<Guid, PlanningTechnician> techById,
        IReadOnlyDictionary<Guid, PlanningMaterialAvailability> materialsById,
        Dictionary<Guid, decimal> materialUsed,
        Dictionary<Guid, List<CalendarSegment>> workcellBookings,
        Dictionary<Guid, List<CalendarSegment>> techBookings,
        Dictionary<Guid, List<CalendarSegment>> equipmentBookings,
        Dictionary<Guid, int> workcellLoad, Dictionary<Guid, int> techLoad,
        IReadOnlyDictionary<Guid, DateTimeOffset> placedEnds, Dictionary<Guid, List<Guid>> deps,
        Dictionary<Guid, PlanningTask> tasksById,
        out string? failureCode, out string? failureDetail, out Guid? failureRelated)
    {
        failureCode = null; failureDetail = null; failureRelated = null;

        // Material availability (cumulative planned demand; never reserves stock).
        foreach (var group in task.Materials.GroupBy(m => m.ItemId))
        {
            var required = group.Sum(x => x.Quantity);
            if (!materialsById.TryGetValue(group.Key, out var avail))
            {
                failureCode = "material-unavailable";
                failureDetail = $"Required material item {group.Key} is not present in inventory.";
                failureRelated = group.Key;
                return null;
            }
            if (!avail.IsActive)
            {
                failureCode = "material-unavailable";
                failureDetail = $"Required material item '{avail.Name}' is not active.";
                failureRelated = avail.ItemId;
                return null;
            }
            if (!string.Equals(avail.Unit, group.First().Unit, StringComparison.OrdinalIgnoreCase))
            {
                failureCode = "material-unit-mismatch";
                failureDetail = $"Requirement unit '{group.First().Unit}' does not match inventory unit '{avail.Unit}' for '{avail.Name}'.";
                failureRelated = avail.ItemId;
                return null;
            }
            var remaining = avail.Available - materialUsed.GetValueOrDefault(avail.ItemId);
            if (remaining < required)
            {
                failureCode = "material-shortage";
                failureDetail = $"Material '{avail.Name}' has {Math.Max(0m, remaining):0.####} {avail.Unit} unreserved for planning; {required:0.####} required.";
                failureRelated = avail.ItemId;
                return null;
            }
        }

        PlanningEquipment? equipment = null;
        if (task.RequiredEquipmentId is { } eqId)
        {
            failureRelated = eqId;
            if (!equipmentById.TryGetValue(eqId, out equipment) || !equipment.Available)
            {
                failureCode = "equipment-unavailable";
                failureDetail = equipment is null
                    ? "Required equipment does not exist in this organization."
                    : !string.IsNullOrWhiteSpace(equipment.UnavailableDetail)
                        ? $"Required equipment '{equipment.Name}' is unavailable: {equipment.UnavailableDetail}"
                        : $"Required equipment '{equipment.Name}' is unavailable ({equipment.AvailabilityState}).";
                return null;
            }
        }

        var eligibleCells = workcells.Values
            .Where(c => task.RequiredWorkcellId is null || c.WorkcellId == task.RequiredWorkcellId.Value)
            .Where(c => string.IsNullOrWhiteSpace(task.RequiredWorkcellCategory)
                || string.Equals(c.Category, task.RequiredWorkcellCategory, StringComparison.OrdinalIgnoreCase))
            .Where(c => equipment is null || equipment.WorkcellIds.Contains(c.WorkcellId))
            .OrderBy(c => workcellLoad.GetValueOrDefault(c.WorkcellId))
            .ThenBy(c => c.Name, StringComparer.Ordinal)
            .ThenBy(c => c.WorkcellId)
            .ToList();
        if (eligibleCells.Count == 0)
        {
            failureCode = "no-eligible-workcell";
            failureDetail = equipment is not null
                ? $"Required equipment '{equipment.Name}' is not linked to any active eligible workcell."
                : "No active workcell matches the task's workcell requirements.";
            failureRelated = task.RequiredWorkcellId ?? task.RequiredEquipmentId;
            return null;
        }

        var predEnds = deps.GetValueOrDefault(task.TaskId, [])
            .Where(placedEnds.ContainsKey)
            .Select(p => placedEnds[p])
            .DefaultIfEmpty(input.HorizonStartUtc)
            .Max();
        var earliest = predEnds > input.HorizonStartUtc ? predEnds : input.HorizonStartUtc;
        if (earliest >= input.HorizonEndUtc)
        {
            failureCode = "horizon-exceeded";
            failureDetail = "All required predecessors finish at or after the planning horizon end.";
            return null;
        }

        var requiresTech = task.RequiresTechnician || task.RequiredSkillId.HasValue;
        var includeBreaks = !task.CanInterrupt;
        var totalMinutes = EffectiveSetup(task) + EffectiveProcessing(task, input) + EffectiveCleanup(task);
        var processing = EffectiveProcessing(task, input);
        var setup = EffectiveSetup(task);
        var cleanup = EffectiveCleanup(task);

        OptimizationAllocationView? best = null;
        string? lastFailureCode = null;
        string? lastFailureDetail = null;
        bool anyQualifiedTech = false;
        bool anyEligibleCombo = false;
        foreach (var cell in eligibleCells)
        {
            List<PlanningTechnician?> techs;
            if (requiresTech)
            {
                var eligible = techById.Values
                    .Where(t => t.IsActive)
                    .Where(t => cell.BranchId is null || t.BranchId is null || t.BranchId == cell.BranchId)
                    .Where(t => task.RequiredSkillId is null || t.SkillIds.Contains(task.RequiredSkillId.Value))
                    .ToList();
                if (task.RequiredSkillId is not null && eligible.Count > 0) anyQualifiedTech = true;
                if (eligible.Count == 0) continue;
                anyQualifiedTech = true;
                var ordered = eligible
                    .OrderByDescending(t => input.Weights.Disruption > 0
                        && task.PreferredTechnicianMembershipId == t.MembershipId)
                    .ThenBy(t => techLoad.GetValueOrDefault(t.MembershipId))
                    .ThenBy(t => t.DisplayName, StringComparer.Ordinal)
                    .ThenBy(t => t.MembershipId)
                    .Cast<PlanningTechnician?>()
                    .ToList();
                techs = ordered;
            }
            else techs = [null];
            anyEligibleCombo = true;

            var cellSegments = availability.WorkcellSegments(cell.WorkcellId, includeBreaks);
            if (cellSegments.Count == 0)
            {
                lastFailureCode = "no-capacity";
                lastFailureDetail = $"Workcell '{cell.Name}' has no working time in the planning horizon.";
                continue;
            }
            foreach (var tech in techs)
            {
                var lists = new List<IReadOnlyList<CalendarSegment>> { cellSegments };
                if (tech is not null)
                {
                    var segs = availability.TechnicianSegments(tech.MembershipId, includeBreaks);
                    lists.Add(segs);
                    if (segs.Count == 0)
                    {
                        lastFailureCode = "technician-unavailable";
                        lastFailureDetail = $"Technician '{tech.DisplayName}' has no working availability in the planning horizon.";
                        continue;
                    }
                    var booked = techBookings.GetValueOrDefault(tech.MembershipId) ?? [];
                    lists[^1] = ProductionCalendarMath.Subtract(segs, booked);
                }
                if (equipment is not null)
                {
                    var eqSegs = availability.EquipmentSegments(equipment.EquipmentId, includeBreaks);
                    if (eqSegs.Count == 0)
                    {
                        lastFailureCode = "equipment-unavailable";
                        lastFailureDetail = $"Equipment '{equipment.Name}' has no working availability in the planning horizon.";
                        failureRelated = equipment.EquipmentId;
                        continue;
                    }
                    lists.Add(ProductionCalendarMath.Subtract(eqSegs,
                        equipmentBookings.GetValueOrDefault(equipment.EquipmentId) ?? []));
                }
                // Workcell capacity: subtract intervals where existing bookings already fill capacity.
                var full = CapacityFullIntervals(
                    workcellBookings.GetValueOrDefault(cell.WorkcellId) ?? [], Math.Max(1, cell.Capacity));
                lists[0] = ProductionCalendarMath.Subtract(cellSegments, full);
                var intersecting = ProductionCalendarMath.Intersect(lists.ToArray());
                var slot = ProductionCalendarMath.FindSlot(intersecting, totalMinutes, earliest);
                if (slot is null)
                {
                    if (lastFailureCode is null)
                    {
                        lastFailureCode = "no-capacity";
                        lastFailureDetail = $"No {totalMinutes}-minute working slot is available on '{cell.Name}'"
                            + (tech is not null ? $" with technician '{tech.DisplayName}'" : "")
                            + (equipment is not null ? $" and equipment '{equipment.Name}'" : "")
                            + " inside the planning horizon.";
                    }
                    continue;
                }
                var (start, end) = slot.Value;
                if (tech is not null)
                {
                    var qualificationIssues = ValidateTechnicianQualificationIssues(
                        task, cell, equipment?.EquipmentId, tech, input, start, end);
                    if (qualificationIssues.Count > 0)
                    {
                        lastFailureCode = "no-qualified-technician";
                        lastFailureDetail = $"Technician '{tech.DisplayName}' is not eligible for task '{task.Title}': "
                            + string.Join(" ", qualificationIssues.Take(3));
                        failureRelated = task.RequiredSkillId ?? task.RequiredEquipmentId;
                        continue;
                    }
                }
                var lateness = task.DueAtUtc is { } due && end > due
                    ? (int)Math.Ceiling((end - due).TotalMinutes) : 0;
                var orderedPredecessors = deps.GetValueOrDefault(task.TaskId, [])
                    .Where(tasksById.ContainsKey)
                    .OrderBy(id => tasksById[id].Title, StringComparer.Ordinal)
                    .ToList();
                var explanation = BuildExplanation(task, cell, tech, equipment, start, end,
                    orderedPredecessors.Select(id => tasksById[id].Title).ToList(), setup, processing, cleanup, input);
                var candidate = new OptimizationAllocationView(
                    task.TaskId, task.CaseId, task.CaseNumber, task.Title, task.Kind,
                    task.TaskPriority, task.OperationKey, task.OperationName,
                    cell.WorkcellId, cell.Name,
                    tech?.MembershipId, tech?.DisplayName,
                    equipment?.EquipmentId, equipment?.Name,
                    start, end, setup, processing, cleanup, totalMinutes,
                    task.DueAtUtc, lateness,
                    task.OperationKey is not null ? "routing" : task.PlannedMinutes.HasValue ? "planning-detail" : "assumption",
                    false, false, null, explanation);
                if (best is null || BetterCandidate(candidate, best, task, workcellLoad, techLoad))
                    best = candidate;
            }
        }

        if (best is not null) return best;

        if (!anyEligibleCombo)
        {
            if (requiresTech && task.RequiredSkillId is not null && !anyQualifiedTech)
            {
                failureCode = "no-qualified-technician";
                failureDetail = "No active technician in the eligible branch scope holds the required skill.";
                failureRelated = task.RequiredSkillId;
            }
            else if (requiresTech)
            {
                failureCode = "no-qualified-technician";
                failureDetail = "No active technician is available in the eligible branch scope for this task.";
            }
            else
            {
                failureCode = "no-capacity";
                failureDetail = "No eligible resource combination could be evaluated.";
            }
        }
        else
        {
            failureCode = lastFailureCode ?? "no-capacity";
            failureDetail = lastFailureDetail ?? "No feasible resource/time slot was found inside the planning horizon.";
        }
        return null;
    }

    private static bool BetterCandidate(
        OptimizationAllocationView candidate, OptimizationAllocationView current,
        PlanningTask task, Dictionary<Guid, int> workcellLoad, Dictionary<Guid, int> techLoad)
    {
        if (candidate.EndUtc != current.EndUtc) return candidate.EndUtc < current.EndUtc;
        var candPref = task.PreferredTechnicianMembershipId.HasValue
            && candidate.TechnicianMembershipId == task.PreferredTechnicianMembershipId.Value;
        var currPref = task.PreferredTechnicianMembershipId.HasValue
            && current.TechnicianMembershipId == task.PreferredTechnicianMembershipId.Value;
        if (candPref != currPref) return candPref;
        var cLoad = workcellLoad.GetValueOrDefault(candidate.WorkcellId);
        var oLoad = workcellLoad.GetValueOrDefault(current.WorkcellId);
        if (cLoad != oLoad) return cLoad < oLoad;
        var cTech = candidate.TechnicianMembershipId is { } ct ? techLoad.GetValueOrDefault(ct) : 0;
        var oTech = current.TechnicianMembershipId is { } ot ? techLoad.GetValueOrDefault(ot) : 0;
        if (cTech != oTech) return cTech < oTech;
        var cmp = string.CompareOrdinal(candidate.WorkcellName, current.WorkcellName);
        if (cmp != 0) return cmp < 0;
        return candidate.WorkcellId.CompareTo(current.WorkcellId) < 0;
    }

    private static List<CalendarSegment> CapacityFullIntervals(List<CalendarSegment> bookings, int capacity)
    {
        if (bookings.Count == 0) return [];
        var points = new List<(DateTimeOffset Time, int Delta)>();
        foreach (var b in bookings)
        {
            points.Add((b.StartUtc, 1));
            points.Add((b.EndUtc, -1));
        }
        points.Sort((a, b) =>
        {
            var c = a.Time.CompareTo(b.Time);
            return c != 0 ? c : a.Delta.CompareTo(b.Delta); // end (-1) before start (+1)
        });
        var full = new List<CalendarSegment>();
        var count = 0;
        var i = 0;
        DateTimeOffset? intervalStart = null;
        while (i < points.Count)
        {
            var t = points[i].Time;
            if (count >= capacity && intervalStart is { } s && t > s)
                full.Add(new CalendarSegment(s, t));
            if (count >= capacity) intervalStart = null;
            while (i < points.Count && points[i].Time == t) { count += points[i].Delta; i++; }
            if (count >= capacity) intervalStart = t;
        }
        return full;
    }

    public static int EffectiveProcessing(PlanningTask task, ProductionOptimizationInput input) =>
        Math.Max(1, task.PlannedMinutes ?? input.DefaultDurationMinutes);

    public static int EffectiveSetup(PlanningTask task) => Math.Max(0, task.SetupMinutes);

    public static int EffectiveCleanup(PlanningTask task) => Math.Max(0, task.CleanupMinutes);

    private static string BuildExplanation(
        PlanningTask task, PlanningWorkcell cell, PlanningTechnician? tech,
        PlanningEquipment? equipment, DateTimeOffset start, DateTimeOffset end,
        IReadOnlyList<string> predecessorTitles, int setup, int processing, int cleanup,
        ProductionOptimizationInput? input = null)
    {
        var parts = new List<string>
        {
            $"Scheduled in '{cell.Name}' from {start:O} to {end:O} ({setup}m setup + {processing}m processing + {cleanup}m cleanup).",
        };
        if (predecessorTitles.Count > 0)
            parts.Add("Finish-to-start prerequisites completed: " + string.Join(", ", predecessorTitles) + ".");
        if (tech is not null)
            parts.Add(task.RequiredSkillId.HasValue
                ? $"Technician '{tech.DisplayName}' holds the currently verified required skill and is available."
                : $"Technician '{tech.DisplayName}' is available.");
        else if (task.RequiresTechnician)
            parts.Add("No technician was required by the task metadata.");
        else
            parts.Add("Technician assignment not required.");
        if (tech is not null && ((input?.QualificationRequirements?.Count ?? 0) > 0 || tech.Certifications is { Count: > 0 }))
            parts.Add("Verified proficiency levels, certification validity, equipment authorizations and work-center assignment were checked against the planning snapshot.");
        if (equipment is not null)
            parts.Add($"Required equipment '{equipment.Name}' is available and linked to the workcell.");
        if (task.Materials.Count > 0)
            parts.Add("Cumulative planned material demand is covered by available inventory without reservation.");
        parts.Add(task.CanInterrupt
            ? "Interruption is allowed; breaks were not treated as hard stops."
            : "Task fits a single continuous working segment without crossing a break.");
        return string.Join(" ", parts);
    }

    private static string DescribeBlock(string code) => code switch
    {
        "quality-hold" => "A mandatory quality hold is active on this task or its case.",
        "task-blocked" => "The production task is recorded as blocked; resolve the blocker first.",
        "dependency-unmet" => "A required predecessor task is not completed.",
        "dependency-cycle" => "A dependency cycle prevents ordering this task.",
        _ => $"Hard constraint '{code}' prevents scheduling this task.",
    };

    private static HashSet<Guid> FindCycleNodes(
        IReadOnlyList<PlanningTask> tasks, IReadOnlyList<PlanningDependency> dependencies)
    {
        var ids = tasks.Select(t => t.TaskId).ToHashSet();
        var adj = new Dictionary<Guid, List<Guid>>();
        var indegree = ids.ToDictionary(id => id, _ => 0);
        foreach (var d in dependencies)
        {
            if (!ids.Contains(d.TaskId) || !ids.Contains(d.DependsOnTaskId)) continue;
            adj.TryAdd(d.DependsOnTaskId, []);
            adj[d.DependsOnTaskId].Add(d.TaskId);
            indegree[d.TaskId]++;
        }
        var queue = new Queue<Guid>(ids.Where(id => indegree[id] == 0).OrderBy(id => id));
        var processed = new HashSet<Guid>();
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            processed.Add(id);
            foreach (var next in adj.GetValueOrDefault(id) ?? [])
            {
                if (--indegree[next] == 0) queue.Enqueue(next);
            }
        }
        return ids.Where(id => !processed.Contains(id)).ToHashSet();
    }

    private static OptimizationObjectiveMetrics ComputeMetrics(
        ProductionOptimizationInput input, IReadOnlyList<OptimizationAllocationView> allocations,
        IReadOnlyList<OptimizationUnscheduledView> unscheduled,
        Dictionary<Guid, int> workcellLoad, Dictionary<Guid, int> techLoad, int taskCount)
    {
        var late = allocations.Where(a => a.LatenessMinutes > 0).ToList();
        var maxLate = allocations.Count == 0 ? 0 : allocations.Max(a => a.LatenessMinutes);
        var makespan = allocations.Count == 0 ? 0
            : (int)Math.Round((allocations.Max(a => a.EndUtc) - allocations.Min(a => a.StartUtc)).TotalMinutes);
        var setup = allocations.Sum(a => a.SetupMinutes);
        var processing = allocations.Sum(a => a.ProcessingMinutes);
        var cleanup = allocations.Sum(a => a.CleanupMinutes);
        var activeTechLoads = input.Technicians.Where(t => t.IsActive)
            .Select(t => techLoad.GetValueOrDefault(t.MembershipId)).ToList();
        var spread = activeTechLoads.Count == 0 ? 0 : activeTechLoads.Max() - activeTechLoads.Min();
        var disruption = allocations.Count(a =>
        {
            var task = input.Tasks.FirstOrDefault(t => t.TaskId == a.TaskId);
            return task?.PreferredTechnicianMembershipId is { } pref
                && a.TechnicianMembershipId is { } actual && actual != pref;
        });
        var w = input.Weights;
        var cost = (long)w.Lateness * late.Count
            + (long)w.MaxLateness * maxLate
            + (long)w.CompletionTime * makespan
            + (long)w.WorkloadBalance * spread
            + (long)w.Disruption * disruption;
        return new OptimizationObjectiveMetrics(
            late.Count, late.Sum(a => a.LatenessMinutes), maxLate, Math.Max(0, makespan),
            allocations.Sum(a => a.Minutes), setup, processing, cleanup, Math.Max(0, spread),
            disruption, cost, OptimalityNote);
    }

    private static IReadOnlyList<OptimizationWorkloadRow> BuildWorkloadRows(
        ProductionOptimizationInput input, IReadOnlyList<OptimizationAllocationView> allocations)
    {
        var rows = new List<OptimizationWorkloadRow>();
        foreach (var cell in input.Workcells.Where(w => w.IsActive).OrderBy(w => w.Name, StringComparer.Ordinal))
        {
            var mine = allocations.Where(a => a.WorkcellId == cell.WorkcellId).ToList();
            rows.Add(new OptimizationWorkloadRow("Workcell", cell.WorkcellId, cell.Name,
                mine.Sum(a => a.Minutes), mine.Count));
        }
        foreach (var tech in input.Technicians.Where(t => t.IsActive).OrderBy(t => t.DisplayName, StringComparer.Ordinal))
        {
            var mine = allocations.Where(a => a.TechnicianMembershipId == tech.MembershipId).ToList();
            rows.Add(new OptimizationWorkloadRow("Technician", tech.MembershipId, tech.DisplayName,
                mine.Sum(a => a.Minutes), mine.Count));
        }
        return rows;
    }

    public static IReadOnlyList<OptimizationCapacityRow> BuildCapacityRows(
        ProductionOptimizationInput input, ResourceAvailabilityIndex availability,
        IReadOnlyList<OptimizationAllocationView> allocations)
    {
        var rows = new List<OptimizationCapacityRow>();
        foreach (var cell in input.Workcells.Where(w => w.IsActive).OrderBy(w => w.Name, StringComparer.Ordinal))
        {
            var segments = availability.WorkcellSegments(cell.WorkcellId, includeBreaks: true);
            var perSlot = ProductionCalendarMath.AvailableMinutes(segments);
            var capacity = Math.Max(1, cell.Capacity);
            var available = perSlot * capacity;
            var mine = allocations.Where(a => a.WorkcellId == cell.WorkcellId).ToList();
            var planned = mine.Sum(a => a.Minutes);
            var reserved = mine.Where(a => a.Locked).Sum(a => a.Minutes);
            var remaining = Math.Max(0, available - planned);
            var overloaded = Math.Max(0, planned - available);
            double? pct = available > 0 ? Math.Round(100.0 * planned / available, 1) : null;
            rows.Add(new OptimizationCapacityRow(cell.WorkcellId, cell.Name, capacity,
                available, planned, reserved, 0, remaining, overloaded, pct));
        }
        return rows;
    }

    /// <summary>Re-validates one allocation against a snapshot and all other
    /// allocations. Used before publishing and for manual proposal moves.</summary>
    public static IReadOnlyList<string> ValidateAllocationPlacement(
        ProductionOptimizationInput input, IReadOnlyList<OptimizationAllocationView> allAllocations,
        OptimizationAllocationView candidate, DateTimeOffset now)
    {
        var issues = new List<string>();
        var task = input.Tasks.FirstOrDefault(t => t.TaskId == candidate.TaskId);
        if (task is null) { issues.Add("Task is no longer part of the optimization snapshot."); return issues; }
        if (!string.IsNullOrWhiteSpace(task.BlockedCode)) issues.Add($"Task is hard-blocked ({task.BlockedCode}).");
        if (candidate.EndUtc <= candidate.StartUtc) issues.Add("Allocation end must be after start.");
        if (candidate.Minutes != candidate.SetupMinutes + candidate.ProcessingMinutes + candidate.CleanupMinutes)
            issues.Add("Allocation minutes must equal setup + processing + cleanup.");
        if (candidate.StartUtc < now) issues.Add("Allocation cannot start in the past.");
        if (candidate.StartUtc < input.HorizonStartUtc || candidate.EndUtc > input.HorizonEndUtc)
            issues.Add("Allocation must stay inside the planning horizon.");
        var cell = input.Workcells.FirstOrDefault(w => w.WorkcellId == candidate.WorkcellId && w.IsActive);
        if (cell is null) { issues.Add("Selected workcell is not active in the snapshot scope."); return issues; }
        if (task.RequiredWorkcellId.HasValue && task.RequiredWorkcellId != cell.WorkcellId)
            issues.Add("Selected workcell does not match the task requirement.");
        if (!string.IsNullOrWhiteSpace(task.RequiredWorkcellCategory)
            && !string.Equals(cell.Category, task.RequiredWorkcellCategory, StringComparison.OrdinalIgnoreCase))
            issues.Add("Selected workcell category does not match the task requirement.");
        var includeBreaks = !task.CanInterrupt;
        var availability = BuildAvailabilityIndex(input);
        bool Covers(IReadOnlyList<CalendarSegment> segs) =>
            segs.Any(s => s.StartUtc <= candidate.StartUtc && s.EndUtc >= candidate.EndUtc);
        if (!Covers(availability.WorkcellSegments(cell.WorkcellId, includeBreaks)))
            issues.Add("Allocation is outside the workcell operating calendar or a resource unavailability window.");

        var requiresTech = task.RequiresTechnician || task.RequiredSkillId.HasValue;
        PlanningTechnician? tech = null;
        if (candidate.TechnicianMembershipId is { } techId)
        {
            tech = input.Technicians.FirstOrDefault(t => t.MembershipId == techId);
            if (tech is null || !tech.IsActive) issues.Add("Assigned technician is not active in the snapshot scope.");
            else
            {
                if (task.RequiredSkillId.HasValue && !tech.SkillIds.Contains(task.RequiredSkillId.Value))
                    issues.Add("Assigned technician does not hold the currently verified required skill.");
                else
                {
                    var qualificationIssues = ValidateTechnicianQualificationIssues(
                        task, cell, candidate.EquipmentId, tech, input, candidate.StartUtc, candidate.EndUtc);
                    foreach (var q in qualificationIssues) issues.Add(q);
                }
                if (cell.BranchId is not null && tech.BranchId is not null && tech.BranchId != cell.BranchId)
                    issues.Add("Assigned technician belongs to a different branch.");
                if (!Covers(availability.TechnicianSegments(tech.MembershipId, includeBreaks)))
                    issues.Add("Allocation is outside the technician calendar or falls in an approved absence/unavailability.");
            }
        }
        else if (requiresTech) issues.Add("A qualified available technician is mandatory for this task.");

        if (candidate.EquipmentId is { } eqId)
        {
            var eq = input.Equipment.FirstOrDefault(e => e.EquipmentId == eqId);
            if (eq is null || !eq.Available)
                issues.Add("Required equipment is unavailable.");
            else
            {
                if (!eq.WorkcellIds.Contains(cell.WorkcellId))
                    issues.Add("Required equipment is not linked to the selected workcell.");
                if (!Covers(availability.EquipmentSegments(eq.EquipmentId, includeBreaks)))
                    issues.Add("Allocation is outside equipment availability/calendar.");
            }
        }
        if (task.RequiredEquipmentId.HasValue && candidate.EquipmentId != task.RequiredEquipmentId)
            issues.Add("The task requires a specific equipment item that is not assigned.");

        var others = allAllocations.Where(a => a.TaskId != candidate.TaskId).ToList();
        var candidateSeg = new CalendarSegment(candidate.StartUtc, candidate.EndUtc);
        // Workcell capacity over the candidate interval.
        if (cell.Capacity > 0)
        {
            var points = new List<(DateTimeOffset Time, int Delta)> { (candidate.StartUtc, 1), (candidate.EndUtc, -1) };
            foreach (var o in others.Where(o => o.WorkcellId == cell.WorkcellId
                         && o.StartUtc < candidate.EndUtc && candidate.StartUtc < o.EndUtc))
            {
                points.Add((o.StartUtc, 1));
                points.Add((o.EndUtc, -1));
            }
            points.Sort((a, b) => a.Time != b.Time ? a.Time.CompareTo(b.Time) : a.Delta.CompareTo(b.Delta));
            var count = 0;
            var over = false;
            foreach (var g in points.GroupBy(p => p.Time).OrderBy(g => g.Key))
            {
                count += g.Sum(x => x.Delta);
                if (count > cell.Capacity) { over = true; break; }
            }
            if (over) issues.Add($"Workcell capacity ({cell.Capacity}) would be exceeded during this interval.");
        }
        if (candidate.TechnicianMembershipId is { } tid)
        {
            if (others.Any(o => o.TechnicianMembershipId == tid
                    && o.StartUtc < candidate.EndUtc && candidate.StartUtc < o.EndUtc))
                issues.Add("The technician is already assigned to an overlapping allocation.");
        }
        if (candidate.EquipmentId is { } eid)
        {
            if (others.Any(o => o.EquipmentId == eid
                    && o.StartUtc < candidate.EndUtc && candidate.StartUtc < o.EndUtc))
                issues.Add("The equipment is already booked for an overlapping allocation.");
        }
        foreach (var dep in input.Dependencies.Where(d => d.TaskId == candidate.TaskId))
        {
            var pred = others.FirstOrDefault(o => o.TaskId == dep.DependsOnTaskId);
            if (pred is null) issues.Add("A required predecessor is not scheduled.");
            else if (pred.EndUtc > candidate.StartUtc)
                issues.Add("The allocation starts before a predecessor allocation finishes.");
        }
        foreach (var succ in input.Dependencies.Where(d => d.DependsOnTaskId == candidate.TaskId))
        {
            var next = others.FirstOrDefault(o => o.TaskId == succ.TaskId);
            if (next is not null && next.StartUtc < candidate.EndUtc)
                issues.Add("A dependent task would start before this allocation finishes.");
        }
        // Material coverage across all scheduled allocations (candidate replaces its old row).
        var resulting = others.Select(o => input.Tasks.FirstOrDefault(t => t.TaskId == o.TaskId))
            .Where(t => t is not null).Select(t => t!).ToList();
        resulting.Add(task);
        foreach (var group in resulting.SelectMany(t => t.Materials).GroupBy(m => m.ItemId))
        {
            var avail = input.Materials.FirstOrDefault(m => m.ItemId == group.Key);
            if (avail is null || !avail.IsActive) { issues.Add("A required material item is unavailable."); continue; }
            if (group.Any(m => !string.Equals(m.Unit, avail.Unit, StringComparison.OrdinalIgnoreCase)))
                issues.Add($"Material unit mismatch for '{avail.Name}'.");
            else if (group.Sum(m => m.Quantity) > avail.Available)
                issues.Add($"Material '{avail.Name}' availability would be exceeded by the plan.");
        }
        return issues;
    }

    /// <summary>Recomputes lateness, objective metrics, workload and capacity
    /// after a validated manual adjustment. Never used to claim optimality.</summary>
    public static OptimizationResult Recalculate(
        ProductionOptimizationInput input, OptimizationResult result,
        IReadOnlyList<OptimizationAllocationView> allocations)
    {
        var adjusted = allocations.Select(a => a with
        {
            LatenessMinutes = a.DueAtUtc is { } due && a.EndUtc > due
                ? (int)Math.Ceiling((a.EndUtc - due).TotalMinutes)
                : 0
        }).OrderBy(a => a.StartUtc).ThenBy(a => a.EndUtc)
            .ThenBy(a => a.WorkcellName, StringComparer.Ordinal).ThenBy(a => a.TaskId).ToList();
        var workcellLoad = new Dictionary<Guid, int>();
        var techLoad = new Dictionary<Guid, int>();
        foreach (var a in adjusted)
        {
            workcellLoad[a.WorkcellId] = workcellLoad.GetValueOrDefault(a.WorkcellId) + a.Minutes;
            if (a.TechnicianMembershipId is { } tid)
                techLoad[tid] = techLoad.GetValueOrDefault(tid) + a.Minutes;
        }
        var metrics = ComputeMetrics(input, adjusted, result.Unscheduled, workcellLoad, techLoad, input.Tasks.Count);
        var workload = BuildWorkloadRows(input, adjusted);
        var availability = BuildAvailabilityIndex(input);
        var capacity = BuildCapacityRows(input, availability, adjusted);
        var status = adjusted.Count == 0 && result.Unscheduled.Count > 0
            ? "Infeasible"
            : result.Unscheduled.Count > 0
                ? "PartiallyFeasible"
                : "Feasible";
        return result with
        {
            Status = status,
            Allocations = adjusted,
            Metrics = metrics,
            Workload = workload,
            Capacity = capacity
        };
    }

    public static bool Overlaps(DateTimeOffset aStart, DateTimeOffset aEnd, DateTimeOffset bStart, DateTimeOffset bEnd) =>
        aStart < bEnd && bStart < aEnd;

    private static bool RequirementMatchesTask(
        PlanningQualificationRequirement req, PlanningTask task, PlanningWorkcell cell, Guid? equipmentId)
    {
        if (!string.IsNullOrWhiteSpace(req.OperationKey)
            && !string.Equals(req.OperationKey, task.OperationKey, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.IsNullOrWhiteSpace(req.OperationName)
            && !string.Equals(req.OperationName, task.OperationName, StringComparison.OrdinalIgnoreCase)) return false;
        if (req.WorkcellId.HasValue && req.WorkcellId.Value != cell.WorkcellId) return false;
        if (req.EquipmentId.HasValue && req.EquipmentId != equipmentId) return false;
        return true;
    }

    private static bool SkillSatisfies(
        PlanningTechnician tech, Guid skillId, int minLevel, IReadOnlyList<Guid>? equivalents,
        DateTimeOffset start, DateTimeOffset end)
    {
        minLevel = Math.Max(1, minLevel);
        if (tech.VerifiedSkills is { } verified)
        {
            var accepted = new HashSet<Guid> { skillId };
            if (equivalents is not null) foreach (var id in equivalents) accepted.Add(id);
            return verified.Any(s => accepted.Contains(s.SkillId)
                && (s.Status == "Verified" || s.Status == "ConditionallyQualified")
                && s.LevelOrdinal >= minLevel
                && (s.EffectiveFromUtc is null || s.EffectiveFromUtc <= start)
                && (s.ExpiresAtUtc is null || s.ExpiresAtUtc > end));
        }
        // Legacy/unit-test snapshots without detailed verified records: only level 1
        // holdings represented by SkillIds are accepted (strict Level>1 needs details).
        return minLevel <= 1 && tech.SkillIds.Contains(skillId);
    }

    /// <summary>Validates one technician against task skill + Module 06 operation
    /// requirements (verified proficiency, certification, equipment, workcenter)
    /// for the full allocation interval. Used by scheduling, manual moves and
    /// publication revalidation.</summary>
    public static IReadOnlyList<string> ValidateTechnicianQualificationIssues(
        PlanningTask task, PlanningWorkcell cell, Guid? equipmentId, PlanningTechnician tech,
        ProductionOptimizationInput input, DateTimeOffset start, DateTimeOffset end)
    {
        var issues = new List<string>();
        var endDate = DateOnly.FromDateTime(end.UtcDateTime);
        if (task.RequiredSkillId is { } requiredSkillId)
        {
            var ok = tech.VerifiedSkills is not null
                ? SkillSatisfies(tech, requiredSkillId, 1, null, start, end)
                : tech.SkillIds.Contains(requiredSkillId);
            if (!ok)
                issues.Add("Assigned technician does not hold a currently valid verified required skill.");
        }
        var requirements = input.QualificationRequirements;
        if (requirements is null || requirements.Count == 0) return issues;
        var requiredOperation = task.OperationName ?? task.OperationKey;
        foreach (var req in requirements.OrderBy(r => r.RequirementId))
        {
            if (!RequirementMatchesTask(req, task, cell, equipmentId)) continue;
            if (req.Skills.Count > 0)
            {
                var results = req.Skills.Select(s =>
                {
                    var min = Math.Max(1, Math.Max(req.MinLevelOrdinal ?? 1, s.MinLevelOrdinal));
                    return SkillSatisfies(tech, s.SkillId, min, s.EquivalentSkillIds, start, end);
                }).ToList();
                var passed = string.Equals(req.Mode, "Any", StringComparison.OrdinalIgnoreCase)
                    ? results.Any(x => x) : results.All(x => x);
                if (!passed)
                    issues.Add($"Requirement '{req.Name}' is not met: verified proficiency/certification is missing, insufficient or expires before the allocation ends (mode {req.Mode}).");
            }
            if (req.RequireCurrentCertification)
            {
                if (req.RequiredCertificationTypeId is not { } certTypeId)
                    issues.Add($"Requirement '{req.Name}' requires a certification type that is not configured.");
                else
                {
                    var certs = tech.Certifications ?? [];
                    var valid = certs.Any(c => c.CertificationTypeId == certTypeId
                        && (c.Status == "Verified" || c.Status == "ExpiringSoon")
                        && (c.ExpiryDate is null || c.ExpiryDate >= endDate));
                    if (!valid)
                        issues.Add($"Requirement '{req.Name}' needs a current valid certification (missing, expired, suspended or revoked).");
                }
            }
            if (req.RequireEquipmentAuthorization)
            {
                if (equipmentId is not { } eid)
                    issues.Add($"Requirement '{req.Name}' requires an equipment authorization but no equipment was selected.");
                else
                {
                    var auths = tech.EquipmentAuthorizations ?? [];
                    var valid = auths.Any(a => a.EquipmentId == eid
                        && (a.ValidUntilUtc is null || a.ValidUntilUtc > end)
                        && (string.IsNullOrWhiteSpace(requiredOperation)
                            || string.Equals(a.Operation, requiredOperation, StringComparison.OrdinalIgnoreCase)
                            || a.Operation is "*" or "Any"));
                    if (!valid)
                        issues.Add($"Requirement '{req.Name}' needs a valid equipment-specific authorization for the selected equipment.");
                }
            }
            if (req.RequireWorkcenterAssignment)
            {
                if (tech.EligibleWorkcellIds is null || !tech.EligibleWorkcellIds.Contains(cell.WorkcellId))
                    issues.Add($"Requirement '{req.Name}' requires the technician to be actively assigned to work center '{cell.Name}'.");
            }
        }
        return issues.Distinct(StringComparer.Ordinal).ToList();
    }
}

public sealed class ResourceAvailabilityIndex
{
    private readonly IReadOnlyDictionary<Guid, List<CalendarSegment>> _workcellWithBreaks;
    private readonly IReadOnlyDictionary<Guid, List<CalendarSegment>> _workcellWithoutBreaks;
    private readonly IReadOnlyDictionary<Guid, List<CalendarSegment>> _techWithBreaks;
    private readonly IReadOnlyDictionary<Guid, List<CalendarSegment>> _techWithoutBreaks;
    private readonly IReadOnlyDictionary<Guid, List<CalendarSegment>> _equipWithBreaks;
    private readonly IReadOnlyDictionary<Guid, List<CalendarSegment>> _equipWithoutBreaks;

    public IReadOnlyList<CalendarSegment> WorkcellSegments(Guid id, bool includeBreaks) =>
        (includeBreaks ? _workcellWithBreaks : _workcellWithoutBreaks).GetValueOrDefault(id) ?? [];
    public IReadOnlyList<CalendarSegment> TechnicianSegments(Guid id, bool includeBreaks) =>
        (includeBreaks ? _techWithBreaks : _techWithoutBreaks).GetValueOrDefault(id) ?? [];
    public IReadOnlyList<CalendarSegment> EquipmentSegments(Guid id, bool includeBreaks) =>
        (includeBreaks ? _equipWithBreaks : _equipWithoutBreaks).GetValueOrDefault(id) ?? [];

    public ResourceAvailabilityIndex(ProductionOptimizationInput input, Action<string>? warn)
    {
        var warned = new HashSet<string>(StringComparer.Ordinal);
        void W(string m) { if (warned.Add(m)) warn?.Invoke(m); }
        var orgCalendar = ProductionCalendarMath.ResolveCalendar(input.Calendars,
            CalendarScopeKinds.Organization, null, input.BranchId);
        List<CalendarSegment> Build(string label, Guid scopeId, string scopeKind, IReadOnlyList<PlanningInterval> blocks,
            bool includeBreaks)
        {
            var cal = ProductionCalendarMath.ResolveCalendar(input.Calendars, scopeKind, scopeId, input.BranchId)
                ?? orgCalendar;
            var (segs, warns) = ProductionCalendarMath.BuildSegments(cal,
                input.HorizonStartUtc, input.HorizonEndUtc, includeBreaks, label);
            foreach (var w in warns) W(w);
            if (blocks.Count > 0)
                segs = ProductionCalendarMath.Subtract(segs,
                    blocks.Select(b => new CalendarSegment(b.StartUtc, b.EndUtc)));
            return segs;
        }
        _workcellWithBreaks = input.Workcells.ToDictionary(w => w.WorkcellId,
            w => Build($"Workcell '{w.Name}'", w.WorkcellId, CalendarScopeKinds.Workcell, w.Unavailable, true));
        _workcellWithoutBreaks = input.Workcells.ToDictionary(w => w.WorkcellId,
            w => Build($"Workcell '{w.Name}'", w.WorkcellId, CalendarScopeKinds.Workcell, w.Unavailable, false));
        _techWithBreaks = input.Technicians.ToDictionary(t => t.MembershipId,
            t => Build($"Technician '{t.DisplayName}'", t.MembershipId, CalendarScopeKinds.Membership, t.Unavailable, true));
        _techWithoutBreaks = input.Technicians.ToDictionary(t => t.MembershipId,
            t => Build($"Technician '{t.DisplayName}'", t.MembershipId, CalendarScopeKinds.Membership, t.Unavailable, false));
        _equipWithBreaks = input.Equipment.ToDictionary(e => e.EquipmentId,
            e => Build($"Equipment '{e.Name}'", e.EquipmentId, CalendarScopeKinds.Equipment, e.Unavailable, true));
        _equipWithoutBreaks = input.Equipment.ToDictionary(e => e.EquipmentId,
            e => Build($"Equipment '{e.Name}'", e.EquipmentId, CalendarScopeKinds.Equipment, e.Unavailable, false));
    }
}
