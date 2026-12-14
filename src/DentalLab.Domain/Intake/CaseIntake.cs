// MP22: intake review layer over the existing Case lifecycle. A submitted
// Case remains the authoritative submission container; this layer stores the
// extracted candidates, source-document processing state, review decisions and
// clarification thread without duplicating the case/prescription domain.

namespace DentalLab.Domain.Intake;

public static class IntakeReviewStatuses
{
    public const string New = "New";
    public const string NeedsReview = "NeedsReview";
    public const string Clarification = "Clarification";
    public const string Ready = "Ready";
    public const string Accepted = "Accepted";
    public const string Rejected = "Rejected";
}

public static class IntakeDocumentStatuses
{
    public const string Stored = "Stored";
    public const string TextExtracted = "TextExtracted";
    public const string PartiallyExtracted = "PartiallyExtracted";
    public const string Unsupported = "Unsupported";
    public const string Failed = "Failed";
}

public static class IntakeCandidateStatuses
{
    public const string Proposed = "Proposed";
    public const string Match = "Match";
    public const string Conflict = "Conflict";
    public const string Unmapped = "Unmapped";
    public const string Verified = "Verified";
    public const string Corrected = "Corrected";
    public const string Rejected = "Rejected";
    public const string Unknown = "Unknown";
}

public static class IntakeClarificationStatuses
{
    public const string Open = "Open";
    public const string Answered = "Answered";
    public const string Resolved = "Resolved";
}

public sealed class CaseIntakeReview
{
    public Guid CaseId { get; set; }
    public Guid OrgId { get; set; }
    public string Status { get; set; } = IntakeReviewStatuses.New;
    public DateTimeOffset? LastProcessedAtUtc { get; set; }
    public Guid? ReviewedByMembershipId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CaseIntakeDocument
{
    public Guid DocumentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid AssetId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string ProcessingStatus { get; set; } = IntakeDocumentStatuses.Stored;
    public string ExtractionMethod { get; set; } = "none";
    public string? ExtractedText { get; set; }
    public DateTimeOffset? ProcessedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CaseIntakeCandidate
{
    public Guid CandidateId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public string FieldKey { get; set; } = string.Empty;
    public string SourceType { get; set; } = "document";
    public Guid? SourceAssetId { get; set; }
    public string? SourceText { get; set; }
    public string? OriginalValue { get; set; }
    public string? NormalizedValue { get; set; }
    public string? ProposedValue { get; set; }
    public string Status { get; set; } = IntakeCandidateStatuses.Proposed;
    public Guid? ReviewedByMembershipId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewNote { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CaseIntakeClarification
{
    public Guid ClarificationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public string FieldKeys { get; set; } = string.Empty;
    public string Question { get; set; } = string.Empty;
    public string Status { get; set; } = IntakeClarificationStatuses.Open;
    public string? Response { get; set; }
    public Guid AskedByMembershipId { get; set; }
    public DateTimeOffset AskedAtUtc { get; set; }
    public Guid? AnsweredByMembershipId { get; set; }
    public DateTimeOffset? AnsweredAtUtc { get; set; }
    public Guid? ResolvedByMembershipId { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
