// G27: procurement request validators (mirror ProcurementService guards).

using DentalLab.Api.Procurement;
using FluentValidation;

namespace DentalLab.Api.Procurement;

public sealed class CreateSupplierRequestValidator : AbstractValidator<CreateSupplierRequest>
{
    public CreateSupplierRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.ContactName).MaximumLength(200);
        RuleFor(x => x.Email).MaximumLength(200).Must(e => e is null || e.Contains('@'))
            .WithMessage("Contact email must look like name@domain.");
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.Address).MaximumLength(500);
    }
}

public sealed class UpdateSupplierRequestValidator : AbstractValidator<UpdateSupplierRequest>
{
    public UpdateSupplierRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.ContactName).MaximumLength(200);
        RuleFor(x => x.Email).MaximumLength(200).Must(e => e is null || e.Contains('@'))
            .WithMessage("Contact email must look like name@domain.");
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.Address).MaximumLength(500);
    }
}

public sealed class SupplierQueryValidator : AbstractValidator<SupplierQuery>
{
    public SupplierQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
        RuleFor(x => x.Q).MaximumLength(200);
    }
}

public sealed class CreatePurchaseRequestRequestValidator : AbstractValidator<CreatePurchaseRequestRequest>
{
    public CreatePurchaseRequestRequestValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}

public sealed class UpdatePurchaseRequestRequestValidator : AbstractValidator<UpdatePurchaseRequestRequest>
{
    public UpdatePurchaseRequestRequestValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}

public sealed class ReviewRequestValidator : AbstractValidator<ReviewRequest>
{
    public ReviewRequestValidator()
    {
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

public sealed class ReviewRejectRequestValidator : AbstractValidator<ReviewRejectRequest>
{
    public ReviewRejectRequestValidator()
    {
        RuleFor(x => x.Note).NotEmpty().MinimumLength(3).MaximumLength(1000);
    }
}

public sealed class PurchaseRequestQueryValidator : AbstractValidator<PurchaseRequestQuery>
{
    private static readonly string[] Statuses = ["Draft", "Submitted", "Approved", "Rejected", "Cancelled"];

    public PurchaseRequestQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
        RuleFor(x => x.Status).Must(s => s is null || Statuses.Contains(s))
            .WithMessage("Status must be Draft, Submitted, Approved, Rejected, or Cancelled.");
    }
}

public sealed class CreatePurchaseOrderRequestValidator : AbstractValidator<CreatePurchaseOrderRequest>
{
    public CreatePurchaseOrderRequestValidator()
    {
        RuleFor(x => x.SupplierId).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed class AddOrderLineRequestValidator : AbstractValidator<AddOrderLineRequest>
{
    public AddOrderLineRequestValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0).When(x => x.UnitPrice.HasValue);
        RuleFor(x => x.Currency).Length(3).When(x => x.Currency is not null);
    }
}

public sealed class CancelOrderRequestValidator : AbstractValidator<CancelOrderRequest>
{
    public CancelOrderRequestValidator()
    {
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}

public sealed class MatchReceiptRequestValidator : AbstractValidator<MatchReceiptRequest>
{
    public MatchReceiptRequestValidator()
    {
        RuleFor(x => x.LineId).NotEmpty();
        RuleFor(x => x.MovementId).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public sealed class PurchaseOrderQueryValidator : AbstractValidator<PurchaseOrderQuery>
{
    private static readonly string[] Statuses =
        ["Draft", "Sent", "PartiallyReceived", "Received", "Closed", "Cancelled"];

    public PurchaseOrderQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
        RuleFor(x => x.Status).Must(s => s is null || Statuses.Contains(s))
            .WithMessage("Status must be Draft, Sent, PartiallyReceived, Received, Closed, or Cancelled.");
    }
}
