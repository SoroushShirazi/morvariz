// Batch89: customer shape validation (ownership/state rules live in services).

using FluentValidation;

namespace DentalLab.Api.Endpoints;

public sealed class CreateContactRequestValidator : AbstractValidator<CreateContactRequest>
{
    public CreateContactRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Email).MaximumLength(320);
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed class SetContactActiveRequestValidator : AbstractValidator<SetContactActiveRequest>
{
    public SetContactActiveRequestValidator() { }
}

public sealed class CreateClinicNoteRequestValidator : AbstractValidator<CreateClinicNoteRequest>
{
    public CreateClinicNoteRequestValidator()
    {
        RuleFor(x => x.Category).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Body).NotEmpty().MinimumLength(3).MaximumLength(2000);
    }
}

public sealed class UpdateCustomerAccountRequestValidator : AbstractValidator<UpdateCustomerAccountRequest>
{
    public UpdateCustomerAccountRequestValidator()
    {
        RuleFor(x => x.CustomerCode).MaximumLength(40);
        RuleFor(x => x.AccountType).MaximumLength(24);
    }
}

public sealed class AssignCustomerAccountOwnerRequestValidator : AbstractValidator<AssignCustomerAccountOwnerRequest>
{
    public AssignCustomerAccountOwnerRequestValidator()
    {
        RuleFor(x => x.OwnerMembershipId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(500);
    }
}

public sealed class SetCustomerAccountVerificationRequestValidator : AbstractValidator<SetCustomerAccountVerificationRequest>
{
    public SetCustomerAccountVerificationRequestValidator()
    {
        RuleFor(x => x.State).NotEmpty().MaximumLength(24);
        RuleFor(x => x.Note).NotEmpty().MinimumLength(3).MaximumLength(500);
    }
}

public sealed class TransitionCustomerAccountRequestValidator : AbstractValidator<TransitionCustomerAccountRequest>
{
    public TransitionCustomerAccountRequestValidator()
    {
        RuleFor(x => x.ToStatus).NotEmpty().MaximumLength(24);
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}
