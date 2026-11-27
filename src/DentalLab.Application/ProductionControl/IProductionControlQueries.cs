// Phase 29: read-only query port for the Production Control Tower. Implemented
// in Infrastructure with bounded, tenant-scoped projections over the
// authoritative case / production-task / quality-hold tables.

namespace DentalLab.Application.ProductionControl;

public interface IProductionControlQueries
{
    Task<ProductionControlOverview> GetOverviewAsync(ControlScope scope, CancellationToken ct = default);

    Task<ControlWorkItemPage> ListWorkItemsAsync(
        ControlScope scope, string state, string? search, int page, int pageSize,
        CancellationToken ct = default);

    Task<ControlCasePage> ListCasesAsync(
        ControlScope scope, string state, string? search, int page, int pageSize,
        CancellationToken ct = default);
}
