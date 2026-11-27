// Batch87: quality shape validation (ownership/state rules live in services).

using FluentValidation;

namespace DentalLab.Api.Quality;

public sealed class CreateTemplateRequestValidator : AbstractValidator<CreateTemplateRequest>
{
    public CreateTemplateRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Category).MaximumLength(64);
        RuleFor(x => x.Stage).MaximumLength(64);
    }
}

public sealed class AddTemplateRevisionRequestValidator : AbstractValidator<AddTemplateRevisionRequest>
{
    public AddTemplateRevisionRequestValidator()
    {
        RuleFor(x => x.Title).MaximumLength(200);
        RuleFor(x => x.ItemsJson).NotEmpty().MaximumLength(8000);
    }
}

public sealed class SupersedeTemplateRequestValidator : AbstractValidator<SupersedeTemplateRequest>
{
    public SupersedeTemplateRequestValidator()
    {
        RuleFor(x => x.SupersedingTemplateId).NotEmpty();
    }
}

public sealed class CreateNonconformanceRequestValidator : AbstractValidator<CreateNonconformanceRequest>
{
    public CreateNonconformanceRequestValidator()
    {
        RuleFor(x => x.InspectionId).NotEmpty();
        RuleFor(x => x.Category).MaximumLength(64);
        RuleFor(x => x.Title).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MinimumLength(1).MaximumLength(2000);
        RuleFor(x => x.OpKey).MaximumLength(100);
    }
}

public sealed class TransitionNonconformanceRequestValidator : AbstractValidator<TransitionNonconformanceRequest>
{
    public TransitionNonconformanceRequestValidator()
    {
        RuleFor(x => x.ToStatus).NotEmpty().MaximumLength(32);
        RuleFor(x => x.ResolutionNote).MaximumLength(1000);
    }
}

public sealed class LinkReworkRequestValidator : AbstractValidator<LinkReworkRequest>
{
    public LinkReworkRequestValidator()
    {
        RuleFor(x => x.ReworkTaskId).NotEmpty();
    }
}

public sealed class StartInvestigationRequestValidator : AbstractValidator<StartInvestigationRequest>
{
    public StartInvestigationRequestValidator() { }
}

public sealed class UpdateInvestigationRequestValidator : AbstractValidator<UpdateInvestigationRequest>
{
    public UpdateInvestigationRequestValidator()
    {
        RuleFor(x => x.Findings).MaximumLength(2000);
        RuleFor(x => x.Cause).MaximumLength(1000);
        RuleFor(x => x.CauseStatus).MaximumLength(16);
    }
}

public sealed class CreateCorrectiveActionRequestValidator : AbstractValidator<CreateCorrectiveActionRequest>
{
    public CreateCorrectiveActionRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MinimumLength(2).MaximumLength(200);
    }
}

public sealed class CompleteActionRequestValidator : AbstractValidator<CompleteActionRequest>
{
    public CompleteActionRequestValidator()
    {
        RuleFor(x => x.Note).NotEmpty().MinimumLength(3).MaximumLength(1000);
    }
}

public sealed class VerifyActionRequestValidator : AbstractValidator<VerifyActionRequest>
{
    public VerifyActionRequestValidator()
    {
        RuleFor(x => x.Result).NotEmpty().MinimumLength(3).MaximumLength(1000);
    }
}

public sealed class SubmitCapaEffectivenessRequestValidator : AbstractValidator<SubmitCapaEffectivenessRequest>
{
    public SubmitCapaEffectivenessRequestValidator()
    {
        RuleFor(x => x.Method).NotEmpty().MinimumLength(3).MaximumLength(1000);
        RuleFor(x => x.Note).NotEmpty().MinimumLength(3).MaximumLength(2000);
        RuleFor(x => x.Result).NotEmpty().MaximumLength(24);
        RuleFor(x => x.WindowEnd).GreaterThanOrEqualTo(x => x.WindowStart);
    }
}

public sealed class CreateHoldRequestValidator : AbstractValidator<CreateHoldRequest>
{
    public CreateHoldRequestValidator()
    {
        RuleFor(x => x.ScopeKind).NotEmpty().MaximumLength(16);
        RuleFor(x => x.ScopeId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
    }
}

public sealed class ReleaseHoldRequestValidator : AbstractValidator<ReleaseHoldRequest>
{
    public ReleaseHoldRequestValidator()
    {
        RuleFor(x => x.ReleaseNote).NotEmpty().MinimumLength(3).MaximumLength(1000);
    }
}
