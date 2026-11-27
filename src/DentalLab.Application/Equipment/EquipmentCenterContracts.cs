// Phase 32: Equipment Intelligence Center read contracts. Every field is derived
// from persisted authoritative data; no fake telemetry, capacity or utilization.

namespace DentalLab.Application.Equipment;

public sealed record NamedCount(string Key, int Count);

public sealed record EquipmentCenterOverviewView(
    int TotalEquipment,
    IReadOnlyList<NamedCount> ByStatus,
    IReadOnlyList<NamedCount> ByLifecycle,
    IReadOnlyList<NamedCount> ByBranch,
    IReadOnlyList<NamedCount> ByCategory,
    IReadOnlyList<NamedCount> ByAvailability,
    int ActiveDowntime,
    int OpenIncidents,
    int OpenMaintenance,
    int OverdueMaintenance,
    int CalibrationRequired,
    int CalibrationDueSoon,
    int CalibrationOverdue,
    int CalibrationFailedOrOutOfTolerance,
    int CalibrationMissing,
    int CalibrationNotAssessed,
    int AwaitingReturnToService,
    int IncompleteMasterData,
    int DataQualityNotes,
    DateTimeOffset CalculatedAtUtc,
    IReadOnlyList<string> DataNotes,
    // Stable keys, one per DataNotes entry, for client-side localization.
    IReadOnlyList<string>? DataNoteCodes = null);

public sealed record EquipmentCenterRow(
    Guid EquipmentId,
    string Name,
    string Serial,
    string? AssetTag,
    string? Model,
    string? Manufacturer,
    string? Category,
    Guid? BranchId,
    string? BranchName,
    string? Location,
    string Lifecycle,
    string Status,
    string Criticality,
    string CalibrationApplicability,
    string AvailabilityState,
    string AvailabilitySummary,
    int ActiveRestrictionCount,
    int OpenIncidentCount,
    int OpenMaintenanceCount,
    bool RequiresReturnToService,
    string? PrimaryWorkcellName,
    DateTimeOffset? CommissionedAtUtc,
    DateTimeOffset? UpdatedAtUtc,
    DateTimeOffset CreatedAtUtc,
    string RowVersion,
    // Stable key for AvailabilitySummary and its values.
    string? AvailabilitySummaryCode = null,
    IReadOnlyDictionary<string, string>? AvailabilitySummaryValues = null);

public sealed record EquipmentCenterPage(
    IReadOnlyList<EquipmentCenterRow> Items,
    int Total,
    int Page,
    int PageSize,
    string? Warning);

public sealed record EquipmentWorkcellRef(Guid WorkcellId, string Name, string? Code, bool IsActive, Guid? BranchId);

public sealed record EquipmentLocationHistoryView(
    Guid HistoryId, Guid? BranchId, Guid? WorkcellId, string? Location,
    string Reason, Guid RecordedByMembershipId, DateTimeOffset RecordedAtUtc);

public sealed record EquipmentCapabilityView(
    Guid CapabilityId, string OperationCode, string Source, string? SourceReference,
    bool Approved, DateOnly EffectiveFrom, DateOnly? EffectiveTo, string? Notes,
    DateTimeOffset CreatedAtUtc, string Status);

public sealed record EquipmentIncidentView(
    Guid IncidentId, string SymptomCategory, string Description, string Severity, string Status,
    DateTimeOffset? DetectedAtUtc, DateTimeOffset ReportedAtUtc, Guid ReportedByMembershipId,
    Guid? AssignedMembershipId, string? Diagnosis, string? ConfirmedCause,
    Guid? ConfirmedByMembershipId, DateTimeOffset? ConfirmedAtUtc,
    string? Resolution, Guid? ClosedByMembershipId, DateTimeOffset? ClosedAtUtc,
    string? ResolutionNote, DateTimeOffset UpdatedAtUtc);

public sealed record EquipmentDowntimeView(
    Guid DowntimeId, Guid? IncidentId, DateTimeOffset StartedAtUtc, DateTimeOffset? ExpectedEndAtUtc,
    DateTimeOffset? EndedAtUtc, string StartSource, string Reason, string? Notes,
    Guid RecordedByMembershipId, DateTimeOffset RecordedAtUtc,
    Guid? EndedByMembershipId, DateTimeOffset? EndRecordedAtUtc, string? EndNote,
    bool IsOpen, int AdjustmentCount);

public sealed record EquipmentMaintenanceView(
    Guid OrderId, string Title, string? Notes, DateOnly DueDate, string Status, string Kind,
    string Priority, string? PolicySource, Guid? AssignedMembershipId, Guid? RelatedIncidentId,
    DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc, string? WorkPerformed,
    string? BlockedReason, bool RequiresReturnToService, string? CloseNote,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ClosedAtUtc, Guid? ClosedByMembershipId,
    int ChecklistCount, int FailedChecklistCount, int PartsCount);

public sealed record EquipmentChecklistItemView(
    Guid ChecklistItemId, Guid OrderId, int Sequence, string Instruction, string ProcedureReference,
    bool Required, string Result, string? Observation, Guid? CompletedByMembershipId,
    DateTimeOffset? CompletedAtUtc);

public sealed record EquipmentPartView(
    Guid PartUsageId, Guid OrderId, Guid ItemId, string? ItemSku, string? ItemName, Guid StockMovementId,
    decimal Quantity, string Unit, string? Lot, string? Note, DateTimeOffset CreatedAtUtc);

public sealed record EquipmentCalibrationView(
    Guid CalibrationId, string Kind, DateTimeOffset PerformedAtUtc, string PerformedBy,
    string? Provider, string? CertificateReference, Guid? CertificateAssetId,
    string Result, string ReviewStatus, string? Measurements, string? AcceptanceCriteriaReference,
    string? ProcedureVersion, string? Deviations, DateOnly? ValidFrom, DateOnly? DueAt,
    Guid? ReviewedByMembershipId, DateTimeOffset? ReviewedAtUtc, string? ReviewNote,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc, bool IsCurrentApproved);

public sealed record EquipmentRestrictionView(
    Guid RestrictionId, string Kind, string Reason, string? SourceReference, bool IsActive,
    Guid AppliedByMembershipId, DateTimeOffset AppliedAtUtc, Guid? ReleasedByMembershipId,
    DateTimeOffset? ReleasedAtUtc, string? ReleaseNote);

public sealed record EquipmentReturnToServiceView(
    Guid DecisionId, Guid? MaintenanceOrderId, string Outcome, string Reason, string? Restrictions,
    Guid DecidedByMembershipId, DateTimeOffset DecidedAtUtc);

public sealed record EquipmentPlannedWorkcellView(
    Guid PlanId, string PlanName, string PlanStatus, Guid VersionId, string VersionStatus,
    Guid AllocationId, Guid WorkcellId, string WorkcellName, Guid TaskId, Guid CaseId,
    string CaseNumber, string TaskTitle, DateTimeOffset StartUtc, DateTimeOffset EndUtc,
    int Minutes, string DurationSource);

public sealed record EquipmentCenterDetailView(
    EquipmentCenterRow Equipment,
    IReadOnlyList<EquipmentWorkcellRef> Workcells,
    EquipmentAvailabilityView Availability,
    IReadOnlyList<EquipmentCapabilityView> Capabilities,
    IReadOnlyList<EquipmentIncidentView> Incidents,
    IReadOnlyList<EquipmentDowntimeView> Downtime,
    IReadOnlyList<EquipmentMaintenanceView> Maintenance,
    IReadOnlyList<EquipmentCalibrationView> Calibrations,
    IReadOnlyList<EquipmentRestrictionView> Restrictions,
    IReadOnlyList<EquipmentReturnToServiceView> ReturnToService,
    IReadOnlyList<EquipmentLocationHistoryView> LocationHistory,
    IReadOnlyList<EquipmentPlannedWorkcellView> PlannedWorkcellAllocations,
    IReadOnlyList<EquipmentChecklistItemView> Checklist,
    IReadOnlyList<EquipmentPartView> Parts,
    IReadOnlyList<string> DataNotes,
    // Stable keys, one per DataNotes entry, for client-side localization.
    IReadOnlyList<string>? DataNoteCodes = null);

public sealed record EquipmentSchedulingResourceView(
    Guid EquipmentId, string Name, string Serial, Guid? BranchId, string AvailabilityState,
    string AvailabilitySummary, IReadOnlyList<AvailabilityReasonView> Reasons,
    IReadOnlyList<string> Workcells, IReadOnlyList<EquipmentCapabilityView> Capabilities,
    string CalibrationApplicability, string? CalibrationDueAt, string DataCompleteness,
    string EquipmentRowVersion, DateTimeOffset QueriedAtUtc);

public sealed record EquipmentSchedulingResourcesView(
    IReadOnlyList<EquipmentSchedulingResourceView> Items,
    DateTimeOffset QueriedAtUtc,
    IReadOnlyList<string> ContractNotes);

public sealed record EquipmentEligibilityRequest(Guid EquipmentId, string OperationCode, Guid? OperatorMembershipId);

public sealed record EquipmentRegistrationInput(
    string Name,
    string? Model,
    string Serial,
    string? Location,
    Guid? BranchId,
    string? Category,
    string? Manufacturer,
    string? AssetTag,
    string Criticality,
    string CalibrationApplicability,
    bool RequiresReturnToService,
    string? Vendor,
    DateOnly? WarrantyEndDate,
    string? Reason);

public sealed record EquipmentProfileInput(
    string Name,
    string? Model,
    string? Location,
    Guid? BranchId,
    string? Category,
    string? Manufacturer,
    string? AssetTag,
    string Criticality,
    string CalibrationApplicability,
    bool RequiresReturnToService,
    string? Vendor,
    DateOnly? WarrantyEndDate,
    string? Reason);

public sealed record EquipmentMaintenanceQueueRow(
    EquipmentCenterRow Equipment, EquipmentMaintenanceView Order);

public sealed record EquipmentIncidentQueueRow(
    EquipmentCenterRow Equipment, EquipmentIncidentView Incident, EquipmentDowntimeView? OpenDowntime);

public sealed record EquipmentCalibrationQueueRow(
    EquipmentCenterRow Equipment, EquipmentCalibrationView Calibration);
