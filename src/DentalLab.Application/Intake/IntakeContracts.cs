// MP22: typed intake read models. Findings are derived and explainable; only
// candidate review decisions, document processing state and clarifications are
// persisted. The Case remains the authoritative submission.

using DentalLab.Application.Cases;
using DentalLab.Application.Files;

namespace DentalLab.Application.Intake;

public sealed record IntakeFinding(
    string Code,
    string Severity,
    string FieldKey,
    string? Detail,
    bool NeedsReview);

public sealed record IntakeCandidateView(
    Guid CandidateId,
    string FieldKey,
    string SourceType,
    Guid? SourceAssetId,
    string? SourceFileName,
    string? SourceText,
    string? OriginalValue,
    string? NormalizedValue,
    string? ProposedValue,
    string Status,
    string? ReviewNote,
    DateTimeOffset? ReviewedAtUtc);

public sealed record IntakeDocumentView(
    Guid DocumentId,
    Guid AssetId,
    string FileName,
    string ContentType,
    long SizeBytes,
    string ProcessingStatus,
    string ExtractionMethod,
    DateTimeOffset? ProcessedAtUtc);

public sealed record IntakeClarificationView(
    Guid ClarificationId,
    string FieldKeys,
    string Question,
    string Status,
    string? Response,
    DateTimeOffset AskedAtUtc,
    DateTimeOffset? AnsweredAtUtc,
    DateTimeOffset? ResolvedAtUtc);

public sealed record IntakeDuplicateView(
    Guid CaseId,
    string CaseNumber,
    string Status,
    DateTimeOffset CreatedAtUtc);

public sealed record IntakePermissions(
    bool CanReview,
    bool CanAccept,
    bool CanClarify,
    bool CanViewAssets,
    bool CanDownloadAssets = false);

public sealed record IntakeDetail(
    CaseDetails Case,
    IReadOnlyList<CaseLineDetails> Lines,
    IReadOnlyList<CaseAssetDetails> Assets,
    IReadOnlyList<IntakeDocumentView> Documents,
    IReadOnlyList<IntakeCandidateView> Candidates,
    IReadOnlyList<IntakeFinding> Findings,
    IReadOnlyList<IntakeClarificationView> Clarifications,
    IReadOnlyList<IntakeDuplicateView> Duplicates,
    string ReviewStatus,
    DateTimeOffset? LastProcessedAtUtc,
    IntakePermissions Permissions);

public sealed record IntakeQueueItem(
    Guid CaseId,
    string CaseNumber,
    string ClinicName,
    string PatientRef,
    string Status,
    string Priority,
    DateOnly? DueDate,
    DateTimeOffset SubmittedAtUtc,
    int LineCount,
    int DocumentCount,
    int CandidateCount,
    int ConflictCount,
    int OpenClarifications,
    string ReviewStatus);

public sealed record IntakeQueuePage(
    IReadOnlyList<IntakeQueueItem> Items, int Total, int Page, int PageSize, int Max = 100);

public sealed record IntakeAnalyzeRequest(bool Reprocess = false);

public sealed record IntakeCandidateDecision(string Action, string? Value, string? Note);

public sealed record IntakeApplyRequest(
    string? PatientRef,
    string? Priority,
    DateOnly? DueDate,
    string? Notes,
    IReadOnlyList<CaseLineInput>? Lines,
    bool ClearDueDate = false,
    string? Reason = null);

public sealed record IntakeClarifyRequest(string Question, string? FieldKeys);

public sealed record IntakeClarifyResponseRequest(string Response);

public sealed record PortalIntakeView(
    Guid CaseId,
    string CaseNumber,
    string CaseStatus,
    string ReviewStatus,
    IReadOnlyList<IntakeClarificationView> Clarifications);
