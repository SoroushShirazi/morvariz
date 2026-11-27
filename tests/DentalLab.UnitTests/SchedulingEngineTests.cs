// Phase 30: scheduler invariants over hand-computed scenarios.

using DentalLab.Application.Scheduling;

namespace DentalLab.UnitTests;

public sealed class SchedulingEngineTests
{
    private static readonly DateTimeOffset Monday = new(2026, 1, 5, 8, 0, 0, TimeSpan.Zero);
    private static readonly SchedulingCalendar Calendar = new([1, 2, 3, 4, 5], 480, 1020, 14);

    private static SchedulingTaskInput Task(int n, DateTimeOffset? due = null, int priority = 0) => new(
        Guid.Parse($"00000000-0000-0000-0000-00000000000{n}"),
        Guid.Parse($"10000000-0000-0000-0000-00000000000{n}"),
        $"C-{n}", $"Task {n}", "Standard", "Open", priority, Monday, due, null);

    private static SchedulingResource Cell(int n) =>
        new(Guid.Parse($"20000000-0000-0000-0000-00000000000{n}"), $"Cell {n}", null);

    private static SchedulingOutcome Run(
        IReadOnlyList<SchedulingTaskInput> tasks, IReadOnlyList<SchedulingResource> resources,
        IReadOnlyList<SchedulingDependency>? deps = null,
        IReadOnlyDictionary<Guid, string>? blocked = null,
        int minutes = 120) =>
        SchedulingEngine.Plan(new SchedulingInput(
            Monday, tasks, resources, deps ?? [], blocked ?? new Dictionary<Guid, string>(),
            [], minutes, Calendar));

    [Fact]
    public void One_resource_serializes_two_tasks()
    {
        var outcome = Run([Task(1), Task(2)], [Cell(1)]);
        Assert.Equal("Feasible", outcome.Status);
        Assert.Equal(2, outcome.Allocations.Count);
        var ordered = outcome.Allocations.OrderBy(a => a.StartUtc).ToList();
        Assert.Equal(Monday.AddHours(2), ordered[1].StartUtc);
        Assert.Equal(Monday.AddHours(4), ordered[1].EndUtc);
    }

    [Fact]
    public void Two_resources_run_in_parallel()
    {
        var outcome = Run([Task(1), Task(2)], [Cell(1), Cell(2)]);
        Assert.Equal(2, outcome.Allocations.Count);
        Assert.Single(outcome.Allocations.Select(a => a.StartUtc).Distinct());
        Assert.Equal(Monday, outcome.Allocations[0].StartUtc);
    }

    [Fact]
    public void Dependency_is_finish_to_start()
    {
        var t1 = Task(1);
        var t2 = Task(2);
        var outcome = Run([t1, t2], [Cell(1)], [new SchedulingDependency(t2.TaskId, t1.TaskId)]);
        var first = outcome.Allocations.Single(a => a.TaskId == t1.TaskId);
        var second = outcome.Allocations.Single(a => a.TaskId == t2.TaskId);
        Assert.True(second.StartUtc >= first.EndUtc);
        Assert.Equal(first.TaskId, second.AfterTaskId);
    }

    [Fact]
    public void Blocked_task_is_unscheduled_and_blocks_its_successor()
    {
        var t1 = Task(1);
        var t2 = Task(2);
        var outcome = Run([t1, t2], [Cell(1)],
            [new SchedulingDependency(t2.TaskId, t1.TaskId)],
            new Dictionary<Guid, string> { [t1.TaskId] = "quality-hold" });
        Assert.Empty(outcome.Allocations);
        Assert.Equal("Infeasible", outcome.Status);
        Assert.Contains(outcome.Unscheduled, u => u.TaskId == t1.TaskId && u.Code == "quality-hold");
        Assert.Contains(outcome.Unscheduled, u => u.TaskId == t2.TaskId && u.Code == "dependency-blocked");
    }

    [Fact]
    public void No_resource_means_infeasible_not_invented_capacity()
    {
        var outcome = Run([Task(1)], []);
        Assert.Equal("Infeasible", outcome.Status);
        Assert.Empty(outcome.Allocations);
        Assert.Contains(outcome.Unscheduled, u => u.Code == "no-resource");
    }

    [Fact]
    public void Work_spills_to_the_next_working_day_and_skips_the_weekend()
    {
        // 600 minutes from Friday 16:00 → 60 min Friday + 540 min Monday = Monday 17:00.
        var friday = new DateTimeOffset(2026, 1, 9, 16, 0, 0, TimeSpan.Zero);
        var outcome = SchedulingEngine.Plan(new SchedulingInput(
            friday, [Task(1)], [Cell(1)], [], new Dictionary<Guid, string>(), [], 600, Calendar));
        var allocation = Assert.Single(outcome.Allocations);
        Assert.Equal(new DateTimeOffset(2026, 1, 12, 17, 0, 0, TimeSpan.Zero), allocation.EndUtc);
        Assert.Equal(600, allocation.Minutes);
    }

    [Fact]
    public void Invalid_calendar_falls_back_with_a_warning()
    {
        var warnings = new List<string>();
        var calendar = SchedulingEngine.Normalize(new SchedulingCalendar([], 1020, 480, 0), warnings);
        Assert.Equal([1, 2, 3, 4, 5], calendar.Workdays);
        Assert.Equal(480, calendar.WindowStartMinute);
        Assert.Equal(1020, calendar.WindowEndMinute);
        Assert.Equal(1, calendar.HorizonDays);
        Assert.Equal(2, warnings.Count);
    }

    [Fact]
    public void Zero_minutes_still_produces_a_positive_interval()
    {
        var outcome = SchedulingEngine.Plan(new SchedulingInput(
            Monday, [Task(1)], [Cell(1)], [], new Dictionary<Guid, string>(), [], 0, Calendar));
        var allocation = Assert.Single(outcome.Allocations);
        Assert.True(allocation.EndUtc > allocation.StartUtc);
    }

    [Fact]
    public void Manual_pin_is_preserved_and_not_replanned()
    {
        var t1 = Task(1);
        var pinned = new SchedulingPinned(t1.TaskId, Cell(1).WorkcellId, "Cell 1",
            Monday.AddHours(5), Monday.AddHours(7), 120, null, "plan-assumption");
        var outcome = SchedulingEngine.Plan(new SchedulingInput(
            Monday, [t1], [Cell(1)], [], new Dictionary<Guid, string>(), [pinned], 120, Calendar));
        var allocation = Assert.Single(outcome.Allocations);
        Assert.Equal(Monday.AddHours(5), allocation.StartUtc);
        Assert.Equal(Monday.AddHours(7), allocation.EndUtc);
    }

    [Fact]
    public void Windows_Are_Utc_Locked_Across_Dst_Boundaries()
    {
        // Windows are UTC minutes-after-midnight: DST transitions elsewhere
        // must never shift them, and every instant keeps a zero offset.
        var cal = new SchedulingCalendar([1, 2, 3, 4, 5], 480, 1020, 14);
        // 2026-03-07 is a Saturday before the US spring-forward (2026-03-08).
        var beforeSpring = new DateTimeOffset(2026, 3, 7, 12, 0, 0, TimeSpan.Zero);
        var springNext = SchedulingEngine.NextWindowStart(beforeSpring, cal);
        Assert.Equal(new DateTimeOffset(2026, 3, 9, 8, 0, 0, TimeSpan.Zero), springNext);
        Assert.Equal(TimeSpan.Zero, springNext.Offset);
        // 2026-10-31 is a Saturday before the US fall-back (2026-11-01).
        var beforeFall = new DateTimeOffset(2026, 10, 31, 12, 0, 0, TimeSpan.Zero);
        var fallNext = SchedulingEngine.NextWindowStart(beforeFall, cal);
        Assert.Equal(new DateTimeOffset(2026, 11, 2, 8, 0, 0, TimeSpan.Zero), fallNext);
        Assert.Equal(TimeSpan.Zero, fallNext.Offset);
        // Identical 08:00-10:00 placements on both sides of each transition.
        Assert.Equal(new DateTimeOffset(2026, 3, 9, 10, 0, 0, TimeSpan.Zero),
            SchedulingEngine.AddWorking(new DateTimeOffset(2026, 3, 9, 8, 0, 0, TimeSpan.Zero), 120, cal));
        Assert.Equal(new DateTimeOffset(2026, 11, 2, 10, 0, 0, TimeSpan.Zero),
            SchedulingEngine.AddWorking(new DateTimeOffset(2026, 11, 2, 8, 0, 0, TimeSpan.Zero), 120, cal));
        var outcome = SchedulingEngine.Plan(new SchedulingInput(
            new DateTimeOffset(2026, 3, 9, 8, 0, 0, TimeSpan.Zero),
            [Task(1)], [Cell(1)], [], new Dictionary<Guid, string>(), [], 120, cal));
        var allocation = Assert.Single(outcome.Allocations);
        Assert.Equal(TimeSpan.Zero, allocation.StartUtc.Offset);
        Assert.Equal(TimeSpan.Zero, allocation.EndUtc.Offset);
        Assert.Equal(new DateTimeOffset(2026, 3, 9, 8, 0, 0, TimeSpan.Zero), allocation.StartUtc);
        Assert.Equal(new DateTimeOffset(2026, 3, 9, 10, 0, 0, TimeSpan.Zero), allocation.EndUtc);
    }

    [Fact]
    public void Horizon_Cuts_Off_Tasks_Beyond_The_Deadline()
    {
        // One planning day from Monday 08:00 (deadline Tuesday 08:00, window
        // 08:00-17:00): a 600-minute task needs until Tuesday 09:00, so it is
        // left unplanned with an itemized code instead of spilling past the
        // horizon.
        var oneDay = new SchedulingCalendar([1, 2, 3, 4, 5], 480, 1020, 1);
        var outcome = SchedulingEngine.Plan(new SchedulingInput(
            Monday, [Task(1)], [Cell(1)], [], new Dictionary<Guid, string>(), [], 600, oneDay));
        Assert.Empty(outcome.Allocations);
        var cut = Assert.Single(outcome.Unscheduled);
        Assert.Equal("horizon-exceeded", cut.Code);
        Assert.Equal("Infeasible", outcome.Status);
    }

    [Fact]
    public void Horizon_All_Fit_When_Within_The_Deadline()
    {
        var outcome = SchedulingEngine.Plan(new SchedulingInput(
            Monday, [Task(1), Task(2)], [Cell(1)], [], new Dictionary<Guid, string>(), [], 120,
            new SchedulingCalendar([1, 2, 3, 4, 5], 480, 1020, 1)));
        Assert.Equal("Feasible", outcome.Status);
        Assert.Equal(2, outcome.Allocations.Count);
        Assert.Empty(outcome.Unscheduled);
    }
}
