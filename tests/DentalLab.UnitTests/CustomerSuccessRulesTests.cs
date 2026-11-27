// Feature 41: pure customer-success rule tests (no I/O).

using DentalLab.Domain.Analytics;

namespace DentalLab.UnitTests;

public sealed class CustomerSuccessRulesTests
{
    [Theory]
    // No history at all → insufficient data.
    [InlineData(0, 0, null, false, false, false, "insufficient-data")]
    // First-ever submission inside the window → new (even with a single order).
    [InlineData(1, 1, 5, true, false, false, "new")]
    // Inactive + open complaint → at-risk (rule label, never churn).
    [InlineData(0, 5, 120, false, true, false, "at-risk")]
    // Inactive + low recent feedback → at-risk.
    [InlineData(0, 5, 200, false, false, true, "at-risk")]
    // Inactive without signals → inactive.
    [InlineData(0, 5, 200, false, false, false, "inactive")]
    // Returned after a long gap → reactivated.
    [InlineData(1, 5, 100, false, false, false, "reactivated")]
    // Heavy volume → highly-active.
    [InlineData(9, 12, 4, false, false, false, "highly-active")]
    // Medium volume → regular.
    [InlineData(3, 10, 6, false, false, false, "regular")]
    // Single returning order → low-activity.
    [InlineData(1, 6, 10, false, false, false, "low-activity")]
    public void Segment_resolution_priorities(
        int inWindow, int ever, int? daysSince, bool firstEver, bool openComplaint, bool lowFeedback,
        string expected)
    {
        Assert.Equal(expected, CustomerSuccessRules.ResolveSegment(
            inWindow, ever, daysSince, firstEver, openComplaint, lowFeedback));
    }

    [Fact]
    public void Follow_up_ranking_weights_verified_problems_higher()
    {
        var complaintOnly = CustomerSuccessRules.FollowUpRank(true, false, false, false);
        var delayOnly = CustomerSuccessRules.FollowUpRank(false, false, true, false);
        var feedbackOnly = CustomerSuccessRules.FollowUpRank(false, true, false, false);
        var inactiveOnly = CustomerSuccessRules.FollowUpRank(false, false, false, true);
        Assert.True(complaintOnly > feedbackOnly);
        Assert.True(complaintOnly > inactiveOnly);
        Assert.True(delayOnly > inactiveOnly);
        Assert.True(feedbackOnly > inactiveOnly);
        Assert.Equal(
            complaintOnly + delayOnly + feedbackOnly + inactiveOnly,
            CustomerSuccessRules.FollowUpRank(true, true, true, true));
    }

    [Fact]
    public void Segment_catalog_is_ordered_and_findable()
    {
        Assert.Equal(8, CustomerSuccessRules.SegmentOrder.Count);
        Assert.Equal("insufficient-data", CustomerSuccessRules.SegmentOrder[0].Code);
        Assert.Equal("new", CustomerSuccessRules.FindSegment("new")!.Code);
        Assert.Null(CustomerSuccessRules.FindSegment("does-not-exist"));
        // Priority order strictly increasing.
        for (var i = 1; i < CustomerSuccessRules.SegmentOrder.Count; i++)
            Assert.True(CustomerSuccessRules.SegmentOrder[i].Priority
                > CustomerSuccessRules.SegmentOrder[i - 1].Priority);
    }

    [Fact]
    public void Threshold_constants_are_explicit()
    {
        Assert.Equal(90, CustomerSuccessRules.ActiveWindowDays);
        Assert.Equal(90, CustomerSuccessRules.AtRiskGapDays);
        Assert.Equal(2, CustomerSuccessRules.LowFeedbackMaxScore);
        Assert.Equal(2, CustomerSuccessRules.RegularMinOrders);
        Assert.Equal(8, CustomerSuccessRules.HighlyActiveMinOrders);
    }
}
