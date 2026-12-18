// Module 06: pure, deterministic eligibility evaluator. Every decision is
// explainable (satisfied/missing/expired/restricted lists) and time-aware:
// stored status never overrides an elapsed validity window. No data access
// happens here; services gather bounded facts and this class applies the rules.

using System.Security.Cryptography;
using System.Text;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

public sealed record EligibilitySkillFact(
    Guid SkillId, string Status, int? VerifiedLevelOrdinal,
    DateTimeOffset? EffectiveFromUtc, DateTimeOffset? ExpiresAtUtc,
    string? Restrictions, string? VerificationSource = null);

public sealed record EligibilityCertificationFact(
    Guid CertificationTypeId, string Status, DateOnly? ExpiryDate, string? Restrictions = null);

public sealed record EligibilityEquipmentAuthorizationFact(
    Guid EquipmentId, string Operation, string Status, DateTimeOffset? ValidUntilUtc);

public sealed record TechnicianEligibilityProfile(
    Guid MembershipId, string MembershipStatus, string OperationalStatus,
    IReadOnlyList<EligibilitySkillFact> Skills,
    IReadOnlyList<EligibilityCertificationFact> Certifications,
    IReadOnlyList<Guid> WorkcellIds,
    IReadOnlyList<EligibilityEquipmentAuthorizationFact> EquipmentAuthorizations,
    IReadOnlyList<WorkforceUnavailableFact> Unavailable,
    bool HasManagedProfile = false,
    string? JobTitle = null,
    string? PrimaryDepartmentName = null,
    string? PrimaryWorkcellName = null);

public sealed record WorkforceUnavailableFact(
    DateTimeOffset StartUtc, DateTimeOffset EndUtc, string Source, string? Reason = null);

public sealed record RequirementSkillModel(
    Guid SkillId, int MinLevelOrdinal, bool RequireVerified,
    IReadOnlyList<Guid>? EquivalentSkillIds = null);

public sealed record QualificationRequirementModel(
    Guid RequirementId, string Name, string Mode, int? MinLevelOrdinal, bool RequireVerified,
    IReadOnlyList<RequirementSkillModel> Skills,
    Guid? RequiredCertificationTypeId, bool RequireCurrentCertification,
    bool RequireEquipmentAuthorization, bool RequireWorkcenterAssignment,
    string? OperationKey, string? OperationName, Guid? WorkcellId, Guid? EquipmentId,
    bool IsActive = true);

public sealed record EligibilityContext(
    string? OperationKey = null,
    string? OperationName = null,
    Guid? WorkcellId = null,
    Guid? EquipmentId = null,
    string? RequiredOperation = null,
    IReadOnlyList<Guid>? LegacyRequiredSkillIds = null,
    int? LegacyMinLevelOrdinal = 1,
    DateTimeOffset? WindowStartUtc = null,
    DateTimeOffset? WindowEndUtc = null,
    DateOnly? EvaluationDate = null,
    Guid? TaskId = null,
    Guid? ProductCategoryContext = null);

public static class EligibilityDecisions
{
    public const string Eligible = "Eligible";
    public const string EligibleWithConditions = "EligibleWithConditions";
    public const string TemporarilyIneligible = "TemporarilyIneligible";
    public const string Unqualified = "Unqualified";
    public const string AwaitingVerification = "AwaitingVerification";
    public const string MissingRequiredCertification = "MissingRequiredCertification";
    public const string MissingRequiredProficiency = "MissingRequiredProficiency";
    public const string Unavailable = "Unavailable";
    public const string Suspended = "Suspended";
}

public static class EligibilityReasonKinds
{
    public const string Missing = "Missing";
    public const string AwaitingVerification = "AwaitingVerification";
    public const string Expired = "Expired";
    public const string Suspended = "Suspended";
    public const string Revoked = "Revoked";
    public const string InsufficientProficiency = "InsufficientProficiency";
    public const string MissingCertification = "MissingCertification";
    public const string MissingEquipmentQualification = "MissingEquipmentQualification";
    public const string WorkcenterNotAssigned = "WorkcenterNotAssigned";
    public const string Unavailable = "Unavailable";
    public const string Inactive = "Inactive";
    public const string Restricted = "Restricted";
    public const string NotYetEffective = "NotYetEffective";
}

public sealed record EligibilityReason(
    string Code, string Kind, string Message,
    Guid? SkillId = null, Guid? CertificationTypeId = null,
    Guid? RequirementId = null, Guid? ResourceId = null);

public sealed record EligibilityEvaluation(
    Guid MembershipId,
    string Decision,
    string Summary,
    IReadOnlyList<EligibilityReason> Reasons,
    IReadOnlyList<string> Satisfied,
    IReadOnlyList<string> Missing,
    IReadOnlyList<string> Expired,
    IReadOnlyList<string> Restricted,
    IReadOnlyList<Guid> AppliedRequirementIds,
    string ProfileVersionHash,
    DateTimeOffset EvaluatedAtUtc);

public static class WorkforceEligibilityEngine
{
    public static string ProfileVersionHash(TechnicianEligibilityProfile profile)
    {
        var sb = new StringBuilder();
        sb.Append(profile.MembershipId.ToString("N")).Append('|')
            .Append(profile.MembershipStatus).Append('|')
            .Append(profile.OperationalStatus).Append('|');
        foreach (var s in profile.Skills.OrderBy(s => s.SkillId).ThenBy(s => s.Status, StringComparer.Ordinal))
            sb.Append(s.SkillId.ToString("N")).Append(':').Append(s.Status).Append(':')
                .Append(s.VerifiedLevelOrdinal?.ToString() ?? "-").Append(':')
                .Append(s.EffectiveFromUtc?.ToString("O") ?? "-").Append(':')
                .Append(s.ExpiresAtUtc?.ToString("O") ?? "-").Append(':')
                .Append(s.Restrictions ?? "").Append(';');
        sb.Append('|');
        foreach (var c in profile.Certifications.OrderBy(c => c.CertificationTypeId).ThenBy(c => c.Status, StringComparer.Ordinal))
            sb.Append(c.CertificationTypeId.ToString("N")).Append(':').Append(c.Status).Append(':')
                .Append(c.ExpiryDate?.ToString("yyyy-MM-dd") ?? "-").Append(';');
        sb.Append('|');
        foreach (var w in profile.WorkcellIds.OrderBy(x => x)) sb.Append(w.ToString("N")).Append(',');
        sb.Append('|');
        foreach (var e in profile.EquipmentAuthorizations.OrderBy(e => e.EquipmentId).ThenBy(e => e.Operation, StringComparer.Ordinal))
            sb.Append(e.EquipmentId.ToString("N")).Append(':').Append(e.Operation).Append(':')
                .Append(e.Status).Append(':').Append(e.ValidUntilUtc?.ToString("O") ?? "-").Append(';');
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()))).ToLowerInvariant();
    }

    public static bool RequirementApplies(QualificationRequirementModel req, EligibilityContext ctx)
    {
        if (!req.IsActive) return false;
        var reqHasKey = !string.IsNullOrWhiteSpace(req.OperationKey);
        var reqHasName = !string.IsNullOrWhiteSpace(req.OperationName);
        var ctxHasKey = !string.IsNullOrWhiteSpace(ctx.OperationKey);
        var ctxHasName = !string.IsNullOrWhiteSpace(ctx.OperationName);
        if (reqHasKey || reqHasName)
        {
            // A requirement may declare an operation key, a display name, or both.
            // Matching uses the key whenever both sides carry one (the name is then
            // descriptive), falls back to the name when only names are available, and
            // never applies an operation-scoped requirement in an empty context.
            if (!ctxHasKey && !ctxHasName) return false;
            var keyMatch = reqHasKey && ctxHasKey
                && string.Equals(req.OperationKey, ctx.OperationKey, StringComparison.OrdinalIgnoreCase);
            var nameMatch = reqHasName && ctxHasName
                && string.Equals(req.OperationName, ctx.OperationName, StringComparison.OrdinalIgnoreCase);
            if (reqHasKey && ctxHasKey)
            {
                if (!keyMatch) return false;
            }
            else if (reqHasName && ctxHasName)
            {
                if (!nameMatch) return false;
            }
            else if (reqHasKey)
            {
                if (!reqHasName || !nameMatch) return false;
            }
            else
            {
                if (!reqHasKey || !keyMatch) return false;
            }
        }
        if (req.WorkcellId.HasValue && ctx.WorkcellId != req.WorkcellId) return false;
        if (req.EquipmentId.HasValue && ctx.EquipmentId != req.EquipmentId) return false;
        return true;
    }

    public static EligibilityEvaluation Evaluate(
        TechnicianEligibilityProfile profile,
        IReadOnlyList<QualificationRequirementModel> requirements,
        EligibilityContext context,
        DateTimeOffset atUtc)
    {
        var reasons = new List<EligibilityReason>();
        var satisfied = new List<string>();
        var missing = new List<string>();
        var expired = new List<string>();
        var restricted = new List<string>();
        var applied = new List<Guid>();
        var conditional = false;

        var startAt = context.WindowStartUtc ?? atUtc;
        var endAt = context.WindowEndUtc ?? startAt;
        var evalDate = context.EvaluationDate ?? DateOnly.FromDateTime(atUtc.UtcDateTime);

        // ---- Base technician state ----
        if (string.Equals(profile.MembershipStatus, "Suspended", StringComparison.OrdinalIgnoreCase)
            || string.Equals(profile.OperationalStatus, WorkforceOperationalStatuses.Suspended, StringComparison.OrdinalIgnoreCase))
        {
            reasons.Add(new EligibilityReason("technician-suspended", EligibilityReasonKinds.Suspended,
                "Technician is suspended and cannot be assigned production work."));
            return Build(profile, EligibilityDecisions.Suspended, "Technician is suspended.",
                reasons, satisfied, missing, expired, restricted, applied, atUtc);
        }
        if (!string.Equals(profile.OperationalStatus, WorkforceOperationalStatuses.Active, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(profile.MembershipStatus, "Active", StringComparison.OrdinalIgnoreCase))
        {
            reasons.Add(new EligibilityReason("technician-inactive", EligibilityReasonKinds.Inactive,
                $"Technician is not operational (membership: {profile.MembershipStatus}, status: {profile.OperationalStatus})."));
            return Build(profile, EligibilityDecisions.Unqualified, "Technician is inactive or not yet operational.",
                reasons, satisfied, missing, expired, restricted, applied, atUtc);
        }

        // ---- Availability window (privacy-safe: only unavailability facts, no private reasons) ----
        var overlapping = profile.Unavailable.Where(u =>
            u.EndUtc > u.StartUtc && u.StartUtc < endAt && u.EndUtc > startAt).ToList();
        if (overlapping.Count > 0)
        {
            var sourceKinds = string.Join(", ", overlapping.Select(o => o.Source).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal));
            reasons.Add(new EligibilityReason("technician-unavailable", EligibilityReasonKinds.Unavailable,
                $"Technician is unavailable during the planned period ({sourceKinds})."));
        }

        // ---- Applicable requirements ----
        var applicable = requirements.Where(r => RequirementApplies(r, context)).OrderBy(r => r.RequirementId).ToList();
        foreach (var req in applicable)
        {
            applied.Add(req.RequirementId);
            EvaluateRequirement(profile, req, context, startAt, endAt, evalDate, reasons, satisfied, missing,
                expired, restricted, ref conditional);
        }

        // ---- Legacy task RequiredSkillId gate ----
        var legacyIds = context.LegacyRequiredSkillIds?.Where(id => id != Guid.Empty).Distinct().ToList() ?? [];
        if (legacyIds.Count > 0)
        {
            var legacy = new QualificationRequirementModel(
                Guid.Empty, "Legacy required skill", QualificationRequirementModes.All,
                context.LegacyMinLevelOrdinal ?? 1, true,
                legacyIds.Select(id => new RequirementSkillModel(id, context.LegacyMinLevelOrdinal ?? 1, true, null)).ToList(),
                null, false, false, false, null, null, null, null);
            EvaluateRequirement(profile, legacy, context, startAt, endAt, evalDate, reasons, satisfied, missing,
                expired, restricted, ref conditional);
        }

        // ---- Decision ----
        string decision;
        string summary;
        if (reasons.Any(r => r.Kind == EligibilityReasonKinds.Unavailable))
        {
            decision = EligibilityDecisions.Unavailable;
            summary = "Technician is unavailable during the planned period.";
        }
        else if (reasons.Count == 0)
        {
            decision = conditional ? EligibilityDecisions.EligibleWithConditions : EligibilityDecisions.Eligible;
            summary = conditional
                ? "Eligible under recorded restrictions; verify restricted scope before assignment."
                : "All applicable qualification and availability checks passed.";
        }
        else if (reasons.All(r => r.Kind is EligibilityReasonKinds.Restricted))
        {
            decision = EligibilityDecisions.EligibleWithConditions;
            summary = "Eligible under recorded restrictions; verify restricted scope before assignment.";
        }
        else if (reasons.Count > 0 && reasons.All(r => r.CertificationTypeId.HasValue
                     && r.Kind is EligibilityReasonKinds.MissingCertification or EligibilityReasonKinds.Expired
                         or EligibilityReasonKinds.Suspended or EligibilityReasonKinds.Revoked))
        {
            decision = EligibilityDecisions.MissingRequiredCertification;
            summary = "Required certification is missing, expired or not currently valid.";
        }
        else if (reasons.All(r => r.Kind is EligibilityReasonKinds.MissingCertification))
        {
            decision = EligibilityDecisions.MissingRequiredCertification;
            summary = "Required certification is missing, expired or not currently valid.";
        }
        else if (reasons.All(r => r.Kind is EligibilityReasonKinds.InsufficientProficiency))
        {
            decision = EligibilityDecisions.MissingRequiredProficiency;
            summary = "Verified proficiency is below the required minimum level.";
        }
        else if (reasons.All(r => r.Kind is EligibilityReasonKinds.AwaitingVerification or EligibilityReasonKinds.NotYetEffective))
        {
            decision = EligibilityDecisions.AwaitingVerification;
            summary = "Required competency is declared or pending; verification is not complete.";
        }
        else if (reasons.Any(r => r.Kind == EligibilityReasonKinds.Inactive))
        {
            decision = EligibilityDecisions.Unqualified;
            summary = "Technician is inactive.";
        }
        else if (reasons.Any(r => r.Kind == EligibilityReasonKinds.Suspended))
        {
            decision = EligibilityDecisions.Suspended;
            summary = "A required qualification is suspended.";
        }
        else
        {
            decision = EligibilityDecisions.Unqualified;
            summary = "One or more required qualifications are missing, expired, revoked or not assigned.";
        }
        return Build(profile, decision, summary, reasons, satisfied, missing, expired, restricted, applied, atUtc);
    }

    private static void EvaluateRequirement(
        TechnicianEligibilityProfile profile, QualificationRequirementModel req, EligibilityContext ctx,
        DateTimeOffset startAt, DateTimeOffset endAt, DateOnly evalDate,
        List<EligibilityReason> reasons, List<string> satisfied, List<string> missing,
        List<string> expired, List<string> restricted, ref bool conditional)
    {
        var eligibleRequested = !string.Equals(req.Mode, QualificationRequirementModes.Any, StringComparison.OrdinalIgnoreCase);
        if (req.Skills.Count > 0)
        {
            var skillResults = req.Skills.Select(sr => EvaluateSkill(profile, req, sr, startAt, endAt)).ToList();
            var anyPassed = skillResults.Any(r => r.Passed);
            var passed = req.Mode == QualificationRequirementModes.Any ? anyPassed : skillResults.All(r => r.Passed);
            if (req.Mode == QualificationRequirementModes.Any && passed)
            {
                var winner = skillResults.First(r => r.Passed);
                satisfied.Add(winner.Label);
                if (winner.Conditional)
                {
                    conditional = true;
                    if (!string.IsNullOrWhiteSpace(winner.Restrictions))
                    {
                        restricted.Add(winner.Label);
                        reasons.Add(new EligibilityReason("qualification-restricted", EligibilityReasonKinds.Restricted,
                            $"{winner.Label} is verified with restrictions: {winner.Restrictions}",
                            SkillId: winner.SkillId, RequirementId: req.RequirementId == Guid.Empty ? null : req.RequirementId));
                    }
                }
            }
            else if (passed)
            {
                foreach (var r in skillResults)
                {
                    satisfied.Add(r.Label);
                    if (r.Conditional)
                    {
                        conditional = true;
                        if (!string.IsNullOrWhiteSpace(r.Restrictions))
                        {
                            restricted.Add(r.Label);
                            reasons.Add(new EligibilityReason("qualification-restricted", EligibilityReasonKinds.Restricted,
                                $"{r.Label} is verified with restrictions: {r.Restrictions}",
                                SkillId: r.SkillId, RequirementId: req.RequirementId == Guid.Empty ? null : req.RequirementId));
                        }
                    }
                }
            }
            else
            {
                // Any-mode: pick the most actionable reason among skills (awaiting/expired/proficiency/missing).
                var failing = skillResults.Where(r => !r.Passed).ToList();
                if (req.Mode == QualificationRequirementModes.Any)
                {
                    // Prefer a verified-but-low-level or expired reason if present, else pending, else missing.
                    var ordered = failing.OrderBy(FailurePriority).Take(2).ToList();
                    foreach (var r in ordered) EmitFailure(r);
                }
                else
                {
                    foreach (var r in failing) EmitFailure(r);
                }
            }

            void EmitFailure(SkillResult r)
            {
                reasons.Add(r.Reason!);
                if (r.Reason!.Kind is EligibilityReasonKinds.Expired) expired.Add(r.Label);
                else if (r.Reason.Kind is EligibilityReasonKinds.InsufficientProficiency) restricted.Add(r.Label);
                missing.Add(r.Label);
            }
        }

        // Required certification
        if (req.RequireCurrentCertification && req.RequiredCertificationTypeId is { } certTypeId)
        {
            var certs = profile.Certifications.Where(c => c.CertificationTypeId == certTypeId).ToList();
            var valid = certs.FirstOrDefault(c =>
                CertificationStatuses.IsActiveVerified(c.Status)
                && (c.ExpiryDate is null || c.ExpiryDate.Value >= evalDate)
                && string.IsNullOrWhiteSpace(c.Restrictions));
            if (valid is not null)
            {
                satisfied.Add($"Certification {certTypeId:N} valid");
            }
            else
            {
                var anyExpired = certs.Any(c => CertificationStatuses.IsActiveVerified(c.Status)
                    && c.ExpiryDate is not null && c.ExpiryDate.Value < evalDate)
                    || certs.Any(c => c.Status == CertificationStatuses.Expired);
                var anySuspended = certs.Any(c => c.Status == CertificationStatuses.Suspended);
                var anyRevoked = certs.Any(c => c.Status == CertificationStatuses.Revoked);
                string code, kind, message;
                if (anyExpired) { code = "certification-expired"; kind = EligibilityReasonKinds.Expired; message = "Required certification is expired and no longer valid."; }
                else if (anySuspended) { code = "certification-suspended"; kind = EligibilityReasonKinds.Suspended; message = "Required certification is suspended."; }
                else if (anyRevoked) { code = "certification-revoked"; kind = EligibilityReasonKinds.Revoked; message = "Required certification was revoked."; }
                else { code = "certification-missing"; kind = EligibilityReasonKinds.MissingCertification; message = "Required certification is missing or not verified."; }
                reasons.Add(new EligibilityReason(code, kind, message,
                    CertificationTypeId: certTypeId,
                    RequirementId: req.RequirementId == Guid.Empty ? null : req.RequirementId));
                if (anyExpired) expired.Add($"Certification {certTypeId:N}");
                missing.Add($"Certification {certTypeId:N}");
            }
        }

        // Equipment-specific authorization
        if (req.RequireEquipmentAuthorization && ctx.EquipmentId is { } equipmentId)
        {
            var auths = profile.EquipmentAuthorizations.Where(a => a.EquipmentId == equipmentId).ToList();
            bool OperationMatches(EligibilityEquipmentAuthorizationFact a) =>
                string.IsNullOrWhiteSpace(ctx.RequiredOperation)
                || string.Equals(a.Operation, ctx.RequiredOperation, StringComparison.OrdinalIgnoreCase)
                || string.Equals(a.Operation, "*", StringComparison.Ordinal)
                || string.Equals(a.Operation, "Any", StringComparison.OrdinalIgnoreCase);
            var valid = auths.FirstOrDefault(a =>
                string.Equals(a.Status, "Active", StringComparison.OrdinalIgnoreCase)
                && OperationMatches(a)
                && (a.ValidUntilUtc is null || a.ValidUntilUtc.Value > endAt));
            if (valid is not null)
            {
                satisfied.Add($"Equipment authorization {equipmentId:N}");
            }
            else
            {
                var anyExpired = auths.Any(a => string.Equals(a.Status, "Active", StringComparison.OrdinalIgnoreCase)
                    && a.ValidUntilUtc is not null && a.ValidUntilUtc.Value <= endAt);
                var anySuspended = auths.Any(a => string.Equals(a.Status, "Suspended", StringComparison.OrdinalIgnoreCase));
                var anyRevoked = auths.Any(a => string.Equals(a.Status, "Revoked", StringComparison.OrdinalIgnoreCase));
                var code = anyExpired ? "equipment-qualification-expired"
                    : anySuspended ? "equipment-qualification-suspended"
                    : anyRevoked ? "equipment-qualification-revoked"
                    : "equipment-qualification-missing";
                var kind = anyExpired ? EligibilityReasonKinds.Expired
                    : anySuspended ? EligibilityReasonKinds.Suspended
                    : anyRevoked ? EligibilityReasonKinds.Revoked
                    : EligibilityReasonKinds.MissingEquipmentQualification;
                reasons.Add(new EligibilityReason(code, kind,
                    "A valid equipment-specific authorization is required for the selected equipment.",
                    ResourceId: equipmentId,
                    RequirementId: req.RequirementId == Guid.Empty ? null : req.RequirementId));
                if (anyExpired) expired.Add($"Equipment {equipmentId:N}");
                missing.Add($"Equipment {equipmentId:N}");
            }
        }

        // Work center association (assignment is explicit and never inferred from skills)
        if (req.RequireWorkcenterAssignment)
        {
            var requiredCell = req.WorkcellId ?? ctx.WorkcellId;
            if (requiredCell is { } cellId)
            {
                if (profile.WorkcellIds.Contains(cellId))
                    satisfied.Add($"Workcenter assignment {cellId:N}");
                else
                {
                    reasons.Add(new EligibilityReason("workcenter-not-qualified", EligibilityReasonKinds.WorkcenterNotAssigned,
                        "Technician is not actively assigned to the required work center.",
                        ResourceId: cellId,
                        RequirementId: req.RequirementId == Guid.Empty ? null : req.RequirementId));
                    missing.Add($"Workcenter {cellId:N}");
                }
            }
        }
    }

    private sealed record SkillResult(
        bool Passed, bool Conditional, string Label, Guid SkillId, EligibilityReason? Reason = null,
        string? Restrictions = null);

    private static SkillResult EvaluateSkill(
        TechnicianEligibilityProfile profile, QualificationRequirementModel req,
        RequirementSkillModel sr, DateTimeOffset startAt, DateTimeOffset endAt)
    {
        var reqId = req.RequirementId == Guid.Empty ? (Guid?)null : req.RequirementId;
        EligibilityReason Fail(string code, string kind, string message, Guid skillId) =>
            new(code, kind, message, SkillId: skillId, RequirementId: reqId);
        var ids = new HashSet<Guid> { sr.SkillId };
        if (sr.EquivalentSkillIds is not null)
            foreach (var eq in sr.EquivalentSkillIds) ids.Add(eq);
        var minLevel = Math.Max(sr.MinLevelOrdinal, req.MinLevelOrdinal ?? 1);
        if (minLevel < 1) minLevel = 1;
        var candidates = profile.Skills.Where(s => ids.Contains(s.SkillId)).ToList();
        // Prefer the requested skill, then explicit equivalents deterministically.
        candidates = candidates.OrderBy(s => s.SkillId == sr.SkillId ? 0 : 1)
            .ThenBy(s => s.SkillId).ToList();
        var verified = candidates.Where(s => CompetencyStatuses.IsVerifiedState(s.Status)).ToList();
        var valid = verified.FirstOrDefault(s =>
            (s.EffectiveFromUtc is null || s.EffectiveFromUtc.Value <= startAt)
            && (s.ExpiresAtUtc is null || s.ExpiresAtUtc.Value > endAt)
            && (s.VerifiedLevelOrdinal ?? 0) >= minLevel);
        if (valid is not null)
        {
            var hasRestriction = !string.IsNullOrWhiteSpace(valid.Restrictions);
            var conditional = valid.Status == CompetencyStatuses.ConditionallyQualified || hasRestriction;
            return new SkillResult(true, conditional, $"Skill {valid.SkillId:N} verified at level {valid.VerifiedLevelOrdinal ?? 1}",
                valid.SkillId, Restrictions: valid.Restrictions);
        }
        if (verified.Count > 0)
        {
            var expiredOne = verified.FirstOrDefault(s =>
                s.Status == CompetencyStatuses.Expired
                || (s.ExpiresAtUtc is not null && s.ExpiresAtUtc.Value <= endAt));
            if (expiredOne is not null)
                return new SkillResult(false, false, $"Skill {expiredOne.SkillId:N}", sr.SkillId,
                    Fail("qualification-expired", EligibilityReasonKinds.Expired,
                        $"Verified competency for skill {expiredOne.SkillId:N} has expired.", expiredOne.SkillId));
            var future = verified.FirstOrDefault(s => s.EffectiveFromUtc is not null && s.EffectiveFromUtc.Value > startAt);
            if (future is not null)
                return new SkillResult(false, false, $"Skill {future.SkillId:N}", sr.SkillId,
                    Fail("qualification-not-yet-effective", EligibilityReasonKinds.NotYetEffective,
                        $"Verified competency for skill {future.SkillId:N} is not yet effective.", future.SkillId));
            var best = verified.Max(s => s.VerifiedLevelOrdinal ?? 0);
            return new SkillResult(false, false, $"Skill {sr.SkillId:N}", sr.SkillId,
                Fail("insufficient-proficiency", EligibilityReasonKinds.InsufficientProficiency,
                    $"Verified proficiency for skill {sr.SkillId:N} is level {best}; requirement needs level {minLevel}.", sr.SkillId));
        }
        var revoked = candidates.FirstOrDefault(s => s.Status == CompetencyStatuses.Revoked);
        if (revoked is not null)
            return new SkillResult(false, false, $"Skill {sr.SkillId:N}", sr.SkillId,
                Fail("qualification-revoked", EligibilityReasonKinds.Revoked,
                    $"Competency for skill {sr.SkillId:N} was revoked.", sr.SkillId));
        var suspended = candidates.FirstOrDefault(s => s.Status == CompetencyStatuses.Suspended);
        if (suspended is not null)
            return new SkillResult(false, false, $"Skill {sr.SkillId:N}", sr.SkillId,
                Fail("qualification-suspended", EligibilityReasonKinds.Suspended,
                    $"Competency for skill {sr.SkillId:N} is suspended.", sr.SkillId));
        var rejected = candidates.FirstOrDefault(s => s.Status == CompetencyStatuses.Rejected);
        if (rejected is not null)
            return new SkillResult(false, false, $"Skill {sr.SkillId:N}", sr.SkillId,
                Fail("qualification-rejected", EligibilityReasonKinds.AwaitingVerification,
                    $"Skill {sr.SkillId:N} assessment was rejected; reassessment is required.", sr.SkillId));
        var pending = candidates.FirstOrDefault(s => CompetencyStatuses.IsPending(s.Status)
            || s.Status == CompetencyStatuses.LegacyUnverified);
        if (pending is not null)
            return new SkillResult(false, false, $"Skill {sr.SkillId:N}", sr.SkillId,
                Fail("qualification-awaiting-verification", EligibilityReasonKinds.AwaitingVerification,
                    $"Skill {sr.SkillId:N} is {pending.Status}; verification is not complete.", sr.SkillId));
        return new SkillResult(false, false, $"Skill {sr.SkillId:N}", sr.SkillId,
            Fail("qualification-missing", EligibilityReasonKinds.Missing,
                $"Required skill {sr.SkillId:N} is not held by this technician.", sr.SkillId));
    }

    private static int FailurePriority(SkillResult r) => r.Reason?.Kind switch
    {
        EligibilityReasonKinds.InsufficientProficiency => 0,
        EligibilityReasonKinds.Expired => 1,
        EligibilityReasonKinds.Suspended or EligibilityReasonKinds.Revoked => 2,
        EligibilityReasonKinds.AwaitingVerification or EligibilityReasonKinds.NotYetEffective => 3,
        _ => 4
    };

    private static EligibilityEvaluation Build(
        TechnicianEligibilityProfile profile, string decision, string summary,
        List<EligibilityReason> reasons, List<string> satisfied, List<string> missing,
        List<string> expired, List<string> restricted, List<Guid> applied, DateTimeOffset atUtc) =>
        new(profile.MembershipId, decision, summary, reasons, satisfied, missing, expired, restricted,
            applied, ProfileVersionHash(profile), atUtc);
}
