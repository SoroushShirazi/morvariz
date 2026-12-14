// MP25: typed forecasting contracts. Every response separates historical actuals,
// future estimates, readiness, uncertainty and limitations. No generic
// "prediction" string is returned.

namespace DentalLab.Application.Forecasting;

public sealed record ForecastPermissions(
    bool CanViewProduction, bool CanViewDemand, bool CanViewDelayRisk);

public sealed record ForecastReadiness(
    string TargetKey, string Unit, string State, string? ExplanationKey,
    int ObservationDays, int SampleSize, int MissingTimestamps, int InvalidOrder,
    DateTimeOffset? HistoryStartUtc, DateTimeOffset? HistoryEndUtc,
    string RequiredPermission);

public sealed record ForecastModelInfo(
    string ModelKey, string ModelVersion, string Algorithm, string Status,
    IReadOnlyList<string> TargetKeys, IReadOnlyList<string> Limitations,
    bool IsTrainedModel);

public sealed record ForecastErrorMetrics(
    double? Mae, double? Wape, double? IntervalCoverage, double? BaselineMae,
    double? CandidateMae, int TestDays, int TestSamples, string NoteKey);

public sealed record ForecastPointView(
    DateOnly PeriodDate, double Point, double? Lower, double? Upper, string Unit);

public sealed record ForecastActualPoint(DateOnly PeriodDate, double Value, string Unit);

public sealed record ForecastLimitations(IReadOnlyList<string> Keys);

public sealed record AggregateForecast(
    Guid RunId, string TargetKey, string ScopeKind, Guid? ScopeId,
    int HorizonDays, DateTimeOffset AsOfUtc, DateTimeOffset GeneratedAtUtc,
    string Readiness, string Unit, string ModelKey, string ModelVersion,
    string Method, int ObservationDays, int SampleSize,
    DateTimeOffset? HistoryStartUtc, DateTimeOffset? HistoryEndUtc,
    IReadOnlyList<ForecastActualPoint> History,
    IReadOnlyList<ForecastPointView> Forecast,
    ForecastErrorMetrics? Metrics, IReadOnlyList<string> Limitations);

public sealed record ForecastRunRow(
    Guid RunId, string TargetKey, string ScopeKind, Guid? ScopeId,
    int HorizonDays, DateTimeOffset AsOfUtc, DateTimeOffset GeneratedAtUtc,
    string Readiness, string ModelVersion, int SampleSize,
    IReadOnlyList<string> Limitations);

public sealed record ForecastRunDetail(
    ForecastRunRow Run, IReadOnlyList<ForecastPointView> Points);

public sealed record IndividualCandidate(
    Guid TaskId, Guid CaseId, string? CaseNumber, string Title, string Status,
    string Priority, string Kind, DateOnly? DueDate, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StartedAtUtc, string? BlockedReason,
    IReadOnlyList<string> Workcells, bool CanEstimate);

public sealed record IndividualForecast(
    Guid TaskId, Guid CaseId, string? CaseNumber, string Title, string Status,
    string Priority, string Kind, DateTimeOffset AsOfUtc,
    DateTimeOffset? GeneratedAtUtc, Guid? RunId, string Readiness,
    string Method, string CohortKey, int SampleSize,
    double ElapsedHours, double? RemainingPointHours, double? RemainingLowerHours,
    double? RemainingUpperHours, DateOnly? EstimatedCompletionLower,
    DateOnly? EstimatedCompletionUpper, DateOnly? DueDate,
    bool? ProjectedBeyondDueDate, string? BlockedReason,
    IReadOnlyList<string> Workcells, IReadOnlyList<string> Limitations);

public sealed record IndividualHistoryRow(
    Guid RunId, DateTimeOffset AsOfUtc, DateTimeOffset GeneratedAtUtc,
    string Readiness, double PointHours, double? LowerHours, double? UpperHours,
    DateTimeOffset? TaskCompletedAtUtc, double? ActualRemainingHours,
    double? AbsoluteErrorHours, bool SourceChangedSinceRun,
    DateTimeOffset? SourceChangedAtUtc, string? CurrentStatus,
    IReadOnlyList<string> Limitations);

public sealed record WorkcellForecast(
    Guid WorkcellId, string Name, string? Category,
    int ActiveOperations, int ActiveTasks, int CompletedLast28Days,
    string Readiness, IReadOnlyList<ForecastPointView> Forecast,
    bool CapacityAvailable, string CapacityReason,
    IReadOnlyList<string> Limitations);

public sealed record DelayRiskRow(
    Guid TaskId, Guid CaseId, string? CaseNumber, string Title, string Status,
    string Priority, DateOnly DueDate, bool OverdueNow,
    string Readiness, double? RemainingPointHours,
    DateOnly? ProjectedCompletionDate, bool? ProjectedBeyondDueDate,
    int ComparableCompletedSamples, int ComparableMisses, double? HistoricalMissRate,
    IReadOnlyList<string> Limitations);

public sealed record DelayRiskSummary(
    DateTimeOffset AsOfUtc, int TasksWithDueDate, int Evaluated,
    int OverdueNow, int ProjectedBeyondDueDate,
    int ComparableCompletedSamples, int ComparableMisses,
    double? HistoricalMissRate, IReadOnlyList<string> Limitations,
    IReadOnlyList<DelayRiskRow> Rows);

public sealed record ScenarioInputs(
    double AdditionalDailyOperations, double DurationMultiplier,
    int HorizonDays, double ReduceBacklogPercent);

public sealed record ScenarioPoint(
    int DayIndex, DateOnly PeriodDate, double BaselineCompletions,
    double ScenarioCompletions, double BaselineBacklog, double ScenarioBacklog,
    double? ScenarioCompletionsLower, double? ScenarioCompletionsUpper);

public sealed record ScenarioResult(
    Guid? ScenarioId, DateTimeOffset BaselineAsOfUtc, string ModelVersion,
    ScenarioInputs Inputs, IReadOnlyList<ScenarioPoint> Points,
    double BaselineTotalCompletions, double ScenarioTotalCompletions,
    double DeltaCompletions, double BaselineEndingBacklog,
    double ScenarioEndingBacklog, double? ScenarioCompletionsLower,
    double? ScenarioCompletionsUpper, string Readiness,
    int CapacitySamples, int ObservationDays,
    IReadOnlyList<string> Limitations);

public sealed record ForecastFeedbackRequest(
    Guid? RunId, string TargetKey, bool Helpful, string? Reason);

public sealed record ScenarioSaveRequest(string Name, ScenarioInputs Inputs);

public sealed record ScenarioRow(
    Guid ScenarioId, string Name, DateTimeOffset BaselineAsOfUtc,
    DateTimeOffset CreatedAtUtc, string ModelVersion, ScenarioInputs Inputs,
    ScenarioResult Result);

public sealed record ForecastCoverage(
    string TargetKey, int EligibleRecords, int UsableRecords,
    int MissingTimestamps, int InvalidOrder, string State);

public sealed record ForecastSummary(
    string TargetKey, string Readiness, int HorizonDays,
    double? Total, double? Lower, double? Upper,
    DateTimeOffset AsOfUtc, DateTimeOffset? GeneratedAtUtc, string? ModelVersion,
    int DueTasks, int EvaluatedDueTasks, int OverdueNow, int ProjectedBeyondDue,
    bool DelayVisible, IReadOnlyList<string> Limitations);

public sealed record MonitoringSignal(
    string Key, double? Recent, double? Prior, double? ChangeRatio,
    string Unit, string NoteKey);

public sealed record ForecastMonitoring(
    DateTimeOffset AsOfUtc, string State, string ModelKey, string ModelVersion,
    int StoredRuns, int IndividualRuns, int ReconciledPredictions,
    double? IndividualMaeHours, double? IndividualMedianErrorHours,
    double? LatestCoverage, double? LatestMae, double? LatestBaselineMae,
    double? LatestCandidateMae, int? LatestTestDays,
    IReadOnlyList<MonitoringSignal> Signals,
    IReadOnlyList<string> Limitations);
