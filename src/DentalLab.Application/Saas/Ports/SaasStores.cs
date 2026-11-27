// Batch96: SaaS store contracts (thin EF wrappers live in Infrastructure;
// rules live in services). All reads are org-pinned; cross-org is blind 404.

using DentalLab.Domain.Saas;

namespace DentalLab.Application.Saas.Ports;

public interface ITenantRegistryStore
{
    Task<TenantRegistry?> GetAsync(Guid orgId, CancellationToken ct = default);
    Task<List<TenantRegistry>> ListAsync(int cap, CancellationToken ct = default);
    Task AddAsync(TenantRegistry row, CancellationToken ct = default);
    Task UpdateAsync(TenantRegistry row, CancellationToken ct = default);
}

public interface ISaasSubscriptionStore
{
    Task<SaasSubscription?> GetAsync(Guid subscriptionId, CancellationToken ct = default);
    Task<List<SaasSubscription>> ListByOrgAsync(Guid orgId, CancellationToken ct = default);
    Task<int> MaxRevisionAsync(Guid orgId, CancellationToken ct = default);
    Task<SaasSubscription?> FindByProviderRefAsync(string providerRef, CancellationToken ct = default);
    Task<SaasSubscription?> FindByExternalRefAsync(string externalRef, CancellationToken ct = default);
    Task<List<SaasSubscription>> ListCurrentAsync(int cap, CancellationToken ct = default);
    Task AddAsync(SaasSubscription row, CancellationToken ct = default);
    Task UpdateAsync(SaasSubscription row, CancellationToken ct = default);
}

public interface IEntitlementOverrideStore
{
    Task<List<TenantEntitlementOverride>> ListByOrgAsync(Guid orgId, CancellationToken ct = default);
    Task<TenantEntitlementOverride?> FindAsync(Guid orgId, string featureKey, CancellationToken ct = default);
    Task AddAsync(TenantEntitlementOverride row, CancellationToken ct = default);
    Task UpdateAsync(TenantEntitlementOverride row, CancellationToken ct = default);
    Task DeleteAsync(TenantEntitlementOverride row, CancellationToken ct = default);
}

public interface IExportManifestStore
{
    Task<TenantExportManifest?> GetAsync(Guid exportId, CancellationToken ct = default);
    Task<List<TenantExportManifest>> ListByOrgAsync(Guid orgId, CancellationToken ct = default);
    Task AddAsync(TenantExportManifest row, CancellationToken ct = default);
    Task UpdateAsync(TenantExportManifest row, CancellationToken ct = default);
}
