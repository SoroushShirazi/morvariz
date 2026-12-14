// B68: in-app notification inbox rows. One row per (organization, recipient user,
// business event); the row carries stable references, never presentation text —
// titles/bodies render client-side from the event type in the user's locale.
// Recipient is the stable UserId (not membership): access still requires an active
// membership (re-checked on every read), so removal/revocation instantly hides the inbox.
// DedupeKey is a stable policy key ({event}:{resource}:{recipient}); the unique index
// guarantees no duplicate rows even under duplicate delivery. ADR-0008: Guid references
// re-checked by NotificationService, never cross-schema FKs.

namespace DentalLab.Domain.Notifications;

public sealed class Notification
{
    public Guid NotificationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid RecipientUserId { get; set; }
    /// <summary>Stable event type, e.g. "task-assigned". Unknown types render a generic fallback.</summary>
    public string EventType { get; set; } = string.Empty;
    /// <summary>Filterable category: case|production|quality|design|support.</summary>
    public string Category { get; set; } = string.Empty;
    /// <summary>Related record kind: case|task|ticket|review. Null when not record-scoped.</summary>
    public string? ResourceType { get; set; }
    public Guid? ResourceId { get; set; }
    /// <summary>Action-link anchor for case-scoped resources (deep link target).</summary>
    public Guid? CaseId { get; set; }
    /// <summary>Who triggered the event (roster-resolved at read time, never stored as a name).</summary>
    public Guid? ActorMembershipId { get; set; }
    /// <summary>Stable idempotency key, unique per org. Never a timestamp.</summary>
    public string DedupeKey { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? ReadAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
