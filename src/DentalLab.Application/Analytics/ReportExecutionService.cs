// Feature 44: saved-report execution. A saved report is a validated definition
// ({reportType, dimension, filters}); executing it runs the SAME canonical
// analytics services the dashboards use — never a duplicated formula — and
// returns a serializable snapshot. Window/dimension filters come from the
// validated FiltersJson; the caller's branch scope (Feature 43) applies.

using System.Text.Json;
using DentalLab.Application.Analytics.Ports;
using DentalLab.Application.Identity;
using DentalLab.Domain.Analytics;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Analytics;

public sealed record ReportFilters(
    Guid? BranchId, Guid? ClinicId, Guid? SupplierId, string? Status,
    DateOnly? From, DateOnly? To);

public sealed record ExecutedSection(string Name, JsonElement Data);

public sealed record ExecutedReport(
    Guid ReportId, string Name, string ReportType, string? Dimension,
    ReportFilters Filters, DateTimeOffset GeneratedAtUtc, int MetricVersion,
    string Note, IReadOnlyList<ExecutedSection> Sections);

public sealed class ReportExecutionService(
    ISavedReportStore reports,
    ExecutiveService executive,
    ProductionAnalyticsService production,
    QualityAnalyticsService quality,
    MaterialAnalyticsService material,
    FinanceAnalyticsService finance,
    ClinicAnalyticsService clinics,
    SupplyAnalyticsService suppliers,
    BranchAnalyticsService branches,
    IClock clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static Result<ReportFilters> ParseFilters(string filtersJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(filtersJson) ? "{}" : filtersJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return Result<ReportFilters>.Fail(Errors.Validation("Filters must be a JSON object."));
            Guid? GuidOrNull(string name) =>
                doc.RootElement.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String &&
                Guid.TryParse(el.GetString(), out var g) ? g : null;
            DateOnly? DateOrNull(string name) =>
                doc.RootElement.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String &&
                DateOnly.TryParse(el.GetString(), out var d) ? d : null;
            string? StrOrNull(string name) =>
                doc.RootElement.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String
                    ? el.GetString()?.Trim() : null;
            var from = DateOrNull("from");
            var to = DateOrNull("to");
            if (from.HasValue && to.HasValue && from > to)
                return Result<ReportFilters>.Fail(Errors.Validation("Filter 'from' must not be after 'to'."));
            return Result<ReportFilters>.Ok(new ReportFilters(
                GuidOrNull("branchId"), GuidOrNull("clinicId"), GuidOrNull("supplierId"),
                StrOrNull("status"), from, to));
        }
        catch (JsonException)
        {
            return Result<ReportFilters>.Fail(Errors.Validation("Filters must be valid JSON."));
        }
    }

    /// <summary>Executes a saved definition with the caller's permissions.
    /// Branch-scoped members execute within their own branch regardless of the
    /// saved filter. Read access (owner, shared, or reports.view) is required.</summary>
    public async Task<Result<ExecutedReport>> ExecuteAsync(
        MembershipContext ctx, Guid reportId, CancellationToken ct = default)
    {
        var access = await LoadReadableAsync(ctx, reportId, ct);
        if (access.IsFailure) return Result<ExecutedReport>.Fail(access.Error);
        var (report, filters) = access.Value;
        return await ExecuteDefinitionAsync(ctx, report, filters, ct);
    }

    internal async Task<Result<(SavedReport Report, ReportFilters Filters)>> LoadReadableAsync(
        MembershipContext ctx, Guid reportId, CancellationToken ct)
    {
        var report = await reports.GetAsync(reportId, ct);
        if (report is null || report.OrgId != ctx.OrgId)
            return Result<(SavedReport, ReportFilters)>.Fail(Errors.NotFound("report", reportId.ToString()));
        // Owner, shared-to-organization, or a manager. `reports.view` alone
        // never reveals another member's private report.
        if (report.OwnerMembershipId != ctx.MembershipId && !report.IsShared && !ctx.Has("users.manage"))
            return Result<(SavedReport, ReportFilters)>.Fail(Errors.Forbidden());
        var parsed = ParseFilters(report.FiltersJson);
        if (parsed.IsFailure) return Result<(SavedReport, ReportFilters)>.Fail(parsed.Error);
        var filters = parsed.Value;
        // Feature 43: a branch-scoped member executes within their branch only.
        if (ctx.BranchId.HasValue)
            filters = filters with { BranchId = ctx.BranchId.Value };
        return Result<(SavedReport, ReportFilters)>.Ok((report, filters));
    }

    internal async Task<Result<ExecutedReport>> ExecuteDefinitionAsync(
        MembershipContext ctx, SavedReport report, ReportFilters filters, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var from = filters.From ?? today.AddDays(-30);
        var to = filters.To ?? today;
        var windowDays = Math.Clamp(to.DayNumber - from.DayNumber + 1, 1, 366);
        var sections = new List<ExecutedSection>();
        var notes = new List<string>();

        async Task<bool> Add<T>(string name, Task<Result<T>> task)
        {
            var outcome = await task;
            if (outcome.IsFailure)
            {
                // Permission or scope gates surface as unavailable sections,
                // never as leaks or silent omissions.
                sections.Add(new ExecutedSection(name, JsonDocument.Parse(
                    $"{{\"unavailable\":{JsonSerializer.Serialize(outcome.Error.Message, JsonOptions)}}}").RootElement));
                notes.Add($"{name}: {outcome.Error.Code}");
                return false;
            }
            sections.Add(new ExecutedSection(name,
                JsonSerializer.SerializeToElement(outcome.Value, JsonOptions)));
            return true;
        }

        switch (report.ReportType)
        {
            case ReportTypes.Executive:
                await Add("executive", executive.GetAsync(ctx, ct));
                break;
            case ReportTypes.Production:
                await Add("tasks-by-state", production.TasksByStateAsync(ctx, filters.BranchId, ct));
                await Add("throughput", production.ThroughputAsync(ctx, windowDays, ct));
                await Add("cycle-times", production.CycleTimesAsync(ctx, windowDays, ct));
                notes.Add($"Window {from:yyyy-MM-dd}..{to:yyyy-MM-dd} ({windowDays}d).");
                break;
            case ReportTypes.Quality:
                await Add("open-nonconformances", quality.OpenNonconformancesAsync(ctx, ct));
                await Add("observation-coverage", quality.ObservationCoverageAsync(ctx, windowDays, ct));
                notes.Add($"Window {from:yyyy-MM-dd}..{to:yyyy-MM-dd} ({windowDays}d).");
                break;
            case ReportTypes.Material:
                await Add("stock-by-warehouse", material.StockByWarehouseAsync(ctx, ct));
                await Add("consumption", material.ConsumptionAsync(ctx, windowDays, ct));
                await Add("traceability", material.TraceabilityAsync(ctx, windowDays, ct));
                notes.Add($"Window {from:yyyy-MM-dd}..{to:yyyy-MM-dd} ({windowDays}d).");
                break;
            case ReportTypes.Finance:
                await Add("summary", finance.SummaryAsync(ctx, filters.BranchId, ct));
                break;
            case ReportTypes.Clinic:
                await Add("cohorts", clinics.CohortsAsync(ctx, windowDays, filters.BranchId, ct));
                notes.Add($"Window {windowDays}d ending {to:yyyy-MM-dd}.");
                break;
            case ReportTypes.Supplier:
                await Add("volumes", suppliers.VolumesAsync(ctx, filters.BranchId, ct));
                break;
            case ReportTypes.Branch:
                await Add("comparison", branches.CompareAsync(ctx, filters.BranchId, ct));
                break;
            default:
                return Result<ExecutedReport>.Fail(Errors.Validation("Unknown report type."));
        }

        return Result<ExecutedReport>.Ok(new ExecutedReport(
            report.ReportId, report.Name, report.ReportType, report.Dimension,
            filters, clock.UtcNow, MetricVersions.Current,
            string.Join(" ", notes.Prepend(
                $"Executed from saved definition v{report.MetricVersion}; current catalog v{MetricVersions.Current}.")),
            sections));
    }
}
