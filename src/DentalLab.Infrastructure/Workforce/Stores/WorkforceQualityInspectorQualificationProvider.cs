// Module 07 -> Module 06 bridge: inspector qualification checks consume the
// authoritative workforce roster/profile/competencies/certifications and
// work-center assignments. No duplicate inspector skill table exists here.

using DentalLab.Application.Quality.Ports;
using DentalLab.Application.Workforce;
using DentalLab.Domain.Workforce;

namespace DentalLab.Infrastructure.Workforce.Stores;

public sealed class WorkforceQualityInspectorQualificationProvider(
    WorkforceRosterLoader loader) : IQualityInspectorQualificationProvider
{
    public async Task<QualityInspectorEligibility> EvaluateAsync(
        Guid orgId, Guid membershipId, QualityInspectorRequirement requirement,
        DateTimeOffset atUtc, CancellationToken ct = default)
    {
        var roster = await loader.LoadRosterAsync(orgId, ct);
        var member = roster.Members.FirstOrDefault(m => m.MembershipId == membershipId);
        if (member is null)
            return new QualityInspectorEligibility(false,
                "Inspector is not an active member of this organization.", ["inspector-not-member"], null);
        if (!string.Equals(member.MembershipStatus, "Active", StringComparison.OrdinalIgnoreCase))
            return new QualityInspectorEligibility(false,
                "Inspector membership is not active.", ["inspector-membership-inactive"], null);
        var profile = loader.BuildProfile(roster, member, [], atUtc);
        if (!string.Equals(profile.OperationalStatus, WorkforceOperationalStatuses.Active, StringComparison.OrdinalIgnoreCase))
            return new QualityInspectorEligibility(false,
                $"Inspector operational status is {profile.OperationalStatus}.",
                [$"inspector-operational-{profile.OperationalStatus.ToLowerInvariant()}"], null);
        var reasons = new List<string>();
        if (requirement.SkillId is { } skillId)
        {
            var minLevel = Math.Max(1, requirement.MinLevelOrdinal ?? 1);
            var valid = profile.Skills.FirstOrDefault(s =>
                s.SkillId == skillId
                && CompetencyStatuses.IsVerifiedState(s.Status)
                && (s.EffectiveFromUtc is null || s.EffectiveFromUtc <= atUtc)
                && (s.ExpiresAtUtc is null || s.ExpiresAtUtc > atUtc)
                && (s.VerifiedLevelOrdinal ?? 0) >= minLevel);
            if (valid is null)
                reasons.Add($"inspector-skill-requirement-not-met:{skillId:N}:level-{minLevel}");
        }
        if (requirement.CertificationTypeId is { } certTypeId)
        {
            var today = DateOnly.FromDateTime(atUtc.UtcDateTime);
            var valid = roster.Certifications.Any(c =>
                c.MembershipId == membershipId
                && c.CertificationTypeId == certTypeId
                && string.Equals(c.Status, CertificationStatuses.Verified, StringComparison.OrdinalIgnoreCase)
                && (c.ExpiryDate is null || c.ExpiryDate.Value >= today)
                && string.IsNullOrWhiteSpace(c.Restrictions));
            if (!valid)
                reasons.Add($"inspector-certification-requirement-not-met:{certTypeId:N}");
        }
        if (requirement.WorkcenterRequirementId is { } workcellId)
        {
            if (!profile.WorkcellIds.Contains(workcellId))
                reasons.Add($"inspector-workcenter-requirement-not-met:{workcellId:N}");
        }
        var hash = WorkforceEligibilityEngine.ProfileVersionHash(profile);
        return reasons.Count == 0
            ? new QualityInspectorEligibility(true, "Inspector meets workforce qualification requirements.", [], hash)
            : new QualityInspectorEligibility(false,
                "Inspector does not meet the configured workforce qualification requirements: " + string.Join(", ", reasons) + ".",
                reasons, hash);
    }
}
