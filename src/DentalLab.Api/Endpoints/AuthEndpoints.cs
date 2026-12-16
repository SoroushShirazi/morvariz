// M04: authentication endpoints (anonymous except change-password).
// No enumeration: login/reset failures share generic shapes; raw tokens never appear in responses.
// M36-remediation: the refresh token travels ONLY in the HttpOnly `dl.refresh` cookie
// (never in JSON, storage, or URLs); cookie-authenticated mutations require antiforgery.

using System.Security.Claims;
using DentalLab.Api.Errors;
using DentalLab.Api.RateLimiting;
using DomainErrors = DentalLab.Domain.Common.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Delivery;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using Microsoft.AspNetCore.Antiforgery;

namespace DentalLab.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuth(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth").WithTags("Auth");

        group.MapPost("/register", async (
                RegisterRequest dto, AuthService auth, IDeliveryQueue deliveries,
                HttpContext http, CancellationToken ct) =>
            {
                var created = await auth.RegisterWithOutcomeAsync(dto.UserName, dto.Email, dto.Password, ct);
                if (created.IsFailure) return Fail(created.Error, http);
                if (created.Value.ConfirmationRequired)
                    await auth.RequestEmailConfirmationAsync(dto.Email,
                        (userId, token) => EnqueueEmailLinkAsync(deliveries, dto.Email,
                            DeliveryTemplate.EmailConfirm, token, userId, TimeSpan.FromDays(2), ct), ct);
                return Results.Created($"/api/v1/users/{created.Value.UserId}", new
                {
                    userId = created.Value.UserId,
                    confirmationRequired = created.Value.ConfirmationRequired
                });
            })
            .WithName("Register").WithSummary("Register a user account.")
            .AddEndpointFilter<ValidationFilter<RegisterRequest>>()
            .RequireRateLimiting(RateLimitPolicies.Register);

        group.MapPost("/login", async (
                LoginRequest dto, AuthService auth, HttpContext http, CancellationToken ct) =>
            {
                var outcome = await auth.LoginAsync(dto.UserOrEmail, dto.Password, dto.OrganizationId, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                return OkWithSession(http, outcome.Value);
            })
            .WithName("Login").WithSummary("Login; returns tokens or the membership list for selection.")
            .AddEndpointFilter<ValidationFilter<LoginRequest>>()
            .RequireRateLimiting(RateLimitPolicies.Login);

        group.MapPost("/refresh", async (
                AuthService auth, IAntiforgery antiforgery, HttpContext http, CancellationToken ct) =>
            {
                var csrf = await ValidateCsrfAsync(antiforgery, http);
                if (csrf is not null) return csrf;
                var stored = http.Request.Cookies[AuthCookies.RefreshName];
                if (string.IsNullOrEmpty(stored)) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await auth.RefreshWithReuseDetectionAsync(stored, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                AuthCookies.WriteRefresh(http, outcome.Value.RefreshToken);
                // Rotation consumed the old row: keep the caller's own marker in
                // step with the new row so the sessions list still says "current".
                AuthCookies.WriteSessionHint(http, outcome.Value.SessionId);
                return Results.Ok(new
                {
                    accessToken = outcome.Value.AccessToken,
                    expiresAtUtc = outcome.Value.ExpiresAtUtc
                });
            })
            .WithName("Refresh").WithSummary("Rotate refresh token (reuse revokes the family).")
            .RequireRateLimiting(RateLimitPolicies.Login);

        group.MapPost("/logout", async (
                AuthService auth, IAntiforgery antiforgery, HttpContext http, CancellationToken ct) =>
            {
                var csrf = await ValidateCsrfAsync(antiforgery, http);
                if (csrf is not null) return csrf;
                var stored = http.Request.Cookies[AuthCookies.RefreshName];
                if (!string.IsNullOrEmpty(stored)) await auth.LogoutAsync(stored, ct);
                AuthCookies.ClearRefresh(http);
                AuthCookies.ClearSessionHint(http);
                return Results.Ok();
            })
            .WithName("Logout").WithSummary("Revoke this session's refresh token and clear the session cookie (idempotent).")
            .RequireRateLimiting(RateLimitPolicies.Login);

        group.MapGet("/csrf", (IAntiforgery antiforgery, HttpContext http) =>
            {
                // Anonymous by design: mints the antiforgery pair (cookie + request token)
                // the client must present on refresh/logout. The request token is NOT a
                // session credential; the cookie is HttpOnly and unreadable from JS.
                var tokens = antiforgery.GetAndStoreTokens(http);
                return Results.Ok(new { requestToken = tokens.RequestToken });
            })
            .WithName("GetCsrfToken").WithSummary("Mint an antiforgery token pair for cookie-authenticated calls.")
            .RequireRateLimiting(RateLimitPolicies.Register);

        group.MapPost("/password-reset/request", async (
                PasswordResetRequest dto, AuthService auth, IDeliveryQueue deliveries, HttpContext http, CancellationToken ct) =>
            {
                var outcome = await auth.RequestPasswordResetAsync(dto.Email,
                    (email, token) => EnqueueEmailLinkAsync(deliveries, email,
                        DeliveryTemplate.PasswordReset, token, Guid.Empty, TimeSpan.FromHours(1), ct), ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RequestPasswordReset").WithSummary("Request reset (always 200; no enumeration).")
            .AddEndpointFilter<ValidationFilter<PasswordResetRequest>>()
            .RequireRateLimiting(RateLimitPolicies.Register);

        group.MapPost("/password-reset/confirm", async (
                PasswordResetConfirm dto, AuthService auth, HttpContext http, CancellationToken ct) =>
            {
                var outcome = await auth.ConfirmPasswordResetAsync(dto.Email, dto.Token, dto.NewPassword, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ConfirmPasswordReset")
            .AddEndpointFilter<ValidationFilter<PasswordResetConfirm>>()
            .RequireRateLimiting(RateLimitPolicies.Register);

        group.MapPost("/email/request-confirm", async (
                EmailConfirmRequest dto, AuthService auth, IDeliveryQueue deliveries, HttpContext http, CancellationToken ct) =>
            {
                var outcome = await auth.RequestEmailConfirmationAsync(dto.Email,
                    (userId, token) => EnqueueEmailLinkAsync(deliveries, dto.Email,
                        DeliveryTemplate.EmailConfirm, token, userId, TimeSpan.FromDays(2), ct), ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RequestEmailConfirm")
            .AddEndpointFilter<ValidationFilter<EmailConfirmRequest>>()
            .RequireRateLimiting(RateLimitPolicies.Register);

        group.MapPost("/email/confirm", async (
                EmailConfirm dto, AuthService auth, HttpContext http, CancellationToken ct) =>
            {
                if (!Guid.TryParse(dto.UserId, out var userId))
                    return Fail(DomainErrors.ConfirmTokenInvalid(), http);
                var outcome = await auth.ConfirmEmailAsync(userId, dto.Token, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ConfirmEmail")
            .AddEndpointFilter<ValidationFilter<EmailConfirm>>()
            .RequireRateLimiting(RateLimitPolicies.Register);

        group.MapPost("/otp/request", async (
                OtpRequestRequest dto, AuthService auth, HttpContext http, CancellationToken ct) =>
            {
                // Fail-closed without an SMS provider: 503, never a fake 200.
                // Format errors are 422; nothing reveals whether the mobile is bound.
                var outcome = await auth.RequestOtpAsync(dto.Mobile, dto.NationalCode, dto.Purpose, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                return Results.Ok(new { expiresAtUtc = outcome.Value });
            })
            .WithName("RequestOtp").WithSummary("Request an OTP challenge (allowlisted purposes only).")
            .AddEndpointFilter<ValidationFilter<OtpRequestRequest>>()
            .RequireRateLimiting(RateLimitPolicies.Register);

        group.MapPost("/otp/verify", async (
                OtpVerifyRequest dto, AuthService auth, HttpContext http, CancellationToken ct) =>
            {
                // Same response shape as /login; failures stay generic (no enumeration).
                var outcome = await auth.VerifyOtpLoginAsync(
                    dto.Mobile, dto.NationalCode, dto.Code, dto.OrganizationId, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                return OkWithSession(http, outcome.Value);
            })
            .WithName("VerifyOtp").WithSummary("Verify an OTP and sign in; binds nothing by itself.")
            .AddEndpointFilter<ValidationFilter<OtpVerifyRequest>>()
            .RequireRateLimiting(RateLimitPolicies.Login);

        group.MapPost("/otp/link", async (
                OtpLinkRequest dto, AuthService auth, HttpContext http, CancellationToken ct) =>
            {
                var sub = http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? http.User.FindFirst("sub")?.Value;
                if (!Guid.TryParse(sub, out var userId)) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await auth.LinkMobileAsync(userId, dto.Mobile, dto.NationalCode, dto.Code, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("LinkMobile").WithSummary("Link a verified mobile + national code to your account.")
            .RequireAuthorization()
            .AddEndpointFilter<ValidationFilter<OtpLinkRequest>>()
            .RequireRateLimiting(RateLimitPolicies.Login);

        group.MapPost("/email-otp/request", async (
                EmailOtpRequestRequest dto, AuthService auth, HttpContext http, CancellationToken ct) =>
        {
            // Fail-closed without an email provider: 503, never a fake 200.
            // Format errors are 422; nothing reveals whether the email is registered.
            var outcome = await auth.RequestEmailOtpAsync(dto.Email, dto.Purpose, ct);
            if (outcome.IsFailure) return Fail(outcome.Error, http);
            return Results.Ok(new { expiresAtUtc = outcome.Value });
        })
            .WithName("RequestEmailOtp").WithSummary("Request an email OTP challenge (allowlisted purposes only).")
            .AddEndpointFilter<ValidationFilter<EmailOtpRequestRequest>>()
            .RequireRateLimiting(RateLimitPolicies.Register);

        group.MapPost("/email-otp/verify", async (
                EmailOtpVerifyRequest dto, AuthService auth, HttpContext http, CancellationToken ct) =>
        {
            // Same response shape as /login and /otp/verify; failures stay generic.
            // Existing accounts only — email OTP never creates users (registration stays explicit).
            var outcome = await auth.VerifyEmailOtpLoginAsync(dto.Email, dto.Code, dto.OrganizationId, ct);
            if (outcome.IsFailure) return Fail(outcome.Error, http);
            return OkWithSession(http, outcome.Value);
        })
            .WithName("VerifyEmailOtp").WithSummary("Verify an email OTP and sign in (existing accounts only).")
            .AddEndpointFilter<ValidationFilter<EmailOtpVerifyRequest>>()
            .RequireRateLimiting(RateLimitPolicies.Login);

        group.MapPost("/change-password", async (                ChangePasswordRequest dto, AuthService auth, HttpContext http, CancellationToken ct) =>
            {
                var sub = http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? http.User.FindFirst("sub")?.Value;
                if (!Guid.TryParse(sub, out var userId)) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await auth.ChangePasswordAsync(userId,
                    new ChangePasswordInput(dto.CurrentPassword, dto.NewPassword), ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ChangePassword").RequireAuthorization()
            .AddEndpointFilter<ValidationFilter<ChangePasswordRequest>>()
            .RequireRateLimiting(RateLimitPolicies.Login);

        return app;
    }

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);

    /// <summary>Transactional-outbox enqueue for token links. Only stages the
    /// job row — the caller's unit of work commits it with the business write.
    /// Failures throw (fail loud): enqueue can only fail on validation of our
    /// own construction or a dead database, in which case the request must 500,
    /// never pretend the email was queued.</summary>
    private static async Task EnqueueEmailLinkAsync(
        IDeliveryQueue deliveries, string email, string template, string token,
        Guid userId, TimeSpan ttl, CancellationToken ct)
    {
        var messageId = Guid.NewGuid();
        var outcome = await deliveries.EnqueueAsync(new DeliveryRequest(
            messageId,
            DeliveryChannel.Email,
            DeliveryPriority.Normal,
            template,
            "fa",
            email,
            System.Text.Json.JsonSerializer.Serialize(new
            {
                to = email,
                token,
                userId = userId.ToString("N")
            }),
            DateTimeOffset.UtcNow.Add(ttl)), Guid.Empty, messageId.ToString("N"), ct);
        if (outcome.IsFailure)
            throw new InvalidOperationException($"Delivery enqueue failed: {outcome.Error!.Code}");
    }

    /// <summary>Shared login-shape serializer: the refresh token is set as an
    /// HttpOnly cookie and NEVER rendered into JSON, storage, or URLs.</summary>
    private static IResult OkWithSession(HttpContext http, LoginOutcome value)
    {
        var refresh = value.Tokens?.RefreshToken;
        if (!string.IsNullOrEmpty(refresh))
        {
            AuthCookies.WriteRefresh(http, refresh);
            // ACC-01: mark this browser's own session row (non-credential hint).
            AuthCookies.WriteSessionHint(http, value.Tokens!.SessionId);
        }
        else
        {
            AuthCookies.ClearRefresh(http);
            AuthCookies.ClearSessionHint(http);
        }
        return Results.Ok(new
        {
            requiresSelection = value.RequiresSelection,
            tokens = value.Tokens is null ? null : new
            {
                accessToken = value.Tokens.AccessToken,
                expiresAtUtc = value.Tokens.ExpiresAtUtc
            },
            memberships = value.Memberships
        });
    }

    private static async Task<IResult?> ValidateCsrfAsync(IAntiforgery antiforgery, HttpContext http)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(http);
            return null;
        }
        catch (AntiforgeryValidationException)
        {
            // Generic validation failure (no oracle): the client re-mints via GET /auth/csrf and retries once.
            return Fail(DomainErrors.Validation("Request expired. Retry."), http);
        }
    }
}
