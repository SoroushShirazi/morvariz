// Phase 28: typed contracts for automation authoring, validation, simulation,
// governance and execution. Graph configuration is structured data; no user
// text is evaluated as code.

namespace DentalLab.Application.Automation;

public sealed record AutomationGraphNode(
    string Id,
    string Type,
    string? Key,
    IReadOnlyDictionary<string, string> Config,
    double X,
    double Y);

public sealed record AutomationGraphEdge(
    string Id,
    string From,
    string To,
    string? Label);

public sealed record AutomationGraph(
    IReadOnlyList<AutomationGraphNode> Nodes,
    IReadOnlyList<AutomationGraphEdge> Edges);

public sealed record AutomationDraftRequest(
    string Prompt,
    string? NamePrefix);

public sealed record AutomationGeneratedDraft(
    string Name,
    string Description,
    string TriggerKey,
    AutomationGraph Graph,
    IReadOnlyList<string> MissingInformation,
    IReadOnlyList<string> Warnings,
    string Provider,
    bool Generative,
    string Explanation);

public sealed record AutomationValidationIssue(
    string Code,
    string Severity,
    string Message,
    string? NodeId);

public sealed record AutomationValidationResult(
    bool Valid,
    IReadOnlyList<AutomationValidationIssue> Issues,
    int RiskLevel,
    bool ApprovalRequired,
    IReadOnlyList<string> Permissions);

public sealed record AutomationSimulationRequest(
    string EventAction,
    Guid? ResourceId,
    string? Detail,
    string? FixtureText);

public sealed record AutomationSimulationStep(
    string NodeId,
    string NodeType,
    string? Key,
    string Status,
    string? Summary);

public sealed record AutomationSimulationResult(
    bool Valid,
    string TriggerEvent,
    IReadOnlyList<AutomationSimulationStep> Steps,
    IReadOnlyList<string> Warnings,
    string Method,
    bool SideEffects);

public sealed record AutomationDefinitionInput(
    string Name,
    string Description,
    string Category,
    Guid? BranchId,
    string TriggerKey,
    AutomationGraph Graph);

public sealed record AutomationDraftUpdate(
    AutomationGraph Graph,
    string? ChangeSummary,
    string? ExpectedRowVersion);

public sealed record AutomationDecisionInput(string Decision, string? Note);

public sealed record AutomationManualExecutionInput(
    Guid? ResourceId,
    string? EventAction,
    string? Detail);

public sealed record AutomationVersionView(
    Guid VersionId,
    int VersionNumber,
    string TriggerKey,
    string Status,
    string? ValidationJson,
    string? SimulationJson,
    string? ChangeSummary,
    Guid CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? SubmittedAtUtc,
    Guid? DecidedByMembershipId,
    DateTimeOffset? DecidedAtUtc,
    DateTimeOffset? PublishedAtUtc,
    string RowVersion);

public sealed record AutomationDefinitionView(
    Guid AutomationId,
    string Name,
    string Description,
    string Category,
    Guid? BranchId,
    string Activation,
    Guid? PublishedVersionId,
    Guid CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    string RowVersion);

public sealed record AutomationDetailView(
    AutomationDefinitionView Definition,
    AutomationVersionView? CurrentDraft,
    IReadOnlyList<AutomationVersionView> Versions,
    AutomationGraph? Graph,
    int RiskLevel,
    IReadOnlyList<string> Permissions);

public sealed record AutomationExecutionSummary(
    Guid ExecutionId,
    Guid AutomationId,
    Guid VersionId,
    string TriggerKey,
    string TriggerKind,
    string Status,
    Guid InitiatingMembershipId,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? ErrorCategory,
    string? ErrorMessage,
    DateTimeOffset? CancelRequestedAtUtc);

public sealed record AutomationNodeExecutionView(
    Guid NodeExecutionId,
    string NodeId,
    string NodeType,
    string? NodeKey,
    string Status,
    int Attempt,
    string? InputJson,
    string? OutputJson,
    string? ErrorCategory,
    string? ErrorMessage,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc);

public sealed record AutomationExecutionDetail(
    AutomationExecutionSummary Execution,
    IReadOnlyList<AutomationNodeExecutionView> Nodes,
    string InputJson);

public sealed record AutomationTriggerDefinition(
    string Key,
    string Name,
    string Description,
    string Kind,
    string? EventAction,
    string RequiredPermission,
    IReadOnlyList<string> Fields);

public sealed record AutomationActionDefinition(
    string Key,
    string Name,
    string Description,
    int RiskLevel,
    string RequiredPermission,
    bool Idempotent,
    bool RetryAllowed,
    bool RequiresApproval,
    IReadOnlyList<string> Fields,
    /// <summary>Audit actions this capability writes. Used to refuse graphs that
    /// would re-trigger themselves before publication.</summary>
    IReadOnlyList<string> EmitsEvents);

public sealed record AutomationTemplateDefinition(
    string Key,
    string Name,
    string Description,
    string Category,
    string TriggerKey,
    bool ApprovalRequired,
    IReadOnlyList<string> RequiredFields,
    string SafetyNote,
    AutomationGraph Graph,
    // Stable localization keys; the English fields above stay only as a fallback
    // for clients that predate keyed catalogue copy.
    string? NameCode = null,
    string? DescriptionCode = null,
    string? SafetyNoteCode = null,
    string? CategoryCode = null);

public sealed record AutomationCatalog(
    IReadOnlyList<AutomationTriggerDefinition> Triggers,
    IReadOnlyList<AutomationActionDefinition> Actions,
    IReadOnlyList<AutomationTemplateDefinition> Templates,
    string Engine,
    bool GenerativeAi,
    string AiProvider);

public sealed record AutomationVersionComparison(
    Guid LeftVersionId,
    Guid RightVersionId,
    IReadOnlyList<string> Changes,
    bool Comparable);
