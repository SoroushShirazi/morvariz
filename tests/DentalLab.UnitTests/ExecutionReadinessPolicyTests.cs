// Phase 34: deterministic readiness policy tests.

using DentalLab.Application.ProductionExecution;

namespace DentalLab.UnitTests;

public sealed class ExecutionReadinessPolicyTests
{
    private static ExecutionReadinessDimension D(string key, string status) =>
        new(key, status, $"{key} {status}", "test", null, null, []);

    [Fact]
    public void All_passing_dimensions_are_ready()
    {
        var decision = ExecutionReadinessPolicy.Decide([D("production", ExecutionReadinessStatus.Pass),
            D("schedule", ExecutionReadinessStatus.Pass)]);
        Assert.Equal(ExecutionReadinessDecision.Ready, decision);
    }

    [Fact]
    public void Multiple_blockers_still_return_one_explicit_blocked_decision()
    {
        var decision = ExecutionReadinessPolicy.Decide([D("production", ExecutionReadinessStatus.Pass),
            D("dependencies", ExecutionReadinessStatus.Blocked),
            D("quality", ExecutionReadinessStatus.Blocked),
            D("equipment", ExecutionReadinessStatus.Blocked)]);
        Assert.Equal(ExecutionReadinessDecision.Blocked, decision);
    }

    [Fact]
    public void Unknown_source_is_not_ready()
    {
        var decision = ExecutionReadinessPolicy.Decide([D("production", ExecutionReadinessStatus.Pass),
            D("materials", ExecutionReadinessStatus.Unknown)]);
        Assert.Equal(ExecutionReadinessDecision.Unknown, decision);
    }

    [Fact]
    public void Warning_or_not_applicable_produces_ready_with_warnings()
    {
        Assert.Equal(ExecutionReadinessDecision.ReadyWithWarnings,
            ExecutionReadinessPolicy.Decide([D("production", ExecutionReadinessStatus.Pass),
                D("schedule", ExecutionReadinessStatus.Warning)]));
        Assert.Equal(ExecutionReadinessDecision.ReadyWithWarnings,
            ExecutionReadinessPolicy.Decide([D("production", ExecutionReadinessStatus.Pass),
                D("traveler", ExecutionReadinessStatus.NotApplicable)]));
    }

    [Fact]
    public void Blocked_outranks_unknown_and_warning()
    {
        var decision = ExecutionReadinessPolicy.Decide([D("production", ExecutionReadinessStatus.Pass),
            D("materials", ExecutionReadinessStatus.Unknown),
            D("equipment", ExecutionReadinessStatus.Warning),
            D("quality", ExecutionReadinessStatus.Blocked)]);
        Assert.Equal(ExecutionReadinessDecision.Blocked, decision);
    }
}
