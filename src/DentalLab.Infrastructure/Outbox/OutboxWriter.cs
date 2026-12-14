// M03 foundation: transactional outbox writer. Same-DbContext enqueue = same-transaction with
// the business change (callers SaveChanges once). Duplicate EventId returns the original row (INV-012).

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
        await db.SaveChangesAsync(cancellationToken);
        return Result<Guid>.Ok(row.Id);
    }
}
