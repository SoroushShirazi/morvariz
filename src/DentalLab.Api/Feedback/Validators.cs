// G40: feedback request validator (mirrors FeedbackService guards).

using DentalLab.Api.Feedback;
using FluentValidation;

namespace DentalLab.Api.Feedback;

public sealed class SubmitFeedbackRequestValidator : AbstractValidator<SubmitFeedbackRequest>
{
    public SubmitFeedbackRequestValidator()
    {
        RuleFor(x => x.Score).InclusiveBetween(1, 5);
        RuleFor(x => x.Comment).MaximumLength(1000);
    }
}
