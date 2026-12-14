// Batch96: SaaS control-plane endpoints (org-scoped, membership auth).
// No platform-admin bypass: every route is anchored to ctx.OrgId == orgId,
// requires saas.read/saas.manage, and returns blind 404 cross-org.
// The /platform/saas operator plane is separate: it carries a route-level
// platform.admin policy on top of the configured-operator check in the service.

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Identity;
using DentalLab.Application.Saas;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public sealed record ProvisionTenantRequest(string? DisplayName);
public sealed record ChangeSubscriptionRequest(string PlanCode, string Status, string? Reason);
public sealed record SetEntitlementOverrideRequest(string FeatureKey, bool Allowed, string Reason, DateTimeOffset? ExpiresAtUtc);
public sealed record RequestExportRequest(string Scope, string Format);
public sealed record MarkExportReadyRequest(string Summary, string IntegrityHash);
public sealed record SuspendTenantRequest(string Reason);
// Feature 45
public sealed record StartCheckoutRequest(string PlanCode, string Interval, string? Currency);
public sealed record SandboxCompleteRequest(bool Success);
public sealed record RequestPlanChangeRequest(string ToPlanCode, string EffectiveMode, string Reason);
public sealed record DecidePlanChangeRequest(bool Approve, string? Note);
public sealed record CancelSubscriptionRequest(bool Immediate, string? Reason);
public sealed record PublishPlanPriceRequestDto(
    string PlanCode, string Interval, string Currency, decimal Amount,
    int TrialDays, int GraceDays, int? MemberLimit, int? BranchLimit,
    long? StorageLimitBytes, DateTimeOffset? EffectiveFromUtc);

public static class SaasEndpoints
{
    public static IEndpointRouteBuilder MapSaas(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("SaaS").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/saas/tenant", async (
                Guid orgId, SaasTenantService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetSaasTenant").RequireAuthorization("perm:saas.read");

        orgs.MapPost("/{orgId:guid}/saas/tenant/provision", async (
                Guid orgId, ProvisionTenantRequest dto, SaasTenantService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.EnsureProvisionedAsync(ctx, dto.DisplayName, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ProvisionSaasTenant").RequireAuthorization("perm:saas.manage")
            .AddEndpointFilter<ValidationFilter<ProvisionTenantRequest>>();

        orgs.MapPost("/{orgId:guid}/saas/suspend", async (
                Guid orgId, SuspendTenantRequest dto, SaasTenantService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SuspendAsync(ctx, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SuspendSaasTenant").RequireAuthorization("perm:saas.manage")
            .AddEndpointFilter<ValidationFilter<SuspendTenantRequest>>();

        orgs.MapPost("/{orgId:guid}/saas/reactivate", async (
                Guid orgId, SaasTenantService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ReactivateAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReactivateSaasTenant").RequireAuthorization("perm:saas.manage");

        orgs.MapGet("/{orgId:guid}/saas/subscription/current", async (
                Guid orgId, SaasSubscriptionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CurrentAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetSaasCurrentSubscription").RequireAuthorization("perm:saas.read");

        orgs.MapGet("/{orgId:guid}/saas/subscriptions", async (
                Guid orgId, SaasSubscriptionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListSaasSubscriptions").RequireAuthorization("perm:saas.read");

        orgs.MapPost("/{orgId:guid}/saas/subscriptions", async (
                Guid orgId, ChangeSubscriptionRequest dto, SaasSubscriptionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ChangeAsync(ctx, dto.PlanCode, dto.Status, dto.Reason, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/saas/subscriptions/{outcome.Value.SubscriptionId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("ChangeSaasSubscription").RequireAuthorization("perm:saas.manage")
            .AddEndpointFilter<ValidationFilter<ChangeSubscriptionRequest>>();

        orgs.MapGet("/{orgId:guid}/saas/plans", async (
                Guid orgId, SaasEntitlementService service, HttpContext http) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.PlansAsync(ctx);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListSaasPlans").RequireAuthorization("perm:saas.read");

        orgs.MapGet("/{orgId:guid}/saas/entitlements", async (
                Guid orgId, SaasEntitlementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.EvaluateAllAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListSaasEntitlements").RequireAuthorization("perm:saas.read");

        orgs.MapPost("/{orgId:guid}/saas/entitlements/overrides", async (
                Guid orgId, SetEntitlementOverrideRequest dto, SaasEntitlementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SetOverrideAsync(ctx, dto.FeatureKey, dto.Allowed, dto.Reason, dto.ExpiresAtUtc, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SetSaasEntitlementOverride").RequireAuthorization("perm:saas.manage")
            .AddEndpointFilter<ValidationFilter<SetEntitlementOverrideRequest>>();

        orgs.MapDelete("/{orgId:guid}/saas/entitlements/overrides/{featureKey}", async (
                Guid orgId, string featureKey, SaasEntitlementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ClearOverrideAsync(ctx, featureKey, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ClearSaasEntitlementOverride").RequireAuthorization("perm:saas.manage");

        orgs.MapGet("/{orgId:guid}/saas/usage", async (
                Guid orgId, SaasUsageService service, IUsageProbe probe, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, probe, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetSaasUsage").RequireAuthorization("perm:saas.read");

        orgs.MapGet("/{orgId:guid}/saas/exports", async (
                Guid orgId, SaasExportService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListSaasExports").RequireAuthorization("perm:saas.read");

        orgs.MapPost("/{orgId:guid}/saas/exports", async (
                Guid orgId, RequestExportRequest dto, SaasExportService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.RequestAsync(ctx, dto.Scope, dto.Format, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/saas/exports/{outcome.Value.ExportId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("RequestSaasExport").RequireAuthorization("perm:saas.manage")
            .AddEndpointFilter<ValidationFilter<RequestExportRequest>>();

        orgs.MapPost("/{orgId:guid}/saas/exports/{exportId:guid}/ready", async (
                Guid orgId, Guid exportId, MarkExportReadyRequest dto, SaasExportService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.MarkReadyAsync(ctx, exportId, dto.Summary, dto.IntegrityHash, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("MarkSaasExportReady").RequireAuthorization("perm:saas.manage")
            .AddEndpointFilter<ValidationFilter<MarkExportReadyRequest>>();

        orgs.MapPost("/{orgId:guid}/saas/exports/{exportId:guid}/cancel", async (
                Guid orgId, Guid exportId, SaasExportService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CancelAsync(ctx, exportId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CancelSaasExport").RequireAuthorization("perm:saas.manage");

        orgs.MapPost("/{orgId:guid}/saas/offboarding/request", async (
                Guid orgId, SaasExportService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.RequestOffboardingAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RequestSaasOffboarding").RequireAuthorization("perm:saas.manage");

        // ------------------------------------------------ Feature 45 billing
        orgs.MapGet("/{orgId:guid}/saas/billing", async (
                Guid orgId, SaasBillingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetSaasBilling").RequireAuthorization("perm:saas.read");

        orgs.MapPost("/{orgId:guid}/saas/billing/checkout", async (
                Guid orgId, StartCheckoutRequest dto, SaasBillingService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.StartCheckoutAsync(ctx, dto.PlanCode, dto.Interval, dto.Currency, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("StartSaasCheckout").RequireAuthorization("perm:saas.manage")
            .AddEndpointFilter<ValidationFilter<StartCheckoutRequest>>();

        orgs.MapPost("/{orgId:guid}/saas/billing/checkout/{checkoutId:guid}/sandbox-complete", async (
                Guid orgId, Guid checkoutId, SandboxCompleteRequest dto, SaasBillingService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CompleteSandboxAsync(ctx, checkoutId, dto.Success, ct);
                return outcome.IsSuccess ? Results.Ok(new { processed = true }) : Fail(outcome.Error, http);
            })
            .WithName("CompleteSandboxCheckout").RequireAuthorization("perm:saas.manage");

        orgs.MapGet("/{orgId:guid}/saas/catalog", async (
                Guid orgId, SaasCatalogService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetSaasCatalog").RequireAuthorization("perm:saas.read");

        orgs.MapGet("/{orgId:guid}/saas/quota", async (
                Guid orgId, SaasQuotaService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetSnapshotAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetSaasQuota").RequireAuthorization("perm:saas.read");

        orgs.MapGet("/{orgId:guid}/saas/revenue", async (
                Guid orgId, SaasRevenueService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.OrgAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetSaasRevenue").RequireAuthorization("perm:saas.read");

        orgs.MapPost("/{orgId:guid}/saas/plan-change-requests", async (
                Guid orgId, RequestPlanChangeRequest dto, SaasPlanChangeService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.RequestAsync(ctx, dto.ToPlanCode, dto.EffectiveMode, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RequestPlanChange").RequireAuthorization("perm:saas.manage")
            .AddEndpointFilter<ValidationFilter<RequestPlanChangeRequest>>();

        orgs.MapGet("/{orgId:guid}/saas/plan-change-requests", async (
                Guid orgId, SaasPlanChangeService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListPlanChanges").RequireAuthorization("perm:saas.read");

        orgs.MapPost("/{orgId:guid}/saas/plan-change-requests/{requestId:guid}/cancel", async (
                Guid orgId, Guid requestId, SaasPlanChangeService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CancelAsync(ctx, requestId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CancelPlanChange").RequireAuthorization("perm:saas.manage");

        orgs.MapPost("/{orgId:guid}/saas/cancel", async (
                Guid orgId, CancelSubscriptionRequest dto, SaasSubscriptionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CancelAsync(ctx, dto.Immediate, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CancelSaasSubscription").RequireAuthorization("perm:saas.manage");

        orgs.MapPost("/{orgId:guid}/saas/resume", async (
                Guid orgId, SaasSubscriptionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ResumeAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ResumeSaasSubscription").RequireAuthorization("perm:saas.manage");

        // ------------------------------------------- platform operator plane
        // Group-level platform.admin: the operator plane is vendor-only, and no
        // tenant-scoped permission (saas.*) may reach it.
        var platform = app.MapGroup("/api/v1/platform/saas").WithTags("SaaS Platform")
            .RequireAuthorization("perm:platform.admin");

        platform.MapGet("/access", async (
                SaasPlatformService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AccessAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetPlatformAccess");

        platform.MapGet("/tenants", async (
                int? cap, SaasPlatformService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.OverviewAsync(ctx, cap is > 0 ? cap.Value : 200, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListPlatformTenants");

        platform.MapGet("/tenants/{orgId:guid}", async (
                Guid orgId, SaasPlatformService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DetailAsync(ctx, orgId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetPlatformTenant");

        platform.MapGet("/plan-change-requests", async (
                SaasPlanChangeService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListPendingAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListPlatformPlanChanges");

        platform.MapPost("/plan-change-requests/{requestId:guid}/decision", async (
                Guid requestId, DecidePlanChangeRequest dto, SaasPlanChangeService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DecideAsync(ctx, requestId, dto.Approve, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DecidePlatformPlanChange");

        platform.MapPost("/tenants/{orgId:guid}/suspend", async (
                Guid orgId, SuspendTenantRequest dto, SaasPlatformService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SuspendTenantAsync(ctx, orgId, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SuspendPlatformTenant");

        platform.MapPost("/tenants/{orgId:guid}/reactivate", async (
                Guid orgId, SaasPlatformService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReactivateTenantAsync(ctx, orgId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReactivatePlatformTenant");

        platform.MapPost("/tenants/{orgId:guid}/subscription", async (
                Guid orgId, ChangeSubscriptionRequest dto, SaasSubscriptionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ChangeForOrgAsync(ctx, orgId, dto.PlanCode, dto.Status, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ChangePlatformTenantSubscription")
            .AddEndpointFilter<ValidationFilter<ChangeSubscriptionRequest>>();

        platform.MapPost("/tenants/{orgId:guid}/overrides", async (
                Guid orgId, SetEntitlementOverrideRequest dto, SaasPlatformService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetOverrideAsync(
                    ctx, orgId, dto.FeatureKey, dto.Allowed, dto.Reason, dto.ExpiresAtUtc, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SetPlatformTenantOverride")
            .AddEndpointFilter<ValidationFilter<SetEntitlementOverrideRequest>>();

        platform.MapDelete("/tenants/{orgId:guid}/overrides/{featureKey}", async (
                Guid orgId, string featureKey, SaasPlatformService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ClearOverrideAsync(ctx, orgId, featureKey, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ClearPlatformTenantOverride");

        platform.MapPost("/prices", async (
                PublishPlanPriceRequestDto dto, SaasPlatformService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.PublishPriceAsync(ctx, new PublishPlanPriceRequest(
                    dto.PlanCode, dto.Interval, dto.Currency, dto.Amount, dto.TrialDays,
                    dto.GraceDays, dto.MemberLimit, dto.BranchLimit, dto.StorageLimitBytes,
                    dto.EffectiveFromUtc), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/platform/saas/prices/{outcome.Value.PriceId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("PublishPlatformPrice");

        platform.MapGet("/prices", async (
                SaasPlatformService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListPricesAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListPlatformPrices");

        platform.MapGet("/revenue", async (
                SaasRevenueService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.PlatformAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetPlatformRevenue");

        platform.MapGet("/billing-events", async (
                int? cap, SaasPlatformService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListBillingEventsAsync(ctx, cap is > 0 ? cap.Value : 100, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListPlatformBillingEvents");

        // ------------------------------------------------ provider webhook
        // Unauthenticated by design: the HMAC signature is the credential.
        app.MapPost("/api/v1/saas/billing/webhook", async (
                HttpContext http, SaasBillingService service, CancellationToken ct) =>
            {
                var sizeFeature = http.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
                if (sizeFeature is { IsReadOnly: false }) sizeFeature.MaxRequestBodySize = 64_000;
                else if (http.Request.ContentLength is > 64_000)
                    return Fail(DomainErrors.Validation("Webhook payload is too large."), http);
                using var reader = new StreamReader(http.Request.Body);
                var raw = await reader.ReadToEndAsync(ct);
                if (raw.Length > 64_000)
                    return Fail(DomainErrors.Validation("Webhook payload is too large."), http);
                var signature = http.Request.Headers["X-Billing-Signature"].FirstOrDefault();
                var outcome = await service.ProcessWebhookAsync(raw, signature, ct);
                return outcome.IsSuccess ? Results.Ok(new { received = true }) : Fail(outcome.Error, http);
            })
            .WithName("SaasBillingWebhook");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
