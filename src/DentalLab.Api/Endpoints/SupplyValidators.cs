// Batch90: supply shape validation (ownership/state rules live in services).

using FluentValidation;

namespace DentalLab.Api.Endpoints;

public sealed class SetSupplierIdentityRequestValidator : AbstractValidator<SetSupplierIdentityRequest>
{
    public SetSupplierIdentityRequestValidator()
    {
        RuleFor(x => x.Code).MaximumLength(32);
        RuleFor(x => x.Category).MaximumLength(32);
    }
}

public sealed class DecideSupplierApprovalRequestValidator : AbstractValidator<DecideSupplierApprovalRequest>
{
    public DecideSupplierApprovalRequestValidator()
    {
        RuleFor(x => x.Decision).NotEmpty().MaximumLength(16);
        RuleFor(x => x.Evidence).MaximumLength(1000);
        RuleFor(x => x.Scope).MaximumLength(200);
    }
}

public sealed class MapSupplierProductRequestValidator : AbstractValidator<MapSupplierProductRequest>
{
    public MapSupplierProductRequestValidator()
    {
        RuleFor(x => x.SupplierCode).NotEmpty().MinimumLength(1).MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.OrderingUnit).MaximumLength(16);
    }
}

public sealed class ReceiveAndMatchRequestValidator : AbstractValidator<ReceiveAndMatchRequest>
{
    public ReceiveAndMatchRequestValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.LineId).NotEmpty();
        RuleFor(x => x.LocationId).NotEmpty();
        RuleFor(x => x.ReceivedQty).GreaterThan(0);
        RuleFor(x => x.Lot).MaximumLength(50);
        RuleFor(x => x.OpKey).MaximumLength(100);
        RuleFor(x => x.DiscrepancyKind).MaximumLength(32);
        RuleFor(x => x.DiscrepancyObserved).MaximumLength(1000);
    }
}
