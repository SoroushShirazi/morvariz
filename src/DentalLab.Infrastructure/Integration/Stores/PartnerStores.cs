// Batch93: partner stores (thin EF wrappers; rules live in services).

using DentalLab.Application.Integration.Ports;
using DentalLab.Domain.Integration;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Integration.Stores;

public sealed class PartnerStore(OperationsDbContext db) : IPartnerStore
{
    public Task<PartnerApplication?> GetAsync(Guid partnerId, CancellationToken ct = default) =>
        db.PartnerApplications.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.PartnerId == partnerId, ct);

    public Task<List<PartnerApplication>> ListForOrgAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.PartnerApplications.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId).OrderBy(p => p.Name).Take(cap).ToListAsync(ct);

    public Task AddAsync(PartnerApplication row, CancellationToken ct = default)
    {
        db.PartnerApplications.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(PartnerApplication row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.PartnerApplications.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class PartnerCredentialStore(OperationsDbContext db) : IPartnerCredentialStore
{
    public Task<PartnerCredential?> GetAsync(Guid credentialId, CancellationToken ct = default) =>
        db.PartnerCredentials.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.CredentialId == credentialId, ct);

    public Task<PartnerCredential?> FindByHashAsync(Guid orgId, string keyHash, CancellationToken ct = default) =>
        db.PartnerCredentials.IgnoreQueryFilters().FirstOrDefaultAsync(
            c => c.OrgId == orgId && c.KeyHash == keyHash, ct);

    public Task<List<PartnerCredential>> ListByPrefixAsync(string prefix, CancellationToken ct = default) =>
        db.PartnerCredentials.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.KeyPrefix == prefix).Take(10).ToListAsync(ct);

    public Task<List<PartnerCredential>> ListForPartnerAsync(Guid orgId, Guid partnerId, CancellationToken ct = default) =>
        db.PartnerCredentials.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.PartnerId == partnerId)
            .OrderByDescending(c => c.CreatedAtUtc).ToListAsync(ct);

    public Task AddAsync(PartnerCredential row, CancellationToken ct = default)
    {
        db.PartnerCredentials.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(PartnerCredential row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.PartnerCredentials.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class WebhookSubscriptionStore(OperationsDbContext db) : IWebhookSubscriptionStore
{
    public Task<WebhookSubscription?> GetAsync(Guid subscriptionId, CancellationToken ct = default) =>
        db.WebhookSubscriptions.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.SubscriptionId == subscriptionId, ct);

    public Task<List<WebhookSubscription>> ListForPartnerAsync(Guid orgId, Guid partnerId, CancellationToken ct = default) =>
        db.WebhookSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId && s.PartnerId == partnerId)
            .OrderBy(s => s.EventType).ToListAsync(ct);

    public Task<List<WebhookSubscription>> ListForEventAsync(Guid orgId, string eventType, CancellationToken ct = default) =>
        db.WebhookSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId && s.EventType == eventType && s.IsActive).ToListAsync(ct);

    public Task AddAsync(WebhookSubscription row, CancellationToken ct = default)
    {
        db.WebhookSubscriptions.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(WebhookSubscription row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.WebhookSubscriptions.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class WebhookDeliveryStore(OperationsDbContext db) : IWebhookDeliveryStore
{
    public Task<WebhookDelivery?> GetAsync(Guid deliveryId, CancellationToken ct = default) =>
        db.WebhookDeliveries.IgnoreQueryFilters().FirstOrDefaultAsync(d => d.DeliveryId == deliveryId, ct);

    public Task<WebhookDelivery?> FindByEventAsync(Guid orgId, Guid subscriptionId, string eventId, CancellationToken ct = default) =>
        db.WebhookDeliveries.IgnoreQueryFilters().FirstOrDefaultAsync(
            d => d.OrgId == orgId && d.SubscriptionId == subscriptionId && d.EventId == eventId, ct);

    public Task<List<WebhookDelivery>> ListForSubscriptionAsync(Guid orgId, Guid subscriptionId, int cap, CancellationToken ct = default) =>
        db.WebhookDeliveries.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId && d.SubscriptionId == subscriptionId)
            .OrderByDescending(d => d.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task<List<WebhookDelivery>> ListDueAsync(Guid orgId, int cap, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        return db.WebhookDeliveries.IgnoreQueryFilters()
            .Where(d => d.OrgId == orgId
                && (d.Status == DeliveryStatus.Pending || d.Status == DeliveryStatus.Failed)
                && (d.NextAttemptUtc == null || d.NextAttemptUtc <= now))
            .OrderBy(d => d.CreatedAtUtc).Take(cap).ToListAsync(ct);
    }

    public Task<List<WebhookDelivery>> ListDueAcrossOrgsAsync(int cap, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        return db.WebhookDeliveries.IgnoreQueryFilters()
            .Where(d => (d.Status == DeliveryStatus.Pending || d.Status == DeliveryStatus.Failed)
                && (d.NextAttemptUtc == null || d.NextAttemptUtc <= now))
            .OrderBy(d => d.CreatedAtUtc).Take(Math.Clamp(cap, 1, 500)).ToListAsync(ct);
    }

    public Task AddAsync(WebhookDelivery row, CancellationToken ct = default)
    {
        db.WebhookDeliveries.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(WebhookDelivery row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.WebhookDeliveries.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class PartnerCallbackStore(OperationsDbContext db) : IPartnerCallbackStore
{
    public Task<PartnerCallbackLog?> FindByKeyAsync(Guid orgId, Guid partnerId, string idempotencyKey, CancellationToken ct = default) =>
        db.PartnerCallbacks.IgnoreQueryFilters().FirstOrDefaultAsync(c =>
            c.OrgId == orgId && c.PartnerId == partnerId && c.IdempotencyKey == idempotencyKey, ct);

    public Task AddAsync(PartnerCallbackLog row, CancellationToken ct = default)
    {
        db.PartnerCallbacks.Add(row);
        return Task.CompletedTask;
    }

    public Task<List<PartnerCallbackLog>> ListForPartnerAsync(Guid orgId, Guid partnerId, int cap, CancellationToken ct = default) =>
        db.PartnerCallbacks.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.PartnerId == partnerId)
            .OrderByDescending(c => c.CreatedAtUtc).Take(cap).ToListAsync(ct);
}
