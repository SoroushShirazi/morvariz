// Module 06: authoritative qualification & availability provider
// implementations consumed by Module 05 scheduling snapshots and simulation.

using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

public sealed class WorkforceQualificationProvider(
    IWorkforceManagementStore store,
    IWorkforceSchedulePort schedule,
    WorkforceRosterLoader loader,
    IOrganizationStore orgs,
    IClock clock) : ITechnicianQualificationProvider
{
    private static string DateInTimeZone(DateTimeOffset atUtc, string tzId)
    {
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(tzId);
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(atUtc, tz).DateTime).ToString("yyyy-MM-dd");
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return DateOnly.FromDateTime(atUtc.UtcDateTime).ToString("yyyy-MM-dd");
        }
    }

    public async Task<IReadOnlyList<TechnicianQualificationData>> GetTechniciansAsync(
        Guid orgId, Guid? branchId, DateTimeOffset atUtc, CancellationToken ct = default)
    {
        var roster = await loader.LoadRosterAsync(orgId, ct);
        var tz = await WorkforceSupport.OrgTimeZoneAsync(orgs, orgId, ct);
        var today = DateOnly.Parse(DateInTimeZone(atUtc, tz));
        var list = new List<TechnicianQualificationData>();
        foreach (var m in roster.Members
                     .Where(m => m.MembershipStatus == "Active" && !roster.PortalMembershipIds.Contains(m.MembershipId))
                     .Where(m => branchId is null || m.BranchId is null || m.BranchId == branchId)
                     .OrderBy(m => m.MembershipId))
        {
            var profile = loader.BuildProfile(roster, m, [], atUtc);
            var active = m.MembershipStatus == "Active"
                && string.Equals(profile.OperationalStatus, WorkforceOperationalStatuses.Active, StringComparison.OrdinalIgnoreCase);
            var skills = profile.Skills
                .Where(s => CompetencyStatuses.IsVerifiedState(s.Status)
                    && (s.EffectiveFromUtc is null || s.EffectiveFromUtc <= atUtc)
                    && (s.ExpiresAtUtc is null || s.ExpiresAtUtc > atUtc))
                .OrderBy(s => s.SkillId)
                .Select(s => new TechnicianQualifiedSkillData(
                    s.SkillId, Math.Max(1, s.VerifiedLevelOrdinal ?? 1), s.Status,
                    s.EffectiveFromUtc, s.ExpiresAtUtc, s.Restrictions, s.VerificationSource))
                .ToList();
            var certs = profile.Certifications
                .Where(c => CertificationStatuses.IsActiveVerified(c.Status)
                    && (c.ExpiryDate is null || c.ExpiryDate >= today))
                .OrderBy(c => c.CertificationTypeId)
                .Select(c => new TechnicianCertificationData(c.CertificationTypeId, c.Status, c.ExpiryDate, c.Restrictions))
                .ToList();
            var auths = profile.EquipmentAuthorizations
                .Where(a => string.Equals(a.Status, "Active", StringComparison.OrdinalIgnoreCase)
                    && (a.ValidUntilUtc is null || a.ValidUntilUtc > atUtc))
                .OrderBy(a => a.EquipmentId).ThenBy(a => a.Operation, StringComparer.Ordinal)
                .Select(a => new TechnicianEquipmentAuthorizationData(a.EquipmentId, a.Operation, a.ValidUntilUtc))
                .ToList();
            list.Add(new TechnicianQualificationData(
                m.MembershipId, m.DisplayName, m.BranchId, active, profile.OperationalStatus,
                skills, certs, profile.WorkcellIds.OrderBy(x => x).ToList(), auths,
                WorkforceEligibilityEngine.ProfileVersionHash(profile), profile.JobTitle));
        }
        return list;
    }

    public async Task<IReadOnlyList<WorkforceRequirementData>> GetRequirementsAsync(
        Guid orgId, CancellationToken ct = default) =>
        await loader.LoadRequirementDataAsync(orgId, ct);

    public async Task<EligibilityEvaluation> EvaluateAsync(
        Guid orgId, Guid membershipId, EligibilityContext context, DateTimeOffset atUtc,
        CancellationToken ct = default)
    {
        var roster = await loader.LoadRosterAsync(orgId, ct);
        var member = roster.Members.FirstOrDefault(m => m.MembershipId == membershipId);
        if (member is null)
        {
            return new EligibilityEvaluation(membershipId, EligibilityDecisions.Unqualified,
                "Technician was not found in this organization.",
                [new EligibilityReason("technician-not-found", EligibilityReasonKinds.Missing,
                    "No technician membership exists in this organization for the requested id.")],
                [], [], [], [], [], "0000000000000000000000000000000000000000000000000000000000000000", atUtc);
        }
        var requirements = await loader.LoadRequirementModelsAsync(orgId, ct);
        var from = context.WindowStartUtc ?? atUtc;
        var to = context.WindowEndUtc ?? from.AddSeconds(1);
        if (to <= from) to = from.AddSeconds(1);
        var unavailable = await loader.LoadUnavailableByMemberAsync(orgId, [membershipId], from, to, ct);
        var profile = loader.BuildProfile(roster, member, unavailable.GetValueOrDefault(membershipId) ?? [], atUtc);
        return WorkforceEligibilityEngine.Evaluate(profile, requirements, context, atUtc);
    }
}

public sealed class WorkforceAvailabilityProvider(
    IWorkforceManagementStore store,
    IWorkforceSchedulePort schedule,
    WorkforceRosterLoader loader,
    IOrganizationStore orgs,
    IClock clock) : ITechnicianAvailabilityProvider
{
    public async Task<IReadOnlyList<TechnicianAvailabilityData>> GetAvailabilityAsync(
        Guid orgId, Guid? branchId, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        CancellationToken ct = default)
    {
        var roster = await loader.LoadRosterAsync(orgId, ct);
        var members = roster.Members
            .Where(m => m.MembershipStatus == "Active" && !roster.PortalMembershipIds.Contains(m.MembershipId))
            .Where(m => branchId is null || m.BranchId is null || m.BranchId == branchId)
            .OrderBy(m => m.MembershipId).ToList();
        var unavail = await loader.LoadUnavailableByMemberAsync(
            orgId, members.Select(m => m.MembershipId).ToList(), fromUtc, toUtc, ct);
        var result = new List<TechnicianAvailabilityData>();
        foreach (var m in members)
        {
            var profile = loader.BuildProfile(roster, m, unavail.GetValueOrDefault(m.MembershipId) ?? [], fromUtc);
            var active = profile.OperationalStatus == WorkforceOperationalStatuses.Active;
            result.Add(new TechnicianAvailabilityData(
                m.MembershipId, m.DisplayName, m.BranchId, active, profile.OperationalStatus,
                profile.Unavailable, profile.WorkcellIds));
        }
        return result;
    }

    public async Task<TechnicianAvailabilityData?> GetTechnicianAsync(
        Guid orgId, Guid membershipId, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        CancellationToken ct = default)
    {
        var roster = await loader.LoadRosterAsync(orgId, ct);
        var member = roster.Members.FirstOrDefault(m => m.MembershipId == membershipId);
        if (member is null) return null;
        var unavail = await loader.LoadUnavailableByMemberAsync(orgId, [membershipId], fromUtc, toUtc, ct);
        var profile = loader.BuildProfile(roster, member, unavail.GetValueOrDefault(membershipId) ?? [], fromUtc);
        var active = member.MembershipStatus == "Active"
            && profile.OperationalStatus == WorkforceOperationalStatuses.Active;
        return new TechnicianAvailabilityData(membershipId, member.DisplayName, member.BranchId,
            active, profile.OperationalStatus, profile.Unavailable, profile.WorkcellIds);
    }

    public async Task<IReadOnlyList<WorkforceAvailableWindowData>> GetAvailableWindowsAsync(
        Guid orgId, Guid membershipId, Guid? branchId, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        CancellationToken ct = default)
    {
        if (toUtc <= fromUtc) return [];
        var batch = await schedule.GetScheduleContextAsync(orgId, branchId, [membershipId], fromUtc, toUtc, ct);
        var memberSchedule = batch.Members.FirstOrDefault(m => m.MembershipId == membershipId);
        if (memberSchedule is null) return [];
        var unavail = await loader.LoadUnavailableByMemberAsync(orgId, [membershipId], fromUtc, toUtc, ct);
        var segments = memberSchedule.WithBreaks
            .Select(s => new CalendarLikeSegment(s.StartUtc, s.EndUtc)).ToList();
        var blocked = (unavail.GetValueOrDefault(membershipId) ?? [])
            .Select(u => new CalendarLikeSegment(u.StartUtc, u.EndUtc)).ToList();
        var remaining = Subtract(segments, blocked);
        return remaining
            .Where(s => s.End > s.Start)
            .Select(s => new WorkforceAvailableWindowData(s.Start, s.End,
                memberSchedule.Source + "-calendar", batch.DefaultTimeZoneId))
            .OrderBy(w => w.StartUtc).ThenBy(w => w.EndUtc).ToList();
    }

    private sealed record CalendarLikeSegment(DateTimeOffset Start, DateTimeOffset End);

    private static List<CalendarLikeSegment> Subtract(
        List<CalendarLikeSegment> segments, List<CalendarLikeSegment> blocks)
    {
        var result = segments.OrderBy(s => s.Start).ToList();
        foreach (var b in blocks.OrderBy(x => x.Start))
        {
            if (b.End <= b.Start) continue;
            var next = new List<CalendarLikeSegment>();
            foreach (var s in result)
            {
                if (b.End <= s.Start || b.Start >= s.End) { next.Add(s); continue; }
                if (b.Start > s.Start) next.Add(new CalendarLikeSegment(s.Start, b.Start));
                if (b.End < s.End) next.Add(new CalendarLikeSegment(b.End, s.End));
            }
            result = next;
        }
        // Merge adjacent/overlapping windows.
        var merged = new List<CalendarLikeSegment>();
        foreach (var s in result.Where(x => x.End > x.Start).OrderBy(x => x.Start))
        {
            if (merged.Count > 0 && s.Start <= merged[^1].End)
            {
                if (s.End > merged[^1].End) merged[^1] = merged[^1] with { End = s.End };
            }
            else merged.Add(s);
        }
        return merged;
    }
}
