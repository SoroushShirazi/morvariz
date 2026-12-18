// Module 07: shared, server-authoritative quality plan gate evaluation.
// Used by release readiness, dispatch enforcement and Case 360 reads so a
// production completion, direct dispatch API call or client-side flag can never
// bypass missing inspections, failures, holds or open nonconformances.

using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality;

public sealed record QualityPlanGateStageResult(
    Guid PlanId, string PlanCode, string PlanName, Guid PlanVersionId, int PlanVersionNumber,
    string StageCode, string StageName, bool Required, string GateBehavior,
    Guid? InspectionId, string? Status, string? DecisionOutcome, string Outcome,
    DateTimeOffset? ValidUntilUtc);

public sealed record QualityPlanGateEvaluation(
    Guid CaseId, DateTimeOffset EvaluatedAtUtc, string Decision, string Summary,
    IReadOnlyList<ApplicablePlanView> Plans,
    IReadOnlyList<ApplicabilityConflictView> Conflicts,
    IReadOnlyList<QualityPlanGateStageResult> Stages,
    IReadOnlyList<QualityPlanInspection> Inspections,
    IReadOnlyList<QualityPlanNonconformance> OpenNonconformances,
    IReadOnlyList<QualityPlanHold> BlockingHolds)
{
    public bool HasApplicablePlans => Decision == ApplicabilityDecisions.Applicable;

    public IReadOnlyList<QualityPlanGateStageResult> RequiredStages =>
        Stages.Where(s => s.Required).ToList();

    public IReadOnlyList<QualityPlanGateStageResult> BlockingStages =>
        RequiredStages.Where(s => s.Outcome is not "Passed" and not "ConditionallyAccepted").ToList();

    public bool HasBlockingStages => BlockingStages.Count > 0;
    public bool IsBlocked => Decision is ApplicabilityDecisions.Conflict or ApplicabilityDecisions.MissingPlan
        || HasBlockingStages || OpenNonconformances.Count > 0 || BlockingHolds.Count > 0;
}

public static class QualityPlanGateRules
{
    public static bool RequiresReleaseGate(QualityPlanStageBindingView stage) =>
        stage.Mandatory || stage.GateBehavior is QualityStageGateBehaviors.BeforeRelease
            or QualityStageGateBehaviors.BeforeDispatch;

    public static bool IsInspectionValidForRelease(QualityPlanInspection inspection, DateTimeOffset now) =>
        inspection.Status == QualityInspectionStatus.Passed
        || (inspection.Status == QualityInspectionStatus.ConditionallyAccepted
            && inspection.ConditionalValidUntilUtc.HasValue
            && inspection.ConditionalValidUntilUtc.Value > now);
}

public sealed class QualityPlanGateService(
    IAdvancedQualityStore store,
    QualityPlanService plans)
{
    public async Task<QualityPlanGateEvaluation?> EvaluateForCaseAsync(
        Guid orgId, Guid caseId, DateTimeOffset now, CancellationToken ct = default)
    {
        var facts = await store.LoadCaseContextAsync(orgId, caseId, ct);
        if (facts is null) return null;
        var context = new QualityCaseContextView(facts.CaseId, facts.CaseNumber, facts.CaseStatus, facts.BranchId,
            facts.ProductCategories, facts.RestorationTypes, facts.Materials, facts.ImplantSystems,
            facts.ProcessKeys, facts.WorkcellIds, facts.EquipmentCategories, now);
        var candidates = await plans.BuildCandidatesAsync(orgId, now, ct);
        var settings = await store.GetSettingsAsync(orgId, ct);
        var requirePlan = (settings?.RequirePublishedPlanForAcceptedCases ?? false)
            && facts.CaseStatus is "Accepted" or "Completed";
        var applicability = QualityPlanApplicabilityEngine.Evaluate(context, candidates, requirePlan, now);
        var inspections = await store.ListInspectionsForCaseAsync(orgId, caseId, ct);
        var ncrs = (await store.ListNcrsForCaseAsync(orgId, caseId, ct))
            .Where(n => n.Status is not (QualityPlanNonconformanceStatus.Closed or QualityPlanNonconformanceStatus.Cancelled))
            .ToList();
        var holds = await store.ListBlockingHoldsForCaseAsync(orgId, caseId, ct);

        var stages = new List<QualityPlanGateStageResult>();
        if (applicability.Decision == ApplicabilityDecisions.Applicable)
        {
            foreach (var plan in applicability.Plans)
            {
                foreach (var stage in plan.Stages)
                {
                    var required = QualityPlanGateRules.RequiresReleaseGate(stage);
                    var latest = inspections
                        .Where(i => i.PlanVersionId == plan.PlanVersionId
                            && string.Equals(i.StageCode, stage.StageCode, StringComparison.OrdinalIgnoreCase)
                            && i.Status is not (QualityInspectionStatus.Cancelled or QualityInspectionStatus.Superseded))
                        .OrderByDescending(i => i.CreatedAtUtc)
                        .ThenByDescending(i => i.InspectionId)
                        .FirstOrDefault();
                    string outcome;
                    if (latest is null)
                        outcome = required ? "Missing" : "NotRequired";
                    else if (QualityPlanGateRules.IsInspectionValidForRelease(latest, now))
                        outcome = latest.Status == QualityInspectionStatus.Passed ? "Passed" : "ConditionallyAccepted";
                    else if (latest.Status == QualityInspectionStatus.Failed)
                        outcome = "Failed";
                    else if (latest.Status == QualityInspectionStatus.ConditionallyAccepted)
                        outcome = "Expired";
                    else
                        outcome = "Incomplete";
                    stages.Add(new QualityPlanGateStageResult(plan.PlanId, plan.Code, plan.Name,
                        plan.PlanVersionId, plan.VersionNumber, stage.StageCode, stage.StageName,
                        required, stage.GateBehavior, latest?.InspectionId, latest?.Status.ToString(),
                        latest?.DecisionOutcome, outcome, latest?.ConditionalValidUntilUtc));
                }
            }
        }

        return new QualityPlanGateEvaluation(caseId, now, applicability.Decision, applicability.Summary,
            applicability.Plans, applicability.Conflicts, stages, inspections, ncrs, holds);
    }
}
