// Module 02: Case Collaboration Center domain.
// Case-scoped conversations with an immutable audience boundary:
// INTERNAL laboratory-only discussions and CLINIC_VISIBLE conversations.
// Attachments reference immutable DigitalAsset rows (never copy bytes or
// create a second file store). Every org-bound root carries OrgId for the
// fail-closed tenant filters in OperationsDbContext.

namespace DentalLab.Domain.Collaboration;

public static class ConversationVisibilities
{
    public const string Internal = "Internal";
    public const string ClinicVisible = "ClinicVisible";
    public static readonly string[] All = [Internal, ClinicVisible];
    public static bool IsKnown(string? value) => value is Internal or ClinicVisible;
    public static bool IsInternal(string? value) => string.Equals(value, Internal, StringComparison.Ordinal);
    public static bool IsClinicVisible(string? value) => string.Equals(value, ClinicVisible, StringComparison.Ordinal);
}

public static class ConversationStatuses
{
    public const string Open = "Open";
    public const string Archived = "Archived";
    public static readonly string[] All = [Open, Archived];
    public static bool IsKnown(string? value) => value is Open or Archived;
}

public static class ConversationCategories
{
    public const string General = "General";
    public const string PrescriptionClarification = "PrescriptionClarification";
    public const string Production = "Production";
    public const string DesignFeedback = "DesignFeedback";
    public const string Quality = "Quality";
    public const string Delivery = "Delivery";
    public static readonly string[] All =
    [
        General, PrescriptionClarification, Production, DesignFeedback, Quality, Delivery
    ];
    public static bool IsKnown(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}

public static class ConversationSides
{
    public const string Lab = "Lab";
    public const string Clinic = "Clinic";
    public static bool IsKnown(string? value) => value is Lab or Clinic;
}

public static class ConversationParticipantRoles
{
    public const string Owner = "Owner";
    public const string Member = "Member";
}

public static class ConversationParticipantStatuses
{
    public const string Active = "Active";
    public const string Removed = "Removed";
}

public static class CaseMessageStatuses
{
    public const string Published = "Published";
    public const string Withdrawn = "Withdrawn";
}

public static class CaseMessageContentTypes
{
    public const string Text = "text";
}

public static class CollaborationLimits
{
    public const int MaxTitleLength = 200;
    public const int MinTitleLength = 3;
    public const int MaxMessageLength = 4000;
    public const int MaxClientMessageIdLength = 64;
    public const int MaxAttachmentsPerMessage = 5;
    public const int MaxMentionsPerMessage = 10;
    public const int MaxParticipantsPerConversation = 100;
    public const int MaxPageSize = 100;
    public const int DefaultPageSize = 50;
    /// <summary>Authors may edit a published message within this window.
    /// Withdrawing remains available to the author permanently.</summary>
    public static readonly TimeSpan EditWindow = TimeSpan.FromMinutes(15);
}

/// <summary>
/// A case-scoped discussion. VisibilityScope is immutable after creation: an
/// internal conversation can never be flipped to clinic-visible. To publish
/// something to the clinic, staff start a separate clinic-visible conversation.
/// </summary>
public sealed class CaseConversation
{
    public Guid ConversationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    /// <summary>Snapshot of the case's clinic at creation (denormalized for
    /// notification recipient resolution; never trusted without the case row).</summary>
    public Guid ClinicId { get; set; }
    public string Category { get; set; } = ConversationCategories.General;
    public string Title { get; set; } = string.Empty;
    public string VisibilityScope { get; set; } = ConversationVisibilities.Internal;
    public string Status { get; set; } = ConversationStatuses.Open;
    public Guid CreatedByMembershipId { get; set; }
    public string CreatedBySide { get; set; } = ConversationSides.Lab;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset? LastMessageAtUtc { get; set; }
    public DateTimeOffset? ArchivedAtUtc { get; set; }
    public Guid? ArchivedByMembershipId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>
/// Explicit conversation participation + per-member read cursor and mute flag.
/// Internal access requires an Active participant row. Clinic-visible access is
/// case/clinic governed; a participant row is auto-created on read/send so
/// cursors and mute are per membership.
/// </summary>
public sealed class CaseConversationParticipant
{
    public Guid ConversationId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid OrgId { get; set; }
    public Guid UserId { get; set; }
    public string Side { get; set; } = ConversationSides.Lab;
    public string Role { get; set; } = ConversationParticipantRoles.Member;
    public string Status { get; set; } = ConversationParticipantStatuses.Active;
    public bool Muted { get; set; }
    public long LastReadSequence { get; set; }
    public DateTimeOffset? LastReadAtUtc { get; set; }
    public DateTimeOffset JoinedAtUtc { get; set; }
    public DateTimeOffset? RemovedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>
/// An immutable-audience message inside a conversation. VisibilityScope is a
/// copy of the conversation visibility and is never updated; Body is cleared
/// from API projections on withdrawal while the stored row + revisions remain
/// for authorized audit history.
/// </summary>
public sealed class CaseMessage
{
    public Guid MessageId { get; set; }
    public Guid ConversationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    /// <summary>Monotonic DB-sequence order (collab.MessageSequence).</summary>
    public long Sequence { get; set; }
    public Guid AuthorMembershipId { get; set; }
    public Guid AuthorUserId { get; set; }
    public string AuthorSide { get; set; } = ConversationSides.Lab;
    public Guid? ParentMessageId { get; set; }
    public string Body { get; set; } = string.Empty;
    public string ContentType { get; set; } = CaseMessageContentTypes.Text;
    /// <summary>Immutable copy of the conversation's visibility boundary.</summary>
    public string VisibilityScope { get; set; } = ConversationVisibilities.Internal;
    public string Status { get; set; } = CaseMessageStatuses.Published;
    /// <summary>Optional client-generated idempotency key, unique per
    /// (conversation, author, key) when present.</summary>
    public string? ClientMessageId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? EditedAtUtc { get; set; }
    public DateTimeOffset? WithdrawnAtUtc { get; set; }
    public Guid? WithdrawnByMembershipId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Prior body of an edited message (append-only history).</summary>
public sealed class CaseMessageRevision
{
    public Guid RevisionId { get; set; }
    public Guid MessageId { get; set; }
    public Guid OrgId { get; set; }
    public int RevisionNumber { get; set; }
    public string PreviousBody { get; set; } = string.Empty;
    public Guid EditorMembershipId { get; set; }
    public DateTimeOffset EditedAtUtc { get; set; }
}

/// <summary>
/// Explicit link between a message and an existing DigitalAsset. File bytes
/// live in the existing IFileStore; download revalidates conversation access
/// and asset existence/visibility on every request.
/// </summary>
public sealed class CaseMessageAttachment
{
    public Guid AttachmentId { get; set; }
    public Guid MessageId { get; set; }
    public Guid ConversationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid AssetId { get; set; }
    public int AssetVersion { get; set; } = 1;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

/// <summary>Resolved, authorized mention reference attached to a message.</summary>
public sealed class CaseMessageMention
{
    public Guid MentionId { get; set; }
    public Guid MessageId { get; set; }
    public Guid ConversationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MentionedMembershipId { get; set; }
    public Guid MentionedUserId { get; set; }
    public string MentionedSide { get; set; } = ConversationSides.Lab;
    public DateTimeOffset CreatedAtUtc { get; set; }
}
