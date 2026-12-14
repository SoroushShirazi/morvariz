// Case notes: append-only timeline entries on a case (messages, decisions, approvals,
// technician replies, optional file references). Notes are NOT workflow transitions and
// never change case state; they are timestamped evidence with an author. No edits, no
// deletes: history stays intact. Tenant == OrgId, blind 404s.
// G10: Kind distinguishes Message/Decision/Approval; ReplyToNoteId threads a follow-up
// to an earlier entry in the same case; AttachmentAssetId references a file already
// linked to the case (Guid refs, ADR-0008 — no cross-schema FKs).

namespace DentalLab.Domain.Cases;

public sealed class CaseNote
{
    public Guid CaseNoteId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid AuthorMembershipId { get; set; }
    /// <summary>Free text, 1-2000 chars, validated at the service boundary.</summary>
    public string Body { get; set; } = string.Empty;
    /// <summary>Message (default), Decision, or Approval. Validated at the service boundary.</summary>
    public string Kind { get; set; } = "Message";
    /// <summary>Optional parent entry in the same case (one-level threading).</summary>
    public Guid? ReplyToNoteId { get; set; }
    /// <summary>Optional file already linked to the case (display reference, not a copy).</summary>
    public Guid? AttachmentAssetId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
