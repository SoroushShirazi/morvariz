// MP21: case intelligence tools. The summary reuses the MP20 presentation
// projection, so every section is already permission-scoped server-side and
// nothing is re-derived here.

using DentalLab.Application.Cases;
using DentalLab.Application.Identity;

namespace DentalLab.Application.AI;

public sealed class CopilotCaseSummaryTool(
    CasePresentationService presentation) : ICopilotTool
{
    public string Intent => CopilotIntent.CaseSummary;
    public string Permission => "cases.read";

    public async Task<CopilotToolResult> ExecuteAsync(
        MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has(Permission))
            return new CopilotDraft(Intent, request.Lang, "title.caseSummary").Forbidden(Permission);
        if (request.CaseId is null)
        {
            var missing = new CopilotDraft(Intent, request.Lang, "title.caseSummary").Base();
            return missing.Build(CopilotText.P(request.Lang, "answer.missingContext"));
        }

        var outcome = await presentation.GetInternalAsync(ctx, request.CaseId.Value, ct);
        if (outcome.IsFailure)
        {
            var draft = new CopilotDraft(Intent, request.Lang, "title.caseSummary").Base();
            if (outcome.Error!.Code == "forbidden") return draft.Forbidden(Permission);
            if (outcome.Error.Code == "not-found")
                return draft.Build(CopilotText.P(request.Lang, "answer.caseNotFound"), notFound: true);
            return draft.Build(CopilotText.P(request.Lang, "answer.retrievalFailed"));
        }

        var p = outcome.Value;
        var draft2 = new CopilotDraft(Intent, request.Lang, "title.caseSummary").Base();
        var status = CopilotText.StatusValue(request.Lang, p.Status);
        var priority = CopilotText.PriorityValue(request.Lang, p.Priority);
        var blocked = p.Production?.Count(t => t.Status == "Blocked") ?? 0;
        var inspections = p.Quality?.Inspections.Count ?? 0;
        var holds = p.Quality?.Holds.Count ?? 0;
        var design = p.Design?.ActiveHandoff;

        void Fact(string key, string value, string kind = "text") =>
            draft2.Facts.Add(new CopilotFact(key,
                CopilotText.P(request.Lang, $"label.{key}"), value, kind));

        Fact("status", status, "status");
        Fact("priority", priority, "status");
        if (p.DueDate is not null) Fact("due", p.DueDate.Value.ToString("yyyy-MM-dd"), "date");
        Fact("clinic", p.ClinicName);
        Fact("teeth", p.Chart.TeethWithLines.ToString());
        Fact("restorations", p.Lines.Count.ToString());
        Fact("production", (p.Production?.Count ?? 0).ToString());
        if (blocked > 0) Fact("blocked", blocked.ToString(), "status");
        Fact("quality", (inspections + holds).ToString());
        if (holds > 0) Fact("holds", holds.ToString(), "status");
        Fact("assets", p.Assets.Count.ToString());
        Fact("materials", (p.Materials?.Count ?? 0).ToString());
        if (design is not null)
            Fact("designPin",
                $"{AiRedaction.Truncate(design.FileName, 80)} · v{design.AssetVersion}");
        var last = p.Timeline.FirstOrDefault();
        if (last is not null) Fact("lastActivity", last.AtUtc.ToString("O"), "datetime");

        var answer = CopilotText.F(request.Lang, "answer.caseSummary", p.CaseNumber, status, priority) + " " +
            CopilotText.F(request.Lang, "answer.caseFacts",
                p.Lines.Count, p.Assets.Count, p.Production?.Count ?? 0, inspections + holds);

        var attention = new List<string>();
        foreach (var task in p.Production ?? [])
            foreach (var code in task.BlockerCodes.Take(2))
                attention.Add($"{CopilotText.BlockerValue(request.Lang, code)} — "
                    + AiRedaction.Truncate(task.Title, 60));
        foreach (var hold in p.Quality?.Holds ?? [])
            attention.Add($"{CopilotText.P(request.Lang, "label.holds")} — "
                + AiRedaction.Truncate(hold.Reason, 100));
        if (attention.Count > 0)
            answer += "\n\n" + CopilotText.F(request.Lang, "answer.blockers",
                "\n- " + string.Join("\n- ", attention.Take(3)));

        var caseRoute = CopilotRoutes.Case(ctx.OrgId, p.CaseId);
        draft2.Sources.Add(new CopilotSource("case", p.CaseId.ToString(),
            $"Case {p.CaseNumber}", caseRoute, p.CreatedAtUtc));
        draft2.Sources.Add(new CopilotSource("case-presentation", p.CaseId.ToString(),
            CopilotText.P(request.Lang, "title.caseSummary"),
            CopilotRoutes.Presentation(ctx.OrgId, p.CaseId), p.GeneratedAtUtc));
        foreach (var task in (p.Production ?? []).Take(5))
            draft2.Sources.Add(new CopilotSource("production-job", task.TaskId.ToString(),
                $"{AiRedaction.Truncate(task.Title, 80)} · {CopilotText.StatusValue(request.Lang, task.Status)}",
                CopilotRoutes.CadCamJob(ctx.OrgId, task.TaskId), task.CreatedAtUtc));
        if (p.Design is not null)
            draft2.Sources.Add(new CopilotSource("design", p.CaseId.ToString(),
                CopilotText.P(request.Lang, "title.design"),
                CopilotRoutes.PresentationSection(ctx.OrgId, p.CaseId, "design")));
        if (p.Quality is not null)
            draft2.Sources.Add(new CopilotSource("quality", p.CaseId.ToString(),
                CopilotText.P(request.Lang, "title.quality"),
                CopilotRoutes.PresentationSection(ctx.OrgId, p.CaseId, "quality")));
        foreach (var asset in p.Assets.Take(4))
            draft2.Sources.Add(new CopilotSource("asset", asset.AssetId.ToString(),
                $"{AiRedaction.Truncate(asset.FileName, 80)} v{asset.Version?.ToString() ?? "-"}",
                CopilotRoutes.Studio(ctx.OrgId, p.CaseId, asset.AssetId), asset.CreatedAtUtc));

        draft2.Context = new CopilotContext("case", p.CaseId.ToString(),
            $"Case {p.CaseNumber}", caseRoute);
        draft2.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.blockedJobs"),
            CopilotText.P(request.Lang, "sug.blockedJobs")));
        draft2.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.quality"),
            CopilotText.P(request.Lang, "sug.quality")));
        draft2.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.assets"),
            CopilotText.P(request.Lang, "sug.assets")));
        draft2.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.materials"),
            CopilotText.P(request.Lang, "sug.materials")));

        return draft2.Build(answer);
    }
}

public sealed class CopilotCaseSearchTool(CaseService cases) : ICopilotTool
{
    public string Intent => CopilotIntent.CaseSearch;
    public string Permission => "cases.read";

    public async Task<CopilotToolResult> ExecuteAsync(
        MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has(Permission))
            return new CopilotDraft(Intent, request.Lang, "title.caseSearch").Forbidden(Permission);

        var term = CopilotIntent.ExtractSearchTerm(request.Question);
        var outcome = await cases.SearchAsync(
            ctx, term, null, null, null, includeClosed: true, "newest", 1, 8, ct: ct);
        var draft = new CopilotDraft(Intent, request.Lang, "title.caseSearch").Base();
        if (outcome.IsFailure)
        {
            if (outcome.Error!.Code == "forbidden") return draft.Forbidden(Permission);
            return draft.Build(CopilotText.P(request.Lang, "answer.retrievalFailed"));
        }

        var items = outcome.Value.Items;
        if (items.Count == 0)
            return draft.Build(CopilotText.P(request.Lang, "answer.noCases"));

        foreach (var c in items)
        {
            draft.Facts.Add(new CopilotFact(
                c.CaseId.ToString(), c.CaseNumber,
                $"{CopilotText.StatusValue(request.Lang, c.Status)} · {AiRedaction.Truncate(c.ClinicName, 60)}",
                "status"));
            draft.Sources.Add(new CopilotSource("case", c.CaseId.ToString(),
                $"Case {c.CaseNumber}", CopilotRoutes.Case(ctx.OrgId, c.CaseId), c.CreatedAtUtc));
        }

        if (items.Count == 1)
        {
            var one = items[0];
            draft.Suggestions.Add(new CopilotSuggestion(
                CopilotText.P(request.Lang, "sug.summarizeCase"),
                $"{CopilotText.P(request.Lang, "sug.summarizeCase")}: {one.CaseNumber}"));
        }
        else
        {
            draft.Suggestions.Add(new CopilotSuggestion(
                CopilotText.P(request.Lang, "sug.attention"),
                CopilotText.P(request.Lang, "sug.attention")));
        }

        return draft.Build(CopilotText.F(request.Lang, "answer.caseMatches", items.Count));
    }
}
