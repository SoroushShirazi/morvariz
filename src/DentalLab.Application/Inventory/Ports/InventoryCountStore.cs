// Phase 33 Stage 6: cycle count persistence seams. A session stores only a
// snapshot and count entries; stock remains owned by StockMovement.

using DentalLab.Domain.Inventory;

namespace DentalLab.Application.Inventory.Ports;

public sealed record CountPage(IReadOnlyList<InventoryCountSession> Items, int Total);

public interface IInventoryCountStore
{
    Task<InventoryCountSession?> GetAsync(Guid countId, CancellationToken ct = default);
    Task<CountPage> SearchAsync(Guid orgId, string? status, Guid? locationId,
        int page, int pageSize, CancellationToken ct = default);
    Task AddAsync(InventoryCountSession session, CancellationToken ct = default);
    Task UpdateAsync(InventoryCountSession session, CancellationToken ct = default);
    Task<List<InventoryCountLine>> ListLinesAsync(Guid orgId, Guid countId,
        CancellationToken ct = default);
    Task<InventoryCountLine?> GetLineAsync(Guid orgId, Guid countId, Guid lineId,
        CancellationToken ct = default);
    Task AddLineAsync(InventoryCountLine line, CancellationToken ct = default);
    Task UpdateLineAsync(InventoryCountLine line, CancellationToken ct = default);
}
