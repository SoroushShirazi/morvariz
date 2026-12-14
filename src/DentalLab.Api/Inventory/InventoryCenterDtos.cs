// Phase 33 request contracts. All fields are allowlisted; tenant/branch/lot
// references are rechecked server-side.

namespace DentalLab.Api.Inventory;

public sealed record CreateConversionRequest(
    string FromUnit, string ToUnit, decimal Factor, DateOnly EffectiveFrom,
    DateOnly? EffectiveTo, string? Note, bool Approved = true);

public sealed record CreateHierarchyLocationRequest(
    string Name, string? Code, Guid? BranchId, Guid? ParentLocationId,
    string LocationType, bool IsQuarantine = false);

public sealed record LotReceiveRequest(
    Guid ItemId, Guid LocationId, decimal Quantity, string? Unit, string? LotNumber,
    string? SupplierLot, string? ManufacturerLot, Guid? SupplierId, Guid? PurchaseOrderId,
    DateOnly? ManufactureDate, DateOnly? ExpiryDate, decimal? UnitCost, string? Currency,
    string? Reference, string? Notes, string? OpKey);

public sealed record LotQualityNoteRequest(string? Note);

public sealed record LotRejectRequest(string Reason);

public sealed record LotQuarantineRequest(string Reason);

public sealed record CreateMaterialIssueRequest(
    Guid ItemId, Guid LocationId, decimal Quantity, string? Unit, Guid? LotId,
    Guid? CaseId, Guid? TaskId, Guid? ReservationId, string? Reference,
    string? Notes, string? OpKey);

public sealed record IssueDispositionRequest(
    decimal Quantity, string? Unit, string Reason, string? Note, string? OpKey);

public sealed record IssueReturnRequest(
    decimal Quantity, string? Unit, string Kind, Guid DestinationLocationId,
    string Reason, string? Note, string? OpKey);

public sealed record CreateCountRequest(
    Guid LocationId, Guid? ItemId, Guid? LotId, bool BlindCount, string? Notes);

public sealed record RecordCountLineRequest(decimal CountedQuantity, string? Reason);

public sealed record CountDecisionRequest(string? Note);

public sealed record DisposeLotRequest(
    Guid LocationId, decimal Quantity, string? Unit, string Reason,
    string? ProcessReference, string? Notes, string? OpKey);
