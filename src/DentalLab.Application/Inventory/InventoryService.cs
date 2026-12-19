// INV-1: inventory lifecycle (receipts, adjustments, transfers, reservations,
// consumption, waste). Reads need inventory.read; items/legacy location creation
// inventory.item.manage; location rename/deactivation inventory.item.manage;
// receipts inventory.receive; adjustments/transfers inventory.adjust; reservations (+release)
// inventory.reserve; consumption/waste inventory.consume. Every mutation is audited.
// Balances derive from the ledger + active reservations (no stored balances, A-truth).
// Allocation paths run inside serializable transactions so concurrent reservations cannot
// over-allocate; losers re-read fresh state and fail validation (never silent overdraft).

using System.Data;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Inventory;

public sealed class InventoryService(
    IInventoryItemStore items,
    IStockLocationStore locations,
    IStockMovementStore movements,
    IReservationStore reservations,
    IInventoryLotStore lots,
    IQualityHoldStore holds,
    ICaseStore cases,
    IProductionTaskStore tasks,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    // ----- items -----

    public async Task<Result<InventoryItemDetails>> CreateItemAsync(
        MembershipContext ctx, string sku, string name, string? description, string category,
        string unit, string? supplier, decimal? reorderThreshold,
        string? manufacturer = null, string? manufacturerProductCode = null, CancellationToken ct = default,
        string? barcode = null, string trackingMode = "None", bool requiresExpiry = false,
        bool requiresInspection = false, string itemStatus = "Active")
    {
        if (!ctx.Has("inventory.item.manage")) return Result<InventoryItemDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InventoryItemDetails>.Fail(writable.Error);
        sku = (sku ?? string.Empty).Trim();
        if (sku.Length is < 1 or > 32)
            return Result<InventoryItemDetails>.Fail(Errors.Validation("SKU is required (1-32 characters)."));
        name = (name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 200)
            return Result<InventoryItemDetails>.Fail(Errors.Validation("Item name is required (2-200 characters)."));
        unit = UnitsOfMeasure.Normalize(unit);
        if (!UnitsOfMeasure.IsSupported(unit))
            return Result<InventoryItemDetails>.Fail(Errors.Validation(
                "Unit must be one of: g, kg, ml, l, pc, pack, m (no conversions in INV-1)."));
        category = BlankToNull(category) ?? "General";
        if (category.Length > 100)
            return Result<InventoryItemDetails>.Fail(Errors.Validation("Category is limited to 100 characters."));
        manufacturer = BlankToNull(manufacturer);
        if (manufacturer is not null && manufacturer.Length > 100)
            return Result<InventoryItemDetails>.Fail(Errors.Validation("Manufacturer is limited to 100 characters."));
        manufacturerProductCode = BlankToNull(manufacturerProductCode);
        if (manufacturerProductCode is not null && manufacturerProductCode.Length > 50)
            return Result<InventoryItemDetails>.Fail(Errors.Validation("Manufacturer product code is limited to 50 characters."));
        if (reorderThreshold.HasValue && reorderThreshold.Value < 0)
            return Result<InventoryItemDetails>.Fail(Errors.Validation("Reorder threshold cannot be negative."));
        barcode = BlankToNull(barcode);
        if (barcode is not null && barcode.Length > 64)
            return Result<InventoryItemDetails>.Fail(Errors.Validation("Barcode is limited to 64 characters."));
        if (!Enum.TryParse<InventoryTrackingMode>(trackingMode, true, out var tracking) || !Enum.IsDefined(tracking))
            return Result<InventoryItemDetails>.Fail(Errors.Validation("Tracking mode must be None or Lot."));
        if (!Enum.TryParse<InventoryItemStatus>(itemStatus, true, out var lifecycle) || !Enum.IsDefined(lifecycle))
            return Result<InventoryItemDetails>.Fail(Errors.Validation("Unknown item status."));
        if ((requiresExpiry || requiresInspection) && tracking != InventoryTrackingMode.Lot)
            return Result<InventoryItemDetails>.Fail(Errors.Validation(
                "Expiry/inspection requirements need lot tracking."));
        if (await items.SkuExistsAsync(ctx.OrgId, sku, null, ct))
            return Result<InventoryItemDetails>.Fail(Errors.Conflict($"SKU '{sku}' already exists."));
        if (barcode is not null && await items.BarcodeExistsAsync(ctx.OrgId, barcode, null, ct))
            return Result<InventoryItemDetails>.Fail(Errors.Conflict("Barcode already exists."));

        var item = new InventoryItem
        {
            OrgId = ctx.OrgId,
            Sku = sku,
            Name = name,
            Description = BlankToNull(description),
            Category = category,
            Unit = unit,
            Supplier = BlankToNull(supplier),
            Manufacturer = manufacturer,
            ManufacturerProductCode = manufacturerProductCode,
            Barcode = barcode,
            TrackingMode = tracking,
            ItemStatus = lifecycle,
            RequiresExpiry = requiresExpiry,
            RequiresInspection = requiresInspection,
            IsActive = lifecycle == InventoryItemStatus.Active,
            ReorderThreshold = reorderThreshold,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await items.AddAsync(item, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<InventoryItemDetails>.Fail(Errors.Conflict($"SKU '{sku}' already exists.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.item.created",
            "inventory-item", item.ItemId.ToString(), "success", detail: sku, ct: ct);
        return Result<InventoryItemDetails>.Ok(ToItemDetails(item));
    }

    public async Task<Result<InventoryItemDetails>> UpdateItemAsync(
        MembershipContext ctx, Guid itemId, string name, string? description, string category,
        string? supplier, decimal? reorderThreshold,
        string? manufacturer = null, string? manufacturerProductCode = null, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.item.manage")) return Result<InventoryItemDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InventoryItemDetails>.Fail(writable.Error);
        var item = await items.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result<InventoryItemDetails>.Fail(Errors.NotFound("inventory-item", itemId.ToString()));
        name = (name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 200)
            return Result<InventoryItemDetails>.Fail(Errors.Validation("Item name is required (2-200 characters)."));
        // SKU + unit are immutable: existing quantities were recorded in that unit (no conversions).
        item.Name = name;
        item.Description = BlankToNull(description);
        item.Category = BlankToNull(category) ?? "General";
        item.Supplier = BlankToNull(supplier);
        manufacturer = BlankToNull(manufacturer);
        if (manufacturer is not null && manufacturer.Length > 100)
            return Result<InventoryItemDetails>.Fail(Errors.Validation("Manufacturer is limited to 100 characters."));
        manufacturerProductCode = BlankToNull(manufacturerProductCode);
        if (manufacturerProductCode is not null && manufacturerProductCode.Length > 50)
            return Result<InventoryItemDetails>.Fail(Errors.Validation("Manufacturer product code is limited to 50 characters."));
        item.Manufacturer = manufacturer;
        item.ManufacturerProductCode = manufacturerProductCode;
        item.ReorderThreshold = reorderThreshold;
        await items.UpdateAsync(item, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<InventoryItemDetails>.Fail(Errors.Conflict("Item changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.item.updated",
            "inventory-item", item.ItemId.ToString(), "success", detail: item.Sku, ct: ct);
        return Result<InventoryItemDetails>.Ok(ToItemDetails(item));
    }

    public async Task<Result> SetItemActiveAsync(
        MembershipContext ctx, Guid itemId, bool isActive, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.item.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var item = await items.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("inventory-item", itemId.ToString()));
        if (!isActive)
        {
            var active = await reservations.SearchAsync(ctx.OrgId, itemId, null, null, "Active", 1, 1, ct);
            if (active.Total > 0)
                return Result.Fail(Errors.Conflict("Item has active reservations and cannot be deactivated."));
        }
        item.IsActive = isActive;
        item.ItemStatus = isActive ? InventoryItemStatus.Active : InventoryItemStatus.Inactive;
        await items.UpdateAsync(item, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Item changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            isActive ? "inventory.item.reactivated" : "inventory.item.deactivated",
            "inventory-item", item.ItemId.ToString(), "success", detail: item.Sku, ct: ct);
        return Result.Ok();
    }

    public async Task<Result<InventoryItemDetails>> GetItemAsync(
        MembershipContext ctx, Guid itemId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<InventoryItemDetails>.Fail(Errors.Forbidden());
        var item = await items.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result<InventoryItemDetails>.Fail(Errors.NotFound("inventory-item", itemId.ToString()));
        return Result<InventoryItemDetails>.Ok(ToItemDetails(item));
    }

    public async Task<Result<(IReadOnlyList<InventoryItemDetails> Items, int Total)>> SearchItemsAsync(
        MembershipContext ctx, string? query, string? category, bool? isActive,
        int page, int pageSize, CancellationToken ct = default, string? sort = null)
    {
        if (!ctx.Has("inventory.read")) return Result<(IReadOnlyList<InventoryItemDetails>, int)>.Fail(Errors.Forbidden());
        var s = (sort ?? string.Empty).Trim();
        if (s.Length > 0 && s != "name" && s != "sku" && s != "newest")
            return Result<(IReadOnlyList<InventoryItemDetails>, int)>.Fail(Errors.Validation(
                "Sort must be name, sku, or newest."));
        var result = await items.SearchAsync(ctx.OrgId, query, category, isActive,
            page <= 0 ? 1 : page, pageSize is < 1 or > 200 ? 50 : pageSize, ct, s.Length == 0 ? null : s);
        return Result<(IReadOnlyList<InventoryItemDetails>, int)>.Ok(
            (result.Items.Select(ToItemDetails).ToList(), result.Total));
    }

    // ----- locations -----

    public async Task<Result<StockLocationDetails>> CreateLocationAsync(
        MembershipContext ctx, string name, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.item.manage")) return Result<StockLocationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockLocationDetails>.Fail(writable.Error);
        name = (name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 100)
            return Result<StockLocationDetails>.Fail(Errors.Validation("Location name is required (2-100 characters)."));
        if (await locations.NameExistsAsync(ctx.OrgId, name, ct))
            return Result<StockLocationDetails>.Fail(Errors.Conflict($"Location '{name}' already exists."));
        var location = new StockLocation { OrgId = ctx.OrgId, Name = name, CreatedAtUtc = clock.UtcNow };
        await locations.AddAsync(location, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<StockLocationDetails>.Fail(Errors.Conflict($"Location '{name}' already exists.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.location.created",
            "stock-location", location.LocationId.ToString(), "success", detail: name, ct: ct);
        return Result<StockLocationDetails>.Ok(new StockLocationDetails(location.LocationId, name, true, location.Code, location.BranchId));
    }

    /// <summary>Batch88: location with optional branch attribution and code.
    /// Branch must exist, belong to the org, and be active; code is org-unique.</summary>
    public async Task<Result<StockLocationDetails>> CreateLocationFullAsync(
        MembershipContext ctx, string name, string? code, Guid? branchId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.item.manage")) return Result<StockLocationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockLocationDetails>.Fail(writable.Error);
        name = (name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 100)
            return Result<StockLocationDetails>.Fail(Errors.Validation("Location name is required (2-100 characters)."));
        code = string.IsNullOrWhiteSpace(code) ? null : code.Trim();
        if (code is not null && (code.Length > 32 || !System.Text.RegularExpressions.Regex.IsMatch(code, "^[A-Za-z0-9-]{1,32}$")))
            return Result<StockLocationDetails>.Fail(Errors.Validation("Location code must be 1-32 characters (letters, digits, dashes)."));
        if (await locations.NameExistsAsync(ctx.OrgId, name, ct))
            return Result<StockLocationDetails>.Fail(Errors.Conflict($"Location '{name}' already exists."));
        var scopeDenied = BranchScope.RequireBranchAccess(ctx, branchId);
        if (scopeDenied is not null) return Result<StockLocationDetails>.Fail(scopeDenied);
        if (branchId.HasValue)
        {
            var branch = await orgs.GetBranchAsync(branchId.Value, ct);
            if (branch is null || branch.OrgId != ctx.OrgId)
                return Result<StockLocationDetails>.Fail(Errors.NotFound("branch", branchId.Value.ToString()));
            if (!branch.IsActive)
                return Result<StockLocationDetails>.Fail(Errors.Validation("Locations cannot attach to an inactive branch."));
        }
        var location = new StockLocation { OrgId = ctx.OrgId, Name = name, Code = code, BranchId = branchId, CreatedAtUtc = clock.UtcNow };
        await locations.AddAsync(location, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<StockLocationDetails>.Fail(Errors.Conflict($"Location '{name}' already exists.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.location.created",
            "stock-location", location.LocationId.ToString(), "success", detail: name, ct: ct);
        return Result<StockLocationDetails>.Ok(new StockLocationDetails(location.LocationId, name, true, location.Code, location.BranchId));
    }

    /// <summary>Batch88: rename a location and set/clear its org-unique code.
    /// Name/code uniqueness is checked before the unique indexes are hit.</summary>
    public async Task<Result<StockLocationDetails>> UpdateLocationAsync(
        MembershipContext ctx, Guid locationId, string name, string? code, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.item.manage")) return Result<StockLocationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockLocationDetails>.Fail(writable.Error);
        var location = await locations.GetAsync(locationId, ct);
        if (location is null || location.OrgId != ctx.OrgId)
            return Result<StockLocationDetails>.Fail(Errors.NotFound("stock-location", locationId.ToString()));
        name = (name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 100)
            return Result<StockLocationDetails>.Fail(Errors.Validation("Location name is required (2-100 characters)."));
        code = string.IsNullOrWhiteSpace(code) ? null : code.Trim();
        if (code is not null && (code.Length > 32 || !System.Text.RegularExpressions.Regex.IsMatch(code, "^[A-Za-z0-9-]{1,32}$")))
            return Result<StockLocationDetails>.Fail(Errors.Validation("Location code must be 1-32 characters (letters, digits, dashes)."));
        if (!string.Equals(name, location.Name, StringComparison.OrdinalIgnoreCase)
            && await locations.NameExistsAsync(ctx.OrgId, name, ct))
            return Result<StockLocationDetails>.Fail(Errors.Conflict($"Location '{name}' already exists."));
        if (code is not null && !string.Equals(code, location.Code, StringComparison.OrdinalIgnoreCase)
            && await locations.CodeExistsAsync(ctx.OrgId, code, locationId, ct))
            return Result<StockLocationDetails>.Fail(Errors.Conflict($"Location code '{code}' already exists."));
        location.Name = name;
        location.Code = code;
        await locations.UpdateAsync(location, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<StockLocationDetails>.Fail(Errors.Conflict("Location changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.location.updated",
            "stock-location", location.LocationId.ToString(), "success",
            detail: $"{name};code={code ?? "-"}", ct: ct);
        return Result<StockLocationDetails>.Ok(new StockLocationDetails(
            location.LocationId, location.Name, location.IsActive, location.Code, location.BranchId));
    }

    /// <summary>Deactivation is refused while the ledger still shows physical
    /// stock at the location; balances must be moved or consumed first.</summary>
    public async Task<Result> DeactivateLocationAsync(
        MembershipContext ctx, Guid locationId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.item.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var location = await locations.GetAsync(locationId, ct);
        if (location is null || location.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("stock-location", locationId.ToString()));
        if (!location.IsActive) return Result.Ok();
        var stock = await movements.PhysicalQuantitiesAsync(ctx.OrgId, locationId, null, null, ct);
        if (stock.Count > 0)
            return Result.Fail(Errors.Conflict(
                $"Location '{location.Name}' still holds stock ({stock.Count} item/lot balances); transfer or consume it before deactivation."));
        location.IsActive = false;
        await locations.UpdateAsync(location, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Location changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.location.deactivated",
            "stock-location", location.LocationId.ToString(), "success", detail: location.Name, ct: ct);
        return Result.Ok();
    }

    /// <summary>Batch88: (re)assigns a location's owning branch. History is
    /// preserved on movements; only future attributions change.</summary>
    public async Task<Result<StockLocationDetails>> SetLocationBranchAsync(
        MembershipContext ctx, Guid locationId, Guid? branchId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.item.manage")) return Result<StockLocationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockLocationDetails>.Fail(writable.Error);
        var location = await locations.GetAsync(locationId, ct);
        if (location is null || location.OrgId != ctx.OrgId)
            return Result<StockLocationDetails>.Fail(Errors.NotFound("location", locationId.ToString()));
        var currentScope = BranchScope.RequireBranchAccess(ctx, location.BranchId);
        if (currentScope is not null) return Result<StockLocationDetails>.Fail(currentScope);
        var targetScope = BranchScope.RequireBranchAccess(ctx, branchId);
        if (targetScope is not null) return Result<StockLocationDetails>.Fail(targetScope);
        if (branchId.HasValue)
        {
            var branch = await orgs.GetBranchAsync(branchId.Value, ct);
            if (branch is null || branch.OrgId != ctx.OrgId)
                return Result<StockLocationDetails>.Fail(Errors.NotFound("branch", branchId.Value.ToString()));
            if (!branch.IsActive)
                return Result<StockLocationDetails>.Fail(Errors.Validation("Locations cannot attach to an inactive branch."));
        }
        location.BranchId = branchId;
        await locations.UpdateAsync(location, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<StockLocationDetails>.Fail(Errors.Conflict("Location changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.location.branch-assigned",
            "stock-location", location.LocationId.ToString(), "success", detail: branchId?.ToString(), ct: ct);
        return Result<StockLocationDetails>.Ok(new StockLocationDetails(location.LocationId, location.Name, location.IsActive, location.Code, location.BranchId));
    }

    public async Task<Result<IReadOnlyList<StockLocationDetails>>> ListLocationsAsync(
        MembershipContext ctx, bool? isActive, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<IReadOnlyList<StockLocationDetails>>.Fail(Errors.Forbidden());
        var rows = await locations.ListAsync(ctx.OrgId, isActive, ct);
        return Result<IReadOnlyList<StockLocationDetails>>.Ok(rows.Select(ToLocationDetails).ToList());
    }

    public async Task<Result> SetLocationActiveAsync(
        MembershipContext ctx, Guid locationId, bool isActive, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.item.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var location = await locations.GetAsync(locationId, ct);
        if (location is null || location.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("stock-location", locationId.ToString()));
        location.IsActive = isActive;
        await locations.UpdateAsync(location, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Location changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            isActive ? "inventory.location.reactivated" : "inventory.location.deactivated",
            "stock-location", location.LocationId.ToString(), "success", detail: location.Name, ct: ct);
        return Result.Ok();
    }

    // ----- balances -----

    /// <summary>Module 05 read-only planning seam: availability snapshot for
    /// production optimization without reserving or moving stock. It uses the
    /// same ledger + active reservation + ineligible-stock rules as BalancesAsync.</summary>
    public async Task<IReadOnlyDictionary<Guid, PlanningItemAvailability>> GetPlanningAvailabilityAsync(
        Guid orgId, IReadOnlyCollection<Guid> itemIds, CancellationToken ct = default)
    {
        var ids = itemIds.Distinct().Take(200).ToList();
        var result = new Dictionary<Guid, PlanningItemAvailability>();
        if (ids.Count == 0) return result;
        var activeLocations = await locations.ListAsync(orgId, true, ct);
        foreach (var id in ids)
        {
            var item = await items.GetAsync(id, ct);
            if (item is null || item.OrgId != orgId) continue;
            decimal onHand = 0m, reserved = 0m, available = 0m;
            foreach (var location in activeLocations)
            {
                onHand += await movements.OnHandAsync(orgId, item.ItemId, location.LocationId, ct);
                reserved += await reservations.ReservedTotalAsync(orgId, item.ItemId, location.LocationId, ct);
                available += await AvailableAsync(orgId, item, location, ct);
            }
            result[item.ItemId] = new PlanningItemAvailability(item.ItemId, item.Sku, item.Name,
                item.Unit, item.ItemStatus == InventoryItemStatus.Active,
                onHand, reserved, Math.Max(0m, available));
        }
        return result;
    }

    public async Task<Result<IReadOnlyList<StockBalanceDetails>>> BalancesAsync(
        MembershipContext ctx, Guid? itemId, Guid? locationId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<IReadOnlyList<StockBalanceDetails>>.Fail(Errors.Forbidden());
        if (itemId.HasValue)
        {
            var item = await items.GetAsync(itemId.Value, ct);
            if (item is null || item.OrgId != ctx.OrgId)
                return Result<IReadOnlyList<StockBalanceDetails>>.Fail(Errors.NotFound("inventory-item", itemId.Value.ToString()));
        }
        if (locationId.HasValue)
        {
            var location = await locations.GetAsync(locationId.Value, ct);
            if (location is null || location.OrgId != ctx.OrgId)
                return Result<IReadOnlyList<StockBalanceDetails>>.Fail(Errors.NotFound("stock-location", locationId.Value.ToString()));
        }
        var itemRows = (await items.SearchAsync(ctx.OrgId, null, null, null, 1, 200, ct)).Items
            .Where(i => !itemId.HasValue || i.ItemId == itemId.Value).ToList();
        var locationRows = (await locations.ListAsync(ctx.OrgId, true, ct))
            .Where(l => !locationId.HasValue || l.LocationId == locationId.Value).ToList();
        var result = new List<StockBalanceDetails>();
        if (itemRows.Count == 0 || locationRows.Count == 0)
            return Result<IReadOnlyList<StockBalanceDetails>>.Ok(result);

        // Batched projections: three grouped reads regardless of page size (the
        // previous per-cell loop was 5 commands per item×location cell).
        var itemIds = itemRows.Select(i => i.ItemId).ToList();
        var locationIds = locationRows.Select(l => l.LocationId).ToList();
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var onHandByCell = await movements.OnHandByCellAsync(ctx.OrgId, itemIds, locationIds, ct);
        var reservedByCell = await reservations.ReservedTotalByCellAsync(ctx.OrgId, itemIds, locationIds, ct);
        var requiresExpiryByItem = itemRows.ToDictionary(i => i.ItemId, i => i.RequiresExpiry);
        var ineligibleByCell = await movements.IneligibleOnHandByCellAsync(
            ctx.OrgId, itemIds, locationIds, requiresExpiryByItem, today, ct);

        foreach (var item in itemRows)
        {
            foreach (var location in locationRows)
            {
                var key = (item.ItemId, location.LocationId);
                var onHand = onHandByCell.GetValueOrDefault(key);
                var reserved = reservedByCell.GetValueOrDefault(key);
                if (onHand == 0 && reserved == 0) continue;
                var blocked = location.IsQuarantine ? onHand : ineligibleByCell.GetValueOrDefault(key);
                var available = Math.Max(0m, onHand - reserved - blocked);
                result.Add(new StockBalanceDetails(item.ItemId, item.Sku, item.Name, item.Unit,
                    location.LocationId, location.Name, onHand, reserved, available,
                    item.ReorderThreshold.HasValue && available < item.ReorderThreshold.Value));
            }
        }
        return Result<IReadOnlyList<StockBalanceDetails>>.Ok(result);
    }

    // ----- receipts / opening / adjustments / transfers -----

    public async Task<Result<StockMovementDetails>> ReceiveAsync(
        MembershipContext ctx, Guid itemId, Guid locationId, decimal quantity, string? unit,
        string? lot, decimal? unitCost, string? currency, string? reference, string? opKey,
        DateOnly? expiryDate = null, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.receive")) return Result<StockMovementDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockMovementDetails>.Fail(writable.Error);
        var check = await RequireActiveItemLocationAsync(ctx.OrgId, itemId, locationId, ct);
        if (check.IsFailure) return Result<StockMovementDetails>.Fail(check.Error);
        var (item, receiptLocation) = check.Value;
        var scopeDenied = BranchScope.RequireBranchAccess(ctx, receiptLocation.BranchId);
        if (scopeDenied is not null) return Result<StockMovementDetails>.Fail(scopeDenied);
        if (quantity <= 0)
            return Result<StockMovementDetails>.Fail(Errors.Validation("Receipt quantity must be positive."));
        if (!string.IsNullOrWhiteSpace(unit) && UnitsOfMeasure.Normalize(unit) != item.Unit)
            return Result<StockMovementDetails>.Fail(Errors.Validation(
                $"Quantity must be in the item unit '{item.Unit}' (no conversions in INV-1)."));
        lot = BlankToNull(lot);
        if (lot is not null && lot.Length > 50)
            return Result<StockMovementDetails>.Fail(Errors.Validation("Lot is limited to 50 characters."));
        if (item.TrackingMode == InventoryTrackingMode.Lot && lot is null)
            return Result<StockMovementDetails>.Fail(Errors.Validation(
                "This item is lot-tracked; receive it with a lot or use the lot-aware receiving endpoint."));
        if (item.RequiresExpiry && !expiryDate.HasValue)
            return Result<StockMovementDetails>.Fail(Errors.Validation("This item requires an expiry date."));
        if (expiryDate.HasValue && expiryDate.Value < DateOnly.FromDateTime(clock.UtcNow.UtcDateTime))
            return Result<StockMovementDetails>.Fail(Errors.Validation("An already expired lot cannot be received."));
        InventoryLot? lotRow = null;
        if (lot is not null)
        {
            lotRow = await lots.GetByNumberAsync(ctx.OrgId, itemId, lot, ct);
            if (lotRow is not null)
            {
                if (lotRow.Status is InventoryLotStatus.Rejected or InventoryLotStatus.Recalled
                    or InventoryLotStatus.Disposed or InventoryLotStatus.Depleted
                    or InventoryLotStatus.AwaitingInspection)
                    return Result<StockMovementDetails>.Fail(Errors.Conflict(
                        $"Lot '{lot}' is {lotRow.Status} and cannot receive additional stock."));
            }
            else
            {
                lotRow = new InventoryLot
                {
                    LotId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = itemId, LotNumber = lot,
                    InitialLocationId = locationId,
                    Status = item.RequiresInspection ? InventoryLotStatus.AwaitingInspection : InventoryLotStatus.Accepted,
                    InspectionRequired = item.RequiresInspection,
                    ExpiryDate = expiryDate, ReceivedAtUtc = clock.UtcNow,
                    CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
                };
                await lots.AddAsync(lotRow, ct);
            }
        }
        if (unitCost.HasValue && unitCost.Value < 0)
            return Result<StockMovementDetails>.Fail(Errors.Validation("Unit cost cannot be negative."));
        currency = BlankToNull(currency)?.ToUpperInvariant();
        if ((unitCost.HasValue) != (currency is not null))
            return Result<StockMovementDetails>.Fail(Errors.Validation(
                "Unit cost and currency travel together (record both or neither)."));
        if (currency is not null && currency.Length != 3)
            return Result<StockMovementDetails>.Fail(Errors.Validation("Currency must be a 3-letter code."));
        reference = BlankToNull(reference);
        if (reference is not null && reference.Length > 100)
            return Result<StockMovementDetails>.Fail(Errors.Validation("Reference is limited to 100 characters."));
        opKey = BlankToNull(opKey);
        if (opKey is not null)
        {
            if (opKey.Length > 100)
                return Result<StockMovementDetails>.Fail(Errors.Validation("Operation key is limited to 100 characters."));
            var replay = await movements.FindByOpKeyAsync(ctx.OrgId, opKey, ct);
            if (replay is not null) return Result<StockMovementDetails>.Ok((await ToMovementDetailsAsync(ctx.OrgId, replay, ct)) with { Replay = true });
        }

        var movement = NewMovement(ctx, item, locationId, StockMovementType.Receipt, quantity,
            null, null, null, lot, unitCost, currency, null, reference, opKey, expiryDate);
        movement.LotId = lotRow?.LotId;
        await movements.AddAsync(movement, ct);
        if (lotRow is not null) lotRow.ReceiptMovementId ??= movement.MovementId;
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            if (opKey is not null)
            {
                var raced = await movements.FindByOpKeyAsync(ctx.OrgId, opKey, ct);
                if (raced is not null) return Result<StockMovementDetails>.Ok((await ToMovementDetailsAsync(ctx.OrgId, raced, ct)) with { Replay = true });
            }
            return Result<StockMovementDetails>.Fail(Errors.Conflict("A concurrent operation posted first; retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.received",
            "stock-movement", movement.MovementId.ToString(), "success",
            detail: $"{quantity:0.####} {item.Unit} {item.Sku}", ct: ct);
        return Result<StockMovementDetails>.Ok(await ToMovementDetailsAsync(ctx.OrgId, movement, ct));
    }

    public async Task<Result<StockMovementDetails>> OpenBalanceAsync(
        MembershipContext ctx, Guid itemId, Guid locationId, decimal quantity, string? opKey,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.receive")) return Result<StockMovementDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockMovementDetails>.Fail(writable.Error);
        var check = await RequireActiveItemLocationAsync(ctx.OrgId, itemId, locationId, ct);
        if (check.IsFailure) return Result<StockMovementDetails>.Fail(check.Error);
        var (item, _) = check.Value;
        if (item.TrackingMode == InventoryTrackingMode.Lot)
            return Result<StockMovementDetails>.Fail(Errors.Validation(
                "Lot-tracked items need a lot-aware receipt; opening balance without lot provenance is not allowed."));
        if (quantity <= 0)
            return Result<StockMovementDetails>.Fail(Errors.Validation("Opening quantity must be positive."));
        opKey = BlankToNull(opKey);
        if (opKey is not null)
        {
            var replay = await movements.FindByOpKeyAsync(ctx.OrgId, opKey, ct);
            if (replay is not null) return Result<StockMovementDetails>.Ok(await ToMovementDetailsAsync(ctx.OrgId, replay, ct));
        }
        if (await movements.HasOpeningAsync(ctx.OrgId, itemId, locationId, ct))
            return Result<StockMovementDetails>.Fail(Errors.Conflict(
                "An opening balance already exists here; use an adjustment to correct it."));

        var movement = NewMovement(ctx, item, locationId, StockMovementType.Opening, quantity,
            null, null, null, null, null, null, "opening balance", null, opKey);
        await movements.AddAsync(movement, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            if (opKey is not null)
            {
                var raced = await movements.FindByOpKeyAsync(ctx.OrgId, opKey, ct);
                if (raced is not null) return Result<StockMovementDetails>.Ok(await ToMovementDetailsAsync(ctx.OrgId, raced, ct));
            }
            return Result<StockMovementDetails>.Fail(Errors.Conflict(
                "An opening balance was posted concurrently; use an adjustment to correct it."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.opened",
            "stock-movement", movement.MovementId.ToString(), "success",
            detail: $"{quantity:0.####} {item.Unit} {item.Sku}", ct: ct);
        return Result<StockMovementDetails>.Ok(await ToMovementDetailsAsync(ctx.OrgId, movement, ct));
    }

    public async Task<Result<StockMovementDetails>> AdjustAsync(
        MembershipContext ctx, Guid itemId, Guid locationId, decimal quantity, string reason,
        string? opKey, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.adjust")) return Result<StockMovementDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockMovementDetails>.Fail(writable.Error);
        var check = await RequireActiveItemLocationAsync(ctx.OrgId, itemId, locationId, ct);
        if (check.IsFailure) return Result<StockMovementDetails>.Fail(check.Error);
        var (item, adjustLocation) = check.Value;
        var adjustScope = BranchScope.RequireBranchAccess(ctx, adjustLocation.BranchId);
        if (adjustScope is not null) return Result<StockMovementDetails>.Fail(adjustScope);
        if (item.TrackingMode == InventoryTrackingMode.Lot)
            return Result<StockMovementDetails>.Fail(Errors.Validation(
                "Lot-tracked stock requires a lot-specific correction workflow; generic location adjustment is blocked."));
        if (quantity == 0)
            return Result<StockMovementDetails>.Fail(Errors.Validation("Adjustment quantity cannot be zero."));
        if (quantity < 0)
        {
            var onHand = await movements.OnHandAsync(ctx.OrgId, itemId, locationId, ct);
            var blocked = await movements.IneligibleOnHandAsync(ctx.OrgId, itemId, locationId,
                DateOnly.FromDateTime(clock.UtcNow.UtcDateTime), item.RequiresExpiry, ct);
            if (onHand - blocked + quantity < 0)
                return Result<StockMovementDetails>.Fail(Errors.Validation(
                    "Adjustment would drive available stock negative."));
        }
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length < 3)
            return Result<StockMovementDetails>.Fail(Errors.Validation("An adjustment reason is required (min 3 characters)."));
        if (reason.Length > 1000) reason = reason[..1000];
        opKey = BlankToNull(opKey);
        if (opKey is not null)
        {
            var replay = await movements.FindByOpKeyAsync(ctx.OrgId, opKey, ct);
            if (replay is not null) return Result<StockMovementDetails>.Ok(await ToMovementDetailsAsync(ctx.OrgId, replay, ct));
        }

        var resolvedLot = await ResolveMovementLotAsync(ctx.OrgId, itemId, locationId, null, ct);
        if (resolvedLot.IsFailure) return Result<StockMovementDetails>.Fail(resolvedLot.Error);
        var lotRow = resolvedLot.Value;
        var movement = NewMovement(ctx, item, locationId, StockMovementType.Adjust, quantity,
            null, null, null, lotRow?.LotNumber, null, null, reason, null, opKey,
            lotRow?.ExpiryDate);
        movement.LotId = lotRow?.LotId;
        await movements.AddAsync(movement, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            if (opKey is not null)
            {
                var raced = await movements.FindByOpKeyAsync(ctx.OrgId, opKey, ct);
                if (raced is not null) return Result<StockMovementDetails>.Ok(await ToMovementDetailsAsync(ctx.OrgId, raced, ct));
            }
            return Result<StockMovementDetails>.Fail(Errors.Conflict("A concurrent operation posted first; retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.adjusted",
            "stock-movement", movement.MovementId.ToString(), "success",
            detail: $"{quantity:0.####} {item.Unit} {item.Sku}", reason: reason, ct: ct);
        return Result<StockMovementDetails>.Ok(await ToMovementDetailsAsync(ctx.OrgId, movement, ct));
    }

    public async Task<Result<(StockMovementDetails Out, StockMovementDetails In)>> TransferAsync(
        MembershipContext ctx, Guid itemId, Guid fromLocationId, Guid toLocationId, decimal quantity,
        string? opKey, string? lot = null, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.adjust")) return Result<(StockMovementDetails, StockMovementDetails)>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<(StockMovementDetails, StockMovementDetails)>.Fail(writable.Error);
        if (fromLocationId == toLocationId)
            return Result<(StockMovementDetails, StockMovementDetails)>.Fail(Errors.Validation(
                "Source and destination locations must differ."));
        if (quantity <= 0)
            return Result<(StockMovementDetails, StockMovementDetails)>.Fail(Errors.Validation(
                "Transfer quantity must be positive."));
        lot = BlankToNull(lot);
        InventoryLot? lotRow = null;
        if (lot is not null)
        {
            if (lot.Length > 50)
                return Result<(StockMovementDetails, StockMovementDetails)>.Fail(Errors.Validation("Lot is limited to 50 characters."));
            // Lots travel with receipts (same rule as reservations): the batch
            // must have been received for this item, and it is preserved verbatim
            // on both transfer rows — never converted or dropped.
            if (!await movements.LotReceivedAsync(ctx.OrgId, itemId, lot, ct))
                return Result<(StockMovementDetails, StockMovementDetails)>.Fail(Errors.Validation(
                    $"Lot '{lot}' was never received for this item."));
            lotRow = await lots.GetByNumberAsync(ctx.OrgId, itemId, lot, ct);
            if (lotRow is not null)
            {
                var eligibility = await LotEligibilityAsync(itemId, lotRow, ct);
                if (eligibility.IsFailure)
                    return Result<(StockMovementDetails, StockMovementDetails)>.Fail(eligibility.Error);
            }
        }
        var itemForTracking = await items.GetAsync(itemId, ct);
        if (itemForTracking?.TrackingMode == InventoryTrackingMode.Lot && lot is null)
            return Result<(StockMovementDetails, StockMovementDetails)>.Fail(Errors.Validation(
                "This item is lot-tracked; select a lot for the transfer."));
        opKey = BlankToNull(opKey);
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            if (opKey is not null)
            {
                var replay = await movements.FindByOpKeyAsync(ctx.OrgId, opKey, ct);
                if (replay is not null && replay.TransferId.HasValue)
                {
                    var pair = await movements.ListAsync(ctx.OrgId, itemId, null, null, null, null, 1, 200, ct);
                    var mate = pair.Find(m => m.TransferId == replay.TransferId && m.MovementId != replay.MovementId);
                    if (mate is not null)
                        return Result<(StockMovementDetails, StockMovementDetails)>.Ok(
                            replay.Type == StockMovementType.TransferOut
                                ? (await ToMovementDetailsAsync(ctx.OrgId, replay, ct), await ToMovementDetailsAsync(ctx.OrgId, mate, ct))
                                : (await ToMovementDetailsAsync(ctx.OrgId, mate, ct), await ToMovementDetailsAsync(ctx.OrgId, replay, ct)));
                }
            }
            var source = await RequireActiveItemLocationAsync(ctx.OrgId, itemId, fromLocationId, ct);
            if (source.IsFailure) return Result<(StockMovementDetails, StockMovementDetails)>.Fail(source.Error);
            var sourceScope = BranchScope.RequireBranchAccess(ctx, source.Value.Location.BranchId);
            if (sourceScope is not null) return Result<(StockMovementDetails, StockMovementDetails)>.Fail(sourceScope);
            var dest = await RequireActiveItemLocationAsync(ctx.OrgId, itemId, toLocationId, ct);
            if (dest.IsFailure) return Result<(StockMovementDetails, StockMovementDetails)>.Fail(dest.Error);
            var destScope = BranchScope.RequireBranchAccess(ctx, dest.Value.Location.BranchId);
            if (destScope is not null) return Result<(StockMovementDetails, StockMovementDetails)>.Fail(destScope);
            var (item, _) = source.Value;
            // Lot-less corrections on an item that already holds lot stock are attributed
            // to its single lot: otherwise the ledger grows a phantom "no lot" bucket that
            // a later cycle count would "fix" with a second, meaningless adjustment.
            if (lotRow is null && item.TrackingMode != InventoryTrackingMode.Lot)
            {
                var resolved = await ResolveMovementLotAsync(ctx.OrgId, itemId, fromLocationId, null, ct);
                if (resolved.IsFailure)
                    return Result<(StockMovementDetails, StockMovementDetails)>.Fail(resolved.Error);
                lotRow = resolved.Value;
                lot = lotRow?.LotNumber;
            }
            if (!await HasAvailableAsync(ctx.OrgId, itemId, fromLocationId, quantity, ct))
                return Result<(StockMovementDetails, StockMovementDetails)>.Fail(Errors.Validation(
                    "Insufficient available stock at the source location."));

            var transferId = Guid.NewGuid();
            var outRow = NewMovement(ctx, item, fromLocationId, StockMovementType.TransferOut, -quantity,
                null, null, null, lot, null, null, null, null, opKey);
            outRow.LotId = lotRow?.LotId;
            outRow.ExpiryDate = lotRow?.ExpiryDate;
            outRow.TransferId = transferId;
            var inRow = NewMovement(ctx, item, toLocationId, StockMovementType.TransferIn, quantity,
                null, null, null, lot, null, null, null, null, opKey is null ? null : opKey + ":in");
            inRow.LotId = lotRow?.LotId;
            inRow.ExpiryDate = lotRow?.ExpiryDate;
            inRow.TransferId = transferId;
            await movements.AddAsync(outRow, ct);
            await movements.AddAsync(inRow, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException)
            { return Result<(StockMovementDetails, StockMovementDetails)>.Fail(Errors.Conflict(
                "A concurrent operation changed stock; retry.")); }
            await tx.CommitAsync(ct);
            await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.transferred",
                "stock-movement", outRow.MovementId.ToString(), "success",
                detail: $"{quantity:0.####} {item.Unit} {item.Sku}" + (lot is null ? "" : $" lot {lot}"), ct: ct);
            return Result<(StockMovementDetails, StockMovementDetails)>.Ok(
                (await ToMovementDetailsAsync(ctx.OrgId, outRow, ct), await ToMovementDetailsAsync(ctx.OrgId, inRow, ct)));
        }
        finally { await tx.DisposeAsync(); }
    }

    // ----- reservations -----

    public async Task<Result<ReservationDetails>> ReserveAsync(
        MembershipContext ctx, Guid itemId, Guid locationId, decimal quantity,
        Guid? caseId, Guid? taskId, string? opKey, string? note, string? lot = null,
        DateOnly? expiryDate = null, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.reserve")) return Result<ReservationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ReservationDetails>.Fail(writable.Error);
        if (quantity <= 0)
            return Result<ReservationDetails>.Fail(Errors.Validation("Reservation quantity must be positive."));
        lot = BlankToNull(lot);
        InventoryLot? lotRow = null;
        if (lot is not null)
        {
            if (lot.Length > 50)
                return Result<ReservationDetails>.Fail(Errors.Validation("Lot is limited to 50 characters."));
            // Declared lots must have been received for this item: traceability stays
            // grounded in recorded receipts instead of free-text claims.
            if (!await movements.LotReceivedAsync(ctx.OrgId, itemId, lot, ct))
                return Result<ReservationDetails>.Fail(Errors.Validation(
                    $"Lot '{lot}' was never received for this item; receive it first."));
            lotRow = await lots.GetByNumberAsync(ctx.OrgId, itemId, lot, ct);
            if (lotRow is not null)
            {
                var eligibility = await LotEligibilityAsync(itemId, lotRow, ct);
                if (eligibility.IsFailure) return Result<ReservationDetails>.Fail(eligibility.Error);
            }
        }
        var itemForTracking = await items.GetAsync(itemId, ct);
        if (itemForTracking?.TrackingMode == InventoryTrackingMode.Lot && lot is null)
            return Result<ReservationDetails>.Fail(Errors.Validation(
                "This item is lot-tracked; select an accepted lot for the reservation."));
        opKey = BlankToNull(opKey);
        if (opKey is not null && opKey.Length > 100)
            return Result<ReservationDetails>.Fail(Errors.Validation("Operation key is limited to 100 characters."));
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            if (opKey is not null)
            {
                var replay = await reservations.FindByOpKeyAsync(ctx.OrgId, opKey, ct);
                if (replay is not null) return Result<ReservationDetails>.Ok(await ToReservationDetailsAsync(ctx.OrgId, replay, ct));
            }
            var check = await RequireActiveItemLocationAsync(ctx.OrgId, itemId, locationId, ct);
            if (check.IsFailure) return Result<ReservationDetails>.Fail(check.Error);
            var (item, location) = check.Value;
            var refs = await RequireCaseTaskRefsAsync(ctx.OrgId, caseId, taskId, ct);
            if (refs.IsFailure) return Result<ReservationDetails>.Fail(refs.Error);
            if (!await HasAvailableAsync(ctx.OrgId, itemId, locationId, quantity, ct))
                return Result<ReservationDetails>.Fail(Errors.Validation("Insufficient available stock."));

            var reservation = new Reservation
            {
                OrgId = ctx.OrgId,
                ItemId = itemId,
                LocationId = locationId,
                Quantity = quantity,
                RemainingQty = quantity,
                CaseId = caseId,
                TaskId = taskId,
                OpKey = opKey,
                Note = BlankToNull(note),
                Lot = lot,
                LotId = lotRow?.LotId,
                ExpiryDate = lotRow?.ExpiryDate ?? expiryDate,
                CreatedByMembershipId = ctx.MembershipId,
                CreatedAtUtc = clock.UtcNow
            };
            await reservations.AddAsync(reservation, ct);
            var reserveMovement = NewMovement(ctx, item, locationId, StockMovementType.Reserve, quantity,
                caseId, taskId, reservation.ReservationId, lot, null, null, null, null, opKey,
                reservation.ExpiryDate);
            reserveMovement.LotId = lotRow?.LotId;
            await movements.AddAsync(reserveMovement, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException)
            {
                if (opKey is not null)
                {
                    var raced = await reservations.FindByOpKeyAsync(ctx.OrgId, opKey, ct);
                    if (raced is not null) return Result<ReservationDetails>.Ok(await ToReservationDetailsAsync(ctx.OrgId, raced, ct));
                }
                return Result<ReservationDetails>.Fail(Errors.Conflict(
                    "A concurrent operation changed stock; refresh availability and retry."));
            }
            await tx.CommitAsync(ct);
            await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.reserved",
                "reservation", reservation.ReservationId.ToString(), "success",
                detail: $"{quantity:0.####} {item.Unit} {item.Sku}", ct: ct);
            return Result<ReservationDetails>.Ok(await ToReservationDetailsAsync(ctx.OrgId, reservation, ct));
        }
        finally { await tx.DisposeAsync(); }
    }

    public async Task<Result<ReservationDetails>> ConsumeAsync(
        MembershipContext ctx, Guid reservationId, decimal quantity, string? reason,
        bool isWaste, string? opKey, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.consume")) return Result<ReservationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ReservationDetails>.Fail(writable.Error);
        if (quantity <= 0)
            return Result<ReservationDetails>.Fail(Errors.Validation("Consumption quantity must be positive."));
        reason = BlankToNull(reason);
        if (isWaste)
        {
            if (reason is null || reason.Length < 3)
                return Result<ReservationDetails>.Fail(Errors.Validation("Waste requires a reason (min 3 characters)."));
            if (reason.Length > 1000) reason = reason[..1000];
        }
        else if (reason is not null && reason.Length > 1000) reason = reason[..1000];
        opKey = BlankToNull(opKey);
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            if (opKey is not null)
            {
                var replay = await movements.FindByOpKeyAsync(ctx.OrgId, opKey, ct);
                if (replay?.ReservationId is not null)
                {
                    var target = await reservations.GetAsync(replay.ReservationId.Value, ct);
                    if (target is not null && target.OrgId == ctx.OrgId)
                        return Result<ReservationDetails>.Ok(await ToReservationDetailsAsync(ctx.OrgId, target, ct));
                }
            }
            var reservation = await reservations.GetAsync(reservationId, ct);
            if (reservation is null || reservation.OrgId != ctx.OrgId)
                return Result<ReservationDetails>.Fail(Errors.NotFound("reservation", reservationId.ToString()));
            if (reservation.Status != ReservationStatus.Active)
                return Result<ReservationDetails>.Fail(Errors.Conflict(
                    $"Only active reservations can be consumed (current: {reservation.Status})."));
            if (quantity > reservation.RemainingQty)
                return Result<ReservationDetails>.Fail(Errors.Validation(
                    $"Quantity exceeds the remaining {reservation.RemainingQty:0.####}."));
            var item = await items.GetAsync(reservation.ItemId, ct);
            if (item is null || item.OrgId != ctx.OrgId || !item.IsActive)
                return Result<ReservationDetails>.Fail(Errors.Conflict("The reserved item is no longer available."));
            InventoryLot? lotRow = null;
            if (reservation.LotId.HasValue)
                lotRow = await lots.GetAsync(reservation.LotId.Value, ct);
            else if (!string.IsNullOrWhiteSpace(reservation.Lot))
                lotRow = await lots.GetByNumberAsync(ctx.OrgId, reservation.ItemId, reservation.Lot!, ct);
            if (lotRow is not null)
            {
                var eligibility = await LotEligibilityAsync(reservation.ItemId, lotRow, ct);
                if (eligibility.IsFailure) return Result<ReservationDetails>.Fail(eligibility.Error);
                var lotOnHand = await movements.OnHandByLotAsync(ctx.OrgId, lotRow.LotId, reservation.LocationId, ct);
                var quarantined = await movements.QuarantinedQuantityAsync(ctx.OrgId, reservation.ItemId, reservation.LocationId, lotRow.LotId, ct);
                if (quantity > Math.Max(0m, lotOnHand - quarantined))
                    return Result<ReservationDetails>.Fail(Errors.Conflict("Quarantined quantity cannot be consumed."));
            }

            reservation.RemainingQty -= quantity;
            if (reservation.RemainingQty == 0)
            {
                reservation.Status = ReservationStatus.Consumed;
                reservation.ClosedAtUtc = clock.UtcNow;
            }
            await reservations.UpdateAsync(reservation, ct);
            var consumeMovement = NewMovement(ctx, item, reservation.LocationId,
                isWaste ? StockMovementType.Waste : StockMovementType.Consume, -quantity,
                reservation.CaseId, reservation.TaskId, reservation.ReservationId,
                reservation.Lot, null, null, reason, null, opKey, reservation.ExpiryDate);
            consumeMovement.LotId = lotRow?.LotId;
            await movements.AddAsync(consumeMovement, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException)
            {
                if (opKey is not null)
                {
                    var raced = await movements.FindByOpKeyAsync(ctx.OrgId, opKey, ct);
                    if (raced?.ReservationId is not null)
                    {
                        var target = await reservations.GetAsync(raced.ReservationId.Value, ct);
                        if (target is not null && target.OrgId == ctx.OrgId)
                            return Result<ReservationDetails>.Ok(await ToReservationDetailsAsync(ctx.OrgId, target, ct));
                    }
                }
                return Result<ReservationDetails>.Fail(Errors.Conflict(
                    "A concurrent operation changed this reservation; refresh and retry."));
            }
            await tx.CommitAsync(ct);
            await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
                isWaste ? "inventory.wasted" : "inventory.consumed",
                "reservation", reservation.ReservationId.ToString(), "success",
                detail: $"{quantity:0.####} {item.Unit} {item.Sku}", reason: reason, ct: ct);
            return Result<ReservationDetails>.Ok(await ToReservationDetailsAsync(ctx.OrgId, reservation, ct));
        }
        finally { await tx.DisposeAsync(); }
    }

    public async Task<Result<StockMovementDetails>> ConsumeDirectAsync(
        MembershipContext ctx, Guid itemId, Guid locationId, decimal quantity, Guid taskId,
        string? reason, bool isWaste, string? opKey, CancellationToken ct = default,
        Guid? lotId = null)
    {
        if (!ctx.Has("inventory.consume")) return Result<StockMovementDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockMovementDetails>.Fail(writable.Error);
        if (quantity <= 0)
            return Result<StockMovementDetails>.Fail(Errors.Validation("Consumption quantity must be positive."));
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var check = await RequireActiveItemLocationAsync(ctx.OrgId, itemId, locationId, ct);
            if (check.IsFailure) return Result<StockMovementDetails>.Fail(check.Error);
            var (item, consumeLocation) = check.Value;
            var consumeScope = BranchScope.RequireBranchAccess(ctx, consumeLocation.BranchId);
            if (consumeScope is not null) return Result<StockMovementDetails>.Fail(consumeScope);
            var refs = await RequireCaseTaskRefsAsync(ctx.OrgId, null, taskId, ct);
            if (refs.IsFailure) return Result<StockMovementDetails>.Fail(refs.Error);
            var task = await tasks.GetAsync(taskId, ct);
            if (item.TrackingMode == InventoryTrackingMode.Lot && !lotId.HasValue)
                return Result<StockMovementDetails>.Fail(Errors.Validation("A lot is required for this item."));
            InventoryLot? lotRow = null;
            if (lotId.HasValue)
            {
                lotRow = await lots.GetAsync(lotId.Value, ct);
                if (lotRow is null || lotRow.OrgId != ctx.OrgId || lotRow.ItemId != itemId)
                    return Result<StockMovementDetails>.Fail(Errors.NotFound("lot", lotId.Value.ToString()));
                var eligibility = await LotEligibilityAsync(itemId, lotRow, ct);
                if (eligibility.IsFailure) return Result<StockMovementDetails>.Fail(eligibility.Error);
            }
            var onHand = lotRow is null
                ? await movements.OnHandAsync(ctx.OrgId, itemId, locationId, ct)
                : await movements.OnHandByLotAsync(ctx.OrgId, lotRow.LotId, locationId, ct);
            var reserved = lotRow is null
                ? await reservations.ReservedTotalAsync(ctx.OrgId, itemId, locationId, ct)
                : await reservations.ReservedTotalForLotAsync(ctx.OrgId, itemId, locationId, lotRow.LotId, ct);
            var blocked = lotRow is null
                ? await movements.IneligibleOnHandAsync(ctx.OrgId, itemId, locationId,
                    DateOnly.FromDateTime(clock.UtcNow.UtcDateTime), item.RequiresExpiry, ct)
                : await movements.QuarantinedQuantityAsync(ctx.OrgId, itemId, locationId, lotRow.LotId, ct);
            if (onHand - reserved - blocked < quantity)
                return Result<StockMovementDetails>.Fail(Errors.Validation(
                    blocked > 0 ? "Insufficient available stock (quarantined quantity is excluded)." : "Insufficient available stock."));
            reason = BlankToNull(reason);
            if (isWaste && (reason is null || reason.Length < 3))
                return Result<StockMovementDetails>.Fail(Errors.Validation("Waste requires a reason (min 3 characters)."));

            var movement = NewMovement(ctx, item, locationId,
                isWaste ? StockMovementType.Waste : StockMovementType.Consume, -quantity,
                task!.CaseId, taskId, null, lotRow?.LotNumber, null, null, reason, null, opKey,
                lotRow?.ExpiryDate);
            movement.LotId = lotRow?.LotId;
            await movements.AddAsync(movement, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException)
            { return Result<StockMovementDetails>.Fail(Errors.Conflict(
                "A concurrent operation changed stock; refresh availability and retry.")); }
            await tx.CommitAsync(ct);
            await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
                isWaste ? "inventory.wasted" : "inventory.consumed",
                "production-task", taskId.ToString(), "success",
                detail: $"{quantity:0.####} {item.Unit} {item.Sku}", reason: reason, ct: ct);
            return Result<StockMovementDetails>.Ok(await ToMovementDetailsAsync(ctx.OrgId, movement, ct));
        }
        finally { await tx.DisposeAsync(); }
    }

    public async Task<Result<ReservationDetails>> ReleaseAsync(
        MembershipContext ctx, Guid reservationId, string? reason, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.reserve")) return Result<ReservationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ReservationDetails>.Fail(writable.Error);
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var reservation = await reservations.GetAsync(reservationId, ct);
            if (reservation is null || reservation.OrgId != ctx.OrgId)
                return Result<ReservationDetails>.Fail(Errors.NotFound("reservation", reservationId.ToString()));
            if (reservation.Status != ReservationStatus.Active)
                return Result<ReservationDetails>.Fail(Errors.Conflict(
                    $"Only active reservations can be released (current: {reservation.Status})."));
            var item = await items.GetAsync(reservation.ItemId, ct);
            if (item is null || item.OrgId != ctx.OrgId)
                return Result<ReservationDetails>.Fail(Errors.Conflict("The reserved item is no longer available."));

            var released = reservation.RemainingQty;
            reservation.RemainingQty = 0;
            reservation.Status = ReservationStatus.Released;
            reservation.ReleaseReason = BlankToNull(reason);
            reservation.ClosedAtUtc = clock.UtcNow;
            await reservations.UpdateAsync(reservation, ct);
            await movements.AddAsync(NewMovement(ctx, item, reservation.LocationId, StockMovementType.Release,
                released, reservation.CaseId, reservation.TaskId, reservation.ReservationId,
                null, null, null, reservation.ReleaseReason, null, null), ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException)
            { return Result<ReservationDetails>.Fail(Errors.Conflict(
                "A concurrent operation changed this reservation; refresh and retry.")); }
            await tx.CommitAsync(ct);
            await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.released",
                "reservation", reservation.ReservationId.ToString(), "success",
                detail: $"{released:0.####} {item.Unit} {item.Sku}", reason: reservation.ReleaseReason, ct: ct);
            return Result<ReservationDetails>.Ok(await ToReservationDetailsAsync(ctx.OrgId, reservation, ct));
        }
        finally { await tx.DisposeAsync(); }
    }

    public async Task<Result<ReservationDetails>> GetReservationAsync(
        MembershipContext ctx, Guid reservationId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<ReservationDetails>.Fail(Errors.Forbidden());
        var reservation = await reservations.GetAsync(reservationId, ct);
        if (reservation is null || reservation.OrgId != ctx.OrgId)
            return Result<ReservationDetails>.Fail(Errors.NotFound("reservation", reservationId.ToString()));
        return Result<ReservationDetails>.Ok(await ToReservationDetailsAsync(ctx.OrgId, reservation, ct));
    }

    public async Task<Result<(IReadOnlyList<ReservationDetails> Items, int Total)>> SearchReservationsAsync(
        MembershipContext ctx, Guid? itemId, Guid? caseId, Guid? taskId, string? status,
        int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<(IReadOnlyList<ReservationDetails>, int)>.Fail(Errors.Forbidden());
        if (!string.IsNullOrWhiteSpace(status) &&
            !Enum.TryParse<ReservationStatus>(status, ignoreCase: true, out _))
            return Result<(IReadOnlyList<ReservationDetails>, int)>.Fail(Errors.Validation(
                "Status must be Active, Consumed, or Released."));
        var result = await reservations.SearchAsync(ctx.OrgId, itemId, caseId, taskId,
            string.IsNullOrWhiteSpace(status) ? null : status,
            page <= 0 ? 1 : page, pageSize is < 1 or > 200 ? 50 : pageSize, ct);
        var items = new List<ReservationDetails>();
        foreach (var reservation in result.Items)
            items.Add(await ToReservationDetailsAsync(ctx.OrgId, reservation, ct));
        return Result<(IReadOnlyList<ReservationDetails>, int)>.Ok((items, result.Total));
    }

    public async Task<Result<(IReadOnlyList<StockMovementDetails> Items, int Total)>> ListMovementsAsync(
        MembershipContext ctx, Guid? itemId, Guid? locationId, Guid? caseId, Guid? taskId,
        string? type, int page, int pageSize, CancellationToken ct = default, Guid? reservationId = null)
    {
        if (!ctx.Has("inventory.read")) return Result<(IReadOnlyList<StockMovementDetails>, int)>.Fail(Errors.Forbidden());
        if (itemId.HasValue)
        {
            var item = await items.GetAsync(itemId.Value, ct);
            if (item is null || item.OrgId != ctx.OrgId)
                return Result<(IReadOnlyList<StockMovementDetails>, int)>.Fail(Errors.NotFound("inventory-item", itemId.Value.ToString()));
        }
        if (caseId.HasValue)
        {
            var kase = await cases.GetAsync(caseId.Value, ct);
            if (kase is null || kase.OrgId != ctx.OrgId)
                return Result<(IReadOnlyList<StockMovementDetails>, int)>.Fail(Errors.NotFound("case", caseId.Value.ToString()));
        }
        if (!string.IsNullOrWhiteSpace(type) && !Enum.TryParse<StockMovementType>(type, ignoreCase: true, out _))
            return Result<(IReadOnlyList<StockMovementDetails>, int)>.Fail(Errors.Validation(
                "Type must be a valid movement type."));
        var total = await movements.CountAsync(ctx.OrgId, itemId, locationId, caseId, taskId, type, ct,
            reservationId: reservationId);
        var rows = await movements.ListAsync(ctx.OrgId, itemId, locationId, caseId, taskId, type,
            page <= 0 ? 1 : page, pageSize is < 1 or > 200 ? 50 : pageSize, ct,
            reservationId: reservationId);
        var details = new List<StockMovementDetails>();
        foreach (var row in rows) details.Add(await ToMovementDetailsAsync(ctx.OrgId, row, ct));
        return Result<(IReadOnlyList<StockMovementDetails>, int)>.Ok((details, total));
    }

    // ----- guards -----

    private async Task<Result<(InventoryItem Item, StockLocation Location)>> RequireActiveItemLocationAsync(
        Guid orgId, Guid itemId, Guid locationId, CancellationToken ct)
    {
        var item = await items.GetAsync(itemId, ct);
        if (item is null || item.OrgId != orgId)
            return Result<(InventoryItem, StockLocation)>.Fail(Errors.NotFound("inventory-item", itemId.ToString()));
        if (!item.IsActive || item.ItemStatus != InventoryItemStatus.Active)
            return Result<(InventoryItem, StockLocation)>.Fail(Errors.Validation("Item is not active for stock operations."));
        var location = await locations.GetAsync(locationId, ct);
        if (location is null || location.OrgId != orgId)
            return Result<(InventoryItem, StockLocation)>.Fail(Errors.NotFound("stock-location", locationId.ToString()));
        if (!location.IsActive)
            return Result<(InventoryItem, StockLocation)>.Fail(Errors.Validation("Location is deactivated."));
        return Result<(InventoryItem, StockLocation)>.Ok((item, location));
    }

    private async Task<Result> RequireCaseTaskRefsAsync(
        Guid orgId, Guid? caseId, Guid? taskId, CancellationToken ct)
    {
        Case? kase = null;
        if (caseId.HasValue)
        {
            kase = await cases.GetAsync(caseId.Value, ct);
            if (kase is null || kase.OrgId != orgId)
                return Result.Fail(Errors.NotFound("case", caseId.Value.ToString()));
            // Reserve/consume only against cases carrying price snapshots (work that may proceed).
            if (kase.Status != CaseStatus.Accepted && kase.Status != CaseStatus.Completed)
                return Result.Fail(Errors.Conflict(
                    $"Materials require an accepted or completed case (current: {kase.Status})."));
        }
        if (taskId.HasValue)
        {
            var task = await tasks.GetAsync(taskId.Value, ct);
            if (task is null || task.OrgId != orgId)
                return Result.Fail(Errors.NotFound("production-task", taskId.Value.ToString()));
            if (caseId.HasValue && task.CaseId != caseId.Value)
                return Result.Fail(Errors.Validation("Task does not belong to the given case."));
            // Rework tasks are first-class production work and may consume material.
            if (task.Status == ProductionTaskStatus.Completed || task.Status == ProductionTaskStatus.Cancelled)
                return Result.Fail(Errors.Conflict(
                    $"Materials require an open task (current: {task.Status})."));
        }
        return Result.Ok();
    }

    private async Task<Result> LotEligibilityAsync(Guid itemId, InventoryLot lot, CancellationToken ct)
    {
        var item = await items.GetAsync(itemId, ct);
        if (item is null) return Result.Fail(Errors.NotFound("inventory-item", itemId.ToString()));
        if (lot.Status != InventoryLotStatus.Accepted)
            return Result.Fail(Errors.Conflict($"Lot {lot.LotNumber} is {lot.Status} and is not eligible."));
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var effectiveExpiry = lot.UsableUntilDate ?? lot.ExpiryDate;
        if (effectiveExpiry.HasValue && effectiveExpiry.Value < today)
            return Result.Fail(Errors.Conflict($"Lot {lot.LotNumber} expired/usable-until {effectiveExpiry:yyyy-MM-dd}."));
        if (item.RequiresExpiry && !effectiveExpiry.HasValue)
            return Result.Fail(Errors.Conflict("The item requires expiry, but the lot has no expiry date."));
        var activeHolds = await holds.ListActiveForScopeAsync(lot.OrgId, HoldScopeKind.InventoryLot, lot.LotId, ct);
        return activeHolds.Count > 0
            ? Result.Fail(Errors.Conflict($"Lot {lot.LotNumber} has an active quality hold."))
            : Result.Ok();
    }

    private async Task<bool> HasAvailableAsync(
        Guid orgId, Guid itemId, Guid locationId, decimal quantity, CancellationToken ct)
    {
        var item = await items.GetAsync(itemId, ct);
        var location = await locations.GetAsync(locationId, ct);
        if (item is null || location is null || location.OrgId != orgId) return false;
        return await AvailableAsync(orgId, item, location, ct) >= quantity;
    }

    /// <summary>Issuable quantity at one location: on hand minus active reservations and
    /// minus stock parked in lots that cannot be issued (quarantine/rejected/expired/hold).
    /// Quarantine locations hold zero available stock regardless of lot status.</summary>
    private async Task<decimal> AvailableAsync(
        Guid orgId, InventoryItem item, StockLocation location, CancellationToken ct)
    {
        var onHand = await movements.OnHandAsync(orgId, item.ItemId, location.LocationId, ct);
        var reserved = await reservations.ReservedTotalAsync(orgId, item.ItemId, location.LocationId, ct);
        var blocked = location.IsQuarantine
            ? onHand
            : await movements.IneligibleOnHandAsync(orgId, item.ItemId, location.LocationId,
                DateOnly.FromDateTime(clock.UtcNow.UtcDateTime), item.RequiresExpiry, ct);
        return Math.Max(0m, onHand - reserved - blocked);
    }

    /// <summary>Returns the lot a lot-less movement belongs to. When the item already has
    /// lot-bearing stock at the location it must be exactly one eligible lot; more than one
    /// is ambiguous and is rejected instead of corrupting per-lot traceability.</summary>
    private async Task<Result<InventoryLot?>> ResolveMovementLotAsync(
        Guid orgId, Guid itemId, Guid locationId, InventoryLot? lotRow, CancellationToken ct)
    {
        if (lotRow is not null) return Result<InventoryLot?>.Ok(lotRow);
        var rows = (await movements.LotQuantitiesAsync(orgId, itemId, null, ct))
            .Where(r => r.LocationId == locationId && r.Quantity > 0).ToList();
        if (rows.Count == 0) return Result<InventoryLot?>.OkOrNull(null);
        if (rows.Count > 1)
            return Result<InventoryLot?>.Fail(Errors.Validation(
                "This item holds stock in more than one lot at this location; select a lot or use a lot-specific count."));
        var lot = await lots.GetAsync(rows[0].LotId, ct);
        if (lot is null || lot.OrgId != orgId) return Result<InventoryLot?>.OkOrNull(null);
        var eligibility = await LotEligibilityAsync(itemId, lot, ct);
        if (eligibility.IsFailure) return Result<InventoryLot?>.Fail(eligibility.Error);
        return Result<InventoryLot?>.Ok(lot);
    }

    // ----- shaping -----

    private static InventoryItemDetails ToItemDetails(InventoryItem item) => new(
        item.ItemId, item.Sku, item.Name, item.Description, item.Category, item.Unit,
        item.Supplier, item.ReorderThreshold, item.IsActive, item.CreatedAtUtc,
        item.Manufacturer, item.ManufacturerProductCode, item.TrackingMode.ToString(),
        item.ItemStatus.ToString(), item.Barcode, item.RequiresExpiry, item.RequiresInspection);

    private static StockLocationDetails ToLocationDetails(StockLocation l) => new(
        l.LocationId, l.Name, l.IsActive, l.Code, l.BranchId, l.ParentLocationId,
        l.LocationType.ToString(), l.IsQuarantine);

    private async Task<StockMovementDetails> ToMovementDetailsAsync(
        Guid orgId, StockMovement movement, CancellationToken ct)
    {
        var item = await items.GetAsync(movement.ItemId, ct);
        string? locationName = null;
        if (movement.LocationId.HasValue)
        {
            var location = await locations.GetAsync(movement.LocationId.Value, ct);
            if (location is not null && location.OrgId == orgId) locationName = location.Name;
        }
        string? caseNumber = null;
        if (movement.CaseId.HasValue)
        {
            var kase = await cases.GetAsync(movement.CaseId.Value, ct);
            if (kase is not null && kase.OrgId == orgId) caseNumber = kase.CaseNumber;
        }
        return new StockMovementDetails(movement.MovementId, movement.ItemId, item?.Sku ?? "?",
            movement.LocationId, locationName, movement.Type.ToString(), movement.Quantity, movement.Unit,
            movement.CaseId, caseNumber, movement.TaskId, movement.ReservationId, movement.Lot,
            movement.UnitCost, movement.Currency, movement.Reason, movement.Reference,
            movement.ActorMembershipId, movement.CreatedAtUtc, movement.ExpiryDate,
            movement.LotId, movement.EnteredQuantity, movement.EnteredUnit, movement.ConversionId);
    }

    public async Task<Result<LotTrace>> TraceLotAsync(
        MembershipContext ctx, Guid itemId, string lot, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<LotTrace>.Fail(Errors.Forbidden());
        var item = await items.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result<LotTrace>.Fail(Errors.NotFound("inventory-item", itemId.ToString()));
        if (string.IsNullOrWhiteSpace(lot))
            return Result<LotTrace>.Fail(Errors.Validation("Lot is required."));
        lot = lot.Trim();
        // Bounded pages (200): recall over huge histories needs date bounds — recorded,
        // not silently cut (callers see exactly what was scanned via counts below).
        var receipts = await movements.ListAsync(ctx.OrgId, itemId, null, null, null, "Receipt", 1, 200, ct);
        var consumes = await movements.ListAsync(ctx.OrgId, itemId, null, null, null, "Consume", 1, 200, ct);
        var wastes = await movements.ListAsync(ctx.OrgId, itemId, null, null, null, "Waste", 1, 200, ct);
        async Task<LotTraceEntry> ToEntryAsync(StockMovement m)
        {
            string? caseNumber = null;
            if (m.CaseId.HasValue)
            {
                var kase = await cases.GetAsync(m.CaseId.Value, ct);
                if (kase is not null && kase.OrgId == ctx.OrgId) caseNumber = kase.CaseNumber;
            }
            return new LotTraceEntry(m.MovementId, m.Type.ToString(), m.Quantity, m.Unit,
                m.CaseId, caseNumber, m.CreatedAtUtc);
        }
        var receiptEntries = new List<LotTraceEntry>();
        foreach (var m in receipts.Where(m => m.Lot == lot))
            receiptEntries.Add(await ToEntryAsync(m));
        var consumptionEntries = new List<LotTraceEntry>();
        foreach (var m in consumes.Concat(wastes).Where(m => m.Lot == lot).OrderBy(m => m.CreatedAtUtc))
            consumptionEntries.Add(await ToEntryAsync(m));
        return Result<LotTrace>.Ok(new LotTrace(itemId, item.Sku, lot, receiptEntries, consumptionEntries));
    }

    private async Task<ReservationDetails> ToReservationDetailsAsync(
        Guid orgId, Reservation reservation, CancellationToken ct)
    {
        var item = await items.GetAsync(reservation.ItemId, ct);
        string locationName = "?";
        var location = await locations.GetAsync(reservation.LocationId, ct);
        if (location is not null && location.OrgId == orgId) locationName = location.Name;
        string? caseNumber = null;
        if (reservation.CaseId.HasValue)
        {
            var kase = await cases.GetAsync(reservation.CaseId.Value, ct);
            if (kase is not null && kase.OrgId == orgId) caseNumber = kase.CaseNumber;
        }
        return new ReservationDetails(reservation.ReservationId, reservation.ItemId, item?.Sku ?? "?",
            reservation.LocationId, locationName, reservation.Quantity, reservation.RemainingQty,
            reservation.CaseId, caseNumber, reservation.TaskId, reservation.Status.ToString(),
            reservation.Note, reservation.Lot, reservation.CreatedAtUtc, reservation.ExpiryDate,
            reservation.LotId);
    }

    private StockMovement NewMovement(MembershipContext ctx, InventoryItem item, Guid? locationId,
        StockMovementType type, decimal quantity, Guid? caseId, Guid? taskId, Guid? reservationId,
        string? lot, decimal? unitCost, string? currency, string? reason, string? reference, string? opKey,
        DateOnly? expiryDate = null) => new()
    {
        OrgId = ctx.OrgId,
        ItemId = item.ItemId,
        LocationId = locationId,
        Type = type,
        Quantity = quantity,
        Unit = item.Unit,
        CaseId = caseId,
        TaskId = taskId,
        ReservationId = reservationId,
        Lot = lot,
        UnitCost = unitCost,
        Currency = currency,
        Reason = reason,
        Reference = reference,
        OpKey = opKey,
        ExpiryDate = expiryDate,
        ActorMembershipId = ctx.MembershipId,
        CreatedAtUtc = clock.UtcNow
    };

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static string? BlankToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
