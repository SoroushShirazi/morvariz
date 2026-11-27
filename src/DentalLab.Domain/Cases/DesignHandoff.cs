// Batch82: durable design→production transfer record. A handoff pins one
// exact asset version for one case and optionally links the receiving
// production task. It never copies model bytes and never approves clinical
// or manufacturing suitability — it is a traceability record only.

namespace DentalLab.Domain.Cases;

public enum DesignHandoffStatus
{
    Active = 0,
    Superseded = 1,
    Cancelled = 2
}

public sealed class DesignHandoff
{
    public Guid HandoffId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid AssetId { get; set; }
    /// <summary>Exact asset version transferred (snapshot; never follows newer uploads).</summary>
    public int AssetVersion { get; set; }
    /// <summary>Receiving production task, if linked at handoff time. Same case, non-terminal.</summary>
    public Guid? TaskId { get; set; }
    /// <summary>Handoff this one supersedes, if any. Same case, must have been Active.</summary>
    public Guid? SupersedesHandoffId { get; set; }
    /// <summary>Batch84: accepted prescription revision this handoff is based on,
    /// if pinned at handoff time. Must exist for the case when provided.</summary>
    public int? SourceRevisionNumber { get; set; }
    public string? Note { get; set; }
    public DesignHandoffStatus Status { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
