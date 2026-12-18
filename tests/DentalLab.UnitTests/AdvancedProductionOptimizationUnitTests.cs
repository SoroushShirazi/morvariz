// Module 05: deterministic advanced production optimization engine unit tests
// (hard constraints, calendars, objectives, validation and recalculation).

using DentalLab.Application.Scheduling;
using DentalLab.Domain.Scheduling;

namespace DentalLab.UnitTests;

public sealed class AdvancedProductionOptimizationUnitTests
{
    private static readonly DateTimeOffset Monday = new(2026, 1, 5, 8, 0, 0, TimeSpan.Zero);
    private static readonly OptimizationWeights DefaultWeights = new(5, 3, 2, 3, 2);

    private static Guid G(int kind, int n) => Guid.Parse($"{kind:D8}-0000-0000-0000-{n:D12}");

    private static PlanningCalendar Calendar(
        IReadOnlyList<PlanningShiftInput>? shifts = null,
        IReadOnlyList<PlanningCalendarExceptionInput>? exceptions = null,
        string timeZone = "UTC")
    {
        shifts ??= [new PlanningShiftInput(1, 480, 1020, null, null),
            new PlanningShiftInput(2, 480, 1020, null, null),
            new PlanningShiftInput(3, 480, 1020, null, null),
            new PlanningShiftInput(4, 480, 1020, null, null),
            new PlanningShiftInput(5, 480, 1020, null, null)];
        return new PlanningCalendar(G(9, 1), null, CalendarScopeKinds.Organization, null,
            timeZone, shifts, exceptions ?? []);
    }

    private static PlanningWorkcell Cell(int n, int capacity = 1, string name = "", string? category = "Milling",
        bool active = true) => new(G(3, n), string.IsNullOrEmpty(name) ? $"Cell {n}" : name, $"C{n}",
            category, null, active, capacity, "parallel-slots", []);

    private static PlanningEquipment Equipment(int n, IReadOnlyList<Guid>? cells = null, bool available = true,
        string name = "") => new(G(4, n), string.IsNullOrEmpty(name) ? $"Equipment {n}" : name, "Mill", null,
            available, available ? "Available" : "Unavailable", available ? null : "downtime-open",
            available ? null : "Open downtime", cells ?? [G(3, 1)], []);

    private static PlanningTechnician Technician(int n, IReadOnlyList<Guid>? skills = null,
        IReadOnlyList<PlanningInterval>? unavailable = null, bool active = true, string? name = null) =>
        new(G(5, n), name ?? $"Technician {n}", null, active, skills ?? [], true, unavailable ?? []);

    private static PlanningMaterialAvailability MaterialAvail(int n, decimal available, string unit = "g",
        bool active = true) => new(G(7, n), $"SKU-{n}", $"Material {n}", unit, active, available, 0m, available);

    private static PlanningTaskMaterial MaterialReq(int n, decimal qty, string unit = "g") =>
        new(G(7, n), $"SKU-{n}", $"Material {n}", "g", qty, unit, "Any");

    private static PlanningTask Task(
        int n, int minutes = 60, int setup = 0, int cleanup = 0, bool interruptible = false,
        DateTimeOffset? due = null, string priority = "Normal", int priorityRank = 1,
        int casePriorityRank = 1, DateTimeOffset? created = null, Guid? skill = null, Guid? cell = null,
        string? category = null, Guid? equipment = null, Guid? preferredTech = null,
        string? blocked = null, IReadOnlyList<PlanningTaskMaterial>? materials = null,
        bool requiresTech = true, string? title = null) =>
        new(G(1, n), G(2, n), $"CASE-{n}", title ?? $"Task {n}", "Standard", "Open", priority,
            priorityRank, casePriorityRank, created ?? Monday, due, preferredTech, skill, cell, category,
            equipment, minutes, setup, cleanup, interruptible, requiresTech, null, null, null,
            blocked, blocked is null ? null : $"Blocked: {blocked}", materials ?? []);

    private static ProductionOptimizationInput Input(
        IReadOnlyList<PlanningTask> tasks,
        IReadOnlyList<PlanningDependency>? deps = null,
        IReadOnlyList<PlanningWorkcell>? cells = null,
        IReadOnlyList<PlanningEquipment>? equipment = null,
        IReadOnlyList<PlanningTechnician>? technicians = null,
        IReadOnlyList<PlanningCalendar>? calendars = null,
        IReadOnlyList<PlanningMaterialAvailability>? materials = null,
        string policy = OptimizationPolicies.DueDateFirst,
        OptimizationWeights? weights = null,
        DateTimeOffset? start = null,
        int horizonDays = 7,
        IReadOnlyList<string>? warnings = null)
    {
        var horizonStart = start ?? Monday;
        return new ProductionOptimizationInput(
            Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001"), null,
            horizonStart, horizonStart.AddDays(horizonDays), horizonDays, policy, 60,
            weights ?? DefaultWeights, tasks, deps ?? [], cells ?? [Cell(1)], equipment ?? [],
            technicians ?? [Technician(1)], calendars ?? [Calendar()], materials ?? [], warnings ?? []);
    }

    private static OptimizationResult Run(ProductionOptimizationInput input) =>
        ProductionOptimizationEngine.Schedule(input);

    // ---------------------------------------------------------------------
    // Calendar math
    // ---------------------------------------------------------------------

    [Fact]
    public void Calendar_builds_shift_segments_and_splits_breaks()
    {
        var calendar = Calendar(shifts:
        [
            new PlanningShiftInput(1, 480, 1020, 720, 780),
            new PlanningShiftInput(2, 480, 1020, 720, 780)
        ]);
        var (segments, warnings) = ProductionCalendarMath.BuildSegments(calendar,
            Monday, Monday.AddDays(2), includeBreaks: true, "Cell");
        Assert.Empty(warnings);
        Assert.Equal(4, segments.Count);
        Assert.Equal(new DateTimeOffset(2026, 1, 5, 8, 0, 0, TimeSpan.Zero), segments[0].StartUtc);
        Assert.Equal(new DateTimeOffset(2026, 1, 5, 12, 0, 0, TimeSpan.Zero), segments[0].EndUtc);
        Assert.Equal(new DateTimeOffset(2026, 1, 5, 13, 0, 0, TimeSpan.Zero), segments[1].StartUtc);
        Assert.Equal(new DateTimeOffset(2026, 1, 5, 17, 0, 0, TimeSpan.Zero), segments[1].EndUtc);
        Assert.Equal(960, ProductionCalendarMath.AvailableMinutes(segments));

        var continuous = ProductionCalendarMath.BuildSegments(calendar,
            Monday, Monday.AddDays(2), includeBreaks: false, "Cell").Segments;
        Assert.Equal(2, continuous.Count);
        Assert.Equal(new DateTimeOffset(2026, 1, 5, 8, 0, 0, TimeSpan.Zero), continuous[0].StartUtc);
        Assert.Equal(new DateTimeOffset(2026, 1, 5, 17, 0, 0, TimeSpan.Zero), continuous[0].EndUtc);
    }

    [Fact]
    public void Calendar_applies_closed_and_custom_exception_days()
    {
        var calendar = Calendar(exceptions:
        [
            new PlanningCalendarExceptionInput(DateOnly.FromDateTime(Monday.UtcDateTime), CalendarExceptionKinds.Closed,
                null, null, null, null),
            new PlanningCalendarExceptionInput(DateOnly.FromDateTime(Monday.AddDays(1).UtcDateTime),
                CalendarExceptionKinds.Custom, 600, 840, 660, 690)
        ]);
        var (segments, _) = ProductionCalendarMath.BuildSegments(calendar,
            Monday, Monday.AddDays(2), includeBreaks: true, "Cell");
        Assert.Equal(2, segments.Count);
        Assert.All(segments, s => Assert.True(s.StartUtc >= Monday.AddDays(1)));
        Assert.Equal(new DateTimeOffset(2026, 1, 6, 10, 0, 0, TimeSpan.Zero), segments[0].StartUtc);
        Assert.Equal(new DateTimeOffset(2026, 1, 6, 11, 0, 0, TimeSpan.Zero), segments[0].EndUtc);
        Assert.Equal(new DateTimeOffset(2026, 1, 6, 11, 30, 0, TimeSpan.Zero), segments[1].StartUtc);
        Assert.Equal(new DateTimeOffset(2026, 1, 6, 14, 0, 0, TimeSpan.Zero), segments[1].EndUtc);
    }

    [Fact]
    public void Calendar_resolution_prefers_resource_then_branch_then_org_default()
    {
        var org = new PlanningCalendar(G(9, 1), null, CalendarScopeKinds.Organization, null, "UTC", [], []);
        var branch = new PlanningCalendar(G(9, 2), G(8, 1), CalendarScopeKinds.Organization, null, "UTC", [], []);
        var cell = new PlanningCalendar(G(9, 3), null, CalendarScopeKinds.Workcell, G(3, 1), "UTC", [], []);
        var calendars = new[] { org, branch, cell };
        Assert.Equal(cell, ProductionCalendarMath.ResolveCalendar(calendars, CalendarScopeKinds.Workcell, G(3, 1), G(8, 1)));
        Assert.Equal(branch, ProductionCalendarMath.ResolveCalendar(calendars, CalendarScopeKinds.Workcell, G(3, 9), G(8, 1)));
        Assert.Equal(org, ProductionCalendarMath.ResolveCalendar(calendars, CalendarScopeKinds.Workcell, G(3, 9), null));
    }

    [Fact]
    public void Calendar_without_configuration_uses_explicit_fallback_with_warning()
    {
        var input = Input([Task(1, minutes: 120)], calendars: []);
        var result = Run(input);
        var allocation = Assert.Single(result.Allocations);
        Assert.Equal(Monday, allocation.StartUtc);
        Assert.Equal(Monday.AddMinutes(120), allocation.EndUtc);
        Assert.Contains(result.Warnings, w => w.Contains("fallback", StringComparison.OrdinalIgnoreCase));
    }

    // ---------------------------------------------------------------------
    // Engine hard constraints
    // ---------------------------------------------------------------------

    [Fact]
    public void Non_interruptible_task_avoids_breaks_while_interruptible_can_cross_them()
    {
        var calendar = Calendar(shifts:
        [
            new PlanningShiftInput(1, 480, 1020, 720, 780),
            new PlanningShiftInput(2, 480, 1020, 720, 780)
        ]);
        var input = Input(
            [Task(1, minutes: 230, interruptible: false, created: Monday),
             Task(2, minutes: 300, interruptible: true, created: Monday)],
            calendars: [calendar]);
        var result = Run(input);
        Assert.Equal(2, result.Allocations.Count);
        var first = result.Allocations.Single(a => a.TaskId == G(1, 1));
        var second = result.Allocations.Single(a => a.TaskId == G(1, 2));
        Assert.Equal(Monday, first.StartUtc);
        Assert.Equal(Monday.AddMinutes(230), first.EndUtc); // ends before lunch break at 12:00
        Assert.Equal(Monday.AddMinutes(230), second.StartUtc);
        Assert.Equal(Monday.AddMinutes(530), second.EndUtc); // crosses 12:00-13:00 break
        Assert.Contains("Interruption is allowed", second.Explanation);
        Assert.Contains("continuous working segment", first.Explanation);
    }

    [Fact]
    public void Engine_skips_closed_days_and_respects_custom_hours()
    {
        var closedMonday = Calendar(exceptions:
        [
            new PlanningCalendarExceptionInput(DateOnly.FromDateTime(Monday.UtcDateTime), CalendarExceptionKinds.Closed,
                null, null, null, null)
        ]);
        var first = Run(Input([Task(1, minutes: 60)], calendars: [closedMonday]));
        var allocation = Assert.Single(first.Allocations);
        Assert.Equal(Monday.AddDays(1), allocation.StartUtc);
        Assert.Equal(Monday.AddDays(1).AddMinutes(60), allocation.EndUtc);

        var custom = Calendar(exceptions:
        [
            new PlanningCalendarExceptionInput(DateOnly.FromDateTime(Monday.UtcDateTime), CalendarExceptionKinds.Custom,
                600, 720, null, null)
        ]);
        var second = Run(Input([Task(1, minutes: 60)], calendars: [custom]));
        Assert.Equal(Monday.AddHours(2), Assert.Single(second.Allocations).StartUtc);
    }

    [Fact]
    public void Dependencies_are_finish_to_start_blocked_and_cycles_are_explained()
    {
        var t1 = Task(1, minutes: 60);
        var t2 = Task(2, minutes: 60);
        var t3 = Task(3, minutes: 60, blocked: "quality-hold");
        var t4 = Task(4, minutes: 60);
        var t5 = Task(5, minutes: 60);
        var t6 = Task(6, minutes: 60);
        var result = Run(Input(
            [t1, t2, t3, t4, t5, t6],
            deps:
            [
                new PlanningDependency(G(1, 2), G(1, 1)),
                new PlanningDependency(G(1, 4), G(1, 3)),
                new PlanningDependency(G(1, 5), G(1, 6)),
                new PlanningDependency(G(1, 6), G(1, 5))
            ]));
        Assert.Equal("PartiallyFeasible", result.Status);
        var a1 = result.Allocations.Single(a => a.TaskId == G(1, 1));
        var a2 = result.Allocations.Single(a => a.TaskId == G(1, 2));
        Assert.True(a2.StartUtc >= a1.EndUtc);
        Assert.Equal(2, result.Allocations.Count);
        Assert.Contains(result.Unscheduled, u => u.TaskId == G(1, 3) && u.Code == "quality-hold");
        Assert.Contains(result.Unscheduled, u => u.TaskId == G(1, 4) && u.Code == "dependency-blocked");
        Assert.Contains(result.Unscheduled, u => u.TaskId == G(1, 5) && u.Code == "dependency-cycle");
        Assert.Contains(result.Unscheduled, u => u.TaskId == G(1, 6) && u.Code == "dependency-cycle");
        Assert.Contains(result.Warnings, w => w.Contains("cycle", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Workcell_capacity_slots_allow_parallel_tasks_and_queue_the_rest()
    {
        var result = Run(Input([Task(1), Task(2), Task(3)], cells: [Cell(1, capacity: 2)],
            technicians: [Technician(1), Technician(2), Technician(3)]));
        Assert.Equal(3, result.Allocations.Count);
        var starts = result.Allocations.OrderBy(a => a.StartUtc).ThenBy(a => a.TaskId).ToList();
        Assert.Equal(Monday, starts[0].StartUtc);
        Assert.Equal(Monday, starts[1].StartUtc);
        Assert.Equal(Monday.AddMinutes(60), starts[2].StartUtc);
        var capacity = Assert.Single(result.Capacity);
        Assert.Equal(2, capacity.Capacity);
        Assert.Equal(3 * 60, capacity.PlannedMinutes);
    }

    [Fact]
    public void Priority_policies_change_order_and_are_deterministic()
    {
        var urgent = Task(1, priority: "Urgent", priorityRank: 3, due: Monday.AddDays(3));
        var dueSoon = Task(2, priority: "Normal", priorityRank: 1, due: Monday.AddHours(2));
        var normal = Task(3, priority: "Normal", priorityRank: 1, due: Monday.AddDays(2));

        var dueFirst = Run(Input([normal, urgent, dueSoon], policy: OptimizationPolicies.DueDateFirst));
        Assert.Equal(G(1, 2), dueFirst.Allocations.OrderBy(a => a.StartUtc).First().TaskId);

        var priorityFirst = Run(Input([normal, dueSoon, urgent], policy: OptimizationPolicies.PriorityFirst));
        Assert.Equal(G(1, 1), priorityFirst.Allocations.OrderBy(a => a.StartUtc).First().TaskId);

        var balanced = Run(Input([normal, urgent, dueSoon], policy: OptimizationPolicies.Balanced));
        var reordered = Run(Input([dueSoon, normal, urgent], policy: OptimizationPolicies.Balanced));
        Assert.Equal(
            balanced.Allocations.Select(a => (a.TaskId, a.StartUtc, a.WorkcellId)).ToList(),
            reordered.Allocations.Select(a => (a.TaskId, a.StartUtc, a.WorkcellId)).ToList());
        Assert.Equal("priority-list-resource-constrained", balanced.AlgorithmName);
        Assert.Equal("prod-opt-v1", balanced.AlgorithmVersion);
        Assert.Contains("not proven", balanced.Metrics.OptimalityNote, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Equipment_is_available_linked_and_exclusively_booked()
    {
        var cells = new[] { Cell(1, name: "Mill A"), Cell(2, name: "Mill B") };
        var equipment = new[] { Equipment(1, [G(3, 1), G(3, 2)], name: "Scanner") };
        var result = Run(Input(
            [Task(1, equipment: G(4, 1)), Task(2, equipment: G(4, 1))],
            cells: cells, equipment: equipment,
            technicians: [Technician(1), Technician(2)]));
        Assert.Equal(2, result.Allocations.Count);
        var ordered = result.Allocations.OrderBy(a => a.StartUtc).ToList();
        Assert.True(ordered[1].StartUtc >= ordered[0].EndUtc);
        Assert.Equal("Scanner", ordered[0].EquipmentName);

        var unavailable = Run(Input([Task(1, equipment: G(4, 1))], equipment:
            [Equipment(1, [G(3, 1)], available: false, name: "Scanner")]));
        Assert.Equal("Infeasible", unavailable.Status);
        Assert.Contains(unavailable.Unscheduled, u => u.Code == "equipment-unavailable");

        var unlinked = Run(Input([Task(1, equipment: G(4, 1))], equipment:
            [Equipment(1, [G(3, 99)], available: true, name: "Scanner")]));
        Assert.Equal("Infeasible", unlinked.Status);
        Assert.Contains(unlinked.Unscheduled, u => u.Code == "no-eligible-workcell");
    }

    [Fact]
    public void Technicians_require_qualification_availability_and_exclusive_booking()
    {
        var skillA = G(6, 1);
        var skillB = G(6, 2);
        var tech1 = Technician(1, [skillA], name: "Qualified One");
        var tech2 = Technician(2, [], name: "Unqualified");
        var result = Run(Input(
            [Task(1, skill: skillA), Task(2, skill: skillA)],
            technicians: [tech1, tech2]));
        Assert.Equal(2, result.Allocations.Count);
        Assert.All(result.Allocations, a => Assert.Equal(tech1.MembershipId, a.TechnicianMembershipId));
        Assert.True(result.Allocations[1].StartUtc >= result.Allocations[0].EndUtc);

        var noQualified = Run(Input([Task(1, skill: skillB)], technicians: [tech1, tech2]));
        Assert.Equal("Infeasible", noQualified.Status);
        Assert.Contains(noQualified.Unscheduled, u => u.Code == "no-qualified-technician");

        var tech2Qualified = Technician(2, [skillB]);
        var absent = Technician(3, [skillB],
            [new PlanningInterval(Monday, Monday.AddDays(7))], name: "Absent");
        var absentRun = Run(Input([Task(1, skill: skillB)], technicians: [tech2Qualified, absent]));
        Assert.Single(absentRun.Allocations);
        Assert.Equal(tech2Qualified.MembershipId, absentRun.Allocations[0].TechnicianMembershipId);

        var onlyAbsent = Run(Input([Task(1, skill: skillB)], technicians: [Technician(2, [skillB],
            [new PlanningInterval(Monday, Monday.AddDays(7))])]));
        Assert.Equal("Infeasible", onlyAbsent.Status);
        Assert.Contains(onlyAbsent.Unscheduled, u => u.Code == "technician-unavailable");
    }

    [Fact]
    public void Preferred_technician_is_chosen_when_disruption_weight_is_positive()
    {
        var skill = G(6, 1);
        var tech1 = Technician(1, [skill], name: "Alpha");
        var tech2 = Technician(2, [skill], name: "Beta");
        var preferred = Run(Input(
            [Task(1, skill: skill, preferredTech: G(5, 2))],
            technicians: [tech1, tech2],
            weights: new OptimizationWeights(5, 3, 2, 3, 5)));
        var allocation = Assert.Single(preferred.Allocations);
        Assert.Equal(G(5, 2), allocation.TechnicianMembershipId);
        Assert.Equal(0, preferred.Metrics.DisruptionCount);
    }

    [Fact]
    public void Materials_are_checked_cumulatively_without_reservation_and_units_must_match()
    {
        var input = Input(
            [Task(1, materials: [MaterialReq(1, 6m)]), Task(2, materials: [MaterialReq(1, 6m)])],
            materials: [MaterialAvail(1, 10m)]);
        var result = Run(input);
        var scheduled = Assert.Single(result.Allocations);
        var unscheduled = Assert.Single(result.Unscheduled);
        Assert.Equal("material-shortage", unscheduled.Code);
        Assert.NotEqual(scheduled.TaskId, unscheduled.TaskId);

        var mismatch = Run(Input([Task(1, materials: [MaterialReq(1, 1m, "ml")])],
            materials: [MaterialAvail(1, 10m, "g")]));
        Assert.Contains(mismatch.Unscheduled, u => u.Code == "material-unit-mismatch");

        var inactive = Run(Input([Task(1, materials: [MaterialReq(1, 1m)])],
            materials: [MaterialAvail(1, 10m, active: false)]));
        Assert.Contains(inactive.Unscheduled, u => u.Code == "material-unavailable");
    }

    [Fact]
    public void Heavy_tasks_or_exhausted_horizons_are_reported_as_unscheduled()
    {
        var result = Run(Input([Task(1, minutes: 600)], horizonDays: 1,
            calendars: [Calendar(shifts: [new PlanningShiftInput(1, 480, 1020, null, null)])]));
        Assert.Equal("Infeasible", result.Status);
        Assert.Equal(1, result.Unscheduled.Count);
        Assert.Equal(G(1, 1), result.Unscheduled[0].TaskId);
    }

    [Fact]
    public void Metrics_capture_lateness_makespan_workload_and_weighted_cost()
    {
        var task = Task(1, minutes: 120, setup: 10, cleanup: 5, due: Monday.AddMinutes(90));
        var result = Run(Input([task]));
        var allocation = Assert.Single(result.Allocations);
        Assert.Equal(135, allocation.Minutes);
        Assert.Equal(45, allocation.LatenessMinutes);
        Assert.Equal(1, result.Metrics.LateCount);
        Assert.Equal(45, result.Metrics.TotalLatenessMinutes);
        Assert.Equal(45, result.Metrics.MaxLatenessMinutes);
        Assert.Equal(135, result.Metrics.TotalOccupiedMinutes);
        Assert.Equal(10, result.Metrics.TotalSetupMinutes);
        Assert.Equal(120, result.Metrics.TotalProcessingMinutes);
        Assert.Equal(5, result.Metrics.TotalCleanupMinutes);
        var expectedCost = 5L * 1 + 3L * 45 + 2L * 135;
        Assert.Equal(expectedCost, result.Metrics.WeightedObjectiveCost);
        Assert.Contains(result.Workload, w => w.ResourceType == "Workcell" && w.AllocatedMinutes == 135);
    }

    [Fact]
    public void Validation_reports_parameter_problems()
    {
        var issues = ProductionOptimizationEngine.ValidateInput(Input(
            [Task(1, minutes: 0)], policy: "NotAPolicy", horizonDays: 99,
            weights: new OptimizationWeights(-1, 0, 0, 0, 0)));
        Assert.Contains(issues, i => i.Contains("PriorityPolicy", StringComparison.Ordinal));
        Assert.Contains(issues, i => i.Contains("horizon", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(issues, i => i.Contains("weight", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(issues, i => i.Contains("planned minutes", StringComparison.OrdinalIgnoreCase));
    }

    // ---------------------------------------------------------------------
    // Manual adjustment validation & recalculation
    // ---------------------------------------------------------------------

    private static ProductionOptimizationInput ManualScenario(out OptimizationResult result)
    {
        var skill = G(6, 1);
        var input = Input(
            [Task(1, minutes: 60, skill: skill, equipment: G(4, 1), materials: [MaterialReq(1, 2m)]),
             Task(2, minutes: 60, skill: skill)],
            cells: [Cell(1, name: "Cell A"), Cell(2, name: "Cell B")],
            equipment: [Equipment(1, [G(3, 1)], name: "Furnace")],
            technicians: [Technician(1, [skill], name: "Tech One")],
            materials: [MaterialAvail(1, 10m)]);
        result = Run(input);
        return input;
    }

    [Fact]
    public void ValidateAllocationPlacement_rejects_conflicts_and_accepts_valid_moves()
    {
        var input = ManualScenario(out var result);
        Assert.Equal(2, result.Allocations.Count);
        var first = result.Allocations.Single(a => a.TaskId == G(1, 1));
        var second = result.Allocations.Single(a => a.TaskId == G(1, 2));

        var overlapTech = second with { StartUtc = first.StartUtc, EndUtc = first.EndUtc };
        var allOverlap = result.Allocations.Select(a => a.TaskId == second.TaskId ? overlapTech : a).ToList();
        var overlapIssues = ProductionOptimizationEngine.ValidateAllocationPlacement(input, allOverlap, overlapTech, Monday);
        Assert.Contains(overlapIssues, i => i.Contains("already assigned", StringComparison.OrdinalIgnoreCase));

        var past = second with { StartUtc = Monday.AddDays(-1), EndUtc = Monday.AddDays(-1).AddMinutes(60) };
        Assert.Contains(ProductionOptimizationEngine.ValidateAllocationPlacement(
            input, [first, past], past, Monday), i => i.Contains("past", StringComparison.OrdinalIgnoreCase));

        var outsideCalendar = second with
        {
            StartUtc = Monday.AddHours(9), EndUtc = Monday.AddHours(10)
        };
        Assert.Contains(ProductionOptimizationEngine.ValidateAllocationPlacement(
            input, [first, outsideCalendar], outsideCalendar, Monday),
            i => i.Contains("outside", StringComparison.OrdinalIgnoreCase));

        var inactiveCell = second with { WorkcellId = G(3, 99), WorkcellName = "Inactive" };
        Assert.Contains(ProductionOptimizationEngine.ValidateAllocationPlacement(
            input, [first, inactiveCell], inactiveCell, Monday),
            i => i.Contains("workcell", StringComparison.OrdinalIgnoreCase));

        var wrongEquipment = first with { EquipmentId = G(4, 2), EquipmentName = "Other" };
        Assert.Contains(ProductionOptimizationEngine.ValidateAllocationPlacement(
            input, [wrongEquipment, second], wrongEquipment, Monday),
            i => i.Contains("equipment", StringComparison.OrdinalIgnoreCase));

        var unqualified = second with { TechnicianMembershipId = G(5, 9), TechnicianName = "Nobody" };
        Assert.Contains(ProductionOptimizationEngine.ValidateAllocationPlacement(
            input, [first, unqualified], unqualified, Monday),
            i => i.Contains("technician", StringComparison.OrdinalIgnoreCase));

        var lateSecond = second with
        {
            StartUtc = Monday.AddHours(9), EndUtc = Monday.AddHours(10)
        };
        var valid = second with
        {
            WorkcellId = G(3, 2), WorkcellName = "Cell B",
            StartUtc = Monday.AddHours(2), EndUtc = Monday.AddHours(3)
        };
        Assert.Empty(ProductionOptimizationEngine.ValidateAllocationPlacement(input, [first, valid], valid, Monday));
        Assert.NotEmpty(ProductionOptimizationEngine.ValidateAllocationPlacement(input, [first, lateSecond], lateSecond, Monday));
    }

    [Fact]
    public void Dependency_validation_catches_moves_before_predecessor()
    {
        var t1 = Task(1, minutes: 60);
        var t2 = Task(2, minutes: 60);
        var input = Input([t1, t2], deps: [new PlanningDependency(G(1, 2), G(1, 1))]);
        var result = Run(input);
        var first = result.Allocations.Single(a => a.TaskId == G(1, 1));
        var second = result.Allocations.Single(a => a.TaskId == G(1, 2));
        var early = second with { StartUtc = Monday, EndUtc = Monday.AddMinutes(60) };
        var issues = ProductionOptimizationEngine.ValidateAllocationPlacement(input, [first, early], early, Monday);
        Assert.Contains(issues, i => i.Contains("predecessor", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Recalculate_updates_lateness_and_metrics_after_manual_move()
    {
        var input = ManualScenario(out var result);
        var task = result.Allocations.Single(a => a.TaskId == G(1, 1));
        var moved = task with
        {
            StartUtc = Monday.AddHours(2), EndUtc = Monday.AddHours(3),
            IsManual = true, ManualReason = "Balancing"
        };
        var updated = result.Allocations.Select(a => a.TaskId == moved.TaskId ? moved : a).ToList();
        var recalculated = ProductionOptimizationEngine.Recalculate(input, result, updated);
        Assert.Contains(recalculated.Allocations, a => a.TaskId == moved.TaskId && a.IsManual
            && a.ManualReason == "Balancing" && a.StartUtc == moved.StartUtc);
        Assert.Equal(result.Allocations.Count, recalculated.Allocations.Count);
        Assert.Equal(recalculated.Allocations.Count, recalculated.Workload.Where(w => w.ResourceType == "Workcell").Sum(w => w.TaskCount));
    }

    [Fact]
    public void Percent_utilization_and_capacity_rows_reflect_allocations()
    {
        var input = Input([Task(1, minutes: 300)]);
        var result = Run(input);
        var row = Assert.Single(result.Capacity);
        // 7 calendar days = 5 UTC workdays x 540 working minutes.
        Assert.Equal(2700, row.AvailableMinutes);
        Assert.Equal(300, row.PlannedMinutes);
        Assert.Equal(2400, row.RemainingMinutes);
        Assert.NotNull(row.PlannedUtilizationPercent);
    }
}
