// MP26: transparent statistical helpers. These are descriptive measures, not
// clinical thresholds or quality standards.

namespace DentalLab.Application.QualityIntelligence;

public static class QualityStatistics
{
    /// <summary>Wilson score interval for a binomial proportion (95%).</summary>
    public static (double Lower, double Upper) Wilson(int successes, int n)
    {
        if (n <= 0) return (0, 0);
        const double z = 1.959963984540054;
        var p = (double)successes / n;
        var z2 = z * z;
        var denominator = 1 + z2 / n;
        var center = (p + z2 / (2.0 * n)) / denominator;
        var margin = z * Math.Sqrt((p * (1 - p) + z2 / (4.0 * n)) / n) / denominator;
        return (Math.Max(0, center - margin), Math.Min(1, center + margin));
    }

    public static QualityRate Rate(int numerator, int denominator, string unit)
    {
        if (denominator <= 0)
            return new QualityRate(numerator, denominator, null, null, null, unit);
        var (lower, upper) = Wilson(numerator, denominator);
        return new QualityRate(numerator, denominator,
            Math.Round((double)numerator / denominator, 4, MidpointRounding.AwayFromZero),
            Math.Round(lower, 4, MidpointRounding.AwayFromZero),
            Math.Round(upper, 4, MidpointRounding.AwayFromZero), unit);
    }

    /// <summary>Rate ratio with a Katz log-normal 95% interval; null when either
    /// rate is undefined or zero.</summary>
    public static (double? Ratio, double? Lower, double? Upper) RateRatio(
        QualityRate current, QualityRate prior)
    {
        if (current.Value is null or <= 0 || prior.Value is null or <= 0) return (null, null, null);
        var ratio = current.Value.Value / prior.Value.Value;
        var se = Math.Sqrt(1.0 / current.Numerator - 1.0 / current.Denominator
            + 1.0 / prior.Numerator - 1.0 / prior.Denominator);
        return (Math.Round(ratio, 3, MidpointRounding.AwayFromZero),
            Math.Round(ratio * Math.Exp(-1.959963984540054 * se), 3, MidpointRounding.AwayFromZero),
            Math.Round(ratio * Math.Exp(1.959963984540054 * se), 3, MidpointRounding.AwayFromZero));
    }

    public static DateOnly WeekStart(DateOnly date)
    {
        var offset = ((int)date.DayOfWeek + 6) % 7; // Monday
        return date.AddDays(-offset);
    }

    public static string NormalizeKey(string value) =>
        string.Join(' ', value.Trim().ToLowerInvariant()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));

    public static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}
