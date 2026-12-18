// Module 06: schedule/availability read adapter for workforce services and
// Module 05 integration. Reuses the existing scheduling calendar tables and
// ProductionCalendarMath rather than creating a second calendar system.

using System.Text.Json;
using DentalLab.Application.Scheduling;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Scheduling;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Workforce.Stores;

public sealed class EfWorkforceSchedulePort(OperationsDbContext db) : IWorkforceSchedulePort
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static string ResolveTimeZoneId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "UTC";
        try { return TimeZoneInfo.FindSystemTimeZoneById(value.Trim()).Id; }
        catch (TimeZoneNotFoundException) { return "UTC"; }
        catch (InvalidTimeZoneException) { return "UTC"; }
    }

    private async Task<(List<ProductionCalendar> Calendars, List<CalendarShift> Shifts, List<CalendarException> Exceptions, string OrgTimeZone)>
        LoadCalendarsAsync(Guid orgId, CancellationToken ct)
    {
        var org = await db.Organizations.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(o => o.OrgId == orgId, ct);
        var calendars = await db.ProductionCalendars.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.IsActive).OrderBy(c => c.CalendarId).ToListAsync(ct);
        var ids = calendars.Select(c => c.CalendarId).ToList();
        var shifts = ids.Count == 0 ? [] : await db.CalendarShifts.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId && ids.Contains(s.CalendarId) && s.IsActive).ToListAsync(ct);
        var exceptions = ids.Count == 0 ? [] : await db.CalendarExceptions.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId && ids.Contains(e.CalendarId)).ToListAsync(ct);
        return (calendars, shifts, exceptions, ResolveTimeZoneId(org?.TimeZone));
    }

    private static List<PlanningCalendar> ToPlanning(
        List<ProductionCalendar> calendars, List<CalendarShift> shifts, List<CalendarException> exceptions)
    {
        var sBy = shifts.GroupBy(s => s.CalendarId).ToDictionary(g => g.Key, g => g.ToList());
        var eBy = exceptions.GroupBy(e => e.CalendarId).ToDictionary(g => g.Key, g => g.ToList());
        return calendars.Select(c => new PlanningCalendar(
            c.CalendarId, c.BranchId, c.ScopeKind, c.ScopeId, c.TimeZoneId,
            (sBy.GetValueOrDefault(c.CalendarId) ?? [])
                .OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartMinute).ThenBy(s => s.EndMinute)
                .Select(s => new PlanningShiftInput(s.DayOfWeek, s.StartMinute, s.EndMinute,
                    s.BreakStartMinute, s.BreakEndMinute)).ToList(),
            (eBy.GetValueOrDefault(c.CalendarId) ?? [])
                .OrderBy(e => e.Date)
                .Select(e => new PlanningCalendarExceptionInput(e.Date, e.Kind,
                    e.StartMinute, e.EndMinute, e.BreakStartMinute, e.BreakEndMinute)).ToList()))
            .OrderBy(c => c.CalendarId).ToList();
    }

    public async Task<WorkforceScheduleBatch> GetScheduleContextAsync(
        Guid orgId, Guid? branchId, IReadOnlyCollection<Guid> membershipIds,
        DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default)
    {
        var (calendars, shifts, exceptions, orgTz) = await LoadCalendarsAsync(orgId, ct);
        var planning = ToPlanning(calendars, shifts, exceptions);
        var calendarNameById = calendars.ToDictionary(c => c.CalendarId, c => c.Name);
        var memberIds = membershipIds.Distinct().ToList();
        var members = memberIds.Count == 0 ? [] : await db.Memberships.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && memberIds.Contains(m.MembershipId)).ToListAsync(ct);
        var branchByMember = members.ToDictionary(m => m.MembershipId, m => m.BranchId);
        var result = new List<WorkforceMemberSchedule>();
        var allWarnings = new HashSet<string>(StringComparer.Ordinal);
        var anyFallback = false;
        foreach (var id in memberIds)
        {
            var memberBranch = branchByMember.TryGetValue(id, out var b) ? b : branchId;
            var cal = ProductionCalendarMath.ResolveCalendar(planning, CalendarScopeKinds.Membership, id, memberBranch)
                ?? ProductionCalendarMath.ResolveCalendar(planning, CalendarScopeKinds.Organization, null, memberBranch);
            var source = cal is null ? "fallback"
                : cal.ScopeKind == CalendarScopeKinds.Membership && cal.ScopeId == id ? "membership"
                : "organization";
            if (cal is null) anyFallback = true;
            var (withBreaks, warnWith) = ProductionCalendarMath.BuildSegments(
                cal, fromUtc, toUtc, includeBreaks: true, $"Technician {id:N}");
            var (withoutBreaks, warnWithout) = ProductionCalendarMath.BuildSegments(
                cal, fromUtc, toUtc, includeBreaks: false, $"Technician {id:N}");
            var warnings = warnWith.Concat(warnWithout).Distinct(StringComparer.Ordinal).ToList();
            foreach (var w in warnings) allWarnings.Add(w);
            var breakMinutes = Math.Max(0, ProductionCalendarMath.AvailableMinutes(withoutBreaks)
                - ProductionCalendarMath.AvailableMinutes(withBreaks));
            var shiftsView = cal is null
                ? Enumerable.Range(1, 5).Select(d => new WorkforceShiftInput(d, 480, 1020, null, null)).ToList()
                : cal.Shifts.Select(s => new WorkforceShiftInput(s.DayOfWeek, s.StartMinute, s.EndMinute,
                    s.BreakStartMinute, s.BreakEndMinute)).ToList();
            result.Add(new WorkforceMemberSchedule(
                id, source,
                withBreaks.Select(s => new WorkforceInterval(s.StartUtc, s.EndUtc)).ToList(),
                withoutBreaks.Select(s => new WorkforceInterval(s.StartUtc, s.EndUtc)).ToList(),
                breakMinutes, warnings,
                cal is null ? "Fallback 08:00-17:00 Mon-Fri" : calendarNameById.GetValueOrDefault(cal.CalendarId, "Calendar"),
                cal?.TimeZoneId ?? "UTC", shiftsView));
        }
        return new WorkforceScheduleBatch(orgId, orgTz, anyFallback, result,
            allWarnings.OrderBy(w => w, StringComparer.Ordinal).ToList());
    }

    public async Task<WorkforceMembershipCalendarView?> GetEffectiveCalendarAsync(
        Guid orgId, Guid membershipId, Guid? branchId, CancellationToken ct = default)
    {
        var (calendars, shifts, exceptions, orgTz) = await LoadCalendarsAsync(orgId, ct);
        var planning = ToPlanning(calendars, shifts, exceptions);
        var member = await db.Memberships.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(m => m.OrgId == orgId && m.MembershipId == membershipId, ct);
        var memberBranch = member?.BranchId ?? branchId;
        var cal = ProductionCalendarMath.ResolveCalendar(planning, CalendarScopeKinds.Membership, membershipId, memberBranch)
            ?? ProductionCalendarMath.ResolveCalendar(planning, CalendarScopeKinds.Organization, null, memberBranch);
        if (cal is null)
        {
            return new WorkforceMembershipCalendarView(null, "Fallback 08:00-17:00 UTC Mon-Fri", "UTC", false,
                [.. Enumerable.Range(1, 5).Select(d => new WorkforceShiftInput(d, 480, 1020, null, null))], []);
        }
        return new WorkforceMembershipCalendarView(
            cal.CalendarId, cal.ScopeKind == CalendarScopeKinds.Membership ? "Membership shift calendar" : "Organization default",
            cal.TimeZoneId, cal.ScopeKind == CalendarScopeKinds.Membership,
            cal.Shifts.Select(s => new WorkforceShiftInput(s.DayOfWeek, s.StartMinute, s.EndMinute,
                s.BreakStartMinute, s.BreakEndMinute)).ToList(),
            cal.Exceptions.Select(e => new WorkforceCalendarExceptionInput(e.Date, e.Kind,
                e.StartMinute, e.EndMinute, e.BreakStartMinute, e.BreakEndMinute, null)).ToList());
    }

    public async Task<Result> SaveMembershipCalendarAsync(
        Guid orgId, Guid membershipId, string name, string timeZoneId,
        IReadOnlyList<WorkforceShiftInput> shifts,
        IReadOnlyList<WorkforceCalendarExceptionInput> exceptions,
        Guid actorMembershipId, CancellationToken ct = default)
    {
        var resolvedTz = ResolveTimeZoneId(timeZoneId);
        var now = DateTimeOffset.UtcNow;
        var calendar = await db.ProductionCalendars.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.OrgId == orgId && c.ScopeKind == CalendarScopeKinds.Membership
                && c.ScopeId == membershipId, ct);
        if (calendar is null)
        {
            calendar = new ProductionCalendar
            {
                CalendarId = Guid.NewGuid(), OrgId = orgId, BranchId = null,
                ScopeKind = CalendarScopeKinds.Membership, ScopeId = membershipId,
                Name = name, TimeZoneId = resolvedTz, IsActive = true,
                CreatedByMembershipId = actorMembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
            };
            await db.ProductionCalendars.AddAsync(calendar, ct);
        }
        else
        {
            calendar.Name = name;
            calendar.TimeZoneId = resolvedTz;
            calendar.IsActive = true;
            calendar.UpdatedAtUtc = now;
        }
        var oldShifts = await db.CalendarShifts.IgnoreQueryFilters()
            .Where(s => s.OrgId == orgId && s.CalendarId == calendar.CalendarId).ToListAsync(ct);
        if (oldShifts.Count > 0) db.CalendarShifts.RemoveRange(oldShifts);
        var oldExceptions = await db.CalendarExceptions.IgnoreQueryFilters()
            .Where(e => e.OrgId == orgId && e.CalendarId == calendar.CalendarId).ToListAsync(ct);
        if (oldExceptions.Count > 0) db.CalendarExceptions.RemoveRange(oldExceptions);
        foreach (var s in shifts)
        {
            await db.CalendarShifts.AddAsync(new CalendarShift
            {
                ShiftId = Guid.NewGuid(), OrgId = orgId, CalendarId = calendar.CalendarId,
                DayOfWeek = s.DayOfWeek, StartMinute = s.StartMinute, EndMinute = s.EndMinute,
                BreakStartMinute = s.BreakStartMinute, BreakEndMinute = s.BreakEndMinute, IsActive = true
            }, ct);
        }
        foreach (var e in exceptions)
        {
            await db.CalendarExceptions.AddAsync(new CalendarException
            {
                ExceptionId = Guid.NewGuid(), OrgId = orgId, CalendarId = calendar.CalendarId,
                Date = e.Date, Kind = e.Kind, StartMinute = e.StartMinute, EndMinute = e.EndMinute,
                BreakStartMinute = e.BreakStartMinute, BreakEndMinute = e.BreakEndMinute, Reason = e.Reason
            }, ct);
        }
        return Result.Ok();
    }

    public async Task<List<WorkforceRunSnapshotRow>> ListRunsForRevalidationAsync(
        Guid orgId, CancellationToken ct = default)
    {
        var statuses = new[]
        {
            OptimizationRunStatuses.Published, OptimizationRunStatuses.Proposed,
            OptimizationRunStatuses.UnderReview, OptimizationRunStatuses.Approved
        };
        var runs = await db.OptimizationRuns.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && statuses.Contains(r.Status))
            .OrderByDescending(r => r.CreatedAtUtc).ThenBy(r => r.RunId).Take(100).ToListAsync(ct);
        var result = new List<WorkforceRunSnapshotRow>();
        foreach (var run in runs)
        {
            var allocations = ParseAllocations(run.ResultJson);
            result.Add(new WorkforceRunSnapshotRow(run.RunId, run.BranchId, run.Status,
                run.PublishedAtUtc, allocations));
        }
        return result;
    }

    private static List<WorkforceRunAllocationRow> ParseAllocations(string? resultJson)
    {
        var list = new List<WorkforceRunAllocationRow>();
        if (string.IsNullOrWhiteSpace(resultJson)) return list;
        try
        {
            using var doc = JsonDocument.Parse(resultJson);
            if (!doc.RootElement.TryGetProperty("allocations", out var allocs) || allocs.ValueKind != JsonValueKind.Array)
                return list;
            foreach (var a in allocs.EnumerateArray())
            {
                if (a.ValueKind != JsonValueKind.Object) continue;
                Guid GuidOf(params string[] names)
                {
                    foreach (var n in names)
                        if (a.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.String
                            && Guid.TryParse(p.GetString(), out var g)) return g;
                    return Guid.Empty;
                }
                Guid? NullableGuidOf(params string[] names)
                {
                    var g = GuidOf(names);
                    return g == Guid.Empty ? null : g;
                }
                string? StringOf(params string[] names)
                {
                    foreach (var n in names)
                        if (a.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.String) return p.GetString();
                    return null;
                }
                DateTimeOffset? DateOf(params string[] names)
                {
                    foreach (var n in names)
                        if (a.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.String
                            && DateTimeOffset.TryParse(p.GetString(), out var d)) return d;
                    return null;
                }
                var taskId = GuidOf("taskId");
                var start = DateOf("startUtc");
                var end = DateOf("endUtc");
                if (taskId == Guid.Empty || start is null || end is null) continue;
                list.Add(new WorkforceRunAllocationRow(
                    taskId, GuidOf("caseId"), StringOf("taskTitle") ?? "?",
                    GuidOf("workcellId"), StringOf("workcellName") ?? "?",
                    NullableGuidOf("technicianMembershipId"), NullableGuidOf("equipmentId"),
                    StringOf("operationKey"), StringOf("operationName"),
                    start.Value, end.Value,
                    a.TryGetProperty("minutes", out var mp) && mp.TryGetInt32(out var mins) ? mins
                        : Math.Max(0, (int)Math.Round((end.Value - start.Value).TotalMinutes)),
                    a.TryGetProperty("locked", out var lp) && lp.ValueKind == JsonValueKind.True,
                    a.TryGetProperty("isManual", out var ip) && ip.ValueKind == JsonValueKind.True));
            }
        }
        catch (JsonException) { /* malformed historical result is ignored safely */ }
        return list;
    }
}
