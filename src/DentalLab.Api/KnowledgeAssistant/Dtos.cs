// MP27: request DTOs for the knowledge assistant. Binding is limited to these
// shapes; no client-supplied filter is translated into SQL text.

namespace DentalLab.Api.KnowledgeAssistant;

public sealed record KnowledgeQueryRequest(
    string Query,
    string? SourceKind,
    bool VerifiedOnly,
    Guid? ManufacturerId,
    Guid? ProductId);

public sealed record KnowledgeCompareRequestDto(Guid LeftDocumentId, Guid RightDocumentId);

public sealed record KnowledgeFeedbackRequestDto(
    string Query,
    string AnswerStatus,
    string Category,
    string? Comment,
    List<string>? CitationIds);
