// Batch85: knowledge shape validation (ownership/state rules live in services).

using FluentValidation;

namespace DentalLab.Api.Knowledge;

public sealed class CreateManufacturerRequestValidator : AbstractValidator<CreateManufacturerRequest>
{
    public CreateManufacturerRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.TradingName).MaximumLength(200);
        RuleFor(x => x.Country).MaximumLength(100);
        RuleFor(x => x.Website).MaximumLength(500);
        RuleFor(x => x.SupportChannel).MaximumLength(500);
        RuleFor(x => x.ExternalId).MaximumLength(100);
    }
}

public sealed class UpdateManufacturerRequestValidator : AbstractValidator<UpdateManufacturerRequest>
{
    public UpdateManufacturerRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.TradingName).MaximumLength(200);
        RuleFor(x => x.Country).MaximumLength(100);
        RuleFor(x => x.Website).MaximumLength(500);
        RuleFor(x => x.SupportChannel).MaximumLength(500);
        RuleFor(x => x.ExternalId).MaximumLength(100);
    }
}

public sealed class CreateKnowledgeProductRequestValidator : AbstractValidator<CreateKnowledgeProductRequest>
{
    public CreateKnowledgeProductRequestValidator()
    {
        RuleFor(x => x.ManufacturerId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Family).MaximumLength(200);
        RuleFor(x => x.ProductCode).MaximumLength(100);
        RuleFor(x => x.CatalogNumber).MaximumLength(100);
        RuleFor(x => x.Category).MaximumLength(64);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.DeclaredForm).MaximumLength(200);
        RuleFor(x => x.DeclaredDimensions).MaximumLength(200);
    }
}

public sealed class UpdateKnowledgeProductRequestValidator : AbstractValidator<UpdateKnowledgeProductRequest>
{
    public UpdateKnowledgeProductRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Family).MaximumLength(200);
        RuleFor(x => x.ProductCode).MaximumLength(100);
        RuleFor(x => x.CatalogNumber).MaximumLength(100);
        RuleFor(x => x.Category).MaximumLength(64);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.DeclaredForm).MaximumLength(200);
        RuleFor(x => x.DeclaredDimensions).MaximumLength(200);
    }
}

public sealed class CreateTechDocRequestValidator : AbstractValidator<CreateTechDocRequest>
{
    public CreateTechDocRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Type).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Access).NotEmpty().MaximumLength(16);
    }
}

public sealed class UpdateTechDocRequestValidator : AbstractValidator<UpdateTechDocRequest>
{
    public UpdateTechDocRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Type).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Access).NotEmpty().MaximumLength(16);
    }
}

public sealed class AddTechDocRevisionRequestValidator : AbstractValidator<AddTechDocRevisionRequest>
{
    public AddTechDocRevisionRequestValidator()
    {
        RuleFor(x => x.ExternalUrl).MaximumLength(2000);
        RuleFor(x => x.SourceType).NotEmpty().MaximumLength(32);
        RuleFor(x => x.SourceUrl).MaximumLength(2000);
        RuleFor(x => x.Language).MaximumLength(16);
        RuleFor(x => x.LicenseNote).MaximumLength(500);
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}

public sealed class SubmitTechDocRequestValidator : AbstractValidator<SubmitTechDocRequest>
{
    public SubmitTechDocRequestValidator() { }
}

public sealed class VerifyRevisionRequestValidator : AbstractValidator<VerifyRevisionRequest>
{
    public VerifyRevisionRequestValidator()
    {
        RuleFor(x => x.Decision).NotEmpty().MaximumLength(16);
    }
}

public sealed class SupersedeTechDocRequestValidator : AbstractValidator<SupersedeTechDocRequest>
{
    public SupersedeTechDocRequestValidator()
    {
        RuleFor(x => x.SupersedingDocId).NotEmpty();
    }
}

public sealed class SetTechDocStepsRequestValidator : AbstractValidator<SetTechDocStepsRequest>
{
    public SetTechDocStepsRequestValidator()
    {
        RuleFor(x => x.Steps).Cascade(CascadeMode.Stop).NotNull().Must(s => s.Count is >= 1 and <= 100)
            .WithMessage("Provide 1-100 steps.");
        RuleFor(x => x.Steps).Must(s => s is null || s.All(step => !string.IsNullOrWhiteSpace(step)))
            .WithMessage("Steps cannot contain empty entries.");
    }
}

public sealed class AddTechDocLinkRequestValidator : AbstractValidator<AddTechDocLinkRequest>
{
    public AddTechDocLinkRequestValidator()
    {
        RuleFor(x => x.TargetKind).NotEmpty().MaximumLength(32);
        RuleFor(x => x.TargetId).NotEmpty();
    }
}
