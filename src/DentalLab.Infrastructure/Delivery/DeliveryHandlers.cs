// Delivery job handlers: executed by the existing JobRunner (retry with
// backoff, dead-letter, RowVersion claim). Secrets in the payload are
// redacted on terminal state (IRedactPayloadOnCompletion); providers never
// log secrets (first layer); the delivery log stores only hashes (second
// layer); redaction is the third.

using System.Text.Json;
using DentalLab.Application.Delivery;
using DentalLab.Application.Identity;
using DentalLab.Application.Queue;
using DentalLab.Domain.Common;
using Microsoft.Extensions.Logging;
using DentalLab.Application.Delivery.Ports;

namespace DentalLab.Infrastructure.Delivery;

public abstract class DeliveryJobHandlerBase(
    IDeliveryDispatcher dispatcher,
    IDeliveryLogStore log,
    IDeliveryMessageStore messages,
    IDeliveryGate gate,
    IClock clock,
    ILogger logger,
    IDeliveryMetrics? metrics = null) : IJobHandler, IRedactPayloadOnCompletion
{
    private readonly IDeliveryMetrics _metrics = metrics ?? NullDeliveryMetrics.Instance;

    public abstract string JobType { get; }
    protected abstract DeliveryChannel Channel { get; }

    public async Task<Result> ExecuteAsync(string payloadJson, Guid tenantId, CancellationToken ct)
    {
        JsonDocument envelope;
        try { envelope = JsonDocument.Parse(string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson); }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Delivery job {JobType} has an unreadable envelope; dead-lettering without retry.", JobType);
            return Result.Fail(Errors.Validation("Delivery envelope is not valid JSON."));
        }
        using (envelope)
        {
            var root = envelope.RootElement;
            if (!root.TryGetProperty("messageId", out var idProp) || !idProp.TryGetGuid(out var messageId)
                || !root.TryGetProperty("template", out var templateProp) || templateProp.ValueKind != JsonValueKind.String
                || !root.TryGetProperty("payload", out var payload))
                return Result.Fail(Errors.Validation("Delivery envelope is missing required fields."));
            // Missing/null expiry = non-expiring intent (in-app, bulk). Dated
            // intents (OTP, links) always carry one.
            DateTimeOffset? expiresAt = null;
            if (root.TryGetProperty("expiresAtUtc", out var expiresProp)
                && expiresProp.ValueKind != JsonValueKind.Null)
            {
                if (!expiresProp.TryGetDateTimeOffset(out var parsed))
                    return Result.Fail(Errors.Validation("Delivery envelope has an invalid expiry."));
                expiresAt = parsed;
            }

            var template = templateProp.GetString()!;

            // Exactly-once effect: a completed send is never repeated, even if
            // the job row outlives the log write race and gets re-executed.
            var existing = await log.FindByMessageIdAsync(messageId, ct);
            if (existing?.State == DeliveryState.Sent)
            {
                // Repair the state row if an earlier post-send update was lost;
                // never call the provider twice for a logged send.
                await messages.MarkSentAsync(messageId, gate.ProviderFor(Channel), null, ct);
                logger.LogInformation("Delivery {MessageId} already sent; skipping duplicate execution.", messageId);
                return Result.Ok();
            }

            // Expired intents never reach a provider (saves SMS cost, avoids
            // confusing late codes). Terminal, successful no-op.
            if (expiresAt is not null && expiresAt <= clock.UtcNow)
            {
                await log.AddAsync(messageId, tenantId, Channel, template,
                    RecipientHashFor(root, template), PriorityOf(root), DeliveryOutcome.Expired, clock.UtcNow, ct);
                await messages.MarkExpiredAsync(messageId, ct);
                _metrics.Expired(Channel, template);
                logger.LogInformation("Delivery {MessageId} ({Template}) expired before send; dropped.", messageId, template);
                return Result.Ok();
            }

            await messages.MarkSendingAsync(messageId, ct);
            // Suppression recheck: enqueue and send are separated by queue
            // latency; a bounce/complaint may have landed in between.
            // Never hand a suppressed recipient to a provider.
            var current = await messages.GetAsync(messageId, ct);
            if (current?.State == DeliveryState.Suppressed)
            {
                _metrics.Suppressed(Channel);
                logger.LogInformation("Delivery {MessageId} ({Template}) suppressed before send; dropped.", messageId, template);
                return Result.Ok();
            }
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            var outcome = await dispatcher.DispatchAsync(payloadJson, tenantId, ct);
            if (outcome.IsFailure)
                throw new InvalidOperationException($"Delivery {messageId} ({template}) failed: {outcome.Error!.Code}");

            await log.AddAsync(messageId, tenantId, Channel, template,
                RecipientHashFor(root, template), PriorityOf(root), DeliveryOutcome.Sent, clock.UtcNow, ct);
            await messages.MarkSentAsync(messageId, gate.ProviderFor(Channel), null, ct);
            _metrics.Sent(Channel, template, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds);
            return Result.Ok();
        }
    }

    private static int PriorityOf(JsonElement root) =>
        root.TryGetProperty("priority", out var p) && p.TryGetInt32(out var v) ? v : DeliveryPriority.Normal;

    private static string RecipientHashFor(JsonElement root, string template)
    {
        if (template == DeliveryTemplate.InAppNotice && root.TryGetProperty("payload", out var inner)
            && inner.TryGetProperty(DeliveryPayloadKeys.InApp, out var inapp))
        {
            var org = inapp.TryGetProperty("orgId", out var o) ? o.GetString() : "?";
            var user = inapp.TryGetProperty("recipientUserId", out var u) ? u.GetString() : "?";
            return DeliveryRecipient.Hash(DeliveryChannel.InApp, $"{org}:{user}");
        }
        var to = root.TryGetProperty("payload", out var p) && p.TryGetProperty(DeliveryPayloadKeys.To, out var t)
            ? t.GetString() ?? "?" : "?";
        var channel = DeliveryTemplate.ChannelFor(template);
        return DeliveryRecipient.HashNormalized(channel, to);
    }
}

public sealed class DeliveryEmailHandler(
    IDeliveryDispatcher dispatcher, IDeliveryLogStore log, IDeliveryMessageStore messages,
    IDeliveryGate gate, IClock clock, ILogger<DeliveryEmailHandler> logger,
    IDeliveryMetrics? metrics = null)
    : DeliveryJobHandlerBase(dispatcher, log, messages, gate, clock, logger, metrics)
{
    public override string JobType => DeliveryJobTypes.Email;
    protected override DeliveryChannel Channel => DeliveryChannel.Email;
}

public sealed class DeliverySmsHandler(
    IDeliveryDispatcher dispatcher, IDeliveryLogStore log, IDeliveryMessageStore messages,
    IDeliveryGate gate, IClock clock, ILogger<DeliverySmsHandler> logger,
    IDeliveryMetrics? metrics = null)
    : DeliveryJobHandlerBase(dispatcher, log, messages, gate, clock, logger, metrics)
{
    public override string JobType => DeliveryJobTypes.Sms;
    protected override DeliveryChannel Channel => DeliveryChannel.Sms;
}

public sealed class DeliveryInAppHandler(
    IDeliveryDispatcher dispatcher, IDeliveryLogStore log, IDeliveryMessageStore messages,
    IDeliveryGate gate, IClock clock, ILogger<DeliveryInAppHandler> logger,
    IDeliveryMetrics? metrics = null)
    : DeliveryJobHandlerBase(dispatcher, log, messages, gate, clock, logger, metrics)
{
    public override string JobType => DeliveryJobTypes.InApp;
    protected override DeliveryChannel Channel => DeliveryChannel.InApp;
}
