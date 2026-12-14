// Phase 36: customer account ports. The store joins the authoritative Clinic
// row for display but never copies clinic identity into the account table.

using DentalLab.Domain.Crm;

namespace DentalLab.Application.Crm.Ports;

public sealed record CustomerAccountListRow(CustomerAccount Account, Clinic Clinic);

public sealed record CustomerAccountPage(IReadOnlyList<CustomerAccountListRow> Items, int Total);

public sealed record CustomerAccountDuplicateRow(CustomerAccount Account, Clinic Clinic);

public interface ICustomerAccountStore
{
    Task<CustomerAccount?> GetAsync(Guid accountId, CancellationToken ct = default);
    Task<CustomerAccount?> GetByClinicAsync(Guid orgId, Guid clinicId, CancellationToken ct = default);
    Task<CustomerAccountPage> SearchAsync(Guid orgId, string? query,
        CustomerAccountStatus? status, int page, int pageSize, CancellationToken ct = default);
    Task<bool> CodeExistsAsync(Guid orgId, string code, Guid? excludeAccountId = null,
        CancellationToken ct = default);
    Task<List<CustomerAccountDuplicateRow>> SearchDuplicatesAsync(Guid orgId,
        string? code, string name, string? email, string? phone, Guid excludeAccountId,
        int cap, CancellationToken ct = default);
    Task AddAsync(CustomerAccount account, CancellationToken ct = default);
    Task UpdateAsync(CustomerAccount account, CancellationToken ct = default);
    Task<List<CustomerAccountEvent>> ListEventsAsync(Guid orgId, Guid accountId,
        int cap, CancellationToken ct = default);
    Task AddEventAsync(CustomerAccountEvent accountEvent, CancellationToken ct = default);
}
