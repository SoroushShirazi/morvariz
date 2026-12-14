// Phase 32: Equipment Intelligence Center domain additions. These entities extend
// the existing Equipment / MaintenanceOrder / Workcell aggregate; they do not
// replace the equipment registry, inventory ledger, quality workflow, asset store,
// audit trail or Phase 30 scheduling plan. All links are Guid references checked by
// the application services per organization (ADR-0008).

namespace DentalLab.Domain.Equipment;

public enum EquipmentIncidentSeverity
{
    Low = 0,
    Medium = 1,
    High = 2,
    Critical = 3
}

public enum EquipmentIncidentStatus
{
    New = 0,
    Triaged = 1,
    Assigned = 2,
    Investigating = 3,
    AwaitingParts = 4,
    AwaitingService = 5,
    UnderVerification = 6,
    Resolved = 7,
    Closed = 8,
    Cancelled = 9
}

public enum CalibrationResult
{
    Pending = 0,
    Passed = 1,
    Failed = 2,
    OutOfTolerance = 3,
    Incomplete = 4
}

public enum CalibrationReviewStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2
}

public enum CalibrationRecordKind
{
    ExternalCalibration = 0,
    InternalVerification = 1,
    ManufacturerService = 2
}

public enum EquipmentRestrictionKind
{
    Quality = 0,
    Calibration = 1,
    Operational = 2,
    Other = 3
}

public enum ReturnToServiceOutcome
{
    Approved = 0,
    ApprovedWithRestrictions = 1,
    Rejected = 2,
    RequiresWork = 3,
    AwaitingEvidence = 4
}

public enum ChecklistResult
{
    Pending = 0,
    Completed = 1,
    NotApplicable = 2,
    Failed = 3,
    RequiresAttention = 4
}

/// <summary>Historical location/branch/workcell context. Current equipment columns
/// remain the current fact; rows here preserve what changed and why.</summary>
public sealed class EquipmentLocationHistory
{
    public Guid HistoryId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EquipmentId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? WorkcellId { get; set; }
    public string? Location { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid RecordedByMembershipId { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
}

/// <summary>An explicit, traceable capability. Source is mandatory: a name or
/// category alone is never treated as proof that the item can perform an operation.</summary>
public sealed class EquipmentCapability
{
    public Guid CapabilityId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EquipmentId { get; set; }
    public string OperationCode { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string? SourceReference { get; set; }
    public bool Approved { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? Notes { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class EquipmentIncident
{
    public Guid IncidentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid EquipmentId { get; set; }
    public string SymptomCategory { get; set; } = string.Empty;
    /// <summary>Reporter's observation only; never presented as confirmed root cause.</summary>
    public string Description { get; set; } = string.Empty;
    public EquipmentIncidentSeverity Severity { get; set; } = EquipmentIncidentSeverity.Medium;
    public EquipmentIncidentStatus Status { get; set; } = EquipmentIncidentStatus.New;
    /// <summary>Known earlier loss-of-function time, when recorded explicitly.</summary>
    public DateTimeOffset? DetectedAtUtc { get; set; }
    public DateTimeOffset ReportedAtUtc { get; set; }
    public Guid ReportedByMembershipId { get; set; }
    public Guid? AssignedMembershipId { get; set; }
    public string? Diagnosis { get; set; }
    public string? ConfirmedCause { get; set; }
    public Guid? ConfirmedByMembershipId { get; set; }
    public DateTimeOffset? ConfirmedAtUtc { get; set; }
    public string? Resolution { get; set; }
    public Guid? ClosedByMembershipId { get; set; }
    public DateTimeOffset? ClosedAtUtc { get; set; }
    public string? ResolutionNote { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public Guid? UpdatedByMembershipId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>One authoritative downtime interval. Expected end and actual end are
/// deliberately separate; an interval stays open until an authorized end action.</summary>
public sealed class EquipmentDowntimeInterval
{
    public Guid DowntimeId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EquipmentId { get; set; }
    public Guid? IncidentId { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? ExpectedEndAtUtc { get; set; }
    public DateTimeOffset? EndedAtUtc { get; set; }
    /// <summary>Detected, Reported or Manual (source of StartedAtUtc).</summary>
    public string StartSource { get; set; } = "Reported";
    public string Reason { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public Guid RecordedByMembershipId { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
    public Guid? EndedByMembershipId { get; set; }
    public DateTimeOffset? EndRecordedAtUtc { get; set; }
    public string? EndNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Immutable amendment rows for expected-end extensions/corrections.</summary>
public sealed class EquipmentDowntimeAdjustment
{
    public Guid AdjustmentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid DowntimeId { get; set; }
    public DateTimeOffset? PreviousExpectedEndAtUtc { get; set; }
    public DateTimeOffset? NewExpectedEndAtUtc { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid RecordedByMembershipId { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
}

/// <summary>A calibration event. Certificate evidence is a reference to the existing
/// versioned asset store; no certificate bytes or invented tolerances live here.
/// Only an approved, passing result can satisfy availability.</summary>
public sealed class EquipmentCalibrationRecord
{
    public Guid CalibrationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EquipmentId { get; set; }
    public CalibrationRecordKind Kind { get; set; } = CalibrationRecordKind.ExternalCalibration;
    public DateTimeOffset PerformedAtUtc { get; set; }
    public string PerformedBy { get; set; } = string.Empty;
    public string? Provider { get; set; }
    public string? CertificateReference { get; set; }
    public Guid? CertificateAssetId { get; set; }
    public CalibrationResult Result { get; set; } = CalibrationResult.Pending;
    /// <summary>Only measurements actually supplied by the calibration provider.</summary>
    public string? Measurements { get; set; }
    public string? AcceptanceCriteriaReference { get; set; }
    public string? ProcedureVersion { get; set; }
    public string? Deviations { get; set; }
    public DateOnly? ValidFrom { get; set; }
    public DateOnly? DueAt { get; set; }
    public CalibrationReviewStatus ReviewStatus { get; set; } = CalibrationReviewStatus.Pending;
    public Guid? ReviewedByMembershipId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewNote { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>An equipment-level restriction. It is intentionally not a quality hold:
/// releasing a Quality-kind restriction requires quality.override in addition to
/// equipment management, and no quality workflow is auto-approved here.</summary>
public sealed class EquipmentRestriction
{
    public Guid RestrictionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EquipmentId { get; set; }
    public EquipmentRestrictionKind Kind { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? SourceReference { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid AppliedByMembershipId { get; set; }
    public DateTimeOffset AppliedAtUtc { get; set; }
    public Guid? ReleasedByMembershipId { get; set; }
    public DateTimeOffset? ReleasedAtUtc { get; set; }
    public string? ReleaseNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Authorized decision to place equipment back into production. It is
/// separate from maintenance completion and from quality approval.</summary>
public sealed class EquipmentReturnToServiceDecision
{
    public Guid DecisionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EquipmentId { get; set; }
    public Guid? MaintenanceOrderId { get; set; }
    public ReturnToServiceOutcome Outcome { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Restrictions { get; set; }
    public Guid DecidedByMembershipId { get; set; }
    public DateTimeOffset DecidedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>A maintenance checklist line recorded against an explicit procedure
/// reference. The instruction is user/provider supplied; the product never invents
/// an approved technical procedure.</summary>
public sealed class EquipmentMaintenanceChecklistItem
{
    public Guid ChecklistItemId { get; set; }
    public Guid OrgId { get; set; }
    public Guid OrderId { get; set; }
    public int Sequence { get; set; }
    public string Instruction { get; set; } = string.Empty;
    public string ProcedureReference { get; set; } = string.Empty;
    public bool Required { get; set; } = true;
    public ChecklistResult Result { get; set; } = ChecklistResult.Pending;
    public string? Observation { get; set; }
    public Guid? CompletedByMembershipId { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Reference to an existing inventory movement. This is not a stock
/// ledger: the movement remains the authoritative inventory fact.</summary>
public sealed class EquipmentMaintenancePart
{
    public Guid PartUsageId { get; set; }
    public Guid OrgId { get; set; }
    public Guid OrderId { get; set; }
    public Guid ItemId { get; set; }
    public Guid StockMovementId { get; set; }
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "pc";
    public string? Lot { get; set; }
    public string? Note { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
