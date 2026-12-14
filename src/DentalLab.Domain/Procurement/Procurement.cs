// G27 (fazes 261-270): procurement lifecycle (REQ-PUR).
// Tenant == OrgId; item/supplier links are Guid refs checked by ProcurementService
// (ADR-0008: no cross-schema FKs). Receipts NEVER post stock here: physical
// receipts flow through the existing inventory receipt path (single movement,
// all guards); procurement only MATCHES a posted receipt movement to a PO line
// (link table), so double-counting is structurally impossible. Suppliers and
// requests/orders are never deleted (history intact).

namespace DentalLab.Domain.Procurement;

public enum PurchaseRequestStatus
{
    Draft = 0,
    Submitted = 1,
    Approved = 2,
    Rejected = 3,
    Cancelled = 4
}

public enum PurchaseOrderStatus
{
    Draft = 0,
    Sent = 1,
    PartiallyReceived = 2,
    Received = 3,
    Closed = 4,
    Cancelled = 5
}

public sealed class Supplier
{
    public Guid SupplierId { get; set; }
    public Guid OrgId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ContactName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    /// <summary>Batch90: short supplier code (optional, org-unique when set).</summary>
    public string? Code { get; set; }
    /// <summary>Batch90: relationship classification only (never an approval or authorization).</summary>
    public string? Category { get; set; }
    /// <summary>Batch90: explicit human approval (Unreviewed/Approved/Blocked). A record existing never implies approval.</summary>
    public string ApprovalStatus { get; set; } = "Unreviewed";
    public Guid? ApprovedByMembershipId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? ApprovalEvidence { get; set; }
    public string? ApprovalScope { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class PurchaseRequest
{
    public Guid RequestId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ItemId { get; set; }
    public decimal Quantity { get; set; }
    public string? Reason { get; set; }
    /// <summary>Batch88: intended branch (purchasing scope). Null = central/legacy scope.</summary>
    public Guid? BranchId { get; set; }
    /// <summary>Batch88: intended receiving warehouse. Null = unspecified.</summary>
    public Guid? LocationId { get; set; }
    public PurchaseRequestStatus Status { get; set; } = PurchaseRequestStatus.Draft;
    public Guid? ReviewedByMembershipId { get; set; }
    public string? ReviewNote { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class PurchaseOrder
{
    public Guid OrderId { get; set; }
    public Guid OrgId { get; set; }
    /// <summary>Human-readable per-org number (PO-YYYY-NNNN). Unique per org.</summary>
    public string OrderNumber { get; set; } = string.Empty;
    public Guid SupplierId { get; set; }
    public Guid? RequestId { get; set; }
    public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.Draft;
    public string? Notes { get; set; }
    public string? CancelReason { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class PurchaseOrderLine
{
    public Guid LineId { get; set; }
    public Guid OrgId { get; set; }
    public Guid OrderId { get; set; }
    public Guid ItemId { get; set; }
    public decimal QuantityOrdered { get; set; }
    public decimal QuantityReceived { get; set; }
    public decimal? UnitPrice { get; set; }
    public string? Currency { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class PurchaseOrderReceipt
{
    public Guid ReceiptId { get; set; }
    public Guid OrgId { get; set; }
    public Guid LineId { get; set; }
    /// <summary>Posted inventory receipt movement (inventory schema, Guid ref).</summary>
    public Guid MovementId { get; set; }
    public decimal Quantity { get; set; }
    /// <summary>Damage/discrepancy note, if any. Stock itself is untouched here.</summary>
    public string? Note { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
