// Batch86: integration shape validation (ownership/state rules live in services).

using FluentValidation;

namespace DentalLab.Api.Integration;

public sealed class RegisterConnectorRequestValidator : AbstractValidator<RegisterConnectorRequest>
{
    public RegisterConnectorRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Vendor).MaximumLength(200);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Kind).NotEmpty().MaximumLength(32);
        RuleFor(x => x.ConfigJson).MaximumLength(2000);
        RuleFor(x => x.AuthMethod).MaximumLength(32);
        RuleFor(x => x.CredentialRef).MaximumLength(200);
    }
}

public sealed class UpdateConnectorRequestValidator : AbstractValidator<UpdateConnectorRequest>
{
    public UpdateConnectorRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Vendor).MaximumLength(200);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(32);
        RuleFor(x => x.ConfigJson).MaximumLength(2000);
        RuleFor(x => x.AuthMethod).NotEmpty().MaximumLength(32);
        RuleFor(x => x.CredentialRef).MaximumLength(200);
    }
}

public sealed class SetConnectorStatusRequestValidator : AbstractValidator<SetConnectorStatusRequest>
{
    public SetConnectorStatusRequestValidator() { }
}

public sealed class SubmitJobRequestValidator : AbstractValidator<SubmitJobRequest>
{
    public SubmitJobRequestValidator()
    {
        RuleFor(x => x.ConnectorId).NotEmpty();
        RuleFor(x => x.Operation).NotEmpty().MaximumLength(32);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MinimumLength(1).MaximumLength(100);
    }
}

public sealed class CreateExportPackageRequestValidator : AbstractValidator<CreateExportPackageRequest>
{
    public CreateExportPackageRequestValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
        RuleFor(x => x.HandoffId).NotEmpty();
        RuleFor(x => x.ConnectorId).NotEmpty();
    }
}

public sealed class ValidateImportRequestValidator : AbstractValidator<ValidateImportRequest>
{
    public ValidateImportRequestValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
        RuleFor(x => x.AssetId).NotEmpty();
    }
}
