// G36: shipment read models (entities never leave the service).

namespace DentalLab.Application.Dispatch;

public sealed record ShipmentDetails(
    Guid ShipmentId,
    string ShipmentNumber,
    Guid CaseId,
    string CaseNumber,
    Guid ClinicId,
    string ClinicName,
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
    DateTimeOffset CreatedAtUtc);

public sealed record ShipmentSummary(
    Guid ShipmentId,
    string ShipmentNumber,
    Guid CaseId,
    string CaseNumber,
    Guid ClinicId,
    string ClinicName,
    string Status,
    string? Method,
    string? TrackingRef,
    string? ReceiverName,
    string? AddressSnapshot,
    DateTimeOffset CreatedAtUtc);

public sealed record ShipmentPage(IReadOnlyList<ShipmentSummary> Items, int Total);
