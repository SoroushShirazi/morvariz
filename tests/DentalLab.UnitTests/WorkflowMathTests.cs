using DentalLab.Application.Workflows;

namespace DentalLab.UnitTests;

public sealed class WorkflowMathTests
{
    [Fact]
    public void Median_Is_Robust_For_Even_And_Odd_Samples()
    {
        Assert.Equal(2, WorkflowMath.Median([3, 1, 2]));
        Assert.Equal(2.5, WorkflowMath.Median([1, 2, 3, 4]));
        Assert.Null(WorkflowMath.Median([]));
    }

    [Fact]
    public void Nearest_Rank_Percentile_Is_Deterministic()
    {
        Assert.Equal(3, WorkflowMath.Percentile([1, 2, 3, 4], 75));
        Assert.Equal(4, WorkflowMath.Percentile([1, 2, 3, 4], 100));
        Assert.Equal(1, WorkflowMath.Percentile([1, 2, 3, 4], 0));
        Assert.Null(WorkflowMath.Percentile([], 75));
    }

    [Fact]
    public void HoursBetween_Never_Returns_Negative()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Equal(2, WorkflowMath.HoursBetween(now, now.AddHours(2)));
        Assert.Equal(0, WorkflowMath.HoursBetween(now, now.AddHours(-1)));
    }
}
