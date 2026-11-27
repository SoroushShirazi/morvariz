// Feature 46: webhook dispatch, attempt history and integration-activity ports.
// The application depends on these seams only; transport specifics stay in
// Infrastructure. Secrets never cross these contracts.

using DentalLab.Domain.Common;
using DentalLab.Domain.Integration;

namespace DentalLab.Application.Integration.Ports;

public interface IWebhookDeliveryAttemptStore
{
    Task<List<WebhookDeliveryAttempt>> ListForDeliveryAsync(Guid orgId, Guid deliveryId, int cap, CancellationToken ct = default);
    Task AddAsync(WebhookDeliveryAttempt row, CancellationToken ct = default);
}

public interface IIntegrationActivityStore
{
    Task<List<IntegrationActivity>> SearchAsync(
        Guid orgId, Guid? partnerId, string? kind, string? outcome,
        DateTimeOffset? fromUtc, DateTimeOffset? toUtc, int cap, CancellationToken ct = default);
    Task AddAsync(IntegrationActivity row, CancellationToken ct = default);
    /// <summary>Deletes rows older than the cutoff; returns the removed count.</summary>
    Task<int> PruneOlderThanAsync(DateTimeOffset cutoffUtc, int cap, CancellationToken ct = default);
}

/// <summary>Outbound webhook transport. Test-only subscriptions never reach an
/// implementation: they are marked simulated without network I/O.</summary>
public interface IWebhookDispatcher
{
    Task<WebhookDispatchResult> DispatchAsync(
        WebhookDispatchRequest request, CancellationToken ct = default);
}

public sealed record WebhookDispatchRequest(
    Guid OrgId,
    Guid SubscriptionId,
    string EventId,
    string EventType,
    string SchemaVersion,
    string ResourceRef,
    string PayloadJson,
    string CallbackUrl,
    string SigningSecret,
    int SecretVersion,
    DateTimeOffset OccurredAtUtc);

public sealed record WebhookDispatchResult(
    bool Delivered, int? HttpStatus, string? FailureCategory, string? Error, long DurationMs);

/// <summary>HMAC-SHA256 webhook signing. The canonical signed input is
/// <c>{timestamp}.{eventId}.{sha256(payload)}</c>; verification uses a
/// constant-time comparison and a bounded timestamp tolerance.</summary>
public interface IWebhookSigner
{
    string Sign(string secret, string timestamp, string eventId, string payloadJson);
    bool Verify(string secret, string timestamp, string eventId, string payloadJson,
        string signature, TimeSpan tolerance, DateTimeOffset now, out string? failure);
}

public sealed record WebhookSignedEnvelope(
    string Body, string EventId, string EventType, string Timestamp, int SecretVersion, string Signature);

public static class WebhookFailureCategories
{
    public const string Timeout = "timeout";
    public const string Dns = "dns";
    public const string Tls = "tls";
    public const string ConnectionRefused = "connection-refused";
    public const string Http5xx = "http-5xx";
    public const string Http429 = "http-429";
    public const string Http4xx = "http-4xx";
    public const string InvalidResponse = "invalid-response";
    public const string Simulated = "simulated";
    public const string Disabled = "disabled";

    public static bool IsRetryable(string category, int? httpStatus) => category switch
    {
        Timeout or Dns or Tls or ConnectionRefused => true,
        Http5xx => true,
        Http429 => true,
        // Terminal: client errors, oversized payloads, simulated successes and
        // disabled subscriptions never recover by retrying the same delivery.
        Http4xx or InvalidResponse or Simulated or Disabled => false,
        _ => httpStatus is >= 500
    };
}
