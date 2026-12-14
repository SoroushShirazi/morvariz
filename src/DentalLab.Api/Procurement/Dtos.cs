// G27: procurement DTOs (allowlisted per endpoint, never entities).

namespace DentalLab.Api.Procurement;

public sealed record CreateSupplierRequest(string Name, string? ContactName, string? Email, string? Phone, string? Address);
public sealed record UpdateSupplierRequest(string Name, string? ContactName, string? Email, string? Phone, string? Address);
public sealed record SupplierQuery(string? Q, bool IncludeInactive, int Page, int PageSize);
public sealed record CreatePurchaseRequestRequest(Guid ItemId, decimal Quantity, string? Reason, Guid? BranchId = null, Guid? LocationId = null);
public sealed record UpdatePurchaseRequestRequest(Guid ItemId, decimal Quantity, string? Reason, Guid? BranchId = null, Guid? LocationId = null);
public sealed record ReviewRequest(string? Note);
public sealed record ReviewRejectRequest(string Note);
public sealed record PurchaseRequestQuery(string? Status, Guid? ItemId, int Page, int PageSize);
public sealed record CreatePurchaseOrderRequest(Guid SupplierId, Guid? RequestId, string? Notes);
public sealed record AddOrderLineRequest(Guid ItemId, decimal Quantity, decimal? UnitPrice, string? Currency);
public sealed record CancelOrderRequest(string? Reason);
public sealed record MatchReceiptRequest(Guid LineId, Guid MovementId, string? Note);
public sealed record PurchaseOrderQuery(string? Status, Guid? SupplierId, int Page, int PageSize, Guid? ItemId = null);
