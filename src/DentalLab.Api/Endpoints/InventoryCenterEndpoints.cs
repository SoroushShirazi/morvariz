// Phase 33: Smart Inventory & Material Traceability API.
// All routes are authenticated, tenant-scoped by the service, and rechecked for
// branch/lot/item relationships. The stock ledger remains authoritative.

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Inventory;
using DentalLab.Api.Middleware;
using DentalLab.Api.Query;
using DentalLab.Application.Identity;
using DentalLab.Application.Inventory;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class InventoryCenterEndpoints
{
    public static IEndpointRouteBuilder MapInventoryCenter(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs/{orgId:guid}/inventory-center")
            .WithTags("Smart Inventory").RequireAuthorization();

        orgs.MapGet("/overview", async (Guid orgId, InventoryIntelligenceService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetOverviewAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetInventoryCenterOverview").RequireAuthorization("perm:inventory.read");

        orgs.MapGet("/shortages", async (Guid orgId, InventoryIntelligenceService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetShortagesAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetInventoryShortages").RequireAuthorization("perm:inventory.read");

        orgs.MapGet("/lots", async (Guid orgId, InventoryIntelligenceService service, HttpContext http,
            Guid? itemId = null, string? status = null, string? q = null, bool? expiringOnly = null,
            int page = 1, int pageSize = 50, CancellationToken ct = default) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            (page, pageSize) = Paged.Of(page, pageSize);
            var outcome = await service.SearchLotsAsync(ctx, itemId, status, q, expiringOnly, page, pageSize, ct);
            if (outcome.IsFailure) return Fail(outcome.Error, http);
            return Results.Ok(new { items = outcome.Value.Items, total = outcome.Value.Total, page, pageSize, max = Paged.DefaultMax });
        }).WithName("SearchInventoryLots").RequireAuthorization("perm:inventory.read");

        orgs.MapGet("/lots/{lotId:guid}", async (Guid orgId, Guid lotId,
            InventoryIntelligenceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetLotAsync(ctx, lotId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetInventoryLot").RequireAuthorization("perm:inventory.read");

        orgs.MapPost("/lots/receive", async (Guid orgId, LotReceiveRequest dto,
            InventoryIntelligenceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReceiveLotAsync(ctx, dto.ItemId, dto.LocationId, dto.Quantity,
                dto.Unit, dto.LotNumber, dto.SupplierLot, dto.ManufacturerLot, dto.SupplierId,
                dto.PurchaseOrderId, dto.ManufactureDate, dto.ExpiryDate, dto.UnitCost, dto.Currency,
                dto.Reference, dto.Notes, dto.OpKey, ct);
            if (outcome.IsFailure) return Fail(outcome.Error, http);
            // Idempotent replay answers 200 with the original lot; a new receipt is 201.
            // (Same contract as POST /invoices/{id}/payments.)
            return outcome.Value.Replay
                ? Results.Ok(outcome.Value.Lot)
                : Results.Created($"/api/v1/orgs/{orgId}/inventory-center/lots/{outcome.Value.Lot.LotId}", outcome.Value.Lot);
        }).WithName("ReceiveInventoryLot").RequireAuthorization("perm:inventory.receive")
            .AddEndpointFilter<ValidationFilter<LotReceiveRequest>>();

        orgs.MapPost("/lots/{lotId:guid}/accept", async (Guid orgId, Guid lotId,
            LotQualityNoteRequest dto, InventoryIntelligenceService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AcceptLotAsync(ctx, lotId, dto.Note, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("AcceptInventoryLot").RequireAuthorization("perm:quality.inspect")
            .AddEndpointFilter<ValidationFilter<LotQualityNoteRequest>>();

        orgs.MapPost("/lots/{lotId:guid}/reject", async (Guid orgId, Guid lotId,
            LotRejectRequest dto, InventoryIntelligenceService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RejectLotAsync(ctx, lotId, dto.Reason, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RejectInventoryLot").RequireAuthorization("perm:quality.inspect")
            .AddEndpointFilter<ValidationFilter<LotRejectRequest>>();

        orgs.MapPost("/lots/{lotId:guid}/quarantine", async (Guid orgId, Guid lotId,
            LotQuarantineRequest dto, InventoryIntelligenceService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.QuarantineLotAsync(ctx, lotId, dto.Reason, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("QuarantineInventoryLot").RequireAuthorization("perm:quality.inspect")
            .AddEndpointFilter<ValidationFilter<LotQuarantineRequest>>();

        orgs.MapPost("/lots/{lotId:guid}/release", async (Guid orgId, Guid lotId,
            LotQualityNoteRequest dto, InventoryIntelligenceService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReleaseLotAsync(ctx, lotId, dto.Note ?? string.Empty, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ReleaseInventoryLot").RequireAuthorization("perm:quality.override")
            .AddEndpointFilter<ValidationFilter<LotQualityNoteRequest>>();

        orgs.MapGet("/lots/{lotId:guid}/trace/forward", async (Guid orgId, Guid lotId,
            InventoryIntelligenceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.TraceForwardAsync(ctx, lotId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("TraceInventoryLotForward").RequireAuthorization("perm:inventory.read");

        orgs.MapGet("/lots/{lotId:guid}/trace/backward", async (Guid orgId, Guid lotId,
            InventoryIntelligenceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.TraceBackwardAsync(ctx, lotId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("TraceInventoryLotBackward").RequireAuthorization("perm:inventory.read");

        orgs.MapGet("/lots/{lotId:guid}/impact", async (Guid orgId, Guid lotId,
            InventoryIntelligenceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetRecallImpactAsync(ctx, lotId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("InventoryLotImpact").RequireAuthorization("perm:inventory.read");

        orgs.MapPost("/items/{itemId:guid}/conversions", async (Guid orgId, Guid itemId,
            CreateConversionRequest dto, InventoryIntelligenceService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateConversionAsync(ctx, itemId, dto.FromUnit, dto.ToUnit,
                dto.Factor, dto.EffectiveFrom, dto.EffectiveTo, dto.Note, dto.Approved, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/inventory-center/items/{itemId}/conversions/{outcome.Value.ConversionId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("CreateInventoryConversion").RequireAuthorization("perm:inventory.item.manage")
            .AddEndpointFilter<ValidationFilter<CreateConversionRequest>>();

        orgs.MapGet("/items/{itemId:guid}/conversions", async (Guid orgId, Guid itemId,
            InventoryIntelligenceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListConversionsAsync(ctx, itemId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListInventoryConversions").RequireAuthorization("perm:inventory.read");

        orgs.MapGet("/conversions", async (Guid orgId, InventoryIntelligenceService service,
            HttpContext http, string? status = null, int page = 1, int pageSize = 50,
            CancellationToken ct = default) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            (page, pageSize) = Paged.Of(page, pageSize);
            var outcome = await service.SearchConversionsAsync(ctx, status, page, pageSize, ct);
            if (outcome.IsFailure) return Fail(outcome.Error, http);
            return Results.Ok(new { items = outcome.Value.Items, total = outcome.Value.Total, page, pageSize, max = Paged.DefaultMax });
        }).WithName("SearchInventoryConversions").RequireAuthorization("perm:inventory.read");

        orgs.MapPost("/conversions/{conversionId:guid}/approve", async (Guid orgId, Guid conversionId,
            InventoryIntelligenceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ApproveConversionAsync(ctx, conversionId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ApproveInventoryConversion").RequireAuthorization("perm:inventory.count.approve");

        orgs.MapPost("/conversions/{conversionId:guid}/reject", async (Guid orgId, Guid conversionId,
            LotRejectRequest dto, InventoryIntelligenceService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RejectConversionAsync(ctx, conversionId, dto.Reason, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RejectInventoryConversion").RequireAuthorization("perm:inventory.count.approve")
            .AddEndpointFilter<ValidationFilter<LotRejectRequest>>();

        orgs.MapGet("/locations/tree", async (Guid orgId, InventoryIntelligenceService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetLocationTreeAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetInventoryLocationTree").RequireAuthorization("perm:inventory.read");

        orgs.MapPost("/locations", async (Guid orgId, CreateHierarchyLocationRequest dto,
            InventoryIntelligenceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateHierarchyLocationAsync(ctx, dto.Name, dto.Code, dto.BranchId,
                dto.ParentLocationId, dto.LocationType, dto.IsQuarantine, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/inventory-center/locations/{outcome.Value.LocationId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("CreateInventoryHierarchyLocation").RequireAuthorization("perm:inventory.item.manage")
            .AddEndpointFilter<ValidationFilter<CreateHierarchyLocationRequest>>();

        orgs.MapGet("/issues", async (Guid orgId, InventoryIntelligenceService service, HttpContext http,
            Guid? itemId = null, Guid? lotId = null, Guid? caseId = null, Guid? taskId = null,
            string? status = null, int page = 1, int pageSize = 50, CancellationToken ct = default) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            (page, pageSize) = Paged.Of(page, pageSize);
            var outcome = await service.SearchIssuesAsync(ctx, itemId, lotId, caseId, taskId, status,
                page, pageSize, ct);
            if (outcome.IsFailure) return Fail(outcome.Error, http);
            return Results.Ok(new { items = outcome.Value.Items, total = outcome.Value.Total, page, pageSize, max = Paged.DefaultMax });
        }).WithName("SearchMaterialIssues").RequireAuthorization("perm:inventory.read");

        orgs.MapGet("/issues/{issueId:guid}", async (Guid orgId, Guid issueId,
            InventoryIntelligenceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetIssueAsync(ctx, issueId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetMaterialIssue").RequireAuthorization("perm:inventory.read");

        orgs.MapPost("/issues", async (Guid orgId, CreateMaterialIssueRequest dto,
            InventoryIntelligenceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.IssueMaterialAsync(ctx, dto.ItemId, dto.LocationId, dto.Quantity,
                dto.Unit, dto.LotId, dto.CaseId, dto.TaskId, dto.ReservationId, dto.Reference,
                dto.Notes, dto.OpKey, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/inventory-center/issues/{outcome.Value.IssueId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("IssueMaterial").RequireAuthorization("perm:inventory.consume")
            .AddEndpointFilter<ValidationFilter<CreateMaterialIssueRequest>>();

        orgs.MapPost("/issues/{issueId:guid}/consumption", async (Guid orgId, Guid issueId,
            IssueDispositionRequest dto, InventoryIntelligenceService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RecordIssueConsumptionAsync(ctx, issueId, dto.Quantity,
                dto.Unit, dto.Reason, dto.OpKey, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RecordMaterialConsumption").RequireAuthorization("perm:inventory.consume")
            .AddEndpointFilter<ValidationFilter<IssueDispositionRequest>>();

        orgs.MapPost("/issues/{issueId:guid}/return", async (Guid orgId, Guid issueId,
            IssueReturnRequest dto, InventoryIntelligenceService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RecordIssueReturnAsync(ctx, issueId, dto.Quantity, dto.Unit,
                dto.Kind, dto.DestinationLocationId, dto.Reason, dto.Note, dto.OpKey, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ReturnMaterial").RequireAuthorization("perm:inventory.consume")
            .AddEndpointFilter<ValidationFilter<IssueReturnRequest>>();

        orgs.MapPost("/issues/{issueId:guid}/waste", async (Guid orgId, Guid issueId,
            IssueDispositionRequest dto, InventoryIntelligenceService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RecordIssueWasteAsync(ctx, issueId, dto.Quantity, dto.Unit,
                dto.Reason, dto.Note, dto.OpKey, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("WasteIssuedMaterial").RequireAuthorization("perm:inventory.consume")
            .AddEndpointFilter<ValidationFilter<IssueDispositionRequest>>();

        orgs.MapGet("/counts", async (Guid orgId, InventoryCountService service, HttpContext http,
            string? status = null, Guid? locationId = null, int page = 1, int pageSize = 25,
            CancellationToken ct = default) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            (page, pageSize) = Paged.Of(page, pageSize, max: 200, @default: 25);
            var outcome = await service.SearchCountsAsync(ctx, status, locationId, page, pageSize, ct);
            if (outcome.IsFailure) return Fail(outcome.Error, http);
            return Results.Ok(new { items = outcome.Value.Items, total = outcome.Value.Total, page, pageSize, max = Paged.DefaultMax });
        }).WithName("SearchInventoryCounts").RequireAuthorization("perm:inventory.read");

        orgs.MapGet("/counts/{countId:guid}", async (Guid orgId, Guid countId,
            InventoryCountService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetCountAsync(ctx, countId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetInventoryCount").RequireAuthorization("perm:inventory.read");

        orgs.MapPost("/counts", async (Guid orgId, CreateCountRequest dto,
            InventoryCountService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateCountAsync(ctx, dto.LocationId, dto.ItemId, dto.LotId,
                dto.BlindCount, dto.Notes, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/inventory-center/counts/{outcome.Value.CountId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("CreateInventoryCount").RequireAuthorization("perm:inventory.count.perform")
            .AddEndpointFilter<ValidationFilter<CreateCountRequest>>();

        orgs.MapPost("/counts/{countId:guid}/start", async (Guid orgId, Guid countId,
            InventoryCountService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.StartCountAsync(ctx, countId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("StartInventoryCount").RequireAuthorization("perm:inventory.count.perform");

        orgs.MapPost("/counts/{countId:guid}/lines/{lineId:guid}/record", async (Guid orgId,
            Guid countId, Guid lineId, RecordCountLineRequest dto, InventoryCountService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RecordLineAsync(ctx, countId, lineId, dto.CountedQuantity,
                dto.Reason, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RecordInventoryCountLine")
            .RequireAuthorization("perm:inventory.count.perform")
            .AddEndpointFilter<ValidationFilter<RecordCountLineRequest>>();

        orgs.MapPost("/counts/{countId:guid}/submit", async (Guid orgId, Guid countId,
            InventoryCountService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SubmitCountAsync(ctx, countId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SubmitInventoryCount").RequireAuthorization("perm:inventory.count.perform");

        orgs.MapPost("/counts/{countId:guid}/approve", async (Guid orgId, Guid countId,
            CountDecisionRequest dto, InventoryCountService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ApproveCountAsync(ctx, countId, dto.Note, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ApproveInventoryCount").RequireAuthorization("perm:inventory.count.approve")
            .AddEndpointFilter<ValidationFilter<CountDecisionRequest>>();

        orgs.MapPost("/counts/{countId:guid}/cancel", async (Guid orgId, Guid countId,
            LotRejectRequest dto, InventoryCountService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CancelCountAsync(ctx, countId, dto.Reason, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CancelInventoryCount").RequireAuthorization("perm:inventory.count.perform")
            .AddEndpointFilter<ValidationFilter<LotRejectRequest>>();

        orgs.MapPost("/lots/{lotId:guid}/dispose", async (Guid orgId, Guid lotId,
            DisposeLotRequest dto, InventoryDisposalService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.DisposeAsync(ctx, lotId, dto.LocationId, dto.Quantity,
                dto.Unit, dto.Reason, dto.ProcessReference, dto.Notes, dto.OpKey, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("DisposeInventoryLot").RequireAuthorization("perm:inventory.adjust")
            .AddEndpointFilter<ValidationFilter<DisposeLotRequest>>();

        orgs.MapGet("/lots/{lotId:guid}/disposals", async (Guid orgId, Guid lotId,
            InventoryDisposalService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListByLotAsync(ctx, lotId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListInventoryLotDisposals").RequireAuthorization("perm:inventory.read");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
