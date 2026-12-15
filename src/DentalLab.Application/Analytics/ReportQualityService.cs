// Batch94: saved reports (owner-private, validated filters) + read-only
// data-quality checks (observations, never repairs).

using DentalLab.Application.Audit;
using DentalLab.Application.Analytics.Ports;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Equipment.Ports;
using DentalLab.Application.Finance.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Procurement.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Analytics;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Analytics;

public sealed record SavedReportDetails(
    Guid ReportId, string Name, string ReportType, string? Dimension,
    string FiltersJson, int MetricVersion, DateTimeOffset UpdatedAtUtc,
    Guid OwnerMembershipId, bool IsShared);

public sealed class ReportService(
    ISavedReportStore reports,
    IReportRunStore runs,
    IReportScheduleStore schedules,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    private static readonly string[] Dimensions =
        ["branch", "clinic", "supplier", "status", "period", "category", "equipment"];

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static string? BlankToNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private static Error? CheckFilters(string filtersJson, out string normalized)
    {
        normalized = "{}";
        filtersJson = (filtersJson ?? string.Empty).Trim();
        if (filtersJson.Length == 0) return null;
        if (filtersJson.Length > 2000)
            return Errors.Validation("Filters are limited to 2000 characters.");
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(filtersJson);
            if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object)
                return Errors.Validation("Filters must be a JSON object.");
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Name is not ("branchId" or "clinicId" or "supplierId" or "status" or "from" or "to"))
                    return Errors.Validation($"Filter '{prop.Name}' is not an approved dimension.");
                if (prop.Name is "from" or "to")
                {
                    if (prop.Value.ValueKind != System.Text.Json.JsonValueKind.String
                        || !DateOnly.TryParse(prop.Value.GetString(), out _))
                        return Errors.Validation("Date filters must be ISO dates (YYYY-MM-DD).");
                }
            }
            normalized = doc.RootElement.GetRawText();
            return null;
        }
        catch (System.Text.Json.JsonException)
        {
            return Errors.Validation("Filters must be valid JSON.");
        }
    }

    public async Task<Result<IReadOnlyList<SavedReportDetails>>> ListMineAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("reports.view"))
            return Result<IReadOnlyList<SavedReportDetails>>.Fail(Errors.Forbidden());
        var rows = await reports.ListVisibleAsync(ctx.OrgId, ctx.MembershipId, 200, ct);
        return Result<IReadOnlyList<SavedReportDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    /// <summary>Feature 44: publication. A shared report becomes visible to every
    /// org member with reports.view; the owner (or a manager) controls it.</summary>
    public async Task<Result<SavedReportDetails>> SetSharedAsync(
        MembershipContext ctx, Guid reportId, bool shared, CancellationToken ct = default)
    {
        if (!ctx.Has("reports.manage")) return Result<SavedReportDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SavedReportDetails>.Fail(writable.Error);
        var row = await reports.GetAsync(reportId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<SavedReportDetails>.Fail(Errors.NotFound("report", reportId.ToString()));
        if (row.OwnerMembershipId != ctx.MembershipId && !ctx.Has("users.manage"))
            return Result<SavedReportDetails>.Fail(
                Errors.Forbidden("Only the owner or a manager may share this report."));
        row.IsShared = shared;
        row.UpdatedAtUtc = clock.UtcNow;
        await reports.UpdateAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            shared ? "analytics.report.shared" : "analytics.report.unshared",
            "report", reportId.ToString(), "success", ct: ct);
        return Result<SavedReportDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<SavedReportDetails>> CreateAsync(
        MembershipContext ctx, string name, string reportType, string? dimension, string filtersJson,
        CancellationToken ct = default)
    {
        if (!ctx.Has("reports.manage")) return Result<SavedReportDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SavedReportDetails>.Fail(writable.Error);
        name = (name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 200)
            return Result<SavedReportDetails>.Fail(Errors.Validation("Name is required (2-200 characters)."));
        reportType = (reportType ?? string.Empty).Trim();
        if (!ReportTypes.IsSupported(reportType))
            return Result<SavedReportDetails>.Fail(Errors.Validation("Unknown report type."));
        dimension = BlankToNull(dimension);
        if (dimension is not null && !Dimensions.Contains(dimension, StringComparer.Ordinal))
            return Result<SavedReportDetails>.Fail(Errors.Validation("Unknown dimension."));
        var bad = CheckFilters(filtersJson, out var normalized);
        if (bad is not null) return Result<SavedReportDetails>.Fail(bad);
        var row = new SavedReport
        {
            ReportId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            OwnerMembershipId = ctx.MembershipId,
            Name = name,
            ReportType = reportType,
            Dimension = dimension,
            FiltersJson = normalized,
            MetricVersion = MetricVersions.Current,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await reports.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<SavedReportDetails>.Fail(Errors.Conflict("Report changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "analytics.report.saved",
            "report", row.ReportId.ToString(), "success", ct: ct);
        return Result<SavedReportDetails>.Ok(ToDetails(row));
    }

    public async Task<Result> DeleteAsync(
        MembershipContext ctx, Guid reportId, CancellationToken ct = default)
    {
        if (!ctx.Has("reports.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var row = await reports.GetAsync(reportId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("report", reportId.ToString()));
        if (row.OwnerMembershipId != ctx.MembershipId && !ctx.Has("users.manage"))
            return Result.Fail(Errors.Forbidden("Only the owner or a manager may delete this report."));
        // Feature 44: deletion removes the report's artifacts and schedules so no
        // queued run can execute a definition that no longer exists.
        foreach (var schedule in await schedules.ListForReportAsync(ctx.OrgId, reportId, ct))
            await schedules.RemoveAsync(schedule, ct);
        foreach (var run in await runs.ListForReportAsync(ctx.OrgId, reportId, 200, ct))
            await runs.RemoveAsync(run, ct);
        await reports.RemoveAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Report changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "analytics.report.deleted",
            "report", reportId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    private static SavedReportDetails ToDetails(SavedReport r) => new(
        r.ReportId, r.Name, r.ReportType, r.Dimension, r.FiltersJson, r.MetricVersion,
        r.UpdatedAtUtc, r.OwnerMembershipId, r.IsShared);
}

public sealed record QualityFinding(
    string RuleId, string RecordRef, string Source, string Severity,
    DateTimeOffset DetectedAtUtc, string Explanation, string Status);

public sealed class DataQualityService(
    ICaseStore cases,
    IProductionTaskStore tasks,
    IQualityInspectionStore inspections,
    IShipmentStore shipments,
    IStockMovementStore movements,
    IClock clock)
{
    private const int Cap = 100;

    public async Task<Result<IReadOnlyList<QualityFinding>>> CheckAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<QualityFinding>>.Fail(Errors.Forbidden());
        var now = clock.UtcNow;
        var out_ = new List<QualityFinding>();
        void Add(string rule, string @ref, string source, string severity, string explanation) =>
            out_.Add(new QualityFinding(rule, @ref, source, severity, now, explanation, "Open"));

        if (ctx.Has("tasks.read"))
        {
            var done = await tasks.SearchAsync(ctx.OrgId, null, null, false, "Completed", null,
                false, default, null, null, 1, Cap, ct);
            foreach (var t in done.Items.Where(t => t.CompletedAtUtc is null).Take(10))
                Add("task.missing-completed-at", t.Title, "cases.ProductionTasks",
                    "Low", "Completed task without CompletedAtUtc; excluded from duration math.");
        }
        if (ctx.Has("quality.read"))
        {
            var recent = await inspections.ListRecentAsync(ctx.OrgId, Cap, ct);
            foreach (var i in recent.Where(i => string.IsNullOrWhiteSpace(i.Reason) && i.Verdict.ToString() == "Fail"))
                Add("inspection.missing-reason", i.InspectionId.ToString("N"), "cases.QualityInspections",
                    "Medium", "Failed inspection without a recorded reason.");
        }
        if (ctx.Has("shipping.read"))
        {
            var ships = await shipments.SearchAsync(ctx.OrgId, "Delivered", null, null, 1, Cap, ct);
            foreach (var s in ships.Items.Where(s => !s.DeliveredAtUtc.HasValue))
                Add("shipment.missing-proof-timestamp", s.ShipmentNumber, "dispatch.Shipments",
                    "Medium", "Delivered shipment without DeliveredAtUtc.");
            var inTransit = await shipments.SearchAsync(ctx.OrgId, "HandedOver", null, null, 1, Cap, ct);
            foreach (var s in inTransit.Items.Where(s => !s.HandedOverAtUtc.HasValue))
                Add("shipment.invalid-date-order", s.ShipmentNumber, "dispatch.Shipments",
                    "High", "HandedOver shipment without HandedOverAtUtc (invalid ordering).");
        }
        if (ctx.Has("inventory.read"))
        {
            var moves = await movements.ListSinceAsync(ctx.OrgId, null, now.AddDays(-90), Cap, ct);
            foreach (var m in moves.Where(m => m.Type == Domain.Inventory.StockMovementType.Receipt && string.IsNullOrWhiteSpace(m.Lot)).Take(10))
                Add("material.missing-lot", m.MovementId.ToString("N"), "inventory.StockMovements",
                    "Low", "Receipt without lot identity; traceability coverage reduced.");
        }
        if (ctx.Has("cases.read"))
        {
            var page = await cases.SearchAsync(ctx.OrgId, null, null, null, null,
                includeClosed: true, sort: "newest", page: 1, pageSize: Cap, ct: ct);
            foreach (var k in page.Items.Where(k => k.BranchId == null).Take(10))
                Add("case.missing-branch", k.CaseNumber, "cases.Cases",
                    "Low", "Case without processing-branch attribution (legacy scope).");
            foreach (var k in page.Items.Where(k => k.DueDate.HasValue && k.DueDate.Value < DateOnly.FromDateTime(k.CreatedAtUtc.UtcDateTime)).Take(10))
                Add("case.invalid-date-order", k.CaseNumber, "cases.Cases",
                    "High", "Due date precedes creation date.");
        }
        return Result<IReadOnlyList<QualityFinding>>.Ok(out_.Take(100).ToList());
    }
}
