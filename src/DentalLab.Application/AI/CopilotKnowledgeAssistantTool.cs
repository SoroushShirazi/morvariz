// MP27: typed Copilot capability over the authorized knowledge-assistant
// service. The tool receives only already-authorized, bounded evidence; it has
// no SQL, filesystem, network or mutation surface.

using DentalLab.Application.Identity;
using DentalLab.Application.KnowledgeAssistant;

namespace DentalLab.Application.AI;

public sealed class CopilotKnowledgeAssistantTool(
    KnowledgeAssistantService assistant) : ICopilotTool
{
    public string Intent => CopilotIntent.KnowledgeAssistant;
    public string Permission => "knowledge.read";

    public async Task<CopilotToolResult> ExecuteAsync(
        MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has(Permission))
            return new CopilotDraft(Intent, request.Lang, "title.knowledgeAssistant")
                .Forbidden(Permission);

        var draft = new CopilotDraft(Intent, request.Lang, "title.knowledgeAssistant")
            .Base(missing: false, redaction: true);
        draft.Limitations.Add(CopilotText.P(request.Lang, "limit.knowledgeAssistant"));

        var outcome = await assistant.AskAsync(ctx, new KnowledgeAskRequest(
            request.Question, KnowledgeSourceKind.All, VerifiedOnly: false,
            ManufacturerId: null, ProductId: null), ct);
        if (outcome.IsFailure)
        {
            if (outcome.Error!.Code == "forbidden") return draft.Forbidden(Permission);
            return draft.Build(CopilotText.P(request.Lang, "answer.retrievalFailed"));
        }

        var answer = outcome.Value;
        if (answer.Evidence.Count == 0)
            return draft.Build(CopilotText.P(request.Lang, "answer.knowledgeAssistantNone"),
                notFound: true);

        var verified = answer.Evidence.Count(e => e.Verified && !e.Superseded);
        var lines = new List<string>();
        for (var i = 0; i < answer.Evidence.Count; i++)
        {
            var e = answer.Evidence[i];
            var label = $"{i + 1}. {AiRedaction.Truncate(e.Title, 100)}";
            var meta = string.Join(" · ", new[]
            {
                e.Verified ? "verified" : "unverified",
                e.DeclaredRevision is null ? null : $"r{e.DeclaredRevision}",
                e.PageNumber is null ? null : $"p{e.PageNumber}",
                e.SectionTitle
            }.Where(v => !string.IsNullOrWhiteSpace(v)));
            lines.Add($"{label} — {meta}");
            if (!string.IsNullOrWhiteSpace(e.Excerpt))
                lines.Add(AiRedaction.Truncate(e.Excerpt, 240));
            draft.Facts.Add(new CopilotFact(
                e.CitationId, AiRedaction.Truncate(e.Title, 80),
                $"{meta} · {AiRedaction.Truncate(e.Excerpt, 180)}",
                e.Verified ? "verified" : "unverified"));
            draft.Sources.Add(new CopilotSource(
                "knowledge", e.CitationId, AiRedaction.Truncate(e.Title, 120), e.Route));
        }

        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.knowledgeAssistant"),
            CopilotText.P(request.Lang, "sug.knowledgeAssistant")));
        return draft.Build(
            CopilotText.F(request.Lang, "answer.knowledgeAssistant",
                answer.Evidence.Count, verified)
            + "\n\n" + string.Join("\n", lines));
    }
}
