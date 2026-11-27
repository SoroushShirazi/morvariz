// MP26: independent checks for statistical helpers. These are descriptive
// intervals/ratios, not quality thresholds.

using DentalLab.Application.QualityIntelligence;

namespace DentalLab.UnitTests;

public sealed class QualityStatisticsTests
{
    [Fact]
    public void Wilson_Interval_Brackets_Observed_Proportion()
    {
        var (lower, upper) = QualityStatistics.Wilson(3, 5);
        Assert.InRange(0.6, lower, upper);
        Assert.True(lower < 0.6 && upper > 0.6);
        Assert.InRange(lower, 0, 1);
        Assert.InRange(upper, 0, 1);
    }

    [Fact]
    public void Rate_Undefined_With_Zero_Denominator()
    {
        var rate = QualityStatistics.Rate(0, 0, "proportion");
        Assert.Null(rate.Value);
        Assert.Equal(0, rate.Numerator);
        Assert.Equal(0, rate.Denominator);
    }

    [Fact]
    public void RateRatio_Is_Null_For_Zero_Prior_Rate()
    {
        var current = QualityStatistics.Rate(3, 5, "proportion");
        var prior = QualityStatistics.Rate(0, 5, "proportion");
        var (ratio, lower, upper) = QualityStatistics.RateRatio(current, prior);
        Assert.Null(ratio);
        Assert.Null(lower);
        Assert.Null(upper);
    }

    [Fact]
    public void RateRatio_Returns_Positive_Interval_For_Valid_Rates()
    {
        var current = QualityStatistics.Rate(6, 10, "proportion");
        var prior = QualityStatistics.Rate(2, 10, "proportion");
        var (ratio, lower, upper) = QualityStatistics.RateRatio(current, prior);
        Assert.NotNull(ratio);
        Assert.True(ratio > 1);
        Assert.True(lower < ratio && upper > ratio);
    }

    [Fact]
    public void WeekStart_Is_Monday_Utc()
    {
        var monday = QualityStatistics.WeekStart(new DateOnly(2026, 11, 9));
        Assert.Equal(DayOfWeek.Monday, monday.DayOfWeek);
        Assert.Equal(new DateOnly(2026, 11, 9), monday);
        var sunday = QualityStatistics.WeekStart(new DateOnly(2026, 11, 15));
        Assert.Equal(new DateOnly(2026, 11, 9), sunday);
    }

    [Fact]
    public void NormalizeKey_Collapses_Case_And_Whitespace()
    {
        Assert.Equal("margin open", QualityStatistics.NormalizeKey("  Margin   Open "));
    }
}
