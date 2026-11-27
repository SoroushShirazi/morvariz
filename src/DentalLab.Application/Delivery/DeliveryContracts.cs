// Delivery broker contracts (Application-owned; no Infrastructure/EF references).
// The broker decouples "the intent to send" from actual provider I/O:
// - Services enqueue a DeliveryRequest inside the SAME unit of work as the
//   business write (challenge row, invitation row, security token). One
//   SaveChanges commits both: a crash can never leave "account created but
//   email lost" or "code sent but challenge missing".
// - JobRunner (existing durable queue: retry with backoff, dead-letter,
//   idempotent enqueue, RowVersion claim) executes DeliveryJobHandlers, which
//   resolve the provider adapters at execution time.
// - Secrets (OTP codes, tokens) travel in the job payload and are REDACTED
//   from the row on terminal state (see IRedactPayloadOnCompletion), so they
//   exist in the database only while queued or sending.

using DentalLab.Application.Identity;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Delivery;

/// <summary>Transport channels. Each channel has its own provider seam,
/// rate limits and SLA; bulk traffic on one channel never blocks another.</summary>
public enum DeliveryChannel
{
    Email = 0,
    Sms = 1,
    InApp = 2
}

/// <summary>Queue priority. Higher drains first (JobRunner orders by priority
/// descending, then creation time). Operational platform jobs sit at Neutral;
/// bulk delivery must never jump ahead of interactive platform work.</summary>
public static class DeliveryPriority
{
    public const int Critical = 100;
    public const int Normal = 50;
    public const int Bulk = 10;
}

/// <summary>Stable template keys. Rendering stays in the provider adapters
/// (same bilingual bodies as today); the key travels so adapters, logs and
/// the status API agree on what was sent without storing PII.</summary>
public static class DeliveryTemplate
{
    public const string OtpSms = "otp-sms";
    public const string OtpEmail = "otp-email";
    public const string Invite = "invite";
    public const string PasswordReset = "password-reset";
    public const string EmailConfirm = "email-confirm";
    public const string InAppNotice = "inapp-notice";

    public static DeliveryChannel ChannelFor(string templateKey) => templateKey switch
    {
        OtpSms => DeliveryChannel.Sms,
        OtpEmail or Invite or PasswordReset or EmailConfirm => DeliveryChannel.Email,
        InAppNotice => DeliveryChannel.InApp,
        _ => throw new ArgumentOutOfRangeException(nameof(templateKey), $"Unknown delivery template '{templateKey}'.")
    };
}

/// <summary>One send intent. Recipient and PayloadJson (secrets) live only in
/// memory and in the queue row until redaction; the delivery log stores only
/// the recipient HASH, never the address or the secret.</summary>
public sealed record DeliveryRequest(
    Guid MessageId,
    DeliveryChannel Channel,
    int Priority,
    string TemplateKey,
    string Locale,
    string Recipient,
    string PayloadJson,
    DateTimeOffset? ExpiresAtUtc = null,
    DateTimeOffset? NotBeforeUtc = null);

/// <summary>Durable enqueue behind the existing IJobQueue. Idempotent per
/// (tenant, key): the same key returns the original job id and never
/// double-enqueues, so endpoint retries are safe.</summary>
public interface IDeliveryQueue
{
    Task<Result<Guid>> EnqueueAsync(
        DeliveryRequest request, Guid tenantId, string idempotencyKey,
        CancellationToken ct = default);
}

/// <summary>Request-time provider check. Preserves the fail-closed contract:
/// without a configured provider the endpoint answers 503 BEFORE any business
/// row is written, never a fake 200.</summary>
public interface IDeliveryGate
{
    bool CanDeliver(DeliveryChannel channel, out string? reason);

    /// <summary>Stable provider name for logs/metrics/state (never a secret):
    /// smtp, file, inapp (future: vendor key).</summary>
    string ProviderFor(DeliveryChannel channel);
}

/// <summary>Public capability read model. It answers "can this installation
/// deliver on this channel?" without naming hosts, credentials or vendor keys.</summary>
public sealed record DeliveryCapabilityView(bool Available, string? Reason);

public sealed record DeliveryCapabilitiesView(DeliveryCapabilityView Email, DeliveryCapabilityView Sms);

/// <summary>Single source for the capability endpoint and for callers that must
/// explain an unavailable dependency. Provider identity comes from the gate
/// (never raw configuration), so no host/secret can leak.</summary>
public static class DeliveryCapabilityPolicy
{
    public const string NotConfigured = "not-configured";
    public const string ProviderError = "provider-error";

    public static DeliveryCapabilitiesView Read(IDeliveryGate gate) =>
        new(ReadChannel(gate, DeliveryChannel.Email), ReadChannel(gate, DeliveryChannel.Sms));

    private static DeliveryCapabilityView ReadChannel(IDeliveryGate gate, DeliveryChannel channel)
    {
        if (gate.CanDeliver(channel, out _)) return new(true, null);

        // A selected provider that still fails the gate is incomplete, not absent.
        // "file" and "unavailable" are non-delivering placeholders, not providers.
        var provider = gate.ProviderFor(channel);
        var absent = string.IsNullOrWhiteSpace(provider)
            || string.Equals(provider, "unavailable", StringComparison.OrdinalIgnoreCase)
            || string.Equals(provider, "none", StringComparison.OrdinalIgnoreCase)
            || string.Equals(provider, "file", StringComparison.OrdinalIgnoreCase);
        return new(false, absent ? NotConfigured : ProviderError);
    }
}

/// <summary>Typed failures for delivery-dependent writes. The stable code is
/// one the client already maps; the detail is diagnostic only.</summary>
public static class DeliveryErrors
{
    public static Error EmailUnavailable() =>
        new("dependency-unavailable",
            "Email delivery is not configured on this installation. Configure an email provider, then retry.");
}

/// <summary>Cost/abuse guard enforced at enqueue time (SMS is billed per
/// message). Returns a rate-limited error the endpoint surfaces as 429.</summary>
public interface IDeliveryThrottle
{
    Task<Result> CheckAsync(
        DeliveryChannel channel, string recipientHash,
        CancellationToken ct = default);
}

/// <summary>Recipient privacy: logs, metrics and API responses carry this
/// hash, never the raw address. SHA-256 over "channel:normalized-recipient".</summary>
public static class DeliveryRecipient
{
    public static string Hash(DeliveryChannel channel, string normalizedRecipient)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(
            $"{channel}:{normalizedRecipient.Trim().ToLowerInvariant()}");
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
    }

    /// <summary>Canonical hash used by queue, handler, throttle and suppression
    /// checks. Email is normalized exactly once here (IdentityBinding), SMS
    /// via E.164 (IranianMobile) so +tag/format variants hash identically,
    /// InApp via dash-insensitive lower form so N vs D GUID formats agree.</summary>
    public static string HashNormalized(DeliveryChannel channel, string recipient)
    {
        string normalized;
        if (channel == DeliveryChannel.Email)
        {
            normalized = IdentityBinding.NormalizeEmail(recipient) ?? recipient;
        }
        else if (channel == DeliveryChannel.Sms)
        {
            normalized = DentalLab.Domain.Identity.IranianMobile.TryNormalize(recipient, out var canonical)
                ? canonical
                : recipient;
        }
        else
        {
            normalized = recipient.Replace("-", string.Empty, StringComparison.Ordinal);
        }
        return Hash(channel, normalized);
    }

    public static string MaskEmail(string email)
    {
        var at = email.IndexOf('@');
        return at <= 0 ? "***" : $"{email[0]}***@{email[(at + 1)..]}";
    }

    public static string MaskMobile(string mobileE164) =>
        mobileE164.Length <= 4 ? "***" : $"***{mobileE164[^4..]}";
}

/// <summary>In-app payload fields. The handler fans out to NotificationService,
/// whose DedupeKey makes redelivery idempotent (same key returns existing).</summary>
public sealed record InAppPayload(
    Guid OrgId,
    Guid RecipientUserId,
    string EventType,
    string Category,
    string? ResourceType,
    Guid? ResourceId,
    Guid? CaseId,
    Guid? ActorMembershipId,
    string DedupeKey);
