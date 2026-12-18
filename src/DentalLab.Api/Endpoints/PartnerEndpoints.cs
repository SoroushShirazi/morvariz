// Batch93: partner platform endpoints. Internal management (membership auth)
// plus versioned external APIs (API-key auth, scope-enforced, rate-limited).

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.RateLimiting;
using DentalLab.Application.Identity;
using DentalLab.Application.Integration;
using DentalLab.Application.Integration.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Integration;
using DomainErrors = DentalLab.Domain.Common.Errors;
using Microsoft.AspNetCore.RateLimiting;

namespace DentalLab.Api.Endpoints;

public sealed record RegisterPartnerRequest(string Name, string ApplicationName, string? Contact, string? Documentation, string[]? RequestedScopes, bool IsTest = true);
public sealed record DecidePartnerRequest(string Status, string[]? ApprovedScopes, string? Note);
public sealed record IssueCredentialRequest(string Label, DateTimeOffset? ExpiresAtUtc);
public sealed record RotateCredentialRequest(string Label);
public sealed record SubscribeRequest(string EventType, string CallbackUrl, bool IsTestOnly);
public sealed record SetSubscriptionActiveRequest(bool IsActive);

public static class PartnerEndpoints
{
    public static IEndpointRouteBuilder MapPartners(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Partners").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/partners", async (
                Guid orgId, PartnerService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListPartners").RequireAuthorization("perm:partners.read");

        orgs.MapPost("/{orgId:guid}/partners", async (
                Guid orgId, RegisterPartnerRequest dto, PartnerService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.RegisterAsync(ctx, dto.Name, dto.ApplicationName, dto.Contact,
                    dto.Documentation, dto.RequestedScopes ?? [], dto.IsTest, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/partners/{outcome.Value.PartnerId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("RegisterPartner").RequireAuthorization("perm:partners.manage")
            .AddEndpointFilter<ValidationFilter<RegisterPartnerRequest>>();

        orgs.MapPost("/{orgId:guid}/partners/{partnerId:guid}/decision", async (
                Guid orgId, Guid partnerId, DecidePartnerRequest dto, PartnerService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.DecideAsync(ctx, partnerId, dto.Status, dto.ApprovedScopes ?? [], dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DecidePartner").RequireAuthorization("perm:partners.manage")
            .AddEndpointFilter<ValidationFilter<DecidePartnerRequest>>();

        orgs.MapGet("/{orgId:guid}/partners/{partnerId:guid}/credentials", async (
                Guid orgId, Guid partnerId, PartnerCredentialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, partnerId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListPartnerCredentials").RequireAuthorization("perm:partners.read");

        orgs.MapPost("/{orgId:guid}/partners/{partnerId:guid}/credentials", async (
                Guid orgId, Guid partnerId, IssueCredentialRequest dto, PartnerCredentialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.IssueAsync(ctx, partnerId, dto.Label, dto.ExpiresAtUtc, ct);
                // Shown exactly once: the raw key never persists and is never returned again.
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/partners/{partnerId}/credentials/{outcome.Value.Details.CredentialId}",
                        new { credential = outcome.Value.Details, apiKey = outcome.Value.RawKey })
                    : Fail(outcome.Error, http);
            })
            .WithName("IssuePartnerCredential").RequireAuthorization("perm:partners.manage")
            .AddEndpointFilter<ValidationFilter<IssueCredentialRequest>>();

        orgs.MapPost("/{orgId:guid}/partners/credentials/{credentialId:guid}/revoke", async (
                Guid orgId, Guid credentialId, PartnerCredentialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                // Credential lookup is org-pinned inside the service (blind 404 on cross-org).
                var outcome = await service.RevokeAsync(ctx, credentialId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RevokePartnerCredential").RequireAuthorization("perm:partners.manage");

        orgs.MapPost("/{orgId:guid}/partners/credentials/{credentialId:guid}/rotate", async (
                Guid orgId, Guid credentialId, RotateCredentialRequest dto, PartnerCredentialService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.RotateAsync(ctx, credentialId, dto.Label, ct);
                return outcome.IsSuccess
                    ? Results.Ok(new { credential = outcome.Value.Details, apiKey = outcome.Value.RawKey })
                    : Fail(outcome.Error, http);
            })
            .WithName("RotatePartnerCredential").RequireAuthorization("perm:partners.manage")
            .WithSummary("Rotate a partner API credential")
            .WithDescription("Issues a replacement credential and revokes the old one atomically. The old key stops working immediately; the new raw key is returned exactly once and never again.")
            .AddEndpointFilter<ValidationFilter<RotateCredentialRequest>>();

        orgs.MapGet("/{orgId:guid}/partners/{partnerId:guid}/subscriptions", async (
                Guid orgId, Guid partnerId, SubscriptionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListForPartnerAsync(ctx, partnerId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListSubscriptions").RequireAuthorization("perm:webhooks.manage");

        orgs.MapPost("/{orgId:guid}/partners/{partnerId:guid}/subscriptions", async (
                Guid orgId, Guid partnerId, SubscribeRequest dto, SubscriptionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SubscribeAsync(ctx, partnerId, dto.EventType, dto.CallbackUrl, dto.IsTestOnly, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/partners/subscriptions/{outcome.Value.Details.SubscriptionId}",
                        new { subscription = outcome.Value.Details, signingSecret = outcome.Value.SigningSecret, secretVersion = outcome.Value.SecretVersion })
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateSubscription").RequireAuthorization("perm:webhooks.manage")
            .WithSummary("Create a webhook subscription")
            .WithDescription("Subscribes a partner to an event type with SSRF-validated callback URL. Returns a per-subscription HMAC signing secret exactly once; it is never returned again.")
            .AddEndpointFilter<ValidationFilter<SubscribeRequest>>();

        orgs.MapPost("/{orgId:guid}/partners/subscriptions/{subscriptionId:guid}/status", async (
                Guid orgId, Guid subscriptionId, SetSubscriptionActiveRequest dto, SubscriptionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SetActiveAsync(ctx, subscriptionId, dto.IsActive, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SetSubscriptionStatus").RequireAuthorization("perm:webhooks.manage")
            .AddEndpointFilter<ValidationFilter<SetSubscriptionActiveRequest>>();

        orgs.MapPost("/{orgId:guid}/partners/subscriptions/{subscriptionId:guid}/secret/rotate", async (
                Guid orgId, Guid subscriptionId, SubscriptionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.RotateSecretAsync(ctx, subscriptionId, ct);
                return outcome.IsSuccess
                    ? Results.Ok(new { subscription = outcome.Value.Details, signingSecret = outcome.Value.SigningSecret, secretVersion = outcome.Value.SecretVersion })
                    : Fail(outcome.Error, http);
            })
            .WithName("RotateSubscriptionSecret").RequireAuthorization("perm:webhooks.manage")
            .WithSummary("Rotate a webhook signing secret")
            .WithDescription("Bumps the secret version and returns the new derived secret exactly once. The previous secret stops verifying immediately.");

        orgs.MapGet("/{orgId:guid}/partners/subscriptions/{subscriptionId:guid}/deliveries", async (
                Guid orgId, Guid subscriptionId, DeliveryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListForSubscriptionAsync(ctx, subscriptionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListDeliveries").RequireAuthorization("perm:webhooks.manage");

        orgs.MapGet("/{orgId:guid}/partners/deliveries/{deliveryId:guid}", async (
                Guid orgId, Guid deliveryId, DeliveryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetDetailAsync(ctx, deliveryId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetDelivery").RequireAuthorization("perm:webhooks.manage")
            .WithSummary("Get a webhook delivery with its attempt history")
            .WithDescription("Returns the current delivery state plus the immutable per-attempt timeline. Response never contains payloads or secrets.");

        orgs.MapGet("/{orgId:guid}/partners/activity", async (
                Guid orgId, Guid? partnerId, string? kind, string? outcome, DateTimeOffset? from, DateTimeOffset? to,
                int cap, IntegrationActivityService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var result = await service.SearchAsync(ctx, new IntegrationActivityQuery(
                    partnerId, kind, outcome, from, to, cap <= 0 ? 100 : cap), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : Fail(result.Error, http);
            })
            .WithName("ListIntegrationActivity").RequireAuthorization("perm:partners.read")
            .WithSummary("Search redacted integration activity")
            .WithDescription("Operational diagnostics (auth/scope/rate-limit outcomes, lifecycle events). Never contains secrets, headers, or payloads.");

        orgs.MapPost("/{orgId:guid}/partners/deliveries/process", async (
                Guid orgId, DeliveryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (!ctx.Has("webhooks.manage")) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ProcessDueAsync(ctx.OrgId, 100, ct);
                return outcome.IsSuccess ? Results.Ok(new { processed = outcome.Value }) : Fail(outcome.Error, http);
            })
            .WithName("ProcessDeliveries").RequireAuthorization("perm:webhooks.manage");

        orgs.MapPost("/{orgId:guid}/partners/deliveries/{deliveryId:guid}/replay", async (
                Guid orgId, Guid deliveryId, DeliveryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ReplayAsync(ctx, deliveryId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReplayDelivery").RequireAuthorization("perm:webhooks.manage");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}

public sealed record PartnerCallbackTrackingRequest(string ShipmentNumber, string TrackingRef, string IdempotencyKey);

public static class PartnerV1Endpoints
{
    public static IEndpointRouteBuilder MapPartnerV1(this IEndpointRouteBuilder app)
    {
        var v1 = app.MapGroup("/api/v1/partner/v1").WithTags("PartnerV1")
            .RequireRateLimiting(RateLimitPolicies.Partner);

        static async Task<(PartnerContext? Ctx, IResult? Fail)> Partner(
            HttpContext http, IPartnerStore partners, IPartnerCredentialStore credentials,
            PartnerCredentialService credentialService, IIntegrationActivityLog activityLog, string scope)
        {
            http.Request.Headers.TryGetValue(PartnerAuth.HeaderName, out var values);
            var (outcome, resolved) = await PartnerAuth.ResolveWithIdentityAsync(
                partners, credentials, values.ToString(), scope, http.RequestAborted);
            if (outcome.IsFailure)
            {
                // Redacted security telemetry: known credentials log org-scoped
                // auth/scope failures; unknown keys carry no tenant context and
                // are left to the rate limiter (documented).
                if (resolved is not null)
                {
                    var deniedScope = outcome.Error!.Message.Contains("Scope", StringComparison.Ordinal);
                    await activityLog.LogAsync(
                        resolved.OrgId, resolved.PartnerId,
                        deniedScope ? IntegrationActivityKinds.ScopeDenied : IntegrationActivityKinds.AuthFailure,
                        http.Request.Path.Value, http.Request.Method, "denied", StatusCodes.Status403Forbidden,
                        null, deniedScope ? "scope-denied" : "auth-failed",
                        CorrelationIdMiddleware.GetCorrelationId(http).ToString("N"), http.RequestAborted);
                }
                return (null, ProblemFactory.ToResult(outcome.Error!,
                    CorrelationIdMiddleware.GetCorrelationId(http), http));
            }
            // Best-effort last-used tracking; never fails the request.
            await credentialService.TouchAsync(outcome.Value!.CredentialId, http.RequestAborted);
            return (outcome.Value, null);
        }

        v1.MapGet("/clinics", async (
                HttpContext http, IPartnerStore partners, IPartnerCredentialStore credentials,
                PartnerCredentialService credentialService, IIntegrationActivityLog activityLog,
                PartnerApiService api, CancellationToken ct) =>
            {
                var (pctx, fail) = await Partner(http, partners, credentials, credentialService, activityLog, Domain.Integration.PartnerScopes.CasesRead);
                if (fail is not null || pctx is null) return fail!;
                var outcome = await api.ListClinicsAsync(pctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Problem(outcome.Error!, http);
            });

        v1.MapGet("/cases", async (
                HttpContext http, IPartnerStore partners, IPartnerCredentialStore credentials,
                PartnerCredentialService credentialService, IIntegrationActivityLog activityLog,
                PartnerApiService api, Guid clinicId, string? status = null, int page = 1, CancellationToken ct = default) =>
            {
                var (pctx, fail) = await Partner(http, partners, credentials, credentialService, activityLog, Domain.Integration.PartnerScopes.CasesRead);
                if (fail is not null || pctx is null) return fail!;
                var outcome = await api.ListCasesAsync(pctx, clinicId, status, page, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Problem(outcome.Error!, http);
            });

        v1.MapGet("/cases/{caseNumber}", async (
                string caseNumber, HttpContext http, IPartnerStore partners, IPartnerCredentialStore credentials,
                PartnerCredentialService credentialService, IIntegrationActivityLog activityLog,
                PartnerApiService api, CancellationToken ct) =>
            {
                var (pctx, fail) = await Partner(http, partners, credentials, credentialService, activityLog, Domain.Integration.PartnerScopes.CasesRead);
                if (fail is not null || pctx is null) return fail!;
                var outcome = await api.GetCaseAsync(pctx, caseNumber, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Problem(outcome.Error!, http);
            });

        v1.MapGet("/handoffs", async (
                HttpContext http, IPartnerStore partners, IPartnerCredentialStore credentials,
                PartnerCredentialService credentialService, IIntegrationActivityLog activityLog,
                PartnerApiService api, string caseNumber, CancellationToken ct) =>
            {
                var (pctx, fail) = await Partner(http, partners, credentials, credentialService, activityLog, Domain.Integration.PartnerScopes.HandoffsRead);
                if (fail is not null || pctx is null) return fail!;
                var outcome = await api.GetHandoffAsync(pctx, caseNumber, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Problem(outcome.Error!, http);
            });

        v1.MapGet("/shipments/{shipmentNumber}", async (
                string shipmentNumber, HttpContext http, IPartnerStore partners, IPartnerCredentialStore credentials,
                PartnerCredentialService credentialService, IIntegrationActivityLog activityLog,
                PartnerApiService api, CancellationToken ct) =>
            {
                var (pctx, fail) = await Partner(http, partners, credentials, credentialService, activityLog, Domain.Integration.PartnerScopes.ShipmentsRead);
                if (fail is not null || pctx is null) return fail!;
                var outcome = await api.GetShipmentAsync(pctx, shipmentNumber, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Problem(outcome.Error!, http);
            });

        v1.MapGet("/catalog/items", async (
                HttpContext http, IPartnerStore partners, IPartnerCredentialStore credentials,
                PartnerCredentialService credentialService, IIntegrationActivityLog activityLog,
                PartnerApiService api, CancellationToken ct) =>
            {
                var (pctx, fail) = await Partner(http, partners, credentials, credentialService, activityLog, Domain.Integration.PartnerScopes.CatalogRead);
                if (fail is not null || pctx is null) return fail!;
                var outcome = await api.ListCatalogAsync(pctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Problem(outcome.Error!, http);
            });

        v1.MapGet("/invoices", async (
                HttpContext http, IPartnerStore partners, IPartnerCredentialStore credentials,
                PartnerCredentialService credentialService, IIntegrationActivityLog activityLog,
                PartnerApiService api, Guid clinicId, CancellationToken ct) =>
            {
                var (pctx, fail) = await Partner(http, partners, credentials, credentialService, activityLog, Domain.Integration.PartnerScopes.InvoicesRead);
                if (fail is not null || pctx is null) return fail!;
                var outcome = await api.ListInvoicesAsync(pctx, clinicId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Problem(outcome.Error!, http);
            });

        v1.MapPost("/callbacks/shipment-tracking", async (
                PartnerCallbackTrackingRequest dto, HttpContext http, IPartnerStore partners,
                IPartnerCredentialStore credentials, PartnerCredentialService credentialService,
                IIntegrationActivityLog activityLog, CallbackService callbacks,
                DentalLab.Application.Identity.Ports.IMembershipStore memberships, CancellationToken ct) =>
            {
                http.Request.Headers.TryGetValue(PartnerAuth.HeaderName, out var keyValues);
                var (outcome, resolved) = await PartnerAuth.ResolveWithIdentityAsync(partners, credentials, keyValues.ToString(),
                    Domain.Integration.PartnerScopes.ShipmentsRead, ct);
                if (outcome.IsFailure)
                {
                    if (resolved is not null)
                        await activityLog.LogAsync(
                            resolved.OrgId, resolved.PartnerId, IntegrationActivityKinds.AuthFailure,
                            http.Request.Path.Value, http.Request.Method, "denied", StatusCodes.Status403Forbidden,
                            null, "auth-failed", CorrelationIdMiddleware.GetCorrelationId(http).ToString("N"), ct);
                    return ProblemFactory.ToResult(outcome.Error!, CorrelationIdMiddleware.GetCorrelationId(http), http);
                }
                await credentialService.TouchAsync(outcome.Value!.CredentialId, ct);
                var result = await callbacks.RecordTrackingAsync(outcome.Value!, memberships,
                    dto.ShipmentNumber, dto.TrackingRef, dto.IdempotencyKey, ct);
                return result.IsSuccess
                    ? Results.Ok(new { action = result.Value })
                    : ProblemFactory.ToResult(result.Error!, CorrelationIdMiddleware.GetCorrelationId(http), http);
            })
            .AddEndpointFilter<ValidationFilter<PartnerCallbackTrackingRequest>>();

        return app;
    }

    private static IResult Problem(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
