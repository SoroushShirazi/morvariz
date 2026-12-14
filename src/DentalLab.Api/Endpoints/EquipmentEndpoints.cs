// G14-S1: equipment registry + maintenance orders. Every route is authenticated;
// mutations additionally require equipment permissions AND service-level actor
// checks (defense in depth). Cross-org ids are blind 404s.

using DentalLab.Api.Authorization;
using DentalLab.Api.Equipment;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Equipment;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class EquipmentEndpoints
{
    public static IEndpointRouteBuilder MapEquipment(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Equipment").RequireAuthorization();
        var machines = app.MapGroup("/api/v1/equipment").WithTags("Equipment").RequireAuthorization();
        var maintenance = app.MapGroup("/api/v1/maintenance").WithTags("Equipment").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/equipment", async (
                Guid orgId, EquipmentService service, HttpContext http,
                string? q = null, string? status = null, string? location = null,
                Guid? branchId = null,
                CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SearchAsync(ctx, q, status, location, ct, branchId);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListEquipment").RequireAuthorization("perm:equipment.read");

        orgs.MapPost("/{orgId:guid}/equipment", async (
                Guid orgId, RegisterEquipmentRequest dto, EquipmentService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.RegisterAsync(ctx, dto.Name, dto.Model, dto.Serial, dto.Location, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/equipment/{outcome.Value.EquipmentId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("RegisterEquipment").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<RegisterEquipmentRequest>>();

        orgs.MapGet("/{orgId:guid}/maintenance/overdue", async (
                Guid orgId, EquipmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListOverdueAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListOverdueMaintenance").RequireAuthorization("perm:equipment.read");

        // B75: bounded org-wide maintenance queue (status + optional due-date
        // window; cap 200). Powers the command center and the schedule view.
        orgs.MapGet("/{orgId:guid}/maintenance", async (
                Guid orgId, EquipmentService service, HttpContext http,
                string? status = null, DateOnly? dueFrom = null, DateOnly? dueTo = null,
                CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListOrdersAsync(ctx, status, dueFrom, dueTo, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListMaintenanceOrders").RequireAuthorization("perm:equipment.read");

        machines.MapGet("/{id:guid}", async (
                Guid id, EquipmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetEquipment").RequireAuthorization("perm:equipment.read");

        machines.MapPost("/{id:guid}/out-of-service", async (
                Guid id, EquipmentStatusRequest dto, EquipmentService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.TakeOutOfServiceAsync(ctx, id, dto.Reason ?? string.Empty, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("TakeEquipmentOutOfService").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<EquipmentStatusRequest>>();

        machines.MapPost("/{id:guid}/return-to-service", async (
                Guid id, EquipmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReturnToServiceAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ReturnEquipmentToService").RequireAuthorization("perm:equipment.manage");

        machines.MapPost("/{id:guid}/retire", async (
                Guid id, EquipmentStatusRequest dto, EquipmentService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RetireAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RetireEquipment").RequireAuthorization("perm:equipment.retire")
            .AddEndpointFilter<ValidationFilter<EquipmentStatusRequest>>();

        machines.MapPost("/{id:guid}/calibration", async (
                Guid id, RecordCalibrationRequest dto, EquipmentService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RecordCalibrationAsync(ctx, id, dto.CalibratedAt, dto.DueAt, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RecordEquipmentCalibration").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<RecordCalibrationRequest>>();

        machines.MapGet("/{id:guid}/maintenance", async (
                Guid id, EquipmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListMaintenanceAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListEquipmentMaintenance").RequireAuthorization("perm:equipment.read");

        machines.MapPost("/{id:guid}/maintenance", async (
                Guid id, ScheduleMaintenanceRequest dto, EquipmentService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ScheduleMaintenanceAsync(ctx, id, dto.Title, dto.Notes, dto.DueDate, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/maintenance/{outcome.Value.OrderId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("ScheduleMaintenance").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<ScheduleMaintenanceRequest>>();

        // B75: equipment documents (explicit links to org assets; the bytes stay
        // under asset authorization — links carry no file access of their own).
        machines.MapGet("/{id:guid}/assets", async (
                Guid id, EquipmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListAssetsAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListEquipmentAssets").RequireAuthorization("perm:equipment.read");

        machines.MapPost("/{id:guid}/assets", async (
                Guid id, LinkEquipmentAssetRequest dto, EquipmentService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.LinkAssetAsync(ctx, id, dto.AssetId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("LinkEquipmentAsset").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<LinkEquipmentAssetRequest>>();

        machines.MapDelete("/{id:guid}/assets/{assetId:guid}", async (
                Guid id, Guid assetId, EquipmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UnlinkAssetAsync(ctx, id, assetId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("UnlinkEquipmentAsset").RequireAuthorization("perm:equipment.manage");

        maintenance.MapPost("/{id:guid}/complete", async (
                Guid id, CloseMaintenanceRequest dto, EquipmentService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CompleteMaintenanceAsync(ctx, id, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("CompleteMaintenance").RequireAuthorization("perm:maintenance.execute")
            .AddEndpointFilter<ValidationFilter<CloseMaintenanceRequest>>();

        maintenance.MapPost("/{id:guid}/cancel", async (
                Guid id, CloseMaintenanceRequest dto, EquipmentService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CancelMaintenanceAsync(ctx, id, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("CancelMaintenance").RequireAuthorization("perm:maintenance.execute")
            .AddEndpointFilter<ValidationFilter<CloseMaintenanceRequest>>();

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
