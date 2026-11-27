// Batch89: customer stores (thin EF wrappers; rules live in services).

using DentalLab.Application.Crm.Ports;
using DentalLab.Domain.Crm;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Crm.Stores;

public sealed class ClinicContactStore(OperationsDbContext db) : IClinicContactStore
{
    public Task<ClinicContact?> GetAsync(Guid contactId, CancellationToken ct = default) =>
        db.ClinicContacts.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.ContactId == contactId, ct);

    public Task<List<ClinicContact>> ListForClinicAsync(Guid orgId, Guid clinicId, bool includeInactive, CancellationToken ct = default)
    {
        var q = db.ClinicContacts.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.ClinicId == clinicId);
        if (!includeInactive) q = q.Where(c => c.IsActive);
        return q.OrderBy(c => c.FullName).ThenBy(c => c.CreatedAtUtc).ToListAsync(ct);
    }

    public Task AddAsync(ClinicContact contact, CancellationToken ct = default)
    {
        db.ClinicContacts.Add(contact);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(ClinicContact contact, CancellationToken ct = default)
    {
        if (db.Entry(contact).State == EntityState.Detached) db.ClinicContacts.Update(contact);
        return Task.CompletedTask;
    }
}

public sealed class ClinicNoteStore(OperationsDbContext db) : IClinicNoteStore
{
    public Task<List<ClinicNote>> ListForClinicAsync(Guid orgId, Guid clinicId, int cap, CancellationToken ct = default) =>
        db.ClinicNotes.IgnoreQueryFilters().AsNoTracking()
            .Where(n => n.OrgId == orgId && n.ClinicId == clinicId)
            .OrderByDescending(n => n.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddAsync(ClinicNote note, CancellationToken ct = default)
    {
        db.ClinicNotes.Add(note);
        return Task.CompletedTask;
    }
}
