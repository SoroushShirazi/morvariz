// M03 foundation: transactional outbox writer. Same-DbContext enqueue is part of the SAME
// unit of work as the business change when callers save once (the writer saves immediately,
// so callers must not interleave their own SaveChanges between business writes and enqueue).
// Duplicate EventId returns the original row (INV-012), including under concurrent writers
// (check-then-insert + unique-index fallback).

using System.Text.Json;
using DentalLab.Application.Events;
using DentalLab.Application.Outbox;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Outbox;

public sealed class OutboxWriter(OperationsDbContext db, IClock clock) : IOutboxWriter
{
    public async Task<Result<Guid>> EnqueueAsync(
        IIntegrationEvent @event, CancellationToken cancellationToken = default)
    {
        var validation = IntegrationEventGuard.Validate(@event);
        if (validation.IsFailure) return Result<Guid>.Fail(validation.Error);

        string payloadJson;
        try
        {
            payloadJson = JsonSerializer.Serialize(@event, @event.GetType());
            using var doc = JsonDocument.Parse(payloadJson);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return Result<Guid>.Fail(Errors.Validation(
                "Event is not serializable for the outbox payload: " + ex.Message));
        }

        var existing = await db.OutboxMessages
            .IgnoreQueryFilters()
            .Where(m => m.EventId == @event.EventId)
            .Select(m => m.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (existing != Guid.Empty) return Result<Guid>.Ok(existing);

        var row = new Persistence.Entities.OutboxMessage
        {
            EventId = @event.EventId,
            EventName = @event.EventName,
            EventVersion = @event.EventVersion,
            EventClrType = @event.GetType().AssemblyQualifiedName ?? @event.GetType().FullName ?? "unknown",
            TenantId = @event.TenantId,
            CorrelationId = @event.CorrelationId,
            PayloadJson = payloadJson,
            CreatedAtUtc = clock.UtcNow
        };
        db.OutboxMessages.Add(row);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // This immediate save also flushes any business rows the caller has staged.
            // Losing an optimistic-concurrency race there must surface as the domain's
            // typed conflict (callers fail closed with 401/409), never as a raw EF
            // exception that becomes a 500. The audit row itself was not persisted.
            db.Entry(row).State = EntityState.Detached;
            throw new ConcurrencyConflictException(
                "The audit enqueue lost a concurrency race; refresh and retry.");
        }
        catch (DbUpdateException)
        {
            // Lost a check-then-insert race with a concurrent writer for the same
            // EventId (EventId has a unique index, INV-012): return the winner's
            // row instead of surfacing a duplicate-key failure.
            db.Entry(row).State = EntityState.Detached;
            var winner = await db.OutboxMessages
                .IgnoreQueryFilters()
                .Where(m => m.EventId == @event.EventId)
                .Select(m => m.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (winner != Guid.Empty) return Result<Guid>.Ok(winner);
            throw;
        }
        return Result<Guid>.Ok(row.Id);
    }
}
