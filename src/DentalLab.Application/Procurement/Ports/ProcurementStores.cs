// G27: procurement store seams (Application owns, Infrastructure implements).

using DentalLab.Domain.Procurement;

namespace DentalLab.Application.Procurement.Ports;

public sealed record SupplierPage(IReadOnlyList<Supplier> Items, int Total);
public sealed record PurchaseRequestPage(IReadOnlyList<PurchaseRequest> Items, int Total);
public sealed record PurchaseOrderPage(IReadOnlyList<PurchaseOrder> Items, int Total);

public interface ISupplierStore
{
    Task<Supplier?> GetAsync(Guid supplierId, CancellationToken ct = default);
    Task<SupplierPage> SearchAsync(Guid orgId, string? query, bool includeInactive,
        int page, int pageSize, CancellationToken ct = default);
    Task<bool> NameExistsAsync(Guid orgId, string name, Guid? excludeId, CancellationToken ct = default);
    Task<bool> CodeExistsAsync(Guid orgId, string code, Guid? excludeId = null, CancellationToken ct = default);
    Task AddAsync(Supplier supplier, CancellationToken ct = default);
    Task UpdateAsync(Supplier supplier, CancellationToken ct = default);
}

public interface IPurchaseRequestStore
{
    Task<PurchaseRequest?> GetAsync(Guid requestId, CancellationToken ct = default);
    Task<PurchaseRequestPage> SearchAsync(Guid orgId, string? status, Guid? itemId,
        int page, int pageSize, CancellationToken ct = default);
    Task AddAsync(PurchaseRequest request, CancellationToken ct = default);
    Task UpdateAsync(PurchaseRequest request, CancellationToken ct = default);
}

public interface IPurchaseOrderStore
{
    Task<PurchaseOrder?> GetAsync(Guid orderId, CancellationToken ct = default);
    Task<PurchaseOrderPage> SearchAsync(Guid orgId, string? status, Guid? supplierId,
        int page, int pageSize, CancellationToken ct = default, Guid? itemId = null);
    Task<PurchaseOrder?> FindByRequestAsync(Guid orgId, Guid requestId, CancellationToken ct = default);
    Task<int> CountForNumberPrefixAsync(Guid orgId, string prefix, CancellationToken ct = default);
    Task<bool> NumberExistsAsync(Guid orgId, string orderNumber, CancellationToken ct = default);
    Task AddAsync(PurchaseOrder order, CancellationToken ct = default);
    Task UpdateAsync(PurchaseOrder order, CancellationToken ct = default);
}

public interface IPurchaseOrderLineStore
{
    Task<PurchaseOrderLine?> GetAsync(Guid lineId, CancellationToken ct = default);
    Task<List<PurchaseOrderLine>> ListByOrderAsync(Guid orgId, Guid orderId, CancellationToken ct = default);
    Task AddAsync(PurchaseOrderLine line, CancellationToken ct = default);
    Task UpdateAsync(PurchaseOrderLine line, CancellationToken ct = default);
}

public interface IPurchaseOrderReceiptStore
{
    Task<PurchaseOrderReceipt?> FindByMovementAsync(Guid orgId, Guid movementId, CancellationToken ct = default);
    Task<List<PurchaseOrderReceipt>> ListByLineAsync(Guid orgId, Guid lineId, CancellationToken ct = default);
    Task AddAsync(PurchaseOrderReceipt receipt, CancellationToken ct = default);
}
