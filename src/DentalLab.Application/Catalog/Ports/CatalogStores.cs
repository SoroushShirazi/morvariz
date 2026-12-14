// M05: catalog/pricing ports. Price resolution order (REQ-PRC-02, REQ-CRM-02):
// clinic override → active price-list window covering the date → item base price.

using DentalLab.Domain.Catalog;

namespace DentalLab.Application.Catalog.Ports;

public sealed record CatalogPage(IReadOnlyList<CatalogItem> Items, int Total);

public interface ICatalogStore
{
    Task<CatalogItem?> GetAsync(Guid itemId, CancellationToken ct = default);

    /// <summary>MP12: batch lookup scoped to the tenant, used by the chart projection to
    /// avoid one read per case line. Unknown/foreign ids are simply absent.</summary>
    Task<IReadOnlyList<CatalogItem>> GetManyAsync(
        Guid orgId, IReadOnlyCollection<Guid> itemIds, CancellationToken ct = default);
    Task<CatalogPage> SearchAsync(Guid orgId, string? query, string? category,
        bool includeInactive, int page, int pageSize, CancellationToken ct = default);
    Task<bool> CodeExistsAsync(Guid orgId, string code, Guid? excludeId = null, CancellationToken ct = default);
    Task AddAsync(CatalogItem item, CancellationToken ct = default);
    Task UpdateAsync(CatalogItem item, CancellationToken ct = default);
}

public interface IPriceListStore
{
    Task<PriceList?> GetAsync(Guid listId, CancellationToken ct = default);
    Task<List<PriceList>> ListByOrgAsync(Guid orgId, CancellationToken ct = default);
    Task<bool> WindowOverlapsAsync(Guid orgId, DateOnly from, DateOnly to, Guid? excludeId = null, CancellationToken ct = default);
    Task AddAsync(PriceList list, CancellationToken ct = default);
    Task UpdateAsync(PriceList list, CancellationToken ct = default);
    Task<PriceListItem?> GetItemAsync(Guid listId, Guid itemId, CancellationToken ct = default);
    Task<List<PriceListItem>> ListItemsAsync(Guid listId, CancellationToken ct = default);
    Task UpsertItemAsync(PriceListItem row, CancellationToken ct = default);
    Task<ClinicPriceOverride?> GetOverrideAsync(Guid clinicId, Guid itemId, CancellationToken ct = default);
    Task<List<ClinicPriceOverride>> ListOverridesByClinicAsync(Guid orgId, Guid clinicId, CancellationToken ct = default);
    Task UpsertOverrideAsync(ClinicPriceOverride row, CancellationToken ct = default);
}
