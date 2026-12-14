// MP26: typed quality-intelligence contracts. Every rate names its numerator,
// denominator, population, window and limitations. Association is never
// returned as causation and no clinical or regulatory threshold is inferred.

namespace DentalLab.Application.QualityIntelligence;

public static class QualityInsightKinds
{
    public const string CriterionRecurrence = "criterion_recurrence";
    public const string NcrRecurrence = "ncr_recurrence";
    public const string ReworkRecurrence = "rework_recurrence";
    public const string WorkcellFailure = "workcell_failure";
    public const string EquipmentNcr = "equipment_ncr";
    public const string MaterialLotNcr = "material_lot_ncr";
    public const string RevisionDifference = "revision_difference";
}

public static class QualityReadinessStates
{
    public const string Measurable = "MEASURABLE";
    public const string MeasurableWithLimitations = "MEASURABLE_WITH_LIMITATIONS";
    public const string InsufficientSample = "INSUFFICIENT_SAMPLE";
    public const string NotInstrumented = "NOT_INSTRUMENTED";
    public const string NotComparable = "NOT_COMPARABLE";
}

public sealed record QualityMetricDefinition(
    string Key, string Name, string Formula, string Unit,
    string Numerator, string Denominator, string Population,
    string Exclusions, string Limitations);

public sealed record QualityWindow(
    int Days, DateTimeOffset FromUtc, DateTimeOffset ToUtc);

public sealed record QualityRate(
    int Numerator, int Denominator, double? Value,
    double? Lower, double? Upper, string Unit);

public sealed record QualityOverview(
    int Inspections, int Passed, int Failed, QualityRate FailedRate,
    int NcrTotal, int NcrOpen, int NcrClosed, int ReworkTasks, int ReworkCases,
    int ActiveHolds, int Observations, int ObservationsWithResult,
    int ObservationsMissingResult, int ObservationsMissingEvidence,
    int DistinctCriterionItems, int TemplatedInspections,
    int MissingTemplateInspections, int InspectionsWithoutObservations,
    int ObservationsWithoutInspectionLink);

public sealed record QualityCoverage(
    string State, int EligibleInspections, int UsableInspections,
    int MissingTemplateRevision, int MissingTaskLink, int MissingObservationResult,
    int MissingEvidence, int NcrMissingCategory, int NcrMissingProcessLink,
    int NcrMissingEquipmentLink, int NcrMissingMaterialLink,
    int ReworkWithoutNcr, int HistoricalDays, string ObservationRangeNote);

public sealed record QualityEvidenceRef(
    string Type, Guid Id, Guid? CaseId, string? CaseNumber,
    string Label, DateTimeOffset? OccurredAtUtc);

public sealed record CriterionPattern(
    string Item, Guid? TemplateId, int? TemplateRevision, int Applicable,
    int Passed, int Failed, QualityRate FailedRate, int DistinctInspections,
    int DistinctCases, DateTimeOffset? LastOccurredUtc,
    IReadOnlyList<QualityEvidenceRef> Evidence,
    IReadOnlyList<string> Limitations);

public sealed record NcrPattern(
    string Category, int Count, int DistinctCases, int DistinctOperations,
    int Open, int ReworkLinked, int EquipmentLinked, int MaterialLinked,
    DateTimeOffset? LastOccurredUtc, IReadOnlyList<QualityEvidenceRef> Evidence,
    IReadOnlyList<string> Limitations);

public sealed record ReworkPattern(
    string Group, int Count, int DistinctCases, int NcrLinked, int Unlinked,
    DateTimeOffset? LastOccurredUtc, IReadOnlyList<QualityEvidenceRef> Evidence,
    IReadOnlyList<string> Limitations);

public sealed record WorkcellPattern(
    Guid WorkcellId, string Name, int AssociatedInspections, int Failed,
    int DistinctCases, QualityRate FailedRate,
    IReadOnlyList<QualityEvidenceRef> Evidence,
    IReadOnlyList<string> Limitations);

public sealed record EquipmentPattern(
    Guid EquipmentId, string Name, string? Model, int NcrCount,
    int DistinctCases, int OperationsUsingEquipment, double? NcrPerOperation,
    DateTimeOffset? LastOccurredUtc, IReadOnlyList<QualityEvidenceRef> Evidence,
    IReadOnlyList<string> Limitations);

public sealed record MaterialPattern(
    string Lot, string? ItemSku, int NcrCount, int DistinctCases,
    int RecordedMovements, DateTimeOffset? LastOccurredUtc,
    IReadOnlyList<QualityEvidenceRef> Evidence,
    IReadOnlyList<string> Limitations);

public sealed record RevisionPattern(
    Guid TemplateId, string TemplateTitle, int Revision,
    int Inspections, int Failed, QualityRate FailedRate,
    IReadOnlyList<QualityEvidenceRef> Evidence,
    IReadOnlyList<string> Limitations);

public sealed record TrendPoint(
    DateOnly WeekStart, int Inspections, int Failed, QualityRate FailedRate,
    int NcrCount, int ReworkCount);

public sealed record PChartPoint(
    DateOnly WeekStart, int N, int Failed, double? Rate,
    double? CenterLine, double? UpperLimit, double? LowerLimit, bool Signal);

public sealed record PChartResult(
    bool Eligible, IReadOnlyList<string> Reasons, double? CenterLine,
    IReadOnlyList<PChartPoint> Points, int SignalCount, string MethodVersion);

public sealed record PeriodComparison(
    bool Comparable, QualityRate Current, QualityRate Prior,
    double? RateRatio, double? RatioLower, double? RatioUpper,
    IReadOnlyList<string> Limitations);

public sealed record QualityInsightView(
    string InsightKey, string Kind, string ScopeLabel, int OccurrenceCount,
    int AffectedCases, int Denominator, double? Rate, string MethodVersion,
    IReadOnlyList<QualityEvidenceRef> Evidence,
    IReadOnlyList<string> Limitations,
    string? ReviewState, string? Note, Guid? LinkedNcrId, Guid? LinkedActionId,
    DateTimeOffset? LastDetectedAtUtc, bool EvidenceTruncated);

public sealed record QualityLinkOption(Guid Id, string Label, string State);

public sealed record QualityReport(
    QualityWindow Window, DateTimeOffset GeneratedAtUtc, string MethodVersion,
    int RowCap, int StoredInsightCount,
    QualityOverview Overview, QualityCoverage Coverage,
    IReadOnlyList<CriterionPattern> CriterionPatterns,
    IReadOnlyList<NcrPattern> NcrPatterns,
    IReadOnlyList<ReworkPattern> ReworkPatterns,
    IReadOnlyList<WorkcellPattern> Workcells,
    IReadOnlyList<EquipmentPattern> Equipment,
    IReadOnlyList<MaterialPattern> Materials,
    IReadOnlyList<RevisionPattern> Revisions,
    IReadOnlyList<TrendPoint> Trend, PChartResult PChart,
    PeriodComparison PeriodComparison,
    IReadOnlyList<QualityInsightView> Insights,
    IReadOnlyList<QualityLinkOption> NcrOptions,
    IReadOnlyList<QualityLinkOption> ActionOptions,
    IReadOnlyList<string> Limitations);

public sealed record QualityInsightReviewRequest(
    string InsightKey, string State, string? Note,
    Guid? LinkedNcrId, Guid? LinkedActionId);

public sealed record QualityInsightReviewResult(
    Guid InsightId, string InsightKey, string State, string? Note,
    Guid? LinkedNcrId, Guid? LinkedActionId,
    DateTimeOffset FirstDetectedAtUtc, DateTimeOffset UpdatedAtUtc);
