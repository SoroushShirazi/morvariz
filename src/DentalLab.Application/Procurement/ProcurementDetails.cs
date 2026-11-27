// G27: procurement read models (entities never leave the service).

namespace DentalLab.Application.Procurement;

public sealed record SupplierDetails(
    Guid SupplierId, string Name, string? ContactName, string? Email, string? Phone,
    string? Address, bool IsActive, DateTimeOffset CreatedAtUtc,
    string? Code = null, string? Category = null, string ApprovalStatus = "Unreviewed");

public sealed record PurchaseRequestDetails(
    Guid RequestId, Guid ItemId, string ItemSku, string ItemName, decimal Quantity,
    string? Reason, string Status, string? ReviewNote, DateTimeOffset CreatedAtUtc,
    Guid? BranchId = null, Guid? LocationId = null);

public sealed record PurchaseOrderLineDetails(
    Guid LineId, Guid ItemId, string ItemSku, string ItemName,
    decimal QuantityOrdered, decimal QuantityReceived, decimal? UnitPrice, string? Currency);

public sealed record PurchaseOrderDetails(
    Guid OrderId, string OrderNumber, Guid SupplierId, string SupplierName,
    Guid? RequestId, string Status, string? Notes, string? CancelReason,
    IReadOnlyList<PurchaseOrderLineDetails> Lines, DateTimeOffset CreatedAtUtc);

public sealed record SupplierDetailsPage(IReadOnlyList<SupplierDetails> Items, int Total);
public sealed record PurchaseRequestDetailsPage(IReadOnlyList<PurchaseRequestDetails> Items, int Total);
public sealed record PurchaseOrderDetailsPage(IReadOnlyList<PurchaseOrderDetails> Items, int Total);

// G30: supplier intelligence (read-only aggregation over persisted rows).
// Counted facts only: order counts by status, ordered/received quantities,
// spend per currency (priced lines only), receipts with discrepancy notes,
// recent orders, rule-fired warnings. No scores, ratings, ETAs, or rankings.
public sealed record SupplierOrderCounts(
    int Total, int Draft, int Sent, int PartiallyReceived, int Received, int Closed, int Cancelled);

public sealed record SupplierMoney(
    string Currency, decimal OrderedValue, decimal ReceivedValue);

public sealed record SupplierRecentOrder(
    Guid OrderId, string OrderNumber, string Status, DateTimeOffset CreatedAtUtc);

public sealed record SupplierWarning(
    string Key, int Count);

public sealed record SupplierIntel(
    Guid SupplierId, string SupplierName, DateTimeOffset AsOfUtc,
    SupplierOrderCounts Orders, decimal QuantityOrdered, decimal QuantityReceived,
    IReadOnlyList<SupplierMoney> Spend, int ReceiptCount, int DiscrepancyCount,
    IReadOnlyList<SupplierRecentOrder> RecentOrders,
    IReadOnlyList<SupplierWarning> Warnings, bool Truncated);
