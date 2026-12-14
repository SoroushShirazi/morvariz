// Batch89: customer ports (Application owns the seams, Infrastructure implements).

using DentalLab.Domain.Crm;

namespace DentalLab.Application.Crm.Ports;

public interface IClinicContactStore
{
    Task<ClinicContact?> GetAsync(Guid contactId, CancellationToken ct = default);
    Task<List<ClinicContact>> ListForClinicAsync(Guid orgId, Guid clinicId, bool includeInactive, CancellationToken ct = default);
    Task AddAsync(ClinicContact contact, CancellationToken ct = default);
    Task UpdateAsync(ClinicContact contact, CancellationToken ct = default);
}

public interface IClinicNoteStore
{
    Task<List<ClinicNote>> ListForClinicAsync(Guid orgId, Guid clinicId, int cap, CancellationToken ct = default);
    Task AddAsync(ClinicNote note, CancellationToken ct = default);
}
