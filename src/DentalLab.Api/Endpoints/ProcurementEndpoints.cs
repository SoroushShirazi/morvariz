// G27: procurement endpoints. Org-scoped routes reject path/member org mismatch
// first; mutations require procurement perms AND service actor checks.
// Cross-org/unknown ids are blind 404s via the service.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.Query;
using DentalLab.Application.Identity;
using DentalLab.Application.Procurement;
using DentalLab.Domain.Common;
using DentalLab.Api.Procurement;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class ProcurementEndpoints
{
    public static IEndpointRouteBuilder MapProcurement(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Procurement").RequireAuthorization();

        orgs.MapPost("/{orgId:guid}/suppliers", async (
                Guid orgId, CreateSupplierRequest dto, ProcurementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateSupplierAsync(ctx, dto.Name, dto.ContactName, dto.Email, dto.Phone, dto.Address, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/suppliers/{outcome.Value.SupplierId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateSupplier").RequireAuthorization("perm:procurement.request")
            .AddEndpointFilter<ValidationFilter<CreateSupplierRequest>>();

        orgs.MapGet("/{orgId:guid}/suppliers", async (
                Guid orgId, ProcurementService service, HttpContext http, CancellationToken ct,
                string? q = null, string? includeInactive = null, int page = 1, int pageSize = 50) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (!Query.BoolQuery.TryParse(includeInactive, false, out var includeInactiveValue))
                    return Fail(DomainErrors.Validation("includeInactive must be true, false, 1, or 0."), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var outcome = await service.SearchSuppliersAsync(ctx, q,
                    includeInactiveValue, page, pageSize, ct);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items, outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("SearchSuppliers").RequireAuthorization("perm:procurement.request")
            .AddEndpointFilter<ValidationFilter<SupplierQuery>>();

        orgs.MapPost("/{orgId:guid}/purchase-requests", async (
                Guid orgId, CreatePurchaseRequestRequest dto, ProcurementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateRequestAsync(ctx, dto.ItemId, dto.Quantity, dto.Reason, dto.BranchId, dto.LocationId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/purchase-requests/{outcome.Value.RequestId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreatePurchaseRequest").RequireAuthorization("perm:procurement.request")
            .AddEndpointFilter<ValidationFilter<CreatePurchaseRequestRequest>>();

        orgs.MapPut("/{orgId:guid}/purchase-requests/{id:guid}", async (
                Guid orgId, Guid id, UpdatePurchaseRequestRequest dto, ProcurementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.UpdateRequestAsync(ctx, id, dto.ItemId, dto.Quantity, dto.Reason, dto.BranchId, dto.LocationId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdatePurchaseRequest").RequireAuthorization("perm:procurement.request")
            .AddEndpointFilter<ValidationFilter<UpdatePurchaseRequestRequest>>();

        orgs.MapGet("/{orgId:guid}/purchase-requests", async (
                Guid orgId, ProcurementService service, HttpContext http, CancellationToken ct,
                string? status = null, Guid? itemId = null, int page = 1, int pageSize = 50) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var outcome = await service.SearchRequestsAsync(ctx, status, itemId,
                    page, pageSize, ct);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items, outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("SearchPurchaseRequests").RequireAuthorization("perm:procurement.request")
            .AddEndpointFilter<ValidationFilter<PurchaseRequestQuery>>();

        orgs.MapPost("/{orgId:guid}/purchase-orders", async (
                Guid orgId, CreatePurchaseOrderRequest dto, ProcurementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateOrderAsync(ctx, dto.SupplierId, dto.RequestId, dto.Notes, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/purchase-orders/{outcome.Value.OrderId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreatePurchaseOrder").RequireAuthorization("perm:procurement.order")
            .AddEndpointFilter<ValidationFilter<CreatePurchaseOrderRequest>>();

        orgs.MapGet("/{orgId:guid}/purchase-orders", async (
                Guid orgId, ProcurementService service, HttpContext http, CancellationToken ct,
                string? status = null, Guid? supplierId = null, Guid? itemId = null, int page = 1, int pageSize = 50) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var outcome = await service.SearchOrdersAsync(ctx, status, supplierId,
                    page, pageSize, ct, itemId);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items, outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("SearchPurchaseOrders").RequireAuthorization("perm:procurement.request")
            .AddEndpointFilter<ValidationFilter<PurchaseOrderQuery>>();

        var suppliers = app.MapGroup("/api/v1/suppliers").WithTags("Procurement").RequireAuthorization();

        suppliers.MapPut("/{id:guid}", async (
                Guid id, UpdateSupplierRequest dto, ProcurementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateSupplierAsync(ctx, id, dto.Name, dto.ContactName, dto.Email, dto.Phone, dto.Address, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdateSupplier").RequireAuthorization("perm:procurement.request")
            .AddEndpointFilter<ValidationFilter<UpdateSupplierRequest>>();

        suppliers.MapPost("/{id:guid}/deactivate", async (
                Guid id, ProcurementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DeactivateSupplierAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DeactivateSupplier").RequireAuthorization("perm:procurement.request");

        // G30: supplier intelligence (counted facts only — no scores or rankings).
        suppliers.MapGet("/{id:guid}/intel", async (
                Guid id, SupplierIntelService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.IntelAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SupplierIntel").RequireAuthorization("perm:procurement.request");

        var requests = app.MapGroup("/api/v1/purchase-requests").WithTags("Procurement").RequireAuthorization();

        requests.MapPost("/{id:guid}/submit", async (
                Guid id, ProcurementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SubmitRequestAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SubmitPurchaseRequest").RequireAuthorization("perm:procurement.request");

        requests.MapPost("/{id:guid}/approve", async (
                Guid id, ReviewRequest dto, ProcurementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ApproveRequestAsync(ctx, id, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ApprovePurchaseRequest").RequireAuthorization("perm:procurement.approve")
            .AddEndpointFilter<ValidationFilter<ReviewRequest>>();

        requests.MapPost("/{id:guid}/reject", async (
                Guid id, ReviewRejectRequest dto, ProcurementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RejectRequestAsync(ctx, id, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RejectPurchaseRequest").RequireAuthorization("perm:procurement.approve")
            .AddEndpointFilter<ValidationFilter<ReviewRejectRequest>>();

        requests.MapPost("/{id:guid}/cancel", async (
                Guid id, ProcurementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CancelRequestAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CancelPurchaseRequest").RequireAuthorization("perm:procurement.request");

        var orders = app.MapGroup("/api/v1/purchase-orders").WithTags("Procurement").RequireAuthorization();

        orders.MapGet("/{id:guid}", async (
                Guid id, ProcurementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetOrderAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetPurchaseOrder").RequireAuthorization("perm:procurement.request");

        orders.MapPost("/{id:guid}/lines", async (
                Guid id, AddOrderLineRequest dto, ProcurementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AddLineAsync(ctx, id, dto.ItemId, dto.Quantity, dto.UnitPrice, dto.Currency, ct);
                return outcome.IsSuccess ? Results.Created($"/api/v1/purchase-orders/{id}", outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("AddPurchaseOrderLine").RequireAuthorization("perm:procurement.order")
            .AddEndpointFilter<ValidationFilter<AddOrderLineRequest>>();

        orders.MapPost("/{id:guid}/send", async (
                Guid id, ProcurementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SendOrderAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SendPurchaseOrder").RequireAuthorization("perm:procurement.order");

        orders.MapPost("/{id:guid}/cancel", async (
                Guid id, CancelOrderRequest dto, ProcurementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CancelOrderAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CancelPurchaseOrder").RequireAuthorization("perm:procurement.order")
            .AddEndpointFilter<ValidationFilter<CancelOrderRequest>>();

        orders.MapPost("/{id:guid}/close", async (
                Guid id, ProcurementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CloseOrderAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ClosePurchaseOrder").RequireAuthorization("perm:procurement.order");

        orders.MapPost("/{id:guid}/match-receipt", async (
                Guid id, MatchReceiptRequest dto, ProcurementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.MatchReceiptAsync(ctx, id, dto.LineId, dto.MovementId, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("MatchPurchaseReceipt").RequireAuthorization("perm:procurement.order")
            .AddEndpointFilter<ValidationFilter<MatchReceiptRequest>>();

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
