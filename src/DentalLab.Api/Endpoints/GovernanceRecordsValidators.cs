// Batch92: governance shape validation (ownership/state rules live in services).

using FluentValidation;

namespace DentalLab.Api.Endpoints;

public sealed class DeclareScopeRequestValidator : AbstractValidator<DeclareScopeRequest>
{
    public DeclareScopeRequestValidator()
    {
        RuleFor(x => x.OperatingJurisdictions).NotEmpty().MinimumLength(2).MaximumLength(500);
        RuleFor(x => x.DestinationJurisdictions).MaximumLength(500);
        RuleFor(x => x.ManufacturingLocation).MaximumLength(200);
        RuleFor(x => x.LegalManufacturerStatus).NotEmpty().MaximumLength(32);
        RuleFor(x => x.LegalManufacturerNote).MaximumLength(1000);
    }
}

public sealed class RecordSourceRequestValidator : AbstractValidator<RecordSourceRequest>
{
    public RecordSourceRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MinimumLength(3).MaximumLength(300);
        RuleFor(x => x.Url).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Publisher).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Jurisdiction).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.Subject).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Scope).NotEmpty().MinimumLength(3).MaximumLength(1000);
        RuleFor(x => x.Applicability).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Section).MaximumLength(500);
        RuleFor(x => x.Interpretation).MaximumLength(2000);
    }
}

public sealed class CreateRiskRequestValidator : AbstractValidator<CreateRiskRequest>
{
    public CreateRiskRequestValidator()
    {
        RuleFor(x => x.Identifier).NotEmpty().MinimumLength(2).MaximumLength(64);
        RuleFor(x => x.Title).NotEmpty().MinimumLength(3).MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MinimumLength(10).MaximumLength(2000);
        RuleFor(x => x.Category).NotEmpty().MinimumLength(2).MaximumLength(100);
    }
}

public sealed class SetRiskStatusRequestValidator : AbstractValidator<SetRiskStatusRequest>
{
    public SetRiskStatusRequestValidator()
    {
        RuleFor(x => x.Status).NotEmpty().MaximumLength(16);
        RuleFor(x => x.Mitigation).MaximumLength(2000);
        RuleFor(x => x.Residual).MaximumLength(2000);
    }
}

public sealed class CreateChangeRequestValidator : AbstractValidator<CreateChangeRequest>
{
    public CreateChangeRequestValidator()
    {
        RuleFor(x => x.Identifier).NotEmpty().MinimumLength(2).MaximumLength(64);
        RuleFor(x => x.Category).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.Description).NotEmpty().MinimumLength(10).MaximumLength(2000);
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
    }
}

public sealed class TransitionChangeRequestValidator : AbstractValidator<TransitionChangeRequest>
{
    public TransitionChangeRequestValidator()
    {
        RuleFor(x => x.Status).NotEmpty().MaximumLength(16);
        RuleFor(x => x.Decision).MaximumLength(16);
        RuleFor(x => x.Verification).MaximumLength(2000);
    }
}

public sealed class RecordControlRequestValidator : AbstractValidator<RecordControlRequest>
{
    public RecordControlRequestValidator()
    {
        RuleFor(x => x.Area).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.Objective).NotEmpty().MinimumLength(10).MaximumLength(500);
        RuleFor(x => x.Implementation).NotEmpty().MinimumLength(10).MaximumLength(2000);
        RuleFor(x => x.Evidence).MaximumLength(1000);
    }
}

public sealed class ReportIncidentRequestValidator : AbstractValidator<ReportIncidentRequest>
{
    public ReportIncidentRequestValidator()
    {
        RuleFor(x => x.Reference).NotEmpty().MinimumLength(2).MaximumLength(64);
        RuleFor(x => x.Category).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.Scope).MaximumLength(1000);
    }
}

public sealed class SetIncidentStatusRequestValidator : AbstractValidator<SetIncidentStatusRequest>
{
    public SetIncidentStatusRequestValidator()
    {
        RuleFor(x => x.Status).NotEmpty().MaximumLength(16);
        RuleFor(x => x.Resolution).MaximumLength(2000);
    }
}

public sealed class RecordPrivacyItemRequestValidator : AbstractValidator<RecordPrivacyItemRequest>
{
    public RecordPrivacyItemRequestValidator()
    {
        RuleFor(x => x.Category).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.Source).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Purpose).NotEmpty().MinimumLength(3).MaximumLength(500);
        RuleFor(x => x.Scope).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Recipients).NotEmpty().MinimumLength(2).MaximumLength(500);
        RuleFor(x => x.Location).NotEmpty().MinimumLength(2).MaximumLength(300);
    }
}

public sealed class SetRetentionPolicyRequestValidator : AbstractValidator<SetRetentionPolicyRequest>
{
    public SetRetentionPolicyRequestValidator()
    {
        RuleFor(x => x.RecordKind).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.BusinessRetention).MaximumLength(500);
    }
}

public sealed class IntakeDataRequestRequestValidator : AbstractValidator<IntakeDataRequestRequest>
{
    public IntakeDataRequestRequestValidator()
    {
        RuleFor(x => x.Category).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.Scope).NotEmpty().MinimumLength(3).MaximumLength(1000);
    }
}

public sealed class OpenReviewRequestValidator : AbstractValidator<OpenReviewRequest>
{
    public OpenReviewRequestValidator()
    {
        RuleFor(x => x.Scope).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Objective).NotEmpty().MinimumLength(10).MaximumLength(1000);
        RuleFor(x => x.ReviewerMembershipId).NotEmpty();
    }
}
