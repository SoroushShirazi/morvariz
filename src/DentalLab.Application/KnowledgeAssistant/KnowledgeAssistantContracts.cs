// MP27: typed contracts for the knowledge assistant. Every result states its
// method and trust state; no contract exposes file bytes, raw SQL or a
// provider response. Citations carry stable identifiers that resolve through
// the authorized source service on every request.

namespace DentalLab.Application.KnowledgeAssistant;

public static class KnowledgeSourceKind
{
    public const string Document = "document";
    public const string ControlledDocument = "controlled-document";
    public const string All = "all";
}

public static class KnowledgeAnswerStatus
{
    public const string Grounded = "grounded";
    public const string Partial = "partial";
    public const string UnverifiedOnly = "unverified-only";
    public const string Insufficient = "insufficient";
    public const string ContentPermissionRequired = "content-permission-required";

    public static readonly string[] All =
    [
        Grounded, Partial, UnverifiedOnly, Insufficient, ContentPermissionRequired
    ];
}

public static class KnowledgeLimitation
{
    public const string KeywordOnly = "keyword-search-only";
    public const string NoSemantic = "no-semantic-search";
    public const string NoGenerative = "no-generative-model";
    public const string NoClaimEntailment = "no-claim-entailment";
    public const string SnippetsNeedDownload = "snippets-require-download-permission";
    public const string NoPageMetadata = "no-page-metadata";
    public const string PartialExtraction = "partial-extraction";
    public const string UnverifiedSource = "unverified-source";
    public const string SupersededSource = "superseded-source";
    public const string TechDocManufacturerFilter = "controlled-documents-ignore-manufacturer-filter";
    public const string ResultCap = "result-cap-applied";
    public const string HistoricalSource = "historical-source-not-current-guidance";
    public const string SearchFailed = "search-failed";
}

public sealed record KnowledgeSearchRequest(
    string Query,
    string? SourceKind,
    bool VerifiedOnly,
    Guid? ManufacturerId,
    Guid? ProductId);

public sealed record KnowledgeAssistantCapability(
    string Engine,
    string Method,
    bool GenerativeModel,
    bool NetworkAccess,
    bool SemanticSearch,
    IReadOnlyList<string> Limitations);

public sealed record KnowledgeAskRequest(
    string Query,
    string? SourceKind,
    bool VerifiedOnly,
    Guid? ManufacturerId,
    Guid? ProductId);

public sealed record KnowledgeSearchHit(
    string SourceKind,
    string SourceId,
    string Title,
    string? ManufacturerName,
    string? ProductName,
    string? DocumentNumber,
    string? DeclaredRevision,
    string? ProcessingState,
    string VerificationState,
    bool Verified,
    bool Superseded,
    string? SectionTitle,
    int? PageNumber,
    string? MatchKind,
    string? Excerpt,
    string CitationId,
    string Route,
    DateTimeOffset? SourceDate,
    IReadOnlyList<string> Warnings);

public sealed record KnowledgeSearchResponse(
    IReadOnlyList<KnowledgeSearchHit> Hits,
    int Total,
    string Method,
    IReadOnlyList<string> Limitations);

public sealed record KnowledgeEvidence(
    string CitationId,
    string SourceKind,
    string SourceId,
    string Title,
    string? ManufacturerName,
    string? ProductName,
    string? DocumentNumber,
    string? DeclaredRevision,
    string? ProcessingState,
    string VerificationState,
    bool Verified,
    bool Superseded,
    string? SectionTitle,
    int? PageNumber,
    string? ChunkKind,
    string Excerpt,
    string Route,
    DateTimeOffset? SourceDate,
    IReadOnlyList<string> Warnings);

public sealed record KnowledgeConflict(
    string Kind,
    string Explanation,
    IReadOnlyList<string> CitationIds);

public sealed record KnowledgeRelatedSource(
    string SourceKind,
    string SourceId,
    string Title,
    string Relation,
    string? DeclaredRevision,
    bool Verified,
    bool Superseded,
    string Route);

public sealed record KnowledgeAnswer(
    string Status,
    string Query,
    IReadOnlyList<KnowledgeEvidence> Evidence,
    IReadOnlyList<KnowledgeConflict> Conflicts,
    IReadOnlyList<KnowledgeRelatedSource> Related,
    IReadOnlyList<string> Limitations,
    string Method,
    bool Generative,
    int EvidenceCap,
    DateTimeOffset GeneratedAtUtc);

public sealed record KnowledgeCitation(
    string CitationId,
    bool Available,
    string? UnavailableReason,
    KnowledgeEvidence? Evidence);

public sealed record KnowledgeCompareRequest(Guid LeftDocumentId, Guid RightDocumentId);

public sealed record KnowledgeFeedbackInput(
    string Query,
    string AnswerStatus,
    string Category,
    string? Comment,
    IReadOnlyList<string> CitationIds);

public sealed record KnowledgeFeedbackView(
    Guid FeedbackId,
    string Category,
    DateTimeOffset CreatedAtUtc);
