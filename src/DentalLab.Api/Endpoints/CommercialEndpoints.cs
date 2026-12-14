// Feature 42: commercial endpoints. Every route is authenticated; mutations
// additionally require pricing permissions (perm:* policies) AND service-level
// actor checks (defense in depth). Path orgIds that disagree with the caller's
// membership org are rejected before touching services.

using DentalLab.Api.Authorization;
using DentalLab.Api.Commercial;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Commercial;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class CommercialEndpoints
{
    public static IEndpointRouteBuilder MapCommercial(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Commercial").RequireAuthorization();

        // ── Pricing evaluation (single authoritative engine) ──────────────
        orgs.MapPost("/{orgId:guid}/commercial/evaluate", async (
                Guid orgId, EvaluateRequest dto, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.EvaluateAsync(ctx, dto.ItemId, dto.ClinicId, dto.Quantity, dto.On, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CommercialEvaluate").RequireAuthorization("perm:pricing.read")
            .AddEndpointFilter<ValidationFilter<EvaluateRequest>>();

        orgs.MapPost("/{orgId:guid}/commercial/simulate", async (
                Guid orgId, SimulateRequest dto, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SimulateAsync(ctx, dto.ItemId, dto.ClinicId, dto.Quantity, dto.On,
                    dto.SimulatedUnitPrice, dto.SimulatedDiscountPercent, dto.SimulatedRuleAdjustment, ct);
                return outcome.IsSuccess
                    ? Results.Ok(new { isSimulation = true, quote = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("CommercialSimulate").RequireAuthorization("perm:pricing.read")
            .AddEndpointFilter<ValidationFilter<SimulateRequest>>();

        // ── Pricing rules ─────────────────────────────────────────────────
        orgs.MapGet("/{orgId:guid}/commercial/rules", async (
                Guid orgId, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListRulesAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCommercialRules").RequireAuthorization("perm:pricing.read");

        orgs.MapPost("/{orgId:guid}/commercial/rules", async (
                Guid orgId, RuleRequest dto, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateRuleAsync(ctx, dto.Name, dto.Type, dto.Value, dto.Scope,
                    dto.TargetJson ?? "[]", dto.ClinicScopeJson ?? "[]", dto.Priority,
                    dto.ValidFrom, dto.ValidTo, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/commercial/rules/{outcome.Value}", new { id = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateCommercialRule").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<RuleRequest>>();

        var rules = app.MapGroup("/api/v1/commercial/rules").WithTags("Commercial").RequireAuthorization();
        rules.MapPut("/{id:guid}", async (
                Guid id, RuleRequest dto, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateRuleAsync(ctx, id, dto.Name, dto.Type, dto.Value, dto.Scope,
                    dto.TargetJson ?? "[]", dto.ClinicScopeJson ?? "[]", dto.Priority,
                    dto.ValidFrom, dto.ValidTo, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("UpdateCommercialRule").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<RuleRequest>>();

        rules.MapPost("/{id:guid}/status", async (
                Guid id, RuleStatusRequest dto, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetRuleStatusAsync(ctx, id, dto.Status, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("SetCommercialRuleStatus").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<RuleStatusRequest>>();

        // ── Contracts ─────────────────────────────────────────────────────
        orgs.MapGet("/{orgId:guid}/commercial/contracts", async (
                Guid orgId, CommercialService service, HttpContext http, CancellationToken ct,
                Guid? clinicId = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListContractsAsync(ctx, clinicId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCommercialContracts").RequireAuthorization("perm:pricing.read");

        orgs.MapPost("/{orgId:guid}/commercial/contracts", async (
                Guid orgId, ContractRequest dto, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateContractAsync(ctx, dto.ClinicId, dto.Number, dto.Title,
                    dto.Currency, dto.StartDate, dto.EndDate, dto.PriceListId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/commercial/contracts/{outcome.Value}", new { id = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateCommercialContract").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<ContractRequest>>();

        var contracts = app.MapGroup("/api/v1/commercial/contracts").WithTags("Commercial").RequireAuthorization();
        contracts.MapGet("/{id:guid}", async (
                Guid id, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetContractAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetCommercialContract").RequireAuthorization("perm:pricing.read");

        contracts.MapPost("/{id:guid}/status", async (
                Guid id, ContractStatusRequest dto, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetContractStatusAsync(ctx, id, dto.Status, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("SetCommercialContractStatus").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<ContractStatusRequest>>();

        contracts.MapPost("/{id:guid}/amend", async (
                Guid id, AmendContractRequest dto, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AmendContractAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("AmendCommercialContract").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<AmendContractRequest>>();

        contracts.MapPost("/{id:guid}/lines", async (
                Guid id, ContractLineRequest dto, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpsertContractLineAsync(ctx, id, dto.ItemId, dto.UnitPrice,
                    dto.DiscountPercent, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("SetCommercialContractLine").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<ContractLineRequest>>();

        // ── Discounts ─────────────────────────────────────────────────────
        orgs.MapGet("/{orgId:guid}/commercial/discounts", async (
                Guid orgId, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListDiscountsAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCommercialDiscounts").RequireAuthorization("perm:pricing.read");

        orgs.MapPost("/{orgId:guid}/commercial/discounts", async (
                Guid orgId, DiscountRequest dto, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateDiscountAsync(ctx, dto.Name, dto.Type, dto.Value,
                    dto.MinAmount, dto.MinQuantity, dto.ItemScopeJson ?? "[]", dto.CategoryScopeJson ?? "[]",
                    dto.ClinicScopeJson ?? "[]", dto.Stacking, dto.ValidFrom, dto.ValidTo, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/commercial/discounts/{outcome.Value}", new { id = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateCommercialDiscount").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<DiscountRequest>>();

        var discounts = app.MapGroup("/api/v1/commercial/discounts").WithTags("Commercial").RequireAuthorization();
        discounts.MapPut("/{id:guid}", async (
                Guid id, DiscountRequest dto, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateDiscountAsync(ctx, id, dto.Name, dto.Type, dto.Value,
                    dto.MinAmount, dto.MinQuantity, dto.ItemScopeJson ?? "[]", dto.CategoryScopeJson ?? "[]",
                    dto.ClinicScopeJson ?? "[]", dto.Stacking, dto.ValidFrom, dto.ValidTo, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("UpdateCommercialDiscount").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<DiscountRequest>>();

        discounts.MapPost("/{id:guid}/status", async (
                Guid id, DiscountStatusRequest dto, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetDiscountStatusAsync(ctx, id, dto.Status, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("SetCommercialDiscountStatus").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<DiscountStatusRequest>>();

        // ── Negotiated pricing ─────────────────────────────────────────────
        orgs.MapGet("/{orgId:guid}/commercial/negotiations", async (
                Guid orgId, CommercialService service, HttpContext http, CancellationToken ct,
                Guid? clinicId = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListNegotiationsAsync(ctx, clinicId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListNegotiations").RequireAuthorization("perm:pricing.read");

        orgs.MapPost("/{orgId:guid}/commercial/negotiations", async (
                Guid orgId, NegotiationRequest dto, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ProposeNegotiationAsync(ctx, dto.ClinicId, dto.ItemId, dto.UnitPrice,
                    dto.Currency, dto.ValidFrom, dto.ValidTo, dto.ContractId, dto.Reason, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/commercial/negotiations/{outcome.Value}", new { id = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("ProposeNegotiation").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<NegotiationRequest>>();

        var negotiations = app.MapGroup("/api/v1/commercial/negotiations").WithTags("Commercial").RequireAuthorization();
        negotiations.MapPost("/{id:guid}/submit", async (
                Guid id, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SubmitNegotiationAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SubmitNegotiation").RequireAuthorization("perm:pricing.manage");

        negotiations.MapPost("/{id:guid}/approve", async (
                Guid id, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ApproveNegotiationAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ApproveNegotiation").RequireAuthorization("perm:pricing.approve");

        negotiations.MapPost("/{id:guid}/reject", async (
                Guid id, NegotiationDecisionRequest dto, CommercialService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RejectNegotiationAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RejectNegotiation").RequireAuthorization("perm:pricing.approve")
            .AddEndpointFilter<ValidationFilter<NegotiationDecisionRequest>>();

        negotiations.MapPost("/{id:guid}/revoke", async (
                Guid id, NegotiationDecisionRequest dto, CommercialService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RevokeNegotiationAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RevokeNegotiation").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<NegotiationDecisionRequest>>();

        // ── Historical prices ──────────────────────────────────────────────
        orgs.MapGet("/{orgId:guid}/commercial/history", async (
                Guid orgId, CommercialService service, HttpContext http, CancellationToken ct,
                Guid? itemId = null, Guid? clinicId = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (itemId is null) return Fail(DomainErrors.Validation("itemId is required."), http);
                var outcome = await service.ListHistoryAsync(ctx, itemId.Value, clinicId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CommercialPriceHistory").RequireAuthorization("perm:pricing.read");

        // ── Price changes ──────────────────────────────────────────────────
        orgs.MapGet("/{orgId:guid}/commercial/price-changes", async (
                Guid orgId, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListChangeRequestsAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListPriceChanges").RequireAuthorization("perm:pricing.read");

        orgs.MapPost("/{orgId:guid}/commercial/price-changes", async (
                Guid orgId, ChangeRequest dto, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var lines = dto.Lines.Select(l => (l.ItemId, l.NewPrice)).ToList();
                var outcome = await service.CreateChangeRequestAsync(ctx, dto.ListId, dto.EffectiveDate,
                    dto.Reason, lines, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/commercial/price-changes/{outcome.Value}", new { id = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("CreatePriceChange").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<ChangeRequest>>();

        var changes = app.MapGroup("/api/v1/commercial/price-changes").WithTags("Commercial").RequireAuthorization();
        changes.MapGet("/{id:guid}", async (
                Guid id, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetChangeRequestAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetPriceChange").RequireAuthorization("perm:pricing.read");

        changes.MapPost("/{id:guid}/submit", async (
                Guid id, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SubmitChangeRequestAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SubmitPriceChange").RequireAuthorization("perm:pricing.manage");

        changes.MapPost("/{id:guid}/approve", async (
                Guid id, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ApproveChangeRequestAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ApprovePriceChange").RequireAuthorization("perm:pricing.approve");

        changes.MapPost("/{id:guid}/reject", async (
                Guid id, NegotiationDecisionRequest dto, CommercialService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RejectChangeRequestAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RejectPriceChange").RequireAuthorization("perm:pricing.approve")
            .AddEndpointFilter<ValidationFilter<NegotiationDecisionRequest>>();

        changes.MapPost("/{id:guid}/cancel", async (
                Guid id, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CancelChangeRequestAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("CancelPriceChange").RequireAuthorization("perm:pricing.manage");

        changes.MapPost("/{id:guid}/apply", async (
                Guid id, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ApplyChangeRequestAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ApplyPriceChange").RequireAuthorization("perm:pricing.manage");

        // ── Approvals ──────────────────────────────────────────────────────
        orgs.MapGet("/{orgId:guid}/commercial/approvals", async (
                Guid orgId, CommercialService service, HttpContext http, CancellationToken ct,
                string? status = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListApprovalsAsync(ctx, status, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCommercialApprovals")
            .RequireAuthorization("perm:pricing.read", "perm:pricing.approve");

        // ── Approval policies ──────────────────────────────────────────────
        orgs.MapGet("/{orgId:guid}/commercial/approval-policies", async (
                Guid orgId, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListPoliciesAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListApprovalPolicies")
            .RequireAuthorization("perm:pricing.read", "perm:pricing.approve");

        orgs.MapPost("/{orgId:guid}/commercial/approval-policies", async (
                Guid orgId, PolicyRequest dto, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreatePolicyAsync(ctx, dto.Dimension, dto.Threshold, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/commercial/approval-policies/{outcome.Value}", new { id = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateApprovalPolicy").RequireAuthorization("perm:pricing.approve")
            .AddEndpointFilter<ValidationFilter<PolicyRequest>>();

        var policies = app.MapGroup("/api/v1/commercial/approval-policies").WithTags("Commercial").RequireAuthorization();
        policies.MapPut("/{id:guid}", async (
                Guid id, PolicyRequest dto, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdatePolicyAsync(ctx, id, dto.Dimension, dto.Threshold,
                    dto.Enabled ?? true, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("UpdateApprovalPolicy").RequireAuthorization("perm:pricing.approve")
            .AddEndpointFilter<ValidationFilter<PolicyRequest>>();

        // ── Organization price-list assignments ────────────────────────────
        orgs.MapGet("/{orgId:guid}/commercial/assignments", async (
                Guid orgId, CommercialService service, HttpContext http, CancellationToken ct,
                Guid? clinicId = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAssignmentsAsync(ctx, clinicId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListAssignments").RequireAuthorization("perm:pricing.read");

        orgs.MapPost("/{orgId:guid}/commercial/assignments", async (
                Guid orgId, AssignmentRequest dto, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.AssignPriceListAsync(ctx, dto.ClinicId, dto.ListId,
                    dto.ValidFrom, dto.ValidTo, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/commercial/assignments/{outcome.Value}", new { id = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateAssignment").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<AssignmentRequest>>();

        var assignments = app.MapGroup("/api/v1/commercial/assignments").WithTags("Commercial").RequireAuthorization();
        assignments.MapPost("/{id:guid}/end", async (
                Guid id, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.EndAssignmentAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("EndAssignment").RequireAuthorization("perm:pricing.manage");

        // ── Invoicing integration (read-only estimate, never an invoice) ──
        orgs.MapGet("/{orgId:guid}/cases/{caseId:guid}/commercial-preview", async (
                Guid orgId, Guid caseId, CommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.PreviewCaseInvoiceAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CaseCommercialPreview")
            .RequireAuthorization("perm:finance.read", "perm:pricing.read");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
