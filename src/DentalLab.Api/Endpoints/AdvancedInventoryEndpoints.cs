// Module 10: Advanced Inventory & Traceability API surface. Organization-scoped,
// authenticated, permission-checked; services enforce tenant/branch/warehouse
// scope, SoD, rowversion concurrency and idempotency. Domain entities never cross
// the API boundary.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Identity;
using DentalLab.Application.Inventory;
using DentalLab.Application.Queue;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class AdvancedInventoryEndpoints
{
    public sealed record WarehouseMemberBody(Guid MembershipId);
    public sealed record ReceiptLineDecisionBody(string? Note, string? InspectionReference);

    public static IEndpointRouteBuilder MapAdvancedInventory(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/v1/orgs/{orgId:guid}/inventory-ops")
            .WithTags("Advanced Inventory & Traceability").RequireAuthorization();

        // ---- settings ----
        g.MapGet("/settings", async (Guid orgId, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.GetSettingsAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetAdvancedInventorySettings").RequireAuthorization("perm:inventory.read");

        g.MapPut("/settings", async (Guid orgId, InventorySettingsInput dto, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.UpdateSettingsAsync(ctx, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("UpdateAdvancedInventorySettings").RequireAuthorization("perm:inventory.warehouse.manage");

        // ---- warehouses ----
        g.MapGet("/warehouses", async (Guid orgId, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ListWarehousesAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListInventoryWarehouses").RequireAuthorization("perm:inventory.read");

        g.MapPost("/warehouses", async (Guid orgId, WarehouseInput dto, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.CreateWarehouseAsync(ctx, dto, ct); return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/inventory-ops/warehouses/{r.Value.WarehouseId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateInventoryWarehouse").RequireAuthorization("perm:inventory.warehouse.manage");

        g.MapPut("/warehouses/{warehouseId:guid}", async (Guid orgId, Guid warehouseId, WarehouseInput dto, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.UpdateWarehouseAsync(ctx, warehouseId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("UpdateInventoryWarehouse").RequireAuthorization("perm:inventory.warehouse.manage");

        g.MapGet("/warehouses/{warehouseId:guid}/members", async (Guid orgId, Guid warehouseId, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ListWarehouseMembersAsync(ctx, warehouseId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListInventoryWarehouseMembers").RequireAuthorization("perm:inventory.read");

        g.MapPost("/warehouses/{warehouseId:guid}/members", async (Guid orgId, Guid warehouseId, WarehouseMemberBody dto, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.AddWarehouseMemberAsync(ctx, warehouseId, dto.MembershipId, ct); return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/inventory-ops/warehouses/{warehouseId}/members/{r.Value.MembershipId}", r.Value) : Fail(r.Error, http);
        }).WithName("AddInventoryWarehouseMember").RequireAuthorization("perm:inventory.warehouse.manage");

        g.MapDelete("/warehouses/{warehouseId:guid}/members/{membershipId:guid}", async (Guid orgId, Guid warehouseId, Guid membershipId, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.RemoveWarehouseMemberAsync(ctx, warehouseId, membershipId, ct); return r.IsSuccess ? Results.NoContent() : Fail(r.Error, http);
        }).WithName("RemoveInventoryWarehouseMember").RequireAuthorization("perm:inventory.warehouse.manage");

        // ---- location profiles ----
        g.MapGet("/locations", async (Guid orgId, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ListLocationProfilesAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListInventoryLocationProfiles").RequireAuthorization("perm:inventory.read");

        g.MapPut("/locations/{locationId:guid}/profile", async (Guid orgId, Guid locationId, LocationProfileInput dto, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.UpdateLocationProfileAsync(ctx, locationId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("UpdateInventoryLocationProfile").RequireAuthorization("perm:inventory.warehouse.manage");

        // ---- material profiles / variants / units ----
        g.MapGet("/profiles", async (Guid orgId, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ListItemProfilesAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListMaterialInventoryProfiles").RequireAuthorization("perm:inventory.read");

        g.MapGet("/items/{itemId:guid}/profile", async (Guid orgId, Guid itemId, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.GetItemProfileAsync(ctx, itemId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetMaterialInventoryProfile").RequireAuthorization("perm:inventory.read");

        g.MapPut("/items/{itemId:guid}/profile", async (Guid orgId, Guid itemId, ItemProfileInput dto, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.UpdateItemProfileAsync(ctx, itemId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("UpdateMaterialInventoryProfile").RequireAuthorization("perm:inventory.item.manage");

        g.MapGet("/items/{itemId:guid}/variants", async (Guid orgId, Guid itemId, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ListVariantsAsync(ctx, itemId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListInventoryItemVariants").RequireAuthorization("perm:inventory.read");

        g.MapPost("/items/{itemId:guid}/variants", async (Guid orgId, Guid itemId, ItemVariantInput dto, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.CreateVariantAsync(ctx, itemId, dto, ct); return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/inventory-ops/variants/{r.Value.VariantId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateInventoryItemVariant").RequireAuthorization("perm:inventory.item.manage");

        g.MapPut("/variants/{variantId:guid}", async (Guid orgId, Guid variantId, ItemVariantInput dto, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.UpdateVariantAsync(ctx, variantId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("UpdateInventoryItemVariant").RequireAuthorization("perm:inventory.item.manage");

        g.MapGet("/units", async (Guid orgId, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ListUnitsAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListInventoryUnits").RequireAuthorization("perm:inventory.read");

        g.MapPost("/units", async (Guid orgId, UnitDefinitionInput dto, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.CreateUnitAsync(ctx, dto, ct); return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/inventory-ops/units/{r.Value.UnitId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateInventoryUnit").RequireAuthorization("perm:inventory.item.manage");

        g.MapPut("/units/{unitId:guid}", async (Guid orgId, Guid unitId, UnitDefinitionInput dto, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.UpdateUnitAsync(ctx, unitId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("UpdateInventoryUnit").RequireAuthorization("perm:inventory.item.manage");

        // ---- goods receipts ----
        g.MapGet("/receipts", async (Guid orgId, string? status, int? page, int? pageSize, GoodsReceiptService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ListAsync(ctx, status, page ?? 1, pageSize ?? 25, ct);
            return r.IsSuccess ? Results.Ok(new { items = r.Value.Items, total = r.Value.Total, page = page ?? 1, pageSize = pageSize ?? 25 }) : Fail(r.Error, http);
        }).WithName("ListGoodsReceipts").RequireAuthorization("perm:inventory.read");

        g.MapPost("/receipts", async (Guid orgId, CreateGoodsReceiptInput dto, GoodsReceiptService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.CreateAsync(ctx, dto, ct); return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/inventory-ops/receipts/{r.Value.ReceiptId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateGoodsReceipt").RequireAuthorization("perm:inventory.receive");

        g.MapGet("/receipts/{receiptId:guid}", async (Guid orgId, Guid receiptId, GoodsReceiptService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.GetAsync(ctx, receiptId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetGoodsReceipt").RequireAuthorization("perm:inventory.read");

        g.MapPost("/receipts/{receiptId:guid}/submit", async (Guid orgId, Guid receiptId, GoodsReceiptService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.SubmitAsync(ctx, receiptId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("SubmitGoodsReceipt").RequireAuthorization("perm:inventory.receive");

        g.MapPost("/receipts/{receiptId:guid}/receive", async (Guid orgId, Guid receiptId, ReceiveGoodsReceiptInput? dto, GoodsReceiptService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ReceiveAsync(ctx, receiptId, dto ?? new ReceiveGoodsReceiptInput(null), ct);
            return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ReceiveGoodsReceipt").RequireAuthorization("perm:inventory.receive");

        g.MapPost("/receipts/{receiptId:guid}/lines/{lineId:guid}/accept", async (Guid orgId, Guid receiptId, Guid lineId, ReceiptLineDecisionBody? dto, GoodsReceiptService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.DecideLineAsync(ctx, receiptId, new ReceiptLineDecisionInput(lineId, dto?.Note, dto?.InspectionReference), true, ct);
            return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("AcceptGoodsReceiptLine").RequireAuthorization("perm:inventory.receipt.approve");

        g.MapPost("/receipts/{receiptId:guid}/lines/{lineId:guid}/reject", async (Guid orgId, Guid receiptId, Guid lineId, ReceiptLineDecisionBody? dto, GoodsReceiptService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.DecideLineAsync(ctx, receiptId, new ReceiptLineDecisionInput(lineId, dto?.Note, dto?.InspectionReference), false, ct);
            return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("RejectGoodsReceiptLine").RequireAuthorization("perm:inventory.receipt.approve");

        // ---- batches / genealogy / opening ----
        g.MapGet("/batches", async (Guid orgId, Guid? itemId, string? status, string? query, string? expiryFilter, bool? includeExpired, int? page, int? pageSize, BatchQuarantineService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ListLotsAsync(ctx, itemId, status, query, expiryFilter, includeExpired ?? false, page ?? 1, pageSize ?? 25, ct);
            return r.IsSuccess ? Results.Ok(new { items = r.Value.Items, total = r.Value.Total, page = page ?? 1, pageSize = pageSize ?? 25 }) : Fail(r.Error, http);
        }).WithName("ListAdvancedInventoryBatches").RequireAuthorization("perm:inventory.read");

        g.MapGet("/batches/expiring", async (Guid orgId, Guid? itemId, int? page, int? pageSize, BatchQuarantineService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ListLotsAsync(ctx, itemId, null, null, "expiring", false, page ?? 1, pageSize ?? 50, ct);
            return r.IsSuccess ? Results.Ok(new { items = r.Value.Items, total = r.Value.Total }) : Fail(r.Error, http);
        }).WithName("ListExpiringInventoryBatches").RequireAuthorization("perm:inventory.read");

        g.MapGet("/batches/expired", async (Guid orgId, Guid? itemId, int? page, int? pageSize, BatchQuarantineService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ListLotsAsync(ctx, itemId, null, null, "expired", true, page ?? 1, pageSize ?? 50, ct);
            return r.IsSuccess ? Results.Ok(new { items = r.Value.Items, total = r.Value.Total }) : Fail(r.Error, http);
        }).WithName("ListExpiredInventoryBatches").RequireAuthorization("perm:inventory.read");

        g.MapGet("/batches/{lotId:guid}", async (Guid orgId, Guid lotId, BatchQuarantineService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.GetLotAsync(ctx, lotId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetAdvancedInventoryBatch").RequireAuthorization("perm:inventory.read");

        g.MapPost("/batches/{lotId:guid}/open", async (Guid orgId, Guid lotId, OpenBatchInput dto, BatchQuarantineService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.OpenBatchAsync(ctx, lotId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("OpenInventoryBatchPackage").RequireAuthorization("perm:inventory.batch.manage");

        g.MapPost("/batches/{lotId:guid}/split", async (Guid orgId, Guid lotId, SplitBatchInput dto, BatchQuarantineService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.SplitBatchAsync(ctx, lotId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("SplitInventoryBatch").RequireAuthorization("perm:inventory.batch.manage");

        g.MapPost("/batches/{lotId:guid}/repackage", async (Guid orgId, Guid lotId, RepackageBatchInput dto, BatchQuarantineService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.RepackageBatchAsync(ctx, lotId, dto, ct); return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/inventory-ops/batches/{r.Value.LotId}", r.Value) : Fail(r.Error, http);
        }).WithName("RepackageInventoryBatch").RequireAuthorization("perm:inventory.batch.manage");

        g.MapPost("/batches/merge", async (Guid orgId, MergeBatchInput dto, BatchQuarantineService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.MergeBatchesAsync(ctx, dto, ct); return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/inventory-ops/batches/{r.Value.LotId}", r.Value) : Fail(r.Error, http);
        }).WithName("MergeInventoryBatches").RequireAuthorization("perm:inventory.batch.manage");

        // ---- quarantine ----
        g.MapGet("/quarantines", async (Guid orgId, Guid? itemId, Guid? lotId, string? status, int? page, int? pageSize, BatchQuarantineService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ListQuarantinesAsync(ctx, itemId, lotId, status, page ?? 1, pageSize ?? 25, ct);
            return r.IsSuccess ? Results.Ok(new { items = r.Value.Items, total = r.Value.Total }) : Fail(r.Error, http);
        }).WithName("ListStockQuarantines").RequireAuthorization("perm:inventory.read");

        g.MapPost("/quarantines", async (Guid orgId, CreateQuarantineInput dto, BatchQuarantineService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.CreateQuarantineAsync(ctx, dto, ct); return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/inventory-ops/quarantines/{r.Value.QuarantineId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateStockQuarantine").RequireAuthorization("perm:inventory.quarantine.manage");

        g.MapGet("/quarantines/{quarantineId:guid}", async (Guid orgId, Guid quarantineId, BatchQuarantineService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.GetQuarantineAsync(ctx, quarantineId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetStockQuarantine").RequireAuthorization("perm:inventory.read");

        g.MapPost("/quarantines/{quarantineId:guid}/decision", async (Guid orgId, Guid quarantineId, QuarantineDecisionInput dto, BatchQuarantineService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.DecideQuarantineAsync(ctx, quarantineId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("DecideStockQuarantine").RequireAuthorization("perm:inventory.read");

        // ---- availability & reservations ----
        g.MapGet("/availability", async (Guid orgId, Guid itemId, decimal quantity, string? unit, string? policy, Guid? warehouseId, Guid? specificLotId, string? specificReason, MaterialReservationService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.EvaluateAvailabilityAsync(ctx, new AvailabilityEvaluateInput(itemId, quantity, unit, policy, warehouseId, specificLotId, specificReason), ct);
            return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("EvaluateInventoryAvailability").RequireAuthorization("perm:inventory.read");

        g.MapPost("/availability/evaluate", async (Guid orgId, AvailabilityEvaluateInput dto, MaterialReservationService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.EvaluateAvailabilityAsync(ctx, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("EvaluateInventoryAvailabilityPost").RequireAuthorization("perm:inventory.read");

        g.MapGet("/reservations", async (Guid orgId, string? status, int? page, int? pageSize, MaterialReservationService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ListRequestsAsync(ctx, status, page ?? 1, pageSize ?? 25, ct);
            return r.IsSuccess ? Results.Ok(new { items = r.Value.Items, total = r.Value.Total }) : Fail(r.Error, http);
        }).WithName("ListMaterialReservations").RequireAuthorization("perm:inventory.read");

        g.MapPost("/reservations", async (Guid orgId, CreateReservationRequestInput dto, MaterialReservationService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.CreateRequestAsync(ctx, dto, ct); return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/inventory-ops/reservations/{r.Value.ReservationRequestId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateMaterialReservation").RequireAuthorization("perm:inventory.reserve");

        g.MapGet("/reservations/{requestId:guid}", async (Guid orgId, Guid requestId, MaterialReservationService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.GetRequestAsync(ctx, requestId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetMaterialReservation").RequireAuthorization("perm:inventory.read");

        g.MapPost("/reservations/{requestId:guid}/allocate", async (Guid orgId, Guid requestId, ReservationAllocateInput dto, MaterialReservationService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.AllocateAsync(ctx, requestId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("AllocateMaterialReservation").RequireAuthorization("perm:inventory.reserve");

        g.MapPost("/reservations/{requestId:guid}/confirm", async (Guid orgId, Guid requestId, ReservationDecisionInput dto, MaterialReservationService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ConfirmAsync(ctx, requestId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ConfirmMaterialReservation").RequireAuthorization("perm:inventory.reserve");

        g.MapPost("/reservations/{requestId:guid}/release", async (Guid orgId, Guid requestId, ReservationDecisionInput dto, MaterialReservationService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ReleaseAsync(ctx, requestId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ReleaseMaterialReservation").RequireAuthorization("perm:inventory.reserve");

        g.MapPost("/reservations/{requestId:guid}/cancel", async (Guid orgId, Guid requestId, ReservationDecisionInput dto, MaterialReservationService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.CancelAsync(ctx, requestId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("CancelMaterialReservation").RequireAuthorization("perm:inventory.reserve");

        // ---- transfers ----
        g.MapGet("/transfers", async (Guid orgId, string? status, int? page, int? pageSize, StockOperationsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ListTransfersAsync(ctx, status, page ?? 1, pageSize ?? 25, ct);
            return r.IsSuccess ? Results.Ok(new { items = r.Value.Items, total = r.Value.Total }) : Fail(r.Error, http);
        }).WithName("ListStockTransfers").RequireAuthorization("perm:inventory.read");

        g.MapPost("/transfers", async (Guid orgId, CreateTransferInput dto, StockOperationsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.CreateTransferAsync(ctx, dto, ct); return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/inventory-ops/transfers/{r.Value.TransferId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateStockTransfer").RequireAuthorization("perm:inventory.adjust");

        g.MapGet("/transfers/{transferId:guid}", async (Guid orgId, Guid transferId, StockOperationsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.GetTransferAsync(ctx, transferId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetStockTransfer").RequireAuthorization("perm:inventory.read");

        g.MapPost("/transfers/{transferId:guid}/approve", async (Guid orgId, Guid transferId, TransferDecisionInput dto, StockOperationsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ApproveTransferAsync(ctx, transferId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ApproveStockTransfer").RequireAuthorization("perm:inventory.adjust.approve");

        g.MapPost("/transfers/{transferId:guid}/reject", async (Guid orgId, Guid transferId, TransferDecisionInput dto, StockOperationsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.RejectTransferAsync(ctx, transferId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("RejectStockTransfer").RequireAuthorization("perm:inventory.adjust.approve");

        g.MapPost("/transfers/{transferId:guid}/dispatch", async (Guid orgId, Guid transferId, StockOperationsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.DispatchTransferAsync(ctx, transferId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("DispatchStockTransfer").RequireAuthorization("perm:inventory.adjust");

        g.MapPost("/transfers/{transferId:guid}/receive", async (Guid orgId, Guid transferId, TransferReceiveInput? dto, StockOperationsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ReceiveTransferAsync(ctx, transferId, dto ?? new TransferReceiveInput(null, null, null), ct);
            return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ReceiveStockTransfer").RequireAuthorization("perm:inventory.adjust");

        g.MapPost("/transfers/{transferId:guid}/discrepancy", async (Guid orgId, Guid transferId, TransferDiscrepancyInput dto, StockOperationsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ReportTransferDiscrepancyAsync(ctx, transferId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ReportStockTransferDiscrepancy").RequireAuthorization("perm:inventory.adjust");

        g.MapPost("/transfers/{transferId:guid}/cancel", async (Guid orgId, Guid transferId, TransferDecisionInput dto, StockOperationsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.CancelTransferAsync(ctx, transferId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("CancelStockTransfer").RequireAuthorization("perm:inventory.adjust");

        // ---- adjustments ----
        g.MapGet("/adjustments", async (Guid orgId, string? status, int? page, int? pageSize, StockOperationsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ListAdjustmentsAsync(ctx, status, page ?? 1, pageSize ?? 25, ct);
            return r.IsSuccess ? Results.Ok(new { items = r.Value.Items, total = r.Value.Total }) : Fail(r.Error, http);
        }).WithName("ListStockAdjustments").RequireAuthorization("perm:inventory.read");

        g.MapPost("/adjustments", async (Guid orgId, CreateAdjustmentInput dto, StockOperationsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.CreateAdjustmentAsync(ctx, dto, ct); return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/inventory-ops/adjustments/{r.Value.AdjustmentId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateStockAdjustment").RequireAuthorization("perm:inventory.adjust");

        g.MapGet("/adjustments/{adjustmentId:guid}", async (Guid orgId, Guid adjustmentId, StockOperationsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.GetAdjustmentAsync(ctx, adjustmentId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetStockAdjustment").RequireAuthorization("perm:inventory.read");

        g.MapPost("/adjustments/{adjustmentId:guid}/approve", async (Guid orgId, Guid adjustmentId, AdjustmentDecisionInput dto, StockOperationsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ApproveAdjustmentAsync(ctx, adjustmentId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ApproveStockAdjustment").RequireAuthorization("perm:inventory.adjust.approve");

        g.MapPost("/adjustments/{adjustmentId:guid}/reject", async (Guid orgId, Guid adjustmentId, AdjustmentDecisionInput dto, StockOperationsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.RejectAdjustmentAsync(ctx, adjustmentId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("RejectStockAdjustment").RequireAuthorization("perm:inventory.adjust.approve");

        g.MapPost("/adjustments/{adjustmentId:guid}/post", async (Guid orgId, Guid adjustmentId, StockOperationsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.PostAdjustmentAsync(ctx, adjustmentId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("PostStockAdjustment").RequireAuthorization("perm:inventory.adjust");

        // ---- storage readings & deviations ----
        g.MapGet("/storage-readings", async (Guid orgId, Guid? locationId, int? limit, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ListReadingsAsync(ctx, locationId, limit ?? 100, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListStorageReadings").RequireAuthorization("perm:inventory.read");

        g.MapPost("/storage-readings", async (Guid orgId, StorageReadingInput dto, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.RecordReadingAsync(ctx, dto, ct); return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/inventory-ops/storage-readings/{r.Value.ReadingId}", r.Value) : Fail(r.Error, http);
        }).WithName("RecordStorageReading").RequireAuthorization("perm:inventory.storage.record");

        g.MapGet("/storage-deviations", async (Guid orgId, string? status, int? page, int? pageSize, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ListDeviationsAsync(ctx, status, page ?? 1, pageSize ?? 25, ct);
            return r.IsSuccess ? Results.Ok(new { items = r.Value.Items, total = r.Value.Total }) : Fail(r.Error, http);
        }).WithName("ListStorageDeviations").RequireAuthorization("perm:inventory.read");

        g.MapPost("/storage-deviations/{deviationId:guid}/decision", async (Guid orgId, Guid deviationId, StorageDeviationDecisionInput dto, AdvancedInventoryCatalogService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.DecideDeviationAsync(ctx, deviationId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("DecideStorageDeviation").RequireAuthorization("perm:inventory.storage.manage");

        // ---- traceability ----
        g.MapGet("/traceability/batches/{lotId:guid}", async (Guid orgId, Guid lotId, TraceabilityRecallService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.TraceBatchAsync(ctx, lotId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("TraceInventoryBatch").RequireAuthorization("perm:inventory.traceability.read");

        g.MapGet("/traceability/cases/{caseId:guid}", async (Guid orgId, Guid caseId, TraceabilityRecallService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.TraceCaseAsync(ctx, caseId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("TraceInventoryCase").RequireAuthorization("perm:inventory.traceability.read");

        g.MapGet("/traceability/manufacturer-lots/{manufacturerLot}", async (Guid orgId, string manufacturerLot, TraceabilityRecallService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.TraceManufacturerLotAsync(ctx, manufacturerLot, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("TraceManufacturerLot").RequireAuthorization("perm:inventory.traceability.read");

        g.MapGet("/traceability/receipts/{receiptId:guid}", async (Guid orgId, Guid receiptId, TraceabilityRecallService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.TraceReceiptAsync(ctx, receiptId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("TraceInventoryReceipt").RequireAuthorization("perm:inventory.traceability.read");

        g.MapGet("/traceability/production-orders/{caseId:guid}", async (Guid orgId, Guid caseId, TraceabilityRecallService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.TraceCaseAsync(ctx, caseId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("TraceProductionOrderInventory").RequireAuthorization("perm:inventory.traceability.read");

        g.MapGet("/traceability/export.csv", async (Guid orgId, Guid lotId, TraceabilityRecallService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ExportBatchTraceCsvAsync(ctx, lotId, ct);
            return r.IsSuccess ? Results.File(System.Text.Encoding.UTF8.GetBytes(r.Value), "text/csv; charset=utf-8", $"inventory-trace-{lotId:N}.csv") : Fail(r.Error, http);
        }).WithName("ExportInventoryTraceability").RequireAuthorization("perm:inventory.export");

        // ---- recalls ----
        g.MapGet("/recalls", async (Guid orgId, string? status, int? page, int? pageSize, TraceabilityRecallService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ListRecallsAsync(ctx, status, page ?? 1, pageSize ?? 25, ct);
            return r.IsSuccess ? Results.Ok(new { items = r.Value.Items, total = r.Value.Total }) : Fail(r.Error, http);
        }).WithName("ListBatchRecalls").RequireAuthorization("perm:inventory.read");

        g.MapPost("/recalls", async (Guid orgId, CreateRecallInput dto, TraceabilityRecallService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.CreateRecallAsync(ctx, dto, ct); return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/inventory-ops/recalls/{r.Value.RecallId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateBatchRecall").RequireAuthorization("perm:inventory.recall.manage");

        g.MapGet("/recalls/{recallId:guid}", async (Guid orgId, Guid recallId, TraceabilityRecallService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.GetRecallAsync(ctx, recallId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetBatchRecall").RequireAuthorization("perm:inventory.read");

        g.MapGet("/recalls/{recallId:guid}/impact", async (Guid orgId, Guid recallId, TraceabilityRecallService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.GetRecallImpactAsync(ctx, recallId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetBatchRecallImpact").RequireAuthorization("perm:inventory.traceability.read");

        g.MapPost("/recalls/{recallId:guid}/contain", async (Guid orgId, Guid recallId, RecallDecisionInput dto, TraceabilityRecallService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ContainRecallAsync(ctx, recallId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ContainBatchRecall").RequireAuthorization("perm:inventory.recall.manage");

        g.MapPost("/recalls/{recallId:guid}/review", async (Guid orgId, Guid recallId, RecallDecisionInput dto, TraceabilityRecallService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.ReviewRecallAsync(ctx, recallId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ReviewBatchRecall").RequireAuthorization("perm:inventory.recall.manage");

        g.MapPost("/recalls/{recallId:guid}/close", async (Guid orgId, Guid recallId, RecallDecisionInput dto, TraceabilityRecallService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.CloseRecallAsync(ctx, recallId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("CloseBatchRecall").RequireAuthorization("perm:inventory.recall.close");

        // ---- overview / valuation / replenishment / analytics / reconciliation / maintenance ----
        g.MapGet("/overview", async (Guid orgId, InventoryInsightsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.GetOverviewAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetAdvancedInventoryOverview").RequireAuthorization("perm:inventory.read");

        g.MapGet("/valuation", async (Guid orgId, InventoryInsightsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.GetValuationAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetInventoryValuation").RequireAuthorization("perm:inventory.valuation.read");

        g.MapGet("/replenishment", async (Guid orgId, InventoryInsightsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.GetReplenishmentAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetInventoryReplenishment").RequireAuthorization("perm:inventory.read");

        g.MapGet("/analytics", async (Guid orgId, InventoryInsightsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.GetAnalyticsAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetInventoryAnalytics").RequireAuthorization("perm:inventory.read");

        g.MapGet("/reconciliation", async (Guid orgId, InventoryInsightsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.GetReconciliationAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetInventoryReconciliation").RequireAuthorization("perm:inventory.read");

        g.MapPost("/reconciliation/run", async (Guid orgId, InventoryInsightsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.RunReconciliationAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("RunInventoryReconciliation").RequireAuthorization("perm:inventory.read");

        g.MapPost("/maintenance/scan", async (Guid orgId, InventoryInsightsService s, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await s.RunMaintenanceScanAsync(ctx, ctx.MembershipId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ScanAdvancedInventoryMaintenance").RequireAuthorization("perm:inventory.warehouse.manage");

        g.MapPost("/maintenance/scan-job", async (Guid orgId, IJobQueue queue, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            if (!ctx.Has("inventory.warehouse.manage")) return Fail(DomainErrors.Forbidden(), http);
            var payload = System.Text.Json.JsonSerializer.Serialize(new { orgId = ctx.OrgId, actorMembershipId = ctx.MembershipId });
            var enqueued = await queue.EnqueueAsync(new JobRequest(
                InventoryJobTypes.MaintenanceScan, payload, ctx.OrgId,
                $"inventory-maintenance:{ctx.OrgId:N}:{DateTimeOffset.UtcNow:yyyyMMddHH}", Priority: 40), ct);
            return enqueued.IsSuccess
                ? Results.Accepted($"/api/v1/orgs/{orgId}/inventory-ops/maintenance/scan-job", new { jobId = enqueued.Value })
                : Fail(enqueued.Error, http);
        }).WithName("EnqueueAdvancedInventoryMaintenance").RequireAuthorization("perm:inventory.warehouse.manage");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);
    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
