// Batch94: analytics shape validation (ownership/state rules live in services).

using FluentValidation;

namespace DentalLab.Api.Endpoints;

public sealed class CreateReportRequestValidator : AbstractValidator<CreateReportRequest>
{
    public CreateReportRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.ReportType).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Dimension).MaximumLength(32);
        RuleFor(x => x.FiltersJson).MaximumLength(2000);
    }
}
