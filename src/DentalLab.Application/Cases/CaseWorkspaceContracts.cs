// Module 04: Case 360 workspace composition contracts. All shapes are read-only
// projections composed from owning modules; no business entity is duplicated.

using DentalLab.Application.Dispatch;

namespace DentalLab.Application.Cases;

public static class CaseWorkspaceSectionStatuses
{
    public const string Available = "Available";
    public const string Forbidden = "Forbidden";
    public const string Unavailable = "Unavailable";
}

public sealed record CaseWorkspaceSection<T>(
    string Status, T? Data, string? ErrorCode = null)
{
    public bool IsAvailable => Status == CaseWorkspaceSectionStatuses.Available && Data is not null;
    public static CaseWorkspaceSection<T> Ok(T data) =>
        new(CaseWorkspaceSectionStatuses.Available, data);
    public static CaseWorkspaceSection<T> Denied() =>
        new(CaseWorkspaceSectionStatuses.Forbidden, default, "forbidden");
    public static CaseWorkspaceSection<T> Failed(string code = "section_unavailable") =>
        new(CaseWorkspaceSectionStatuses.Unavailable, default, code);
}

public sealed record CaseWorkspaceHeaderView(
    Guid CaseId,
    string CaseNumber,
    string DisplayTitle,
    Guid ClinicId,
    string ClinicName,
    string? DentistName,
    string PatientRef,
    string Status,
    string? CustomerStatus,
    string? StatusDescriptionKey,
    string Priority,
    DateOnly? DueDate,
    Guid? AssignedMembershipId,
    string? AssignedName,
    Guid? BranchId,
    string? BranchName,
    string NumberingSystem,
    int LineCount,
    int? RevisionCount,
    IReadOnlyList<string> Categories,
    string? CurrentPrescriptionReference,
    int? CurrentPrescriptionVersion,
    int? CurrentPrescriptionRevision,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? SubmittedAtUtc,
    DateTimeOffset? DecidedAtUtc,
    DateTimeOffset? LastActivityAtUtc);

public sealed record CaseWorkspaceMilestoneView(
    string Code, string State, bool Reopened, DateTimeOffset? CompletedAtUtc, string? Source, int Sequence);

public sealed record CaseWorkspaceOverviewView(
    string Stage,
    string DueState,
    int AttentionCount,
    string? PrimaryAttentionCode,
    string? CustomerStatus,
    bool CustomerActionRequired,
    IReadOnlyList<CaseWorkspaceMilestoneView>? Milestones = null);

public sealed record CaseWorkspaceHighlightView(
    string Binding, string Label, string DisplayValue);

public sealed record CaseWorkspaceRevisionRef(
    Guid SubmissionId,
    int RevisionNumber,
    int TemplateVersionNumber,
    string Status,
    DateTimeOffset SubmittedAtUtc,
    bool IsCurrent);

public sealed record CaseWorkspacePrescriptionSummaryView(
    Guid? LatestSubmissionId,
    Guid? ParentSubmissionId,
    int? RevisionNumber,
    int? TemplateVersionNumber,
    string? TemplateCode,
    string? TemplateName,
    string? ProductCategory,
    string? TemplateVersionStatus,
    string? PatientRef,
    string? Priority,
    DateOnly? DueDate,
    DateTimeOffset? SubmittedAtUtc,
    string? SubmissionStatus,
    IReadOnlyList<string> Teeth,
    IReadOnlyList<CaseWorkspaceHighlightView> Highlights,
    IReadOnlyList<CaseWorkspaceRevisionRef> Revisions,
    Guid? OpenAmendmentRequestId,
    string? OpenAmendmentReason,
    Guid? OpenAmendmentSubmissionId);

public sealed record CaseWorkspaceFileSummaryView(
    Guid AssetId,
    string FileName,
    string ContentType,
    long SizeBytes,
    int Version,
    DateTimeOffset CreatedAtUtc,
    Guid? UploadedByMembershipId,
    string? UploadedByName,
    string? Role,
    bool? PortalVisible,
    Guid? SupersedesAssetId,
    bool IsLatestVersion);

public sealed record CaseWorkspaceFilesSummaryView(
    int TotalAssets,
    int LatestVersion,
    int PortalVisibleCount,
    IReadOnlyList<CaseWorkspaceFileSummaryView> Recent);

public sealed record CaseWorkspaceConversationPreviewView(
    Guid ConversationId,
    string Title,
    string Category,
    string Visibility,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? LastMessageAtUtc,
    string? LastMessagePreview,
    string? LastMessageAuthorSide,
    bool LastMessageIsMine,
    int MessageCount,
    int UnreadCount,
    int ParticipantCount,
    bool IsMuted);

public sealed record CaseWorkspaceCollaborationSummaryView(
    int TotalConversations,
    int UnreadCount,
    int ClinicVisibleCount,
    int InternalCount,
    IReadOnlyList<CaseWorkspaceConversationPreviewView> Recent);

public sealed record CaseWorkspaceTaskView(
    Guid TaskId,
    string Title,
    string Kind,
    string Status,
    string Priority,
    Guid? ParentTaskId,
    Guid? SourceInspectionId,
    Guid? AssignedMembershipId,
    string? AssignedName,
    Guid? RequiredSkillId,
    DateOnly? DueDate,
    string? StatusNote,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    bool IsOverdue);

public sealed record CaseWorkspaceOperationView(
    Guid OperationId,
    Guid TaskId,
    string TaskTitle,
    string Type,
    string Status,
    Guid? EquipmentId,
    Guid? OperatorMembershipId,
    string? OperatorName,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? Outcome,
    DateTimeOffset CreatedAtUtc);

public sealed record CaseWorkspaceAllocationView(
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

public sealed record CaseWorkspaceProductionSummaryView(
    int TotalTasks,
    int Open,
    int InProgress,
    int Blocked,
    int Completed,
    int Cancelled,
    int ReworkActive,
    int OverdueOpen,
    IReadOnlyList<CaseWorkspaceTaskView> Tasks,
    IReadOnlyList<CaseWorkspaceOperationView> RecentOperations,
    IReadOnlyList<CaseWorkspaceAllocationView> ScheduleAllocations,
    IReadOnlyList<CaseWorkspaceWorkforceAssignmentView>? WorkforceAssignments = null);

public sealed record CaseWorkspaceWorkforceAssignmentView(
    Guid TaskId, Guid? TechnicianMembershipId, string? TechnicianName, string? JobTitle,
    IReadOnlyList<string> VerifiedSkills, string AssignmentStatus, string? OperationName,
    DateTimeOffset? PlannedStartUtc, DateTimeOffset? PlannedEndUtc, string? WorkcellName,
    string? QualificationSummary);

public sealed record CaseWorkspaceInspectionObservationView(
    Guid ObservationId,
    string Item,
    string ObservedValue,
    string? Unit,
    string? Reference,
    string? Result,
    Guid? EvidenceAssetId,
    DateTimeOffset CreatedAtUtc);

public sealed record CaseWorkspaceInspectionView(
    Guid InspectionId,
    Guid? TaskId,
    string? TaskTitle,
    string Verdict,
    string? Reason,
    Guid InspectorMembershipId,
    string? InspectorName,
    DateTimeOffset CreatedAtUtc,
    Guid? TemplateId,
    int? TemplateRevisionNumber,
    string ReviewStatus,
    Guid? ReviewedByMembershipId,
    string? ReviewedByName,
    DateTimeOffset? ReviewedAtUtc,
    string? ReviewNote,
    IReadOnlyList<CaseWorkspaceInspectionObservationView> Observations);

public sealed record CaseWorkspaceQualityReleaseView(
    Guid ReleaseId,
    string Status,
    Guid? FinalInspectionId,
    Guid? TemplateId,
    int? TemplateRevisionNumber,
    Guid RequestedByMembershipId,
    string? RequestedByName,
    DateTimeOffset RequestedAtUtc,
    string? RequestNote,
    Guid? DecidedByMembershipId,
    string? DecidedByName,
    DateTimeOffset? DecidedAtUtc,
    string? DecisionNote,
    Guid? RestrictedByMembershipId,
    string? RestrictedByName,
    DateTimeOffset? RestrictedAtUtc,
    string? RestrictionReason);

public sealed record CaseWorkspaceNonconformanceView(
    Guid NcrId,
    Guid InspectionId,
    Guid? TaskId,
    string Category,
    string Title,
    string Description,
    string Status,
    Guid? EvidenceAssetId,
    Guid? OwnerMembershipId,
    string? OwnerName,
    Guid? ReworkTaskId,
    string? ResolutionNote,
    DateTimeOffset CreatedAtUtc);

public sealed record CaseWorkspaceQualityHoldView(
    Guid HoldId,
    string ScopeKind,
    Guid ScopeId,
    string Reason,
    DateTimeOffset CreatedAtUtc);

public sealed record CaseWorkspaceQualityPlanStageView(
    Guid InspectionId,
    Guid PlanId,
    string PlanCode,
    string PlanName,
    int PlanVersionNumber,
    string StageCode,
    string StageName,
    string Status,
    string DecisionOutcome,
    string? DecisionSummary,
    DateTimeOffset? DueDateUtc,
    Guid? AssignedInspectorMembershipId,
    string? AssignedInspectorName,
    DateTimeOffset? SubmittedAtUtc,
    DateTimeOffset? CompletedAtUtc);

public sealed record CaseWorkspaceQualityPlanNonconformanceView(
    Guid NcrId,
    Guid? InspectionId,
    Guid? PlanVersionId,
    string? PlanCode,
    string? StageCode,
    string Category,
    string Severity,
    string Title,
    string Status,
    string Disposition,
    Guid? AssignedToMembershipId,
    string? AssignedToName,
    Guid? ReworkTaskId,
    Guid? ReinspectionId,
    DateTimeOffset CreatedAtUtc);

public sealed record CaseWorkspaceQualityPlanHoldView(
    Guid HoldId,
    Guid? InspectionId,
    Guid? NcrId,
    string ScopeKind,
    Guid ScopeId,
    string Reason,
    string Trigger,
    string Status,
    Guid? AssignedToMembershipId,
    string? AssignedToName,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ReleasedAtUtc,
    string? ReleaseNote);

public sealed record CaseWorkspaceQualitySummaryView(
    int TotalInspections,
    int Passed,
    int Failed,
    int PendingReview,
    int Approved,
    int Rejected,
    int OpenNonconformances,
    IReadOnlyList<CaseWorkspaceInspectionView> Inspections,
    IReadOnlyList<CaseWorkspaceQualityReleaseView> Releases,
    IReadOnlyList<CaseWorkspaceNonconformanceView> Nonconformances,
    IReadOnlyList<CaseWorkspaceQualityHoldView> ActiveHolds,
    IReadOnlyList<CaseWorkspaceQualityPlanStageView>? PlanStages = null,
    IReadOnlyList<CaseWorkspaceQualityPlanNonconformanceView>? PlanNonconformances = null,
    IReadOnlyList<CaseWorkspaceQualityPlanHoldView>? PlanHolds = null,
    int OpenPlanNonconformances = 0,
    int ActivePlanHolds = 0);

public sealed record CaseWorkspaceApprovalView(
    Guid ApprovalId,
    Guid AssetId,
    string? FileName,
    int AssetVersion,
    string Decision,
    string Reason,
    Guid? CreatedByMembershipId,
    string? CreatedByName,
    DateTimeOffset CreatedAtUtc,
    bool IsPinned,
    bool PortalVisible);

public sealed record CaseWorkspaceRevisionRequestView(
    Guid RequestId,
    Guid AssetId,
    string? FileName,
    string Body,
    string Status,
    string? Tooth,
    Guid? CreatedByMembershipId,
    string? CreatedByName,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ResolvedAtUtc,
    string? ResolutionNote);

public sealed record CaseWorkspaceApprovalSummaryView(
    int PendingRevisionCount,
    int ApprovedCount,
    int RejectedCount,
    Guid? PinnedApprovalId,
    IReadOnlyList<CaseWorkspaceApprovalView> Approvals,
    IReadOnlyList<CaseWorkspaceRevisionRequestView> RevisionRequests);

public sealed record CaseWorkspaceDeliverySummaryView(
    string? LatestStatus,
    int TotalShipments,
    IReadOnlyList<ShipmentDetails> Shipments);

public sealed record CaseWorkspacePaymentView(
    Guid PaymentId,
    decimal Amount,
    string Currency,
    string? Method,
    string? Reference,
    DateTimeOffset CreatedAtUtc);

public sealed record CaseWorkspaceInvoiceView(
    Guid InvoiceId,
    string InvoiceNumber,
    string Currency,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal Total,
    decimal PaidAmount,
    decimal Balance,
    string Status,
    DateTimeOffset? IssuedAtUtc,
    DateOnly? DueDate,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<CaseWorkspacePaymentView> Payments);

public sealed record CaseWorkspaceMoneyTotalView(
    string Currency, decimal Invoiced, decimal Paid, decimal Outstanding);

public sealed record CaseWorkspaceFinancialSummaryView(
    IReadOnlyList<CaseWorkspaceInvoiceView> Invoices,
    IReadOnlyList<CaseWorkspaceMoneyTotalView> Totals,
    int OverdueInvoiceCount);

public sealed record CaseWorkspaceTimelineItem(
    string Id,
    string SourceType,
    string EventType,
    string Category,
    string Visibility,
    DateTimeOffset OccurredAtUtc,
    Guid? ActorMembershipId,
    string? ActorName,
    string ActorSide,
    bool IsMine,
    string? Detail,
    string? RelatedType,
    Guid? RelatedId,
    string? VersionLabel,
    string Description);

public sealed record CaseWorkspaceTimelinePage(
    IReadOnlyList<CaseWorkspaceTimelineItem> Items,
    string? NextCursor,
    bool HasMore,
    int PageSize);

public sealed record CaseAttentionItem(
    string Code,
    string Category,
    string Priority,
    string Section,
    string Reason,
    Guid? RelatedId,
    string? RelatedType,
    string? Href,
    IReadOnlyDictionary<string, string> Parameters);

public sealed record CaseWorkspaceActionView(
    string Key,
    string Category,
    string Href,
    string Style,
    bool Enabled = true);

public sealed record CaseWorkspaceView(
    Guid CaseId,
    CaseWorkspaceHeaderView Header,
    CaseWorkspaceOverviewView Overview,
    CaseWorkspaceSection<CaseWorkspacePrescriptionSummaryView> Prescription,
    CaseWorkspaceSection<CaseWorkspaceFilesSummaryView> Files,
    CaseWorkspaceSection<CaseWorkspaceCollaborationSummaryView> Collaboration,
    CaseWorkspaceSection<CaseWorkspaceProductionSummaryView> Production,
    CaseWorkspaceSection<CaseWorkspaceQualitySummaryView> Quality,
    CaseWorkspaceSection<CaseWorkspaceApprovalSummaryView> Approvals,
    CaseWorkspaceSection<CaseWorkspaceDeliverySummaryView> Delivery,
    CaseWorkspaceSection<CaseWorkspaceFinancialSummaryView> Financial,
    IReadOnlyList<CaseAttentionItem> Attention,
    IReadOnlyList<CaseWorkspaceActionView> Actions,
    CaseWorkspaceSection<CaseWorkspaceTimelinePage> Timeline,
    DateTimeOffset GeneratedAtUtc);

public sealed record CaseWorkspaceAttentionView(
    Guid CaseId, IReadOnlyList<CaseAttentionItem> Items, DateTimeOffset GeneratedAtUtc);
