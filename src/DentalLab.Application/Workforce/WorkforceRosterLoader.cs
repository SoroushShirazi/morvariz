// Module 06: shared roster fact loader used by eligibility, availability,
// capacity, matrix and coverage. Loads constant-count org-scoped queries (no
// per-member N+1) and projects privacy-safe unavailability facts only.

using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

public sealed class WorkforceRoster
{
    public required List<WorkforceMemberIdentityRow> Members { get; init; }
    public required HashSet<Guid> PortalMembershipIds { get; init; }
    public required Dictionary<Guid, TechnicianProfile> Profiles { get; init; }
    public required List<MemberSkill> MemberSkills { get; init; }
    public required HashSet<(Guid MembershipId, Guid SkillId)> VerifiedEvidence { get; init; }
    public required List<TechnicianCertification> Certifications { get; init; }
    public required List<TechnicianWorkcenterAssignment> WorkcenterAssignments { get; init; }
    public required List<EquipmentAuthorization> EquipmentAuthorizations { get; init; }
    public required List<WorkforceWorkcellRow> Workcells { get; init; }
    public required List<OrgUnit> OrgUnits { get; init; }
    public required List<OrgUnitMember> OrgUnitMembers { get; init; }
}

public sealed class WorkforceRosterLoader(
    IWorkforceManagementStore store, IOrganizationStore orgs)
{
    public async Task<WorkforceRoster> LoadRosterAsync(Guid orgId, CancellationToken ct)
    {
        var members = await store.ListMemberIdentitiesAsync(orgId, ct);
        var portalIds = (await store.ListPortalMembershipIdsAsync(orgId, ct)).ToHashSet();
        var profiles = (await store.ListProfilesAsync(orgId, ct)).ToDictionary(p => p.MembershipId);
        var skills = await store.ListMemberSkillsAsync(orgId, null, ct);
        var evidence = (await store.ListVerifiedSkillEvidenceKeysAsync(orgId, ct))
            .Select(e => (e.MembershipId, e.SkillId)).ToHashSet();
        var certs = await store.ListTechnicianCertificationsAsync(orgId, null, ct);
        var assignments = await store.ListWorkcenterAssignmentsAsync(orgId, null, false, ct);
        var auths = await store.ListEquipmentAuthorizationsAsync(orgId, null, ct);
        var workcells = await store.ListWorkcellsAsync(orgId, ct);
        var units = await store.ListOrgUnitsAsync(orgId, ct);
        var unitMembers = await store.ListOrgUnitMembersAsync(orgId, null, ct);
        return new WorkforceRoster
        {
            Members = members, PortalMembershipIds = portalIds, Profiles = profiles,
            MemberSkills = skills, VerifiedEvidence = evidence, Certifications = certs,
            WorkcenterAssignments = assignments, EquipmentAuthorizations = auths,
            Workcells = workcells, OrgUnits = units, OrgUnitMembers = unitMembers
        };
    }

    public async Task<Dictionary<Guid, List<WorkforceUnavailableFact>>> LoadUnavailableByMemberAsync(
        Guid orgId, IReadOnlyCollection<Guid> membershipIds, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        CancellationToken ct)
    {
        var ids = membershipIds.Distinct().ToList();
        var result = new Dictionary<Guid, List<WorkforceUnavailableFact>>();
        if (ids.Count == 0) return result;
        var tz = await WorkforceSupport.OrgTimeZoneAsync(orgs, orgId, ct);
        var fromDate = DateOnly.FromDateTime(fromUtc.UtcDateTime).AddDays(-1);
        var toDate = DateOnly.FromDateTime(toUtc.UtcDateTime).AddDays(1);
        var leaves = await store.ListLeavesAsync(orgId, ids, fromDate, toDate, approvedOnly: true, ct);
        var availability = await store.ListAvailabilityAsync(orgId, null, fromUtc, toUtc, ct);
        var manual = await store.ListManualUnavailabilityAsync(orgId, ids, fromUtc, toUtc, ct);

        void Add(Guid memberId, DateTimeOffset start, DateTimeOffset end, string source)
        {
            if (end <= start || start >= toUtc || end <= fromUtc) return;
            if (!result.TryGetValue(memberId, out var list)) result[memberId] = list = [];
            list.Add(new WorkforceUnavailableFact(
                start < fromUtc ? fromUtc : start, end > toUtc ? toUtc : end, source));
        }
        foreach (var l in leaves)
        {
            if (l.Status != LeaveRequestStatus.Approved) continue;
            var (start, end) = WorkforceSupport.LocalDateWindowUtc(l.FromDate, l.ToDate, tz);
            Add(l.MembershipId, start, end, l.Kind == LeaveKind.Sick ? "approved-sick-leave" : "approved-leave");
        }
        var idSet = ids.ToHashSet();
        foreach (var a in availability)
        {
            if (!idSet.Contains(a.MembershipId) || a.Status != AvailabilityStatuses.Approved) continue;
            if (a.StartUtc >= toUtc || a.EndUtc <= fromUtc) continue;
            Add(a.MembershipId, a.StartUtc, a.EndUtc, $"availability-{a.Kind.ToLowerInvariant()}");
        }
        foreach (var m in manual)
        {
            if (!idSet.Contains(m.ResourceId)) continue;
            Add(m.ResourceId, m.StartUtc, m.EndUtc, "resource-unavailability");
        }
        foreach (var key in result.Keys.ToList())
        {
            result[key] = result[key]
                .OrderBy(x => x.StartUtc).ThenBy(x => x.EndUtc).ThenBy(x => x.Source, StringComparer.Ordinal)
                .ToList();
        }
        return result;
    }

    public TechnicianEligibilityProfile BuildProfile(
        WorkforceRoster roster, WorkforceMemberIdentityRow member,
        IReadOnlyList<WorkforceUnavailableFact> unavailable, DateTimeOffset atUtc)
    {
        roster.Profiles.TryGetValue(member.MembershipId, out var profile);
        var operational = profile?.OperationalStatus
            ?? (member.MembershipStatus == "Active" ? WorkforceOperationalStatuses.Active : WorkforceOperationalStatuses.Inactive);
        var skills = new List<EligibilitySkillFact>();
        foreach (var ms in roster.MemberSkills.Where(s => s.MembershipId == member.MembershipId))
        {
            var status = ms.Status;
            int? level = ms.VerifiedLevelOrdinal;
            string? source = ms.VerificationSource;
            DateTimeOffset? effective = ms.EffectiveFromUtc;
            if (status == CompetencyStatuses.LegacyUnverified
                && roster.VerifiedEvidence.Contains((ms.MembershipId, ms.SkillId)))
            {
                status = CompetencyStatuses.Verified;
                source = CompetencyVerificationSources.LegacyEvidence;
                level ??= 1;
                effective ??= ms.GrantedAtUtc;
            }
            if (CompetencyStatuses.IsVerifiedState(status))
            {
                level ??= 1;
                effective ??= ms.GrantedAtUtc;
            }
            skills.Add(new EligibilitySkillFact(ms.SkillId, status, level, effective, ms.ExpiresAtUtc,
                ms.Restrictions, source));
        }
        var certs = roster.Certifications.Where(c => c.MembershipId == member.MembershipId)
            .Select(c => new EligibilityCertificationFact(
                c.CertificationTypeId, c.Status, c.ExpiryDate, c.Restrictions)).ToList();
        var workcellIds = roster.WorkcenterAssignments
            .Where(a => a.MembershipId == member.MembershipId
                && a.EffectiveFromUtc <= atUtc
                && (a.EffectiveToUtc == null || a.EffectiveToUtc > atUtc)
                && a.EndedAtUtc == null)
            .Select(a => a.WorkcellId).Distinct().OrderBy(id => id).ToList();
        var auths = roster.EquipmentAuthorizations
            .Where(a => a.MembershipId == member.MembershipId)
            .Select(a => new EligibilityEquipmentAuthorizationFact(a.EquipmentId, a.Operation, a.Status, a.ValidUntilUtc))
            .ToList();
        var deptName = profile?.PrimaryDepartmentId is { } deptId
            ? roster.OrgUnits.FirstOrDefault(u => u.OrgUnitId == deptId)?.Name : null;
        var cellName = profile?.PrimaryWorkcellId is { } cellId
            ? roster.Workcells.FirstOrDefault(w => w.WorkcellId == cellId)?.Name : null;
        return new TechnicianEligibilityProfile(
            member.MembershipId, member.MembershipStatus, operational, skills, certs, workcellIds, auths,
            unavailable.Select(u => new WorkforceUnavailableFact(u.StartUtc, u.EndUtc, u.Source)).ToList(),
            roster.Profiles.ContainsKey(member.MembershipId), profile?.JobTitle, deptName, cellName);
    }

    public Dictionary<Guid, List<EligibilitySkillFact>> SkillsByMember(WorkforceRoster roster)
    {
        return roster.Members.ToDictionary(m => m.MembershipId,
            m => BuildProfile(roster, m, [], DateTimeOffset.MinValue).Skills.ToList());
    }

    public async Task<List<WorkforceRequirementData>> LoadRequirementDataAsync(
        Guid orgId, CancellationToken ct)
    {
        var bundles = await store.ListRequirementsAsync(orgId, activeOnly: true, ct);
        var relations = await store.ListSkillRelationsAsync(orgId, null, ct);
        return bundles.OrderBy(b => b.Requirement.RequirementId)
            .Select(b => ToBundleData(b, relations)).ToList();
    }

    public static WorkforceRequirementData ToBundleData(
        WorkforceRequirementBundle bundle, IReadOnlyList<SkillRelation> relations)
    {
        var r = bundle.Requirement;
        var skillModels = new List<WorkforceRequirementSkillData>();
        foreach (var s in bundle.Skills.OrderBy(s => s.SkillId))
        {
            var equivalents = relations
                .Where(x => x.RelationKind == SkillRelationKinds.Equivalent
                    && ((x.SkillId == s.SkillId && x.RelatedSkillId != s.SkillId)
                        || (x.RelatedSkillId == s.SkillId && x.SkillId != s.SkillId)))
                .Select(x => x.SkillId == s.SkillId ? x.RelatedSkillId : x.SkillId)
                .Where(id => id != s.SkillId).Distinct().OrderBy(id => id).ToList();
            skillModels.Add(new WorkforceRequirementSkillData(
                s.SkillId, Math.Max(1, s.MinLevelOrdinal), s.RequireVerified, equivalents));
        }
        return new WorkforceRequirementData(
            r.RequirementId, r.Name, r.Mode, r.MinLevelOrdinal, r.RequireVerified, skillModels,
            r.RequiredCertificationTypeId, r.RequireCurrentCertification, r.RequireEquipmentAuthorization,
            r.RequireWorkcenterAssignment, r.OperationKey, r.OperationName, r.WorkcellId, r.EquipmentId,
            r.IsActive);
    }

    public async Task<List<QualificationRequirementModel>> LoadRequirementModelsAsync(Guid orgId, CancellationToken ct)
    {
        var data = await LoadRequirementDataAsync(orgId, ct);
        return data.Select(ToModel).ToList();
    }

    public static QualificationRequirementModel ToModel(WorkforceRequirementData r) => new(
        r.RequirementId, r.Name, r.Mode, r.MinLevelOrdinal, r.RequireVerified,
        r.Skills.Select(s => new RequirementSkillModel(s.SkillId, s.MinLevelOrdinal, s.RequireVerified, s.EquivalentSkillIds)).ToList(),
        r.RequiredCertificationTypeId, r.RequireCurrentCertification, r.RequireEquipmentAuthorization,
        r.RequireWorkcenterAssignment, r.OperationKey, r.OperationName, r.WorkcellId, r.EquipmentId, r.IsActive);
}
