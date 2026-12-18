// Phase 35: product quality release readiness and decisions. The service reads
// authoritative Case/Production/Quality facts and records an explicit quality
// authorization. It never completes production or dispatches a shipment.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;
using CaseEntity = DentalLab.Domain.Cases.Case;

namespace DentalLab.Application.Quality;

public sealed class QualityReleaseService(
    IQualityReleaseStore releases,
    ICaseStore cases,
    IProductionTaskStore tasks,
    IQualityInspectionStore inspections,
    IInspectionObservationStore observations,
    IQualityTemplateRevisionStore templateRevisions,
    IDesignApprovalStore designApprovals,
    INonconformanceStore ncrs,
    IQualityInvestigationStore investigations,
    ICorrectiveActionStore actions,
    IQualityHoldStore holds,
    ICaseHistoryStore history,
    IAdvancedQualityStore advancedStore,
    QualityPlanGateService planGates,
    NotificationService notifications,
    IMembershipStore memberships,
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

    // The English Summary/Details remain for compatibility; the codes let the
    // client render the same check in the interface language without
    // translating recorded notes or case/task titles.
    private static ReleaseCheckView Check(string key, string status, string summaryCode,
        string summary, string sourceDomain, string? sourceReference = null,
        string[]? detailValues = null, params string[] details) =>
        new(key, status, summary, sourceDomain, sourceReference, details,
            status.ToLowerInvariant(), summaryCode,
            status == ReleaseCheckStatus.Blocked
                ? new[] { summaryCode } : Array.Empty<string>(),
            detailValues ?? Array.Empty<string>());

    private async Task<Result<(CaseEntity Case, ReleaseReadinessView Readiness, List<ProductionTask> Tasks)>>
        EvaluateInternalAsync(MembershipContext ctx, Guid caseId, CancellationToken ct)
    {
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<(CaseEntity, ReleaseReadinessView, List<ProductionTask>)>.Fail(
                Errors.NotFound("case", caseId.ToString()));
        if (ctx.BranchId.HasValue && kase.BranchId.HasValue && kase.BranchId != ctx.BranchId)
            return Result<(CaseEntity, ReleaseReadinessView, List<ProductionTask>)>.Fail(Errors.Forbidden());

        var checks = new List<ReleaseCheckView>();
        checks.Add(kase.Status is CaseStatus.Accepted or CaseStatus.Completed
            ? Check("case-identity", ReleaseCheckStatus.Pass, "case-identity.pass",
                $"Case {kase.CaseNumber} is {kase.Status}.", "case", kase.CaseId.ToString(),
                new[] { kase.CaseNumber, kase.Status.ToString() })
            : Check("case-identity", ReleaseCheckStatus.Blocked, "case-identity.blocked",
                $"Case {kase.CaseNumber} is {kase.Status}; quality release requires accepted or completed work.",
                "case", kase.CaseId.ToString(), new[] { kase.CaseNumber, kase.Status.ToString() }));

        // A product cannot be released on an unapproved design. At least one
        // Approved decision must exist; a case with no decision at all is
        // blocked (QA API contract probe: seven approved releases had no design).
        var designRows = await designApprovals.ListByCaseAsync(ctx.OrgId, caseId, ct);
        var approvedDesign = designRows
            .Where(a => a.Decision == DesignDecisions.Approved)
            .OrderByDescending(a => a.CreatedAtUtc)
            .FirstOrDefault();
        checks.Add(approvedDesign is null
            ? Check("design-approval", ReleaseCheckStatus.Blocked,
                designRows.Count == 0 ? "design-approval.none" : "design-approval.not-approved",
                designRows.Count == 0
                    ? "No design approval is recorded; the design must be approved before product release."
                    : "The recorded design decisions do not include an approval, so product release is blocked.",
                "design", kase.CaseId.ToString(),
                designRows.SelectMany(a => new[]
                    { a.Decision, a.AssetVersion.ToString(), a.Reason ?? "" }).ToArray(),
                designRows.Select(a => $"{a.Decision} v{a.AssetVersion}: {a.Reason}").ToArray())
            : Check("design-approval", ReleaseCheckStatus.Pass, "design-approval.pass",
                "An approved design decision is recorded.", "design",
                approvedDesign.ApprovalId.ToString()));

        var taskPage = await tasks.SearchAsync(ctx.OrgId, caseId, null, false, null, null,
            false, DateOnly.FromDateTime(clock.UtcNow.UtcDateTime), null, "created", 1, 200,
            ct, false, ctx.BranchId);
        var taskRows = taskPage.Items.ToList();
        var openTasks = taskRows.Where(t => t.Status is ProductionTaskStatus.Open
            or ProductionTaskStatus.InProgress or ProductionTaskStatus.Blocked).ToList();
        checks.Add(openTasks.Count == 0
            ? Check("production",
                taskRows.Count == 0 ? ReleaseCheckStatus.Warning : ReleaseCheckStatus.Pass,
                taskRows.Count == 0 ? "production.none" : "production.pass",
                taskRows.Count == 0
                    ? "No production task is recorded; production completion cannot be verified."
                    : "All recorded production tasks are complete or cancelled.",
                "production-task", kase.CaseId.ToString())
            : Check("production", ReleaseCheckStatus.Blocked, "production.open",
                $"{openTasks.Count} production task(s) remain open or blocked.", "production-task",
                string.Join(",", openTasks.Select(t => t.TaskId)),
                openTasks.SelectMany(t => new[] { t.Title, t.Status.ToString() }).ToArray(),
                openTasks.Select(t => $"{t.Title}: {t.Status}").ToArray()));

        var inspectionsForCase = await inspections.ListForCaseAsync(ctx.OrgId, caseId, ct);
        var finalInspection = inspectionsForCase.Where(i => i.TaskId == null)
            .OrderByDescending(i => i.CreatedAtUtc).FirstOrDefault();
        var planGate = await planGates.EvaluateForCaseAsync(ctx.OrgId, caseId, clock.UtcNow, ct);
        Guid? finalInspectionReference = finalInspection?.InspectionId;

        // Module 07: when published advanced quality plans apply, mandatory stage
        // inspections and configured release gates replace the legacy final-only
        // readiness path. Legacy behavior is preserved when no plan applies.
        if (planGate is not null)
        {
            if (planGate.Decision == ApplicabilityDecisions.Applicable)
            {
                var planCodes = planGate.Plans.Select(p => $"{p.Code} v{p.VersionNumber}").ToArray();
                checks.Add(Check("quality-plan", ReleaseCheckStatus.Pass, "quality-plan.applicable",
                    $"Published quality plan(s) apply: {string.Join(", ", planCodes)}.", "quality-plan",
                    string.Join(",", planGate.Plans.Select(p => p.PlanVersionId)),
                    planCodes));
                var blockingStages = planGate.BlockingStages;
                var blockingDetailValues = blockingStages.Select(s =>
                    $"{s.PlanCode}:{s.StageCode}:{s.Outcome}").ToArray();
                checks.Add(blockingStages.Count == 0
                    ? Check("quality-plan-inspections", ReleaseCheckStatus.Pass,
                        "quality-plan-inspections.pass",
                        "All required quality plan stage inspections are passed, or validly conditionally accepted.",
                        "quality-plan-inspection",
                        string.Join(",", planGate.RequiredStages.Where(s => s.InspectionId.HasValue)
                            .Select(s => s.InspectionId!.Value)))
                    : Check("quality-plan-inspections", ReleaseCheckStatus.Blocked,
                        "quality-plan-inspections.blocked",
                        $"{blockingStages.Count} required quality plan stage inspection(s) are missing, incomplete, failed or expired.",
                        "quality-plan-inspection",
                        string.Join(",", blockingStages.Select(s => s.PlanVersionId)),
                        blockingDetailValues,
                        blockingStages.Select(s => $"{s.PlanCode} / {s.StageName}: {s.Outcome}").ToArray()));
                finalInspectionReference = planGate.RequiredStages
                    .Where(s => s.Outcome is "Passed" or "ConditionallyAccepted" && s.InspectionId.HasValue)
                    .OrderByDescending(s => s.InspectionId).Select(s => s.InspectionId).FirstOrDefault()
                    ?? finalInspectionReference;
            }
            else if (planGate.Decision == ApplicabilityDecisions.MissingPlan)
            {
                checks.Add(Check("quality-plan", ReleaseCheckStatus.Blocked, "quality-plan.required",
                    planGate.Summary, "quality-plan", kase.CaseId.ToString()));
            }
            else if (planGate.Decision == ApplicabilityDecisions.Conflict)
            {
                var conflictValues = planGate.Conflicts.SelectMany(c => new[] { c.Code, c.Message })
                    .Concat(planGate.Conflicts.SelectMany(c => c.PlanCodes)).ToArray();
                checks.Add(Check("quality-plan", ReleaseCheckStatus.Blocked, "quality-plan.conflict",
                    planGate.Summary, "quality-plan", kase.CaseId.ToString(), conflictValues,
                    planGate.Conflicts.Select(c => c.Message).ToArray()));
            }
            else
            {
                checks.Add(Check("quality-plan", ReleaseCheckStatus.Pass, "quality-plan.none",
                    "No published quality plan applies to this case.", "quality-plan", kase.CaseId.ToString()));
            }

            checks.Add(planGate.OpenNonconformances.Count == 0
                ? Check("quality-plan-nonconformances", ReleaseCheckStatus.Pass,
                    "quality-plan-nonconformances.clear",
                    "No quality plan nonconformance remains open.", "quality-plan-ncr",
                    kase.CaseId.ToString())
                : Check("quality-plan-nonconformances", ReleaseCheckStatus.Blocked,
                    "quality-plan-nonconformances.open",
                    $"{planGate.OpenNonconformances.Count} quality plan nonconformance(s) remain open.",
                    "quality-plan-ncr", string.Join(",", planGate.OpenNonconformances.Select(n => n.NcrId)),
                    planGate.OpenNonconformances.SelectMany(n => new[] { n.Title, n.Status.ToString() }).ToArray(),
                    planGate.OpenNonconformances.Select(n => $"{n.Title}: {n.Status}").ToArray()));
            checks.Add(planGate.BlockingHolds.Count == 0
                ? Check("quality-plan-holds", ReleaseCheckStatus.Pass, "quality-plan-holds.clear",
                    "No blocking quality plan hold applies.", "quality-plan-hold",
                    kase.CaseId.ToString())
                : Check("quality-plan-holds", ReleaseCheckStatus.Blocked, "quality-plan-holds.active",
                    $"{planGate.BlockingHolds.Count} blocking quality plan hold(s) apply.",
                    "quality-plan-hold",
                    string.Join(",", planGate.BlockingHolds.Select(h => h.HoldId)),
                    planGate.BlockingHolds.SelectMany(h => new[] { h.ScopeKind, h.Reason }).ToArray(),
                    planGate.BlockingHolds.Select(h => $"{h.ScopeKind}: {h.Reason}").ToArray()));
        }

        if (planGate is not { HasApplicablePlans: true })
        {
            // Q-01/Q-05: the verdict alone is not evidence. Readiness re-evaluates the
            // recorded observations against the pinned plan so a Pass cannot outlive a
            // Fail observation, and an incomplete plan is reported as a blocker here
            // instead of surfacing for the first time at review (or, worse, at release).
            ReleaseCheckView? finalInspectionCheck = null;
            if (finalInspection is null)
            {
                checks.Add(Check("final-inspection", ReleaseCheckStatus.Blocked, "final-inspection.none",
                    "No case-level final inspection is recorded.", "quality-inspection", null));
            }
            else
            {
                finalInspectionCheck = await EvaluateFinalInspectionEvidenceAsync(ctx, finalInspection, ct);
                checks.Add(finalInspectionCheck);
            }
            checks.Add(finalInspection switch
            {
                null => Check("inspection-review", ReleaseCheckStatus.Blocked, "inspection-review.none",
                    "A final inspection must exist before review can be verified.", "quality-inspection", null),
                { ReviewStatus: InspectionReviewStatus.Approved }
                    when finalInspectionCheck?.Status == ReleaseCheckStatus.Pass => Check("inspection-review",
                        ReleaseCheckStatus.Pass, "inspection-review.pass",
                        "The final inspection result is approved.", "quality-inspection",
                        finalInspection.InspectionId.ToString()),
                { ReviewStatus: InspectionReviewStatus.Approved } => Check("inspection-review",
                    ReleaseCheckStatus.Blocked, "inspection-review.evidence-changed",
                    "The approved review no longer matches the recorded inspection evidence.",
                    "quality-inspection", finalInspection.InspectionId.ToString()),

                { ReviewStatus: InspectionReviewStatus.PendingReview } => Check("inspection-review",
                    ReleaseCheckStatus.Blocked, "inspection-review.pending",
                    "The final inspection is awaiting independent review.",
                    "quality-inspection", finalInspection.InspectionId.ToString()),
                { ReviewStatus: InspectionReviewStatus.Rejected } => Check("inspection-review",
                    ReleaseCheckStatus.Blocked, "inspection-review.rejected",
                    "The final inspection was rejected.", "quality-inspection",
                    finalInspection.InspectionId.ToString(),
                    new[] { finalInspection.ReviewNote ?? "" },
                    finalInspection.ReviewNote ?? ""),
                _ => Check("inspection-review", ReleaseCheckStatus.Blocked, "inspection-review.changes",
                    "The final inspection requires changes before release.", "quality-inspection",
                    finalInspection.InspectionId.ToString(),
                    new[] { finalInspection.ReviewNote ?? "" },
                    finalInspection.ReviewNote ?? "")
            });

            if (finalInspection is { Verdict: InspectionVerdict.Pass,
                ReviewStatus: InspectionReviewStatus.Approved })
            {
                var evidence = await EvidenceCheckAsync(ctx, finalInspection, ct);
                if (evidence is not null) checks.Add(evidence);
            }
        }

        var caseNcrs = await ncrs.ListForCaseAsync(ctx.OrgId, caseId, ct);
        var openNcrs = caseNcrs.Where(n => n.Status != NonconformanceStatus.Closed).ToList();
        checks.Add(openNcrs.Count == 0
            ? Check("nonconformances", ReleaseCheckStatus.Pass,
                caseNcrs.Count == 0 ? "nonconformances.none" : "nonconformances.all-closed",
                caseNcrs.Count == 0 ? "No nonconformance is recorded." : "All nonconformances are closed.",
                "nonconformance", kase.CaseId.ToString())
            : Check("nonconformances", ReleaseCheckStatus.Blocked, "nonconformances.open",
                $"{openNcrs.Count} nonconformance(s) remain open.", "nonconformance",
                string.Join(",", openNcrs.Select(n => n.NcrId)),
                openNcrs.SelectMany(n => new[] { n.Title, n.Status.ToString() }).ToArray(),
                openNcrs.Select(n => $"{n.Title}: {n.Status}").ToArray()));

        var activeHolds = new List<QualityHold>();
        activeHolds.AddRange(await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.Case,
            caseId, ct));
        foreach (var task in taskRows)
            activeHolds.AddRange(await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.Task,
                task.TaskId, ct));
        checks.Add(activeHolds.Count == 0
            ? Check("quality-holds", ReleaseCheckStatus.Pass, "quality-holds.clear",
                "No active Case or Task quality hold applies.", "quality-hold", kase.CaseId.ToString())
            : Check("quality-holds", ReleaseCheckStatus.Blocked, "quality-holds.active",
                $"{activeHolds.Count} active quality hold(s) block release.", "quality-hold",
                string.Join(",", activeHolds.Select(h => h.HoldId)),
                activeHolds.SelectMany(h => new[] { h.ScopeKind.ToString(), h.Reason }).ToArray(),
                activeHolds.Select(h => $"{h.ScopeKind}: {h.Reason}").ToArray()));

        var caseActions = new List<CorrectiveAction>();
        foreach (var ncr in caseNcrs)
        {
            var investigation = await investigations.GetByNcrAsync(ctx.OrgId, ncr.NcrId, ct);
            if (investigation is null) continue;
            var actionRows = await actions.ListForInvestigationAsync(ctx.OrgId,
                investigation.InvestigationId, ct);
            caseActions.AddRange(actionRows);
        }
        var unverifiedActions = caseActions.Where(a =>
            a.Status is CorrectiveActionStatus.Open or CorrectiveActionStatus.Completed).ToList();
        checks.Add(unverifiedActions.Count == 0
            ? Check("corrective-actions", ReleaseCheckStatus.Pass, "corrective-actions.clear",
                "No unverified corrective action blocks release.", "capa", kase.CaseId.ToString())
            : Check("corrective-actions", ReleaseCheckStatus.Blocked, "corrective-actions.unverified",
                $"{unverifiedActions.Count} corrective action(s) are not verified.",
                "capa", string.Join(",", unverifiedActions.Select(a => a.ActionId)),
                unverifiedActions.SelectMany(a => new[] { a.Title, a.Status.ToString() }).ToArray(),
                unverifiedActions.Select(a => $"{a.Title}: {a.Status}").ToArray()));

        // Phase 35: verification is not effectiveness. A verified or closed action
        // whose latest independent effectiveness review is missing or not Effective
        // keeps the product release blocked. Closed actions cannot bypass this.
        var ineffectiveActions = caseActions.Where(a =>
            a.Status is CorrectiveActionStatus.Verified or CorrectiveActionStatus.Closed
            && a.EffectivenessResult != CapaEffectivenessResult.Effective).ToList();
        checks.Add(ineffectiveActions.Count == 0
            ? Check("capa-effectiveness", ReleaseCheckStatus.Pass, "capa-effectiveness.clear",
                "Every verified corrective action has an effective review.",
                "capa", kase.CaseId.ToString())
            : Check("capa-effectiveness", ReleaseCheckStatus.Blocked, "capa-effectiveness.ineffective",
                $"{ineffectiveActions.Count} corrective action(s) are unreviewed, partially effective, ineffective, or inconclusive.",
                "capa", string.Join(",", ineffectiveActions.Select(a => a.ActionId)),
                ineffectiveActions.SelectMany(a => new[]
                {
                    a.Title, a.Status.ToString(), a.EffectivenessResult?.ToString() ?? ""
                }).ToArray(),
                ineffectiveActions.Select(a =>
                    $"{a.Title}: {a.Status} / {a.EffectivenessResult?.ToString() ?? "Unreviewed"}").ToArray()));

        var decision = QualityReleasePolicy.Decide(checks);
        var readiness = new ReleaseReadinessView(caseId, kase.CaseNumber, decision, clock.UtcNow,
            finalInspectionReference, checks,
            checks.Where(c => c.Status == ReleaseCheckStatus.Blocked).Select(c => $"{c.Key}: {c.Summary}").ToList(),
            checks.Where(c => c.Status is ReleaseCheckStatus.Warning or ReleaseCheckStatus.Unknown)
                .Select(c => $"{c.Key}: {c.Summary}").ToList());
        return Result<(CaseEntity, ReleaseReadinessView, List<ProductionTask>)>.Ok(
            (kase, readiness, taskRows));
    }

    /// <summary>Q-01/Q-05: readiness evidence for the latest case-level inspection.
    /// The recorded verdict is checked against the observations and, when a plan is
    /// pinned, against every required criterion. Failure or incompleteness blocks
    /// the release gate even if the inspection was already approved.</summary>
    private async Task<ReleaseCheckView> EvaluateFinalInspectionEvidenceAsync(
        MembershipContext ctx, QualityInspection inspection, CancellationToken ct)
    {
        var reference = inspection.InspectionId.ToString();
        if (inspection.Verdict == InspectionVerdict.Fail)
            return Check("final-inspection", ReleaseCheckStatus.Blocked, "final-inspection.verdict-failed",
                "The latest case-level final inspection failed.", "quality-inspection",
                reference, new[] { inspection.Reason ?? "" }, inspection.Reason ?? "");

        var obs = await observations.ListForInspectionAsync(ctx.OrgId, inspection.InspectionId, ct);
        var observedFailures = obs.Where(o =>
            string.Equals(o.Result, "Fail", StringComparison.OrdinalIgnoreCase)).ToList();

        if (inspection.TemplateId.HasValue && inspection.TemplateRevisionNumber.HasValue)
        {
            var revisions = await templateRevisions.ListForTemplateAsync(ctx.OrgId,
                inspection.TemplateId.Value, ct);
            var revision = revisions.FirstOrDefault(r =>
                r.RevisionNumber == inspection.TemplateRevisionNumber.Value);
            if (revision is null)
                return Check("final-inspection", ReleaseCheckStatus.Blocked,
                    "final-inspection.template-missing",
                    "The pinned inspection template revision no longer resolves.", "quality-template",
                    inspection.TemplateId.Value.ToString());
            var parsed = TemplateItemParser.Parse(revision.ItemsJson);
            if (parsed.IsFailure)
                return Check("final-inspection", ReleaseCheckStatus.Blocked,
                    "final-inspection.template-unparsable",
                    "The pinned inspection checklist cannot be parsed.", "quality-template",
                    revision.RevisionId.ToString());
            var evaluation = InspectionCriteriaPolicy.Evaluate(parsed.Value,
                obs.Select(o => new ObservationSnapshot(o.Item, o.ObservedValue, o.Unit,
                    o.Result, o.EvidenceAssetId.HasValue)).ToList());
            if (evaluation.HasBlockingProblem)
                return Check("final-inspection", ReleaseCheckStatus.Blocked,
                    "final-inspection.plan-incomplete",
                    "The final inspection plan is incomplete; required criteria have no recorded result.",
                    "quality-inspection", reference,
                    evaluation.Criteria
                        .Where(c => c.Status is CriterionStatus.Missing or CriterionStatus.Invalid)
                        .SelectMany(c => new[] { c.Code, c.Status }).ToArray(),
                    evaluation.Blockers.Take(5).ToArray());
            if (evaluation.HasFailure || observedFailures.Count > 0)
                return Check("final-inspection", ReleaseCheckStatus.Blocked,
                    "final-inspection.observation-failed",
                    "A recorded observation on the latest final inspection fails the plan.",
                    "quality-inspection", reference,
                    evaluation.Criteria
                        .Where(c => c.Status is CriterionStatus.Fail or CriterionStatus.Invalid)
                        .SelectMany(c => new[] { c.Code, c.Status }).ToArray(),
                    evaluation.Criteria
                        .Where(c => c.Status is CriterionStatus.Fail or CriterionStatus.Invalid)
                        .Select(c => $"{c.Code}: {c.Status}{(c.Message is null ? "" : " — " + c.Message)}")
                        .ToArray());
        }
        else if (observedFailures.Count > 0)
        {
            return Check("final-inspection", ReleaseCheckStatus.Blocked,
                "final-inspection.observation-failed-no-plan",
                "A recorded observation on the latest final inspection failed.",
                "quality-inspection", reference,
                observedFailures.SelectMany(o => new[]
                    { o.Item, o.ObservedValue, o.Unit ?? "", o.Result ?? "" }).ToArray(),
                observedFailures.Select(o =>
                    $"{o.Item}: {o.ObservedValue}{(o.Unit is null ? "" : " " + o.Unit)} ({o.Result})").ToArray());
        }

        return Check("final-inspection", ReleaseCheckStatus.Pass, "final-inspection.pass",
            "The latest case-level final inspection passed.", "quality-inspection", reference);
    }

    private async Task<ReleaseCheckView?> EvidenceCheckAsync(
        MembershipContext ctx, QualityInspection inspection, CancellationToken ct)
    {
        if (!inspection.TemplateId.HasValue || !inspection.TemplateRevisionNumber.HasValue)
            return null;
        var revisions = await templateRevisions.ListForTemplateAsync(ctx.OrgId,
            inspection.TemplateId.Value, ct);
        var revision = revisions.FirstOrDefault(r =>
            r.RevisionNumber == inspection.TemplateRevisionNumber.Value);
        if (revision is null)
            return Check("inspection-evidence", ReleaseCheckStatus.Blocked,
                "inspection-evidence.template-missing",
                "The pinned inspection template revision no longer resolves.", "quality-template",
                inspection.TemplateId.Value.ToString());
        var parsed = TemplateItemParser.Parse(revision.ItemsJson);
        if (parsed.IsFailure)
            return Check("inspection-evidence", ReleaseCheckStatus.Blocked,
                "inspection-evidence.template-unparsable",
                "The pinned inspection checklist cannot be parsed.", "quality-template",
                revision.RevisionId.ToString());
        var obs = await observations.ListForInspectionAsync(ctx.OrgId, inspection.InspectionId, ct);
        var missing = new List<string>();
        foreach (var item in parsed.Value.Where(i => i.RequiresEvidence))
        {
            var key = item.Code ?? item.Text;
            var match = obs.FirstOrDefault(o =>
                string.Equals(o.Item, key, StringComparison.OrdinalIgnoreCase)
                || string.Equals(o.Item, item.Text, StringComparison.OrdinalIgnoreCase));
            if (match is null || !match.EvidenceAssetId.HasValue) missing.Add(key);
        }
        return missing.Count == 0
            ? Check("inspection-evidence", ReleaseCheckStatus.Pass, "inspection-evidence.present",
                "Required inspection evidence is present.", "quality-inspection",
                inspection.InspectionId.ToString())
            : Check("inspection-evidence", ReleaseCheckStatus.Blocked, "inspection-evidence.missing",
                "Required inspection evidence is missing.", "quality-inspection",
                inspection.InspectionId.ToString(), missing.ToArray(), missing.ToArray());
    }

    public async Task<Result<ReleaseReadinessView>> EvaluateAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<ReleaseReadinessView>.Fail(Errors.Forbidden());
        var result = await EvaluateInternalAsync(ctx, caseId, ct);
        return result.IsSuccess
            ? Result<ReleaseReadinessView>.Ok(result.Value.Readiness)
            : Result<ReleaseReadinessView>.Fail(result.Error);
    }

    public async Task<Result<QualityReleaseDetails>> RequestAsync(
        MembershipContext ctx, Guid caseId, string? note, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<QualityReleaseDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityReleaseDetails>.Fail(writable.Error);
        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note is { Length: > 1000 })
            return Result<QualityReleaseDetails>.Fail(Errors.Validation("Request note is limited to 1000 characters."));
        var evaluated = await EvaluateInternalAsync(ctx, caseId, ct);
        if (evaluated.IsFailure) return Result<QualityReleaseDetails>.Fail(evaluated.Error);
        var kase = evaluated.Value.Case;
        var readiness = evaluated.Value.Readiness;
        if (readiness.Decision is ReleaseDecision.Blocked or ReleaseDecision.Unknown)
            return Result<QualityReleaseDetails>.Fail(Errors.Conflict(
                "Release readiness is not satisfied: " + string.Join("; ", readiness.Blockers)));
        var existingApproved = await releases.FindApprovedAsync(ctx.OrgId, caseId, ct);
        if (existingApproved is not null)
            return Result<QualityReleaseDetails>.Fail(Errors.Conflict("This case already has an approved quality release."));
        var existingPending = await releases.FindPendingAsync(ctx.OrgId, caseId, ct);
        if (existingPending is not null)
            return Result<QualityReleaseDetails>.Ok(ToDetails(existingPending, kase.CaseNumber));
        var release = new QualityRelease
        {
            ReleaseId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = kase.BranchId,
            CaseId = caseId, Status = QualityReleaseStatus.Pending,
            FinalInspectionId = readiness.FinalInspectionId,
            TemplateId = null, TemplateRevisionNumber = null,
            RequestedByMembershipId = ctx.MembershipId, RequestedAtUtc = clock.UtcNow,
            RequestNote = note,
            RequestSnapshotJson = JsonSerializer.Serialize(readiness.Checks)
        };
        if (readiness.FinalInspectionId.HasValue)
        {
            var inspection = await inspections.GetAsync(readiness.FinalInspectionId.Value, ct);
            release.TemplateId = inspection?.TemplateId;
            release.TemplateRevisionNumber = inspection?.TemplateRevisionNumber;
        }
        await releases.AddAsync(release, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = caseId, Action = "case.quality-release-requested",
            ActorMembershipId = ctx.MembershipId, Detail = readiness.Decision,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<QualityReleaseDetails>.Fail(Errors.Conflict(
                "Release changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "quality.release.requested", "quality-release", release.ReleaseId.ToString(),
            "success", detail: readiness.Decision, ct: ct);
        await QualityPlanSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId,
            "quality.override", NotificationEvents.QualityReleaseRequested, "quality-release",
            release.ReleaseId, caseId, ctx.MembershipId, "request", ct, uow);
        return Result<QualityReleaseDetails>.Ok(ToDetails(release, kase.CaseNumber));
    }

    public async Task<Result<QualityReleaseDetails>> DecideAsync(
        MembershipContext ctx, Guid releaseId, string decision, string? note,
        CancellationToken ct = default)
    {
        if (!ctx.Has("quality.override")) return Result<QualityReleaseDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityReleaseDetails>.Fail(writable.Error);
        var release = await releases.GetAsync(releaseId, ct);
        if (release is null || release.OrgId != ctx.OrgId)
            return Result<QualityReleaseDetails>.Fail(Errors.NotFound("quality-release", releaseId.ToString()));
        if (release.Status != QualityReleaseStatus.Pending)
            return Result<QualityReleaseDetails>.Fail(Errors.Conflict(
                $"Only a pending release can be decided (current: {release.Status})."));
        // Owner break-glass for single-member labs (see InspectionReviewService).
        if (ctx.MembershipId == release.RequestedByMembershipId && !ctx.IsOwner)
            return Result<QualityReleaseDetails>.Fail(Errors.Forbidden(
                "Release approval requires a decision-maker other than the requester."));
        var kase = await cases.GetAsync(release.CaseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<QualityReleaseDetails>.Fail(Errors.NotFound("case", release.CaseId.ToString()));
        var branchDenialRelease = Enterprise.BranchScope.RequireBranchAccess(ctx, kase.BranchId);
        if (branchDenialRelease is not null) return Result<QualityReleaseDetails>.Fail(branchDenialRelease);
        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note is { Length: > 1000 })
            return Result<QualityReleaseDetails>.Fail(Errors.Validation("Decision note is limited to 1000 characters."));
        if (string.Equals(decision, "Approve", StringComparison.OrdinalIgnoreCase))
        {
            var evaluated = await EvaluateInternalAsync(ctx, release.CaseId, ct);
            if (evaluated.IsFailure) return Result<QualityReleaseDetails>.Fail(evaluated.Error);
            if (evaluated.Value.Readiness.Decision is ReleaseDecision.Blocked or ReleaseDecision.Unknown)
                return Result<QualityReleaseDetails>.Fail(Errors.Conflict(
                    "Release readiness changed and is not satisfied: "
                    + string.Join("; ", evaluated.Value.Readiness.Blockers)));
            release.Status = QualityReleaseStatus.Approved;
            release.DecidedByMembershipId = ctx.MembershipId;
            release.DecidedAtUtc = clock.UtcNow;
            release.DecisionNote = note;
            release.DecisionSnapshotJson = JsonSerializer.Serialize(evaluated.Value.Readiness.Checks);
            release.FinalInspectionId = evaluated.Value.Readiness.FinalInspectionId;
            var inspection = release.FinalInspectionId.HasValue
                ? await inspections.GetAsync(release.FinalInspectionId.Value, ct) : null;
            release.TemplateId = inspection?.TemplateId;
            release.TemplateRevisionNumber = inspection?.TemplateRevisionNumber;
        }
        else if (string.Equals(decision, "Reject", StringComparison.OrdinalIgnoreCase))
        {
            if (note is null || note.Length < 3)
                return Result<QualityReleaseDetails>.Fail(Errors.Validation(
                    "A rejection note is required (min 3 characters)."));
            release.Status = QualityReleaseStatus.Rejected;
            release.DecidedByMembershipId = ctx.MembershipId;
            release.DecidedAtUtc = clock.UtcNow;
            release.DecisionNote = note;
        }
        else
            return Result<QualityReleaseDetails>.Fail(Errors.Validation("Decision must be Approve or Reject."));

        await releases.UpdateAsync(release, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = release.CaseId,
            Action = release.Status == QualityReleaseStatus.Approved
                ? "case.quality-release-approved" : "case.quality-release-rejected",
            ActorMembershipId = ctx.MembershipId, Detail = note,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<QualityReleaseDetails>.Fail(Errors.Conflict(
                "Release changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            release.Status == QualityReleaseStatus.Approved
                ? "quality.release.approved" : "quality.release.rejected",
            "quality-release", release.ReleaseId.ToString(), "success", ct: ct);
        var releaseEvent = release.Status == QualityReleaseStatus.Approved
            ? NotificationEvents.QualityReleaseApproved : NotificationEvents.QualityReleaseRejected;
        await QualityPlanSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId,
            release.RequestedByMembershipId, releaseEvent, "quality-release", release.ReleaseId,
            release.CaseId, ctx.MembershipId, "requester", ct, uow);
        await QualityPlanSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId,
            "quality.inspect", releaseEvent, "quality-release", release.ReleaseId,
            release.CaseId, ctx.MembershipId, "decided", ct, uow);
        return Result<QualityReleaseDetails>.Ok(ToDetails(release, kase.CaseNumber));
    }

    public async Task<Result<QualityReleaseDetails>> RestrictAsync(
        MembershipContext ctx, Guid releaseId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.override")) return Result<QualityReleaseDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityReleaseDetails>.Fail(writable.Error);
        var release = await releases.GetAsync(releaseId, ct);
        if (release is null || release.OrgId != ctx.OrgId)
            return Result<QualityReleaseDetails>.Fail(Errors.NotFound("quality-release", releaseId.ToString()));
        if (release.Status != QualityReleaseStatus.Approved)
            return Result<QualityReleaseDetails>.Fail(Errors.Conflict(
                "Only an approved release can be restricted."));
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000)
            return Result<QualityReleaseDetails>.Fail(Errors.Validation(
                "A restriction reason of 3-1000 characters is required."));
        release.Status = QualityReleaseStatus.Restricted;
        release.RestrictedByMembershipId = ctx.MembershipId;
        release.RestrictedAtUtc = clock.UtcNow;
        release.RestrictionReason = reason;
        await releases.UpdateAsync(release, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = release.CaseId,
            Action = "case.quality-release-restricted", ActorMembershipId = ctx.MembershipId,
            Detail = reason, CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<QualityReleaseDetails>.Fail(Errors.Conflict(
                "Release changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "quality.release.restricted", "quality-release", release.ReleaseId.ToString(),
            "success", reason: reason, ct: ct);
        var kase = await cases.GetAsync(release.CaseId, ct);
        return Result<QualityReleaseDetails>.Ok(ToDetails(release, kase?.CaseNumber ?? "?"));
    }

    public async Task<Result<IReadOnlyList<QualityReleaseDetails>>> ListForCaseAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<IReadOnlyList<QualityReleaseDetails>>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<QualityReleaseDetails>>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (ctx.BranchId.HasValue && kase.BranchId.HasValue && kase.BranchId != ctx.BranchId)
            return Result<IReadOnlyList<QualityReleaseDetails>>.Fail(Errors.Forbidden());
        var rows = await releases.ListForCaseAsync(ctx.OrgId, caseId, ct);
        return Result<IReadOnlyList<QualityReleaseDetails>>.Ok(rows.Select(r => ToDetails(r, kase.CaseNumber)).ToList());
    }

    public async Task<Result<QualityReleaseQueuePageView>> ListQueueAsync(
        MembershipContext ctx, string? status = null, Guid? caseId = null,
        int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<QualityReleaseQueuePageView>.Fail(Errors.Forbidden());
        if (!string.IsNullOrWhiteSpace(status)
            && !Enum.TryParse<QualityReleaseStatus>(status, true, out _))
            return Result<QualityReleaseQueuePageView>.Fail(Errors.Validation(
                "Release status must be Pending, Approved, Rejected or Restricted."));
        page = Math.Max(1, page);
        pageSize = pageSize is < 1 or > 200 ? 25 : pageSize;
        var (rows, total) = await releases.SearchAsync(ctx.OrgId, status, caseId, page, pageSize, ct);
        var items = await ToQueueItemsAsync(ctx.OrgId, rows, ct);
        return Result<QualityReleaseQueuePageView>.Ok(new QualityReleaseQueuePageView(items, total, page, pageSize));
    }

    public async Task<Result<QualityReleaseQueueItemView>> GetQueueItemAsync(
        MembershipContext ctx, Guid releaseId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<QualityReleaseQueueItemView>.Fail(Errors.Forbidden());
        var row = await releases.GetAsync(releaseId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<QualityReleaseQueueItemView>.Fail(Errors.NotFound("quality-release", releaseId.ToString()));
        if (ctx.BranchId.HasValue && row.BranchId.HasValue && row.BranchId != ctx.BranchId)
            return Result<QualityReleaseQueueItemView>.Fail(Errors.Forbidden());
        var items = await ToQueueItemsAsync(ctx.OrgId, [row], ct);
        return Result<QualityReleaseQueueItemView>.Ok(items[0]);
    }

    private async Task<IReadOnlyList<QualityReleaseQueueItemView>> ToQueueItemsAsync(
        Guid orgId, IReadOnlyList<QualityRelease> rows, CancellationToken ct)
    {
        if (rows.Count == 0) return [];
        var caseIds = rows.Select(r => r.CaseId).Distinct().ToList();
        var casesByNumber = await advancedStore.GetCaseNumbersAsync(orgId, caseIds, ct);
        var memberIds = rows.SelectMany(r => new[]
        {
            r.RequestedByMembershipId,
            r.DecidedByMembershipId ?? Guid.Empty,
            r.RestrictedByMembershipId ?? Guid.Empty
        }).ToList();
        var names = await advancedStore.GetMemberNamesAsync(orgId, memberIds, ct);
        string? Name(Guid? id) => id.HasValue && names.TryGetValue(id.Value, out var n) ? n : null;
        return rows.Select(r => new QualityReleaseQueueItemView(
            r.ReleaseId, r.CaseId, casesByNumber.GetValueOrDefault(r.CaseId) ?? "?",
            r.BranchId, r.Status.ToString(), r.FinalInspectionId, r.RequestNote,
            r.RequestedByMembershipId, Name(r.RequestedByMembershipId), r.RequestedAtUtc,
            r.DecidedByMembershipId, Name(r.DecidedByMembershipId), r.DecidedAtUtc,
            r.DecisionNote, r.RestrictedByMembershipId, r.RestrictedAtUtc, r.RestrictionReason,
            ParseChecks(r.RequestSnapshotJson), ParseChecks(r.DecisionSnapshotJson))).ToList();
    }

    private static IReadOnlyList<ReleaseCheckView> ParseChecks(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<ReleaseCheckView>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static QualityReleaseDetails ToDetails(QualityRelease r, string caseNumber) => new(
        r.ReleaseId, r.CaseId, caseNumber, r.Status.ToString(), r.FinalInspectionId,
        r.TemplateId, r.TemplateRevisionNumber, r.RequestedByMembershipId, r.RequestedAtUtc,
        r.RequestNote, r.DecidedByMembershipId, r.DecidedAtUtc, r.DecisionNote,
        r.RestrictedByMembershipId, r.RestrictedAtUtc, r.RestrictionReason);
}
