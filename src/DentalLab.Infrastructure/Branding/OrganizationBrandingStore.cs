// Feature 40: EF implementation of the branding stores.

using DentalLab.Application.Branding.Ports;
using DentalLab.Domain.Branding;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Branding;

public sealed class OrganizationBrandingStore(OperationsDbContext db) : IOrganizationBrandingStore
{
    public Task<OrganizationBranding?> GetByOrgAsync(Guid orgId, CancellationToken ct = default) =>
        db.OrganizationBrandings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.OrgId == orgId, ct);

    public Task<OrganizationBrandingPublication?> GetPublicationAsync(Guid orgId, int version, CancellationToken ct = default) =>
        db.OrganizationBrandingPublications.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(p => p.OrgId == orgId && p.Version == version, ct);

    public Task<OrganizationBrandingPublication?> GetLatestPublicationAsync(Guid orgId, CancellationToken ct = default) =>
        db.OrganizationBrandingPublications.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId)
            .OrderByDescending(p => p.Version)
            .FirstOrDefaultAsync(ct);

    public Task<List<OrganizationBrandingPublication>> ListPublicationsAsync(Guid orgId, int take, CancellationToken ct = default) =>
        db.OrganizationBrandingPublications.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId)
            .OrderByDescending(p => p.Version)
            .Take(Math.Clamp(take, 1, 50)).ToListAsync(ct);

    public Task AddBrandingAsync(OrganizationBranding branding, CancellationToken ct = default)
    {
        db.OrganizationBrandings.Add(branding);
        return Task.CompletedTask;
    }

    public Task UpdateBrandingAsync(OrganizationBranding branding, CancellationToken ct = default)
    {
        if (db.Entry(branding).State == EntityState.Detached) db.OrganizationBrandings.Update(branding);
        return Task.CompletedTask;
    }

    public Task AddPublicationAsync(OrganizationBrandingPublication publication, CancellationToken ct = default)
    {
        db.OrganizationBrandingPublications.Add(publication);
        return Task.CompletedTask;
    }
}

public sealed class OrganizationDomainStore(OperationsDbContext db) : IOrganizationDomainStore
{
    public Task<OrganizationDomain?> GetAsync(Guid domainId, CancellationToken ct = default) =>
        db.OrganizationDomains.IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.DomainId == domainId, ct);

    public Task<OrganizationDomain?> GetByHostAsync(string hostLower, CancellationToken ct = default) =>
        db.OrganizationDomains.IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.HostLower == hostLower, ct);

    public Task<List<OrganizationDomain>> ListByOrgAsync(Guid orgId, CancellationToken ct = default) =>
        db.OrganizationDomains.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId)
            .OrderBy(d => d.HostLower).ToListAsync(ct);

    public Task AddAsync(OrganizationDomain domain, CancellationToken ct = default)
    {
        db.OrganizationDomains.Add(domain);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(OrganizationDomain domain, CancellationToken ct = default)
    {
        if (db.Entry(domain).State == EntityState.Detached) db.OrganizationDomains.Update(domain);
        return Task.CompletedTask;
    }
}
