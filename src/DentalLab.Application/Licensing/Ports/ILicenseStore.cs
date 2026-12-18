// Application port (module-local contract lives under a Ports namespace).

using DentalLab.Domain.Licensing;

namespace DentalLab.Application.Licensing.Ports;

public interface ILicenseStore
{
    Task<License?> GetAsync(Guid licenseId, CancellationToken ct = default);
    Task<List<License>> ListByOrgAsync(Guid orgId, CancellationToken ct = default);
    Task<List<License>> ListAsync(Guid? orgId, int cap, CancellationToken ct = default);
    Task AddAsync(License row, CancellationToken ct = default);
    Task UpdateAsync(License row, CancellationToken ct = default);
}
