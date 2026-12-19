// Module 08: investigation planning, participants, activities, private evidence,
// findings review, structured RCA methods, validated root causes and
// contributing factors. Evidence reuses the existing private IFileStore.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Capa.Ports;
using DentalLab.Application.Files;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Domain.Capa;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Capa;

public sealed class CapaInvestigationService(
    ICapaStore store,
    IFileStore files,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    NotificationService notifications,
    IOutboxWriter outbox,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private const long MaxEvidenceBytes = 10_000_000;
    private static readonly HashSet<string> AllowedEvidenceTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf", "image/png", "image/jpeg"
    };
    private static readonly string[] FindingCategories =
        ["Observation", "Evidence", "Process", "System", "People", "Material", "Equipment", "Documentation", "Other"];

    private async Task<Result<CapaRecord>> LoadCapaAsync(MembershipContext ctx, Guid capaId, CancellationToken ct)
    {
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<CapaRecord>.Fail(Errors.NotFound("capa", capaId.ToString()));
        if (ctx.BranchId.HasValue && capa.BranchId.HasValue && ctx.BranchId != capa.BranchId)
            return Result<CapaRecord>.Fail(Errors.Forbidden());
        return Result<CapaRecord>.Ok(capa);
    }

    private async Task<Error?> ValidateEvidenceIdsAsync(Guid orgId, Guid capaId, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return null;
        if (ids.Count > 100) return Errors.Validation("At most 100 evidence references are allowed.");
        var rows = await store.ListEvidenceByIdsAsync(orgId, ids, ct);
        return rows.Count != ids.Distinct().Count() || rows.Any(e => e.CapaId != capaId)
            ? Errors.Validation("Evidence references must belong to this CAPA.") : null;
    }

    // ---- Investigation ----
    public async Task<Result<IReadOnlyList<CapaInvestigationView>>> ListInvestigationsAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaInvestigationView>>.Fail(Errors.Forbidden());
        var capa = await LoadCapaAsync(ctx, capaId, ct);
        if (capa.IsFailure) return Result<IReadOnlyList<CapaInvestigationView>>.Fail(capa.Error);
        var rows = await store.ListInvestigationsAsync(ctx.OrgId, capaId, ct);
        return Result<IReadOnlyList<CapaInvestigationView>>.Ok(await ToInvestigationViewsAsync(ctx.OrgId, rows, ct));
    }

    public async Task<Result<CapaInvestigationView>> GetInvestigationAsync(
        MembershipContext ctx, Guid investigationId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<CapaInvestigationView>.Fail(Errors.Forbidden());
        var row = await store.GetInvestigationAsync(ctx.OrgId, investigationId, ct);
        if (row is null) return Result<CapaInvestigationView>.Fail(Errors.NotFound("capa-investigation", investigationId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaInvestigationView>.Fail(capa.Error);
        return Result<CapaInvestigationView>.Ok((await ToInvestigationViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaInvestigationView>> GetLatestInvestigationAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<CapaInvestigationView>.Fail(Errors.Forbidden());
        var capa = await LoadCapaAsync(ctx, capaId, ct);
        if (capa.IsFailure) return Result<CapaInvestigationView>.Fail(capa.Error);
        var row = await store.GetLatestInvestigationAsync(ctx.OrgId, capaId, ct);
        if (row is null) return Result<CapaInvestigationView>.Fail(Errors.NotFound("capa-investigation", capaId.ToString()));
        return Result<CapaInvestigationView>.Ok((await ToInvestigationViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaInvestigationView>> CreateInvestigationAsync(
        MembershipContext ctx, Guid capaId, CapaInvestigationInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaInvestigationView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaInvestigationView>.Fail(writable.Error);
        var loaded = await LoadCapaAsync(ctx, capaId, ct);
        if (loaded.IsFailure) return Result<CapaInvestigationView>.Fail(loaded.Error);
        var capa = loaded.Value;
        if (capa.Status is not (CapaStatuses.UnderInitialReview or CapaStatuses.ContainmentRequired
            or CapaStatuses.ContainmentInProgress or CapaStatuses.UnderInvestigation or CapaStatuses.Reopened))
            return Result<CapaInvestigationView>.Fail(Errors.Conflict(
                $"Investigation cannot be opened from CAPA status {capa.Status}. Submit the CAPA and start initial review first."));
        if (!capa.ProblemStatementApprovedAtUtc.HasValue)
            return Result<CapaInvestigationView>.Fail(Errors.Validation("Approve the problem statement before opening an investigation."));
        var scope = await store.GetLatestScopeAsync(ctx.OrgId, capaId, ct);
        if (scope is null || scope.Status != "Completed")
            return Result<CapaInvestigationView>.Fail(Errors.Validation("Complete the scope assessment before opening an investigation."));
        var existing = await store.ListInvestigationsAsync(ctx.OrgId, capaId, ct);
        if (existing.Any(i => i.Status is CapaInvestigationStatuses.Planned or CapaInvestigationStatuses.Active or CapaInvestigationStatuses.Submitted))
            return Result<CapaInvestigationView>.Fail(Errors.Conflict("An active investigation already exists for this CAPA."));
        var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
        if (string.Equals(capa.CurrentRiskCategory, CapaRiskCategories.Critical, StringComparison.Ordinal))
        {
            var containment = await store.ListContainmentsAsync(ctx.OrgId, capaId, ct);
            if (!containment.Any(c => c.Status is CapaContainmentStatuses.Approved or CapaContainmentStatuses.InProgress or CapaContainmentStatuses.Completed))
                return Result<CapaInvestigationView>.Fail(Errors.Conflict("Critical-risk CAPA requires an approved containment action before investigation."));
        }
        var objective = CapaSupport.Trim(input.Objective);
        if (objective.Length is < 10 or > 2000) return Result<CapaInvestigationView>.Fail(Errors.Validation("Investigation objective is required (10-2000 characters)."));
        var questions = (input.MainQuestions ?? []).Where(q => !string.IsNullOrWhiteSpace(q)).Select(q => q.Trim()).Distinct().ToList();
        if (questions.Count is < 1 or > 30 || questions.Any(q => q.Length > 500))
            return Result<CapaInvestigationView>.Fail(Errors.Validation("Provide 1-30 main questions (500 characters max each)."));
        var scopeSummary = CapaSupport.Trim(input.ScopeSummary);
        var requiredEvidence = CapaSupport.Trim(input.RequiredEvidence);
        if (scopeSummary.Length is < 5 or > 2000) return Result<CapaInvestigationView>.Fail(Errors.Validation("Investigation scope summary is required (5-2000 characters)."));
        if (requiredEvidence.Length is < 3 or > 2000) return Result<CapaInvestigationView>.Fail(Errors.Validation("Required evidence description is required (3-2000 characters)."));
        if (input.StartDate.HasValue && input.TargetCompletionDate.HasValue && input.TargetCompletionDate < input.StartDate)
            return Result<CapaInvestigationView>.Fail(Errors.Validation("Investigation target date cannot precede its start date."));
        var leadId = input.LeadInvestigatorMembershipId ?? ctx.MembershipId;
        var lead = await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, leadId, "Lead investigator", ct);
        if (lead.IsFailure) return Result<CapaInvestigationView>.Fail(lead.Error);
        Guid? reviewerId = input.ReviewerMembershipId;
        if (reviewerId.HasValue)
        {
            var reviewer = await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, reviewerId, "Investigation reviewer", ct);
            if (reviewer.IsFailure) return Result<CapaInvestigationView>.Fail(reviewer.Error);
            if (reviewer.Value == lead.Value)
                return Result<CapaInvestigationView>.Fail(Errors.Validation("Investigation reviewer must be different from the lead investigator."));
        }
        var now = clock.UtcNow;
        var row = new CapaInvestigation
        {
            InvestigationId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = capaId,
            Status = CapaInvestigationStatuses.Active, Objective = objective,
            MainQuestionsJson = CapaSupport.Serialize(questions), ScopeSummary = scopeSummary,
            RequiredEvidence = requiredEvidence, StartDate = input.StartDate ?? DateOnly.FromDateTime(now.UtcDateTime),
            TargetCompletionDate = input.TargetCompletionDate, LeadInvestigatorMembershipId = lead.Value,
            ReviewerMembershipId = reviewerId, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddInvestigationAsync(row, ct);
        if (capa.Status != CapaStatuses.UnderInvestigation)
            await CapaSupport.TransitionAsync(store, capa, CapaStatuses.UnderInvestigation, ctx.MembershipId, now,
                "Investigation opened.", ct, "capa-investigation", row.InvestigationId);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.investigation.opened", "capa", capaId,
            $"investigation={row.InvestigationId};lead={lead.Value}", ct);
        await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.investigation.started",
            capaId, capa.Reference, capa.Status, null, ct);
        await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId, lead.Value,
            NotificationEvents.CapaInvestigationStarted, "capa-investigation", row.InvestigationId, capa.CaseId,
            ctx.MembershipId, "opened", ct, uow);
        return Result<CapaInvestigationView>.Ok((await ToInvestigationViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaInvestigationView>> UpdateInvestigationAsync(
        MembershipContext ctx, Guid investigationId, CapaInvestigationUpdateRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaInvestigationView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaInvestigationView>.Fail(writable.Error);
        var row = await store.GetInvestigationAsync(ctx.OrgId, investigationId, ct);
        if (row is null) return Result<CapaInvestigationView>.Fail(Errors.NotFound("capa-investigation", investigationId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaInvestigationView>.Fail(capa.Error);
        if (row.Status is not (CapaInvestigationStatuses.Planned or CapaInvestigationStatuses.Active))
            return Result<CapaInvestigationView>.Fail(Errors.Conflict("Only a planned or active investigation can be edited."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaInvestigationView>.Fail(Errors.Conflict("Investigation changed concurrently; refresh and retry."));
        if (input.Objective is not null)
        {
            var objective = CapaSupport.Trim(input.Objective);
            if (objective.Length is < 10 or > 2000) return Result<CapaInvestigationView>.Fail(Errors.Validation("Objective is required (10-2000 characters)."));
            row.Objective = objective;
        }
        if (input.MainQuestions is not null)
        {
            var questions = input.MainQuestions.Where(q => !string.IsNullOrWhiteSpace(q)).Select(q => q.Trim()).Distinct().ToList();
            if (questions.Count is < 1 or > 30 || questions.Any(q => q.Length > 500))
                return Result<CapaInvestigationView>.Fail(Errors.Validation("Provide 1-30 questions (500 characters max each)."));
            row.MainQuestionsJson = CapaSupport.Serialize(questions);
        }
        if (input.ScopeSummary is not null)
        {
            var scope = CapaSupport.Trim(input.ScopeSummary);
            if (scope.Length is < 5 or > 2000) return Result<CapaInvestigationView>.Fail(Errors.Validation("Scope summary is required (5-2000 characters)."));
            row.ScopeSummary = scope;
        }
        if (input.RequiredEvidence is not null)
        {
            var required = CapaSupport.Trim(input.RequiredEvidence);
            if (required.Length is < 3 or > 2000) return Result<CapaInvestigationView>.Fail(Errors.Validation("Required evidence is required (3-2000 characters)."));
            row.RequiredEvidence = required;
        }
        if (input.StartDate.HasValue) row.StartDate = input.StartDate;
        if (input.TargetCompletionDate.HasValue) row.TargetCompletionDate = input.TargetCompletionDate;
        if (row.StartDate.HasValue && row.TargetCompletionDate.HasValue && row.TargetCompletionDate < row.StartDate)
            return Result<CapaInvestigationView>.Fail(Errors.Validation("Target date cannot precede start date."));
        if (input.LeadInvestigatorMembershipId.HasValue)
        {
            var lead = await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, input.LeadInvestigatorMembershipId, "Lead investigator", ct);
            if (lead.IsFailure) return Result<CapaInvestigationView>.Fail(lead.Error);
            row.LeadInvestigatorMembershipId = lead.Value;
        }
        if (input.ReviewerMembershipId.HasValue)
        {
            var reviewer = await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, input.ReviewerMembershipId, "Investigation reviewer", ct);
            if (reviewer.IsFailure) return Result<CapaInvestigationView>.Fail(reviewer.Error);
            if (reviewer.Value == row.LeadInvestigatorMembershipId)
                return Result<CapaInvestigationView>.Fail(Errors.Validation("Reviewer must differ from lead investigator."));
            row.ReviewerMembershipId = reviewer.Value;
        }
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateInvestigationAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.investigation.updated", "capa", row.CapaId,
            $"investigation={row.InvestigationId}", ct);
        return Result<CapaInvestigationView>.Ok((await ToInvestigationViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaInvestigationView>> SubmitInvestigationAsync(
        MembershipContext ctx, Guid investigationId, CapaInvestigationSubmitRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaInvestigationView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaInvestigationView>.Fail(writable.Error);
        var row = await store.GetInvestigationAsync(ctx.OrgId, investigationId, ct);
        if (row is null) return Result<CapaInvestigationView>.Fail(Errors.NotFound("capa-investigation", investigationId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaInvestigationView>.Fail(capa.Error);
        if (row.Status is not (CapaInvestigationStatuses.Planned or CapaInvestigationStatuses.Active))
            return Result<CapaInvestigationView>.Fail(Errors.Conflict($"Only an active investigation can be submitted (current: {row.Status})."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaInvestigationView>.Fail(Errors.Conflict("Investigation changed concurrently; refresh and retry."));
        var outcome = CapaSupport.BlankToNull(input.ConclusionOutcome) is { } oc && string.Equals(oc, "Inconclusive", StringComparison.OrdinalIgnoreCase)
            ? "Inconclusive" : string.Equals(CapaSupport.BlankToNull(input.ConclusionOutcome), "Concluded", StringComparison.OrdinalIgnoreCase) ? "Concluded" : null;
        if (outcome is null) return Result<CapaInvestigationView>.Fail(Errors.Validation("Conclusion outcome must be Concluded or Inconclusive."));
        var findings = await store.ListFindingsAsync(ctx.OrgId, row.CapaId, ct);
        if (findings.Any(f => f.InvestigationId == investigationId && f.Status is CapaFindingStatuses.Submitted))
            return Result<CapaInvestigationView>.Fail(Errors.Conflict("Review all submitted findings before finalizing the investigation."));
        if (findings.Any(f => f.InvestigationId == investigationId && f.Status is CapaFindingStatuses.Draft or CapaFindingStatuses.NeedsRevision))
            return Result<CapaInvestigationView>.Fail(Errors.Conflict("Draft findings must be submitted and reviewed before finalizing the investigation."));
        if (!findings.Any(f => f.InvestigationId == investigationId && f.Status == CapaFindingStatuses.Approved))
            return Result<CapaInvestigationView>.Fail(Errors.Conflict("At least one reviewed and approved finding is required before finalizing the investigation."));
        var rootCauses = (await store.ListRootCausesAsync(ctx.OrgId, row.CapaId, ct)).Where(r => r.InvestigationId == investigationId).ToList();
        if (outcome == "Concluded" && !rootCauses.Any(r => r.Status == CapaRootCauseStatuses.Verified))
            return Result<CapaInvestigationView>.Fail(Errors.Validation(
                "A concluded investigation requires at least one verified root cause. Use Inconclusive when evidence is insufficient."));
        if (rootCauses.Any(r => r.Status is CapaRootCauseStatuses.Proposed or CapaRootCauseStatuses.UnderReview))
            return Result<CapaInvestigationView>.Fail(Errors.Conflict("Submit and review all proposed root causes before finalizing the investigation."));
        if (outcome == "Inconclusive" && rootCauses.Any(r => r.Status == CapaRootCauseStatuses.Verified))
            return Result<CapaInvestigationView>.Fail(Errors.Conflict(
                "A verified root cause exists; use Concluded or reject/supersede the cause with evidence if the investigation is inconclusive."));
        var confirmed = CapaSupport.Trim(input.ConfirmedProblem);
        var scopeConclusion = CapaSupport.Trim(input.ScopeConclusion);
        var impactConclusion = CapaSupport.Trim(input.ImpactConclusion);
        if (confirmed.Length is < 5 or > 3000) return Result<CapaInvestigationView>.Fail(Errors.Validation("Confirmed problem description is required (5-3000 characters)."));
        if (scopeConclusion.Length is < 3 or > 2000) return Result<CapaInvestigationView>.Fail(Errors.Validation("Scope conclusion is required (3-2000 characters)."));
        if (impactConclusion.Length is < 3 or > 2000) return Result<CapaInvestigationView>.Fail(Errors.Validation("Impact conclusion is required (3-2000 characters)."));
        if ((input.VerifiedRootCauseSummary?.Length ?? 0) > 3000 || (input.ContributingFactorsSummary?.Length ?? 0) > 3000
            || (input.UnresolvedUncertainties?.Length ?? 0) > 2000 || (input.RecommendedActionAreas?.Length ?? 0) > 2000)
            return Result<CapaInvestigationView>.Fail(Errors.Validation("Investigation conclusion fields exceed allowed length."));
        if (outcome == "Inconclusive" && string.IsNullOrWhiteSpace(input.UnresolvedUncertainties))
            return Result<CapaInvestigationView>.Fail(Errors.Validation("An inconclusive result requires documented unresolved uncertainties."));
        var supporting = (input.SupportingEvidenceIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        var contradictory = (input.ContradictoryEvidenceIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        var evidenceError = await ValidateEvidenceIdsAsync(ctx.OrgId, row.CapaId, supporting, ct)
            ?? await ValidateEvidenceIdsAsync(ctx.OrgId, row.CapaId, contradictory, ct);
        if (evidenceError is not null) return Result<CapaInvestigationView>.Fail(evidenceError);
        var now = clock.UtcNow;
        row.ConclusionOutcome = outcome; row.ConfirmedProblem = confirmed; row.ScopeConclusion = scopeConclusion;
        row.ImpactConclusion = impactConclusion; row.VerifiedRootCauseSummary = CapaSupport.BlankToNull(input.VerifiedRootCauseSummary);
        row.ContributingFactorsSummary = CapaSupport.BlankToNull(input.ContributingFactorsSummary);
        row.UnresolvedUncertainties = CapaSupport.BlankToNull(input.UnresolvedUncertainties);
        row.SupportingEvidenceIdsJson = CapaSupport.SerializeGuidList(supporting);
        row.ContradictoryEvidenceIdsJson = CapaSupport.SerializeGuidList(contradictory);
        row.RecommendedActionAreas = CapaSupport.BlankToNull(input.RecommendedActionAreas);
        row.Status = CapaInvestigationStatuses.Submitted; row.SubmittedByMembershipId = ctx.MembershipId;
        row.SubmittedAtUtc = now; row.UpdatedAtUtc = now;
        await store.UpdateInvestigationAsync(row, ct);
        if (capa.Value.Status == CapaStatuses.UnderInvestigation)
            await CapaSupport.TransitionAsync(store, capa.Value, CapaStatuses.RootCauseReview, ctx.MembershipId, now,
                $"Investigation submitted with {outcome.ToLowerInvariant()} conclusion for independent review.",
                ct, "capa-investigation", row.InvestigationId);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.investigation.submitted", "capa", row.CapaId,
            $"investigation={row.InvestigationId};outcome={outcome}", ct);
        await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.investigation.submitted",
            row.CapaId, capa.Value.Reference, capa.Value.Status, outcome, ct);
        await CapaSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "capa.rootcause.review",
            NotificationEvents.CapaRootCauseProposed, "capa-investigation", row.InvestigationId, capa.Value.CaseId,
            ctx.MembershipId, $"investigation-submit:{row.InvestigationId}", ct, uow);
        return Result<CapaInvestigationView>.Ok((await ToInvestigationViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaInvestigationView>> ReviewInvestigationAsync(
        MembershipContext ctx, Guid investigationId, CapaInvestigationReviewRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.rootcause.review")) return Result<CapaInvestigationView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaInvestigationView>.Fail(writable.Error);
        var row = await store.GetInvestigationAsync(ctx.OrgId, investigationId, ct);
        if (row is null) return Result<CapaInvestigationView>.Fail(Errors.NotFound("capa-investigation", investigationId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaInvestigationView>.Fail(capa.Error);
        if (row.Status != CapaInvestigationStatuses.Submitted)
            return Result<CapaInvestigationView>.Fail(Errors.Conflict("Only a submitted investigation can be reviewed."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaInvestigationView>.Fail(Errors.Conflict("Investigation changed concurrently; refresh and retry."));
        if (row.SubmittedByMembershipId == ctx.MembershipId && !ctx.IsOwner)
            return Result<CapaInvestigationView>.Fail(Errors.Forbidden("Investigation review requires a reviewer other than the submitter."));
        if (row.LeadInvestigatorMembershipId == ctx.MembershipId && !ctx.IsOwner)
            return Result<CapaInvestigationView>.Fail(Errors.Forbidden("Investigation conclusion review requires a reviewer other than the lead investigator."));
        var decision = CapaSupport.BlankToNull(input.Decision);
        var note = CapaSupport.Trim(input.Note);
        if (decisions_Approve(decision))
        {
            if (note.Length is > 2000) return Result<CapaInvestigationView>.Fail(Errors.Validation("Review note is limited to 2000 characters."));
            if (row.ConclusionOutcome == "Concluded")
            {
                var roots = (await store.ListRootCausesAsync(ctx.OrgId, row.CapaId, ct)).Where(r => r.InvestigationId == investigationId).ToList();
                if (!roots.Any(r => r.Status == CapaRootCauseStatuses.Verified))
                    return Result<CapaInvestigationView>.Fail(Errors.Conflict("Concluded investigation has no verified root cause."));
                row.Status = CapaInvestigationStatuses.Concluded;
                if (capa.Value.Status == CapaStatuses.RootCauseReview)
                    await CapaSupport.TransitionAsync(store, capa.Value, CapaStatuses.RootCauseApproved, ctx.MembershipId,
                        clock.UtcNow, "Investigation conclusion approved with verified root cause.", ct,
                        "capa-investigation", row.InvestigationId);
            }
            else
            {
                row.Status = CapaInvestigationStatuses.Inconclusive;
                if (capa.Value.Status == CapaStatuses.RootCauseReview)
                    await CapaSupport.TransitionAsync(store, capa.Value, CapaStatuses.UnderInvestigation, ctx.MembershipId,
                        clock.UtcNow, "Inconclusive investigation approved; further evidence is required.", ct,
                        "capa-investigation", row.InvestigationId);
            }
            row.ApprovedByMembershipId = ctx.MembershipId; row.ApprovedAtUtc = clock.UtcNow;
            row.ReviewNote = CapaSupport.BlankToNull(input.Note);
        }
        else if (string.Equals(decision, "Reject", StringComparison.OrdinalIgnoreCase))
        {
            if (note.Length is < 3 or > 2000) return Result<CapaInvestigationView>.Fail(Errors.Validation("Rejection note is required (3-2000 characters)."));
            row.Status = CapaInvestigationStatuses.Active; row.ReviewNote = note;
            row.SubmittedByMembershipId = null; row.SubmittedAtUtc = null;
            if (capa.Value.Status == CapaStatuses.RootCauseReview)
                await CapaSupport.TransitionAsync(store, capa.Value, CapaStatuses.UnderInvestigation, ctx.MembershipId,
                    clock.UtcNow, "Investigation conclusion rejected for further work: " + note, ct,
                    "capa-investigation", row.InvestigationId);
        }
        else return Result<CapaInvestigationView>.Fail(Errors.Validation("Review decision must be Approve or Reject."));
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateInvestigationAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.investigation.reviewed", "capa", row.CapaId,
            $"investigation={row.InvestigationId};decision={decision};status={row.Status}", ct, reason: CapaSupport.BlankToNull(input.Note));
        await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId, row.LeadInvestigatorMembershipId,
            NotificationEvents.CapaRootCauseApproved, "capa-investigation", row.InvestigationId, capa.Value.CaseId,
            ctx.MembershipId, $"investigation-review:{row.InvestigationId}:{row.Status}", ct, uow);
        return Result<CapaInvestigationView>.Ok((await ToInvestigationViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    private static bool decisions_Approve(string? decision) => string.Equals(decision, "Approve", StringComparison.OrdinalIgnoreCase);

    // ---- Participants / activities ----
    public async Task<Result<IReadOnlyList<CapaParticipantView>>> ListParticipantsAsync(
        MembershipContext ctx, Guid investigationId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaParticipantView>>.Fail(Errors.Forbidden());
        var inv = await store.GetInvestigationAsync(ctx.OrgId, investigationId, ct);
        if (inv is null) return Result<IReadOnlyList<CapaParticipantView>>.Fail(Errors.NotFound("capa-investigation", investigationId.ToString()));
        var capa = await LoadCapaAsync(ctx, inv.CapaId, ct);
        if (capa.IsFailure) return Result<IReadOnlyList<CapaParticipantView>>.Fail(capa.Error);
        var rows = await store.ListParticipantsAsync(ctx.OrgId, investigationId, ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, rows.Select(r => r.MembershipId).ToList(), ct);
        return Result<IReadOnlyList<CapaParticipantView>>.Ok(rows.Select(p => new CapaParticipantView(
            p.ParticipantId, p.InvestigationId, p.MembershipId, names.GetValueOrDefault(p.MembershipId),
            p.Role, p.Responsibility, p.AddedByMembershipId, p.AddedAtUtc)).ToList());
    }

    public async Task<Result<CapaParticipantView>> AddParticipantAsync(
        MembershipContext ctx, Guid investigationId, CapaParticipantInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaParticipantView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaParticipantView>.Fail(writable.Error);
        var inv = await store.GetInvestigationAsync(ctx.OrgId, investigationId, ct);
        if (inv is null) return Result<CapaParticipantView>.Fail(Errors.NotFound("capa-investigation", investigationId.ToString()));
        var capa = await LoadCapaAsync(ctx, inv.CapaId, ct);
        if (capa.IsFailure) return Result<CapaParticipantView>.Fail(capa.Error);
        if (inv.Status is CapaInvestigationStatuses.Concluded or CapaInvestigationStatuses.Inconclusive or CapaInvestigationStatuses.Cancelled)
            return Result<CapaParticipantView>.Fail(Errors.Conflict("Finalized investigations cannot add participants."));
        var member = await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, input.MembershipId, "Participant", ct);
        if (member.IsFailure) return Result<CapaParticipantView>.Fail(member.Error);
        var role = CapaActionRoles.All.FirstOrDefault(r => string.Equals(r, input.Role?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (role is null) return Result<CapaParticipantView>.Fail(Errors.Validation("Unknown investigation participant role."));
        var responsibility = CapaSupport.Trim(input.Responsibility);
        if (responsibility.Length is < 3 or > 500) return Result<CapaParticipantView>.Fail(Errors.Validation("Participant responsibility is required (3-500 characters)."));
        var existing = await store.ListParticipantsAsync(ctx.OrgId, investigationId, ct);
        if (existing.Any(p => p.MembershipId == member.Value))
            return Result<CapaParticipantView>.Fail(Errors.Conflict("This member is already an investigation participant."));
        var row = new CapaInvestigationParticipant
        {
            ParticipantId = Guid.NewGuid(), OrgId = ctx.OrgId, InvestigationId = investigationId,
            MembershipId = member.Value, Role = role, Responsibility = responsibility,
            AddedByMembershipId = ctx.MembershipId, AddedAtUtc = clock.UtcNow
        };
        await store.AddParticipantAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.investigation.participant-added", "capa", inv.CapaId,
            $"{row.ParticipantId}:{member.Value}:{role}", ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, [member.Value], ct);
        return Result<CapaParticipantView>.Ok(new CapaParticipantView(row.ParticipantId, row.InvestigationId,
            row.MembershipId, names.GetValueOrDefault(row.MembershipId), row.Role, row.Responsibility,
            row.AddedByMembershipId, row.AddedAtUtc));
    }

    public async Task<Result> RemoveParticipantAsync(
        MembershipContext ctx, Guid investigationId, Guid participantId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var inv = await store.GetInvestigationAsync(ctx.OrgId, investigationId, ct);
        if (inv is null) return Result.Fail(Errors.NotFound("capa-investigation", investigationId.ToString()));
        var capa = await LoadCapaAsync(ctx, inv.CapaId, ct);
        if (capa.IsFailure) return Result.Fail(capa.Error);
        if (inv.Status is CapaInvestigationStatuses.Concluded or CapaInvestigationStatuses.Inconclusive or CapaInvestigationStatuses.Cancelled)
            return Result.Fail(Errors.Conflict("Finalized investigations cannot change participants."));
        var row = await store.GetParticipantAsync(ctx.OrgId, participantId, ct);
        if (row is null || row.InvestigationId != investigationId) return Result.Fail(Errors.NotFound("capa-participant", participantId.ToString()));
        if (row.MembershipId == inv.LeadInvestigatorMembershipId)
            return Result.Fail(Errors.Conflict("The lead investigator cannot be removed; assign a different lead first."));
        await store.RemoveParticipantAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.investigation.participant-removed", "capa", inv.CapaId,
            participantId.ToString(), ct);
        return Result.Ok();
    }

    public async Task<Result<IReadOnlyList<CapaActivityView>>> ListActivitiesAsync(
        MembershipContext ctx, Guid investigationId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaActivityView>>.Fail(Errors.Forbidden());
        var inv = await store.GetInvestigationAsync(ctx.OrgId, investigationId, ct);
        if (inv is null) return Result<IReadOnlyList<CapaActivityView>>.Fail(Errors.NotFound("capa-investigation", investigationId.ToString()));
        var capa = await LoadCapaAsync(ctx, inv.CapaId, ct);
        if (capa.IsFailure) return Result<IReadOnlyList<CapaActivityView>>.Fail(capa.Error);
        var rows = await store.ListActivitiesAsync(ctx.OrgId, investigationId, ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, rows.Select(r => r.PerformedByMembershipId).ToList(), ct);
        return Result<IReadOnlyList<CapaActivityView>>.Ok(rows.Select(a => new CapaActivityView(
            a.ActivityId, a.InvestigationId, a.CapaId, a.Kind, a.Description,
            CapaSupport.ParseStringList(a.RecordsJson), a.Outcome, a.PerformedByMembershipId,
            names.GetValueOrDefault(a.PerformedByMembershipId), a.PerformedAtUtc)).ToList());
    }

    public async Task<Result<CapaActivityView>> AddActivityAsync(
        MembershipContext ctx, Guid investigationId, CapaActivityInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaActivityView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaActivityView>.Fail(writable.Error);
        var inv = await store.GetInvestigationAsync(ctx.OrgId, investigationId, ct);
        if (inv is null) return Result<CapaActivityView>.Fail(Errors.NotFound("capa-investigation", investigationId.ToString()));
        var capa = await LoadCapaAsync(ctx, inv.CapaId, ct);
        if (capa.IsFailure) return Result<CapaActivityView>.Fail(capa.Error);
        if (inv.Status is CapaInvestigationStatuses.Concluded or CapaInvestigationStatuses.Inconclusive or CapaInvestigationStatuses.Cancelled)
            return Result<CapaActivityView>.Fail(Errors.Conflict("Finalized investigations cannot record new activities."));
        var kind = CapaActivityKinds.All.FirstOrDefault(k => string.Equals(k, input.Kind?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (kind is null) return Result<CapaActivityView>.Fail(Errors.Validation("Unknown investigation activity kind."));
        var description = CapaSupport.Trim(input.Description);
        if (description.Length is < 5 or > 2000) return Result<CapaActivityView>.Fail(Errors.Validation("Activity description is required (5-2000 characters)."));
        var records = (input.Records ?? []).Where(r => !string.IsNullOrWhiteSpace(r)).Select(r => r.Trim()).Distinct().ToList();
        if (records.Count > 50 || records.Any(r => r.Length > 300))
            return Result<CapaActivityView>.Fail(Errors.Validation("Activity records allow at most 50 entries of 300 characters."));
        if (input.Outcome is { Length: > 1000 }) return Result<CapaActivityView>.Fail(Errors.Validation("Outcome is limited to 1000 characters."));
        var row = new CapaInvestigationActivity
        {
            ActivityId = Guid.NewGuid(), OrgId = ctx.OrgId, InvestigationId = investigationId,
            CapaId = inv.CapaId, Kind = kind, Description = description,
            RecordsJson = CapaSupport.SerializeStringList(records), Outcome = CapaSupport.BlankToNull(input.Outcome),
            PerformedByMembershipId = ctx.MembershipId, PerformedAtUtc = clock.UtcNow
        };
        await store.AddActivityAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.investigation.activity-added", "capa", inv.CapaId,
            $"{kind}:{description[..Math.Min(description.Length, 80)]}", ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, [ctx.MembershipId], ct);
        return Result<CapaActivityView>.Ok(new CapaActivityView(row.ActivityId, row.InvestigationId, row.CapaId,
            row.Kind, row.Description, CapaSupport.ParseStringList(row.RecordsJson), row.Outcome,
            row.PerformedByMembershipId, names.GetValueOrDefault(row.PerformedByMembershipId), row.PerformedAtUtc));
    }

    // ---- Evidence ----
    public async Task<Result<IReadOnlyList<CapaEvidenceView>>> ListEvidenceAsync(
        MembershipContext ctx, Guid capaId, Guid? actionId = null, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaEvidenceView>>.Fail(Errors.Forbidden());
        var capa = await LoadCapaAsync(ctx, capaId, ct);
        if (capa.IsFailure) return Result<IReadOnlyList<CapaEvidenceView>>.Fail(capa.Error);
        var rows = await store.ListEvidenceAsync(ctx.OrgId, capaId, null, actionId, ct);
        return Result<IReadOnlyList<CapaEvidenceView>>.Ok(await ToEvidenceViewsAsync(ctx.OrgId, rows, ct));
    }

    public async Task<Result<CapaEvidenceView>> UploadEvidenceAsync(
        MembershipContext ctx, Guid capaId, Guid? investigationId, Guid? activityId, Guid? actionId,
        Guid? findingId, Guid? rootCauseId, Guid? checkId, string? category, string? title,
        string? description, string? sourceReference, string fileName, string contentType, Stream content,
        CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaEvidenceView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaEvidenceView>.Fail(writable.Error);
        var capa = await LoadCapaAsync(ctx, capaId, ct);
        if (capa.IsFailure) return Result<CapaEvidenceView>.Fail(capa.Error);
        if (!CapaStatuses.IsOpen(capa.Value.Status))
            return Result<CapaEvidenceView>.Fail(Errors.Conflict("Closed CAPAs are immutable and cannot accept new evidence."));
        var normCategory = CapaEvidenceCategories.All.FirstOrDefault(c => string.Equals(c, category?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (normCategory is null) return Result<CapaEvidenceView>.Fail(Errors.Validation("Unknown evidence category."));
        title = CapaSupport.Trim(title);
        if (title.Length is < 3 or > 200) return Result<CapaEvidenceView>.Fail(Errors.Validation("Evidence title is required (3-200 characters)."));
        if (description is { Length: > 1000 } || sourceReference is { Length: > 300 })
            return Result<CapaEvidenceView>.Fail(Errors.Validation("Evidence description or source reference is too long."));
        if (investigationId.HasValue)
        {
            var inv = await store.GetInvestigationAsync(ctx.OrgId, investigationId.Value, ct);
            if (inv is null || inv.CapaId != capaId) return Result<CapaEvidenceView>.Fail(Errors.Validation("Investigation does not belong to this CAPA."));
            if (inv.Status is CapaInvestigationStatuses.Concluded or CapaInvestigationStatuses.Inconclusive or CapaInvestigationStatuses.Cancelled)
                return Result<CapaEvidenceView>.Fail(Errors.Conflict("Finalized investigations cannot accept new evidence."));
        }
        if (activityId.HasValue)
        {
            var activity = (await store.ListActivitiesAsync(ctx.OrgId, investigationId ?? Guid.Empty, ct)).FirstOrDefault(a => a.ActivityId == activityId.Value);
            if (activity is null || activity.CapaId != capaId) return Result<CapaEvidenceView>.Fail(Errors.Validation("Activity does not belong to this investigation."));
        }
        if (actionId.HasValue)
        {
            var action = await store.GetActionAsync(ctx.OrgId, actionId.Value, ct);
            if (action is null || action.CapaId != capaId) return Result<CapaEvidenceView>.Fail(Errors.Validation("Action does not belong to this CAPA."));
        }
        if (findingId.HasValue)
        {
            var finding = await store.GetFindingAsync(ctx.OrgId, findingId.Value, ct);
            if (finding is null || finding.CapaId != capaId) return Result<CapaEvidenceView>.Fail(Errors.Validation("Finding does not belong to this CAPA."));
        }
        if (rootCauseId.HasValue)
        {
            var cause = await store.GetRootCauseAsync(ctx.OrgId, rootCauseId.Value, ct);
            if (cause is null || cause.CapaId != capaId) return Result<CapaEvidenceView>.Fail(Errors.Validation("Root cause does not belong to this CAPA."));
        }
        if (checkId.HasValue)
        {
            var check = await store.GetEffectivenessCheckAsync(ctx.OrgId, checkId.Value, ct);
            if (check is null || check.CapaId != capaId) return Result<CapaEvidenceView>.Fail(Errors.Validation("Effectiveness check does not belong to this CAPA."));
        }
        if (!AllowedEvidenceTypes.Contains(contentType))
            return Result<CapaEvidenceView>.Fail(Errors.Validation("Evidence file type must be PDF, PNG or JPEG."));
        var safeName = FileNameSanitizer.Sanitize(fileName);
        if (content is null) return Result<CapaEvidenceView>.Fail(Errors.Validation("Evidence file content is required."));
        var stored = await files.StoreAsync(content, contentType, safeName, ctx.OrgId, ct);
        if (stored.IsFailure) return Result<CapaEvidenceView>.Fail(stored.Error);
        if (stored.Value.SizeBytes <= 0 || stored.Value.SizeBytes > MaxEvidenceBytes)
            return Result<CapaEvidenceView>.Fail(Errors.Validation("Evidence file must be between 1 byte and 10 MB."));
        var existing = await store.ListEvidenceAsync(ctx.OrgId, capaId, null, null, ct);
        var version = existing.Count(e => string.Equals(e.Title, title, StringComparison.OrdinalIgnoreCase)) + 1;
        var row = new CapaEvidence
        {
            EvidenceId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = capaId,
            InvestigationId = investigationId, ActivityId = activityId, ActionId = actionId,
            FindingId = findingId, RootCauseId = rootCauseId, CheckId = checkId,
            Category = normCategory, Title = title, Description = CapaSupport.BlankToNull(description),
            SourceReference = CapaSupport.BlankToNull(sourceReference), FileName = safeName,
            ContentType = contentType, SizeBytes = stored.Value.SizeBytes, Sha256 = stored.Value.Sha256,
            StorageKey = stored.Value.Key, UploadedByMembershipId = ctx.MembershipId,
            UploadedAtUtc = clock.UtcNow, Version = version
        };
        await store.AddEvidenceAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.evidence.uploaded", "capa-evidence", row.EvidenceId,
            $"{row.Category};{row.ContentType};{row.SizeBytes}bytes;sha256={row.Sha256[..Math.Min(16, row.Sha256.Length)]}", ct);
        return Result<CapaEvidenceView>.Ok((await ToEvidenceViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaEvidenceFile>> DownloadEvidenceAsync(
        MembershipContext ctx, Guid evidenceId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<CapaEvidenceFile>.Fail(Errors.Forbidden());
        var row = await store.GetEvidenceAsync(ctx.OrgId, evidenceId, ct);
        if (row is null) return Result<CapaEvidenceFile>.Fail(Errors.NotFound("capa-evidence", evidenceId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaEvidenceFile>.Fail(capa.Error);
        if (row.ContentType is not ("application/pdf" or "image/png" or "image/jpeg"))
            return Result<CapaEvidenceFile>.Fail(Errors.NotFound("capa-evidence", evidenceId.ToString()));
        var opened = await files.OpenReadAsync(row.StorageKey, ctx.OrgId, ct);
        if (opened.IsFailure) return Result<CapaEvidenceFile>.Fail(opened.Error);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.evidence.downloaded", "capa-evidence", row.EvidenceId,
            row.FileName, ct);
        return Result<CapaEvidenceFile>.Ok(new CapaEvidenceFile(row.EvidenceId, row.FileName, row.ContentType,
            opened.Value.SizeBytes, opened.Value.Content));
    }

    // ---- Findings ----
    public async Task<Result<IReadOnlyList<CapaFindingView>>> ListFindingsAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaFindingView>>.Fail(Errors.Forbidden());
        var capa = await LoadCapaAsync(ctx, capaId, ct);
        if (capa.IsFailure) return Result<IReadOnlyList<CapaFindingView>>.Fail(capa.Error);
        var rows = await store.ListFindingsAsync(ctx.OrgId, capaId, ct);
        return Result<IReadOnlyList<CapaFindingView>>.Ok(await ToFindingViewsAsync(ctx.OrgId, rows, ct));
    }

    public async Task<Result<CapaFindingView>> CreateFindingAsync(
        MembershipContext ctx, Guid investigationId, CapaFindingInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaFindingView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaFindingView>.Fail(writable.Error);
        var inv = await store.GetInvestigationAsync(ctx.OrgId, investigationId, ct);
        if (inv is null) return Result<CapaFindingView>.Fail(Errors.NotFound("capa-investigation", investigationId.ToString()));
        var capa = await LoadCapaAsync(ctx, inv.CapaId, ct);
        if (capa.IsFailure) return Result<CapaFindingView>.Fail(capa.Error);
        if (!CapaStatuses.IsOpen(capa.Value.Status)) return Result<CapaFindingView>.Fail(Errors.Conflict("Closed CAPAs cannot gain findings."));
        if (inv.Status is CapaInvestigationStatuses.Concluded or CapaInvestigationStatuses.Inconclusive or CapaInvestigationStatuses.Cancelled)
            return Result<CapaFindingView>.Fail(Errors.Conflict("Finalized investigations cannot add findings."));
        var description = CapaSupport.Trim(input.Description);
        if (description.Length is < 5 or > 3000) return Result<CapaFindingView>.Fail(Errors.Validation("Finding description is required (5-3000 characters)."));
        var category = FindingCategories.FirstOrDefault(c => string.Equals(c, input.Category?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (category is null) return Result<CapaFindingView>.Fail(Errors.Validation("Unknown finding category."));
        var evidenceIds = (input.EvidenceIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        var evidenceError = await ValidateEvidenceIdsAsync(ctx.OrgId, inv.CapaId, evidenceIds, ct);
        if (evidenceError is not null) return Result<CapaFindingView>.Fail(evidenceError);
        var sources = (input.SourceRecords ?? []).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).Distinct().ToList();
        if (sources.Count > 50 || sources.Any(s => s.Length > 300))
            return Result<CapaFindingView>.Fail(Errors.Validation("Source records allow at most 50 entries of 300 characters."));
        if (input.Confidence is { Length: > 80 }) return Result<CapaFindingView>.Fail(Errors.Validation("Confidence is limited to 80 characters."));
        var existing = await store.ListFindingsAsync(ctx.OrgId, inv.CapaId, ct);
        var reference = CapaSupport.BlankToNull(input.Reference) ?? $"FIND-{existing.Count(f => f.InvestigationId == investigationId) + 1:00}";
        if (reference.Length > 80) return Result<CapaFindingView>.Fail(Errors.Validation("Finding reference is limited to 80 characters."));
        var now = clock.UtcNow;
        var row = new CapaFinding
        {
            FindingId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = inv.CapaId, InvestigationId = investigationId,
            Reference = reference, Description = description, Category = category,
            Confidence = CapaSupport.BlankToNull(input.Confidence), EvidenceIdsJson = CapaSupport.SerializeGuidList(evidenceIds),
            SourceRecordsJson = CapaSupport.SerializeStringList(sources), Status = CapaFindingStatuses.Draft,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddFindingAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.finding.created", "capa", row.CapaId,
            $"finding={row.FindingId};{reference}", ct);
        return Result<CapaFindingView>.Ok((await ToFindingViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaFindingView>> UpdateFindingAsync(
        MembershipContext ctx, Guid findingId, CapaFindingInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaFindingView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaFindingView>.Fail(writable.Error);
        var row = await store.GetFindingAsync(ctx.OrgId, findingId, ct);
        if (row is null) return Result<CapaFindingView>.Fail(Errors.NotFound("capa-finding", findingId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaFindingView>.Fail(capa.Error);
        if (row.Status is not (CapaFindingStatuses.Draft or CapaFindingStatuses.NeedsRevision))
            return Result<CapaFindingView>.Fail(Errors.Conflict("Only draft or revision-requested findings can be edited."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaFindingView>.Fail(Errors.Conflict("Finding changed concurrently; refresh and retry."));
        var description = CapaSupport.Trim(input.Description);
        if (description.Length is < 5 or > 3000) return Result<CapaFindingView>.Fail(Errors.Validation("Finding description is required (5-3000 characters)."));
        var category = FindingCategories.FirstOrDefault(c => string.Equals(c, input.Category?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (category is null) return Result<CapaFindingView>.Fail(Errors.Validation("Unknown finding category."));
        var evidenceIds = (input.EvidenceIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        var evidenceError = await ValidateEvidenceIdsAsync(ctx.OrgId, row.CapaId, evidenceIds, ct);
        if (evidenceError is not null) return Result<CapaFindingView>.Fail(evidenceError);
        var sources = (input.SourceRecords ?? []).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).Distinct().ToList();
        if (sources.Count > 50 || sources.Any(s => s.Length > 300))
            return Result<CapaFindingView>.Fail(Errors.Validation("Source records allow at most 50 entries of 300 characters."));
        if (input.Reference is not null)
        {
            var refValue = CapaSupport.Trim(input.Reference);
            if (refValue.Length is < 2 or > 80) return Result<CapaFindingView>.Fail(Errors.Validation("Finding reference must be 2-80 characters."));
            row.Reference = refValue;
        }
        row.Description = description; row.Category = category; row.Confidence = CapaSupport.BlankToNull(input.Confidence);
        row.EvidenceIdsJson = CapaSupport.SerializeGuidList(evidenceIds);
        row.SourceRecordsJson = CapaSupport.SerializeStringList(sources);
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateFindingAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.finding.updated", "capa", row.CapaId,
            $"finding={row.FindingId}", ct);
        return Result<CapaFindingView>.Ok((await ToFindingViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaFindingView>> SubmitFindingAsync(
        MembershipContext ctx, Guid findingId, string? expectedRowVersion = null, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaFindingView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaFindingView>.Fail(writable.Error);
        var row = await store.GetFindingAsync(ctx.OrgId, findingId, ct);
        if (row is null) return Result<CapaFindingView>.Fail(Errors.NotFound("capa-finding", findingId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaFindingView>.Fail(capa.Error);
        if (row.Status is not (CapaFindingStatuses.Draft or CapaFindingStatuses.NeedsRevision))
            return Result<CapaFindingView>.Fail(Errors.Conflict("Only draft or revision-requested findings can be submitted."));
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion))
            return Result<CapaFindingView>.Fail(Errors.Conflict("Finding changed concurrently; refresh and retry."));
        var now = clock.UtcNow;
        row.Status = CapaFindingStatuses.Submitted; row.SubmittedByMembershipId = ctx.MembershipId;
        row.SubmittedAtUtc = now; row.UpdatedAtUtc = now;
        await store.UpdateFindingAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.finding.submitted", "capa", row.CapaId,
            $"finding={row.FindingId}", ct);
        await CapaSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "capa.review",
            NotificationEvents.CapaFindingSubmitted, "capa-finding", row.FindingId, capa.Value.CaseId,
            ctx.MembershipId, $"finding-submit:{row.FindingId}:{row.UpdatedAtUtc:O}", ct, uow);
        return Result<CapaFindingView>.Ok((await ToFindingViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaFindingView>> ReviewFindingAsync(
        MembershipContext ctx, Guid findingId, CapaFindingReviewRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.review")) return Result<CapaFindingView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaFindingView>.Fail(writable.Error);
        var row = await store.GetFindingAsync(ctx.OrgId, findingId, ct);
        if (row is null) return Result<CapaFindingView>.Fail(Errors.NotFound("capa-finding", findingId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaFindingView>.Fail(capa.Error);
        if (row.Status != CapaFindingStatuses.Submitted)
            return Result<CapaFindingView>.Fail(Errors.Conflict("Only a submitted finding can be reviewed."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaFindingView>.Fail(Errors.Conflict("Finding changed concurrently; refresh and retry."));
        if (row.SubmittedByMembershipId == ctx.MembershipId && !ctx.IsOwner)
            return Result<CapaFindingView>.Fail(Errors.Forbidden("Finding review requires a reviewer other than the submitter."));
        var decision = CapaSupport.BlankToNull(input.Decision);
        var note = CapaSupport.Trim(input.Note);
        string status;
        if (string.Equals(decision, "Approve", StringComparison.OrdinalIgnoreCase)) status = CapaFindingStatuses.Approved;
        else if (string.Equals(decision, "Reject", StringComparison.OrdinalIgnoreCase))
        {
            status = CapaFindingStatuses.Rejected;
            if (note.Length is < 3 or > 1000) return Result<CapaFindingView>.Fail(Errors.Validation("Rejection note is required (3-1000 characters)."));
        }
        else if (string.Equals(decision, "RequestRevision", StringComparison.OrdinalIgnoreCase) || string.Equals(decision, "NeedsRevision", StringComparison.OrdinalIgnoreCase))
        {
            status = CapaFindingStatuses.NeedsRevision;
            if (note.Length is < 3 or > 1000) return Result<CapaFindingView>.Fail(Errors.Validation("Revision note is required (3-1000 characters)."));
        }
        else return Result<CapaFindingView>.Fail(Errors.Validation("Review decision must be Approve, Reject or RequestRevision."));
        if (note.Length > 1000) return Result<CapaFindingView>.Fail(Errors.Validation("Review note is limited to 1000 characters."));
        row.Status = status; row.ReviewedByMembershipId = ctx.MembershipId; row.ReviewedAtUtc = clock.UtcNow;
        row.ReviewNote = CapaSupport.BlankToNull(input.Note); row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateFindingAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.finding.reviewed", "capa", row.CapaId,
            $"finding={row.FindingId};decision={decision};status={status}", ct, reason: CapaSupport.BlankToNull(input.Note));
        if (row.SubmittedByMembershipId.HasValue)
            await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId, row.SubmittedByMembershipId.Value,
                NotificationEvents.CapaFindingSubmitted, "capa-finding", row.FindingId, capa.Value.CaseId,
                ctx.MembershipId, $"finding-review:{row.FindingId}:{status}", ct, uow);
        return Result<CapaFindingView>.Ok((await ToFindingViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    // ---- RCA analyses ----
    public async Task<Result<IReadOnlyList<CapaRcaAnalysisView>>> ListAnalysesAsync(
        MembershipContext ctx, Guid investigationId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaRcaAnalysisView>>.Fail(Errors.Forbidden());
        var inv = await store.GetInvestigationAsync(ctx.OrgId, investigationId, ct);
        if (inv is null) return Result<IReadOnlyList<CapaRcaAnalysisView>>.Fail(Errors.NotFound("capa-investigation", investigationId.ToString()));
        var capa = await LoadCapaAsync(ctx, inv.CapaId, ct);
        if (capa.IsFailure) return Result<IReadOnlyList<CapaRcaAnalysisView>>.Fail(capa.Error);
        var rows = await store.ListAnalysesAsync(ctx.OrgId, investigationId, ct);
        return Result<IReadOnlyList<CapaRcaAnalysisView>>.Ok(rows.Select(ToAnalysisView).ToList());
    }

    public async Task<Result<CapaRcaAnalysisView>> GetAnalysisAsync(
        MembershipContext ctx, Guid analysisId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<CapaRcaAnalysisView>.Fail(Errors.Forbidden());
        var row = await store.GetAnalysisAsync(ctx.OrgId, analysisId, ct);
        if (row is null) return Result<CapaRcaAnalysisView>.Fail(Errors.NotFound("capa-rca-analysis", analysisId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaRcaAnalysisView>.Fail(capa.Error);
        return Result<CapaRcaAnalysisView>.Ok(ToAnalysisView(row));
    }

    public async Task<Result<CapaRcaAnalysisView>> CreateAnalysisAsync(
        MembershipContext ctx, Guid investigationId, string method, CapaRcaAnalysisInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaRcaAnalysisView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaRcaAnalysisView>.Fail(writable.Error);
        var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
        if (settings is { Enabled: false }) return Result<CapaRcaAnalysisView>.Fail(Errors.Conflict("CAPA management is disabled for this organization."));
        if (settings is { AdvancedRcaEnabled: false })
            return Result<CapaRcaAnalysisView>.Fail(Errors.Conflict("Advanced RCA tools are disabled for this organization."));
        var inv = await store.GetInvestigationAsync(ctx.OrgId, investigationId, ct);
        if (inv is null) return Result<CapaRcaAnalysisView>.Fail(Errors.NotFound("capa-investigation", investigationId.ToString()));
        var capa = await LoadCapaAsync(ctx, inv.CapaId, ct);
        if (capa.IsFailure) return Result<CapaRcaAnalysisView>.Fail(capa.Error);
        if (!CapaStatuses.IsOpen(capa.Value.Status)) return Result<CapaRcaAnalysisView>.Fail(Errors.Conflict("Closed CAPAs cannot gain RCA analyses."));
        if (inv.Status is CapaInvestigationStatuses.Concluded or CapaInvestigationStatuses.Inconclusive or CapaInvestigationStatuses.Cancelled)
            return Result<CapaRcaAnalysisView>.Fail(Errors.Conflict("Finalized investigations cannot gain new RCA analyses."));
        var normMethod = CapaRcaMethods.All.FirstOrDefault(m => string.Equals(m, method?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (normMethod is null) return Result<CapaRcaAnalysisView>.Fail(Errors.Validation("Unknown RCA method."));
        var title = CapaSupport.Trim(input.Title);
        if (title.Length is < 3 or > 200) return Result<CapaRcaAnalysisView>.Fail(Errors.Validation("RCA analysis title is required (3-200 characters)."));
        var status = NormalizeAnalysisStatus(input.Status) ?? "Active";
        var evidence = await store.ListEvidenceAsync(ctx.OrgId, inv.CapaId, null, null, ct);
        var known = evidence.Select(e => e.EvidenceId).ToHashSet();
        var validated = CapaRcaValidation.Validate(normMethod, input.Data, known);
        if (validated.IsFailure) return Result<CapaRcaAnalysisView>.Fail(validated.Error);
        var now = clock.UtcNow;
        var row = new CapaRcaAnalysis
        {
            AnalysisId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = inv.CapaId, InvestigationId = investigationId,
            Method = normMethod, MethodVersion = validated.Value.MethodVersion, Title = title,
            DataJson = validated.Value.DataJson, Status = status, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddAnalysisAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.rca-analysis.created", "capa", row.CapaId,
            $"{normMethod}:{row.AnalysisId}", ct);
        return Result<CapaRcaAnalysisView>.Ok(ToAnalysisView(row));
    }

    public async Task<Result<CapaRcaAnalysisView>> UpdateAnalysisAsync(
        MembershipContext ctx, Guid analysisId, CapaRcaAnalysisInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaRcaAnalysisView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaRcaAnalysisView>.Fail(writable.Error);
        var row = await store.GetAnalysisAsync(ctx.OrgId, analysisId, ct);
        if (row is null) return Result<CapaRcaAnalysisView>.Fail(Errors.NotFound("capa-rca-analysis", analysisId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaRcaAnalysisView>.Fail(capa.Error);
        if (!CapaStatuses.IsOpen(capa.Value.Status)) return Result<CapaRcaAnalysisView>.Fail(Errors.Conflict("Closed CAPAs cannot edit RCA analyses."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaRcaAnalysisView>.Fail(Errors.Conflict("RCA analysis changed concurrently; refresh and retry."));
        var title = CapaSupport.Trim(input.Title);
        if (title.Length is < 3 or > 200) return Result<CapaRcaAnalysisView>.Fail(Errors.Validation("RCA analysis title is required (3-200 characters)."));
        var status = NormalizeAnalysisStatus(input.Status ?? row.Status);
        if (status is null) return Result<CapaRcaAnalysisView>.Fail(Errors.Validation("RCA analysis status must be Draft, Active or Completed."));
        var evidence = await store.ListEvidenceAsync(ctx.OrgId, row.CapaId, null, null, ct);
        var known = evidence.Select(e => e.EvidenceId).ToHashSet();
        var validated = CapaRcaValidation.Validate(row.Method, input.Data, known);
        if (validated.IsFailure) return Result<CapaRcaAnalysisView>.Fail(validated.Error);
        row.Title = title; row.Status = status; row.DataJson = validated.Value.DataJson;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateAnalysisAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CapaRcaAnalysisView>.Fail(Errors.Conflict("RCA analysis changed concurrently; refresh and retry.")); }
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.rca-analysis.updated", "capa", row.CapaId,
            $"{row.Method}:{row.AnalysisId};status={status}", ct);
        return Result<CapaRcaAnalysisView>.Ok(ToAnalysisView(row));
    }

    private static string? NormalizeAnalysisStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return null;
        return new[] { "Draft", "Active", "Completed" }.FirstOrDefault(s => string.Equals(s, status.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    // ---- Root causes ----
    public async Task<Result<IReadOnlyList<CapaRootCauseView>>> ListRootCausesAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaRootCauseView>>.Fail(Errors.Forbidden());
        var capa = await LoadCapaAsync(ctx, capaId, ct);
        if (capa.IsFailure) return Result<IReadOnlyList<CapaRootCauseView>>.Fail(capa.Error);
        var rows = await store.ListRootCausesAsync(ctx.OrgId, capaId, ct);
        return Result<IReadOnlyList<CapaRootCauseView>>.Ok(await ToRootCauseViewsAsync(ctx.OrgId, rows, ct));
    }

    public async Task<Result<CapaRootCauseView>> CreateRootCauseAsync(
        MembershipContext ctx, Guid capaId, CapaRootCauseInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaRootCauseView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaRootCauseView>.Fail(writable.Error);
        var capa = await LoadCapaAsync(ctx, capaId, ct);
        if (capa.IsFailure) return Result<CapaRootCauseView>.Fail(capa.Error);
        if (capa.Value.Status is not (CapaStatuses.UnderInvestigation or CapaStatuses.RootCauseReview or CapaStatuses.Reopened))
            return Result<CapaRootCauseView>.Fail(Errors.Conflict("Root causes can only be proposed during an active investigation or root cause review."));
        var inv = input.InvestigationId.HasValue
            ? await store.GetInvestigationAsync(ctx.OrgId, input.InvestigationId.Value, ct)
            : await store.GetLatestInvestigationAsync(ctx.OrgId, capaId, ct);
        if (inv is null || inv.CapaId != capaId)
            return Result<CapaRootCauseView>.Fail(Errors.Validation("An investigation belonging to this CAPA is required."));
        if (inv.Status is CapaInvestigationStatuses.Concluded or CapaInvestigationStatuses.Inconclusive or CapaInvestigationStatuses.Cancelled)
            return Result<CapaRootCauseView>.Fail(Errors.Conflict("Finalized investigations cannot gain new root causes."));
        var validated = await ValidateRootCauseInputAsync(ctx, capaId, input, ct);
        if (validated.IsFailure) return Result<CapaRootCauseView>.Fail(validated.Error);
        var v = validated.Value;
        var existing = await store.ListRootCausesAsync(ctx.OrgId, capaId, ct);
        var reference = CapaSupport.BlankToNull(input.Reference) ?? $"RC-{existing.Count(r => r.InvestigationId == inv.InvestigationId) + 1:00}";
        if (reference.Length > 80) return Result<CapaRootCauseView>.Fail(Errors.Validation("Root cause reference is limited to 80 characters."));
        var now = clock.UtcNow;
        var row = new CapaRootCause
        {
            RootCauseId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = capaId, InvestigationId = inv.InvestigationId,
            Reference = reference, Description = v.Description, Category = v.Category,
            ProcessReference = v.ProcessReference, EquipmentId = v.EquipmentId,
            MaterialReference = v.MaterialReference, ProductionOperation = v.ProductionOperation,
            CompetencyReference = v.CompetencyReference, HowItExplains = v.HowItExplains,
            SupportingEvidenceIdsJson = CapaSupport.SerializeGuidList(v.SupportingIds),
            ContradictoryEvidenceIdsJson = CapaSupport.SerializeGuidList(v.ContradictoryIds),
            AlternativeExplanations = v.AlternativeExplanations, ReproductionTestingNotes = v.ReproductionTestingNotes ?? string.Empty,
            NecessaryContributingFactors = v.NecessaryContributingFactors ?? string.Empty, SufficientJustification = v.SufficientJustification,
            Status = CapaRootCauseStatuses.Proposed, ProposedByMembershipId = ctx.MembershipId, ProposedAtUtc = now
        };
        await store.AddRootCauseAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.root-cause.proposed", "capa", capaId,
            $"rootCause={row.RootCauseId};{reference};{row.Category}", ct);
        await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.rootcause.proposed",
            capaId, capa.Value.Reference, capa.Value.Status, row.Reference, ct);
        return Result<CapaRootCauseView>.Ok((await ToRootCauseViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaRootCauseView>> UpdateRootCauseAsync(
        MembershipContext ctx, Guid rootCauseId, CapaRootCauseInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaRootCauseView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaRootCauseView>.Fail(writable.Error);
        var row = await store.GetRootCauseAsync(ctx.OrgId, rootCauseId, ct);
        if (row is null) return Result<CapaRootCauseView>.Fail(Errors.NotFound("capa-root-cause", rootCauseId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaRootCauseView>.Fail(capa.Error);
        if (row.Status is not (CapaRootCauseStatuses.Proposed or CapaRootCauseStatuses.UnderReview))
            return Result<CapaRootCauseView>.Fail(Errors.Conflict("Only a proposed or under-review root cause can be edited."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaRootCauseView>.Fail(Errors.Conflict("Root cause changed concurrently; refresh and retry."));
        if (row.ProposedByMembershipId != ctx.MembershipId && !ctx.IsOwner && !ctx.Has("capa.rootcause.review"))
            return Result<CapaRootCauseView>.Fail(Errors.Forbidden("Only the proposer or an authorized root-cause reviewer can edit this cause."));
        var validated = await ValidateRootCauseInputAsync(ctx, row.CapaId, input, ct);
        if (validated.IsFailure) return Result<CapaRootCauseView>.Fail(validated.Error);
        var v = validated.Value;
        if (input.Reference is not null)
        {
            var reference = CapaSupport.Trim(input.Reference);
            if (reference.Length is < 2 or > 80) return Result<CapaRootCauseView>.Fail(Errors.Validation("Root cause reference must be 2-80 characters."));
            row.Reference = reference;
        }
        row.Description = v.Description; row.Category = v.Category; row.ProcessReference = v.ProcessReference;
        row.EquipmentId = v.EquipmentId; row.MaterialReference = v.MaterialReference;
        row.ProductionOperation = v.ProductionOperation; row.CompetencyReference = v.CompetencyReference;
        row.HowItExplains = v.HowItExplains; row.SupportingEvidenceIdsJson = CapaSupport.SerializeGuidList(v.SupportingIds);
        row.ContradictoryEvidenceIdsJson = CapaSupport.SerializeGuidList(v.ContradictoryIds);
        row.AlternativeExplanations = v.AlternativeExplanations; row.ReproductionTestingNotes = v.ReproductionTestingNotes ?? string.Empty;
        row.NecessaryContributingFactors = v.NecessaryContributingFactors ?? string.Empty;
        row.SufficientJustification = v.SufficientJustification;
        row.Status = CapaRootCauseStatuses.Proposed; row.SubmittedAtUtc = null;
        row.ReviewerMembershipId = null; row.ValidatedAtUtc = null; row.ValidationNote = null;
        await store.UpdateRootCauseAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.root-cause.updated", "capa", row.CapaId,
            $"rootCause={row.RootCauseId}", ct);
        return Result<CapaRootCauseView>.Ok((await ToRootCauseViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaRootCauseView>> SubmitRootCauseAsync(
        MembershipContext ctx, Guid rootCauseId, string? expectedRowVersion = null, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaRootCauseView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaRootCauseView>.Fail(writable.Error);
        var row = await store.GetRootCauseAsync(ctx.OrgId, rootCauseId, ct);
        if (row is null) return Result<CapaRootCauseView>.Fail(Errors.NotFound("capa-root-cause", rootCauseId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaRootCauseView>.Fail(capa.Error);
        if (row.Status != CapaRootCauseStatuses.Proposed)
            return Result<CapaRootCauseView>.Fail(Errors.Conflict("Only a proposed root cause can be submitted for review."));
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion))
            return Result<CapaRootCauseView>.Fail(Errors.Conflict("Root cause changed concurrently; refresh and retry."));
        if (CapaSupport.ParseGuidList(row.SupportingEvidenceIdsJson).Count == 0)
            return Result<CapaRootCauseView>.Fail(Errors.Validation("At least one supporting evidence reference is required."));
        row.Status = CapaRootCauseStatuses.UnderReview; row.SubmittedAtUtc = clock.UtcNow;
        await store.UpdateRootCauseAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.root-cause.submitted", "capa", row.CapaId,
            $"rootCause={row.RootCauseId}", ct);
        await CapaSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "capa.rootcause.review",
            NotificationEvents.CapaRootCauseProposed, "capa-root-cause", row.RootCauseId, capa.Value.CaseId,
            ctx.MembershipId, $"cause-submit:{row.RootCauseId}:{row.SubmittedAtUtc:O}", ct, uow);
        return Result<CapaRootCauseView>.Ok((await ToRootCauseViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaRootCauseView>> ReviewRootCauseAsync(
        MembershipContext ctx, Guid rootCauseId, CapaRootCauseReviewRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.rootcause.review")) return Result<CapaRootCauseView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaRootCauseView>.Fail(writable.Error);
        var row = await store.GetRootCauseAsync(ctx.OrgId, rootCauseId, ct);
        if (row is null) return Result<CapaRootCauseView>.Fail(Errors.NotFound("capa-root-cause", rootCauseId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaRootCauseView>.Fail(capa.Error);
        if (row.Status != CapaRootCauseStatuses.UnderReview)
            return Result<CapaRootCauseView>.Fail(Errors.Conflict("Only a root cause under review can be validated."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaRootCauseView>.Fail(Errors.Conflict("Root cause changed concurrently; refresh and retry."));
        if (row.ProposedByMembershipId == ctx.MembershipId && !ctx.IsOwner)
            return Result<CapaRootCauseView>.Fail(Errors.Forbidden("Root cause validation requires a reviewer other than the proposer."));
        var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
        var inv = await store.GetInvestigationAsync(ctx.OrgId, row.InvestigationId, ct);
        if (settings is { RequireIndependentRootCauseReview: true } && inv is not null
            && inv.LeadInvestigatorMembershipId == ctx.MembershipId && !ctx.IsOwner)
            return Result<CapaRootCauseView>.Fail(Errors.Forbidden("Independent root cause review requires a reviewer other than the investigation lead."));
        var decision = CapaSupport.BlankToNull(input.Decision);
        var note = CapaSupport.Trim(input.Note);
        if (decision is null) return Result<CapaRootCauseView>.Fail(Errors.Validation("Decision must be Approve or Reject."));
        if (string.Equals(decision, "Approve", StringComparison.OrdinalIgnoreCase))
        {
            if (note.Length > 2000) return Result<CapaRootCauseView>.Fail(Errors.Validation("Validation note is limited to 2000 characters."));
            row.Status = CapaRootCauseStatuses.Verified;
        }
        else if (string.Equals(decision, "Reject", StringComparison.OrdinalIgnoreCase))
        {
            if (note.Length is < 3 or > 2000) return Result<CapaRootCauseView>.Fail(Errors.Validation("Rejection note is required (3-2000 characters)."));
            row.Status = CapaRootCauseStatuses.Rejected;
        }
        else return Result<CapaRootCauseView>.Fail(Errors.Validation("Decision must be Approve or Reject."));
        row.ReviewerMembershipId = ctx.MembershipId; row.ValidatedAtUtc = clock.UtcNow;
        row.ValidationNote = CapaSupport.BlankToNull(input.Note);
        await store.UpdateRootCauseAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.root-cause.reviewed", "capa", row.CapaId,
            $"rootCause={row.RootCauseId};decision={decision};status={row.Status}", ct, reason: CapaSupport.BlankToNull(input.Note));
        await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId,
            row.Status == CapaRootCauseStatuses.Verified ? "capa.rootcause.approved" : "capa.rootcause.rejected",
            row.CapaId, capa.Value.Reference, capa.Value.Status, row.Reference, ct);
        await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId, row.ProposedByMembershipId,
            row.Status == CapaRootCauseStatuses.Verified ? NotificationEvents.CapaRootCauseApproved : NotificationEvents.CapaRootCauseRejected,
            "capa-root-cause", row.RootCauseId, capa.Value.CaseId, ctx.MembershipId,
            $"cause-review:{row.RootCauseId}:{row.Status}", ct, uow);
        return Result<CapaRootCauseView>.Ok((await ToRootCauseViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaRootCauseView>> SupersedeRootCauseAsync(
        MembershipContext ctx, Guid rootCauseId, CapaSupersedeRootCauseRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage") && !ctx.Has("capa.rootcause.review"))
            return Result<CapaRootCauseView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaRootCauseView>.Fail(writable.Error);
        var row = await store.GetRootCauseAsync(ctx.OrgId, rootCauseId, ct);
        if (row is null) return Result<CapaRootCauseView>.Fail(Errors.NotFound("capa-root-cause", rootCauseId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaRootCauseView>.Fail(capa.Error);
        if (row.Status is not (CapaRootCauseStatuses.Supported or CapaRootCauseStatuses.Verified or CapaRootCauseStatuses.UnderReview or CapaRootCauseStatuses.Proposed))
            return Result<CapaRootCauseView>.Fail(Errors.Conflict("Only a non-superseded root cause can be superseded."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaRootCauseView>.Fail(Errors.Conflict("Root cause changed concurrently; refresh and retry."));
        if (input.SupersededByRootCauseId == rootCauseId || input.SupersededByRootCauseId == Guid.Empty)
            return Result<CapaRootCauseView>.Fail(Errors.Validation("Superseding root cause must be a different root cause."));
        var replacement = await store.GetRootCauseAsync(ctx.OrgId, input.SupersededByRootCauseId, ct);
        if (replacement is null || replacement.CapaId != row.CapaId)
            return Result<CapaRootCauseView>.Fail(Errors.Validation("Superseding root cause does not belong to this CAPA."));
        var note = CapaSupport.Trim(input.Note);
        if (note.Length is < 3 or > 2000) return Result<CapaRootCauseView>.Fail(Errors.Validation("Supersession note is required (3-2000 characters)."));
        row.Status = CapaRootCauseStatuses.Superseded; row.SupersededByRootCauseId = replacement.RootCauseId;
        row.ReviewerMembershipId = ctx.MembershipId; row.ValidatedAtUtc = clock.UtcNow; row.ValidationNote = note;
        await store.UpdateRootCauseAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.root-cause.superseded", "capa", row.CapaId,
            $"rootCause={row.RootCauseId};by={replacement.RootCauseId}", ct, reason: note);
        return Result<CapaRootCauseView>.Ok((await ToRootCauseViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    private sealed record ValidatedRootCause(
        string Description, string Category, string? ProcessReference, Guid? EquipmentId,
        string? MaterialReference, string? ProductionOperation, string? CompetencyReference,
        string HowItExplains, List<Guid> SupportingIds, List<Guid> ContradictoryIds,
        string AlternativeExplanations, string? ReproductionTestingNotes,
        string? NecessaryContributingFactors, string SufficientJustification);

    private async Task<Result<ValidatedRootCause>> ValidateRootCauseInputAsync(
        MembershipContext ctx, Guid capaId, CapaRootCauseInput input, CancellationToken ct)
    {
        var description = CapaSupport.Trim(input.Description);
        if (description.Length is < 5 or > 2000) return Result<ValidatedRootCause>.Fail(Errors.Validation("Root cause description is required (5-2000 characters)."));
        var category = CapaRootCauseCategories.All.FirstOrDefault(c => string.Equals(c, input.Category?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (category is null) return Result<ValidatedRootCause>.Fail(Errors.Validation("Unknown root cause category."));
        var how = CapaSupport.Trim(input.HowItExplains);
        if (how.Length is < 10 or > 3000) return Result<ValidatedRootCause>.Fail(Errors.Validation("Explain how the cause produced the problem (10-3000 characters)."));
        var alternatives = CapaSupport.Trim(input.AlternativeExplanations);
        if (alternatives.Length is < 3 or > 2000) return Result<ValidatedRootCause>.Fail(Errors.Validation("Record alternative explanations evaluated (3-2000 characters)."));
        var justification = CapaSupport.Trim(input.SufficientJustification);
        if (justification.Length is < 10 or > 3000) return Result<ValidatedRootCause>.Fail(Errors.Validation("Sufficient justification is required (10-3000 characters)."));
        if ((input.ReproductionTestingNotes?.Length ?? 0) > 2000 || (input.NecessaryContributingFactors?.Length ?? 0) > 2000
            || (input.ProcessReference?.Length ?? 0) > 300 || (input.MaterialReference?.Length ?? 0) > 300
            || (input.ProductionOperation?.Length ?? 0) > 300 || (input.CompetencyReference?.Length ?? 0) > 300)
            return Result<ValidatedRootCause>.Fail(Errors.Validation("Root cause reference fields exceed allowed length."));
        var supporting = (input.SupportingEvidenceIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        var contradictory = (input.ContradictoryEvidenceIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        if (supporting.Count == 0)
            return Result<ValidatedRootCause>.Fail(Errors.Validation("At least one supporting evidence reference is required to propose a root cause."));
        var evidenceError = await ValidateEvidenceIdsAsync(ctx.OrgId, capaId, supporting, ct)
            ?? await ValidateEvidenceIdsAsync(ctx.OrgId, capaId, contradictory, ct);
        if (evidenceError is not null) return Result<ValidatedRootCause>.Fail(evidenceError);
        return Result<ValidatedRootCause>.Ok(new ValidatedRootCause(
            description, category, CapaSupport.BlankToNull(input.ProcessReference), input.EquipmentId,
            CapaSupport.BlankToNull(input.MaterialReference), CapaSupport.BlankToNull(input.ProductionOperation),
            CapaSupport.BlankToNull(input.CompetencyReference), how, supporting, contradictory,
            alternatives, CapaSupport.BlankToNull(input.ReproductionTestingNotes),
            CapaSupport.BlankToNull(input.NecessaryContributingFactors), justification));
    }

    // ---- Contributing factors ----
    public async Task<Result<IReadOnlyList<CapaContributingFactorView>>> ListContributingFactorsAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaContributingFactorView>>.Fail(Errors.Forbidden());
        var capa = await LoadCapaAsync(ctx, capaId, ct);
        if (capa.IsFailure) return Result<IReadOnlyList<CapaContributingFactorView>>.Fail(capa.Error);
        var rows = await store.ListContributingFactorsAsync(ctx.OrgId, capaId, ct);
        return Result<IReadOnlyList<CapaContributingFactorView>>.Ok(rows.Select(r => new CapaContributingFactorView(
            r.FactorId, r.CapaId, r.RootCauseId, r.InvestigationId, r.Category, r.Description,
            CapaSupport.ParseGuidList(r.EvidenceIdsJson), r.Necessary, r.Status, r.CreatedByMembershipId,
            r.CreatedAtUtc, r.ReviewedByMembershipId, r.ReviewedAtUtc,
            RowVersionCodec.ToToken(r.RowVersion) ?? string.Empty)).ToList());
    }

    public async Task<Result<CapaContributingFactorView>> CreateContributingFactorAsync(
        MembershipContext ctx, Guid capaId, CapaContributingFactorInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaContributingFactorView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaContributingFactorView>.Fail(writable.Error);
        var capa = await LoadCapaAsync(ctx, capaId, ct);
        if (capa.IsFailure) return Result<CapaContributingFactorView>.Fail(capa.Error);
        if (!CapaStatuses.IsOpen(capa.Value.Status)) return Result<CapaContributingFactorView>.Fail(Errors.Conflict("Closed CAPAs cannot gain contributing factors."));
        var inv = input.InvestigationId.HasValue
            ? await store.GetInvestigationAsync(ctx.OrgId, input.InvestigationId.Value, ct)
            : await store.GetLatestInvestigationAsync(ctx.OrgId, capaId, ct);
        if (inv is null || inv.CapaId != capaId)
            return Result<CapaContributingFactorView>.Fail(Errors.Validation("An investigation belonging to this CAPA is required."));
        if (input.RootCauseId.HasValue)
        {
            var cause = await store.GetRootCauseAsync(ctx.OrgId, input.RootCauseId.Value, ct);
            if (cause is null || cause.CapaId != capaId)
                return Result<CapaContributingFactorView>.Fail(Errors.Validation("Root cause does not belong to this CAPA."));
        }
        var category = CapaRootCauseCategories.All.FirstOrDefault(c => string.Equals(c, input.Category?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (category is null) return Result<CapaContributingFactorView>.Fail(Errors.Validation("Unknown contributing factor category."));
        var description = CapaSupport.Trim(input.Description);
        if (description.Length is < 5 or > 1000) return Result<CapaContributingFactorView>.Fail(Errors.Validation("Contributing factor description is required (5-1000 characters)."));
        var evidenceIds = (input.EvidenceIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        var evidenceError = await ValidateEvidenceIdsAsync(ctx.OrgId, capaId, evidenceIds, ct);
        if (evidenceError is not null) return Result<CapaContributingFactorView>.Fail(evidenceError);
        var row = new CapaContributingFactor
        {
            FactorId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = capaId, RootCauseId = input.RootCauseId,
            InvestigationId = inv.InvestigationId, Category = category, Description = description,
            EvidenceIdsJson = CapaSupport.SerializeGuidList(evidenceIds), Necessary = input.Necessary,
            Status = "Proposed", CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await store.AddContributingFactorAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.contributing-factor.created", "capa", capaId,
            $"factor={row.FactorId};{category}", ct);
        return Result<CapaContributingFactorView>.Ok(new CapaContributingFactorView(
            row.FactorId, row.CapaId, row.RootCauseId, row.InvestigationId, row.Category, row.Description,
            CapaSupport.ParseGuidList(row.EvidenceIdsJson), row.Necessary, row.Status,
            row.CreatedByMembershipId, row.CreatedAtUtc, null, null,
            RowVersionCodec.ToToken(row.RowVersion) ?? string.Empty));
    }

    public async Task<Result<CapaContributingFactorView>> ReviewContributingFactorAsync(
        MembershipContext ctx, Guid factorId, CapaFactorReviewRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.rootcause.review") && !ctx.Has("capa.review"))
            return Result<CapaContributingFactorView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaContributingFactorView>.Fail(writable.Error);
        var row = await store.GetContributingFactorAsync(ctx.OrgId, factorId, ct);
        if (row is null) return Result<CapaContributingFactorView>.Fail(Errors.NotFound("capa-contributing-factor", factorId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaContributingFactorView>.Fail(capa.Error);
        if (row.Status != "Proposed") return Result<CapaContributingFactorView>.Fail(Errors.Conflict("Only a proposed contributing factor can be reviewed."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaContributingFactorView>.Fail(Errors.Conflict("Contributing factor changed concurrently; refresh and retry."));
        if (row.CreatedByMembershipId == ctx.MembershipId && !ctx.IsOwner)
            return Result<CapaContributingFactorView>.Fail(Errors.Forbidden("Review requires a member other than the contributor."));
        var decision = CapaSupport.Trim(input.Decision);
        if (string.Equals(decision, "Confirm", StringComparison.OrdinalIgnoreCase)) row.Status = "Confirmed";
        else if (string.Equals(decision, "Reject", StringComparison.OrdinalIgnoreCase)) row.Status = "Rejected";
        else return Result<CapaContributingFactorView>.Fail(Errors.Validation("Decision must be Confirm or Reject."));
        row.ReviewedByMembershipId = ctx.MembershipId; row.ReviewedAtUtc = clock.UtcNow;
        await store.UpdateContributingFactorAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.contributing-factor.reviewed", "capa", row.CapaId,
            $"factor={row.FactorId};status={row.Status}", ct);
        return Result<CapaContributingFactorView>.Ok(new CapaContributingFactorView(
            row.FactorId, row.CapaId, row.RootCauseId, row.InvestigationId, row.Category, row.Description,
            CapaSupport.ParseGuidList(row.EvidenceIdsJson), row.Necessary, row.Status,
            row.CreatedByMembershipId, row.CreatedAtUtc, row.ReviewedByMembershipId, row.ReviewedAtUtc,
            RowVersionCodec.ToToken(row.RowVersion) ?? string.Empty));
    }

    // ---- Mapping ----
    private async Task<IReadOnlyList<CapaInvestigationView>> ToInvestigationViewsAsync(
        Guid orgId, IReadOnlyList<CapaInvestigation> rows, CancellationToken ct)
    {
        var names = await store.GetMemberNamesAsync(orgId, rows.SelectMany(r => new[]
        {
            r.LeadInvestigatorMembershipId, r.SubmittedByMembershipId ?? Guid.Empty,
            r.ApprovedByMembershipId ?? Guid.Empty, r.ReviewerMembershipId ?? Guid.Empty,
            r.CreatedByMembershipId
        }).ToList(), ct);
        return rows.Select(r => new CapaInvestigationView(
            r.InvestigationId, r.CapaId, r.Status, r.Objective, CapaSupport.ParseStringList(r.MainQuestionsJson),
            r.ScopeSummary, r.RequiredEvidence, r.StartDate, r.TargetCompletionDate,
            r.LeadInvestigatorMembershipId, names.GetValueOrDefault(r.LeadInvestigatorMembershipId),
            r.ReviewerMembershipId, r.ReviewerMembershipId.HasValue ? names.GetValueOrDefault(r.ReviewerMembershipId.Value) : null,
            r.ConclusionOutcome, r.ConfirmedProblem, r.ScopeConclusion, r.ImpactConclusion,
            r.VerifiedRootCauseSummary, r.ContributingFactorsSummary, r.UnresolvedUncertainties,
            CapaSupport.ParseGuidList(r.SupportingEvidenceIdsJson), CapaSupport.ParseGuidList(r.ContradictoryEvidenceIdsJson),
            r.RecommendedActionAreas, r.SubmittedByMembershipId, r.SubmittedAtUtc,
            r.ApprovedByMembershipId, r.ApprovedAtUtc, r.ReviewNote, r.CreatedByMembershipId,
            r.CreatedAtUtc, r.UpdatedAtUtc, RowVersionCodec.ToToken(r.RowVersion) ?? string.Empty)).ToList();
    }

    private async Task<IReadOnlyList<CapaEvidenceView>> ToEvidenceViewsAsync(
        Guid orgId, IReadOnlyList<CapaEvidence> rows, CancellationToken ct)
    {
        var names = await store.GetMemberNamesAsync(orgId, rows.Select(r => r.UploadedByMembershipId).ToList(), ct);
        return rows.Select(e => new CapaEvidenceView(
            e.EvidenceId, e.CapaId, e.InvestigationId, e.ActivityId, e.ActionId, e.FindingId,
            e.RootCauseId, e.CheckId, e.Category, e.Title, e.Description, e.SourceReference,
            e.FileName, e.ContentType, e.SizeBytes, e.Sha256, e.UploadedByMembershipId,
            names.GetValueOrDefault(e.UploadedByMembershipId), e.UploadedAtUtc, e.Version)).ToList();
    }

    private async Task<IReadOnlyList<CapaFindingView>> ToFindingViewsAsync(
        Guid orgId, IReadOnlyList<CapaFinding> rows, CancellationToken ct)
    {
        var names = await store.GetMemberNamesAsync(orgId, rows.SelectMany(r => new[]
        {
            r.SubmittedByMembershipId ?? Guid.Empty, r.ReviewedByMembershipId ?? Guid.Empty, r.CreatedByMembershipId
        }).ToList(), ct);
        return rows.Select(f => new CapaFindingView(
            f.FindingId, f.CapaId, f.InvestigationId, f.Reference, f.Description, f.Category, f.Confidence,
            CapaSupport.ParseGuidList(f.EvidenceIdsJson), CapaSupport.ParseStringList(f.SourceRecordsJson),
            f.Status, f.SubmittedByMembershipId, f.SubmittedAtUtc, f.ReviewedByMembershipId,
            f.ReviewedByMembershipId.HasValue ? names.GetValueOrDefault(f.ReviewedByMembershipId.Value) : null,
            f.ReviewedAtUtc, f.ReviewNote, f.CreatedByMembershipId, f.CreatedAtUtc, f.UpdatedAtUtc,
            RowVersionCodec.ToToken(f.RowVersion) ?? string.Empty)).ToList();
    }

    private static CapaRcaAnalysisView ToAnalysisView(CapaRcaAnalysis a) => new(
        a.AnalysisId, a.CapaId, a.InvestigationId, a.Method, a.MethodVersion, a.Title,
        CapaSupport.ParseElement(a.DataJson), a.Status, a.CreatedByMembershipId, a.CreatedAtUtc,
        a.UpdatedAtUtc, RowVersionCodec.ToToken(a.RowVersion) ?? string.Empty);

    private async Task<IReadOnlyList<CapaRootCauseView>> ToRootCauseViewsAsync(
        Guid orgId, IReadOnlyList<CapaRootCause> rows, CancellationToken ct)
    {
        var names = await store.GetMemberNamesAsync(orgId, rows.SelectMany(r => new[]
        {
            r.ProposedByMembershipId, r.ReviewerMembershipId ?? Guid.Empty
        }).ToList(), ct);
        return rows.Select(r => new CapaRootCauseView(
            r.RootCauseId, r.CapaId, r.InvestigationId, r.Reference, r.Description, r.Category,
            r.ProcessReference, r.EquipmentId, r.MaterialReference, r.ProductionOperation,
            r.CompetencyReference, r.HowItExplains, CapaSupport.ParseGuidList(r.SupportingEvidenceIdsJson),
            CapaSupport.ParseGuidList(r.ContradictoryEvidenceIdsJson), r.AlternativeExplanations,
            r.ReproductionTestingNotes ?? string.Empty, r.NecessaryContributingFactors ?? string.Empty,
            r.SufficientJustification, r.Status, r.ProposedByMembershipId,
            names.GetValueOrDefault(r.ProposedByMembershipId), r.ProposedAtUtc, r.SubmittedAtUtc,
            r.ReviewerMembershipId, r.ReviewerMembershipId.HasValue ? names.GetValueOrDefault(r.ReviewerMembershipId.Value) : null,
            r.ValidatedAtUtc, r.ValidationNote, r.SupersededByRootCauseId,
            RowVersionCodec.ToToken(r.RowVersion) ?? string.Empty)).ToList();
    }
}
