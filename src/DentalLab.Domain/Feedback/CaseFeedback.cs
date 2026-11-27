// G40 (fazes 391-400): post-delivery feedback with recovery follow-up.
// Append-only: scores come only from real submissions, never synthesis.
// A score of 2 or less surfaces in the exception worklists (G05) for human
// follow-up; the follow-up itself stays a human decision, not an auto-task.

namespace DentalLab.Domain.Feedback;

public sealed class CaseFeedback
{
    public Guid FeedbackId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid? ShipmentId { get; set; }
    /// <summary>1-5 satisfaction score, recorded as given.</summary>
    public int Score { get; set; }
    public string? Comment { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
