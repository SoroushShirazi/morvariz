// INV-1: inventory endpoints. Every route is authenticated; mutations additionally require
// inventory permissions (perm:* policies) AND service-level actor checks (defense in depth).
// Path orgIds that disagree with the caller's membership org are rejected before touching services.

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DomainErrors = DentalLab.Domain.Common.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Inventory;
using DentalLab.Api.Middleware;
using DentalLab.Api.Query;
using DentalLab.Application.Inventory;
using DentalLab.Domain.Common;

namespace DentalLab.Api.Endpoints;

public static class InventoryEndpoints
{
    public static IEndpointRouteBuilder MapInventory(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Inventory").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/inventory/items", async (
                Guid orgId, InventoryService service, HttpContext http, CancellationToken ct,
                string? q = null, string? category = null, string? isActive = null,
                string? sort = null, int page = 1, int pageSize = 50) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (!Query.BoolQuery.TryParseNullable(isActive, out var isActiveValue))
                    return Fail(DomainErrors.Validation("isActive must be true, false, 1, or 0."), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var query = new Inventory.ItemQuery(q, category, isActiveValue,
                    page, pageSize, sort);
                var outcome = await service.SearchItemsAsync(ctx, query.Q, query.Category, query.IsActive,
                    query.Page, query.PageSize, ct, query.Sort);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items, outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("SearchInventoryItems").RequireAuthorization("perm:inventory.read")
            .AddEndpointFilter<ValidationFilter<Inventory.ItemQuery>>();

        orgs.MapPost("/{orgId:guid}/inventory/items", async (
                Guid orgId, Inventory.CreateItemRequest dto, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateItemAsync(ctx, dto.Sku, dto.Name, dto.Description,
                    dto.Category, dto.Unit, dto.Supplier, dto.ReorderThreshold, dto.Manufacturer,
                    dto.ManufacturerProductCode, ct, dto.Barcode, dto.TrackingMode,
                    dto.RequiresExpiry, dto.RequiresInspection, dto.ItemStatus);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/inventory/items/{outcome.Value.ItemId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateInventoryItem").RequireAuthorization("perm:inventory.item.manage")
            .AddEndpointFilter<ValidationFilter<Inventory.CreateItemRequest>>();

        orgs.MapGet("/{orgId:guid}/inventory/locations", async (
                Guid orgId, InventoryService service, HttpContext http, CancellationToken ct,
                string? isActive = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (!Query.BoolQuery.TryParseNullable(isActive, out var isActiveValue))
                    return Fail(DomainErrors.Validation("isActive must be true, false, 1, or 0."), http);
                var outcome = await service.ListLocationsAsync(ctx, isActiveValue, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListStockLocations").RequireAuthorization("perm:inventory.read");

        orgs.MapPost("/{orgId:guid}/inventory/locations", async (
                Guid orgId, Inventory.CreateLocationRequest dto, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateLocationAsync(ctx, dto.Name, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/inventory/locations/{outcome.Value.LocationId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateStockLocation").RequireAuthorization("perm:inventory.item.manage")
            .AddEndpointFilter<ValidationFilter<Inventory.CreateLocationRequest>>();

        orgs.MapPut("/{orgId:guid}/inventory/locations/{id:guid}", async (
                Guid orgId, Guid id, Inventory.UpdateLocationRequest dto, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.UpdateLocationAsync(ctx, id, dto.Name, dto.Code, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdateStockLocation").RequireAuthorization("perm:inventory.item.manage")
            .AddEndpointFilter<ValidationFilter<Inventory.UpdateLocationRequest>>();

        orgs.MapPost("/{orgId:guid}/inventory/locations/{id:guid}/deactivate", async (
                Guid orgId, Guid id, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.DeactivateLocationAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.NoContent() : Fail(outcome.Error, http);
            })
            .WithName("DeactivateStockLocation").RequireAuthorization("perm:inventory.item.manage");

        orgs.MapGet("/{orgId:guid}/inventory/balances", async (
                Guid orgId, InventoryService service, HttpContext http, CancellationToken ct,
                Guid? itemId = null, Guid? locationId = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.BalancesAsync(ctx, itemId, locationId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("InventoryBalances").RequireAuthorization("perm:inventory.read");

        orgs.MapGet("/{orgId:guid}/inventory/movements", async (
                Guid orgId, InventoryService service, HttpContext http, CancellationToken ct,
                Guid? itemId = null, Guid? locationId = null, Guid? caseId = null, Guid? taskId = null,
                string? type = null, Guid? reservationId = null, int page = 1, int pageSize = 50) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var query = new Inventory.MovementQuery(itemId, locationId, caseId, taskId, type,
                    page, pageSize, reservationId);
                var outcome = await service.ListMovementsAsync(ctx, query.ItemId, query.LocationId,
                    query.CaseId, query.TaskId, query.Type, query.Page, query.PageSize, ct,
                    reservationId: query.ReservationId);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items, outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("ListStockMovements").RequireAuthorization("perm:inventory.read")
            .AddEndpointFilter<ValidationFilter<Inventory.MovementQuery>>();

        // G19: honest-statistics demand outlook (averages × stated lead time;
        // assumptions echoed, no auto-purchase, no predictions).
        orgs.MapGet("/{orgId:guid}/inventory/demand", async (
                Guid orgId, DemandOutlookService service, HttpContext http, CancellationToken ct,
                int windowDays = 30, int leadTimeDays = 7, Guid? itemId = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.OutlookAsync(ctx, windowDays, leadTimeDays, itemId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("InventoryDemandOutlook").RequireAuthorization("perm:inventory.read");

        orgs.MapPost("/{orgId:guid}/inventory/receipts", async (
                Guid orgId, Inventory.ReceiveRequest dto, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ReceiveAsync(ctx, dto.ItemId, dto.LocationId, dto.Quantity,
                    dto.Unit, dto.Lot, dto.UnitCost, dto.Currency, dto.Reference, dto.OpKey, dto.ExpiryDate, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                // Idempotent replay answers 200 with the original movement; a new receipt is 201.
                // (Same contract as POST /invoices/{id}/payments.)
                return outcome.Value.Replay
                    ? Results.Ok(outcome.Value)
                    : Results.Created($"/api/v1/inventory/movements/{outcome.Value.MovementId}", outcome.Value);
            })
            .WithName("ReceiveStock").RequireAuthorization("perm:inventory.receive")
            .AddEndpointFilter<ValidationFilter<Inventory.ReceiveRequest>>();

        orgs.MapPost("/{orgId:guid}/inventory/opening", async (
                Guid orgId, Inventory.OpeningRequest dto, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.OpenBalanceAsync(ctx, dto.ItemId, dto.LocationId,
                    dto.Quantity, dto.OpKey, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/inventory/movements/{outcome.Value.MovementId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("OpenStockBalance").RequireAuthorization("perm:inventory.receive")
            .AddEndpointFilter<ValidationFilter<Inventory.OpeningRequest>>();

        orgs.MapPost("/{orgId:guid}/inventory/adjustments", async (
                Guid orgId, Inventory.AdjustRequest dto, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.AdjustAsync(ctx, dto.ItemId, dto.LocationId,
                    dto.Quantity, dto.Reason, dto.OpKey, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/inventory/movements/{outcome.Value.MovementId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("AdjustStock").RequireAuthorization("perm:inventory.adjust")
            .AddEndpointFilter<ValidationFilter<Inventory.AdjustRequest>>();

        orgs.MapPost("/{orgId:guid}/inventory/transfers", async (
                Guid orgId, Inventory.TransferRequest dto, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.TransferAsync(ctx, dto.ItemId, dto.FromLocationId,
                    dto.ToLocationId, dto.Quantity, dto.OpKey, dto.Lot, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/inventory/movements/{outcome.Value.Out.MovementId}",
                        new { @out = outcome.Value.Out, @in = outcome.Value.In })
                    : Fail(outcome.Error, http);
            })
            .WithName("TransferStock").RequireAuthorization("perm:inventory.adjust")
            .AddEndpointFilter<ValidationFilter<Inventory.TransferRequest>>();

        orgs.MapGet("/{orgId:guid}/inventory/reservations", async (
                Guid orgId, InventoryService service, HttpContext http, CancellationToken ct,
                Guid? itemId = null, Guid? caseId = null, Guid? taskId = null, string? status = null,
                int page = 1, int pageSize = 50) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var query = new Inventory.ReservationQuery(itemId, caseId, taskId, status,
                    page, pageSize);
                var outcome = await service.SearchReservationsAsync(ctx, query.ItemId, query.CaseId,
                    query.TaskId, query.Status, query.Page, query.PageSize, ct);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items, outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("SearchReservations").RequireAuthorization("perm:inventory.read")
            .AddEndpointFilter<ValidationFilter<Inventory.ReservationQuery>>();

        orgs.MapPost("/{orgId:guid}/inventory/reservations", async (
                Guid orgId, Inventory.ReserveRequest dto, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ReserveAsync(ctx, dto.ItemId, dto.LocationId, dto.Quantity,
                    dto.CaseId, dto.TaskId, dto.OpKey, dto.Note, dto.Lot, dto.ExpiryDate, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/inventory/reservations/{outcome.Value.ReservationId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("ReserveStock").RequireAuthorization("perm:inventory.reserve")
            .AddEndpointFilter<ValidationFilter<Inventory.ReserveRequest>>();

        // G26: lot recall — which receipts brought a batch in and which cases consumed it.
        orgs.MapGet("/{orgId:guid}/inventory/lots/usage", async (
                Guid orgId, InventoryService service, HttpContext http, CancellationToken ct,
                Guid? itemId = null, string? lot = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (!itemId.HasValue || string.IsNullOrWhiteSpace(lot))
                    return Fail(DomainErrors.Validation("itemId and lot are required."), http);
                var outcome = await service.TraceLotAsync(ctx, itemId.Value, lot, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("TraceLotUsage").RequireAuthorization("perm:inventory.read");

        var items = app.MapGroup("/api/v1/inventory/items").WithTags("Inventory").RequireAuthorization();

        items.MapGet("/{id:guid}", async (
                Guid id, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetItemAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetInventoryItem").RequireAuthorization("perm:inventory.read");

        items.MapPut("/{id:guid}", async (
                Guid id, Inventory.UpdateItemRequest dto, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateItemAsync(ctx, id, dto.Name, dto.Description,
                    dto.Category, dto.Supplier, dto.ReorderThreshold, dto.Manufacturer,
                    dto.ManufacturerProductCode, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdateInventoryItem").RequireAuthorization("perm:inventory.item.manage")
            .AddEndpointFilter<ValidationFilter<Inventory.UpdateItemRequest>>();

        items.MapPost("/{id:guid}/deactivate", async (
                Guid id, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetItemActiveAsync(ctx, id, false, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("DeactivateInventoryItem").RequireAuthorization("perm:inventory.item.manage");

        items.MapPost("/{id:guid}/reactivate", async (
                Guid id, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetItemActiveAsync(ctx, id, true, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ReactivateInventoryItem").RequireAuthorization("perm:inventory.item.manage");

        var reservations = app.MapGroup("/api/v1/inventory/reservations").WithTags("Inventory").RequireAuthorization();

        reservations.MapGet("/{id:guid}", async (
                Guid id, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetReservationAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetReservation").RequireAuthorization("perm:inventory.read");

        reservations.MapPost("/{id:guid}/consume", async (
                Guid id, Inventory.ConsumeRequest dto, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ConsumeAsync(ctx, id, dto.Quantity, dto.Reason, false, dto.OpKey, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ConsumeReservation").RequireAuthorization("perm:inventory.consume")
            .AddEndpointFilter<ValidationFilter<Inventory.ConsumeRequest>>();

        reservations.MapPost("/{id:guid}/waste", async (
                Guid id, Inventory.WasteRequest dto, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ConsumeAsync(ctx, id, dto.Quantity, dto.Reason, true, dto.OpKey, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("WasteReservation").RequireAuthorization("perm:inventory.consume")
            .AddEndpointFilter<ValidationFilter<Inventory.WasteRequest>>();

        reservations.MapPost("/{id:guid}/release", async (
                Guid id, Inventory.ReleaseRequest dto, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReleaseAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReleaseReservation").RequireAuthorization("perm:inventory.reserve")
            .AddEndpointFilter<ValidationFilter<Inventory.ReleaseRequest>>();

        reservations.MapPost("/consume-direct", async (
                Inventory.DirectConsumeRequest dto, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ConsumeDirectAsync(ctx, dto.ItemId, dto.LocationId,
                    dto.Quantity, dto.TaskId, dto.Reason, false, dto.OpKey, ct, dto.LotId);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ConsumeDirect").RequireAuthorization("perm:inventory.consume")
            .AddEndpointFilter<ValidationFilter<Inventory.DirectConsumeRequest>>();

        reservations.MapPost("/waste-direct", async (
                Inventory.DirectConsumeRequest dto, InventoryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ConsumeDirectAsync(ctx, dto.ItemId, dto.LocationId,
                    dto.Quantity, dto.TaskId, dto.Reason, true, dto.OpKey, ct, dto.LotId);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("WasteDirect").RequireAuthorization("perm:inventory.consume")
            .AddEndpointFilter<ValidationFilter<Inventory.DirectConsumeRequest>>();

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
