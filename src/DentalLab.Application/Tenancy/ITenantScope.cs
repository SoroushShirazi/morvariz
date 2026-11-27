// M03 foundation: ambient tenant scope (INV-001). Set once per logical operation
// (API middleware in M04, job payload in workers); read by persistence filters.
// Never populated from request bodies.

namespace DentalLab.Application.Tenancy;

public interface ITenantScope
{
    Guid? CurrentTenantId { get; }
    IDisposable BeginScope(Guid tenantId);
}
