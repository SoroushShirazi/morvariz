// Batch88: enterprise shape validation (ownership/state rules live in services).

using FluentValidation;

namespace DentalLab.Api.Enterprise;

public sealed class CreateWorkcellRequestValidator : AbstractValidator<CreateWorkcellRequest>
{
    public CreateWorkcellRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Code).MaximumLength(32);
        RuleFor(x => x.Category).MaximumLength(64);
    }
}

public sealed class SetWorkcellStatusRequestValidator : AbstractValidator<SetWorkcellStatusRequest>
{
    public SetWorkcellStatusRequestValidator() { }
}

public sealed class LinkWorkcellEquipmentRequestValidator : AbstractValidator<LinkWorkcellEquipmentRequest>
{
    public LinkWorkcellEquipmentRequestValidator()
    {
        RuleFor(x => x.EquipmentId).NotEmpty();
    }
}

public sealed class AssignCaseBranchRequestValidator : AbstractValidator<AssignCaseBranchRequest>
{
    public AssignCaseBranchRequestValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
    }
}

public sealed class CreateLocationFullRequestValidator : AbstractValidator<CreateLocationFullRequest>
{
    public CreateLocationFullRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.Code).MaximumLength(32);
    }
}

public sealed class SetLocationBranchRequestValidator : AbstractValidator<SetLocationBranchRequest>
{
    public SetLocationBranchRequestValidator() { }
}

public sealed class CreateAgreementRequestValidator : AbstractValidator<CreateAgreementRequest>
{
    public CreateAgreementRequestValidator()
    {
        RuleFor(x => x.Reference).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class SetAgreementActiveRequestValidator : AbstractValidator<SetAgreementActiveRequest>
{
    public SetAgreementActiveRequestValidator() { }
}

// Feature 43: transfer acceptance decisions.
public sealed class TransferDecisionRequestValidator : AbstractValidator<TransferDecisionRequest>
{
    public TransferDecisionRequestValidator() =>
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
}
