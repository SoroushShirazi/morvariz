// Module 05: planning workspace read models (overview, backlog, resources,
// capacity and deterministic bottleneck insights). All reads are live and
// read-only; no task state, inventory or published schedule is mutated.

using DentalLab.Application.Common;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Identity;
using DentalLab.Application.Scheduling.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Scheduling;

namespace DentalLab.Application.Scheduling;

public sealed class ProductionPlanningQueryService(
    IProductionOptimizationStore store,
    ProductionPlanningSnapshotBuilder snapshots,
    IClock clock)
{
    private static readonly string[] SeverityOrder = ["high", "medium", "low", "info"];

    private sealed record ActiveSchedule(
        OptimizationRun? Run, OptimizationResult? Result, ProductionOptimizationInput? Input);

    // -----------------------------------------------------------------------
    // Overview
    // -----------------------------------------------------------------------

    public async Task<Result<PlanningOverviewView>> GetOverviewAsync(
        MembershipContext ctx, Guid? branchId, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<PlanningOverviewView>.Fail(Errors.Forbidden());
        var filter = BranchScope.ResolveBranchFilter(ctx, branchId, out var effective);
        if (filter is not null) return Result<PlanningOverviewView>.Fail(filter);
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var facts = await store.GetOverviewFactsAsync(ctx.OrgId, effective, today, ct);
        var snapshot = await snapshots.BuildAsync(ctx.OrgId, effective, now, now.AddDays(7), 7,
            OptimizationPolicies.DueDateFirst, 60, OptimizationWeights.Default, ct);
        var active = await GetActiveScheduleAsync(ctx.OrgId, effective, ct);
        var pendingCount = await store.CountPendingRunsAsync(ctx.OrgId, effective, ct);
        var backlog = await MapTasksAsync(ctx.OrgId, snapshot, ct);
        var availability = ProductionOptimizationEngine.BuildAvailabilityIndex(snapshot);
        var activeAllocations = active.Result?.Allocations ?? [];
        var capacity = ProductionOptimizationEngine.BuildCapacityRows(snapshot, availability, activeAllocations);

        var caseRows = await store.GetAcceptedCasesAsync(ctx.OrgId, effective, ct);
        var openByCase = snapshot.Tasks.GroupBy(t => t.CaseId).ToDictionary(g => g.Key, g => g.ToList());
        var allocationsByCase = activeAllocations.GroupBy(a => a.CaseId).ToDictionary(g => g.Key, g => g.ToList());
        var unscheduledByCase = (active.Result?.Unscheduled ?? []).GroupBy(u => u.CaseId)
            .ToDictionary(g => g.Key, g => g.ToList());
        var atRisk = new List<PlanningAtRiskCaseView>();
        foreach (var row in caseRows)
        {
            openByCase.TryGetValue(row.CaseId, out var openTasks);
            openTasks ??= [];
            var overdueOpen = openTasks.Count(t => t.DueAtUtc is { } d
                && DateOnly.FromDateTime(d.UtcDateTime) < today);
            allocationsByCase.TryGetValue(row.CaseId, out var allocs);
            allocs ??= [];
            var late = allocs.Count(a => a.LatenessMinutes > 0);
            unscheduledByCase.TryGetValue(row.CaseId, out var unsched);
            unsched ??= [];
            var reasons = new List<string>();
            if (row.DueDate is { } due && due < today) reasons.Add("case-overdue");
            else if (row.DueDate is { } soon && soon <= today.AddDays(3) && openTasks.Count > 0)
                reasons.Add("case-due-soon");
            if (overdueOpen > 0) reasons.Add("overdue-open-tasks");
            if (late > 0) reasons.Add("scheduled-late");
            if (unsched.Count > 0) reasons.Add("unscheduled-tasks");
            if (reasons.Count == 0) continue;
            atRisk.Add(new PlanningAtRiskCaseView(
                row.CaseId, row.CaseNumber, row.DueDate, row.Status, openTasks.Count, overdueOpen,
                late, allocs.Count == 0 ? null : allocs.Max(a => a.EndUtc), reasons));
        }
        var atRiskOrdered = atRisk
            .OrderBy(c => c.DueDate ?? DateOnly.MaxValue)
            .ThenByDescending(c => c.ReasonCodes.Count)
            .ThenBy(c => c.CaseNumber, StringComparer.Ordinal)
            .Take(12).ToList();

        var blockedPreviews = backlog.Where(t => !string.IsNullOrEmpty(t.BlockedCode)).Take(8).ToList();
        var recent = (await store.GetRecentProductionEventsAsync(ctx.OrgId, effective, 10, ct))
            .Select(e => new PlanningRecentChangeView(e.OccurredAtUtc, e.CaseId, e.CaseNumber, e.Action, e.Detail))
            .ToList();
        var insights = BuildInsights(snapshot, availability, capacity, active, backlog, atRiskOrdered,
            now, now.AddDays(7));

        return Result<PlanningOverviewView>.Ok(new PlanningOverviewView(
            ctx.OrgId, effective, now, today,
            facts.OpenTasks, facts.InProgressTasks, facts.BlockedTasks, facts.OverdueOpenTasks,
            facts.UnassignedOpenTasks, facts.AcceptedCasesInProduction, facts.OverdueCases, facts.DueSoonCases,
            pendingCount, active.Run?.RunId, active.Run?.PublishedAtUtc,
            activeAllocations.Count, active.Result?.Unscheduled.Count ?? 0,
            active.Result?.Metrics.LateCount ?? 0,
            blockedPreviews, atRiskOrdered, capacity, insights, recent));
    }

    // -----------------------------------------------------------------------
    // Backlog
    // -----------------------------------------------------------------------

    public async Task<Result<PlanningBacklogView>> GetBacklogAsync(
        MembershipContext ctx, Guid? branchId, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<PlanningBacklogView>.Fail(Errors.Forbidden());
        var filter = BranchScope.ResolveBranchFilter(ctx, branchId, out var effective);
        if (filter is not null) return Result<PlanningBacklogView>.Fail(filter);
        var now = clock.UtcNow;
        var snapshot = await snapshots.BuildAsync(ctx.OrgId, effective, now, now.AddDays(7), 7,
            OptimizationPolicies.DueDateFirst, 60, OptimizationWeights.Default, ct);
        var items = await MapTasksAsync(ctx.OrgId, snapshot, ct);
        return Result<PlanningBacklogView>.Ok(new PlanningBacklogView(
            ctx.OrgId, effective, now, items, items.Count));
    }

    // -----------------------------------------------------------------------
    // Resources & capacity
    // -----------------------------------------------------------------------

    public async Task<Result<PlanningResourcesView>> GetResourcesAsync(
        MembershipContext ctx, Guid? branchId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc,
        CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<PlanningResourcesView>.Fail(Errors.Forbidden());
        var filter = BranchScope.ResolveBranchFilter(ctx, branchId, out var effective);
        if (filter is not null) return Result<PlanningResourcesView>.Fail(filter);
        var now = clock.UtcNow;
        var (window, windowError) = ResolveWindow(now, fromUtc, toUtc);
        if (windowError is not null) return Result<PlanningResourcesView>.Fail(windowError);
        var (from, to) = window;
        var days = Math.Clamp((int)Math.Ceiling((to - from).TotalDays), 1, ProductionOptimizationEngine.MaxHorizonDays);
        var snapshot = await snapshots.BuildAsync(ctx.OrgId, effective, from, to, days,
            OptimizationPolicies.DueDateFirst, 60, OptimizationWeights.Default, ct);
        var availability = ProductionOptimizationEngine.BuildAvailabilityIndex(snapshot);
        var active = await GetActiveScheduleAsync(ctx.OrgId, effective, ct);
        var activeAllocations = (active.Result?.Allocations ?? [])
            .Where(a => a.EndUtc > from && a.StartUtc < to).ToList();
        var wcRows = (await store.GetWorkcellsAsync(ctx.OrgId, effective, ct)).ToDictionary(w => w.WorkcellId);
        var calendars = await LoadCalendarViewsAsync(ctx.OrgId, effective, ct);
        var calendarById = calendars.ToDictionary(c => c.CalendarId);
        var resourceNames = snapshot.Workcells.ToDictionary(w => w.WorkcellId, w => w.Name)
            .Concat(snapshot.Equipment.ToDictionary(e => e.EquipmentId, e => e.Name))
            .Concat(snapshot.Technicians.ToDictionary(t => t.MembershipId, t => t.DisplayName))
            .ToDictionary(k => k.Key, k => k.Value);

        var workcellViews = new List<PlanningWorkcellResourceView>();
        foreach (var cell in snapshot.Workcells.OrderBy(w => w.Name, StringComparer.Ordinal))
        {
            wcRows.TryGetValue(cell.WorkcellId, out var row);
            var own = calendars.FirstOrDefault(c => c.ScopeKind == CalendarScopeKinds.Workcell
                && c.ScopeId == cell.WorkcellId);
            var defaultCal = await ResolveDefaultCalendarAsync(ctx.OrgId, effective, snapshot, calendars, ct);
            var effectiveCal = own ?? defaultCal.View;
            var source = own is not null ? "workcell"
                : defaultCal.View is null ? "fallback-8x5-utc"
                : defaultCal.Source;
            var perSlot = ProductionCalendarMath.AvailableMinutes(
                availability.WorkcellSegments(cell.WorkcellId, includeBreaks: true));
            var capacity = Math.Max(1, cell.Capacity);
            var mine = activeAllocations.Where(a => a.WorkcellId == cell.WorkcellId).ToList();
            var planned = mine.Sum(a => a.Minutes);
            var reserved = mine.Where(a => a.Locked).Sum(a => a.Minutes);
            var totalAvailable = perSlot * capacity;
            workcellViews.Add(new PlanningWorkcellResourceView(
                cell.WorkcellId, cell.Name, row?.Code, cell.Category, cell.BranchId, cell.IsActive,
                capacity, cell.CapacityUnit, row?.ProfileNotes,
                snapshot.Equipment.Where(e => e.WorkcellIds.Contains(cell.WorkcellId))
                    .Select(e => e.Name).OrderBy(n => n, StringComparer.Ordinal).ToList(),
                own, effectiveCal, source, perSlot, planned, reserved, 0,
                totalAvailable > 0 ? Math.Round(100.0 * planned / totalAvailable, 1) : (double?)null));
        }

        var equipmentViews = snapshot.Equipment.OrderBy(e => e.Name, StringComparer.Ordinal).Select(eq =>
        {
            var mine = activeAllocations.Where(a => a.EquipmentId == eq.EquipmentId).Sum(a => a.Minutes);
            var own = calendars.FirstOrDefault(c => c.ScopeKind == CalendarScopeKinds.Equipment
                && c.ScopeId == eq.EquipmentId);
            var reasons = eq.Available ? new List<string>()
                : [eq.UnavailableDetail ?? eq.UnavailableCode ?? $"Equipment state: {eq.AvailabilityState}"];
            return new PlanningEquipmentResourceView(
                eq.EquipmentId, eq.Name, eq.Category, eq.BranchId, eq.Available, eq.AvailabilityState,
                eq.Available ? "Available" : eq.UnavailableDetail ?? $"Unavailable ({eq.AvailabilityState})",
                eq.WorkcellIds.Where(snapshot.Workcells.Select(w => w.WorkcellId).Contains)
                    .Select(id => resourceNames.GetValueOrDefault(id, id.ToString())).OrderBy(n => n, StringComparer.Ordinal).ToList(),
                reasons, mine, own);
        }).ToList();

        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var fromDate = DateOnly.FromDateTime(from.UtcDateTime);
        var toDate = DateOnly.FromDateTime(to.UtcDateTime);
        var memberRows = (await store.GetTechnicianSourcesAsync(ctx.OrgId, effective, fromDate, toDate, ct))
            .ToDictionary(m => m.MembershipId);
        var manualBlocks = (await store.ListUnavailabilityAsync(ctx.OrgId, now, now.AddDays(1), ct))
            .Where(b => b.ResourceKind == UnavailabilityResourceKinds.Membership)
            .GroupBy(b => b.ResourceId).ToDictionary(g => g.Key, g => g.ToList());
        var technicianViews = new List<PlanningTechnicianResourceView>();
        foreach (var tech in snapshot.Technicians.OrderBy(t => t.DisplayName, StringComparer.Ordinal))
        {
            memberRows.TryGetValue(tech.MembershipId, out var member);
            var reasons = new List<string>();
            var leaveNow = member?.ApprovedLeaves.FirstOrDefault(l => l.FromDate <= today && l.ToDate >= today);
            if (leaveNow is not null)
                reasons.Add($"Approved leave {leaveNow.FromDate:yyyy-MM-dd} to {leaveNow.ToDate:yyyy-MM-dd}");
            foreach (var block in manualBlocks.GetValueOrDefault(tech.MembershipId) ?? [])
                if (block.StartUtc <= now && block.EndUtc > now)
                    reasons.Add(block.Reason);
            var mine = activeAllocations.Where(a => a.TechnicianMembershipId == tech.MembershipId).ToList();
            var own = calendars.FirstOrDefault(c => c.ScopeKind == CalendarScopeKinds.Membership
                && c.ScopeId == tech.MembershipId);
            technicianViews.Add(new PlanningTechnicianResourceView(
                tech.MembershipId, tech.DisplayName, tech.BranchId, tech.IsActive,
                member?.SkillNames ?? [], tech.HasVerifiedSkillEvidence,
                reasons.Count > 0, reasons, mine.Sum(a => a.Minutes), mine.Count, own));
        }

        var notes = snapshot.BuildWarnings.ToList();
        notes.Add("Live capacity reflects configured calendars, approved leave, manual unavailability and equipment availability; no stock is reserved.");
        return Result<PlanningResourcesView>.Ok(new PlanningResourcesView(
            ctx.OrgId, effective, now, from, to, workcellViews, equipmentViews, technicianViews,
            calendars, notes));
    }

    public async Task<Result<ProductionCapacityView>> GetCapacityAsync(
        MembershipContext ctx, Guid? branchId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc,
        CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<ProductionCapacityView>.Fail(Errors.Forbidden());
        var filter = BranchScope.ResolveBranchFilter(ctx, branchId, out var effective);
        if (filter is not null) return Result<ProductionCapacityView>.Fail(filter);
        var now = clock.UtcNow;
        var (window, windowError) = ResolveWindow(now, fromUtc, toUtc);
        if (windowError is not null) return Result<ProductionCapacityView>.Fail(windowError);
        var (from, to) = window;
        var days = Math.Clamp((int)Math.Ceiling((to - from).TotalDays), 1, ProductionOptimizationEngine.MaxHorizonDays);
        var snapshot = await snapshots.BuildAsync(ctx.OrgId, effective, from, to, days,
            OptimizationPolicies.DueDateFirst, 60, OptimizationWeights.Default, ct);
        var availability = ProductionOptimizationEngine.BuildAvailabilityIndex(snapshot);
        var active = await GetActiveScheduleAsync(ctx.OrgId, effective, ct);
        var activeAllocations = (active.Result?.Allocations ?? [])
            .Where(a => a.EndUtc > from && a.StartUtc < to).ToList();
        var workcells = ProductionOptimizationEngine.BuildCapacityRows(snapshot, availability, activeAllocations);

        static ProductionCapacityResourceRow Row(
            Guid id, string name, string type, int available,
            IReadOnlyList<OptimizationAllocationView> allocations, Func<OptimizationAllocationView, bool> predicate)
        {
            var mine = allocations.Where(predicate).ToList();
            var planned = mine.Sum(a => a.Minutes);
            var reserved = mine.Where(a => a.Locked).Sum(a => a.Minutes);
            return new ProductionCapacityResourceRow(id, name, type, available, planned, reserved, 0,
                Math.Max(0, available - planned), Math.Max(0, planned - available),
                available > 0 ? Math.Round(100.0 * planned / available, 1) : null);
        }

        var technicians = snapshot.Technicians.Where(t => t.IsActive)
            .OrderBy(t => t.DisplayName, StringComparer.Ordinal)
            .Select(t =>
            {
                var available = ProductionCalendarMath.AvailableMinutes(
                    availability.TechnicianSegments(t.MembershipId, includeBreaks: true));
                return Row(t.MembershipId, t.DisplayName, "Technician", available,
                    activeAllocations, a => a.TechnicianMembershipId == t.MembershipId);
            }).ToList();
        var equipment = snapshot.Equipment.OrderBy(e => e.Name, StringComparer.Ordinal)
            .Select(e =>
            {
                var available = e.Available
                    ? ProductionCalendarMath.AvailableMinutes(
                        availability.EquipmentSegments(e.EquipmentId, includeBreaks: true))
                    : 0;
                return Row(e.EquipmentId, e.Name, "Equipment", available,
                    activeAllocations, a => a.EquipmentId == e.EquipmentId);
            }).ToList();
        return Result<ProductionCapacityView>.Ok(new ProductionCapacityView(
            ctx.OrgId, effective, from, to, workcells, technicians, equipment));
    }

    public async Task<Result<IReadOnlyList<ProductionInsightView>>> GetInsightsAsync(
        MembershipContext ctx, Guid? branchId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc,
        CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<IReadOnlyList<ProductionInsightView>>.Fail(Errors.Forbidden());
        var filter = BranchScope.ResolveBranchFilter(ctx, branchId, out var effective);
        if (filter is not null) return Result<IReadOnlyList<ProductionInsightView>>.Fail(filter);
        var now = clock.UtcNow;
        var (window, windowError) = ResolveWindow(now, fromUtc, toUtc);
        if (windowError is not null) return Result<IReadOnlyList<ProductionInsightView>>.Fail(windowError);
        var (from, to) = window;
        var days = Math.Clamp((int)Math.Ceiling((to - from).TotalDays), 1, ProductionOptimizationEngine.MaxHorizonDays);
        var snapshot = await snapshots.BuildAsync(ctx.OrgId, effective, from, to, days,
            OptimizationPolicies.DueDateFirst, 60, OptimizationWeights.Default, ct);
        var availability = ProductionOptimizationEngine.BuildAvailabilityIndex(snapshot);
        var active = await GetActiveScheduleAsync(ctx.OrgId, effective, ct);
        var activeAllocations = (active.Result?.Allocations ?? [])
            .Where(a => a.EndUtc > from && a.StartUtc < to).ToList();
        var capacity = ProductionOptimizationEngine.BuildCapacityRows(snapshot, availability, activeAllocations);
        var backlog = await MapTasksAsync(ctx.OrgId, snapshot, ct);
        var insights = BuildInsights(snapshot, availability, capacity, active, backlog, [], from, to);
        return Result<IReadOnlyList<ProductionInsightView>>.Ok(insights);
    }

    // -----------------------------------------------------------------------
    // Shared helpers
    // -----------------------------------------------------------------------

    private static (DateTimeOffset From, DateTimeOffset To) ResolveWindowCore(
        DateTimeOffset now, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, out Error? error)
    {
        error = null;
        var from = fromUtc ?? now;
        var to = toUtc ?? from.AddDays(7);
        if (to <= from)
        {
            error = Errors.Validation("End must be after start.");
            return default;
        }
        if (to - from > TimeSpan.FromDays(ProductionOptimizationEngine.MaxHorizonDays))
        {
            error = Errors.Validation(
                $"Window is limited to {ProductionOptimizationEngine.MaxHorizonDays} days.");
            return default;
        }
        return (from, to);
    }

    private static ((DateTimeOffset From, DateTimeOffset To) Window, Error? Error) ResolveWindow(
        DateTimeOffset now, DateTimeOffset? fromUtc, DateTimeOffset? toUtc)
    {
        var window = ResolveWindowCore(now, fromUtc, toUtc, out var error);
        return (window, error);
    }

    private async Task<ActiveSchedule> GetActiveScheduleAsync(
        Guid orgId, Guid? branchId, CancellationToken ct)
    {
        var activation = await store.GetActivationAsync(orgId, branchId ?? Guid.Empty, ct);
        OptimizationRun? run = null;
        if (activation is not null)
        {
            var candidate = await store.GetRunAsync(orgId, activation.ActiveRunId, ct);
            if (candidate is not null && candidate.Status == OptimizationRunStatuses.Published) run = candidate;
        }
        if (run is null)
        {
            var published = await store.ListPublishedRunsAsync(orgId, branchId, ct);
            run = branchId.HasValue
                ? published.FirstOrDefault(r => r.BranchId == branchId)
                : published.FirstOrDefault();
        }
        if (run is null) return new ActiveSchedule(null, null, null);
        return new ActiveSchedule(run,
            ProductionOptimizationService.TryParseResult(run.ResultJson),
            ProductionOptimizationService.TryParseInput(run.InputJson));
    }

    private async Task<List<PlanningTaskView>> MapTasksAsync(
        Guid orgId, ProductionOptimizationInput input, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var skillIds = input.Tasks.Where(t => t.RequiredSkillId.HasValue)
            .Select(t => t.RequiredSkillId!.Value).Distinct().ToList();
        var skillRows = await store.GetSkillNamesAsync(orgId, skillIds, ct);
        var skillNames = skillRows.GroupBy(s => s.SkillId).ToDictionary(g => g.Key, g => g.First().SkillName);
        var techNames = input.Technicians.ToDictionary(t => t.MembershipId, t => t.DisplayName);
        var cellNames = input.Workcells.ToDictionary(w => w.WorkcellId, w => w.Name);
        var eqNames = input.Equipment.ToDictionary(e => e.EquipmentId, e => e.Name);
        var materialById = input.Materials.ToDictionary(m => m.ItemId);
        var remainingMaterial = input.Materials.ToDictionary(m => m.ItemId, m => m.Available);
        var views = new List<PlanningTaskView>();
        foreach (var t in input.Tasks
                     .OrderBy(t => t.DueAtUtc ?? DateTimeOffset.MaxValue)
                     .ThenByDescending(t => t.TaskPriorityRank)
                     .ThenByDescending(t => t.CasePriorityRank)
                     .ThenBy(t => t.CreatedAtUtc).ThenBy(t => t.TaskId))
        {
            var dueDate = t.DueAtUtc is { } due ? DateOnly.FromDateTime(due.UtcDateTime) : (DateOnly?)null;
            var materials = new List<PlanningTaskMaterialView>();
            var readiness = t.Materials.Count == 0 ? "none" : "ready";
            foreach (var m in t.Materials)
            {
                materialById.TryGetValue(m.ItemId, out var avail);
                var itemActive = avail?.IsActive ?? false;
                var unitMatch = avail is not null
                    && string.Equals(avail.Unit, m.Unit, StringComparison.OrdinalIgnoreCase);
                var available = avail?.Available ?? 0m;
                var remaining = remainingMaterial.GetValueOrDefault(m.ItemId);
                var covered = itemActive && unitMatch && remaining >= m.Quantity;
                if (covered) remainingMaterial[m.ItemId] = remaining - m.Quantity;
                string? note = null;
                if (avail is null) note = "Material item is not present in inventory.";
                else if (!itemActive) note = "Material item is inactive.";
                else if (!unitMatch) note = $"Requirement unit '{m.Unit}' differs from inventory unit '{avail.Unit}'.";
                else if (!covered) note = $"Short by {m.Quantity - remaining:0.####} {avail.Unit} of unreserved availability for planned demand.";
                if (!covered) readiness = "shortage";
                materials.Add(new PlanningTaskMaterialView(
                    m.ItemId, avail?.Sku ?? m.ItemSku, avail?.Name ?? m.ItemName, m.Unit,
                    m.Quantity, m.LotPolicy, available, covered, note));
            }
            views.Add(new PlanningTaskView(
                t.TaskId, t.CaseId, t.CaseNumber, t.Title, t.Kind, t.TaskStatus,
                t.TaskPriority, t.BlockedDetail, dueDate, t.DueAtUtc,
                t.PreferredTechnicianMembershipId,
                t.PreferredTechnicianMembershipId is { } aid && techNames.TryGetValue(aid, out var an) ? an : null,
                dueDate is { } d && d < today && t.TaskStatus is "Open" or "Blocked",
                t.RequiredSkillId,
                t.RequiredSkillId is { } sid && skillNames.TryGetValue(sid, out var sn) ? sn : null,
                t.RequiredWorkcellId,
                t.RequiredWorkcellId is { } wid && cellNames.TryGetValue(wid, out var wn) ? wn : null,
                t.RequiredWorkcellCategory, t.RequiredEquipmentId,
                t.RequiredEquipmentId is { } eid && eqNames.TryGetValue(eid, out var en) ? en : null,
                t.PlannedMinutes, t.SetupMinutes, t.CleanupMinutes, t.CanInterrupt, t.RequiresTechnician,
                t.RoutingVersionId, t.OperationKey, t.OperationName,
                t.PlannedMinutes ?? input.DefaultDurationMinutes,
                t.OperationKey is not null ? "routing-operation"
                    : t.PlannedMinutes.HasValue ? "planning-detail" : "assumption",
                materials, readiness, t.BlockedCode));
        }
        return views.OrderBy(v => v.DueDate ?? DateOnly.MaxValue)
            .ThenByDescending(v => PriorityRank(v.Priority))
            .ThenBy(v => v.CaseNumber, StringComparer.Ordinal)
            .ThenBy(v => v.Title, StringComparer.Ordinal)
            .ThenBy(v => v.TaskId).ToList();
    }

    private static int PriorityRank(string priority) => priority switch
    {
        "Urgent" => 3, "High" => 2, "Low" => 0, _ => 1
    };

    private async Task<List<CalendarView>> LoadCalendarViewsAsync(
        Guid orgId, Guid? branchId, CancellationToken ct)
    {
        var rows = (await store.ListCalendarsAsync(orgId, true, ct))
            .Where(c => branchId is null || c.BranchId is null || c.BranchId == branchId)
            .ToList();
        var ids = rows.Select(c => c.CalendarId).ToList();
        var shifts = (await store.ListCalendarShiftsAsync(orgId, ids, ct))
            .Where(s => s.IsActive).GroupBy(s => s.CalendarId).ToDictionary(g => g.Key, g => g.ToList());
        var exceptions = (await store.ListCalendarExceptionsAsync(orgId, ids, ct))
            .GroupBy(e => e.CalendarId).ToDictionary(g => g.Key, g => g.ToList());
        return rows.OrderBy(c => c.ScopeKind).ThenBy(c => c.Name).ThenBy(c => c.CalendarId)
            .Select(c => new CalendarView(
                c.CalendarId, c.BranchId, c.ScopeKind, c.ScopeId, c.Name, c.TimeZoneId, c.IsActive,
                (shifts.GetValueOrDefault(c.CalendarId) ?? [])
                    .OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartMinute)
                    .Select(s => new CalendarShiftView(s.ShiftId, s.DayOfWeek, s.StartMinute, s.EndMinute,
                        s.BreakStartMinute, s.BreakEndMinute, s.IsActive)).ToList(),
                (exceptions.GetValueOrDefault(c.CalendarId) ?? []).OrderBy(e => e.Date)
                    .Select(e => new CalendarExceptionView(e.ExceptionId, e.Date, e.Kind, e.StartMinute,
                        e.EndMinute, e.BreakStartMinute, e.BreakEndMinute, e.Reason)).ToList(),
                c.UpdatedAtUtc.ToString("O"), Convert.ToBase64String(c.RowVersion))).ToList();
    }

    private async Task<(CalendarView? View, string Source)> ResolveDefaultCalendarAsync(
        Guid orgId, Guid? branchId, ProductionOptimizationInput snapshot,
        List<CalendarView> calendars, CancellationToken ct)
    {
        var resolved = ProductionCalendarMath.ResolveCalendar(snapshot.Calendars,
            CalendarScopeKinds.Organization, null, branchId);
        if (resolved is null) return (null, "fallback-8x5-utc");
        var view = calendars.FirstOrDefault(c => c.CalendarId == resolved.CalendarId);
        if (view is null)
        {
            // Branch default may be outside the visible set only when org-wide reads
            // skip branch calendars; expose the actual calendar when loaded.
            var raw = await store.GetCalendarAsync(orgId, resolved.CalendarId, ct);
            if (raw is null) return (null, "fallback-8x5-utc");
            return (null, raw.BranchId.HasValue ? "branch-default" : "organization-default");
        }
        return (view, resolved.BranchId.HasValue ? "branch-default" : "organization-default");
    }

    // -----------------------------------------------------------------------
    // Deterministic bottleneck insights
    // -----------------------------------------------------------------------

    private static IReadOnlyList<ProductionInsightView> BuildInsights(
        ProductionOptimizationInput input, ResourceAvailabilityIndex availability,
        IReadOnlyList<OptimizationCapacityRow> capacity, ActiveSchedule active,
        IReadOnlyList<PlanningTaskView> backlog, IReadOnlyList<PlanningAtRiskCaseView> atRisk,
        DateTimeOffset from, DateTimeOffset to)
    {
        var insights = new List<ProductionInsightView>();
        var period = $"{from:yyyy-MM-dd} to {to:yyyy-MM-dd}";
        var activeResult = active.Result;
        var allocations = activeResult?.Allocations ?? [];
        var unscheduled = activeResult?.Unscheduled ?? [];
        var activeAllocations = allocations.Where(a => a.EndUtc > from && a.StartUtc < to).ToList();
        IReadOnlyList<string> CaseNumbers(IEnumerable<Guid> caseIds)
        {
            var map = input.Tasks.GroupBy(t => t.CaseId).ToDictionary(g => g.Key, g => g.First().CaseNumber);
            foreach (var u in unscheduled) map[u.CaseId] = u.CaseNumber;
            foreach (var a in allocations) map[a.CaseId] = a.CaseNumber;
            return caseIds.Where(map.ContainsKey).Select(id => map[id]).Distinct()
                .OrderBy(c => c, StringComparer.Ordinal).ToList();
        }
        void Add(string code, string category, string severity, string condition, string? resourceType,
            Guid? resourceId, string? resourceName, IReadOnlyList<ProductionInsightEvidenceView> evidence,
            IReadOnlyList<string> cases, IReadOnlyList<Guid> taskIds, string impact, string? action)
        {
            insights.Add(new ProductionInsightView(code, category, severity, condition, resourceType,
                resourceId, resourceName, period, evidence, cases, taskIds, impact, action));
        }

        if (activeResult is null || active.Run is null)
        {
            Add("no-active-schedule", "schedule", "info",
                "No production optimization schedule is currently published.", null, null, null,
                [new("Open tasks", backlog.Count.ToString()), new("Active schedule", "none")],
                backlog.Select(t => t.CaseNumber).Distinct().OrderBy(c => c).Take(10).ToList(),
                backlog.Select(t => t.TaskId).Take(20).ToList(),
                "Production has no published optimization target; teams rely on manual prioritization.",
                "Run optimization, review the proposal and publish it after approval.");
        }

        // Workcell overload / high utilization
        foreach (var cell in capacity.Where(c => c.OverloadedMinutes > 0
                     || (c.PlannedUtilizationPercent ?? 0) >= 85)
                     .OrderByDescending(c => c.OverloadedMinutes)
                     .ThenByDescending(c => c.PlannedUtilizationPercent ?? 0)
                     .ThenBy(c => c.WorkcellName, StringComparer.Ordinal).Take(3))
        {
            var mine = activeAllocations.Where(a => a.WorkcellId == cell.WorkcellId).ToList();
            var overloaded = cell.OverloadedMinutes > 0;
            Add(overloaded ? "workcell-overload" : "workcell-high-utilization", "capacity",
                overloaded ? "high" : "medium",
                overloaded
                    ? $"Planned workload exceeds '{cell.WorkcellName}' capacity by {cell.OverloadedMinutes} minutes in the period."
                    : $"'{cell.WorkcellName}' planned utilization is {cell.PlannedUtilizationPercent:0.#}% in the period.",
                "Workcell", cell.WorkcellId, cell.WorkcellName,
                [
                    new("Capacity slots", cell.Capacity.ToString()),
                    new("Available minutes", cell.AvailableMinutes.ToString()),
                    new("Planned minutes", cell.PlannedMinutes.ToString()),
                    new("Remaining minutes", cell.RemainingMinutes.ToString()),
                    new("Overloaded minutes", cell.OverloadedMinutes.ToString())
                ],
                CaseNumbers(mine.Select(a => a.CaseId)), mine.Select(a => a.TaskId).Take(20).ToList(),
                overloaded
                    ? "Tasks competing for this workcell may slip beyond their planned end dates."
                    : "Little slack remains on this workcell; new urgent work may displace planned tasks.",
                "Add a shift or capacity slot, move eligible tasks to another workcell, or re-optimize.");
        }

        if (activeResult is not null && activeResult.Metrics.LateCount > 0)
        {
            var late = allocations.Where(a => a.LatenessMinutes > 0).ToList();
            Add("scheduled-late-tasks", "schedule", activeResult.Metrics.LateCount >= 3 ? "high" : "medium",
                $"{activeResult.Metrics.LateCount} scheduled task(s) finish after their due date ({activeResult.Metrics.TotalLatenessMinutes} late minutes total).",
                null, null, null,
                [
                    new("Late tasks", activeResult.Metrics.LateCount.ToString()),
                    new("Total lateness minutes", activeResult.Metrics.TotalLatenessMinutes.ToString()),
                    new("Maximum lateness minutes", activeResult.Metrics.MaxLatenessMinutes.ToString()),
                    new("Policy", activeResult.PriorityPolicy)
                ],
                CaseNumbers(late.Select(a => a.CaseId)), late.Select(a => a.TaskId).Take(20).ToList(),
                "Cases with late scheduled tasks are at risk of missing promised due dates.",
                "Review late allocations, reorder priorities or increase short-term capacity.");
        }

        if (unscheduled.Count > 0)
        {
            var codes = unscheduled.GroupBy(u => u.Code).OrderByDescending(g => g.Count())
                .ThenBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => new ProductionInsightEvidenceView($"Unscheduled: {g.Key}", g.Count().ToString())).ToList();
            codes.Insert(0, new ProductionInsightEvidenceView("Unscheduled tasks", unscheduled.Count.ToString()));
            Add("unscheduled-tasks", "schedule", "high",
                $"{unscheduled.Count} open task(s) could not be scheduled in the active plan.",
                null, null, null, codes,
                unscheduled.Select(u => u.CaseNumber).Distinct().OrderBy(c => c, StringComparer.Ordinal).Take(10).ToList(),
                unscheduled.Select(u => u.TaskId).Take(20).ToList(),
                "Unscheduled work has no committed production window.",
                "Resolve blocker codes (materials, qualifications, equipment, capacity) and re-run optimization.");
        }

        var overdue = backlog.Where(t => t.IsOverdue).ToList();
        if (overdue.Count > 0)
        {
            Add("overdue-open-tasks", "backlog", "high",
                $"{overdue.Count} open task(s) are past their due date.",
                null, null, null,
                [
                    new("Overdue open tasks", overdue.Count.ToString()),
                    new("Overdue cases", overdue.Select(t => t.CaseId).Distinct().Count().ToString())
                ],
                overdue.Select(t => t.CaseNumber).Distinct().OrderBy(c => c).Take(10).ToList(),
                overdue.Select(t => t.TaskId).Take(20).ToList(),
                "Overdue production work directly threatens delivery commitments.",
                "Prioritize overdue work in the next optimization run and communicate revised dates.");
        }

        var blocked = backlog.Where(t => !string.IsNullOrEmpty(t.BlockedCode)).ToList();
        if (blocked.Count > 0)
        {
            var qualityHolds = blocked.Count(t => t.BlockedCode == "quality-hold");
            var taskBlocked = blocked.Count(t => t.BlockedCode == "task-blocked");
            var dependency = blocked.Count(t => t.BlockedCode == "dependency-unmet" || t.BlockedCode == "dependency-cycle");
            var evidence = new List<ProductionInsightEvidenceView>
            {
                new("Blocked tasks", blocked.Count.ToString()),
                new("Quality holds", qualityHolds.ToString()),
                new("Task blockers", taskBlocked.ToString()),
                new("Dependency blockers", dependency.ToString())
            };
            Add("blocked-tasks", "quality", "high",
                $"{blocked.Count} open task(s) are blocked by quality holds, manual blockers or unmet dependencies.",
                null, null, null, evidence,
                blocked.Select(t => t.CaseNumber).Distinct().OrderBy(c => c).Take(10).ToList(),
                blocked.Select(t => t.TaskId).Take(20).ToList(),
                "Blocked tasks cannot start and will hold up dependent operations.",
                "Release quality holds, unblock tasks with a reason, or complete prerequisite tasks.");
        }

        var materialShort = backlog.Where(t => t.MaterialReadiness == "shortage").ToList();
        if (materialShort.Count > 0)
        {
            var items = materialShort.SelectMany(t => t.MaterialRequirements)
                .Where(m => !m.Covered).Select(m => m.Name).Distinct(StringComparer.Ordinal)
                .OrderBy(n => n, StringComparer.Ordinal).Take(3).ToList();
            Add("material-shortage", "inventory", "high",
                $"{materialShort.Count} open task(s) require materials without sufficient unreserved availability.",
                null, null, null,
                [
                    new("Tasks short of material", materialShort.Count.ToString()),
                    new("Short items (sample)", string.Join(", ", items))
                ],
                materialShort.Select(t => t.CaseNumber).Distinct().OrderBy(c => c).Take(10).ToList(),
                materialShort.Select(t => t.TaskId).Take(20).ToList(),
                "Tasks cannot start until required materials are available; planning does not reserve stock.",
                "Check purchasing, transfer available stock, or reduce/phase the affected work.");
        }

        // Equipment currently unavailable and required by open tasks
        foreach (var eq in input.Equipment.Where(e => !e.Available).OrderBy(e => e.Name, StringComparer.Ordinal))
        {
            var requiredBy = backlog.Where(t => t.RequiredEquipmentId == eq.EquipmentId).ToList();
            if (requiredBy.Count == 0) continue;
            Add("equipment-unavailable", "equipment", "high",
                $"Equipment '{eq.Name}' is unavailable ({eq.AvailabilityState}) and required by {requiredBy.Count} open task(s).",
                "Equipment", eq.EquipmentId, eq.Name,
                [
                    new("Availability state", eq.AvailabilityState),
                    new("Reason code", eq.UnavailableCode ?? "n/a"),
                    new("Required by tasks", requiredBy.Count.ToString())
                ],
                requiredBy.Select(t => t.CaseNumber).Distinct().OrderBy(c => c).Take(10).ToList(),
                requiredBy.Select(t => t.TaskId).Take(20).ToList(),
                "Tasks requiring this equipment cannot be scheduled or executed.",
                eq.UnavailableDetail is { Length: > 0 } detail
                    ? $"Resolve equipment unavailability: {detail}"
                    : "Resolve equipment downtime/maintenance or re-route the task.");
        }

        // Qualification coverage gaps
        var skillGaps = new List<(Guid SkillId, List<PlanningTaskView> Tasks)>();
        foreach (var group in backlog.Where(t => t.RequiredSkillId.HasValue)
                     .GroupBy(t => t.RequiredSkillId!.Value))
        {
            if (input.Technicians.Any(t => t.IsActive && t.SkillIds.Contains(group.Key))) continue;
            skillGaps.Add((group.Key, group.ToList()));
        }
        if (skillGaps.Count > 0)
        {
            var gapTasks = skillGaps.SelectMany(g => g.Tasks).ToList();
            Add("missing-qualified-technician", "workforce", "high",
                $"{skillGaps.Count} required skill(s) have no active qualified technician in scope.",
                null, null, null,
                [
                    new("Skills without coverage", skillGaps.Count.ToString()),
                    new("Affected tasks", gapTasks.Count.ToString()),
                    new("Sample skills", string.Join(", ",
                        gapTasks.Select(t => t.RequiredSkillName ?? "Unknown skill").Distinct().Take(3)))
                ],
                gapTasks.Select(t => t.CaseNumber).Distinct().OrderBy(c => c).Take(10).ToList(),
                gapTasks.Select(t => t.TaskId).Take(20).ToList(),
                "Tasks requiring these skills cannot be assigned or scheduled.",
                "Update member skill grants/training or revise the routing skill requirement.");
        }

        var unassigned = backlog.Where(t => t.Status == "Open" && t.AssignedMembershipId is null).ToList();
        if (unassigned.Count > 0)
        {
            Add("unassigned-open-tasks", "workload", "medium",
                $"{unassigned.Count} open task(s) have no assigned technician.",
                null, null, null,
                [new("Unassigned open tasks", unassigned.Count.ToString())],
                unassigned.Select(t => t.CaseNumber).Distinct().OrderBy(c => c).Take(10).ToList(),
                unassigned.Select(t => t.TaskId).Take(20).ToList(),
                "Unassigned work depends on dispatch during execution and may wait for a technician.",
                "Assign qualified technicians or accept optimizer suggestions when publishing.");
        }

        var activeTechs = input.Technicians.Where(t => t.IsActive).ToList();
        var minUntouched = activeTechs.Where(t => allocations.All(a => a.TechnicianMembershipId != t.MembershipId)).ToList();
        if (allocations.Count >= 4 && activeTechs.Count > 1 && minUntouched.Count == activeTechs.Count)
        {
            Add("technician-utilization-gap", "workload", "medium",
                "No scheduled allocation is assigned to any technician because technician assignment was not required.",
                null, null, null,
                [new("Active technicians", activeTechs.Count.ToString()),
                 new("Scheduled tasks", allocations.Count.ToString())],
                [], [], "Technician capacity may be under-represented in the plan.",
                "Ensure routing operations declare required skills/technicians so the optimizer assigns qualified staff.");
        }

        var activeNow = input.Technicians.Where(t => t.IsActive
            && t.Unavailable.Any(i => i.StartUtc <= from && i.EndUtc > from)).ToList();
        if (activeNow.Count > 0 && activeTechs.Count > 0 && activeNow.Count == activeTechs.Count)
        {
            Add("technician-availability-gap", "workforce", "high",
                "All active technicians are unavailable at the start of the planning window.",
                null, null, null,
                [new("Active technicians", activeTechs.Count.ToString()),
                 new("Unavailable at window start", activeNow.Count.ToString())],
                backlog.Select(t => t.CaseNumber).Distinct().OrderBy(c => c).Take(10).ToList(),
                backlog.Select(t => t.TaskId).Take(20).ToList(),
                "No technician-dependent work can start in this period.",
                "Review approved leave and manual unavailability or extend the planning horizon.");
        }

        if (atRisk.Count > 0 && !insights.Any(i => i.Code is "overdue-open-tasks" or "scheduled-late-tasks"))
        {
            Add("cases-due-soon", "backlog", "medium",
                $"{atRisk.Count} accepted case(s) are due soon or at risk in the planning window.",
                null, null, null,
                [new("At-risk cases", atRisk.Count.ToString())],
                atRisk.Select(c => c.CaseNumber).Take(10).ToList(),
                atRisk.SelectMany(c => backlog.Where(t => t.CaseId == c.CaseId).Select(t => t.TaskId)).Take(20).ToList(),
                "Upcoming due dates need protected capacity.",
                "Confirm priorities and schedule remaining work before the due dates.");
        }

        return insights
            .OrderBy(i => Array.IndexOf(SeverityOrder, i.Severity))
            .ThenBy(i => i.Code, StringComparer.Ordinal)
            .ThenBy(i => i.ResourceName ?? "", StringComparer.Ordinal)
            .ToList();
    }
}
