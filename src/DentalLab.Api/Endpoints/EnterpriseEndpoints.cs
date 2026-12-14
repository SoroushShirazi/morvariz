// Batch88: enterprise organization layer. Reads are org-scoped; writes
// require the owning-area permission. Branch identifiers are validated
// same-org everywhere; cross-org ids are blind 404s.

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Inventory;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class EnterpriseEndpoints
{
    public static IEndpointRouteBuilder MapEnterprise(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Enterprise").RequireAuthorization();
        var ex = app.MapGroup("/api/v1/enterprise").WithTags("Enterprise").RequireAuthorization();
        var cases = app.MapGroup("/api/v1/cases").WithTags("Enterprise").RequireAuthorization();
        var inv = app.MapGroup("/api/v1/inventory").WithTags("Enterprise").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/enterprise/overview", async (
                Guid orgId, EnterpriseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetOverviewAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("EnterpriseOverview").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/enterprise/workcells", async (
                Guid orgId, WorkcellService service, HttpContext http,
                string? q = null, Guid? branchId = null, bool? isActive = null,
                CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SearchAsync(ctx, q, branchId, isActive, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SearchWorkcells").RequireAuthorization("perm:equipment.read");

        orgs.MapPost("/{orgId:guid}/enterprise/workcells", async (
                Guid orgId, Enterprise.CreateWorkcellRequest dto, WorkcellService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateAsync(ctx, dto.Name, dto.Code, dto.Category, dto.BranchId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/enterprise/workcells/{outcome.Value.WorkcellId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateWorkcell").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<Enterprise.CreateWorkcellRequest>>();

        ex.MapGet("/workcells/{id:guid}", async (
                Guid id, WorkcellService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetWorkcell").RequireAuthorization("perm:equipment.read");

        ex.MapPost("/workcells/{id:guid}/enable", async (
                Guid id, WorkcellService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetStatusAsync(ctx, id, true, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("EnableWorkcell").RequireAuthorization("perm:equipment.manage");

        ex.MapPost("/workcells/{id:guid}/disable", async (
                Guid id, WorkcellService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetStatusAsync(ctx, id, false, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DisableWorkcell").RequireAuthorization("perm:equipment.retire");

        ex.MapPost("/workcells/{id:guid}/equipment", async (
                Guid id, Enterprise.LinkWorkcellEquipmentRequest dto, WorkcellService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.LinkEquipmentAsync(ctx, id, dto.EquipmentId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("LinkWorkcellEquipment").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<Enterprise.LinkWorkcellEquipmentRequest>>();

        ex.MapDelete("/workcells/{id:guid}/equipment/{equipmentId:guid}", async (
                Guid id, Guid equipmentId, WorkcellService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UnlinkEquipmentAsync(ctx, id, equipmentId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("UnlinkWorkcellEquipment").RequireAuthorization("perm:equipment.manage");

        cases.MapGet("/{id:guid}/branch-transfers", async (
                Guid id, CaseBranchService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListTransfersAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCaseBranchTransfers").RequireAuthorization("perm:cases.read");

        cases.MapPost("/{id:guid}/assign-branch", async (
                Guid id, Enterprise.AssignCaseBranchRequest dto, CaseBranchService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AssignBranchAsync(ctx, id, dto.BranchId, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("AssignCaseBranch").RequireAuthorization("perm:cases.assign")
            .AddEndpointFilter<ValidationFilter<Enterprise.AssignCaseBranchRequest>>();

        // Feature 43: transfer acceptance lifecycle.
        cases.MapPost("/{id:guid}/branch-transfer", async (
                Guid id, Enterprise.AssignCaseBranchRequest dto, CaseBranchService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                if (dto.BranchId is null) return Fail(DomainErrors.Validation("A target branch is required."), http);
                var outcome = await service.RequestTransferAsync(ctx, id, dto.BranchId.Value, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RequestCaseBranchTransfer").RequireAuthorization("perm:cases.assign")
            .AddEndpointFilter<ValidationFilter<Enterprise.AssignCaseBranchRequest>>();

        orgs.MapGet("/{orgId:guid}/enterprise/branch-transfers/pending", async (
                Guid orgId, CaseBranchService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListPendingAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListPendingBranchTransfers").RequireAuthorization("perm:cases.read");

        var transfers = app.MapGroup("/api/v1/branch-transfers").WithTags("Enterprise").RequireAuthorization();
        transfers.MapPost("/{id:guid}/accept", async (
                Guid id, CaseBranchService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AcceptTransferAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("AcceptBranchTransfer").RequireAuthorization("perm:cases.assign");

        transfers.MapPost("/{id:guid}/decline", async (
                Guid id, Enterprise.TransferDecisionRequest dto, CaseBranchService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DeclineTransferAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DeclineBranchTransfer").RequireAuthorization("perm:cases.assign")
            .AddEndpointFilter<ValidationFilter<Enterprise.TransferDecisionRequest>>();

        // Feature 43: consolidated multi-branch statements + cross-branch capacity.
        orgs.MapGet("/{orgId:guid}/enterprise/branch-finance", async (
                Guid orgId, EnterpriseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetBranchFinanceAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("BranchFinanceSummary").RequireAuthorization("perm:finance.read");

        orgs.MapGet("/{orgId:guid}/enterprise/branch-capacity", async (
                Guid orgId, EnterpriseService service, HttpContext http, CancellationToken ct,
                string? from = null, string? to = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetBranchCapacityAsync(ctx,
                    from is null ? null : DateOnly.TryParse(from, out var f) ? f : null,
                    to is null ? null : DateOnly.TryParse(to, out var t) ? t : null, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("BranchCapacitySummary").RequireAuthorization("perm:tasks.read");

        orgs.MapPost("/{orgId:guid}/inventory/locations/full", async (
                Guid orgId, Enterprise.CreateLocationFullRequest dto, InventoryService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateLocationFullAsync(ctx, dto.Name, dto.Code, dto.BranchId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/inventory/locations/{outcome.Value.LocationId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateStockLocationFull").RequireAuthorization("perm:inventory.item.manage")
            .AddEndpointFilter<ValidationFilter<Enterprise.CreateLocationFullRequest>>();

        inv.MapPost("/locations/{id:guid}/branch", async (
                Guid id, Enterprise.SetLocationBranchRequest dto, InventoryService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetLocationBranchAsync(ctx, id, dto.BranchId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SetLocationBranch").RequireAuthorization("perm:inventory.item.manage")
            .AddEndpointFilter<ValidationFilter<Enterprise.SetLocationBranchRequest>>();

        orgs.MapGet("/{orgId:guid}/clinics/{clinicId:guid}/agreements", async (
                Guid orgId, Guid clinicId, ClinicAgreementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListForClinicAsync(ctx, clinicId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListClinicAgreements").RequireAuthorization("perm:crm.read");

        orgs.MapPost("/{orgId:guid}/clinics/{clinicId:guid}/agreements", async (
                Guid orgId, Guid clinicId, Enterprise.CreateAgreementRequest dto, ClinicAgreementService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateAsync(ctx, clinicId,
                    dto.Reference, dto.ValidFrom, dto.ValidTo, dto.Notes, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/enterprise/agreements/{outcome.Value.AgreementId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateClinicAgreement").RequireAuthorization("perm:crm.write")
            .AddEndpointFilter<ValidationFilter<Enterprise.CreateAgreementRequest>>();

        ex.MapPost("/agreements/{id:guid}/status", async (
                Guid id, Enterprise.SetAgreementActiveRequest dto, ClinicAgreementService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetActiveAsync(ctx, id, dto.IsActive, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SetAgreementActive").RequireAuthorization("perm:crm.write")
            .AddEndpointFilter<ValidationFilter<Enterprise.SetAgreementActiveRequest>>();

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
