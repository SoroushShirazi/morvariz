// G36 (fazes 351-360): manual dispatch lifecycle with proof of delivery.
// Tenant == OrgId; case/clinic links are Guid refs checked by ShipmentService
// (ADR-0008: no cross-schema FKs, no navigations). One live shipment per case:
// Draft/Ready/HandedOver are exclusive (filtered unique index); Delivered/
// Failed/Returned are history. Carrier integration is manual-tracking only
// until real API credentials exist (BLOCKED aspect) — TrackingRef is an
// operator-entered reference, never a live carrier state.

namespace DentalLab.Domain.Dispatch;

public enum ShipmentStatus
{
    Draft = 0,
    Ready = 1,
    HandedOver = 2,
    Delivered = 3,
    Failed = 4,
    Returned = 5
}

public enum ShipmentMethod
{
    Pickup = 0,
    HandDelivery = 1,
    CourierManual = 2
}

public sealed class Shipment
{
    public Guid ShipmentId { get; set; }
    public Guid OrgId { get; set; }
    /// <summary>Human-readable per-org number (SHP-YYYY-NNNN). Unique per org.</summary>
    public string ShipmentNumber { get; set; } = string.Empty;
    public Guid CaseId { get; set; }
    public Guid ClinicId { get; set; }
    /// <summary>Clinic address copied at creation (later address edits stay history-honest).</summary>
    public string? AddressSnapshot { get; set; }
    public ShipmentStatus Status { get; set; } = ShipmentStatus.Draft;
    public ShipmentMethod? Method { get; set; }
    /// <summary>Operator-entered reference (manual tracking). Not a carrier state.</summary>
    public string? TrackingRef { get; set; }
    public string? ReceiverName { get; set; }
    public string? ProofNote { get; set; }
    public string? FailureReason { get; set; }
    public string? ReturnReason { get; set; }
    public DateTimeOffset? HandedOverAtUtc { get; set; }
    public DateTimeOffset? DeliveredAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
