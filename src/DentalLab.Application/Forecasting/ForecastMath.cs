// MP25: deterministic, auditable forecasting math. No ML runtime, no random
// numbers, no invented confidence. Intervals are empirical quantiles of
// historical daily values, not formal probability guarantees.

using DentalLab.Application.Forecasting.Ports;
using DentalLab.Domain.Cases;

namespace DentalLab.Application.Forecasting;

public sealed record DailySeries(
    DateOnly Start, DateOnly End, IReadOnlyDictionary<DateOnly, int> Values,
    int Events, int ObservationDays)
{
    public int On(DateOnly date) => Values.GetValueOrDefault(date);
}

public sealed record ForecastInterval(double Point, double Lower, double Upper);

public sealed record BacktestMetrics(
    double? Mae, double? Wape, double? Coverage, double? BaselineMae,
    double? CandidateMae, int TestDays, int TestSamples);

public static class ForecastMath
{
    public const int TrainingDays = 28;
    public const int BacktestDays = 14;
    public const int MinTrainingSamples = 2;
    public const int MinBacktestDays = 5;

    public static DateOnly UtcDate(DateTimeOffset value) =>
        DateOnly.FromDateTime(value.UtcDateTime);

    public static DailySeries BuildDaily(
        IEnumerable<DateTimeOffset> events, DateOnly start, DateOnly end)
    {
        var counts = new Dictionary<DateOnly, int>();
        var total = 0;
        foreach (var at in events)
        {
            var date = UtcDate(at);
            if (date < start || date > end) continue;
            counts[date] = counts.GetValueOrDefault(date) + 1;
            total++;
        }
        // Continuous sources: a missing date means zero observed events, not missing data.
        for (var d = start; d <= end; d = d.AddDays(1))
            counts.TryAdd(d, 0);
        return new DailySeries(start, end, counts, total, end.DayNumber - start.DayNumber + 1);
    }

    public static double Median(IReadOnlyList<double> values) =>
        Quantile(values, 0.5);

    public static double Quantile(IReadOnlyList<double> values, double p)
    {
        if (values.Count == 0) return 0;
        var sorted = values.OrderBy(v => v).ToArray();
        var index = (int)Math.Floor((sorted.Length - 1) * Math.Clamp(p, 0, 1));
        return sorted[index];
    }

    public static ForecastInterval ForecastDay(
        DailySeries series, DateOnly target, int trainingDays = TrainingDays)
    {
        var windowStart = target.AddDays(-trainingDays);
        var weekday = series.Values
            .Where(kv => kv.Key >= windowStart && kv.Key < target
                && kv.Key.DayOfWeek == target.DayOfWeek)
            .Select(kv => (double)kv.Value)
            .ToList();
        List<double> sample;
        if (weekday.Count >= MinTrainingSamples)
        {
            sample = weekday;
        }
        else
        {
            sample = series.Values
                .Where(kv => kv.Key >= target.AddDays(-14) && kv.Key < target)
                .Select(kv => (double)kv.Value)
                .ToList();
        }
        if (sample.Count == 0)
            sample = series.Values.Where(kv => kv.Key < target).Select(kv => (double)kv.Value).ToList();
        if (sample.Count == 0) return new ForecastInterval(0, 0, 0);
        var point = Median(sample);
        var lower = Quantile(sample, 0.2);
        var upper = Quantile(sample, 0.8);
        return new ForecastInterval(
            Math.Round(point, 1, MidpointRounding.AwayFromZero),
            Math.Round(Math.Min(lower, point), 1, MidpointRounding.AwayFromZero),
            Math.Round(Math.Max(upper, point), 1, MidpointRounding.AwayFromZero));
    }

    public static IReadOnlyList<(DateOnly Date, ForecastInterval Value)> Forecast(
        DailySeries series, DateOnly from, int horizonDays)
    {
        var rows = new List<(DateOnly, ForecastInterval)>();
        for (var i = 0; i < horizonDays; i++)
        {
            var date = from.AddDays(i);
            rows.Add((date, ForecastDay(series, date)));
        }
        return rows;
    }

    public static BacktestMetrics Backtest(DailySeries series, DateOnly asOf)
    {
        var errors = new List<double>();
        var baselineErrors = new List<double>();
        var candidateErrors = new List<double>();
        var actuals = new List<double>();
        var covered = 0;
        var testDays = 0;
        for (var i = BacktestDays; i >= 1; i--)
        {
            var target = asOf.AddDays(-i + 1);
            if (!series.Values.ContainsKey(target)) continue;
            var actual = series.On(target);
            if (target < series.Start.AddDays(1)) continue;
            var interval = ForecastDay(series, target);
            errors.Add(Math.Abs(interval.Point - actual));
            actuals.Add(actual);
            if (actual >= interval.Lower && actual <= interval.Upper) covered++;
            // Baseline: mean of the preceding 14 days, calculated without the target day.
            var baselineSample = series.Values
                .Where(kv => kv.Key >= target.AddDays(-14) && kv.Key < target)
                .Select(kv => (double)kv.Value).ToList();
            var baseline = baselineSample.Count == 0 ? 0 : baselineSample.Average();
            baselineErrors.Add(Math.Abs(baseline - actual));
            // Candidate: same-weekday mean. Evaluated only; never auto-deployed.
            var candidateSample = WeekdaySample(series, target);
            var candidate = candidateSample.Count == 0
                ? baseline
                : candidateSample.Average();
            candidateErrors.Add(Math.Abs(candidate - actual));
            testDays++;
        }
        if (testDays == 0)
            return new BacktestMetrics(null, null, null, null, null, 0, 0);
        var mae = errors.Average();
        var sumActual = actuals.Sum();
        return new BacktestMetrics(
            Math.Round(mae, 3, MidpointRounding.AwayFromZero),
            sumActual > 0 ? Math.Round(errors.Sum() / sumActual, 4, MidpointRounding.AwayFromZero) : null,
            Math.Round((double)covered / testDays, 3, MidpointRounding.AwayFromZero),
            baselineErrors.Count == 0 ? null : Math.Round(baselineErrors.Average(), 3, MidpointRounding.AwayFromZero),
            candidateErrors.Count == 0 ? null : Math.Round(candidateErrors.Average(), 3, MidpointRounding.AwayFromZero),
            testDays, testDays);
    }

    /// <summary>Same-weekday history used by the active method, strictly before the target date.</summary>
    public static List<double> WeekdaySample(
        DailySeries series, DateOnly target, int trainingDays = TrainingDays)
    {
        var windowStart = target.AddDays(-trainingDays);
        var weekday = series.Values
            .Where(kv => kv.Key >= windowStart && kv.Key < target
                && kv.Key.DayOfWeek == target.DayOfWeek)
            .Select(kv => (double)kv.Value)
            .ToList();
        if (weekday.Count >= MinTrainingSamples) return weekday;
        return series.Values
            .Where(kv => kv.Key >= target.AddDays(-14) && kv.Key < target)
            .Select(kv => (double)kv.Value)
            .ToList();
    }

    public static DailySeries SeriesFor(ForecastRawData raw, string targetKey, DateOnly start, DateOnly end)
    {
        var events = targetKey switch
        {
            Domain.Forecasting.ForecastTargets.CompletedOperations =>
                raw.Operations
                    .Where(o => o.Status == ProductionOperationStatus.Done && o.CompletedAtUtc.HasValue)
                    .Select(o => o.CompletedAtUtc!.Value),
            Domain.Forecasting.ForecastTargets.SubmittedCases =>
                raw.Cases.Where(c => c.SubmittedAtUtc.HasValue).Select(c => c.SubmittedAtUtc!.Value),
            Domain.Forecasting.ForecastTargets.CompletedCases =>
                raw.Cases.Where(c => c.Status == CaseStatus.Completed && c.DecidedAtUtc.HasValue)
                    .Select(c => c.DecidedAtUtc!.Value),
            _ => []
        };
        return BuildDaily(events, start, end);
    }

    public static double HoursBetween(DateTimeOffset from, DateTimeOffset to) =>
        Math.Max(0, (to - from).TotalHours);

    public static DateTimeOffset? AddHoursUtc(DateTimeOffset asOf, double? hours) =>
        hours.HasValue ? asOf.AddHours(hours.Value) : null;
}
