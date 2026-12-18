// Module 07: deterministic quality plan applicability engine. Rules are grouped
// by kind: rules of the same kind are OR alternatives; different specified
// kinds are AND constraints. Multiple mandatory matching plans are combined;
// conflicting stage/template bindings return Conflict (no silent selection).

using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality;

public sealed record QualityPlanCandidate(
    Guid PlanId, string Code, string Name, Guid PlanVersionId, int VersionNumber, int Priority,
    bool IsMandatory, bool AllowConditionalAcceptance,
    IReadOnlyList<QualityPlanStageBindingView> Stages, IReadOnlyList<QualityPlanRuleView> Rules,
    IReadOnlyList<QualityPlanRuleView> AllRules,
    DateTimeOffset? EffectiveFromUtc, DateTimeOffset? EffectiveToUtc);

public sealed record QualityApplicabilityEvaluation(
    string Decision, string Summary,
    IReadOnlyList<ApplicablePlanView> Plans,
    IReadOnlyList<ApplicabilityConflictView> Conflicts,
    IReadOnlyList<QualityPlanCandidate> MatchedCandidates);

public static class QualityPlanApplicabilityEngine
{
    public static bool RuleMatches(QualityPlanRuleView rule, QualityCaseContextView ctx)
    {
        var value = (rule.MatchValue ?? string.Empty).Trim();
        switch (rule.RuleKind)
        {
            case QualityPlanRuleKinds.Default:
                return true;
            case QualityPlanRuleKinds.CaseOverride:
                return (rule.MatchId.HasValue && rule.MatchId.Value == ctx.CaseId)
                    || (value.Length > 0 && Guid.TryParse(value, out var id) && id == ctx.CaseId);
            case QualityPlanRuleKinds.ProductCategory:
                return ContainsIgnoreCase(ctx.ProductCategories, value);
            case QualityPlanRuleKinds.RestorationType:
                return ContainsIgnoreCase(ctx.RestorationTypes, value);
            case QualityPlanRuleKinds.Material:
                return ContainsIgnoreCase(ctx.Materials, value);
            case QualityPlanRuleKinds.Process:
                return ContainsIgnoreCase(ctx.ProcessKeys, value);
            case QualityPlanRuleKinds.WorkCenter:
                return (rule.MatchId.HasValue && ctx.WorkcellIds.Contains(rule.MatchId.Value))
                    || (Guid.TryParse(value, out var wid) && ctx.WorkcellIds.Contains(wid));
            case QualityPlanRuleKinds.EquipmentCategory:
                return ContainsIgnoreCase(ctx.EquipmentCategories, value);
            default:
                return false;
        }
    }

    private static bool ContainsIgnoreCase(IReadOnlyList<string> values, string needle) =>
        needle.Length > 0 && values.Any(v => string.Equals(v, needle, StringComparison.OrdinalIgnoreCase));

    public static bool PlanMatches(QualityPlanCandidate plan, QualityCaseContextView ctx, DateTimeOffset now,
        out IReadOnlyList<QualityPlanRuleView> matchedRules, out string? reason)
    {
        matchedRules = [];
        reason = null;
        if (plan.EffectiveFromUtc.HasValue && plan.EffectiveFromUtc.Value > now)
        {
            reason = "Plan version is not yet effective.";
            return false;
        }
        if (plan.EffectiveToUtc.HasValue && plan.EffectiveToUtc.Value < now)
        {
            reason = "Plan version has expired.";
            return false;
        }
        if (plan.Rules.Count == 0)
        {
            reason = "Default plan (no applicability rules).";
            return true;
        }
        var matched = new List<QualityPlanRuleView>();
        var groups = plan.Rules.GroupBy(r => r.RuleKind, StringComparer.OrdinalIgnoreCase);
        foreach (var group in groups)
        {
            var hit = group.FirstOrDefault(r => RuleMatches(r, ctx));
            if (hit is null)
            {
                var kind = group.Key;
                reason = kind switch
                {
                    QualityPlanRuleKinds.CaseOverride => $"No case override rule matches case {ctx.CaseId}.",
                    QualityPlanRuleKinds.Default => "Default rule matched.",
                    _ => $"No {kind} rule matched the case context."
                };
                return false;
            }
            matched.Add(hit);
        }
        matchedRules = matched;
        reason = "All applicability rule groups matched.";
        return true;
    }

    public static QualityApplicabilityEvaluation Evaluate(
        QualityCaseContextView ctx, IReadOnlyList<QualityPlanCandidate> candidates,
        bool requirePublishedPlan, DateTimeOffset now)
    {
        var matched = new List<(QualityPlanCandidate Plan, IReadOnlyList<QualityPlanRuleView> Rules)>();
        foreach (var candidate in candidates)
        {
            if (PlanMatches(candidate, ctx, now, out var matchedRules, out _))
                matched.Add((candidate, matchedRules));
        }

        if (matched.Count == 0)
        {
            return requirePublishedPlan
                ? new QualityApplicabilityEvaluation(ApplicabilityDecisions.MissingPlan,
                    "A quality-controlled case requires a published quality plan, but no allowed laboratory rule matches this case.",
                    [], [], [])
                : new QualityApplicabilityEvaluation(ApplicabilityDecisions.None,
                    "No published quality plan applies to this case.", [], [], []);
        }

        // Deterministic precedence: higher priority, then more specific rules, then code/version.
        var ordered = matched
            .OrderByDescending(m => m.Plan.Priority)
            .ThenByDescending(m => m.Rules.Count)
            .ThenBy(m => m.Plan.Code, StringComparer.Ordinal)
            .ThenBy(m => m.Plan.PlanVersionId)
            .ToList();
        var mandatory = ordered.Where(m => m.Plan.IsMandatory).ToList();
        var selected = mandatory.Count > 0 ? mandatory : ordered.Take(1).ToList();
        if (mandatory.Count == 0)
            selected = [ordered[0]];

        // Combine selected plans in precedence order; detect conflicting stage bindings.
        var conflicts = new List<ApplicabilityConflictView>();
        var stageMap = new Dictionary<string, (string StageCode, Guid PlayVersionId, string PlanCode, QualityPlanStageBindingView Binding)>(StringComparer.OrdinalIgnoreCase);
        foreach (var (plan, _) in selected)
        {
            foreach (var stage in plan.Stages)
            {
                if (stageMap.TryGetValue(stage.StageCode, out var existing))
                {
                    if (existing.Binding.TemplateVersionId != stage.TemplateVersionId)
                        conflicts.Add(new ApplicabilityConflictView(
                            "template-binding-conflict",
                            $"Stage '{stage.StageCode}' is bound to different template versions by plans {existing.PlanCode} and {plan.Code}.",
                            [existing.PlanCode, plan.Code]));
                    else if (existing.Binding.RequiresReview != stage.RequiresReview)
                        conflicts.Add(new ApplicabilityConflictView(
                            "review-policy-conflict",
                            $"Stage '{stage.StageCode}' has conflicting review policies between plans {existing.PlanCode} and {plan.Code}.",
                            [existing.PlanCode, plan.Code]));
                }
                else stageMap[stage.StageCode] = (stage.StageCode, plan.PlanVersionId, plan.Code, stage);
            }
        }
        if (conflicts.Count > 0)
        {
            return new QualityApplicabilityEvaluation(ApplicabilityDecisions.Conflict,
                "Applicable quality plans conflict and require configuration resolution before inspection.",
                selected.Select(m => ToView(m.Plan, m.Rules, [])).ToList(),
                conflicts, selected.Select(m => m.Plan).ToList());
        }

        var plans = new List<ApplicablePlanView>();
        foreach (var (plan, rules) in selected)
        {
            var reasons = new List<string>
            {
                rules.Count == 0 ? "Default plan (no applicability rules)." : $"Matched {rules.Count} applicability rule group(s).",
                $"Priority {plan.Priority}; version {plan.VersionNumber}."
            };
            if (plan.IsMandatory) reasons.Add("Mandatory plan.");
            plans.Add(ToView(plan, rules, reasons));
        }
        var summary = selected.Count == 1
            ? $"Quality plan {ordered[0].Plan.Code} v{ordered[0].Plan.VersionNumber} applies."
            : $"{selected.Count} mandatory quality plans apply and were combined deterministically.";
        return new QualityApplicabilityEvaluation(ApplicabilityDecisions.Applicable, summary, plans, [], selected.Select(m => m.Plan).ToList());
    }

    private static ApplicablePlanView ToView(QualityPlanCandidate p, IReadOnlyList<QualityPlanRuleView> matchedRules, IReadOnlyList<string> reasons) =>
        new(p.PlanId, p.Code, p.Name, p.PlanVersionId, p.VersionNumber, p.Priority, p.IsMandatory,
            p.AllowConditionalAcceptance, p.Stages, matchedRules, reasons);
}
