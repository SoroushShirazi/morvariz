// Module 04: read-only ports for Case 360 workspace composition. Implementations
// query existing tables only; this workspace owns no business rows.

namespace DentalLab.Application.Cases.Ports;

public sealed record CaseWorkspaceFileRow(
    Guid AssetId,
    string FileName,
    string ContentType,
    long SizeBytes,
    int Version,
    DateTimeOffset CreatedAtUtc,
    Guid UploadedByMembershipId,
    string? Role,
    bool PortalVisible,
    Guid? SupersedesAssetId);

public sealed record CaseWorkspaceProductionTaskRow(
    Guid TaskId,
    string Title,
    string Kind,
    string Status,
    string Priority,
    Guid? ParentTaskId,
    Guid? SourceInspectionId,
    Guid? AssignedMembershipId,
    Guid? RequiredSkillId,
    DateOnly? DueDate,
    string? StatusNote,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? CompletedAtUtc);

public sealed record CaseWorkspaceOperationRow(
    Guid OperationId,
    Guid TaskId,
    string TaskTitle,
    string Type,
    string Status,
    Guid? EquipmentId,
    Guid? OperatorMembershipId,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? Outcome,
    DateTimeOffset CreatedAtUtc);

public sealed record CaseWorkspaceAllocationRow(
    Guid AllocationId,
    Guid TaskId,
    string TaskTitle,
    Guid WorkcellId,
    string WorkcellName,
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtc,
    int Minutes,
    bool Locked,
    bool IsManual);

public sealed record CaseWorkspaceProductionData(
    int TotalTasks,
    int Open,
    int InProgress,
    int Blocked,
    int Completed,
    int Cancelled,
    int ReworkActive,
    IReadOnlyList<CaseWorkspaceProductionTaskRow> Tasks,
    IReadOnlyList<CaseWorkspaceOperationRow> Operations,
    IReadOnlyList<CaseWorkspaceAllocationRow> Allocations);

public sealed record CaseWorkspaceInspectionRow(
    Guid InspectionId,
    Guid? TaskId,
    string? TaskTitle,
    string Verdict,
    string? Reason,
    Guid InspectorMembershipId,
    DateTimeOffset CreatedAtUtc,
    Guid? TemplateId,
    int? TemplateRevisionNumber,
    string ReviewStatus,
    Guid? ReviewedByMembershipId,
    DateTimeOffset? ReviewedAtUtc,
    string? ReviewNote);

public sealed record CaseWorkspaceObservationRow(
    Guid ObservationId,
    Guid InspectionId,
    string Item,
    string ObservedValue,
    string? Unit,
    string? Reference,
    string? Result,
    Guid? EvidenceAssetId,
    DateTimeOffset CreatedAtUtc);

public sealed record CaseWorkspaceReleaseRow(
    Guid ReleaseId,
    string Status,
    Guid? FinalInspectionId,
    Guid? TemplateId,
    int? TemplateRevisionNumber,
    Guid RequestedByMembershipId,
    DateTimeOffset RequestedAtUtc,
    string? RequestNote,
    Guid? DecidedByMembershipId,
    DateTimeOffset? DecidedAtUtc,
    string? DecisionNote,
    Guid? RestrictedByMembershipId,
    DateTimeOffset? RestrictedAtUtc,
    string? RestrictionReason);

public sealed record CaseWorkspaceNcrRow(
    Guid NcrId,
    Guid InspectionId,
    Guid? TaskId,
    string Category,
    string Title,
    string Description,
    string Status,
    Guid? EvidenceAssetId,
    Guid? OwnerMembershipId,
    Guid? ReworkTaskId,
    string? ResolutionNote,
    DateTimeOffset CreatedAtUtc);

public sealed record CaseWorkspaceHoldRow(
    Guid HoldId,
    string ScopeKind,
    Guid ScopeId,
    string Reason,
    DateTimeOffset CreatedAtUtc);

public sealed record CaseWorkspaceQualityData(
    IReadOnlyList<CaseWorkspaceInspectionRow> Inspections,
    IReadOnlyList<CaseWorkspaceObservationRow> Observations,
    IReadOnlyList<CaseWorkspaceReleaseRow> Releases,
    IReadOnlyList<CaseWorkspaceNcrRow> Nonconformances,
    IReadOnlyList<CaseWorkspaceHoldRow> Holds,
    IReadOnlyList<CaseWorkspacePlanInspectionRow>? PlanInspections = null,
    IReadOnlyList<CaseWorkspacePlanNcrRow>? PlanNonconformances = null,
    IReadOnlyList<CaseWorkspacePlanHoldRow>? PlanHolds = null);

public sealed record CaseWorkspacePlanInspectionRow(
    Guid InspectionId, Guid PlanId, string PlanCode, string PlanName, int PlanVersionNumber,
    string StageCode, string StageName, string Status, string DecisionOutcome,
    string? DecisionSummary, DateTimeOffset? DueDateUtc, Guid? AssignedInspectorMembershipId,
    DateTimeOffset? SubmittedAtUtc, DateTimeOffset? CompletedAtUtc);

public sealed record CaseWorkspacePlanNcrRow(
    Guid NcrId, Guid? InspectionId, Guid? PlanVersionId, string? StageCode, string Category,
    string Severity, string Title, string Status, string Disposition,
    Guid? AssignedToMembershipId, Guid? ReworkTaskId, Guid? ReinspectionId, DateTimeOffset CreatedAtUtc);

public sealed record CaseWorkspacePlanHoldRow(
    Guid HoldId, Guid? InspectionId, Guid? NcrId, string ScopeKind, Guid ScopeId,
    string Reason, string Trigger, string Status, Guid? AssignedToMembershipId,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? ReleasedAtUtc, string? ReleaseNote);

public sealed record CaseWorkspaceApprovalRow(
    Guid ApprovalId,
    Guid AssetId,
    string? FileName,
    int AssetVersion,
    string Decision,
    string Reason,
    Guid? CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc,
    bool PortalVisible);

public sealed record CaseWorkspaceRevisionRequestRow(
    Guid RequestId,
    Guid AssetId,
    string? FileName,
    string Body,
    string Status,
    string? Tooth,
    Guid? CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ResolvedAtUtc,
    string? ResolutionNote);

public sealed record CaseWorkspaceApprovalData(
    IReadOnlyList<CaseWorkspaceApprovalRow> Approvals,
    IReadOnlyList<CaseWorkspaceRevisionRequestRow> RevisionRequests,
    Guid? PinnedApprovalId);

public sealed record CaseWorkspaceShipmentRow(
    Guid ShipmentId,
    string ShipmentNumber,
    Guid CaseId,
    Guid ClinicId,
    string Status,
    string? Method,
    string? TrackingRef,
    string? AddressSnapshot,
    string? ReceiverName,
    string? ProofNote,
    string? FailureReason,
    string? ReturnReason,
    DateTimeOffset? HandedOverAtUtc,
    DateTimeOffset? DeliveredAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record CaseWorkspaceTimelineQuery(
    Guid OrgId,
    Guid CaseId,
    Guid MembershipId,
    Guid? PortalClinicId,
    bool IsPortal,
    bool IncludeCaseEvents,
    bool IncludeCaseTaskEvents,
    bool IncludeCaseQualityEvents,
    bool IncludeCaseAssetEvents,
    bool IncludeCollaborationInternal,
    bool IncludeCollaborationClinicVisible,
    bool IncludeNotes,
    bool IncludeFiles,
    bool IncludeFilePortalVisibleOnly,
    bool IncludeShipments,
    bool IncludeFinance,
    bool IncludeApprovals,
    bool IncludePrescriptions,
    DateTimeOffset? CursorTimeUtc,
    int PerSourceTake);

public sealed record CaseWorkspaceTimelineRawRow(
    string SourceType,
    string SourceKey,
    string EventType,
    string Category,
    DateTimeOffset OccurredAtUtc,
    Guid? ActorMembershipId,
    string? ActorSide,
    bool IsMine,
    string? Detail,
    string? RelatedType,
    Guid? RelatedId,
    string? VersionLabel,
    string? Visibility);

public interface ICaseWorkspaceStore
{
    Task<IReadOnlyDictionary<Guid, string>> GetMemberNamesAsync(
        Guid orgId, IReadOnlyCollection<Guid> membershipIds, CancellationToken ct = default);

    Task<string?> GetBranchNameAsync(Guid orgId, Guid? branchId, CancellationToken ct = default);

    Task<IReadOnlyList<string>> GetLineCategoriesAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default);

    Task<IReadOnlyList<CaseWorkspaceFileRow>> GetFilesAsync(
        Guid orgId, Guid caseId, bool portalOnly, CancellationToken ct = default);

    Task<CaseWorkspaceProductionData> GetProductionAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default);

    Task<CaseWorkspaceQualityData> GetQualityAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default);

    Task<CaseWorkspaceApprovalData> GetApprovalsAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default);

    Task<IReadOnlyList<CaseWorkspaceShipmentRow>> GetShipmentsAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default);

    Task<IReadOnlyList<CaseWorkspaceTimelineRawRow>> GetTimelineRowsAsync(
        CaseWorkspaceTimelineQuery query, CancellationToken ct = default);
}
