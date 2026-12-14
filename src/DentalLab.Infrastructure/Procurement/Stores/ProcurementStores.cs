// G27: procurement store implementations (thin EF wrappers; guards live in ProcurementService).

using DentalLab.Application.Procurement.Ports;
using DentalLab.Domain.Procurement;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Procurement.Stores;

public sealed class SupplierStore(OperationsDbContext db) : ISupplierStore
{
    public async Task<Supplier?> GetAsync(Guid supplierId, CancellationToken ct = default) =>
        await db.Suppliers.IgnoreQueryFilters().SingleOrDefaultAsync(s => s.SupplierId == supplierId, ct);

    public async Task<SupplierPage> SearchAsync(Guid orgId, string? query, bool includeInactive,
        int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.Suppliers.IgnoreQueryFilters().AsNoTracking().Where(s => s.OrgId == orgId);
        if (!includeInactive) q = q.Where(s => s.IsActive);
        if (!string.IsNullOrWhiteSpace(query))
            q = q.Where(s => s.Name.Contains(query));
        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(s => s.Name).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new SupplierPage(items, total);
    }

    public async Task<bool> NameExistsAsync(Guid orgId, string name, Guid? excludeId, CancellationToken ct = default) =>
        await db.Suppliers.IgnoreQueryFilters().AsNoTracking().AnyAsync(
            s => s.OrgId == orgId && s.Name == name && (!excludeId.HasValue || s.SupplierId != excludeId.Value), ct);

    public async Task<bool> CodeExistsAsync(Guid orgId, string code, Guid? excludeId = null, CancellationToken ct = default) =>
        await db.Suppliers.IgnoreQueryFilters().AsNoTracking().AnyAsync(
            s => s.OrgId == orgId && s.Code == code && (!excludeId.HasValue || s.SupplierId != excludeId.Value), ct);

    public async Task AddAsync(Supplier supplier, CancellationToken ct = default) =>
        await db.Suppliers.AddAsync(supplier, ct);

    public Task UpdateAsync(Supplier supplier, CancellationToken ct = default)
    {
        db.Suppliers.Update(supplier);
        return Task.CompletedTask;
    }
}

public sealed class PurchaseRequestStore(OperationsDbContext db) : IPurchaseRequestStore
{
    public async Task<PurchaseRequest?> GetAsync(Guid requestId, CancellationToken ct = default) =>
        await db.PurchaseRequests.IgnoreQueryFilters().SingleOrDefaultAsync(r => r.RequestId == requestId, ct);

    public async Task<PurchaseRequestPage> SearchAsync(Guid orgId, string? status, Guid? itemId,
        int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.PurchaseRequests.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId);
        if (status is not null) q = q.Where(r => r.Status.ToString() == status);
        if (itemId.HasValue) q = q.Where(r => r.ItemId == itemId.Value);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(r => r.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PurchaseRequestPage(items, total);
    }

    public async Task AddAsync(PurchaseRequest request, CancellationToken ct = default) =>
        await db.PurchaseRequests.AddAsync(request, ct);

    public Task UpdateAsync(PurchaseRequest request, CancellationToken ct = default)
    {
        db.PurchaseRequests.Update(request);
        return Task.CompletedTask;
    }
}

public sealed class PurchaseOrderStore(OperationsDbContext db) : IPurchaseOrderStore
{
    public async Task<PurchaseOrder?> GetAsync(Guid orderId, CancellationToken ct = default) =>
        await db.PurchaseOrders.IgnoreQueryFilters().SingleOrDefaultAsync(o => o.OrderId == orderId, ct);

    public async Task<PurchaseOrderPage> SearchAsync(Guid orgId, string? status, Guid? supplierId,
        int page, int pageSize, CancellationToken ct = default, Guid? itemId = null)
    {
        var q = db.PurchaseOrders.IgnoreQueryFilters().AsNoTracking().Where(o => o.OrgId == orgId);
        if (status is not null) q = q.Where(o => o.Status.ToString() == status);
        if (supplierId.HasValue) q = q.Where(o => o.SupplierId == supplierId.Value);
        if (itemId.HasValue)
            q = q.Where(o => db.PurchaseOrderLines.IgnoreQueryFilters()
                .Any(l => l.OrgId == orgId && l.OrderId == o.OrderId && l.ItemId == itemId.Value));
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(o => o.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PurchaseOrderPage(items, total);
    }

    public async Task<PurchaseOrder?> FindByRequestAsync(Guid orgId, Guid requestId, CancellationToken ct = default) =>
        await db.PurchaseOrders.IgnoreQueryFilters()
            .FirstOrDefaultAsync(o => o.OrgId == orgId && o.RequestId == requestId, ct);

    public async Task<int> CountForNumberPrefixAsync(Guid orgId, string prefix, CancellationToken ct = default) =>
        await db.PurchaseOrders.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(o => o.OrgId == orgId && o.OrderNumber.StartsWith(prefix), ct);

    public async Task<bool> NumberExistsAsync(Guid orgId, string orderNumber, CancellationToken ct = default) =>
        await db.PurchaseOrders.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(o => o.OrgId == orgId && o.OrderNumber == orderNumber, ct);

    public async Task AddAsync(PurchaseOrder order, CancellationToken ct = default) =>
        await db.PurchaseOrders.AddAsync(order, ct);

    public Task UpdateAsync(PurchaseOrder order, CancellationToken ct = default)
    {
        db.PurchaseOrders.Update(order);
        return Task.CompletedTask;
    }
}

public sealed class PurchaseOrderLineStore(OperationsDbContext db) : IPurchaseOrderLineStore
{
    public async Task<PurchaseOrderLine?> GetAsync(Guid lineId, CancellationToken ct = default) =>
        await db.PurchaseOrderLines.IgnoreQueryFilters().SingleOrDefaultAsync(l => l.LineId == lineId, ct);

    public async Task<List<PurchaseOrderLine>> ListByOrderAsync(Guid orgId, Guid orderId, CancellationToken ct = default) =>
        await db.PurchaseOrderLines.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && l.OrderId == orderId)
            .OrderBy(l => l.CreatedAtUtc).ToListAsync(ct);

    public async Task AddAsync(PurchaseOrderLine line, CancellationToken ct = default) =>
        await db.PurchaseOrderLines.AddAsync(line, ct);

    public Task UpdateAsync(PurchaseOrderLine line, CancellationToken ct = default)
    {
        db.PurchaseOrderLines.Update(line);
        return Task.CompletedTask;
    }
}

public sealed class PurchaseOrderReceiptStore(OperationsDbContext db) : IPurchaseOrderReceiptStore
{
    public async Task<PurchaseOrderReceipt?> FindByMovementAsync(Guid orgId, Guid movementId, CancellationToken ct = default) =>
        await db.PurchaseOrderReceipts.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.OrgId == orgId && r.MovementId == movementId, ct);

    public async Task<List<PurchaseOrderReceipt>> ListByLineAsync(Guid orgId, Guid lineId, CancellationToken ct = default) =>
        await db.PurchaseOrderReceipts.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.LineId == lineId)
            .OrderBy(r => r.CreatedAtUtc).ToListAsync(ct);

    public async Task AddAsync(PurchaseOrderReceipt receipt, CancellationToken ct = default) =>
        await db.PurchaseOrderReceipts.AddAsync(receipt, ct);
}
