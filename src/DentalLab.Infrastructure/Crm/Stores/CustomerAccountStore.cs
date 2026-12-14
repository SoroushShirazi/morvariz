// Phase 36: thin EF store for customer account profiles and append-only history.
// Guards/authorization live in CustomerAccountService.

using DentalLab.Application.Crm.Ports;
using DentalLab.Domain.Crm;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Crm.Stores;

public sealed class CustomerAccountStore(OperationsDbContext db) : ICustomerAccountStore
{
    public Task<CustomerAccount?> GetAsync(Guid accountId, CancellationToken ct = default) =>
        db.CustomerAccounts.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.AccountId == accountId, ct);

    public Task<CustomerAccount?> GetByClinicAsync(Guid orgId, Guid clinicId,
        CancellationToken ct = default) =>
        db.CustomerAccounts.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.OrgId == orgId && a.ClinicId == clinicId, ct);

    public async Task<CustomerAccountPage> SearchAsync(Guid orgId, string? query,
        CustomerAccountStatus? status, int page, int pageSize, CancellationToken ct = default)
    {
        var accounts = db.CustomerAccounts.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId);
        if (status.HasValue) accounts = accounts.Where(a => a.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            accounts = accounts.Where(a =>
                (a.CustomerCode != null && a.CustomerCode.Contains(term))
                || db.Clinics.IgnoreQueryFilters().Any(c => c.OrgId == orgId
                    && c.ClinicId == a.ClinicId
                    && (c.Name.Contains(term)
                        || (c.ContactName != null && c.ContactName.Contains(term))
                        || (c.Email != null && c.Email.Contains(term))
                        || (c.Phone != null && c.Phone.Contains(term)))));
        }
        var total = await accounts.CountAsync(ct);
        var rows = await (from a in accounts
                          join c in db.Clinics.IgnoreQueryFilters().AsNoTracking()
                              on a.ClinicId equals c.ClinicId
                          where c.OrgId == orgId
                          orderby c.Name
                          select new CustomerAccountListRow(a, c))
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new CustomerAccountPage(rows, total);
    }

    public Task<bool> CodeExistsAsync(Guid orgId, string code, Guid? excludeAccountId = null,
        CancellationToken ct = default)
    {
        var normalized = code.ToLowerInvariant();
        return db.CustomerAccounts.IgnoreQueryFilters().AnyAsync(a => a.OrgId == orgId
            && a.CustomerCode != null && a.CustomerCode.ToLower() == normalized
            && (excludeAccountId == null || a.AccountId != excludeAccountId.Value), ct);
    }

    public async Task<List<CustomerAccountDuplicateRow>> SearchDuplicatesAsync(Guid orgId,
        string? code, string name, string? email, string? phone, Guid excludeAccountId,
        int cap, CancellationToken ct = default)
    {
        var codeLower = code?.ToLowerInvariant();
        var nameLower = name.ToLowerInvariant();
        var emailLower = email?.ToLowerInvariant();
        var phoneTrim = phone?.Trim();
        var query = from a in db.CustomerAccounts.IgnoreQueryFilters().AsNoTracking()
                    join c in db.Clinics.IgnoreQueryFilters().AsNoTracking()
                        on a.ClinicId equals c.ClinicId
                    where a.OrgId == orgId && c.OrgId == orgId
                        && a.AccountId != excludeAccountId
                        && ((codeLower != null && a.CustomerCode != null
                                && a.CustomerCode.ToLower() == codeLower)
                            || c.Name.ToLower() == nameLower
                            || (emailLower != null && c.Email != null
                                && c.Email.ToLower() == emailLower)
                            || (phoneTrim != null && c.Phone != null
                                && c.Phone == phoneTrim))
                    orderby c.Name
                    select new CustomerAccountDuplicateRow(a, c);
        return await query.Take(cap).ToListAsync(ct);
    }

    public Task AddAsync(CustomerAccount account, CancellationToken ct = default)
    {
        db.CustomerAccounts.Add(account);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(CustomerAccount account, CancellationToken ct = default)
    {
        if (db.Entry(account).State == EntityState.Detached)
            db.CustomerAccounts.Update(account);
        return Task.CompletedTask;
    }

    public Task<List<CustomerAccountEvent>> ListEventsAsync(Guid orgId, Guid accountId,
        int cap, CancellationToken ct = default) =>
        db.CustomerAccountEvents.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId && e.AccountId == accountId)
            .OrderByDescending(e => e.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddEventAsync(CustomerAccountEvent accountEvent, CancellationToken ct = default)
    {
        db.CustomerAccountEvents.Add(accountEvent);
        return Task.CompletedTask;
    }
}
