// Phase 10 Identity Center: user-scoped account management endpoints.
// All routes require authentication; the user id always comes from the access
// token (sub claim) — never from client-supplied ids. Session ids are unguessable
// GUIDs; cross-user access returns 404 (no oracle).

using System.Security.Claims;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.RateLimiting;
using DentalLab.Application.Identity;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class IdentityCenterEndpoints
{
    public static IEndpointRouteBuilder MapIdentityCenter(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/me").WithTags("IdentityCenter").RequireAuthorization();

        group.MapGet("/overview", async (IdentityCenterService center, HttpContext http, CancellationToken ct) =>
        {
            var userId = Sub(http);
            if (userId is null) return Fail(DomainErrors.AuthenticationFailed(), http);
            var outcome = await center.GetOverviewAsync(userId.Value, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error!, http);
        })
        .WithName("IdentityOverview").WithSummary("Current identity overview (real persisted state).")
        .RequireRateLimiting(RateLimitPolicies.Login);

        // Phase 11: my own security history across tenants. The actor is always
        // the token subject (never client-supplied); only rows I caused are
        // returned. No secrets are stored on audit rows (redacted at write).
        group.MapGet("/activity", async (
                int? page, int? pageSize,
                DentalLab.Application.Audit.IAuditReader reader, HttpContext http, CancellationToken ct) =>
            {
                var userId = Sub(http);
                if (userId is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var result = await reader.QueryByActorAsync(
                    userId.Value.ToString(), page ?? 1, pageSize ?? 25, ct);
                return Results.Ok(result);
            })
        .WithName("IdentityActivity").WithSummary("My security activity history (paginated).")
        .RequireRateLimiting(RateLimitPolicies.Login);

        group.MapGet("/sessions", async (
                IdentityCenterService center, HttpContext http, CancellationToken ct) =>
            {
                var userId = Sub(http);
                if (userId is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var current = CurrentSession(http);
                var outcome = await center.ListSessionsAsync(userId.Value, current, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error!, http);
            })
        .WithName("IdentitySessions").WithSummary("List my sessions (metadata only, no token material).")
        .RequireRateLimiting(RateLimitPolicies.Login);

        group.MapPost("/sessions/{id:guid}/revoke", async (
                Guid id, IdentityCenterService center, HttpContext http, CancellationToken ct) =>
            {
                var userId = Sub(http);
                if (userId is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await center.RevokeSessionAsync(userId.Value, id, ct);
                if (outcome.IsSuccess && CurrentSession(http) == id) AuthCookies.ClearSessionHint(http);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error!, http);
            })
        .WithName("IdentityRevokeSession").WithSummary("Revoke one of my sessions.")
        .RequireRateLimiting(RateLimitPolicies.Login);

        group.MapPost("/sessions/revoke-others", async (
                IdentityCenterService center, HttpContext http, CancellationToken ct) =>
            {
                var userId = Sub(http);
                if (userId is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await center.RevokeOtherSessionsAsync(userId.Value, CurrentSession(http), ct);
                return outcome.IsSuccess ? Results.Ok(new { revoked = outcome.Value }) : Fail(outcome.Error!, http);
            })
        .WithName("IdentityRevokeOtherSessions").WithSummary("Revoke all my other sessions.")
        .RequireRateLimiting(RateLimitPolicies.Login);

        group.MapPost("/email-change/request", async (
                EmailChangeRequestRequest dto, IdentityCenterService center, HttpContext http, CancellationToken ct) =>
            {
                var userId = Sub(http);
                if (userId is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await center.RequestEmailChangeAsync(userId.Value, dto.NewEmail, ct);
                return outcome.IsSuccess
                    ? Results.Ok(new { expiresAtUtc = outcome.Value })
                    : Fail(outcome.Error!, http);
            })
        .WithName("IdentityEmailChangeRequest").WithSummary("Request an email change (code to the NEW address).")
        .AddEndpointFilter<ValidationFilter<EmailChangeRequestRequest>>()
        .RequireRateLimiting(RateLimitPolicies.Register);

        group.MapPost("/email-change/verify", async (
                EmailChangeVerifyRequest dto, IdentityCenterService center, HttpContext http, CancellationToken ct) =>
            {
                var userId = Sub(http);
                if (userId is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await center.VerifyEmailChangeAsync(userId.Value, dto.NewEmail, dto.Code, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error!, http);
            })
        .WithName("IdentityEmailChangeVerify").WithSummary("Verify the email change (replaces the address, revokes sessions).")
        .AddEndpointFilter<ValidationFilter<EmailChangeVerifyRequest>>()
        .RequireRateLimiting(RateLimitPolicies.Login);

        return app;
    }

    private static Guid? Sub(HttpContext http)
    {
        var sub = http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? http.User.FindFirst("sub")?.Value;
        return Guid.TryParse(sub, out var id) ? id : null;
    }

    /// <summary>The caller's own refresh-row id, from the non-credential hint
    /// cookie (ACC-01). Ownership is still enforced per row by user id; a forged
    /// hint can at most select one of the caller's own sessions to keep alive.</summary>
    private static Guid? CurrentSession(HttpContext http) =>
        http.Request.Cookies.TryGetValue(AuthCookies.SessionHintName, out var hint)
        && Guid.TryParse(hint, out var id)
            ? id
            : null;

    private static IResult Fail(DentalLab.Domain.Common.Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
