// Phase 34: deterministic readiness policy. The policy consumes dimension
// results only; source adapters decide whether a dimension is Pass, Warning,
// Blocked, Unknown or NotApplicable.

namespace DentalLab.Application.ProductionExecution;

public static class ExecutionReadinessPolicy
{
    public static string Decide(IReadOnlyList<ExecutionReadinessDimension> dimensions)
    {
        if (dimensions.Any(d => d.Status == ExecutionReadinessStatus.Blocked))
            return ExecutionReadinessDecision.Blocked;
        if (dimensions.Any(d => d.Status == ExecutionReadinessStatus.Unknown))
            return ExecutionReadinessDecision.Unknown;
        if (dimensions.Any(d => d.Status is ExecutionReadinessStatus.Warning
            or ExecutionReadinessStatus.NotApplicable))
            return ExecutionReadinessDecision.ReadyWithWarnings;
        return ExecutionReadinessDecision.Ready;
    }
}
