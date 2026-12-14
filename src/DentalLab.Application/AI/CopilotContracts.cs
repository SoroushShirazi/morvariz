// MP21: typed contracts for the laboratory copilot. The engine is a local,
// deterministic, read-only orchestrator over existing application services.
// No provider SDK types, no frontend-authored authorization and no free-form
// URLs cross this boundary.

namespace DentalLab.Application.AI;

public static class CopilotEngineInfo
{
    public const string Kind = "deterministic";
    public const string Provider = "local-deterministic";
    public const string Model = "rule-template-v1";
    public const string PolicyVersion = "mp21.copilot.v1";

    public static readonly CopilotEngine Engine = new(
        Kind, Provider, Model, ExternalModel: false, NetworkAccess: false, PolicyVersion);

    /// <summary>Honest engine record for the provider that actually composed the
    /// answer. Local LLM composition keeps the same read-only policy version;
    /// only the engine kind/provider/model (and loopback network use) change.
    /// Cloud endpoints additionally report an external model.</summary>
    public static CopilotEngine ForProvider(string providerName, string model, bool externalModel) =>
        string.Equals(providerName, Provider, StringComparison.Ordinal)
            ? Engine
            : new CopilotEngine("local-llm-grounded", providerName, model,
                ExternalModel: externalModel, NetworkAccess: true, PolicyVersion);
}

public sealed record CopilotEngine(
    string Kind, string Provider, string Model,
    bool ExternalModel, bool NetworkAccess, string PolicyVersion);

public sealed record CopilotContext(string Kind, string Id, string Label, string? Route);

public sealed record CopilotFact(string Key, string Label, string Value, string Kind = "verified");

public sealed record CopilotSource(
    string Kind, string Id, string Label, string? Route, DateTimeOffset? OccurredAtUtc = null);

public sealed record CopilotSuggestion(string Label, string Prompt);

public sealed record CopilotReply(
    string Intent,
    string Title,
    string Answer,
    IReadOnlyList<CopilotFact> Facts,
    IReadOnlyList<CopilotSource> Sources,
    IReadOnlyList<string> Limitations,
    IReadOnlyList<CopilotSuggestion> Suggestions,
    CopilotContext? Context,
    CopilotEngine Engine,
    DateTimeOffset DataAsOfUtc,
    DateTimeOffset GeneratedAtUtc,
    bool ReadOnly,
    string? HumanReviewWarning,
    // Honest usage telemetry: measured characters in/out and end-to-end
    // latency in milliseconds. Never a price, never a token estimate.
    int InputChars = 0,
    int OutputChars = 0,
    long DurationMs = 0);

public sealed record CopilotAskRequest(
    string? Question,
    string? Lang,
    string? ContextKind,
    Guid? ContextId,
    // External-model consent: the question plus minimized records leave the
    // machine only when the active provider is external AND this is true.
    // Local/deterministic paths ignore it.
    bool ConsentExternal = false);

public sealed record CopilotCapability(
    string Intent,
    string Title,
    string Description,
    string Permission,
    bool Available);

public sealed record CopilotCapabilityList(
    CopilotEngine Engine,
    IReadOnlyList<CopilotCapability> Items,
    DateTimeOffset GeneratedAtUtc);

public sealed record CopilotFeedbackRequest(string? Intent, bool Helpful, string? Reason);

public sealed record CopilotToolRequest(
    string Question,
    string Lang,
    Guid? CaseId,
    Guid? TaskId);

public sealed record CopilotToolResult(
    string Intent,
    string Title,
    string Answer,
    IReadOnlyList<CopilotFact> Facts,
    IReadOnlyList<CopilotSource> Sources,
    IReadOnlyList<string> Limitations,
    IReadOnlyList<CopilotSuggestion> Suggestions,
    CopilotContext? Context,
    bool Forbidden = false,
    bool NotFound = false);

/// <summary>Only real application routes are constructed here. Ids are GUIDs or
/// server-issued case numbers, never free-form user text.</summary>
public static class CopilotRoutes
{
    public static string Case(Guid orgId, Guid caseId) => $"/org/{orgId}/cases/{caseId}";
    public static string Presentation(Guid orgId, Guid caseId) =>
        $"/org/{orgId}/cases/{caseId}/presentation";
    public static string PresentationSection(Guid orgId, Guid caseId, string section) =>
        $"/org/{orgId}/cases/{caseId}/presentation?section={section}";
    public static string CadCam(Guid orgId) => $"/org/{orgId}/cadcam";
    public static string CadCamJob(Guid orgId, Guid taskId) => $"/org/{orgId}/cadcam?job={taskId}";
    public static string WorkflowIntelligence(Guid orgId) => $"/org/{orgId}/workflow";
    public static string QualityIntelligence(Guid orgId) => $"/org/{orgId}/quality-intelligence";
    public static string Forecasting(Guid orgId, Guid? taskId = null) =>
        taskId is null ? $"/org/{orgId}/forecasting" : $"/org/{orgId}/forecasting?taskId={taskId}";
    public static string Production(Guid orgId) => $"/org/{orgId}/production";
    public static string Quality(Guid orgId) => $"/org/{orgId}/quality-center";
    public static string Inventory(Guid orgId) => $"/org/{orgId}/inventory";
    public static string Equipment(Guid orgId) => $"/org/{orgId}/equipment";
    public static string Assets(Guid orgId) => $"/org/{orgId}/assets";
    public static string Studio(Guid orgId, Guid caseId, Guid? assetId = null) =>
        assetId is null
            ? $"/org/{orgId}/studio?caseId={caseId}"
            : $"/org/{orgId}/studio?caseId={caseId}&assetId={assetId}";
    public static string Shipments(Guid orgId) => $"/org/{orgId}/shipments";
    public static string Reports(Guid orgId) => $"/org/{orgId}/reports";
    public static string Cases(Guid orgId) => $"/org/{orgId}/cases";
    public static string Copilot(Guid orgId, Guid? caseId = null, Guid? taskId = null)
    {
        var url = $"/org/{orgId}/copilot";
        if (caseId is null && taskId is null) return url;
        var parts = new List<string>();
        if (caseId is not null) parts.Add($"caseId={caseId}");
        if (taskId is not null) parts.Add($"jobId={taskId}");
        return $"{url}?{string.Join("&", parts)}";
    }
}
