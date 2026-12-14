// MP27: shape validation. Authorization and source semantics stay in the
// application service.

using FluentValidation;

namespace DentalLab.Api.KnowledgeAssistant;

public sealed class KnowledgeQueryRequestValidator : AbstractValidator<KnowledgeQueryRequest>
{
    public KnowledgeQueryRequestValidator()
    {
        RuleFor(x => x.Query).NotEmpty().MinimumLength(2).MaximumLength(500);
        RuleFor(x => x.SourceKind)
            .Must(v => string.IsNullOrWhiteSpace(v)
                || v is "all" or "document" or "controlled-document")
            .WithMessage("Source kind must be all, document or controlled-document.");
    }
}

public sealed class KnowledgeCompareRequestDtoValidator : AbstractValidator<KnowledgeCompareRequestDto>
{
    public KnowledgeCompareRequestDtoValidator()
    {
        RuleFor(x => x.LeftDocumentId).NotEmpty();
        RuleFor(x => x.RightDocumentId).NotEmpty()
            .NotEqual(x => x.LeftDocumentId)
            .WithMessage("Choose two different documents.");
    }
}

public sealed class KnowledgeFeedbackRequestDtoValidator : AbstractValidator<KnowledgeFeedbackRequestDto>
{
    public KnowledgeFeedbackRequestDtoValidator()
    {
        RuleFor(x => x.Query).NotEmpty().MinimumLength(2).MaximumLength(500);
        RuleFor(x => x.AnswerStatus).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Comment).MaximumLength(1000);
        RuleFor(x => x.CitationIds).Must(v => v is null || v.Count <= 10)
            .WithMessage("At most 10 citation references are allowed.");
    }
}
