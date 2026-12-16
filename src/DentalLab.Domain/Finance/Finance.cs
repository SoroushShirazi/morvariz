// FIN-1: billing roots (REQ-FIN-01..04). Tenant == OrgId; case/clinic links are Guid
// references checked by FinanceService (ADR-0008: no cross-schema FKs, no navigations).
// Money is decimal(19,4) + ISO-4217 currency, same as catalog/case snapshots.
// Balances are ALWAYS derived (invoice total minus recorded payments) — never stored,
// so there is exactly one source of truth. No physical deletes: correction is
// cancel/void with a mandatory reason; payments are immutable once recorded.

namespace DentalLab.Domain.Finance;

public enum InvoiceStatus
{
    Draft = 0,
    Issued = 1,
    PartiallyPaid = 2,
    Paid = 3,
    Cancelled = 4
}

public sealed class Invoice
{
    public Guid InvoiceId { get; set; }
    public Guid OrgId { get; set; }
    /// <summary>Human-readable per-org number (INV-YYYY-NNNN). Unique per org.</summary>
    public string InvoiceNumber { get; set; } = string.Empty;
    public Guid CaseId { get; set; }
    public Guid ClinicId { get; set; }
    /// <summary>Single invoice currency (A2: mixed-currency lines are rejected, no FX).</summary>
    public string Currency { get; set; } = "USD";
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal Total { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
    public DateTimeOffset? IssuedAtUtc { get; set; }
    public DateOnly? DueDate { get; set; }
    public string? CancelReason { get; set; }
    /// <summary>Client idempotency key for create retries (A10 pattern: per-org
    /// unique, nulls excluded). Same key returns the existing invoice; a reused
    /// key with different billing content is a 409.</summary>
    public string? IdempotencyKey { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    /// <summary>Bumped on every payment (A10): concurrent payments serialize on RowVersion.</summary>
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class InvoiceLine
{
    public Guid InvoiceLineId { get; set; }
    public Guid OrgId { get; set; }
    public Guid InvoiceId { get; set; }
    public Guid? CaseLineId { get; set; }
    public string Description { get; set; } = string.Empty;
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
    /// <summary>Feature 42: commercial provenance captured at invoice creation
    /// (pricing source, list/contract/negotiation ids, calculation version).
    /// Informational only — the A1 accept-time snapshot remains the authoritative
    /// amount; a later price change never rewrites this JSON or the charged values.</summary>
    public string? CommercialSnapshotJson { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class Payment
{
    public Guid PaymentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid InvoiceId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public string? Method { get; set; }
    public string? Reference { get; set; }
    /// <summary>Client-supplied idempotency key (A10). Replays return the original row.</summary>
    public string? IdempotencyKey { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
