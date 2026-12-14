// M05: work-type catalog (REQ-PRC-01/04). Reads need catalog.read, writes catalog.manage,
// retirement catalog.retire. Retire never deletes: rows stay so old quotes reprint identically.

using DentalLab.Application.Audit;
using DentalLab.Application.Catalog.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Catalog;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Catalog;

public sealed class CatalogService(
    ICatalogStore items,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<Guid>> CreateItemAsync(
        MembershipContext ctx, string code, string name, string category, string unit,
        decimal basePrice, string currency, string? description, CancellationToken ct = default)
    {
        if (!ctx.Has("catalog.manage")) return Result<Guid>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<Guid>.Fail(writable.Error);
        var check = CheckItem(code, name, category, unit, basePrice, currency);
        if (check is not null) return Result<Guid>.Fail(check);
        code = code.Trim().ToUpperInvariant();
        if (await items.CodeExistsAsync(ctx.OrgId, code, null, ct))
            return Result<Guid>.Fail(Errors.Conflict("A catalog item with this code already exists."));

        var item = new CatalogItem
        {
            OrgId = ctx.OrgId, Code = code, Name = name.Trim(), Category = category.Trim(),
            Unit = unit.Trim().ToLowerInvariant(), BasePrice = basePrice,
            Currency = currency.Trim().ToUpperInvariant(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            CreatedAtUtc = clock.UtcNow
        };
        await items.AddAsync(item, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "catalog.item.created",
            "catalog-item", item.ItemId.ToString(), "success", detail: item.Code, ct: ct);
        return Result<Guid>.Ok(item.ItemId);
    }

    public async Task<Result> UpdateItemAsync(
        MembershipContext ctx, Guid itemId, string name, string category, string unit,
        decimal basePrice, string currency, string? description, CancellationToken ct = default)
    {
        if (!ctx.Has("catalog.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var item = await items.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("catalog-item", itemId.ToString()));
        // Code is immutable (quotes reference it); name/specs/pricing evolve.
        var check = CheckItem(item.Code, name, category, unit, basePrice, currency);
        if (check is not null) return Result.Fail(check);

        item.Name = name.Trim(); item.Category = category.Trim();
        item.Unit = unit.Trim().ToLowerInvariant(); item.BasePrice = basePrice;
        item.Currency = currency.Trim().ToUpperInvariant();
        item.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        await items.UpdateAsync(item, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Catalog item changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "catalog.item.updated",
            "catalog-item", itemId.ToString(), "success", detail: item.Code, ct: ct);
        return Result.Ok();
    }

    public async Task<Result> RetireItemAsync(
        MembershipContext ctx, Guid itemId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("catalog.retire")) return Result.Fail(Errors.Forbidden());
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 3)
            return Result.Fail(Errors.Validation("A reason is required."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var item = await items.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("catalog-item", itemId.ToString()));
        if (!item.IsActive) return Result.Ok();

        item.IsActive = false;
        await items.UpdateAsync(item, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "catalog.item.retired",
            "catalog-item", itemId.ToString(), "success", detail: item.Code, reason: reason.Trim(), ct: ct);
        return Result.Ok();
    }

    public async Task<Result> ReactivateItemAsync(
        MembershipContext ctx, Guid itemId, CancellationToken ct = default)
    {
        if (!ctx.Has("catalog.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var item = await items.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("catalog-item", itemId.ToString()));
        if (item.IsActive) return Result.Ok();

        item.IsActive = true;
        await items.UpdateAsync(item, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "catalog.item.reactivated",
            "catalog-item", itemId.ToString(), "success", detail: item.Code, ct: ct);
        return Result.Ok();
    }

    public async Task<Result<CatalogItemDetails>> GetItemAsync(
        MembershipContext ctx, Guid itemId, CancellationToken ct = default)
    {
        if (!ctx.Has("catalog.read")) return Result<CatalogItemDetails>.Fail(Errors.Forbidden());
        var item = await items.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result<CatalogItemDetails>.Fail(Errors.NotFound("catalog-item", itemId.ToString()));
        return Result<CatalogItemDetails>.Ok(ToDetails(item));
    }

    public async Task<Result<CatalogItemPage>> SearchItemsAsync(
        MembershipContext ctx, string? query, string? category, bool includeInactive,
        int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("catalog.read")) return Result<CatalogItemPage>.Fail(Errors.Forbidden());
        var result = await items.SearchAsync(ctx.OrgId, query, category, includeInactive,
            page <= 0 ? 1 : page, pageSize is < 1 or > 200 ? 50 : pageSize, ct);
        return Result<CatalogItemPage>.Ok(new CatalogItemPage(
            result.Items.Select(ToDetails).ToList(), result.Total));
    }

    /// <summary>Phase 45: clinic-safe catalog for the dentist order wizard.
    /// Active items only, no prices/currencies/descriptions — the portal must
    /// never see laboratory commercial data.</summary>
    public async Task<Result<IReadOnlyList<PortalCatalogItem>>> ListPortalItemsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.read") || ctx.PortalClinicId is null)
            return Result<IReadOnlyList<PortalCatalogItem>>.Fail(Errors.Forbidden());
        var result = await items.SearchAsync(ctx.OrgId, null, null, false, 1, 200, ct);
        return Result<IReadOnlyList<PortalCatalogItem>>.Ok(result.Items
            .Select(i => new PortalCatalogItem(i.ItemId, i.Code, i.Name, i.Category, i.Unit))
            .ToList());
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

    private static CatalogItemDetails ToDetails(CatalogItem i) => new(
        i.ItemId, i.Code, i.Name, i.Category, i.Unit, i.BasePrice, i.Currency, i.Description, i.IsActive);

    private static Error? CheckItem(
        string code, string name, string category, string unit, decimal basePrice, string currency)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Trim().Length is < 2 or > 32)
            return Errors.Validation("Item code is required (2-32 characters).");
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length is < 2 or > 200)
            return Errors.Validation("Item name is required (2-200 characters).");
        if (string.IsNullOrWhiteSpace(category) || category.Trim().Length is < 2 or > 100)
            return Errors.Validation("Category is required (2-100 characters).");
        if (string.IsNullOrWhiteSpace(unit) || unit.Trim().Length is < 1 or > 32)
            return Errors.Validation("Unit is required.");
        if (basePrice < 0 || basePrice > 999_999_999)
            return Errors.Validation("Base price must be between 0 and 999,999,999.");
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
            return Errors.Validation("Currency must be a 3-letter code.");
        return null;
    }
}
