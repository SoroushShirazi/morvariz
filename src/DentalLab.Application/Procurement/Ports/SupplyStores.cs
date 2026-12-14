// Batch90: supply ports (Application owns the seams, Infrastructure implements).

using DentalLab.Domain.Procurement;

namespace DentalLab.Application.Procurement.Ports;

public interface ISupplierProductStore
{
    Task<SupplierProduct?> GetAsync(Guid supplierProductId, CancellationToken ct = default);
    Task<List<SupplierProduct>> ListForSupplierAsync(Guid orgId, Guid supplierId, bool includeInactive, CancellationToken ct = default);
    Task<SupplierProduct?> FindByCodeAsync(Guid orgId, Guid supplierId, string supplierCode, CancellationToken ct = default);
    Task AddAsync(SupplierProduct row, CancellationToken ct = default);
    Task UpdateAsync(SupplierProduct row, CancellationToken ct = default);
}

public interface IReceivingDiscrepancyStore
{
    Task<List<ReceivingDiscrepancy>> ListForOrderAsync(Guid orgId, Guid orderId, CancellationToken ct = default);
    Task<List<ReceivingDiscrepancy>> ListForSupplierAsync(Guid orgId, Guid supplierId, int cap, CancellationToken ct = default);
    Task AddAsync(ReceivingDiscrepancy row, CancellationToken ct = default);
}
