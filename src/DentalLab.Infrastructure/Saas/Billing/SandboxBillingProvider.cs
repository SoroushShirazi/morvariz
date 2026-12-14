// Feature 45: deterministic sandbox billing adapter. It exists so the whole
// billing lifecycle (checkout intent → signed webhook → activation/payment)
// can be exercised without a payment network. It never charges money and is
// never a substitute for a live provider adapter.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DentalLab.Application.Saas;
using DentalLab.Application.Saas.Ports;
using DentalLab.Domain.Common;
using Microsoft.Extensions.Options;

namespace DentalLab.Infrastructure.Saas.Billing;

public sealed class SandboxBillingProvider(IOptions<SaasBillingOptions> options)
    : IBillingProvider, ISandboxBillingTransport
{
    public const string ProviderKey = "sandbox";
    private readonly SaasBillingOptions _options = options.Value;

    public string Key => ProviderKey;

    public Task<Result<BillingCheckoutSession>> CreateCheckoutAsync(
        BillingCheckoutRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.WebhookSecret))
            return Task.FromResult(Result<BillingCheckoutSession>.Fail(
                Errors.DependencyUnavailable("billing provider (webhook secret is not configured)")));
        var session = $"sbx_{request.CheckoutId:N}";
        return Task.FromResult(Result<BillingCheckoutSession>.Ok(
            new BillingCheckoutSession(session, null, Simulated: true)));
    }

    public Task<Result<BillingWebhookEvent>> VerifyAndParseAsync(
        string rawBody, string? signature, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.WebhookSecret))
            return Task.FromResult(Result<BillingWebhookEvent>.Fail(
                Errors.DependencyUnavailable("billing provider (webhook secret is not configured)")));
        if (string.IsNullOrWhiteSpace(signature))
            return Task.FromResult(Result<BillingWebhookEvent>.Fail(
                Errors.Validation("Missing webhook signature.")));
        var expected = Sign(rawBody);
        var given = signature.Trim().ToLowerInvariant();
        var a = Encoding.ASCII.GetBytes(expected);
        var b = Encoding.ASCII.GetBytes(given);
        if (a.Length != b.Length || !CryptographicOperations.FixedTimeEquals(a, b))
            return Task.FromResult(Result<BillingWebhookEvent>.Fail(
                Errors.Validation("Invalid webhook signature.")));

        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            var root = doc.RootElement;
            var id = root.GetProperty("id").GetString();
            var type = root.GetProperty("type").GetString();
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(type))
                return Task.FromResult(Result<BillingWebhookEvent>.Fail(
                    Errors.Validation("Webhook event is missing id/type.")));
            // Replay window: sandbox events carry unix `created`; reject stale
            // or far-future events (default 300s, same as delivery webhooks).
            if (root.TryGetProperty("created", out var createdProp)
                && createdProp.TryGetInt64(out var createdUnix))
            {
                var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                if (Math.Abs(nowUnix - createdUnix) > 300)
                    return Task.FromResult(Result<BillingWebhookEvent>.Fail(
                        Errors.Validation("Webhook event is outside the accepted time window.")));
            }
            var data = root.TryGetProperty("data", out var d) ? d.GetRawText() : "{}";
            return Task.FromResult(Result<BillingWebhookEvent>.Ok(
                new BillingWebhookEvent(id, type, data)));
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return Task.FromResult(Result<BillingWebhookEvent>.Fail(
                Errors.Validation("Malformed webhook payload.")));
        }
    }

    public string Sign(string rawBody)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_options.WebhookSecret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(rawBody))).ToLowerInvariant();
    }

    public string BuildEvent(string eventType, string dataJson, string? eventId = null)
    {
        var id = string.IsNullOrWhiteSpace(eventId) ? $"evt_{Guid.NewGuid():N}" : eventId;
        return JsonSerializer.Serialize(new
        {
            id,
            type = eventType,
            created = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            data = JsonDocument.Parse(dataJson).RootElement
        });
    }
}
