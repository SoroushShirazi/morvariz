// Delivery infrastructure: queue, gate, throttle, log store. All reads that
// cross tenant boundaries use IgnoreQueryFilters at these allowlisted system
// sites only (same convention as OutboxRelay/JobRunner, INV-001c): delivery
// identity is the unguessable MessageId / recipient hash, never a tenant id.

using System.Text.Json;
using DentalLab.Application.Delivery;
using DentalLab.Application.Queue;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using DentalLab.Application.Delivery.Ports;

namespace DentalLab.Infrastructure.Delivery;

public static class DeliveryJobTypes
{
    public const string Email = "delivery.email";
    public const string Sms = "delivery.sms";
    public const string InApp = "delivery.inapp";

    public static string ForChannel(DeliveryChannel channel) => channel switch
    {
        DeliveryChannel.Email => Email,
        DeliveryChannel.Sms => Sms,
        DeliveryChannel.InApp => InApp,
        _ => throw new ArgumentOutOfRangeException(nameof(channel))
    };
}

/// <summary>Durable enqueue behind the existing job queue. The state row and
/// the job row are staged in the SAME DbContext; the caller's unit of work
/// commits them with the business write (transactional outbox guarantee).</summary>
public sealed class DbDeliveryQueue(
    IJobQueue jobs,
    OperationsDbContext db,
    IDeliveryMessageStore messages,
    IDeliverySuppressionStore suppressions,
    IClock clock,
    IDeliveryMetrics? metrics = null) : IDeliveryQueue
{
    private readonly IDeliveryMetrics _metrics = metrics ?? NullDeliveryMetrics.Instance;

    public async Task<Result<Guid>> EnqueueAsync(
        DeliveryRequest request, Guid tenantId, string idempotencyKey,
        CancellationToken ct = default)
    {
        if (request.MessageId == Guid.Empty)
            return Result<Guid>.Fail(Errors.Validation("Delivery message id is required."));
        if (string.IsNullOrWhiteSpace(request.TemplateKey))
            return Result<Guid>.Fail(Errors.Validation("Delivery template is required."));
        if (string.IsNullOrWhiteSpace(request.Recipient))
            return Result<Guid>.Fail(Errors.Validation("Delivery recipient is required."));
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return Result<Guid>.Fail(Errors.Validation("Idempotency key is required."));

        // Endpoint retries are idempotent: the first enqueue owns the state row.
        var exists = await db.DeliveryMessages.IgnoreQueryFilters()
            .AnyAsync(m => m.MessageId == request.MessageId, ct);
        if (exists) return Result<Guid>.Ok(request.MessageId);

        var recipientHash = DeliveryRecipient.HashNormalized(request.Channel, request.Recipient);
        if (await suppressions.IsSuppressedAsync(request.Channel, recipientHash, clock.UtcNow, ct))
        {
            // Compliance: keep the business response shape (no enumeration),
            // but never hand a suppressed recipient to a provider. The terminal
            // state is visible to support; no job row is created.
            await messages.AddAsync(request, tenantId, DeliveryState.Suppressed, ct);
            _metrics.Suppressed(request.Channel);
            return Result<Guid>.Ok(request.MessageId);
        }

        await messages.AddAsync(request, tenantId, DeliveryState.Queued, ct);
        var payload = JsonSerializer.Serialize(new
        {
            messageId = request.MessageId,
            template = request.TemplateKey,
            locale = request.Locale,
            priority = request.Priority,
            expiresAtUtc = request.ExpiresAtUtc,
            payload = JsonDocument.Parse(
                string.IsNullOrWhiteSpace(request.PayloadJson) ? "{}" : request.PayloadJson).RootElement,
        });
        var queued = await jobs.EnqueueAsync(new JobRequest(
            DeliveryJobTypes.ForChannel(request.Channel),
            payload,
            tenantId,
            idempotencyKey,
            request.NotBeforeUtc,
            request.Priority,
            CommitImmediately: false), ct);
        if (queued.IsFailure)
        {
            // Do not leave a state row that claims a job exists when enqueue
            // was rejected (validation/uniqueness).
            var staged = db.ChangeTracker.Entries<DeliveryMessage>()
                .FirstOrDefault(e => e.Entity.MessageId == request.MessageId);
            if (staged is not null) staged.State = EntityState.Detached;
            return queued;
        }

        _metrics.Enqueued(request.Channel, request.TemplateKey, request.Priority);
        return queued;
    }
}

/// <summary>Request-time provider check mirroring the DI selection exactly:
/// Smtp:Provider=Smtp with Host+From set, or Development/File fallback.
/// Anything else cannot deliver — callers fail closed (503) before writing
/// any business row.</summary>
public sealed class DeliveryGate(IConfiguration configuration, IHostEnvironment environment) : IDeliveryGate
{
    public bool CanDeliver(DeliveryChannel channel, out string? reason)
    {
        reason = null;
        var isDev = environment.IsDevelopment();
        switch (channel)
        {
            case DeliveryChannel.Email:
            {
                var provider = configuration["Smtp:Provider"];
                if (string.Equals(provider, "Smtp", StringComparison.OrdinalIgnoreCase))
                {
                    if (string.IsNullOrWhiteSpace(configuration["Smtp:Host"])
                        || string.IsNullOrWhiteSpace(configuration["Smtp:From"]))
                    {
                        reason = "email";
                        return false;
                    }
                    return true;
                }
                if (isDev || string.Equals(provider, "File", StringComparison.OrdinalIgnoreCase))
                    return true;
                reason = "email";
                return false;
            }
            case DeliveryChannel.Sms:
            {
                // Real SMS vendors are not wired yet: only the dev/file inbox
                // (Development) and the test harness deliver. Production without
                // a vendor fails closed here, never a fake 200.
                if (isDev) return true;
                reason = "sms";
                return false;
            }
            case DeliveryChannel.InApp:
                return true;
            default:
                reason = "channel";
                return false;
        }
    }

    public string ProviderFor(DeliveryChannel channel) => channel switch
    {
        DeliveryChannel.Email => string.Equals(
            configuration["Smtp:Provider"], "Smtp", StringComparison.OrdinalIgnoreCase)
            ? "smtp"
            : "file",
        DeliveryChannel.Sms => environment.IsDevelopment() ? "file" : "unavailable",
        DeliveryChannel.InApp => "inapp",
        _ => "unknown"
    };
}

public sealed class DeliveryThrottleOptions
{
    public const string SectionName = "DeliveryThrottle";

    [System.ComponentModel.DataAnnotations.Range(1, 1000)]
    public int SmsPerRecipientPerHour { get; set; } = 10;

    [System.ComponentModel.DataAnnotations.Range(1, 10000)]
    public int SmsGlobalPerMinute { get; set; } = 30;

    [System.ComponentModel.DataAnnotations.Range(1, 1000)]
    public int EmailPerRecipientPerHour { get; set; } = 20;
}

/// <summary>Cost/abuse guard read from the delivery log (terminal outcomes
/// only). In-app traffic is unthrottled (local DB row, no provider cost).</summary>
public sealed class DeliveryThrottle(
    IDeliveryLogStore log,
    IOptions<DeliveryThrottleOptions> options,
    IClock clock) : IDeliveryThrottle
{
    public async Task<Result> CheckAsync(
        DeliveryChannel channel, string recipientHash, CancellationToken ct = default)
    {
        if (channel == DeliveryChannel.InApp) return Result.Ok();
        var now = clock.UtcNow;
        if (channel == DeliveryChannel.Sms)
        {
            var perRecipient = await log.CountOutcomesAsync(
                channel, recipientHash, now.AddHours(-1), ct);
            if (perRecipient >= options.Value.SmsPerRecipientPerHour)
                return Result.Fail(Errors.RateLimited("Too many messages sent. Try again later."));
            var global = await log.CountOutcomesAsync(channel, null, now.AddMinutes(-1), ct);
            if (global >= options.Value.SmsGlobalPerMinute)
                return Result.Fail(Errors.RateLimited("Too many messages sent. Try again later."));
            return Result.Ok();
        }
        var emailCount = await log.CountOutcomesAsync(channel, recipientHash, now.AddHours(-1), ct);
        return emailCount >= options.Value.EmailPerRecipientPerHour
            ? Result.Fail(Errors.RateLimited("Too many messages sent. Try again later."))
            : Result.Ok();
    }
}

public sealed class EfDeliveryLogStore(OperationsDbContext db, IClock clock) : IDeliveryLogStore
{
    public async Task AddAsync(
        Guid messageId, Guid tenantId, DeliveryChannel channel, string templateKey,
        string recipientHash, int priority, DeliveryOutcome outcome,
        DateTimeOffset sentAtUtc, CancellationToken ct = default)
    {
        db.DeliveryLogs.Add(new DeliveryLog
        {
            MessageId = messageId,
            TenantId = tenantId,
            Channel = channel.ToString(),
            TemplateKey = templateKey,
            RecipientHash = recipientHash,
            Priority = priority,
            Outcome = outcome.ToString(),
            CreatedAtUtc = clock.UtcNow,
            SentAtUtc = sentAtUtc
        });
        await db.SaveChangesAsync(ct);
    }

    public Task<int> CountOutcomesAsync(
        DeliveryChannel channel, string? recipientHash, DateTimeOffset sinceUtc,
        CancellationToken ct = default) =>
        // Allowlisted system read: throttle identity is the recipient hash.
        db.DeliveryLogs.IgnoreQueryFilters()
            .Where(l => l.Channel == channel.ToString()
                && (recipientHash == null || l.RecipientHash == recipientHash)
                && l.SentAtUtc >= sinceUtc)
            .CountAsync(ct);

    public async Task<DeliveryStatusView?> FindByMessageIdAsync(Guid messageId, CancellationToken ct = default)
    {
        // Allowlisted system read: status identity is the unguessable MessageId.
        var log = await db.DeliveryLogs.IgnoreQueryFilters()
            .Where(l => l.MessageId == messageId)
            .OrderByDescending(l => l.SentAtUtc)
            .FirstOrDefaultAsync(ct);
        if (log is null) return null;
        if (!Enum.TryParse<DeliveryChannel>(log.Channel, out var channel)) return null;
        var state = log.Outcome == DeliveryOutcome.Sent.ToString() ? DeliveryState.Sent : DeliveryState.Expired;
        return new DeliveryStatusView(
            log.MessageId, channel, log.TemplateKey, state, 0, log.CreatedAtUtc, log.SentAtUtc);
    }
}
