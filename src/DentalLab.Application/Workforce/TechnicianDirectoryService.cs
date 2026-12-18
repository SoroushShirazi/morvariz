// Module 06: technician directory, professional profile, status lifecycle,
// organizational links and explicit work-center assignments. Identity and
// membership remain authoritative in the Identity module; work-center
// assignment never implies technical qualification by itself.

using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Scheduling;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

public sealed class TechnicianDirectoryService(
    IWorkforceManagementStore store,
    IWorkforceSchedulePort schedule,
    WorkforceRosterLoader loader,
    IOrganizationStore orgs,
    WorkforceRevalidationService revalidation,
    IAuditWriter audit,
    IClock clock)
{
    private static Result RequireRead(MembershipContext ctx) =>
        ctx.Has("workforce.read") || ctx.Has("users.read") ? Result.Ok() : Result.Fail(Errors.Forbidden());
    private static Result RequireManage(MembershipContext ctx) =>
        ctx.Has("workforce.manage") ? Result.Ok() : Result.Fail(Errors.Forbidden());

    private async Task<(WorkforceSettings Settings, IReadOnlyList<int> WarningDays)> LoadSettingsAsync(
        Guid orgId, Guid actor, CancellationToken ct)
    {
        var s = await store.GetSettingsAsync(orgId, ct);
        if (s is not null) return (s, s.WarningDays());
        var defaults = new WorkforceSettings { OrgId = orgId, UpdatedByMembershipId = actor, UpdatedAtUtc = clock.UtcNow };
        return (defaults, defaults.WarningDays());
    }

    private static DateOnly DateInTimeZone(DateTimeOffset now, string tzId)
    {
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(tzId);
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, tz).DateTime);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return DateOnly.FromDateTime(now.UtcDateTime);
        }
    }

    private async Task TryRevalidateAsync(MembershipContext ctx, Guid membershipId, string trigger, string reason, CancellationToken ct)
    {
        try { await revalidation.RevalidateForMembershipAsync(ctx.OrgId, ctx.MembershipId, membershipId, trigger, reason, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException) { /* non-blocking review marker */ }
    }

    private static List<WorkforceUnavailableFact> NotFoundUnavailable() => [];

    // ---------------------------------------------------------------------
    // Directory
    // ---------------------------------------------------------------------
    public async Task<Result<TechnicianDirectoryPageView>> GetDirectoryAsync(
        MembershipContext ctx, string? query, Guid? departmentId, Guid? teamId, Guid? workcellId,
        Guid? skillId, string? qualificationFilter, string? certificationFilter,
        string? availabilityFilter, string? statusFilter, string? sort, int page, int pageSize,
        Guid? branchId, CancellationToken ct = default)
    {
        var read = RequireRead(ctx);
        if (read.IsFailure) return Result<TechnicianDirectoryPageView>.Fail(read.Error);
        if (ctx.BranchId.HasValue && branchId.HasValue && ctx.BranchId != branchId)
            return Result<TechnicianDirectoryPageView>.Fail(Errors.Forbidden("Branch-scoped members may only read their own branch."));
        var effectiveBranch = ctx.BranchId ?? branchId;
        if (query is { Length: > 100 }) return Result<TechnicianDirectoryPageView>.Fail(Errors.Validation("Search is limited to 100 characters."));
        page = page <= 0 ? 1 : page;
        pageSize = pageSize is < 1 or > 100 ? 25 : pageSize;
        var roster = await loader.LoadRosterAsync(ctx.OrgId, ct);
        var settings = await LoadSettingsAsync(ctx.OrgId, ctx.MembershipId, ct);
        var now = clock.UtcNow;
        var tz = await WorkforceSupport.OrgTimeZoneAsync(orgs, ctx.OrgId, ct);
        var today = DateInTimeZone(now, tz);
        var members = roster.Members.Where(m => !roster.PortalMembershipIds.Contains(m.MembershipId))
            .Where(m => effectiveBranch is null || m.BranchId == null || m.BranchId == effectiveBranch.Value)
            .ToList();
        // Availability now for every candidate is loaded in one batch query.
        var unavailNow = await loader.LoadUnavailableByMemberAsync(ctx.OrgId, members.Select(m => m.MembershipId).ToList(), now, now.AddSeconds(1), ct);
        var skillsById = (await store.ListSkillsAsync(ctx.OrgId, ct)).ToDictionary(s => s.SkillId);
        var certTypes = (await store.ListCertificationTypesAsync(ctx.OrgId, false, ct)).ToDictionary(t => t.CertificationTypeId);
        var activeAssignments = roster.WorkcenterAssignments.Where(a =>
            a.EffectiveFromUtc <= now && (a.EffectiveToUtc == null || a.EffectiveToUtc > now) && a.EndedAtUtc == null)
            .GroupBy(a => a.MembershipId).ToDictionary(g => g.Key, g => g.ToList());
        var workcellById = roster.Workcells.ToDictionary(w => w.WorkcellId);
        var unitById = roster.OrgUnits.ToDictionary(u => u.OrgUnitId);
        var unitLinks = roster.OrgUnitMembers.GroupBy(x => x.MembershipId).ToDictionary(g => g.Key, g => g.ToList());
        var skillsByMember = roster.MemberSkills.GroupBy(s => s.MembershipId).ToDictionary(g => g.Key, g => g.ToList());
        var certsByMember = roster.Certifications.GroupBy(c => c.MembershipId).ToDictionary(g => g.Key, g => g.ToList());
        var deptNameOf = new Dictionary<Guid, string>();
        foreach (var m in members)
        {
            var deptId = roster.Profiles.GetValueOrDefault(m.MembershipId)?.PrimaryDepartmentId
                ?? unitLinks.GetValueOrDefault(m.MembershipId)?.FirstOrDefault(l =>
                    unitById.TryGetValue(l.OrgUnitId, out var u) && u.Kind == OrgUnitKind.Department)?.OrgUnitId;
            if (deptId is { } did && unitById.TryGetValue(did, out var d)) deptNameOf[m.MembershipId] = d.Name;
        }
        // Build compact filter facts per member first (no calendar/workload read yet).
        var facts = members.Select(m =>
        {
            roster.Profiles.TryGetValue(m.MembershipId, out var profile);
            var operational = profile?.OperationalStatus
                ?? (m.MembershipStatus == "Active" ? WorkforceOperationalStatuses.Active : WorkforceOperationalStatuses.Inactive);
            var skills = skillsByMember.GetValueOrDefault(m.MembershipId) ?? [];
            var effectiveSkills = skills.Select(s => (Row: s, Effective: WorkforceSupport.EffectiveCompetencyStatus(s, now))).ToList();
            var verified = effectiveSkills.Where(x => CompetencyStatuses.IsVerifiedState(x.Effective)).ToList();
            var pending = effectiveSkills.Count(x => CompetencyStatuses.IsPending(x.Row.Status)
                || x.Row.Status == CompetencyStatuses.LegacyUnverified);
            var certs = certsByMember.GetValueOrDefault(m.MembershipId) ?? [];
            var effectiveCerts = certs.Select(c => (Row: c, Status: WorkforceSupport.EffectiveCertificationStatus(c, today, settings.WarningDays))).ToList();
            var expiring = effectiveCerts.Count(x => x.Status == CertificationStatuses.ExpiringSoon);
            var expired = effectiveCerts.Count(x => x.Status == CertificationStatuses.Expired);
            var activeCells = activeAssignments.GetValueOrDefault(m.MembershipId) ?? [];
            var unavailable = (unavailNow.GetValueOrDefault(m.MembershipId) ?? []).Count > 0;
            var deptId = profile?.PrimaryDepartmentId
                ?? unitLinks.GetValueOrDefault(m.MembershipId)?.FirstOrDefault(l =>
                    unitById.TryGetValue(l.OrgUnitId, out var u) && u.Kind == OrgUnitKind.Department)?.OrgUnitId;
            var cellId = profile?.PrimaryWorkcellId ?? activeCells.FirstOrDefault(a => a.IsPrimary)?.WorkcellId
                ?? activeCells.FirstOrDefault()?.WorkcellId;
            var skillNames = verified.Select(v => skillsById.GetValueOrDefault(v.Row.SkillId)?.Name ?? "?").Distinct().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            var deptName = deptId is { } d2 && unitById.TryGetValue(d2, out var du) ? du.Name : null;
            var cellName = cellId is { } cid && workcellById.TryGetValue(cid, out var wc) ? wc.Name : null;
            return new
            {
                Member = m, Profile = profile, Operational = operational, DeptId = deptId, DeptName = deptName,
                CellId = cellId, CellName = cellName, ActiveCells = activeCells, Skills = skills,
                EffectiveSkills = effectiveSkills, VerifiedCount = verified.Count, PendingCount = pending,
                VerifiedSkillNames = skillNames, Expiring = expiring, Expired = expired, Certs = certs,
                EffectiveCerts = effectiveCerts, UnavailableNow = unavailable
            };
        }).ToList();

        var q = WorkforceSupport.BlankToNull(query)?.ToLowerInvariant();
        var filtered = facts.Where(f =>
        {
            if (!string.IsNullOrEmpty(statusFilter) && !string.Equals(f.Operational, statusFilter, StringComparison.OrdinalIgnoreCase))
                return false;
            if (departmentId.HasValue)
            {
                var inDept = f.DeptId == departmentId
                    || (unitLinks.GetValueOrDefault(f.Member.MembershipId) ?? []).Any(l => l.OrgUnitId == departmentId);
                if (!inDept) return false;
            }
            if (teamId.HasValue)
            {
                if (!(unitLinks.GetValueOrDefault(f.Member.MembershipId) ?? []).Any(l => l.OrgUnitId == teamId)) return false;
            }
            if (workcellId.HasValue && f.ActiveCells.All(a => a.WorkcellId != workcellId)) return false;
            if (skillId.HasValue && f.Skills.All(s => s.SkillId != skillId)) return false;
            if (!string.IsNullOrWhiteSpace(qualificationFilter))
            {
                var qf = qualificationFilter.Trim().ToLowerInvariant();
                var ok = qf switch
                {
                    "verified" => f.VerifiedCount > 0,
                    "pending" => f.PendingCount > 0,
                    "expired" => f.EffectiveSkills.Any(x => x.Effective == CompetencyStatuses.Expired),
                    "suspended" => f.EffectiveSkills.Any(x => x.Effective == CompetencyStatuses.Suspended),
                    "revoked" => f.EffectiveSkills.Any(x => x.Effective == CompetencyStatuses.Revoked),
                    "none" => f.VerifiedCount == 0 && f.PendingCount == 0,
                    _ => true
                };
                if (!ok) return false;
            }
            if (!string.IsNullOrWhiteSpace(certificationFilter))
            {
                var cf = certificationFilter.Trim().ToLowerInvariant();
                var ok = cf switch
                {
                    "valid" => f.EffectiveCerts.Any(x => x.Status == CertificationStatuses.Verified),
                    "expiring" => f.Expiring > 0,
                    "expired" => f.Expired > 0,
                    "missing" => f.Certs.Count == 0,
                    "suspended" => f.EffectiveCerts.Any(x => x.Status == CertificationStatuses.Suspended),
                    "revoked" => f.EffectiveCerts.Any(x => x.Status == CertificationStatuses.Revoked),
                    _ => true
                };
                if (!ok) return false;
            }
            if (!string.IsNullOrWhiteSpace(availabilityFilter))
            {
                var af = availabilityFilter.Trim().ToLowerInvariant();
                var unavailable = f.UnavailableNow || f.Operational != WorkforceOperationalStatuses.Active;
                if (af == "available" && unavailable) return false;
                if (af == "unavailable" && !unavailable) return false;
            }
            if (q is not null)
            {
                var match = f.Member.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || f.Member.UserName.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || (f.Profile?.ProfessionalIdentifier?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (f.Profile?.JobTitle?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (f.DeptName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (f.CellName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                    || f.VerifiedSkillNames.Any(n => n.Contains(q, StringComparison.OrdinalIgnoreCase))
                    || f.Skills.Any(s => (skillsById.GetValueOrDefault(s.SkillId)?.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false))
                    || f.Certs.Any(c => certTypes.GetValueOrDefault(c.CertificationTypeId)?.Name.Contains(q, StringComparison.OrdinalIgnoreCase) == true);
                if (!match) return false;
            }
            return true;
        }).ToList();

        // Sort. Workload sort is approximated after page? We compute workload for all
        // filtered rows in bounded batches only when needed; default name sort otherwise.
        var sorted = (sort ?? "name").ToLowerInvariant() switch
        {
            "recent" => filtered.OrderByDescending(f => f.Profile?.UpdatedAtUtc ?? f.Member.CreatedAtUtc)
                .ThenBy(f => f.Member.DisplayName, StringComparer.OrdinalIgnoreCase).ToList(),
            "status" => filtered.OrderBy(f => f.Operational, StringComparer.Ordinal)
                .ThenBy(f => f.Member.DisplayName, StringComparer.OrdinalIgnoreCase).ToList(),
            _ => filtered.OrderBy(f => f.Member.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(f => f.Member.MembershipId).ToList()
        };
        var total = sorted.Count;
        var pageItems = sorted.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        var pageIds = pageItems.Select(x => x.Member.MembershipId).ToList();

        // Workload facts for the page only (batch query, no N+1).
        var windowEnd = now.AddDays(7);
        var scheduleBatch = pageIds.Count == 0 ? null
            : await schedule.GetScheduleContextAsync(ctx.OrgId, effectiveBranch, pageIds, now, windowEnd, ct);
        var scheduleByMember = scheduleBatch?.Members.ToDictionary(m => m.MembershipId) ?? [];
        var unavail7 = pageIds.Count == 0 ? new Dictionary<Guid, List<WorkforceUnavailableFact>>()
            : await loader.LoadUnavailableByMemberAsync(ctx.OrgId, pageIds, now, windowEnd, ct);
        var runs = await schedule.ListRunsForRevalidationAsync(ctx.OrgId, ct);
        var publishedAllocs = runs.Where(r => r.Status == OptimizationRunStatuses.Published)
            .SelectMany(r => r.Allocations)
            .Where(a => a.TechnicianMembershipId.HasValue && pageIds.Contains(a.TechnicianMembershipId.Value)
                && a.StartUtc < windowEnd && a.EndUtc > now).ToList();
        var taskFacts = pageIds.Count == 0 ? []
            : await store.ListTaskFactsAsync(ctx.OrgId, effectiveBranch, pageIds, null, null, ct);
        var activeTaskCounts = taskFacts.Where(t => t.Status is "Open" or "InProgress" or "Blocked")
            .GroupBy(t => t.AssignedMembershipId ?? Guid.Empty).ToDictionary(g => g.Key, g => g.Count());

        int AvailableMinutes(WorkforceMemberSchedule? ms, List<WorkforceUnavailableFact> unavail)
        {
            if (ms is null) return 0;
            var minutes = 0;
            foreach (var seg in ms.WithBreaks)
            {
                var length = (seg.EndUtc - seg.StartUtc).TotalMinutes;
                foreach (var u in unavail)
                {
                    var start = u.StartUtc > seg.StartUtc ? u.StartUtc : seg.StartUtc;
                    var end = u.EndUtc < seg.EndUtc ? u.EndUtc : seg.EndUtc;
                    if (end > start) length -= (end - start).TotalMinutes;
                }
                minutes += Math.Max(0, (int)Math.Round(length));
            }
            return Math.Max(0, minutes);
        }

        var items = new List<TechnicianDirectoryItemView>();
        foreach (var f in pageItems)
        {
            var ms = scheduleByMember.GetValueOrDefault(f.Member.MembershipId);
            var unavail = unavail7.GetValueOrDefault(f.Member.MembershipId) ?? [];
            var available = AvailableMinutes(ms, unavail);
            var planned = publishedAllocs.Where(a => a.TechnicianMembershipId == f.Member.MembershipId).Sum(a => a.Minutes);
            var activeTasks = activeTaskCounts.GetValueOrDefault(f.Member.MembershipId);
            string indicator;
            if (f.Operational != WorkforceOperationalStatuses.Active || f.UnavailableNow) indicator = "Unavailable";
            else if (available <= 0) indicator = "InsufficientQualifiedCapacity";
            else
            {
                var util = available <= 0 ? 0 : 100.0 * planned / available;
                indicator = util > settings.Settings.OverloadedPercent ? "Overloaded"
                    : util >= settings.Settings.HighWorkloadPercent ? "High"
                    : util < settings.Settings.UnderutilizedPercent ? "Underutilized" : "Balanced";
            }
            var canSeeEmail = ctx.MembershipId == f.Member.MembershipId || ctx.Has("workforce.manage") || ctx.Has("users.read");
            items.Add(new TechnicianDirectoryItemView(
                f.Member.MembershipId, f.Member.DisplayName, f.Member.UserName,
                canSeeEmail ? WorkforceSupport.BlankToNull(f.Member.Email) : null,
                f.Member.BranchId, f.Profile?.ProfessionalIdentifier, f.Profile?.JobTitle,
                f.Operational, f.Member.MembershipStatus, f.DeptId, f.DeptName, f.CellId, f.CellName,
                f.ActiveCells.Select(a => ToWorkcellRef(workcellById, a.WorkcellId, a.IsPrimary)).ToList(),
                f.VerifiedCount, f.PendingCount, f.VerifiedSkillNames, f.Expiring, f.Expired,
                f.UnavailableNow || f.Operational != WorkforceOperationalStatuses.Active,
                f.UnavailableNow ? "Unavailable during current period"
                    : f.Operational != WorkforceOperationalStatuses.Active ? $"Status: {f.Operational}" : null,
                indicator, activeTasks, planned, available,
                WorkforceSupport.Iso(f.Profile?.UpdatedAtUtc ?? f.Member.CreatedAtUtc),
                RowVersionCodec.ToToken(f.Profile?.RowVersion)));
        }
        return Result<TechnicianDirectoryPageView>.Ok(new TechnicianDirectoryPageView(
            items, total, page, pageSize, WorkforceSupport.Iso(now)));
    }

    private static WorkforceWorkcellRefView ToWorkcellRef(
        Dictionary<Guid, WorkforceWorkcellRow> cells, Guid id, bool primaryHint = false)
    {
        cells.TryGetValue(id, out var w);
        return new WorkforceWorkcellRefView(id, w?.Name ?? "?", w?.Code, w?.Category, w?.BranchId, w?.IsActive ?? false);
    }

    // ---------------------------------------------------------------------
    // Profile
    // ---------------------------------------------------------------------
    public async Task<Result<TechnicianProfileView>> GetProfileAsync(
        MembershipContext ctx, Guid membershipId, CancellationToken ct = default)
    {
        var self = ctx.MembershipId == membershipId;
        if (!self) { var read = RequireRead(ctx); if (read.IsFailure) return Result<TechnicianProfileView>.Fail(read.Error); }
        var roster = await loader.LoadRosterAsync(ctx.OrgId, ct);
        var member = roster.Members.FirstOrDefault(m => m.MembershipId == membershipId);
        if (member is null) return Result<TechnicianProfileView>.Fail(Errors.NotFound("technician", membershipId.ToString()));
        if (ctx.BranchId.HasValue && member.BranchId != ctx.BranchId)
            return Result<TechnicianProfileView>.Fail(Errors.Forbidden("Branch-scoped members may only access technicians in their branch."));
        roster.Profiles.TryGetValue(membershipId, out var profile);
        var operational = profile?.OperationalStatus
            ?? (member.MembershipStatus == "Active" ? WorkforceOperationalStatuses.Active : WorkforceOperationalStatuses.Inactive);
        var now = clock.UtcNow;
        var tz = await WorkforceSupport.OrgTimeZoneAsync(orgs, ctx.OrgId, ct);
        var today = DateInTimeZone(now, tz);
        var settings = await LoadSettingsAsync(ctx.OrgId, ctx.MembershipId, ct);
        var skills = roster.MemberSkills.Where(s => s.MembershipId == membershipId).ToList();
        var verified = skills.Count(s => CompetencyStatuses.IsVerifiedState(WorkforceSupport.EffectiveCompetencyStatus(s, now)));
        var pending = skills.Count(s => CompetencyStatuses.IsPending(s.Status) || s.Status == CompetencyStatuses.LegacyUnverified);
        var certs = roster.Certifications.Where(c => c.MembershipId == membershipId).ToList();
        var effectiveCerts = certs.Select(c => WorkforceSupport.EffectiveCertificationStatus(c, today, settings.WarningDays)).ToList();
        var validCerts = effectiveCerts.Count(s => s == CertificationStatuses.Verified);
        var warningCerts = effectiveCerts.Count(s => s == CertificationStatuses.ExpiringSoon);
        var expiredCerts = effectiveCerts.Count(s => s == CertificationStatuses.Expired);
        var unitById = roster.OrgUnits.ToDictionary(u => u.OrgUnitId);
        var unitLinks = roster.OrgUnitMembers.Where(l => l.MembershipId == membershipId).ToList();
        var unitRefs = new List<WorkforceOrgUnitRefView>();
        foreach (var link in unitLinks)
        {
            if (unitById.TryGetValue(link.OrgUnitId, out var unit))
                unitRefs.Add(new WorkforceOrgUnitRefView(unit.OrgUnitId, unit.Name, unit.Kind.ToString(),
                    unit.Description, link.IsLead, roster.OrgUnitMembers.Count(x => x.OrgUnitId == unit.OrgUnitId)));
        }
        if (profile?.PrimaryDepartmentId is { } pdId && unitRefs.All(u => u.OrgUnitId != pdId)
            && unitById.TryGetValue(pdId, out var pd))
            unitRefs.Add(new WorkforceOrgUnitRefView(pd.OrgUnitId, pd.Name, pd.Kind.ToString(), pd.Description,
                false, roster.OrgUnitMembers.Count(x => x.OrgUnitId == pd.OrgUnitId)));
        var cellById = roster.Workcells.ToDictionary(w => w.WorkcellId);
        var assignments = roster.WorkcenterAssignments
            .Where(a => a.MembershipId == membershipId && a.EndedAtUtc == null && (a.EffectiveToUtc == null || a.EffectiveToUtc > now))
            .OrderByDescending(a => a.IsPrimary).ThenBy(a => a.EffectiveFromUtc)
            .Select(a => new TechnicianWorkcenterAssignmentView(
                a.AssignmentId, a.WorkcellId, cellById.GetValueOrDefault(a.WorkcellId)?.Name ?? "?",
                cellById.GetValueOrDefault(a.WorkcellId)?.Category, a.IsPrimary,
                WorkforceSupport.Iso(a.EffectiveFromUtc),
                a.EffectiveToUtc.HasValue ? WorkforceSupport.Iso(a.EffectiveToUtc) : null,
                a.Notes, true)).ToList();
        var deptId = profile?.PrimaryDepartmentId
            ?? unitLinks.FirstOrDefault(l => unitById.GetValueOrDefault(l.OrgUnitId)?.Kind == OrgUnitKind.Department)?.OrgUnitId;
        var deptName = deptId is { } d && unitById.TryGetValue(d, out var du) ? du.Name : null;
        var cellId = profile?.PrimaryWorkcellId
            ?? assignments.FirstOrDefault(a => a.IsPrimary)?.WorkcellId ?? assignments.FirstOrDefault()?.WorkcellId;
        var cellName = cellId is { } c && cellById.TryGetValue(c, out var cw) ? cw.Name : null;
        var canSeePrivate = self || ctx.Has("workforce.manage") || ctx.Has("users.read");
        return Result<TechnicianProfileView>.Ok(new TechnicianProfileView(
            member.MembershipId, member.UserId, member.DisplayName, member.UserName,
            canSeePrivate ? WorkforceSupport.BlankToNull(member.Email) : null,
            member.BranchId, member.MembershipStatus, operational, profile is not null,
            canSeePrivate ? profile?.ProfessionalIdentifier : null,
            profile?.JobTitle, canSeePrivate ? profile?.ProfessionalRole : null,
            deptId, deptName, cellId, cellName, profile?.Biography,
            canSeePrivate ? profile?.ContactEmail : null, canSeePrivate ? profile?.ContactPhone : null,
            WorkforceSupport.Iso(profile?.JoinedAtUtc ?? member.CreatedAtUtc),
            unitRefs.OrderBy(u => u.Name, StringComparer.OrdinalIgnoreCase).ToList(), assignments,
            verified, pending, validCerts, warningCerts, expiredCerts,
            WorkforceSupport.Iso(member.CreatedAtUtc),
            WorkforceSupport.Iso(profile?.UpdatedAtUtc ?? member.CreatedAtUtc),
            RowVersionCodec.ToToken(profile?.RowVersion),
            WorkforceSupport.Iso(profile?.UpdatedAtUtc ?? member.CreatedAtUtc)));
    }

    public async Task<Result<TechnicianProfileView>> CreateProfileAsync(
        MembershipContext ctx, TechnicianCreateProfileInput input, CancellationToken ct = default)
    {
        var manage = RequireManage(ctx);
        if (manage.IsFailure) return Result<TechnicianProfileView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechnicianProfileView>.Fail(writable.Error);
        if (input.MembershipId == Guid.Empty)
            return Result<TechnicianProfileView>.Fail(Errors.Validation("MembershipId is required. Invite the user through the existing members workflow first."));
        var member = await store.GetMemberIdentityAsync(ctx.OrgId, input.MembershipId, ct);
        if (member is null) return Result<TechnicianProfileView>.Fail(Errors.NotFound("membership", input.MembershipId.ToString()));
        if (await store.GetProfileAsync(ctx.OrgId, input.MembershipId, ct) is not null)
            return Result<TechnicianProfileView>.Fail(Errors.Conflict("A technician profile already exists for this membership."));
        var validation = await ValidateProfileFieldsAsync(ctx.OrgId, null, input.ProfessionalIdentifier, input.JobTitle,
            input.ProfessionalRole, input.PrimaryDepartmentId, input.PrimaryWorkcellId, input.Biography,
            input.ContactEmail, input.ContactPhone, ct);
        if (validation.IsFailure) return Result<TechnicianProfileView>.Fail(validation.Error);
        var now = clock.UtcNow;
        var row = new TechnicianProfile
        {
            MembershipId = input.MembershipId, OrgId = ctx.OrgId,
            ProfessionalIdentifier = WorkforceSupport.BlankToNull(input.ProfessionalIdentifier),
            JobTitle = WorkforceSupport.BlankToNull(input.JobTitle),
            ProfessionalRole = WorkforceSupport.BlankToNull(input.ProfessionalRole),
            PrimaryDepartmentId = input.PrimaryDepartmentId, PrimaryWorkcellId = input.PrimaryWorkcellId,
            Biography = WorkforceSupport.BlankToNull(input.Biography),
            ContactEmail = WorkforceSupport.BlankToNull(input.ContactEmail),
            ContactPhone = WorkforceSupport.BlankToNull(input.ContactPhone),
            JoinedAtUtc = input.JoinedAtUtc ?? member.CreatedAtUtc,
            OperationalStatus = member.MembershipStatus == "Active"
                ? WorkforceOperationalStatuses.Active : WorkforceOperationalStatuses.Inactive,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddProfileAsync(row, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.technician-profile.created",
            "technician-profile", row.MembershipId, "success", row.JobTitle, ct);
        return await GetProfileAsync(ctx, input.MembershipId, ct);
    }

    public async Task<Result<TechnicianProfileView>> UpdateProfileAsync(
        MembershipContext ctx, Guid membershipId, TechnicianProfileUpdateInput input, CancellationToken ct = default)
    {
        var self = ctx.MembershipId == membershipId;
        var canManage = ctx.Has("workforce.manage");
        if (!self && !canManage) return Result<TechnicianProfileView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechnicianProfileView>.Fail(writable.Error);
        var member = await store.GetMemberIdentityAsync(ctx.OrgId, membershipId, ct);
        if (member is null) return Result<TechnicianProfileView>.Fail(Errors.NotFound("technician", membershipId.ToString()));
        if (self && !canManage)
        {
            if (input.ProfessionalIdentifier is not null || input.ProfessionalRole is not null
                || input.PrimaryDepartmentId is not null || input.PrimaryWorkcellId is not null
                || input.JoinedAtUtc is not null)
                return Result<TechnicianProfileView>.Fail(Errors.Forbidden(
                    "Technicians may only update their own biography and contact details; operational fields require workforce.manage."));
        }
        var profile = await store.GetProfileAsync(ctx.OrgId, membershipId, ct);
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, profile?.RowVersion))
            return Result<TechnicianProfileView>.Fail(Errors.Conflict("Technician profile changed concurrently; reload and retry."));
        var now = clock.UtcNow;
        if (profile is null)
        {
            profile = new TechnicianProfile
            {
                MembershipId = membershipId, OrgId = ctx.OrgId,
                OperationalStatus = member.MembershipStatus == "Active"
                    ? WorkforceOperationalStatuses.Active : WorkforceOperationalStatuses.Inactive,
                CreatedAtUtc = now, UpdatedAtUtc = now
            };
            await store.AddProfileAsync(profile, ct);
        }
        var validation = await ValidateProfileFieldsAsync(ctx.OrgId, membershipId, input.ProfessionalIdentifier, input.JobTitle,
            input.ProfessionalRole, input.PrimaryDepartmentId, input.PrimaryWorkcellId, input.Biography,
            input.ContactEmail, input.ContactPhone, ct);
        if (validation.IsFailure) return Result<TechnicianProfileView>.Fail(validation.Error);
        if (canManage)
        {
            profile.ProfessionalIdentifier = WorkforceSupport.BlankToNull(input.ProfessionalIdentifier);
            profile.ProfessionalRole = WorkforceSupport.BlankToNull(input.ProfessionalRole);
            profile.PrimaryDepartmentId = input.PrimaryDepartmentId;
            profile.PrimaryWorkcellId = input.PrimaryWorkcellId;
            profile.JoinedAtUtc = input.JoinedAtUtc ?? profile.JoinedAtUtc;
            profile.JobTitle = WorkforceSupport.BlankToNull(input.JobTitle);
        }
        else
        {
            // Self-service keeps existing operational fields unless explicitly supplied.
            if (input.JobTitle is not null) profile.JobTitle = WorkforceSupport.BlankToNull(input.JobTitle);
        }
        profile.Biography = WorkforceSupport.BlankToNull(input.Biography);
        profile.ContactEmail = WorkforceSupport.BlankToNull(input.ContactEmail);
        profile.ContactPhone = WorkforceSupport.BlankToNull(input.ContactPhone);
        profile.UpdatedAtUtc = now;
        await store.UpdateProfileAsync(profile, ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TechnicianProfileView>.Fail(Errors.Conflict("Technician profile changed concurrently; reload and retry.")); }
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.technician-profile.updated",
            "technician-profile", membershipId, "success", $"self={self}", ct);
        return await GetProfileAsync(ctx, membershipId, ct);
    }

    private async Task<Result> ValidateProfileFieldsAsync(
        Guid orgId, Guid? excludeMembershipId, string? professionalIdentifier, string? jobTitle, string? professionalRole,
        Guid? primaryDepartmentId, Guid? primaryWorkcellId, string? biography, string? contactEmail,
        string? contactPhone, CancellationToken ct)
    {
        var pid = WorkforceSupport.BlankToNull(professionalIdentifier);
        if (pid is { Length: > 50 }) return Result.Fail(Errors.Validation("Professional identifier is limited to 50 characters."));
        if (pid is not null)
        {
            var duplicate = (await store.ListProfilesAsync(orgId, ct)).Any(p =>
                p.MembershipId != excludeMembershipId
                && string.Equals(p.ProfessionalIdentifier, pid, StringComparison.OrdinalIgnoreCase));
            if (duplicate) return Result.Fail(Errors.Conflict("This professional identifier is already assigned to another technician."));
        }
        if (WorkforceSupport.BlankToNull(jobTitle) is { Length: > 120 }) return Result.Fail(Errors.Validation("Job title is limited to 120 characters."));
        if (WorkforceSupport.BlankToNull(professionalRole) is { Length: > 80 }) return Result.Fail(Errors.Validation("Professional role is limited to 80 characters."));
        if (WorkforceSupport.BlankToNull(biography) is { Length: > 2000 }) return Result.Fail(Errors.Validation("Biography is limited to 2000 characters."));
        var email = WorkforceSupport.BlankToNull(contactEmail);
        if (email is { Length: > 200 } || (email is not null && (!email.Contains('@') || email.Any(char.IsWhiteSpace))))
            return Result.Fail(Errors.Validation("Contact email is invalid or too long (max 200)."));
        if (WorkforceSupport.BlankToNull(contactPhone) is { Length: > 50 }) return Result.Fail(Errors.Validation("Contact phone is limited to 50 characters."));
        if (primaryDepartmentId is { } deptId)
        {
            var unit = await store.GetOrgUnitAsync(orgId, deptId, ct);
            if (unit is null) return Result.Fail(Errors.NotFound("department", deptId.ToString()));
        }
        if (primaryWorkcellId is { } cellId)
        {
            var cells = await store.ListWorkcellsAsync(orgId, ct);
            if (cells.All(w => w.WorkcellId != cellId)) return Result.Fail(Errors.NotFound("workcell", cellId.ToString()));
        }
        return Result.Ok();
    }

    public async Task<Result<TechnicianProfileView>> SetStatusAsync(
        MembershipContext ctx, Guid membershipId, TechnicianStatusInput input, CancellationToken ct = default)
    {
        var manage = RequireManage(ctx);
        if (manage.IsFailure) return Result<TechnicianProfileView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechnicianProfileView>.Fail(writable.Error);
        var status = (input.Status ?? string.Empty).Trim();
        if (!WorkforceOperationalStatuses.IsKnown(status))
            return Result<TechnicianProfileView>.Fail(Errors.Validation("Unknown operational status."));
        var reason = (input.Reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 500)
            return Result<TechnicianProfileView>.Fail(Errors.Validation("A status reason is required (3-500 characters)."));
        var member = await store.GetMemberIdentityAsync(ctx.OrgId, membershipId, ct);
        if (member is null) return Result<TechnicianProfileView>.Fail(Errors.NotFound("technician", membershipId.ToString()));
        if (ctx.BranchId.HasValue && member.BranchId != ctx.BranchId)
            return Result<TechnicianProfileView>.Fail(Errors.Forbidden("Branch-scoped members may only change technicians in their branch."));
        var profile = await store.GetProfileAsync(ctx.OrgId, membershipId, ct);
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, profile?.RowVersion))
            return Result<TechnicianProfileView>.Fail(Errors.Conflict("Technician profile changed concurrently; reload and retry."));
        var now = clock.UtcNow;
        if (profile is null)
        {
            profile = new TechnicianProfile
            {
                MembershipId = membershipId, OrgId = ctx.OrgId, OperationalStatus = WorkforceOperationalStatuses.Active,
                CreatedAtUtc = now, UpdatedAtUtc = now
            };
            await store.AddProfileAsync(profile, ct);
        }
        if (profile.OperationalStatus == status)
            return Result<TechnicianProfileView>.Fail(Errors.Conflict($"Technician is already in status {status}."));
        var previous = profile.OperationalStatus;
        profile.OperationalStatus = status;
        profile.UpdatedAtUtc = now;
        await store.UpdateProfileAsync(profile, ct);
        await store.AddStatusHistoryAsync(new TechnicianStatusHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = membershipId,
            PreviousStatus = previous, NewStatus = status, Reason = reason,
            ActorMembershipId = ctx.MembershipId, OccurredAtUtc = now
        }, ct);
        if (status != WorkforceOperationalStatuses.Active)
        {
            var active = await store.ListWorkcenterAssignmentsAsync(ctx.OrgId, membershipId, activeOnly: true, ct);
            foreach (var a in active)
            {
                a.EffectiveToUtc = now;
                a.EndedAtUtc = now;
                a.EndedByMembershipId = ctx.MembershipId;
                await store.UpdateWorkcenterAssignmentAsync(a, ct);
                if (profile.PrimaryWorkcellId == a.WorkcellId)
                {
                    profile.PrimaryWorkcellId = null;
                    await store.UpdateProfileAsync(profile, ct);
                }
            }
        }
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.technician.status",
            "technician-profile", membershipId, "success", $"{previous}->{status};{reason}", ct);
        await TryRevalidateAsync(ctx, membershipId, "technician-status-changed", $"Operational status {previous} -> {status}: {reason}", ct);
        return await GetProfileAsync(ctx, membershipId, ct);
    }

    public async Task<Result<IReadOnlyList<TechnicianStatusHistoryView>>> GetStatusHistoryAsync(
        MembershipContext ctx, Guid membershipId, CancellationToken ct = default)
    {
        var self = ctx.MembershipId == membershipId;
        if (!self) { var read = RequireRead(ctx); if (read.IsFailure) return Result<IReadOnlyList<TechnicianStatusHistoryView>>.Fail(read.Error); }
        var member = await store.GetMemberIdentityAsync(ctx.OrgId, membershipId, ct);
        if (member is null) return Result<IReadOnlyList<TechnicianStatusHistoryView>>.Fail(Errors.NotFound("technician", membershipId.ToString()));
        if (ctx.BranchId.HasValue && member.BranchId != ctx.BranchId)
            return Result<IReadOnlyList<TechnicianStatusHistoryView>>.Fail(Errors.Forbidden());
        var rows = await store.ListStatusHistoryAsync(ctx.OrgId, membershipId, ct);
        var identities = (await store.ListMemberIdentitiesAsync(ctx.OrgId, ct)).ToDictionary(m => m.MembershipId, m => m.DisplayName);
        return Result<IReadOnlyList<TechnicianStatusHistoryView>>.Ok(rows.Select(h => new TechnicianStatusHistoryView(
            h.HistoryId, h.PreviousStatus, h.NewStatus, h.Reason, h.ActorMembershipId,
            identities.GetValueOrDefault(h.ActorMembershipId), WorkforceSupport.Iso(h.OccurredAtUtc))).ToList());
    }

    // ---------------------------------------------------------------------
    // Organization units (reuses existing OrgUnits/OrgUnitMembers tables)
    // ---------------------------------------------------------------------
    public async Task<Result<IReadOnlyList<WorkforceOrgUnitRefView>>> ListOrgUnitsAsync(
        MembershipContext ctx, string? kind = null, CancellationToken ct = default)
    {
        var read = RequireRead(ctx);
        if (read.IsFailure) return Result<IReadOnlyList<WorkforceOrgUnitRefView>>.Fail(read.Error);
        OrgUnitKind? filter = null;
        if (!string.IsNullOrWhiteSpace(kind))
        {
            if (!Enum.TryParse<OrgUnitKind>(kind.Trim(), true, out var parsed))
                return Result<IReadOnlyList<WorkforceOrgUnitRefView>>.Fail(Errors.Validation("Unknown organization unit kind."));
            filter = parsed;
        }
        var units = await store.ListOrgUnitsAsync(ctx.OrgId, ct);
        var links = await store.ListOrgUnitMembersAsync(ctx.OrgId, null, ct);
        var counts = links.GroupBy(l => l.OrgUnitId).ToDictionary(g => g.Key, g => g.Count());
        var list = units.Where(u => filter is null || u.Kind == filter)
            .Select(u => new WorkforceOrgUnitRefView(u.OrgUnitId, u.Name, u.Kind.ToString(), u.Description,
                u.ManagerMembershipId == ctx.MembershipId, counts.GetValueOrDefault(u.OrgUnitId))).ToList();
        return Result<IReadOnlyList<WorkforceOrgUnitRefView>>.Ok(list);
    }

    public async Task<Result<WorkforceOrgUnitRefView>> CreateOrgUnitAsync(
        MembershipContext ctx, WorkforceOrgUnitInput input, CancellationToken ct = default)
    {
        var manage = RequireManage(ctx);
        if (manage.IsFailure) return Result<WorkforceOrgUnitRefView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<WorkforceOrgUnitRefView>.Fail(writable.Error);
        var validation = await ValidateOrgUnitInputAsync(ctx.OrgId, null, input, ct);
        if (validation.IsFailure) return Result<WorkforceOrgUnitRefView>.Fail(validation.Error);
        var (name, kind, parentId, managerId, desc, sort, active) = validation.Value;
        var now = clock.UtcNow;
        var row = new OrgUnit
        {
            OrgUnitId = Guid.NewGuid(), OrgId = ctx.OrgId, ParentId = parentId, Name = name, Kind = kind,
            ManagerMembershipId = managerId, Description = desc, SortOrder = sort, IsActive = active,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddOrgUnitAsync(row, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.org-unit.created",
            "org-unit", row.OrgUnitId, "success", row.Name, ct);
        return Result<WorkforceOrgUnitRefView>.Ok(new WorkforceOrgUnitRefView(row.OrgUnitId, row.Name, row.Kind.ToString(),
            row.Description, row.ManagerMembershipId == ctx.MembershipId, 0));
    }

    public async Task<Result<WorkforceOrgUnitRefView>> UpdateOrgUnitAsync(
        MembershipContext ctx, Guid unitId, WorkforceOrgUnitInput input, CancellationToken ct = default)
    {
        var manage = RequireManage(ctx);
        if (manage.IsFailure) return Result<WorkforceOrgUnitRefView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<WorkforceOrgUnitRefView>.Fail(writable.Error);
        var row = await store.GetOrgUnitAsync(ctx.OrgId, unitId, ct);
        if (row is null) return Result<WorkforceOrgUnitRefView>.Fail(Errors.NotFound("org-unit", unitId.ToString()));
        var validation = await ValidateOrgUnitInputAsync(ctx.OrgId, unitId, input, ct);
        if (validation.IsFailure) return Result<WorkforceOrgUnitRefView>.Fail(validation.Error);
        var (name, kind, parentId, managerId, desc, sort, active) = validation.Value;
        row.Name = name;
        row.Kind = kind;
        row.ParentId = parentId;
        row.ManagerMembershipId = managerId;
        row.Description = desc;
        row.SortOrder = sort;
        row.IsActive = active;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateOrgUnitAsync(row, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.org-unit.updated",
            "org-unit", row.OrgUnitId, "success", row.Name, ct);
        var count = (await store.ListOrgUnitMembersAsync(ctx.OrgId, unitId, ct)).Count;
        return Result<WorkforceOrgUnitRefView>.Ok(new WorkforceOrgUnitRefView(row.OrgUnitId, row.Name, row.Kind.ToString(),
            row.Description, row.ManagerMembershipId == ctx.MembershipId, count));
    }

    private async Task<Result<(string Name, OrgUnitKind Kind, Guid? ParentId, Guid? ManagerId, string? Desc, int Sort, bool Active)>> ValidateOrgUnitInputAsync(
        Guid orgId, Guid? existingId, WorkforceOrgUnitInput input, CancellationToken ct)
    {
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 150)
            return Result<(string, OrgUnitKind, Guid?, Guid?, string?, int, bool)>.Fail(Errors.Validation("Name is required (2-150 characters)."));
        if (!Enum.TryParse<OrgUnitKind>(input.Kind?.Trim(), true, out var kind))
            return Result<(string, OrgUnitKind, Guid?, Guid?, string?, int, bool)>.Fail(Errors.Validation("Kind must be Unit, Department or Team."));
        var units = await store.ListOrgUnitsAsync(orgId, ct);
        if (input.ParentId is { } pid)
        {
            if (pid == existingId) return Result<(string, OrgUnitKind, Guid?, Guid?, string?, int, bool)>.Fail(Errors.Validation("A unit cannot be its own parent."));
            if (units.All(u => u.OrgUnitId != pid))
                return Result<(string, OrgUnitKind, Guid?, Guid?, string?, int, bool)>.Fail(Errors.NotFound("org-unit", pid.ToString()));
            if (existingId.HasValue)
            {
                var cursor = units.FirstOrDefault(u => u.OrgUnitId == pid);
                var seen = new HashSet<Guid> { existingId.Value };
                while (cursor is not null)
                {
                    if (!seen.Add(cursor.OrgUnitId))
                        return Result<(string, OrgUnitKind, Guid?, Guid?, string?, int, bool)>.Fail(Errors.Validation("Moving this unit would create a hierarchy cycle."));
                    if (cursor.ParentId is null) break;
                    cursor = units.FirstOrDefault(u => u.OrgUnitId == cursor.ParentId);
                }
            }
        }
        if (input.ManagerMembershipId is { } mid)
        {
            var manager = await store.GetMemberIdentityAsync(orgId, mid, ct);
            if (manager is null) return Result<(string, OrgUnitKind, Guid?, Guid?, string?, int, bool)>.Fail(Errors.NotFound("manager", mid.ToString()));
        }
        var desc = WorkforceSupport.BlankToNull(input.Description);
        if (desc is { Length: > 1000 }) return Result<(string, OrgUnitKind, Guid?, Guid?, string?, int, bool)>.Fail(Errors.Validation("Description is limited to 1000 characters."));
        if (units.Any(u => u.OrgUnitId != existingId && string.Equals(u.Name, name, StringComparison.OrdinalIgnoreCase) && u.Kind == kind))
            return Result<(string, OrgUnitKind, Guid?, Guid?, string?, int, bool)>.Fail(Errors.Conflict("An organization unit with this name and kind already exists."));
        return Result<(string, OrgUnitKind, Guid?, Guid?, string?, int, bool)>.Ok(
            (name, kind, input.ParentId, input.ManagerMembershipId, desc, input.SortOrder ?? 0, input.IsActive ?? true));
    }

    public async Task<Result> AddOrgUnitMemberAsync(
        MembershipContext ctx, Guid unitId, WorkforceOrgUnitMemberInput input, CancellationToken ct = default)
    {
        var manage = RequireManage(ctx);
        if (manage.IsFailure) return manage;
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var unit = await store.GetOrgUnitAsync(ctx.OrgId, unitId, ct);
        if (unit is null) return Result.Fail(Errors.NotFound("org-unit", unitId.ToString()));
        var member = await store.GetMemberIdentityAsync(ctx.OrgId, input.MembershipId, ct);
        if (member is null) return Result.Fail(Errors.NotFound("membership", input.MembershipId.ToString()));
        var links = await store.ListOrgUnitMembersAsync(ctx.OrgId, unitId, ct);
        if (links.Any(l => l.MembershipId == input.MembershipId))
            return Result.Fail(Errors.Conflict("This member already belongs to the organization unit."));
        await store.AddOrgUnitMemberAsync(new OrgUnitMember
        {
            OrgUnitMemberId = Guid.NewGuid(), OrgId = ctx.OrgId, OrgUnitId = unitId,
            MembershipId = input.MembershipId, IsLead = input.IsLead ?? false, JoinedAtUtc = clock.UtcNow
        }, ct);
        var profile = await store.GetProfileAsync(ctx.OrgId, input.MembershipId, ct);
        if (unit.Kind == OrgUnitKind.Department && profile is not null && profile.PrimaryDepartmentId is null)
        {
            profile.PrimaryDepartmentId = unitId;
            profile.UpdatedAtUtc = clock.UtcNow;
            await store.UpdateProfileAsync(profile, ct);
        }
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.org-unit.member-added",
            "org-unit", unitId, "success", $"membership={input.MembershipId}", ct);
        return Result.Ok();
    }

    public async Task<Result> RemoveOrgUnitMemberAsync(
        MembershipContext ctx, Guid unitId, Guid membershipId, CancellationToken ct = default)
    {
        var manage = RequireManage(ctx);
        if (manage.IsFailure) return manage;
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var unit = await store.GetOrgUnitAsync(ctx.OrgId, unitId, ct);
        if (unit is null) return Result.Fail(Errors.NotFound("org-unit", unitId.ToString()));
        var link = (await store.ListOrgUnitMembersAsync(ctx.OrgId, unitId, ct))
            .FirstOrDefault(l => l.MembershipId == membershipId);
        if (link is null) return Result.Fail(Errors.NotFound("org-unit-member", membershipId.ToString()));
        await store.RemoveOrgUnitMemberAsync(link, ct);
        var profile = await store.GetProfileAsync(ctx.OrgId, membershipId, ct);
        if (profile is not null && profile.PrimaryDepartmentId == unitId)
        {
            profile.PrimaryDepartmentId = null;
            profile.UpdatedAtUtc = clock.UtcNow;
            await store.UpdateProfileAsync(profile, ct);
        }
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.org-unit.member-removed",
            "org-unit", unitId, "success", $"membership={membershipId}", ct);
        return Result.Ok();
    }

    // ---------------------------------------------------------------------
    // Work-center assignments
    // ---------------------------------------------------------------------
    public async Task<Result<IReadOnlyList<WorkforceWorkcellRefView>>> ListWorkcellsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var read = RequireRead(ctx);
        if (read.IsFailure) return Result<IReadOnlyList<WorkforceWorkcellRefView>>.Fail(read.Error);
        var cells = await store.ListWorkcellsAsync(ctx.OrgId, ct);
        var filtered = ctx.BranchId.HasValue
            ? cells.Where(w => w.BranchId == null || w.BranchId == ctx.BranchId).ToList()
            : cells;
        return Result<IReadOnlyList<WorkforceWorkcellRefView>>.Ok(filtered.Select(w =>
            new WorkforceWorkcellRefView(w.WorkcellId, w.Name, w.Code, w.Category, w.BranchId, w.IsActive)).ToList());
    }

    public async Task<Result<IReadOnlyList<TechnicianWorkcenterAssignmentView>>> ListWorkcentersAsync(
        MembershipContext ctx, Guid membershipId, bool includeEnded = false, CancellationToken ct = default)
    {
        var self = ctx.MembershipId == membershipId;
        if (!self) { var read = RequireRead(ctx); if (read.IsFailure) return Result<IReadOnlyList<TechnicianWorkcenterAssignmentView>>.Fail(read.Error); }
        var member = await store.GetMemberIdentityAsync(ctx.OrgId, membershipId, ct);
        if (member is null) return Result<IReadOnlyList<TechnicianWorkcenterAssignmentView>>.Fail(Errors.NotFound("technician", membershipId.ToString()));
        if (ctx.BranchId.HasValue && member.BranchId != ctx.BranchId)
            return Result<IReadOnlyList<TechnicianWorkcenterAssignmentView>>.Fail(Errors.Forbidden());
        var rows = await store.ListWorkcenterAssignmentsAsync(ctx.OrgId, membershipId, false, ct);
        var cells = (await store.ListWorkcellsAsync(ctx.OrgId, ct)).ToDictionary(c => c.WorkcellId);
        var now = clock.UtcNow;
        var views = rows
            .Where(r => includeEnded || (r.EndedAtUtc == null && (r.EffectiveToUtc == null || r.EffectiveToUtc > now)))
            .Select(a => new TechnicianWorkcenterAssignmentView(
                a.AssignmentId, a.WorkcellId, cells.GetValueOrDefault(a.WorkcellId)?.Name ?? "?",
                cells.GetValueOrDefault(a.WorkcellId)?.Category, a.IsPrimary,
                WorkforceSupport.Iso(a.EffectiveFromUtc),
                a.EffectiveToUtc.HasValue ? WorkforceSupport.Iso(a.EffectiveToUtc) : null,
                a.Notes, a.EndedAtUtc == null && (a.EffectiveToUtc == null || a.EffectiveToUtc > now))).ToList();
        return Result<IReadOnlyList<TechnicianWorkcenterAssignmentView>>.Ok(views);
    }

    public async Task<Result<TechnicianWorkcenterAssignmentView>> AssignWorkcenterAsync(
        MembershipContext ctx, Guid membershipId, TechnicianWorkcenterAssignInput input, CancellationToken ct = default)
    {
        var manage = RequireManage(ctx);
        if (manage.IsFailure) return Result<TechnicianWorkcenterAssignmentView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechnicianWorkcenterAssignmentView>.Fail(writable.Error);
        var member = await store.GetMemberIdentityAsync(ctx.OrgId, membershipId, ct);
        if (member is null) return Result<TechnicianWorkcenterAssignmentView>.Fail(Errors.NotFound("technician", membershipId.ToString()));
        if (ctx.BranchId.HasValue && member.BranchId != ctx.BranchId)
            return Result<TechnicianWorkcenterAssignmentView>.Fail(Errors.Forbidden());
        var cell = (await store.ListWorkcellsAsync(ctx.OrgId, ct)).FirstOrDefault(c => c.WorkcellId == input.WorkcellId);
        if (cell is null) return Result<TechnicianWorkcenterAssignmentView>.Fail(Errors.NotFound("workcell", input.WorkcellId.ToString()));
        if (!cell.IsActive) return Result<TechnicianWorkcenterAssignmentView>.Fail(Errors.Validation("Cannot assign an inactive work cell."));
        var now = clock.UtcNow;
        var from = input.EffectiveFromUtc ?? now;
        if (from < now.AddDays(-1)) return Result<TechnicianWorkcenterAssignmentView>.Fail(Errors.Validation("Effective start cannot be in the past (more than one day)."));
        var active = await store.ListWorkcenterAssignmentsAsync(ctx.OrgId, membershipId, activeOnly: true, ct);
        if (active.Any(a => a.WorkcellId == input.WorkcellId && (a.EffectiveToUtc == null || a.EffectiveToUtc > from)))
            return Result<TechnicianWorkcenterAssignmentView>.Fail(Errors.Conflict("Technician already has an active assignment to this work cell."));
        var profile = await store.GetProfileAsync(ctx.OrgId, membershipId, ct);
        if (profile is null)
        {
            profile = new TechnicianProfile
            {
                MembershipId = membershipId, OrgId = ctx.OrgId,
                OperationalStatus = member.MembershipStatus == "Active"
                    ? WorkforceOperationalStatuses.Active : WorkforceOperationalStatuses.Inactive,
                CreatedAtUtc = now, UpdatedAtUtc = now
            };
            await store.AddProfileAsync(profile, ct);
        }
        var makePrimary = input.IsPrimary ?? active.Count == 0;
        if (makePrimary)
        {
            foreach (var a in active.Where(a => a.IsPrimary))
            {
                a.IsPrimary = false;
                await store.UpdateWorkcenterAssignmentAsync(a, ct);
            }
            profile.PrimaryWorkcellId = input.WorkcellId;
            profile.UpdatedAtUtc = now;
            await store.UpdateProfileAsync(profile, ct);
        }
        var notes = WorkforceSupport.BlankToNull(input.Notes);
        if (notes is { Length: > 500 }) return Result<TechnicianWorkcenterAssignmentView>.Fail(Errors.Validation("Notes are limited to 500 characters."));
        var row = new TechnicianWorkcenterAssignment
        {
            AssignmentId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = membershipId,
            WorkcellId = input.WorkcellId, IsPrimary = makePrimary, EffectiveFromUtc = from,
            Notes = notes, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
        };
        await store.AddWorkcenterAssignmentAsync(row, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.workcenter.assigned",
            "technician-profile", membershipId, "success", $"workcell={cell.Name};primary={makePrimary}", ct);
        await TryRevalidateAsync(ctx, membershipId, "workcenter-assignment-changed",
            $"Assigned to work cell '{cell.Name}' (primary={makePrimary}).", ct);
        return Result<TechnicianWorkcenterAssignmentView>.Ok(new TechnicianWorkcenterAssignmentView(
            row.AssignmentId, row.WorkcellId, cell.Name, cell.Category, row.IsPrimary,
            WorkforceSupport.Iso(row.EffectiveFromUtc), null, row.Notes, true));
    }

    public async Task<Result> EndWorkcenterAssignmentAsync(
        MembershipContext ctx, Guid membershipId, Guid assignmentId, string? note, CancellationToken ct = default)
    {
        var manage = RequireManage(ctx);
        if (manage.IsFailure) return manage;
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var row = await store.GetWorkcenterAssignmentAsync(ctx.OrgId, assignmentId, ct);
        if (row is null || row.MembershipId != membershipId)
            return Result.Fail(Errors.NotFound("workcenter-assignment", assignmentId.ToString()));
        if (row.EndedAtUtc is not null) return Result.Fail(Errors.Conflict("Work-center assignment is already ended."));
        var now = clock.UtcNow;
        row.EffectiveToUtc = now;
        row.EndedAtUtc = now;
        row.EndedByMembershipId = ctx.MembershipId;
        row.Notes = WorkforceSupport.AppendAuditDetail(row.Notes, $"Ended: {WorkforceSupport.BlankToNull(note) ?? "no note"}");
        await store.UpdateWorkcenterAssignmentAsync(row, ct);
        var profile = await store.GetProfileAsync(ctx.OrgId, membershipId, ct);
        if (profile is not null && profile.PrimaryWorkcellId == row.WorkcellId)
        {
            profile.PrimaryWorkcellId = null;
            profile.UpdatedAtUtc = now;
            await store.UpdateProfileAsync(profile, ct);
        }
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.workcenter.ended",
            "technician-profile", membershipId, "success", $"assignment={assignmentId};{WorkforceSupport.BlankToNull(note)}", ct);
        await TryRevalidateAsync(ctx, membershipId, "workcenter-assignment-changed",
            "Work-center assignment ended.", ct);
        return Result.Ok();
    }
}
