// G36: shipment DTOs (allowlisted per endpoint, never entities).

namespace DentalLab.Api.Dispatch;

public sealed record CreateShipmentRequest(Guid CaseId);
public sealed record HandoverRequest(string Method, string? TrackingRef);
public sealed record DeliverRequest(string ReceiverName, string? ProofNote);
public sealed record FailShipmentRequest(string Reason);
public sealed record ReturnShipmentRequest(string Reason);
public sealed record ShipmentQuery(string? Status, Guid? ClinicId, string? Q, int Page, int PageSize);
