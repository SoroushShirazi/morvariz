// MP23: small, independently testable statistics helpers. Median is preferred
// over mean for durations because a long-tail outlier must not masquerade as a
// typical operational value.

namespace DentalLab.Application.Workflows;

public static class WorkflowMath
{
    public static double? Median(IReadOnlyList<double> values)
    {
        if (values.Count == 0) return null;
        var sorted = values.OrderBy(v => v).ToArray();
        var mid = sorted.Length / 2;
        return sorted.Length % 2 == 0
            ? (sorted[mid - 1] + sorted[mid]) / 2.0
            : sorted[mid];
    }

    /// <summary>Nearest-rank percentile (0-100), deterministic for small samples.</summary>
    public static double? Percentile(IReadOnlyList<double> values, double percentile)
    {
        if (values.Count == 0) return null;
        var p = Math.Clamp(percentile, 0, 100);
        var sorted = values.OrderBy(v => v).ToArray();
        var rank = (int)Math.Ceiling(p / 100.0 * sorted.Length);
        return sorted[Math.Clamp(rank - 1, 0, sorted.Length - 1)];
    }

    public static double HoursBetween(DateTimeOffset from, DateTimeOffset to) =>
        Math.Max(0, (to - from).TotalHours);
}
