// FIN-1: billing validation (mirrors FinanceService guards so API and service never disagree).

using FluentValidation;

namespace DentalLab.Api.Finance;

public sealed class CreateInvoiceRequestValidator : AbstractValidator<CreateInvoiceRequest>
{
    public CreateInvoiceRequestValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
        RuleFor(x => x.DiscountAmount).GreaterThanOrEqualTo(0)
            .Must(HaveAtMostFourDecimalPlaces)
            .WithMessage("Discount amount must have at most 4 decimal places.");
    }

    // Storage is decimal(19,4): scale lives in bits 16-23 of GetBits()[3].
    private static bool HaveAtMostFourDecimalPlaces(decimal value) =>
        (decimal.GetBits(value)[3] >> 16 & 0xFF) <= 4;
}

public sealed class InvoiceCancelRequestValidator : AbstractValidator<InvoiceCancelRequest>
{
    public InvoiceCancelRequestValidator() =>
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
}

public sealed class RecordPaymentRequestValidator : AbstractValidator<RecordPaymentRequest>
{
    public RecordPaymentRequestValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0)
            .Must(HaveAtMostFourDecimalPlaces)
            .WithMessage("Amount must have at most 4 decimal places.");
        RuleFor(x => x.Method).MaximumLength(50);
        RuleFor(x => x.Reference).MaximumLength(100);
        RuleFor(x => x.IdempotencyKey).MaximumLength(100);
    }

    // Storage is decimal(19,4): scale lives in bits 16-23 of GetBits()[3].
    // Currency minor units are enforced in FinanceService (zero-decimal codes
    // take whole units); this shape check only guards storage precision.
    private static bool HaveAtMostFourDecimalPlaces(decimal value) =>
        (decimal.GetBits(value)[3] >> 16 & 0xFF) <= 4;
}

public sealed class InvoiceQueryValidator : AbstractValidator<InvoiceQuery>
{
    private static readonly string[] Statuses = ["Draft", "Issued", "PartiallyPaid", "Paid", "Cancelled"];

    public InvoiceQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
        RuleFor(x => x.Status)
            .Must(s => s is null || Statuses.Contains(s, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Status must be Draft, Issued, PartiallyPaid, Paid, or Cancelled.");
    }
}

// G24: ISO-date window validation (mirrors ForecastAsync guards; service re-checks).
public sealed class ForecastQueryValidator : AbstractValidator<ForecastQuery>
{
    public ForecastQueryValidator()
    {
        RuleFor(x => x.From)
            .Must(s => s is null || DateOnly.TryParse(s, out _))
            .WithMessage("From must be an ISO date (yyyy-MM-dd).");
        RuleFor(x => x.To)
            .Must(s => s is null || DateOnly.TryParse(s, out _))
            .WithMessage("To must be an ISO date (yyyy-MM-dd).");
    }
}
