// MP24: application contracts for document intelligence. Every derived value
// carries its source: original asset identity, run, page, method and review
// state. No contract exposes file bytes.

namespace DentalLab.Application.Documents;

public sealed record DocumentPermissions(
    bool CanReadMetadata, bool CanReadContent, bool CanDownload,
    bool CanProcess, bool CanReview, bool CanVerify);

public sealed record DocumentCaseRef(Guid CaseId, string? CaseNumber, string? Route);

public sealed record DocumentRow(
    Guid DocumentId, Guid AssetId, Guid OrgId,
    string Title, string FileName, string ContentType, long SizeBytes,
    string Family, string Subtype, string ClassificationSource,
    string SourceType, string ProcessingState, string VerificationState,
    string? DeclaredRevision, string? DocumentNumber,
    Guid? ManufacturerId, string? ManufacturerName,
    Guid? ProductId, string? ProductName,
    string? LanguageCode, string? LanguageBasis,
    int PageCount, int BlockCount, int ExtractedCharCount,
    string? ExtractionMethod, string? ProcessingVersion,
    string? FailureCategory, string? QualityStatus,
    int AssetVersion, Guid? SupersedesAssetId,
    bool IsSuperseded, Guid? SupersededByDocumentId,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? ProcessedAtUtc,
    IReadOnlyList<Guid> CaseIds);

public sealed record DocumentTextBlockView(
    Guid BlockId, int PageNumber, int Ordinal, string Kind,
    string? SectionTitle, string Text, int CharCount);

public sealed record DocumentFieldView(
    Guid CandidateId, string FieldKey, string? OriginalValue, string? NormalizedValue,
    string? SourceText, int? PageNumber, string Method, string SourceKind,
    string Status, string? ReviewNote, DateTimeOffset? ReviewedAtUtc);

public sealed record DocumentRelationshipView(
    Guid RelationshipId, string RelationshipType, string TargetKind, Guid TargetId,
    string TargetLabel, string Confidence, string Status, string? EvidenceText,
    int? EvidencePage, string? Method, bool TargetStillExists,
    Guid? ConfirmedByMembershipId, DateTimeOffset? ConfirmedAtUtc);

public sealed record DocumentRunView(
    Guid RunId, int AttemptNumber, string State, string Stage, string? Method,
    string? Engine, string? EngineVersion, string? PolicyVersion,
    DateTimeOffset StartedAtUtc, DateTimeOffset? CompletedAtUtc,
    int PageCount, int BlockCount, int CharCount, string? ResultCode,
    string? ErrorCategory, string? ErrorMessage, Guid? TriggeredByMembershipId);

public sealed record DocumentVersionView(
    Guid DocumentId, Guid AssetId, int AssetVersion, string FileName,
    long SizeBytes, string Sha256, string? DeclaredRevision, string? DocumentNumber,
    string ProcessingState, string VerificationState, bool IsCurrent,
    bool IsSuperseded, DateTimeOffset CreatedAtUtc);

public sealed record DocumentQualityView(
    string CheckKey, string Status, string? Detail);

public sealed record DocumentVerificationView(
    Guid VerificationId, string Decision, string Scope, string? Note,
    string ContentHash, string? DeclaredRevision,
    Guid ReviewerMembershipId, DateTimeOffset CreatedAtUtc);

public sealed record DocumentClassificationReviewView(
    Guid ReviewId, string? ProposedFamily, string? ProposedSubtype, string? Source,
    string Decision, string FinalFamily, string FinalSubtype, string? Note,
    Guid ReviewerMembershipId, DateTimeOffset CreatedAtUtc);

public sealed record DocumentRevisionConflict(
    string Kind, string Explanation, Guid? OtherDocumentId, string? OtherTitle);

public sealed record DocumentDetail(
    DocumentRow Document,
    string Sha256,
    string? SummaryText,
    string? SummaryMethod,
    string? FailureDetail,
    IReadOnlyList<DocumentFieldView> Fields,
    IReadOnlyList<DocumentRelationshipView> Relationships,
    IReadOnlyList<DocumentVersionView> Versions,
    IReadOnlyList<DocumentRunView> Runs,
    IReadOnlyList<DocumentQualityView> QualityChecks,
    IReadOnlyList<DocumentVerificationView> Verifications,
    IReadOnlyList<DocumentClassificationReviewView> ClassificationReviews,
    IReadOnlyList<DocumentRevisionConflict> RevisionConflicts,
    IReadOnlyList<DocumentCaseRef> CaseReferences,
    DocumentPermissions Permissions,
    string OfficialRevisionNote,
    IReadOnlyList<string> Limitations);

public sealed record DocumentSearchRow(
    DocumentRow Document, Guid? BlockId, int? PageNumber, string? SectionTitle,
    string? Snippet, string MatchKind);

public sealed record DocumentSearchPage(
    IReadOnlyList<DocumentSearchRow> Items, int Total, int Page, int PageSize,
    string Method, IReadOnlyList<string> Limitations);

public sealed record DocumentPage(IReadOnlyList<DocumentRow> Items, int Total);

public sealed record DocumentStats(
    int Total, int Unclassified, int Queued, int Processing, int Partial,
    int Failed, int Unsupported, int Completed, int AwaitingVerification,
    int HumanVerified, int Indexed, int PossibleRevisionConflicts);

public sealed record DocumentComparisonLine(
    string Side, string Text, int? PageNumber, string? SectionTitle);

public sealed record DocumentComparisonResult(
    bool Supported, string Method, string? Limitation,
    Guid LeftDocumentId, Guid RightDocumentId,
    IReadOnlyList<DocumentComparisonLine> Added,
    IReadOnlyList<DocumentComparisonLine> Removed,
    IReadOnlyList<DocumentComparisonLine> Unchanged,
    int LeftPageCount, int RightPageCount,
    IReadOnlyList<DocumentFieldDiff> FieldDiffs,
    bool Persisted);

public sealed record DocumentFieldDiff(string Field, string? Left, string? Right);

public sealed record DocumentUploadResult(DocumentRow Document, Guid AssetId, bool ProcessingQueued);

public sealed record DocumentReviewRequest(string Decision, string? CorrectedValue, string? Note);
public sealed record DocumentClassifyRequest(string Family, string Subtype, string? Note);
public sealed record DocumentVerifyRequest(string Decision, string? Note, string? Scope);
public sealed record DocumentRelationshipReviewRequest(string Decision, string? Note);

public sealed record DocumentQuery(
    Guid OrgId, string? Q, string? Family, string? ProcessingState,
    string? VerificationState, string? SourceType, Guid? CaseId,
    Guid? ManufacturerId, Guid? ProductId, string? ContentType,
    DateTimeOffset? FromUtc, DateTimeOffset? ToUtc, string Sort, bool Desc,
    int Page, int PageSize);

public sealed record DocumentSearchQuery(
    Guid OrgId, string Query, string? Family, string? ProcessingState,
    string? VerificationState, Guid? CaseId, Guid? ManufacturerId,
    Guid? ProductId, int Page, int PageSize, bool IncludeContent);

public sealed record DocumentSearchHitRow(
    Guid DocumentId, Guid? BlockId, int? PageNumber, string? SectionTitle,
    string? Snippet, string MatchKind, int Rank);

public sealed record DocumentStatsSnapshot(
    int Total, int Unclassified, int Queued, int Processing, int Partial,
    int Failed, int Unsupported, int Completed, int AwaitingVerification,
    int HumanVerified, int Indexed);

public sealed record DocumentExplicitTargets(
    IReadOnlyList<Guid> CaseIds, Guid? KnowledgeDocId,
    IReadOnlyList<(string TargetKind, Guid TargetId, string Label)> KnowledgeLinks);

public sealed record DocumentTextResult(
    Guid DocumentId, Guid RunId, string? Method, int PageCount,
    IReadOnlyList<DocumentTextBlockView> Blocks, bool Truncated,
    IReadOnlyList<string> Limitations);
