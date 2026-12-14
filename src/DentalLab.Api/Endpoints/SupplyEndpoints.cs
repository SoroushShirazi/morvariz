// Batch90: supply-chain endpoints. Procurement writes stay backend-enforced;
// approval requires evidence; supplier confirmations are never receipts.

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Procurement;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public sealed record SetSupplierIdentityRequest(string? Code, string? Category);
public sealed record DecideSupplierApprovalRequest(string Decision, string? Evidence, string? Scope);
public sealed record MapSupplierProductRequest(string SupplierCode, Guid? ItemId, Guid? ManufacturerId, string? Description, string? OrderingUnit);
public sealed record ReceiveAndMatchRequest(Guid OrderId, Guid LineId, Guid LocationId, decimal ReceivedQty, string? Lot, DateOnly? ExpiryDate, string? DiscrepancyKind, string? DiscrepancyObserved, string? OpKey);

public static class SupplyEndpoints
{
    public static IEndpointRouteBuilder MapSupply(this IEndpointRouteBuilder app)
    {
        var sup = app.MapGroup("/api/v1/suppliers").WithTags("Supply").RequireAuthorization();
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Supply").RequireAuthorization();

        sup.MapPost("/{id:guid}/identity", async (
                Guid id, SetSupplierIdentityRequest dto, SupplierGovernanceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetIdentityAsync(ctx, id, dto.Code, dto.Category, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SetSupplierIdentity").RequireAuthorization("perm:procurement.request")
            .AddEndpointFilter<ValidationFilter<SetSupplierIdentityRequest>>();

        sup.MapPost("/{id:guid}/approval", async (
                Guid id, DecideSupplierApprovalRequest dto, SupplierGovernanceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DecideApprovalAsync(ctx, id, dto.Decision, dto.Evidence, dto.Scope, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DecideSupplierApproval").RequireAuthorization("perm:procurement.approve")
            .AddEndpointFilter<ValidationFilter<DecideSupplierApprovalRequest>>();

        sup.MapGet("/{id:guid}/products", async (
                Guid id, SupplierProductService service, HttpContext http,
                bool includeInactive = false, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListAsync(ctx, id, includeInactive, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListSupplierProducts").RequireAuthorization("perm:procurement.request");

        sup.MapPost("/{id:guid}/products", async (
                Guid id, MapSupplierProductRequest dto, SupplierProductService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.MapAsync(ctx, id, dto.SupplierCode, dto.ItemId, dto.ManufacturerId, dto.Description, dto.OrderingUnit, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/suppliers/{id}/products/{outcome.Value.SupplierProductId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("MapSupplierProduct").RequireAuthorization("perm:procurement.request")
            .AddEndpointFilter<ValidationFilter<MapSupplierProductRequest>>();

        sup.MapGet("/{id:guid}/performance", async (
                Guid id, SupplierPerformanceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SupplierPerformance").RequireAuthorization("perm:procurement.request");

        sup.MapGet("/{id:guid}/reconciliation", async (
                Guid id, SupplyReconciliationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetForSupplierAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SupplyReconciliation").RequireAuthorization("perm:finance.read");

        orgs.MapGet("/{orgId:guid}/purchase-orders/{orderId:guid}/discrepancies", async (
                Guid orgId, Guid orderId, ReceivingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListForOrderAsync(ctx, orderId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListDiscrepancies").RequireAuthorization("perm:procurement.request");

        orgs.MapPost("/{orgId:guid}/receiving/receive-and-match", async (
                Guid orgId, ReceiveAndMatchRequest dto, ReceivingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ReceiveAndMatchAsync(ctx, dto.OrderId, dto.LineId, dto.LocationId,
                    dto.ReceivedQty, dto.Lot, dto.ExpiryDate, dto.DiscrepancyKind, dto.DiscrepancyObserved, dto.OpKey, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReceiveAndMatch").RequireAuthorization("perm:procurement.order")
            .AddEndpointFilter<ValidationFilter<ReceiveAndMatchRequest>>();

        orgs.MapGet("/{orgId:guid}/material-availability", async (
                Guid orgId, AvailabilityService service, HttpContext http,
                string? q = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, q, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("MaterialAvailability").RequireAuthorization("perm:inventory.read");

        orgs.MapGet("/{orgId:guid}/supply-risk", async (
                Guid orgId, SupplyRiskService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SupplyRisk").RequireAuthorization("perm:procurement.request");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
