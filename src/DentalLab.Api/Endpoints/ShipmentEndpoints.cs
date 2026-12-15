// G36: shipment endpoints. Every route authenticated; org-scoped routes reject
// path/member org mismatch first; mutations require shipping perms AND service
// actor checks. Cross-org/unknown ids are blind 404s via the service.

using DentalLab.Api.Dispatch;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.Query;
using DentalLab.Application.Dispatch;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class ShipmentEndpoints
{
    public static IEndpointRouteBuilder MapShipments(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Shipments").RequireAuthorization();

        orgs.MapPost("/{orgId:guid}/shipments", async (
                Guid orgId, CreateShipmentRequest dto, ShipmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateDraftAsync(ctx, dto.CaseId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/shipments/{outcome.Value.ShipmentId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateShipment").RequireAuthorization("perm:shipping.dispatch")
            .AddEndpointFilter<ValidationFilter<CreateShipmentRequest>>();

        orgs.MapGet("/{orgId:guid}/shipments", async (
                Guid orgId, ShipmentService service, HttpContext http, CancellationToken ct,
                string? status = null, Guid? clinicId = null, string? q = null, int page = 1, int pageSize = 50) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var query = new ShipmentQuery(status, clinicId, q,
                    page, pageSize);
                var outcome = await service.SearchAsync(ctx, query.Status, query.ClinicId, query.Q,
                    query.Page, query.PageSize, ct);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items, outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("SearchShipments").RequireAuthorization("perm:shipping.read")
            .AddEndpointFilter<ValidationFilter<ShipmentQuery>>();

        orgs.MapGet("/{orgId:guid}/cases/{caseId:guid}/shipments", async (
                Guid orgId, Guid caseId, ShipmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListByCaseAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCaseShipments").RequireAuthorization("perm:shipping.read");

        var shipments = app.MapGroup("/api/v1/shipments").WithTags("Shipments").RequireAuthorization();

        shipments.MapGet("/{id:guid}", async (
                Guid id, ShipmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetShipment").RequireAuthorization("perm:shipping.read");

        shipments.MapPost("/{id:guid}/ready", async (
                Guid id, ShipmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.MarkReadyAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("MarkShipmentReady").RequireAuthorization("perm:shipping.dispatch");

        shipments.MapPost("/{id:guid}/handover", async (
                Guid id, HandoverRequest dto, ShipmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.HandOverAsync(ctx, id, dto.Method, dto.TrackingRef, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("HandOverShipment").RequireAuthorization("perm:shipping.dispatch")
            .AddEndpointFilter<ValidationFilter<HandoverRequest>>();

        shipments.MapPost("/{id:guid}/deliver", async (
                Guid id, DeliverRequest dto, ShipmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DeliverAsync(ctx, id, dto.ReceiverName, dto.ProofNote, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DeliverShipment").RequireAuthorization("perm:shipping.confirm")
            .AddEndpointFilter<ValidationFilter<DeliverRequest>>();

        shipments.MapPost("/{id:guid}/fail", async (
                Guid id, FailShipmentRequest dto, ShipmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.FailAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("FailShipment").RequireAuthorization("perm:shipping.confirm")
            .AddEndpointFilter<ValidationFilter<FailShipmentRequest>>();

        shipments.MapPost("/{id:guid}/return", async (
                Guid id, ReturnShipmentRequest dto, ShipmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReturnAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReturnShipment").RequireAuthorization("perm:shipping.confirm")
            .AddEndpointFilter<ValidationFilter<ReturnShipmentRequest>>();

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
