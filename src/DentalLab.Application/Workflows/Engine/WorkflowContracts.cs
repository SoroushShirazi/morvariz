// Public contracts for the configurable workflow engine. Inputs are validated at
// the service boundary; no client-supplied OrgId/Status/VersionId is trusted.

using DentalLab.Domain.Workflows;

namespace DentalLab.Application.Workflows.Engine;

public sealed record WorkflowFormFieldInput(
    string Key, string Label, string Type = "text", bool Required = false,
    IReadOnlyList<string>? Options = null);

public sealed record WorkflowChecklistItemInput(
    string Key, string Label, bool Required = false);

public sealed record WorkflowStageInput(
    string StageKey,
    string Name,
    string StageType,
    int SortOrder = 0,
    string? Description = null,
    double PositionX = 0,
    double PositionY = 0,
    string AssignmentMode = "Manual",
    Guid? AssigneeMembershipId = null,
    Guid? AssigneeRoleId = null,
    Guid? AssigneeOrgUnitId = null,
    int? DueHours = null,
    string? Priority = null,
    bool AllowReturn = false,
    IReadOnlyList<WorkflowFormFieldInput>? FormFields = null,
    IReadOnlyList<WorkflowChecklistItemInput>? Checklist = null);

public sealed record WorkflowConditionInput(string Field, string Operator, string? Value);

public sealed record WorkflowTransitionInput(
    string FromStageKey,
    string ToStageKey,
    string Outcome = "Complete",
    string? Label = null,
    IReadOnlyList<WorkflowConditionInput>? Conditions = null,
    int SortOrder = 0);

public sealed record WorkflowDraftInput(
    string? ChangeSummary,
    IReadOnlyList<WorkflowStageInput> Stages,
    IReadOnlyList<WorkflowTransitionInput> Transitions);

public sealed record WorkflowDefinitionInput(
    string Name,
    string? Description = null,
    string? Category = null);

public sealed record StartWorkflowInput(Guid? WorkflowDefinitionId = null);

public sealed record WorkflowTaskActionInput(
    string? Note = null,
    IReadOnlyList<string>? DoneChecklistKeys = null,
    IReadOnlyDictionary<string, string>? FormValues = null);

public sealed record WorkflowRejectInput(
    string Reason,
    IReadOnlyList<string>? DoneChecklistKeys = null);

public sealed record WorkflowReturnInput(
    Guid ToStageId,
    string Reason);

public sealed record WorkflowAssignInput(
    Guid? MembershipId,
    Guid? OrgUnitId = null,
    string? Reason = null);

public sealed record WorkflowFormFieldView(
    string Key, string Label, string Type, bool Required, IReadOnlyList<string> Options);

public sealed record WorkflowChecklistItemView(string Key, string Label, bool Required);

public sealed record WorkflowConditionView(string Field, string Operator, string? Value);

public sealed record WorkflowStageView(
    Guid StageId,
    string StageKey,
    string Name,
    string? Description,
    string StageType,
    int SortOrder,
    double PositionX,
    double PositionY,
    string AssignmentMode,
    Guid? AssigneeMembershipId,
    string? AssigneeMembershipName,
    Guid? AssigneeRoleId,
    string? AssigneeRoleName,
    Guid? AssigneeOrgUnitId,
    string? AssigneeOrgUnitName,
    int? DueHours,
    string Priority,
    bool AllowReturn,
    IReadOnlyList<WorkflowFormFieldView> FormFields,
    IReadOnlyList<WorkflowChecklistItemView> Checklist);

public sealed record WorkflowTransitionView(
    Guid TransitionId,
    Guid FromStageId,
    Guid ToStageId,
    string? Label,
    string Outcome,
    IReadOnlyList<WorkflowConditionView> Conditions,
    int SortOrder);

public sealed record WorkflowVersionView(
    Guid VersionId,
    int VersionNumber,
    string Status,
    string? ChangeSummary,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? PublishedAtUtc);

public sealed record WorkflowDefinitionView(
    Guid WorkflowDefinitionId,
    string Name,
    string? Description,
    string Category,
    bool IsActive,
    Guid? PublishedVersionId,
    int? PublishedVersionNumber,
    Guid? DraftVersionId,
    int? DraftVersionNumber,
    int VersionCount,
    DateTimeOffset UpdatedAtUtc);

public sealed record WorkflowDefinitionDetail(
    WorkflowDefinitionView Definition,
    WorkflowVersionView? Draft,
    IReadOnlyList<WorkflowVersionView> Versions,
    IReadOnlyList<WorkflowStageView> Stages,
    IReadOnlyList<WorkflowTransitionView> Transitions,
    IReadOnlyList<string> ValidationErrors);

public sealed record WorkflowValidationResult(
    bool IsValid,
    IReadOnlyList<string> Errors);

public sealed record WorkflowTaskView(
    Guid TaskId,
    Guid WorkflowInstanceId,
    Guid StageInstanceId,
    Guid CaseId,
    string? CaseNumber,
    Guid WorkflowDefinitionId,
    string? WorkflowName,
    string Title,
    string? Description,
    string? StageType,
    bool AllowReturn,
    string Status,
    string Priority,
    string AssignmentMode,
    Guid? AssignedMembershipId,
    string? AssignedMembershipName,
    Guid? AssignedOrgUnitId,
    string? AssignedOrgUnitName,
    DateTimeOffset? DueAtUtc,
    bool IsOverdue,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? Outcome,
    string? BlockReason,
    IReadOnlyDictionary<string, string> FormValues,
    IReadOnlyList<WorkflowTaskChecklistView> Checklist,
    DateTimeOffset CreatedAtUtc);

public sealed record WorkflowTaskChecklistView(
    string Key, string Label, bool Required, bool Done,
    Guid? DoneByMembershipId, DateTimeOffset? DoneAtUtc);

public sealed record WorkflowStageInstanceView(
    Guid StageInstanceId,
    Guid StageId,
    string StageKey,
    string StageName,
    string StageType,
    string Status,
    int Attempt,
    Guid? ForkStageInstanceId,
    DateTimeOffset? ActivatedAtUtc,
    DateTimeOffset? DueAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? Outcome,
    string? Notes,
    WorkflowTaskView? Task);

public sealed record WorkflowHistoryView(
    Guid HistoryId,
    Guid? FromStageId,
    string? FromStageName,
    Guid? ToStageId,
    string? ToStageName,
    string? Action,
    string? Outcome,
    Guid? ActorMembershipId,
    string? ActorName,
    string? Note,
    DateTimeOffset CreatedAtUtc);

public sealed record WorkflowInstanceView(
    Guid WorkflowInstanceId,
    Guid WorkflowDefinitionId,
    string WorkflowName,
    Guid WorkflowVersionId,
    int VersionNumber,
    Guid CaseId,
    string CaseNumber,
    string Status,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    IReadOnlyList<string> ActiveStageNames,
    string? CurrentStageName,
    int OpenTaskCount);

public sealed record WorkflowInstanceDetail(
    WorkflowInstanceView Instance,
    IReadOnlyList<WorkflowStageInstanceView> StageInstances,
    IReadOnlyList<WorkflowTaskView> Tasks,
    IReadOnlyList<WorkflowHistoryView> History,
    IReadOnlyList<string> AllowedActions);

public sealed record WorkflowCaseView(
    Guid CaseId,
    string CaseNumber,
    string Status,
    string Priority,
    DateOnly? DueDate,
    Guid ClinicId);

public sealed record WorkflowMemberView(Guid MembershipId, Guid? UserId, string DisplayName, string? Email);

public sealed record WorkflowRoleView(Guid RoleId, string Name);

public sealed record WorkflowUnitView(Guid OrgUnitId, string Name, string Kind);

public sealed record WorkflowTaskFilter(
    Guid OrgId,
    IReadOnlyCollection<Guid>? MembershipIds = null,
    IReadOnlyCollection<Guid>? OrgUnitIds = null,
    IReadOnlyCollection<string>? Statuses = null,
    bool OverdueOnly = false,
    bool IncludeUnassigned = false,
    Guid? CaseId = null,
    Guid? CompletedByMembershipId = null,
    int Page = 1,
    int PageSize = 50);

public sealed record WorkflowTaskPage(IReadOnlyList<WorkflowTask> Items, int Total);

public sealed record WorkflowTaskViewPage(IReadOnlyList<WorkflowTaskView> Items, int Total);

public sealed record WorkflowCaseHeader(
    Guid CaseId, Guid OrgId, string CaseNumber, string Status, string Priority, DateOnly? DueDate);
