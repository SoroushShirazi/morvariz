// MP25: production forecasting records. Predictions are immutable snapshots;
// scenarios are hypothetical and never point at a live schedule or assignment.
// No model artifact is stored because no trained model exists in this platform.

namespace DentalLab.Domain.Forecasting;

public static class ForecastTargets
{
    public const string CompletedOperations = "completed_operations";
    public const string SubmittedCases = "submitted_cases";
    public const string CompletedCases = "completed_cases";
    public const string IndividualRemaining = "individual_remaining";
    public const string WorkcellCompletions = "workcell_completions";
    public const string DelayRisk = "delay_risk";

    public static readonly IReadOnlyList<string> Aggregate =
        [CompletedOperations, SubmittedCases, CompletedCases];

    public static readonly IReadOnlyList<string> All =
        [CompletedOperations, SubmittedCases, CompletedCases, IndividualRemaining,
         WorkcellCompletions, DelayRisk];
}

public static class ForecastReadinessStates
{
    public const string ReadyForEvaluation = "READY_FOR_EVALUATION";
    public const string ReadyWithLimitations = "READY_WITH_LIMITATIONS";
    public const string InsufficientHistory = "INSUFFICIENT_HISTORY";
    public const string IncompleteEventData = "INCOMPLETE_EVENT_DATA";
    public const string NotInstrumented = "NOT_INSTRUMENTED";
    public const string NotSupported = "NOT_SUPPORTED";
    public const string ModelUnavailable = "MODEL_UNAVAILABLE";
}

public static class ForecastScopeKinds
{
    public const string Organization = "organization";
    public const string Workcell = "workcell";
    public const string Task = "task";
}

public static class ForecastModelCatalog
{
    public const string ModelKey = "seasonal-median-empirical-v1";
    public const string ModelVersion = "2026.11.1";
    public const string Algorithm = "Weekday seasonal median with empirical P20-P80 interval";
    public const string IndividualAlgorithm = "Comparable-cohort duration quantiles";
    public const string ScenarioAlgorithm = "Observed-throughput backlog simulation";
    public const string Status = "active-deterministic-baseline";
}

public sealed class ForecastRun
{
    public Guid RunId { get; set; }
    public Guid OrgId { get; set; }
    public string TargetKey { get; set; } = string.Empty;
    public string ScopeKind { get; set; } = ForecastScopeKinds.Organization;
    public Guid? ScopeId { get; set; }
    public int HorizonDays { get; set; }
    public DateTimeOffset AsOfUtc { get; set; }
    public DateTimeOffset GeneratedAtUtc { get; set; }
    public string ModelKey { get; set; } = ForecastModelCatalog.ModelKey;
    public string ModelVersion { get; set; } = ForecastModelCatalog.ModelVersion;
    public string Readiness { get; set; } = ForecastReadinessStates.ModelUnavailable;
    public int ObservationDays { get; set; }
    public int SampleSize { get; set; }
    public DateTimeOffset? HistoryStartUtc { get; set; }
    public DateTimeOffset? HistoryEndUtc { get; set; }
    public string Method { get; set; } = string.Empty;
    /// <summary>Bounded JSON: MAE, WAPE, interval coverage, baseline comparison.</summary>
    public string? MetricsJson { get; set; }
    /// <summary>Bounded JSON array of limitation keys.</summary>
    public string? LimitationsJson { get; set; }
    public string DedupeKey { get; set; } = string.Empty;
    public Guid CreatedByMembershipId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ForecastPoint
{
    public Guid PointId { get; set; }
    public Guid OrgId { get; set; }
    public Guid RunId { get; set; }
    public int Ordinal { get; set; }
    /// <summary>Future period date (UTC calendar date). Never an actual event.</summary>
    public DateOnly PeriodDate { get; set; }
    public string SeriesKey { get; set; } = string.Empty;
    public double PointValue { get; set; }
    public double? LowerValue { get; set; }
    public double? UpperValue { get; set; }
    public string Unit { get; set; } = "count";
}

public sealed class ForecastScenario
{
    public Guid ScenarioId { get; set; }
    public Guid OrgId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTimeOffset BaselineAsOfUtc { get; set; }
    public string InputsJson { get; set; } = "{}";
    public string ResultJson { get; set; } = "{}";
    public string ModelVersion { get; set; } = ForecastModelCatalog.ModelVersion;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ForecastFeedback
{
    public Guid FeedbackId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? RunId { get; set; }
    public string TargetKey { get; set; } = string.Empty;
    public bool Helpful { get; set; }
    public string? Reason { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
