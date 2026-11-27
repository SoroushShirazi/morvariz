// M05: CRM store implementations (thin EF wrappers; guards live in CrmService).
// Reads use IgnoreQueryFilters + explicit org checks (defense in depth, M04 convention).

using DentalLab.Application.Crm.Ports;
using DentalLab.Domain.Crm;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Crm.Stores;

public sealed class ClinicStore(OperationsDbContext db) : IClinicStore
{
    public Task<Clinic?> GetAsync(Guid clinicId, CancellationToken ct = default) =>
        db.Clinics.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.ClinicId == clinicId, ct);

    public async Task<ClinicPage> SearchAsync(Guid orgId, string? query, bool includeInactive,
        int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.Clinics.IgnoreQueryFilters().Where(c => c.OrgId == orgId);
        if (!includeInactive) q = q.Where(c => c.IsActive);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(c => c.Name.Contains(term) ||
                (c.ContactName != null && c.ContactName.Contains(term)) ||
                (c.Email != null && c.Email.Contains(term)) ||
                (c.Phone != null && c.Phone.Contains(term)));
        }
        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(c => c.Name)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new ClinicPage(items, total);
    }

    public Task<bool> NameExistsAsync(Guid orgId, string name, Guid? excludeId = null, CancellationToken ct = default) =>
        db.Clinics.IgnoreQueryFilters().AnyAsync(c => c.OrgId == orgId && c.Name == name &&
            (excludeId == null || c.ClinicId != excludeId.Value), ct);

    public Task AddAsync(Clinic clinic, CancellationToken ct = default)
    {
        db.Clinics.Add(clinic);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Clinic clinic, byte[] expectedRowVersion, CancellationToken ct = default)
    {
        db.Clinics.Update(clinic);
        // The EF rowversion concurrency token is part of the UPDATE predicate; pin it
        // to the token the caller supplied (same pattern as RestorationDesignStore).
        db.Entry(clinic).Property(c => c.RowVersion).OriginalValue = expectedRowVersion;
        return Task.CompletedTask;
    }
}

public sealed class DentistStore(OperationsDbContext db) : IDentistStore
{
    public Task<Dentist?> GetAsync(Guid dentistId, CancellationToken ct = default) =>
        db.Dentists.IgnoreQueryFilters().FirstOrDefaultAsync(d => d.DentistId == dentistId, ct);

    public Task<List<Dentist>> ListByClinicAsync(Guid orgId, Guid clinicId, bool includeInactive, CancellationToken ct = default)
    {
        var q = db.Dentists.IgnoreQueryFilters().Where(d => d.OrgId == orgId && d.ClinicId == clinicId);
        if (!includeInactive) q = q.Where(d => d.IsActive);
        return q.OrderBy(d => d.FullName).ToListAsync(ct);
    }

    public Task<Dictionary<Guid, int>> CountByClinicAsync(Guid orgId, CancellationToken ct = default) =>
        db.Dentists.IgnoreQueryFilters().Where(d => d.OrgId == orgId)
            .GroupBy(d => d.ClinicId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

    public Task AddAsync(Dentist dentist, CancellationToken ct = default)
    {
        db.Dentists.Add(dentist);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Dentist dentist, CancellationToken ct = default)
    {
        db.Dentists.Update(dentist);
        return Task.CompletedTask;
    }
}
