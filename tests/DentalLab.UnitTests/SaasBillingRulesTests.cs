// Feature 45: pure commercial rules — decimal proration, billing periods and
// status usability. No floating point, no provider calls.

using DentalLab.Domain.Saas;

namespace DentalLab.UnitTests;

public sealed class SaasBillingRulesTests
{
    [Fact]
    public void Upgrade_Proration_Charges_The_Remaining_Fraction()
    {
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var end = start.AddDays(30);
        var half = start.AddDays(15);
        var due = SaasProration.Calculate(100m, 200m, start, end, half);
        Assert.Equal(50m, due);
    }

    [Fact]
    public void Downgrade_Proration_Is_A_Credit()
    {
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var end = start.AddDays(30);
        var due = SaasProration.Calculate(200m, 100m, start, end, start.AddDays(10));
        Assert.True(due < 0m);
        Assert.Equal(-66.6667m, due);
    }

    [Fact]
    public void Proration_Is_Zero_Outside_The_Period_And_For_Zero_Length()
    {
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var end = start.AddDays(30);
        Assert.Equal(0m, SaasProration.Calculate(100m, 200m, start, start, start));
        Assert.Equal(0m, SaasProration.Calculate(100m, 200m, start, end, end.AddDays(1)));
    }

    [Fact]
    public void Proration_Uses_Away_From_Zero_Rounding_At_Four_Decimals()
    {
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var end = start.AddDays(3);
        var due = SaasProration.Calculate(0m, 100m, start, end, start.AddDays(1));
        Assert.Equal(66.6667m, due);
    }

    [Fact]
    public void Monthly_And_Yearly_Periods_Handle_Month_And_Leap_Boundaries()
    {
        Assert.Equal(new DateTimeOffset(2026, 2, 28, 0, 0, 0, TimeSpan.Zero),
            SaasBillingIntervals.AddPeriod(new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), SaasBillingIntervals.Monthly));
        Assert.Equal(new DateTimeOffset(2028, 2, 29, 0, 0, 0, TimeSpan.Zero),
            SaasBillingIntervals.AddPeriod(new DateTimeOffset(2028, 1, 31, 0, 0, 0, TimeSpan.Zero), SaasBillingIntervals.Monthly));
        Assert.Equal(new DateTimeOffset(2029, 2, 28, 0, 0, 0, TimeSpan.Zero),
            SaasBillingIntervals.AddPeriod(new DateTimeOffset(2028, 2, 29, 0, 0, 0, TimeSpan.Zero), SaasBillingIntervals.Yearly));
        Assert.False(SaasBillingIntervals.IsSupported("Weekly"));
        Assert.True(SaasBillingIntervals.IsSupported("Monthly"));
    }

    [Fact]
    public void Usable_Statuses_Are_Explicit()
    {
        Assert.True(SaasSubscriptionStatus.IsUsable(SaasSubscriptionStatus.Trialing));
        Assert.True(SaasSubscriptionStatus.IsUsable(SaasSubscriptionStatus.Active));
        Assert.True(SaasSubscriptionStatus.IsUsable(SaasSubscriptionStatus.PastDue));
        Assert.True(SaasSubscriptionStatus.IsUsable(SaasSubscriptionStatus.CancellationPending));
        Assert.False(SaasSubscriptionStatus.IsUsable(SaasSubscriptionStatus.PendingActivation));
        Assert.False(SaasSubscriptionStatus.IsUsable(SaasSubscriptionStatus.Cancelled));
        Assert.False(SaasSubscriptionStatus.IsUsable(SaasSubscriptionStatus.Expired));
    }
}
