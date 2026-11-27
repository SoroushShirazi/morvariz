// Batch93: partner shape validation (ownership/state rules live in services).

using FluentValidation;

namespace DentalLab.Api.Endpoints;

public sealed class RegisterPartnerRequestValidator : AbstractValidator<RegisterPartnerRequest>
{
    public RegisterPartnerRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.ApplicationName).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Contact).MaximumLength(200);
        RuleFor(x => x.Documentation).MaximumLength(2000);
    }
}

public sealed class DecidePartnerRequestValidator : AbstractValidator<DecidePartnerRequest>
{
    public DecidePartnerRequestValidator()
    {
        RuleFor(x => x.Status).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

public sealed class IssueCredentialRequestValidator : AbstractValidator<IssueCredentialRequest>
{
    public IssueCredentialRequestValidator()
    {
        RuleFor(x => x.Label).NotEmpty().MinimumLength(2).MaximumLength(100);
    }
}

public sealed class RotateCredentialRequestValidator : AbstractValidator<RotateCredentialRequest>
{
    public RotateCredentialRequestValidator()
    {
        RuleFor(x => x.Label).NotEmpty().MinimumLength(2).MaximumLength(100);
    }
}

public sealed class SubscribeRequestValidator : AbstractValidator<SubscribeRequest>
{
    public SubscribeRequestValidator()
    {
        RuleFor(x => x.EventType).NotEmpty().MaximumLength(64);
        RuleFor(x => x.CallbackUrl).NotEmpty().MaximumLength(1000);
    }
}

public sealed class SetSubscriptionActiveRequestValidator : AbstractValidator<SetSubscriptionActiveRequest>
{
    public SetSubscriptionActiveRequestValidator() { }
}

public sealed class PartnerCallbackTrackingRequestValidator : AbstractValidator<PartnerCallbackTrackingRequest>
{
    public PartnerCallbackTrackingRequestValidator()
    {
        RuleFor(x => x.ShipmentNumber).NotEmpty().MinimumLength(1).MaximumLength(64);
        RuleFor(x => x.TrackingRef).NotEmpty().MinimumLength(1).MaximumLength(100);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MinimumLength(8).MaximumLength(100);
    }
}
