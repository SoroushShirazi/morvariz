// Feature 40: persistence seam for organization branding + custom domains.
// Thin store; lifecycle, validation and verification live in the service.

using DentalLab.Domain.Branding;

namespace DentalLab.Application.Branding.Ports;

public interface IOrganizationBrandingStore
{
    Task<OrganizationBranding?> GetByOrgAsync(Guid orgId, CancellationToken ct = default);
    Task<OrganizationBrandingPublication?> GetPublicationAsync(Guid orgId, int version, CancellationToken ct = default);
    Task<OrganizationBrandingPublication?> GetLatestPublicationAsync(Guid orgId, CancellationToken ct = default);
    Task<List<OrganizationBrandingPublication>> ListPublicationsAsync(Guid orgId, int take, CancellationToken ct = default);
    Task AddBrandingAsync(OrganizationBranding branding, CancellationToken ct = default);
    Task UpdateBrandingAsync(OrganizationBranding branding, CancellationToken ct = default);
    Task AddPublicationAsync(OrganizationBrandingPublication publication, CancellationToken ct = default);
}

public interface IOrganizationDomainStore
{
    Task<OrganizationDomain?> GetAsync(Guid domainId, CancellationToken ct = default);
    Task<OrganizationDomain?> GetByHostAsync(string hostLower, CancellationToken ct = default);
    Task<List<OrganizationDomain>> ListByOrgAsync(Guid orgId, CancellationToken ct = default);
    Task AddAsync(OrganizationDomain domain, CancellationToken ct = default);
    Task UpdateAsync(OrganizationDomain domain, CancellationToken ct = default);
}
