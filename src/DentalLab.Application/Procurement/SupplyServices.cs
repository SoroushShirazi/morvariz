// Batch90: supplier governance (code/category/explicit approval), product
// maps (explicit links only), receiving discrepancies (observations only).

using DentalLab.Application.Audit;
using DentalLab.Application.Catalog.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Procurement.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Procurement;

namespace DentalLab.Application.Procurement;

public sealed class SupplierGovernanceService(
    ISupplierStore suppliers,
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

    public async Task<Result<SupplierDetails>> SetIdentityAsync(
        MembershipContext ctx, Guid supplierId, string? code, string? category, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.request")) return Result<SupplierDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SupplierDetails>.Fail(writable.Error);
        var s = await suppliers.GetAsync(supplierId, ct);
        if (s is null || s.OrgId != ctx.OrgId)
            return Result<SupplierDetails>.Fail(Errors.NotFound("supplier", supplierId.ToString()));
        code = BlankToNull(code);
        if (code is not null)
        {
            if (code.Length > 32 || !System.Text.RegularExpressions.Regex.IsMatch(code, "^[A-Za-z0-9-]{1,32}$"))
                return Result<SupplierDetails>.Fail(Errors.Validation("Code must be 1-32 characters (letters, digits, dashes)."));
            if (await suppliers.CodeExistsAsync(ctx.OrgId, code, supplierId, ct))
                return Result<SupplierDetails>.Fail(Errors.Conflict($"Supplier code '{code}' already exists."));
        }
        category = BlankToNull(category);
        if (category is not null && !SupplierCategory.IsSupported(category))
            return Result<SupplierDetails>.Fail(Errors.Validation("Unknown supplier category."));
        s.Code = code;
        s.Category = category;
        s.UpdatedAtUtc = clock.UtcNow;
        await suppliers.UpdateAsync(s, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<SupplierDetails>.Fail(Errors.Conflict("Supplier changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "supply.supplier.identity",
            "supplier", s.SupplierId.ToString(), "success", ct: ct);
        return Result<SupplierDetails>.Ok(ToDetails(s));
    }

    public async Task<Result<SupplierDetails>> DecideApprovalAsync(
        MembershipContext ctx, Guid supplierId, string decision, string? evidence, string? scope,
        CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.approve")) return Result<SupplierDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SupplierDetails>.Fail(writable.Error);
        var s = await suppliers.GetAsync(supplierId, ct);
        if (s is null || s.OrgId != ctx.OrgId)
            return Result<SupplierDetails>.Fail(Errors.NotFound("supplier", supplierId.ToString()));
        decision = (decision ?? string.Empty).Trim();
        if (!SupplierApproval.All.Contains(decision, StringComparer.Ordinal))
            return Result<SupplierDetails>.Fail(Errors.Validation("Unknown approval decision."));
        evidence = BlankToNull(evidence);
        scope = BlankToNull(scope);
        if ((decision == SupplierApproval.Approved || decision == SupplierApproval.Blocked) && evidence is null)
            return Result<SupplierDetails>.Fail(Errors.Validation("Evidence is required for Approved/Blocked."));
        if (evidence is not null && evidence.Length > 1000)
            return Result<SupplierDetails>.Fail(Errors.Validation("Evidence is limited to 1000 characters."));
        if (scope is not null && scope.Length > 200)
            return Result<SupplierDetails>.Fail(Errors.Validation("Scope is limited to 200 characters."));
        s.ApprovalStatus = decision;
        s.ApprovedByMembershipId = decision == SupplierApproval.Unreviewed ? null : ctx.MembershipId;
        s.ApprovedAtUtc = decision == SupplierApproval.Unreviewed ? null : clock.UtcNow;
        s.ApprovalEvidence = evidence;
        s.ApprovalScope = scope;
        s.UpdatedAtUtc = clock.UtcNow;
        await suppliers.UpdateAsync(s, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<SupplierDetails>.Fail(Errors.Conflict("Supplier changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "supply.supplier.approval",
            "supplier", s.SupplierId.ToString(), "success", detail: decision, ct: ct);
        return Result<SupplierDetails>.Ok(ToDetails(s));
    }

    private static SupplierDetails ToDetails(Supplier s) => new(
        s.SupplierId, s.Name, s.ContactName, s.Email, s.Phone, s.Address, s.IsActive, s.CreatedAtUtc,
        s.Code, s.Category, s.ApprovalStatus);
}

public sealed record SupplierProductDetails(
    Guid SupplierProductId, Guid SupplierId, Guid? ItemId, string? ItemSku,
    Guid? ManufacturerId, string SupplierCode, string? Description, string? OrderingUnit,
    string? Currency, decimal? LastPrice, bool IsActive);

public sealed class SupplierProductService(
    ISupplierProductStore maps,
    ISupplierStore suppliers,
    Inventory.Ports.IInventoryItemStore items,
    DentalLab.Application.Knowledge.Ports.IManufacturerStore manufacturers,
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

    public async Task<Result<IReadOnlyList<SupplierProductDetails>>> ListAsync(
        MembershipContext ctx, Guid supplierId, bool includeInactive, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.request")) return Result<IReadOnlyList<SupplierProductDetails>>.Fail(Errors.Forbidden());
        var s = await suppliers.GetAsync(supplierId, ct);
        if (s is null || s.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<SupplierProductDetails>>.Fail(Errors.NotFound("supplier", supplierId.ToString()));
        var rows = await maps.ListForSupplierAsync(ctx.OrgId, supplierId, includeInactive, ct);
        var out_ = new List<SupplierProductDetails>();
        foreach (var r in rows)
        {
            string? sku = null;
            if (r.ItemId.HasValue)
            {
                var item = await items.GetAsync(r.ItemId.Value, ct);
                sku = item?.Sku;
            }
            out_.Add(new SupplierProductDetails(r.SupplierProductId, r.SupplierId, r.ItemId, sku,
                r.ManufacturerId, r.SupplierCode, r.Description, r.OrderingUnit, r.Currency, r.LastPrice, r.IsActive));
        }
        return Result<IReadOnlyList<SupplierProductDetails>>.Ok(out_);
    }

    public async Task<Result<SupplierProductDetails>> MapAsync(
        MembershipContext ctx, Guid supplierId, string supplierCode, Guid? itemId, Guid? manufacturerId,
        string? description, string? orderingUnit, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.request")) return Result<SupplierProductDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SupplierProductDetails>.Fail(writable.Error);
        var s = await suppliers.GetAsync(supplierId, ct);
        if (s is null || s.OrgId != ctx.OrgId)
            return Result<SupplierProductDetails>.Fail(Errors.NotFound("supplier", supplierId.ToString()));
        supplierCode = (supplierCode ?? string.Empty).Trim();
        if (supplierCode.Length is < 1 or > 100)
            return Result<SupplierProductDetails>.Fail(Errors.Validation("Supplier code is required (1-100 characters)."));
        if (await maps.FindByCodeAsync(ctx.OrgId, supplierId, supplierCode, ct) is not null)
            return Result<SupplierProductDetails>.Fail(Errors.Conflict($"Supplier code '{supplierCode}' is already mapped."));
        if (itemId.HasValue)
        {
            var item = await items.GetAsync(itemId.Value, ct);
            if (item is null || item.OrgId != ctx.OrgId)
                return Result<SupplierProductDetails>.Fail(Errors.NotFound("inventory-item", itemId.Value.ToString()));
        }
        if (manufacturerId.HasValue)
        {
            var m = await manufacturers.GetAsync(manufacturerId.Value, ct);
            if (m is null || m.OrgId != ctx.OrgId)
                return Result<SupplierProductDetails>.Fail(Errors.NotFound("manufacturer", manufacturerId.Value.ToString()));
        }
        description = BlankToNull(description);
        if (description is not null && description.Length > 500)
            return Result<SupplierProductDetails>.Fail(Errors.Validation("Description is limited to 500 characters."));
        orderingUnit = BlankToNull(orderingUnit);
        if (orderingUnit is not null && orderingUnit.Length > 16)
            return Result<SupplierProductDetails>.Fail(Errors.Validation("Ordering unit is limited to 16 characters."));
        var row = new SupplierProduct
        {
            SupplierProductId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            SupplierId = supplierId,
            ItemId = itemId,
            ManufacturerId = manufacturerId,
            SupplierCode = supplierCode,
            Description = description,
            OrderingUnit = orderingUnit,
            IsActive = true,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await maps.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<SupplierProductDetails>.Fail(Errors.Conflict("Mapping changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "supply.product.mapped",
            "supplier", supplierId.ToString(), "success", detail: supplierCode, ct: ct);
        return Result<SupplierProductDetails>.Ok(new SupplierProductDetails(
            row.SupplierProductId, row.SupplierId, row.ItemId, null, row.ManufacturerId,
            row.SupplierCode, row.Description, row.OrderingUnit, row.Currency, row.LastPrice, row.IsActive));
    }
}

public sealed record DiscrepancyDetails(
    Guid DiscrepancyId, Guid OrderId, Guid LineId, Guid? MovementId,
    string Kind, string Observed, string? Expected, DateTimeOffset CreatedAtUtc);

public sealed class ReceivingService(
    IReceivingDiscrepancyStore discrepancies,
    IPurchaseOrderStore orders,
    IPurchaseOrderLineStore lines,
    InventoryService inventory,
    ProcurementService procurement,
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

    public async Task<Result<IReadOnlyList<DiscrepancyDetails>>> ListForOrderAsync(
        MembershipContext ctx, Guid orderId, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.request")) return Result<IReadOnlyList<DiscrepancyDetails>>.Fail(Errors.Forbidden());
        var order = await orders.GetAsync(orderId, ct);
        if (order is null || order.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<DiscrepancyDetails>>.Fail(Errors.NotFound("purchase-order", orderId.ToString()));
        var rows = await discrepancies.ListForOrderAsync(ctx.OrgId, orderId, ct);
        return Result<IReadOnlyList<DiscrepancyDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    /// <summary>Guided receive-and-match. Posts the physical receipt through
    /// InventoryService (lot/expiry validated there), then matches it to the PO
    /// line through ProcurementService. A supplier confirmation is never treated
    /// as physical receipt — only this posted movement counts.</summary>
    public async Task<Result<DiscrepancyDetails?>> ReceiveAndMatchAsync(
        MembershipContext ctx, Guid orderId, Guid lineId, Guid locationId, decimal receivedQty,
        string? lot, DateOnly? expiryDate, string? discrepancyKind, string? discrepancyObserved,
        string? opKey, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.order")) return Result<DiscrepancyDetails?>.Fail(Errors.Forbidden());
        if (!ctx.Has("inventory.receive")) return Result<DiscrepancyDetails?>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<DiscrepancyDetails?>.Fail(writable.Error);
        var order = await orders.GetAsync(orderId, ct);
        if (order is null || order.OrgId != ctx.OrgId)
            return Result<DiscrepancyDetails?>.Fail(Errors.NotFound("purchase-order", orderId.ToString()));
        var line = (await lines.ListByOrderAsync(ctx.OrgId, orderId, ct)).FirstOrDefault(l => l.LineId == lineId);
        if (line is null)
            return Result<DiscrepancyDetails?>.Fail(Errors.NotFound("purchase-order-line", lineId.ToString()));
        if (receivedQty <= 0)
            return Result<DiscrepancyDetails?>.Fail(Errors.Validation("Received quantity must be positive."));
        var remaining = line.QuantityOrdered - line.QuantityReceived;
        if (receivedQty > remaining)
            return Result<DiscrepancyDetails?>.Fail(Errors.Validation(
                "Received quantity exceeds the remaining order quantity."));

        var received = await inventory.ReceiveAsync(ctx, line.ItemId, locationId, receivedQty,
            null, lot, null, null, null, opKey, expiryDate, ct);
        if (received.IsFailure) return Result<DiscrepancyDetails?>.Fail(received.Error!);
        var matched = await procurement.MatchReceiptAsync(ctx, orderId, lineId, received.Value.MovementId, null, ct);
        if (matched.IsFailure) return Result<DiscrepancyDetails?>.Fail(matched.Error!);

        DiscrepancyDetails? disc = null;
        discrepancyKind = string.IsNullOrWhiteSpace(discrepancyKind) ? null : discrepancyKind.Trim();
        if (discrepancyKind is not null)
        {
            if (!DiscrepancyKind.IsSupported(discrepancyKind))
                return Result<DiscrepancyDetails?>.Fail(Errors.Validation("Unknown discrepancy kind."));
            discrepancyObserved = (discrepancyObserved ?? string.Empty).Trim();
            if (discrepancyObserved.Length is < 3 or > 1000)
                return Result<DiscrepancyDetails?>.Fail(Errors.Validation("Observation is required (3-1000 characters)."));
            var row = new ReceivingDiscrepancy
            {
                DiscrepancyId = Guid.NewGuid(),
                OrgId = ctx.OrgId,
                OrderId = orderId,
                LineId = lineId,
                MovementId = received.Value.MovementId,
                Kind = discrepancyKind,
                Observed = discrepancyObserved,
                Expected = null,
                RecordedByMembershipId = ctx.MembershipId,
                CreatedAtUtc = clock.UtcNow
            };
            await discrepancies.AddAsync(row, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException)
            { return Result<DiscrepancyDetails?>.Fail(Errors.Conflict("Discrepancy changed concurrently; refresh and retry.")); }
            disc = ToDetails(row);
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "supply.received",
            "purchase-order", orderId.ToString(), "success", ct: ct);
        return Result<DiscrepancyDetails?>.Ok(disc);
    }

    private static DiscrepancyDetails ToDetails(ReceivingDiscrepancy d) => new(
        d.DiscrepancyId, d.OrderId, d.LineId, d.MovementId, d.Kind, d.Observed, d.Expected, d.CreatedAtUtc);
}
