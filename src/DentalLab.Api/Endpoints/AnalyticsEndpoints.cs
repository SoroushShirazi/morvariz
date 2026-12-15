// Batch94: analytics endpoints. Read-only compositions with per-section gates;
// saved reports are owner-private with validated filters.

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.RateLimiting;
using DentalLab.Application.Analytics;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public sealed record CreateReportRequest(string Name, string ReportType, string? Dimension, string? FiltersJson);
public sealed record ShareReportRequest(bool Shared);
public sealed record ScheduleReportRequest(string Frequency);
public sealed record ScheduleEnabledRequest(bool Enabled);

public static class AnalyticsEndpoints
{
    public static IEndpointRouteBuilder MapAnalytics(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Analytics").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/analytics/metrics", (
                Guid orgId, HttpContext http) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                return Results.Ok(MetricCatalog.All);
            })
            .WithName("MetricCatalog").RequireAuthorization("perm:reports.view");

        orgs.MapGet("/{orgId:guid}/analytics/executive", async (
                Guid orgId, ExecutiveService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ExecutiveOverview").RequireAuthorization("perm:reports.view");

        orgs.MapGet("/{orgId:guid}/analytics/production/tasks", async (
                Guid orgId, ProductionAnalyticsService service, HttpContext http,
                Guid? branchId = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.TasksByStateAsync(ctx, branchId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ProductionTasksByState").RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/{orgId:guid}/analytics/production/throughput", async (
                Guid orgId, ProductionAnalyticsService service, HttpContext http,
                int windowDays = 30, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ThroughputAsync(ctx, windowDays, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ProductionThroughput").RequireAuthorization("perm:cases.read");

        orgs.MapGet("/{orgId:guid}/analytics/production/cycles", async (
                Guid orgId, ProductionAnalyticsService service, HttpContext http,
                int windowDays = 90, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CycleTimesAsync(ctx, windowDays, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ProductionCycleTimes").RequireAuthorization("perm:cases.read");

        orgs.MapGet("/{orgId:guid}/analytics/quality/ncrs", async (
                Guid orgId, QualityAnalyticsService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.OpenNonconformancesAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("QualityNcrBreakdown").RequireAuthorization("perm:quality.read");

        orgs.MapGet("/{orgId:guid}/analytics/material/warehouses", async (
                Guid orgId, MaterialAnalyticsService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.StockByWarehouseAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("MaterialWarehouses").RequireAuthorization("perm:inventory.read");

        orgs.MapGet("/{orgId:guid}/analytics/material/consumption", async (
                Guid orgId, MaterialAnalyticsService service, HttpContext http,
                int windowDays = 30, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ConsumptionAsync(ctx, windowDays, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("MaterialConsumption").RequireAuthorization("perm:inventory.read");

        orgs.MapGet("/{orgId:guid}/analytics/material/traceability", async (
                Guid orgId, MaterialAnalyticsService service, HttpContext http,
                int windowDays = 30, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.TraceabilityAsync(ctx, windowDays, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("MaterialTraceability").RequireAuthorization("perm:inventory.read");

        orgs.MapGet("/{orgId:guid}/analytics/finance/summary", async (
                Guid orgId, FinanceAnalyticsService service, HttpContext http,
                Guid? branchId = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SummaryAsync(ctx, branchId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("FinanceSummary").RequireAuthorization("perm:finance.read");

        orgs.MapGet("/{orgId:guid}/analytics/clinics", async (
                Guid orgId, ClinicAnalyticsService service, HttpContext http,
                int windowDays = 30, Guid? branchId = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CohortsAsync(ctx, windowDays, branchId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ClinicCohorts").RequireAuthorization("perm:crm.read");

        orgs.MapGet("/{orgId:guid}/analytics/suppliers", async (
                Guid orgId, SupplyAnalyticsService service, HttpContext http,
                Guid? branchId = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.VolumesAsync(ctx, branchId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SupplierVolumes").RequireAuthorization("perm:procurement.request");

        orgs.MapGet("/{orgId:guid}/analytics/branches", async (
                Guid orgId, BranchAnalyticsService service, HttpContext http,
                Guid? branchId = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CompareAsync(ctx, branchId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("BranchComparison").RequireAuthorization("perm:cases.read");

        orgs.MapGet("/{orgId:guid}/analytics/reports", async (
                Guid orgId, ReportService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListMineAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListReports").RequireAuthorization("perm:reports.view");

        orgs.MapPost("/{orgId:guid}/analytics/reports", async (
                Guid orgId, CreateReportRequest dto, ReportService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateAsync(ctx, dto.Name, dto.ReportType, dto.Dimension, dto.FiltersJson ?? "{}", ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/analytics/reports/{outcome.Value.ReportId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateReport").RequireAuthorization("perm:reports.manage")
            .AddEndpointFilter<ValidationFilter<CreateReportRequest>>();

        orgs.MapDelete("/{orgId:guid}/analytics/reports/{reportId:guid}", async (
                Guid orgId, Guid reportId, ReportService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.DeleteAsync(ctx, reportId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("DeleteReport").RequireAuthorization("perm:reports.manage");

        // ------------------------------------------------ Feature 44 report execution
        orgs.MapPost("/{orgId:guid}/analytics/reports/{reportId:guid}/execute", async (
                Guid orgId, Guid reportId, ReportRunService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ExecuteNowAsync(ctx, reportId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ExecuteReport").RequireAuthorization("perm:reports.manage")
            .RequireRateLimiting(RateLimitPolicies.Expensive);

        orgs.MapGet("/{orgId:guid}/analytics/reports/{reportId:guid}/runs", async (
                Guid orgId, Guid reportId, ReportRunService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListRunsAsync(ctx, reportId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReportRuns").RequireAuthorization("perm:reports.view");

        orgs.MapGet("/{orgId:guid}/analytics/reports/{reportId:guid}/runs/{runId:guid}", async (
                Guid orgId, Guid reportId, Guid runId, ReportRunService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetRunAsync(ctx, reportId, runId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReportRunArtifact").RequireAuthorization("perm:reports.view");

        orgs.MapGet("/{orgId:guid}/analytics/reports/{reportId:guid}/export", async (
                Guid orgId, Guid reportId, string? format, ReportRunService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (!string.Equals(format ?? "csv", "csv", StringComparison.OrdinalIgnoreCase))
                    return Fail(DomainErrors.Validation("Only CSV export is supported."), http);
                var outcome = await service.ExportCsvAsync(ctx, reportId, ct);
                return outcome.IsSuccess
                    ? Results.File(outcome.Value.Content, outcome.Value.ContentType, outcome.Value.FileName)
                    : Fail(outcome.Error, http);
            })
            .WithName("ExportReport").RequireAuthorization("perm:reports.export")
            .RequireRateLimiting(RateLimitPolicies.Expensive);

        orgs.MapPost("/{orgId:guid}/analytics/reports/{reportId:guid}/share", async (
                Guid orgId, Guid reportId, ShareReportRequest dto, ReportService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SetSharedAsync(ctx, reportId, dto.Shared, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ShareReport").RequireAuthorization("perm:reports.manage");

        orgs.MapPost("/{orgId:guid}/analytics/reports/{reportId:guid}/schedules", async (
                Guid orgId, Guid reportId, ScheduleReportRequest dto, ReportRunService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ScheduleAsync(ctx, reportId, dto.Frequency, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ScheduleReport").RequireAuthorization("perm:reports.schedule");

        orgs.MapGet("/{orgId:guid}/analytics/reports/{reportId:guid}/schedules", async (
                Guid orgId, Guid reportId, ReportRunService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListSchedulesAsync(ctx, reportId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReportSchedules").RequireAuthorization("perm:reports.view");

        orgs.MapPatch("/{orgId:guid}/analytics/reports/schedules/{scheduleId:guid}", async (
                Guid orgId, Guid scheduleId, ScheduleEnabledRequest dto, ReportRunService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SetScheduleEnabledAsync(ctx, scheduleId, dto.Enabled, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("EnableReportSchedule").RequireAuthorization("perm:reports.schedule");

        orgs.MapDelete("/{orgId:guid}/analytics/reports/schedules/{scheduleId:guid}", async (
                Guid orgId, Guid scheduleId, ReportRunService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.RemoveScheduleAsync(ctx, scheduleId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RemoveReportSchedule").RequireAuthorization("perm:reports.schedule");

        orgs.MapGet("/{orgId:guid}/analytics/data-quality", async (
                Guid orgId, DataQualityService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CheckAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DataQuality").RequireAuthorization("perm:users.read");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
