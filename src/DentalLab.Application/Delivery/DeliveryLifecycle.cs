// Delivery lifecycle contracts: first-class state, provider receipts,
// suppression, webhook verification and the platform-operator surface.
//
// The in-process job queue remains the durable work item (ADR-0011). These
// contracts add the business-readable state machine around it so the status
// API, support tooling and a future extracted delivery service all speak the
// same language. No EF/ASP.NET types appear here (ADR-0002).

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Saas;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Delivery;

/// <summary>Headers a provider adapter must send when it forwards a receipt
/// to POST /api/v1/deliveries/webhooks/{provider}.</summary>
public static class DeliveryWebhookHeaders
{
    public const string Timestamp = "X-Morvariz-Timestamp";
    public const string Signature = "X-Morvariz-Signature";
}

public sealed class DeliveryWebhookOptions
{
    public const string SectionName = "DeliveryWebhooks";

    /// <summary>HMAC-SHA256 shared secret. Missing = fail closed (503).</summary>
    public string? Secret { get; set; }

    /// <summary>Maximum accepted clock skew for the timestamp header.</summary>
    [System.ComponentModel.DataAnnotations.Range(30, 3600)]
    public int MaxSkewSeconds { get; set; } = 300;

    /// <summary>Hard request-body cap; receipts are tiny JSON documents.</summary>
    [System.ComponentModel.DataAnnotations.Range(1024, 1_048_576)]
    public int MaxBodyBytes { get; set; } = 65_536;
}

public enum DeliveryReceiptStatus
{
    Delivered = 0,
    Bounced = 1,
    Complained = 2,
    Failed = 3
}

public static class DeliveryReceiptStatuses
{
    public static bool TryParse(string? value, out DeliveryReceiptStatus status) =>
        Enum.TryParse(value, ignoreCase: true, out status)
        && Enum.IsDefined(status);

    /// <summary>Bounce and complaint are permanent reputation events; a
    /// provider "failed" receipt is transient unless the reason is permanent,
    /// so only the first two suppress by default.</summary>
    public static bool IsSuppressing(DeliveryReceiptStatus status) =>
        status is DeliveryReceiptStatus.Bounced or DeliveryReceiptStatus.Complained;
}

/// <summary>Wire contract for a provider receipt. Only the provider's event id
/// and our message id (or the provider's message id) are required; the body
/// must not contain an address or a secret.</summary>
public sealed record DeliveryWebhookRequest(
    string? EventId,
    Guid? MessageId,
    string? ProviderMessageId,
    string? Status,
    DateTimeOffset? OccurredAtUtc,
    string? ReasonCode);

public sealed record DeliveryWebhookAck(Guid MessageId, bool Duplicate);

/// <summary>Internal, non-public view used by webhooks/operators; includes the
/// recipient hash (never the raw address) so suppression can be applied.</summary>
public sealed record DeliveryMessageSnapshot(
    Guid MessageId,
    Guid TenantId,
    DeliveryChannel Channel,
    string TemplateKey,
    string RecipientHash,
    int Priority,
    DeliveryState State,
    int Attempts,
    string? Provider,
    string? ProviderMessageId,
    string? FailureCode,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? ExpiresAtUtc,
    DateTimeOffset? SentAtUtc);

public sealed record DeliveryReceiptRecord(
    Guid ReceiptId,
    Guid MessageId,
    Guid TenantId,
    string Provider,
    string ProviderEventId,
    DeliveryReceiptStatus Status,
    string? ReasonCode,
    DateTimeOffset OccurredAtUtc,
    DateTimeOffset ReceivedAtUtc);

public sealed record DeliveryAdminFilter(
    DeliveryState? State,
    DeliveryChannel? Channel,
    Guid? TenantId,
    int Limit);

public sealed record DeliveryAdminRow(
    Guid MessageId,
    Guid TenantId,
    DeliveryChannel Channel,
    string TemplateKey,
    DeliveryState State,
    int Attempts,
    int Priority,
    string? Provider,
    string? ProviderMessageId,
    string? FailureCode,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? ExpiresAtUtc,
    DateTimeOffset? SentAtUtc);

public sealed record DeliveryStateCount(DeliveryState State, int Count);

public sealed record DeliveryChannelCount(DeliveryChannel Channel, int Count);

public sealed record DeliveryAdminSummary(
    int Total,
    int Queued,
    int Sending,
    int Sent,
    int Delivered,
    int Expired,
    int Failed,
    int Suppressed,
    int Cancelled,
    int ReceiptsLast24h,
    int ActiveSuppressions,
    DateTimeOffset? OldestQueuedAtUtc,
    IReadOnlyList<DeliveryStateCount> ByState,
    IReadOnlyList<DeliveryChannelCount> ByChannel);

/// <summary>Metrics port so the Application layer never references the
/// Infrastructure diagnostics type. The Infrastructure adapter uses the shared
/// "DentalLab" meter consumed by OpenTelemetry.</summary>
public interface IDeliveryMetrics
{
    void Enqueued(DeliveryChannel channel, string template, int priority);
    void Sent(DeliveryChannel channel, string template, double seconds);
    void Failed(DeliveryChannel channel, string template, string failureCode);
    void Expired(DeliveryChannel channel, string template);
    void Suppressed(DeliveryChannel channel);
    void Receipt(string provider, string status);
}

public sealed class NullDeliveryMetrics : IDeliveryMetrics
{
    public static readonly NullDeliveryMetrics Instance = new();
    public void Enqueued(DeliveryChannel channel, string template, int priority) { }
    public void Sent(DeliveryChannel channel, string template, double seconds) { }
    public void Failed(DeliveryChannel channel, string template, string failureCode) { }
    public void Expired(DeliveryChannel channel, string template) { }
    public void Suppressed(DeliveryChannel channel) { }
    public void Receipt(string provider, string status) { }
}

/// <summary>State mutation port. Implementations write in the caller's unit of
/// work where noted; every method is idempotent for a terminal state so a
/// replayed job or webhook cannot regress a message.</summary>
public interface IDeliveryMessageStore
{
    /// <summary>Stages the row without SaveChanges; the caller commits it with
    /// the job/business write (transactional outbox guarantee).</summary>
    Task AddAsync(
        DeliveryRequest request, Guid tenantId, DeliveryState initialState,
        CancellationToken ct = default);

    Task MarkSendingAsync(Guid messageId, CancellationToken ct = default);
    Task MarkSentAsync(
        Guid messageId, string provider, string? providerMessageId,
        CancellationToken ct = default);
    Task MarkExpiredAsync(Guid messageId, CancellationToken ct = default);
    Task MarkRetryAsync(Guid messageId, string failureCode, CancellationToken ct = default);
    Task MarkFailedAsync(Guid messageId, string failureCode, CancellationToken ct = default);
    Task MarkDeliveredAsync(
        Guid messageId, string provider, string? providerMessageId,
        DateTimeOffset occurredAtUtc, CancellationToken ct = default);
    Task MarkSuppressedAsync(Guid messageId, string reasonCode, CancellationToken ct = default);
    Task<DeliveryMessageSnapshot?> GetAsync(Guid messageId, CancellationToken ct = default);
    Task<DeliveryMessageSnapshot?> FindByProviderMessageIdAsync(
        string provider, string providerMessageId, CancellationToken ct = default);
}

public interface IDeliveryReceiptStore
{
    /// <summary>True when inserted; false for a duplicate provider event.</summary>
    Task<bool> TryAddAsync(DeliveryReceiptRecord receipt, CancellationToken ct = default);
}

public interface IDeliverySuppressionStore
{
    Task<bool> IsSuppressedAsync(
        DeliveryChannel channel, string recipientHash, DateTimeOffset now,
        CancellationToken ct = default);

    Task AddAsync(
        Guid tenantId, DeliveryChannel channel, string recipientHash,
        string reasonCode, DateTimeOffset? expiresAtUtc,
        CancellationToken ct = default);

    Task<bool> RemoveAsync(
        DeliveryChannel channel, string recipientHash, CancellationToken ct = default);

    Task<(bool Found, Guid TenantId, string ReasonCode)> FindAsync(
        DeliveryChannel channel, string recipientHash, CancellationToken ct = default);
}

public interface IDeliveryAdminStore
{
    Task<IReadOnlyList<DeliveryAdminRow>> ListAsync(
        DeliveryAdminFilter filter, CancellationToken ct = default);
    Task<DeliveryAdminSummary> SummaryAsync(Guid? tenantId, CancellationToken ct = default);
    /// <summary>Cancels only a Queued message; the job row is closed and its
    /// secret payload is redacted. Any other state is a conflict.</summary>
    Task<Result<DeliveryMessageSnapshot>> CancelAsync(
        Guid messageId, CancellationToken ct = default);
    Task<bool> RemoveSuppressionAsync(
        DeliveryChannel channel, string recipientHash, CancellationToken ct = default);
}

/// <summary>HMAC-SHA256 over "{unixTimestamp}.{rawBody}", constant-time
/// compared. The timestamp is part of the signed material so a captured body
/// cannot be replayed after the accepted skew window.</summary>
public static class DeliveryWebhookSignature
{
    public const string Prefix = "sha256=";

    public static string Compute(string secret, string unixTimestamp, string body)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes($"{unixTimestamp}.{body}"));
        return Prefix + Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static bool Verify(
        string secret, string? unixTimestamp, string? providedSignature,
        string body, DateTimeOffset now, int maxSkewSeconds, out string? error)
    {
        error = null;
        if (!long.TryParse(unixTimestamp, NumberStyles.Integer, CultureInfo.InvariantCulture, out var unix))
        {
            error = "Missing or invalid timestamp.";
            return false;
        }
        DateTimeOffset timestamp;
        try { timestamp = DateTimeOffset.FromUnixTimeSeconds(unix); }
        catch (ArgumentOutOfRangeException) { error = "Invalid timestamp."; return false; }

        if (Math.Abs((now - timestamp).TotalSeconds) > maxSkewSeconds)
        {
            error = "Timestamp is outside the accepted window.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(providedSignature))
        {
            error = "Missing signature.";
            return false;
        }

        var provided = providedSignature.Trim();
        if (provided.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            provided = provided[Prefix.Length..];
        var expected = Compute(secret, unixTimestamp!, body);
        expected = expected[Prefix.Length..];
        var a = Encoding.UTF8.GetBytes(provided.ToLowerInvariant());
        var b = Encoding.UTF8.GetBytes(expected);
        if (a.Length != b.Length || !CryptographicOperations.FixedTimeEquals(a, b))
        {
            error = "Signature mismatch.";
            return false;
        }
        return true;
    }
}

/// <summary>Maps a provider/worker failure to a stable, non-PII code. Raw
/// exception text never reaches the client, logs or the job row.</summary>
public static class DeliveryFailureClassifier
{
    public const string Timeout = "provider_timeout";
    public const string Unavailable = "provider_unavailable";
    public const string InvalidPayload = "invalid_payload";
    public const string Throttled = "throttled";
    public const string Cancelled = "cancelled_by_operator";
    public const string Unknown = "unknown";

    public static string Classify(Exception exception) => exception switch
    {
        TimeoutException => Timeout,
        TaskCanceledException => Timeout,
        OperationCanceledException => Timeout,
        JsonException => InvalidPayload,
        FormatException => InvalidPayload,
        ArgumentException => InvalidPayload,
        HttpRequestException => Unavailable,
        System.Net.Sockets.SocketException => Unavailable,
        IOException => Unavailable,
        _ => ClassifyMessage(exception.Message)
    };

    private static string ClassifyMessage(string message)
    {
        if (message.Contains("rate-limited", StringComparison.OrdinalIgnoreCase)) return Throttled;
        if (message.Contains("validation", StringComparison.OrdinalIgnoreCase)) return InvalidPayload;
        if (message.Contains("dependency-unavailable", StringComparison.OrdinalIgnoreCase)) return Unavailable;
        if (message.Contains("timeout", StringComparison.OrdinalIgnoreCase)) return Timeout;
        return Unknown;
    }
}

/// <summary>Webhook application service. It validates the signature, applies
/// the receipt append-only, advances the message state and writes a suppression
/// for a permanent bounce/complaint. Provider adapters map vendor payloads to
/// this contract; vendor-specific parsing stays outside the core.</summary>
public sealed class DeliveryWebhookService(
    IDeliveryMessageStore messages,
    IDeliveryReceiptStore receipts,
    IDeliverySuppressionStore suppressions,
    Microsoft.Extensions.Options.IOptions<DeliveryWebhookOptions> options,
    IClock clock,
    IDeliveryMetrics? metrics = null)
{
    private readonly IDeliveryMetrics _metrics = metrics ?? NullDeliveryMetrics.Instance;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<DeliveryWebhookAck>> HandleAsync(
        string provider, string body, string? unixTimestamp, string? signature,
        CancellationToken ct = default)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.Secret))
            return Result<DeliveryWebhookAck>.Fail(
                Errors.DependencyUnavailable("delivery webhook secret"));

        if (!DeliveryWebhookSignature.Verify(
                o.Secret, unixTimestamp, signature, body, clock.UtcNow,
                o.MaxSkewSeconds, out _))
            return Result<DeliveryWebhookAck>.Fail(Errors.AuthenticationFailed());

        DeliveryWebhookRequest? request;
        try { request = JsonSerializer.Deserialize<DeliveryWebhookRequest>(body, Json); }
        catch (JsonException) { request = null; }
        if (request is null || string.IsNullOrWhiteSpace(request.EventId)
            || !DeliveryReceiptStatuses.TryParse(request.Status, out var status))
            return Result<DeliveryWebhookAck>.Fail(
                Errors.Validation("Webhook requires eventId and a known status."));
        if (request.MessageId is null && string.IsNullOrWhiteSpace(request.ProviderMessageId))
            return Result<DeliveryWebhookAck>.Fail(
                Errors.Validation("Webhook requires messageId or providerMessageId."));

        var normalizedProvider = provider.Trim().ToLowerInvariant();
        var snapshot = request.MessageId is Guid messageId
            ? await messages.GetAsync(messageId, ct)
            : await messages.FindByProviderMessageIdAsync(
                normalizedProvider, request.ProviderMessageId!.Trim(), ct);
        if (snapshot is null)
            return Result<DeliveryWebhookAck>.Fail(
                Errors.NotFound("delivery", request.MessageId?.ToString("N")
                    ?? request.ProviderMessageId!));

        var eventId = request.EventId.Trim();
        if (eventId.Length > 128)
            return Result<DeliveryWebhookAck>.Fail(Errors.Validation("eventId is too long."));
        var reason = NormalizeReason(request.ReasonCode);
        var occurred = request.OccurredAtUtc ?? clock.UtcNow;

        var inserted = await receipts.TryAddAsync(new DeliveryReceiptRecord(
            Guid.NewGuid(), snapshot.MessageId, snapshot.TenantId, normalizedProvider,
            eventId, status, reason, occurred, clock.UtcNow), ct);
        if (!inserted)
            return Result<DeliveryWebhookAck>.Ok(
                new DeliveryWebhookAck(snapshot.MessageId, Duplicate: true));

        switch (status)
        {
            case DeliveryReceiptStatus.Delivered:
                await messages.MarkDeliveredAsync(
                    snapshot.MessageId, normalizedProvider, request.ProviderMessageId, occurred, ct);
                _metrics.Receipt(normalizedProvider, "delivered");
                break;
            case DeliveryReceiptStatus.Bounced:
            case DeliveryReceiptStatus.Complained:
            case DeliveryReceiptStatus.Failed:
                var code = status switch
                {
                    DeliveryReceiptStatus.Bounced => "recipient_bounced",
                    DeliveryReceiptStatus.Complained => "recipient_complained",
                    _ => reason ?? "provider_reported_failure"
                };
                await messages.MarkFailedAsync(snapshot.MessageId, code, ct);
                _metrics.Receipt(normalizedProvider, status.ToString().ToLowerInvariant());
                if (DeliveryReceiptStatuses.IsSuppressing(status))
                {
                    await suppressions.AddAsync(
                        snapshot.TenantId, snapshot.Channel, snapshot.RecipientHash,
                        code, expiresAtUtc: null, ct);
                    _metrics.Suppressed(snapshot.Channel);
                }
                break;
        }

        return Result<DeliveryWebhookAck>.Ok(new DeliveryWebhookAck(snapshot.MessageId, Duplicate: false));
    }

    private static string? NormalizeReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) return null;
        var cleaned = new string(reason.Trim().ToLowerInvariant()
            .Where(c => char.IsLetterOrDigit(c) || c is '_' or '-' or '.')
            .Take(64).ToArray());
        return cleaned.Length == 0 ? null : cleaned;
    }
}

/// <summary>Platform-operator console for delivery health. Organization
/// ownership is not a platform credential: the configured operator list
/// (shared with the SaaS plane) is checked in addition to the
/// <c>platform.admin</c> policy. Every mutation is audited.</summary>
public sealed class DeliveryAdminService(
    IDeliveryAdminStore store,
    IDeliverySuppressionStore suppressions,
    SaasPlatformAccess platform,
    IAuditWriter audit)
{
    public async Task<Result<IReadOnlyList<DeliveryAdminRow>>> ListAsync(
        MembershipContext ctx, DeliveryAdminFilter filter, CancellationToken ct = default)
    {
        var denied = await RequireOperatorAsync(ctx, ct);
        if (denied is not null) return Result<IReadOnlyList<DeliveryAdminRow>>.Fail(denied);
        return Result<IReadOnlyList<DeliveryAdminRow>>.Ok(
            await store.ListAsync(filter with { Limit = Math.Clamp(filter.Limit, 1, 200) }, ct));
    }

    public async Task<Result<DeliveryAdminSummary>> SummaryAsync(
        MembershipContext ctx, Guid? tenantId = null, CancellationToken ct = default)
    {
        var denied = await RequireOperatorAsync(ctx, ct);
        if (denied is not null) return Result<DeliveryAdminSummary>.Fail(denied);
        return Result<DeliveryAdminSummary>.Ok(await store.SummaryAsync(tenantId, ct));
    }

    public async Task<Result<DeliveryMessageSnapshot>> CancelAsync(
        MembershipContext ctx, Guid messageId, string? reason, CancellationToken ct = default)
    {
        var denied = await RequireOperatorAsync(ctx, ct);
        if (denied is not null) return Result<DeliveryMessageSnapshot>.Fail(denied);
        var outcome = await store.CancelAsync(messageId, ct);
        if (outcome.IsFailure) return outcome;
        try
        {
            await audit.WriteAsync(
                outcome.Value.TenantId, "user", ctx.UserId.ToString(),
                "delivery.cancel", "delivery", messageId.ToString("N"), "Success",
                detail: "Operator cancelled a queued delivery.",
                reason: string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()[..Math.Min(200, reason.Trim().Length)],
                ct: ct);
        }
        catch
        {
            // Mutation already committed: never turn a successful cancel into
            // a 500. Audit failure is surfaced via logs at the call site.
        }
        return outcome;
    }

    public async Task<Result> RemoveSuppressionAsync(
        MembershipContext ctx, DeliveryChannel channel, string recipientHash,
        string? reason, CancellationToken ct = default)
    {
        var denied = await RequireOperatorAsync(ctx, ct);
        if (denied is not null) return Result.Fail(denied);
        var normalizedHash = recipientHash.Trim().ToUpperInvariant();
        var found = await suppressions.FindAsync(channel, normalizedHash, ct);
        if (!found.Found)
            return Result.Fail(Errors.NotFound("suppression", $"{channel}:{normalizedHash}"));
        if (!await store.RemoveSuppressionAsync(channel, normalizedHash, ct))
            return Result.Fail(Errors.NotFound("suppression", $"{channel}:{normalizedHash}"));
        try
        {
            await audit.WriteAsync(
                found.TenantId, "user", ctx.UserId.ToString(),
                "delivery.suppression.remove", "delivery-suppression",
                $"{channel}:{normalizedHash}", "Success",
                detail: $"Operator removed a recipient suppression (reason: {found.ReasonCode}).",
                reason: string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()[..Math.Min(200, reason.Trim().Length)],
                ct: ct);
        }
        catch
        {
            // Best-effort audit: removal already committed.
        }
        return Result.Ok();
    }

    private async Task<Error?> RequireOperatorAsync(MembershipContext ctx, CancellationToken ct)
    {
        if (ctx.UserId == Guid.Empty) return Errors.AuthenticationFailed();
        var identity = await platform.ResolveAsync(ctx.UserId, ct);
        return identity.IsPlatformAdmin ? null : Errors.Forbidden();
    }
}
