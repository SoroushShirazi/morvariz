// MP23: copilot tool for the deterministic workflow intelligence engine. The
// tool retrieves the same backend overview used by the workspace; it never
// calculates a metric itself and never mutates a workflow record.

using DentalLab.Application.Identity;
using DentalLab.Application.Workflows;

namespace DentalLab.Application.AI;

public sealed class CopilotWorkflowTool(WorkflowIntelligenceService intelligence) : ICopilotTool
{
    public string Intent => CopilotIntent.Workflow;
    public string Permission => "tasks.read";

    public async Task<CopilotToolResult> ExecuteAsync(
        MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has(Permission))
            return new CopilotDraft(Intent, request.Lang, "title.workflow").Forbidden(Permission);

        var outcome = await intelligence.GetOverviewAsync(
            ctx, WorkflowKeys.Production, 30, ct);
        var draft = new CopilotDraft(Intent, request.Lang, "title.workflow")
            .Base(registry: true);
        if (outcome.IsFailure)
        {
            if (outcome.Error!.Code == "forbidden") return draft.Forbidden(Permission);
            return draft.Build(CopilotText.P(request.Lang, "answer.retrievalFailed"));
        }

        var data = outcome.Value;
        if (data.Metrics.TotalInstances == 0)
            return draft.Build(CopilotText.P(request.Lang, "answer.workflowNone"));

        draft.Facts.Add(new CopilotFact("workflow-active",
            CopilotText.P(request.Lang, "label.workflowActive"),
            data.Metrics.ActiveInstances.ToString(), "verified"));
        draft.Facts.Add(new CopilotFact("workflow-blocked",
            CopilotText.P(request.Lang, "label.workflowBlocked"),
            data.Metrics.Blocked.ToString(), data.Metrics.Blocked > 0 ? "blocked" : "verified"));
        draft.Facts.Add(new CopilotFact("workflow-insights",
            CopilotText.P(request.Lang, "label.workflowInsights"),
            data.Insights.Count.ToString(), "verified"));

        foreach (var insight in data.Insights.Take(3))
        {
            var unitKey = insight.Unit switch
            {
                "tasks" => insight.PrimaryValue == 1 ? "unit.task" : "unit.tasks",
                "edges" => insight.PrimaryValue == 1 ? "unit.edge" : "unit.edges",
                "hours" => "unit.hours",
                _ => "unit.percent",
            };
            var value = insight.PrimaryValue is null
                ? insight.SampleSize.ToString()
                : $"{insight.PrimaryValue:0.#} {CopilotText.P(request.Lang, unitKey)}";
            draft.Facts.Add(new CopilotFact(insight.Key,
                CopilotText.P(request.Lang, $"insight.{insight.Code}"),
                $"{value} · n={insight.SampleSize}", "insight"));
            foreach (var evidence in insight.Evidence.Take(2))
            {
                if (string.IsNullOrWhiteSpace(evidence.Route)) continue;
                draft.Sources.Add(new CopilotSource(
                    evidence.Kind, evidence.Id, AiRedaction.Truncate(evidence.Label, 120),
                    evidence.Route, evidence.AtUtc));
            }
        }

        draft.Sources.Insert(0, new CopilotSource("workflow-intelligence",
            ctx.OrgId.ToString(), CopilotText.P(request.Lang, "title.workflow"),
            CopilotRoutes.WorkflowIntelligence(ctx.OrgId), data.GeneratedAtUtc));
        draft.Context = new CopilotContext("workflow", WorkflowKeys.Production,
            CopilotText.P(request.Lang, "title.workflow"),
            CopilotRoutes.WorkflowIntelligence(ctx.OrgId));

        draft.Limitations.Add(CopilotText.P(request.Lang, "limit.workflow"));
        draft.Limitations.Add(CopilotText.P(request.Lang, "limit.workflowBounded"));
        draft.Limitations.Add(CopilotText.P(request.Lang, "limit.workflowNoSla"));
        draft.Limitations.Add(CopilotText.P(request.Lang, "limit.workflowBlockedAge"));
        draft.Limitations.Add(CopilotText.P(request.Lang, "limit.workflowHandoff"));
        draft.Limitations.Add(CopilotText.P(request.Lang, "limit.clinical"));

        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.workflow"),
            CopilotText.P(request.Lang, "sug.workflow")));
        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.blockedJobs"),
            CopilotText.P(request.Lang, "sug.blockedJobs")));

        return draft.Build(CopilotText.F(request.Lang, "answer.workflow",
            data.Metrics.ActiveInstances, data.Metrics.Blocked, data.Insights.Count));
    }
}
