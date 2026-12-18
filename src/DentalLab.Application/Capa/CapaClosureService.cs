// Module 08: recurrence monitors, server-calculated closure readiness,
// independent closure approval and controlled reopening. Closure checks are
// recomputed from persisted records at request and approval; a frontend flag
// can never bypass them. Historical closure/reopening records are append-only.

using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Capa.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Capa;
using DentalLab.Domain.Common;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Capa;

public sealed class CapaClosureService(
    ICapaStore store,
    IAdvancedQualityStore qualityStore,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    NotificationService notifications,
    IOutboxWriter outbox,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private sealed record ClosureComputation(
        List<CapaClosureRequirementView> Requirements,
        Guid? FinalRiskAssessmentId,
        string EffectivenessSummary);

    private async Task<Result<CapaRecord>> LoadCapaAsync(MembershipContext ctx, Guid capaId, CancellationToken ct)
    {
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<CapaRecord>.Fail(Errors.NotFound("capa", capaId.ToString()));
        if (ctx.BranchId.HasValue && capa.BranchId.HasValue && ctx.BranchId != capa.BranchId)
            return Result<CapaRecord>.Fail(Errors.Forbidden());
        return Result<CapaRecord>.Ok(capa);
    }

    private async Task<ClosureComputation> ComputeRequirementsAsync(
        Guid orgId, CapaRecord capa, CancellationToken ct)
    {
        var requirements = new List<CapaClosureRequirementView>();
        var settings = await store.GetSettingsAsync(orgId, ct);
        var statement = await store.GetLatestProblemStatementAsync(orgId, capa.CapaId, ct);
        var sources = await store.ListSourcesAsync(orgId, capa.CapaId, ct);
        var scopes = await store.ListScopeAssessmentsAsync(orgId, capa.CapaId, ct);
        var impacts = await store.ListImpactsAsync(orgId, capa.CapaId, ct);
        var assessments = await store.ListRiskAssessmentsAsync(orgId, capa.CapaId, ct);
        var containments = await store.ListContainmentsAsync(orgId, capa.CapaId, ct);
        var investigations = await store.ListInvestigationsAsync(orgId, capa.CapaId, ct);
        var rootCauses = await store.ListRootCausesAsync(orgId, capa.CapaId, ct);
        var actions = await store.ListActionsAsync(orgId, capa.CapaId, null, ct);
        var plans = await store.ListEffectivenessPlansAsync(orgId, capa.CapaId, ct);
        var checks = await store.ListEffectivenessChecksAsync(orgId, capa.CapaId, ct);
        var evidence = await store.ListEvidenceAsync(orgId, capa.CapaId, null, null, ct);

        requirements.Add(new("problem-statement-approved",
            statement is not null && capa.ProblemStatementApprovedAtUtc.HasValue,
            statement is null ? "No structured problem statement recorded."
                : capa.ProblemStatementApprovedAtUtc.HasValue ? "Problem statement approved."
                : "Problem statement awaits approval.",
            "capa-problem-statement", statement?.StatementId));
        requirements.Add(new("source-linked", sources.Count > 0,
            sources.Count > 0 ? $"{sources.Count} source reference(s) preserved." : "At least one source reference is required.",
            "capa-source", null));
        var latestScope = scopes.OrderByDescending(s => s.Version).FirstOrDefault();
        requirements.Add(new("scope-completed", latestScope is { Status: "Completed" },
            latestScope is null ? "Scope assessment is missing." : latestScope.Status == "Completed" ? "Scope assessment completed."
                : "Scope assessment is still a draft.", "capa-scope", latestScope?.ScopeId));
        requirements.Add(new("impact-assessed", impacts.Count > 0,
            impacts.Count > 0 ? "Impact assessment recorded." : "Record at least one structured impact assessment.",
            "capa-impact", impacts.OrderByDescending(i => i.Version).FirstOrDefault()?.ImpactId));
        var initialApproved = assessments.Where(a => a.Status == CapaRiskAssessmentStatuses.Approved
            && a.Kind is CapaRiskAssessmentKinds.Initial or CapaRiskAssessmentKinds.AfterContainment).ToList();
        requirements.Add(new("initial-risk-approved", initialApproved.Count > 0,
            initialApproved.Count > 0 ? "Initial/current risk assessment approved." : "An approved Initial or post-containment risk assessment is required.",
            "capa-risk-assessment", initialApproved.OrderByDescending(a => a.ReviewedAtUtc).FirstOrDefault()?.AssessmentId));

        var failedChecks = checks.Where(c => c.ReviewedAtUtc.HasValue && c.Result != CapaEffectivenessResults.Effective).ToList();
        var latestFailedAt = failedChecks.Count == 0 ? (DateTimeOffset?)null : failedChecks.Max(c => c.ReviewedAtUtc);
        var residualCandidates = assessments.Where(a => a.Status == CapaRiskAssessmentStatuses.Approved
            && a.Kind is CapaRiskAssessmentKinds.Residual or CapaRiskAssessmentKinds.Final).ToList();
        var latestResidual = residualCandidates.OrderByDescending(a => a.ReviewedAtUtc).FirstOrDefault();
        var residualFresh = latestResidual is not null && latestFailedAt is not null
            && latestResidual.ReviewedAtUtc < latestFailedAt;
        var residualCritical = latestResidual is not null && latestResidual.Category == CapaRiskCategories.Critical;
        requirements.Add(new("residual-risk-reviewed",
            latestResidual is not null && !residualFresh && !residualCritical,
            latestResidual is null ? "An approved Residual or Final risk assessment is required."
                : residualFresh ? "Residual risk must be reassessed after the latest failed effectiveness check."
                : residualCritical ? "Residual risk is Critical; reduce risk before closure."
                : $"Residual risk reviewed: {latestResidual.Category}.",
            "capa-risk-assessment", latestResidual?.AssessmentId));

        var containmentsDispositioned = true;
        var containmentIssues = new List<string>();
        var anyActiveHold = false;
        foreach (var c in containments)
        {
            if (c.Status is CapaContainmentStatuses.Completed or CapaContainmentStatuses.Released
                or CapaContainmentStatuses.Rejected or CapaContainmentStatuses.Superseded) continue;
            containmentsDispositioned = false;
            containmentIssues.Add($"{c.Reference} is {c.Status}");
        }
        if (containments.Count == 0 && string.Equals(capa.InitialRiskCategory ?? capa.CurrentRiskCategory, CapaRiskCategories.Critical, StringComparison.Ordinal))
        {
            containmentsDispositioned = false;
            containmentIssues.Add("Critical risk requires at least one containment action");
        }
        requirements.Add(new("containment-dispositioned", containmentsDispositioned,
            containmentsDispositioned ? (containments.Count == 0 ? "No containment required." : "Containment actions completed/dispositioned.")
                : string.Join("; ", containmentIssues), "capa-containment", null));

        var qualityHoldsHandled = true;
        foreach (var c in containments.Where(c => c.LinkedQualityHoldId.HasValue))
        {
            var hold = await qualityStore.GetHoldAsync(orgId, c.LinkedQualityHoldId!.Value, ct);
            if (hold is null || hold.Status is not (QualityPlanHoldStatus.Released or QualityPlanHoldStatus.Cancelled))
            {
                qualityHoldsHandled = false;
                anyActiveHold = true;
                break;
            }
        }
        requirements.Add(new("quality-holds-handled", qualityHoldsHandled,
            qualityHoldsHandled ? "No active CAPA-linked quality holds."
                : "A CAPA-linked Module 07 quality hold is still active; release it through the hold workflow first.",
            "quality-plan-hold", containments.FirstOrDefault(c => c.LinkedQualityHoldId.HasValue)?.LinkedQualityHoldId));

        var latestInvestigation = investigations.OrderByDescending(i => i.CreatedAtUtc).FirstOrDefault();
        var investigationConcluded = latestInvestigation is
        {
            Status: CapaInvestigationStatuses.Concluded, ApprovedAtUtc: not null
        };
        requirements.Add(new("investigation-concluded", investigationConcluded,
            latestInvestigation is null ? "No investigation recorded."
                : latestInvestigation.Status == CapaInvestigationStatuses.Concluded && latestInvestigation.ApprovedAtUtc.HasValue
                    ? "Investigation conclusion approved."
                    : $"Investigation status is {latestInvestigation.Status}; an approved Concluded investigation is required.",
            "capa-investigation", latestInvestigation?.InvestigationId));

        var verifiedCauses = rootCauses.Where(r => r.Status == CapaRootCauseStatuses.Verified).ToList();
        var pendingCauses = rootCauses.Where(r => r.Status is CapaRootCauseStatuses.Proposed or CapaRootCauseStatuses.UnderReview).ToList();
        var causesOk = verifiedCauses.Count > 0 && pendingCauses.Count == 0;
        requirements.Add(new("root-causes-verified", causesOk,
            verifiedCauses.Count == 0 ? "At least one verified root cause is required."
                : pendingCauses.Count > 0 ? "All proposed root causes must be reviewed before closure."
                : $"{verifiedCauses.Count} verified root cause(s).",
            "capa-root-cause", verifiedCauses.FirstOrDefault()?.RootCauseId));

        var effectiveActions = actions.Where(a => a.Status is not (CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected)).ToList();
        var unfinished = effectiveActions.Where(a => a.Status != CapaActionStatuses.Completed).ToList();
        var actionsOk = effectiveActions.Count > 0 && unfinished.Count == 0;
        requirements.Add(new("actions-completed", actionsOk,
            effectiveActions.Count == 0 ? "At least one corrective or preventive action is required."
                : unfinished.Count == 0 ? $"{effectiveActions.Count} required action(s) completed."
                : "Unfinished actions: " + string.Join(", ", unfinished.Select(a => $"{a.Title} ({a.Status})")),
            "capa-action", unfinished.FirstOrDefault()?.ActionId));

        var doneIds = effectiveActions.Select(a => a.ActionId).ToHashSet();
        var missingEvidence = effectiveActions.Where(a => a.RequiresEvidence
            && !evidence.Any(e => e.ActionId == a.ActionId)).ToList();
        requirements.Add(new("implementation-evidence", missingEvidence.Count == 0 && actionsOk,
            missingEvidence.Count > 0 ? "Missing implementation evidence: " + string.Join(", ", missingEvidence.Select(a => a.Title))
                : actionsOk ? "Implementation evidence present for evidence-required actions."
                : "Implementation evidence is evaluated once required actions complete.",
            "capa-evidence", missingEvidence.FirstOrDefault()?.ActionId));

        var changes = effectiveActions.Where(a => a.ChangeType != CapaChangeTypes.None).ToList();
        var changeIssues = changes.Where(a => a.ChangeStatus != CapaChangeStatuses.AppliedVerified || a.Status != CapaActionStatuses.Completed).ToList();
        requirements.Add(new("change-control-verified", changeIssues.Count == 0,
            changeIssues.Count == 0 ? (changes.Count == 0 ? "No operational change-control actions." : "All operational changes verified active by owning modules.")
                : "Unverified changes: " + string.Join(", ", changeIssues.Select(a => $"{a.Title} ({a.ChangeStatus})")),
            "capa-action", changeIssues.FirstOrDefault()?.ActionId));

        var coverageIssues = new List<string>();
        foreach (var action in effectiveActions.Where(a => a.Type == CapaActionTypes.Preventive && !string.IsNullOrWhiteSpace(a.PreventiveCoverageJson)))
        {
            var targets = ParseCoverageTargets(action.PreventiveCoverageJson);
            if (targets is null || targets.Any(t => !string.Equals(t.Status, "Verified", StringComparison.OrdinalIgnoreCase)))
                coverageIssues.Add(action.Title);
        }
        requirements.Add(new("preventive-coverage", coverageIssues.Count == 0,
            coverageIssues.Count == 0 ? "Preventive coverage targets verified."
                : "Preventive coverage incomplete: " + string.Join(", ", coverageIssues),
            "capa-action", effectiveActions.FirstOrDefault(a => coverageIssues.Contains(a.Title))?.ActionId));

        var requireEffectiveness = settings?.RequireEffectivenessVerification ?? true;
        var approvedPlan = plans.Where(p => p.Status is CapaEffectivenessPlanStatuses.Approved or CapaEffectivenessPlanStatuses.Active)
            .OrderByDescending(p => p.ApprovedAtUtc).FirstOrDefault();
        var pendingChecks = checks.Where(c => c.Status == "Submitted").ToList();
        var reviewedChecks = checks.Where(c => c.ReviewedAtUtc.HasValue).OrderByDescending(c => c.ReviewedAtUtc).ToList();
        var latestCheck = reviewedChecks.FirstOrDefault();
        string effectivenessSummary;
        bool effectivenessOk;
        if (!requireEffectiveness)
        {
            effectivenessOk = true;
            effectivenessSummary = "Effectiveness verification is disabled by organization policy.";
        }
        else if (approvedPlan is null)
        {
            effectivenessOk = false;
            effectivenessSummary = "An approved effectiveness plan is required.";
        }
        else if (pendingChecks.Count > 0)
        {
            effectivenessOk = false;
            effectivenessSummary = "An effectiveness check is awaiting independent review.";
        }
        else if (latestCheck is null)
        {
            effectivenessOk = false;
            effectivenessSummary = "No reviewed effectiveness check exists.";
        }
        else if (latestCheck.Result != CapaEffectivenessResults.Effective)
        {
            effectivenessOk = false;
            effectivenessSummary = $"Latest reviewed effectiveness result is {latestCheck.Result}; additional action is required.";
        }
        else if (latestCheck.ReviewedAtUtc < approvedPlan.ApprovedAtUtc)
        {
            effectivenessOk = false;
            effectivenessSummary = "Effectiveness check predates approval of the current effectiveness plan.";
        }
        else
        {
            effectivenessOk = true;
            effectivenessSummary = $"Effectiveness verified as Effective on {latestCheck.ReviewedAtUtc:yyyy-MM-dd}.";
        }
        requirements.Add(new("effectiveness-verified", effectivenessOk, effectivenessSummary,
            "capa-effectiveness-check", latestCheck?.CheckId));

        // A final/residual assessment is the closure's final risk reference; fall back to latest approved if policy disabled.
        var finalRiskId = latestResidual?.AssessmentId;
        var allSatisfied = requirements.All(r => r.Satisfied);
        return new ClosureComputation(requirements, finalRiskId,
            $"{effectivenessSummary} Actions completed: {effectiveActions.Count(a => a.Status == CapaActionStatuses.Completed)}/{effectiveActions.Count}; " +
            $"verified causes: {verifiedCauses.Count}.");
    }

    private static List<CapaPreventiveCoverageTarget>? ParseCoverageTargets(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Array) return null;
            var list = new List<CapaPreventiveCoverageTarget>();
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind != System.Text.Json.JsonValueKind.Object) return null;
                string key = "", label = "", status = ""; string? note = null;
                foreach (var p in item.EnumerateObject())
                {
                    if (string.Equals(p.Name, "targetKey", StringComparison.OrdinalIgnoreCase)) key = p.Value.GetString() ?? "";
                    else if (string.Equals(p.Name, "targetLabel", StringComparison.OrdinalIgnoreCase)) label = p.Value.GetString() ?? "";
                    else if (string.Equals(p.Name, "status", StringComparison.OrdinalIgnoreCase)) status = p.Value.GetString() ?? "";
                    else if (string.Equals(p.Name, "note", StringComparison.OrdinalIgnoreCase)) note = p.Value.GetString();
                }
                list.Add(new CapaPreventiveCoverageTarget(key, label, status, note));
            }
            return list;
        }
        catch (System.Text.Json.JsonException) { return null; }
    }

    public async Task<Result<CapaClosureReadinessView>> GetClosureReadinessAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<CapaClosureReadinessView>.Fail(Errors.Forbidden());
        var loaded = await LoadCapaAsync(ctx, capaId, ct);
        if (loaded.IsFailure) return Result<CapaClosureReadinessView>.Fail(loaded.Error);
        var capa = loaded.Value;
        var computed = await ComputeRequirementsAsync(ctx.OrgId, capa, ct);
        var pending = await store.GetPendingClosureAsync(ctx.OrgId, capaId, ct);
        var requirements = computed.Requirements.ToList();
        requirements.Add(new("no-pending-closure-request", pending is null,
            pending is null ? "No closure request is pending review." : "A closure request is already awaiting independent review.",
            "capa-closure-decision", pending?.DecisionId));
        var eligible = requirements.All(r => r.Satisfied) && CapaStatuses.IsOpen(capa.Status) && capa.Status != CapaStatuses.Reopened;
        if (!CapaStatuses.IsOpen(capa.Status)) eligible = false;
        var missing = requirements.Where(r => !r.Satisfied).Select(r => r.Summary).ToList();
        var summary = eligible ? "All closure prerequisites are satisfied."
            : !CapaStatuses.IsOpen(capa.Status) ? $"CAPA status is {capa.Status}; it cannot be closed." :
            "Closure blocked: " + string.Join(" ", missing.Take(6)) + (missing.Count > 6 ? $" (+{missing.Count - 6} more)" : "");
        return Result<CapaClosureReadinessView>.Ok(new CapaClosureReadinessView(
            capaId, eligible, summary, requirements, pending?.DecisionId, clock.UtcNow));
    }

    public async Task<Result<CapaClosureDecisionView>> RequestClosureAsync(
        MembershipContext ctx, Guid capaId, CapaClosureRequestInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaClosureDecisionView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaClosureDecisionView>.Fail(writable.Error);
        var loaded = await LoadCapaAsync(ctx, capaId, ct);
        if (loaded.IsFailure) return Result<CapaClosureDecisionView>.Fail(loaded.Error);
        var capa = loaded.Value;
        if (capa.Status is not (CapaStatuses.EffectivenessReview or CapaStatuses.ActionsCompleted or CapaStatuses.EffectivenessPending or CapaStatuses.EffectivenessMonitoring))
            return Result<CapaClosureDecisionView>.Fail(Errors.Conflict($"CAPA cannot be requested for closure in status {capa.Status}."));
        if (await store.GetPendingClosureAsync(ctx.OrgId, capaId, ct) is not null)
            return Result<CapaClosureDecisionView>.Fail(Errors.Conflict("A closure request is already awaiting review."));
        var computed = await ComputeRequirementsAsync(ctx.OrgId, capa, ct);
        if (computed.Requirements.Any(r => !r.Satisfied))
            return Result<CapaClosureDecisionView>.Fail(Errors.Conflict(
                "CAPA is not ready for closure: " + string.Join(" ", computed.Requirements.Where(r => !r.Satisfied).Select(r => r.Summary))));
        var summary = CapaSupport.Trim(input.Summary);
        if (summary.Length is < 5 or > 2000) return Result<CapaClosureDecisionView>.Fail(Errors.Validation("Closure summary is required (5-2000 characters)."));
        var effectivenessSummary = CapaSupport.Trim(input.EffectivenessSummary);
        if (effectivenessSummary.Length is < 5 or > 2000) return Result<CapaClosureDecisionView>.Fail(Errors.Validation("Effectiveness summary is required (5-2000 characters)."));
        if (input.UnresolvedLimitations is { Length: > 2000 } || input.PostClosureMonitoring is { Length: > 2000 })
            return Result<CapaClosureDecisionView>.Fail(Errors.Validation("Limitations and post-closure monitoring fields are limited to 2000 characters."));
        var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
        if ((settings?.RecurrenceMonitoringEnabled ?? true) && string.IsNullOrWhiteSpace(input.PostClosureMonitoring))
            return Result<CapaClosureDecisionView>.Fail(Errors.Validation("Post-closure recurrence monitoring description is required by organization policy."));
        Guid? finalRiskId = input.FinalRiskAssessmentId ?? computed.FinalRiskAssessmentId;
        if (finalRiskId.HasValue)
        {
            var assessment = await store.GetRiskAssessmentAsync(ctx.OrgId, finalRiskId.Value, ct);
            if (assessment is null || assessment.CapaId != capaId || assessment.Status != CapaRiskAssessmentStatuses.Approved
                || assessment.Kind is not (CapaRiskAssessmentKinds.Residual or CapaRiskAssessmentKinds.Final))
                return Result<CapaClosureDecisionView>.Fail(Errors.Validation("Final risk assessment must be an approved Residual or Final assessment of this CAPA."));
            finalRiskId = assessment.AssessmentId;
        }
        var now = clock.UtcNow;
        var row = new CapaClosureDecision
        {
            DecisionId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = capaId,
            Decision = CapaClosureDecisionTypes.Requested, PreviousStatus = capa.Status,
            RequestedByMembershipId = ctx.MembershipId, RequestedAtUtc = now, RequestSummary = summary,
            FinalRiskAssessmentId = finalRiskId, EffectivenessSummary = effectivenessSummary,
            UnresolvedLimitations = CapaSupport.Trim(input.UnresolvedLimitations),
            PostClosureMonitoring = CapaSupport.Trim(input.PostClosureMonitoring)
        };
        await store.AddClosureDecisionAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.closure.requested", "capa", capaId,
            $"decision={row.DecisionId};finalRisk={finalRiskId}", ct);
        await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.closure.requested", capaId,
            capa.Reference, capa.Status, null, ct);
        await CapaSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "capa.close",
            NotificationEvents.CapaClosureRequested, "capa-closure-decision", row.DecisionId, capa.CaseId,
            ctx.MembershipId, $"closure-request:{row.DecisionId}", ct, uow);
        return Result<CapaClosureDecisionView>.Ok(await ToDecisionViewAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<CapaClosureDecisionView>> ApproveClosureAsync(
        MembershipContext ctx, Guid capaId, CapaClosureDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.close")) return Result<CapaClosureDecisionView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaClosureDecisionView>.Fail(writable.Error);
        var loaded = await LoadCapaAsync(ctx, capaId, ct);
        if (loaded.IsFailure) return Result<CapaClosureDecisionView>.Fail(loaded.Error);
        var capa = loaded.Value;
        var pending = await store.GetPendingClosureAsync(ctx.OrgId, capaId, ct);
        if (pending is null) return Result<CapaClosureDecisionView>.Fail(Errors.Conflict("No pending closure request exists."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, pending.RowVersion))
            return Result<CapaClosureDecisionView>.Fail(Errors.Conflict("Closure request changed concurrently; refresh and retry."));
        if (pending.RequestedByMembershipId == ctx.MembershipId)
            return Result<CapaClosureDecisionView>.Fail(Errors.Forbidden("Closure approval requires a reviewer other than the requester."));
        var decision = CapaSupport.BlankToNull(input.Decision) ?? "Approve";
        if (string.Equals(decision, "Reject", StringComparison.OrdinalIgnoreCase))
        {
            var note = CapaSupport.Trim(input.Note);
            if (note.Length is < 3 or > 2000) return Result<CapaClosureDecisionView>.Fail(Errors.Validation("Rejection note is required (3-2000 characters)."));
            pending.Decision = CapaClosureDecisionTypes.Rejected; pending.ReviewerMembershipId = ctx.MembershipId;
            pending.ReviewedAtUtc = clock.UtcNow; pending.ReviewNote = note;
            await store.UpdateClosureDecisionAsync(pending, ct);
            await uow.SaveChangesAsync(ct);
            await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.closure.rejected", "capa", capaId,
                $"decision={pending.DecisionId}", ct, reason: note);
            await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.closure.rejected", capaId,
                capa.Reference, capa.Status, null, ct);
            await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId,
                pending.RequestedByMembershipId ?? Guid.Empty, NotificationEvents.CapaClosureRequested,
                "capa-closure-decision", pending.DecisionId, capa.CaseId, ctx.MembershipId,
                $"closure-rejected:{pending.DecisionId}", ct, uow);
            return Result<CapaClosureDecisionView>.Ok(await ToDecisionViewAsync(ctx.OrgId, pending, ct));
        }
        if (!string.Equals(decision, "Approve", StringComparison.OrdinalIgnoreCase))
            return Result<CapaClosureDecisionView>.Fail(Errors.Validation("Decision must be Approve or Reject."));
        // Recompute authoritative prerequisites at approval time.
        var computed = await ComputeRequirementsAsync(ctx.OrgId, capa, ct);
        if (computed.Requirements.Any(r => !r.Satisfied))
            return Result<CapaClosureDecisionView>.Fail(Errors.Conflict(
                "Closure prerequisites are no longer satisfied: " +
                string.Join(" ", computed.Requirements.Where(r => !r.Satisfied).Select(r => r.Summary))));
        if (!CapaStatusRules.CanTransition(capa.Status, CapaStatuses.Closed))
            return Result<CapaClosureDecisionView>.Fail(Errors.Conflict($"CAPA cannot close from status {capa.Status}."));
        var now = clock.UtcNow;
        await CapaSupport.TransitionAsync(store, capa, CapaStatuses.Closed, ctx.MembershipId, now,
            "Closure approved after all prerequisites passed.", ct, "capa-closure-decision", pending.DecisionId);
        capa.ClosedAtUtc = now; capa.ClosedByMembershipId = ctx.MembershipId;
        await store.UpdateCapaAsync(capa, ct);
        pending.Decision = CapaClosureDecisionTypes.Approved; pending.ReviewerMembershipId = ctx.MembershipId;
        pending.ReviewedAtUtc = now; pending.ReviewNote = CapaSupport.BlankToNull(input.Note);
        await store.UpdateClosureDecisionAsync(pending, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.closure.approved", "capa", capaId,
            $"decision={pending.DecisionId}", ct);
        await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.closed", capaId,
            capa.Reference, capa.Status, null, ct);
        await CapaSupport.NotifyMembershipsAsync(notifications, memberships, ctx.OrgId,
            [capa.OwnerMembershipId ?? Guid.Empty, capa.ResponsibleManagerMembershipId ?? Guid.Empty,
                pending.RequestedByMembershipId ?? Guid.Empty],
            NotificationEvents.CapaClosed, "capa", capaId, capa.CaseId, ctx.MembershipId,
            $"closed:{capa.ReopenedCount}:{now:O}", ct, uow);
        return Result<CapaClosureDecisionView>.Ok(await ToDecisionViewAsync(ctx.OrgId, pending, ct));
    }

    public async Task<Result<IReadOnlyList<CapaClosureDecisionView>>> ListDecisionsAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaClosureDecisionView>>.Fail(Errors.Forbidden());
        var loaded = await LoadCapaAsync(ctx, capaId, ct);
        if (loaded.IsFailure) return Result<IReadOnlyList<CapaClosureDecisionView>>.Fail(loaded.Error);
        var rows = await store.ListClosureDecisionsAsync(ctx.OrgId, capaId, ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, rows.SelectMany(r => new[]
        {
            r.RequestedByMembershipId ?? Guid.Empty, r.ReviewerMembershipId ?? Guid.Empty
        }).ToList(), ct);
        return Result<IReadOnlyList<CapaClosureDecisionView>>.Ok(rows.Select(d => ToDecisionView(d, names)).ToList());
    }

    public async Task<Result<IReadOnlyList<CapaReopeningRecordView>>> ListReopeningsAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaReopeningRecordView>>.Fail(Errors.Forbidden());
        var loaded = await LoadCapaAsync(ctx, capaId, ct);
        if (loaded.IsFailure) return Result<IReadOnlyList<CapaReopeningRecordView>>.Fail(loaded.Error);
        var rows = await store.ListReopeningsAsync(ctx.OrgId, capaId, ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, rows.Select(r => r.ActorMembershipId).ToList(), ct);
        return Result<IReadOnlyList<CapaReopeningRecordView>>.Ok(rows.Select(r => new CapaReopeningRecordView(
            r.ReopenId, r.CapaId, r.PriorClosureDecisionId, r.Reason, r.ActorMembershipId,
            names.GetValueOrDefault(r.ActorMembershipId), r.ReopenedAtUtc, r.NewScope, r.UpdatedActionRequirements)).ToList());
    }

    // ---- Recurrence monitors ----
    public async Task<Result<IReadOnlyList<CapaRecurrenceMonitorView>>> ListRecurrenceMonitorsAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaRecurrenceMonitorView>>.Fail(Errors.Forbidden());
        var loaded = await LoadCapaAsync(ctx, capaId, ct);
        if (loaded.IsFailure) return Result<IReadOnlyList<CapaRecurrenceMonitorView>>.Fail(loaded.Error);
        var rows = await store.ListRecurrenceMonitorsAsync(ctx.OrgId, capaId, ct);
        return Result<IReadOnlyList<CapaRecurrenceMonitorView>>.Ok(await ToMonitorViewsAsync(ctx.OrgId, rows, ct));
    }

    public async Task<Result<CapaRecurrenceMonitorView>> CreateRecurrenceMonitorAsync(
        MembershipContext ctx, Guid capaId, CapaRecurrenceMonitorInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaRecurrenceMonitorView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaRecurrenceMonitorView>.Fail(writable.Error);
        var loaded = await LoadCapaAsync(ctx, capaId, ct);
        if (loaded.IsFailure) return Result<CapaRecurrenceMonitorView>.Fail(loaded.Error);
        var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
        if (settings is { RecurrenceMonitoringEnabled: false })
            return Result<CapaRecurrenceMonitorView>.Fail(Errors.Conflict("Recurrence monitoring is disabled for this organization."));
        var scope = CapaSupport.Trim(input.Scope);
        if (scope.Length is < 5 or > 1000) return Result<CapaRecurrenceMonitorView>.Fail(Errors.Validation("Recurrence monitoring scope is required (5-1000 characters)."));
        var indicators = (input.Indicators ?? []).Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => i.Trim()).Distinct().ToList();
        if (indicators.Count is < 1 or > 20 || indicators.Any(i => i.Length > 300))
            return Result<CapaRecurrenceMonitorView>.Fail(Errors.Validation("Provide 1-20 recurrence indicators (300 characters max each)."));
        if (input.ObservationPeriodDays is < 1 or > 3650)
            return Result<CapaRecurrenceMonitorView>.Fail(Errors.Validation("Observation period must be 1-3650 days."));
        if (input.EndDate < input.StartDate) return Result<CapaRecurrenceMonitorView>.Fail(Errors.Validation("Monitoring end date cannot precede start date."));
        if ((input.EndDate.DayNumber - input.StartDate.DayNumber) > 3650)
            return Result<CapaRecurrenceMonitorView>.Fail(Errors.Validation("Monitoring period is limited to 3650 days."));
        var owner = await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, input.OwnerMembershipId, "Recurrence monitoring owner", ct);
        if (owner.IsFailure) return Result<CapaRecurrenceMonitorView>.Fail(owner.Error);
        var now = clock.UtcNow;
        var row = new CapaRecurrenceMonitor
        {
            MonitorId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = capaId, Scope = scope,
            IndicatorsJson = CapaSupport.SerializeStringList(indicators),
            ObservationPeriodDays = input.ObservationPeriodDays, StartDate = input.StartDate,
            EndDate = input.EndDate, OwnerMembershipId = owner.Value,
            Status = CapaRecurrenceMonitorStatuses.Active, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddRecurrenceMonitorAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.recurrence-monitor.created", "capa", capaId,
            $"monitor={row.MonitorId};{row.StartDate:yyyy-MM-dd}..{row.EndDate:yyyy-MM-dd}", ct);
        return Result<CapaRecurrenceMonitorView>.Ok((await ToMonitorViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    private async Task<CapaClosureDecisionView> ToDecisionViewAsync(Guid orgId, CapaClosureDecision row, CancellationToken ct)
    {
        var names = await store.GetMemberNamesAsync(orgId, new[] { row.RequestedByMembershipId ?? Guid.Empty, row.ReviewerMembershipId ?? Guid.Empty }.ToList(), ct);
        return ToDecisionView(row, names);
    }

    private static CapaClosureDecisionView ToDecisionView(CapaClosureDecision d, IReadOnlyDictionary<Guid, string> names) => new(
        d.DecisionId, d.CapaId, d.Decision, d.PreviousStatus, d.RequestedByMembershipId,
        d.RequestedByMembershipId.HasValue ? names.GetValueOrDefault(d.RequestedByMembershipId.Value) : null,
        d.RequestedAtUtc, d.RequestSummary, d.FinalRiskAssessmentId, d.EffectivenessSummary,
        d.UnresolvedLimitations, d.PostClosureMonitoring, d.ReviewerMembershipId,
        d.ReviewerMembershipId.HasValue ? names.GetValueOrDefault(d.ReviewerMembershipId.Value) : null,
        d.ReviewedAtUtc, d.ReviewNote, RowVersionCodec.ToToken(d.RowVersion) ?? string.Empty);

    private async Task<IReadOnlyList<CapaRecurrenceMonitorView>> ToMonitorViewsAsync(
        Guid orgId, IReadOnlyList<CapaRecurrenceMonitor> rows, CancellationToken ct)
    {
        var names = await store.GetMemberNamesAsync(orgId, rows.Select(r => r.OwnerMembershipId).ToList(), ct);
        return rows.Select(m => new CapaRecurrenceMonitorView(
            m.MonitorId, m.CapaId, m.Scope, CapaSupport.ParseStringList(m.IndicatorsJson),
            m.ObservationPeriodDays, m.StartDate, m.EndDate, m.OwnerMembershipId,
            names.GetValueOrDefault(m.OwnerMembershipId), m.Status, m.LastCheckedAtUtc,
            m.LastCheckSummary, m.CreatedByMembershipId, m.CreatedAtUtc, m.UpdatedAtUtc,
            RowVersionCodec.ToToken(m.RowVersion) ?? string.Empty)).ToList();
    }
}
