// INV-1: inventory request contracts (DTOs are NOT domain entities — mass assignment is
// allowlisted per endpoint by binding exactly these shapes). No valuation, procurement,
// or conversion fields exist by design (deferred scopes).

namespace DentalLab.Api.Inventory;

public sealed record CreateItemRequest(
    string Sku, string Name, string? Description, string Category, string Unit,
    string? Supplier, decimal? ReorderThreshold, string? Manufacturer = null,
    string? ManufacturerProductCode = null, string? Barcode = null,
    string TrackingMode = "None", bool RequiresExpiry = false, bool RequiresInspection = false,
    string ItemStatus = "Active");

public sealed record UpdateItemRequest(
    string Name, string? Description, string Category, string? Supplier, decimal? ReorderThreshold,
    string? Manufacturer = null, string? ManufacturerProductCode = null);

public sealed record CreateLocationRequest(string Name);
public sealed record UpdateLocationRequest(string Name, string? Code = null);

public sealed record ReceiveRequest(
    Guid ItemId, Guid LocationId, decimal Quantity, string? Unit, string? Lot,
    decimal? UnitCost, string? Currency, string? Reference, string? OpKey,
    DateOnly? ExpiryDate = null);

public sealed record OpeningRequest(Guid ItemId, Guid LocationId, decimal Quantity, string? OpKey);

public sealed record AdjustRequest(
    Guid ItemId, Guid LocationId, decimal Quantity, string Reason, string? OpKey);

public sealed record TransferRequest(
    Guid ItemId, Guid FromLocationId, Guid ToLocationId, decimal Quantity, string? OpKey, string? Lot = null);

public sealed record ReserveRequest(
    Guid ItemId, Guid LocationId, decimal Quantity, Guid? CaseId, Guid? TaskId,
    string? OpKey, string? Note, string? Lot, DateOnly? ExpiryDate = null);

public sealed record ConsumeRequest(decimal Quantity, string? Reason, string? OpKey);

public sealed record WasteRequest(decimal Quantity, string Reason, string? OpKey);

public sealed record DirectConsumeRequest(
    Guid ItemId, Guid LocationId, decimal Quantity, Guid TaskId, string? Reason, string? OpKey,
    Guid? LotId = null);

public sealed record ReleaseRequest(string? Reason);

public sealed record ItemQuery(
    string? Q, string? Category, bool? IsActive, int Page, int PageSize, string? Sort = null);

public sealed record MovementQuery(
    Guid? ItemId, Guid? LocationId, Guid? CaseId, Guid? TaskId, string? Type, int Page, int PageSize,
    Guid? ReservationId = null);

public sealed record ReservationQuery(
    Guid? ItemId, Guid? CaseId, Guid? TaskId, string? Status, int Page, int PageSize);
