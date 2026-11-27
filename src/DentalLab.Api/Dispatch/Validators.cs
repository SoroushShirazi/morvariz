// G36: shipment request validators (mirror ShipmentService guards).

using DentalLab.Api.Dispatch;
using FluentValidation;

namespace DentalLab.Api.Dispatch;

public sealed class CreateShipmentRequestValidator : AbstractValidator<CreateShipmentRequest>
{
    public CreateShipmentRequestValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
    }
}

public sealed class HandoverRequestValidator : AbstractValidator<HandoverRequest>
{
    public HandoverRequestValidator()
    {
        RuleFor(x => x.Method).NotEmpty().Must(m =>
            m is not null && m.Trim() is "Pickup" or "HandDelivery" or "CourierManual")
            .WithMessage("Method must be Pickup, HandDelivery, or CourierManual.");
        RuleFor(x => x.TrackingRef).MaximumLength(100);
    }
}

public sealed class DeliverRequestValidator : AbstractValidator<DeliverRequest>
{
    public DeliverRequestValidator()
    {
        RuleFor(x => x.ReceiverName).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.ProofNote).MaximumLength(1000);
    }
}

public sealed class FailShipmentRequestValidator : AbstractValidator<FailShipmentRequest>
{
    public FailShipmentRequestValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
    }
}

public sealed class ReturnShipmentRequestValidator : AbstractValidator<ReturnShipmentRequest>
{
    public ReturnShipmentRequestValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
    }
}

public sealed class ShipmentQueryValidator : AbstractValidator<ShipmentQuery>
{
    private static readonly string[] Statuses =
        ["Draft", "Ready", "HandedOver", "Delivered", "Failed", "Returned"];

    public ShipmentQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
        RuleFor(x => x.Status).Must(s => s is null || Statuses.Contains(s))
            .WithMessage("Status must be Draft, Ready, HandedOver, Delivered, Failed, or Returned.");
        RuleFor(x => x.Q).MaximumLength(100);
    }
}
