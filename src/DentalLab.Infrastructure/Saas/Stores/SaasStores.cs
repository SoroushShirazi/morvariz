// Batch96: SaaS stores (thin EF wrappers; rules live in services).
// Org-pinned reads via IgnoreQueryFilters + explicit OrgId predicates so the
// cross-org path stays blind-404 at the service layer.

using DentalLab.Application.Saas.Ports;
using DentalLab.Domain.Saas;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Saas.Stores;

public sealed class TenantRegistryStore(OperationsDbContext db) : ITenantRegistryStore
{
    public Task<TenantRegistry?> GetAsync(Guid orgId, CancellationToken ct = default) =>
        db.TenantRegistries.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.OrgId == orgId, ct);

    public Task<List<TenantRegistry>> ListAsync(int cap, CancellationToken ct = default) =>
        db.TenantRegistries.IgnoreQueryFilters().AsNoTracking()
            .OrderByDescending(r => r.CreatedAtUtc).Take(Math.Clamp(cap, 1, 1000)).ToListAsync(ct);

    public Task AddAsync(TenantRegistry row, CancellationToken ct = default)
    {
        db.TenantRegistries.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(TenantRegistry row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.TenantRegistries.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class SaasSubscriptionStore(OperationsDbContext db) : ISaasSubscriptionStore
{
    public Task<SaasSubscription?> GetAsync(Guid subscriptionId, CancellationToken ct = default) =>
        db.SaasSubscriptions.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.SubscriptionId == subscriptionId, ct);

    public Task<List<SaasSubscription>> ListByOrgAsync(Guid orgId, CancellationToken ct = default) =>
        db.SaasSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId).OrderBy(s => s.Revision).ToListAsync(ct);

    public Task<int> MaxRevisionAsync(Guid orgId, CancellationToken ct = default) =>
        db.SaasSubscriptions.IgnoreQueryFilters().Where(s => s.OrgId == orgId)
            .Select(s => (int?)s.Revision).MaxAsync(ct)
            .ContinueWith(t => t.Result ?? 0, ct);

    public Task<SaasSubscription?> FindByProviderRefAsync(string providerRef, CancellationToken ct = default) =>
        db.SaasSubscriptions.IgnoreQueryFilters()
            .Where(s => s.ProviderRef == providerRef)
            .OrderByDescending(s => s.Revision)
            .FirstOrDefaultAsync(ct);

    public Task<SaasSubscription?> FindByExternalRefAsync(string externalRef, CancellationToken ct = default) =>
        db.SaasSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.ExternalRef == externalRef)
            .OrderByDescending(s => s.Revision)
            .FirstOrDefaultAsync(ct);

    public async Task<List<SaasSubscription>> ListCurrentAsync(int cap, CancellationToken ct = default)
    {
        // Highest revision per tenant FIRST (all statuses), then return those
        // rows. Filtering to usable statuses before grouping would return a
        // superseded Active row after a cancellation/suspension and let the
        // monitor renew a cancelled tenant forever.
        var latest = db.SaasSubscriptions.IgnoreQueryFilters()
            .GroupBy(s => s.OrgId)
            .Select(g => new { OrgId = g.Key, Revision = g.Max(x => x.Revision) });
        var query = from s in db.SaasSubscriptions.IgnoreQueryFilters().AsNoTracking()
                    join l in latest on new { s.OrgId, s.Revision } equals new { l.OrgId, l.Revision }
                    select s;
        return await query
            .OrderBy(s => s.CreatedAtUtc)
            .Take(Math.Clamp(cap, 1, 1000))
            .ToListAsync(ct);
    }

    public Task AddAsync(SaasSubscription row, CancellationToken ct = default)
    {
        db.SaasSubscriptions.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(SaasSubscription row, CancellationToken ct = default)
    {
        var tracked = db.ChangeTracker.Entries<SaasSubscription>()
            .FirstOrDefault(e => e.Entity.SubscriptionId == row.SubscriptionId);
        if (tracked is not null) db.Entry(tracked.Entity).CurrentValues.SetValues(row);
        else if (db.Entry(row).State == EntityState.Detached) db.SaasSubscriptions.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class EntitlementOverrideStore(OperationsDbContext db) : IEntitlementOverrideStore
{
    public Task<List<TenantEntitlementOverride>> ListByOrgAsync(Guid orgId, CancellationToken ct = default) =>
        db.EntitlementOverrides.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.OrgId == orgId).OrderBy(o => o.FeatureKey).ToListAsync(ct);

    public Task<TenantEntitlementOverride?> FindAsync(Guid orgId, string featureKey, CancellationToken ct = default) =>
        db.EntitlementOverrides.IgnoreQueryFilters()
            .FirstOrDefaultAsync(o => o.OrgId == orgId && o.FeatureKey == featureKey, ct);

    public Task AddAsync(TenantEntitlementOverride row, CancellationToken ct = default)
    {
        db.EntitlementOverrides.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(TenantEntitlementOverride row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.EntitlementOverrides.Update(row);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(TenantEntitlementOverride row, CancellationToken ct = default)
    {
        db.EntitlementOverrides.Remove(row);
        return Task.CompletedTask;
    }
}

public sealed class ExportManifestStore(OperationsDbContext db) : IExportManifestStore
{
    public Task<TenantExportManifest?> GetAsync(Guid exportId, CancellationToken ct = default) =>
        db.ExportManifests.IgnoreQueryFilters().FirstOrDefaultAsync(e => e.ExportId == exportId, ct);

    public Task<List<TenantExportManifest>> ListByOrgAsync(Guid orgId, CancellationToken ct = default) =>
        db.ExportManifests.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId).OrderByDescending(e => e.CreatedAtUtc).ToListAsync(ct);

    public Task AddAsync(TenantExportManifest row, CancellationToken ct = default)
    {
        db.ExportManifests.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(TenantExportManifest row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.ExportManifests.Update(row);
        return Task.CompletedTask;
    }
}
