// MP21: production, quality and attention tools. All values come from the
// existing production visualization / inspection / hold services; blockers are
// the same codes the production workspace already derives.

using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Quality;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.AI;

public sealed class CopilotProductionTool(
    ProductionService production,
    ProductionVisualizationService visualization) : ICopilotTool
{
    public string Intent => CopilotIntent.Production;
    public string Permission => "tasks.read";

    private static string? StatusFilter(string q)
    {
        if (q.Contains("blocked", StringComparison.Ordinal) || q.Contains("مسدود", StringComparison.Ordinal)
            || q.Contains("محظور", StringComparison.Ordinal) || q.Contains("blockiert", StringComparison.Ordinal))
            return "Blocked";
        if (q.Contains("in progress", StringComparison.Ordinal) || q.Contains("active", StringComparison.Ordinal)
            || q.Contains("در حال", StringComparison.Ordinal) || q.Contains("قيد التنفيذ", StringComparison.Ordinal)
            || q.Contains("in bearbeitung", StringComparison.Ordinal))
            return "InProgress";
        if (q.Contains("completed", StringComparison.Ordinal) || q.Contains("تکمیل", StringComparison.Ordinal)
            || q.Contains("مكتمل", StringComparison.Ordinal) || q.Contains("abgeschlossen", StringComparison.Ordinal))
            return "Completed";
        return null;
    }

    public async Task<CopilotToolResult> ExecuteAsync(
        MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has(Permission))
            return new CopilotDraft(Intent, request.Lang, "title.production").Forbidden(Permission);

        var draft = new CopilotDraft(Intent, request.Lang, "title.production")
            .Base(registry: true);
        var jobs = new List<ProductionJobSummary>();

        if (request.TaskId is not null)
        {
            var job = await visualization.GetAsync(ctx, ctx.OrgId, request.TaskId.Value, ct);
            if (job.IsFailure)
            {
                if (job.Error!.Code == "forbidden") return draft.Forbidden(Permission);
                if (job.Error.Code == "not-found")
                    return draft.Build(CopilotText.P(request.Lang, "answer.productionNone"), notFound: true);
                return draft.Build(CopilotText.P(request.Lang, "answer.retrievalFailed"));
            }
            jobs.Add(job.Value.Summary);
            draft.Context = new CopilotContext("productionJob", job.Value.Summary.TaskId.ToString(),
                $"{AiRedaction.Truncate(job.Value.Summary.Title, 80)}",
                CopilotRoutes.CadCamJob(ctx.OrgId, job.Value.Summary.TaskId));
        }
        else if (request.CaseId is not null)
        {
            var page = await production.SearchTasksAsync(
                ctx, request.CaseId, null, StatusFilter(request.Question.ToLowerInvariant()),
                null, false, null, "created", 1, 5, ct);
            if (page.IsFailure)
            {
                if (page.Error!.Code == "forbidden") return draft.Forbidden(Permission);
                if (page.Error.Code == "not-found")
                    return draft.Build(CopilotText.P(request.Lang, "answer.caseNotFound"), notFound: true);
                return draft.Build(CopilotText.P(request.Lang, "answer.retrievalFailed"));
            }
            foreach (var task in page.Value.Items)
            {
                var job = await visualization.GetAsync(ctx, ctx.OrgId, task.TaskId, ct);
                if (job.IsSuccess) jobs.Add(job.Value.Summary);
            }
        }
        else
        {
            var page = await visualization.ListAsync(
                ctx, ctx.OrgId, null, StatusFilter(request.Question.ToLowerInvariant()),
                null, null, null, null, null, "status", 1, 8, ct);
            if (page.IsFailure)
            {
                if (page.Error!.Code == "forbidden") return draft.Forbidden(Permission);
                return draft.Build(CopilotText.P(request.Lang, "answer.retrievalFailed"));
            }
            jobs.AddRange(page.Value.Items);
        }

        if (jobs.Count == 0)
            return draft.Build(CopilotText.P(request.Lang, "answer.productionNone"));

        var blocked = jobs.Count(j => j.Status == "Blocked");
        foreach (var job in jobs.Take(8))
        {
            var blocker = job.Blockers.FirstOrDefault();
            draft.Facts.Add(new CopilotFact(
                job.TaskId.ToString(),
                AiRedaction.Truncate(job.Title, 80),
                $"{CopilotText.StatusValue(request.Lang, job.Status)}"
                + (job.CaseNumber is null ? "" : $" · {job.CaseNumber}")
                + (blocker is null ? "" : $" · {CopilotText.BlockerValue(request.Lang, blocker.Code)}"),
                job.Status == "Blocked" ? "blocked" : "status"));
            draft.Sources.Add(new CopilotSource("production-job", job.TaskId.ToString(),
                $"{AiRedaction.Truncate(job.Title, 80)} · {CopilotText.StatusValue(request.Lang, job.Status)}",
                CopilotRoutes.CadCamJob(ctx.OrgId, job.TaskId), job.LastActivityAtUtc));
            if (job.CaseId != Guid.Empty)
                draft.Sources.Add(new CopilotSource("case", job.CaseId.ToString(),
                    $"Case {job.CaseNumber ?? job.CaseId.ToString()[..8]}",
                    CopilotRoutes.Case(ctx.OrgId, job.CaseId), job.CreatedAtUtc));
            foreach (var b in job.Blockers.Take(2))
            {
                var href = b.Href.StartsWith($"/org/{ctx.OrgId}", StringComparison.Ordinal)
                    ? b.Href : CopilotRoutes.CadCamJob(ctx.OrgId, job.TaskId);
                draft.Sources.Add(new CopilotSource("production-blocker",
                    $"{job.TaskId}:{b.Code}", $"{CopilotText.BlockerValue(request.Lang, b.Code)}"
                    + (string.IsNullOrWhiteSpace(b.Detail) ? "" : $" · {AiRedaction.Truncate(b.Detail, 100)}"),
                    href, job.LastActivityAtUtc));
            }
        }

        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.quality"),
            CopilotText.P(request.Lang, "sug.quality")));
        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.assets"),
            CopilotText.P(request.Lang, "sug.assets")));
        if (request.CaseId is not null)
            draft.Context = new CopilotContext("case", request.CaseId.Value.ToString(),
                $"Case {jobs[0].CaseNumber ?? request.CaseId.Value.ToString()[..8]}",
                CopilotRoutes.Case(ctx.OrgId, request.CaseId.Value));

        return draft.Build(CopilotText.F(request.Lang, "answer.production", jobs.Count, blocked));
    }
}

public sealed class CopilotQualityTool(
    ProductionService production,
    QualityHoldService holds,
    IQualityInspectionStore inspections,
    IQualityHoldStore holdStore) : ICopilotTool
{
    public string Intent => CopilotIntent.Quality;
    public string Permission => "quality.read";

    public async Task<CopilotToolResult> ExecuteAsync(
        MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has(Permission))
            return new CopilotDraft(Intent, request.Lang, "title.quality").Forbidden(Permission);

        var draft = new CopilotDraft(Intent, request.Lang, "title.quality").Base();
        var inspectionRows = new List<InspectionDetails>();
        var holdRows = new List<QualityHoldDetails>();

        if (request.CaseId is not null)
        {
            var result = await production.ListInspectionsAsync(ctx, request.CaseId.Value, ct);
            if (result.IsFailure)
            {
                if (result.Error!.Code == "forbidden") return draft.Forbidden(Permission);
                if (result.Error.Code == "not-found")
                    return draft.Build(CopilotText.P(request.Lang, "answer.caseNotFound"), notFound: true);
                return draft.Build(CopilotText.P(request.Lang, "answer.retrievalFailed"));
            }
            inspectionRows.AddRange(result.Value);

            var caseHolds = await holdStore.ListActiveForScopeAsync(
                ctx.OrgId, HoldScopeKind.Case, request.CaseId.Value, ct);
            foreach (var row in caseHolds)
                holdRows.Add(ToDetails(ctx, row));

            if (ctx.Has("tasks.read"))
            {
                var tasks = await production.SearchTasksAsync(
                    ctx, request.CaseId, null, null, null, false, null, null, 1, 20, ct);
                if (tasks.IsSuccess)
                    foreach (var task in tasks.Value.Items.Take(10))
                    {
                        var taskHolds = await holdStore.ListActiveForScopeAsync(
                            ctx.OrgId, HoldScopeKind.Task, task.TaskId, ct);
                        foreach (var row in taskHolds)
                            holdRows.Add(ToDetails(ctx, row));
                    }
            }

            foreach (var i in inspectionRows.Take(8))
            {
                draft.Facts.Add(new CopilotFact(i.InspectionId.ToString(),
                    CopilotText.StatusValue(request.Lang, i.Verdict),
                    AiRedaction.Truncate(i.Reason ?? CopilotText.P(request.Lang, "answer.noData"), 140),
                    i.Verdict == "Fail" ? "fail" : "verified"));
                draft.Sources.Add(new CopilotSource("inspection", i.InspectionId.ToString(),
                    $"Inspection · {CopilotText.StatusValue(request.Lang, i.Verdict)}",
                    CopilotRoutes.PresentationSection(ctx.OrgId, request.CaseId.Value, "quality"),
                    i.CreatedAtUtc));
            }
            foreach (var h in holdRows.Take(8))
            {
                draft.Facts.Add(new CopilotFact(h.HoldId.ToString(),
                    CopilotText.P(request.Lang, "label.holds"),
                    AiRedaction.Truncate(h.Reason, 140), "hold"));
                draft.Sources.Add(new CopilotSource("quality-hold", h.HoldId.ToString(),
                    $"Hold · {AiRedaction.Truncate(h.ScopeLabel, 60)}",
                    CopilotRoutes.PresentationSection(ctx.OrgId, request.CaseId.Value, "quality"),
                    h.CreatedAtUtc));
            }
            draft.Sources.Add(new CopilotSource("case", request.CaseId.Value.ToString(),
                $"Case {request.CaseId.Value.ToString()[..8]}",
                CopilotRoutes.Case(ctx.OrgId, request.CaseId.Value)));
            draft.Sources.Add(new CopilotSource("quality-center", ctx.OrgId.ToString(),
                CopilotText.P(request.Lang, "title.quality"), CopilotRoutes.Quality(ctx.OrgId)));
            draft.Context = new CopilotContext("case", request.CaseId.Value.ToString(),
                $"Case {request.CaseId.Value.ToString()[..8]}",
                CopilotRoutes.Case(ctx.OrgId, request.CaseId.Value));

            var answer = inspectionRows.Count == 0
                ? CopilotText.P(request.Lang, "answer.noInspections")
                : CopilotText.F(request.Lang, "answer.qualityCase", inspectionRows.Count, holdRows.Count);
            if (inspectionRows.Count == 0 && holdRows.Count > 0)
                answer += " " + CopilotText.F(request.Lang, "answer.qualityCase", 0, holdRows.Count);
            return draft.Build(answer);
        }

        var recentHolds = await holds.ListRecentAsync(ctx, ct);
        if (recentHolds.IsFailure)
        {
            if (recentHolds.Error!.Code == "forbidden") return draft.Forbidden(Permission);
            return draft.Build(CopilotText.P(request.Lang, "answer.retrievalFailed"));
        }
        holdRows.AddRange(recentHolds.Value.Where(h => h.Status == "Active").Take(8));

        var fails = await inspections.ListRecentFailsAsync(ctx.OrgId, 5, ct);
        foreach (var i in fails)
        {
            draft.Facts.Add(new CopilotFact(i.InspectionId.ToString(),
                CopilotText.StatusValue(request.Lang, "Fail"),
                AiRedaction.Truncate(i.Reason ?? CopilotText.P(request.Lang, "answer.noData"), 140),
                "fail"));
            draft.Sources.Add(new CopilotSource("inspection", i.InspectionId.ToString(),
                $"Inspection · {CopilotText.StatusValue(request.Lang, "Fail")}",
                CopilotRoutes.Quality(ctx.OrgId), i.CreatedAtUtc));
        }
        foreach (var h in holdRows)
        {
            draft.Facts.Add(new CopilotFact(h.HoldId.ToString(),
                CopilotText.P(request.Lang, "label.holds"),
                AiRedaction.Truncate(h.Reason, 140), "hold"));
            draft.Sources.Add(new CopilotSource("quality-hold", h.HoldId.ToString(),
                $"Hold · {AiRedaction.Truncate(h.ScopeLabel, 60)}",
                CopilotRoutes.Quality(ctx.OrgId), h.CreatedAtUtc));
        }
        draft.Sources.Add(new CopilotSource("quality-center", ctx.OrgId.ToString(),
            CopilotText.P(request.Lang, "title.quality"), CopilotRoutes.Quality(ctx.OrgId)));
        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.attention"),
            CopilotText.P(request.Lang, "sug.attention")));
        return draft.Build(CopilotText.F(request.Lang, "answer.qualityOrg", holdRows.Count));
    }

    private static QualityHoldDetails ToDetails(MembershipContext ctx, QualityHold h) =>
        new(h.HoldId, h.ScopeKind.ToString(), h.ScopeId,
            h.ScopeKind == HoldScopeKind.Case ? "Case" : "Production task",
            h.Reason, h.Status.ToString(), h.CreatedByMembershipId, h.CreatedAtUtc,
            h.ReleasedByMembershipId, h.ReleasedAtUtc, h.ReleaseNote);
}

public sealed class CopilotAttentionTool(
    CaseService cases,
    ProductionVisualizationService visualization,
    QualityHoldService holds) : ICopilotTool
{
    public string Intent => CopilotIntent.Attention;
    public string Permission => "cases.read";

    public async Task<CopilotToolResult> ExecuteAsync(
        MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has(Permission))
            return new CopilotDraft(Intent, request.Lang, "title.attention").Forbidden(Permission);

        var draft = new CopilotDraft(Intent, request.Lang, "title.attention")
            .Base(registry: true, redaction: false);
        var open = await cases.SearchAsync(
            ctx, null, "Open", null, null, includeClosed: false, "newest", 1, 5, ct: ct);
        if (open.IsFailure && open.Error!.Code == "forbidden") return draft.Forbidden(Permission);
        var openCount = open.IsSuccess ? open.Value.Total : 0;

        var blockedCount = 0;
        if (ctx.Has("tasks.read"))
        {
            var page = await visualization.ListAsync(
                ctx, ctx.OrgId, null, "Blocked", null, null, null, null, null,
                "status", 1, 5, ct);
            if (page.IsSuccess)
            {
                blockedCount = page.Value.Total;
                foreach (var job in page.Value.Items)
                {
                    draft.Facts.Add(new CopilotFact(job.TaskId.ToString(),
                        AiRedaction.Truncate(job.Title, 80),
                        $"{CopilotText.StatusValue(request.Lang, job.Status)}"
                        + (job.CaseNumber is null ? "" : $" · {job.CaseNumber}"),
                        "blocked"));
                    draft.Sources.Add(new CopilotSource("production-job", job.TaskId.ToString(),
                        AiRedaction.Truncate(job.Title, 80),
                        CopilotRoutes.CadCamJob(ctx.OrgId, job.TaskId), job.LastActivityAtUtc));
                }
            }
            else if (!page.IsSuccess && page.Error!.Code == "forbidden")
                draft.Limitations.Add(CopilotText.P(request.Lang, "limit.permission"));
        }

        var holdCount = 0;
        if (ctx.Has("quality.read"))
        {
            var recent = await holds.ListRecentAsync(ctx, ct);
            if (recent.IsSuccess)
            {
                var active = recent.Value.Where(h => h.Status == "Active").ToList();
                holdCount = active.Count;
                foreach (var h in active.Take(3))
                    draft.Facts.Add(new CopilotFact(h.HoldId.ToString(),
                        CopilotText.P(request.Lang, "label.holds"),
                        AiRedaction.Truncate(h.Reason, 120), "hold"));
            }
        }

        if (open.IsSuccess)
            foreach (var c in open.Value.Items.Take(3))
            {
                draft.Facts.Add(new CopilotFact(c.CaseId.ToString(), c.CaseNumber,
                    $"{CopilotText.StatusValue(request.Lang, c.Status)} · {AiRedaction.Truncate(c.ClinicName, 50)}",
                    "status"));
                draft.Sources.Add(new CopilotSource("case", c.CaseId.ToString(),
                    $"Case {c.CaseNumber}", CopilotRoutes.Case(ctx.OrgId, c.CaseId), c.CreatedAtUtc));
            }

        draft.Sources.Add(new CopilotSource("cases", ctx.OrgId.ToString(),
            CopilotText.P(request.Lang, "title.caseSearch"), CopilotRoutes.Cases(ctx.OrgId)));
        if (ctx.Has("tasks.read"))
            draft.Sources.Add(new CopilotSource("production", ctx.OrgId.ToString(),
                CopilotText.P(request.Lang, "title.production"), CopilotRoutes.CadCam(ctx.OrgId)));
        if (ctx.Has("quality.read"))
            draft.Sources.Add(new CopilotSource("quality-center", ctx.OrgId.ToString(),
                CopilotText.P(request.Lang, "title.quality"), CopilotRoutes.Quality(ctx.OrgId)));

        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.blockedJobs"),
            CopilotText.P(request.Lang, "sug.blockedJobs")));
        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.capabilities"),
            CopilotText.P(request.Lang, "sug.capabilities")));
        return draft.Build(CopilotText.F(request.Lang, "answer.attention",
            openCount, blockedCount, holdCount));
    }
}
