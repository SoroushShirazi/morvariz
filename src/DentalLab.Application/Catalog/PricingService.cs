// M05: effective-dated price lists + clinic overrides (REQ-PRC-02, REQ-CRM-02).
// Single active window per org is enforced (overlap → 409). Resolution order:
// clinic override → active list covering the date → item base price, always with basis.

using DentalLab.Application.Audit;
using DentalLab.Application.Catalog.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Catalog;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Catalog;

public sealed class PricingService(
    IPriceListStore lists,
    ICatalogStore items,
    IClinicStore clinics,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<Guid>> CreateListAsync(
        MembershipContext ctx, string name, string currency, DateOnly validFrom, DateOnly validTo,
        bool allowOverlap = false, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result<Guid>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<Guid>.Fail(writable.Error);
        name = (name ?? string.Empty).Trim();
        if (name.Length < 2 || name.Length > 200)
            return Result<Guid>.Fail(Errors.Validation("Price list name is required (2-200 characters)."));
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
            return Result<Guid>.Fail(Errors.Validation("Currency must be a 3-letter code."));
        if (validFrom > validTo)
            return Result<Guid>.Fail(Errors.Validation("Valid-from must be on or before valid-to."));
        // Feature 42: overlapping windows are allowed for clinic-scoped
        // (organization-specific) lists; the commercial engine resolves them
        // deterministically (assignment → legacy covering list ordered by ValidFrom).
        if (!allowOverlap && await lists.WindowOverlapsAsync(ctx.OrgId, validFrom, validTo, null, ct))
            return Result<Guid>.Fail(Errors.Conflict("Another active price list already covers this period."));

        var list = new PriceList
        {
            OrgId = ctx.OrgId, Name = name, Currency = currency.Trim().ToUpperInvariant(),
            ValidFrom = validFrom, ValidTo = validTo, CreatedAtUtc = clock.UtcNow
        };
        await lists.AddAsync(list, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "pricing.list.created",
            "price-list", list.ListId.ToString(), "success", detail: list.Name, ct: ct);
        return Result<Guid>.Ok(list.ListId);
    }

    public async Task<Result> DeactivateListAsync(
        MembershipContext ctx, Guid listId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result.Fail(Errors.Forbidden());
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 3)
            return Result.Fail(Errors.Validation("A reason is required."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var list = await lists.GetAsync(listId, ct);
        if (list is null || list.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("price-list", listId.ToString()));
        if (!list.IsActive) return Result.Ok();

        list.IsActive = false;
        await lists.UpdateAsync(list, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "pricing.list.deactivated",
            "price-list", listId.ToString(), "success", reason: reason.Trim(), ct: ct);
        return Result.Ok();
    }

    public async Task<Result> SetListPriceAsync(
        MembershipContext ctx, Guid listId, Guid itemId, decimal unitPrice, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var list = await lists.GetAsync(listId, ct);
        if (list is null || list.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("price-list", listId.ToString()));
        if (!list.IsActive)
            return Result.Fail(Errors.Validation("Prices cannot be set on a deactivated price list."));
        var item = await items.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("catalog-item", itemId.ToString()));
        if (!item.IsActive)
            return Result.Fail(Errors.Validation("Prices cannot be set for a retired catalog item."));
        if (!string.Equals(item.Currency, list.Currency, StringComparison.OrdinalIgnoreCase))
            return Result.Fail(Errors.Validation("Item currency must match the price list currency."));
        if (unitPrice < 0 || unitPrice > 999_999_999)
            return Result.Fail(Errors.Validation("Unit price must be between 0 and 999,999,999."));

        await lists.UpsertItemAsync(new PriceListItem { ListId = listId, ItemId = itemId, UnitPrice = unitPrice }, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "pricing.list-price.set",
            "price-list", listId.ToString(), "success", detail: $"{item.Code}={unitPrice}", ct: ct);
        return Result.Ok();
    }

    public async Task<Result> SetClinicOverrideAsync(
        MembershipContext ctx, Guid clinicId, Guid itemId, decimal unitPrice, string? note,
        CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        if (!clinic.IsActive)
            return Result.Fail(Errors.Validation("Overrides cannot be set for a deactivated clinic."));
        var item = await items.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("catalog-item", itemId.ToString()));
        if (!item.IsActive)
            return Result.Fail(Errors.Validation("Overrides cannot be set for a retired catalog item."));
        if (unitPrice < 0 || unitPrice > 999_999_999)
            return Result.Fail(Errors.Validation("Unit price must be between 0 and 999,999,999."));

        var now = clock.UtcNow;
        var existing = await lists.GetOverrideAsync(clinicId, itemId, ct);
        if (existing is null)
            await lists.UpsertOverrideAsync(new ClinicPriceOverride
            {
                ClinicId = clinicId, ItemId = itemId, OrgId = ctx.OrgId,
                UnitPrice = unitPrice, Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
                CreatedAtUtc = now, UpdatedAtUtc = now
            }, ct);
        else
        {
            existing.UnitPrice = unitPrice;
            existing.Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
            existing.UpdatedAtUtc = now;
            await lists.UpsertOverrideAsync(existing, ct);
        }
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "pricing.override.set",
            "clinic", clinicId.ToString(), "success", detail: $"{item.Code}={unitPrice}", ct: ct);
        return Result.Ok();
    }

    public async Task<Result<EffectivePrice>> GetEffectivePriceAsync(
        MembershipContext ctx, Guid itemId, Guid? clinicId, DateOnly? on, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.read") && !ctx.Has("catalog.read"))
            return Result<EffectivePrice>.Fail(Errors.Forbidden());
        var item = await items.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result<EffectivePrice>.Fail(Errors.NotFound("catalog-item", itemId.ToString()));
        var date = on ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        if (clinicId.HasValue)
        {
            var clinic = await clinics.GetAsync(clinicId.Value, ct);
            if (clinic is null || clinic.OrgId != ctx.OrgId)
                return Result<EffectivePrice>.Fail(Errors.NotFound("clinic", clinicId.Value.ToString()));
            var overrideRow = await lists.GetOverrideAsync(clinicId.Value, itemId, ct);
            if (overrideRow is not null)
                return Result<EffectivePrice>.Ok(new EffectivePrice(itemId, overrideRow.UnitPrice,
                    item.Currency, $"override (clinic {clinic.Name})", null, true));
        }

        var covering = (await lists.ListByOrgAsync(ctx.OrgId, ct))
            .Where(l => l.IsActive && l.ValidFrom <= date && date <= l.ValidTo)
            .OrderBy(l => l.ValidFrom)
            .ToList();
        foreach (var list in covering)
        {
            var row = await lists.GetItemAsync(list.ListId, itemId, ct);
            if (row is not null)
                return Result<EffectivePrice>.Ok(new EffectivePrice(itemId, row.UnitPrice,
                    list.Currency, $"list {list.Name}", list.ListId, false));
        }
        return Result<EffectivePrice>.Ok(new EffectivePrice(itemId, item.BasePrice,
            item.Currency, "base price", null, false));
    }

    public async Task<Result<IReadOnlyList<PriceListDetails>>> ListListsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.read")) return Result<IReadOnlyList<PriceListDetails>>.Fail(Errors.Forbidden());
        var rows = await lists.ListByOrgAsync(ctx.OrgId, ct);
        return Result<IReadOnlyList<PriceListDetails>>.Ok(rows
            .Select(l => new PriceListDetails(l.ListId, l.Name, l.Currency, l.ValidFrom, l.ValidTo, l.IsActive))
            .ToList());
    }

    public async Task<Result<IReadOnlyList<ClinicOverrideDetails>>> ListClinicOverridesAsync(
        MembershipContext ctx, Guid clinicId, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.read")) return Result<IReadOnlyList<ClinicOverrideDetails>>.Fail(Errors.Forbidden());
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<ClinicOverrideDetails>>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var rows = await lists.ListOverridesByClinicAsync(ctx.OrgId, clinicId, ct);
        var details = new List<ClinicOverrideDetails>();
        foreach (var row in rows)
        {
            var item = await items.GetAsync(row.ItemId, ct);
            if (item is null) continue;
            details.Add(new ClinicOverrideDetails(clinicId, row.ItemId, item.Code, item.Name, row.UnitPrice, row.Note));
        }
        return Result<IReadOnlyList<ClinicOverrideDetails>>.Ok(details);
    }

    public async Task<Result<IReadOnlyList<PriceListItemDetails>>> ListPricesAsync(        MembershipContext ctx, Guid listId, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.read")) return Result<IReadOnlyList<PriceListItemDetails>>.Fail(Errors.Forbidden());
        var list = await lists.GetAsync(listId, ct);
        if (list is null || list.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<PriceListItemDetails>>.Fail(Errors.NotFound("price-list", listId.ToString()));
        var rows = await lists.ListItemsAsync(listId, ct);
        var details = new List<PriceListItemDetails>();
        foreach (var row in rows)
        {
            var item = await items.GetAsync(row.ItemId, ct);
            if (item is null) continue;
            details.Add(new PriceListItemDetails(row.ItemId, item.Code, item.Name, row.UnitPrice));
        }
        return Result<IReadOnlyList<PriceListItemDetails>>.Ok(details);
    }

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }
}
