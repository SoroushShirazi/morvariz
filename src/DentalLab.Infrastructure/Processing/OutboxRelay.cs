// M03 foundation: outbox relay worker (ADR-0010). At-least-once dispatch to in-process handlers;
// idempotency lives in writers + consumers (INV-012). System worker: bypasses tenant filters at ONE
// allowlisted call site. Poison (unknown type/handler/payload) → dead-letter, never silent drop.
//
// Reliability: single-flight claim BEFORE any side effect. Each due row is claimed with an atomic
// UPDATE guarded by the RowVersion concurrency token; NextAttemptUtc doubles as the lease expiry
// (no schema change). Exactly one relay instance wins; losers skip silently. A crash between claim
// and outcome only delays redelivery until the lease expires — never loss, never concurrent
// duplicate. Handler effects are at-least-once: consumers must stay idempotent on EventId.

using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using DentalLab.Application.Events;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure.Diagnostics;
using DentalLab.Infrastructure.Outbox;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DentalLab.Infrastructure.Processing;

public sealed class OutboxRelay(
    IServiceScopeFactory scopes,
    IntegrationEventRegistry registry,
    IOptions<OutboxOptions> options,
    IClock clock,
    ILogger<OutboxRelay> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var _ = DentalLabDiagnostics.ActivitySource.StartActivity("outbox.relay");
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await DispatchDueBatchAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Outbox relay batch failed."); }

            try { await Task.Delay(TimeSpan.FromSeconds(options.Value.PollIntervalSeconds), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    public async Task<int> DispatchDueBatchAsync(CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var now = clock.UtcNow;

        // Snapshot IDs only (no tracking): each row is re-read and atomically claimed
        // in DispatchOneAsync, so two hosts racing on the same due set cannot double-dispatch.
        var dueIds = await db.OutboxMessages
            .IgnoreQueryFilters() // allowlisted system read: relay must see all tenants (INV-001c)
            .Where(m => !m.IsDeadLetter && m.DispatchedAtUtc == null
                && (m.NextAttemptUtc == null || m.NextAttemptUtc <= now))
            .OrderBy(m => m.CreatedAtUtc)
            .Select(m => m.Id)
            .Take(options.Value.BatchSize)
            .ToListAsync(cancellationToken);

        var dispatched = 0;
        foreach (var id in dueIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await DispatchOneAsync(scope, db, id, cancellationToken)) dispatched++;
        }
        return dispatched;
    }

    private async Task<bool> DispatchOneAsync(
        IServiceScope scope, OperationsDbContext db, Guid id,
        CancellationToken cancellationToken)
    {
        var message = await db.OutboxMessages
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (message is null || message.IsDeadLetter || message.DispatchedAtUtc is not null)
            return false;
        var now = clock.UtcNow;
        if (message.NextAttemptUtc is not null && message.NextAttemptUtc > now)
            return false; // Leased by a peer relay, or backing off after a failure.

        // Single-flight claim: atomic UPDATE guarded by RowVersion. Must precede ALL
        // side effects — the loser of a cross-host race gets DbUpdateConcurrencyException
        // here, before any handler runs. The lease (NextAttemptUtc) bounds redelivery
        // delay if this host crashes before saving the outcome.
        message.NextAttemptUtc = now.AddSeconds(options.Value.ClaimLeaseSeconds);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // Lost the race with another relay instance: the other copy owns this message now.
            logger.LogDebug(ex, "Outbox message {Id} claimed by another relay.", id);
            Detach(db, message);
            return false;
        }

        var registrations = registry.Resolve(message.EventClrType);
        if (registrations.Count == 0)
            return await DeadLetterAsync(db, message, $"No handler registered for '{message.EventClrType}'.", cancellationToken);

        try
        {
            foreach (var reg in registrations)
            {
                IIntegrationEvent? @event;
                try
                {
                    @event = (IIntegrationEvent?)JsonSerializer.Deserialize(
                        message.PayloadJson, reg.EventType,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                }
                catch (JsonException ex)
                {
                    // Permanent poison: the payload will never deserialize — retrying is pointless.
                    return await DeadLetterAsync(db, message,
                        $"Payload is not valid '{reg.EventType.Name}' JSON: {Truncate(ex.Message)}.", cancellationToken);
                }
                if (@event is null)
                    return await DeadLetterAsync(db, message, "Payload deserialized to null.", cancellationToken);

                var handlers = scope.ServiceProvider.GetServices(reg.HandlerInterface).ToList();
                if (handlers.Count == 0)
                    return await DeadLetterAsync(db, message,
                        $"No handler implementation registered for '{reg.HandlerInterface.Name}'.", cancellationToken);

                var handle = reg.HandlerInterface.GetMethod("HandleAsync")
                    ?? throw new InvalidOperationException(
                        $"Handler contract '{reg.HandlerInterface.Name}' has no HandleAsync.");
                foreach (var handler in handlers)
                {
                    try
                    {
                        await ((Task)handle.Invoke(handler, [@event, cancellationToken])!);
                    }
                    catch (TargetInvocationException tie) when (tie.InnerException is not null)
                    {
                        // Surface the real handler failure (not the reflection wrapper) so
                        // LastError and logs name the business cause. Preserves the stack.
                        ExceptionDispatchInfo.Capture(tie.InnerException).Throw();
                        throw;
                    }
                }
            }

            message.DispatchedAtUtc = clock.UtcNow;
            message.NextAttemptUtc = null;
            message.LastError = null;
            await db.SaveChangesAsync(cancellationToken);
            DentalLabDiagnostics.OutboxDispatched.Add(1);
            return true;
        }
        catch (OperationCanceledException)
        {
            // Shutdown (or crash-path cancellation): release the lease immediately so a
            // restart redelivers without waiting out the lease. Best-effort save with an
            // unlinked token — the fallback (lease expiry) still guarantees redelivery.
            message.NextAttemptUtc = null;
            try { await db.SaveChangesAsync(CancellationToken.None); }
            catch (Exception ex) when (ex is DbUpdateException or InvalidOperationException)
            {
                Detach(db, message);
            }
            throw;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // A peer claimed or resolved this row concurrently; our copy is stale. Skip silently.
            logger.LogDebug(ex, "Outbox message {Id} taken by another relay.", message.Id);
            Detach(db, message);
            return false;
        }
        catch (Exception ex)
        {
            message.DispatchAttempts++;
            message.LastError = Truncate(ex.Message);
            if (message.DispatchAttempts >= options.Value.MaxAttempts)
                return await DeadLetterAsync(db, message, message.LastError, cancellationToken);

            message.NextAttemptUtc = clock.UtcNow.Add(ComputeBackoff(message.DispatchAttempts));
            await db.SaveChangesAsync(cancellationToken);
            logger.LogWarning(ex, "Outbox message {Id} attempt {Attempt} failed; retry at {At}.",
                message.Id, message.DispatchAttempts, message.NextAttemptUtc);
            return false;
        }
    }

    /// <summary>Exponential backoff (5s × 2^attempts, capped at MaxDelayMinutes) with
    /// ±20% jitter so a mass failure does not retry in lockstep (thundering herd).</summary>
    private TimeSpan ComputeBackoff(int attempts)
    {
        var capSeconds = options.Value.MaxDelayMinutes * 60;
        var baseSeconds = Math.Min(5 * Math.Pow(2, attempts), capSeconds);
        var jittered = baseSeconds * (0.8 + 0.4 * Random.Shared.NextDouble());
        return TimeSpan.FromSeconds(Math.Min(jittered, capSeconds));
    }

    private async Task<bool> DeadLetterAsync(
        OperationsDbContext db, Persistence.Entities.OutboxMessage message, string reason,
        CancellationToken cancellationToken)
    {
        message.IsDeadLetter = true;
        message.NextAttemptUtc = null;
        message.LastError = Truncate(reason);
        await db.SaveChangesAsync(cancellationToken);
        DentalLabDiagnostics.OutboxDeadLettered.Add(1);
        logger.LogError("Outbox message {EventId} ({EventName}) dead-lettered: {Reason}.",
            message.EventId, message.EventName, reason);
        return false;
    }

    private static void Detach(OperationsDbContext db, Persistence.Entities.OutboxMessage message) =>
        db.Entry(message).State = EntityState.Detached;

    private static string Truncate(string value) => value.Length > 2000 ? value[..2000] : value;
}
