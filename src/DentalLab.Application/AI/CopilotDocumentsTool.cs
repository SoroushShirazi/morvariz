// MP24: typed Copilot tool for document discovery. It calls the authorized
// document service only; there is no direct storage, SQL, or model access.

using System.Text.RegularExpressions;
using DentalLab.Application.Cases;
using DentalLab.Application.Documents;
using DentalLab.Application.Identity;

namespace DentalLab.Application.AI;

public sealed partial class CopilotDocumentsTool(
    DocumentIntelligenceService documents,
    CaseService cases) : ICopilotTool
{
    public string Intent => CopilotIntent.Documents;
    public string Permission => "assets.read";

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();

    private static readonly string[] CommandWords =
    [
        "find", "show", "search", "open", "list", "summarize", "summary", "get",
        "document", "documents", "pdf", "file", "files", "the", "for", "of", "about",
        "manufacturer", "product", "related", "case", "please",
        "سند", "اسناد", "مدرک", "پیدا", "نشان", "بده", "جستجو", "مستند", "مستندات",
        "أظهر", "اعرض", "ابحث", "مستند", "وثيقة", "dokument", "dokumente", "zeige", "suche"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has(Permission))
            return new CopilotDraft(Intent, request.Lang, "title.documents").Forbidden(Permission);

        var draft = new CopilotDraft(Intent, request.Lang, "title.documents")
            .Base(missing: false, redaction: false);
        draft.Limitations.Add(CopilotText.P(request.Lang, "limit.documents"));

        var term = ExtractTerm(request.Question);
        IReadOnlyList<DocumentRow> rows;
        int total;
        if (request.CaseId is not null)
        {
            var check = await cases.GetAsync(ctx, request.CaseId.Value, ct);
            if (check.IsFailure)
            {
                if (check.Error!.Code == "forbidden") return draft.Forbidden(Permission);
                if (check.Error.Code == "not-found")
                    return draft.Build(CopilotText.P(request.Lang, "answer.caseNotFound"), notFound: true);
            }
            var listed = await documents.ListAsync(ctx, term, null, null, null, null,
                request.CaseId, null, null, null, null, null, null, true, 1, 8, ct);
            if (listed.IsFailure)
            {
                if (listed.Error!.Code == "forbidden") return draft.Forbidden(Permission);
                return draft.Build(CopilotText.P(request.Lang, "answer.retrievalFailed"));
            }
            rows = listed.Value.Items;
            total = listed.Value.Total;
        }
        else
        {
            if (term is null)
                return draft.Build(CopilotText.P(request.Lang, "answer.missingContext"));
            var page = await documents.SearchAsync(ctx, term, null, null, null,
                null, null, null, 1, 8, ct);
            if (page.IsFailure)
            {
                if (page.Error!.Code == "forbidden") return draft.Forbidden(Permission);
                return draft.Build(CopilotText.P(request.Lang, "answer.retrievalFailed"));
            }
            rows = page.Value.Items.Select(i => i.Document).ToList();
            total = page.Value.Total;
        }

        if (rows.Count == 0)
            return draft.Build(CopilotText.P(request.Lang, "answer.documentsNone"), notFound: true);

        var verified = rows.Count(r => r.VerificationState == "HumanVerified");
        var awaiting = rows.Count - verified;
        foreach (var row in rows.Take(8))
        {
            var value = $"{LandingLabel(request.Lang, row.Family)} · {row.ProcessingState} · "
                + $"{row.VerificationState}"
                + (string.IsNullOrWhiteSpace(row.DeclaredRevision) ? "" : $" · r{row.DeclaredRevision}");
            draft.Facts.Add(new CopilotFact(
                row.DocumentId.ToString(), AiRedaction.Truncate(row.Title, 80), value, "verified"));
            draft.Sources.Add(new CopilotSource("document", row.DocumentId.ToString(),
                AiRedaction.Truncate(row.Title, 120),
                $"/org/{ctx.OrgId}/documents/{row.DocumentId}", row.CreatedAtUtc));
        }
        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.documents"),
            CopilotText.P(request.Lang, "sug.documents")));
        return draft.Build(CopilotText.F(request.Lang, "answer.documents", total, verified, awaiting));
    }

    private static string? ExtractTerm(string? question)
    {
        var q = Whitespace().Replace((question ?? string.Empty).ToLowerInvariant(), " ").Trim();
        if (q.Length == 0) return null;
        foreach (var word in CommandWords)
            q = Regex.Replace(q, $@"\b{Regex.Escape(word)}\b", " ", RegexOptions.IgnoreCase);
        q = Regex.Replace(q, @"[^\p{L}\p{N}\-_. ]", " ");
        q = Whitespace().Replace(q, " ").Trim();
        return q.Length is < 2 or > 120 ? null : q;
    }

    private static string LandingLabel(string lang, string family) =>
        family switch
        {
            "Prescription" => lang == "fa" ? "نسخه" : lang == "ar" ? "وصفة" : lang == "de" ? "Rezept" : lang == "ru" ? "Рецепт" : "Prescription",
            "Manufacturer" => lang == "fa" ? "سازنده" : lang == "ar" ? "مصنّع" : lang == "de" ? "Hersteller" : lang == "ru" ? "Производитель" : "Manufacturer",
            "ProductDocumentation" => lang == "fa" ? "مستندات محصول" : lang == "ar" ? "مستندات المنتج" : lang == "de" ? "Produktdokumentation" : lang == "ru" ? "Документация продукта" : "Product documentation",
            "Technical" => lang == "fa" ? "فنی" : lang == "ar" ? "فني" : lang == "de" ? "Technisch" : lang == "ru" ? "Техническая" : "Technical",
            "Quality" => lang == "fa" ? "کیفیت" : lang == "ar" ? "جودة" : lang == "de" ? "Qualität" : lang == "ru" ? "Качество" : "Quality",
            "Clinical" => lang == "fa" ? "بالینی" : lang == "ar" ? "سريري" : lang == "de" ? "Klinisch" : lang == "ru" ? "Клиническая" : "Clinical",
            "Unclassified" => lang == "fa" ? "طبقه‌بندی‌نشده" : lang == "ar" ? "غير مصنف" : lang == "de" ? "Nicht klassifiziert" : lang == "ru" ? "Неклассифицировано" : "Unclassified",
            _ => family
        };
}
