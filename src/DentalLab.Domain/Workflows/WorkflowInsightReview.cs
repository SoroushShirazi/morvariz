// MP23: append-only human review of a deterministic workflow insight. The
// insight itself is derived from current records; this table records only the
// reviewer's decision/note and never mutates the underlying workflow.

namespace DentalLab.Domain.Workflows;

public sealed class WorkflowInsightReview
{
    public Guid ReviewId { get; set; }
    public Guid OrgId { get; set; }
    /// <summary>Stable insight key (workflow + code + subject + observation window).</summary>
    public string InsightKey { get; set; } = string.Empty;
    public string WorkflowKey { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Note { get; set; }
    public Guid ReviewerMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
