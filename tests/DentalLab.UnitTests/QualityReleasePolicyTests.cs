// Phase 35: release decision precedence tests. Checks are produced from live
// source records; this policy only classifies their combined result.

using DentalLab.Application.Quality;

namespace DentalLab.UnitTests;

public sealed class QualityReleasePolicyTests
{
    private static ReleaseCheckView Check(string key, string status) =>
        new(key, status, key, "test", null, []);

    [Fact]
    public void All_pass_is_ready()
    {
        var result = QualityReleasePolicy.Decide([
            Check("case-identity", ReleaseCheckStatus.Pass),
            Check("final-inspection", ReleaseCheckStatus.Pass)]);
        Assert.Equal(ReleaseDecision.Ready, result);
    }

    [Fact]
    public void Warnings_are_ready_with_warnings()
    {
        var result = QualityReleasePolicy.Decide([
            Check("case-identity", ReleaseCheckStatus.Pass),
            Check("production", ReleaseCheckStatus.Warning)]);
        Assert.Equal(ReleaseDecision.ReadyWithWarnings, result);
    }

    [Fact]
    public void Blocked_outranks_unknown_and_warning()
    {
        var result = QualityReleasePolicy.Decide([
            Check("production", ReleaseCheckStatus.Warning),
            Check("inspection-review", ReleaseCheckStatus.Unknown),
            Check("quality-holds", ReleaseCheckStatus.Blocked)]);
        Assert.Equal(ReleaseDecision.Blocked, result);
    }

    [Fact]
    public void Unknown_is_not_ready()
    {
        var result = QualityReleasePolicy.Decide([
            Check("case-identity", ReleaseCheckStatus.Pass),
            Check("final-inspection", ReleaseCheckStatus.Unknown)]);
        Assert.Equal(ReleaseDecision.Unknown, result);
    }
}
