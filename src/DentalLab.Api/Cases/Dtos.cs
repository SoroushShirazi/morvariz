// M06: case request contracts (DTOs are NOT domain entities — mass assignment is allowlisted
// per endpoint by binding exactly these shapes). No diagnosis/national-ID fields exist
// by design (REQ-CSE-09: opaque patient ref only); unknown JSON properties are ignored.

namespace DentalLab.Api.Cases;

public sealed record CaseLineRequest(
    Guid CatalogItemId, string Tooth, string Shade, string? Material,
    int Quantity, string? Notes, string? ShadeSystem = null,
    string? ImplantSystem = null, string? ImplantComponentRef = null,
    Guid? ProsthesisGroupId = null, string? UnitRole = null);

public sealed record CreateCaseRequest(
    Guid ClinicId, Guid? DentistId, string PatientRef, string Priority,
    DateOnly? DueDate, string? Notes, List<CaseLineRequest> Lines, Guid? BranchId = null);

// ExpectedRowVersion: optional base64 rowversion token read from the case detail.
// Omitted = last write wins (backward compatible); stale/malformed = 409 conflict.
public sealed record ReviseCaseRequest(
    string Reason, string? Notes, DateOnly? DueDate, string? Priority, Guid? DentistId,
    string? ExpectedRowVersion = null);

// Optional optimistic-concurrency token: base64 RowVersion as emitted by the server
// (same encoding as DesignEndpoints' SaveDesignBriefRequest). Omitted = last write wins.
public sealed record UpdateDraftRequest(
    Guid? DentistId, string PatientRef, string Priority,
    DateOnly? DueDate, string? Notes, List<CaseLineRequest> Lines,
    string? ExpectedRowVersion = null);

public sealed record CaseActionRequest(string Reason);

public sealed record CaseNoteRequest(string Body, string? Kind, Guid? ReplyToNoteId, Guid? AttachmentAssetId);

// G09-S2: design approval contracts (decision/reason validated against the
// domain rules in DesignApprovalService; the validator guards shape only).
public sealed record ApproveDesignRequest(Guid AssetId, string Decision, string Reason);

public sealed record PinDesignRequest(Guid ApprovalId);

// G09-S3: revision request contracts (body/target validated against the domain
// rules in DesignRevisionService; the validator guards shape only).
public sealed record CreateRevisionRequest(Guid AssetId, string Body, string? Tooth = null);

public sealed record ResolveRevisionRequest(string ResolutionNote);

public sealed record CreateTaskRequest(
    string Title, string? Notes, Guid? AssignedMembershipId, DateOnly? DueDate,
    Guid? RequiredSkillId = null, string? Priority = null);

public sealed record UpdateTaskRequest(
    string? Title, string? Notes, DateOnly? DueDate, bool ClearDueDate, string? Priority,
    Guid? ParentTaskId = null, bool ClearParent = false, string? ExpectedRowVersion = null);

public sealed record SetTaskSkillRequest(Guid? SkillId);

public sealed record AddTaskDependencyRequest(Guid DependsOnTaskId);

public sealed record TaskReasonRequest(string Reason);

// Phase 34: planned production material requirement. Quantity/unit are
// validated against the authoritative inventory item by the service.
public sealed record CreateMaterialRequirementRequest(
    Guid ItemId, decimal Quantity, string? Unit, string? LotPolicy, string? Notes);

public sealed record TaskCommentRequest(string Body, Guid? AttachmentAssetId = null);

// M38: saved task-view contracts (filter membership is the service's job).
public sealed record CreateTaskViewRequest(
    string Name, string AssignedTo, string Status, bool OverdueOnly);

public sealed record UpdateTaskViewRequest(
    string Name, string AssignedTo, string Status, bool OverdueOnly);

// M38: bulk task contracts (per-record rules enforced in ProductionService).
public sealed record BulkTaskRequest(
    List<Guid> TaskIds, string Action, Guid? MembershipId, string? Note);

// G13: task checklist contracts (text/done validated in ProductionService).
public sealed record AddChecklistItemRequest(string Text);

public sealed record SetChecklistItemRequest(bool Done);

// G37: service-desk ticket contracts (category/priority validated against the
// domain enums in SupportDeskService; the validator guards shape only).
public sealed record CreateTicketRequest(
    string Category, string Priority, string Title, string? Description,
    Guid? OwnerMembershipId, Guid? ShipmentId, DateOnly? DueDate);

public sealed record TicketResolutionRequest(string Resolution);

public sealed record TicketAssignRequest(Guid? OwnerMembershipId);

public sealed record TicketQuery(
    Guid? CaseId, Guid? ClinicId, string? Owner, string? Status, string? Category,
    string? Priority, bool OverdueOnly, int Page, int PageSize, string? Q = null);

public sealed record RecordInspectionRequest(Guid? TaskId, string Verdict, string? Reason, Guid? TemplateId = null, int? TemplateRevisionNumber = null);

// Batch84: manufacturing traveler + QC observation contracts (shapes only;
// transitions and rules live in ManufacturingService/QualityObservationService).
public sealed record CreateOperationRequest(string Type, Guid? EquipmentId = null);
public sealed record OperateRequest(Guid? OperatorMembershipId = null);
public sealed record CompleteOperationRequest(string? Outcome, Guid? MovementId = null);
public sealed record CreateObservationRequest(
    string Item, string ObservedValue, string? Unit, string? Reference,
    string? Result, Guid? EvidenceAssetId = null);
// Batch82: handoff contracts (exact-version transfer; server re-validates every
// id against org/case scope — client-supplied ids are never trusted).
public sealed record CreateHandoffRequest(
    Guid AssetId, int AssetVersion, Guid? TaskId, Guid? SupersedesHandoffId, string? Note, int? SourceRevisionNumber = null);

public sealed record AssignCaseRequest(Guid MembershipId);

public sealed record CaseQuery(
    string? Q, string? Status, string? Priority, Guid? ClinicId,
    bool IncludeClosed, string Sort, int Page, int PageSize,
    string? AssignedTo = null, string? Due = null);
