// Delivery status + provider receipts + platform-operator console. Three
// different trust boundaries live here deliberately:
// - GET /deliveries/{id}: anonymous capability URL (no PII, no secrets)
// - POST /deliveries/webhooks/{provider}: anonymous but HMAC-authenticated
// - /platform/deliveries/*: platform.admin policy + configured operator list
//   (organization ownership is NOT a platform credential).

using System.Text;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.RateLimiting;
using DentalLab.Application.Delivery;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;
using Microsoft.Extensions.Options;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class DeliveryEndpoints
{
    public static IEndpointRouteBuilder MapDeliveries(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/deliveries").WithTags("Deliveries");

        group.MapGet("/{messageId:guid}", async (
                Guid messageId, IDeliveryStatusReader reader,
                HttpContext http, CancellationToken ct) =>
            {
                var status = await reader.GetByMessageIdAsync(messageId, ct);
                if (status is null) return Fail(DomainErrors.NotFound("delivery", messageId.ToString("N")), http);
                return Results.Ok(new
                {
                    messageId = status.MessageId,
                    channel = status.Channel.ToString().ToLowerInvariant(),
                    template = status.TemplateKey,
                    state = status.State.ToString().ToLowerInvariant(),
                    attempts = status.Attempts,
                    provider = status.Provider,
                    createdAtUtc = status.CreatedAtUtc,
                    updatedAtUtc = status.UpdatedAtUtc ?? status.CreatedAtUtc,
                    expiresAtUtc = status.ExpiresAtUtc,
                    sentAtUtc = status.SentAtUtc,
                    failureCode = status.FailureCode
                });
            })
            .WithName("GetDeliveryStatus")
            .WithSummary("Delivery state by message id (capability URL, no PII).")
            .RequireRateLimiting(RateLimitPolicies.Register);

        // Provider receipt ingress. Providers (or their adapter) sign the raw
        // body; the endpoint is anonymous because providers cannot hold a
        // Morvariz session. Fail closed when no shared secret is configured.
        group.MapPost("/webhooks/{provider}", async (
                string provider, HttpContext http, DeliveryWebhookService service,
                IOptions<DeliveryWebhookOptions> options, CancellationToken ct) =>
            {
                if (provider.Length is 0 or > 32
                    || !provider.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'))
                    return Fail(DomainErrors.Validation("Unknown webhook provider."), http);

                if (http.Request.ContentLength is long length
                    && length > options.Value.MaxBodyBytes)
                    return Fail(DomainErrors.Validation("Webhook body is too large."), http);

                string body;
                using (var buffer = new MemoryStream())
                {
                    var chunk = new byte[8192];
                    int read;
                    while ((read = await http.Request.Body.ReadAsync(
                        chunk.AsMemory(0, chunk.Length), ct)) > 0)
                    {
                        if (buffer.Length + read > options.Value.MaxBodyBytes)
                            return Fail(DomainErrors.Validation("Webhook body is too large."), http);
                        buffer.Write(chunk, 0, read);
                    }
                    body = Encoding.UTF8.GetString(buffer.ToArray());
                }

                var outcome = await service.HandleAsync(
                    provider, body,
                    http.Request.Headers[DeliveryWebhookHeaders.Timestamp].FirstOrDefault(),
                    http.Request.Headers[DeliveryWebhookHeaders.Signature].FirstOrDefault(),
                    ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                var ack = outcome.Value;
                if (ack.Duplicate)
                    return Results.Ok(new { messageId = ack.MessageId, duplicate = true });
                return Results.Accepted(
                    $"/api/v1/deliveries/{ack.MessageId:N}",
                    new { messageId = ack.MessageId, duplicate = false });
            })
            .WithName("ReceiveDeliveryWebhook")
            .WithSummary("Provider receipt (HMAC-authenticated, idempotent).")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.DeliveryWebhook);

        // ------------------------------------------------- platform operator
        var platform = app.MapGroup("/api/v1/platform/deliveries")
            .WithTags("Delivery Platform")
            .RequireAuthorization("perm:platform.admin");

        platform.MapGet("", async (
                string? state, string? channel, Guid? tenantId, int? limit,
                DeliveryAdminService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                if (!TryState(state, out var parsedState))
                    return Fail(DomainErrors.Validation($"Unknown delivery state '{state}'."), http);
                if (!TryChannel(channel, out var parsedChannel))
                    return Fail(DomainErrors.Validation($"Unknown delivery channel '{channel}'."), http);
                var outcome = await service.ListAsync(ctx, new DeliveryAdminFilter(
                    parsedState, parsedChannel, tenantId, limit ?? 50), ct);
                return outcome.IsSuccess
                    ? Results.Ok(outcome.Value.Select(Row))
                    : Fail(outcome.Error, http);
            })
            .WithName("ListPlatformDeliveries")
            .WithSummary("Operator view of delivery state (no recipient addresses).");

        platform.MapGet("/summary", async (
                Guid? tenantId, DeliveryAdminService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SummaryAsync(ctx, tenantId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetPlatformDeliverySummary")
            .WithSummary("Queue/DLQ/receipt/suppression counters for operators.");

        platform.MapPost("/{messageId:guid}/cancel", async (
                Guid messageId, CancelDeliveryRequest? dto, DeliveryAdminService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var reason = dto?.Reason;
                if (reason is { Length: > 200 })
                    return Fail(DomainErrors.Validation("Reason must be 200 characters or fewer."), http);
                var outcome = await service.CancelAsync(ctx, messageId, reason, ct);
                return outcome.IsSuccess
                    ? Results.Ok(new
                    {
                        messageId = outcome.Value.MessageId,
                        state = outcome.Value.State.ToString().ToLowerInvariant()
                    })
                    : Fail(outcome.Error, http);
            })
            .WithName("CancelPlatformDelivery")
            .WithSummary("Cancel a still-queued delivery; never sends after this.");

        platform.MapDelete("/suppressions/{channel}/{recipientHash}", async (
                string channel, string recipientHash, string? reason,
                DeliveryAdminService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                if (!TryChannel(channel, out var parsedChannel) || parsedChannel is null)
                    return Fail(DomainErrors.Validation($"Unknown delivery channel '{channel}'."), http);
                if (recipientHash.Length is 0 or > 64)
                    return Fail(DomainErrors.Validation("Invalid recipient hash."), http);
                var outcome = await service.RemoveSuppressionAsync(
                    ctx, parsedChannel.Value, recipientHash, reason, ct);
                return outcome.IsSuccess ? Results.NoContent() : Fail(outcome.Error, http);
            })
            .WithName("RemovePlatformDeliverySuppression")
            .WithSummary("Remove a bounce/complaint suppression after review (audited).");

        return app;
    }

    private static object Row(DeliveryAdminRow row) => new
    {
        messageId = row.MessageId,
        tenantId = row.TenantId,
        channel = row.Channel.ToString().ToLowerInvariant(),
        template = row.TemplateKey,
        state = row.State.ToString().ToLowerInvariant(),
        attempts = row.Attempts,
        priority = row.Priority,
        provider = row.Provider,
        providerMessageId = row.ProviderMessageId,
        failureCode = row.FailureCode,
        createdAtUtc = row.CreatedAtUtc,
        updatedAtUtc = row.UpdatedAtUtc,
        expiresAtUtc = row.ExpiresAtUtc,
        sentAtUtc = row.SentAtUtc
    };

    private static bool TryState(string? value, out DeliveryState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (!Enum.TryParse<DeliveryState>(value, ignoreCase: true, out var parsed)
            || !Enum.IsDefined(parsed)) return false;
        state = parsed;
        return true;
    }

    private static bool TryChannel(string? value, out DeliveryChannel? channel)
    {
        channel = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (!Enum.TryParse<DeliveryChannel>(value, ignoreCase: true, out var parsed)
            || !Enum.IsDefined(parsed)) return false;
        channel = parsed;
        return true;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}

public sealed record CancelDeliveryRequest(string? Reason = null);
