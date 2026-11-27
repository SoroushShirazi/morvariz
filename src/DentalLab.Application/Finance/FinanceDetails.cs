// FIN-1: finance read shapes. Balances derive from these rows at read time (A8).

namespace DentalLab.Application.Finance;

public sealed record InvoiceLineDetails(
    Guid InvoiceLineId, Guid? CaseLineId, string Description, int Quantity,
    decimal UnitPrice, decimal LineTotal);

public sealed record PaymentDetails(
    Guid PaymentId, decimal Amount, string Currency, string? Method, string? Reference,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed record InvoiceDetails(
    Guid InvoiceId, string InvoiceNumber, Guid CaseId, string CaseNumber,
    Guid ClinicId, string ClinicName, string Currency,
    decimal Subtotal, decimal DiscountAmount, decimal Total,
    decimal PaidAmount, decimal Balance, string Status,
    DateTimeOffset? IssuedAtUtc, DateOnly? DueDate, string? CancelReason,
    IReadOnlyList<InvoiceLineDetails> Lines, IReadOnlyList<PaymentDetails> Payments,
    DateTimeOffset CreatedAtUtc);

public sealed record InvoiceSummary(
    Guid InvoiceId, string InvoiceNumber, Guid CaseId, string CaseNumber,
    Guid ClinicId, string ClinicName, string Currency,
    decimal Total, decimal PaidAmount, decimal Balance, string Status,
    DateTimeOffset CreatedAtUtc);

// G23: point-in-time clinic statement (read-only aggregation, no new postings).
public sealed record StatementLine(
    Guid InvoiceId, string InvoiceNumber, Guid CaseId, string Status,
    string Currency, decimal Total, decimal Paid, decimal Balance,
    DateOnly? DueDate, DateTimeOffset? IssuedAtUtc, DateTimeOffset CreatedAtUtc);

public sealed record StatementTotal(
    string Currency, decimal Total, decimal Paid, decimal Outstanding);

public sealed record ClinicStatement(
    Guid ClinicId, string ClinicName, DateTimeOffset AsOfUtc,
    IReadOnlyList<StatementLine> Lines, IReadOnlyList<StatementTotal> Totals,
    bool Truncated);

// G24: rule-based cash forecast over live receivables (read-only aggregation).
// Eligible = Issued/PartiallyPaid invoices with balance > 0. Drafts are not owed;
// Cancelled/Paid are settled and excluded everywhere except collected history.
// There are NO authoritative outflows in this system (no expense/payable records),
// so no net closing position is projected — the forecast is expected inflows by
// due week + collected actuals + overdue, with limits stated, never guaranteed cash.
public sealed record ForecastLine(
    Guid InvoiceId, string InvoiceNumber, Guid CaseId, Guid ClinicId, string ClinicName,
    DateOnly? DueDate, decimal Balance, string Status,
    /// <summary>Owning invoice currency (A2: single-currency invoices). Carried
    /// per line so multi-currency overdue lists and CSV exports stay unambiguous.
    /// Required (upper-normalized ISO code): overdue/bucket consumers must use it
    /// directly, never a totals-derived fallback.</summary>
    string Currency);

public sealed record ForecastBucket(
    DateOnly WeekStarting, string Currency, decimal Expected,
    IReadOnlyList<ForecastLine> Lines);

public sealed record ForecastTotals(
    string Currency, decimal CollectedInPeriod, decimal OverdueOutstanding,
    decimal ExpectedInPeriod, decimal UndatedOutstanding, decimal OutstandingTotal);

public sealed record CashForecast(
    DateOnly From, DateOnly To, Guid? ClinicId, string? ClinicName, DateTimeOffset AsOfUtc,
    IReadOnlyList<ForecastTotals> Totals, IReadOnlyList<ForecastBucket> Buckets,
    IReadOnlyList<ForecastLine> Overdue, bool Truncated);
