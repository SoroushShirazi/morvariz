// MP21: explicit copilot tool layer. Each tool is a stable intent with a fixed
// permission and a typed result. Tools call existing application services only;
// there is no SQL, shell, filesystem or arbitrary HTTP surface.

using DentalLab.Application.Identity;

namespace DentalLab.Application.AI;

public interface ICopilotTool
{
    string Intent { get; }
    string Permission { get; }
    Task<CopilotToolResult> ExecuteAsync(
        MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default);
}

public sealed record CopilotCapabilitySpec(string Intent, string TitleKey, string Permission);

public static class CopilotCapabilityCatalog
{
    public static readonly IReadOnlyList<CopilotCapabilitySpec> All =
    [
        new(CopilotIntent.CaseSummary, "title.caseSummary", "cases.read"),
        new(CopilotIntent.CaseSearch, "title.caseSearch", "cases.read"),
        new(CopilotIntent.Production, "title.production", "tasks.read"),
        new(CopilotIntent.Workflow, "title.workflow", "tasks.read"),
        new(CopilotIntent.Quality, "title.quality", "quality.read"),
        new(CopilotIntent.QualityPatterns, "title.qualityPatterns", "quality.read"),
        new(CopilotIntent.Assets, "title.assets", "assets.read"),
        new(CopilotIntent.Documents, "title.documents", "assets.read"),
        new(CopilotIntent.KnowledgeAssistant, "title.knowledgeAssistant", "knowledge.read"),
        new(CopilotIntent.Forecasting, "title.forecast", "tasks.read"),
        new(CopilotIntent.Materials, "title.materials", "inventory.read"),
        new(CopilotIntent.Equipment, "title.equipment", "equipment.read"),
        new(CopilotIntent.Attention, "title.attention", "cases.read"),
        new(CopilotIntent.Navigation, "title.navigation", ""),
        new(CopilotIntent.Capabilities, "title.capabilities", ""),
    ];

    public static CopilotCapabilityList Build(MembershipContext ctx, string? lang, CopilotEngine? engine = null)
    {
        var items = All.Select(spec => new CopilotCapability(
            spec.Intent,
            CopilotText.P(lang, spec.TitleKey),
            CopilotText.P(lang, "cap.description"),
            spec.Permission,
            string.IsNullOrEmpty(spec.Permission) || ctx.Has(spec.Permission))).ToList();
        return new CopilotCapabilityList(
            engine ?? CopilotEngineInfo.Engine, items, DateTimeOffset.UtcNow);
    }
}

internal sealed class CopilotDraft(string intent, string lang, string titleKey)
{
    public string Intent { get; } = intent;
    public string Lang { get; } = lang;
    public string Title { get; } = CopilotText.P(lang, titleKey);
    public List<CopilotFact> Facts { get; } = [];
    public List<CopilotSource> Sources { get; } = [];
    public List<string> Limitations { get; } = [];
    public List<CopilotSuggestion> Suggestions { get; } = [];
    public CopilotContext? Context { get; set; }

    public CopilotDraft Base(bool registry = false, bool missing = true, bool redaction = true)
    {
        Limitations.Add(CopilotText.P(Lang, "limit.records"));
        Limitations.Add(CopilotText.P(Lang, "limit.clinical"));
        Limitations.Add(CopilotText.P(Lang, "limit.noExternal"));
        Limitations.Add(CopilotText.P(Lang, "limit.permission"));
        if (redaction) Limitations.Add(CopilotText.P(Lang, "limit.redaction"));
        if (missing) Limitations.Add(CopilotText.P(Lang, "limit.missing"));
        if (registry) Limitations.Add(CopilotText.P(Lang, "limit.registry"));
        return this;
    }

    public CopilotToolResult Forbidden(string permission) =>
        Build(CopilotText.F(Lang, "answer.permission", permission), forbidden: true);

    public CopilotToolResult Build(string answer, bool forbidden = false, bool notFound = false) =>
        new(Intent, Title, answer, Facts, Sources, Limitations.Distinct().ToList(),
            Suggestions, Context, forbidden, notFound);
}

public sealed class CopilotCapabilitiesTool(IAiProvider? aiProvider = null) : ICopilotTool
{
    public string Intent => CopilotIntent.Capabilities;
    public string Permission => "";

    public Task<CopilotToolResult> ExecuteAsync(
        MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
    {
        var draft = new CopilotDraft(Intent, request.Lang, "title.capabilities")
            .Base(redaction: false);
        foreach (var spec in CopilotCapabilityCatalog.All)
        {
            var available = string.IsNullOrEmpty(spec.Permission) || ctx.Has(spec.Permission);
            draft.Facts.Add(new CopilotFact(
                spec.Intent,
                CopilotText.P(request.Lang, spec.TitleKey),
                available
                    ? CopilotText.P(request.Lang, "cap.available")
                    : CopilotText.F(request.Lang, "cap.unavailable", spec.Permission),
                available ? "available" : "unavailable"));
        }
        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.attention"),
            CopilotText.P(request.Lang, "sug.attention")));
        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.navigation"),
            CopilotText.P(request.Lang, "sug.navigation")));
        // The meta answer names the engine that is actually configured instead
        // of claiming "deterministic" while the panel above shows a local model.
        var engine = aiProvider is null
            ? CopilotEngineInfo.Engine
            : CopilotEngineInfo.ForProvider(aiProvider.Name, aiProvider.Model, aiProvider.ExternalModel);
        return Task.FromResult(draft.Build(CopilotText.CapabilityAnswer(request.Lang, engine)));
    }
}

public sealed class CopilotNavigationTool : ICopilotTool
{
    private sealed record Destination(
        string LabelKey, string[] Terms, string Permission,
        Func<Guid, string> Route);

    private static readonly Destination[] Destinations =
    [
        new("title.caseSummary", ["case", "chart", "tooth", "پرونده", "دندان", "حالة", "fall", "zahn"],
            "cases.read", org => CopilotRoutes.Cases(org)),
        new("title.production", ["production", "job", "task", "کار", "تولید", "مهمة", "produktion", "aufgabe"],
            "tasks.read", org => CopilotRoutes.Production(org)),
        new("title.quality", ["quality", "inspection", "hold", "کیفیت", "بازرسی", "جودة", "qualität", "prüfung"],
            "quality.read", org => CopilotRoutes.Quality(org)),
        new("title.assets", ["asset", "file", "model", "studio", "فایل", "مدل", "ملف", "datei", "modell"],
            "assets.read", org => CopilotRoutes.Assets(org)),
        new("title.materials", ["material", "inventory", "lot", "stock", "مواد", "انبار", "مخزون", "material", "lager"],
            "inventory.read", org => CopilotRoutes.Inventory(org)),
        new("title.equipment", ["equipment", "machine", "workcell", "تجهیز", "دستگاه", "معدات", "anlage"],
            "equipment.read", org => CopilotRoutes.Equipment(org)),
    ];

    public string Intent => CopilotIntent.Navigation;
    public string Permission => "";

    public Task<CopilotToolResult> ExecuteAsync(
        MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
    {
        var q = (request.Question ?? string.Empty).ToLowerInvariant();
        var draft = new CopilotDraft(Intent, request.Lang, "title.navigation")
            .Base(missing: false, redaction: false);
        var matches = Destinations
            .Where(d => (string.IsNullOrEmpty(d.Permission) || ctx.Has(d.Permission))
                && d.Terms.Any(term => CopilotIntent.ContainsTerm(q, term)))
            .Take(4)
            .ToList();
        if (matches.Count == 0)
            matches = Destinations.Where(d => ctx.Has(d.Permission)).Take(3).ToList();

        foreach (var dest in matches)
        {
            var route = dest.Route(ctx.OrgId);
            var label = CopilotText.P(request.Lang, dest.LabelKey);
            draft.Sources.Add(new CopilotSource(
                "navigation", $"nav-{dest.LabelKey.Replace('.', '-')}", label, route));
        }

        var answer = matches.Count == 0
            ? CopilotText.P(request.Lang, "answer.noData")
            : CopilotText.F(request.Lang, "answer.navigation",
                CopilotText.P(request.Lang, matches[0].LabelKey));

        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.capabilities"),
            CopilotText.P(request.Lang, "sug.capabilities")));
        return Task.FromResult(draft.Build(answer));
    }
}

public sealed class CopilotUnknownTool : ICopilotTool
{
    public string Intent => CopilotIntent.Unknown;
    public string Permission => "";

    public Task<CopilotToolResult> ExecuteAsync(
        MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
    {
        var draft = new CopilotDraft(Intent, request.Lang, "title.unknown")
            .Base(missing: false);
        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.capabilities"),
            CopilotText.P(request.Lang, "sug.capabilities")));
        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.attention"),
            CopilotText.P(request.Lang, "sug.attention")));
        return Task.FromResult(draft.Build(CopilotText.P(request.Lang, "answer.unknown")));
    }
}
