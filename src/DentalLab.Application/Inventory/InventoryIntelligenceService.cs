// Phase 33: lot, conversion, production issue and traceability services.
// The existing StockMovement ledger remains the only quantity source of truth.

using System.Data;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Procurement.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Procurement;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Inventory;

public sealed class InventoryIntelligenceService(
    IInventoryItemStore items,
    IStockLocationStore locations,
    IStockMovementStore movements,
    IReservationStore reservations,
    IInventoryUnitConversionStore conversions,
    IInventoryLotStore lots,
    IMaterialIssueStore issues,
    ICaseStore cases,
    IProductionTaskStore tasks,
    ISupplierStore suppliers,
    IPurchaseOrderStore purchaseOrders,
    IQualityHoldStore holds,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static DateOnly Today(IClock clock) => DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private async Task<Result<(InventoryItem Item, StockLocation Location)>> ItemLocationAsync(
        MembershipContext ctx, Guid itemId, Guid locationId, CancellationToken ct)
    {
        var item = await items.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result<(InventoryItem, StockLocation)>.Fail(Errors.NotFound("inventory-item", itemId.ToString()));
        if (!item.IsActive || item.ItemStatus != InventoryItemStatus.Active)
            return Result<(InventoryItem, StockLocation)>.Fail(Errors.Validation("Item is not active for stock operations."));
        var location = await locations.GetAsync(locationId, ct);
        if (location is null || location.OrgId != ctx.OrgId)
            return Result<(InventoryItem, StockLocation)>.Fail(Errors.NotFound("stock-location", locationId.ToString()));
        if (!location.IsActive)
            return Result<(InventoryItem, StockLocation)>.Fail(Errors.Validation("Location is deactivated."));
        return Result<(InventoryItem, StockLocation)>.Ok((item, location));
    }

    private async Task<Result<(decimal BaseQuantity, string EnteredUnit, Guid? ConversionId)>> ToBaseAsync(
        InventoryItem item, decimal quantity, string? unit, CancellationToken ct)
    {
        if (quantity <= 0)
            return Result<(decimal, string, Guid?)>.Fail(Errors.Validation("Quantity must be positive."));
        var entered = UnitsOfMeasure.Normalize(unit);
        if (entered.Length == 0) entered = item.Unit;
        if (!UnitsOfMeasure.IsSupported(entered))
            return Result<(decimal, string, Guid?)>.Fail(Errors.Validation("Unknown unit of measure."));
        if (entered == item.Unit)
            return Result<(decimal, string, Guid?)>.Ok((quantity, entered, null));
        var conversion = await conversions.FindApprovedAsync(ctxOrg(item), item.ItemId, entered, item.Unit,
            Today(clock), ct);
        if (conversion is null)
        {
            var inverse = await conversions.FindApprovedAsync(ctxOrg(item), item.ItemId, item.Unit, entered,
                Today(clock), ct);
            if (inverse is null || inverse.Factor <= 0)
                return Result<(decimal, string, Guid?)>.Fail(Errors.Validation(
                    $"No approved conversion from '{entered}' to base unit '{item.Unit}' exists."));
            var value = quantity / inverse.Factor;
            if (decimal.Round(value, 4) != value)
                return Result<(decimal, string, Guid?)>.Fail(Errors.Validation(
                    "The conversion produces more than four decimal places; adjust the quantity or conversion."));
            return Result<(decimal, string, Guid?)>.Ok((value, entered, inverse.ConversionId));
        }
        if (conversion.Factor <= 0)
            return Result<(decimal, string, Guid?)>.Fail(Errors.Validation("The conversion factor is invalid."));
        var baseValue = quantity * conversion.Factor;
        if (decimal.Round(baseValue, 4) != baseValue)
            return Result<(decimal, string, Guid?)>.Fail(Errors.Validation(
                "The conversion produces more than four decimal places; adjust the quantity or conversion."));
        return Result<(decimal, string, Guid?)>.Ok((baseValue, entered, conversion.ConversionId));
    }

    // The item owns the tenant; this helper is only used inside a validated item context.
    private static Guid ctxOrg(InventoryItem item) => item.OrgId;

    private async Task<Result<InventoryLot>> LotForItemAsync(
        Guid orgId, Guid itemId, Guid? lotId, string? lotNumber, CancellationToken ct)
    {
        if (lotId.HasValue)
        {
            var lot = await lots.GetAsync(lotId.Value, ct);
            return lot is null || lot.OrgId != orgId || lot.ItemId != itemId
                ? Result<InventoryLot>.Fail(Errors.NotFound("lot", lotId.Value.ToString()))
                : Result<InventoryLot>.Ok(lot);
        }
        if (string.IsNullOrWhiteSpace(lotNumber)) return Result<InventoryLot>.Fail(Errors.Validation("Lot is required."));
        var byNumber = await lots.GetByNumberAsync(orgId, itemId, lotNumber.Trim(), ct);
        return byNumber is null
            ? Result<InventoryLot>.Fail(Errors.NotFound("lot", lotNumber))
            : Result<InventoryLot>.Ok(byNumber);
    }

    private async Task<Result> EnsureLotEligibleAsync(
        InventoryItem item, InventoryLot? lot, Guid? locationId, CancellationToken ct)
    {
        if (item.TrackingMode == InventoryTrackingMode.Lot && lot is null)
            return Result.Fail(Errors.Validation("This item is lot-tracked; select an accepted lot."));
        if (lot is null) return Result.Ok();
        if (lot.Status != InventoryLotStatus.Accepted)
            return Result.Fail(Errors.Conflict($"Lot {lot.LotNumber} is {lot.Status}; only Accepted lots can be used."));
        var today = Today(clock);
        var effectiveExpiry = lot.UsableUntilDate ?? lot.ExpiryDate;
        if (effectiveExpiry.HasValue && effectiveExpiry.Value < today)
            return Result.Fail(Errors.Conflict($"Lot {lot.LotNumber} expired on {effectiveExpiry:yyyy-MM-dd}."));
        if (item.RequiresExpiry && !effectiveExpiry.HasValue)
            return Result.Fail(Errors.Conflict("An expiry date is required for this item but the lot has none."));
        var activeHolds = await holds.ListActiveForScopeAsync(lot.OrgId, HoldScopeKind.InventoryLot, lot.LotId, ct);
        if (activeHolds.Count > 0)
            return Result.Fail(Errors.Conflict($"Lot {lot.LotNumber} has an active quality hold."));
        if (locationId.HasValue)
        {
            var location = await locations.GetAsync(locationId.Value, ct);
            if (location is not null && location.IsQuarantine)
                return Result.Fail(Errors.Conflict("Quarantine locations cannot be used for normal issue."));
        }
        return Result.Ok();
    }

    public async Task<Result<UnitConversionDetails>> CreateConversionAsync(
        MembershipContext ctx, Guid itemId, string fromUnit, string toUnit, decimal factor,
        DateOnly effectiveFrom, DateOnly? effectiveTo, string? note, bool approved,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.item.manage")) return Result<UnitConversionDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<UnitConversionDetails>.Fail(writable.Error);
        var item = await items.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result<UnitConversionDetails>.Fail(Errors.NotFound("inventory-item", itemId.ToString()));
        fromUnit = UnitsOfMeasure.Normalize(fromUnit);
        toUnit = UnitsOfMeasure.Normalize(toUnit);
        if (!UnitsOfMeasure.IsSupported(fromUnit) || !UnitsOfMeasure.IsSupported(toUnit))
            return Result<UnitConversionDetails>.Fail(Errors.Validation("Both units must be supported."));
        if (fromUnit == toUnit)
            return Result<UnitConversionDetails>.Fail(Errors.Validation("From and to units must differ."));
        if (!UnitsOfMeasure.Compatible(fromUnit, toUnit))
            return Result<UnitConversionDetails>.Fail(Errors.Validation("Units belong to incompatible dimensions."));
        if (fromUnit != item.Unit && toUnit != item.Unit)
            return Result<UnitConversionDetails>.Fail(Errors.Validation(
                "One side of the conversion must be the item's base unit."));
        if (factor <= 0 || factor > 1_000_000m)
            return Result<UnitConversionDetails>.Fail(Errors.Validation("Conversion factor must be between 0 and 1,000,000."));
        if (effectiveTo.HasValue && effectiveTo.Value < effectiveFrom)
            return Result<UnitConversionDetails>.Fail(Errors.Validation("Effective-to cannot be before effective-from."));
        note = Blank(note);
        if (note is not null && note.Length > 500)
            return Result<UnitConversionDetails>.Fail(Errors.Validation("Conversion note is limited to 500 characters."));
        if (await conversions.ExistsAsync(ctx.OrgId, itemId, fromUnit, toUnit, effectiveFrom, ct))
            return Result<UnitConversionDetails>.Fail(Errors.Conflict("This conversion already exists for that effective date."));
        var row = new InventoryUnitConversion
        {
            ConversionId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = itemId,
            FromUnit = fromUnit, ToUnit = toUnit, Factor = factor, Approved = approved,
            EffectiveFrom = effectiveFrom, EffectiveTo = effectiveTo, Note = note,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await conversions.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<UnitConversionDetails>.Fail(Errors.Conflict("Conversion changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.conversion-created",
            "inventory-item", itemId.ToString(), "success", detail: $"{fromUnit}->{toUnit} x{factor}", ct: ct);
        return Result<UnitConversionDetails>.Ok(ToConversionView(row));
    }

    public async Task<Result<IReadOnlyList<UnitConversionDetails>>> ListConversionsAsync(
        MembershipContext ctx, Guid itemId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<IReadOnlyList<UnitConversionDetails>>.Fail(Errors.Forbidden());
        var item = await items.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<UnitConversionDetails>>.Fail(Errors.NotFound("inventory-item", itemId.ToString()));
        var rows = await conversions.ListForItemAsync(ctx.OrgId, itemId, ct);
        return Result<IReadOnlyList<UnitConversionDetails>>.Ok(rows.Select(ToConversionView).ToList());
    }

    /// <summary>Org-wide approval queue. status is Draft or Approved; null lists both.</summary>
    public async Task<Result<(IReadOnlyList<UnitConversionDetails> Items, int Total)>> SearchConversionsAsync(
        MembershipContext ctx, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read"))
            return Result<(IReadOnlyList<UnitConversionDetails>, int)>.Fail(Errors.Forbidden());
        bool? approved = null;
        var normalized = Blank(status);
        if (normalized is not null)
        {
            if (normalized.Equals("Draft", StringComparison.OrdinalIgnoreCase)) approved = false;
            else if (normalized.Equals("Approved", StringComparison.OrdinalIgnoreCase)) approved = true;
            else return Result<(IReadOnlyList<UnitConversionDetails>, int)>.Fail(
                Errors.Validation("Status must be Draft or Approved."));
        }
        var result = await conversions.SearchAsync(ctx.OrgId, approved,
            page <= 0 ? 1 : page, pageSize is < 1 or > 200 ? 50 : pageSize, ct);
        return Result<(IReadOnlyList<UnitConversionDetails>, int)>.Ok(
            (result.Items.Select(ToConversionView).ToList(), result.Total));
    }

    /// <summary>Approval makes a draft conversion usable by FindApprovedAsync.
    /// Count approval authority covers inventory master-data approvals; drafts are
    /// never self-approved at creation.</summary>
    public async Task<Result<UnitConversionDetails>> ApproveConversionAsync(
        MembershipContext ctx, Guid conversionId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.count.approve"))
            return Result<UnitConversionDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<UnitConversionDetails>.Fail(writable.Error);
        var row = await conversions.GetAsync(conversionId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<UnitConversionDetails>.Fail(Errors.NotFound("inventory-conversion", conversionId.ToString()));
        if (row.Approved)
            return Result<UnitConversionDetails>.Fail(Errors.Conflict("Only a draft conversion can be approved."));
        row.Approved = true;
        await conversions.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<UnitConversionDetails>.Fail(Errors.Conflict("Conversion changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.conversion-approved",
            "inventory-conversion", conversionId.ToString(), "success",
            detail: $"item {row.ItemId} {row.FromUnit}->{row.ToUnit} x{row.Factor}", ct: ct);
        return Result<UnitConversionDetails>.Ok(ToConversionView(row));
    }

    /// <summary>A rejected draft is withdrawn, never approved. The entity has no
    /// rejected state, so the proposal row is removed and the reason is retained
    /// in the audit trail; drafts are never referenced by ledger movements.</summary>
    public async Task<Result<UnitConversionDetails>> RejectConversionAsync(
        MembershipContext ctx, Guid conversionId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.count.approve"))
            return Result<UnitConversionDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<UnitConversionDetails>.Fail(writable.Error);
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000)
            return Result<UnitConversionDetails>.Fail(Errors.Validation("A rejection reason of 3-1000 characters is required."));
        var row = await conversions.GetAsync(conversionId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<UnitConversionDetails>.Fail(Errors.NotFound("inventory-conversion", conversionId.ToString()));
        if (row.Approved)
            return Result<UnitConversionDetails>.Fail(Errors.Conflict("Only a draft conversion can be rejected."));
        var view = ToConversionView(row);
        await conversions.DeleteAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<UnitConversionDetails>.Fail(Errors.Conflict("Conversion changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.conversion-rejected",
            "inventory-conversion", conversionId.ToString(), "success",
            detail: $"item {row.ItemId} {row.FromUnit}->{row.ToUnit} x{row.Factor}", reason: reason, ct: ct);
        return Result<UnitConversionDetails>.Ok(view);
    }

    public async Task<Result<StockLocationDetails>> CreateHierarchyLocationAsync(
        MembershipContext ctx, string name, string? code, Guid? branchId, Guid? parentLocationId,
        string locationType, bool isQuarantine, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.item.manage")) return Result<StockLocationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockLocationDetails>.Fail(writable.Error);
        name = (name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 100)
            return Result<StockLocationDetails>.Fail(Errors.Validation("Location name is required (2-100 characters)."));
        code = Blank(code);
        if (code is not null && (code.Length > 32 || !System.Text.RegularExpressions.Regex.IsMatch(code, "^[A-Za-z0-9-]{1,32}$")))
            return Result<StockLocationDetails>.Fail(Errors.Validation("Location code must be 1-32 characters."));
        if (!Enum.TryParse<InventoryLocationType>(locationType, true, out var kind) || !Enum.IsDefined(kind))
            return Result<StockLocationDetails>.Fail(Errors.Validation("Unknown location type."));
        if (branchId.HasValue)
        {
            var branch = await orgs.GetBranchAsync(branchId.Value, ct);
            if (branch is null || branch.OrgId != ctx.OrgId)
                return Result<StockLocationDetails>.Fail(Errors.NotFound("branch", branchId.Value.ToString()));
            if (!branch.IsActive)
                return Result<StockLocationDetails>.Fail(Errors.Validation("Locations cannot attach to an inactive branch."));
        }
        if (parentLocationId.HasValue)
        {
            var parent = await locations.GetAsync(parentLocationId.Value, ct);
            if (parent is null || parent.OrgId != ctx.OrgId)
                return Result<StockLocationDetails>.Fail(Errors.NotFound("parent-location", parentLocationId.Value.ToString()));
        }
        if (await locations.NameExistsAsync(ctx.OrgId, name, ct))
            return Result<StockLocationDetails>.Fail(Errors.Conflict($"Location '{name}' already exists."));
        var row = new StockLocation
        {
            LocationId = Guid.NewGuid(), OrgId = ctx.OrgId, Name = name, Code = code,
            BranchId = branchId, ParentLocationId = parentLocationId, LocationType = kind,
            IsQuarantine = isQuarantine || kind == InventoryLocationType.Quarantine,
            IsActive = true, CreatedAtUtc = clock.UtcNow
        };
        await locations.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<StockLocationDetails>.Fail(Errors.Conflict("Location changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.location.created",
            "stock-location", row.LocationId.ToString(), "success", detail: name, ct: ct);
        return Result<StockLocationDetails>.Ok(ToLocationView(row));
    }

    public async Task<Result<IReadOnlyList<StockLocationDetails>>> GetLocationTreeAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<IReadOnlyList<StockLocationDetails>>.Fail(Errors.Forbidden());
        var rows = await locations.ListAsync(ctx.OrgId, null, ct);
        return Result<IReadOnlyList<StockLocationDetails>>.Ok(rows
            .OrderBy(l => l.ParentLocationId.HasValue).ThenBy(l => l.Name)
            .Select(ToLocationView).ToList());
    }

    public async Task<Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>> ReceiveLotAsync(
        MembershipContext ctx, Guid itemId, Guid locationId, decimal quantity, string? unit,
        string? lotNumber, string? supplierLot, string? manufacturerLot, Guid? supplierId,
        Guid? purchaseOrderId, DateOnly? manufactureDate, DateOnly? expiryDate,
        decimal? unitCost, string? currency, string? reference, string? notes, string? opKey,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.receive")) return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(writable.Error);
        var loaded = await ItemLocationAsync(ctx, itemId, locationId, ct);
        if (loaded.IsFailure) return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(loaded.Error);
        var (item, location) = loaded.Value;
        var converted = await ToBaseAsync(item, quantity, unit, ct);
        if (converted.IsFailure) return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(converted.Error);
        var (baseQty, enteredUnit, conversionId) = converted.Value;
        lotNumber = Blank(lotNumber);
        if (item.TrackingMode == InventoryTrackingMode.Lot && lotNumber is null)
            return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Validation("An internal lot number is required for a lot-tracked item."));
        if (lotNumber is not null && lotNumber.Length > 50)
            return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Validation("Lot number is limited to 50 characters."));
        supplierLot = Blank(supplierLot);
        manufacturerLot = Blank(manufacturerLot);
        if (supplierLot is not null && supplierLot.Length > 50)
            return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Validation("Supplier lot is limited to 50 characters."));
        if (manufacturerLot is not null && manufacturerLot.Length > 50)
            return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Validation("Manufacturer lot is limited to 50 characters."));
        if (expiryDate.HasValue && expiryDate.Value < Today(clock))
            return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Validation("A lot that is already expired cannot be received."));
        if (manufactureDate.HasValue && expiryDate.HasValue && manufactureDate.Value > expiryDate.Value)
            return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Validation("Manufacture date cannot be after expiry date."));
        if (item.RequiresExpiry && !expiryDate.HasValue)
            return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Validation("This item requires an expiry date."));
        if ((unitCost.HasValue) != (currency is not null))
            return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Validation("Unit cost and currency travel together."));
        if (currency is not null && currency.Length != 3)
            return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Validation("Currency must be a 3-letter code."));
        if (unitCost.HasValue && unitCost.Value < 0)
            return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Validation("Unit cost cannot be negative."));
        reference = Blank(reference);
        if (reference is not null && reference.Length > 100)
            return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Validation("Reference is limited to 100 characters."));
        notes = Blank(notes);
        if (notes is not null && notes.Length > 1000)
            return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Validation("Lot notes are limited to 1000 characters."));
        opKey = Blank(opKey);
        if (opKey is not null && opKey.Length > 100)
            return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Validation("Operation key is limited to 100 characters."));
        if (supplierId.HasValue)
        {
            var supplier = await suppliers.GetAsync(supplierId.Value, ct);
            if (supplier is null || supplier.OrgId != ctx.OrgId)
                return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.NotFound("supplier", supplierId.Value.ToString()));
        }
        if (purchaseOrderId.HasValue)
        {
            var order = await purchaseOrders.GetAsync(purchaseOrderId.Value, ct);
            if (order is null || order.OrgId != ctx.OrgId)
                return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.NotFound("purchase-order", purchaseOrderId.Value.ToString()));
            if (supplierId.HasValue && order.SupplierId != supplierId.Value)
                return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Validation("Purchase order belongs to a different supplier."));
            if (supplierId is null) supplierId = order.SupplierId;
        }
        if (opKey is not null)
        {
            var replay = await movements.FindByOpKeyAsync(ctx.OrgId, opKey, ct);
            if (replay is not null)
            {
                InventoryLot? replayLot = replay.LotId.HasValue ? await lots.GetAsync(replay.LotId.Value, ct) : null;
                if (replayLot is not null)
                {
                    var replayDetail = await GetLotAsync(ctx, replayLot.LotId, ct);
                    if (replayDetail.IsSuccess)
                        return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Ok((replayDetail.Value, replay.MovementId, true));
                }
            }
        }

        // Every lot-aware receipt gets an internal identity. AUTO identifiers are
        // explicit system identifiers, never claimed as supplier/manufacturer lots.
        lotNumber ??= $"AUTO-{clock.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8]}";
        InventoryLot? lot = null;
        if (lotNumber is not null)
        {
            lot = await lots.GetByNumberAsync(ctx.OrgId, itemId, lotNumber, ct);
            if (lot is not null && lot.Status is InventoryLotStatus.Rejected or InventoryLotStatus.Recalled
                or InventoryLotStatus.Disposed or InventoryLotStatus.Depleted)
                return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Conflict($"Lot {lotNumber} is {lot.Status} and cannot receive stock."));
        }
        var now = clock.UtcNow;
        if (lot is null)
        {
            lot = new InventoryLot
            {
                LotId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = itemId,
                LotNumber = lotNumber ?? string.Empty,
                SupplierLot = supplierLot, ManufacturerLot = manufacturerLot,
                SupplierId = supplierId, PurchaseOrderId = purchaseOrderId,
                InitialLocationId = locationId, Status = item.RequiresInspection
                    ? InventoryLotStatus.AwaitingInspection : InventoryLotStatus.Accepted,
                InspectionRequired = item.RequiresInspection,
                ManufactureDate = manufactureDate, ExpiryDate = expiryDate,
                ReceivedAtUtc = now, Notes = notes, CreatedByMembershipId = ctx.MembershipId,
                CreatedAtUtc = now
            };
            await lots.AddAsync(lot, ct);
        }
        else
        {
            if (lot.Status == InventoryLotStatus.AwaitingInspection)
                return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Conflict("Awaiting-inspection lots cannot receive additional stock before review."));
            lot.SupplierLot ??= supplierLot;
            lot.ManufacturerLot ??= manufacturerLot;
            lot.SupplierId ??= supplierId;
            lot.PurchaseOrderId ??= purchaseOrderId;
            lot.ExpiryDate ??= expiryDate;
            if (notes is not null) lot.Notes = notes;
            if (item.RequiresInspection) lot.InspectionRequired = true;
            await lots.UpdateAsync(lot, ct);
        }
        var movement = new StockMovement
        {
            MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = itemId, LocationId = locationId,
            Type = StockMovementType.Receipt, Quantity = baseQty, Unit = item.Unit,
            EnteredQuantity = quantity, EnteredUnit = enteredUnit, ConversionId = conversionId,
            Lot = lot.LotNumber, LotId = lot.LotId, ExpiryDate = expiryDate,
            UnitCost = unitCost, Currency = currency?.ToUpperInvariant(), Reference = reference,
            OpKey = opKey, Reason = notes, ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
        };
        await movements.AddAsync(movement, ct);
        lot.ReceiptMovementId ??= movement.MovementId;
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            if (opKey is not null)
            {
                var raced = await movements.FindByOpKeyAsync(ctx.OrgId, opKey, ct);
                if (raced?.LotId is not null)
                {
                    var racedDetail = await GetLotAsync(ctx, raced.LotId.Value, ct);
                    if (racedDetail.IsSuccess)
                        return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Ok((racedDetail.Value, raced.MovementId, true));
                }
            }
            return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(Errors.Conflict("Stock changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.lot-received",
            "inventory-lot", lot.LotId.ToString(), "success",
            detail: $"{baseQty:0.####} {item.Unit} {item.Sku} lot {lot.LotNumber}", ct: ct);
        var detail = await GetLotAsync(ctx, lot.LotId, ct);
        if (detail.IsFailure) return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Fail(detail.Error);
        return Result<(InventoryLotDetails Lot, Guid ReceiptMovementId, bool Replay)>.Ok((detail.Value, movement.MovementId, false));
    }

    public async Task<Result<InventoryLotDetails>> GetLotAsync(
        MembershipContext ctx, Guid lotId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<InventoryLotDetails>.Fail(Errors.Forbidden());
        var lot = await lots.GetAsync(lotId, ct);
        if (lot is null || lot.OrgId != ctx.OrgId)
            return Result<InventoryLotDetails>.Fail(Errors.NotFound("lot", lotId.ToString()));
        return Result<InventoryLotDetails>.Ok(await ToLotDetailsAsync(ctx, lot, ct));
    }

    public async Task<Result<(IReadOnlyList<InventoryLotDetails> Items, int Total)>> SearchLotsAsync(
        MembershipContext ctx, Guid? itemId, string? status, string? query, bool? expiringOnly,
        int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<(IReadOnlyList<InventoryLotDetails>, int)>.Fail(Errors.Forbidden());
        if (!string.IsNullOrWhiteSpace(status) &&
            !Enum.TryParse<InventoryLotStatus>(status, true, out _))
            return Result<(IReadOnlyList<InventoryLotDetails>, int)>.Fail(Errors.Validation("Unknown lot status."));
        var result = await lots.SearchAsync(ctx.OrgId, itemId, status, query, expiringOnly,
            page <= 0 ? 1 : page, pageSize is < 1 or > 200 ? 50 : pageSize, ct);
        var rows = new List<InventoryLotDetails>();
        foreach (var lot in result.Items) rows.Add(await ToLotDetailsAsync(ctx, lot, ct));
        return Result<(IReadOnlyList<InventoryLotDetails>, int)>.Ok((rows, result.Total));
    }

    public async Task<Result<InventoryLotDetails>> AcceptLotAsync(
        MembershipContext ctx, Guid lotId, string? note, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<InventoryLotDetails>.Fail(Errors.Forbidden());
        var loaded = await LoadLotForQualityAsync(ctx, lotId, ct);
        if (loaded.IsFailure) return Result<InventoryLotDetails>.Fail(loaded.Error);
        var lot = loaded.Value;
        if (lot.Status is InventoryLotStatus.Accepted or InventoryLotStatus.Rejected
            or InventoryLotStatus.Recalled or InventoryLotStatus.Disposed)
            return Result<InventoryLotDetails>.Fail(Errors.Conflict($"Lot is already {lot.Status}."));
        if ((await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.InventoryLot, lotId, ct)).Count > 0)
            return Result<InventoryLotDetails>.Fail(Errors.Conflict("Release the active quality hold before accepting the lot."));
        lot.Status = InventoryLotStatus.Accepted;
        lot.Notes = AppendNote(lot.Notes, note);
        await lots.UpdateAsync(lot, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.lot-accepted",
            "inventory-lot", lotId.ToString(), "success", reason: Blank(note), ct: ct);
        return Result<InventoryLotDetails>.Ok(await ToLotDetailsAsync(ctx, lot, ct));
    }

    public async Task<Result<InventoryLotDetails>> RejectLotAsync(
        MembershipContext ctx, Guid lotId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<InventoryLotDetails>.Fail(Errors.Forbidden());
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000)
            return Result<InventoryLotDetails>.Fail(Errors.Validation("A rejection reason of 3-1000 characters is required."));
        var loaded = await LoadLotForQualityAsync(ctx, lotId, ct);
        if (loaded.IsFailure) return Result<InventoryLotDetails>.Fail(loaded.Error);
        var lot = loaded.Value;
        if (lot.Status is InventoryLotStatus.Disposed or InventoryLotStatus.Recalled)
            return Result<InventoryLotDetails>.Fail(Errors.Conflict($"Lot is already {lot.Status}."));
        lot.Status = InventoryLotStatus.Rejected;
        lot.Notes = AppendNote(lot.Notes, reason);
        await lots.UpdateAsync(lot, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.lot-rejected",
            "inventory-lot", lotId.ToString(), "success", reason: reason, ct: ct);
        return Result<InventoryLotDetails>.Ok(await ToLotDetailsAsync(ctx, lot, ct));
    }

    public async Task<Result<InventoryLotDetails>> QuarantineLotAsync(
        MembershipContext ctx, Guid lotId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<InventoryLotDetails>.Fail(Errors.Forbidden());
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000)
            return Result<InventoryLotDetails>.Fail(Errors.Validation("A quarantine reason of 3-1000 characters is required."));
        var loaded = await LoadLotForQualityAsync(ctx, lotId, ct);
        if (loaded.IsFailure) return Result<InventoryLotDetails>.Fail(loaded.Error);
        var lot = loaded.Value;
        if (lot.Status is InventoryLotStatus.Recalled or InventoryLotStatus.Disposed)
            return Result<InventoryLotDetails>.Fail(Errors.Conflict($"Lot is already {lot.Status}."));
        lot.Status = InventoryLotStatus.Quarantined;
        lot.Notes = AppendNote(lot.Notes, reason);
        await lots.UpdateAsync(lot, ct);
        if ((await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.InventoryLot, lotId, ct)).Count == 0)
        {
            await holds.AddAsync(new QualityHold
            {
                HoldId = Guid.NewGuid(), OrgId = ctx.OrgId, ScopeKind = HoldScopeKind.InventoryLot,
                ScopeId = lotId, Reason = reason, Status = QualityHoldStatus.Active,
                CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
            }, ct);
        }
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.lot-quarantined",
            "inventory-lot", lotId.ToString(), "success", reason: reason, ct: ct);
        return Result<InventoryLotDetails>.Ok(await ToLotDetailsAsync(ctx, lot, ct));
    }

    public async Task<Result<InventoryLotDetails>> ReleaseLotAsync(
        MembershipContext ctx, Guid lotId, string note, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.override")) return Result<InventoryLotDetails>.Fail(Errors.Forbidden());
        note = (note ?? string.Empty).Trim();
        if (note.Length is < 3 or > 1000)
            return Result<InventoryLotDetails>.Fail(Errors.Validation("A release note of 3-1000 characters is required."));
        var loaded = await LoadLotForQualityAsync(ctx, lotId, ct);
        if (loaded.IsFailure) return Result<InventoryLotDetails>.Fail(loaded.Error);
        var lot = loaded.Value;
        if ((await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.InventoryLot, lotId, ct)).Count > 0)
            return Result<InventoryLotDetails>.Fail(Errors.Conflict("Release the active quality hold through the Quality workflow first."));
        if (lot.Status is InventoryLotStatus.Recalled or InventoryLotStatus.Disposed)
            return Result<InventoryLotDetails>.Fail(Errors.Conflict($"Lot is {lot.Status} and cannot be released."));
        lot.Status = InventoryLotStatus.Accepted;
        lot.Notes = AppendNote(lot.Notes, note);
        await lots.UpdateAsync(lot, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.lot-released",
            "inventory-lot", lotId.ToString(), "success", reason: note, ct: ct);
        return Result<InventoryLotDetails>.Ok(await ToLotDetailsAsync(ctx, lot, ct));
    }

    public async Task<Result<MaterialIssueDetails>> IssueMaterialAsync(
        MembershipContext ctx, Guid itemId, Guid locationId, decimal quantity, string? unit,
        Guid? lotId, Guid? caseId, Guid? taskId, Guid? reservationId, string? reference,
        string? notes, string? opKey, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.consume")) return Result<MaterialIssueDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<MaterialIssueDetails>.Fail(writable.Error);
        opKey = Blank(opKey);
        if (opKey is not null)
        {
            var replay = await issues.FindByOpKeyAsync(ctx.OrgId, opKey, ct);
            if (replay is not null) return Result<MaterialIssueDetails>.Ok(await ToIssueDetailsAsync(ctx, replay, ct));
        }
        // Serialisable validation + posting: two concurrent issues can never both
        // consume the same final available quantity.
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var loaded = await ItemLocationAsync(ctx, itemId, locationId, ct);
        if (loaded.IsFailure) return Result<MaterialIssueDetails>.Fail(loaded.Error);
        var (item, location) = loaded.Value;
        var converted = await ToBaseAsync(item, quantity, unit, ct);
        if (converted.IsFailure) return Result<MaterialIssueDetails>.Fail(converted.Error);
        var (baseQty, enteredUnit, _) = converted.Value;
        Reservation? reservation = null;
        if (reservationId.HasValue)
        {
            reservation = await reservations.GetAsync(reservationId.Value, ct);
            if (reservation is null || reservation.OrgId != ctx.OrgId)
                return Result<MaterialIssueDetails>.Fail(Errors.NotFound("reservation", reservationId.Value.ToString()));
            if (reservation.Status != ReservationStatus.Active)
                return Result<MaterialIssueDetails>.Fail(Errors.Conflict("Only an active reservation can be issued."));
            lotId ??= reservation.LotId;
            caseId ??= reservation.CaseId;
            taskId ??= reservation.TaskId;
        }
        InventoryLot? lot = null;
        if (lotId.HasValue)
        {
            var lotResult = await LotForItemAsync(ctx.OrgId, itemId, lotId, null, ct);
            if (lotResult.IsFailure) return Result<MaterialIssueDetails>.Fail(lotResult.Error);
            lot = lotResult.Value;
        }
        var eligible = await EnsureLotEligibleAsync(item, lot, locationId, ct);
        if (eligible.IsFailure) return Result<MaterialIssueDetails>.Fail(eligible.Error);
        if (item.TrackingMode == InventoryTrackingMode.Lot && lot is null)
            return Result<MaterialIssueDetails>.Fail(Errors.Validation("A lot is required for this item."));
        if (lot is not null)
        {
            var lotOnHand = await movements.OnHandByLotAsync(ctx.OrgId, lot.LotId, locationId, ct);
            var quarantined = await movements.QuarantinedQuantityAsync(ctx.OrgId, itemId, locationId, lot.LotId, ct);
            if (baseQty > Math.Max(0m, lotOnHand - quarantined))
                return Result<MaterialIssueDetails>.Fail(Errors.Conflict("Quarantined quantity cannot be issued or reserved."));
        }
        if (reservation is not null)
        {
            if (reservation.ItemId != itemId || reservation.LocationId != locationId
                || (lotId.HasValue && reservation.LotId != lotId)
                || (reservation.CaseId.HasValue && caseId.HasValue && reservation.CaseId != caseId)
                || (reservation.TaskId.HasValue && taskId.HasValue && reservation.TaskId != taskId))
                return Result<MaterialIssueDetails>.Fail(Errors.Validation("The reservation does not match this issue."));
            if (baseQty > reservation.RemainingQty)
                return Result<MaterialIssueDetails>.Fail(Errors.Validation(
                    $"Quantity exceeds the reservation's remaining {reservation.RemainingQty:0.####}."));
            reservation.RemainingQty -= baseQty;
            if (reservation.RemainingQty == 0)
            {
                reservation.Status = ReservationStatus.Fulfilled;
                reservation.ClosedAtUtc = clock.UtcNow;
            }
            await reservations.UpdateAsync(reservation, ct);
        }
        else
        {
            var refs = await RequireCaseTaskRefsAsync(ctx.OrgId, caseId, taskId, ct);
            if (refs.IsFailure) return Result<MaterialIssueDetails>.Fail(refs.Error);
            var onHand = lot is null
                ? await movements.OnHandAsync(ctx.OrgId, itemId, locationId, ct)
                : await movements.OnHandByLotAsync(ctx.OrgId, lot.LotId, locationId, ct);
            var reserved = lot is null
                ? await reservations.ReservedTotalAsync(ctx.OrgId, itemId, locationId, ct)
                : await reservations.ReservedTotalForLotAsync(ctx.OrgId, itemId, locationId, lot.LotId, ct);
            var blocked = lot is null
                ? await movements.IneligibleOnHandAsync(ctx.OrgId, itemId, locationId, Today(clock),
                    item.RequiresExpiry, ct)
                : 0m;
            if (onHand - reserved - blocked < baseQty)
                return Result<MaterialIssueDetails>.Fail(Errors.Validation("Insufficient available stock for this issue."));
        }
        reference = Blank(reference);
        if (reference is not null && reference.Length > 100)
            return Result<MaterialIssueDetails>.Fail(Errors.Validation("Reference is limited to 100 characters."));
        notes = Blank(notes);
        if (notes is not null && notes.Length > 1000)
            return Result<MaterialIssueDetails>.Fail(Errors.Validation("Issue notes are limited to 1000 characters."));
        var now = clock.UtcNow;
        var issue = new MaterialIssue
        {
            IssueId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = location.BranchId,
            ItemId = itemId, LotId = lot?.LotId ?? lotId,
            LocationId = locationId, ReservationId = reservationId, CaseId = caseId, TaskId = taskId,
            Reference = reference, Quantity = baseQty, Unit = item.Unit, Status = MaterialIssueStatus.Issued,
            Notes = notes, OpKey = opKey, IssuedByMembershipId = ctx.MembershipId, IssuedAtUtc = now
        };
        await issues.AddAsync(issue, ct);
        var movement = new StockMovement
        {
            MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = itemId, LocationId = locationId,
            Type = StockMovementType.Issue, Quantity = -baseQty, Unit = item.Unit,
            EnteredQuantity = quantity, EnteredUnit = enteredUnit, ConversionId = converted.Value.ConversionId,
            CaseId = caseId, TaskId = taskId, ReservationId = reservationId,
            Lot = lot?.LotNumber, LotId = lot?.LotId ?? lotId, ExpiryDate = lot?.ExpiryDate,
            Reason = notes, Reference = reference, OpKey = opKey,
            ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
        };
        await movements.AddAsync(movement, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            if (opKey is not null)
            {
                var raced = await issues.FindByOpKeyAsync(ctx.OrgId, opKey, ct);
                if (raced is not null) return Result<MaterialIssueDetails>.Ok(await ToIssueDetailsAsync(ctx, raced, ct));
            }
            return Result<MaterialIssueDetails>.Fail(Errors.Conflict("Stock changed concurrently; refresh and retry."));
        }
        await tx.CommitAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.material-issued",
            "inventory-issue", issue.IssueId.ToString(), "success",
            detail: $"{baseQty:0.####} {item.Unit} {item.Sku}", ct: ct);
        return Result<MaterialIssueDetails>.Ok(await ToIssueDetailsAsync(ctx, issue, ct));
    }

    public async Task<Result<MaterialIssueDetails>> GetIssueAsync(
        MembershipContext ctx, Guid issueId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<MaterialIssueDetails>.Fail(Errors.Forbidden());
        var issue = await issues.GetAsync(issueId, ct);
        if (issue is null || issue.OrgId != ctx.OrgId)
            return Result<MaterialIssueDetails>.Fail(Errors.NotFound("inventory-issue", issueId.ToString()));
        return Result<MaterialIssueDetails>.Ok(await ToIssueDetailsAsync(ctx, issue, ct));
    }

    public async Task<Result<(IReadOnlyList<MaterialIssueDetails> Items, int Total)>> SearchIssuesAsync(
        MembershipContext ctx, Guid? itemId, Guid? lotId, Guid? caseId, Guid? taskId, string? status,
        int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<(IReadOnlyList<MaterialIssueDetails>, int)>.Fail(Errors.Forbidden());
        if (!string.IsNullOrWhiteSpace(status) && !Enum.TryParse<MaterialIssueStatus>(status, true, out _))
            return Result<(IReadOnlyList<MaterialIssueDetails>, int)>.Fail(Errors.Validation("Unknown issue status."));
        var result = await issues.SearchAsync(ctx.OrgId, itemId, lotId, caseId, taskId, status,
            page <= 0 ? 1 : page, pageSize is < 1 or > 200 ? 50 : pageSize, ct);
        var rows = new List<MaterialIssueDetails>();
        foreach (var issue in result.Items) rows.Add(await ToIssueDetailsAsync(ctx, issue, ct));
        return Result<(IReadOnlyList<MaterialIssueDetails>, int)>.Ok((rows, result.Total));
    }

    public async Task<Result<MaterialIssueDetails>> RecordIssueConsumptionAsync(
        MembershipContext ctx, Guid issueId, decimal quantity, string? unit, string reason,
        string? opKey, CancellationToken ct = default)
    {
        return await RecordIssueDispositionAsync(ctx, issueId, MaterialIssueTransactionKind.Consumption,
            quantity, unit, reason, null, null, opKey, ct);
    }

    public async Task<Result<MaterialIssueDetails>> RecordIssueReturnAsync(
        MembershipContext ctx, Guid issueId, decimal quantity, string? unit, string kind,
        Guid destinationLocationId, string reason, string? note, string? opKey,
        CancellationToken ct = default)
    {
        if (!TryKind(kind, out var parsed) || parsed is not (MaterialIssueTransactionKind.ReturnToStock
            or MaterialIssueTransactionKind.ReturnToQuarantine))
            return Result<MaterialIssueDetails>.Fail(Errors.Validation("Return kind must be ReturnToStock or ReturnToQuarantine."));
        return await RecordIssueDispositionAsync(ctx, issueId, parsed, quantity, unit, reason,
            destinationLocationId, note, opKey, ct);
    }

    public async Task<Result<MaterialIssueDetails>> RecordIssueWasteAsync(
        MembershipContext ctx, Guid issueId, decimal quantity, string? unit, string reason,
        string? note, string? opKey, CancellationToken ct = default)
    {
        return await RecordIssueDispositionAsync(ctx, issueId, MaterialIssueTransactionKind.Waste,
            quantity, unit, reason, null, note, opKey, ct);
    }

    private async Task<Result<MaterialIssueDetails>> RecordIssueDispositionAsync(
        MembershipContext ctx, Guid issueId, MaterialIssueTransactionKind kind, decimal quantity,
        string? unit, string reason, Guid? destinationLocationId, string? note, string? opKey,
        CancellationToken ct)
    {
        if (!ctx.Has("inventory.consume")) return Result<MaterialIssueDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<MaterialIssueDetails>.Fail(writable.Error);
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000)
            return Result<MaterialIssueDetails>.Fail(Errors.Validation("A reason of 3-1000 characters is required."));
        note = Blank(note);
        if (note is not null && note.Length > 1000)
            return Result<MaterialIssueDetails>.Fail(Errors.Validation("Note is limited to 1000 characters."));
        if (kind == MaterialIssueTransactionKind.ReturnToQuarantine && !ctx.Has("quality.inspect"))
            return Result<MaterialIssueDetails>.Fail(Errors.Forbidden("Quarantine return requires quality.inspect."));
        opKey = Blank(opKey);
        if (opKey is not null)
        {
            var replayTx = await issues.FindTransactionByOpKeyAsync(ctx.OrgId, opKey, ct);
            if (replayTx is not null)
            {
                var replayIssue = await issues.GetAsync(replayTx.IssueId, ct);
                if (replayIssue is not null) return Result<MaterialIssueDetails>.Ok(await ToIssueDetailsAsync(ctx, replayIssue, ct));
            }
        }
        await using var dbTx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var issue = await issues.GetAsync(issueId, ct);
        if (issue is null || issue.OrgId != ctx.OrgId)
            return Result<MaterialIssueDetails>.Fail(Errors.NotFound("inventory-issue", issueId.ToString()));
        if (issue.Status != MaterialIssueStatus.Issued)
            return Result<MaterialIssueDetails>.Fail(Errors.Conflict("Only an open issue can receive dispositions."));
        var item = await items.GetAsync(issue.ItemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result<MaterialIssueDetails>.Fail(Errors.NotFound("inventory-item", issue.ItemId.ToString()));
        var converted = await ToBaseAsync(item, quantity, unit, ct);
        if (converted.IsFailure) return Result<MaterialIssueDetails>.Fail(converted.Error);
        var baseQty = converted.Value.BaseQuantity;
        var txs = await issues.ListTransactionsAsync(ctx.OrgId, issueId, 1000, ct);
        var consumed = txs.Where(t => t.Kind == MaterialIssueTransactionKind.Consumption).Sum(t => t.Quantity);
        var returned = txs.Where(t => t.Kind is MaterialIssueTransactionKind.ReturnToStock
            or MaterialIssueTransactionKind.ReturnToQuarantine).Sum(t => t.Quantity);
        var wasted = txs.Where(t => t.Kind == MaterialIssueTransactionKind.Waste).Sum(t => t.Quantity);
        var remaining = issue.Quantity - consumed - returned - wasted;
        if (baseQty > remaining)
            return Result<MaterialIssueDetails>.Fail(Errors.Validation(
                $"Quantity exceeds the remaining issued quantity {remaining:0.####}."));
        StockMovement? movement = null;
        if (kind is MaterialIssueTransactionKind.ReturnToStock or MaterialIssueTransactionKind.ReturnToQuarantine)
        {
            if (!destinationLocationId.HasValue)
                return Result<MaterialIssueDetails>.Fail(Errors.Validation("A destination location is required for a return."));
            var dest = await locations.GetAsync(destinationLocationId.Value, ct);
            if (dest is null || dest.OrgId != ctx.OrgId || !dest.IsActive)
                return Result<MaterialIssueDetails>.Fail(Errors.NotFound("destination-location", destinationLocationId.Value.ToString()));
            if (kind == MaterialIssueTransactionKind.ReturnToStock && dest.IsQuarantine)
                return Result<MaterialIssueDetails>.Fail(Errors.Validation("Normal restock cannot target a quarantine location."));
            var lot = issue.LotId.HasValue ? await lots.GetAsync(issue.LotId.Value, ct) : null;
            if (kind == MaterialIssueTransactionKind.ReturnToStock)
            {
                var eligible = await EnsureLotEligibleAsync(item, lot, dest.LocationId, ct);
                if (eligible.IsFailure) return Result<MaterialIssueDetails>.Fail(eligible.Error);
            }
            movement = new StockMovement
            {
                MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = issue.ItemId,
                LocationId = dest.LocationId, Type = StockMovementType.Return, Quantity = baseQty,
                Unit = item.Unit, EnteredQuantity = quantity, EnteredUnit = converted.Value.EnteredUnit,
                ConversionId = converted.Value.ConversionId, CaseId = issue.CaseId, TaskId = issue.TaskId,
                ReservationId = issue.ReservationId, Lot = lot?.LotNumber ?? issue.LotId?.ToString(),
                LotId = issue.LotId, ExpiryDate = lot?.ExpiryDate, Reason = reason,
                ActorMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
            };
            await movements.AddAsync(movement, ct);
            if (kind == MaterialIssueTransactionKind.ReturnToQuarantine)
            {
                if (lot is not null)
                {
                    lot.Status = InventoryLotStatus.Quarantined;
                    await lots.UpdateAsync(lot, ct);
                    if ((await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.InventoryLot, lot.LotId, ct)).Count == 0)
                        await holds.AddAsync(new QualityHold
                        {
                            HoldId = Guid.NewGuid(), OrgId = ctx.OrgId, ScopeKind = HoldScopeKind.InventoryLot,
                            ScopeId = lot.LotId, Reason = $"Returned to quarantine: {reason}",
                            Status = QualityHoldStatus.Active, CreatedByMembershipId = ctx.MembershipId,
                            CreatedAtUtc = clock.UtcNow
                        }, ct);
                }
            }
        }
        var tx = new MaterialIssueTransaction
        {
            TransactionId = Guid.NewGuid(), OrgId = ctx.OrgId, IssueId = issueId, Kind = kind,
            Quantity = baseQty, Unit = item.Unit, DestinationLocationId = destinationLocationId,
            MovementId = movement?.MovementId, Reason = reason, Note = note, Source = "Manual",
            OpKey = opKey, ActorMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await issues.AddTransactionAsync(tx, ct);
        if (remaining - baseQty == 0)
        {
            issue.Status = MaterialIssueStatus.Closed;
            await issues.UpdateAsync(issue, ct);
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            if (opKey is not null)
            {
                var raced = await issues.FindTransactionByOpKeyAsync(ctx.OrgId, opKey, ct);
                if (raced is not null)
                {
                    var replayIssue = await issues.GetAsync(raced.IssueId, ct);
                    if (replayIssue is not null) return Result<MaterialIssueDetails>.Ok(await ToIssueDetailsAsync(ctx, replayIssue, ct));
                }
            }
            return Result<MaterialIssueDetails>.Fail(Errors.Conflict("The issue changed concurrently; refresh and retry."));
        }
        await dbTx.CommitAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            kind switch
            {
                MaterialIssueTransactionKind.Consumption => "inventory.material-consumed",
                MaterialIssueTransactionKind.Waste => "inventory.issue-wasted",
                _ => "inventory.issue-returned"
            }, "inventory-issue", issueId.ToString(), "success",
            detail: $"{baseQty:0.####} {item.Unit} {item.Sku}", reason: reason, ct: ct);
        return Result<MaterialIssueDetails>.Ok(await ToIssueDetailsAsync(ctx, issue, ct));
    }

    public async Task<Result<InventoryCenterOverview>> GetOverviewAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<InventoryCenterOverview>.Fail(Errors.Forbidden());
        var itemPage = await items.SearchAsync(ctx.OrgId, null, null, true, 1, 2000, ct);
        var activeLots = await lots.SearchAsync(ctx.OrgId, null, null, null, null, 1, 1, ct);
        var expiring = await lots.SearchAsync(ctx.OrgId, null, null, null, true, 1, 2000, ct);
        var quarantined = await lots.SearchAsync(ctx.OrgId, null, "Quarantined", null, null, 1, 1, ct);
        var awaiting = await lots.SearchAsync(ctx.OrgId, null, "AwaitingInspection", null, null, 1, 1, ct);
        var expired = expiring.Items.Count(l => l.ExpiryDate.HasValue && l.ExpiryDate.Value < Today(clock));
        var lowStock = 0;
        foreach (var item in itemPage.Items)
        {
            var itemLocations = await locations.ListAsync(ctx.OrgId, true, ct);
            foreach (var location in itemLocations)
            {
                var onHand = await movements.OnHandAsync(ctx.OrgId, item.ItemId, location.LocationId, ct);
                var reserved = await reservations.ReservedTotalAsync(ctx.OrgId, item.ItemId, location.LocationId, ct);
                var blocked = location.IsQuarantine ? onHand : await movements.IneligibleOnHandAsync(
                    ctx.OrgId, item.ItemId, location.LocationId, Today(clock), item.RequiresExpiry, ct);
                var available = Math.Max(0m, onHand - reserved - blocked);
                if (item.ReorderThreshold.HasValue && available < item.ReorderThreshold.Value
                    && (onHand != 0 || reserved != 0))
                {
                    lowStock++;
                    break;
                }
            }
        }
        var activeReservations = await reservations.SearchAsync(ctx.OrgId, null, null, null, "Active", 1, 1, ct);
        var openIssues = await issues.SearchAsync(ctx.OrgId, null, null, null, null, "Issued", 1, 1, ct);
        var activeHolds = (await holds.ListRecentAsync(ctx.OrgId, 500, ct))
            .Count(h => h.Status == QualityHoldStatus.Active && h.ScopeKind == HoldScopeKind.InventoryLot);
        var notes = new List<string>
        {
            "On-hand and available quantities are derived from posted movements and active reservations; no stored balance is exposed.",
            "Historical movements with a free-text lot but no lot master are reported as legacy/unknown provenance, not as verified lot records."
        };
        var noteCodes = new List<string>
        {
            "inventory.note.derivedQuantities",
            "inventory.note.legacyLotProvenance"
        };
        return Result<InventoryCenterOverview>.Ok(new InventoryCenterOverview(
            itemPage.Total, itemPage.Items.Count(i => i.TrackingMode == InventoryTrackingMode.Lot),
            activeLots.Total, expiring.Items.Count(l => l.ExpiryDate >= Today(clock)
                && l.ExpiryDate <= Today(clock).AddDays(30)),
            expired, quarantined.Total, awaiting.Total, lowStock, activeReservations.Total,
            openIssues.Total, activeHolds, clock.UtcNow, notes, noteCodes));
    }

    public async Task<Result<IReadOnlyList<InventoryShortageRow>>> GetShortagesAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<IReadOnlyList<InventoryShortageRow>>.Fail(Errors.Forbidden());
        var itemPage = await items.SearchAsync(ctx.OrgId, null, null, true, 1, 200, ct);
        var locationRows = await locations.ListAsync(ctx.OrgId, true, ct);
        var output = new List<InventoryShortageRow>();
        foreach (var item in itemPage.Items)
        {
            decimal onHand = 0, reserved = 0, blocked = 0;
            foreach (var location in locationRows)
            {
                var locOnHand = await movements.OnHandAsync(ctx.OrgId, item.ItemId, location.LocationId, ct);
                onHand += locOnHand;
                reserved += await reservations.ReservedTotalAsync(ctx.OrgId, item.ItemId, location.LocationId, ct);
                blocked += location.IsQuarantine ? locOnHand : await movements.IneligibleOnHandAsync(
                    ctx.OrgId, item.ItemId, location.LocationId, Today(clock), item.RequiresExpiry, ct);
            }
            var available = Math.Max(0m, onHand - reserved - blocked);
            var below = item.ReorderThreshold.HasValue && available < item.ReorderThreshold.Value;
            if (!below) continue;
            var lotCount = (await lots.ListByItemAsync(ctx.OrgId, item.ItemId, 200, ct)).Count;
            output.Add(new InventoryShortageRow(item.ItemId, item.Sku, item.Name, item.Unit,
                onHand, reserved, available, item.ReorderThreshold, below, lotCount));
        }
        return Result<IReadOnlyList<InventoryShortageRow>>.Ok(output.OrderBy(r => r.Available).ToList());
    }

    public async Task<Result<LotForwardTrace>> TraceForwardAsync(
        MembershipContext ctx, Guid lotId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<LotForwardTrace>.Fail(Errors.Forbidden());
        var detail = await GetLotAsync(ctx, lotId, ct);
        if (detail.IsFailure) return Result<LotForwardTrace>.Fail(detail.Error);
        var lot = detail.Value;
        var movementRows = await movements.ListByLotAsync(ctx.OrgId, lotId, 500, ct);
        var issuePage = await issues.SearchAsync(ctx.OrgId, lot.ItemId, lotId, null, null, null, 1, 200, ct);
        var issueRows = new List<MaterialIssueDetails>();
        foreach (var issue in issuePage.Items)
            issueRows.Add(await ToIssueDetailsAsync(ctx, issue, ct));
        // Affected cases/tasks come from the ledger too: a Consume/Reserve row names
        // the case even when no MaterialIssue row was ever recorded.
        var rollup = InventoryTraceRollup.From(movementRows, issueRows);
        var caseNumbers = new List<string>();
        foreach (var id in rollup.CaseIds)
        {
            var kase = await cases.GetAsync(id, ct);
            if (kase is not null && kase.OrgId == ctx.OrgId) caseNumbers.Add(kase.CaseNumber);
        }
        var notes = new List<string>
        {
            "Forward trace uses only posted receipts/issues/returns and explicit production references.",
            "A reservation is not proof of physical issue or actual consumption.",
            "Absence of a downstream link is reported as unknown, not as proof that material was unused."
        };
        var noteCodes = new List<string>
        {
            "inventory.note.forwardTraceScope",
            "inventory.note.reservationNotIssue",
            "inventory.note.missingLinkUnknown"
        };
        if (lot.OnHand > 0)
        {
            notes.Add("Physical on-hand remains at one or more locations.");
            noteCodes.Add("inventory.note.onHandRemains");
        }
        if (lot.HasActiveQualityHold)
        {
            notes.Add("The lot has an active quality hold; affected reservations must be revalidated.");
            noteCodes.Add("inventory.note.activeQualityHold");
        }
        var movementViews = new List<LotTraceMovement>();
        foreach (var m in movementRows) movementViews.Add(await ToTraceMovementAsync(ctx, m, ct));
        return Result<LotForwardTrace>.Ok(new LotForwardTrace(lot, movementViews, issueRows,
            rollup.CaseIds, caseNumbers.Distinct().ToList(), rollup.TaskIds, notes, noteCodes));
    }

    public async Task<Result<LotBackwardTrace>> TraceBackwardAsync(
        MembershipContext ctx, Guid lotId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<LotBackwardTrace>.Fail(Errors.Forbidden());
        var detail = await GetLotAsync(ctx, lotId, ct);
        if (detail.IsFailure) return Result<LotBackwardTrace>.Fail(detail.Error);
        var rows = await movements.ListByLotAsync(ctx.OrgId, lotId, 500, ct);
        var receipts = new List<LotTraceMovement>();
        foreach (var m in rows.Where(m => m.Type is StockMovementType.Receipt or StockMovementType.Opening))
            receipts.Add(await ToTraceMovementAsync(ctx, m, ct));
        var notes = new List<string>
        {
            "Backward trace shows the recorded receipt movement and lot provenance.",
            "Supplier/manufacturer lot fields are shown only when supplied; they were never generated by the product."
        };
        var noteCodes = new List<string>
        {
            "inventory.note.backwardTraceScope",
            "inventory.note.lotFieldsSupplied"
        };
        if (detail.Value.SupplierLot is null)
        {
            notes.Add("Supplier lot is missing.");
            noteCodes.Add("inventory.note.supplierLotMissing");
        }
        if (detail.Value.ManufacturerLot is null)
        {
            notes.Add("Manufacturer lot is missing.");
            noteCodes.Add("inventory.note.manufacturerLotMissing");
        }
        if (detail.Value.ReceiptMovementId is null)
        {
            notes.Add("No receipt movement is linked.");
            noteCodes.Add("inventory.note.noReceiptMovement");
        }
        return Result<LotBackwardTrace>.Ok(new LotBackwardTrace(detail.Value, receipts, notes, noteCodes));
    }

    public async Task<Result<LotRecallImpact>> GetRecallImpactAsync(
        MembershipContext ctx, Guid lotId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<LotRecallImpact>.Fail(Errors.Forbidden());
        var forward = await TraceForwardAsync(ctx, lotId, ct);
        if (forward.IsFailure) return Result<LotRecallImpact>.Fail(forward.Error);
        var f = forward.Value;
        var issueRows = await issues.SearchAsync(ctx.OrgId, f.Lot.ItemId, lotId, null, null, null, 1, 500, ct);
        var issueDetails = new List<MaterialIssueDetails>();
        foreach (var i in issueRows.Items)
            issueDetails.Add(await ToIssueDetailsAsync(ctx, i, ct));
        // Impact derives from ledger movements as well as issue rows so a consumed
        // reservation (Consume -20 g → case) is never under-reported.
        var movementRows = await movements.ListByLotAsync(ctx.OrgId, lotId, 500, ct);
        var rollup = InventoryTraceRollup.From(movementRows, issueDetails);
        var activeHolds = await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.InventoryLot, lotId, ct);
        var notes = new List<string>
        {
            "Impact is based only on explicit lot/issue references; missing links are unknown, not unaffected.",
            "Quality disposition and product decisions remain outside inventory authority."
        };
        var noteCodes = new List<string>
        {
            "inventory.note.impactScope",
            "inventory.note.dispositionOutsideInventory"
        };
        return Result<LotRecallImpact>.Ok(new LotRecallImpact(f.Lot.LotId, f.Lot.LotNumber,
            f.Lot.ItemId, f.Lot.ItemSku, f.Lot.ItemName, f.Lot.OnHand, f.Lot.Reserved,
            rollup.Issued, rollup.Consumed, rollup.Returned, rollup.Wasted, 0m, f.Lot.Locations, issueDetails,
            rollup.CaseIds, f.CaseNumbers, rollup.TaskIds, activeHolds.Select(h => h.HoldId).ToList(),
            notes, noteCodes));
    }

    // ----- shaping -----

    private async Task<Result<InventoryLot>> LoadLotForQualityAsync(
        MembershipContext ctx, Guid lotId, CancellationToken ct)
    {
        var lot = await lots.GetAsync(lotId, ct);
        if (lot is null || lot.OrgId != ctx.OrgId)
            return Result<InventoryLot>.Fail(Errors.NotFound("lot", lotId.ToString()));
        return Result<InventoryLot>.Ok(lot);
    }

    private async Task<Result> RequireCaseTaskRefsAsync(Guid orgId, Guid? caseId, Guid? taskId,
        CancellationToken ct)
    {
        if (caseId.HasValue)
        {
            var kase = await cases.GetAsync(caseId.Value, ct);
            if (kase is null || kase.OrgId != orgId)
                return Result.Fail(Errors.NotFound("case", caseId.Value.ToString()));
            if (kase.Status != CaseStatus.Accepted && kase.Status != CaseStatus.Completed)
                return Result.Fail(Errors.Conflict("Material requires an accepted or completed case."));
        }
        if (taskId.HasValue)
        {
            var task = await tasks.GetAsync(taskId.Value, ct);
            if (task is null || task.OrgId != orgId)
                return Result.Fail(Errors.NotFound("production-task", taskId.Value.ToString()));
            if (caseId.HasValue && task.CaseId != caseId.Value)
                return Result.Fail(Errors.Validation("Task does not belong to the given case."));
            if (task.Status == ProductionTaskStatus.Completed || task.Status == ProductionTaskStatus.Cancelled)
                return Result.Fail(Errors.Conflict("Material requires an open production task."));
        }
        return Result.Ok();
    }

    private async Task<InventoryLotDetails> ToLotDetailsAsync(MembershipContext ctx, InventoryLot lot,
        CancellationToken ct)
    {
        var item = await items.GetAsync(lot.ItemId, ct);
        var today = Today(clock);
        var onHand = await movements.OnHandByLotAsync(ctx.OrgId, lot.LotId, null, ct);
        var activeReservations = await reservations.ListActiveForLotAsync(ctx.OrgId, lot.LotId, 500, ct);
        var reserved = activeReservations.Sum(r => r.RemainingQty);
        var activeHolds = await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.InventoryLot, lot.LotId, ct);
        var isExpired = (lot.UsableUntilDate ?? lot.ExpiryDate) is { } effectiveExpiry && effectiveExpiry < today;
        var expiryUnknown = item?.RequiresExpiry == true && !lot.ExpiryDate.HasValue;
        var lotEligible = lot.Status == InventoryLotStatus.Accepted && !isExpired && !expiryUnknown && activeHolds.Count == 0;
        var locationQuantities = (await movements.LotQuantitiesAsync(ctx.OrgId, lot.ItemId, lot.LotId, ct))
            .Where(q => q.Quantity != 0).ToList();
        var locationRows = new List<LotStockPosition>();
        foreach (var q in locationQuantities)
        {
            var location = await locations.GetAsync(q.LocationId, ct);
            if (location is null || location.OrgId != ctx.OrgId) continue;
            var locReserved = activeReservations.Where(r => r.LocationId == q.LocationId).Sum(r => r.RemainingQty);
            var locQuarantined = await movements.QuarantinedQuantityAsync(ctx.OrgId, lot.ItemId, q.LocationId, lot.LotId, ct);
            var available = lotEligible && !location.IsQuarantine
                ? Math.Max(0m, q.Quantity - locReserved - locQuarantined) : 0m;
            locationRows.Add(new LotStockPosition(location.LocationId, location.Name, q.Quantity,
                locReserved, available, location.IsQuarantine));
        }
        var availableTotal = locationRows.Sum(l => l.Available);
        return new InventoryLotDetails(lot.LotId, lot.ItemId, item?.Sku ?? "?", item?.Name ?? "?",
            lot.LotNumber, lot.SupplierLot, lot.ManufacturerLot, lot.SupplierId, lot.PurchaseOrderId,
            lot.ReceiptMovementId, lot.InitialLocationId, lot.Status.ToString(), lot.InspectionRequired,
            lot.ManufactureDate, lot.ExpiryDate, lot.ReceivedAtUtc, lot.Notes, onHand, reserved,
            availableTotal, isExpired, expiryUnknown, activeHolds.Count > 0, locationRows);
    }

    private async Task<MaterialIssueDetails> ToIssueDetailsAsync(MembershipContext ctx,
        MaterialIssue issue, CancellationToken ct)
    {
        var item = await items.GetAsync(issue.ItemId, ct);
        var lot = issue.LotId.HasValue ? await lots.GetAsync(issue.LotId.Value, ct) : null;
        var location = await locations.GetAsync(issue.LocationId, ct);
        var kase = issue.CaseId.HasValue ? await cases.GetAsync(issue.CaseId.Value, ct) : null;
        var txs = await issues.ListTransactionsAsync(ctx.OrgId, issue.IssueId, 500, ct);
        var txOut = new List<MaterialIssueTransactionDetails>();
        foreach (var tx in txs)
        {
            string? destName = null;
            if (tx.DestinationLocationId.HasValue)
            {
                var dest = await locations.GetAsync(tx.DestinationLocationId.Value, ct);
                if (dest is not null && dest.OrgId == ctx.OrgId) destName = dest.Name;
            }
            txOut.Add(new MaterialIssueTransactionDetails(tx.TransactionId, tx.Kind.ToString(),
                tx.Quantity, tx.Unit, tx.DestinationLocationId, destName, tx.MovementId, tx.Reason,
                tx.Note, tx.Source, tx.ActorMembershipId, tx.CreatedAtUtc));
        }
        var consumed = txOut.Where(t => t.Kind == MaterialIssueTransactionKind.Consumption.ToString()).Sum(t => t.Quantity);
        var returned = txOut.Where(t => t.Kind is "ReturnToStock" or "ReturnToQuarantine").Sum(t => t.Quantity);
        var wasted = txOut.Where(t => t.Kind == MaterialIssueTransactionKind.Waste.ToString()).Sum(t => t.Quantity);
        return new MaterialIssueDetails(issue.IssueId, issue.ItemId, item?.Sku ?? "?",
            item?.Name ?? "?", issue.LotId, lot?.LotNumber, issue.LocationId, location?.Name ?? "?",
            issue.ReservationId, issue.CaseId, kase?.CaseNumber, issue.TaskId, issue.Reference,
            issue.Quantity, issue.Unit, issue.Status.ToString(), consumed, returned, wasted,
            Math.Max(0m, issue.Quantity - consumed - returned - wasted), issue.Notes,
            issue.IssuedByMembershipId, issue.IssuedAtUtc, txOut);
    }

    private async Task<LotTraceMovement> ToTraceMovementAsync(MembershipContext ctx,
        StockMovement m, CancellationToken ct)
    {
        string? locationName = null;
        if (m.LocationId.HasValue)
        {
            var location = await locations.GetAsync(m.LocationId.Value, ct);
            if (location is not null && location.OrgId == ctx.OrgId) locationName = location.Name;
        }
        string? caseNumber = null;
        if (m.CaseId.HasValue)
        {
            var kase = await cases.GetAsync(m.CaseId.Value, ct);
            if (kase is not null && kase.OrgId == ctx.OrgId) caseNumber = kase.CaseNumber;
        }
        return new LotTraceMovement(m.MovementId, m.Type.ToString(), m.Quantity, m.Unit,
            m.LocationId, locationName, m.CaseId, caseNumber, m.TaskId, m.ReservationId, m.Lot,
            m.CreatedAtUtc, null);
    }

    private static string? AppendNote(string? existing, string? added)
    {
        added = Blank(added);
        if (added is null) return existing;
        return string.IsNullOrWhiteSpace(existing) ? added : $"{existing} · {added}";
    }

    private static bool TryKind(string? value, out MaterialIssueTransactionKind kind) =>
        Enum.TryParse(value, true, out kind) && Enum.IsDefined(kind);

    private static UnitConversionDetails ToConversionView(InventoryUnitConversion c) => new(
        c.ConversionId, c.ItemId, c.FromUnit, c.ToUnit, c.Factor, c.Approved,
        c.EffectiveFrom, c.EffectiveTo, c.Note);

    private static StockLocationDetails ToLocationView(StockLocation l) => new(
        l.LocationId, l.Name, l.IsActive, l.Code, l.BranchId, l.ParentLocationId,
        l.LocationType.ToString(), l.IsQuarantine);
}
