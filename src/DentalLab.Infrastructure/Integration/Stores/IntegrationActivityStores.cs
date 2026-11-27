// Feature 46: attempt history + redacted activity stores (thin EF wrappers;
// rules live in services).

using DentalLab.Application.Integration.Ports;
using DentalLab.Domain.Integration;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Integration.Stores;

public sealed class WebhookDeliveryAttemptStore(OperationsDbContext db) : IWebhookDeliveryAttemptStore
{
    public Task<List<WebhookDeliveryAttempt>> ListForDeliveryAsync(
        Guid orgId, Guid deliveryId, int cap, CancellationToken ct = default) =>
        db.WebhookDeliveryAttempts.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.DeliveryId == deliveryId)
            .OrderBy(a => a.AttemptNumber).Take(Math.Clamp(cap, 1, 100)).ToListAsync(ct);

    public Task AddAsync(WebhookDeliveryAttempt row, CancellationToken ct = default)
    {
        db.WebhookDeliveryAttempts.Add(row);
        return Task.CompletedTask;
    }
}

public sealed class IntegrationActivityStore(OperationsDbContext db) : IIntegrationActivityStore
{
    public Task<List<IntegrationActivity>> SearchAsync(
        Guid orgId, Guid? partnerId, string? kind, string? outcome,
        DateTimeOffset? fromUtc, DateTimeOffset? toUtc, int cap, CancellationToken ct = default)
    {
        var query = db.IntegrationActivities.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId);
        if (partnerId.HasValue) query = query.Where(a => a.PartnerId == partnerId);
        if (!string.IsNullOrWhiteSpace(kind)) query = query.Where(a => a.Kind == kind);
        if (!string.IsNullOrWhiteSpace(outcome)) query = query.Where(a => a.Outcome == outcome);
        if (fromUtc.HasValue) query = query.Where(a => a.CreatedAtUtc >= fromUtc.Value);
        if (toUtc.HasValue) query = query.Where(a => a.CreatedAtUtc <= toUtc.Value);
        return query.OrderByDescending(a => a.CreatedAtUtc).Take(Math.Clamp(cap, 1, 500)).ToListAsync(ct);
    }

    public Task AddAsync(IntegrationActivity row, CancellationToken ct = default)
    {
        db.IntegrationActivities.Add(row);
        return Task.CompletedTask;
    }

    public async Task<int> PruneOlderThanAsync(DateTimeOffset cutoffUtc, int cap, CancellationToken ct = default)
    {
        var stale = await db.IntegrationActivities.IgnoreQueryFilters()
            .Where(a => a.CreatedAtUtc < cutoffUtc)
            .OrderBy(a => a.CreatedAtUtc)
            .Take(Math.Clamp(cap, 1, 5000))
            .ToListAsync(ct);
        if (stale.Count == 0) return 0;
        db.IntegrationActivities.RemoveRange(stale);
        return stale.Count;
    }
}
