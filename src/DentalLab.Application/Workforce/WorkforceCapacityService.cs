// Module 06: capacity and workload read models computed from real calendars,
// approved unavailability, active published optimization allocations, assigned
// production tasks and recorded operation timestamps. Planned and actual values
// stay distinct; no task estimate is presented as recorded labor.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Scheduling;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

public sealed class WorkforceCapacityService(
    IWorkforceManagementStore store,
    IWorkforceSchedulePort schedule,
    WorkforceRosterLoader loader,
    IOrganizationStore orgs,
    IClock clock)
{
    private sealed record MemberFact(
        WorkforceMemberIdentityRow Member, string OperationalStatus, int GrossMinutes, int BreakMinutes,
        int UnavailableMinutes, int AvailableMinutes, int PlannedMinutes, int ActualMinutes,
        int RemainingMinutes, int OverloadedMinutes, double? Utilization, string Indicator, string Reason,
        int VerifiedSkillCount, int ActiveTaskCount, IReadOnlyList<string> Warnings,
        IReadOnlyList<WorkforceRunAllocationRow> Allocations, IReadOnlyList<WorkforceTaskFactRow> Tasks,
        IReadOnlyList<WorkforceUnavailableFact> Unavailable, bool UnavailableNow);

    private async Task<(WorkforceSettings Settings, IReadOnlyList<int> WarningDays)> SettingsAsync(Guid orgId, CancellationToken ct)
    {
        var s = await store.GetSettingsAsync(orgId, ct) ?? new WorkforceSettings { OrgId = orgId };
        return (s, s.WarningDays());
    }

    private static int SumMinutes(IEnumerable<WorkforceInterval> intervals) =>
        intervals.Sum(i => Math.Max(0, (int)Math.Round((i.EndUtc - i.StartUtc).TotalMinutes)));

    private static int OverlapMinutes(IReadOnlyList<WorkforceInterval> windows, IReadOnlyList<WorkforceUnavailableFact> blocks)
    {
        var total = 0;
        foreach (var w in windows)
            foreach (var b in blocks)
            {
                var s = b.StartUtc > w.StartUtc ? b.StartUtc : w.StartUtc;
                var e = b.EndUtc < w.EndUtc ? b.EndUtc : w.EndUtc;
                if (e > s) total += (int)Math.Round((e - s).TotalMinutes);
            }
        return Math.Max(0, total);
    }

    private static int AllocMinutesInWindow(WorkforceRunAllocationRow a, DateTimeOffset from, DateTimeOffset to)
    {
        var total = (a.EndUtc - a.StartUtc).TotalMinutes;
        if (total <= 0) return 0;
        var s = a.StartUtc > from ? a.StartUtc : from;
        var e = a.EndUtc < to ? a.EndUtc : to;
        if (e <= s) return 0;
        return (int)Math.Round(a.Minutes * (e - s).TotalMinutes / total);
    }

    private static int OverlapMinutesInterval(DateTimeOffset aStart, DateTimeOffset aEnd, DateTimeOffset bStart, DateTimeOffset bEnd)
    {
        var s = aStart > bStart ? aStart : bStart;
        var e = aEnd < bEnd ? aEnd : bEnd;
        return e > s ? (int)Math.Round((e - s).TotalMinutes) : 0;
    }

    private async Task<Result<(DateTimeOffset From, DateTimeOffset To)>> WindowAsync(
        MembershipContext ctx, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var from = fromUtc ?? (toUtc.HasValue ? toUtc.Value.AddDays(-7) : now);
        var to = toUtc ?? from.AddDays(7);
        if (to <= from) return Result<(DateTimeOffset, DateTimeOffset)>.Fail(Errors.Validation("Window end must be after start."));
        if (to - from > TimeSpan.FromDays(31)) return Result<(DateTimeOffset, DateTimeOffset)>.Fail(Errors.Validation("Capacity window is limited to 31 days."));
        _ = ctx; _ = ct;
        return Result<(DateTimeOffset, DateTimeOffset)>.Ok((from, to));
    }

    private async Task<(List<MemberFact> Facts, Dictionary<Guid, string> Names, DateOnly Today, string OrgTz,
        Dictionary<Guid, List<string>> VerifiedSkillNames, Dictionary<Guid, WorkforceWorkcellRow> Cells)>
        ComputeAsync(Guid orgId, Guid? branchId, IReadOnlyCollection<Guid> memberIds, DateTimeOffset from, DateTimeOffset to,
            CancellationToken ct)
    {
        var roster = await loader.LoadRosterAsync(orgId, ct);
        var settings = await SettingsAsync(orgId, ct);
        var orgTz = await WorkforceSupport.OrgTimeZoneAsync(orgs, orgId, ct);
        DateOnly today;
        try { today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(orgTz)).DateTime); }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException) { today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime); }
        var members = roster.Members.Where(m => memberIds.Contains(m.MembershipId) && !roster.PortalMembershipIds.Contains(m.MembershipId))
            .OrderBy(m => m.DisplayName, StringComparer.OrdinalIgnoreCase).ThenBy(m => m.MembershipId).ToList();
        var ids = members.Select(m => m.MembershipId).ToList();
        var batch = await schedule.GetScheduleContextAsync(orgId, branchId, ids, from, to, ct);
        var schedBy = batch.Members.ToDictionary(m => m.MembershipId);
        var unavailBy = await loader.LoadUnavailableByMemberAsync(orgId, ids, from, to, ct);
        var nowBlocks = await loader.LoadUnavailableByMemberAsync(orgId, ids, clock.UtcNow, clock.UtcNow.AddSeconds(1), ct);
        var runs = await schedule.ListRunsForRevalidationAsync(orgId, ct);
        var published = runs.Where(r => r.Status == OptimizationRunStatuses.Published)
            .Where(r => branchId is null || r.BranchId == branchId || r.BranchId == null)
            .SelectMany(r => r.Allocations).Where(a => a.TechnicianMembershipId.HasValue
                && ids.Contains(a.TechnicianMembershipId.Value) && a.StartUtc < to && a.EndUtc > from).ToList();
        var allocsBy = published.GroupBy(a => a.TechnicianMembershipId!.Value).ToDictionary(g => g.Key, g => g.ToList());
        var tasks = (await store.ListTaskFactsAsync(orgId, branchId, ids, null, null, ct))
            .Where(t => t.AssignedMembershipId.HasValue).ToList();
        var tasksBy = tasks.GroupBy(t => t.AssignedMembershipId!.Value).ToDictionary(g => g.Key, g => g.ToList());
        var ops = await store.ListActualOperationsAsync(orgId, ids, from, to, ct);
        var opsBy = ops.Where(o => o.OperatorMembershipId.HasValue).GroupBy(o => o.OperatorMembershipId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());
        var skillsById = (await store.ListSkillsAsync(orgId, ct)).ToDictionary(s => s.SkillId);
        var profilesBy = (await store.ListSkillProfilesAsync(orgId, ct)).ToDictionary(p => p.SkillId);
        var levels = (await store.ListProficiencyLevelsAsync(orgId, null, ct)).Where(l => l.IsActive).ToList();
        var names = members.ToDictionary(m => m.MembershipId, m => m.DisplayName);
        var verifiedSkillNames = new Dictionary<Guid, List<string>>();
        var cells = roster.Workcells.ToDictionary(w => w.WorkcellId);
        var facts = new List<MemberFact>();
        foreach (var m in members)
        {
            roster.Profiles.TryGetValue(m.MembershipId, out var profile);
            var operational = profile?.OperationalStatus
                ?? (m.MembershipStatus == "Active" ? WorkforceOperationalStatuses.Active : WorkforceOperationalStatuses.Inactive);
            var ms = schedBy.GetValueOrDefault(m.MembershipId);
            var unavail = unavailBy.GetValueOrDefault(m.MembershipId) ?? [];
            var withBreaks = ms?.WithBreaks ?? [];
            var gross = ms is null ? 0 : SumMinutes(ms.WithoutBreaks);
            var breakMin = ms?.BreakMinutes ?? 0;
            var withBreaksTotal = SumMinutes(withBreaks);
            var unavailInWorking = Math.Min(withBreaksTotal, OverlapMinutes(withBreaks, unavail));
            var available = Math.Max(0, withBreaksTotal - unavailInWorking);
            var allocs = allocsBy.GetValueOrDefault(m.MembershipId) ?? [];
            var planned = allocs.Sum(a => AllocMinutesInWindow(a, from, to));
            var actual = (opsBy.GetValueOrDefault(m.MembershipId) ?? [])
                .Where(o => o.StartedAtUtc.HasValue && o.CompletedAtUtc.HasValue && o.CompletedAtUtc > o.StartedAtUtc)
                .Sum(o => (int)Math.Round((o.CompletedAtUtc!.Value - o.StartedAtUtc!.Value).TotalMinutes));
            var remaining = Math.Max(0, available - planned);
            var overloaded = Math.Max(0, planned - available);
            double? utilization = available > 0 ? Math.Round(100.0 * planned / available, 1) : null;
            var (indicator, reason) = Classify(operational, gross, available, utilization, settings.Settings, planned);
            var effectiveNow = clock.UtcNow;
            var verified = roster.MemberSkills.Where(s => s.MembershipId == m.MembershipId
                && CompetencyStatuses.IsVerifiedState(WorkforceSupport.EffectiveCompetencyStatus(s, effectiveNow))).ToList();
            verifiedSkillNames[m.MembershipId] = verified.Select(v => skillsById.GetValueOrDefault(v.SkillId)?.Name ?? "?")
                .Distinct().OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            var memberTasks = tasksBy.GetValueOrDefault(m.MembershipId) ?? [];
            var warnings = new List<string>();
            if (ms is not null) warnings.AddRange(ms.Warnings);
            if (profile is null) warnings.Add("No technician profile row exists yet; operational status falls back to membership status.");
            facts.Add(new MemberFact(m, operational, gross, breakMin, unavailInWorking, available, planned, actual,
                remaining, overloaded, utilization, indicator, reason, verified.Count,
                memberTasks.Count(t => t.Status is "Open" or "InProgress" or "Blocked"),
                warnings.Distinct().ToList(), allocs, memberTasks, unavail,
                (nowBlocks.GetValueOrDefault(m.MembershipId) ?? []).Count > 0));
        }
        _ = levels; _ = profilesBy;
        return (facts, names, today, orgTz, verifiedSkillNames, cells);
    }

    private static (string Indicator, string Reason) Classify(
        string operational, int gross, int available, double? utilization, WorkforceSettings settings, int planned)
    {
        if (operational != WorkforceOperationalStatuses.Active)
            return ("Unavailable", $"Operational status is {operational}.");
        if (gross <= 0 || available <= 0)
            return ("InsufficientQualifiedCapacity", "No available working capacity in the selected window (calendar/unavailability).");
        var u = utilization ?? 0;
        if (u > settings.OverloadedPercent)
            return ("Overloaded", $"Planned {planned} minutes exceeds {settings.OverloadedPercent}% of {available} available minutes.");
        if (u >= settings.HighWorkloadPercent)
            return ("High", $"Planned workload is {u:0.#}% of available time (high threshold {settings.HighWorkloadPercent}%).");
        if (u < settings.UnderutilizedPercent)
            return ("Underutilized", $"Planned workload is {u:0.#}% of available time (underutilized threshold {settings.UnderutilizedPercent}%).");
        return ("Balanced", $"Planned workload is {u:0.#}% of available time.");
    }

    private static string? BranchGuard(MembershipContext ctx, Guid? requested)
    {
        if (!ctx.BranchId.HasValue) return null;
        if (requested.HasValue && requested != ctx.BranchId)
            return "Branch-scoped members may only read their own branch.";
        return null;
    }

    public async Task<Result<WorkforceCapacityView>> GetCapacityAsync(
        MembershipContext ctx, Guid? branchId = null, DateTimeOffset? fromUtc = null,
        DateTimeOffset? toUtc = null, CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.read")) return Result<WorkforceCapacityView>.Fail(Errors.Forbidden());
        var guard = BranchGuard(ctx, branchId);
        if (guard is not null) return Result<WorkforceCapacityView>.Fail(Errors.Forbidden(guard));
        var window = await WindowAsync(ctx, fromUtc, toUtc, ct);
        if (window.IsFailure) return Result<WorkforceCapacityView>.Fail(window.Error);
        var (from, to) = window.Value;
        var effectiveBranch = ctx.BranchId ?? branchId;
        var roster = await loader.LoadRosterAsync(ctx.OrgId, ct);
        var memberIds = roster.Members.Where(m => m.MembershipStatus == "Active" && !roster.PortalMembershipIds.Contains(m.MembershipId))
            .Where(m => effectiveBranch is null || m.BranchId == null || m.BranchId == effectiveBranch)
            .Select(m => m.MembershipId).ToList();
        var computed = await ComputeAsync(ctx.OrgId, effectiveBranch, memberIds, from, to, ct);
        var (settings, _) = await SettingsAsync(ctx.OrgId, ct);
        var orgTz = computed.OrgTz;
        var unitById = roster.OrgUnits.ToDictionary(u => u.OrgUnitId);
        var cellById = roster.Workcells.ToDictionary(w => w.WorkcellId);
        var views = new List<WorkforceTechnicianCapacityView>();
        foreach (var f in computed.Facts)
        {
            roster.Profiles.TryGetValue(f.Member.MembershipId, out var profile);
            var dept = profile?.PrimaryDepartmentId is { } did ? unitById.GetValueOrDefault(did)?.Name : null;
            var cell = profile?.PrimaryWorkcellId is { } cid ? cellById.GetValueOrDefault(cid)?.Name : null;
            views.Add(new WorkforceTechnicianCapacityView(
                f.Member.MembershipId, f.Member.DisplayName, dept, cell, f.OperationalStatus, f.UnavailableNow,
                f.GrossMinutes, f.BreakMinutes, f.UnavailableMinutes, f.AvailableMinutes, f.PlannedMinutes,
                f.ActualMinutes, f.RemainingMinutes, f.OverloadedMinutes, f.Utilization,
                f.Indicator, f.Reason, f.VerifiedSkillCount, f.ActiveTaskCount, f.Warnings));
        }
        var active = computed.Facts.Where(f => f.OperationalStatus == WorkforceOperationalStatuses.Active).ToList();
        var gross = active.Sum(f => f.GrossMinutes);
        var breakMin = active.Sum(f => f.BreakMinutes);
        var unavail = active.Sum(f => f.UnavailableMinutes);
        var available = active.Sum(f => f.AvailableMinutes);
        var planned = active.Sum(f => f.PlannedMinutes);
        var actual = active.Sum(f => f.ActualMinutes);
        var totals = new CapacityTotalsView(computed.Facts.Count, active.Count,
            computed.Facts.Count(f => !f.UnavailableNow && f.OperationalStatus == WorkforceOperationalStatuses.Active),
            computed.Facts.Count(f => f.UnavailableNow || f.OperationalStatus != WorkforceOperationalStatuses.Active),
            gross, breakMin, unavail, available, planned, actual, Math.Max(0, available - planned),
            Math.Max(0, planned - available), available > 0 ? Math.Round(100.0 * planned / available, 1) : null);
        var warnings = computed.Facts.SelectMany(f => f.Warnings).Distinct().OrderBy(w => w, StringComparer.Ordinal).ToList();
        var thresholds = new List<string>
        {
            $"Underutilized: planned utilization < {settings.UnderutilizedPercent}%",
            $"High workload: planned utilization >= {settings.HighWorkloadPercent}%",
            $"Overloaded: planned utilization > {settings.OverloadedPercent}%",
            "Gross scheduled = calendar shift minutes including breaks; available = working minutes excluding breaks and approved unavailability overlap.",
            "Planned = prorated minutes from active published optimization allocations overlapping the window; actual = recorded operation start/completion durations only."
        };
        _ = orgTz;
        return Result<WorkforceCapacityView>.Ok(new WorkforceCapacityView(
            clock.UtcNow, from, to, totals, views, thresholds, warnings));
    }

    public async Task<Result<WorkforceWorkloadView>> GetWorkloadAsync(
        MembershipContext ctx, Guid membershipId, DateTimeOffset? fromUtc = null,
        DateTimeOffset? toUtc = null, CancellationToken ct = default)
    {
        if (ctx.MembershipId != membershipId && !ctx.Has("workforce.read"))
            return Result<WorkforceWorkloadView>.Fail(Errors.Forbidden());
        var window = await WindowAsync(ctx, fromUtc, toUtc, ct);
        if (window.IsFailure) return Result<WorkforceWorkloadView>.Fail(window.Error);
        var (from, to) = window.Value;
        var roster = await loader.LoadRosterAsync(ctx.OrgId, ct);
        var member = roster.Members.FirstOrDefault(m => m.MembershipId == membershipId);
        if (member is null) return Result<WorkforceWorkloadView>.Fail(Errors.NotFound("technician", membershipId.ToString()));
        if (ctx.BranchId.HasValue && member.BranchId != ctx.BranchId)
            return Result<WorkforceWorkloadView>.Fail(Errors.Forbidden());
        var computed = await ComputeAsync(ctx.OrgId, member.BranchId, [membershipId], from, to, ct);
        var fact = computed.Facts.FirstOrDefault();
        if (fact is null) return Result<WorkforceWorkloadView>.Fail(Errors.NotFound("technician", membershipId.ToString()));
        var (settings, _) = await SettingsAsync(ctx.OrgId, ct);
        roster.Profiles.TryGetValue(membershipId, out var profile);
        var unitById = roster.OrgUnits.ToDictionary(u => u.OrgUnitId);
        var cellById = roster.Workcells.ToDictionary(w => w.WorkcellId);
        var tasksById = fact.Tasks.GroupBy(t => t.TaskId).ToDictionary(g => g.Key, g => g.First());
        var requiredCellNames = cellById;
        var skillsById = (await store.ListSkillsAsync(ctx.OrgId, ct)).ToDictionary(s => s.SkillId);
        var activeTasks = fact.Tasks.Where(t => t.Status is "Open" or "InProgress" or "Blocked")
            .OrderBy(t => t.DueDate ?? t.CaseDueDate ?? DateOnly.MaxValue).ThenBy(t => t.Title, StringComparer.OrdinalIgnoreCase).ToList();
        WorkloadAssignmentTaskView MapTask(WorkforceTaskFactRow t, WorkforceRunAllocationRow? alloc = null) => new(
            t.TaskId, t.CaseId, t.CaseNumber, t.Title, t.Status, t.Priority, t.DueDate ?? t.CaseDueDate,
            (t.Status is "Open" or "InProgress" or "Blocked")
                && (t.DueDate ?? t.CaseDueDate) is { } due && due < computed.Today,
            t.PlannedMinutes, t.OperationKey, t.OperationName,
            alloc?.WorkcellId ?? t.RequiredWorkcellId,
            alloc?.WorkcellName ?? (t.RequiredWorkcellId is { } wcid ? cellById.GetValueOrDefault(wcid)?.Name : null));
        var assignedViews = fact.Tasks.OrderByDescending(t => t.Status is "Open" or "InProgress" or "Blocked")
            .ThenBy(t => t.DueDate ?? t.CaseDueDate ?? DateOnly.MaxValue)
            .Select(t => MapTask(t)).ToList();
        var byCell = new List<QualificationBreakdownView>();
        foreach (var g in fact.Allocations.GroupBy(a => new { a.WorkcellId, a.WorkcellName }))
        {
            var taskIds = g.Select(a => a.TaskId).ToHashSet();
            var actual = fact.ActualMinutes > 0 && taskIds.Count > 0
                ? 0 : 0; // actual is not attributed to a workcell because ProductionOperation records equipment, not workcell
            byCell.Add(new QualificationBreakdownView("Workcell", g.Key.WorkcellId, g.Key.WorkcellName,
                g.Sum(a => AllocMinutesInWindow(a, from, to)), actual,
                taskIds.Count(t => tasksById.GetValueOrDefault(t)?.Status is "Open" or "InProgress" or "Blocked" or null && tasksById.GetValueOrDefault(t) is not null)));
        }
        var bySkill = new List<QualificationBreakdownView>();
        foreach (var g in fact.Tasks.GroupBy(t => t.RequiredSkillId))
        {
            var skillId = g.Key;
            var taskIds = g.Select(t => t.TaskId).ToHashSet();
            var planned = fact.Allocations.Where(a => taskIds.Contains(a.TaskId)).Sum(a => AllocMinutesInWindow(a, from, to));
            bySkill.Add(new QualificationBreakdownView("Skill", skillId,
                skillId is { } sid ? skillsById.GetValueOrDefault(sid)?.Name : "Unspecified",
                planned, 0, g.Count(t => t.Status is "Open" or "InProgress" or "Blocked")));
        }
        var upcoming = activeTasks.Where(t => (t.DueDate ?? t.CaseDueDate) is { } d && d <= computed.Today.AddDays(14))
            .Select(t => MapTask(t, fact.Allocations.FirstOrDefault(a => a.TaskId == t.TaskId))).ToList();
        var deptName = profile?.PrimaryDepartmentId is { } did ? unitById.GetValueOrDefault(did)?.Name : null;
        var cellName = profile?.PrimaryWorkcellId is { } cid ? cellById.GetValueOrDefault(cid)?.Name : null;
        var thresholds = new List<string>
        {
            $"Underutilized < {settings.UnderutilizedPercent}%; High >= {settings.HighWorkloadPercent}%; Overloaded > {settings.OverloadedPercent}%.",
            "Workload uses planned minutes from the active published optimization schedule and recorded operation durations; task counts are supplementary, not a proxy for effort.",
            "Planned workload is not equivalent to actual recorded labor."
        };
        var availWarnings = fact.Warnings.Concat(fact.Unavailable.Select(u => $"Unavailable: {u.Source} {u.StartUtc:O}-{u.EndUtc:O}")).Distinct().ToList();
        var notes = new List<string>
        {
            "Actual recorded minutes come only from operations with both StartedAtUtc and CompletedAtUtc; unavailable actual values are not estimated."
        };
        return Result<WorkforceWorkloadView>.Ok(new WorkforceWorkloadView(
            membershipId, member.DisplayName, fact.OperationalStatus, profile?.PrimaryDepartmentId, deptName,
            profile?.PrimaryWorkcellId, cellName, clock.UtcNow, from, to, fact.GrossMinutes, fact.BreakMinutes,
            fact.UnavailableMinutes, fact.AvailableMinutes, fact.PlannedMinutes, fact.ActualMinutes,
            fact.RemainingMinutes, fact.OverloadedMinutes, fact.Utilization, fact.Indicator, fact.Reason,
            fact.ActiveTaskCount, fact.Tasks.Count(t => t.Status == "Open"),
            fact.Tasks.Count(t => t.Status == "InProgress"), fact.Tasks.Count(t => t.Status == "Blocked"),
            fact.Tasks.Count(t => t.Status is "Open" or "InProgress" or "Blocked" && (t.DueDate ?? t.CaseDueDate) is { } d && d < computed.Today),
            fact.Tasks.Count(t => t.Status == "Completed"), fact.Tasks.Count(t => t.Status == "Cancelled"),
            assignedViews, byCell, bySkill, upcoming, thresholds, availWarnings, notes));
    }

    public async Task<Result<CapacityByWorkCenterEnvelopeView>> GetCapacityByWorkCenterAsync(
        MembershipContext ctx, Guid? branchId = null, DateTimeOffset? fromUtc = null,
        DateTimeOffset? toUtc = null, CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.read")) return Result<CapacityByWorkCenterEnvelopeView>.Fail(Errors.Forbidden());
        var guard = BranchGuard(ctx, branchId);
        if (guard is not null) return Result<CapacityByWorkCenterEnvelopeView>.Fail(Errors.Forbidden(guard));
        var window = await WindowAsync(ctx, fromUtc, toUtc, ct);
        if (window.IsFailure) return Result<CapacityByWorkCenterEnvelopeView>.Fail(window.Error);
        var (from, to) = window.Value;
        var effectiveBranch = ctx.BranchId ?? branchId;
        var roster = await loader.LoadRosterAsync(ctx.OrgId, ct);
        var requirements = await loader.LoadRequirementModelsAsync(ctx.OrgId, ct);
        var members = roster.Members.Where(m => m.MembershipStatus == "Active" && !roster.PortalMembershipIds.Contains(m.MembershipId))
            .Where(m => effectiveBranch is null || m.BranchId == null || m.BranchId == effectiveBranch)
            .ToList();
        var computed = await ComputeAsync(ctx.OrgId, effectiveBranch, members.Select(m => m.MembershipId).ToList(), from, to, ct);
        var factsBy = computed.Facts.ToDictionary(f => f.Member.MembershipId);
        var activeAssignments = roster.WorkcenterAssignments.Where(a => a.EndedAtUtc == null
            && (a.EffectiveToUtc == null || a.EffectiveToUtc > clock.UtcNow)).GroupBy(a => a.WorkcellId).ToDictionary(g => g.Key, g => g.ToList());
        var runs = await schedule.ListRunsForRevalidationAsync(ctx.OrgId, ct);
        var allocs = runs.Where(r => r.Status == OptimizationRunStatuses.Published)
            .SelectMany(r => r.Allocations).Where(a => a.StartUtc < to && a.EndUtc > from).ToList();
        var cells = roster.Workcells.Where(w => w.IsActive && (effectiveBranch is null || w.BranchId == null || w.BranchId == effectiveBranch))
            .OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var views = new List<CapacityByWorkCenterView>();
        foreach (var cell in cells)
        {
            var assignedIds = (activeAssignments.GetValueOrDefault(cell.WorkcellId) ?? [])
                .Where(a => factsBy.ContainsKey(a.MembershipId)).Select(a => a.MembershipId).Distinct().ToList();
            var cellReqs = requirements.Where(r => r.WorkcellId == cell.WorkcellId).ToList();
            var cellReqContexts = cellReqs.Select(r => (
                Model: r,
                Context: new EligibilityContext(
                    OperationKey: r.OperationKey, OperationName: r.OperationName,
                    WorkcellId: cell.WorkcellId, EquipmentId: r.EquipmentId,
                    RequiredOperation: r.OperationName ?? r.OperationKey,
                    EvaluationDate: computed.Today))).ToList();
            var qualifiedIds = new HashSet<Guid>();
            foreach (var mid in assignedIds)
            {
                var f = factsBy[mid];
                if (f.OperationalStatus != WorkforceOperationalStatuses.Active) continue;
                if (cellReqContexts.Count == 0)
                {
                    if (f.VerifiedSkillCount > 0) qualifiedIds.Add(mid);
                    continue;
                }
                var staticProfile = loader.BuildProfile(roster, f.Member, [], clock.UtcNow);
                var any = false;
                foreach (var rc in cellReqContexts)
                {
                    var evaluation = WorkforceEligibilityEngine.Evaluate(staticProfile, [rc.Model], rc.Context, clock.UtcNow);
                    if (evaluation.Decision is EligibilityDecisions.Eligible or EligibilityDecisions.EligibleWithConditions)
                    {
                        any = true;
                        break;
                    }
                }
                if (any) qualifiedIds.Add(mid);
            }
            var available = qualifiedIds.Where(id => factsBy[id].AvailableMinutes > 0
                && factsBy[id].Unavailable.All(u => !(u.StartUtc < to && u.EndUtc > from))).ToHashSet();
            var availMinutes = available.Sum(id => factsBy[id].AvailableMinutes);
            var cellPlanned = allocs.Where(a => a.WorkcellId == cell.WorkcellId && a.TechnicianMembershipId.HasValue
                && qualifiedIds.Contains(a.TechnicianMembershipId.Value))
                .Sum(a => AllocMinutesInWindow(a, from, to));
            var reasons = new List<string>();
            string risk;
            if (qualifiedIds.Count == 0)
            {
                risk = CoverageRisks.NoCoverage;
                reasons.Add(cellReqs.Count > 0
                    ? "No active technician assigned to this work center satisfies its configured qualification requirements."
                    : "No active assigned technician has verified competency for this work center.");
            }
            else if (qualifiedIds.Count == 1)
            {
                risk = CoverageRisks.CriticalCoverage;
                reasons.Add("Only one qualified technician covers this work center (single-person dependency).");
            }
            else if (available.Count == 0)
            {
                risk = CoverageRisks.CoverageAtRisk;
                reasons.Add("Qualified technicians are all unavailable during the required coverage window.");
            }
            else if (qualifiedIds.Count == 2)
            {
                risk = CoverageRisks.LimitedCoverage;
                reasons.Add("Only two qualified technicians cover this work center.");
            }
            else
            {
                risk = CoverageRisks.AdequateCoverage;
                reasons.Add($"{qualifiedIds.Count} qualified technicians; {available.Count} available in the coverage window.");
            }
            if (cellReqs.Count == 0) reasons.Add("No work-center-specific qualification requirement is configured; verified competency is counted at the work-center level.");
            views.Add(new CapacityByWorkCenterView(cell.WorkcellId, cell.Name, cell.Category, cell.BranchId,
                qualifiedIds.Count, assignedIds.Count, available.Count, availMinutes, cellPlanned,
                Math.Max(0, availMinutes - cellPlanned), availMinutes > 0 ? Math.Round(100.0 * cellPlanned / availMinutes, 1) : null,
                risk, reasons));
        }
        return Result<CapacityByWorkCenterEnvelopeView>.Ok(new CapacityByWorkCenterEnvelopeView(clock.UtcNow, from, to, views));
    }

    public async Task<Result<CapacityBySkillEnvelopeView>> GetCapacityBySkillAsync(
        MembershipContext ctx, Guid? branchId = null, DateTimeOffset? fromUtc = null,
        DateTimeOffset? toUtc = null, CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.read")) return Result<CapacityBySkillEnvelopeView>.Fail(Errors.Forbidden());
        var guard = BranchGuard(ctx, branchId);
        if (guard is not null) return Result<CapacityBySkillEnvelopeView>.Fail(Errors.Forbidden(guard));
        var window = await WindowAsync(ctx, fromUtc, toUtc, ct);
        if (window.IsFailure) return Result<CapacityBySkillEnvelopeView>.Fail(window.Error);
        var (from, to) = window.Value;
        var effectiveBranch = ctx.BranchId ?? branchId;
        var roster = await loader.LoadRosterAsync(ctx.OrgId, ct);
        var settings = await SettingsAsync(ctx.OrgId, ct);
        var orgTz = await WorkforceSupport.OrgTimeZoneAsync(orgs, ctx.OrgId, ct);
        DateOnly today;
        try { today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(orgTz)).DateTime); }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException) { today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime); }
        var members = roster.Members.Where(m => m.MembershipStatus == "Active" && !roster.PortalMembershipIds.Contains(m.MembershipId))
            .Where(m => effectiveBranch is null || m.BranchId == null || m.BranchId == effectiveBranch).ToList();
        var memberIds = members.Select(m => m.MembershipId).ToList();
        var computed = await ComputeAsync(ctx.OrgId, effectiveBranch, memberIds, from, to, ct);
        var factsBy = computed.Facts.ToDictionary(f => f.Member.MembershipId);
        var tasks = await store.ListTaskFactsAsync(ctx.OrgId, effectiveBranch, null, null, null, ct);
        var allocs = (await schedule.ListRunsForRevalidationAsync(ctx.OrgId, ct))
            .Where(r => r.Status == OptimizationRunStatuses.Published).SelectMany(r => r.Allocations)
            .Where(a => a.StartUtc < to && a.EndUtc > from).ToList();
        var taskSkill = tasks.GroupBy(t => t.TaskId).ToDictionary(g => g.Key, g => g.First().RequiredSkillId);
        var skills = (await store.ListSkillsAsync(ctx.OrgId, ct)).ToDictionary(s => s.SkillId);
        var profiles = (await store.ListSkillProfilesAsync(ctx.OrgId, ct)).ToDictionary(p => p.SkillId);
        var categories = (await store.ListSkillCategoriesAsync(ctx.OrgId, ct)).ToDictionary(c => c.CategoryId);
        var skillIds = roster.MemberSkills.Select(s => s.SkillId).Concat(tasks.Where(t => t.RequiredSkillId.HasValue).Select(t => t.RequiredSkillId!.Value))
            .Distinct().ToList();
        var views = new List<CapacityBySkillView>();
        var now = clock.UtcNow;
        foreach (var skillId in skillIds)
        {
            if (!skills.TryGetValue(skillId, out var skill)) continue;
            var holders = roster.MemberSkills.Where(s => s.SkillId == skillId
                && CompetencyStatuses.IsVerifiedState(WorkforceSupport.EffectiveCompetencyStatus(s, now)))
                .Select(s => s.MembershipId).Where(factsBy.ContainsKey).Distinct().ToList();
            var qualified = holders.Where(id => factsBy[id].OperationalStatus == WorkforceOperationalStatuses.Active).ToList();
            var available = qualified.Where(id => factsBy[id].AvailableMinutes > 0
                && factsBy[id].Unavailable.All(u => !(u.StartUtc < to && u.EndUtc > from))).ToList();
            var expiring = roster.MemberSkills.Count(s => s.SkillId == skillId
                && CompetencyStatuses.IsVerifiedState(s.Status) && s.ExpiresAtUtc is { } e
                && e > now && (e - now).TotalDays <= (settings.WarningDays.Count > 0 ? settings.WarningDays.Max() : 30));
            var availMinutes = available.Sum(id => factsBy[id].AvailableMinutes);
            var taskIds = taskSkill.Where(kv => kv.Value == skillId).Select(kv => kv.Key).ToHashSet();
            var planned = allocs.Where(a => taskIds.Contains(a.TaskId)).Sum(a => AllocMinutesInWindow(a, from, to));
            var reasons = new List<string>();
            string risk;
            if (qualified.Count == 0)
            {
                risk = CoverageRisks.NoCoverage;
                reasons.Add("No operational technician holds a currently verified competency for this skill.");
            }
            else if (qualified.Count == 1)
            {
                risk = CoverageRisks.CriticalCoverage;
                reasons.Add("Only one qualified technician holds this skill (single-person dependency).");
            }
            else if (available.Count == 0)
            {
                risk = CoverageRisks.CoverageAtRisk;
                reasons.Add("All qualified technicians are unavailable during the required window.");
            }
            else if (qualified.Count == 2)
            {
                risk = CoverageRisks.LimitedCoverage;
                reasons.Add("Only two qualified technicians hold this skill.");
            }
            else
            {
                risk = CoverageRisks.AdequateCoverage;
                reasons.Add($"{qualified.Count} qualified technicians; {available.Count} available in the window.");
            }
            profiles.TryGetValue(skillId, out var profile);
            var category = profile?.CategoryId is { } cid ? categories.GetValueOrDefault(cid)?.Name : null;
            views.Add(new CapacityBySkillView(skillId, skill.Name, category, qualified.Count, available.Count,
                holders.Count, expiring, availMinutes, planned, Math.Max(0, availMinutes - planned), risk, reasons));
        }
        return Result<CapacityBySkillEnvelopeView>.Ok(new CapacityBySkillEnvelopeView(
            clock.UtcNow, from, to, views.OrderBy(v => RiskOrder(v.CoverageRisk))
                .ThenBy(v => v.SkillName, StringComparer.OrdinalIgnoreCase).ToList()));
    }

    private static int RiskOrder(string risk) => risk switch
    {
        CoverageRisks.NoCoverage => 0, CoverageRisks.CriticalCoverage => 1,
        CoverageRisks.CoverageAtRisk => 2, CoverageRisks.LimitedCoverage => 3, _ => 4
    };

    public async Task<Result<WorkforceAssignmentListView>> ListAssignmentsAsync(
        MembershipContext ctx, Guid? membershipId = null, Guid? taskId = null, CancellationToken ct = default)
    {
        if (membershipId is { } mid && ctx.MembershipId != mid && !ctx.Has("workforce.read"))
            return Result<WorkforceAssignmentListView>.Fail(Errors.Forbidden());
        if (membershipId is null && !ctx.Has("workforce.read") && !ctx.Has("users.read"))
            return Result<WorkforceAssignmentListView>.Fail(Errors.Forbidden());
        if (membershipId is { } mId)
        {
            var member = await store.GetMemberIdentityAsync(ctx.OrgId, mId, ct);
            if (member is null) return Result<WorkforceAssignmentListView>.Fail(Errors.NotFound("technician", mId.ToString()));
            if (ctx.BranchId.HasValue && member.BranchId != ctx.BranchId)
                return Result<WorkforceAssignmentListView>.Fail(Errors.Forbidden());
        }
        var membershipFilter = membershipId ?? (ctx.BranchId.HasValue ? null : null);
        var facts = await store.ListTaskFactsAsync(ctx.OrgId, ctx.BranchId, membershipId.HasValue ? [membershipId.Value] : null, null, null, ct);
        var tasks = facts.GroupBy(t => t.TaskId).Select(g => g.First()).ToList();
        if (taskId.HasValue) tasks = tasks.Where(t => t.TaskId == taskId).ToList();
        var current = tasks.Where(t => t.AssignedMembershipId.HasValue)
            .OrderByDescending(t => t.Status is "Open" or "InProgress" or "Blocked")
            .ThenBy(t => t.DueDate ?? t.CaseDueDate ?? DateOnly.MaxValue).Take(300).ToList();
        var historyRows = await store.ListAssignmentHistoryAsync(ctx.OrgId, membershipId, taskId, 300, ct);
        var identities = (await store.ListMemberIdentitiesAsync(ctx.OrgId, ct)).ToDictionary(m => m.MembershipId, m => m.DisplayName);
        var taskById = tasks.ToDictionary(t => t.TaskId);
        var historyTaskIds = historyRows.Select(h => h.TaskId).Distinct().Where(id => !taskById.ContainsKey(id)).ToList();
        if (historyTaskIds.Count > 0)
        {
            var allFacts = await store.ListTaskFactsAsync(ctx.OrgId, null, null, null, null, ct);
            foreach (var f in allFacts.Where(f => historyTaskIds.Contains(f.TaskId))) taskById.TryAdd(f.TaskId, f);
        }
        var cells = (await store.ListWorkcellsAsync(ctx.OrgId, ct)).ToDictionary(c => c.WorkcellId);
        var history = historyRows.Select(h =>
        {
            taskById.TryGetValue(h.TaskId, out var task);
            Guid? cellId = null;
            if (task?.RequiredWorkcellId is { } rc) cellId = rc;
            return new WorkforceAssignmentHistoryView(
                h.HistoryId, h.TaskId, h.CaseId, task?.CaseNumber, task?.Title, h.OperationKey, h.OperationName,
                h.TechnicianMembershipId, h.TechnicianMembershipId is { } tid ? identities.GetValueOrDefault(tid) : null,
                h.PreviousTechnicianMembershipId,
                h.PreviousTechnicianMembershipId is { } pid ? identities.GetValueOrDefault(pid) : null,
                h.Action, h.Source, h.PlannedMinutes,
                h.StartUtc.HasValue ? WorkforceSupport.Iso(h.StartUtc) : null,
                h.EndUtc.HasValue ? WorkforceSupport.Iso(h.EndUtc) : null,
                h.Reason, h.ActorMembershipId, identities.GetValueOrDefault(h.ActorMembershipId),
                WorkforceSupport.Iso(h.OccurredAtUtc));
        }).ToList();
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var currentViews = current.Select(t => new WorkloadAssignmentTaskView(
            t.TaskId, t.CaseId, t.CaseNumber, t.Title, t.Status, t.Priority, t.DueDate ?? t.CaseDueDate,
            (t.Status is "Open" or "InProgress" or "Blocked") && (t.DueDate ?? t.CaseDueDate) is { } due && due < today,
            t.PlannedMinutes, t.OperationKey, t.OperationName, t.RequiredWorkcellId,
            t.RequiredWorkcellId is { } cid ? cells.GetValueOrDefault(cid)?.Name : null)).ToList();
        return Result<WorkforceAssignmentListView>.Ok(new WorkforceAssignmentListView(
            clock.UtcNow, currentViews, history, currentViews.Count, history.Count));
    }
}
