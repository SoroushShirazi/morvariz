// MP27: persisted feedback on a knowledge-assistant answer. Feedback is a
// user signal only: it never verifies a source, changes a citation, or trains
// a model. Citation ids are stored as an opaque bounded snapshot so support
// can reproduce what the user saw without duplicating document text.

namespace DentalLab.Domain.Knowledge;

public static class KnowledgeFeedbackCategory
{
    public const string Helpful = "Helpful";
    public const string NotHelpful = "NotHelpful";
    public const string MissingSource = "MissingSource";
    public const string OutdatedSource = "OutdatedSource";
    public const string IncorrectCitation = "IncorrectCitation";
    public const string PossibleConflict = "PossibleConflict";
    public const string MisleadingSummary = "MisleadingSummary";

    public static readonly string[] All =
    [
        Helpful, NotHelpful, MissingSource, OutdatedSource,
        IncorrectCitation, PossibleConflict, MisleadingSummary
    ];
}

public sealed class KnowledgeAnswerFeedback
{
    public Guid FeedbackId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    /// <summary>Bounded copy of the question the user asked (never document text).</summary>
    public string QueryText { get; set; } = string.Empty;
    /// <summary>grounded | partial | unverified-only | insufficient | content-permission-required</summary>
    public string AnswerStatus { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string? Comment { get; set; }
    /// <summary>JSON array of citation ids shown with the answer (max 10).</summary>
    public string? CitationIdsJson { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
