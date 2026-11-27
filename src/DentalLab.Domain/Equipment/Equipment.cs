// G14-S1 equipment registry + maintenance orders (REQ-EQP-01). Machines with
// model/serial/location/status plus dated maintenance work with an explicit
// lifecycle. Tenant == OrgId; links are Guid references re-checked by the
// service (ADR-0008). Calibration enforcement (OQ-S6), downtime windows and
// assignment guards follow in later slices.

namespace DentalLab.Domain.Equipment;

public enum EquipmentStatus
{
    Active = 0,
    OutOfService = 1,
    Retired = 2
}

public enum MaintenanceStatus
{
    Open = 0,
    Done = 1,
    Cancelled = 2,
    InProgress = 3,
    Blocked = 4,
    AwaitingParts = 5,
    AwaitingService = 6,
    AwaitingReturnToService = 7
}

/// <summary>Phase 32: administrative lifecycle, deliberately separate from the
/// operational status and from calibration/quality restrictions.</summary>
public enum EquipmentLifecycle
{
    Registered = 0,
    Commissioned = 1,
    Retired = 2
}

public enum EquipmentCriticality
{
    Low = 0,
    Normal = 1,
    High = 2,
    Critical = 3
}

/// <summary>Explicit calibration applicability. Empty calibration fields never
/// prove compliance; NotAssessed and Required are materially different.</summary>
public enum CalibrationApplicability
{
    NotAssessed = 0,
    NotRequired = 1,
    Required = 2
}

public enum MaintenanceKind
{
    Preventive = 0,
    Corrective = 1,
    Inspection = 2,
    /// <summary>Legacy/manual order with no authoritative policy classification.</summary>
    Unspecified = 3
}

public enum MaintenancePriority
{
    Low = 0,
    Normal = 1,
    High = 2,
    Critical = 3
}

public sealed class Equipment
{
    public Guid EquipmentId { get; set; }
    public Guid OrgId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Model { get; set; }
    /// <summary>Unique per organization (conflict on duplicates).</summary>
    public string Serial { get; set; } = string.Empty;
    public string? Location { get; set; }
    /// <summary>Phase 32: responsible branch (null = organization-level/legacy scope).</summary>
    public Guid? BranchId { get; set; }
    public string? Category { get; set; }
    public string? Manufacturer { get; set; }
    /// <summary>Organization-scoped human asset tag, unique when supplied.</summary>
    public string? AssetTag { get; set; }
    public EquipmentLifecycle Lifecycle { get; set; } = EquipmentLifecycle.Registered;
    public EquipmentCriticality Criticality { get; set; } = EquipmentCriticality.Normal;
    public CalibrationApplicability CalibrationApplicability { get; set; } = CalibrationApplicability.NotAssessed;
    public DateTimeOffset? CommissionedAtUtc { get; set; }
    public Guid? CommissionedByMembershipId { get; set; }
    public string? Vendor { get; set; }
    public DateOnly? WarrantyEndDate { get; set; }
    /// <summary>When true, a completed repair requires an explicit return-to-service decision.</summary>
    public bool RequiresReturnToService { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public Guid? UpdatedByMembershipId { get; set; }
    public EquipmentStatus Status { get; set; } = EquipmentStatus.Active;
    /// <summary>Status-change rationale (required when taken out of service).</summary>
    public string? StatusReason { get; set; }
    /// <summary>Batch84: last recorded calibration timestamp, if any.
    /// Recording only — no automatic state changes derive from it.</summary>
    public DateTimeOffset? LastCalibrationAt { get; set; }
    /// <summary>Batch84: next calibration due, if explicitly configured.
    /// Unknown (null) is distinct from overdue.</summary>
    public DateOnly? CalibrationDueAt { get; set; }
    /// <summary>Batch84: calibration evidence reference (certificate id,
    /// document link...), verbatim. No metrological claim is made by storing it.</summary>
    public string? CalibrationNote { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class MaintenanceOrder
{
    public Guid OrderId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EquipmentId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public DateOnly DueDate { get; set; }
    public MaintenanceStatus Status { get; set; } = MaintenanceStatus.Open;
    public MaintenanceKind Kind { get; set; } = MaintenanceKind.Unspecified;
    public MaintenancePriority Priority { get; set; } = MaintenancePriority.Normal;
    /// <summary>Authoritative source for a preventive interval/procedure. Required
    /// for preventive work created through the Equipment Center; never generated.</summary>
    public string? PolicySource { get; set; }
    public Guid? AssignedMembershipId { get; set; }
    public Guid? RelatedIncidentId { get; set; }
    public DateTimeOffset? StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public string? WorkPerformed { get; set; }
    public string? BlockedReason { get; set; }
    /// <summary>Repair completion and return-to-service authorization are separate.</summary>
    public bool RequiresReturnToService { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public Guid? UpdatedByMembershipId { get; set; }
    /// <summary>Mandatory close note (done or cancelled).</summary>
    public string? CloseNote { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public Guid? ClosedByMembershipId { get; set; }
    public DateTimeOffset? ClosedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>B75: explicit many-to-many between equipment and an asset
/// (a manual/photo/report may serve several machines). Logical Guid refs only,
/// no cross-schema FKs (ADR-0008); services re-check both sides per org.</summary>
public sealed class EquipmentAssetLink
{
    public Guid EquipmentAssetLinkId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EquipmentId { get; set; }
    public Guid AssetId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
}
