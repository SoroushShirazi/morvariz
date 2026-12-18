// Batch91: human-reviewed assessments, explicit equipment authorizations,
// revision-specific acknowledgments, explicit requirements, read-only
// eligibility and team views. No auto-certification anywhere.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Equipment.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Knowledge.Ports;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

public sealed record AssessmentDetails(
    Guid AssessmentId, Guid MembershipId, Guid? SkillId, string Kind, string Result,
    Guid AssessorMembershipId, DateTimeOffset? DecidedAtUtc);

public sealed class AssessmentService(
    IAssessmentStore assessments,
    ISkillStore skills,
    IMembershipStore memberships,
    ISkillEvidenceStore evidence,
    Notifications.NotificationService notifications,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static string? BlankToNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    public async Task<Result<IReadOnlyList<AssessmentDetails>>> ListForMemberAsync(
        MembershipContext ctx, Guid membershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<AssessmentDetails>>.Fail(Errors.Forbidden());
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<AssessmentDetails>>.Fail(Errors.NotFound("member", membershipId.ToString()));
        var rows = await assessments.ListForMemberAsync(ctx.OrgId, membershipId, 100, ct);
        return Result<IReadOnlyList<AssessmentDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<IReadOnlyList<AssessmentDetails>>> ListAsync(
        MembershipContext ctx, bool pendingOnly, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<AssessmentDetails>>.Fail(Errors.Forbidden());
        var rows = await assessments.ListForOrgAsync(ctx.OrgId, pendingOnly, 200, ct);
        return Result<IReadOnlyList<AssessmentDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<AssessmentDetails>> CreateAsync(
        MembershipContext ctx, Guid membershipId, Guid? skillId, string kind, Guid assessorMembershipId,
        Guid? courseId, Guid? enrollmentId, Guid? procedureDocId, int? procedureRevision,
        Guid? equipmentId, string? evidenceText, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<AssessmentDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<AssessmentDetails>.Fail(writable.Error);
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId)
            return Result<AssessmentDetails>.Fail(Errors.NotFound("member", membershipId.ToString()));
        if (skillId.HasValue)
        {
            var skill = await skills.GetAsync(skillId.Value, ct);
            if (skill is null || skill.OrgId != ctx.OrgId)
                return Result<AssessmentDetails>.Fail(Errors.NotFound("skill", skillId.Value.ToString()));
        }
        kind = (kind ?? string.Empty).Trim();
        if (!AssessmentKind.IsSupported(kind))
            return Result<AssessmentDetails>.Fail(Errors.Validation("Unknown assessment kind."));
        var assessor = await memberships.GetAsync(assessorMembershipId, ct);
        if (assessor is null || assessor.OrgId != ctx.OrgId)
            return Result<AssessmentDetails>.Fail(Errors.NotFound("assessor", assessorMembershipId.ToString()));
        if (assessorMembershipId == membershipId)
            return Result<AssessmentDetails>.Fail(Errors.Validation("Self-assessment decisions are not allowed."));
        evidenceText = BlankToNull(evidenceText);
        if (evidenceText is not null && evidenceText.Length > 2000)
            return Result<AssessmentDetails>.Fail(Errors.Validation("Evidence is limited to 2000 characters."));
        var row = new Assessment
        {
            AssessmentId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            MembershipId = membershipId,
            SkillId = skillId,
            CourseId = courseId,
            EnrollmentId = enrollmentId,
            ProcedureDocId = procedureDocId,
            ProcedureRevision = procedureRevision,
            EquipmentId = equipmentId,
            Kind = kind,
            AssessorMembershipId = assessorMembershipId,
            Result = AssessmentResult.Pending,
            Evidence = evidenceText,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await assessments.AddAsync(row, ct);
        _ = await notifications.CreateAsync(ctx.OrgId, member.UserId,
            Notifications.NotificationEvents.AssessmentAssigned, "workforce",
            "assessment", row.AssessmentId, null, ctx.MembershipId, ct,
            dedupeKey: $"{Notifications.NotificationEvents.AssessmentAssigned}:assessment:{row.AssessmentId:N}:{member.UserId:N}");
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<AssessmentDetails>.Fail(Errors.Conflict("Assessment changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "workforce.assessment.created",
            "member", membershipId.ToString(), "success", detail: kind, ct: ct);
        return Result<AssessmentDetails>.Ok(ToDetails(row));
    }

    /// <summary>Human decision only. A Pass on a skill-linked assessment records a
    /// Verified provenance event and upserts the live MemberSkill grant; a Fail
    /// records provenance but never grants.</summary>
    public async Task<Result<AssessmentDetails>> DecideAsync(
        MembershipContext ctx, Guid assessmentId, string result, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<AssessmentDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<AssessmentDetails>.Fail(writable.Error);
        var row = await assessments.GetAsync(assessmentId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<AssessmentDetails>.Fail(Errors.NotFound("assessment", assessmentId.ToString()));
        // Same human-integrity guard as creation: a member cannot decide their
        // own assessment, and only the assigned assessor may record a decision.
        if (row.MembershipId == ctx.MembershipId)
            return Result<AssessmentDetails>.Fail(Errors.Forbidden("Self-assessment decisions are not allowed."));
        if (row.AssessorMembershipId != ctx.MembershipId)
            return Result<AssessmentDetails>.Fail(Errors.Forbidden("Only the assigned assessor can decide this assessment."));
        result = (result ?? string.Empty).Trim();
        if (result is not AssessmentResult.Pass and not AssessmentResult.Fail)
            return Result<AssessmentDetails>.Fail(Errors.Validation("Decision must be Pass or Fail."));
        if (row.Result != AssessmentResult.Pending)
            return Result<AssessmentDetails>.Fail(Errors.Conflict("This assessment is already decided."));
        row.Result = result;
        row.DecidedAtUtc = clock.UtcNow;
        row.UpdatedAtUtc = clock.UtcNow;
        await assessments.UpdateAsync(row, ct);
        await evidence.AddAsync(new SkillEvidence
        {
            EvidenceId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            MembershipId = row.MembershipId,
            SkillId = row.SkillId ?? Guid.Empty,
            Kind = result == AssessmentResult.Pass ? SkillEvidenceKind.Verified : SkillEvidenceKind.EvidenceSubmitted,
            Detail = $"Assessment {row.AssessmentId:N} {result}",
            ActorMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        if (result == AssessmentResult.Pass && row.SkillId.HasValue)
        {
            var existing = await skills.ListMemberSkillsAsync(ctx.OrgId, row.MembershipId, ct);
            if (!existing.Any(g => g.SkillId == row.SkillId.Value))
                await skills.AddMemberSkillAsync(new Domain.Identity.MemberSkill
                {
                    MembershipId = row.MembershipId,
                    OrgId = ctx.OrgId,
                    SkillId = row.SkillId.Value,
                    GrantedAtUtc = clock.UtcNow,
                    // Legacy academy assessment: human Pass with provenance, but
                    // no configured proficiency level/expiry. Module 06 keeps the
                    // source explicit so migration review can distinguish it.
                    Status = CompetencyStatuses.Verified,
                    VerificationSource = CompetencyVerificationSources.LegacyAssessment,
                    VerifiedLevelOrdinal = 1,
                    AssessorMembershipId = row.AssessorMembershipId,
                    AssessedAtUtc = clock.UtcNow,
                    EffectiveFromUtc = clock.UtcNow,
                    UpdatedAtUtc = clock.UtcNow
                }, ct);
        }
        var decidedMember = await memberships.GetAsync(row.MembershipId, ct);
        if (decidedMember is not null)
            _ = await notifications.CreateAsync(ctx.OrgId, decidedMember.UserId,
                Notifications.NotificationEvents.AssessmentDecided, "workforce",
                "assessment", row.AssessmentId, null, ctx.MembershipId, ct,
                dedupeKey: $"{Notifications.NotificationEvents.AssessmentDecided}:assessment:{row.AssessmentId:N}:{decidedMember.UserId:N}");
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<AssessmentDetails>.Fail(Errors.Conflict("Assessment changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "workforce.assessment.decided",
            "member", row.MembershipId.ToString(), "success", detail: result, ct: ct);
        return Result<AssessmentDetails>.Ok(ToDetails(row));
    }

    private static AssessmentDetails ToDetails(Assessment r) => new(
        r.AssessmentId, r.MembershipId, r.SkillId, r.Kind, r.Result, r.AssessorMembershipId, r.DecidedAtUtc);
}

public sealed record EquipmentAuthorizationDetails(
    Guid AuthorizationId, Guid MembershipId, Guid EquipmentId, string Operation,
    string Status, Guid DecidedByMembershipId, DateTimeOffset? ValidUntilUtc);

public sealed class EquipmentAuthorizationService(
    IEquipmentAuthorizationStore authorizations,
    IEquipmentStore equipment,
    IMembershipStore memberships,
    Notifications.NotificationService notifications,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static string? BlankToNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    public async Task<Result<IReadOnlyList<EquipmentAuthorizationDetails>>> ListForMemberAsync(
        MembershipContext ctx, Guid membershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<EquipmentAuthorizationDetails>>.Fail(Errors.Forbidden());
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<EquipmentAuthorizationDetails>>.Fail(Errors.NotFound("member", membershipId.ToString()));
        var rows = await authorizations.ListForMemberAsync(ctx.OrgId, membershipId, 100, ct);
        return Result<IReadOnlyList<EquipmentAuthorizationDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<EquipmentAuthorizationDetails>> AuthorizeAsync(
        MembershipContext ctx, Guid membershipId, Guid equipmentId, string operation,
        string? scope, string? evidence, DateTimeOffset? validUntilUtc, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<EquipmentAuthorizationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<EquipmentAuthorizationDetails>.Fail(writable.Error);
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId)
            return Result<EquipmentAuthorizationDetails>.Fail(Errors.NotFound("member", membershipId.ToString()));
        var eq = await equipment.GetAsync(equipmentId, ct);
        if (eq is null || eq.OrgId != ctx.OrgId)
            return Result<EquipmentAuthorizationDetails>.Fail(Errors.NotFound("equipment", equipmentId.ToString()));
        operation = (operation ?? string.Empty).Trim();
        if (operation.Length is < 3 or > 100)
            return Result<EquipmentAuthorizationDetails>.Fail(Errors.Validation("Operation is required (3-100 characters)."));
        scope = BlankToNull(scope);
        if (scope is not null && scope.Length > 200)
            return Result<EquipmentAuthorizationDetails>.Fail(Errors.Validation("Scope is limited to 200 characters."));
        evidence = BlankToNull(evidence);
        if (evidence is null)
            return Result<EquipmentAuthorizationDetails>.Fail(Errors.Validation("Evidence is required for authorization."));
        if (evidence.Length > 1000)
            return Result<EquipmentAuthorizationDetails>.Fail(Errors.Validation("Evidence is limited to 1000 characters."));
        var row = new EquipmentAuthorization
        {
            AuthorizationId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            MembershipId = membershipId,
            EquipmentId = equipmentId,
            Operation = operation,
            Scope = scope,
            Evidence = evidence,
            Status = AuthorizationStatus.Active,
            DecidedByMembershipId = ctx.MembershipId,
            DecidedAtUtc = clock.UtcNow,
            ValidUntilUtc = validUntilUtc,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await authorizations.AddAsync(row, ct);
        _ = await notifications.CreateAsync(ctx.OrgId, member.UserId,
            Notifications.NotificationEvents.AuthorizationDecided, "workforce",
            "equipment", equipmentId, null, ctx.MembershipId, ct,
            dedupeKey: $"{Notifications.NotificationEvents.AuthorizationDecided}:equipment:{row.AuthorizationId:N}:{member.UserId:N}");
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<EquipmentAuthorizationDetails>.Fail(Errors.Conflict("Authorization changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "workforce.equipment.authorized",
            "equipment", equipmentId.ToString(), "success", detail: operation, ct: ct);
        return Result<EquipmentAuthorizationDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<EquipmentAuthorizationDetails>> SetStatusAsync(
        MembershipContext ctx, Guid authorizationId, string status, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<EquipmentAuthorizationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<EquipmentAuthorizationDetails>.Fail(writable.Error);
        var row = await authorizations.GetAsync(authorizationId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<EquipmentAuthorizationDetails>.Fail(Errors.NotFound("authorization", authorizationId.ToString()));
        status = (status ?? string.Empty).Trim();
        if (!AuthorizationStatus.All.Contains(status, StringComparer.Ordinal))
            return Result<EquipmentAuthorizationDetails>.Fail(Errors.Validation("Unknown authorization status."));
        row.Status = status;
        row.DecidedByMembershipId = ctx.MembershipId;
        row.DecidedAtUtc = clock.UtcNow;
        row.UpdatedAtUtc = clock.UtcNow;
        await authorizations.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<EquipmentAuthorizationDetails>.Fail(Errors.Conflict("Authorization changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "workforce.equipment.status",
            "equipment", row.EquipmentId.ToString(), "success", detail: status, ct: ct);
        return Result<EquipmentAuthorizationDetails>.Ok(ToDetails(row));
    }

    private static EquipmentAuthorizationDetails ToDetails(EquipmentAuthorization r) => new(
        r.AuthorizationId, r.MembershipId, r.EquipmentId, r.Operation, r.Status, r.DecidedByMembershipId, r.ValidUntilUtc);
}

public sealed record AcknowledgmentDetails(Guid DocId, int RevisionNumber, bool Required, DateTimeOffset CreatedAtUtc);

public sealed class ProcedureAcknowledgmentService(
    IProcedureAcknowledgmentStore acks,
    ITechDocStore docs,
    IMembershipStore memberships,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    public async Task<Result<IReadOnlyList<AcknowledgmentDetails>>> ListForMemberAsync(
        MembershipContext ctx, Guid membershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<AcknowledgmentDetails>>.Fail(Errors.Forbidden());
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<AcknowledgmentDetails>>.Fail(Errors.NotFound("member", membershipId.ToString()));
        var rows = await acks.ListForMemberAsync(ctx.OrgId, membershipId, 200, ct);
        return Result<IReadOnlyList<AcknowledgmentDetails>>.Ok(rows.Select(r =>
            new AcknowledgmentDetails(r.DocId, r.RevisionNumber, r.Required, r.CreatedAtUtc)).ToList());
    }

    public async Task<Result<AcknowledgmentDetails>> AcknowledgeAsync(
        MembershipContext ctx, Guid membershipId, Guid docId, int revisionNumber, bool required,
        CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<AcknowledgmentDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<AcknowledgmentDetails>.Fail(writable.Error);
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId)
            return Result<AcknowledgmentDetails>.Fail(Errors.NotFound("member", membershipId.ToString()));
        if (ctx.MembershipId != membershipId && !ctx.Has("users.manage"))
            return Result<AcknowledgmentDetails>.Fail(Errors.Forbidden("Members acknowledge their own procedures unless managing."));
        var doc = await docs.GetAsync(docId, ct);
        if (doc is null || doc.OrgId != ctx.OrgId)
            return Result<AcknowledgmentDetails>.Fail(Errors.NotFound("procedure", docId.ToString()));
        if (revisionNumber <= 0)
            return Result<AcknowledgmentDetails>.Fail(Errors.Validation("Revision number must be positive."));
        if (await acks.FindAsync(ctx.OrgId, membershipId, docId, revisionNumber, ct) is not null)
            return Result<AcknowledgmentDetails>.Fail(Errors.Conflict("This revision is already acknowledged."));
        var row = new ProcedureAcknowledgment
        {
            AckId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            MembershipId = membershipId,
            DocId = docId,
            RevisionNumber = revisionNumber,
            Required = required,
            CreatedAtUtc = clock.UtcNow
        };
        await acks.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<AcknowledgmentDetails>.Fail(Errors.Conflict("Acknowledgment changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "workforce.procedure.acknowledged",
            "procedure", docId.ToString(), "success", detail: revisionNumber.ToString(), ct: ct);
        return Result<AcknowledgmentDetails>.Ok(new AcknowledgmentDetails(docId, revisionNumber, required, row.CreatedAtUtc));
    }

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }
}

public sealed record RequirementDetails(
    Guid RequirementId, Guid? SkillId, Guid? ProcedureDocId, Guid? EquipmentId, Guid? CourseId,
    string Source, bool IsMandatory, string Reason, bool IsActive);

public sealed class TrainingRequirementService(
    ITrainingRequirementStore requirements,
    ISkillStore skills,
    ITechDocStore docs,
    IEquipmentStore equipment,
    ITrainingCourseStore courses,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static string? BlankToNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    public async Task<Result<IReadOnlyList<RequirementDetails>>> ListActiveAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<RequirementDetails>>.Fail(Errors.Forbidden());
        var rows = await requirements.ListActiveAsync(ctx.OrgId, 100, ct);
        return Result<IReadOnlyList<RequirementDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<RequirementDetails>> CreateAsync(
        MembershipContext ctx, Guid? skillId, Guid? procedureDocId, Guid? equipmentId, Guid? courseId,
        string source, bool isMandatory, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<RequirementDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<RequirementDetails>.Fail(writable.Error);
        source = (source ?? string.Empty).Trim();
        if (!RequirementSource.IsSupported(source))
            return Result<RequirementDetails>.Fail(Errors.Validation("Unknown requirement source."));
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000)
            return Result<RequirementDetails>.Fail(Errors.Validation("Reason is required (3-1000 characters)."));
        if (skillId is null && procedureDocId is null && equipmentId is null)
            return Result<RequirementDetails>.Fail(Errors.Validation("A requirement needs a skill, procedure, or equipment target."));
        if (skillId.HasValue)
        {
            var skill = await skills.GetAsync(skillId.Value, ct);
            if (skill is null || skill.OrgId != ctx.OrgId)
                return Result<RequirementDetails>.Fail(Errors.NotFound("skill", skillId.Value.ToString()));
        }
        if (procedureDocId.HasValue)
        {
            var doc = await docs.GetAsync(procedureDocId.Value, ct);
            if (doc is null || doc.OrgId != ctx.OrgId)
                return Result<RequirementDetails>.Fail(Errors.NotFound("procedure", procedureDocId.Value.ToString()));
        }
        if (equipmentId.HasValue)
        {
            var eq = await equipment.GetAsync(equipmentId.Value, ct);
            if (eq is null || eq.OrgId != ctx.OrgId)
                return Result<RequirementDetails>.Fail(Errors.NotFound("equipment", equipmentId.Value.ToString()));
        }
        if (courseId.HasValue)
        {
            var course = await courses.GetAsync(courseId.Value, ct);
            if (course is null || course.OrgId != ctx.OrgId)
                return Result<RequirementDetails>.Fail(Errors.NotFound("course", courseId.Value.ToString()));
        }
        _ = BlankToNull(null);
        var row = new TrainingRequirement
        {
            RequirementId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            SkillId = skillId,
            ProcedureDocId = procedureDocId,
            EquipmentId = equipmentId,
            CourseId = courseId,
            Source = source,
            IsMandatory = isMandatory,
            Reason = reason,
            OwnerMembershipId = ctx.MembershipId,
            IsActive = true,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await requirements.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<RequirementDetails>.Fail(Errors.Conflict("Requirement changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "workforce.requirement.created",
            "requirement", row.RequirementId.ToString(), "success", detail: source, ct: ct);
        return Result<RequirementDetails>.Ok(ToDetails(row));
    }

    private static RequirementDetails ToDetails(TrainingRequirement r) => new(
        r.RequirementId, r.SkillId, r.ProcedureDocId, r.EquipmentId, r.CourseId,
        r.Source, r.IsMandatory, r.Reason, r.IsActive);
}

public sealed record EligibilityReport(
    Guid MembershipId, bool HasRequiredSkill, IReadOnlyList<string> MissingMandatory,
    IReadOnlyList<string> Suggested, string Note);

public sealed class AssignmentEligibilityService(
    IMembershipStore memberships,
    ISkillStore skills,
    IEquipmentAuthorizationStore authorizations,
    IProcedureAcknowledgmentStore acks,
    ITrainingRequirementStore requirements,
    IProductionTaskStore tasks)
{
    public async Task<Result<EligibilityReport>> CheckTaskAsync(
        MembershipContext ctx, Guid taskId, Guid membershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<EligibilityReport>.Fail(Errors.Forbidden());
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId)
            return Result<EligibilityReport>.Fail(Errors.NotFound("member", membershipId.ToString()));
        var task = await tasks.GetAsync(taskId, ct);
        if (task is null || task.OrgId != ctx.OrgId)
            return Result<EligibilityReport>.Fail(Errors.NotFound("task", taskId.ToString()));
        var missing = new List<string>();
        var suggested = new List<string>();
        var hasSkill = true;
        if (task.RequiredSkillId.HasValue)
        {
            var held = await skills.ListMemberSkillsAsync(ctx.OrgId, membershipId, ct);
            hasSkill = held.Any(g => g.SkillId == task.RequiredSkillId.Value);
            if (!hasSkill)
            {
                var skill = await skills.GetAsync(task.RequiredSkillId.Value, ct);
                missing.Add($"Required skill missing: {skill?.Name ?? task.RequiredSkillId.ToString()}");
            }
        }
        foreach (var req in await requirements.ListActiveAsync(ctx.OrgId, 100, ct))
        {
            if (req.EquipmentId.HasValue)
            {
                var auths = await authorizations.ListForMemberAsync(ctx.OrgId, membershipId, 100, ct);
                if (!auths.Any(a => a.EquipmentId == req.EquipmentId.Value && a.Status == AuthorizationStatus.Active))
                    (req.IsMandatory ? missing : suggested).Add(
                        $"Equipment authorization missing: {req.EquipmentId.Value:N}");
            }
            if (req.ProcedureDocId.HasValue)
            {
                var list = await acks.ListForMemberAsync(ctx.OrgId, membershipId, 200, ct);
                if (!list.Any(a => a.DocId == req.ProcedureDocId.Value))
                    (req.IsMandatory ? missing : suggested).Add(
                        $"Procedure acknowledgment missing: {req.ProcedureDocId.Value:N}");
            }
        }
        return Result<EligibilityReport>.Ok(new EligibilityReport(membershipId, hasSkill, missing, suggested,
            "Read-only eligibility. Only the task RequiredSkillId gate blocks writes (server-enforced); equipment/procedure rows are advisory unless a mandatory requirement and its guard exist."));
    }
}

public sealed record TeamMemberCapability(
    Guid MembershipId, string DisplayName, Guid? BranchId, int VerifiedSkills, int ActiveAuthorizations,
    int PendingAssessments, int MissingAcks);

public sealed class TeamCapabilityService(
    IMembershipStore memberships,
    ISkillStore skills,
    IEquipmentAuthorizationStore authorizations,
    IAssessmentStore assessments,
    IProcedureAcknowledgmentStore acks,
    ITrainingRequirementStore requirements,
    IUserAccounts users)
{
    public async Task<Result<IReadOnlyList<TeamMemberCapability>>> GetTeamAsync(
        MembershipContext ctx, Guid? branchId, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<TeamMemberCapability>>.Fail(Errors.Forbidden());
        var filterError = Enterprise.BranchScope.ResolveBranchFilter(ctx, branchId, out var effectiveBranch);
        if (filterError is not null) return Result<IReadOnlyList<TeamMemberCapability>>.Fail(filterError);
        var members = (await memberships.ListByOrgAsync(ctx.OrgId, ct))
            .Where(m => m.Status == Domain.Identity.MembershipStatus.Active)
            .Where(m => !effectiveBranch.HasValue || m.BranchId == effectiveBranch.Value)
            .Take(50).ToList();
        var reqs = await requirements.ListActiveAsync(ctx.OrgId, 100, ct);
        var out_ = new List<TeamMemberCapability>();
        foreach (var m in members)
        {
            var verified = (await skills.ListMemberSkillsAsync(ctx.OrgId, m.MembershipId, ct)).Count;
            var auths = (await authorizations.ListForMemberAsync(ctx.OrgId, m.MembershipId, 100, ct))
                .Count(a => a.Status == AuthorizationStatus.Active);
            var pending = (await assessments.ListForMemberAsync(ctx.OrgId, m.MembershipId, 100, ct))
                .Count(a => a.Result == AssessmentResult.Pending);
            var acked = await acks.ListForMemberAsync(ctx.OrgId, m.MembershipId, 200, ct);
            var missing = reqs.Count(r => r.IsActive && r.IsMandatory && r.ProcedureDocId.HasValue
                && !acked.Any(a => a.DocId == r.ProcedureDocId.Value));
            var account = await users.FindByIdAsync(m.UserId, ct);
            out_.Add(new TeamMemberCapability(m.MembershipId,
                account?.UserName ?? account?.Email ?? m.UserId.ToString("N")[..8],
                m.BranchId, verified, auths, pending, missing));
        }
        return Result<IReadOnlyList<TeamMemberCapability>>.Ok(out_);
    }
}
