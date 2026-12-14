// Phase 30: deterministic finite-capacity list scheduler. This is a real
// capacity-constrained heuristic: operations are placed inside working windows
// on one capacity-1 resource, respecting precedence, hard blockers, pinned
// allocations, due dates and a planning horizon. It does not claim optimality.

namespace DentalLab.Application.Scheduling;

public sealed record SchedulingCalendar(
    int[] Workdays, int WindowStartMinute, int WindowEndMinute, int HorizonDays);

public sealed record SchedulingTaskInput(
    Guid TaskId,
    Guid CaseId,
    string CaseNumber,
    string Title,
    string Kind,
    string Status,
    int Priority,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? DueAtUtc,
    Guid? RequiredSkillId);

public sealed record SchedulingResource(Guid WorkcellId, string Name, Guid? BranchId);

public sealed record SchedulingDependency(Guid TaskId, Guid DependsOnTaskId);

public sealed record SchedulingPinned(
    Guid TaskId, Guid WorkcellId, string WorkcellName, DateTimeOffset StartUtc,
    DateTimeOffset EndUtc, int Minutes, Guid? AfterTaskId, string DurationSource);

public sealed record SchedulingInput(
    DateTimeOffset Now,
    IReadOnlyList<SchedulingTaskInput> Tasks,
    IReadOnlyList<SchedulingResource> Resources,
    IReadOnlyList<SchedulingDependency> Dependencies,
    IReadOnlyDictionary<Guid, string> BlockedCodes,
    IReadOnlyList<SchedulingPinned> Pinned,
    int AssumptionMinutes,
    SchedulingCalendar Calendar);

public sealed record SchedulingAllocationPlan(
    Guid TaskId,
    Guid CaseId,
    Guid WorkcellId,
    string WorkcellName,
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtc,
    int Minutes,
    Guid? AfterTaskId,
    string DurationSource,
    int LatenessMinutes);

public sealed record SchedulingUnscheduled(
    Guid TaskId,
    Guid CaseId,
    string CaseNumber,
    string Title,
    string Code,
    string Detail,
    DateTimeOffset? DueAtUtc);

public sealed record SchedulingOutcome(
    string Status,
    string AlgorithmVersion,
    IReadOnlyList<SchedulingAllocationPlan> Allocations,
    IReadOnlyList<SchedulingUnscheduled> Unscheduled,
    IReadOnlyList<string> Warnings,
    int TardinessMinutes,
    int MakespanMinutes);

public static class SchedulingEngine
{
    public const string AlgorithmVersion = "finite-capacity-list-v1";
    public const int MaxTasks = 500;

    public static SchedulingOutcome Plan(SchedulingInput input)
    {
        var warnings = new List<string>();
        var allocations = new List<SchedulingAllocationPlan>();
        var unscheduled = new List<SchedulingUnscheduled>();
        var tasks = input.Tasks.Take(MaxTasks).ToDictionary(t => t.TaskId);
        if (input.Tasks.Count > MaxTasks)
            warnings.Add($"Task limit {MaxTasks} reached; the remaining {input.Tasks.Count - MaxTasks} were not planned.");
        if (input.Resources.Count == 0)
            warnings.Add("No active workcell exists in this scope; nothing can be placed.");

        var calendar = Normalize(input.Calendar, warnings);
        var horizonEnd = input.Now.AddDays(calendar.HorizonDays);
        var resourceBusy = input.Resources.ToDictionary(
            r => r.WorkcellId, _ => new List<(DateTimeOffset Start, DateTimeOffset End)>());

        var scheduled = new Dictionary<Guid, DateTimeOffset>();
        var pinnedTasks = new HashSet<Guid>();

        // Locked pins are fixed facts: they keep their exact interval unless they
        // collide with another pin on the same workcell (a conflict — the later
        // pin is left unplanned with an itemized code) or reference work that is
        // no longer eligible. Predecessor conformance of every placed row —
        // pinned or automatic — is verified in the final pass below.
        foreach (var pin in input.Pinned.OrderBy(p => p.StartUtc).ThenBy(p => p.TaskId))
        {
            if (!tasks.ContainsKey(pin.TaskId))
            {
                warnings.Add($"Pinned task {pin.TaskId} is no longer eligible; the pin was ignored.");
                continue;
            }
            if (input.BlockedCodes.TryGetValue(pin.TaskId, out var pinBlock))
            {
                unscheduled.Add(new SchedulingUnscheduled(
                    pin.TaskId, tasks[pin.TaskId].CaseId, tasks[pin.TaskId].CaseNumber,
                    tasks[pin.TaskId].Title, pinBlock, DescribeBlock(pinBlock),
                    tasks[pin.TaskId].DueAtUtc));
                warnings.Add($"Pinned task {pin.TaskId} is under a hard constraint ({pinBlock}); the pin was ignored.");
                continue;
            }
            if (!resourceBusy.TryGetValue(pin.WorkcellId, out var busy))
            {
                unscheduled.Add(new SchedulingUnscheduled(
                    pin.TaskId, tasks[pin.TaskId].CaseId, tasks[pin.TaskId].CaseNumber,
                    tasks[pin.TaskId].Title, "no-eligible-resource",
                    "The pinned workcell is not active in this scope; the pin was ignored.",
                    tasks[pin.TaskId].DueAtUtc));
                warnings.Add($"Pinned task {pin.TaskId} references an inactive workcell; the pin was ignored.");
                continue;
            }
            var clash = busy.FirstOrDefault(b => pin.StartUtc < b.End && b.Start < pin.EndUtc);
            if (clash != default)
            {
                unscheduled.Add(new SchedulingUnscheduled(
                    pin.TaskId, tasks[pin.TaskId].CaseId, tasks[pin.TaskId].CaseNumber,
                    tasks[pin.TaskId].Title, "pinned-overlap",
                    $"Pinned allocation overlaps another pinned allocation on workcell {pin.WorkcellName} ({clash.Start:O}–{clash.End:O}).",
                    tasks[pin.TaskId].DueAtUtc));
                warnings.Add($"Pinned allocations overlap on workcell {pin.WorkcellName}; the later pin was left unplanned.");
                continue;
            }
            pinnedTasks.Add(pin.TaskId);
            scheduled[pin.TaskId] = pin.EndUtc;
            busy.Add((pin.StartUtc, pin.EndUtc));
            allocations.Add(new SchedulingAllocationPlan(
                pin.TaskId, tasks[pin.TaskId].CaseId, pin.WorkcellId, pin.WorkcellName,
                pin.StartUtc, pin.EndUtc, pin.Minutes, pin.AfterTaskId, pin.DurationSource,
                Lateness(tasks[pin.TaskId], pin.EndUtc)));
        }

        foreach (var task in input.Tasks.Where(t => !pinnedTasks.Contains(t.TaskId)))
        {
            var code = input.BlockedCodes.GetValueOrDefault(task.TaskId);
            if (code is not null)
            {
                unscheduled.Add(new SchedulingUnscheduled(
                    task.TaskId, task.CaseId, task.CaseNumber, task.Title, code,
                    DescribeBlock(code), task.DueAtUtc));
                continue;
            }
        }

        var dependencies = input.Dependencies
            .Where(d => tasks.ContainsKey(d.TaskId) && tasks.ContainsKey(d.DependsOnTaskId))
            .GroupBy(d => d.TaskId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.DependsOnTaskId).Distinct().ToList());
        var successors = input.Dependencies
            .Where(d => tasks.ContainsKey(d.TaskId) && tasks.ContainsKey(d.DependsOnTaskId))
            .GroupBy(d => d.DependsOnTaskId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.TaskId).Distinct().ToList());
        // Starts of the locked rows placed above; automatic predecessors of a
        // pinned successor must finish before the lock starts.
        var pinStarts = allocations.ToDictionary(a => a.TaskId, a => a.StartUtc);
        var blockedByDependency = new HashSet<Guid>();
        var placed = new HashSet<Guid>(pinnedTasks);
        var remaining = tasks.Values
            .Where(t => !pinnedTasks.Contains(t.TaskId) && !input.BlockedCodes.ContainsKey(t.TaskId))
            .ToList();

        var guard = 0;
        while (remaining.Count > 0 && guard++ <= MaxTasks * 2)
        {
            SchedulingTaskInput? next = null;
            foreach (var candidate in remaining)
            {
                var ready = dependencies.GetValueOrDefault(candidate.TaskId, []);
                if (ready.All(placed.Contains)) { next = candidate; if (next is not null) break; }
            }
            if (next is null)
            {
                // Any remaining task has a predecessor that is blocked or unscheduled.
                foreach (var task in remaining.ToList())
                {
                    var ready = dependencies.GetValueOrDefault(task.TaskId, []);
                    var blockedPred = ready.FirstOrDefault(p => input.BlockedCodes.ContainsKey(p));
                    var cycle = ready.All(placed.Contains) == false && ready.All(p => remaining.Any(x => x.TaskId == p));
                    unscheduled.Add(new SchedulingUnscheduled(
                        task.TaskId, task.CaseId, task.CaseNumber, task.Title,
                        blockedPred != Guid.Empty ? "dependency-blocked" : cycle ? "dependency-cycle" : "dependency-unscheduled",
                        blockedPred != Guid.Empty
                            ? "A required predecessor is blocked by a hard constraint."
                            : cycle
                                ? "A dependency cycle prevents ordering this task."
                                : "A required predecessor could not be scheduled.",
                        task.DueAtUtc));
                    blockedByDependency.Add(task.TaskId);
                }
                break;
            }

            var earliest = NextWindowStart(input.Now, calendar);
            foreach (var pred in dependencies.GetValueOrDefault(next.TaskId, []))
                if (scheduled.TryGetValue(pred, out var finish) && finish > earliest) earliest = finish;

            // A pinned successor fixes a deadline: automatic work must finish
            // before the locked row starts. When no working gap fits, the task
            // stays unplanned with an itemized code instead of inventing
            // capacity or breaking precedence.
            DateTimeOffset? latestEnd = null;
            foreach (var succ in successors.GetValueOrDefault(next.TaskId, []))
                if (pinStarts.TryGetValue(succ, out var succStart)
                    && (latestEnd is null || succStart < latestEnd))
                    latestEnd = succStart;

            SchedulingAllocationPlan? best = null;
            var predecessors = dependencies.GetValueOrDefault(next.TaskId, []);
            var afterTaskId = predecessors.Count == 0 ? (Guid?)null : predecessors[0];
            foreach (var resource in input.Resources.OrderBy(r => r.Name, StringComparer.Ordinal))
            {
                var slot = FindEarliestSlot(earliest, input.AssumptionMinutes, calendar,
                    resourceBusy[resource.WorkcellId], latestEnd, horizonEnd);
                if (slot is null) continue;
                var end = AddWorking(slot.Value, input.AssumptionMinutes, calendar);
                if (best is null || end < best.EndUtc)
                    best = new SchedulingAllocationPlan(
                        next.TaskId, next.CaseId, resource.WorkcellId, resource.Name,
                        slot.Value, end, input.AssumptionMinutes, afterTaskId,
                        "plan-assumption", Lateness(next, end));
            }

            if (best is null)
            {
                if (latestEnd.HasValue)
                    unscheduled.Add(new SchedulingUnscheduled(
                        next.TaskId, next.CaseId, next.CaseNumber, next.Title, "dependency-unscheduled",
                        $"A locked successor starts at {latestEnd.Value:O}; no working gap fits before it.",
                        next.DueAtUtc));
                else if (earliest > horizonEnd
                    || AddWorking(NextWindowStart(earliest, calendar), input.AssumptionMinutes, calendar) > horizonEnd)
                    unscheduled.Add(new SchedulingUnscheduled(
                        next.TaskId, next.CaseId, next.CaseNumber, next.Title, "horizon-exceeded",
                        $"Placement would end beyond the {calendar.HorizonDays}-day planning horizon.",
                        next.DueAtUtc));
                else
                    unscheduled.Add(new SchedulingUnscheduled(
                        next.TaskId, next.CaseId, next.CaseNumber, next.Title, "no-resource",
                        "No active workcell is available in this scope.", next.DueAtUtc));
            }
            else
            {
                allocations.Add(best);
                scheduled[next.TaskId] = best.EndUtc;
                resourceBusy[best.WorkcellId].Add((best.StartUtc, best.EndUtc));
                placed.Add(next.TaskId);
            }
            remaining.Remove(next);
        }

        var status = allocations.Count == 0 && unscheduled.Count > 0
            ? "Infeasible"
            : unscheduled.Count == 0 ? "Feasible" : allocations.Count > 0 ? "PartiallyFeasible" : "Infeasible";

        // Final pass: every placed row — pinned or automatic — must respect
        // finish-to-start precedence. Violations are surfaced as warnings here
        // (Optimize stays advisory); Submit/Publish re-validate and fail
        // closed with an itemized conflict.
        var starts = allocations.ToDictionary(a => a.TaskId, a => a.StartUtc);
        foreach (var dep in input.Dependencies
                     .Where(d => starts.ContainsKey(d.TaskId) && scheduled.ContainsKey(d.DependsOnTaskId)))
            if (scheduled[dep.DependsOnTaskId] > starts[dep.TaskId])
                warnings.Add($"Task {dep.TaskId} starts before predecessor {dep.DependsOnTaskId} finishes.");

        var tardiness = allocations.Sum(a => a.LatenessMinutes);
        var makespan = allocations.Count == 0 ? 0
            : (int)Math.Round((allocations.Max(a => a.EndUtc) - allocations.Min(a => a.StartUtc)).TotalMinutes);
        return new SchedulingOutcome(status, AlgorithmVersion, allocations, unscheduled,
            warnings, tardiness, Math.Max(0, makespan));
    }

    private static string DescribeBlock(string code) => code switch
    {
        "quality-hold" => "A mandatory quality hold is active on this work.",
        "task-blocked" => "The production task is recorded as blocked.",
        "missing-due-date" => "No authoritative due date is recorded; the task is not planned.",
        "no-eligible-resource" => "No active workcell matches this work scope.",
        "duration-unavailable" => "No duration assumption is available for this task.",
        "dependency-blocked" => "A required predecessor is blocked by a hard constraint.",
        "dependency-cycle" => "A dependency cycle prevents ordering this task.",
        "dependency-unscheduled" => "A required predecessor could not be scheduled.",
        "pinned-overlap" => "A locked allocation overlaps another locked allocation on the same workcell.",
        "horizon-exceeded" => "Placement would end beyond the planning horizon.",
        _ => code
    };

    /// <summary>Earliest working-time start at or after <paramref name="earliest"/>
    /// whose <paramref name="minutes"/> fit without overlapping <paramref name="busy"/>
    /// and finish no later than <paramref name="latestEnd"/> (pinned-successor
    /// deadline, when set) and <paramref name="horizonEnd"/>. Null when no gap
    /// satisfies every bound — the caller leaves the task unplanned.</summary>
    public static DateTimeOffset? FindEarliestSlot(
        DateTimeOffset earliest, int minutes, SchedulingCalendar calendar,
        List<(DateTimeOffset Start, DateTimeOffset End)> busy,
        DateTimeOffset? latestEnd, DateTimeOffset horizonEnd)
    {
        var start = NextWindowStart(earliest, calendar);
        for (var i = 0; i < 4000; i++)
        {
            var end = AddWorking(start, minutes, calendar);
            if ((latestEnd.HasValue && end > latestEnd.Value) || end > horizonEnd)
                return null;
            var clash = busy
                .OrderBy(b => b.Start)
                .FirstOrDefault(b => start < b.End && b.Start < end);
            if (clash == default) return start;
            start = NextWindowStart(clash.End, calendar);
            if (start > horizonEnd) return null;
        }
        return null;
    }

    public static SchedulingCalendar Normalize(SchedulingCalendar? calendar, List<string> warnings)
    {
        var workdays = (calendar?.Workdays ?? [1, 2, 3, 4, 5])
            .Where(d => d is >= 0 and <= 6).Distinct().OrderBy(d => d).ToArray();
        if (workdays.Length == 0)
        {
            workdays = [1, 2, 3, 4, 5];
            warnings.Add("No valid working day was configured; Monday-Friday was used as an explicit fallback.");
        }
        var start = Math.Clamp(calendar?.WindowStartMinute ?? 480, 0, 1439);
        var end = Math.Clamp(calendar?.WindowEndMinute ?? 1020, 1, 1440);
        if (end <= start)
        {
            start = 480; end = 1020;
            warnings.Add("The working window was invalid; 08:00-17:00 was used as an explicit fallback.");
        }
        var horizon = Math.Clamp(calendar?.HorizonDays ?? 14, 1, 90);
        return new SchedulingCalendar(workdays, start, end, horizon);
    }

    public static DateTimeOffset NextWindowStart(DateTimeOffset time, SchedulingCalendar calendar)
    {
        var cursor = time;
        for (var i = 0; i < 4000; i++)
        {
            if (!calendar.Workdays.Contains((int)cursor.DayOfWeek))
            {
                cursor = new DateTimeOffset(cursor.Date.AddDays(1), TimeSpan.Zero)
                    .AddMinutes(calendar.WindowStartMinute);
                continue;
            }
            var minute = (int)cursor.TimeOfDay.TotalMinutes;
            if (minute < calendar.WindowStartMinute)
                return new DateTimeOffset(cursor.Date, TimeSpan.Zero).AddMinutes(calendar.WindowStartMinute);
            if (minute < calendar.WindowEndMinute) return cursor;
            cursor = new DateTimeOffset(cursor.Date.AddDays(1), TimeSpan.Zero)
                .AddMinutes(calendar.WindowStartMinute);
        }
        return cursor;
    }

    public static DateTimeOffset AddWorking(DateTimeOffset start, int minutes, SchedulingCalendar calendar)
    {
        var cursor = NextWindowStart(start, calendar);
        var remaining = Math.Max(1, minutes);
        for (var i = 0; i < 4000 && remaining > 0; i++)
        {
            var minute = (int)cursor.TimeOfDay.TotalMinutes;
            var available = calendar.WindowEndMinute - minute;
            var take = Math.Min(available, remaining);
            cursor = cursor.AddMinutes(take);
            remaining -= take;
            if (remaining > 0) cursor = NextWindowStart(cursor, calendar);
        }
        return cursor;
    }

    private static int Lateness(SchedulingTaskInput task, DateTimeOffset end) =>
        task.DueAtUtc is { } due && end > due
            ? (int)Math.Ceiling((end - due).TotalMinutes)
            : 0;
}
