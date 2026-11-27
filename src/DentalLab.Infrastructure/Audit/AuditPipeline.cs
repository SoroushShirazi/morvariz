// M04: audit writer (same-UoW outbox enqueue) + relay consumer (durable append-only insert).
// Pre-org events (register/failed-login) carry TenantId=Empty and are excluded from org reads
// by the global filter — platform audit console arrives with M21; this is documented, not hidden.

using DentalLab.Application.Audit;
using DentalLab.Application.Events;
using DentalLab.Application.Outbox;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Persistence.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DentalLab.Infrastructure.Audit;

public sealed class OutboxAuditWriter(IOutboxWriter outbox) : IAuditWriter
{
    public async Task WriteAsync(
        Guid tenantId, string actorKind, string actorId, string action,
        string resourceKind, string resourceId, string outcome,
        string? detail = null, string? reason = null, Guid? correlationId = null,
        CancellationToken ct = default)
    {
        var @event = AuditRecorded.Create(tenantId, actorKind, actorId, action, resourceKind,
            resourceId, outcome, Redact(detail, 2000), Redact(reason, 1000), correlationId);
        var result = await outbox.EnqueueAsync(@event, ct);
        result.ThrowIfFailure();
    }

    private static string? Redact(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value)) return value;
        // Defense in depth: never let tokens/passwords reach the audit trail even by caller mistake.
        foreach (var marker in new[] { "password", "token", "secret", "key=" })
            if (value.Contains(marker, StringComparison.OrdinalIgnoreCase))
                return "[redacted]";
        // Column limits: Detail nvarchar(2000), Reason nvarchar(1000). Exceeding
        // them throws SQL 8152 inside the outbox handler, which used to wedge the
        // relay on the same poisoned message forever.
        return value.Length > maxLength ? value[..maxLength] : value;
    }
}

public sealed class AuditLogHandler(OperationsDbContext db, ILogger<AuditLogHandler> logger)
    : IIntegrationEventHandler<AuditRecorded>
{
    public async Task HandleAsync(AuditRecorded @event, CancellationToken cancellationToken)
    {
        // Append-only sink, unique by EventId (INV-012). The previous check-then-insert raced
        // two concurrent deliveries into a duplicate-key SqlException that surfaced as 503
        // (2026-10-20 incident) — the unique index IS the guard, so a duplicate is success.
        var entry = db.AuditEvents.Add(new AuditEvent
        {
            EventId = @event.EventId,
            TenantId = @event.TenantId,
            ActorKind = @event.ActorKind,
            ActorId = @event.ActorId,
            Action = @event.Action,
            ResourceKind = @event.ResourceKind,
            ResourceId = @event.ResourceId,
            Outcome = @event.Outcome,
            Detail = @event.Detail,
            Reason = @event.Reason,
            CorrelationId = @event.CorrelationId,
            OccurredAtUtc = @event.OccurredAtUtc
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicate(ex))
        {
            // Another delivery of the same event won the race: exactly-once effect achieved.
            entry.State = EntityState.Detached;
            logger.LogDebug("Duplicate audit delivery ignored (idempotent). EventId={EventId}.", @event.EventId);
        }
    }

    private static bool IsDuplicate(DbUpdateException ex) =>
        ex.InnerException is SqlException sql && (sql.Number == 2601 || sql.Number == 2627);
}

internal static class ResultExtensions
{
    internal static void ThrowIfFailure(this Domain.Common.Result result)
    {
        if (result.IsFailure) throw new InvalidOperationException("Audit enqueue failed: " + result.Error);
    }

    internal static void ThrowIfFailure<T>(this Domain.Common.Result<T> result)
    {
        if (result.IsFailure) throw new InvalidOperationException("Audit enqueue failed: " + result.Error);
    }
}
