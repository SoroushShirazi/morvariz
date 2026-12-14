// Feature 41: customer-success domain rules. Pure, deterministic, unit-testable.
// Segments are rule-based and mutually exclusive (priority order below);
// every label is explainable and never inferred from a single weak signal.

namespace DentalLab.Domain.Analytics;

public static class CustomerSuccessRules
{
    public const int ActiveWindowDays = 90;      // retention observation window
    public const int AtRiskGapDays = 90;         // inactivity threshold
    public const int LowFeedbackMaxScore = 2;    // matches G40 recovery rule
    public const int RegularMinOrders = 2;
    public const int HighlyActiveMinOrders = 8;

    /// <summary>Priority order matters: the FIRST matching rule wins.
    /// With the 90-day window, a zero-submission window implies the last
    /// submission is older than the threshold (or no history exists).</summary>
    public static readonly IReadOnlyList<CustomerSegmentDefinition> SegmentOrder =
    [
        new("insufficient-data", 0, "No submitted history at all (or facts are incomplete)."),
        new("new", 1, "First-ever submitted case inside the evaluation window."),
        new("at-risk", 2, "No submission in 90+ days AND (open complaint OR low recent feedback)."),
        new("reactivated", 3, "Submitted in window after a 90+ day gap since the previous submission."),
        new("highly-active", 4, "8+ submitted cases in the window."),
        new("regular", 5, "2-7 submitted cases in the window."),
        new("low-activity", 6, "Exactly 1 submitted case in the window (returning clinic)."),
        new("inactive", 7, "No submission in 90+ days; no at-risk signals."),
    ];

    public static CustomerSegmentDefinition? FindSegment(string code) =>
        SegmentOrder.FirstOrDefault(s => s.Code == code);

    /// <summary>Resolve the segment for one clinic from counted facts only
    /// (no thresholds hidden in callers). Returns the segment code.</summary>
    public static string ResolveSegment(
        int submittedInWindow,
        int submittedEver,
        int? daysSinceLastSubmission,
        bool firstEverSubmissionInWindow,
        bool openComplaint,
        bool lowRecentFeedback)
    {
        if (submittedEver == 0) return "insufficient-data";
        if (firstEverSubmissionInWindow) return "new";
        if (submittedInWindow == 0)
        {
            // 90-day window ⇒ the last submission is beyond the threshold.
            if (daysSinceLastSubmission is null) return "insufficient-data";
            return openComplaint || lowRecentFeedback ? "at-risk" : "inactive";
        }
        if (daysSinceLastSubmission is > AtRiskGapDays) return "reactivated";
        if (submittedInWindow >= HighlyActiveMinOrders) return "highly-active";
        if (submittedInWindow >= RegularMinOrders) return "regular";
        return "low-activity";
    }

    /// <summary>Deterministic follow-up ranking: higher = more actionable.
    /// Weak single signals never outrank verified service problems.</summary>
    public static int FollowUpRank(bool openComplaint, bool lowRecentFeedback,
        bool activeDelay, bool inactive) =>
        (openComplaint ? 8 : 0) + (activeDelay ? 4 : 0)
        + (lowRecentFeedback ? 2 : 0) + (inactive ? 1 : 0);
}

/// <summary>Segment rule metadata (display + description; thresholds from
/// CustomerSuccessRules).</summary>
public sealed record CustomerSegmentDefinition(string Code, int Priority, string Description);

/// <summary>Append-only segment history: one row per clinic per evaluation
/// date. Old rows are never rewritten — dashboards remain explainable.</summary>
public sealed class CustomerSegmentAssignment
{
    public Guid AssignmentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ClinicId { get; set; }
    public string Segment { get; set; } = string.Empty;
    /// <summary>Metric/segment rules version used for this evaluation.</summary>
    public int RulesVersion { get; set; }
    /// <summary>Human-readable reason flags (e.g. "open-complaint;low-feedback").</summary>
    public string ReasonFlags { get; set; } = string.Empty;
    public DateTimeOffset EvaluationDateUtc { get; set; }
    public DateTimeOffset EvaluatedAtUtc { get; set; }
}
