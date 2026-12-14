// Batch 47: AI use-case identifiers (provider-independent, stable strings).
// New use cases MUST be added here and documented in ai-use-case-prioritization.md.
// The local deterministic provider implements only the SELECTED set; everything
// else returns an explicit unsupported explanation (never a fabricated answer).

namespace DentalLab.Application.AI;

public static class AiUseCases
{
    public const string WorkloadSummary = "workload-summary";
    public const string CaseExplanation = "case-explanation";
    public const string JobFailureExplanation = "job-failure-explanation";
    public const string DiscussionSummary = "discussion-summary";
    public const string QcWorkflowExplain = "qc-workflow-explain";
    public const string AutomationDraftAdvise = "automation-draft-advise";

    // MP21 copilot intents. Stable identifiers: they are part of the API and
    // audit trail, and are validated before any answer leaves the application.
    public const string CopilotCaseSummary = "copilot-case-summary";
    public const string CopilotCaseSearch = "copilot-case-search";
    public const string CopilotProduction = "copilot-production";
    public const string CopilotWorkflow = "copilot-workflow";
    public const string CopilotQuality = "copilot-quality";
    public const string CopilotAssets = "copilot-assets";
    public const string CopilotDocuments = "copilot-documents";
    public const string CopilotKnowledgeAssistant = "copilot-knowledge-assistant";
    public const string CopilotForecasting = "copilot-forecasting";
    public const string CopilotQualityPatterns = "copilot-quality-patterns";
    public const string CopilotMaterials = "copilot-materials";
    public const string CopilotEquipment = "copilot-equipment";
    public const string CopilotAttention = "copilot-attention";
    public const string CopilotNavigation = "copilot-navigation";
    public const string CopilotCapabilities = "copilot-capabilities";
    public const string CopilotUnknown = "copilot-unknown";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        WorkloadSummary,
        CaseExplanation,
        JobFailureExplanation,
        DiscussionSummary,
        QcWorkflowExplain,
        AutomationDraftAdvise,
        CopilotCaseSummary,
        CopilotCaseSearch,
        CopilotProduction,
        CopilotWorkflow,
        CopilotQuality,
        CopilotAssets,
        CopilotDocuments,
        CopilotKnowledgeAssistant,
        CopilotForecasting,
        CopilotQualityPatterns,
        CopilotMaterials,
        CopilotEquipment,
        CopilotAttention,
        CopilotNavigation,
        CopilotCapabilities,
        CopilotUnknown,
    };

    public static bool IsKnown(string useCase) => All.Contains(useCase);
}
