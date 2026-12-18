// M06: ASP.NET Core rate limiting (AUD-007). Two narrowly-scoped fixed-window policies,
// partitioned per client IP so one abusive client cannot starve others:
// - auth-login: credential/rotation endpoints (generous: must never break the UI's
//   single-flight refresh or legitimate bursts such as E2E's isolated test accounts).
// - auth-register: account-creation + token-issuing endpoints. Deliberately generous per
//   IP: signup abuse is contained by mandatory email confirmation (unconfirmed accounts
//   cannot authenticate), per-account lockout, and audit — while a tight throttle broke
//   legitimate bursts (verified incident: 30/min 429'd the E2E suite's isolated accounts).
//   The limiter remains an abuse brake, not a strict quota.
// Business APIs intentionally have NO global throttle (normal workflows must not break);
// expensive endpoints can opt into named policies later. Rejections use the standard
// problem+json contract with correlation + Retry-After. Limits are configuration
// (RateLimit section) so tests can prove 429 behavior deterministically with tiny windows.

using System.ComponentModel.DataAnnotations;
using System.Threading.RateLimiting;
using DentalLab.Api.Errors;
using DentalLab.Api.Middleware;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace DentalLab.Api.RateLimiting;

public static class RateLimitPolicies
{
    public const string Login = "auth-login";
    public const string Register = "auth-register";
    /// <summary>Batch93: partner API abuse brake (automated clients). Partitioned
    /// by credential prefix so one integration cannot starve others; falls back
    /// to IP for unauthenticated hits. Generous by design — audit + scopes are
    /// the real controls; this only blunts floods.</summary>
    public const string Partner = "partner-api";

    /// <summary>Provider receipt ingress: generous per-IP cap. Signature
    /// verification is the authentication; the limiter only blunts floods.</summary>
    public const string DeliveryWebhook = "delivery-webhook";

    /// <summary>AI ask/search surface (copilot + knowledge assistant): per-org
    /// abuse brake so one asker's burst or runaway client cannot starve the
    /// shared template/compose path. Generous by design — the AI budget guard
    /// (daily cap + monthly chars, audit-backed) remains the real quota;
    /// this only blunts floods with the standard 429 problem+json contract.</summary>
    public const string AiAsk = "ai-ask";

    /// <summary>Multipart uploads (200 MB Kestrel cap): per-IP brake so one
    /// abusive client cannot saturate upload buffers. Business uploads stay
    /// generous; Import has its own 10 MB API cap.</summary>
    public const string Uploads = "uploads";

    /// <summary>Expensive endpoints (LLM-backed AI, report execute/export,
    /// import execute, intake analyze): per-IP brake on the highest per-request
    /// cost paths. Business reads stay unthrottled.</summary>
    public const string Expensive = "expensive";
}

public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimit";

    /// <summary>Requests per minute per IP for login/refresh/logout.</summary>
    [Range(1, 10_000)]
    public int LoginPerMinute { get; set; } = 120;

    /// <summary>Requests per minute per IP for register/reset/confirm/invite-accept.</summary>
    [Range(1, 10_000)]
    public int RegisterPerMinute { get; set; } = 120;

    /// <summary>Requests per minute per partner credential (fallback: per IP).</summary>
    [Range(1, 10_000)]
    public int PartnerPerMinute { get; set; } = 300;

    /// <summary>Requests per minute per IP for provider delivery receipts.</summary>
    [Range(1, 100_000)]
    public int DeliveryWebhookPerMinute { get; set; } = 600;

    /// <summary>Requests per minute per organization for AI ask/search endpoints
    /// (copilot ask, knowledge-assistant search/ask/compare). Generous: normal
    /// conversational use never hits it; floods get a typed 429.</summary>
    [Range(1, 100_000)]
    public int AiAskPerMinute { get; set; } = 120;

    /// <summary>Multipart uploads per minute per IP (generous: legitimate bulk asset flows).</summary>
    [Range(1, 10_000)]
    public int UploadsPerMinute { get; set; } = 30;

    /// <summary>Expensive (LLM/report/import/analyze) requests per minute per IP.</summary>
    [Range(1, 10_000)]
    public int ExpensivePerMinute { get; set; } = 60;
}

public static class RateLimitingSetup
{
    public static IServiceCollection AddDentalLabRateLimiting(
        this IServiceCollection services, IConfiguration configuration)
    {
        // Bound lazily per request (not eagerly at Startup): test hosts that add
        // configuration after Startup still take effect, and limits can be reloaded
        // without a restart. Invalid values fail fast at startup (ValidateOnStart).
        services.AddOptions<RateLimitOptions>()
            .BindConfiguration(RateLimitOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.OnRejected = async (context, cancellationToken) =>
            {
                var http = context.HttpContext;
                http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                http.Response.Headers.RetryAfter = "60";
                // Best-effort redacted telemetry: only the key prefix is ever read,
                // never the secret. Unknown keys leave no org-scoped trace.
                try
                {
                    if (http.Request.Headers.TryGetValue("X-Api-Key", out var values)
                        && values.ToString() is { Length: >= 12 } presented)
                    {
                        var prefix = presented[..12];
                        var store = http.RequestServices
                            .GetService<DentalLab.Application.Integration.Ports.IPartnerCredentialStore>();
                        if (store is not null)
                        {
                            var hash = DentalLab.Application.Integration.PartnerAuth.Sha256Hex(presented);
                            foreach (var candidate in await store.ListByPrefixAsync(prefix, cancellationToken))
                            {
                                if (System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                                        System.Text.Encoding.UTF8.GetBytes(candidate.KeyHash),
                                        System.Text.Encoding.UTF8.GetBytes(hash)))
                                {
                                    await http.RequestServices.GetRequiredService<DentalLab.Application.Integration.Ports.IIntegrationActivityLog>().LogAsync(
                                        candidate.OrgId, candidate.PartnerId,
                                        DentalLab.Domain.Integration.IntegrationActivityKinds.RateLimited,
                                        http.Request.Path.Value, http.Request.Method, "denied",
                                        StatusCodes.Status429TooManyRequests, null, "rate-limited",
                                        DentalLab.Api.Middleware.CorrelationIdMiddleware.GetCorrelationId(http).ToString("N"),
                                        cancellationToken);
                                    break;
                                }
                            }
                        }
                    }
                }
                catch { /* diagnostics must never break the rejection */ }
                await ProblemFactory.WriteResponseAsync(http,
                    Domain.Common.Errors.RateLimited(),
                    CorrelationIdMiddleware.GetCorrelationId(http));
                await Task.CompletedTask;
            };
            limiter.AddPolicy(RateLimitPolicies.Login, http =>
                GetPartition(http, o => o.LoginPerMinute));
            limiter.AddPolicy(RateLimitPolicies.Register, http =>
                GetPartition(http, o => o.RegisterPerMinute));
            limiter.AddPolicy(RateLimitPolicies.Partner, http =>
                GetPartnerPartition(http, o => o.PartnerPerMinute));
            limiter.AddPolicy(RateLimitPolicies.DeliveryWebhook, http =>
                GetPartition(http, o => o.DeliveryWebhookPerMinute));
            limiter.AddPolicy(RateLimitPolicies.AiAsk, http =>
                GetAiAskPartition(http, o => o.AiAskPerMinute));
            limiter.AddPolicy(RateLimitPolicies.Uploads, http =>
                GetPartition(http, o => o.UploadsPerMinute));
            limiter.AddPolicy(RateLimitPolicies.Expensive, http =>
                GetPartition(http, o => o.ExpensivePerMinute));
        });
        return services;
    }

    private static RateLimitPartition<string> GetPartition(HttpContext http, Func<RateLimitOptions, int> pick)
    {
        var options = http.RequestServices
            .GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<RateLimitOptions>>().CurrentValue;
        return RateLimitPartition.GetFixedWindowLimiter(
            PartitionKey(http),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = pick(options),
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    }

    private static string PartitionKey(HttpContext http) =>
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    /// <summary>Per-asker bucket: the org in the route when present (one tenant
    /// cannot burn another's budget), otherwise the caller IP.</summary>
    private static RateLimitPartition<string> GetAiAskPartition(HttpContext http, Func<RateLimitOptions, int> pick)
    {
        var current = http.RequestServices
            .GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<RateLimitOptions>>().CurrentValue;
        var org = http.Request.RouteValues.TryGetValue("orgId", out var routeOrg)
            ? routeOrg?.ToString()
            : null;
        var key = string.IsNullOrWhiteSpace(org) ? "ip:" + PartitionKey(http) : "org:" + org;
        return RateLimitPartition.GetFixedWindowLimiter(
            key,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = pick(current),
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    }

    private static RateLimitPartition<string> GetPartnerPartition(HttpContext http, Func<RateLimitOptions, int> pick)
    {
        var options = http.RequestServices
            .GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<RateLimitOptions>>().CurrentValue;
        var key = "ip:" + PartitionKey(http);
        if (http.Request.Headers.TryGetValue("X-Api-Key", out var values))
        {
            var presented = values.ToString();
            if (presented.Length >= 12) key = "partner:" + presented[..12];
        }
        return RateLimitPartition.GetFixedWindowLimiter(
            key,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = pick(options),
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    }
}
