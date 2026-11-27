// MP26: typed Copilot tool over the deterministic quality-pattern service.
// The tool never calculates rates from narrative text and never asserts cause.

using System.Globalization;
using DentalLab.Application.Identity;
using DentalLab.Application.QualityIntelligence;

namespace DentalLab.Application.AI;

public sealed class CopilotQualityPatternTool(QualityPatternService patterns) : ICopilotTool
{
    public string Intent => CopilotIntent.QualityPatterns;
    public string Permission => "quality.read";

    public async Task<CopilotToolResult> ExecuteAsync(
        MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has(Permission))
            return new CopilotDraft(Intent, request.Lang, "title.qualityPatterns").Forbidden(Permission);
        var draft = new CopilotDraft(Intent, request.Lang, "title.qualityPatterns")
            .Base(missing: false, redaction: false);
        draft.Limitations.Add(CopilotText.P(request.Lang, "limit.qualityPatterns"));

        var report = await patterns.GetReportAsync(ctx, QualityPatternService.DefaultDays, ct);
        if (report.IsFailure)
        {
            if (report.Error!.Code == "forbidden") return draft.Forbidden(Permission);
            return draft.Build(CopilotText.F(request.Lang, "answer.retrievalFailed"));
        }
        var r = report.Value;
        var topCriterion = r.CriterionPatterns.FirstOrDefault();
        var topNcr = r.NcrPatterns.FirstOrDefault();
        draft.Facts.Add(new CopilotFact("inspections",
            CopilotText.P(request.Lang, "fact.inspections"), Fmt(r.Overview.Inspections), "verified"));
        draft.Facts.Add(new CopilotFact("failedRate",
            CopilotText.P(request.Lang, "fact.failedRate"),
            r.Overview.FailedRate.Value is { } rate
                ? $"{Fmt(rate * 100)}% ({r.Overview.FailedRate.Numerator}/{r.Overview.FailedRate.Denominator})"
                : "—", "verified"));
        draft.Facts.Add(new CopilotFact("patterns",
            CopilotText.P(request.Lang, "fact.patterns"), Fmt(r.Insights.Count), "verified"));
        if (topCriterion is not null)
            draft.Facts.Add(new CopilotFact("topCriterion",
                CopilotText.P(request.Lang, "fact.topCriterion"),
                $"{AiRedaction.Truncate(topCriterion.Item, 80)} · {topCriterion.Failed}/{topCriterion.Applicable}",
                "baseline"));
        if (topNcr is not null)
            draft.Facts.Add(new CopilotFact("topNcr",
                CopilotText.P(request.Lang, "fact.topNcr"),
                $"{AiRedaction.Truncate(topNcr.Category, 80)} · {topNcr.Count}", "baseline"));
        draft.Facts.Add(new CopilotFact("rework",
            CopilotText.P(request.Lang, "fact.rework"), Fmt(r.Overview.ReworkTasks), "verified"));
        draft.Sources.Add(new CopilotSource("quality-intelligence", ctx.OrgId.ToString(),
            CopilotText.P(request.Lang, "title.qualityPatterns"),
            CopilotRoutes.QualityIntelligence(ctx.OrgId), r.GeneratedAtUtc));
        draft.Sources.Add(new CopilotSource("quality-center", ctx.OrgId.ToString(),
            CopilotText.P(request.Lang, "title.quality"),
            CopilotRoutes.Quality(ctx.OrgId), r.GeneratedAtUtc));
        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.qualityPatterns"),
            CopilotText.P(request.Lang, "sug.qualityPatterns")));

        if (r.Insights.Count == 0)
            return draft.Build(CopilotText.P(request.Lang, "answer.qualityPatternsNone"));
        return draft.Build(CopilotText.F(request.Lang, "answer.qualityPatterns",
            Fmt(r.Overview.Inspections), Fmt(r.Insights.Count),
            AiRedaction.Truncate(topCriterion?.Item ?? "—", 80),
            AiRedaction.Truncate(topNcr?.Category ?? "—", 80)));
    }

    private static string Fmt(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Fmt(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
}
