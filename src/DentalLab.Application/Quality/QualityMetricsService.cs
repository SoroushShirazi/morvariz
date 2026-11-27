// Batch87: evidence-based quality metrics. Every metric states its unit,
// source, window, and exclusions; rates always name their denominator.
// No technician ranking, no targets, no compliance percentages.

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality;

public sealed record QualityMetricCount(string Code, int Count);

/// <summary>One evidence-based metric. `Label`/`Unit`/`Basis`/`Window`/
/// `Exclusions` remain the English payload; the code fields plus
/// `BasisArgs`/`Counts` let the client localize every fixed sentence while
/// leaving the measured numbers and recorded names untouched.</summary>
public sealed record QualityMetric(
    string Key, string Label, string Value, string Unit, string Basis,
    string Window, string Exclusions,
    string LabelCode, string UnitCode, string BasisCode, string WindowCode,
    string ExclusionsCode,
    IReadOnlyList<string>? BasisArgs = null,
    IReadOnlyList<QualityMetricCount>? Counts = null);

public sealed class QualityMetricsService(
    IQualityInspectionStore inspections,
    IInspectionObservationStore observations,
    INonconformanceStore ncrs,
    ICorrectiveActionStore actions,
    IQualityHoldStore holds,
    IProductionTaskStore tasks)
{
    public async Task<Result<IReadOnlyList<QualityMetric>>> GetAsync(
        MembershipContext ctx, int days, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<IReadOnlyList<QualityMetric>>.Fail(Errors.Forbidden());
        days = Math.Clamp(days, 1, 365);
        var since = DateTimeOffset.UtcNow.AddDays(-days);
        var window = $"last {days} day(s), inspections by CreatedAtUtc; point-in-time counts are current as of read";

        var recent = (await inspections.ListRecentAsync(ctx.OrgId, 200, ct))
            .Where(i => i.CreatedAtUtc >= since).ToList();
        var failed = recent.Count(i => i.Verdict == Domain.Cases.InspectionVerdict.Fail);
        var passed = recent.Count(i => i.Verdict == Domain.Cases.InspectionVerdict.Pass);

        var openNcrs = await ncrs.ListOpenAsync(ctx.OrgId, 200, ct);
        var reworkPage = await tasks.SearchAsync(ctx.OrgId, null, null, false, null, "Rework",
            false, default, null, null, 1, 1, ct);

        var missingEvidence = 0;
        var scanned = 0;
        foreach (var i in recent.Take(200))
        {
            scanned++;
            var obs = await observations.ListForInspectionAsync(ctx.OrgId, i.InspectionId, ct);
            if (obs.Count > 0 && obs.Any(o => o.EvidenceAssetId is null)) missingEvidence++;
        }

        var openActions = await actions.ListOpenAsync(ctx.OrgId, 200, ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var overdue = openActions.Count(a => a.DueDate.HasValue && a.DueDate.Value < today
            && a.Status != CorrectiveActionStatus.Closed);

        var activeHolds = (await holds.ListRecentAsync(ctx.OrgId, 200, ct))
            .Count(h => h.Status == QualityHoldStatus.Active);

        var metrics = new List<QualityMetric>
        {
            new("inspections.total", "Inspections recorded", recent.Count.ToString(), "inspections",
                "rows in QualityInspections (org scope)", window, "capped at 200 most recent rows",
                "inspections-total", "inspections", "inspections-total", "last-days", "cap200-recent"),
            new("inspections.pass", "Passed inspections", passed.ToString(), "inspections",
                "verdict = Pass", window, "same cap",
                "inspections-pass", "inspections", "inspections-pass", "last-days", "same-cap"),
            new("inspections.fail", "Failed inspections", failed.ToString(), "inspections",
                "verdict = Fail", window, "same cap",
                "inspections-fail", "inspections", "inspections-fail", "last-days", "same-cap"),
            new("inspections.fail-rate", "Fail rate", recent.Count == 0 ? "n/a" : $"{(100.0 * failed / recent.Count):F1}%",
                "percent", "failed ÷ total inspections in window (denominator shown)", window,
                "undefined when no inspections in window",
                "inspections-fail-rate", "percent", "inspections-fail-rate", "last-days",
                "not-defined-empty"),
            new("ncr.open", "Open nonconformances", openNcrs.Count.ToString(), "records",
                "status ≠ Closed", "current", "capped at 200 oldest-open",
                "ncr-open", "records", "ncr-open", "current", "open-cap"),
            new("ncr.open.by-status", "Open NCRs by status",
                string.Join("; ", openNcrs.GroupBy(n => n.Status).OrderBy(g => g.Key).Select(g => $"{g.Key}={g.Count()}")),
                "counts", "grouped open nonconformances", "current", "empty when none open",
                "ncr-open-by-status", "counts", "ncr-by-status", "current", "empty-when-none",
                Counts: openNcrs.GroupBy(n => n.Status).OrderBy(g => g.Key)
                    .Select(g => new QualityMetricCount(g.Key.ToString(), g.Count())).ToArray()),
            new("rework.total", "Rework tasks (all time)", reworkPage.Total.ToString(), "tasks",
                "ProductionTask kind = Rework (org scope, exact total)", "all time", "none",
                "rework-total", "tasks", "rework-total", "all-time", "none"),
            new("observations.missing-evidence", "Inspections with observations lacking evidence",
                missingEvidence.ToString(), "inspections",
                $"inspections with ≥1 observation and ≥1 observation without evidence file (scanned {scanned})",
                window, "scan capped at 200 inspections; inspections without observations excluded",
                "missing-evidence", "inspections", "missing-evidence", "last-days", "scan-cap",
                BasisArgs: new[] { scanned.ToString() }),
            new("actions.overdue", "Overdue corrective actions", overdue.ToString(), "actions",
                "due date passed and not closed", "current", "capped at 200 open actions; undated actions excluded",
                "actions-overdue", "actions", "actions-overdue", "current", "actions-cap"),
            new("holds.active", "Active quality holds", activeHolds.ToString(), "holds",
                "status = Active", "current", "capped at 200 recent holds",
                "holds-active", "holds", "holds-active", "current", "holds-cap"),
        };
        return Result<IReadOnlyList<QualityMetric>>.Ok(metrics);
    }
}
