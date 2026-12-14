// MP25: deterministic forecasting math tests. These use independently known
// series and assert as-of behavior, not production service formulas.

using DentalLab.Application.Forecasting;

namespace DentalLab.UnitTests;

public sealed class ForecastMathTests
{
    [Fact]
    public void BuildDaily_Fills_Zero_For_Continuous_Source_Days()
    {
        var start = new DateOnly(2026, 1, 1);
        var end = new DateOnly(2026, 1, 5);
        var series = ForecastMath.BuildDaily(
            [new DateTimeOffset(2026, 1, 2, 10, 0, 0, TimeSpan.Zero),
             new DateTimeOffset(2026, 1, 2, 12, 0, 0, TimeSpan.Zero),
             new DateTimeOffset(2026, 1, 5, 9, 0, 0, TimeSpan.Zero)],
            start, end);
        Assert.Equal(5, series.ObservationDays);
        Assert.Equal(3, series.Events);
        Assert.Equal(2, series.On(new DateOnly(2026, 1, 2)));
        Assert.Equal(0, series.On(new DateOnly(2026, 1, 3)));
    }

    [Fact]
    public void ForecastDay_Ignores_The_Target_Day_Itself()
    {
        var start = new DateOnly(2026, 1, 1);
        var end = new DateOnly(2026, 2, 1);
        var values = new Dictionary<DateOnly, int>();
        for (var d = start; d <= end; d = d.AddDays(1)) values[d] = 3;
        // Same weekday, prior weeks.
        values[new DateOnly(2026, 1, 5)] = 2;
        values[new DateOnly(2026, 1, 12)] = 4;
        values[new DateOnly(2026, 1, 19)] = 6;
        values[new DateOnly(2026, 1, 26)] = 100; // target day: must not train on itself
        var series = new DailySeries(start, end, values, 100, 31);
        var interval = ForecastMath.ForecastDay(series, new DateOnly(2026, 1, 26));
        Assert.Equal(4, interval.Point);
        Assert.True(interval.Lower <= interval.Point);
        Assert.True(interval.Upper >= interval.Point);
        Assert.True(interval.Upper < 100);
    }

    [Fact]
    public void Quantile_And_Median_Are_Stable()
    {
        Assert.Equal(3, ForecastMath.Median([1, 2, 3, 4, 5]));
        Assert.Equal(1, ForecastMath.Quantile([1, 2, 3, 4, 5], 0.2));
        Assert.Equal(4, ForecastMath.Quantile([1, 2, 3, 4, 5], 0.9));
    }

    [Fact]
    public void Backtest_Produces_Metrics_Only_From_Past_Days()
    {
        var start = new DateOnly(2026, 1, 1);
        var end = new DateOnly(2026, 1, 31);
        var values = new Dictionary<DateOnly, int>();
        for (var d = start; d <= end; d = d.AddDays(1)) values[d] = d.Day % 3;
        var series = new DailySeries(start, end, values, 60, 31);
        var metrics = ForecastMath.Backtest(series, new DateOnly(2026, 2, 1));
        Assert.True(metrics.TestDays >= 5);
        Assert.NotNull(metrics.Mae);
        Assert.NotNull(metrics.CandidateMae);
        Assert.NotNull(metrics.Coverage);
        Assert.True(metrics.Mae >= 0);
        Assert.True(metrics.CandidateMae >= 0);
        Assert.InRange(metrics.Coverage!.Value, 0, 1);
    }

    [Fact]
    public void Empty_Series_Does_Not_Fabricate_A_Forecast()
    {
        var start = new DateOnly(2026, 1, 1);
        var end = new DateOnly(2026, 1, 31);
        var series = ForecastMath.BuildDaily([], start, end);
        var interval = ForecastMath.ForecastDay(series, new DateOnly(2026, 2, 1));
        Assert.Equal(0, interval.Point);
        var metrics = ForecastMath.Backtest(series, new DateOnly(2026, 1, 31));
        Assert.Equal(14, metrics.TestDays);
        Assert.Equal(0, metrics.Mae);
        Assert.Equal(0, metrics.CandidateMae);
        Assert.Equal(1, metrics.Coverage);
    }
}
