// Module 06: workforce availability workspace, approval workflow and shift
// assignment. Existing LeaveService owns leave/sick requests; existing
// ProductionCalendar tables own working windows/breaks. This service reuses
// both and only adds approved operational unavailability rows for other kinds.

using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Scheduling;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

public sealed class WorkforceAvailabilityService(
    IWorkforceManagementStore store,
    IWorkforceSchedulePort schedule,
    WorkforceRosterLoader loader,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    WorkforceRevalidationService revalidation,
    NotificationService notifications,
    IAuditWriter audit,
    IClock clock)
{
    private static bool CanRead(MembershipContext ctx, Guid subject) =>
        ctx.Has("workforce.read") || ctx.Has("users.read") || ctx.MembershipId == subject;

    private async Task<WorkforceMemberIdentityRow?> MemberAsync(Guid orgId, Guid membershipId, CancellationToken ct) =>
        await store.GetMemberIdentityAsync(orgId, membershipId, ct);

    private static string Iso(DateTimeOffset value) => value.UtcDateTime.ToString("O");

    private static string SafeLabel(string source) => source switch
    {
        "approved-leave" => "Approved leave",
        "approved-sick-leave" => "Approved leave",
        "availability-plannedabsence" => "Planned absence",
        "availability-training" => "Training",
        "availability-temporaryunavailability" => "Temporary unavailability",
        "availability-specialavailability" => "Special availability",
        "availability-unplannedabsence" => "Unplanned absence",
        "resource-unavailability" => "Resource unavailability",
        _ => "Unavailability"
    };

    private async Task<AvailabilityRecordView> ToViewAsync(
        MembershipContext ctx, TechnicianAvailability row, Dictionary<Guid, string> names, CancellationToken ct)
    {
        var requesterName = names.GetValueOrDefault(row.RequestedByMembershipId);
        var reviewerName = row.ReviewedByMembershipId is { } rid ? names.GetValueOrDefault(rid) : null;
        var canReview = ctx.Has("workforce.availability.manage")
            && row.RequestedByMembershipId != ctx.MembershipId
            && row.Status == AvailabilityStatuses.Submitted;
        var canSeeReason = ctx.MembershipId == row.RequestedByMembershipId || ctx.Has("workforce.availability.manage")
            || ctx.Has("workforce.manage");
        return new AvailabilityRecordView(
            row.AvailabilityId, row.MembershipId, names.GetValueOrDefault(row.MembershipId, "?"),
            row.Kind, Iso(row.StartUtc), Iso(row.EndUtc), row.TimeZoneId, row.Status,
            row.RequestedByMembershipId, requesterName, row.ReviewedByMembershipId, reviewerName,
            row.ReviewNote, row.Visibility, canSeeReason ? row.Reason : null, canReview,
            Iso(row.CreatedAtUtc), Iso(row.UpdatedAtUtc),
            RowVersionCodec.ToToken(row.RowVersion) ?? string.Empty);
    }

    private async Task<Result<TechnicianAvailability>> ValidateRequestAsync(
        MembershipContext ctx, Guid? existingId, Guid membershipId, string kind, DateTimeOffset start, DateTimeOffset end,
        string? timeZoneId, string? visibility, string? reason, CancellationToken ct)
    {
        if (await memberships.GetAsync(membershipId, ct) is null)
            return Result<TechnicianAvailability>.Fail(Errors.NotFound("technician", membershipId.ToString()));
        var member = await store.GetMemberIdentityAsync(ctx.OrgId, membershipId, ct);
        if (member is null) return Result<TechnicianAvailability>.Fail(Errors.NotFound("technician", membershipId.ToString()));
        if (member.MembershipStatus != "Active")
            return Result<TechnicianAvailability>.Fail(Errors.Forbidden("Only an active member can record availability."));
        if (!AvailabilityKinds.IsKnown(kind) || kind is AvailabilityKinds.ApprovedLeave or AvailabilityKinds.SickLeave)
            return Result<TechnicianAvailability>.Fail(Errors.Validation(
                "Kind must be PlannedAbsence, Training, TemporaryUnavailability, SpecialAvailability or UnplannedAbsence. Use the leave workflow for leave/sick requests."));
        if (end <= start) return Result<TechnicianAvailability>.Fail(Errors.Validation("End time must be after start time."));
        if (end - start > TimeSpan.FromDays(366))
            return Result<TechnicianAvailability>.Fail(Errors.Validation("An availability record cannot exceed 366 days."));
        var vis = (visibility ?? AvailabilityVisibilities.Operational).Trim();
        if (!AvailabilityVisibilities.IsKnown(vis))
            return Result<TechnicianAvailability>.Fail(Errors.Validation("Visibility must be Operational or Private."));
        var rz = WorkforceSupport.BlankToNull(reason);
        if (rz is { Length: > 500 }) return Result<TechnicianAvailability>.Fail(Errors.Validation("Reason is limited to 500 characters."));
        var tz = WorkforceSupport.ResolveTimeZone(WorkforceSupport.BlankToNull(timeZoneId));
        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            try { TimeZoneInfo.FindSystemTimeZoneById(timeZoneId.Trim()); tz = timeZoneId.Trim(); }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
            { return Result<TechnicianAvailability>.Fail(Errors.Validation("Unknown time zone.")); }
        }
        var existing = await store.ListAvailabilityAsync(ctx.OrgId, membershipId, null, null, ct);
        if (existing.Any(a => a.AvailabilityId != existingId && AvailabilityStatuses.IsActive(a.Status)
                && a.StartUtc < end && start < a.EndUtc))
            return Result<TechnicianAvailability>.Fail(Errors.Conflict(
                "This period overlaps an existing submitted or approved availability record."));
        // Overlap with approved leave is rejected using the organization timezone.
        var orgTz = await WorkforceSupport.OrgTimeZoneAsync(orgs, ctx.OrgId, ct);
        var fromDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(start, ResolveTz(orgTz)).DateTime);
        var toDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(end.AddSeconds(-1), ResolveTz(orgTz)).DateTime);
        var leaves = await store.ListLeavesAsync(ctx.OrgId, [membershipId], fromDate, toDate, approvedOnly: true, ct);
        foreach (var leave in leaves)
        {
            var (ls, le) = WorkforceSupport.LocalDateWindowUtc(leave.FromDate, leave.ToDate, orgTz);
            if (ls < end && start < le)
                return Result<TechnicianAvailability>.Fail(Errors.Conflict(
                    "This period overlaps an approved leave request."));
        }
        _ = ctx;
        var row = new TechnicianAvailability
        {
            AvailabilityId = existingId ?? Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = membershipId,
            Kind = kind, StartUtc = start, EndUtc = end, TimeZoneId = tz, Visibility = vis, Reason = rz
        };
        return Result<TechnicianAvailability>.Ok(row);
    }

    private static TimeZoneInfo ResolveTz(string id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException) { return TimeZoneInfo.Utc; }
    }

    public async Task<Result<IReadOnlyList<AvailabilityRecordView>>> ListRecordsAsync(
        MembershipContext ctx, Guid? membershipId = null, DateTimeOffset? fromUtc = null, DateTimeOffset? toUtc = null,
        CancellationToken ct = default)
    {
        if (membershipId is { } mid)
        {
            if (!CanRead(ctx, mid)) return Result<IReadOnlyList<AvailabilityRecordView>>.Fail(Errors.Forbidden());
            var m = await store.GetMemberIdentityAsync(ctx.OrgId, mid, ct);
            if (m is null) return Result<IReadOnlyList<AvailabilityRecordView>>.Fail(Errors.NotFound("technician", mid.ToString()));
            if (ctx.BranchId.HasValue && m.BranchId != ctx.BranchId)
                return Result<IReadOnlyList<AvailabilityRecordView>>.Fail(Errors.Forbidden());
        }
        else if (!ctx.Has("workforce.read") && !ctx.Has("users.read"))
            return Result<IReadOnlyList<AvailabilityRecordView>>.Fail(Errors.Forbidden());
        if (fromUtc.HasValue && toUtc.HasValue && toUtc <= fromUtc)
            return Result<IReadOnlyList<AvailabilityRecordView>>.Fail(Errors.Validation("Window end must be after start."));
        var rows = await store.ListAvailabilityAsync(ctx.OrgId, membershipId, fromUtc, toUtc, ct);
        var names = (await store.ListMemberIdentitiesAsync(ctx.OrgId, ct)).ToDictionary(m => m.MembershipId, m => m.DisplayName);
        var views = new List<AvailabilityRecordView>();
        foreach (var r in rows)
        {
            if (ctx.BranchId.HasValue)
            {
                var m = await store.GetMemberIdentityAsync(ctx.OrgId, r.MembershipId, ct);
                if (m is null || m.BranchId != ctx.BranchId) continue;
            }
            views.Add(await ToViewAsync(ctx, r, names, ct));
        }
        return Result<IReadOnlyList<AvailabilityRecordView>>.Ok(views);
    }

    public async Task<Result<AvailabilityRecordView>> RequestAsync(
        MembershipContext ctx, AvailabilityRequestInput input, CancellationToken ct = default)
    {
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<AvailabilityRecordView>.Fail(writable.Error);
        var target = input.MembershipId ?? ctx.MembershipId;
        if (target != ctx.MembershipId && !ctx.Has("workforce.availability.manage") && !ctx.Has("workforce.manage"))
            return Result<AvailabilityRecordView>.Fail(Errors.Forbidden());
        var validation = await ValidateRequestAsync(ctx, null, target, input.Kind, input.StartUtc, input.EndUtc,
            input.TimeZoneId, input.Visibility, input.Reason, ct);
        if (validation.IsFailure) return Result<AvailabilityRecordView>.Fail(validation.Error);
        var row = validation.Value;
        var now = clock.UtcNow;
        row.Status = input.Submit == false ? AvailabilityStatuses.Draft : AvailabilityStatuses.Submitted;
        row.RequestedByMembershipId = ctx.MembershipId;
        row.CreatedAtUtc = now;
        row.UpdatedAtUtc = now;
        await store.AddAvailabilityAsync(row, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.availability.requested",
            "availability", row.AvailabilityId, "success", $"member={target};kind={row.Kind};{Iso(row.StartUtc)}-{Iso(row.EndUtc)}", ct);
        if (row.Status == AvailabilityStatuses.Submitted)
        {
            var reviewers = await store.ListUserIdsForPermissionAsync(ctx.OrgId, "workforce.availability.manage", ct);
            await WorkforceSupport.SafeNotifyAsync(store, notifications, ctx.OrgId, reviewers,
                NotificationEvents.WorkforceAvailabilitySubmitted, "workforce", "availability",
                row.AvailabilityId, ctx.MembershipId, row.AvailabilityId.ToString("N"), ct);
            await WorkforceSupport.SafeNotifyMembershipAsync(store, memberships, notifications, ctx.OrgId,
                target, NotificationEvents.WorkforceAvailabilitySubmitted, "availability", row.AvailabilityId,
                ctx.MembershipId, row.AvailabilityId.ToString("N") + ":subject", ct);
        }
        var names = (await store.ListMemberIdentitiesAsync(ctx.OrgId, ct)).ToDictionary(m => m.MembershipId, m => m.DisplayName);
        return Result<AvailabilityRecordView>.Ok(await ToViewAsync(ctx, row, names, ct));
    }

    public async Task<Result<AvailabilityRecordView>> UpdateAsync(
        MembershipContext ctx, Guid availabilityId, AvailabilityUpdateInput input, CancellationToken ct = default)
    {
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<AvailabilityRecordView>.Fail(writable.Error);
        var row = await store.GetAvailabilityAsync(ctx.OrgId, availabilityId, ct);
        if (row is null) return Result<AvailabilityRecordView>.Fail(Errors.NotFound("availability", availabilityId.ToString()));
        if (row.RequestedByMembershipId != ctx.MembershipId
            && !ctx.Has("workforce.availability.manage") && !ctx.Has("workforce.manage"))
            return Result<AvailabilityRecordView>.Fail(Errors.Forbidden());
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<AvailabilityRecordView>.Fail(Errors.Conflict("Availability record changed concurrently; reload and retry."));
        if (row.Status is not (AvailabilityStatuses.Draft or AvailabilityStatuses.Submitted))
            return Result<AvailabilityRecordView>.Fail(Errors.Conflict($"Only draft or submitted availability can be edited (current: {row.Status})."));
        var validation = await ValidateRequestAsync(ctx, availabilityId, row.MembershipId, input.Kind,
            input.StartUtc, input.EndUtc, row.TimeZoneId, input.Visibility, input.Reason, ct);
        if (validation.IsFailure) return Result<AvailabilityRecordView>.Fail(validation.Error);
        var updated = validation.Value;
        row.Kind = updated.Kind;
        row.StartUtc = updated.StartUtc;
        row.EndUtc = updated.EndUtc;
        row.TimeZoneId = updated.TimeZoneId;
        row.Visibility = updated.Visibility;
        row.Reason = updated.Reason;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateAvailabilityAsync(row, ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<AvailabilityRecordView>.Fail(Errors.Conflict("Availability record changed concurrently; reload and retry.")); }
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.availability.updated",
            "availability", row.AvailabilityId, "success", $"kind={row.Kind}", ct);
        var names = (await store.ListMemberIdentitiesAsync(ctx.OrgId, ct)).ToDictionary(m => m.MembershipId, m => m.DisplayName);
        return Result<AvailabilityRecordView>.Ok(await ToViewAsync(ctx, row, names, ct));
    }

    public Task<Result<AvailabilityRecordView>> ApproveAsync(
        MembershipContext ctx, Guid availabilityId, AvailabilityDecisionInput input, CancellationToken ct = default) =>
        DecideAsync(ctx, availabilityId, input, true, ct);

    public Task<Result<AvailabilityRecordView>> RejectAsync(
        MembershipContext ctx, Guid availabilityId, AvailabilityDecisionInput input, CancellationToken ct = default) =>
        DecideAsync(ctx, availabilityId, input, false, ct);

    private async Task<Result<AvailabilityRecordView>> DecideAsync(
        MembershipContext ctx, Guid availabilityId, AvailabilityDecisionInput input, bool approve, CancellationToken ct)
    {
        if (!ctx.Has("workforce.availability.manage"))
            return Result<AvailabilityRecordView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<AvailabilityRecordView>.Fail(writable.Error);
        var row = await store.GetAvailabilityAsync(ctx.OrgId, availabilityId, ct);
        if (row is null) return Result<AvailabilityRecordView>.Fail(Errors.NotFound("availability", availabilityId.ToString()));
        if (row.RequestedByMembershipId == ctx.MembershipId)
            return Result<AvailabilityRecordView>.Fail(Errors.Forbidden("Requesters cannot approve or reject their own availability record."));
        if (row.Status != AvailabilityStatuses.Submitted)
            return Result<AvailabilityRecordView>.Fail(Errors.Conflict($"Only submitted requests can be reviewed (current: {row.Status})."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<AvailabilityRecordView>.Fail(Errors.Conflict("Availability record changed concurrently; reload and retry."));
        var note = WorkforceSupport.BlankToNull(input.Note);
        if (!approve && (note is null || note.Length is < 3 or > 500))
            return Result<AvailabilityRecordView>.Fail(Errors.Validation("A rejection note is required (3-500 characters)."));
        if (note is { Length: > 500 })
            return Result<AvailabilityRecordView>.Fail(Errors.Validation("Review note is limited to 500 characters."));
        row.Status = approve ? AvailabilityStatuses.Approved : AvailabilityStatuses.Rejected;
        row.ReviewedByMembershipId = ctx.MembershipId;
        row.ReviewNote = note;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateAvailabilityAsync(row, ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<AvailabilityRecordView>.Fail(Errors.Conflict("Availability record changed concurrently; reload and retry.")); }
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId,
            approve ? "workforce.availability.approved" : "workforce.availability.rejected",
            "availability", row.AvailabilityId, "success", $"member={row.MembershipId};{note}", ct);
        await WorkforceSupport.SafeNotifyMembershipAsync(store, memberships, notifications, ctx.OrgId,
            row.MembershipId, NotificationEvents.WorkforceAvailabilityDecided, "availability", row.AvailabilityId,
            ctx.MembershipId, $"{row.AvailabilityId:N}:{(approve ? "approved" : "rejected")}", ct);
        if (approve)
        {
            try
            {
                await revalidation.RevalidateForMembershipAsync(ctx.OrgId, ctx.MembershipId, row.MembershipId,
                    "availability-approved", $"Approved {row.Kind} {Iso(row.StartUtc)}-{Iso(row.EndUtc)}", ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { /* non-blocking review marker */ }
        }
        var names = (await store.ListMemberIdentitiesAsync(ctx.OrgId, ct)).ToDictionary(m => m.MembershipId, m => m.DisplayName);
        return Result<AvailabilityRecordView>.Ok(await ToViewAsync(ctx, row, names, ct));
    }

    private static int OverlapMinutes(IReadOnlyList<WorkforceInterval> windows, IReadOnlyList<WorkforceUnavailableFact> unavail)
    {
        var total = 0;
        foreach (var w in windows)
        {
            foreach (var u in unavail)
            {
                var start = u.StartUtc > w.StartUtc ? u.StartUtc : w.StartUtc;
                var end = u.EndUtc < w.EndUtc ? u.EndUtc : w.EndUtc;
                if (end > start) total += (int)Math.Round((end - start).TotalMinutes);
            }
        }
        return Math.Max(0, total);
    }

    private static int SumMinutes(IReadOnlyList<WorkforceInterval> intervals) =>
        intervals.Sum(i => (int)Math.Round((i.EndUtc - i.StartUtc).TotalMinutes));

    public async Task<Result<WorkforceAvailabilityBoardView>> GetBoardAsync(
        MembershipContext ctx, DateTimeOffset? fromUtc = null, DateTimeOffset? toUtc = null,
        Guid? branchId = null, Guid? departmentId = null, Guid? workcellId = null, CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.read") && !ctx.Has("users.read"))
            return Result<WorkforceAvailabilityBoardView>.Fail(Errors.Forbidden());
        if (ctx.BranchId.HasValue && branchId.HasValue && ctx.BranchId != branchId)
            return Result<WorkforceAvailabilityBoardView>.Fail(Errors.Forbidden("Branch-scoped members may only read their own branch."));
        var effectiveBranch = ctx.BranchId ?? branchId;
        var now = clock.UtcNow;
        var from = fromUtc ?? now;
        var to = toUtc ?? from.AddDays(7);
        if (to <= from) return Result<WorkforceAvailabilityBoardView>.Fail(Errors.Validation("Window end must be after start."));
        if (to - from > TimeSpan.FromDays(31))
            return Result<WorkforceAvailabilityBoardView>.Fail(Errors.Validation("Availability window is limited to 31 days."));
        var roster = await loader.LoadRosterAsync(ctx.OrgId, ct);
        var members = roster.Members.Where(m => m.MembershipStatus == "Active" && !roster.PortalMembershipIds.Contains(m.MembershipId))
            .Where(m => effectiveBranch is null || m.BranchId == null || m.BranchId == effectiveBranch.Value)
            .Where(m => departmentId is null || roster.Profiles.GetValueOrDefault(m.MembershipId)?.PrimaryDepartmentId == departmentId
                || roster.OrgUnitMembers.Any(l => l.OrgUnitId == departmentId && l.MembershipId == m.MembershipId))
            .Where(m => workcellId is null || roster.WorkcenterAssignments.Any(a => a.MembershipId == m.MembershipId
                && a.WorkcellId == workcellId && a.EffectiveToUtc == null && a.EndedAtUtc == null))
            .OrderBy(m => m.DisplayName, StringComparer.OrdinalIgnoreCase).Take(200).ToList();
        var ids = members.Select(m => m.MembershipId).ToList();
        var batch = await schedule.GetScheduleContextAsync(ctx.OrgId, effectiveBranch, ids, from, to, ct);
        var scheduleBy = batch.Members.ToDictionary(m => m.MembershipId);
        var unavail = await loader.LoadUnavailableByMemberAsync(ctx.OrgId, ids, from, to, ct);
        var rows = new List<TechnicianAvailabilityBoardRow>();
        var unitById = roster.OrgUnits.ToDictionary(u => u.OrgUnitId);
        var cellById = roster.Workcells.ToDictionary(w => w.WorkcellId);
        foreach (var m in members)
        {
            var profile = roster.Profiles.GetValueOrDefault(m.MembershipId);
            var facts = unavail.GetValueOrDefault(m.MembershipId) ?? [];
            var ms = scheduleBy.GetValueOrDefault(m.MembershipId);
            var withBreaks = ms?.WithBreaks ?? [];
            var gross = ms is null ? 0 : SumMinutes(ms.WithoutBreaks);
            var breakMin = ms?.BreakMinutes ?? 0;
            var withinWorking = OverlapMinutes(withBreaks, facts);
            var available = Math.Max(0, SumMinutes(withBreaks) - withinWorking);
            var unavailableMin = Math.Max(0, SumMinutes(withBreaks) - available);
            var deptName = profile?.PrimaryDepartmentId is { } did ? unitById.GetValueOrDefault(did)?.Name : null;
            var cellName = profile?.PrimaryWorkcellId is { } cid ? cellById.GetValueOrDefault(cid)?.Name : null;
            var blocks = facts.Select(f => new AvailabilityBlockView(
                m.MembershipId, m.DisplayName, f.Source, f.Source, "Approved", Iso(f.StartUtc), Iso(f.EndUtc),
                SafeLabel(f.Source), false)).ToList();
            rows.Add(new TechnicianAvailabilityBoardRow(
                m.MembershipId, m.DisplayName,
                profile?.OperationalStatus ?? WorkforceOperationalStatuses.Active, deptName, cellName,
                ms?.CalendarName ?? "Fallback 08:00-17:00 Mon-Fri", ms?.TimeZoneId ?? batch.DefaultTimeZoneId,
                (ms?.Shifts ?? []).Select(s => new WorkforceShiftView(s.DayOfWeek, s.StartMinute, s.EndMinute,
                    s.BreakStartMinute, s.BreakEndMinute)).ToList(),
                gross, breakMin, unavailableMin, available, blocks));
        }
        var names = roster.Members.ToDictionary(m => m.MembershipId, m => m.DisplayName);
        var records = (await store.ListAvailabilityAsync(ctx.OrgId, null, from, to, ct))
            .Where(r => ids.Contains(r.MembershipId) && r.Status != AvailabilityStatuses.Cancelled)
            .OrderByDescending(r => r.StartUtc).ThenBy(r => r.AvailabilityId)
            .Select(r => new AvailabilityRecordView(
                r.AvailabilityId, r.MembershipId, names.GetValueOrDefault(r.MembershipId, "?"), r.Kind,
                Iso(r.StartUtc), Iso(r.EndUtc), r.TimeZoneId, r.Status, r.RequestedByMembershipId,
                names.GetValueOrDefault(r.RequestedByMembershipId),
                r.ReviewedByMembershipId, r.ReviewedByMembershipId is { } rid ? names.GetValueOrDefault(rid) : null,
                r.ReviewNote, r.Visibility,
                ctx.MembershipId == r.RequestedByMembershipId || ctx.Has("workforce.availability.manage") ? r.Reason : null,
                ctx.Has("workforce.availability.manage") && r.RequestedByMembershipId != ctx.MembershipId
                    && r.Status == AvailabilityStatuses.Submitted,
                Iso(r.CreatedAtUtc), Iso(r.UpdatedAtUtc), RowVersionCodec.ToToken(r.RowVersion) ?? string.Empty)).ToList();
        var orgTz = batch.DefaultTimeZoneId;
        var fromDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(from, ResolveTz(orgTz)).DateTime);
        var toDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(to, ResolveTz(orgTz)).DateTime);
        var leaves = await store.ListLeavesAsync(ctx.OrgId, ids, fromDate, toDate, approvedOnly: true, ct);
        var leaveViews = leaves.Select(l => new LeaveRequestRefView(l.RequestId, l.MembershipId,
            names.GetValueOrDefault(l.MembershipId, "?"), l.Kind.ToString(), l.FromDate, l.ToDate,
            l.Status.ToString(), null)).ToList();
        var notes = new List<string>
        {
            "Operational availability only; private reasons are never returned to planners.",
            "Unavailability aggregates approved leave requests, approved workforce availability and Module 05 resource unavailability."
        };
        if (batch.FallbackUsed) notes.Add("At least one technician has no configured operating calendar; explicit 08:00-17:00 UTC Mon-Fri fallback applied.");
        return Result<WorkforceAvailabilityBoardView>.Ok(new WorkforceAvailabilityBoardView(
            now, from, to, rows, records, leaveViews, notes));
    }

    public async Task<Result<WorkforceShiftAssignmentView>> GetShiftsAsync(
        MembershipContext ctx, Guid membershipId, CancellationToken ct = default)
    {
        if (!CanRead(ctx, membershipId)) return Result<WorkforceShiftAssignmentView>.Fail(Errors.Forbidden());
        var member = await store.GetMemberIdentityAsync(ctx.OrgId, membershipId, ct);
        if (member is null) return Result<WorkforceShiftAssignmentView>.Fail(Errors.NotFound("technician", membershipId.ToString()));
        if (ctx.BranchId.HasValue && member.BranchId != ctx.BranchId)
            return Result<WorkforceShiftAssignmentView>.Fail(Errors.Forbidden());
        var cal = await schedule.GetEffectiveCalendarAsync(ctx.OrgId, membershipId, ctx.BranchId, ct);
        if (cal is null) return Result<WorkforceShiftAssignmentView>.Fail(Errors.NotFound("calendar", membershipId.ToString()));
        return Result<WorkforceShiftAssignmentView>.Ok(new WorkforceShiftAssignmentView(
            membershipId, member.DisplayName, cal.CalendarId, cal.Name, cal.TimeZoneId, cal.IsMembershipScoped,
            cal.Shifts.Select(s => new WorkforceShiftView(s.DayOfWeek, s.StartMinute, s.EndMinute,
                s.BreakStartMinute, s.BreakEndMinute)).ToList(),
            cal.Exceptions.Select(e => new WorkforceCalendarExceptionView(e.Date, e.Kind, e.StartMinute,
                e.EndMinute, e.BreakStartMinute, e.BreakEndMinute)).ToList()));
    }

    public async Task<Result<WorkforceShiftAssignmentView>> SaveShiftsAsync(
        MembershipContext ctx, Guid membershipId, WorkforceShiftAssignmentInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.availability.manage") && !ctx.Has("workforce.manage"))
            return Result<WorkforceShiftAssignmentView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<WorkforceShiftAssignmentView>.Fail(writable.Error);
        var member = await store.GetMemberIdentityAsync(ctx.OrgId, membershipId, ct);
        if (member is null) return Result<WorkforceShiftAssignmentView>.Fail(Errors.NotFound("technician", membershipId.ToString()));
        if (ctx.BranchId.HasValue && member.BranchId != ctx.BranchId)
            return Result<WorkforceShiftAssignmentView>.Fail(Errors.Forbidden());
        var name = WorkforceSupport.BlankToNull(input.Name);
        if (name is null || name.Length > 120)
            return Result<WorkforceShiftAssignmentView>.Fail(Errors.Validation("Calendar name is required (max 120)."));
        var tz = WorkforceSupport.BlankToNull(input.TimeZoneId);
        if (tz is null) return Result<WorkforceShiftAssignmentView>.Fail(Errors.Validation("Time zone is required."));
        try { TimeZoneInfo.FindSystemTimeZoneById(tz); }
        catch (Exception tzError) when (tzError is TimeZoneNotFoundException or InvalidTimeZoneException)
        { return Result<WorkforceShiftAssignmentView>.Fail(Errors.Validation("Unknown time zone id.")); }
        if (input.Shifts is null || input.Shifts.Count is < 1 or > 21)
            return Result<WorkforceShiftAssignmentView>.Fail(Errors.Validation("Provide 1-21 weekly shift windows."));
        foreach (var s in input.Shifts)
        {
            if (s.DayOfWeek is < 0 or > 6) return Result<WorkforceShiftAssignmentView>.Fail(Errors.Validation("Shift day must be 0-6 (Sunday-Saturday)."));
            if (s.StartMinute is < 0 or > 1440 || s.EndMinute is < 1 or > 1440 || s.EndMinute <= s.StartMinute)
                return Result<WorkforceShiftAssignmentView>.Fail(Errors.Validation("Shift start/end minutes are invalid (end must be after start within 0-1440)."));
            if ((s.BreakStartMinute is null) != (s.BreakEndMinute is null))
                return Result<WorkforceShiftAssignmentView>.Fail(Errors.Validation("Shift break needs both start and end minutes."));
            if (s.BreakStartMinute is { } bs && s.BreakEndMinute is { } be
                && (bs < s.StartMinute || be > s.EndMinute || be <= bs))
                return Result<WorkforceShiftAssignmentView>.Fail(Errors.Validation("Shift break must be inside the shift and end after it starts."));
        }
        if (input.Shifts.GroupBy(s => s.DayOfWeek).Any(g => g.OrderBy(s => s.StartMinute)
            .Zip(g.OrderBy(s => s.StartMinute).Skip(1), (a, b) => a.EndMinute > b.StartMinute).Any(overlap => overlap)))
            return Result<WorkforceShiftAssignmentView>.Fail(Errors.Validation("Shift windows on the same day cannot overlap."));
        var exceptions = input.Exceptions ?? [];
        if (exceptions.Count > 100)
            return Result<WorkforceShiftAssignmentView>.Fail(Errors.Validation("At most 100 calendar exceptions are allowed."));
        foreach (var e in exceptions)
        {
            if (!CalendarExceptionKinds.IsKnown(e.Kind))
                return Result<WorkforceShiftAssignmentView>.Fail(Errors.Validation("Exception kind must be Closed, Open or Custom."));
            if ((e.StartMinute is null) != (e.EndMinute is null))
                return Result<WorkforceShiftAssignmentView>.Fail(Errors.Validation("Exception custom window needs both start and end minutes."));
            if (e.StartMinute is { } es && e.EndMinute is { } ee
                && (es < 0 || ee > 1440 || ee <= es))
                return Result<WorkforceShiftAssignmentView>.Fail(Errors.Validation("Exception minutes are invalid."));
            if ((e.BreakStartMinute is null) != (e.BreakEndMinute is null))
                return Result<WorkforceShiftAssignmentView>.Fail(Errors.Validation("Exception break needs both start and end minutes."));
        }
        if (exceptions.GroupBy(e => e.Date).Any(g => g.Count() > 1))
            return Result<WorkforceShiftAssignmentView>.Fail(Errors.Validation("Only one calendar exception per date is allowed."));
        var shifts = input.Shifts.Select(s => new WorkforceShiftInput(s.DayOfWeek, s.StartMinute, s.EndMinute,
            s.BreakStartMinute, s.BreakEndMinute)).ToList();
        var ex = exceptions.Select(e => new WorkforceCalendarExceptionInput(e.Date, e.Kind, e.StartMinute,
            e.EndMinute, e.BreakStartMinute, e.BreakEndMinute, null)).ToList();
        var saved = await schedule.SaveMembershipCalendarAsync(ctx.OrgId, membershipId, name, tz, shifts, ex, ctx.MembershipId, ct);
        if (saved.IsFailure) return Result<WorkforceShiftAssignmentView>.Fail(saved.Error);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<WorkforceShiftAssignmentView>.Fail(Errors.Conflict("Shift calendar changed concurrently; reload and retry.")); }
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.shift-assignment.updated",
            "technician-profile", membershipId, "success", $"calendar={name};timezone={tz};shifts={shifts.Count};exceptions={ex.Count}", ct);
        try
        {
            await revalidation.RevalidateForMembershipAsync(ctx.OrgId, ctx.MembershipId, membershipId,
                "shift-assignment-changed", $"Membership shift calendar '{name}' updated.", ct);
        }
        catch (Exception ex2) when (ex2 is not OperationCanceledException) { /* non-blocking review marker */ }
        return await GetShiftsAsync(ctx, membershipId, ct);
    }
}
