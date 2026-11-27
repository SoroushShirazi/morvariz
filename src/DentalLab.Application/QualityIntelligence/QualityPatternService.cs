// MP26: deterministic quality-pattern report. Every number is derived from
// persisted inspections, observations, NCRs, rework, holds and explicit links.
// Free-text categories are grouped textually; no clinical threshold, root cause
// or causal claim is produced.

using DentalLab.Application.Identity;
using DentalLab.Application.QualityIntelligence.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.QualityIntelligence;

public sealed class QualityPatternService(
    IQualityAnalyticsStore data,
    IQualityInsightStore insights,
    IClock clock)
{
    public const string MethodVersion = "quality-patterns-v1";
    public const int DefaultDays = 90;
    public const int MaxDays = 365;
    public const int RowCap = 5000;
    public const int EvidenceCap = 10;
    public const int InsightCap = 500;
    public const int MinOccurrences = 3;
    public const int MinAffectedCases = 2;
    public const int MinApplicable = 10;
    public const int PChartMinWeeks = 8;
    public const int PChartMinSubgroup = 10;

    public async Task<Result<QualityReport>> GetReportAsync(
        MembershipContext ctx, int days, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read"))
            return Result<QualityReport>.Fail(Errors.Forbidden());
        days = Math.Clamp(days, 7, MaxDays);
        var now = clock.UtcNow;
        var from = now.AddDays(-days);
        var raw = await data.LoadAsync(ctx.OrgId, from, ct);
        var stored = await insights.ListAsync(ctx.OrgId, InsightCap, ct);
        return Result<QualityReport>.Ok(Build(raw, stored, days, from, now));
    }

    internal static QualityReport Build(
        QualityAnalyticsRawData raw, IReadOnlyList<QualityInsight> stored,
        int days, DateTimeOffset from, DateTimeOffset now)
    {
        var cases = raw.Cases.ToDictionary(c => c.CaseId);
        var tasks = raw.Tasks.ToDictionary(t => t.TaskId);
        var operations = raw.Operations.ToDictionary(o => o.OperationId);
        var equipment = raw.Equipment.ToDictionary(e => e.EquipmentId);
        var workcells = raw.Workcells.ToDictionary(w => w.WorkcellId);
        var movements = raw.StockMovements.ToDictionary(m => m.MovementId);
        var items = raw.InventoryItems.ToDictionary(i => i.ItemId);
        var inspections = raw.Inspections;
        var inspectionById = inspections.ToDictionary(i => i.InspectionId);
        var observations = raw.Observations
            .Where(o => inspectionById.ContainsKey(o.InspectionId)).ToList();
        var observationsWithoutInspection = raw.Observations.Count
            - observations.Count;
        var ncrs = raw.Nonconformances;
        var ncrByInspection = ncrs.GroupBy(n => n.InspectionId)
            .ToDictionary(g => g.Key, g => g.ToList());
        var ncrByReworkTask = ncrs.Where(n => n.ReworkTaskId.HasValue)
            .GroupBy(n => n.ReworkTaskId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());
        var observationByInspection = observations.GroupBy(o => o.InspectionId)
            .ToDictionary(g => g.Key, g => g.ToList());

        string CaseNumber(Guid? caseId) =>
            caseId.HasValue && cases.TryGetValue(caseId.Value, out var kase)
                ? kase.CaseNumber : string.Empty;

        QualityEvidenceRef InspectionEvidence(QualityInspection i) =>
            new("inspection", i.InspectionId, i.CaseId, CaseNumber(i.CaseId),
                string.IsNullOrWhiteSpace(i.Reason) ? i.Verdict.ToString() : i.Reason!,
                i.CreatedAtUtc);

        QualityEvidenceRef NcrEvidence(Nonconformance n) =>
            new("ncr", n.NcrId, n.CaseId, CaseNumber(n.CaseId), n.Title, n.CreatedAtUtc);

        QualityEvidenceRef TaskEvidence(ProductionTask t) =>
            new("rework", t.TaskId, t.CaseId, CaseNumber(t.CaseId), t.Title, t.CreatedAtUtc);

        var equipmentToWorkcell = raw.WorkcellLinks
            .GroupBy(l => l.EquipmentId)
            .ToDictionary(g => g.Key, g => g.First().WorkcellId);
        var taskWorkcells = raw.Operations
            .Where(o => o.EquipmentId.HasValue
                && equipmentToWorkcell.ContainsKey(o.EquipmentId.Value))
            .GroupBy(o => o.TaskId)
            .ToDictionary(g => g.Key,
                g => g.Select(o => equipmentToWorkcell[o.EquipmentId!.Value])
                    .Distinct().ToList());

        var passed = inspections.Count(i => i.Verdict == InspectionVerdict.Pass);
        var failed = inspections.Count(i => i.Verdict == InspectionVerdict.Fail);
        var failedRate = QualityStatistics.Rate(failed, passed + failed, "proportion");
        var observationsWithResult = observations.Count(o =>
            o.Result is "Pass" or "Fail");
        var overview = new QualityOverview(
            inspections.Count, passed, failed, failedRate,
            ncrs.Count, ncrs.Count(n => n.Status != NonconformanceStatus.Closed),
            ncrs.Count(n => n.Status == NonconformanceStatus.Closed),
            raw.Tasks.Count(t => t.Kind == ProductionTaskKind.Rework),
            raw.Tasks.Where(t => t.Kind == ProductionTaskKind.Rework)
                .Select(t => t.CaseId).Distinct().Count(),
            raw.Holds.Count(h => h.Status == QualityHoldStatus.Active),
            observations.Count, observationsWithResult,
            observations.Count(o => o.Result is null),
            observations.Count(o => o.EvidenceAssetId is null),
            observations.Where(o => o.Result is "Pass" or "Fail")
                .Select(o => QualityStatistics.NormalizeKey(o.Item)).Distinct().Count(),
            inspections.Count(i => i.TemplateId.HasValue && i.TemplateRevisionNumber.HasValue),
            inspections.Count(i => !i.TemplateId.HasValue || !i.TemplateRevisionNumber.HasValue),
            inspections.Count(i => !observationByInspection.ContainsKey(i.InspectionId)),
            observationsWithoutInspection);

        var coverage = new QualityCoverage(
            inspections.Count == 0 ? QualityReadinessStates.NotInstrumented
                : inspections.Count < MinApplicable ? QualityReadinessStates.InsufficientSample
                : overview.MissingTemplateInspections > 0 || overview.ObservationsMissingResult > 0
                    || overview.ObservationsMissingEvidence > 0
                    || inspections.Count(i => !i.TaskId.HasValue) > 0
                    ? QualityReadinessStates.MeasurableWithLimitations
                    : QualityReadinessStates.Measurable,
            inspections.Count, inspections.Count(i => i.Reason is not null || i.Verdict == InspectionVerdict.Pass),
            overview.MissingTemplateInspections,
            inspections.Count(i => !i.TaskId.HasValue),
            overview.ObservationsMissingResult,
            overview.ObservationsMissingEvidence,
            ncrs.Count(n => string.IsNullOrWhiteSpace(n.Category) || n.Category == "Unknown"),
            ncrs.Count(n => !n.TaskId.HasValue && !n.OperationId.HasValue),
            ncrs.Count(n => !n.EquipmentId.HasValue),
            ncrs.Count(n => !n.MaterialMovementId.HasValue),
            raw.Tasks.Count(t => t.Kind == ProductionTaskKind.Rework
                && !ncrByReworkTask.ContainsKey(t.TaskId)),
            days,
            inspections.Count == 0 ? "No inspections in the selected window."
                : $"Inspections span {inspections.Min(i => i.CreatedAtUtc):yyyy-MM-dd} to {inspections.Max(i => i.CreatedAtUtc):yyyy-MM-dd} UTC.");

        // Free-text observation items, segmented by stamped template revision.
        var criterionPatterns = observations
            .Where(o => o.Result is "Pass" or "Fail")
            .GroupBy(o =>
            {
                var inspection = inspectionById[o.InspectionId];
                return (Key: QualityStatistics.NormalizeKey(o.Item),
                    Template: inspection.TemplateId,
                    Revision: inspection.TemplateRevisionNumber);
            })
            .Select(g =>
            {
                var sample = g.First();
                var inspection = inspectionById[sample.InspectionId];
                var failures = g.Count(o => o.Result == "Fail");
                // "Cases" means cases with the failed occurrence, not every case in the
                // applicable population. The finding is "this item failed in N cases";
                // the denominator already carries the inspected population.
                var affectedCases = g
                    .Where(o => o.Result == "Fail")
                    .Select(o => inspectionById[o.InspectionId].CaseId)
                    .Distinct().Count();
                var evidence = g.Select(o => inspectionById[o.InspectionId])
                    .DistinctBy(i => i.InspectionId)
                    .OrderByDescending(i => i.CreatedAtUtc)
                    .Take(EvidenceCap).Select(InspectionEvidence).ToList();
                var limitations = new List<string>
                {
                    "qualityObservationItemFreeText",
                    "qualityNoTemplateCriterionMapping",
                };
                if (inspection.TemplateId is null)
                    limitations.Add("qualityUntemplatedInspection");
                return new CriterionPattern(
                    sample.Item.Trim(), inspection.TemplateId, inspection.TemplateRevisionNumber,
                    g.Count(), g.Count(o => o.Result == "Pass"), failures,
                    QualityStatistics.Rate(failures, g.Count(), "proportion"),
                    g.Select(o => o.InspectionId).Distinct().Count(),
                    affectedCases,
                    g.Max(o => inspectionById[o.InspectionId].CreatedAtUtc),
                    evidence, limitations);
            })
            .OrderByDescending(p => p.Failed)
            .ThenByDescending(p => p.Applicable)
            .ThenBy(p => p.Item, StringComparer.OrdinalIgnoreCase)
            .Take(100).ToList();

        var ncrPatterns = ncrs
            .GroupBy(n => QualityStatistics.NormalizeKey(
                string.IsNullOrWhiteSpace(n.Category) ? "unknown" : n.Category))
            .Select(g =>
            {
                var first = g.OrderByDescending(n => n.CreatedAtUtc).First();
                var evidence = g.OrderByDescending(n => n.CreatedAtUtc)
                    .Take(EvidenceCap).Select(NcrEvidence).ToList();
                var limitations = new List<string>
                {
                    "qualityCategoryFreeText",
                    "qualityNoRootCauseInference",
                };
                if (g.Any(n => string.IsNullOrWhiteSpace(n.Category) || n.Category == "Unknown"))
                    limitations.Add("qualityMissingCategory");
                return new NcrPattern(
                    string.IsNullOrWhiteSpace(first.Category) ? "Unknown" : first.Category.Trim(),
                    g.Count(), g.Select(n => n.CaseId).Distinct().Count(),
                    g.Where(n => n.OperationId.HasValue).Select(n => n.OperationId!.Value).Distinct().Count(),
                    g.Count(n => n.Status != NonconformanceStatus.Closed),
                    g.Count(n => n.ReworkTaskId.HasValue),
                    g.Count(n => n.EquipmentId.HasValue),
                    g.Count(n => n.MaterialMovementId.HasValue),
                    g.Max(n => n.CreatedAtUtc), evidence, limitations);
            })
            .OrderByDescending(p => p.Count)
            .ThenByDescending(p => p.DistinctCases)
            .ThenBy(p => p.Category, StringComparer.OrdinalIgnoreCase)
            .Take(100).ToList();

        var reworkTasks = raw.Tasks.Where(t => t.Kind == ProductionTaskKind.Rework).ToList();
        var reworkPatterns = reworkTasks
            .GroupBy(t => ncrByReworkTask.TryGetValue(t.TaskId, out var linked) && linked.Count > 0
                ? $"NCR: {linked[0].Category}" : "Unlinked rework")
            .Select(g =>
            {
                var linked = g.Count(t => ncrByReworkTask.ContainsKey(t.TaskId));
                var limitations = new List<string> { "qualityReworkReasonsNotStructured" };
                if (linked < g.Count()) limitations.Add("qualityReworkWithoutNcr");
                return new ReworkPattern(
                    g.Key, g.Count(), g.Select(t => t.CaseId).Distinct().Count(),
                    linked, g.Count() - linked, g.Max(t => t.CreatedAtUtc),
                    g.OrderByDescending(t => t.CreatedAtUtc).Take(EvidenceCap)
                        .Select(TaskEvidence).ToList(),
                    limitations);
            })
            .OrderByDescending(p => p.Count)
            .ThenBy(p => p.Group, StringComparer.OrdinalIgnoreCase)
            .Take(100).ToList();

        var workcellPatterns = inspections
            .Where(i => i.TaskId.HasValue && taskWorkcells.ContainsKey(i.TaskId.Value))
            .GroupBy(i => taskWorkcells[i.TaskId!.Value].First())
            .Where(g => workcells.ContainsKey(g.Key))
            .Select(g =>
            {
                var fail = g.Count(i => i.Verdict == InspectionVerdict.Fail);
                var failCases = g.Where(i => i.Verdict == InspectionVerdict.Fail)
                    .Select(i => i.CaseId).Distinct().Count();
                var limitations = new List<string>
                {
                    "qualityWorkcellViaExplicitEquipmentLink",
                    "qualityNoEmployeePerformance",
                };
                return new WorkcellPattern(
                    g.Key, workcells[g.Key].Name, g.Count(), fail,
                    failCases,
                    QualityStatistics.Rate(fail, g.Count(), "proportion"),
                    g.OrderByDescending(i => i.CreatedAtUtc).Take(EvidenceCap)
                        .Select(InspectionEvidence).ToList(),
                    limitations);
            })
            .OrderByDescending(p => p.Failed)
            .ThenByDescending(p => p.AssociatedInspections)
            .Take(50).ToList();

        var operationsByEquipment = raw.Operations
            .Where(o => o.EquipmentId.HasValue)
            .GroupBy(o => o.EquipmentId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());
        var equipmentPatterns = ncrs
            .Where(n => n.EquipmentId.HasValue)
            .GroupBy(n => n.EquipmentId!.Value)
            .Where(g => equipment.ContainsKey(g.Key))
            .Select(g =>
            {
                var exposure = operationsByEquipment.GetValueOrDefault(g.Key);
                var limitations = new List<string>
                {
                    "qualityEquipmentAssociationNotCause",
                    "qualityUnitsDiffer",
                };
                if (exposure == 0) limitations.Add("qualityNoOperationExposure");
                return new EquipmentPattern(
                    g.Key, equipment[g.Key].Name, equipment[g.Key].Model,
                    g.Count(), g.Select(n => n.CaseId).Distinct().Count(), exposure,
                    exposure == 0 ? null : Math.Round((double)g.Count() / exposure, 3, MidpointRounding.AwayFromZero),
                    g.Max(n => n.CreatedAtUtc),
                    g.OrderByDescending(n => n.CreatedAtUtc).Take(EvidenceCap)
                        .Select(NcrEvidence).ToList(),
                    limitations);
            })
            .OrderByDescending(p => p.NcrCount)
            .ThenByDescending(p => p.DistinctCases)
            .Take(50).ToList();

        var materialPatterns = ncrs
            .Where(n => n.MaterialMovementId.HasValue
                && movements.ContainsKey(n.MaterialMovementId.Value))
            .GroupBy(n =>
            {
                var movement = movements[n.MaterialMovementId!.Value];
                return (Lot: string.IsNullOrWhiteSpace(movement.Lot) ? "Unknown" : movement.Lot.Trim(),
                    Sku: items.TryGetValue(movement.ItemId, out var item) ? item.Sku : null);
            })
            .Select(g =>
            {
                var movementIds = g.Select(n => n.MaterialMovementId!.Value).Distinct().ToList();
                var firstMovement = movements[movementIds[0]];
                var limitations = new List<string>
                {
                    "qualityMaterialAssociationNotCause",
                    "qualityMaterialExposureUnavailable",
                };
                if (firstMovement.Lot is null) limitations.Add("qualityMissingLot");
                return new MaterialPattern(
                    firstMovement.Lot ?? "Unknown", g.Key.Sku, g.Count(),
                    g.Select(n => n.CaseId).Distinct().Count(), movementIds.Count,
                    g.Max(n => n.CreatedAtUtc),
                    g.OrderByDescending(n => n.CreatedAtUtc).Take(EvidenceCap)
                        .Select(NcrEvidence).ToList(),
                    limitations);
            })
            .OrderByDescending(p => p.NcrCount)
            .ThenByDescending(p => p.DistinctCases)
            .Take(50).ToList();

        var revisionPatterns = inspections
            .Where(i => i.TemplateId.HasValue && i.TemplateRevisionNumber.HasValue)
            .GroupBy(i => (TemplateId: i.TemplateId!.Value, Revision: i.TemplateRevisionNumber!.Value))
            .Select(g =>
            {
                var template = raw.Templates.FirstOrDefault(t => t.TemplateId == g.Key.TemplateId);
                var fail = g.Count(i => i.Verdict == InspectionVerdict.Fail);
                var limitations = new List<string> { "qualityRevisionDifferenceNotCause" };
                return new RevisionPattern(
                    g.Key.TemplateId, template?.Title ?? g.Key.TemplateId.ToString(),
                    g.Key.Revision, g.Count(), fail,
                    QualityStatistics.Rate(fail, g.Count(), "proportion"),
                    g.OrderByDescending(i => i.CreatedAtUtc).Take(EvidenceCap)
                        .Select(InspectionEvidence).ToList(),
                    limitations);
            })
            .OrderBy(p => p.TemplateTitle).ThenBy(p => p.Revision)
            .Take(100).ToList();

        var fromDate = DateOnly.FromDateTime(from.UtcDateTime);
        var toDate = DateOnly.FromDateTime(now.UtcDateTime);
        var weekStart = QualityStatistics.WeekStart(fromDate);
        var trend = new List<TrendPoint>();
        for (var week = weekStart; week <= toDate; week = week.AddDays(7))
        {
            var weekEnd = week.AddDays(7);
            var weekInspections = inspections.Where(i =>
            {
                var d = DateOnly.FromDateTime(i.CreatedAtUtc.UtcDateTime);
                return d >= week && d < weekEnd;
            }).ToList();
            var weekFailed = weekInspections.Count(i => i.Verdict == InspectionVerdict.Fail);
            var weekNcrs = ncrs.Count(n =>
            {
                var d = DateOnly.FromDateTime(n.CreatedAtUtc.UtcDateTime);
                return d >= week && d < weekEnd;
            });
            var weekRework = reworkTasks.Count(t =>
            {
                var d = DateOnly.FromDateTime(t.CreatedAtUtc.UtcDateTime);
                return d >= week && d < weekEnd;
            });
            trend.Add(new TrendPoint(week, weekInspections.Count, weekFailed,
                QualityStatistics.Rate(weekFailed, weekInspections.Count, "proportion"),
                weekNcrs, weekRework));
        }

        var pChart = BuildPChart(trend);
        var comparison = BuildComparison(inspections, now, days);

        var computed = new List<QualityInsightView>();
        foreach (var p in criterionPatterns.Where(p =>
            p.Failed >= MinOccurrences && p.DistinctCases >= MinAffectedCases
            && p.Applicable >= MinApplicable))
        {
            computed.Add(Insight(
                $"criterion:{QualityStatistics.Truncate(QualityStatistics.NormalizeKey(p.Item), 120)}:r{p.TemplateRevision?.ToString() ?? "0"}",
                QualityInsightKinds.CriterionRecurrence, p.Item, p.Failed, p.DistinctCases,
                p.Applicable, p.FailedRate.Value, p.Evidence,
                ["qualityAssociationNotCause", "qualityObservationItemFreeText"]));
        }
        foreach (var p in ncrPatterns.Where(p => p.Count >= MinOccurrences && p.DistinctCases >= MinAffectedCases))
        {
            computed.Add(Insight($"ncr:{QualityStatistics.Truncate(QualityStatistics.NormalizeKey(p.Category), 120)}",
                QualityInsightKinds.NcrRecurrence, p.Category, p.Count, p.DistinctCases,
                p.Count, null, p.Evidence,
                ["qualityCategoryFreeText", "qualitySameCategoryNotSameCause"]));
        }
        foreach (var p in reworkPatterns.Where(p => p.Count >= MinOccurrences && p.DistinctCases >= MinAffectedCases))
        {
            computed.Add(Insight($"rework:{QualityStatistics.Truncate(QualityStatistics.NormalizeKey(p.Group), 120)}",
                QualityInsightKinds.ReworkRecurrence, p.Group, p.Count, p.DistinctCases,
                p.Count, null, p.Evidence,
                ["qualityReworkReasonsNotStructured", "qualityNoEmployeeAttribution"]));
        }
        foreach (var p in workcellPatterns.Where(p =>
            p.Failed >= MinOccurrences && p.AssociatedInspections >= MinApplicable))
        {
            computed.Add(Insight($"workcell:{p.WorkcellId}",
                QualityInsightKinds.WorkcellFailure, p.Name, p.Failed, p.DistinctCases,
                p.AssociatedInspections, p.FailedRate.Value, p.Evidence,
                ["qualityWorkcellAssociationNotCause", "qualityNoEmployeePerformance"]));
        }
        foreach (var p in equipmentPatterns.Where(p => p.NcrCount >= MinAffectedCases && p.DistinctCases >= MinAffectedCases))
        {
            computed.Add(Insight($"equipment:{p.EquipmentId}",
                QualityInsightKinds.EquipmentNcr,
                p.Model is null ? p.Name : $"{p.Name} · {p.Model}", p.NcrCount,
                p.DistinctCases, p.OperationsUsingEquipment, p.NcrPerOperation,
                p.Evidence, ["qualityEquipmentAssociationNotCause"]));
        }
        foreach (var p in materialPatterns.Where(p => p.NcrCount >= MinAffectedCases && p.DistinctCases >= MinAffectedCases))
        {
            computed.Add(Insight($"material:{QualityStatistics.Truncate(p.Lot, 120)}",
                QualityInsightKinds.MaterialLotNcr, p.Lot, p.NcrCount, p.DistinctCases,
                0, null, p.Evidence,
                ["qualityMaterialAssociationNotCause", "qualityMaterialExposureUnavailable"]));
        }
        foreach (var group in revisionPatterns
            .Where(p => p.Inspections >= MinApplicable)
            .GroupBy(p => p.TemplateId))
        {
            var ordered = group.OrderBy(p => p.Revision).ToList();
            for (var i = 1; i < ordered.Count; i++)
            {
                var previous = ordered[i - 1];
                var current = ordered[i];
                var evidence = previous.Evidence.Concat(current.Evidence)
                    .OrderByDescending(e => e.OccurredAtUtc).Take(EvidenceCap).ToList();
                var applicable = previous.Inspections + current.Inspections;
                var failedCount = previous.Failed + current.Failed;
                computed.Add(Insight(
                    $"revision:{current.TemplateId}:{previous.Revision}:{current.Revision}",
                    QualityInsightKinds.RevisionDifference,
                    $"{current.TemplateTitle} · r{previous.Revision} → r{current.Revision}",
                    failedCount, 0, applicable,
                    QualityStatistics.Rate(failedCount, applicable, "proportion").Value,
                    evidence,
                    ["qualityRevisionDifferenceNotCause", "qualityNoSpecificationThreshold"]));
            }
        }

        var storedByKey = stored.ToDictionary(s => s.InsightKey, StringComparer.Ordinal);
        var insights = computed
            .Select(v => storedByKey.TryGetValue(v.InsightKey, out var saved)
                ? v with
                {
                    ReviewState = saved.State.ToString(),
                    Note = saved.Note,
                    LinkedNcrId = saved.LinkedNcrId,
                    LinkedActionId = saved.LinkedActionId,
                    LastDetectedAtUtc = saved.LastDetectedAtUtc,
                }
                : v)
            .OrderByDescending(v => v.ReviewState is null ? 0 : 1)
            .ThenByDescending(v => v.OccurrenceCount)
            .ThenBy(v => v.ScopeLabel, StringComparer.OrdinalIgnoreCase)
            .Take(200).ToList();

        var limitations = new List<string>
        {
            "qualityFreeTextCategoryGrouping",
            "qualityObservationItemNotTemplateCriterion",
            "qualityNoClinicalThreshold",
            "qualityNoCausation",
            "qualityNoRootCauseInference",
            "qualityUtcCalendar",
            "qualityHistoricalStateOnly",
        };
        if (raw.Inspections.Count >= RowCap || raw.Observations.Count >= RowCap
            || raw.Nonconformances.Count >= RowCap || raw.Tasks.Count >= RowCap
            || raw.Operations.Count >= RowCap || raw.StockMovements.Count >= RowCap)
            limitations.Add("qualityAnalyticalRowCapReached");
        if (overview.ObservationsWithoutInspectionLink > 0)
            limitations.Add("qualityObservationsWithoutInspectionExcluded");
        if (overview.MissingTemplateInspections > 0)
            limitations.Add("qualityTemplateRevisionCoveragePartial");
        if (equipmentPatterns.Count == 0 && ncrs.Count > 0)
            limitations.Add("qualityEquipmentLinkageAbsent");
        if (materialPatterns.Count == 0 && ncrs.Count > 0)
            limitations.Add("qualityMaterialLinkageAbsent");

        var ncrOptions = ncrs.OrderByDescending(n => n.CreatedAtUtc).Take(50)
            .Select(n => new QualityLinkOption(n.NcrId,
                $"{n.Category} · {n.Title}", n.Status.ToString())).ToList();
        var actionOptions = raw.CorrectiveActions.OrderByDescending(a => a.CreatedAtUtc).Take(50)
            .Select(a => new QualityLinkOption(a.ActionId, a.Title, a.Status.ToString())).ToList();

        return new QualityReport(
            new QualityWindow(days, from, now), now, MethodVersion, RowCap,
            stored.Count, overview, coverage, criterionPatterns, ncrPatterns,
            reworkPatterns, workcellPatterns, equipmentPatterns, materialPatterns,
            revisionPatterns, trend, pChart, comparison, insights,
            ncrOptions, actionOptions, limitations);
    }

    private static QualityInsightView Insight(
        string key, string kind, string scope, int occurrences, int cases,
        int denominator, double? rate, IReadOnlyList<QualityEvidenceRef> evidence,
        IReadOnlyList<string> limitations)
    {
        var distinct = evidence.DistinctBy(e => (e.Type, e.Id)).ToList();
        return new QualityInsightView(
            key, kind, scope, occurrences, cases, denominator, rate, MethodVersion,
            distinct.Take(EvidenceCap).ToList(),
            limitations, null, null, null, null, null, distinct.Count > EvidenceCap);
    }

    private static PChartResult BuildPChart(IReadOnlyList<TrendPoint> trend)
    {
        var eligible = trend.Where(p => p.Inspections >= PChartMinSubgroup).ToList();
        var reasons = new List<string>();
        if (eligible.Count < PChartMinWeeks) reasons.Add("qualityPChartInsufficientWeeks");
        if (eligible.Count > 0 && eligible.Sum(p => p.Inspections) == 0)
            reasons.Add("qualityPChartNoDenominator");
        if (reasons.Count > 0)
            return new PChartResult(false, reasons, null, [], 0, MethodVersion);
        var totalN = eligible.Sum(p => p.Inspections);
        var totalFailed = eligible.Sum(p => p.Failed);
        var center = (double)totalFailed / totalN;
        var points = new List<PChartPoint>();
        var signals = 0;
        foreach (var point in eligible)
        {
            var sigma = Math.Sqrt(center * (1 - center) / point.Inspections);
            var ucl = Math.Min(1, center + 3 * sigma);
            var lcl = Math.Max(0, center - 3 * sigma);
            var rate = (double)point.Failed / point.Inspections;
            var signal = rate > ucl || rate < lcl;
            if (signal) signals++;
            points.Add(new PChartPoint(point.WeekStart, point.Inspections, point.Failed,
                Math.Round(rate, 4, MidpointRounding.AwayFromZero),
                Math.Round(center, 4, MidpointRounding.AwayFromZero),
                Math.Round(ucl, 4, MidpointRounding.AwayFromZero),
                Math.Round(lcl, 4, MidpointRounding.AwayFromZero), signal));
        }
        return new PChartResult(true, [], Math.Round(center, 4, MidpointRounding.AwayFromZero),
            points, signals, MethodVersion);
    }

    private static PeriodComparison BuildComparison(
        IReadOnlyList<QualityInspection> inspections, DateTimeOffset now, int days)
    {
        if (days < 56)
            return new PeriodComparison(false,
                QualityStatistics.Rate(0, 0, "proportion"),
                QualityStatistics.Rate(0, 0, "proportion"), null, null, null,
                ["qualityComparisonWindowTooShort"]);
        var currentFrom = now.AddDays(-28);
        var priorFrom = now.AddDays(-56);
        var current = inspections.Where(i => i.CreatedAtUtc >= currentFrom).ToList();
        var prior = inspections.Where(i => i.CreatedAtUtc >= priorFrom
            && i.CreatedAtUtc < currentFrom).ToList();
        var currentFailed = current.Count(i => i.Verdict == InspectionVerdict.Fail);
        var priorFailed = prior.Count(i => i.Verdict == InspectionVerdict.Fail);
        var currentRate = QualityStatistics.Rate(currentFailed, current.Count, "proportion");
        var priorRate = QualityStatistics.Rate(priorFailed, prior.Count, "proportion");
        var (ratio, lower, upper) = QualityStatistics.RateRatio(currentRate, priorRate);
        var limitations = new List<string> { "qualityPeriodComparisonNotCause" };
        if (current.Count == 0 || prior.Count == 0)
            limitations.Add("qualityPeriodComparisonMissingDenominator");
        if (current.Count < MinApplicable || prior.Count < MinApplicable)
            limitations.Add("qualityPeriodComparisonSmallSample");
        return new PeriodComparison(current.Count > 0 && prior.Count > 0,
            currentRate, priorRate, ratio, lower, upper, limitations);
    }
}
