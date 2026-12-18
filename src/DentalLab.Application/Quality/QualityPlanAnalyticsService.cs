// Module 07: quality analytics and command-center read model. Every metric is
// computed from owned quality records (no fabricated targets) with explicit
// definitions and excluded-value rules.

using DentalLab.Application.Identity;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality;

public sealed class QualityPlanAnalyticsService(
    IAdvancedQualityStore store,
    IQualityReleaseStore releases,
    QualityPlanInspectionService inspections,
    QualityPlanNonconformanceService ncrs,
    QualityPlanHoldService holds,
    IClock clock)
{
    public async Task<Result<QualityAnalyticsOverviewView>> GetAnalyticsAsync(
        MembershipContext ctx, DateTimeOffset? fromUtc = null, DateTimeOffset? toUtc = null,
        CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<QualityAnalyticsOverviewView>.Fail(Errors.Forbidden());
        var now = clock.UtcNow;
        var to = toUtc ?? now;
        var from = fromUtc ?? to.AddDays(-30);
        if (from > to)
            return Result<QualityAnalyticsOverviewView>.Fail(Errors.Validation(
                "Analytics range start must not be after range end."));
        if (to - from > TimeSpan.FromDays(1095))
            return Result<QualityAnalyticsOverviewView>.Fail(Errors.Validation(
                "Analytics range is limited to 1095 days."));

        var inspectionRows = await store.ListInspectionsForAnalyticsAsync(ctx.OrgId, from, to, ct);
        var ncrRows = await store.ListNcrsForAnalyticsAsync(ctx.OrgId, from, to, ct);
        var plans = await store.ListPlansAsync(ctx.OrgId, null, null, ct);
        var templates = await store.ListTemplatesAsync(ctx.OrgId, null, null, ct);
        var activeHolds = await store.ListAllBlockingHoldsAsync(ctx.OrgId, ct);
        var planById = plans.ToDictionary(p => p.PlanId);
        var publishedVersionsByPlan = new Dictionary<Guid, int>();
        foreach (var plan in plans)
        {
            var versions = await store.ListPlanVersionsAsync(ctx.OrgId, plan.PlanId, ct);
            publishedVersionsByPlan[plan.PlanId] = versions.Count(v => v.Status == QualityPlanStatus.Published);
        }

        static bool IsCancelled(QualityPlanInspection i) =>
            i.Status is QualityInspectionStatus.Cancelled or QualityInspectionStatus.Superseded;
        static bool IsPassed(QualityPlanInspection i) => i.Status == QualityInspectionStatus.Passed;
        static bool IsConditional(QualityPlanInspection i) => i.Status == QualityInspectionStatus.ConditionallyAccepted;
        static bool IsFailed(QualityPlanInspection i) => i.Status == QualityInspectionStatus.Failed;
        static bool IsReview(QualityPlanInspection i) => i.Status is QualityInspectionStatus.Submitted
            or QualityInspectionStatus.UnderReview or QualityInspectionStatus.OnHold;
        static bool IsIncomplete(QualityPlanInspection i) => i.Status is QualityInspectionStatus.Draft
            or QualityInspectionStatus.Assigned or QualityInspectionStatus.InProgress;

        var totalInspections = inspectionRows.Count;
        var passedInspections = inspectionRows.Count(IsPassed);
        var failedInspections = inspectionRows.Count(IsFailed);
        var conditionalInspections = inspectionRows.Count(IsConditional);
        var reviewInspections = inspectionRows.Count(IsReview);
        var incompleteInspections = inspectionRows.Count(IsIncomplete);
        var cancelledInspections = inspectionRows.Count(IsCancelled);
        var effectiveTotal = totalInspections - cancelledInspections;
        var passRate = effectiveTotal > 0
            ? Math.Round((passedInspections + conditionalInspections) * 100m / effectiveTotal, 2) : 0m;
        var openNcrs = ncrRows.Where(n => n.Status is not (QualityPlanNonconformanceStatus.Closed
            or QualityPlanNonconformanceStatus.Cancelled)).ToList();
        var criticalNcrs = ncrRows.Count(n => string.Equals(n.Severity, "Critical", StringComparison.OrdinalIgnoreCase));

        // Measurement statistics (exact normalized decimal values; no rounding of raw measurements).
        var measurementRows = new List<(string FieldCode, string FieldLabel, string Unit, decimal Value, string Status)>();
        var excludedByField = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var inspection in inspectionRows)
        {
            var results = await store.ListResultsAsync(ctx.OrgId, inspection.InspectionId, ct);
            foreach (var r in results.Where(x => x.FieldType == QualityFieldTypes.NumericMeasurement))
            {
                if (r.NormalizedValue.HasValue && r.Status is not (QualityDecisionEngine.FieldInvalid
                    or QualityDecisionEngine.FieldMissing or QualityDecisionEngine.FieldSkipped))
                {
                    measurementRows.Add((r.FieldCode, r.FieldLabel, r.NormalizedUnit ?? string.Empty,
                        r.NormalizedValue.Value, r.Status ?? string.Empty));
                }
                else
                {
                    excludedByField[r.FieldCode] = excludedByField.GetValueOrDefault(r.FieldCode) + 1;
                }
            }
        }
        var measurementStats = measurementRows
            .GroupBy(m => (Code: m.FieldCode.ToUpperInvariant(), Unit: m.Unit.ToUpperInvariant()))
            .Select(g =>
            {
                var values = g.Select(x => x.Value).OrderBy(x => x).ToList();
                decimal? median = values.Count == 0 ? null
                    : values.Count % 2 == 1 ? values[values.Count / 2]
                    : Math.Round((values[values.Count / 2 - 1] + values[values.Count / 2]) / 2m, 4);
                var excluded = excludedByField.GetValueOrDefault(g.First().FieldCode);
                return new MeasurementStatsView(
                    g.First().FieldCode, g.First().FieldLabel, g.First().Unit, values.Count,
                    g.Count(x => x.Status == QualityDecisionEngine.FieldFail),
                    values.Count == 0 ? null : values.Min(),
                    values.Count == 0 ? null : values.Max(),
                    values.Count == 0 ? null : Math.Round(values.Average(), 4),
                    median,
                    excluded > 0 ? ["invalid-or-missing-values-excluded"] : []);
            })
            .OrderBy(x => x.FieldCode).ThenBy(x => x.Unit).ToList();

        var metrics = new List<AnalyticsMetricView>
        {
            new("total-inspections", "analytics.metric.totalInspections", totalInspections, "inspections",
                "quality.plan-inspections", "count(all inspections created in the selected window)", "selected-window"),
            new("passed-inspections", "analytics.metric.passedInspections", passedInspections, "inspections",
                "quality.plan-inspections", "count(inspections with server decision Passed)", "selected-window"),
            new("failed-inspections", "analytics.metric.failedInspections", failedInspections, "inspections",
                "quality.plan-inspections", "count(inspections with server decision Failed)", "selected-window"),
            new("inspection-pass-rate", "analytics.metric.passRate", passRate, "percent",
                "quality.plan-inspections", "(Passed + ConditionallyAccepted) / (Total - Cancelled/Superseded) * 100", "selected-window"),
            new("conditional-acceptances", "analytics.metric.conditionalAcceptances", conditionalInspections, "inspections",
                "quality.plan-inspections", "count(inspections ConditionallyAccepted)", "selected-window"),
            new("awaiting-review", "analytics.metric.awaitingReview", reviewInspections, "inspections",
                "quality.plan-inspections", "count(Submitted + UnderReview + OnHold)", "selected-window"),
            new("incomplete-inspections", "analytics.metric.incompleteInspections", incompleteInspections, "inspections",
                "quality.plan-inspections", "count(Draft + Assigned + InProgress)", "selected-window"),
            new("nonconformances", "analytics.metric.nonconformances", ncrRows.Count, "nonconformances",
                "quality.plan-nonconformances", "count(all plan nonconformances created in the selected window)", "selected-window"),
            new("open-nonconformances", "analytics.metric.openNonconformances", openNcrs.Count, "nonconformances",
                "quality.plan-nonconformances", "count(status not Closed/Cancelled)", "selected-window"),
            new("critical-nonconformances", "analytics.metric.criticalNonconformances", criticalNcrs, "nonconformances",
                "quality.plan-nonconformances", "count(severity = Critical)", "selected-window"),
            new("active-plan-holds", "analytics.metric.activePlanHolds", activeHolds.Count, "holds",
                "quality.plan-holds", "count(blocking hold status at generation time)", "as-of-now"),
            new("published-plans", "analytics.metric.publishedPlans",
                plans.Count(p => p.Status == QualityPlanStatus.Published), "plans",
                "quality.plans", "count(quality plans with Published status)", "as-of-now"),
            new("published-templates", "analytics.metric.publishedTemplates",
                templates.Count(t => t.Status == QualityInspectionTemplateStatus.Published), "templates",
                "quality.plan-templates", "count(inspection templates with Published status)", "as-of-now"),
            new("out-of-tolerance-measurements", "analytics.metric.outOfTolerance",
                measurementStats.Sum(x => x.OutOfToleranceCount), "measurements",
                "quality.plan-inspection-results", "count(normalized measurements with Fail status)", "selected-window")
        };

        var byStage = inspectionRows
            .GroupBy(i => i.StageCode, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var total = g.Count();
                var passed = g.Count(IsPassed);
                var failed = g.Count(IsFailed);
                var review = g.Count(IsReview);
                var incomplete = g.Count(IsIncomplete);
                var conditional = g.Count(IsConditional);
                var cancelled = g.Count(IsCancelled);
                var denom = total - cancelled;
                double? rate = denom > 0 ? (double)Math.Round((passed + conditional) * 100m / denom, 2) : null;
                return new StageAnalyticsRowView(g.Key, g.First().StageName, total, passed, failed,
                    review, incomplete, conditional, cancelled, rate);
            })
            .OrderByDescending(x => x.Total).ThenBy(x => x.StageCode).ToList();

        var byPlan = inspectionRows
            .GroupBy(i => i.PlanId)
            .Select(g =>
            {
                planById.TryGetValue(g.Key, out var plan);
                return new PlanAnalyticsRowView(g.Key, plan?.Code ?? "?", plan?.Name ?? "?",
                    g.Count(), g.Count(IsPassed), g.Count(IsFailed), g.Count(IsReview),
                    g.Count(IsIncomplete), g.Count(IsConditional));
            })
            .OrderByDescending(x => x.Total).ThenBy(x => x.PlanCode).ToList();

        var byCategory = ncrRows
            .GroupBy(n => n.Category, StringComparer.OrdinalIgnoreCase)
            .Select(g => new NcrAnalyticsRowView(g.Key, g.Count(),
                g.Count(n => n.Status is not (QualityPlanNonconformanceStatus.Closed or QualityPlanNonconformanceStatus.Cancelled)),
                g.Count(n => n.Status == QualityPlanNonconformanceStatus.ReworkRequired),
                g.Count(n => n.Status == QualityPlanNonconformanceStatus.Closed)))
            .OrderByDescending(x => x.Total).ThenBy(x => x.Key).ToList();

        var bySeverity = ncrRows
            .GroupBy(n => n.Severity, StringComparer.OrdinalIgnoreCase)
            .Select(g => new SeverityAnalyticsRowView(g.Key, g.Count()))
            .OrderByDescending(x => x.Total).ThenBy(x => x.Severity).ToList();

        var coverage = new List<PlanCoverageRowView>();
        foreach (var plan in plans)
        {
            var planInspections = inspectionRows.Where(i => i.PlanId == plan.PlanId).ToList();
            var planInspectionIds = planInspections.Select(i => i.InspectionId).ToHashSet();
            var caseIds = planInspections.Select(i => i.CaseId).ToHashSet();
            coverage.Add(new PlanCoverageRowView(plan.PlanId, plan.Code, plan.Name,
                publishedVersionsByPlan.GetValueOrDefault(plan.PlanId),
                planInspections.Count, planInspections.Count(IsPassed),
                planInspections.Count(i => !IsPassed(i) && !IsFailed(i) && !IsCancelled(i) && !IsConditional(i)),
                activeHolds.Count(h => caseIds.Contains(h.CaseId)),
                ncrRows.Count(n => n.InspectionId.HasValue && planInspectionIds.Contains(n.InspectionId.Value)
                    && n.Status is not (QualityPlanNonconformanceStatus.Closed or QualityPlanNonconformanceStatus.Cancelled))));
        }

        var definitions = new List<string>
        {
            "All metrics are computed from live quality-owned records in the selected UTC window; no target or benchmark is implied.",
            "Pass rate counts Passed and valid ConditionallyAccepted inspections over all non-cancelled inspections.",
            "Open nonconformances are any plan NCR not Closed or Cancelled.",
            "Measurement statistics use normalized exact decimal values grouped by field and canonical unit; invalid, missing and skipped measurements are excluded and counted per field."
        };
        return Result<QualityAnalyticsOverviewView>.Ok(new QualityAnalyticsOverviewView(
            from, to, now, metrics, byStage, byPlan, byCategory, bySeverity, measurementStats, coverage, definitions));
    }

    public async Task<Result<QualityCommandCenterOverviewView>> GetCommandCenterAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<QualityCommandCenterOverviewView>.Fail(Errors.Forbidden());
        var now = clock.UtcNow;
        var plans = await store.ListPlansAsync(ctx.OrgId, null, null, ct);
        var templates = await store.ListTemplatesAsync(ctx.OrgId, null, null, ct);
        var allInspections = await store.SearchInspectionsAsync(ctx.OrgId, null, null, null, null, null,
            null, null, 1, 1, ct);
        var incompleteCount = await CountInspectionsAsync(ctx.OrgId, "Incomplete", ct);
        var reviewCount = await CountInspectionsAsync(ctx.OrgId, "AwaitingReview", ct);
        var failedCount = await CountInspectionsAsync(ctx.OrgId, "Failed", ct);
        var passedCount = await CountInspectionsAsync(ctx.OrgId, "Passed", ct);
        var draftInspections = incompleteCount;
        var holdsResult = await holds.ListAsync(ctx, status: null, blockingOnly: true, page: 1, pageSize: 20, ct: ct);
        var activeHolds = holdsResult.IsSuccess ? holdsResult.Value.Items : [];
        var activeHoldCount = holdsResult.IsSuccess ? holdsResult.Value.Total : 0;
        var openStatuses = new[]
        {
            QualityPlanNonconformanceStatus.Open, QualityPlanNonconformanceStatus.UnderReview,
            QualityPlanNonconformanceStatus.DispositionPending, QualityPlanNonconformanceStatus.ReworkRequired,
            QualityPlanNonconformanceStatus.RetestRequired, QualityPlanNonconformanceStatus.Rejected
        };
        var openNcrCount = 0;
        var reworkCount = 0;
        var reinspectionCount = 0;
        foreach (var status in openStatuses)
        {
            var (_, total) = await store.SearchNcrsAsync(ctx.OrgId, null, null, status.ToString(), null, 1, 1, ct);
            openNcrCount += total;
            if (status == QualityPlanNonconformanceStatus.ReworkRequired) reworkCount = total;
            if (status == QualityPlanNonconformanceStatus.RetestRequired) reinspectionCount = total;
        }
        // Display open nonconformances (first page, then filter).
        var (ncrPage, _) = await store.SearchNcrsAsync(ctx.OrgId, null, null, null, null, 1, 200, ct);
        var openNcrRows = ncrPage.Where(n => n.Status is not (QualityPlanNonconformanceStatus.Closed
            or QualityPlanNonconformanceStatus.Cancelled)).Take(20).ToList();
        var openNcrViews = await ncrs.ToViewsAsync(ctx.OrgId, openNcrRows, ct);

        var (allInspectionRows, _) = await store.SearchInspectionsAsync(ctx.OrgId, null, null, null, null,
            null, null, null, 1, 200, ct);
        var upcomingRows = allInspectionRows
            .Where(i => i.Status is QualityInspectionStatus.Draft or QualityInspectionStatus.Assigned
                or QualityInspectionStatus.InProgress)
            .OrderBy(i => i.DueDateUtc ?? DateTimeOffset.MaxValue).ThenBy(i => i.CreatedAtUtc)
            .Take(10).ToList();
        var upcoming = await inspections.MapListItemsAsync(ctx.OrgId, upcomingRows, ct);
        var (reviewRows, _) = await store.SearchInspectionsAsync(ctx.OrgId, null, null, null,
            "AwaitingReview", null, null, null, 1, 20, ct);
        var review = await inspections.MapListItemsAsync(ctx.OrgId, reviewRows, ct);

        var (_, pendingReleases) = await releases.SearchAsync(ctx.OrgId, "Pending", null, 1, 1, ct);
        var definitions = new List<string>
        {
            "Counts are computed live from quality plan, inspection, hold, nonconformance and release records.",
            "Draft inspections include Draft, Assigned and InProgress.",
            "Awaiting review includes Submitted, UnderReview and OnHold.",
            "Open nonconformances include every plan NCR not Closed or Cancelled."
        };
        return Result<QualityCommandCenterOverviewView>.Ok(new QualityCommandCenterOverviewView(
            now, plans.Count, plans.Count(p => p.Status == QualityPlanStatus.Published),
            templates.Count(t => t.Status == QualityInspectionTemplateStatus.Published),
            plans.Count(p => p.Status == QualityPlanStatus.Draft), allInspections.Total, draftInspections,
            reviewCount, failedCount, passedCount, activeHoldCount, openNcrCount, reworkCount,
            reinspectionCount, pendingReleases, upcoming, review, activeHolds, openNcrViews, definitions));
    }

    private async Task<int> CountInspectionsAsync(Guid orgId, string status, CancellationToken ct)
    {
        var (_, total) = await store.SearchInspectionsAsync(orgId, null, null, null, status, null,
            null, null, 1, 1, ct);
        return total;
    }
}
