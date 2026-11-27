// Phase 33 disposal application seam.

using DentalLab.Domain.Inventory;

namespace DentalLab.Application.Inventory.Ports;

public interface IInventoryDisposalStore
{
    Task<InventoryDisposal?> FindByOpKeyAsync(Guid orgId, string opKey,
        CancellationToken ct = default);
    Task<List<InventoryDisposal>> ListByLotAsync(Guid orgId, Guid lotId, int cap,
        CancellationToken ct = default);
    Task AddAsync(InventoryDisposal disposal, CancellationToken ct = default);
}
