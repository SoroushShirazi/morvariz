// Module 05: what-if simulations. Scenarios clone the baseline planning
// snapshot, apply simulated changes in memory and compare the deterministic
// heuristic outcome. They never mutate production tasks, schedules, calendars,
// inventory or reservations; only the simulation history row is persisted.

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Scheduling.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Scheduling;

namespace DentalLab.Application.Scheduling;

public sealed class ProductionSimulationService(
    IProductionOptimizationStore store,
    ProductionPlanningSnapshotBuilder snapshots,
    IAuditWriter audit,
    IOrganizationStore orgs,
    IClock clock)
{
    public async Task<Result<SimulationDetailsView>> RunAsync(
        MembershipContext ctx, SimulationRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<SimulationDetailsView>.Fail(Errors.Forbidden());
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result<SimulationDetailsView>.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));
        if (org.Status != DentalLab.Domain.Organization.OrgStatus.Active)
            return Result<SimulationDetailsView>.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."));
        var filter = BranchScope.ResolveBranchFilter(ctx, request.BranchId, out var branchId);
        if (filter is not null) return Result<SimulationDetailsView>.Fail(filter);
        var name = (request.Name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 120)
            return Result<SimulationDetailsView>.Fail(Errors.Validation("Simulation name must be 2-120 characters."));
        var scenarioType = (request.ScenarioType ?? string.Empty).Trim();
        if (!SimulationScenarioTypes.IsKnown(scenarioType))
            return Result<SimulationDetailsView>.Fail(Errors.Validation(
                "ScenarioType must be AdditionalUrgentCase, EquipmentDowntime, TechnicianAbsence, DemandIncrease, MaterialShortage or Custom."));

        var stopwatch = Stopwatch.StartNew();
        var now = clock.UtcNow;

        // Resolve baseline: explicit run, latest published run, or live snapshot.
        ProductionOptimizationInput? baselineInput = null;
        OptimizationResult? baselineResult = null;
        var baselineSource = "live-snapshot";
        Guid? baselineRunId = null;
        Guid? projectBranchId = branchId;
        if (request.BaseRunId is { } baseRunId)
        {
            var baseRun = await store.GetRunAsync(ctx.OrgId, baseRunId, ct);
            if (baseRun is null || !BranchScope.CanAccess(ctx, baseRun.BranchId)
                || (branchId.HasValue && baseRun.BranchId != branchId.Value))
                return Result<SimulationDetailsView>.Fail(Errors.NotFound("optimization-run", baseRunId.ToString()));
            baselineInput = ProductionOptimizationService.TryParseInput(baseRun.InputJson);
            baselineResult = ProductionOptimizationService.TryParseResult(baseRun.ResultJson);
            if (baselineInput is null || baselineResult is null)
                return Result<SimulationDetailsView>.Fail(Errors.Validation(
                    "The selected base run has no completed optimization result."));
            baselineSource = $"run:{baseRun.RunId}";
            baselineRunId = baseRun.RunId;
            projectBranchId = baseRun.BranchId;
        }
        else
        {
            var published = await store.ListPublishedRunsAsync(ctx.OrgId, branchId, ct);
            var active = published.FirstOrDefault(r => r.BranchId == branchId
                    && BranchScope.CanAccess(ctx, r.BranchId))
                ?? published.FirstOrDefault(r => BranchScope.CanAccess(ctx, r.BranchId) && r.BranchId == branchId);
            if (active is not null)
            {
                var candidateInput = ProductionOptimizationService.TryParseInput(active.InputJson);
                var candidateResult = ProductionOptimizationService.TryParseResult(active.ResultJson);
                if (candidateInput is not null && candidateResult is not null)
                {
                    baselineInput = candidateInput;
                    baselineResult = candidateResult;
                    baselineSource = $"published-run:{active.RunId}";
                    baselineRunId = active.RunId;
                    projectBranchId = active.BranchId;
                }
            }
            if (baselineInput is null)
            {
                var horizonDays = request.HorizonDays ?? 7;
                if (horizonDays is < 1 or > ProductionOptimizationEngine.MaxHorizonDays)
                    return Result<SimulationDetailsView>.Fail(Errors.Validation(
                        $"HorizonDays must be 1-{ProductionOptimizationEngine.MaxHorizonDays}."));
                var start = request.HorizonStartUtc ?? now;
                if (start < now.AddMinutes(-1))
                    return Result<SimulationDetailsView>.Fail(Errors.Validation("Horizon start cannot be in the past."));
                var duration = request.DefaultDurationMinutes ?? 60;
                if (duration is < 5 or > 1440)
                    return Result<SimulationDetailsView>.Fail(Errors.Validation("DefaultDurationMinutes must be 5-1440."));
                var policy = string.IsNullOrWhiteSpace(request.PriorityPolicy)
                    ? OptimizationPolicies.DueDateFirst : request.PriorityPolicy.Trim();
                if (!OptimizationPolicies.IsKnown(policy))
                    return Result<SimulationDetailsView>.Fail(Errors.Validation(
                        "PriorityPolicy must be DueDateFirst, PriorityFirst or Balanced."));
                var weights = ProductionOptimizationService.MergeWeights(request.Weights);
                baselineInput = await snapshots.BuildAsync(ctx.OrgId, branchId, start, start.AddDays(horizonDays),
                    horizonDays, policy, duration, weights, ct);
                var baseIssues = ProductionOptimizationEngine.ValidateInput(baselineInput);
                if (baseIssues.Count > 0)
                    return Result<SimulationDetailsView>.Fail(Errors.Validation(string.Join(" ", baseIssues)));
                baselineResult = ProductionOptimizationEngine.Schedule(baselineInput, ct);
            }
        }

        var scenario = await BuildScenarioAsync(ctx, request, scenarioType, baselineInput, baselineRunId, now, ct);
        if (scenario.Error is not null) return Result<SimulationDetailsView>.Fail(scenario.Error);
        var scenarioInput = scenario.Input!;
        var issues = ProductionOptimizationEngine.ValidateInput(scenarioInput);
        if (issues.Count > 0)
            return Result<SimulationDetailsView>.Fail(Errors.Validation(string.Join(" ", issues)));
        var scenarioResult = ProductionOptimizationEngine.Schedule(scenarioInput, ct);
        var comparison = Compare(baselineInput, baselineResult!, scenarioInput, scenarioResult, scenario.Changes);
        var envelope = new SimulationResultEnvelope(baselineResult!, scenarioResult, comparison, baselineSource);
        stopwatch.Stop();
        var nowDone = clock.UtcNow;
        var simulation = new OptimizationSimulation
        {
            SimulationId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = projectBranchId,
            Name = name, ScenarioType = scenarioType,
            BaseRunId = request.BaseRunId ?? baselineRunId,
            Status = SimulationStatuses.Completed,
            InputHash = ProductionPlanningSnapshotBuilder.ComputeHash(scenarioInput),
            ScenarioJson = JsonSerializer.Serialize(request, ProductionOptimizationService.Json),
            InputJson = ProductionPlanningSnapshotBuilder.Serialize(scenarioInput),
            ResultJson = JsonSerializer.Serialize(envelope, ProductionOptimizationService.Json),
            DurationMs = Math.Max(0, stopwatch.ElapsedMilliseconds),
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = nowDone
        };
        await store.AddSimulationAsync(simulation, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "production.simulation.completed", "optimization-simulation", simulation.SimulationId.ToString(),
            "success",
            detail: $"type={scenarioType};name={name};scheduledDelta={comparison.ScheduledDelta};makespanDelta={comparison.MakespanDelta};baseline={baselineSource}",
            ct: ct);
        await store.SaveChangesAsync(ct);
        return Result<SimulationDetailsView>.Ok(ToDetails(simulation, scenarioInput.Weights));
    }

    public async Task<Result<IReadOnlyList<SimulationSummaryView>>> ListAsync(
        MembershipContext ctx, Guid? branchId, int take = 50, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<IReadOnlyList<SimulationSummaryView>>.Fail(Errors.Forbidden());
        var filter = BranchScope.ResolveBranchFilter(ctx, branchId, out var effective);
        if (filter is not null) return Result<IReadOnlyList<SimulationSummaryView>>.Fail(filter);
        var rows = await store.ListSimulationsAsync(ctx.OrgId, effective, take, ct);
        return Result<IReadOnlyList<SimulationSummaryView>>.Ok(rows.Select(ToSummary).ToList());
    }

    public async Task<Result<SimulationDetailsView>> GetAsync(
        MembershipContext ctx, Guid simulationId, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<SimulationDetailsView>.Fail(Errors.Forbidden());
        var row = await store.GetSimulationAsync(ctx.OrgId, simulationId, ct);
        if (row is null || !BranchScope.CanAccess(ctx, row.BranchId))
            return Result<SimulationDetailsView>.Fail(Errors.NotFound("optimization-simulation", simulationId.ToString()));
        var input = ProductionOptimizationService.TryParseInput(row.InputJson);
        return Result<SimulationDetailsView>.Ok(ToDetails(row, input?.Weights ?? OptimizationWeights.Default));
    }

    public async Task<Result<SimulationResultEnvelope>> GetResultAsync(
        MembershipContext ctx, Guid simulationId, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<SimulationResultEnvelope>.Fail(Errors.Forbidden());
        var row = await store.GetSimulationAsync(ctx.OrgId, simulationId, ct);
        if (row is null || !BranchScope.CanAccess(ctx, row.BranchId))
            return Result<SimulationResultEnvelope>.Fail(Errors.NotFound("optimization-simulation", simulationId.ToString()));
        var envelope = ProductionOptimizationService.ParseJson<SimulationResultEnvelope>(row.ResultJson);
        if (envelope is null)
            return Result<SimulationResultEnvelope>.Fail(Errors.Conflict("The simulation result is not available."));
        return Result<SimulationResultEnvelope>.Ok(envelope);
    }

    private static SimulationSummaryView ToSummary(OptimizationSimulation row)
    {
        var envelope = ProductionOptimizationService.ParseJson<SimulationResultEnvelope>(row.ResultJson);
        return new SimulationSummaryView(
            row.SimulationId, row.OrgId, row.BranchId, row.Name, row.ScenarioType, row.Status,
            row.BaseRunId, row.InputHash, row.CreatedAtUtc, row.DurationMs,
            envelope?.ScenarioResult.Allocations.Count, envelope?.ScenarioResult.Unscheduled.Count,
            envelope?.Comparison.LateCountDelta, envelope?.Comparison.MakespanDelta,
            Convert.ToBase64String(row.RowVersion));
    }

    private static SimulationDetailsView ToDetails(OptimizationSimulation row, OptimizationWeights weights)
    {
        var request = ProductionOptimizationService.ParseJson<SimulationRequest>(row.ScenarioJson)
            ?? new SimulationRequest(row.Name, row.ScenarioType, row.BaseRunId, row.BranchId,
                null, null, null, null, null, null, null, null, null, null);
        var envelope = ProductionOptimizationService.ParseJson<SimulationResultEnvelope>(row.ResultJson);
        return new SimulationDetailsView(ToSummary(row), request, envelope, weights);
    }

    private sealed record ScenarioChanges(
        IReadOnlyList<string> ExcludedEquipment,
        IReadOnlyList<string> ExcludedWorkcells,
        IReadOnlyList<string> AbsentTechnicians,
        IReadOnlyList<string> MaterialShortages,
        HashSet<Guid> AddedTaskIds);

    private sealed record ScenarioBuild(
        ProductionOptimizationInput? Input, ScenarioChanges? Changes, Error? Error);

    private async Task<ScenarioBuild> BuildScenarioAsync(
        MembershipContext ctx, SimulationRequest request, string scenarioType,
        ProductionOptimizationInput baseline, Guid? baselineRunId, DateTimeOffset now, CancellationToken ct)
    {
        var tasks = baseline.Tasks.ToList();
        var dependencies = baseline.Dependencies.ToList();
        var workcells = baseline.Workcells.Select(w => w with { Unavailable = w.Unavailable.ToList() }).ToList();
        var equipment = baseline.Equipment.Select(e => e with
        {
            WorkcellIds = e.WorkcellIds.ToList(), Unavailable = e.Unavailable.ToList()
        }).ToList();
        var technicians = baseline.Technicians.Select(t => t with
        {
            SkillIds = t.SkillIds.ToList(), Unavailable = t.Unavailable.ToList()
        }).ToList();
        var materials = baseline.Materials.ToList();
        var warnings = baseline.BuildWarnings.ToList();
        var caseNumbers = baseline.Tasks.GroupBy(t => t.CaseId).ToDictionary(
            g => g.Key, g => g.First().CaseNumber);
        var excludedEquipmentNames = new List<string>();
        var excludedWorkcellNames = new List<string>();
        var absentTechnicianNames = new List<string>();
        var shortageDescriptions = new List<string>();
        var addedTaskIds = new HashSet<Guid>();
        var existingTaskIds = baseline.Tasks.Select(t => t.TaskId).ToHashSet();
        var mutationCount = 0;

        if (request.ExcludeEquipmentIds is { Count: > 0 })
        {
            foreach (var id in request.ExcludeEquipmentIds.Distinct())
            {
                var index = equipment.FindIndex(e => e.EquipmentId == id);
                if (index < 0)
                    return new ScenarioBuild(null, null, Errors.Validation(
                        $"Equipment {id} is not part of the baseline planning snapshot."));
                var eq = equipment[index];
                equipment[index] = eq with
                {
                    Available = false, AvailabilityState = "Unavailable",
                    UnavailableCode = "simulated-downtime",
                    UnavailableDetail = "Simulated equipment downtime (what-if scenario)."
                };
                excludedEquipmentNames.Add(eq.Name);
                mutationCount++;
            }
        }
        if (request.ExcludeWorkcellIds is { Count: > 0 })
        {
            foreach (var id in request.ExcludeWorkcellIds.Distinct())
            {
                var index = workcells.FindIndex(w => w.WorkcellId == id);
                if (index < 0)
                    return new ScenarioBuild(null, null, Errors.Validation(
                        $"Workcell {id} is not part of the baseline planning snapshot."));
                var cell = workcells[index];
                workcells[index] = cell with { IsActive = false };
                excludedWorkcellNames.Add(cell.Name);
                mutationCount++;
            }
        }
        if (request.AbsentMembershipIds is { Count: > 0 })
        {
            foreach (var id in request.AbsentMembershipIds.Distinct())
            {
                var index = technicians.FindIndex(t => t.MembershipId == id);
                if (index < 0)
                    return new ScenarioBuild(null, null, Errors.Validation(
                        $"Technician {id} is not part of the baseline planning snapshot."));
                var tech = technicians[index];
                var blocked = tech.Unavailable.ToList();
                blocked.Add(new PlanningInterval(baseline.HorizonStartUtc, baseline.HorizonEndUtc));
                technicians[index] = tech with
                {
                    Unavailable = blocked.OrderBy(i => i.StartUtc).ThenBy(i => i.EndUtc).ToList()
                };
                absentTechnicianNames.Add(tech.DisplayName);
                mutationCount++;
            }
        }
        if (request.MaterialShortages is { Count: > 0 })
        {
            foreach (var shortage in request.MaterialShortages.GroupBy(s => s.ItemId).Select(g => g.Last()))
            {
                var index = materials.FindIndex(m => m.ItemId == shortage.ItemId);
                if (index < 0)
                {
                    var items = await store.GetInventoryItemsAsync(ctx.OrgId, [shortage.ItemId], ct);
                    var item = items.FirstOrDefault();
                    if (item is null)
                        return new ScenarioBuild(null, null, Errors.Validation(
                            $"Material item {shortage.ItemId} was not found in inventory."));
                    materials.Add(new PlanningMaterialAvailability(item.ItemId, item.Sku, item.Name,
                        item.Unit, item.IsActive, Math.Max(0m, shortage.AvailableQuantity ?? 0m), 0m,
                        Math.Max(0m, shortage.AvailableQuantity ?? 0m)));
                }
                else
                {
                    var material = materials[index];
                    var available = Math.Clamp(shortage.AvailableQuantity ?? 0m, 0m, 1_000_000m);
                    materials[index] = material with { Available = available };
                }
                var updated = materials.First(m => m.ItemId == shortage.ItemId);
                shortageDescriptions.Add(
                    $"{updated.Name} ({Math.Clamp(shortage.AvailableQuantity ?? 0m, 0m, 1_000_000m):0.####} {updated.Unit} available)");
                mutationCount++;
            }
        }
        if (request.AdditionalTasks is { Count: > 0 })
        {
            if (request.AdditionalTasks.Count > 25)
                return new ScenarioBuild(null, null, Errors.Validation("A simulation supports at most 25 additional tasks."));
            var materialLookup = materials.ToDictionary(m => m.ItemId);
            var index = 0;
            foreach (var vt in request.AdditionalTasks)
            {
                var title = (vt.Title ?? string.Empty).Trim();
                if (title.Length is < 1 or > 200)
                    return new ScenarioBuild(null, null, Errors.Validation("Additional task title is required (1-200 characters)."));
                if (vt.EstimatedMinutes is < 1 or > 1440)
                    return new ScenarioBuild(null, null, Errors.Validation("Additional task estimated minutes must be 1-1440."));
                var setup = vt.SetupMinutes ?? 0;
                var cleanup = vt.CleanupMinutes ?? 0;
                if (setup is < 0 or > 480 || cleanup is < 0 or > 480)
                    return new ScenarioBuild(null, null, Errors.Validation("Additional task setup/cleanup minutes must be 0-480."));
                var priority = string.IsNullOrWhiteSpace(vt.Priority) ? "Normal" : vt.Priority.Trim();
                if (!Enum.TryParse<ProductionTaskPriority>(priority, true, out var priorityEnum))
                    return new ScenarioBuild(null, null, Errors.Validation(
                        "Additional task priority must be Low, Normal, High or Urgent."));
                var rank = (int)priorityEnum;
                var taskId = DeterministicGuid($"{ctx.OrgId:N}|{baseline.HorizonStartUtc:O}|{baselineRunId?.ToString("N") ?? "live"}|{request.Name}|{scenarioType}|{index}|{title}");
                while (existingTaskIds.Contains(taskId) || addedTaskIds.Contains(taskId))
                    taskId = DeterministicGuid(taskId.ToString("N") + "|salt");
                var caseId = vt.CaseId ?? DeterministicGuid($"case|{taskId:N}");
                var caseNumber = vt.CaseId is { } cid && caseNumbers.TryGetValue(cid, out var known)
                    ? known : $"SIM-{index + 1:00}";
                var taskMaterials = new List<PlanningTaskMaterial>();
                foreach (var req in vt.Materials ?? [])
                {
                    if (req.Quantity <= 0m || req.Quantity > 1_000_000m)
                        return new ScenarioBuild(null, null, Errors.Validation(
                            $"Additional task '{title}' material quantities must be positive."));
                    materialLookup.TryGetValue(req.ItemId, out var mat);
                    var unit = string.IsNullOrWhiteSpace(req.Unit) ? mat?.Unit ?? "pc" : req.Unit.Trim();
                    taskMaterials.Add(new PlanningTaskMaterial(req.ItemId, mat?.Sku ?? string.Empty,
                        mat?.Name ?? $"Unknown item {req.ItemId:N}", mat?.Unit ?? unit,
                        req.Quantity, unit, string.IsNullOrWhiteSpace(req.LotPolicy) ? "Any" : req.LotPolicy.Trim()));
                }
                var task = new PlanningTask(
                    taskId, caseId, caseNumber, title, "WhatIf", "Open", priorityEnum.ToString(),
                    rank, rank, baseline.HorizonStartUtc, vt.DueAtUtc,
                    null, vt.RequiredSkillId, vt.RequiredWorkcellId, vt.RequiredWorkcellCategory,
                    vt.RequiredEquipmentId, vt.EstimatedMinutes, setup, cleanup,
                    vt.CanInterrupt ?? false, true, null, null, null, null, null, taskMaterials);
                tasks.Add(task);
                addedTaskIds.Add(taskId);
                mutationCount++;
                index++;
            }
        }

        if (scenarioType == SimulationScenarioTypes.AdditionalUrgentCase && request.AdditionalTasks is not { Count: > 0 })
            return new ScenarioBuild(null, null, Errors.Validation(
                "AdditionalUrgentCase requires at least one AdditionalTasks entry."));
        if (scenarioType == SimulationScenarioTypes.DemandIncrease && request.AdditionalTasks is not { Count: > 0 })
            return new ScenarioBuild(null, null, Errors.Validation(
                "DemandIncrease requires at least one AdditionalTasks entry describing the extra demand."));
        if (scenarioType == SimulationScenarioTypes.EquipmentDowntime
            && request.ExcludeEquipmentIds is not { Count: > 0 } && request.ExcludeWorkcellIds is not { Count: > 0 })
            return new ScenarioBuild(null, null, Errors.Validation(
                "EquipmentDowntime requires ExcludeEquipmentIds and/or ExcludeWorkcellIds."));
        if (scenarioType == SimulationScenarioTypes.TechnicianAbsence && request.AbsentMembershipIds is not { Count: > 0 })
            return new ScenarioBuild(null, null, Errors.Validation(
                "TechnicianAbsence requires at least one AbsentMembershipIds entry."));
        if (scenarioType == SimulationScenarioTypes.MaterialShortage && request.MaterialShortages is not { Count: > 0 })
            return new ScenarioBuild(null, null, Errors.Validation(
                "MaterialShortage requires at least one MaterialShortages entry."));
        if (scenarioType == SimulationScenarioTypes.Custom && mutationCount == 0)
            return new ScenarioBuild(null, null, Errors.Validation(
                "A Custom simulation needs at least one simulated change."));

        warnings.Add($"What-if scenario '{scenarioType}': simulated changes apply only to this comparison and never alter live production data.");
        var input = baseline with
        {
            Tasks = tasks, Dependencies = dependencies, Workcells = workcells, Equipment = equipment,
            Technicians = technicians, Materials = materials, BuildWarnings = warnings
        };
        return new ScenarioBuild(input, new ScenarioChanges(excludedEquipmentNames, excludedWorkcellNames,
            absentTechnicianNames, shortageDescriptions, addedTaskIds), null);
    }

    private static SimulationComparisonView Compare(
        ProductionOptimizationInput baselineInput, OptimizationResult baseline,
        ProductionOptimizationInput scenarioInput, OptimizationResult scenario,
        ScenarioChanges changes)
    {
        var meta = new Dictionary<Guid, PlanningTask>();
        foreach (var t in baselineInput.Tasks) meta[t.TaskId] = t;
        foreach (var t in scenarioInput.Tasks) meta[t.TaskId] = t;
        var before = baseline.Allocations.ToDictionary(a => a.TaskId);
        var after = scenario.Allocations.ToDictionary(a => a.TaskId);
        var afterUnscheduled = scenario.Unscheduled.ToDictionary(u => u.TaskId);
        var unscheduledBefore = baseline.Unscheduled.ToDictionary(u => u.TaskId);
        var affected = new List<SimulationTaskChangeView>();
        var displaced = new List<string>();

        var ids = meta.Keys.Union(before.Keys).Union(after.Keys).Union(afterUnscheduled.Keys)
            .OrderBy(id =>
            {
                meta.TryGetValue(id, out var t);
                return t?.DueAtUtc ?? DateTimeOffset.MaxValue;
            }).ThenBy(id => meta.TryGetValue(id, out var t) ? t.CaseNumber : "", StringComparer.Ordinal)
            .ThenBy(id => meta.TryGetValue(id, out var t) ? t.Title : "", StringComparer.Ordinal)
            .ThenBy(id => id).ToList();
        foreach (var id in ids)
        {
            meta.TryGetValue(id, out var task);
            before.TryGetValue(id, out var b);
            after.TryGetValue(id, out var a);
            afterUnscheduled.TryGetValue(id, out var au);
            var isAdded = changes.AddedTaskIds.Contains(id);
            string? changeType = null;
            string impact = "";
            if (b is not null && a is not null)
            {
                if (b.StartUtc == a.StartUtc && b.EndUtc == a.EndUtc && b.WorkcellId == a.WorkcellId
                    && b.TechnicianMembershipId == a.TechnicianMembershipId && b.EquipmentId == a.EquipmentId)
                    continue;
                changeType = a.StartUtc > b.StartUtc ? "Delayed"
                    : a.StartUtc < b.StartUtc ? "Earlier"
                    : a.EndUtc != b.EndUtc ? "Resized" : "Reassigned";
                var delta = (int)Math.Round((a.StartUtc - b.StartUtc).TotalMinutes);
                var parts = new List<string>();
                if (delta != 0) parts.Add($"{Math.Abs(delta)} min {(delta > 0 ? "later" : "earlier")}");
                if (b.WorkcellId != a.WorkcellId) parts.Add($"moved from {b.WorkcellName} to {a.WorkcellName}");
                if (b.TechnicianMembershipId != a.TechnicianMembershipId)
                    parts.Add($"technician {b.TechnicianName ?? "none"} -> {a.TechnicianName ?? "none"}");
                if (b.EquipmentId != a.EquipmentId)
                    parts.Add($"equipment {b.EquipmentName ?? "none"} -> {a.EquipmentName ?? "none"}");
                if (b.LatenessMinutes != a.LatenessMinutes)
                    parts.Add($"lateness {b.LatenessMinutes} -> {a.LatenessMinutes} min");
                impact = string.Join("; ", parts) + ".";
                if (a.EndUtc > b.EndUtc) displaced.Add(task?.Title ?? b.TaskTitle);
            }
            else if (b is null && a is not null)
            {
                changeType = isAdded ? "NewlyScheduled" : "Scheduled";
                impact = $"Scheduled in {a.WorkcellName} from {a.StartUtc:O} to {a.EndUtc:O}.";
            }
            else if (b is not null && a is null)
            {
                changeType = "NoLongerScheduled";
                impact = au is not null
                    ? $"No longer schedulable ({au.Code}): {au.Detail}"
                    : "No longer scheduled in the scenario.";
                displaced.Add(task?.Title ?? b.TaskTitle);
            }
            else if (isAdded && au is not null)
            {
                changeType = "Unscheduled";
                impact = $"Added task cannot be scheduled ({au.Code}): {au.Detail}";
            }
            else if (!isAdded && unscheduledBefore.ContainsKey(id) && au is not null)
            {
                if (unscheduledBefore[id].Code == au.Code && unscheduledBefore[id].Detail == au.Detail) continue;
                changeType = "UnscheduledChanged";
                impact = $"{unscheduledBefore[id].Code} -> {au.Code}: {au.Detail}";
            }
            else continue;

            affected.Add(new SimulationTaskChangeView(
                id, task?.CaseId ?? Guid.Empty, task?.CaseNumber ?? "", task?.Title ?? b?.TaskTitle ?? a?.TaskTitle ?? "",
                changeType!, b, a, au, impact));
        }

        var resourceConflicts = new List<string>();
        foreach (var name in changes.ExcludedEquipment)
            resourceConflicts.Add($"Equipment '{name}' simulated unavailable; tasks requiring it could not be scheduled or moved.");
        foreach (var name in changes.ExcludedWorkcells)
            resourceConflicts.Add($"Workcell '{name}' simulated inactive; its capacity was removed for the scenario.");
        foreach (var name in changes.AbsentTechnicians)
            resourceConflicts.Add($"Technician '{name}' simulated absent for the horizon; qualified coverage was reduced.");
        foreach (var shortage in changes.MaterialShortages)
            resourceConflicts.Add($"Material shortage simulated: {shortage}; dependent tasks were checked against reduced availability.");
        if (resourceConflicts.Count == 0 && affected.Count > 0)
            resourceConflicts.Add($"{affected.Count} task(s) shifted due to added demand or resource contention.");

        return new SimulationComparisonView(
            baseline.Metrics, scenario.Metrics,
            scenario.Metrics.LateCount - baseline.Metrics.LateCount,
            scenario.Metrics.TotalLatenessMinutes - baseline.Metrics.TotalLatenessMinutes,
            scenario.Metrics.MakespanMinutes - baseline.Metrics.MakespanMinutes,
            scenario.Allocations.Count - baseline.Allocations.Count,
            scenario.Unscheduled.Count - baseline.Unscheduled.Count,
            affected, affected.Select(a => a.CaseNumber).Where(c => c.Length > 0).Distinct().ToList(),
            displaced.Distinct().ToList(), resourceConflicts);
    }

    private static Guid DeterministicGuid(string seed)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        var bytes = hash.AsSpan(0, 16).ToArray();
        return new Guid(bytes);
    }
}
