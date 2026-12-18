// EF implementations for the delivery lifecycle. All cross-tenant reads go
// through IgnoreQueryFilters at these allowlisted system sites only (same
// convention as JobRunner/OutboxRelay, INV-001c): delivery identity is the
// unguessable MessageId or the recipient hash, never a client-supplied tenant.

using DentalLab.Application.Delivery;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure.Diagnostics;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Persistence.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using DentalLab.Application.Delivery.Ports;

namespace DentalLab.Infrastructure.Delivery;

public sealed class EfDeliveryMessageStore(OperationsDbContext db, IClock clock) : IDeliveryMessageStore
{
    public Task AddAsync(
        DeliveryRequest request, Guid tenantId, DeliveryState initialState,
        CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        db.DeliveryMessages.Add(new DeliveryMessage
        {
            MessageId = request.MessageId,
            TenantId = tenantId,
            Channel = request.Channel,
            TemplateKey = request.TemplateKey,
            RecipientHash = DeliveryRecipient.HashNormalized(request.Channel, request.Recipient),
            Priority = request.Priority,
            State = initialState,
            Attempts = 0,
            Provider = null,
            ProviderMessageId = null,
            FailureCode = initialState == DeliveryState.Suppressed ? "recipient_suppressed" : null,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            ExpiresAtUtc = request.ExpiresAtUtc,
            SentAtUtc = null
        });
        return Task.CompletedTask;
    }

    public Task MarkSendingAsync(Guid messageId, CancellationToken ct = default) =>
        MutateAsync(messageId, m =>
        {
            if (IsTerminal(m.State)) return;
            m.State = DeliveryState.Sending;
            m.Attempts++;
            m.FailureCode = null;
        }, ct);

    public Task MarkSentAsync(
        Guid messageId, string provider, string? providerMessageId,
        CancellationToken ct = default) =>
        MutateAsync(messageId, m =>
        {
            if (IsTerminal(m.State)) return;
            m.State = DeliveryState.Sent;
            m.Provider = Trim(provider, 32);
            m.ProviderMessageId = Trim(providerMessageId, 128);
            m.FailureCode = null;
            m.SentAtUtc = clock.UtcNow;
        }, ct);

    public Task MarkExpiredAsync(Guid messageId, CancellationToken ct = default) =>
        MutateAsync(messageId, m =>
        {
            if (IsTerminal(m.State)) return;
            m.State = DeliveryState.Expired;
            m.FailureCode = "expired";
        }, ct);

    public Task MarkRetryAsync(Guid messageId, string failureCode, CancellationToken ct = default) =>
        MutateAsync(messageId, m =>
        {
            if (IsTerminal(m.State)) return;
            m.State = DeliveryState.Queued;
            m.FailureCode = Trim(failureCode, 64);
        }, ct);

    public Task MarkFailedAsync(Guid messageId, string failureCode, CancellationToken ct = default) =>
        MutateAsync(messageId, m =>
        {
            // Bounce/complaint receipts arrive after the provider accepted the
            // send: Sent -> Failed is valid. Delivered/Expired/Suppressed/
            // Cancelled stay terminal; Failed is idempotent.
            if (m.State is DeliveryState.Delivered or DeliveryState.Expired
                or DeliveryState.Suppressed or DeliveryState.Cancelled)
                return;
            if (m.State == DeliveryState.Failed)
            {
                m.FailureCode ??= Trim(failureCode, 64);
                return;
            }
            m.State = DeliveryState.Failed;
            m.FailureCode = Trim(failureCode, 64);
        }, ct);

    public Task MarkDeliveredAsync(
        Guid messageId, string provider, string? providerMessageId,
        DateTimeOffset occurredAtUtc, CancellationToken ct = default) =>
        MutateAsync(messageId, m =>
        {
            if (m.State is DeliveryState.Sent or DeliveryState.Failed or DeliveryState.Expired)
            {
                if (m.State == DeliveryState.Sent)
                {
                    m.State = DeliveryState.Delivered;
                    m.Provider = Trim(provider, 32);
                    m.ProviderMessageId = Trim(providerMessageId, 128);
                    m.FailureCode = null;
                    m.SentAtUtc ??= occurredAtUtc;
                }
                return;
            }
            if (IsTerminal(m.State)) return;
            m.State = DeliveryState.Delivered;
            m.Provider = Trim(provider, 32);
            m.ProviderMessageId = Trim(providerMessageId, 128);
            m.FailureCode = null;
            m.SentAtUtc ??= occurredAtUtc;
        }, ct);

    public Task MarkSuppressedAsync(Guid messageId, string reasonCode, CancellationToken ct = default) =>
        MutateAsync(messageId, m =>
        {
            if (IsTerminal(m.State)) return;
            m.State = DeliveryState.Suppressed;
            m.FailureCode = Trim(reasonCode, 64);
        }, ct);

    public async Task<DeliveryMessageSnapshot?> GetAsync(
        Guid messageId, CancellationToken ct = default)
    {
        var row = await db.DeliveryMessages.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.MessageId == messageId, ct);
        return row is null ? null : Snapshot(row);
    }

    public async Task<DeliveryMessageSnapshot?> FindByProviderMessageIdAsync(
        string provider, string providerMessageId, CancellationToken ct = default)
    {
        var row = await db.DeliveryMessages.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m => m.Provider == provider && m.ProviderMessageId == providerMessageId)
            .OrderByDescending(m => m.UpdatedAtUtc)
            .FirstOrDefaultAsync(ct);
        return row is null ? null : Snapshot(row);
    }

    private async Task MutateAsync(
        Guid messageId, Action<DeliveryMessage> mutate, CancellationToken ct)
    {
        var row = await db.DeliveryMessages.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.MessageId == messageId, ct);
        if (row is null) return;
        mutate(row);
        row.UpdatedAtUtc = clock.UtcNow;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another worker won the race; the row already reflects a newer
            // state. Never overwrite it with a stale transition.
            db.Entry(row).State = EntityState.Detached;
        }
    }

    private static bool IsTerminal(DeliveryState state) =>
        state is DeliveryState.Sent or DeliveryState.Delivered or DeliveryState.Expired
            or DeliveryState.Failed or DeliveryState.Suppressed or DeliveryState.Cancelled;

    private static string? Trim(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }

    private static DeliveryMessageSnapshot Snapshot(DeliveryMessage m) => new(
        m.MessageId, m.TenantId, m.Channel, m.TemplateKey, m.RecipientHash, m.Priority,
        m.State, m.Attempts, m.Provider, m.ProviderMessageId, m.FailureCode,
        m.CreatedAtUtc, m.UpdatedAtUtc, m.ExpiresAtUtc, m.SentAtUtc);
}

public sealed class EfDeliveryReceiptStore(OperationsDbContext db, IClock clock) : IDeliveryReceiptStore
{
    public async Task<bool> TryAddAsync(
        DeliveryReceiptRecord receipt, CancellationToken ct = default)
    {
        var exists = await db.DeliveryReceipts.IgnoreQueryFilters()
            .AnyAsync(r => r.Provider == receipt.Provider
                && r.ProviderEventId == receipt.ProviderEventId, ct);
        if (exists) return false;

        db.DeliveryReceipts.Add(new DeliveryReceipt
        {
            Id = receipt.ReceiptId,
            MessageId = receipt.MessageId,
            TenantId = receipt.TenantId,
            Provider = receipt.Provider,
            ProviderEventId = receipt.ProviderEventId,
            Status = receipt.Status.ToString(),
            ReasonCode = receipt.ReasonCode,
            OccurredAtUtc = receipt.OccurredAtUtc,
            ReceivedAtUtc = clock.UtcNow
        });
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // A concurrent delivery of the same provider event won the unique
            // index; treat it as a duplicate, not a failure. Detach only the
            // contested receipt so other staged entities in this UoW survive.
            var entry = db.ChangeTracker.Entries<DeliveryReceipt>()
                .FirstOrDefault(e => e.Entity.Id == receipt.ReceiptId);
            entry?.State = EntityState.Detached;
            return false;
        }
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is SqlException sql && sql.Number is 2601 or 2627;
}

public sealed class EfDeliverySuppressionStore(OperationsDbContext db, IClock clock) : IDeliverySuppressionStore
{
    public Task<bool> IsSuppressedAsync(
        DeliveryChannel channel, string recipientHash, DateTimeOffset now,
        CancellationToken ct = default) =>
        db.DeliverySuppressions.IgnoreQueryFilters()
            .AnyAsync(s => s.Channel == channel
                && s.RecipientHash == recipientHash.Trim().ToUpperInvariant()
                && (s.ExpiresAtUtc == null || s.ExpiresAtUtc > now), ct);

    public async Task AddAsync(
        Guid tenantId, DeliveryChannel channel, string recipientHash,
        string reasonCode, DateTimeOffset? expiresAtUtc, CancellationToken ct = default)
    {
        var normalizedHash = recipientHash.Trim().ToUpperInvariant();
        var existing = await db.DeliverySuppressions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Channel == channel && s.RecipientHash == normalizedHash, ct);
        if (existing is not null)
        {
            if (existing.ExpiresAtUtc is not null && existing.ExpiresAtUtc <= clock.UtcNow)
            {
                existing.ExpiresAtUtc = expiresAtUtc;
                existing.ReasonCode = reasonCode;
                existing.CreatedAtUtc = clock.UtcNow;
                try { await db.SaveChangesAsync(ct); }
                catch (DbUpdateConcurrencyException)
                {
                    db.Entry(existing).State = EntityState.Detached;
                }
            }
            return;
        }

        db.DeliverySuppressions.Add(new DeliverySuppression
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Channel = channel,
            RecipientHash = normalizedHash,
            ReasonCode = reasonCode,
            CreatedAtUtc = clock.UtcNow,
            ExpiresAtUtc = expiresAtUtc
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException sql && sql.Number is 2601 or 2627)
        {
            // Concurrent suppression insert; the invariant already holds.
            var staged = db.ChangeTracker.Entries<DeliverySuppression>()
                .FirstOrDefault(e => e.Entity.RecipientHash == normalizedHash && e.Entity.Channel == channel);
            staged?.State = EntityState.Detached;
        }
    }

    public async Task<(bool Found, Guid TenantId, string ReasonCode)> FindAsync(
        DeliveryChannel channel, string recipientHash, CancellationToken ct = default)
    {
        var normalizedHash = recipientHash.Trim().ToUpperInvariant();
        var existing = await db.DeliverySuppressions.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Channel == channel && s.RecipientHash == normalizedHash, ct);
        return existing is null
            ? (false, Guid.Empty, string.Empty)
            : (true, existing.TenantId, existing.ReasonCode);
    }

    public async Task<bool> RemoveAsync(
        DeliveryChannel channel, string recipientHash, CancellationToken ct = default)
    {
        var normalizedHash = recipientHash.Trim().ToUpperInvariant();
        var existing = await db.DeliverySuppressions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Channel == channel && s.RecipientHash == normalizedHash, ct);
        if (existing is null) return false;
        db.DeliverySuppressions.Remove(existing);
        await db.SaveChangesAsync(ct);
        return true;
    }
}

public sealed class EfDeliveryAdminStore(
    OperationsDbContext db,
    IDeliverySuppressionStore suppressions,
    IClock clock) : IDeliveryAdminStore
{
    public async Task<IReadOnlyList<DeliveryAdminRow>> ListAsync(
        DeliveryAdminFilter filter, CancellationToken ct = default)
    {
        var query = db.DeliveryMessages.IgnoreQueryFilters().AsNoTracking();
        if (filter.State is not null) query = query.Where(m => m.State == filter.State);
        if (filter.Channel is not null) query = query.Where(m => m.Channel == filter.Channel);
        if (filter.TenantId is not null) query = query.Where(m => m.TenantId == filter.TenantId);

        return await query
            .OrderByDescending(m => m.UpdatedAtUtc)
            .Take(Math.Clamp(filter.Limit, 1, 200))
            .Select(m => new DeliveryAdminRow(
                m.MessageId, m.TenantId, m.Channel, m.TemplateKey, m.State, m.Attempts,
                m.Priority, m.Provider, m.ProviderMessageId, m.FailureCode,
                m.CreatedAtUtc, m.UpdatedAtUtc, m.ExpiresAtUtc, m.SentAtUtc))
            .ToListAsync(ct);
    }

    public async Task<DeliveryAdminSummary> SummaryAsync(
        Guid? tenantId, CancellationToken ct = default)
    {
        var query = db.DeliveryMessages.IgnoreQueryFilters().AsNoTracking();
        if (tenantId is not null) query = query.Where(m => m.TenantId == tenantId);

        var byState = await query
            .GroupBy(m => m.State)
            .Select(g => new DeliveryStateCount(g.Key, g.Count()))
            .ToListAsync(ct);
        var byChannel = await query
            .GroupBy(m => m.Channel)
            .Select(g => new DeliveryChannelCount(g.Key, g.Count()))
            .ToListAsync(ct);
        var oldestQueued = await query
            .Where(m => m.State == DeliveryState.Queued)
            .OrderBy(m => m.CreatedAtUtc)
            .Select(m => (DateTimeOffset?)m.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);

        int Count(DeliveryState state) =>
            byState.FirstOrDefault(s => s.State == state)?.Count ?? 0;

        var since = clock.UtcNow.AddHours(-24);
        var receiptsQuery = db.DeliveryReceipts.IgnoreQueryFilters().AsNoTracking();
        var suppressionsQuery = db.DeliverySuppressions.IgnoreQueryFilters().AsNoTracking();
        if (tenantId is not null)
        {
            receiptsQuery = receiptsQuery.Where(r => r.TenantId == tenantId);
            suppressionsQuery = suppressionsQuery.Where(s => s.TenantId == tenantId);
        }
        var receipts = await receiptsQuery
            .CountAsync(r => r.ReceivedAtUtc >= since, ct);
        var activeSuppressions = await suppressionsQuery
            .CountAsync(s => s.ExpiresAtUtc == null || s.ExpiresAtUtc > clock.UtcNow, ct);

        return new DeliveryAdminSummary(
            Total: byState.Sum(s => s.Count),
            Queued: Count(DeliveryState.Queued),
            Sending: Count(DeliveryState.Sending),
            Sent: Count(DeliveryState.Sent),
            Delivered: Count(DeliveryState.Delivered),
            Expired: Count(DeliveryState.Expired),
            Failed: Count(DeliveryState.Failed),
            Suppressed: Count(DeliveryState.Suppressed),
            Cancelled: Count(DeliveryState.Cancelled),
            ReceiptsLast24h: receipts,
            ActiveSuppressions: activeSuppressions,
            OldestQueuedAtUtc: oldestQueued,
            ByState: byState,
            ByChannel: byChannel);
    }

    public async Task<Result<DeliveryMessageSnapshot>> CancelAsync(
        Guid messageId, CancellationToken ct = default)
    {
        var message = await db.DeliveryMessages.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.MessageId == messageId, ct);
        if (message is null)
            return Result<DeliveryMessageSnapshot>.Fail(
                Errors.NotFound("delivery", messageId.ToString("N")));
        if (message.State != DeliveryState.Queued)
            return Result<DeliveryMessageSnapshot>.Fail(
                Errors.Conflict("Only queued deliveries can be cancelled (state="
                    + message.State + ")."));

        var key = messageId.ToString("N");
        var job = await db.JobQueueItems.IgnoreQueryFilters()
            .Where(j => j.IdempotencyKey == key && j.JobType.StartsWith("delivery."))
            .OrderByDescending(j => j.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);
        if (job is not null && job.State != JobState.Queued)
            return Result<DeliveryMessageSnapshot>.Fail(
                Errors.Conflict("Delivery job is already " + job.State + "."));

        if (job is not null)
        {
            job.State = JobState.DeadLetter;
            job.LastError = DeliveryFailureClassifier.Cancelled;
            job.PayloadJson = "{}";
            job.CompletedAtUtc = clock.UtcNow;
        }
        message.State = DeliveryState.Cancelled;
        message.FailureCode = DeliveryFailureClassifier.Cancelled;
        message.UpdatedAtUtc = clock.UtcNow;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Worker claimed the job concurrently: report conflict so the
            // operator retries and sees the true state instead of a false
            // "cancelled" while a send is in flight.
            db.ChangeTracker.Clear();
            return Result<DeliveryMessageSnapshot>.Fail(
                Errors.Conflict("Delivery changed concurrently; refresh and retry."));
        }
        return Result<DeliveryMessageSnapshot>.Ok(new DeliveryMessageSnapshot(
            message.MessageId, message.TenantId, message.Channel, message.TemplateKey,
            message.RecipientHash, message.Priority, message.State, message.Attempts,
            message.Provider, message.ProviderMessageId, message.FailureCode,
            message.CreatedAtUtc, message.UpdatedAtUtc, message.ExpiresAtUtc, message.SentAtUtc));
    }

    public Task<bool> RemoveSuppressionAsync(
        DeliveryChannel channel, string recipientHash, CancellationToken ct = default) =>
        suppressions.RemoveAsync(channel, recipientHash, ct);
}

public sealed class DeliveryMetrics : IDeliveryMetrics
{
    public void Enqueued(DeliveryChannel channel, string template, int priority) =>
        DentalLabDiagnostics.DeliveryEnqueued.Add(1,
            new KeyValuePair<string, object?>("channel", Channel(channel)),
            new KeyValuePair<string, object?>("template", template),
            new KeyValuePair<string, object?>("priority", priority));

    public void Sent(DeliveryChannel channel, string template, double seconds)
    {
        DentalLabDiagnostics.DeliverySent.Add(1,
            new KeyValuePair<string, object?>("channel", Channel(channel)),
            new KeyValuePair<string, object?>("template", template));
        DentalLabDiagnostics.DeliverySendDuration.Record(seconds,
            new KeyValuePair<string, object?>("channel", Channel(channel)),
            new KeyValuePair<string, object?>("template", template));
    }

    public void Failed(DeliveryChannel channel, string template, string failureCode) =>
        DentalLabDiagnostics.DeliveryFailed.Add(1,
            new KeyValuePair<string, object?>("channel", Channel(channel)),
            new KeyValuePair<string, object?>("template", template),
            new KeyValuePair<string, object?>("code", failureCode));

    public void Expired(DeliveryChannel channel, string template) =>
        DentalLabDiagnostics.DeliveryExpired.Add(1,
            new KeyValuePair<string, object?>("channel", Channel(channel)),
            new KeyValuePair<string, object?>("template", template));

    public void Suppressed(DeliveryChannel channel) =>
        DentalLabDiagnostics.DeliverySuppressed.Add(1,
            new KeyValuePair<string, object?>("channel", Channel(channel)));

    public void Receipt(string provider, string status) =>
        DentalLabDiagnostics.DeliveryReceipts.Add(1,
            new KeyValuePair<string, object?>("provider", provider),
            new KeyValuePair<string, object?>("status", status));

    private static string Channel(DeliveryChannel channel) =>
        channel.ToString().ToLowerInvariant();
}
