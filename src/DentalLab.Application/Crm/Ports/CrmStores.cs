// M05: CRM ports (Application owns the seams, Infrastructure implements).
// Mutations participate in the caller's unit of work (single DbContext, ADR-0008 M04 amendment).

using DentalLab.Domain.Crm;

namespace DentalLab.Application.Crm.Ports;

public sealed record ClinicPage(IReadOnlyList<Clinic> Items, int Total);

public interface IClinicStore
{
    Task<Clinic?> GetAsync(Guid clinicId, CancellationToken ct = default);
    Task<ClinicPage> SearchAsync(Guid orgId, string? query, bool includeInactive,
        int page, int pageSize, CancellationToken ct = default);
    Task<bool> NameExistsAsync(Guid orgId, string name, Guid? excludeId = null, CancellationToken ct = default);
    Task AddAsync(Clinic clinic, CancellationToken ct = default);
    /// <summary>Marks the clinic for update with <paramref name="expectedRowVersion"/> as the
    /// EF original concurrency-token value, so the UPDATE itself is guarded
    /// (WHERE RowVersion = @expected). A lost race surfaces as
    /// ConcurrencyConflictException on save, never as a silent overwrite.</summary>
    Task UpdateAsync(Clinic clinic, byte[] expectedRowVersion, CancellationToken ct = default);
}

public interface IDentistStore
{
    Task<Dentist?> GetAsync(Guid dentistId, CancellationToken ct = default);
    Task<List<Dentist>> ListByClinicAsync(Guid orgId, Guid clinicId, bool includeInactive, CancellationToken ct = default);
    Task<Dictionary<Guid, int>> CountByClinicAsync(Guid orgId, CancellationToken ct = default);
    Task AddAsync(Dentist dentist, CancellationToken ct = default);
    Task UpdateAsync(Dentist dentist, CancellationToken ct = default);
}
