// FIN-1: billing endpoints. Every route is authenticated; mutations additionally require
// finance permissions (perm:* policies) AND service-level actor checks (defense in depth).
// Path orgIds that disagree with the caller's membership org are rejected before touching services.

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DomainErrors = DentalLab.Domain.Common.Errors;
using DentalLab.Api.Finance;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.Query;
using DentalLab.Application.Finance;
using DentalLab.Application.Finance.Ports;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;

namespace DentalLab.Api.Endpoints;

public static class FinanceEndpoints
{
    public static IEndpointRouteBuilder MapFinance(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Finance").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/invoices", async (
                Guid orgId, FinanceService service, HttpContext http, CancellationToken ct,
                Guid? caseId = null, Guid? clinicId = null, string? status = null,
                string? number = null, int page = 1, int pageSize = 50, Guid? branchId = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var query = new Finance.InvoiceQuery(caseId, clinicId, status,
                    page, pageSize, number);
                var outcome = await service.SearchAsync(ctx, query.CaseId, query.ClinicId, query.Status,
                    query.Page, query.PageSize, ct, query.Number, branchId);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items, outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("SearchInvoices").RequireAuthorization("perm:finance.read")
            .AddEndpointFilter<ValidationFilter<Finance.InvoiceQuery>>();

        orgs.MapPost("/{orgId:guid}/invoices", async (
                Guid orgId, Finance.CreateInvoiceRequest dto, FinanceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var idempotencyKey = http.Request.Headers.TryGetValue("Idempotency-Key", out var keyValues)
                    ? keyValues.ToString() : null;
                var outcome = await service.CreateInvoiceAsync(ctx, dto.CaseId, dto.DueDate, dto.DiscountAmount, idempotencyKey, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                return outcome.Value.Replay
                    ? Results.Ok(outcome.Value.Details)
                    : Results.Created($"/api/v1/invoices/{outcome.Value.Details.InvoiceId}", outcome.Value.Details);
            })
            .WithName("CreateInvoice").RequireAuthorization("perm:finance.invoice.issue")
            .AddEndpointFilter<ValidationFilter<Finance.CreateInvoiceRequest>>();

        var invoices = app.MapGroup("/api/v1/invoices").WithTags("Finance").RequireAuthorization();

        invoices.MapGet("/{id:guid}", async (
                Guid id, FinanceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetInvoice").RequireAuthorization("perm:finance.read");

        // Printable invoice (A4 PDF, server-rendered with shaped text — the
        // browser never builds it from JSON, so numbers/wording always match
        // the authorized read model). Same read permission as the JSON view.
        invoices.MapGet("/{id:guid}/pdf", async (
                Guid id, FinanceService service, OrganizationService orgs, IInvoicePdfRenderer pdf,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                var org = await orgs.GetAsync(ctx, ctx.OrgId, ct);
                if (org.IsFailure) return Fail(org.Error, http);
                var bytes = pdf.Render(outcome.Value, org.Value.LegalName, DateTimeOffset.UtcNow);
                var fileName = SanitizeFileName($"Invoice-{outcome.Value.InvoiceNumber}.pdf");
                return Results.File(bytes, "application/pdf", fileName);
            })
            .WithName("InvoicePdf").RequireAuthorization("perm:finance.read");

        invoices.MapPost("/{id:guid}/issue", async (
                Guid id, FinanceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.IssueInvoiceAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("IssueInvoice").RequireAuthorization("perm:finance.invoice.issue");

        invoices.MapPost("/{id:guid}/cancel", async (
                Guid id, Finance.InvoiceCancelRequest dto, FinanceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CancelInvoiceAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CancelInvoice").RequireAuthorization("perm:finance.invoice.issue")
            .AddEndpointFilter<ValidationFilter<Finance.InvoiceCancelRequest>>();

        invoices.MapPost("/{id:guid}/payments", async (
                Guid id, Finance.RecordPaymentRequest dto, FinanceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                // Header wins over the body key: retried clients send Idempotency-Key
                // uniformly across creates (cases/invoices/portal-orders/payments);
                // a body-only key is still honored for backward compatibility.
                var headerKey = http.Request.Headers.TryGetValue("Idempotency-Key", out var keyValues)
                    ? keyValues.ToString() : null;
                var outcome = await service.RecordPaymentAsync(ctx, id, dto.Amount, dto.Method,
                    dto.Reference, string.IsNullOrWhiteSpace(headerKey) ? dto.IdempotencyKey : headerKey, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                // Idempotent replay answers 200 with the original row; a new payment is 201.
                return outcome.Value.Replay
                    ? Results.Ok(outcome.Value.Details)
                    : Results.Created($"/api/v1/invoices/{id}/payments/{outcome.Value.Details.PaymentId}",
                        outcome.Value.Details);
            })
            .WithName("RecordPayment").RequireAuthorization("perm:finance.payment.record")
            .AddEndpointFilter<ValidationFilter<Finance.RecordPaymentRequest>>();

        // G23: clinic statement (read-only aggregation for statements + export).
        orgs.MapGet("/{orgId:guid}/clinics/{clinicId:guid}/statement", async (
                Guid orgId, Guid clinicId, FinanceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.StatementAsync(ctx, clinicId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ClinicStatement").RequireAuthorization("perm:finance.read");

        // G24: cash forecast over live receivables (read-only; never a guaranteed balance).
        orgs.MapGet("/{orgId:guid}/finance/forecast", async (
                Guid orgId, FinanceService service, HttpContext http, CancellationToken ct,
                string? from = null, string? to = null, Guid? clinicId = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (from is not null && !DateOnly.TryParse(from, out _))
                    return Fail(DomainErrors.Validation("from must be a valid date (YYYY-MM-DD)."), http);
                if (to is not null && !DateOnly.TryParse(to, out _))
                    return Fail(DomainErrors.Validation("to must be a valid date (YYYY-MM-DD)."), http);
                var query = new Finance.ForecastQuery(from, to, clinicId);
                var outcome = await service.ForecastAsync(ctx,
                    from is null ? null : DateOnly.TryParse(from, out var f) ? f : null,
                    to is null ? null : DateOnly.TryParse(to, out var t) ? t : null,
                    query.ClinicId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("FinanceForecast").RequireAuthorization("perm:finance.read")
            .AddEndpointFilter<ValidationFilter<Finance.ForecastQuery>>();

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);

    private static string SanitizeFileName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name;
    }
}
