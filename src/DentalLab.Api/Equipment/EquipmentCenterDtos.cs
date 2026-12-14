// Phase 32: Equipment Intelligence Center request contracts. These DTOs are
// deliberately allowlisted; no EF entity is bound directly and no client field can
// set tenant/owner/audit metadata.

namespace DentalLab.Api.Equipment;

public sealed record RegisterCenterEquipmentRequest(
    string Name, string? Model, string Serial, string? Location, Guid? BranchId,
    string? Category, string? Manufacturer, string? AssetTag, string Criticality,
    string CalibrationApplicability, bool RequiresReturnToService, string? Vendor,
    DateOnly? WarrantyEndDate, string? Reason);

public sealed record UpdateCenterEquipmentRequest(
    string Name, string? Model, string? Location, Guid? BranchId, string? Category,
    string? Manufacturer, string? AssetTag, string Criticality, string CalibrationApplicability,
    bool RequiresReturnToService, string? Vendor, DateOnly? WarrantyEndDate, string? Reason);

public sealed record CommissionEquipmentRequest(string? Note);

public sealed record AssignWorkcellRequest(Guid? WorkcellId, string Reason);

public sealed record RelocateEquipmentRequest(Guid? BranchId, string? Location, string Reason);

public sealed record RetireCenterEquipmentRequest(string Reason);

public sealed record CapabilityRequest(
    string OperationCode, string Source, string? SourceReference, bool Approved,
    DateOnly EffectiveFrom, DateOnly? EffectiveTo, string? Notes);

public sealed record CapabilityApprovalRequest(bool Approved, string? Note);

public sealed record CapabilityExpireRequest(DateOnly EffectiveTo, string Reason);

public sealed record ReportEquipmentIncidentRequest(
    string SymptomCategory, string Description, string Severity, DateTimeOffset? DetectedAtUtc,
    bool StartDowntime, DateTimeOffset? ExpectedEndAtUtc, string? DowntimeNotes);

public sealed record IncidentStatusRequest(string Status, string? Note);

public sealed record AssignRequest(Guid MembershipId, string? Note);

public sealed record IncidentDiagnosisRequest(string Diagnosis);

public sealed record ConfirmCauseRequest(string Cause);

public sealed record StartDowntimeRequest(
    Guid? IncidentId, DateTimeOffset? StartedAtUtc, DateTimeOffset? ExpectedEndAtUtc,
    string StartSource, string Reason, string? Notes);

public sealed record ExtendDowntimeRequest(DateTimeOffset? ExpectedEndAtUtc, string Reason);

public sealed record EndDowntimeRequest(DateTimeOffset? EndedAtUtc, string Note);

public sealed record CreateWorkOrderRequest(
    string Title, string? Notes, DateOnly DueDate, string Kind, string Priority,
    string? PolicySource, Guid? IncidentId, Guid? AssignedMembershipId, bool RequiresReturnToService);

public sealed record BlockWorkOrderRequest(string Status, string Reason);

public sealed record CompleteWorkOrderRequest(string WorkPerformed, string? Note);

public sealed record ChecklistItemRequest(string Instruction, string ProcedureReference, bool Required);

public sealed record ChecklistResultRequest(string Result, string? Observation);

public sealed record MaintenancePartRequest(
    Guid ItemId, Guid StockMovementId, decimal Quantity, string? Lot, string? Note);

public sealed record CalibrationRecordRequest(
    string Kind, DateTimeOffset PerformedAtUtc, string PerformedBy, string? Provider,
    string? CertificateReference, Guid? CertificateAssetId, string Result, string? Measurements,
    string? AcceptanceCriteriaReference, string? ProcedureVersion, string? Deviations,
    DateOnly? ValidFrom, DateOnly? DueAt);

public sealed record CalibrationReviewRequest(string Decision, string? Note);

public sealed record EquipmentRestrictionRequest(string Kind, string Reason, string? SourceReference);

public sealed record RestrictionReleaseRequest(string Note);

public sealed record ReturnToServiceRequest(
    Guid? OrderId, string Outcome, string Reason, string? Restrictions);
