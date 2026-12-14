// M03 foundation: outbox relay worker (ADR-0010). At-least-once dispatch to in-process handlers;
// idempotency lives in writers + consumers (INV-012). System worker: bypasses tenant filters at ONE
// allowlisted call site. Poison (unknown type/handler/payload) → dead-letter, never silent drop.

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

        var due = await db.OutboxMessages
            .IgnoreQueryFilters() // allowlisted system read: relay must see all tenants (INV-001c)
            .Where(m => !m.IsDeadLetter && m.DispatchedAtUtc == null
                && (m.NextAttemptUtc == null || m.NextAttemptUtc <= now))
            .OrderBy(m => m.CreatedAtUtc)
            .Take(options.Value.BatchSize)
            .ToListAsync(cancellationToken);

        var dispatched = 0;
        foreach (var message in due)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await DispatchOneAsync(scope, db, message, cancellationToken)) dispatched++;
        }
        return dispatched;
    }

    private async Task<bool> DispatchOneAsync(
        IServiceScope scope, OperationsDbContext db, Persistence.Entities.OutboxMessage message,
        CancellationToken cancellationToken)
    {
        var registrations = registry.Resolve(message.EventClrType);
        if (registrations.Count == 0)
            return await DeadLetterAsync(db, message, $"No handler registered for '{message.EventClrType}'.", cancellationToken);

        try
        {
            foreach (var reg in registrations)
            {
                var @event = (IIntegrationEvent?)JsonSerializer.Deserialize(
                    message.PayloadJson, reg.EventType,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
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
                    await ((Task)handle.Invoke(handler, [@event, cancellationToken])!);
            }

            message.DispatchedAtUtc = clock.UtcNow;
            message.LastError = null;
            await db.SaveChangesAsync(cancellationToken);
            DentalLabDiagnostics.OutboxDispatched.Add(1);
            return true;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // Lost a race with another relay instance: the other copy owns this message now. Skip silently.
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

            var delay = TimeSpan.FromSeconds(Math.Min(5 * Math.Pow(2, message.DispatchAttempts), options.Value.MaxDelayMinutes * 60));
            message.NextAttemptUtc = clock.UtcNow.Add(delay);
            await db.SaveChangesAsync(cancellationToken);
            logger.LogWarning(ex, "Outbox message {Id} attempt {Attempt} failed; retry at {At}.",
                message.Id, message.DispatchAttempts, message.NextAttemptUtc);
            return false;
        }
    }

    private async Task<bool> DeadLetterAsync(
        OperationsDbContext db, Persistence.Entities.OutboxMessage message, string reason,
        CancellationToken cancellationToken)
    {
        message.IsDeadLetter = true;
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
