// Batch91: workforce shape validation (ownership/state rules live in services).

using FluentValidation;

namespace DentalLab.Api.Endpoints;

public sealed class DeclareSkillRequestValidator : AbstractValidator<DeclareSkillRequest>
{
    public DeclareSkillRequestValidator()
    {
        RuleFor(x => x.MembershipId).NotEmpty();
        RuleFor(x => x.SkillId).NotEmpty();
        RuleFor(x => x.Detail).MaximumLength(1000);
    }
}

public sealed class CreateCourseRequestValidator : AbstractValidator<CreateCourseRequest>
{
    public CreateCourseRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MinimumLength(3).MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
    }
}

public sealed class AddCourseRevisionRequestValidator : AbstractValidator<AddCourseRevisionRequest>
{
    public AddCourseRevisionRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MinimumLength(3).MaximumLength(200);
        RuleFor(x => x.Body).MaximumLength(8000);
    }
}

public sealed class SetCourseStatusRequestValidator : AbstractValidator<SetCourseStatusRequest>
{
    public SetCourseStatusRequestValidator()
    {
        RuleFor(x => x.Status).NotEmpty().MaximumLength(16);
    }
}

public sealed class EnrollRequestValidator : AbstractValidator<EnrollRequest>
{
    public EnrollRequestValidator()
    {
        RuleFor(x => x.MembershipId).NotEmpty();
    }
}

public sealed class SetEnrollmentStatusRequestValidator : AbstractValidator<SetEnrollmentStatusRequest>
{
    public SetEnrollmentStatusRequestValidator()
    {
        RuleFor(x => x.Status).NotEmpty().MaximumLength(16);
    }
}

public sealed class CreateAssessmentRequestValidator : AbstractValidator<CreateAssessmentRequest>
{
    public CreateAssessmentRequestValidator()
    {
        RuleFor(x => x.MembershipId).NotEmpty();
        RuleFor(x => x.Kind).NotEmpty().MaximumLength(32);
        RuleFor(x => x.AssessorMembershipId).NotEmpty();
        RuleFor(x => x.Evidence).MaximumLength(2000);
    }
}

public sealed class DecideAssessmentRequestValidator : AbstractValidator<DecideAssessmentRequest>
{
    public DecideAssessmentRequestValidator()
    {
        RuleFor(x => x.Result).NotEmpty().MaximumLength(16);
    }
}

public sealed class AuthorizeEquipmentRequestValidator : AbstractValidator<AuthorizeEquipmentRequest>
{
    public AuthorizeEquipmentRequestValidator()
    {
        RuleFor(x => x.MembershipId).NotEmpty();
        RuleFor(x => x.EquipmentId).NotEmpty();
        RuleFor(x => x.Operation).NotEmpty().MinimumLength(3).MaximumLength(100);
        RuleFor(x => x.Scope).MaximumLength(200);
        RuleFor(x => x.Evidence).NotEmpty().MaximumLength(1000);
    }
}

public sealed class SetAuthorizationStatusRequestValidator : AbstractValidator<SetAuthorizationStatusRequest>
{
    public SetAuthorizationStatusRequestValidator()
    {
        RuleFor(x => x.Status).NotEmpty().MaximumLength(16);
    }
}

public sealed class AcknowledgeProcedureRequestValidator : AbstractValidator<AcknowledgeProcedureRequest>
{
    public AcknowledgeProcedureRequestValidator()
    {
        RuleFor(x => x.MembershipId).NotEmpty();
        RuleFor(x => x.DocId).NotEmpty();
        RuleFor(x => x.RevisionNumber).GreaterThan(0);
    }
}

public sealed class CreateRequirementRequestValidator : AbstractValidator<CreateRequirementRequest>
{
    public CreateRequirementRequestValidator()
    {
        RuleFor(x => x.Source).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
    }
}
