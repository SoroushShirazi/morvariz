// Batch87: transition-matrix unit tests (no database). The lifecycle is
// linear and closed; jumps, skips, and backward moves are rejected.

using DentalLab.Application.Quality;
using DentalLab.Domain.Quality;

namespace DentalLab.UnitTests;

public sealed class NonconformanceTransitionTests
{
    [Theory]
    [InlineData(NonconformanceStatus.Open, NonconformanceStatus.UnderInvestigation)]
    [InlineData(NonconformanceStatus.UnderInvestigation, NonconformanceStatus.ActionRequired)]
    [InlineData(NonconformanceStatus.ActionRequired, NonconformanceStatus.InRework)]
    [InlineData(NonconformanceStatus.InRework, NonconformanceStatus.AwaitingVerification)]
    [InlineData(NonconformanceStatus.AwaitingVerification, NonconformanceStatus.Resolved)]
    [InlineData(NonconformanceStatus.Resolved, NonconformanceStatus.Closed)]
    public void Forward_Steps_Are_Allowed(NonconformanceStatus from, NonconformanceStatus to)
    {
        Assert.True(NonconformanceTransitions.Can(from, to));
    }

    [Theory]
    [InlineData(NonconformanceStatus.Open, NonconformanceStatus.ActionRequired)]
    [InlineData(NonconformanceStatus.Open, NonconformanceStatus.Resolved)]
    [InlineData(NonconformanceStatus.Open, NonconformanceStatus.Closed)]
    [InlineData(NonconformanceStatus.UnderInvestigation, NonconformanceStatus.InRework)]
    [InlineData(NonconformanceStatus.ActionRequired, NonconformanceStatus.AwaitingVerification)]
    [InlineData(NonconformanceStatus.InRework, NonconformanceStatus.Resolved)]
    [InlineData(NonconformanceStatus.AwaitingVerification, NonconformanceStatus.Closed)]
    [InlineData(NonconformanceStatus.Resolved, NonconformanceStatus.InRework)]
    [InlineData(NonconformanceStatus.Closed, NonconformanceStatus.Open)]
    [InlineData(NonconformanceStatus.Closed, NonconformanceStatus.Resolved)]
    public void Skips_Backward_And_Terminal_Moves_Are_Rejected(NonconformanceStatus from, NonconformanceStatus to)
    {
        Assert.False(NonconformanceTransitions.Can(from, to));
    }

    [Fact]
    public void Closed_Is_Terminal()
    {
        foreach (var to in Enum.GetValues<NonconformanceStatus>())
            Assert.False(NonconformanceTransitions.Can(NonconformanceStatus.Closed, to));
    }
}
