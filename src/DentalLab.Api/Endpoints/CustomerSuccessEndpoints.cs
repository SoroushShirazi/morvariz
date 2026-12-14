// Feature 41: customer-success endpoints. Staff analytics under the existing
// orgs analytics family (customer-success.read); clinic feedback submission
// under the portal family (portal.read, own clinic). All calculations flow
// through CustomerSuccessService so numbers are identical across surfaces.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Analytics;
using DentalLab.Application.Feedback;
using DentalLab.Application.Identity;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public sealed record CustomerSuccessWindowRequest(DateOnly? From, DateOnly? To);

public sealed record PortalFeedbackRequest(int Score, string? Comment, Guid? ShipmentId);

public static class CustomerSuccessEndpoints
{
    public static IEndpointRouteBuilder MapCustomerSuccess(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("CustomerSuccess").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/analytics/customer-success/overview", async (
                Guid orgId, CustomerSuccessService service, HttpContext http, CancellationToken ct,
                DateOnly? from = null, DateOnly? to = null) =>
            {
                var ctx = Ctx(http, orgId);
                if (ctx is null) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetOverviewAsync(ctx, from, to, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CustomerSuccessOverview").RequireAuthorization("perm:customer-success.read");

        orgs.MapGet("/{orgId:guid}/analytics/customer-success/clinics", async (
                Guid orgId, CustomerSuccessService service, HttpContext http, CancellationToken ct,
                DateOnly? from = null, DateOnly? to = null, string? segment = null,
                int page = 1, int pageSize = 50) =>
            {
                var ctx = Ctx(http, orgId);
                if (ctx is null) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListClinicsAsync(ctx, from, to, segment, page, pageSize, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CustomerSuccessClinics").RequireAuthorization("perm:customer-success.read");

        orgs.MapGet("/{orgId:guid}/analytics/customer-success/clinics/{clinicId:guid}", async (
                Guid orgId, Guid clinicId, CustomerSuccessService service, HttpContext http,
                CancellationToken ct, DateOnly? from = null, DateOnly? to = null) =>
            {
                var ctx = Ctx(http, orgId);
                if (ctx is null) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetClinicAsync(ctx, clinicId, from, to, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CustomerSuccessClinicDetail").RequireAuthorization("perm:customer-success.read");

        orgs.MapGet("/{orgId:guid}/analytics/customer-success/segments", async (
                Guid orgId, CustomerSuccessService service, HttpContext http, CancellationToken ct,
                DateOnly? from = null, DateOnly? to = null) =>
            {
                var ctx = Ctx(http, orgId);
                if (ctx is null) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetSegmentsAsync(ctx, from, to, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CustomerSuccessSegments").RequireAuthorization("perm:customer-success.read");

        orgs.MapGet("/{orgId:guid}/analytics/customer-success/data-quality", async (
                Guid orgId, CustomerSuccessService service, HttpContext http, CancellationToken ct,
                DateOnly? from = null, DateOnly? to = null) =>
            {
                var ctx = Ctx(http, orgId);
                if (ctx is null) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetDataQualityAsync(ctx, from, to, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CustomerSuccessDataQuality").RequireAuthorization("perm:customer-success.read");

        // Clinic-side feedback: own clinic, completed case, writable account.
        var portal = app.MapGroup("/api/v1/portal").WithTags("CustomerSuccess").RequireAuthorization();
        portal.MapPost("/cases/{caseId:guid}/feedback", async (
                Guid caseId, PortalFeedbackRequest dto, FeedbackService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SubmitPortalAsync(ctx, caseId,
                    dto.Score, dto.Comment, dto.ShipmentId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/portal/cases/{caseId}/feedback", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("PortalSubmitFeedback").RequireAuthorization("perm:portal.read");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http, Guid orgId)
    {
        var ctx = MembershipAccess.GetContext(http);
        return ctx is null || ctx.OrgId != orgId ? null : ctx;
    }

    private static IResult Fail(DentalLab.Domain.Common.Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
