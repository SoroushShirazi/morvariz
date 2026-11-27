// Feature 42: commercial validation (mirrors CommercialService guards so API
// and service never disagree).

using FluentValidation;

namespace DentalLab.Api.Commercial;

public sealed class RuleRequestValidator : AbstractValidator<RuleRequest>
{
    public RuleRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Type).NotEmpty().MaximumLength(24);
        RuleFor(x => x.Scope).NotEmpty().MaximumLength(24);
        RuleFor(x => x.ValidFrom).LessThanOrEqualTo(x => x.ValidTo);
    }
}

public sealed class RuleStatusRequestValidator : AbstractValidator<RuleStatusRequest>
{
    public RuleStatusRequestValidator() =>
        RuleFor(x => x.Status).NotEmpty().MaximumLength(16);
}

public sealed class EvaluateRequestValidator : AbstractValidator<EvaluateRequest>
{
    public EvaluateRequestValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThanOrEqualTo(1);
    }
}

public sealed class SimulateRequestValidator : AbstractValidator<SimulateRequest>
{
    public SimulateRequestValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThanOrEqualTo(1);
        RuleFor(x => x.SimulatedUnitPrice).GreaterThanOrEqualTo(0).When(x => x.SimulatedUnitPrice is not null);
        RuleFor(x => x.SimulatedDiscountPercent).InclusiveBetween(0, 100).When(x => x.SimulatedDiscountPercent is not null);
    }
}

public sealed class ContractRequestValidator : AbstractValidator<ContractRequest>
{
    public ContractRequestValidator()
    {
        RuleFor(x => x.ClinicId).NotEmpty();
        RuleFor(x => x.Number).NotEmpty().MinimumLength(2).MaximumLength(60);
        RuleFor(x => x.Title).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.StartDate).LessThanOrEqualTo(x => x.EndDate);
    }
}

public sealed class ContractStatusRequestValidator : AbstractValidator<ContractStatusRequest>
{
    public ContractStatusRequestValidator() =>
        RuleFor(x => x.Status).NotEmpty().MaximumLength(16);
}

public sealed class AmendContractRequestValidator : AbstractValidator<AmendContractRequest>
{
    public AmendContractRequestValidator() =>
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(500);
}

public sealed class ContractLineRequestValidator : AbstractValidator<ContractLineRequest>
{
    public ContractLineRequestValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0).When(x => x.UnitPrice is not null);
        RuleFor(x => x.DiscountPercent).GreaterThan(0).LessThanOrEqualTo(100).When(x => x.DiscountPercent is not null);
        RuleFor(x => x).Must(x => x.UnitPrice is not null || x.DiscountPercent is not null)
            .WithMessage("A unit price and/or discount percent is required.");
        RuleFor(x => x).Must(x => x.UnitPrice is null || x.DiscountPercent is null)
            .WithMessage("Set either a custom unit price or a discount percent, not both.");
    }
}

public sealed class DiscountRequestValidator : AbstractValidator<DiscountRequest>
{
    public DiscountRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Type).NotEmpty().MaximumLength(24);
        RuleFor(x => x.Stacking).NotEmpty().MaximumLength(16);
        RuleFor(x => x.MinAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MinQuantity).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ValidFrom).LessThanOrEqualTo(x => x.ValidTo);
    }
}

public sealed class DiscountStatusRequestValidator : AbstractValidator<DiscountStatusRequest>
{
    public DiscountStatusRequestValidator() =>
        RuleFor(x => x.Status).NotEmpty().MaximumLength(16);
}

public sealed class NegotiationRequestValidator : AbstractValidator<NegotiationRequest>
{
    public NegotiationRequestValidator()
    {
        RuleFor(x => x.ClinicId).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.ValidFrom).LessThanOrEqualTo(x => x.ValidTo);
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
    }
}

public sealed class NegotiationDecisionRequestValidator : AbstractValidator<NegotiationDecisionRequest>
{
    public NegotiationDecisionRequestValidator() =>
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
}

public sealed class ChangeLineRequestValidator : AbstractValidator<ChangeLineRequest>
{
    public ChangeLineRequestValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.NewPrice).GreaterThanOrEqualTo(0);
    }
}

public sealed class ChangeRequestValidator : AbstractValidator<ChangeRequest>
{
    public ChangeRequestValidator()
    {
        RuleFor(x => x.ListId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
        RuleFor(x => x.Lines).NotEmpty();
        RuleFor(x => x.Lines).Must(l => l is null || l.All(line => line is not null))
            .WithMessage("Price-change lines cannot contain null entries.");
        RuleForEach(x => x.Lines).SetValidator(new ChangeLineRequestValidator());
    }
}

public sealed class PolicyRequestValidator : AbstractValidator<PolicyRequest>
{
    public PolicyRequestValidator()
    {
        RuleFor(x => x.Dimension).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Threshold).InclusiveBetween(0, 1000);
    }
}

public sealed class AssignmentRequestValidator : AbstractValidator<AssignmentRequest>
{
    public AssignmentRequestValidator()
    {
        RuleFor(x => x.ClinicId).NotEmpty();
        RuleFor(x => x.ListId).NotEmpty();
        RuleFor(x => x.ValidFrom).LessThanOrEqualTo(x => x.ValidTo).When(x => x.ValidTo is not null);
    }
}
