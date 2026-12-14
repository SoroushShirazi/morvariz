// G09-S3 revision requests (REQ-DSN-03 companion): version-anchored review
// text with an explicit lifecycle. Open → Resolved | Open → Rejected, terminal
// (no reopen — history stays unambiguous). Rows are never edited or deleted;
// resolution records who/when/why. A new file version never auto-closes a
// request (no invented automation). Tenant == OrgId; links are Guid references
// re-checked by the service (ADR-0008).

namespace DentalLab.Domain.Cases;

public static class RevisionRequestStatuses
{
    public const string Open = "Open";
    public const string Resolved = "Resolved";
    public const string Rejected = "Rejected";
}

public sealed class DesignRevisionRequest
{
    public Guid RequestId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid AssetId { get; set; }
    /// <summary>Exact asset version bound at request time (snapshot).</summary>
    public int AssetVersion { get; set; }
    /// <summary>Review text, 1-2000 chars.</summary>
    public string Body { get; set; } = string.Empty;
    /// <summary>MP13: optional canonical FDI tooth this observation is about.
    /// Validated against ToothNumbering; null means asset/revision-level only.</summary>
    public string? Tooth { get; set; }
    /// <summary>Open, Resolved, or Rejected. Validated at the service boundary.</summary>
    public string Status { get; set; } = RevisionRequestStatuses.Open;
    /// <summary>Resolution rationale, 3-1000 chars when closing.</summary>
    public string? ResolutionNote { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public Guid? ResolvedByMembershipId { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
