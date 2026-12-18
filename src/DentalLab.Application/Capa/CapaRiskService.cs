// Module 08: explainable, versioned risk assessments. Initial, post-containment,
// residual and final risk are separate approved records; the model version and
// exact configured inputs are preserved on every assessment.

using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Capa.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Domain.Capa;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Capa;

public sealed class CapaRiskService(
    ICapaStore store,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    NotificationService notifications,
    IOutboxWriter outbox,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<IReadOnlyList<CapaRiskAssessmentView>>> ListAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaRiskAssessmentView>>.Fail(Errors.Forbidden());
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<IReadOnlyList<CapaRiskAssessmentView>>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<IReadOnlyList<CapaRiskAssessmentView>>.Fail(branchDenied);
        var rows = await store.ListRiskAssessmentsAsync(ctx.OrgId, capaId, ct);
        return Result<IReadOnlyList<CapaRiskAssessmentView>>.Ok(await ToViewsAsync(ctx.OrgId, rows, ct));
    }

    public async Task<Result<CapaRiskAssessmentView>> GetAsync(
        MembershipContext ctx, Guid assessmentId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<CapaRiskAssessmentView>.Fail(Errors.Forbidden());
        var row = await store.GetRiskAssessmentAsync(ctx.OrgId, assessmentId, ct);
        if (row is null) return Result<CapaRiskAssessmentView>.Fail(Errors.NotFound("capa-risk-assessment", assessmentId.ToString()));
        var ownerCapa = await store.GetCapaAsync(ctx.OrgId, row.CapaId, ct);
        var branchDenied = ownerCapa is null ? Errors.NotFound("capa", row.CapaId.ToString()) : CapaSupport.BranchDenial(ctx, ownerCapa);
        if (branchDenied is not null) return Result<CapaRiskAssessmentView>.Fail(branchDenied);
        return Result<CapaRiskAssessmentView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaRiskAssessmentView>> CreateAsync(
        MembershipContext ctx, Guid capaId, CapaRiskAssessmentInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaRiskAssessmentView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaRiskAssessmentView>.Fail(writable.Error);
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<CapaRiskAssessmentView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<CapaRiskAssessmentView>.Fail(branchDenied);
        if (!CapaStatuses.IsOpen(capa.Status)) return Result<CapaRiskAssessmentView>.Fail(Errors.Conflict("Closed CAPAs cannot gain risk assessments."));
        var kind = CapaRiskAssessmentKinds.All.FirstOrDefault(k => string.Equals(k, input.Kind?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (kind is null) return Result<CapaRiskAssessmentView>.Fail(Errors.Validation("Risk assessment kind must be Initial, AfterContainment, Residual or Final."));
        CapaRiskModel? model = null;
        if (input.RiskModelId.HasValue) model = await store.GetRiskModelAsync(ctx.OrgId, input.RiskModelId.Value, ct);
        else
        {
            var active = await store.ListRiskModelsAsync(ctx.OrgId, true, ct);
            model = active.OrderByDescending(m => m.ApprovedAtUtc).FirstOrDefault();
        }
        if (model is null) return Result<CapaRiskAssessmentView>.Fail(Errors.Validation("No risk model is available; configure and approve a risk model first."));
        if (!model.IsActive || !model.ApprovedAtUtc.HasValue)
            return Result<CapaRiskAssessmentView>.Fail(Errors.Validation("Only an approved active risk model version can be used."));
        var config = CapaSupport.Deserialize<CapaRiskModelConfigurationView>(model.ConfigurationJson);
        if (config is null) return Result<CapaRiskAssessmentView>.Fail(Errors.Validation("Risk model configuration is malformed."));
        var eval = CapaRiskEngine.Evaluate(model.Method, config, input.Inputs ?? new Dictionary<string, string>());
        if (!eval.Valid) return Result<CapaRiskAssessmentView>.Fail(Errors.Validation(eval.ErrorMessage ?? "Risk inputs are invalid."));
        var rationale = CapaSupport.Trim(input.Rationale);
        if (rationale.Length is < 5 or > 2000) return Result<CapaRiskAssessmentView>.Fail(Errors.Validation("Risk assessment rationale is required (5-2000 characters)."));
        var evidenceIds = (input.EvidenceIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        var evidenceError = await ValidateEvidenceAsync(ctx.OrgId, capaId, evidenceIds, ct);
        if (evidenceError is not null) return Result<CapaRiskAssessmentView>.Fail(evidenceError);
        var inputsJson = CapaSupport.Serialize(input.Inputs ?? new Dictionary<string, string>());
        var now = clock.UtcNow;
        var row = new CapaRiskAssessment
        {
            AssessmentId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = capaId, RiskModelId = model.RiskModelId,
            ModelVersion = model.Version, Kind = kind, InputsJson = inputsJson, Score = eval.Score,
            Category = eval.Category, Rationale = rationale, EvidenceIdsJson = CapaSupport.SerializeGuidList(evidenceIds),
            AssessorMembershipId = ctx.MembershipId, AssessedAtUtc = now, Status = CapaRiskAssessmentStatuses.Draft
        };
        await store.AddRiskAssessmentAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.risk-assessment.created", "capa", capaId,
            $"assessment={row.AssessmentId};kind={kind};model={model.Code}:v{model.Version};score={eval.Score};category={row.Category}", ct);
        return Result<CapaRiskAssessmentView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaRiskAssessmentView>> UpdateDraftAsync(
        MembershipContext ctx, Guid assessmentId, CapaRiskAssessmentInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaRiskAssessmentView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaRiskAssessmentView>.Fail(writable.Error);
        var row = await store.GetRiskAssessmentAsync(ctx.OrgId, assessmentId, ct);
        if (row is null) return Result<CapaRiskAssessmentView>.Fail(Errors.NotFound("capa-risk-assessment", assessmentId.ToString()));
        var ownerCapa = await store.GetCapaAsync(ctx.OrgId, row.CapaId, ct);
        var branchDenied = ownerCapa is null ? Errors.NotFound("capa", row.CapaId.ToString()) : CapaSupport.BranchDenial(ctx, ownerCapa);
        if (branchDenied is not null) return Result<CapaRiskAssessmentView>.Fail(branchDenied);
        if (row.Status != CapaRiskAssessmentStatuses.Draft)
            return Result<CapaRiskAssessmentView>.Fail(Errors.Conflict("Only a draft risk assessment can be edited."));
        if (row.AssessorMembershipId != ctx.MembershipId && !ctx.IsOwner)
            return Result<CapaRiskAssessmentView>.Fail(Errors.Forbidden("Only the assessor can edit this draft risk assessment."));
        var model = await store.GetRiskModelAsync(ctx.OrgId, input.RiskModelId ?? row.RiskModelId, ct);
        if (model is null || !model.IsActive || !model.ApprovedAtUtc.HasValue)
            return Result<CapaRiskAssessmentView>.Fail(Errors.Validation("An approved active risk model is required."));
        var kind = CapaRiskAssessmentKinds.All.FirstOrDefault(k => string.Equals(k, input.Kind?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (kind is null) return Result<CapaRiskAssessmentView>.Fail(Errors.Validation("Unknown risk assessment kind."));
        var config = CapaSupport.Deserialize<CapaRiskModelConfigurationView>(model.ConfigurationJson);
        if (config is null) return Result<CapaRiskAssessmentView>.Fail(Errors.Validation("Risk model configuration is malformed."));
        var eval = CapaRiskEngine.Evaluate(model.Method, config, input.Inputs ?? new Dictionary<string, string>());
        if (!eval.Valid) return Result<CapaRiskAssessmentView>.Fail(Errors.Validation(eval.ErrorMessage ?? "Risk inputs are invalid."));
        var rationale = CapaSupport.Trim(input.Rationale);
        if (rationale.Length is < 5 or > 2000) return Result<CapaRiskAssessmentView>.Fail(Errors.Validation("Risk rationale is required (5-2000 characters)."));
        var evidenceIds = (input.EvidenceIds ?? CapaSupport.ParseGuidList(row.EvidenceIdsJson)).Where(id => id != Guid.Empty).Distinct().ToList();
        var evidenceError = await ValidateEvidenceAsync(ctx.OrgId, row.CapaId, evidenceIds, ct);
        if (evidenceError is not null) return Result<CapaRiskAssessmentView>.Fail(evidenceError);
        row.RiskModelId = model.RiskModelId; row.ModelVersion = model.Version; row.Kind = kind;
        row.InputsJson = CapaSupport.Serialize(input.Inputs ?? new Dictionary<string, string>());
        row.Score = eval.Score; row.Category = eval.Category; row.Rationale = rationale;
        row.EvidenceIdsJson = CapaSupport.SerializeGuidList(evidenceIds);
        await store.UpdateRiskAssessmentAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.risk-assessment.updated", "capa", row.CapaId,
            $"assessment={row.AssessmentId};score={eval.Score};category={row.Category}", ct);
        return Result<CapaRiskAssessmentView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaRiskAssessmentView>> SubmitAsync(
        MembershipContext ctx, Guid assessmentId, CapaDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaRiskAssessmentView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaRiskAssessmentView>.Fail(writable.Error);
        var row = await store.GetRiskAssessmentAsync(ctx.OrgId, assessmentId, ct);
        if (row is null) return Result<CapaRiskAssessmentView>.Fail(Errors.NotFound("capa-risk-assessment", assessmentId.ToString()));
        var ownerCapa = await store.GetCapaAsync(ctx.OrgId, row.CapaId, ct);
        var branchDenied = ownerCapa is null ? Errors.NotFound("capa", row.CapaId.ToString()) : CapaSupport.BranchDenial(ctx, ownerCapa);
        if (branchDenied is not null) return Result<CapaRiskAssessmentView>.Fail(branchDenied);
        if (row.Status != CapaRiskAssessmentStatuses.Draft)
            return Result<CapaRiskAssessmentView>.Fail(Errors.Conflict("Only a draft risk assessment can be submitted."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaRiskAssessmentView>.Fail(Errors.Conflict("Risk assessment changed concurrently; refresh and retry."));
        if (string.Equals(row.Category, CapaRiskCategories.Critical, StringComparison.Ordinal)
            && CapaSupport.ParseGuidList(row.EvidenceIdsJson).Count == 0)
            return Result<CapaRiskAssessmentView>.Fail(Errors.Validation("A Critical risk assessment requires supporting evidence before submission."));
        row.Status = CapaRiskAssessmentStatuses.Submitted; row.SubmittedAtUtc = clock.UtcNow;
        await store.UpdateRiskAssessmentAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.risk-assessment.submitted", "capa", row.CapaId,
            $"assessment={row.AssessmentId};category={row.Category}", ct);
        var capa = await store.GetCapaAsync(ctx.OrgId, row.CapaId, ct);
        if (capa is not null)
            await CapaSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "capa.review",
                NotificationEvents.CapaRiskEscalated, "capa", row.CapaId, capa.CaseId, ctx.MembershipId,
                $"risk-submit:{row.AssessmentId}", ct, uow);
        return Result<CapaRiskAssessmentView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaRiskAssessmentView>> ReviewAsync(
        MembershipContext ctx, Guid assessmentId, CapaRiskReviewRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.review")) return Result<CapaRiskAssessmentView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaRiskAssessmentView>.Fail(writable.Error);
        var row = await store.GetRiskAssessmentAsync(ctx.OrgId, assessmentId, ct);
        if (row is null) return Result<CapaRiskAssessmentView>.Fail(Errors.NotFound("capa-risk-assessment", assessmentId.ToString()));
        if (row.Status != CapaRiskAssessmentStatuses.Submitted)
            return Result<CapaRiskAssessmentView>.Fail(Errors.Conflict("Only a submitted risk assessment can be reviewed."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaRiskAssessmentView>.Fail(Errors.Conflict("Risk assessment changed concurrently; refresh and retry."));
        if (row.AssessorMembershipId == ctx.MembershipId && !ctx.IsOwner)
            return Result<CapaRiskAssessmentView>.Fail(Errors.Forbidden("Risk assessment review requires a reviewer other than the assessor."));
        var decision = input.Decision?.Trim();
        var capa = await store.GetCapaAsync(ctx.OrgId, row.CapaId, ct);
        if (capa is null) return Result<CapaRiskAssessmentView>.Fail(Errors.NotFound("capa", row.CapaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<CapaRiskAssessmentView>.Fail(branchDenied);
        var now = clock.UtcNow;
        if (string.Equals(decision, "Reject", StringComparison.OrdinalIgnoreCase))
        {
            var note = CapaSupport.Trim(input.Note);
            if (note.Length is < 3 or > 1000) return Result<CapaRiskAssessmentView>.Fail(Errors.Validation("Rejection note is required (3-1000 characters)."));
            row.Status = CapaRiskAssessmentStatuses.Draft; row.ReviewerMembershipId = ctx.MembershipId;
            row.ReviewedAtUtc = now; row.ReviewNote = note;
            await store.UpdateRiskAssessmentAsync(row, ct);
            await uow.SaveChangesAsync(ct);
            await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.risk-assessment.rejected", "capa", row.CapaId,
                $"assessment={row.AssessmentId}", ct, reason: note);
            return Result<CapaRiskAssessmentView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
        }
        if (!string.Equals(decision, "Approve", StringComparison.OrdinalIgnoreCase))
            return Result<CapaRiskAssessmentView>.Fail(Errors.Validation("Review decision must be Approve or Reject."));
        if (string.Equals(row.Category, CapaRiskCategories.Critical, StringComparison.Ordinal)
            && CapaSupport.ParseGuidList(row.EvidenceIdsJson).Count == 0)
            return Result<CapaRiskAssessmentView>.Fail(Errors.Conflict("Critical risk cannot be approved without supporting evidence."));
        row.Status = CapaRiskAssessmentStatuses.Approved; row.ReviewerMembershipId = ctx.MembershipId;
        row.ReviewedAtUtc = now; row.ReviewNote = CapaSupport.BlankToNull(input.Note);
        await store.UpdateRiskAssessmentAsync(row, ct);
        if (row.Kind == CapaRiskAssessmentKinds.Initial) capa.InitialRiskCategory = row.Category;
        if (row.Kind is CapaRiskAssessmentKinds.Initial or CapaRiskAssessmentKinds.AfterContainment or CapaRiskAssessmentKinds.Residual or CapaRiskAssessmentKinds.Final)
            capa.CurrentRiskCategory = row.Category;
        if (row.Kind is CapaRiskAssessmentKinds.Residual or CapaRiskAssessmentKinds.Final)
            capa.ResidualRiskCategory = row.Category;
        capa.UpdatedAtUtc = now;
        await store.UpdateCapaAsync(capa, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.risk-assessment.approved", "capa", row.CapaId,
            $"assessment={row.AssessmentId};kind={row.Kind};category={row.Category};score={row.Score}", ct);
        await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.risk.approved", row.CapaId,
            capa.Reference, capa.Status, $"{row.Kind}:{row.Category}", ct);
        if (row.Category == CapaRiskCategories.Critical || row.Category == CapaRiskCategories.High)
        {
            await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.risk.escalated", row.CapaId,
                capa.Reference, capa.Status, $"{row.Kind}:{row.Category}", ct);
            await CapaSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "capa.manage",
                NotificationEvents.CapaRiskEscalated, "capa", row.CapaId, capa.CaseId, ctx.MembershipId,
                $"risk-approved:{row.AssessmentId}:{row.Category}", ct, uow);
        }
        return Result<CapaRiskAssessmentView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    private async Task<Error?> ValidateEvidenceAsync(Guid orgId, Guid capaId, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return null;
        if (ids.Count > 50) return Errors.Validation("At most 50 evidence references are allowed.");
        var rows = await store.ListEvidenceByIdsAsync(orgId, ids, ct);
        if (rows.Count != ids.Distinct().Count() || rows.Any(e => e.CapaId != capaId))
            return Errors.Validation("Evidence references must belong to this CAPA.");
        return null;
    }

    private async Task<IReadOnlyList<CapaRiskAssessmentView>> ToViewsAsync(
        Guid orgId, IReadOnlyList<CapaRiskAssessment> rows, CancellationToken ct)
    {
        var names = await store.GetMemberNamesAsync(orgId, rows.SelectMany(r => new[]
        {
            r.AssessorMembershipId, r.ReviewerMembershipId ?? Guid.Empty
        }).ToList(), ct);
        return rows.Select(r => new CapaRiskAssessmentView(
            r.AssessmentId, r.CapaId, r.RiskModelId, r.ModelVersion, r.Kind,
            CapaSupport.ParseElement(r.InputsJson), r.Score, r.Category, r.Rationale,
            CapaSupport.ParseGuidList(r.EvidenceIdsJson), r.AssessorMembershipId,
            names.GetValueOrDefault(r.AssessorMembershipId), r.AssessedAtUtc, r.Status,
            r.SubmittedAtUtc, r.ReviewerMembershipId,
            r.ReviewerMembershipId.HasValue ? names.GetValueOrDefault(r.ReviewerMembershipId.Value) : null,
            r.ReviewedAtUtc, r.ReviewNote, RowVersionCodec.ToToken(r.RowVersion) ?? string.Empty)).ToList();
    }
}
