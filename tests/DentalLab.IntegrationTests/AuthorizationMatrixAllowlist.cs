// W1-3 authorization matrix — the ONLY endpoints reachable without an ASP.NET Core
// authorization policy. This is a reviewed exception list, not a convenience list:
// every entry names one endpoint, its module, its posture and why anonymity is correct.
//
// Postures:
//  * ExplicitAnonymous    — the endpoint calls AllowAnonymous() in code. Intent is visible
//                           on the endpoint itself; the matrix asserts the metadata is present.
//  * ImplicitAnonymous    — public by omission: no [Authorize] and no AllowAnonymous. This is
//                           safe today ONLY because the host has no fallback authorization
//                           policy; the matrix freezes this set so a newly added public-by-
//                           omission endpoint fails instead of shipping silently.
//  * CustomAuthentication — no ASP.NET Core policy; the handler verifies a non-cookie
//                           credential (partner API key, HMAC webhook signature). These are
//                           NOT public: the HTTP sweep proves they never return 2xx without
//                           the credential. They are listed here because the framework-level
//                           matrix cannot see their authentication.
//
// Rules for editing:
//  * One line per endpoint, keyed exactly as `METHOD /route-template` (endpoint keys come from
//    RoutePattern.RawText, so parameter names matter).
//  * Justification must say WHO can call it and WHY that is safe.
//  * Anything uncertain is reported as a finding in docs/security/authorization-matrix.md,
//    never added here.

namespace DentalLab.IntegrationTests;

public enum AuthPosture
{
    ExplicitAnonymous,
    ImplicitAnonymous,
    CustomAuthentication
}

public sealed record AllowlistedEndpoint(
    string Method,
    string Route,
    string Module,
    AuthPosture Posture,
    string Justification)
{
    public string Key => $"{Method} {Route}";
}

public static class AuthorizationMatrixAllowlist
{
    public static readonly IReadOnlyList<AllowlistedEndpoint> Entries =
    [
        // ------------------------------------------------------------------ identity / session
        new("POST", "/api/v1/auth/register", "Auth", AuthPosture.ImplicitAnonymous,
            "Account creation must work before any account exists; guarded by validation, rate limiting and mandatory email confirmation."),
        new("POST", "/api/v1/auth/login", "Auth", AuthPosture.ImplicitAnonymous,
            "Credential exchange is the entry point of the session; failures are generic and rate-limited."),
        new("POST", "/api/v1/auth/refresh", "Auth", AuthPosture.ImplicitAnonymous,
            "Rotates the HttpOnly refresh cookie; possession of the cookie is the credential, reuse revokes the family."),
        new("POST", "/api/v1/auth/logout", "Auth", AuthPosture.ImplicitAnonymous,
            "Idempotent session teardown; only revokes the refresh token presented in the HttpOnly cookie."),
        new("GET", "/api/v1/auth/csrf", "Auth", AuthPosture.ImplicitAnonymous,
            "Mints the antiforgery pair required by cookie-authenticated mutations; the token is not a session credential."),
        new("POST", "/api/v1/auth/password-reset/request", "Auth", AuthPosture.ImplicitAnonymous,
            "Forgot-password entry point for signed-out users; always 200, no account enumeration."),
        new("POST", "/api/v1/auth/password-reset/confirm", "Auth", AuthPosture.ImplicitAnonymous,
            "Consumes a single-use reset token sent to the account email; the token is the credential."),
        new("POST", "/api/v1/auth/email/request-confirm", "Auth", AuthPosture.ImplicitAnonymous,
            "Resends the email-confirmation link from the signed-out confirmation screen; no enumeration."),
        new("POST", "/api/v1/auth/email/confirm", "Auth", AuthPosture.ImplicitAnonymous,
            "Consumes a single-use email-confirmation token; the token is the credential."),
        new("POST", "/api/v1/auth/otp/request", "Auth", AuthPosture.ImplicitAnonymous,
            "Signs a user in by SMS OTP; the delivered one-time code is the credential."),
        new("POST", "/api/v1/auth/otp/verify", "Auth", AuthPosture.ImplicitAnonymous,
            "Verifies the SMS OTP and issues a session; generic failures, rate-limited."),
        new("POST", "/api/v1/auth/email-otp/request", "Auth", AuthPosture.ImplicitAnonymous,
            "Signs an existing user in by email OTP; the delivered one-time code is the credential."),
        new("POST", "/api/v1/auth/email-otp/verify", "Auth", AuthPosture.ImplicitAnonymous,
            "Verifies the email OTP and issues a session; existing accounts only, generic failures."),

        // ------------------------------------------------------------------ platform surface
        new("*", "/health/live", "Health", AuthPosture.ImplicitAnonymous,
            "Liveness probe consumed by the host supervisor before any credential exists."),
        new("*", "/health/ready", "Health", AuthPosture.ImplicitAnonymous,
            "Readiness probe consumed by deployment tooling; exposes only healthy/unhealthy."),
        new("GET", "/api/v1/info", "Platform", AuthPosture.ImplicitAnonymous,
            "Service identity probe (assembly version, environment, framework, clock); no tenant or business data."),
        new("GET", "/api/v1/delivery/capabilities", "Delivery", AuthPosture.ExplicitAnonymous,
            "Boot-time provider capability probe used by signed-out and signed-in screens; returns only available/reason and never a host, credential or vendor key."),

        // ------------------------------------------------------------------ invited-user flow
        new("POST", "/api/v1/invitations/accept", "Invitations", AuthPosture.ImplicitAnonymous,
            "The invitee has no account yet; the single-use invitation token delivered to the invited email is the credential."),

        // ------------------------------------------------------------------ delivery capability URL
        new("GET", "/api/v1/deliveries/{messageId:guid}", "Deliveries", AuthPosture.ImplicitAnonymous,
            "Capability URL for a delivery receipt: the unguessable message GUID is the credential; the payload carries channel/template/state only, no recipient or content (design documented in DeliveryEndpoints.cs)."),

        // ------------------------------------------------------------------ development-only tools
        new("GET", "/api/v1/dev/inbox", "DevTools", AuthPosture.ExplicitAnonymous,
            "Development-only: reports the local token inbox path; group is mapped only in Development with DevTools enabled."),
        new("GET", "/api/v1/dev/confirmation/{userId:guid}", "DevTools", AuthPosture.ExplicitAnonymous,
            "Development-only: reads a local dev-inbox confirmation token so the browser signup journey can finish without an email provider."),
        new("GET", "/openapi/{documentName}.json", "DevTools", AuthPosture.ImplicitAnonymous,
            "Development-only OpenAPI document generated by MapOpenApi; the host maps it exclusively inside app.Environment.IsDevelopment()."),

        // ------------------------------------------------------------------ provider webhooks
        new("POST", "/api/v1/deliveries/webhooks/{provider}", "Delivery", AuthPosture.ExplicitAnonymous,
            "Delivery provider receipt; the HMAC signature over the raw body is verified before any state changes (replay window enforced)."),
        new("POST", "/api/v1/saas/billing/webhook", "Billing", AuthPosture.CustomAuthentication,
            "Billing provider webhook; the handler verifies the HMAC signature against Saas:Billing:WebhookSecret; anonymous without a signature (422), never state-changing."),

        // ------------------------------------------------------------------ partner v1 (API-key auth)
        new("GET", "/api/v1/partner/v1/clinics", "PartnerV1", AuthPosture.CustomAuthentication,
            "External partner API; PartnerAuth resolves the X-Api-Key credential and enforces the cases.read scope inside the handler."),
        new("GET", "/api/v1/partner/v1/cases", "PartnerV1", AuthPosture.CustomAuthentication,
            "External partner API; X-Api-Key credential + cases.read scope enforced by PartnerAuth inside the handler."),
        new("GET", "/api/v1/partner/v1/cases/{caseNumber}", "PartnerV1", AuthPosture.CustomAuthentication,
            "External partner API; X-Api-Key credential + cases.read scope enforced by PartnerAuth inside the handler."),
        new("GET", "/api/v1/partner/v1/handoffs", "PartnerV1", AuthPosture.CustomAuthentication,
            "External partner API; X-Api-Key credential + handoffs.read scope enforced by PartnerAuth inside the handler."),
        new("GET", "/api/v1/partner/v1/shipments/{shipmentNumber}", "PartnerV1", AuthPosture.CustomAuthentication,
            "External partner API; X-Api-Key credential + shipments.read scope enforced by PartnerAuth inside the handler."),
        new("GET", "/api/v1/partner/v1/catalog/items", "PartnerV1", AuthPosture.CustomAuthentication,
            "External partner API; X-Api-Key credential + catalog.read scope enforced by PartnerAuth inside the handler."),
        new("GET", "/api/v1/partner/v1/invoices", "PartnerV1", AuthPosture.CustomAuthentication,
            "External partner API; X-Api-Key credential + invoices.read scope enforced by PartnerAuth inside the handler."),
        new("POST", "/api/v1/partner/v1/callbacks/shipment-tracking", "PartnerV1", AuthPosture.CustomAuthentication,
            "External partner callback; X-Api-Key credential + shipments.read scope verified inline before recording tracking.")
    ];

    public static IReadOnlyDictionary<string, AllowlistedEndpoint> Index() =>
        Entries.ToDictionary(e => e.Key, StringComparer.Ordinal);
}
