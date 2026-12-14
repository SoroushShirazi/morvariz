// FIN-1: billing request contracts (DTOs are NOT domain entities — mass assignment is
// allowlisted per endpoint by binding exactly these shapes). No tax, FX, or gateway
// fields exist by design (A3: no invented accounting behavior).

namespace DentalLab.Api.Finance;

public sealed record CreateInvoiceRequest(
    Guid CaseId, DateOnly? DueDate, decimal DiscountAmount);

public sealed record InvoiceCancelRequest(string Reason);

public sealed record RecordPaymentRequest(
    decimal Amount, string? Method, string? Reference, string? IdempotencyKey);

public sealed record InvoiceQuery(
    Guid? CaseId, Guid? ClinicId, string? Status, int Page, int PageSize, string? Number = null);

// G24: forecast window (all optional; service applies honest defaults and bounds).
public sealed record ForecastQuery(
    string? From, string? To, Guid? ClinicId);
