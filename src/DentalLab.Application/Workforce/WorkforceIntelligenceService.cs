// Module 06: skill matrix, coverage/skill-gap analysis and the Workforce
// Command Center overview. All read models derive from persisted workforce
// qualifications, approved unavailability, active published allocations and
// production facts; no synthetic employee scores or fabricated metrics.

using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Scheduling;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

public sealed class WorkforceIntelligenceService(
    IWorkforceManagementStore store,
    IWorkforceSchedulePort schedule,
    WorkforceRosterLoader loader,
    ITechnicianQualificationProvider qualificationProvider,
    WorkforceCapacityService capacityService,
    IOrganizationStore orgs,
    IClock clock)
{
    private async Task<(WorkforceSettings Settings, IReadOnlyList<int> WarningDays, string Tz, DateOnly Today)>
        SettingsContextAsync(Guid orgId, CancellationToken ct)
    {
        var s = await store.GetSettingsAsync(orgId, ct) ?? new WorkforceSettings { OrgId = orgId, UpdatedAtUtc = clock.UtcNow };
        var tz = await WorkforceSupport.OrgTimeZoneAsync(orgs, orgId, ct);
        DateOnly today;
        try { today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(tz)).DateTime); }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        { today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime); }
        return (s, s.WarningDays(), tz, today);
    }

    private Result<(DateTimeOffset From, DateTimeOffset To)> Window(Guid orgId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc)
    {
        var now = clock.UtcNow;
        var from = fromUtc ?? (toUtc.HasValue ? toUtc.Value.AddDays(-7) : now);
        var to = toUtc ?? from.AddDays(7);
        if (to <= from) return Result<(DateTimeOffset, DateTimeOffset)>.Fail(Errors.Validation("Window end must be after start."));
        if (to - from > TimeSpan.FromDays(31)) return Result<(DateTimeOffset, DateTimeOffset)>.Fail(Errors.Validation("Coverage window is limited to 31 days."));
        _ = orgId;
        return Result<(DateTimeOffset, DateTimeOffset)>.Ok((from, to));
    }

    private static string? BranchGuard(MembershipContext ctx, Guid? requested)
    {
        if (!ctx.BranchId.HasValue) return null;
        if (requested.HasValue && requested != ctx.BranchId)
            return "Branch-scoped members may only read their own branch.";
        return null;
    }

    // ---------------------------------------------------------------------
    // Skill matrix (server-side filtering + pagination)
    // ---------------------------------------------------------------------
    private static string CellState(string effectiveStatus, DateTimeOffset? expiresAt, DateTimeOffset now, IReadOnlyList<int> warningDays)
    {
        var maxWarn = warningDays.Count > 0 ? warningDays.Max() : 30;
        if (CompetencyStatuses.IsVerifiedState(effectiveStatus))
        {
            if (expiresAt is { } e && e > now && (e - now).TotalDays <= maxWarn) return "ExpiringSoon";
            return effectiveStatus == CompetencyStatuses.ConditionallyQualified ? "Conditional" : "Verified";
        }
        return effectiveStatus switch
        {
            CompetencyStatuses.SelfDeclared => "SelfDeclared",
            CompetencyStatuses.PendingAssessment or CompetencyStatuses.UnderReview => "PendingVerification",
            CompetencyStatuses.LegacyUnverified => "RequiresReview",
            CompetencyStatuses.Expired => "Expired",
            CompetencyStatuses.Suspended => "Suspended",
            CompetencyStatuses.Revoked => "Revoked",
            CompetencyStatuses.Rejected => "Rejected",
            _ => effectiveStatus
        };
    }

    private static string? LevelName(IReadOnlyDictionary<int, string> levels, int? ordinal)
    {
        if (ordinal is null) return null;
        if (levels.TryGetValue(ordinal.Value, out var n)) return n;
        return ordinal.Value switch
        {
            1 => "Awareness", 2 => "Basic", 3 => "Intermediate", 4 => "Advanced", 5 => "Expert",
            _ => $"Level {ordinal.Value}"
        };
    }

    public async Task<Result<SkillMatrixView>> GetSkillMatrixAsync(
        MembershipContext ctx, Guid? categoryId = null, Guid? skillId = null, Guid? departmentId = null,
        Guid? workcellId = null, Guid? membershipId = null, string? verificationState = null,
        int? minLevelOrdinal = null, bool? expiringSoon = null, int page = 1, int pageSize = 25,
        CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.read")) return Result<SkillMatrixView>.Fail(Errors.Forbidden());
        page = page <= 0 ? 1 : page;
        pageSize = pageSize is < 1 or > 100 ? 25 : pageSize;
        if (minLevelOrdinal is { } ml && ml is < 1 or > 20)
            return Result<SkillMatrixView>.Fail(Errors.Validation("Minimum level filter must be 1-20."));
        var (settings, warningDays, _, today) = await SettingsContextAsync(ctx.OrgId, ct);
        var now = clock.UtcNow;
        var roster = await loader.LoadRosterAsync(ctx.OrgId, ct);
        var skills = (await store.ListSkillsAsync(ctx.OrgId, ct)).ToDictionary(s => s.SkillId);
        var profiles = (await store.ListSkillProfilesAsync(ctx.OrgId, ct)).ToDictionary(p => p.SkillId);
        var categories = (await store.ListSkillCategoriesAsync(ctx.OrgId, ct)).ToDictionary(c => c.CategoryId);
        var levels = (await store.ListProficiencyLevelsAsync(ctx.OrgId, null, ct)).Where(l => l.IsActive)
            .GroupBy(l => l.Ordinal).ToDictionary(g => g.Key, g => g.First().Name);
        var columns = skills.Values.Where(s => skillId is null || s.SkillId == skillId)
            .Where(s => categoryId is null || (profiles.GetValueOrDefault(s.SkillId)?.CategoryId == categoryId))
            .Where(s => profiles.GetValueOrDefault(s.SkillId)?.IsActive ?? true)
            .OrderBy(s => profiles.GetValueOrDefault(s.SkillId)?.CategoryId is { } cid
                ? categories.GetValueOrDefault(cid)?.SortOrder ?? 0 : 999)
            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.SkillId)
            .Take(60).Select(s => new SkillMatrixColumnView(s.SkillId, s.Name,
                profiles.GetValueOrDefault(s.SkillId)?.Code,
                profiles.GetValueOrDefault(s.SkillId)?.CategoryId is { } cid ? categories.GetValueOrDefault(cid)?.Name : null,
                profiles.GetValueOrDefault(s.SkillId)?.IsActive ?? true)).ToList();
        var identities = roster.Members.Where(m => !roster.PortalMembershipIds.Contains(m.MembershipId))
            .Where(m => ctx.BranchId is null || m.BranchId == null || m.BranchId == ctx.BranchId)
            .Where(m => roster.Profiles.ContainsKey(m.MembershipId)
                || roster.MemberSkills.Any(s => s.MembershipId == m.MembershipId))
            .ToDictionary(m => m.MembershipId);
        var memberSkills = roster.MemberSkills.Where(s => identities.ContainsKey(s.MembershipId))
            .GroupBy(s => (s.MembershipId, s.SkillId)).ToDictionary(g => g.Key, g => g.First());
        var units = roster.OrgUnits.ToDictionary(u => u.OrgUnitId);
        var cells = roster.Workcells.ToDictionary(w => w.WorkcellId);
        var activeAssignments = roster.WorkcenterAssignments.Where(a => a.EndedAtUtc == null
            && (a.EffectiveToUtc == null || a.EffectiveToUtc > now)).ToList();
        var rows = new List<SkillMatrixRowView>();
        var total = 0;
        foreach (var m in identities.Values.OrderBy(m => m.DisplayName, StringComparer.OrdinalIgnoreCase).ThenBy(m => m.MembershipId))
        {
            if (membershipId.HasValue && m.MembershipId != membershipId) continue;
            roster.Profiles.TryGetValue(m.MembershipId, out var profile);
            var deptId = profile?.PrimaryDepartmentId
                ?? roster.OrgUnitMembers.FirstOrDefault(l => l.MembershipId == m.MembershipId
                    && units.GetValueOrDefault(l.OrgUnitId)?.Kind == OrgUnitKind.Department)?.OrgUnitId;
            if (departmentId.HasValue && deptId != departmentId
                && !roster.OrgUnitMembers.Any(l => l.MembershipId == m.MembershipId && l.OrgUnitId == departmentId)) continue;
            if (workcellId.HasValue && !activeAssignments.Any(a => a.MembershipId == m.MembershipId && a.WorkcellId == workcellId)) continue;
            var rowCells = new List<SkillMatrixCellView>();
            foreach (var col in columns)
            {
                memberSkills.TryGetValue((m.MembershipId, col.SkillId), out var ms);
                if (ms is null)
                {
                    rowCells.Add(new SkillMatrixCellView(col.SkillId, "NoDeclaredSkill", null, null, null,
                        null, null, null, null, null, null, null, null, null));
                    continue;
                }
                var eff = WorkforceSupport.EffectiveCompetencyStatus(ms, now);
                var state = CellState(eff, ms.ExpiresAtUtc, now, warningDays);
                rowCells.Add(new SkillMatrixCellView(col.SkillId, state, ms.Status, ms.VerifiedLevelOrdinal,
                    LevelName(levels, ms.VerifiedLevelOrdinal), ms.ClaimedLevelOrdinal,
                    ms.ExpiresAtUtc.HasValue ? WorkforceSupport.Iso(ms.ExpiresAtUtc) : null,
                    ms.NextAssessmentDueAtUtc.HasValue ? WorkforceSupport.Iso(ms.NextAssessmentDueAtUtc) : null,
                    ms.EvidenceDocumentId, ms.AssessorMembershipId,
                    ms.AssessorMembershipId is { } aid ? identities.GetValueOrDefault(aid)?.DisplayName : null,
                    WorkforceSupport.Iso(ms.UpdatedAtUtc ?? ms.GrantedAtUtc), ms.Restrictions,
                    RowVersionCodec.ToToken(ms.RowVersion)));
            }
            if (!string.IsNullOrWhiteSpace(verificationState))
            {
                var target = verificationState.Trim();
                if (!rowCells.Any(c => string.Equals(c.State, target, StringComparison.OrdinalIgnoreCase))) continue;
            }
            if (minLevelOrdinal is { } min && !rowCells.Any(c => c.VerifiedLevelOrdinal >= min)) continue;
            if (expiringSoon == true && !rowCells.Any(c => c.State == "ExpiringSoon")) continue;
            if (expiringSoon == false && rowCells.Any(c => c.State == "ExpiringSoon")) continue;
            total++;
            if (rows.Count >= pageSize || (page - 1) * pageSize + rows.Count >= total) { /* continue counting total */ }
            if ((total - 1) / pageSize + 1 == page)
            {
                var primaryCellId = profile?.PrimaryWorkcellId ?? activeAssignments.FirstOrDefault(a => a.MembershipId == m.MembershipId)?.WorkcellId;
                rows.Add(new SkillMatrixRowView(m.MembershipId, m.DisplayName, profile?.JobTitle,
                    deptId is { } d ? units.GetValueOrDefault(d)?.Name : null,
                    primaryCellId is { } c ? cells.GetValueOrDefault(c)?.Name : null,
                    profile?.OperationalStatus ?? WorkforceOperationalStatuses.Active, rowCells));
            }
        }
        var notes = new List<string>
        {
            "Matrix columns are limited to 60 skills per view; filter by skill/category to focus.",
            "Rows are paginated server-side after filters; cells are calculated from verified/declared competency state and expiry.",
            $"Expiring-soon warning window is up to {warningDays.Max()} days; Expired is computed at request time."
        };
        if (columns.Count == 60) notes.Add("Column cap reached; narrow the category/skill filter to see additional skills.");
        _ = settings; _ = today;
        return Result<SkillMatrixView>.Ok(new SkillMatrixView(columns, rows, total, page, pageSize, now, notes));
    }

    // ---------------------------------------------------------------------
    // Coverage & skill gaps
    // ---------------------------------------------------------------------
    private sealed record CoverageComputation(
        DateTimeOffset From, DateTimeOffset To, string OverallRisk,
        IReadOnlyList<OperationCoverageView> Operations, IReadOnlyList<SkillCoverageView> Skills,
        IReadOnlyList<WorkcenterCoverageView> Workcenters, IReadOnlyList<SkillGapView> Gaps,
        IReadOnlyList<string> Rules, IReadOnlyList<string> Warnings, DateOnly Today);

    private static string RiskFor(int qualified, int available)
    {
        if (qualified <= 0) return CoverageRisks.NoCoverage;
        if (qualified == 1) return CoverageRisks.CriticalCoverage;
        if (available <= 0) return CoverageRisks.CoverageAtRisk;
        if (qualified == 2) return CoverageRisks.LimitedCoverage;
        return CoverageRisks.AdequateCoverage;
    }

    private static int RiskRank(string risk) => risk switch
    {
        CoverageRisks.NoCoverage => 0, CoverageRisks.CriticalCoverage => 1,
        CoverageRisks.CoverageAtRisk => 2, CoverageRisks.LimitedCoverage => 3, _ => 4
    };

    private static string WorstRisk(IEnumerable<string> risks)
    {
        var list = risks.ToList();
        if (list.Count == 0) return CoverageRisks.AdequateCoverage;
        return list.OrderBy(RiskRank).First();
    }

    private static List<string> SuggestedActions(string risk, string kind) => risk switch
    {
        CoverageRisks.NoCoverage => ["Identify cross-training candidates and create development plans", "Schedule competency assessments for selected technicians", "Review staffing/hiring need as a human planning decision"],
        CoverageRisks.CriticalCoverage => ["Cross-train a backup technician for resilience", "Reduce single-person dependency with explicit shift/assessment planning", "Create a development plan and assign a mentor"],
        CoverageRisks.CoverageAtRisk => ["Review approved unavailability and shift assignments for the coverage window", "Select an alternate qualified technician or adjust production timing", "Plan cross-training for window-specific gaps"],
        CoverageRisks.LimitedCoverage => ["Cross-train an additional technician", "Schedule reassessment before expiry where certifications are involved"],
        _ => []
    };

    private async Task<CoverageComputation> ComputeCoverageAsync(
        Guid orgId, Guid? effectiveBranch, DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
    {
        var (settings, warningDays, _, today) = await SettingsContextAsync(orgId, ct);
        var now = clock.UtcNow;
        var roster = await loader.LoadRosterAsync(orgId, ct);
        var bundles = await store.ListRequirementsAsync(orgId, activeOnly: true, ct);
        var relations = await store.ListSkillRelationsAsync(orgId, null, ct);
        var requirements = bundles.Select(b => WorkforceRosterLoader.ToModel(WorkforceRosterLoader.ToBundleData(b, relations))).ToList();
        var skills = (await store.ListSkillsAsync(orgId, ct)).ToDictionary(s => s.SkillId);
        var profiles = (await store.ListSkillProfilesAsync(orgId, ct)).ToDictionary(p => p.SkillId);
        var categories = (await store.ListSkillCategoriesAsync(orgId, ct)).ToDictionary(c => c.CategoryId);
        var cells = roster.Workcells.ToDictionary(w => w.WorkcellId);
        var activeAssignments = roster.WorkcenterAssignments.Where(a => a.EndedAtUtc == null
            && a.EffectiveFromUtc <= now && (a.EffectiveToUtc == null || a.EffectiveToUtc > now)).ToList();
        var members = roster.Members.Where(m => m.MembershipStatus == "Active" && !roster.PortalMembershipIds.Contains(m.MembershipId))
            .Where(m => effectiveBranch is null || m.BranchId == null || m.BranchId == effectiveBranch.Value)
            .OrderBy(m => m.MembershipId).ToList();
        var memberIds = members.Select(m => m.MembershipId).ToList();
        var unavail = await loader.LoadUnavailableByMemberAsync(orgId, memberIds, from, to, ct);
        var profilesBy = new Dictionary<Guid, TechnicianEligibilityProfile>();
        var availableProfilesBy = new Dictionary<Guid, TechnicianEligibilityProfile>();
        var operationalIds = new HashSet<Guid>();
        foreach (var m in members)
        {
            var profileNoAvail = loader.BuildProfile(roster, m, [], now);
            profilesBy[m.MembershipId] = profileNoAvail;
            availableProfilesBy[m.MembershipId] = loader.BuildProfile(roster, m,
                unavail.GetValueOrDefault(m.MembershipId) ?? [], now);
            if (string.Equals(profileNoAvail.OperationalStatus, WorkforceOperationalStatuses.Active, StringComparison.OrdinalIgnoreCase)
                && string.Equals(profileNoAvail.MembershipStatus, "Active", StringComparison.OrdinalIgnoreCase))
                operationalIds.Add(m.MembershipId);
        }
        var tasks = await store.ListTaskFactsAsync(orgId, effectiveBranch, null, null, null, ct);
        var openTasks = tasks.Where(t => t.Status is "Open" or "InProgress" or "Blocked").ToList();
        var gaps = new List<SkillGapView>();
        var operations = new List<OperationCoverageView>();
        var workcenters = new List<WorkcenterCoverageView>();
        var warnings = new List<string>();

        bool MatchesTask(QualificationRequirementModel? req, WorkforceRequirementBundle? bundle, WorkforceTaskFactRow t)
        {
            if (bundle is not null)
            {
                var r0 = bundle.Requirement;
                if (!string.IsNullOrWhiteSpace(r0.OperationKey)
                    && !string.Equals(r0.OperationKey, t.OperationKey, StringComparison.OrdinalIgnoreCase)) return false;
                if (!string.IsNullOrWhiteSpace(r0.OperationName)
                    && !string.Equals(r0.OperationName, t.OperationName, StringComparison.OrdinalIgnoreCase)) return false;
                if (r0.WorkcellId.HasValue && r0.WorkcellId != t.RequiredWorkcellId) return false;
                if (r0.EquipmentId.HasValue && r0.EquipmentId != t.RequiredEquipmentId) return false;
                return true;
            }
            return req is not null && WorkforceEligibilityEngine.RequirementApplies(req,
                new EligibilityContext(OperationKey: t.OperationKey, OperationName: t.OperationName,
                    WorkcellId: t.RequiredWorkcellId, EquipmentId: t.RequiredEquipmentId));
        }

        // Requirement-level gaps
        foreach (var bundle in bundles.OrderBy(b => b.Requirement.Name, StringComparer.OrdinalIgnoreCase))
        {
            var model = WorkforceRosterLoader.ToModel(WorkforceRosterLoader.ToBundleData(bundle, relations));
            var r = bundle.Requirement;
            var ctxEval = new EligibilityContext(
                OperationKey: r.OperationKey, OperationName: r.OperationName,
                WorkcellId: r.WorkcellId, EquipmentId: r.EquipmentId,
                RequiredOperation: r.OperationName ?? r.OperationKey, EvaluationDate: today);
            var availableCtx = ctxEval with { WindowStartUtc = from, WindowEndUtc = to };
            var qualified = new List<Guid>();
            var available = new List<Guid>();
            foreach (var m in members)
            {
                var q = WorkforceEligibilityEngine.Evaluate(profilesBy[m.MembershipId], [model], ctxEval, now);
                if (q.Decision is EligibilityDecisions.Eligible or EligibilityDecisions.EligibleWithConditions)
                    qualified.Add(m.MembershipId);
                var a = WorkforceEligibilityEngine.Evaluate(availableProfilesBy[m.MembershipId], [model], availableCtx, now);
                if (a.Decision is EligibilityDecisions.Eligible or EligibilityDecisions.EligibleWithConditions)
                    available.Add(m.MembershipId);
            }
            var risk = RiskFor(qualified.Count, available.Count);
            if (risk == CoverageRisks.AdequateCoverage) continue;
            var affected = openTasks.Where(t => MatchesTask(null, bundle, t)).ToList();
            var names = roster.Members.ToDictionary(m => m.MembershipId, m => m.DisplayName);
            var skillNames = bundle.Skills.Select(s => skills.GetValueOrDefault(s.SkillId)?.Name ?? "?").Distinct().OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            var reasons = new List<string>();
            if (qualified.Count == 0) reasons.Add("No active technician satisfies the requirement's verified qualification/certification checks.");
            else if (qualified.Count == 1) reasons.Add("Only one active technician satisfies the requirement (single-person dependency).");
            else if (available.Count == 0) reasons.Add("All qualified technicians are unavailable during the coverage window.");
            else if (qualified.Count == 2) reasons.Add("Only two active technicians satisfy the requirement.");
            if (affected.Count > 0) reasons.Add($"{affected.Count} open production task(s) match this requirement's target.");
            var reasonText = string.Join(" ", reasons);
            gaps.Add(new SkillGapView(
                $"req:{r.RequirementId:N}:{risk}", risk,
                risk is CoverageRisks.NoCoverage or CoverageRisks.CriticalCoverage ? "high"
                    : risk == CoverageRisks.CoverageAtRisk ? "medium" : "low",
                bundle.Skills.Count == 1 ? bundle.Skills[0].SkillId : null,
                bundle.Skills.Count == 1 ? skills.GetValueOrDefault(bundle.Skills[0].SkillId)?.Name : null,
                r.OperationKey, r.OperationName, r.WorkcellId,
                r.WorkcellId is { } wid ? cells.GetValueOrDefault(wid)?.Name : null,
                r.Name, Math.Max(1, r.MinLevelOrdinal ?? bundle.Skills.Select(s => s.MinLevelOrdinal).DefaultIfEmpty(1).Max()),
                qualified.Count, available.Count,
                qualified.Select(id => names.GetValueOrDefault(id, "?")).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
                available.Select(id => names.GetValueOrDefault(id, "?")).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
                $"{from:O}–{to:O}", affected.Count, affected.Select(t => t.TaskId).ToList(),
                reasonText, SuggestedActions(risk, "requirement"), WorkforceSupport.Iso(now)));
            warnings.Add($"Gap {risk}: requirement '{bundle.Requirement.Name}' has {qualified.Count} qualified / {available.Count} available.");
            _ = skillNames;
        }

        // Operation-level coverage (all requirements sharing an operation target must pass)
        var opGroups = bundles.GroupBy(b => (Key: b.Requirement.OperationKey ?? "", Name: b.Requirement.OperationName ?? ""))
            .Where(g => !string.IsNullOrWhiteSpace(g.Key.Key) || !string.IsNullOrWhiteSpace(g.Key.Name))
            .ToList();
        foreach (var group in opGroups.OrderBy(g => g.Key.Name, StringComparer.OrdinalIgnoreCase).ThenBy(g => g.Key.Key, StringComparer.OrdinalIgnoreCase))
        {
            var models = group.Select(b => WorkforceRosterLoader.ToModel(WorkforceRosterLoader.ToBundleData(b, relations))).ToList();
            var key = string.IsNullOrWhiteSpace(group.Key.Key) ? null : group.Key.Key;
            var name = string.IsNullOrWhiteSpace(group.Key.Name) ? null : group.Key.Name;
            var ctxEval = new EligibilityContext(
                OperationKey: key, OperationName: name, RequiredOperation: name ?? key, EvaluationDate: today);
            var availCtx = ctxEval with { WindowStartUtc = from, WindowEndUtc = to };
            var qualified = new List<Guid>();
            var available = new List<Guid>();
            foreach (var m in members)
            {
                var q = WorkforceEligibilityEngine.Evaluate(profilesBy[m.MembershipId], models, ctxEval, now);
                if (q.Decision is EligibilityDecisions.Eligible or EligibilityDecisions.EligibleWithConditions) qualified.Add(m.MembershipId);
                var a = WorkforceEligibilityEngine.Evaluate(availableProfilesBy[m.MembershipId], models, availCtx, now);
                if (a.Decision is EligibilityDecisions.Eligible or EligibilityDecisions.EligibleWithConditions) available.Add(m.MembershipId);
            }
            var risk = RiskFor(qualified.Count, available.Count);
            var reasons = new List<string>
            {
                $"{qualified.Count} qualified, {available.Count} available during the coverage window."
            };
            if (risk != CoverageRisks.AdequateCoverage) reasons.Add("Risk category is derived from qualified/available counts and approved unavailability.");
            var names = roster.Members.ToDictionary(m => m.MembershipId, m => m.DisplayName);
            var reqSkills = group.SelectMany(g => g.Skills).Select(s => skills.GetValueOrDefault(s.SkillId)?.Name ?? "?")
                .Distinct().OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            operations.Add(new OperationCoverageView(
                group.Key.Key, group.Key.Name, group.Count(), qualified.Count, available.Count,
                qualified.Select(id => names.GetValueOrDefault(id, "?")).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
                reqSkills, risk, reasons));
        }

        // Skill-level coverage
        var referencedSkillIds = bundles.SelectMany(b => b.Skills).Select(s => s.SkillId)
            .Concat(roster.MemberSkills.Select(s => s.SkillId)).Distinct().ToList();
        var skillViews = new List<SkillCoverageView>();
        var namesAll = roster.Members.ToDictionary(m => m.MembershipId, m => m.DisplayName);
        foreach (var sid in referencedSkillIds)
        {
            if (!skills.TryGetValue(sid, out var skill)) continue;
            var rowsForSkill = roster.MemberSkills.Where(s => s.SkillId == sid).ToList();
            var verified = rowsForSkill.Where(s => CompetencyStatuses.IsVerifiedState(WorkforceSupport.EffectiveCompetencyStatus(s, now))
                && operationalIds.Contains(s.MembershipId)).ToList();
            var verifiedIds = verified.Select(s => s.MembershipId).Distinct().ToList();
            var availableIds = verifiedIds.Where(id => !(unavail.GetValueOrDefault(id) ?? [])
                .Any(u => u.StartUtc < to && u.EndUtc > from)).ToList();
            var expiring = verified.Count(s => s.ExpiresAtUtc is { } e && e > now
                && (e - now).TotalDays <= (warningDays.Count > 0 ? warningDays.Max() : 30));
            var risk = RiskFor(verifiedIds.Count, availableIds.Count);
            var reasons = new List<string>
            {
                $"{verifiedIds.Count} operational technician(s) hold currently valid verified competency; {availableIds.Count} available in window."
            };
            if (risk != CoverageRisks.AdequateCoverage) reasons.Add("Coverage risk reflects verified valid holders and approved unavailability in the coverage window.");
            var profile = profiles.GetValueOrDefault(sid);
            skillViews.Add(new SkillCoverageView(sid, skill.Name,
                profile?.CategoryId is { } cid ? categories.GetValueOrDefault(cid)?.Name : null,
                rowsForSkill.Count, verifiedIds.Count, availableIds.Count, expiring, risk, reasons));
            if (risk is CoverageRisks.NoCoverage or CoverageRisks.CriticalCoverage)
            {
                var affectedSkills = openTasks.Where(t => t.RequiredSkillId == sid).ToList();
                gaps.Add(new SkillGapView($"skill:{sid:N}:{risk}", risk, risk == CoverageRisks.NoCoverage ? "high" : "high",
                    sid, skill.Name, null, null, null, null, null, 1, verifiedIds.Count, availableIds.Count,
                    verifiedIds.Select(id => namesAll.GetValueOrDefault(id, "?")).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
                    availableIds.Select(id => namesAll.GetValueOrDefault(id, "?")).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
                    $"{from:O}–{to:O}", affectedSkills.Count, affectedSkills.Select(t => t.TaskId).ToList(),
                    risk == CoverageRisks.NoCoverage
                        ? "No active operational technician holds a currently valid verified competency."
                        : "Only one active operational technician holds a currently valid verified competency.",
                    SuggestedActions(risk, "skill"), WorkforceSupport.Iso(now)));
            }
        }
        skillViews = skillViews.OrderBy(v => RiskRank(v.CoverageRisk)).ThenBy(v => v.SkillName, StringComparer.OrdinalIgnoreCase).ToList();

        // Work-center coverage
        foreach (var cell in roster.Workcells.Where(w => w.IsActive
                     && (effectiveBranch is null || w.BranchId == null || w.BranchId == effectiveBranch.Value))
                     .OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase))
        {
            var assignedIds = activeAssignments.Where(a => a.WorkcellId == cell.WorkcellId)
                .Select(a => a.MembershipId).Where(operationalIds.Contains).Distinct().ToList();
            var cellReqs = bundles.Where(b => b.Requirement.WorkcellId == cell.WorkcellId
                || (b.Requirement.WorkcellId == null && b.Requirement.RequireWorkcenterAssignment)).ToList();
            var modelsAll = cellReqs.Select(b => WorkforceRosterLoader.ToModel(WorkforceRosterLoader.ToBundleData(b, relations))).ToList();
            var qualified = new List<Guid>();
            var available = new List<Guid>();
            if (modelsAll.Count == 0)
            {
                foreach (var id in assignedIds)
                {
                    var p = profilesBy[id];
                    if (p.Skills.Any(s => CompetencyStatuses.IsVerifiedState(s.Status) && (s.ExpiresAtUtc == null || s.ExpiresAtUtc > now)))
                        qualified.Add(id);
                }
                available = qualified.Where(id => (unavail.GetValueOrDefault(id) ?? []).All(u => !(u.StartUtc < to && u.EndUtc > from))).ToList();
            }
            else
            {
                foreach (var id in assignedIds)
                {
                    var qualifiedForSome = false;
                    var availableForSome = false;
                    foreach (var m in modelsAll)
                    {
                        var reqCtx = new EligibilityContext(
                            OperationKey: m.OperationKey, OperationName: m.OperationName,
                            WorkcellId: cell.WorkcellId, EquipmentId: m.EquipmentId,
                            RequiredOperation: m.OperationName ?? m.OperationKey,
                            EvaluationDate: today);
                        var q = WorkforceEligibilityEngine.Evaluate(profilesBy[id], [m], reqCtx, now);
                        if (q.Decision is EligibilityDecisions.Eligible or EligibilityDecisions.EligibleWithConditions)
                            qualifiedForSome = true;
                        var availCtx = reqCtx with { WindowStartUtc = from, WindowEndUtc = to };
                        var a = WorkforceEligibilityEngine.Evaluate(availableProfilesBy[id], [m], availCtx, now);
                        if (a.Decision is EligibilityDecisions.Eligible or EligibilityDecisions.EligibleWithConditions)
                            availableForSome = true;
                    }
                    if (qualifiedForSome) qualified.Add(id);
                    if (availableForSome) available.Add(id);
                }
            }
            var risk = RiskFor(qualified.Count, available.Count);
            var reasons = new List<string>
            {
                $"{assignedIds.Count} active assigned technician(s); {qualified.Count} qualified; {available.Count} available in window."
            };
            if (modelsAll.Count == 0) reasons.Add("No work-center-specific requirement configured; verified competency of assigned technicians is counted.");
            if (risk != CoverageRisks.AdequateCoverage) reasons.Add("Work-center coverage risk is based on assigned, qualified and available technicians.");
            workcenters.Add(new WorkcenterCoverageView(cell.WorkcellId, cell.Name, cell.Category,
                assignedIds.Count, qualified.Count, available.Count, risk, reasons,
                cellReqs.Select(b => b.Requirement.RequirementId).ToList()));
        }

        var overall = WorstRisk(operations.Select(o => o.CoverageRisk)
            .Concat(skillViews.Select(s => s.CoverageRisk))
            .Concat(workcenters.Select(w => w.CoverageRisk))
            .Concat(gaps.Select(g => g.RiskCategory)));
        var rules = new List<string>
        {
            "Coverage evaluation uses only active, operational technicians in branch scope and configured active qualification requirements.",
            "Qualified = currently satisfies all applicable verified competency, certification, equipment and work-center checks (ignoring availability).",
            "Available = qualified and not in an approved leave/unavailability window overlapping the coverage period.",
            "NoCoverage: 0 qualified; CriticalCoverage: 1 qualified (single-person dependency); CoverageAtRisk: qualified > 0 but 0 available in the window; LimitedCoverage: 2 qualified; AdequateCoverage: 3+ qualified with at least one available.",
            "Risk categories are explainable operational indicators, not automated employment decisions."
        };
        return new CoverageComputation(from, to, overall, operations, skillViews, workcenters, gaps, rules, warnings, today);
    }

    public async Task<Result<WorkforceCoverageView>> GetCoverageAsync(
        MembershipContext ctx, Guid? branchId = null, DateTimeOffset? fromUtc = null, DateTimeOffset? toUtc = null,
        CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.read")) return Result<WorkforceCoverageView>.Fail(Errors.Forbidden());
        var guard = BranchGuard(ctx, branchId);
        if (guard is not null) return Result<WorkforceCoverageView>.Fail(Errors.Forbidden(guard));
        var window = Window(ctx.OrgId, fromUtc, toUtc);
        if (window.IsFailure) return Result<WorkforceCoverageView>.Fail(window.Error);
        var (from, to) = window.Value;
        var comp = await ComputeCoverageAsync(ctx.OrgId, ctx.BranchId ?? branchId, from, to, ct);
        return Result<WorkforceCoverageView>.Ok(new WorkforceCoverageView(clock.UtcNow, from, to, comp.OverallRisk,
            comp.Operations, comp.Skills, comp.Workcenters,
            comp.Gaps.OrderBy(g => RiskRank(g.RiskCategory)).ThenBy(g => g.RequirementName ?? g.SkillName ?? g.OperationName, StringComparer.OrdinalIgnoreCase).ToList(),
            comp.Rules));
    }

    public async Task<Result<IReadOnlyList<SkillGapView>>> GetSkillGapsAsync(
        MembershipContext ctx, Guid? branchId = null, DateTimeOffset? fromUtc = null, DateTimeOffset? toUtc = null,
        CancellationToken ct = default)
    {
        var coverage = await GetCoverageAsync(ctx, branchId, fromUtc, toUtc, ct);
        return coverage.IsFailure ? Result<IReadOnlyList<SkillGapView>>.Fail(coverage.Error)
            : Result<IReadOnlyList<SkillGapView>>.Ok(coverage.Value.Gaps);
    }

    public async Task<Result<IReadOnlyList<WorkcenterCoverageView>>> GetCoverageByWorkCenterAsync(
        MembershipContext ctx, Guid? branchId = null, DateTimeOffset? fromUtc = null, DateTimeOffset? toUtc = null,
        CancellationToken ct = default)
    {
        var coverage = await GetCoverageAsync(ctx, branchId, fromUtc, toUtc, ct);
        return coverage.IsFailure ? Result<IReadOnlyList<WorkcenterCoverageView>>.Fail(coverage.Error)
            : Result<IReadOnlyList<WorkcenterCoverageView>>.Ok(coverage.Value.Workcenters);
    }

    public async Task<Result<IReadOnlyList<OperationCoverageView>>> GetCoverageByOperationAsync(
        MembershipContext ctx, Guid? branchId = null, DateTimeOffset? fromUtc = null, DateTimeOffset? toUtc = null,
        CancellationToken ct = default)
    {
        var coverage = await GetCoverageAsync(ctx, branchId, fromUtc, toUtc, ct);
        return coverage.IsFailure ? Result<IReadOnlyList<OperationCoverageView>>.Fail(coverage.Error)
            : Result<IReadOnlyList<OperationCoverageView>>.Ok(coverage.Value.Operations);
    }

    // ---------------------------------------------------------------------
    // Command Center overview
    // ---------------------------------------------------------------------
    public async Task<Result<WorkforceOverviewView>> GetOverviewAsync(
        MembershipContext ctx, Guid? branchId = null, DateTimeOffset? fromUtc = null, DateTimeOffset? toUtc = null,
        CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.read")) return Result<WorkforceOverviewView>.Fail(Errors.Forbidden());
        var guard = BranchGuard(ctx, branchId);
        if (guard is not null) return Result<WorkforceOverviewView>.Fail(Errors.Forbidden(guard));
        var window = Window(ctx.OrgId, fromUtc, toUtc);
        if (window.IsFailure) return Result<WorkforceOverviewView>.Fail(window.Error);
        var (from, to) = window.Value;
        var effectiveBranch = ctx.BranchId ?? branchId;
        var now = clock.UtcNow;
        var (settings, warningDays, tz, today) = await SettingsContextAsync(ctx.OrgId, ct);
        var roster = await loader.LoadRosterAsync(ctx.OrgId, ct);
        var members = roster.Members.Where(m => !roster.PortalMembershipIds.Contains(m.MembershipId))
            .Where(m => effectiveBranch is null || m.BranchId == null || m.BranchId == effectiveBranch.Value)
            .OrderBy(m => m.MembershipId).ToList();
        var activeMembers = members.Where(m => m.MembershipStatus == "Active").ToList();
        int operationalCount(string status) => activeMembers.Count(m =>
            (roster.Profiles.GetValueOrDefault(m.MembershipId)?.OperationalStatus
                ?? WorkforceOperationalStatuses.Active) == status);
        var ids = activeMembers.Select(m => m.MembershipId).ToList();
        var nowUnavail = await loader.LoadUnavailableByMemberAsync(ctx.OrgId, ids, now, now.AddSeconds(1), ct);
        var availableNow = activeMembers.Count(m => !(nowUnavail.GetValueOrDefault(m.MembershipId) ?? []).Any()
            && (roster.Profiles.GetValueOrDefault(m.MembershipId)?.OperationalStatus ?? WorkforceOperationalStatuses.Active)
                == WorkforceOperationalStatuses.Active);
        var unavailNow = activeMembers.Count - availableNow;
        var memberSkills = roster.MemberSkills.Where(s => ids.Contains(s.MembershipId)).ToList();
        var pendingDeclarations = memberSkills.Count(s => s.Status == CompetencyStatuses.SelfDeclared);
        var underReview = memberSkills.Count(s => s.Status == CompetencyStatuses.UnderReview);
        var verifiedCompetencies = memberSkills.Count(s =>
            CompetencyStatuses.IsVerifiedState(WorkforceSupport.EffectiveCompetencyStatus(s, now)));
        var pendingAssessments = (await store.ListCompetencyAssessmentsAsync(ctx.OrgId, null, null, true, 500, ct))
            .Count(a => a.Result == CompetencyAssessmentResults.Pending && ids.Contains(a.MembershipId));
        var certs = roster.Certifications.Where(c => ids.Contains(c.MembershipId)).ToList();
        var certStates = certs.Select(c => WorkforceSupport.EffectiveCertificationStatus(c, today, warningDays)).ToList();
        var expiringCerts = certStates.Count(s => s == CertificationStatuses.ExpiringSoon);
        var expiredCerts = certStates.Count(s => s == CertificationStatuses.Expired);
        var pendingCertSubmissions = certs.Count(c => c.Status is CertificationStatuses.Submitted or CertificationStatuses.PendingVerification);
        var revalidations = await store.ListRevalidationsAsync(ctx.OrgId, RevalidationStatuses.Open, null, null, 200, ct);
        var pendingAvailability = (await store.ListAvailabilityAsync(ctx.OrgId, null, null, null, ct))
            .Where(a => a.Status == AvailabilityStatuses.Submitted && ids.Contains(a.MembershipId)).ToList();
        var plans = (await store.ListDevelopmentPlansAsync(ctx.OrgId, null, ct))
            .Where(p => (effectiveBranch is null || members.Any(m => m.MembershipId == p.MembershipId))
                && p.Status is DevelopmentPlanStatuses.Planned or DevelopmentPlanStatuses.InProgress
                    or DevelopmentPlanStatuses.OnHold or DevelopmentPlanStatuses.AwaitingAssessment).ToList();
        var planIds = plans.Select(p => p.PlanId).ToHashSet();
        var milestones = (await store.ListMilestonesAsync(ctx.OrgId, null, ct))
            .Where(m => planIds.Contains(m.PlanId) && m.Status != DevelopmentMilestoneStatuses.Completed
                && m.DueDate is { } d && d < today).ToList();
        var capacity = await capacityService.GetCapacityAsync(ctx, effectiveBranch, from, to, ct);
        var coverage = await ComputeCoverageAsync(ctx.OrgId, effectiveBranch, from, to, ct);
        var capacityValue = capacity.Value;
        var totals = capacityValue?.Totals ?? new CapacityTotalsView(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, null);
        var alerts = new List<WorkforceAlertView>();
        if (revalidations.Count > 0)
            alerts.Add(new WorkforceAlertView("schedule-revalidation", "high", "Production",
                $"{revalidations.Count} schedule allocation(s) require workforce review",
                "Qualification, certification, availability or work-center changes affected active/proposed allocations. The published schedule was not rewritten automatically.",
                "WorkforceRevalidation", null, "Open the schedule and review the replacement workflow in Production Planning."));
        if (coverage.Gaps.Any(g => g.RiskCategory == CoverageRisks.NoCoverage))
            alerts.Add(new WorkforceAlertView("coverage-no-coverage", "high", "Coverage",
                $"{coverage.Gaps.Count(g => g.RiskCategory == CoverageRisks.NoCoverage)} coverage gap(s) with no qualified technician",
                "At least one configured operation requirement or skill has zero qualified active technicians.",
                "WorkforceCoverage", null, "Review skill gaps, create development plans or reassess staffing needs."));
        else if (coverage.Gaps.Count > 0)
            alerts.Add(new WorkforceAlertView("coverage-risk", coverage.OverallRisk is CoverageRisks.CriticalCoverage or CoverageRisks.CoverageAtRisk ? "high" : "medium", "Coverage",
                $"{coverage.Gaps.Count} coverage risk(s) detected ({coverage.OverallRisk})",
                "Qualified/available workforce coverage is below the documented thresholds for one or more operations, skills or work centers.",
                "WorkforceCoverage", null, "Inspect skill-gap explanations and plan cross-training or shift adjustments."));
        if (pendingAssessments > 0 || pendingDeclarations > 0 || underReview > 0)
            alerts.Add(new WorkforceAlertView("verification-backlog", "medium", "Competency",
                $"{pendingAssessments + pendingDeclarations + underReview} competency item(s) awaiting review/assessment",
                "Declarations, assessments or evidence reviews are pending human decision; unverified skills never count for eligibility.",
                "WorkforceCompetency", null, "Open Competency Review to complete assessments and verification."));
        if (expiredCerts > 0)
            alerts.Add(new WorkforceAlertView("certifications-expired", "high", "Certifications",
                $"{expiredCerts} certification(s) expired", "Expired certifications are excluded from eligibility immediately.",
                "WorkforceCertification", null, "Review expiring/expired certifications and initiate renewal."));
        if (expiringCerts > 0)
            alerts.Add(new WorkforceAlertView("certifications-expiring", "medium", "Certifications",
                $"{expiringCerts} certification(s) expiring soon", $"Within configured warning window(s) {string.Join("/", warningDays)} days.",
                "WorkforceCertification", null, "Start renewal before expiry."));
        if (pendingCertSubmissions > 0)
            alerts.Add(new WorkforceAlertView("certifications-pending", "medium", "Certifications",
                $"{pendingCertSubmissions} certification submission(s) awaiting verification",
                "Submitted certifications/renewals require an authorized verifier.", "WorkforceCertification", null,
                "Review submitted evidence in Certification Center."));
        if (pendingAvailability.Count > 0)
            alerts.Add(new WorkforceAlertView("availability-pending", "medium", "Availability",
                $"{pendingAvailability.Count} availability request(s) awaiting decision",
                "Submitted absence/training/unavailability requests are not active until approved.",
                "WorkforceAvailability", null, "Review availability requests."));
        if (milestones.Count > 0)
            alerts.Add(new WorkforceAlertView("development-overdue", "medium", "Development",
                $"{milestones.Count} development milestone(s) overdue or plans overdue",
                "Development milestones need attention; completing a plan does not automatically verify a qualification.",
                "WorkforceDevelopment", null, "Review development plans and schedule assessments."));
        var recent = new List<WorkforceOverviewActivityView>();
        var identities = roster.Members.ToDictionary(m => m.MembershipId, m => m.DisplayName);
        recent.AddRange(memberSkills.OrderByDescending(s => s.UpdatedAtUtc ?? s.GrantedAtUtc).Take(5).Select(s =>
            new WorkforceOverviewActivityView(WorkforceSupport.Iso(s.UpdatedAtUtc ?? s.GrantedAtUtc),
                "competency", $"{identities.GetValueOrDefault(s.MembershipId, "?")}: skill status {WorkforceSupport.EffectiveCompetencyStatus(s, now)}",
                s.MembershipId)));
        recent.AddRange(certs.OrderByDescending(c => c.UpdatedAtUtc).Take(5).Select(c =>
            new WorkforceOverviewActivityView(WorkforceSupport.Iso(c.UpdatedAtUtc),
                "certification", $"{identities.GetValueOrDefault(c.MembershipId, "?")}: certification {WorkforceSupport.EffectiveCertificationStatus(c, today, warningDays)}",
                c.MembershipId)));
        recent.AddRange(pendingAvailability.OrderByDescending(a => a.UpdatedAtUtc).Take(3).Select(a =>
            new WorkforceOverviewActivityView(WorkforceSupport.Iso(a.UpdatedAtUtc),
                "availability", $"{identities.GetValueOrDefault(a.MembershipId, "?")}: availability {a.Status}", a.MembershipId)));
        recent.AddRange(revalidations.Take(3).Select(r =>
            new WorkforceOverviewActivityView(WorkforceSupport.Iso(r.DetectedAtUtc),
                "revalidation", $"Schedule revalidation: {r.TriggerEvent}", r.MembershipId)));
        var sourceWarnings = new List<string>();
        if (capacityValue is not null) sourceWarnings.AddRange(capacityValue.Warnings);
        if (coverage.Warnings.Count > 0) sourceWarnings.AddRange(coverage.Warnings);
        if (members.Count == 0) sourceWarnings.Add("No workforce members in scope.");
        if (roster.Certifications.Count == 0) sourceWarnings.Add("No technician certification records exist yet.");
        if ((await store.ListRequirementsAsync(ctx.OrgId, activeOnly: true, ct)).Count == 0)
            sourceWarnings.Add("No active qualification requirements are configured; eligibility uses legacy task skill checks only.");
        var definitions = new List<string>
        {
            "All counts are derived from persisted records in this organization/branch scope at the generated timestamp.",
            "Availability now = active operational technician with no approved leave/unavailability overlapping now.",
            "Capacity planned minutes = prorated active published optimization allocations overlapping the selected window; actual recorded = completed operation durations.",
            "Coverage risk rules: NoCoverage 0 qualified; Critical 1 qualified; CoverageAtRisk 0 available; Limited 2 qualified; Adequate 3+ qualified."
        };
        return Result<WorkforceOverviewView>.Ok(new WorkforceOverviewView(
            now, from, to, members.Count, activeMembers.Count, operationalCount(WorkforceOperationalStatuses.Active),
            operationalCount(WorkforceOperationalStatuses.Suspended), operationalCount(WorkforceOperationalStatuses.Inactive),
            operationalCount(WorkforceOperationalStatuses.Invited), availableNow, unavailNow, pendingDeclarations,
            pendingAssessments, underReview, verifiedCompetencies, expiringCerts, expiredCerts, pendingCertSubmissions,
            revalidations.Count, pendingAvailability.Count, plans.Count, milestones.Count, pendingAvailability.Count,
            totals, coverage.OverallRisk, coverage.Operations, coverage.Workcenters, coverage.Gaps, alerts,
            recent.OrderByDescending(r => r.OccurredAtUtc).Take(12).ToList(), sourceWarnings.Distinct().ToList(), definitions));
    }
}
