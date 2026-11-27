// Batch90: supply stores (thin EF wrappers; rules live in services).

using DentalLab.Application.Procurement.Ports;
using DentalLab.Domain.Procurement;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Procurement.Stores;

public sealed class SupplierProductStore(OperationsDbContext db) : ISupplierProductStore
{
    public Task<SupplierProduct?> GetAsync(Guid supplierProductId, CancellationToken ct = default) =>
        db.SupplierProducts.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.SupplierProductId == supplierProductId, ct);

    public Task<List<SupplierProduct>> ListForSupplierAsync(Guid orgId, Guid supplierId, bool includeInactive, CancellationToken ct = default)
    {
        var q = db.SupplierProducts.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId && s.SupplierId == supplierId);
        if (!includeInactive) q = q.Where(s => s.IsActive);
        return q.OrderBy(s => s.SupplierCode).ThenBy(s => s.CreatedAtUtc).ToListAsync(ct);
    }

    public Task<SupplierProduct?> FindByCodeAsync(Guid orgId, Guid supplierId, string supplierCode, CancellationToken ct = default) =>
        db.SupplierProducts.IgnoreQueryFilters().FirstOrDefaultAsync(
            s => s.OrgId == orgId && s.SupplierId == supplierId && s.SupplierCode == supplierCode, ct);

    public Task AddAsync(SupplierProduct row, CancellationToken ct = default)
    {
        db.SupplierProducts.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(SupplierProduct row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.SupplierProducts.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class ReceivingDiscrepancyStore(OperationsDbContext db) : IReceivingDiscrepancyStore
{
    public Task<List<ReceivingDiscrepancy>> ListForOrderAsync(Guid orgId, Guid orderId, CancellationToken ct = default) =>
        db.ReceivingDiscrepancies.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId && d.OrderId == orderId)
            .OrderBy(d => d.CreatedAtUtc).ToListAsync(ct);

    public Task<List<ReceivingDiscrepancy>> ListForSupplierAsync(Guid orgId, Guid supplierId, int cap, CancellationToken ct = default) =>
        db.ReceivingDiscrepancies.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId && db.PurchaseOrders.IgnoreQueryFilters()
                .Any(o => o.OrgId == orgId && o.OrderId == d.OrderId && o.SupplierId == supplierId))
            .OrderByDescending(d => d.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddAsync(ReceivingDiscrepancy row, CancellationToken ct = default)
    {
        db.ReceivingDiscrepancies.Add(row);
        return Task.CompletedTask;
    }
}
