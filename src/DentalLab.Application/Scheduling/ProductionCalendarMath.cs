// Module 05: pure operating-calendar math shared by the optimization engine,
// capacity views and manual-move validation. Segments are half-open UTC
// intervals derived from local calendar shifts converted through their timezone.

using DentalLab.Domain.Scheduling;

namespace DentalLab.Application.Scheduling;

public sealed record CalendarSegment(DateTimeOffset StartUtc, DateTimeOffset EndUtc)
{
    public int Minutes => (int)Math.Round((EndUtc - StartUtc).TotalMinutes);
}

public static class ProductionCalendarMath
{
    public static readonly int[] FallbackWorkdays = [1, 2, 3, 4, 5];

    public static PlanningCalendar? ResolveCalendar(
        IReadOnlyList<PlanningCalendar> calendars, string scopeKind, Guid? scopeId, Guid? branchId)
    {
        if (scopeId.HasValue)
        {
            var resource = calendars.FirstOrDefault(c =>
                c.ScopeKind == scopeKind && c.ScopeId == scopeId.Value);
            if (resource is not null) return resource;
        }
        // Organization default: branch-specific default first, then org-wide.
        if (branchId.HasValue)
        {
            var branchDefault = calendars.FirstOrDefault(c =>
                c.ScopeKind == CalendarScopeKinds.Organization && c.ScopeId is null
                && c.BranchId == branchId.Value);
            if (branchDefault is not null) return branchDefault;
        }
        return calendars.FirstOrDefault(c =>
            c.ScopeKind == CalendarScopeKinds.Organization && c.ScopeId is null && c.BranchId is null);
    }

    public static (List<CalendarSegment> Segments, List<string> Warnings) BuildSegments(
        PlanningCalendar? calendar, DateTimeOffset horizonStart, DateTimeOffset horizonEnd,
        bool includeBreaks, string label)
    {
        var segments = new List<CalendarSegment>();
        var warnings = new List<string>();
        if (calendar is null)
        {
            // Explicit fallback matching the legacy scheduler: 08:00-17:00 UTC Mon-Fri.
            var day = horizonStart.UtcDateTime.Date;
            var endDay = horizonEnd.UtcDateTime.Date;
            for (var d = day; d <= endDay; d = d.AddDays(1))
            {
                if (!FallbackWorkdays.Contains((int)d.DayOfWeek)) continue;
                AddSegment(segments, horizonStart, horizonEnd,
                    new DateTimeOffset(d, TimeSpan.Zero).AddHours(8),
                    new DateTimeOffset(d, TimeSpan.Zero).AddHours(17));
            }
            warnings.Add($"{label}: no operating calendar configured; 08:00-17:00 UTC Mon-Fri fallback used.");
            return (segments.OrderBy(s => s.StartUtc).ToList(), warnings);
        }

        var tz = ResolveTimeZone(calendar.TimeZoneId);
        if (tz is null)
        {
            warnings.Add($"{label}: calendar timezone '{calendar.TimeZoneId}' could not be resolved; UTC was used.");
            tz = TimeZoneInfo.Utc;
        }
        var localStartDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(horizonStart, tz).DateTime);
        var localEndDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(horizonEnd, tz).DateTime);
        for (var date = localStartDate; date <= localEndDate; date = date.AddDays(1))
        {
            var exception = calendar.Exceptions.FirstOrDefault(e => e.Date == date);
            if (exception?.Kind == CalendarExceptionKinds.Closed) continue;
            var rows = new List<PlanningShiftInput>();
            if (exception is not null && exception.Kind is CalendarExceptionKinds.Open or CalendarExceptionKinds.Custom)
            {
                if (exception.StartMinute.HasValue && exception.EndMinute.HasValue)
                {
                    rows.Add(new PlanningShiftInput((int)date.DayOfWeek,
                        exception.StartMinute.Value, exception.EndMinute.Value,
                        exception.BreakStartMinute, exception.BreakEndMinute));
                }
                else if (exception.Kind == CalendarExceptionKinds.Open)
                {
                    rows.AddRange(calendar.Shifts.Where(s =>
                        s.DayOfWeek == (int)date.DayOfWeek && s.EndMinute > s.StartMinute));
                }
            }
            else
            {
                rows.AddRange(calendar.Shifts.Where(s =>
                    s.DayOfWeek == (int)date.DayOfWeek && s.EndMinute > s.StartMinute));
            }
            foreach (var shift in rows)
            {
                var start = ToUtc(date, shift.StartMinute, tz);
                var end = ToUtc(date, shift.EndMinute, tz);
                if (start is null || end is null || end <= start)
                {
                    warnings.Add($"{label}: a shift on {date:yyyy-MM-dd} falls in an invalid DST gap and was skipped.");
                    continue;
                }
                if (includeBreaks && shift.BreakStartMinute.HasValue && shift.BreakEndMinute.HasValue
                    && shift.BreakEndMinute > shift.BreakStartMinute
                    && shift.BreakStartMinute >= shift.StartMinute && shift.BreakEndMinute <= shift.EndMinute)
                {
                    var bStart = ToUtc(date, shift.BreakStartMinute.Value, tz);
                    var bEnd = ToUtc(date, shift.BreakEndMinute.Value, tz);
                    if (bStart is not null && bEnd is not null && bEnd > start && bStart < end)
                    {
                        AddSegment(segments, horizonStart, horizonEnd, start.Value, bStart.Value);
                        AddSegment(segments, horizonStart, horizonEnd, bEnd.Value, end.Value);
                        continue;
                    }
                }
                AddSegment(segments, horizonStart, horizonEnd, start.Value, end.Value);
            }
        }
        return (MergeAdjacent(segments), warnings);
    }

    public static int AvailableMinutes(IEnumerable<CalendarSegment> segments) =>
        segments.Sum(s => Math.Max(0, s.Minutes));

    public static List<CalendarSegment> Subtract(
        IEnumerable<CalendarSegment> availability, IEnumerable<CalendarSegment> blocked)
    {
        var result = availability.OrderBy(s => s.StartUtc).ToList();
        foreach (var block in blocked.OrderBy(b => b.StartUtc))
        {
            if (block.EndUtc <= block.StartUtc) continue;
            var next = new List<CalendarSegment>();
            foreach (var seg in result)
            {
                if (block.EndUtc <= seg.StartUtc || block.StartUtc >= seg.EndUtc)
                {
                    next.Add(seg);
                    continue;
                }
                if (block.StartUtc > seg.StartUtc)
                    next.Add(new CalendarSegment(seg.StartUtc, block.StartUtc));
                if (block.EndUtc < seg.EndUtc)
                    next.Add(new CalendarSegment(block.EndUtc, seg.EndUtc));
            }
            result = next;
        }
        return result;
    }

    public static List<CalendarSegment> Intersect(params IReadOnlyList<CalendarSegment>[] lists)
    {
        if (lists.Length == 0) return [];
        var current = Normalize(lists[0]);
        foreach (var raw in lists.Skip(1))
        {
            var next = Normalize(raw);
            var merged = new List<CalendarSegment>();
            int i = 0, j = 0;
            while (i < current.Count && j < next.Count)
            {
                var start = current[i].StartUtc > next[j].StartUtc ? current[i].StartUtc : next[j].StartUtc;
                var end = current[i].EndUtc < next[j].EndUtc ? current[i].EndUtc : next[j].EndUtc;
                if (end > start) merged.Add(new CalendarSegment(start, end));
                if (current[i].EndUtc <= next[j].EndUtc) i++; else j++;
            }
            current = merged;
            if (current.Count == 0) break;
        }
        return current;
    }

    public static (DateTimeOffset StartUtc, DateTimeOffset EndUtc)? FindSlot(
        IReadOnlyList<CalendarSegment> availability, int minutes, DateTimeOffset earliest)
    {
        var need = Math.Max(1, minutes);
        foreach (var seg in availability.OrderBy(s => s.StartUtc))
        {
            var start = seg.StartUtc > earliest ? seg.StartUtc : earliest;
            if (seg.EndUtc - start >= TimeSpan.FromMinutes(need))
                return (start, start.AddMinutes(need));
        }
        return null;
    }

    private static List<CalendarSegment> Normalize(IReadOnlyList<CalendarSegment> raw)
    {
        var merged = new List<CalendarSegment>();
        foreach (var seg in raw.Where(s => s.EndUtc > s.StartUtc).OrderBy(s => s.StartUtc))
        {
            if (merged.Count > 0 && seg.StartUtc <= merged[^1].EndUtc)
            {
                var last = merged[^1];
                if (seg.EndUtc > last.EndUtc)
                    merged[^1] = last with { EndUtc = seg.EndUtc };
            }
            else merged.Add(seg);
        }
        return merged;
    }

    private static List<CalendarSegment> MergeAdjacent(List<CalendarSegment> segments) => Normalize(segments);

    private static void AddSegment(
        List<CalendarSegment> output, DateTimeOffset horizonStart, DateTimeOffset horizonEnd,
        DateTimeOffset start, DateTimeOffset end)
    {
        var s = start < horizonStart ? horizonStart : start;
        var e = end > horizonEnd ? horizonEnd : end;
        if (e > s) output.Add(new CalendarSegment(s, e));
    }

    private static TimeZoneInfo? ResolveTimeZone(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return TimeZoneInfo.Utc;
        try { return TimeZoneInfo.FindSystemTimeZoneById(id.Trim()); }
        catch (TimeZoneNotFoundException) { return null; }
        catch (InvalidTimeZoneException) { return null; }
    }

    private static DateTimeOffset? ToUtc(DateOnly date, int minute, TimeZoneInfo tz)
    {
        try
        {
            var local = DateTime.SpecifyKind(
                date.ToDateTime(TimeOnly.MinValue).AddMinutes(Math.Clamp(minute, 0, 1440)), DateTimeKind.Unspecified);
            if (tz.IsInvalidTime(local)) return null;
            var utc = TimeZoneInfo.ConvertTimeToUtc(local, tz);
            return new DateTimeOffset(utc, TimeSpan.Zero);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
