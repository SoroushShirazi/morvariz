// Module 06: pure eligibility engine unit tests (no database).
using DentalLab.Application.Workforce;
using DentalLab.Domain.Workforce;

namespace DentalLab.UnitTests;

public sealed class WorkforceEligibilityUnitTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Membership = Guid.NewGuid();
    private static readonly Guid SkillCam = Guid.NewGuid();
    private static readonly Guid SkillCad = Guid.NewGuid();
    private static readonly Guid CertType = Guid.NewGuid();
    private static readonly Guid Equipment = Guid.NewGuid();
    private static readonly Guid Workcell = Guid.NewGuid();

    private static EligibilitySkillFact Skill(Guid skillId, string status = CompetencyStatuses.Verified,
        int? level = 3, DateTimeOffset? expires = null, string? restrictions = null) =>
        new(skillId, status, level, Now.AddDays(-10), expires, restrictions, "Module06");

    private static TechnicianEligibilityProfile Profile(
        IReadOnlyList<EligibilitySkillFact>? skills = null,
        IReadOnlyList<EligibilityCertificationFact>? certs = null,
        IReadOnlyList<Guid>? workcells = null,
        IReadOnlyList<EligibilityEquipmentAuthorizationFact>? auths = null,
        IReadOnlyList<WorkforceUnavailableFact>? unavailable = null,
        string membershipStatus = "Active",
        string operational = WorkforceOperationalStatuses.Active) =>
        new(Membership, membershipStatus, operational,
            skills ?? [Skill(SkillCam)], certs ?? [], workcells ?? [Workcell], auths ?? [], unavailable ?? []);

    private static QualificationRequirementModel Requirement(
        IReadOnlyList<RequirementSkillModel>? skills = null,
        string mode = QualificationRequirementModes.All,
        int? minLevel = 1,
        Guid? certTypeId = null,
        bool requireCert = false,
        bool requireEquipment = false,
        bool requireWorkcell = false,
        string? opKey = "scan") =>
        new(Guid.NewGuid(), "Scan requirement", mode, minLevel, true,
            skills ?? [new RequirementSkillModel(SkillCam, minLevel ?? 1, true)],
            certTypeId, requireCert, requireEquipment, requireWorkcell, opKey, null, null, null);

    private static readonly EligibilityContext Context = new(OperationKey: "scan",
        WorkcellId: Workcell, RequiredOperation: "scan", WindowStartUtc: Now, WindowEndUtc: Now.AddHours(1),
        EvaluationDate: DateOnly.FromDateTime(Now.UtcDateTime));

    private static IReadOnlyList<EligibilityReason> Reasons(EligibilityEvaluation e, string code) =>
        e.Reasons.Where(r => r.Code == code).ToList();

    [Fact]
    public void All_required_verified_skills_and_base_state_make_technician_eligible()
    {
        var eval = WorkforceEligibilityEngine.Evaluate(Profile([Skill(SkillCam), Skill(SkillCad, level: 2)]),
            [Requirement([new RequirementSkillModel(SkillCam, 3, true), new RequirementSkillModel(SkillCad, 2, true)])],
            Context, Now);
        Assert.Equal(EligibilityDecisions.Eligible, eval.Decision);
        Assert.Empty(eval.Reasons);
        Assert.Equal(2, eval.Satisfied.Count);
    }

    [Fact]
    public void Any_requirement_mode_passes_with_one_verified_skill()
    {
        var profile = Profile([Skill(SkillCam, level: 3), Skill(SkillCad, status: CompetencyStatuses.SelfDeclared, level: 1)]);
        var req = Requirement(
            [new RequirementSkillModel(SkillCam, 3, true), new RequirementSkillModel(SkillCad, 2, true)],
            mode: QualificationRequirementModes.Any);
        var eval = WorkforceEligibilityEngine.Evaluate(profile, [req], Context, Now);
        Assert.Equal(EligibilityDecisions.Eligible, eval.Decision);
        Assert.Empty(eval.Missing);
    }

    [Fact]
    public void All_requirement_mode_rejects_when_one_required_skill_is_missing()
    {
        var eval = WorkforceEligibilityEngine.Evaluate(Profile([Skill(SkillCam)]),
            [Requirement([new RequirementSkillModel(SkillCam, 3, true), new RequirementSkillModel(SkillCad, 2, true)])],
            Context, Now);
        Assert.Equal(EligibilityDecisions.Unqualified, eval.Decision);
        Assert.NotEmpty(Reasons(eval, "qualification-missing"));
    }

    [Fact]
    public void Insufficient_verified_proficiency_is_classified_with_explanation()
    {
        var eval = WorkforceEligibilityEngine.Evaluate(Profile([Skill(SkillCam, level: 2)]),
            [Requirement([new RequirementSkillModel(SkillCam, 4, true)])], Context, Now);
        Assert.Equal(EligibilityDecisions.MissingRequiredProficiency, eval.Decision);
        var reason = Assert.Single(Reasons(eval, "insufficient-proficiency"));
        Assert.Equal(EligibilityReasonKinds.InsufficientProficiency, reason.Kind);
        Assert.Contains("level 2", reason.Message);
        Assert.Contains("level 4", reason.Message);
    }

    [Fact]
    public void Unverified_declaration_or_pending_assessment_is_awaiting_verification()
    {
        foreach (var status in new[] { CompetencyStatuses.SelfDeclared, CompetencyStatuses.PendingAssessment, CompetencyStatuses.LegacyUnverified })
        {
            var eval = WorkforceEligibilityEngine.Evaluate(
                Profile([Skill(SkillCam, status, level: 4)]),
                [Requirement([new RequirementSkillModel(SkillCam, 1, true)])], Context, Now);
            Assert.Equal(EligibilityDecisions.AwaitingVerification, eval.Decision);
            Assert.NotEmpty(Reasons(eval, "qualification-awaiting-verification"));
        }
    }

    [Fact]
    public void Expired_verified_competency_is_not_eligible_even_if_stored_status_is_verified()
    {
        var expired = Skill(SkillCam, level: 4, expires: Now.AddMinutes(-1));
        var eval = WorkforceEligibilityEngine.Evaluate(Profile([expired]),
            [Requirement([new RequirementSkillModel(SkillCam, 1, true)])], Context, Now);
        Assert.Equal(EligibilityDecisions.Unqualified, eval.Decision);
        Assert.NotEmpty(Reasons(eval, "qualification-expired"));
        Assert.Contains(eval.Expired, x => x.Contains("Skill"));
    }

    [Fact]
    public void Suspended_and_revoked_competencies_are_never_eligible()
    {
        var suspended = WorkforceEligibilityEngine.Evaluate(
            Profile([Skill(SkillCam, CompetencyStatuses.Suspended, level: 4)]),
            [Requirement([new RequirementSkillModel(SkillCam, 1, true)])], Context, Now);
        Assert.Equal(EligibilityDecisions.Suspended, suspended.Decision);
        var revoked = WorkforceEligibilityEngine.Evaluate(
            Profile([Skill(SkillCam, CompetencyStatuses.Revoked, level: 4)]),
            [Requirement([new RequirementSkillModel(SkillCam, 1, true)])], Context, Now);
        Assert.Equal(EligibilityDecisions.Unqualified, revoked.Decision);
        Assert.NotEmpty(Reasons(revoked, "qualification-revoked"));
    }

    [Fact]
    public void Missing_expired_or_revoked_required_certification_blocks_eligibility()
    {
        var req = Requirement(certTypeId: CertType, requireCert: true);
        var missing = WorkforceEligibilityEngine.Evaluate(Profile(), [req], Context, Now);
        Assert.Equal(EligibilityDecisions.MissingRequiredCertification, missing.Decision);
        Assert.NotEmpty(Reasons(missing, "certification-missing"));

        var expired = WorkforceEligibilityEngine.Evaluate(
            Profile(certs: [new EligibilityCertificationFact(CertType, CertificationStatuses.Verified, DateOnly.FromDateTime(Now.UtcDateTime).AddDays(-1))]),
            [req], Context, Now);
        Assert.Equal(EligibilityDecisions.MissingRequiredCertification, expired.Decision);
        Assert.NotEmpty(Reasons(expired, "certification-expired"));

        var revoked = WorkforceEligibilityEngine.Evaluate(
            Profile(certs: [new EligibilityCertificationFact(CertType, CertificationStatuses.Revoked, DateOnly.FromDateTime(Now.UtcDateTime).AddDays(30))]),
            [req], Context, Now);
        Assert.NotEqual(EligibilityDecisions.Eligible, revoked.Decision);
        Assert.NotEmpty(Reasons(revoked, "certification-revoked"));

        var valid = WorkforceEligibilityEngine.Evaluate(
            Profile(certs: [new EligibilityCertificationFact(CertType, CertificationStatuses.Verified, DateOnly.FromDateTime(Now.UtcDateTime).AddDays(30))]),
            [req], Context, Now);
        Assert.Equal(EligibilityDecisions.Eligible, valid.Decision);
    }

    [Fact]
    public void Workcenter_assignment_and_equipment_authorization_are_explicit_hard_checks()
    {
        var workcenterReq = Requirement(requireWorkcell: true);
        var noCell = WorkforceEligibilityEngine.Evaluate(Profile(workcells: []), [workcenterReq], Context, Now);
        Assert.Equal(EligibilityDecisions.Unqualified, noCell.Decision);
        Assert.NotEmpty(Reasons(noCell, "workcenter-not-qualified"));

        var equipReq = Requirement(requireEquipment: true, opKey: "scan");
        var equipCtx = Context with { EquipmentId = Equipment, RequiredOperation = "Operate" };
        var noAuth = WorkforceEligibilityEngine.Evaluate(Profile(), [equipReq], equipCtx, Now);
        Assert.NotEqual(EligibilityDecisions.Eligible, noAuth.Decision);
        Assert.NotEmpty(Reasons(noAuth, "equipment-qualification-missing"));

        var expiredAuth = WorkforceEligibilityEngine.Evaluate(
            Profile(auths: [new EligibilityEquipmentAuthorizationFact(Equipment, "Operate", "Active", Now.AddMinutes(-1))]),
            [equipReq], equipCtx, Now);
        Assert.NotEqual(EligibilityDecisions.Eligible, expiredAuth.Decision);
        Assert.NotEmpty(Reasons(expiredAuth, "equipment-qualification-expired"));

        var validAuth = WorkforceEligibilityEngine.Evaluate(
            Profile(auths: [new EligibilityEquipmentAuthorizationFact(Equipment, "Operate", "Active", Now.AddDays(5))]),
            [equipReq], equipCtx, Now);
        Assert.Equal(EligibilityDecisions.Eligible, validAuth.Decision);
    }

    [Fact]
    public void Inactive_suspended_unavailable_technician_states_are_distinct()
    {
        var req = Requirement();
        var inactive = WorkforceEligibilityEngine.Evaluate(Profile(membershipStatus: "Removed"), [req], Context, Now);
        Assert.Equal(EligibilityDecisions.Unqualified, inactive.Decision);
        Assert.NotEmpty(Reasons(inactive, "technician-inactive"));

        var suspended = WorkforceEligibilityEngine.Evaluate(Profile(operational: WorkforceOperationalStatuses.Suspended), [req], Context, Now);
        Assert.Equal(EligibilityDecisions.Suspended, suspended.Decision);
        Assert.NotEmpty(Reasons(suspended, "technician-suspended"));

        var unavailable = WorkforceEligibilityEngine.Evaluate(
            Profile(unavailable: [new WorkforceUnavailableFact(Now.AddMinutes(10), Now.AddMinutes(40), "approved-leave")]),
            [req], Context, Now);
        Assert.Equal(EligibilityDecisions.Unavailable, unavailable.Decision);
        var reason = Assert.Single(Reasons(unavailable, "technician-unavailable"));
        Assert.DoesNotContain("medical", reason.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Conditional_restriction_yields_eligible_with_conditions()
    {
        var eval = WorkforceEligibilityEngine.Evaluate(
            Profile([Skill(SkillCam, CompetencyStatuses.ConditionallyQualified, level: 3, restrictions: "Supervisor review required")]),
            [Requirement([new RequirementSkillModel(SkillCam, 3, true)])], Context, Now);
        Assert.Equal(EligibilityDecisions.EligibleWithConditions, eval.Decision);
        Assert.NotEmpty(eval.Restricted);
        Assert.NotEmpty(Reasons(eval, "qualification-restricted"));
    }

    [Fact]
    public void Effective_skill_and_profile_hash_are_deterministic_and_expiry_sensitive()
    {
        var a = Profile([Skill(SkillCam, expires: Now.AddDays(30))]);
        var b = Profile([Skill(SkillCam, expires: Now.AddDays(30))]);
        var c = Profile([Skill(SkillCam, expires: Now.AddDays(10))]);
        var h1 = WorkforceEligibilityEngine.ProfileVersionHash(a);
        var h2 = WorkforceEligibilityEngine.ProfileVersionHash(b);
        var h3 = WorkforceEligibilityEngine.ProfileVersionHash(c);
        Assert.Equal(h1, h2);
        Assert.NotEqual(h1, h3);
    }

    [Fact]
    public void Explicit_equivalent_skill_is_only_accepted_when_supplied_as_equivalent()
    {
        var profile = Profile([Skill(SkillCad, level: 4)]);
        var strict = Requirement([new RequirementSkillModel(SkillCam, 3, true, null)]);
        var withEquivalent = Requirement([new RequirementSkillModel(SkillCam, 3, true, [SkillCad])]);
        Assert.NotEqual(EligibilityDecisions.Eligible,
            WorkforceEligibilityEngine.Evaluate(profile, [strict], Context, Now).Decision);
        Assert.Equal(EligibilityDecisions.Eligible,
            WorkforceEligibilityEngine.Evaluate(profile, [withEquivalent], Context, Now).Decision);
    }

    [Fact]
    public void Requirement_with_key_and_name_applies_when_context_supplies_only_key_or_only_name()
    {
        var req = new QualificationRequirementModel(
            Guid.NewGuid(), "Mill crown", QualificationRequirementModes.All, 3, true,
            [new RequirementSkillModel(SkillCam, 3, true)], null, false, false, false,
            "mill-crown", "Mill Crown", null, null);
        Assert.True(WorkforceEligibilityEngine.RequirementApplies(req, new EligibilityContext(OperationKey: "mill-crown")));
        Assert.True(WorkforceEligibilityEngine.RequirementApplies(req, new EligibilityContext(OperationName: "mill crown")));
        Assert.True(WorkforceEligibilityEngine.RequirementApplies(req,
            new EligibilityContext(OperationKey: "MILL-CROWN", OperationName: "Mill Crown")));
        Assert.False(WorkforceEligibilityEngine.RequirementApplies(req, new EligibilityContext(OperationKey: "other")));
        Assert.False(WorkforceEligibilityEngine.RequirementApplies(req, new EligibilityContext()));

        var eval = WorkforceEligibilityEngine.Evaluate(Profile([]), [req],
            new EligibilityContext(OperationKey: "mill-crown"), Now);
        Assert.NotEqual(EligibilityDecisions.Eligible, eval.Decision);
        Assert.Single(eval.AppliedRequirementIds);
        Assert.NotEmpty(Reasons(eval, "qualification-missing"));
    }
}
