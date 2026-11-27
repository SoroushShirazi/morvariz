// Batch85: internal product directory. Products are organization-curated
// references to externally identified items — names/codes stored verbatim,
// never invented, never compatibility-checked. The optional InternalItemId
// links to the org's own inventory identity without replacing the external one.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Knowledge.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Knowledge;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Knowledge;

public sealed record KnowledgeProductDetails(
    Guid ProductId, Guid ManufacturerId, string ManufacturerName, string Name,
    string? Family, string? ProductCode, string? CatalogNumber, string Category,
    string? Description, string? DeclaredForm, string? DeclaredDimensions,
    Guid? InternalItemId, bool IsActive,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed class ProductService(
    IKnowledgeProductStore productStore,
    IManufacturerStore manufacturers,
    IInventoryItemStore items,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static string? BlankToNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    public async Task<Result<IReadOnlyList<KnowledgeProductDetails>>> SearchAsync(
        MembershipContext ctx, string? query, string? category, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.read")) return Result<IReadOnlyList<KnowledgeProductDetails>>.Fail(Errors.Forbidden());
        query = BlankToNull(query);
        if (query is not null && query.Length > 100)
            return Result<IReadOnlyList<KnowledgeProductDetails>>.Fail(Errors.Validation("Search is limited to 100 characters."));
        category = BlankToNull(category);
        if (category is not null && category.Length > 64)
            return Result<IReadOnlyList<KnowledgeProductDetails>>.Fail(Errors.Validation("Category is limited to 64 characters."));
        var rows = await productStore.SearchAsync(ctx.OrgId, query, category, 50, ct);
        return Result<IReadOnlyList<KnowledgeProductDetails>>.Ok(await ToDetailsAsync(ctx.OrgId, rows, ct));
    }

    public async Task<Result<IReadOnlyList<KnowledgeProductDetails>>> ListByManufacturerAsync(
        MembershipContext ctx, Guid manufacturerId, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.read")) return Result<IReadOnlyList<KnowledgeProductDetails>>.Fail(Errors.Forbidden());
        var m = await manufacturers.GetAsync(manufacturerId, ct);
        if (m is null || m.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<KnowledgeProductDetails>>.Fail(Errors.NotFound("manufacturer", manufacturerId.ToString()));
        var rows = await productStore.ListByManufacturerAsync(ctx.OrgId, manufacturerId, ct);
        return Result<IReadOnlyList<KnowledgeProductDetails>>.Ok(await ToDetailsAsync(ctx.OrgId, rows, ct));
    }

    public async Task<Result<KnowledgeProductDetails>> GetAsync(
        MembershipContext ctx, Guid productId, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.read")) return Result<KnowledgeProductDetails>.Fail(Errors.Forbidden());
        var row = await productStore.GetAsync(productId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<KnowledgeProductDetails>.Fail(Errors.NotFound("product", productId.ToString()));
        return Result<KnowledgeProductDetails>.Ok((await ToDetailsAsync(ctx.OrgId, [row], ct)).Single());
    }

    public async Task<Result<KnowledgeProductDetails>> CreateAsync(
        MembershipContext ctx, Guid manufacturerId, string name, string? family,
        string? productCode, string? catalogNumber, string? category, string? description,
        string? declaredForm, string? declaredDimensions, Guid? internalItemId, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.manage")) return Result<KnowledgeProductDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<KnowledgeProductDetails>.Fail(writable.Error);
        var m = await manufacturers.GetAsync(manufacturerId, ct);
        if (m is null || m.OrgId != ctx.OrgId)
            return Result<KnowledgeProductDetails>.Fail(Errors.NotFound("manufacturer", manufacturerId.ToString()));
        name = (name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 200)
            return Result<KnowledgeProductDetails>.Fail(Errors.Validation("Product name is required (2-200 characters)."));
        family = BlankToNull(family);
        productCode = BlankToNull(productCode);
        catalogNumber = BlankToNull(catalogNumber);
        category = BlankToNull(category) ?? "General";
        description = BlankToNull(description);
        declaredForm = BlankToNull(declaredForm);
        declaredDimensions = BlankToNull(declaredDimensions);
        if (family is not null && family.Length > 200)
            return Result<KnowledgeProductDetails>.Fail(Errors.Validation("Family is limited to 200 characters."));
        if (productCode is not null && productCode.Length > 100)
            return Result<KnowledgeProductDetails>.Fail(Errors.Validation("Product code is limited to 100 characters."));
        if (catalogNumber is not null && catalogNumber.Length > 100)
            return Result<KnowledgeProductDetails>.Fail(Errors.Validation("Catalog number is limited to 100 characters."));
        if (category.Length > 64)
            return Result<KnowledgeProductDetails>.Fail(Errors.Validation("Category is limited to 64 characters."));
        if (description is not null && description.Length > 2000)
            return Result<KnowledgeProductDetails>.Fail(Errors.Validation("Description is limited to 2000 characters."));
        if (declaredForm is not null && declaredForm.Length > 200)
            return Result<KnowledgeProductDetails>.Fail(Errors.Validation("Declared form is limited to 200 characters."));
        if (declaredDimensions is not null && declaredDimensions.Length > 200)
            return Result<KnowledgeProductDetails>.Fail(Errors.Validation("Declared dimensions are limited to 200 characters."));
        if (internalItemId.HasValue)
        {
            var item = await items.GetAsync(internalItemId.Value, ct);
            if (item is null || item.OrgId != ctx.OrgId)
                return Result<KnowledgeProductDetails>.Fail(Errors.NotFound("inventory-item", internalItemId.Value.ToString()));
        }
        var row = new KnowledgeProduct
        {
            ProductId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            ManufacturerId = manufacturerId,
            Name = name,
            Family = family,
            ProductCode = productCode,
            CatalogNumber = catalogNumber,
            Category = category,
            Description = description,
            DeclaredForm = declaredForm,
            DeclaredDimensions = declaredDimensions,
            InternalItemId = internalItemId,
            IsActive = true,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await productStore.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<KnowledgeProductDetails>.Fail(Errors.Conflict("Product changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "knowledge.product.created",
            "knowledge-product", row.ProductId.ToString(), "success", detail: row.Name, ct: ct);
        return Result<KnowledgeProductDetails>.Ok((await ToDetailsAsync(ctx.OrgId, [row], ct)).Single());
    }

    public async Task<Result<KnowledgeProductDetails>> UpdateAsync(
        MembershipContext ctx, Guid productId, string name, string? family,
        string? productCode, string? catalogNumber, string? category, string? description,
        string? declaredForm, string? declaredDimensions, Guid? internalItemId, bool isActive,
        CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.manage")) return Result<KnowledgeProductDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<KnowledgeProductDetails>.Fail(writable.Error);
        var row = await productStore.GetAsync(productId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<KnowledgeProductDetails>.Fail(Errors.NotFound("product", productId.ToString()));
        name = (name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 200)
            return Result<KnowledgeProductDetails>.Fail(Errors.Validation("Product name is required (2-200 characters)."));
        family = BlankToNull(family);
        productCode = BlankToNull(productCode);
        catalogNumber = BlankToNull(catalogNumber);
        category = BlankToNull(category) ?? "General";
        description = BlankToNull(description);
        declaredForm = BlankToNull(declaredForm);
        declaredDimensions = BlankToNull(declaredDimensions);
        if (family is not null && family.Length > 200)
            return Result<KnowledgeProductDetails>.Fail(Errors.Validation("Family is limited to 200 characters."));
        if (productCode is not null && productCode.Length > 100)
            return Result<KnowledgeProductDetails>.Fail(Errors.Validation("Product code is limited to 100 characters."));
        if (catalogNumber is not null && catalogNumber.Length > 100)
            return Result<KnowledgeProductDetails>.Fail(Errors.Validation("Catalog number is limited to 100 characters."));
        if (category.Length > 64)
            return Result<KnowledgeProductDetails>.Fail(Errors.Validation("Category is limited to 64 characters."));
        if (description is not null && description.Length > 2000)
            return Result<KnowledgeProductDetails>.Fail(Errors.Validation("Description is limited to 2000 characters."));
        if (declaredForm is not null && declaredForm.Length > 200)
            return Result<KnowledgeProductDetails>.Fail(Errors.Validation("Declared form is limited to 200 characters."));
        if (declaredDimensions is not null && declaredDimensions.Length > 200)
            return Result<KnowledgeProductDetails>.Fail(Errors.Validation("Declared dimensions are limited to 200 characters."));
        if (internalItemId.HasValue)
        {
            var item = await items.GetAsync(internalItemId.Value, ct);
            if (item is null || item.OrgId != ctx.OrgId)
                return Result<KnowledgeProductDetails>.Fail(Errors.NotFound("inventory-item", internalItemId.Value.ToString()));
        }
        row.Name = name;
        row.Family = family;
        row.ProductCode = productCode;
        row.CatalogNumber = catalogNumber;
        row.Category = category;
        row.Description = description;
        row.DeclaredForm = declaredForm;
        row.DeclaredDimensions = declaredDimensions;
        row.InternalItemId = internalItemId;
        row.IsActive = isActive;
        await productStore.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<KnowledgeProductDetails>.Fail(Errors.Conflict("Product changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "knowledge.product.updated",
            "knowledge-product", row.ProductId.ToString(), "success", detail: row.Name, ct: ct);
        return Result<KnowledgeProductDetails>.Ok((await ToDetailsAsync(ctx.OrgId, [row], ct)).Single());
    }

    private async Task<List<KnowledgeProductDetails>> ToDetailsAsync(
        Guid orgId, IReadOnlyList<KnowledgeProduct> rows, CancellationToken ct)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var r in rows)
        {
            if (names.ContainsKey(r.ManufacturerId)) continue;
            var m = await manufacturers.GetAsync(r.ManufacturerId, ct);
            names[r.ManufacturerId] = m is not null && m.OrgId == orgId ? m.Name : "?";
        }
        return rows.Select(r => new KnowledgeProductDetails(
            r.ProductId, r.ManufacturerId, names[r.ManufacturerId], r.Name, r.Family,
            r.ProductCode, r.CatalogNumber, r.Category, r.Description, r.DeclaredForm,
            r.DeclaredDimensions, r.InternalItemId, r.IsActive,
            r.CreatedByMembershipId, r.CreatedAtUtc)).ToList();
    }
}
