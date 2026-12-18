// Module 05: operating calendars, workcell capacity profiles and planned
// resource unavailability. Configuration is separate from execution data and
// every mutation is permission-gated, validated and audited.

using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Scheduling.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Scheduling;

namespace DentalLab.Application.Scheduling;

public sealed class ProductionPlanningSetupService(
    IProductionOptimizationStore store,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    IAuditWriter audit,
    IClock clock)
{
    public async Task<Result<IReadOnlyList<CalendarView>>> ListCalendarsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<IReadOnlyList<CalendarView>>.Fail(Errors.Forbidden());
        var calendars = await store.ListCalendarsAsync(ctx.OrgId, false, ct);
        var ids = calendars.Select(c => c.CalendarId).ToList();
        var shifts = (await store.ListCalendarShiftsAsync(ctx.OrgId, ids, ct))
            .GroupBy(s => s.CalendarId).ToDictionary(g => g.Key, g => g.ToList());
        var exceptions = (await store.ListCalendarExceptionsAsync(ctx.OrgId, ids, ct))
            .GroupBy(e => e.CalendarId).ToDictionary(g => g.Key, g => g.ToList());
        return Result<IReadOnlyList<CalendarView>>.Ok(calendars
            .OrderBy(c => c.ScopeKind).ThenBy(c => c.Name).ThenBy(c => c.CalendarId)
            .Select(c => ToView(c, shifts.GetValueOrDefault(c.CalendarId) ?? [],
                exceptions.GetValueOrDefault(c.CalendarId) ?? [])).ToList());
    }

    public async Task<Result<CalendarView>> GetCalendarAsync(
        MembershipContext ctx, Guid calendarId, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<CalendarView>.Fail(Errors.Forbidden());
        var calendar = await store.GetCalendarAsync(ctx.OrgId, calendarId, ct);
        if (calendar is null || calendar.OrgId != ctx.OrgId)
            return Result<CalendarView>.Fail(Errors.NotFound("calendar", calendarId.ToString()));
        var shifts = await store.ListCalendarShiftsAsync(ctx.OrgId, [calendarId], ct);
        var exceptions = await store.ListCalendarExceptionsAsync(ctx.OrgId, [calendarId], ct);
        return Result<CalendarView>.Ok(ToView(calendar, shifts, exceptions));
    }

    public async Task<Result<CalendarView>> UpsertCalendarAsync(
        MembershipContext ctx, Guid? calendarId, CalendarUpsertInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<CalendarView>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CalendarView>.Fail(writable.Error!);
        var scopeKind = (input.ScopeKind ?? string.Empty).Trim();
        if (!CalendarScopeKinds.IsKnown(scopeKind))
            return Result<CalendarView>.Fail(Errors.Validation(
                "ScopeKind must be Organization, Workcell, Equipment or Membership."));
        Guid? scopeId = input.ScopeId;
        if (scopeKind == CalendarScopeKinds.Organization && scopeId.HasValue)
            return Result<CalendarView>.Fail(Errors.Validation("Organization calendars cannot target a ScopeId."));
        if (scopeKind != CalendarScopeKinds.Organization && scopeId is null)
            return Result<CalendarView>.Fail(Errors.Validation("Choose a ScopeId for a resource calendar."));
        Guid? branchId = scopeKind == CalendarScopeKinds.Organization ? input.BranchId : null;
        if (branchId.HasValue)
        {
            var branch = await orgs.GetBranchAsync(branchId.Value, ct);
            if (branch is null || branch.OrgId != ctx.OrgId)
                return Result<CalendarView>.Fail(Errors.NotFound("branch", branchId.Value.ToString()));
        }
        if (scopeId.HasValue)
        {
            var exists = scopeKind switch
            {
                CalendarScopeKinds.Workcell => (await store.ValidateWorkcellIdsAsync(ctx.OrgId, [scopeId.Value], ct)).Count == 1,
                CalendarScopeKinds.Equipment => (await store.ValidateEquipmentIdsAsync(ctx.OrgId, [scopeId.Value], ct)).Count == 1,
                CalendarScopeKinds.Membership => await MemberExistsAsync(ctx.OrgId, scopeId.Value, ct),
                _ => false
            };
            if (!exists) return Result<CalendarView>.Fail(Errors.NotFound("calendar-scope", scopeId.Value.ToString()));
        }
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is < 1 or > 120)
            return Result<CalendarView>.Fail(Errors.Validation("Calendar name is required (1-120 characters)."));
        var timeZoneId = string.IsNullOrWhiteSpace(input.TimeZoneId) ? "UTC" : input.TimeZoneId.Trim();
        if (timeZoneId.Length > 64)
            return Result<CalendarView>.Fail(Errors.Validation("TimeZoneId is limited to 64 characters."));
        try { _ = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId); }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        { return Result<CalendarView>.Fail(Errors.Validation($"Unknown timezone '{timeZoneId}'.")); }
        var shiftsInput = input.Shifts ?? [];
        if (shiftsInput.Count > 28)
            return Result<CalendarView>.Fail(Errors.Validation("A calendar supports at most 28 weekly shifts."));
        var normalizedShifts = new List<CalendarShift>();
        var byDay = shiftsInput.GroupBy(s => s.DayOfWeek);
        foreach (var g in byDay)
        {
            if (g.Key is < 0 or > 6)
                return Result<CalendarView>.Fail(Errors.Validation("Shift day of week must be 0 (Sunday) to 6 (Saturday)."));
            var ordered = g.OrderBy(s => s.StartMinute).ThenBy(s => s.EndMinute).ToList();
            int? previousEnd = null;
            foreach (var s in ordered)
            {
                if (s.StartMinute is < 0 or > 1438 || s.EndMinute is < 1 or > 1440 || s.EndMinute <= s.StartMinute)
                    return Result<CalendarView>.Fail(Errors.Validation("Shift start/end minutes are invalid (end must be after start)."));
                if (s.BreakStartMinute.HasValue != s.BreakEndMinute.HasValue)
                    return Result<CalendarView>.Fail(Errors.Validation("A shift break requires both start and end minutes."));
                if (s.BreakStartMinute.HasValue)
                {
                    if (s.BreakStartMinute < s.StartMinute || s.BreakEndMinute > s.EndMinute
                        || s.BreakEndMinute <= s.BreakStartMinute)
                        return Result<CalendarView>.Fail(Errors.Validation("Shift break must be inside the shift with end after start."));
                }
                if (previousEnd.HasValue && s.StartMinute < previousEnd.Value)
                    return Result<CalendarView>.Fail(Errors.Validation("Shifts on the same day cannot overlap."));
                previousEnd = s.EndMinute;
                normalizedShifts.Add(new CalendarShift
                {
                    ShiftId = Guid.NewGuid(), OrgId = ctx.OrgId,
                    DayOfWeek = s.DayOfWeek, StartMinute = s.StartMinute, EndMinute = s.EndMinute,
                    BreakStartMinute = s.BreakStartMinute, BreakEndMinute = s.BreakEndMinute, IsActive = true
                });
            }
        }
        var exceptionsInput = input.Exceptions ?? [];
        if (exceptionsInput.Count > 100)
            return Result<CalendarView>.Fail(Errors.Validation("A calendar supports at most 100 exceptions."));
        var normalizedExceptions = new List<CalendarException>();
        var seenDates = new HashSet<DateOnly>();
        foreach (var e in exceptionsInput.OrderBy(e => e.Date))
        {
            if (!seenDates.Add(e.Date))
                return Result<CalendarView>.Fail(Errors.Validation($"Duplicate calendar exception date {e.Date:yyyy-MM-dd}."));
            if (!CalendarExceptionKinds.IsKnown(e.Kind))
                return Result<CalendarView>.Fail(Errors.Validation("Exception Kind must be Closed, Open or Custom."));
            var hasStart = e.StartMinute.HasValue;
            var hasEnd = e.EndMinute.HasValue;
            if (e.Kind == CalendarExceptionKinds.Closed && (hasStart || hasEnd || e.BreakStartMinute.HasValue || e.BreakEndMinute.HasValue))
                return Result<CalendarView>.Fail(Errors.Validation("Closed exceptions cannot include custom hours."));
            if (e.Kind == CalendarExceptionKinds.Custom && (!hasStart || !hasEnd))
                return Result<CalendarView>.Fail(Errors.Validation("Custom exceptions require start and end minutes."));
            if (hasStart != hasEnd)
                return Result<CalendarView>.Fail(Errors.Validation("Exception start and end minutes must be provided together."));
            if (hasStart && (e.StartMinute is < 0 or > 1438 || e.EndMinute is < 1 or > 1440 || e.EndMinute <= e.StartMinute))
                return Result<CalendarView>.Fail(Errors.Validation("Exception start/end minutes are invalid."));
            if (e.BreakStartMinute.HasValue != e.BreakEndMinute.HasValue)
                return Result<CalendarView>.Fail(Errors.Validation("An exception break requires both start and end minutes."));
            if (e.BreakStartMinute.HasValue && hasStart && (e.BreakStartMinute < e.StartMinute
                || e.BreakEndMinute > e.EndMinute || e.BreakEndMinute <= e.BreakStartMinute))
                return Result<CalendarView>.Fail(Errors.Validation("Exception break must be inside the custom hours."));
            var reason = string.IsNullOrWhiteSpace(e.Reason) ? null : e.Reason.Trim();
            if (reason is { Length: > 200 })
                return Result<CalendarView>.Fail(Errors.Validation("Exception reason is limited to 200 characters."));
            normalizedExceptions.Add(new CalendarException
            {
                ExceptionId = Guid.NewGuid(), OrgId = ctx.OrgId, Date = e.Date, Kind = e.Kind,
                StartMinute = e.StartMinute, EndMinute = e.EndMinute,
                BreakStartMinute = e.BreakStartMinute, BreakEndMinute = e.BreakEndMinute, Reason = reason
            });
        }
        var existingAll = await store.ListCalendarsAsync(ctx.OrgId, false, ct);
        var duplicate = existingAll.FirstOrDefault(c =>
            (calendarId is null || c.CalendarId != calendarId.Value)
            && c.ScopeKind == scopeKind && c.ScopeId == scopeId && c.BranchId == branchId);
        if (duplicate is not null)
            return Result<CalendarView>.Fail(Errors.Conflict(
                "A calendar already exists for this scope; edit it instead of creating a duplicate."));

        ProductionCalendar calendar;
        var now = clock.UtcNow;
        var isNew = calendarId is null;
        if (calendarId is { } id)
        {
            var found = await store.GetCalendarAsync(ctx.OrgId, id, ct);
            if (found is null || found.OrgId != ctx.OrgId)
                return Result<CalendarView>.Fail(Errors.NotFound("calendar", id.ToString()));
            calendar = found;
        }
        else
        {
            calendar = new ProductionCalendar
            {
                CalendarId = Guid.NewGuid(), OrgId = ctx.OrgId, CreatedByMembershipId = ctx.MembershipId,
                CreatedAtUtc = now
            };
        }
        calendar.BranchId = branchId;
        calendar.ScopeKind = scopeKind;
        calendar.ScopeId = scopeId;
        calendar.Name = name;
        calendar.TimeZoneId = timeZoneId;
        calendar.IsActive = input.IsActive ?? true;
        calendar.UpdatedAtUtc = now;
        foreach (var s in normalizedShifts) s.CalendarId = calendar.CalendarId;
        foreach (var e in normalizedExceptions) e.CalendarId = calendar.CalendarId;
        if (isNew) await store.AddCalendarAsync(calendar, ct);
        else await store.UpdateCalendarAsync(calendar, ct);
        await store.ReplaceCalendarShiftsAsync(ctx.OrgId, calendar.CalendarId, normalizedShifts, ct);
        await store.ReplaceCalendarExceptionsAsync(ctx.OrgId, calendar.CalendarId, normalizedExceptions, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            isNew ? "production.calendar.created" : "production.calendar.updated",
            "production-calendar", calendar.CalendarId.ToString(), "success",
            detail: $"{scopeKind};shifts={normalizedShifts.Count};exceptions={normalizedExceptions.Count}", ct: ct);
        try { await store.SaveChangesAsync(ct); }
        catch (UniqueIndexConflictException)
        { return Result<CalendarView>.Fail(Errors.Conflict("The calendar changed concurrently; refresh and retry.")); }
        catch (ConcurrencyConflictException)
        { return Result<CalendarView>.Fail(Errors.Conflict("The calendar changed concurrently; refresh and retry.")); }
        return Result<CalendarView>.Ok(ToView(calendar, normalizedShifts, normalizedExceptions));
    }

    public async Task<Result<WorkcellProfileView>> SetWorkcellProfileAsync(
        MembershipContext ctx, Guid workcellId, WorkcellProfileInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<WorkcellProfileView>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<WorkcellProfileView>.Fail(writable.Error!);
        var cells = await store.GetWorkcellsAsync(ctx.OrgId, null, ct);
        var cell = cells.FirstOrDefault(c => c.WorkcellId == workcellId);
        if (cell is null) return Result<WorkcellProfileView>.Fail(Errors.NotFound("workcell", workcellId.ToString()));
        if (input.Capacity is < 1 or > 20)
            return Result<WorkcellProfileView>.Fail(Errors.Validation("Workcell capacity must be 1-20 parallel slots."));
        var unit = string.IsNullOrWhiteSpace(input.CapacityUnit) ? "parallel-slots" : input.CapacityUnit.Trim();
        if (unit.Length > 40)
            return Result<WorkcellProfileView>.Fail(Errors.Validation("Capacity unit is limited to 40 characters."));
        var notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();
        if (notes is { Length: > 500 })
            return Result<WorkcellProfileView>.Fail(Errors.Validation("Notes are limited to 500 characters."));
        var now = clock.UtcNow;
        await store.UpsertWorkcellProfileAsync(new WorkcellProfile
        {
            WorkcellId = workcellId, OrgId = ctx.OrgId, Capacity = input.Capacity,
            CapacityUnit = unit, Notes = notes, UpdatedByMembershipId = ctx.MembershipId,
            UpdatedAtUtc = now
        }, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "production.workcell.profile-updated", "workcell", workcellId.ToString(), "success",
            detail: $"capacity={input.Capacity};unit={unit}", ct: ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<WorkcellProfileView>.Fail(Errors.Conflict("The workcell profile changed concurrently; refresh and retry.")); }
        return Result<WorkcellProfileView>.Ok(new WorkcellProfileView(
            workcellId, cell.Name, cell.Category, cell.BranchId, cell.IsActive,
            input.Capacity, unit, notes, now.ToString("O")));
    }

    public async Task<Result<ResourceUnavailabilityView>> AddUnavailabilityAsync(
        MembershipContext ctx, ResourceUnavailabilityInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<ResourceUnavailabilityView>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ResourceUnavailabilityView>.Fail(writable.Error!);
        var kind = (input.ResourceKind ?? string.Empty).Trim();
        if (!UnavailabilityResourceKinds.IsKnown(kind))
            return Result<ResourceUnavailabilityView>.Fail(Errors.Validation(
                "ResourceKind must be Workcell, Equipment or Membership."));
        var exists = kind switch
        {
            UnavailabilityResourceKinds.Workcell => (await store.ValidateWorkcellIdsAsync(ctx.OrgId, [input.ResourceId], ct)).Count == 1,
            UnavailabilityResourceKinds.Equipment => (await store.ValidateEquipmentIdsAsync(ctx.OrgId, [input.ResourceId], ct)).Count == 1,
            UnavailabilityResourceKinds.Membership => await MemberExistsAsync(ctx.OrgId, input.ResourceId, ct),
            _ => false
        };
        if (!exists) return Result<ResourceUnavailabilityView>.Fail(Errors.NotFound("resource", input.ResourceId.ToString()));
        if (input.EndUtc <= input.StartUtc)
            return Result<ResourceUnavailabilityView>.Fail(Errors.Validation("End must be after start."));
        if (input.EndUtc - input.StartUtc > TimeSpan.FromDays(90))
            return Result<ResourceUnavailabilityView>.Fail(Errors.Validation("Unavailability is limited to 90 days."));
        var now = clock.UtcNow;
        if (input.EndUtc <= now)
            return Result<ResourceUnavailabilityView>.Fail(Errors.Validation("Unavailability must end in the future."));
        var reason = (input.Reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 500)
            return Result<ResourceUnavailabilityView>.Fail(Errors.Validation("Reason is required (3-500 characters)."));
        var block = new ResourceUnavailability
        {
            BlockId = Guid.NewGuid(), OrgId = ctx.OrgId, ResourceKind = kind, ResourceId = input.ResourceId,
            StartUtc = input.StartUtc, EndUtc = input.EndUtc, Reason = reason,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
        };
        await store.AddUnavailabilityAsync(block, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "production.unavailability.created", "resource-unavailability", block.BlockId.ToString(),
            "success", detail: $"{kind};{input.ResourceId};{input.StartUtc:O};{input.EndUtc:O}", ct: ct);
        await store.SaveChangesAsync(ct);
        var name = kind == UnavailabilityResourceKinds.Workcell
            ? (await store.GetWorkcellsAsync(ctx.OrgId, null, ct)).FirstOrDefault(w => w.WorkcellId == input.ResourceId)?.Name
            : null;
        return Result<ResourceUnavailabilityView>.Ok(new ResourceUnavailabilityView(
            block.BlockId, kind, input.ResourceId, name, input.StartUtc, input.EndUtc,
            reason, now.ToString("O")));
    }

    public async Task<Result<IReadOnlyList<ResourceUnavailabilityView>>> ListUnavailabilityAsync(
        MembershipContext ctx, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<IReadOnlyList<ResourceUnavailabilityView>>.Fail(Errors.Forbidden());
        var now = clock.UtcNow;
        var from = fromUtc ?? now;
        var to = toUtc ?? now.AddDays(14);
        if (to <= from) return Result<IReadOnlyList<ResourceUnavailabilityView>>.Fail(Errors.Validation("End must be after start."));
        if (to - from > TimeSpan.FromDays(95))
            return Result<IReadOnlyList<ResourceUnavailabilityView>>.Fail(Errors.Validation("Range is limited to 95 days."));
        var rows = await store.ListUnavailabilityAsync(ctx.OrgId, from, to, ct);
        var cellNames = (await store.GetWorkcellsAsync(ctx.OrgId, null, ct))
            .ToDictionary(c => c.WorkcellId, c => c.Name);
        return Result<IReadOnlyList<ResourceUnavailabilityView>>.Ok(rows.Select(r =>
            new ResourceUnavailabilityView(r.BlockId, r.ResourceKind, r.ResourceId,
                r.ResourceKind == UnavailabilityResourceKinds.Workcell
                    ? cellNames.GetValueOrDefault(r.ResourceId) : null,
                r.StartUtc, r.EndUtc, r.Reason, r.CreatedAtUtc.ToString("O"))).ToList());
    }

    public async Task<Result> RemoveUnavailabilityAsync(
        MembershipContext ctx, Guid blockId, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result.Fail(Errors.Forbidden());
        var block = await store.GetUnavailabilityAsync(ctx.OrgId, blockId, ct);
        if (block is null) return Result.Fail(Errors.NotFound("unavailability", blockId.ToString()));
        await store.RemoveUnavailabilityAsync(block, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "production.unavailability.removed", "resource-unavailability", blockId.ToString(),
            "success", detail: $"{block.ResourceKind};{block.ResourceId}", ct: ct);
        await store.SaveChangesAsync(ct);
        return Result.Ok();
    }

    private async Task<bool> MemberExistsAsync(Guid orgId, Guid membershipId, CancellationToken ct)
    {
        var m = await memberships.GetAsync(membershipId, ct);
        return m is not null && m.OrgId == orgId;
    }

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        if (org is null) return Result.Fail(Errors.NotFound("organization", orgId.ToString()));
        if (org.Status != DentalLab.Domain.Organization.OrgStatus.Active)
            return Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."));
        return Result.Ok();
    }

    private static CalendarView ToView(ProductionCalendar c,
        IReadOnlyList<CalendarShift> shifts, IReadOnlyList<CalendarException> exceptions) =>
        new(c.CalendarId, c.BranchId, c.ScopeKind, c.ScopeId, c.Name, c.TimeZoneId, c.IsActive,
            shifts.OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartMinute).Select(s =>
                new CalendarShiftView(s.ShiftId, s.DayOfWeek, s.StartMinute, s.EndMinute,
                    s.BreakStartMinute, s.BreakEndMinute, s.IsActive)).ToList(),
            exceptions.OrderBy(e => e.Date).Select(e => new CalendarExceptionView(
                e.ExceptionId, e.Date, e.Kind, e.StartMinute, e.EndMinute,
                e.BreakStartMinute, e.BreakEndMinute, e.Reason)).ToList(),
            c.UpdatedAtUtc.ToString("O"), Convert.ToBase64String(c.RowVersion));
}
