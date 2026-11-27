// Feature 46: live webhook dispatch over a shared, pooled HttpClient.
// Test-only subscriptions never reach this transport (simulated fast path).
// Redaction: only the failure category + truncated reason are recorded;
// response bodies are never stored.

using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text;
using DentalLab.Application.Integration;
using DentalLab.Application.Integration.Ports;
using DentalLab.Domain.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DentalLab.Infrastructure.Integration.Dispatch;

public sealed class HttpWebhookDispatcher(
    IWebhookSigner signer,
    IClock clock,
    IOptions<PartnerWebhookOptions> options,
    ILogger<HttpWebhookDispatcher> logger) : IWebhookDispatcher
{
    // One shared, pooled client (no factory dependency): DNS refreshes via the
    // pooled-connection lifetime; per-delivery timeouts are enforced per call.
    private static readonly SocketsHttpHandler Handler = new()
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        MaxConnectionsPerServer = 20
    };
    private static readonly HttpClient Client = new(Handler, disposeHandler: false);

    public async Task<WebhookDispatchResult> DispatchAsync(
        WebhookDispatchRequest request, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var opts = options.Value;
        if (request.PayloadJson is not null
            && Encoding.UTF8.GetByteCount(request.PayloadJson) > opts.MaxPayloadBytes)
            return new(false, null, WebhookFailureCategories.InvalidResponse,
                $"Payload exceeds the {opts.MaxPayloadBytes}-byte cap.", sw.ElapsedMilliseconds);

        var client = Client;
        using var message = new HttpRequestMessage(HttpMethod.Post, request.CallbackUrl);
        message.Content = new StringContent(request.PayloadJson ?? "{}", Encoding.UTF8, "application/json");
        // Fresh timestamp per attempt: retries hours later must still pass the
        // partner's tolerance window; idempotency stays keyed on the event id.
        var timestamp = clock.UtcNow.ToUnixTimeSeconds().ToString();
        var signature = signer.Sign(request.SigningSecret, timestamp, request.EventId, request.PayloadJson ?? "{}");
        message.Headers.TryAddWithoutValidation(WebhookSigner.SignatureHeader, signature);
        message.Headers.TryAddWithoutValidation(WebhookSigner.TimestampHeader, timestamp);
        message.Headers.TryAddWithoutValidation(WebhookSigner.EventIdHeader, request.EventId);
        message.Headers.TryAddWithoutValidation(WebhookSigner.SecretVersionHeader, request.SecretVersion.ToString());
        message.Headers.TryAddWithoutValidation(WebhookSigner.SchemaVersionHeader, request.SchemaVersion);
        message.Headers.TryAddWithoutValidation("X-DentalLab-Delivery", request.SubscriptionId.ToString("N"));
        // Stable idempotency key per DELIVERY (not per attempt): every retry
        // of the same business event reuses it, so an idempotent consumer
        // applies the business effect exactly once. The timestamp/signature
        // above stay fresh per attempt so retries still pass the partner's
        // skew window; see docs/engineering/webhook-delivery.md.
        message.Headers.TryAddWithoutValidation("Idempotency-Key", IdempotencyKeyFor(request));
        message.Headers.TryAddWithoutValidation("User-Agent", "DentalLabOS-webhooks/1.0");

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(opts.HttpTimeoutSeconds, 1, 60)));
            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            sw.Stop();
            var status = (int)response.StatusCode;
            if (status is >= 200 and < 300)
                return new(true, status, null, null, sw.ElapsedMilliseconds);
            if (status is 408 or 429 || status >= 500)
                return new(false, status, Categorize(status), $"HTTP {status} from partner endpoint.", sw.ElapsedMilliseconds);
            return new(false, status, WebhookFailureCategories.Http4xx, $"HTTP {status} from partner endpoint.", sw.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            sw.Stop();
            return new(false, null, WebhookFailureCategories.Timeout, "Partner endpoint timed out.", sw.ElapsedMilliseconds);
        }
        catch (HttpRequestException ex)
        {
            sw.Stop();
            return new(false, null, ClassifyTransport(ex), Truncate(ex.Message), sw.ElapsedMilliseconds);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            sw.Stop();
            logger.LogWarning(ex, "Unexpected webhook dispatch failure for subscription {SubscriptionId}.", request.SubscriptionId);
            return new(false, null, WebhookFailureCategories.InvalidResponse, Truncate(ex.Message), sw.ElapsedMilliseconds);
        }
    }

    /// <summary>Stable deduplication identity for one business event on one
    /// subscription. Retries reuse it; secret rotation and fresh timestamps
    /// do not change it.</summary>
    public static string IdempotencyKeyFor(WebhookDispatchRequest request) =>
        $"{request.SubscriptionId:N}:{request.EventId.Trim()}";

    internal static string Categorize(int status) => status switch
    {
        408 => WebhookFailureCategories.Timeout,
        429 => WebhookFailureCategories.Http429,
        >= 500 => WebhookFailureCategories.Http5xx,
        _ => WebhookFailureCategories.Http4xx
    };

    private static string ClassifyTransport(HttpRequestException ex)
    {
        var socket = ex.InnerException as System.Net.Sockets.SocketException;
        if (socket is not null) return socket.SocketErrorCode switch
        {
            System.Net.Sockets.SocketError.HostNotFound or System.Net.Sockets.SocketError.TryAgain
                => WebhookFailureCategories.Dns,
            System.Net.Sockets.SocketError.ConnectionRefused => WebhookFailureCategories.ConnectionRefused,
            System.Net.Sockets.SocketError.TimedOut => WebhookFailureCategories.Timeout,
            _ => WebhookFailureCategories.ConnectionRefused
        };
        var msg = ex.Message ?? string.Empty;
        if (msg.Contains("SSL", StringComparison.OrdinalIgnoreCase)
            || msg.Contains("TLS", StringComparison.OrdinalIgnoreCase)
            || msg.Contains("certificate", StringComparison.OrdinalIgnoreCase)
            || msg.Contains("authentication", StringComparison.OrdinalIgnoreCase))
            return WebhookFailureCategories.Tls;
        return WebhookFailureCategories.ConnectionRefused;
    }

    private static string Truncate(string message)
    {
        message ??= string.Empty;
        var oneLine = message.Replace('\r', ' ').Replace('\n', ' ');
        return oneLine.Length > 200 ? oneLine[..200] : oneLine;
    }
}
