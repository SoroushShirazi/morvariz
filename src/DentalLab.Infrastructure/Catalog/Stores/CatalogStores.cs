// M05: catalog/pricing store implementations (thin EF wrappers; guards live in services).
// Reads use IgnoreQueryFilters + explicit org checks (defense in depth, M04 convention).

using DentalLab.Application.Catalog.Ports;
using DentalLab.Domain.Catalog;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Catalog.Stores;

public sealed class CatalogItemStore(OperationsDbContext db) : ICatalogStore
{
    public Task<CatalogItem?> GetAsync(Guid itemId, CancellationToken ct = default) =>
        db.CatalogItems.IgnoreQueryFilters().FirstOrDefaultAsync(i => i.ItemId == itemId, ct);

    public async Task<IReadOnlyList<CatalogItem>> GetManyAsync(
        Guid orgId, IReadOnlyCollection<Guid> itemIds, CancellationToken ct = default)
    {
        if (itemIds.Count == 0) return [];
        var ids = itemIds.Distinct().ToArray();
        return await db.CatalogItems.IgnoreQueryFilters()
            .Where(i => i.OrgId == orgId && ids.Contains(i.ItemId))
            .ToListAsync(ct);
    }

    public async Task<CatalogPage> SearchAsync(Guid orgId, string? query, string? category,
        bool includeInactive, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.CatalogItems.IgnoreQueryFilters().Where(i => i.OrgId == orgId);
        if (!includeInactive) q = q.Where(i => i.IsActive);
        if (!string.IsNullOrWhiteSpace(category)) q = q.Where(i => i.Category == category.Trim());
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim().ToUpperInvariant();
            q = q.Where(i => i.Code.Contains(term) || i.Name.Contains(query.Trim()));
        }
        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(i => i.Category).ThenBy(i => i.Code)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new CatalogPage(items, total);
    }

    public Task<bool> CodeExistsAsync(Guid orgId, string code, Guid? excludeId = null, CancellationToken ct = default) =>
        db.CatalogItems.IgnoreQueryFilters().AnyAsync(i => i.OrgId == orgId && i.Code == code &&
            (excludeId == null || i.ItemId != excludeId.Value), ct);

    public Task AddAsync(CatalogItem item, CancellationToken ct = default)
    {
        db.CatalogItems.Add(item);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(CatalogItem item, CancellationToken ct = default)
    {
        db.CatalogItems.Update(item);
        return Task.CompletedTask;
    }
}

public sealed class PriceListStore(OperationsDbContext db) : IPriceListStore
{
    public Task<PriceList?> GetAsync(Guid listId, CancellationToken ct = default) =>
        db.PriceLists.IgnoreQueryFilters().FirstOrDefaultAsync(l => l.ListId == listId, ct);

    public Task<List<PriceList>> ListByOrgAsync(Guid orgId, CancellationToken ct = default) =>
        db.PriceLists.IgnoreQueryFilters().Where(l => l.OrgId == orgId)
            .OrderBy(l => l.ValidFrom).ToListAsync(ct);

    public Task<bool> WindowOverlapsAsync(Guid orgId, DateOnly from, DateOnly to, Guid? excludeId = null, CancellationToken ct = default) =>
        db.PriceLists.IgnoreQueryFilters().AnyAsync(l => l.OrgId == orgId && l.IsActive &&
            l.ValidFrom <= to && from <= l.ValidTo &&
            (excludeId == null || l.ListId != excludeId.Value), ct);

    public Task AddAsync(PriceList list, CancellationToken ct = default)
    {
        db.PriceLists.Add(list);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(PriceList list, CancellationToken ct = default)
    {
        db.PriceLists.Update(list);
        return Task.CompletedTask;
    }

    public Task<PriceListItem?> GetItemAsync(Guid listId, Guid itemId, CancellationToken ct = default) =>
        db.PriceListItems.FirstOrDefaultAsync(r => r.ListId == listId && r.ItemId == itemId, ct);

    public Task<List<PriceListItem>> ListItemsAsync(Guid listId, CancellationToken ct = default) =>
        db.PriceListItems.Where(r => r.ListId == listId).ToListAsync(ct);

    public async Task UpsertItemAsync(PriceListItem row, CancellationToken ct = default)
    {
        var existing = await db.PriceListItems
            .FirstOrDefaultAsync(r => r.ListId == row.ListId && r.ItemId == row.ItemId, ct);
        if (existing is null) db.PriceListItems.Add(row);
        else existing.UnitPrice = row.UnitPrice;
    }

    public Task<ClinicPriceOverride?> GetOverrideAsync(Guid clinicId, Guid itemId, CancellationToken ct = default) =>
        db.ClinicPriceOverrides.IgnoreQueryFilters()
            .FirstOrDefaultAsync(o => o.ClinicId == clinicId && o.ItemId == itemId, ct);

    public Task<List<ClinicPriceOverride>> ListOverridesByClinicAsync(Guid orgId, Guid clinicId, CancellationToken ct = default) =>
        db.ClinicPriceOverrides.IgnoreQueryFilters()
            .Where(o => o.OrgId == orgId && o.ClinicId == clinicId).ToListAsync(ct);

    public async Task UpsertOverrideAsync(ClinicPriceOverride row, CancellationToken ct = default)
    {
        var existing = await db.ClinicPriceOverrides.IgnoreQueryFilters()
            .FirstOrDefaultAsync(o => o.ClinicId == row.ClinicId && o.ItemId == row.ItemId, ct);
        if (existing is null) db.ClinicPriceOverrides.Add(row);
        else
        {
            existing.UnitPrice = row.UnitPrice;
            existing.Note = row.Note;
            existing.UpdatedAtUtc = row.UpdatedAtUtc;
        }
    }
}
