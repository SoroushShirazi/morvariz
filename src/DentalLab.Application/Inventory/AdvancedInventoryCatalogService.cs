// Module 10: inventory settings, warehouses, storage locations, material profiles,
// variants, unit definitions and storage-condition monitoring.

using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Domain.Common;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;
using static DentalLab.Application.Inventory.AdvancedInventorySupport;

namespace DentalLab.Application.Inventory;

public sealed class AdvancedInventoryCatalogService(
    IAdvancedInventoryStore store,
    IInventoryItemStore items,
    IStockLocationStore locations,
    IInventoryUnitConversionStore conversions,
    IInventoryLotStore lots,
    IStockMovementStore movements,
    IQualityHoldStore holds,
    IOrganizationStore orgs,
    NotificationService notifications,
    IAuditWriter audit,
    IOutboxWriter outbox,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<InventorySettingsView>> GetSettingsAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<InventorySettingsView>.Fail(Errors.Forbidden());
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        return Result<InventorySettingsView>.Ok(ToSettingsView(settings));
    }

    public async Task<Result<InventorySettingsView>> UpdateSettingsAsync(MembershipContext ctx,
        InventorySettingsInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.warehouse.manage")) return Result<InventorySettingsView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InventorySettingsView>.Fail(writable.Error);
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        if (input.ExpectedRowVersion is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, settings.RowVersion))
            return Result<InventorySettingsView>.Fail(Errors.Conflict("Settings changed concurrently; refresh and retry."));
        if (input.ExpiryWarningDays is < 0 or > 365)
            return Result<InventorySettingsView>.Fail(Errors.Validation("Expiry warning days must be 0-365."));
        if (input.ExpirySafetyBufferDays is < 0 or > 365)
            return Result<InventorySettingsView>.Fail(Errors.Validation("Expiry safety buffer days must be 0-365."));
        if (input.DefaultSelectionPolicy is not null)
        {
            if (!Enum.TryParse<StockSelectionPolicy>(input.DefaultSelectionPolicy, true, out var policy) || !Enum.IsDefined(policy))
                return Result<InventorySettingsView>.Fail(Errors.Validation("Selection policy must be Fefo, Fifo or SpecificBatch."));
            if (policy == StockSelectionPolicy.SpecificBatch)
                return Result<InventorySettingsView>.Fail(Errors.Validation("Default selection policy cannot be SpecificBatch."));
            settings.DefaultSelectionPolicy = policy;
        }
        if (input.ValuationPolicy is not null)
        {
            if (!Enum.TryParse<InventoryValuationPolicy>(input.ValuationPolicy, true, out var val) || !Enum.IsDefined(val))
                return Result<InventorySettingsView>.Fail(Errors.Validation("Valuation policy must be SpecificLotReceiptCost, Fifo or WeightedAverage."));
            settings.ValuationPolicy = val;
        }
        if (input.ValuationCurrency is not null)
        {
            var currency = input.ValuationCurrency.Trim().ToUpperInvariant();
            if (currency.Length != 3 || !currency.All(char.IsLetter))
                return Result<InventorySettingsView>.Fail(Errors.Validation("Valuation currency must be a 3-letter code."));
            settings.ValuationCurrency = currency;
        }
        settings.AdvancedInventoryEnabled = input.AdvancedInventoryEnabled ?? settings.AdvancedInventoryEnabled;
        settings.RequireBatchTracking = input.RequireBatchTracking ?? settings.RequireBatchTracking;
        settings.RequireExpiryTracking = input.RequireExpiryTracking ?? settings.RequireExpiryTracking;
        settings.ExpiryWarningDays = input.ExpiryWarningDays ?? settings.ExpiryWarningDays;
        settings.ExpirySafetyBufferDays = input.ExpirySafetyBufferDays ?? settings.ExpirySafetyBufferDays;
        settings.RequireIncomingInspection = input.RequireIncomingInspection ?? settings.RequireIncomingInspection;
        settings.AutoQuarantineOnStorageDeviation = input.AutoQuarantineOnStorageDeviation ?? settings.AutoQuarantineOnStorageDeviation;
        settings.AllowPartialReservations = input.AllowPartialReservations ?? settings.AllowPartialReservations;
        settings.RequireAdjustmentApproval = input.RequireAdjustmentApproval ?? settings.RequireAdjustmentApproval;
        settings.RecallEnabled = input.RecallEnabled ?? settings.RecallEnabled;
        settings.ReplenishmentEnabled = input.ReplenishmentEnabled ?? settings.ReplenishmentEnabled;
        settings.UpdatedAtUtc = clock.UtcNow;
        settings.UpdatedByMembershipId = ctx.MembershipId;
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<InventorySettingsView>.Fail(Errors.Conflict("Settings changed concurrently; refresh and retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.settings.updated", "inventory-settings", ctx.OrgId,
            $"selection={settings.DefaultSelectionPolicy};valuation={settings.ValuationPolicy};warnDays={settings.ExpiryWarningDays}", null, ct);
        return Result<InventorySettingsView>.Ok(ToSettingsView(settings));
    }

    // ---- warehouses ----
    public async Task<Result<IReadOnlyList<WarehouseView>>> ListWarehousesAsync(MembershipContext ctx,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<IReadOnlyList<WarehouseView>>.Fail(Errors.Forbidden());
        await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var rows = await store.ListWarehousesAsync(ctx.OrgId, ct);
        var locRows = await locations.ListAsync(ctx.OrgId, null, ct);
        var result = new List<WarehouseView>();
        foreach (var w in rows)
        {
            if (!ctx.IsOwner && ctx.BranchId.HasValue && w.BranchId.HasValue && ctx.BranchId != w.BranchId) continue;
            var explicitMembers = await store.WarehouseHasExplicitMembersAsync(ctx.OrgId, w.WarehouseId, ct);
            if (!ctx.IsOwner && explicitMembers && !await store.IsWarehouseMemberAsync(ctx.OrgId, w.WarehouseId, ctx.MembershipId, ct))
                continue;
            var manager = w.ManagerMembershipId.HasValue ? await store.GetMemberNameAsync(ctx.OrgId, w.ManagerMembershipId.Value, ct) : null;
            result.Add(ToWarehouseView(w, locRows.Count(l => l.WarehouseId == w.WarehouseId), explicitMembers, manager));
        }
        return Result<IReadOnlyList<WarehouseView>>.Ok(result);
    }

    public async Task<Result<WarehouseView>> CreateWarehouseAsync(MembershipContext ctx, WarehouseInput input,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.warehouse.manage")) return Result<WarehouseView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<WarehouseView>.Fail(writable.Error);
        var code = (input.Code ?? string.Empty).Trim().ToUpperInvariant();
        var name = (input.Name ?? string.Empty).Trim();
        if (code.Length is < 2 or > 32) return Result<WarehouseView>.Fail(Errors.Validation("Warehouse code must be 2-32 characters."));
        if (name.Length is < 2 or > 120) return Result<WarehouseView>.Fail(Errors.Validation("Warehouse name must be 2-120 characters."));
        if (await store.WarehouseCodeExistsAsync(ctx.OrgId, code, null, ct))
            return Result<WarehouseView>.Fail(Errors.Conflict($"Warehouse code '{code}' already exists."));
        if (!Enum.TryParse<InventoryWarehouseStatus>(input.Status ?? "Active", true, out var status) || !Enum.IsDefined(status))
            return Result<WarehouseView>.Fail(Errors.Validation("Warehouse status must be Active or Inactive."));
        if (input.BranchId.HasValue && ctx.BranchId.HasValue && input.BranchId != ctx.BranchId)
            return Result<WarehouseView>.Fail(Errors.Forbidden());
        if (input.ManagerMembershipId.HasValue && await store.GetUserIdForMembershipAsync(ctx.OrgId, input.ManagerMembershipId.Value, ct) is null)
            return Result<WarehouseView>.Fail(Errors.Validation("Manager membership is not an active organization member."));
        var now = clock.UtcNow;
        var row = new InventoryWarehouse
        {
            WarehouseId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = code, Name = name,
            Description = Blank(input.Description), LocationReference = Blank(input.LocationReference),
            Status = status, TimeZone = Blank(input.TimeZone), DefaultStoragePolicy = Blank(input.DefaultStoragePolicy),
            ManagerMembershipId = input.ManagerMembershipId, BranchId = input.BranchId,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddWarehouseAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<WarehouseView>.Fail(Errors.Conflict("Warehouse changed concurrently; retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.warehouse.created", "inventory-warehouse", row.WarehouseId, $"{code};{name}", null, ct);
        var manager = row.ManagerMembershipId.HasValue ? await store.GetMemberNameAsync(ctx.OrgId, row.ManagerMembershipId.Value, ct) : null;
        return Result<WarehouseView>.Ok(ToWarehouseView(row, 0, false, manager));
    }

    public async Task<Result<WarehouseView>> UpdateWarehouseAsync(MembershipContext ctx, Guid warehouseId,
        WarehouseInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.warehouse.manage")) return Result<WarehouseView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<WarehouseView>.Fail(writable.Error);
        var row = await store.GetWarehouseAsync(warehouseId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<WarehouseView>.Fail(Errors.NotFound("inventory-warehouse", warehouseId.ToString()));
        var access = await RequireWarehouseAccessAsync(store, ctx, warehouseId, ct);
        if (access.IsFailure) return Result<WarehouseView>.Fail(access.Error);
        if (input.ExpectedRowVersion is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<WarehouseView>.Fail(Errors.Conflict("Warehouse changed concurrently; refresh and retry."));
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 120) return Result<WarehouseView>.Fail(Errors.Validation("Warehouse name must be 2-120 characters."));
        if (!Enum.TryParse<InventoryWarehouseStatus>(input.Status ?? row.Status.ToString(), true, out var status) || !Enum.IsDefined(status))
            return Result<WarehouseView>.Fail(Errors.Validation("Warehouse status must be Active or Inactive."));
        if (input.ManagerMembershipId.HasValue && await store.GetUserIdForMembershipAsync(ctx.OrgId, input.ManagerMembershipId.Value, ct) is null)
            return Result<WarehouseView>.Fail(Errors.Validation("Manager membership is not an active organization member."));
        row.Name = name; row.Description = Blank(input.Description); row.LocationReference = Blank(input.LocationReference);
        row.Status = status; row.TimeZone = Blank(input.TimeZone); row.DefaultStoragePolicy = Blank(input.DefaultStoragePolicy);
        row.ManagerMembershipId = input.ManagerMembershipId; row.UpdatedAtUtc = clock.UtcNow;
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<WarehouseView>.Fail(Errors.Conflict("Warehouse changed concurrently; refresh and retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.warehouse.updated", "inventory-warehouse", row.WarehouseId, name, null, ct);
        var locRows = await locations.ListAsync(ctx.OrgId, null, ct);
        var explicitMembers = await store.WarehouseHasExplicitMembersAsync(ctx.OrgId, warehouseId, ct);
        var manager = row.ManagerMembershipId.HasValue ? await store.GetMemberNameAsync(ctx.OrgId, row.ManagerMembershipId.Value, ct) : null;
        return Result<WarehouseView>.Ok(ToWarehouseView(row, locRows.Count(l => l.WarehouseId == warehouseId), explicitMembers, manager));
    }

    public async Task<Result<IReadOnlyList<WarehouseMembershipView>>> ListWarehouseMembersAsync(MembershipContext ctx,
        Guid warehouseId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<IReadOnlyList<WarehouseMembershipView>>.Fail(Errors.Forbidden());
        var row = await store.GetWarehouseAsync(warehouseId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<IReadOnlyList<WarehouseMembershipView>>.Fail(Errors.NotFound("inventory-warehouse", warehouseId.ToString()));
        var access = await RequireWarehouseAccessAsync(store, ctx, warehouseId, ct);
        if (access.IsFailure) return Result<IReadOnlyList<WarehouseMembershipView>>.Fail(access.Error);
        var rows = await store.ListWarehouseMembershipsAsync(ctx.OrgId, warehouseId, ct);
        var output = new List<WarehouseMembershipView>();
        foreach (var m in rows)
            output.Add(new WarehouseMembershipView(warehouseId, m.MembershipId, await store.GetMemberNameAsync(ctx.OrgId, m.MembershipId, ct), m.AssignedAtUtc));
        return Result<IReadOnlyList<WarehouseMembershipView>>.Ok(output);
    }

    public async Task<Result<WarehouseMembershipView>> AddWarehouseMemberAsync(MembershipContext ctx, Guid warehouseId,
        Guid membershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.warehouse.manage")) return Result<WarehouseMembershipView>.Fail(Errors.Forbidden());
        var row = await store.GetWarehouseAsync(warehouseId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<WarehouseMembershipView>.Fail(Errors.NotFound("inventory-warehouse", warehouseId.ToString()));
        if (await store.GetUserIdForMembershipAsync(ctx.OrgId, membershipId, ct) is null)
            return Result<WarehouseMembershipView>.Fail(Errors.Validation("Membership is not an active organization member."));
        if (await store.IsWarehouseMemberAsync(ctx.OrgId, warehouseId, membershipId, ct))
            return Result<WarehouseMembershipView>.Fail(Errors.Conflict("Member is already assigned to this warehouse."));
        var m = new InventoryWarehouseMembership
        {
            WarehouseMembershipId = Guid.NewGuid(), OrgId = ctx.OrgId, WarehouseId = warehouseId,
            MembershipId = membershipId, AssignedAtUtc = clock.UtcNow, AssignedByMembershipId = ctx.MembershipId
        };
        await store.AddWarehouseMembershipAsync(m, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<WarehouseMembershipView>.Fail(Errors.Conflict("Warehouse membership already exists.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.warehouse.member-added", "inventory-warehouse", warehouseId, membershipId.ToString(), null, ct);
        return Result<WarehouseMembershipView>.Ok(new WarehouseMembershipView(warehouseId, membershipId, await store.GetMemberNameAsync(ctx.OrgId, membershipId, ct), m.AssignedAtUtc));
    }

    public async Task<Result> RemoveWarehouseMemberAsync(MembershipContext ctx, Guid warehouseId, Guid membershipId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.warehouse.manage")) return Result.Fail(Errors.Forbidden());
        var row = await store.GetWarehouseAsync(warehouseId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result.Fail(Errors.NotFound("inventory-warehouse", warehouseId.ToString()));
        var members = await store.ListWarehouseMembershipsAsync(ctx.OrgId, warehouseId, ct);
        var target = members.FirstOrDefault(m => m.MembershipId == membershipId);
        if (target is null) return Result.Fail(Errors.NotFound("warehouse-membership", membershipId.ToString()));
        await store.RemoveWarehouseMembershipAsync(target, ct);
        await uow.SaveChangesAsync(ct);
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.warehouse.member-removed", "inventory-warehouse", warehouseId, membershipId.ToString(), null, ct);
        return Result.Ok();
    }

    // ---- location profiles ----
    public async Task<Result<IReadOnlyList<LocationProfileView>>> ListLocationProfilesAsync(MembershipContext ctx,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<IReadOnlyList<LocationProfileView>>.Fail(Errors.Forbidden());
        await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var locRows = await locations.ListAsync(ctx.OrgId, null, ct);
        var profiles = (await store.ListLocationProfilesAsync(ctx.OrgId, ct)).ToDictionary(p => p.LocationId);
        var warehouseRows = (await store.ListWarehousesAsync(ctx.OrgId, ct)).ToDictionary(w => w.WarehouseId);
        var output = new List<LocationProfileView>();
        foreach (var loc in locRows.OrderBy(l => l.Name))
        {
            if (!ctx.IsOwner && ctx.BranchId.HasValue && loc.BranchId.HasValue && ctx.BranchId != loc.BranchId) continue;
            if (!ctx.IsOwner && loc.WarehouseId.HasValue && warehouseRows.TryGetValue(loc.WarehouseId.Value, out var wh))
            {
                if (wh.BranchId.HasValue && ctx.BranchId.HasValue && wh.BranchId != ctx.BranchId) continue;
                if (await store.WarehouseHasExplicitMembersAsync(ctx.OrgId, wh.WarehouseId, ct)
                    && !await store.IsWarehouseMemberAsync(ctx.OrgId, wh.WarehouseId, ctx.MembershipId, ct)) continue;
            }
            profiles.TryGetValue(loc.LocationId, out var profile);
            output.Add(ToLocationProfileView(loc, profile));
        }
        return Result<IReadOnlyList<LocationProfileView>>.Ok(output);
    }

    public async Task<Result<LocationProfileView>> UpdateLocationProfileAsync(MembershipContext ctx, Guid locationId,
        LocationProfileInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.warehouse.manage")) return Result<LocationProfileView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<LocationProfileView>.Fail(writable.Error);
        var loaded = await RequireLocationAsync(store, locations, ctx, locationId, false, ct);
        if (loaded.IsFailure) return Result<LocationProfileView>.Fail(loaded.Error);
        var location = loaded.Value;
        if (input.WarehouseId.HasValue)
        {
            var access = await RequireWarehouseAccessAsync(store, ctx, input.WarehouseId, ct);
            if (access.IsFailure) return Result<LocationProfileView>.Fail(access.Error);
        }
        if (input.TempMinC.HasValue && input.TempMaxC.HasValue && input.TempMinC > input.TempMaxC)
            return Result<LocationProfileView>.Fail(Errors.Validation("Temperature minimum cannot exceed maximum."));
        if (input.HumidityMinPct.HasValue && input.HumidityMaxPct.HasValue && input.HumidityMinPct > input.HumidityMaxPct)
            return Result<LocationProfileView>.Fail(Errors.Validation("Humidity minimum cannot exceed maximum."));
        if (input.HumidityMinPct is < 0 or > 100 || input.HumidityMaxPct is < 0 or > 100)
            return Result<LocationProfileView>.Fail(Errors.Validation("Humidity must be 0-100%."));
        if (input.CapacityQuantity is < 0)
            return Result<LocationProfileView>.Fail(Errors.Validation("Capacity cannot be negative."));
        var profile = await store.GetLocationProfileAsync(ctx.OrgId, locationId, ct);
        if (input.ExpectedRowVersion is not null && profile is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, profile.RowVersion))
            return Result<LocationProfileView>.Fail(Errors.Conflict("Location profile changed concurrently; refresh and retry."));
        var now = clock.UtcNow;
        if (profile is null)
        {
            profile = new StorageLocationProfile { LocationId = locationId, OrgId = ctx.OrgId, UpdatedByMembershipId = ctx.MembershipId, UpdatedAtUtc = now };
            Apply(profile, input);
            await store.AddLocationProfileAsync(profile, ct);
        }
        else
        {
            Apply(profile, input);
            profile.UpdatedByMembershipId = ctx.MembershipId; profile.UpdatedAtUtc = now;
            await store.UpdateLocationProfileAsync(profile, ct);
        }
        if (input.WarehouseId.HasValue) { location.WarehouseId = input.WarehouseId; await locations.UpdateAsync(location, ct); }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<LocationProfileView>.Fail(Errors.Conflict("Location profile changed concurrently; refresh and retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.location-profile.updated", "stock-location", locationId,
            $"wh={location.WarehouseId};temp={profile.TempMinC}-{profile.TempMaxC};hum={profile.HumidityMinPct}-{profile.HumidityMaxPct}", null, ct);
        return Result<LocationProfileView>.Ok(ToLocationProfileView(location, profile));
    }

    private static void Apply(StorageLocationProfile p, LocationProfileInput input)
    {
        if (input.AllowedCategories is not null)
            p.AllowedCategoriesJson = input.AllowedCategories.Count == 0 ? null : Serialize(input.AllowedCategories.Select(x => x.Trim()).Where(x => x.Length > 0).ToList());
        p.TempMinC = input.TempMinC; p.TempMaxC = input.TempMaxC;
        p.HumidityMinPct = input.HumidityMinPct; p.HumidityMaxPct = input.HumidityMaxPct;
        p.LightRestricted = input.LightRestricted ?? p.LightRestricted;
        p.MoistureProtected = input.MoistureProtected ?? p.MoistureProtected;
        p.CapacityQuantity = input.CapacityQuantity;
        p.CapacityUnit = Blank(input.CapacityUnit)?.ToLowerInvariant();
        p.Notes = Blank(input.Notes);
    }

    // ---- material profiles & variants ----
    public async Task<Result<IReadOnlyList<ItemProfileView>>> ListItemProfilesAsync(MembershipContext ctx,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<IReadOnlyList<ItemProfileView>>.Fail(Errors.Forbidden());
        await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var itemPage = await items.SearchAsync(ctx.OrgId, null, null, true, 1, 2000, ct);
        var profiles = (await store.ListItemProfilesAsync(ctx.OrgId, ct)).ToDictionary(p => p.ItemId);
        return Result<IReadOnlyList<ItemProfileView>>.Ok(itemPage.Items
            .OrderBy(i => i.Sku).Select(i => ToItemProfileView(i, profiles.GetValueOrDefault(i.ItemId))).ToList());
    }

    public async Task<Result<ItemProfileView>> GetItemProfileAsync(MembershipContext ctx, Guid itemId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<ItemProfileView>.Fail(Errors.Forbidden());
        var itemResult = await RequireItemAsync(items, ctx, itemId, ct);
        if (itemResult.IsFailure) return Result<ItemProfileView>.Fail(itemResult.Error);
        var profile = await store.GetItemProfileAsync(ctx.OrgId, itemId, ct);
        return Result<ItemProfileView>.Ok(ToItemProfileView(itemResult.Value, profile));
    }

    public async Task<Result<ItemProfileView>> UpdateItemProfileAsync(MembershipContext ctx, Guid itemId,
        ItemProfileInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.item.manage")) return Result<ItemProfileView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ItemProfileView>.Fail(writable.Error);
        var itemResult = await RequireItemAsync(items, ctx, itemId, ct);
        if (itemResult.IsFailure) return Result<ItemProfileView>.Fail(itemResult.Error);
        var item = itemResult.Value;
        var profile = await store.GetItemProfileAsync(ctx.OrgId, itemId, ct);
        if (input.ExpectedRowVersion is not null && profile is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, profile.RowVersion))
            return Result<ItemProfileView>.Fail(Errors.Conflict("Material profile changed concurrently; refresh and retry."));
        if (input.Classification is not null && (!Enum.TryParse<InventoryClassification>(input.Classification, true, out var cls) || !Enum.IsDefined(cls)))
            return Result<ItemProfileView>.Fail(Errors.Validation("Classification must be StockItem, NonStockConsumable, Service, Virtual or Discontinued."));
        if (input.ReturnPolicy is not null && (!Enum.TryParse<MaterialReturnPolicy>(input.ReturnPolicy, true, out var rp) || !Enum.IsDefined(rp)))
            return Result<ItemProfileView>.Fail(Errors.Validation("Return policy must be ReturnToStock, InspectBeforeReturn or NonReturnable."));
        if (input.ReservationPolicy is not null && (!Enum.TryParse<StockSelectionPolicy>(input.ReservationPolicy, true, out var sp) || !Enum.IsDefined(sp)))
            return Result<ItemProfileView>.Fail(Errors.Validation("Reservation policy must be Fefo, Fifo or SpecificBatch."));
        foreach (var unit in new[] { input.PurchaseUnit, input.IssueUnit })
            if (!string.IsNullOrWhiteSpace(unit) && !UnitsOfMeasure.IsSupported(unit))
                return Result<ItemProfileView>.Fail(Errors.Validation("Profile units must be supported units of measure."));
        if (input.MinStock is < 0 || input.MaxStock is < 0 || input.ReorderPoint is < 0 || input.SafetyStock is < 0)
            return Result<ItemProfileView>.Fail(Errors.Validation("Stock thresholds cannot be negative."));
        if (input.MinStock.HasValue && input.MaxStock.HasValue && input.MinStock > input.MaxStock)
            return Result<ItemProfileView>.Fail(Errors.Validation("Minimum stock cannot exceed maximum stock."));
        if (input.LeadTimeDays is < 0 or > 365)
            return Result<ItemProfileView>.Fail(Errors.Validation("Lead time days must be 0-365."));
        if (input.TempMinC.HasValue && input.TempMaxC.HasValue && input.TempMinC > input.TempMaxC)
            return Result<ItemProfileView>.Fail(Errors.Validation("Storage temperature minimum cannot exceed maximum."));
        if (input.HumidityMinPct.HasValue && input.HumidityMaxPct.HasValue && input.HumidityMinPct > input.HumidityMaxPct)
            return Result<ItemProfileView>.Fail(Errors.Validation("Storage humidity minimum cannot exceed maximum."));
        if (input.HumidityMinPct is < 0 or > 100 || input.HumidityMaxPct is < 0 or > 100)
            return Result<ItemProfileView>.Fail(Errors.Validation("Storage humidity must be 0-100%."));
        if (input.OpenedShelfLifeDays is < 0 or > 3650)
            return Result<ItemProfileView>.Fail(Errors.Validation("Opened shelf life days must be 0-3650."));
        var now = clock.UtcNow;
        var isNew = profile is null;
        profile ??= new MaterialInventoryProfile
        {
            ProfileId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = itemId,
            UpdatedByMembershipId = ctx.MembershipId, UpdatedAtUtc = now
        };
        if (!isNew) { profile.PolicyVersion += 1; }
        if (input.Classification is not null) profile.Classification = Enum.Parse<InventoryClassification>(input.Classification, true);
        if (input.PurchaseUnit is not null) profile.PurchaseUnit = Blank(input.PurchaseUnit)?.ToLowerInvariant();
        if (input.IssueUnit is not null) profile.IssueUnit = Blank(input.IssueUnit)?.ToLowerInvariant();
        profile.MinStock = input.MinStock ?? profile.MinStock;
        profile.MaxStock = input.MaxStock ?? profile.MaxStock;
        profile.ReorderPoint = input.ReorderPoint ?? profile.ReorderPoint;
        profile.SafetyStock = input.SafetyStock ?? profile.SafetyStock;
        profile.LeadTimeDays = input.LeadTimeDays ?? profile.LeadTimeDays;
        profile.PreferredWarehouseId = input.PreferredWarehouseId ?? profile.PreferredWarehouseId;
        profile.PreferredLocationId = input.PreferredLocationId ?? profile.PreferredLocationId;
        profile.TempMinC = input.TempMinC ?? profile.TempMinC;
        profile.TempMaxC = input.TempMaxC ?? profile.TempMaxC;
        profile.HumidityMinPct = input.HumidityMinPct ?? profile.HumidityMinPct;
        profile.HumidityMaxPct = input.HumidityMaxPct ?? profile.HumidityMaxPct;
        profile.LightSensitive = input.LightSensitive ?? profile.LightSensitive;
        profile.MoistureProtected = input.MoistureProtected ?? profile.MoistureProtected;
        profile.ContainerRequirement = input.ContainerRequirement is not null ? Blank(input.ContainerRequirement) : profile.ContainerRequirement;
        profile.SpecialHandling = input.SpecialHandling is not null ? Blank(input.SpecialHandling) : profile.SpecialHandling;
        profile.ManufacturerStorageInstructions = input.ManufacturerStorageInstructions is not null ? Blank(input.ManufacturerStorageInstructions) : profile.ManufacturerStorageInstructions;
        profile.StorageSourceDocument = input.StorageSourceDocument is not null ? Blank(input.StorageSourceDocument) : profile.StorageSourceDocument;
        if (input.ReturnPolicy is not null) profile.ReturnPolicy = Enum.Parse<MaterialReturnPolicy>(input.ReturnPolicy, true);
        if (input.ReservationPolicy is not null) profile.ReservationPolicy = string.IsNullOrWhiteSpace(input.ReservationPolicy) ? null : Enum.Parse<StockSelectionPolicy>(input.ReservationPolicy, true);
        profile.OpenedShelfLifeDays = input.OpenedShelfLifeDays ?? profile.OpenedShelfLifeDays;
        profile.RequiresOpenedExpiry = input.RequiresOpenedExpiry ?? profile.RequiresOpenedExpiry;
        profile.IsActive = input.IsActive ?? profile.IsActive;
        if (input.Notes is not null) profile.Notes = Blank(input.Notes);
        profile.UpdatedByMembershipId = ctx.MembershipId; profile.UpdatedAtUtc = now;
        if (isNew) await store.AddItemProfileAsync(profile, ct); else await store.UpdateItemProfileAsync(profile, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<ItemProfileView>.Fail(Errors.Conflict("Material profile changed concurrently; refresh and retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.profile.updated", "inventory-item", itemId,
            $"{profile.Classification};v{profile.PolicyVersion}", null, ct);
        return Result<ItemProfileView>.Ok(ToItemProfileView(item, profile));
    }

    public async Task<Result<IReadOnlyList<ItemVariantView>>> ListVariantsAsync(MembershipContext ctx, Guid itemId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<IReadOnlyList<ItemVariantView>>.Fail(Errors.Forbidden());
        var itemResult = await RequireItemAsync(items, ctx, itemId, ct);
        if (itemResult.IsFailure) return Result<IReadOnlyList<ItemVariantView>>.Fail(itemResult.Error);
        var rows = await store.ListVariantsAsync(ctx.OrgId, itemId, ct);
        return Result<IReadOnlyList<ItemVariantView>>.Ok(rows.Select(ToVariantView).ToList());
    }

    public async Task<Result<ItemVariantView>> CreateVariantAsync(MembershipContext ctx, Guid itemId,
        ItemVariantInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.item.manage")) return Result<ItemVariantView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ItemVariantView>.Fail(writable.Error);
        var itemResult = await RequireItemAsync(items, ctx, itemId, ct);
        if (itemResult.IsFailure) return Result<ItemVariantView>.Fail(itemResult.Error);
        var code = (input.Code ?? string.Empty).Trim().ToUpperInvariant();
        var name = (input.Name ?? string.Empty).Trim();
        if (code.Length is < 1 or > 40) return Result<ItemVariantView>.Fail(Errors.Validation("Variant code is required (1-40 characters)."));
        if (name.Length is < 1 or > 160) return Result<ItemVariantView>.Fail(Errors.Validation("Variant name is required (1-160 characters)."));
        var attrError = ValidateAttributesJson(input.AttributesJson);
        if (attrError is not null) return Result<ItemVariantView>.Fail(attrError);
        if (await store.VariantCodeExistsAsync(ctx.OrgId, itemId, code, null, ct))
            return Result<ItemVariantView>.Fail(Errors.Conflict($"Variant code '{code}' already exists for this material."));
        var row = new InventoryItemVariant
        {
            VariantId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = itemId, Code = code, Name = name,
            Manufacturer = Blank(input.Manufacturer), Model = Blank(input.Model), Shade = Blank(input.Shade),
            Diameter = Blank(input.Diameter), Thickness = Blank(input.Thickness),
            AttributesJson = Blank(input.AttributesJson), IsActive = input.IsActive ?? true, CreatedAtUtc = clock.UtcNow
        };
        await store.AddVariantAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<ItemVariantView>.Fail(Errors.Conflict("Variant code already exists.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.variant.created", "inventory-item", itemId, $"{code};{name}", null, ct);
        return Result<ItemVariantView>.Ok(ToVariantView(row));
    }

    public async Task<Result<ItemVariantView>> UpdateVariantAsync(MembershipContext ctx, Guid variantId,
        ItemVariantInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.item.manage")) return Result<ItemVariantView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ItemVariantView>.Fail(writable.Error);
        var row = await store.GetVariantAsync(variantId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<ItemVariantView>.Fail(Errors.NotFound("inventory-variant", variantId.ToString()));
        if (input.ExpectedRowVersion is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<ItemVariantView>.Fail(Errors.Conflict("Variant changed concurrently; refresh and retry."));
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is < 1 or > 160) return Result<ItemVariantView>.Fail(Errors.Validation("Variant name is required (1-160 characters)."));
        var attrError = ValidateAttributesJson(input.AttributesJson);
        if (attrError is not null) return Result<ItemVariantView>.Fail(attrError);
        row.Name = name; row.Manufacturer = Blank(input.Manufacturer); row.Model = Blank(input.Model);
        row.Shade = Blank(input.Shade); row.Diameter = Blank(input.Diameter); row.Thickness = Blank(input.Thickness);
        row.AttributesJson = Blank(input.AttributesJson); row.IsActive = input.IsActive ?? row.IsActive;
        await store.UpdateVariantAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<ItemVariantView>.Fail(Errors.Conflict("Variant changed concurrently; refresh and retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.variant.updated", "inventory-variant", row.VariantId, row.Code, null, ct);
        return Result<ItemVariantView>.Ok(ToVariantView(row));
    }

    private static Error? ValidateAttributesJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        if (json.Length > 4000) return Errors.Validation("Variant attributes are limited to 4000 characters.");
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object)
                return Errors.Validation("Variant attributes must be a JSON object.");
        }
        catch (System.Text.Json.JsonException) { return Errors.Validation("Variant attributes must be valid JSON."); }
        return null;
    }

    // ---- unit definitions ----
    public async Task<Result<IReadOnlyList<UnitDefinitionView>>> ListUnitsAsync(MembershipContext ctx,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<IReadOnlyList<UnitDefinitionView>>.Fail(Errors.Forbidden());
        await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var rows = await store.ListUnitsAsync(ctx.OrgId, ct);
        return Result<IReadOnlyList<UnitDefinitionView>>.Ok(rows.Select(ToUnitView).ToList());
    }

    public async Task<Result<UnitDefinitionView>> CreateUnitAsync(MembershipContext ctx, UnitDefinitionInput input,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.item.manage")) return Result<UnitDefinitionView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<UnitDefinitionView>.Fail(writable.Error);
        var code = UnitsOfMeasure.Normalize(input.Code);
        if (!UnitsOfMeasure.IsSupported(code))
            return Result<UnitDefinitionView>.Fail(Errors.Validation("Unit code must be a supported closed-vocabulary unit."));
        if (await store.UnitCodeExistsAsync(ctx.OrgId, code, ct))
            return Result<UnitDefinitionView>.Fail(Errors.Conflict($"Unit '{code}' already exists."));
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is < 1 or > 80) return Result<UnitDefinitionView>.Fail(Errors.Validation("Unit name is required (1-80 characters)."));
        var expectedDimension = UnitsOfMeasure.Dimension(code);
        if (!string.Equals(expectedDimension, input.Dimension?.Trim(), StringComparison.OrdinalIgnoreCase))
            return Result<UnitDefinitionView>.Fail(Errors.Validation($"Unit '{code}' belongs to dimension '{expectedDimension}'."));
        if (input.Precision is < 0 or > 6) return Result<UnitDefinitionView>.Fail(Errors.Validation("Unit precision must be 0-6."));
        var symbol = (input.Symbol ?? code).Trim();
        if (symbol.Length is < 1 or > 16) return Result<UnitDefinitionView>.Fail(Errors.Validation("Unit symbol is required (1-16 characters)."));
        var row = new InventoryUnitDefinition
        {
            UnitId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = code, Name = name, Dimension = expectedDimension,
            Precision = input.Precision, Symbol = symbol, IsActive = input.IsActive ?? true, IsSystemDefault = false,
            CreatedAtUtc = clock.UtcNow
        };
        await store.AddUnitAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<UnitDefinitionView>.Fail(Errors.Conflict("Unit code already exists.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.unit.created", "inventory-unit", row.UnitId, code, null, ct);
        return Result<UnitDefinitionView>.Ok(ToUnitView(row));
    }

    public async Task<Result<UnitDefinitionView>> UpdateUnitAsync(MembershipContext ctx, Guid unitId,
        UnitDefinitionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.item.manage")) return Result<UnitDefinitionView>.Fail(Errors.Forbidden());
        var row = await store.GetUnitByIdAsync(unitId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<UnitDefinitionView>.Fail(Errors.NotFound("inventory-unit", unitId.ToString()));
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is < 1 or > 80) return Result<UnitDefinitionView>.Fail(Errors.Validation("Unit name is required (1-80 characters)."));
        if (input.Precision is < 0 or > 6) return Result<UnitDefinitionView>.Fail(Errors.Validation("Unit precision must be 0-6."));
        var symbol = (input.Symbol ?? row.Symbol).Trim();
        if (symbol.Length is < 1 or > 16) return Result<UnitDefinitionView>.Fail(Errors.Validation("Unit symbol is required (1-16 characters)."));
        row.Name = name; row.Precision = input.Precision; row.Symbol = symbol; row.IsActive = input.IsActive ?? row.IsActive;
        await store.UpdateUnitAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.unit.updated", "inventory-unit", row.UnitId, row.Code, null, ct);
        return Result<UnitDefinitionView>.Ok(ToUnitView(row));
    }

    // ---- storage readings / deviations ----
    public async Task<Result<IReadOnlyList<StorageReadingView>>> ListReadingsAsync(MembershipContext ctx,
        Guid? locationId, int limit, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<IReadOnlyList<StorageReadingView>>.Fail(Errors.Forbidden());
        var rows = await store.ListReadingsAsync(ctx.OrgId, locationId, limit, ct);
        var locs = (await locations.ListAsync(ctx.OrgId, null, ct)).ToDictionary(l => l.LocationId);
        var output = new List<StorageReadingView>();
        foreach (var r in rows)
            output.Add(new StorageReadingView(r.ReadingId, r.LocationId, locs.TryGetValue(r.LocationId, out var l) ? l.Name : "?",
                r.MeasurementType.ToString(), r.Value, r.Unit, r.RecordedAtUtc, r.Source, r.AlertState.ToString(),
                r.DeviationId, r.Notes, await store.GetMemberNameAsync(ctx.OrgId, r.RecordedByMembershipId, ct)));
        return Result<IReadOnlyList<StorageReadingView>>.Ok(output);
    }

    public async Task<Result<StorageReadingView>> RecordReadingAsync(MembershipContext ctx, StorageReadingInput input,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.storage.record")) return Result<StorageReadingView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StorageReadingView>.Fail(writable.Error);
        var locResult = await RequireLocationAsync(store, locations, ctx, input.LocationId, true, ct);
        if (locResult.IsFailure) return Result<StorageReadingView>.Fail(locResult.Error);
        var location = locResult.Value;
        if (!Enum.TryParse<StorageMeasurementType>(input.MeasurementType, true, out var metric) || !Enum.IsDefined(metric))
            return Result<StorageReadingView>.Fail(Errors.Validation("Measurement type must be Temperature, Humidity or Other."));
        if (input.Value is < -1000 or > 10000)
            return Result<StorageReadingView>.Fail(Errors.Validation("Measurement value is outside the supported range."));
        var unit = (input.Unit ?? (metric == StorageMeasurementType.Temperature ? "C" : metric == StorageMeasurementType.Humidity ? "%" : "")).Trim();
        if (unit.Length is < 1 or > 16) return Result<StorageReadingView>.Fail(Errors.Validation("Measurement unit is required."));
        var source = Blank(input.Source) ?? "Manual";
        if (source.Length > 24) return Result<StorageReadingView>.Fail(Errors.Validation("Reading source is limited to 24 characters."));
        var notes = Blank(input.Notes);
        if (notes is { Length: > 1000 }) return Result<StorageReadingView>.Fail(Errors.Validation("Reading notes are limited to 1000 characters."));
        var recordedAt = input.RecordedAtUtc ?? clock.UtcNow;
        if (recordedAt > clock.UtcNow.AddMinutes(5)) return Result<StorageReadingView>.Fail(Errors.Validation("Reading time cannot be in the future."));
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var locProfile = await store.GetLocationProfileAsync(ctx.OrgId, location.LocationId, ct);
        var profiles = (await store.ListItemProfilesAsync(ctx.OrgId, ct)).ToDictionary(p => p.ItemId);
        var physical = await movements.PhysicalQuantitiesAsync(ctx.OrgId, location.LocationId, null, null, ct);
        var locationRange = RangeFor(locProfile, metric);
        var locationOut = locationRange is not null && (!Within(input.Value, locationRange.Value.Min, locationRange.Value.Max));
        var affected = new List<(Guid ItemId, Guid? LotId, decimal Quantity, string? Sku, string? LotNumber, decimal? Min, decimal? Max)>();
        var skippedNonStock = 0;
        foreach (var row in physical.Where(r => r.Quantity != 0))
        {
            var item = await items.GetAsync(row.ItemId, ct);
            if (item is null || item.OrgId != ctx.OrgId) continue;
            profiles.TryGetValue(row.ItemId, out var profile);
            if (profile?.Classification is InventoryClassification.Service or InventoryClassification.Virtual) continue;
            var materialRange = RangeFor(profile, metric);
            var materialOut = materialRange is not null && !Within(input.Value, materialRange.Value.Min, materialRange.Value.Max);
            if (!locationOut && !materialOut) continue;
            if (profile is null && locationOut) skippedNonStock++;
            var lot = row.LotId.HasValue ? await lots.GetAsync(row.LotId.Value, ct) : null;
            affected.Add((row.ItemId, row.LotId, row.Quantity, item.Sku, lot?.LotNumber, materialRange?.Min, materialRange?.Max));
        }
        StorageDeviationRecord? deviation = null;
        var now = clock.UtcNow;
        if (locationOut || affected.Count > 0)
        {
            var allowedMin = locationRange?.Min ?? affected.Where(a => a.Min.HasValue).Select(a => a.Min).Min();
            var allowedMax = locationRange?.Max ?? affected.Where(a => a.Max.HasValue).Select(a => a.Max).Max();
            deviation = new StorageDeviationRecord
            {
                DeviationId = Guid.NewGuid(), OrgId = ctx.OrgId, LocationId = location.LocationId,
                MeasurementType = metric, ObservedValue = input.Value, Unit = unit,
                AllowedMin = allowedMin, AllowedMax = allowedMax, DetectedAtUtc = recordedAt,
                Status = StorageDeviationStatus.Open,
                AffectedLotsJson = affected.Count == 0 ? null : Serialize(affected.Select(a => new
                {
                    a.ItemId, a.LotId, a.Quantity, a.Sku, a.LotNumber, a.Min, a.Max
                }).ToList())
            };
            await store.AddDeviationAsync(deviation, ct);
        }
        var reading = new StorageReading
        {
            ReadingId = Guid.NewGuid(), OrgId = ctx.OrgId, LocationId = location.LocationId,
            MeasurementType = metric, Value = input.Value, Unit = unit, RecordedAtUtc = recordedAt,
            RecordedByMembershipId = ctx.MembershipId, Source = source, Notes = notes,
            AlertState = deviation is null ? StorageAlertState.Normal : StorageAlertState.OutOfRange,
            DeviationId = deviation?.DeviationId, CreatedAtUtc = now
        };
        await store.AddReadingAsync(reading, ct);
        if (deviation is not null)
        {
            await uow.SaveChangesAsync(ct);
            if (settings.AutoQuarantineOnStorageDeviation && affected.Count > 0)
            {
                foreach (var a in affected)
                {
                    var item = await items.GetAsync(a.ItemId, ct);
                    if (item is null) continue;
                    var existingOpen = await store.QuarantinedQuantityAsync(ctx.OrgId, a.ItemId, location.LocationId, a.LotId, ct);
                    var toQuarantine = Math.Max(0m, a.Quantity - existingOpen);
                    if (toQuarantine <= 0) continue;
                    var wholeLot = false;
                    InventoryLot? lot = null;
                    if (a.LotId.HasValue)
                    {
                        lot = await lots.GetAsync(a.LotId.Value, ct);
                        if (lot is not null)
                        {
                            var totalOnHand = await movements.OnHandByLotAsync(ctx.OrgId, lot.LotId, null, ct);
                            wholeLot = totalOnHand > 0 && toQuarantine >= totalOnHand;
                        }
                    }
                    var q = new StockQuarantine
                    {
                        QuarantineId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = a.ItemId, LotId = a.LotId,
                        LocationId = location.LocationId, Quantity = toQuarantine, BaseQuantity = toQuarantine,
                        Unit = item.Unit, ReasonCategory = "StorageDeviation",
                        Reason = $"Storage reading {metric} {input.Value} {unit} outside configured range at {location.Name}.",
                        SourceEventType = "StorageDeviation", SourceReference = deviation.DeviationId.ToString("N"),
                        Status = QuarantineStatus.Open, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
                    };
                    await store.AddQuarantineAsync(q, ct);
                    await movements.AddAsync(new StockMovement
                    {
                        MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = a.ItemId, LocationId = location.LocationId,
                        Type = StockMovementType.Quarantine, Quantity = toQuarantine, Unit = item.Unit,
                        Lot = lot?.LotNumber, LotId = a.LotId, Reference = $"STORAGE-DEV-{deviation.DeviationId:N}",
                        Reason = q.Reason, ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
                    }, ct);
                    if (lot is not null && wholeLot && lot.Status == InventoryLotStatus.Accepted)
                    {
                        lot.Status = InventoryLotStatus.Quarantined;
                        lot.Notes = AppendNote(lot.Notes, q.Reason);
                        await lots.UpdateAsync(lot, ct);
                    }
                }
            }
            await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.storage-deviation.detected", "storage-deviation",
                deviation.DeviationId, $"{metric}={input.Value}{unit};loc={location.LocationId};affected={affected.Count}", null, ct);
            await PublishEventAsync(outbox, ctx.OrgId, "inventory.storage.deviation", null, "storage-deviation",
                deviation.DeviationId, $"{metric};{location.LocationId:N}", ct);
            await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.storage.manage",
                NotificationEvents.InventoryStorageDeviation, "storage-deviation", deviation.DeviationId, null,
                ctx.MembershipId, deviation.DeviationId.ToString("N"), ct);
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<StorageReadingView>.Fail(Errors.Conflict("Storage reading changed concurrently; retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.storage-reading.recorded", "storage-reading",
            reading.ReadingId, $"{metric}={input.Value}{unit};{location.LocationId};alert={reading.AlertState}", notes, ct);
        return Result<StorageReadingView>.Ok(new StorageReadingView(reading.ReadingId, reading.LocationId, location.Name,
            metric.ToString(), reading.Value, reading.Unit, reading.RecordedAtUtc, reading.Source, reading.AlertState.ToString(),
            reading.DeviationId, reading.Notes, await store.GetMemberNameAsync(ctx.OrgId, ctx.MembershipId, ct)));
    }

    private static (decimal? Min, decimal? Max)? RangeFor(StorageLocationProfile? profile, StorageMeasurementType metric) =>
        metric switch
        {
            StorageMeasurementType.Temperature when profile is not null && (profile.TempMinC.HasValue || profile.TempMaxC.HasValue)
                => (profile.TempMinC, profile.TempMaxC),
            StorageMeasurementType.Humidity when profile is not null && (profile.HumidityMinPct.HasValue || profile.HumidityMaxPct.HasValue)
                => (profile.HumidityMinPct, profile.HumidityMaxPct),
            _ => null
        };

    private static (decimal? Min, decimal? Max)? RangeFor(MaterialInventoryProfile? profile, StorageMeasurementType metric) =>
        metric switch
        {
            StorageMeasurementType.Temperature when profile is not null && (profile.TempMinC.HasValue || profile.TempMaxC.HasValue)
                => (profile.TempMinC, profile.TempMaxC),
            StorageMeasurementType.Humidity when profile is not null && (profile.HumidityMinPct.HasValue || profile.HumidityMaxPct.HasValue)
                => (profile.HumidityMinPct, profile.HumidityMaxPct),
            _ => null
        };

    private static bool Within(decimal value, decimal? min, decimal? max) =>
        (!min.HasValue || value >= min.Value) && (!max.HasValue || value <= max.Value);

    public async Task<Result<(IReadOnlyList<StorageDeviationView> Items, int Total)>> ListDeviationsAsync(
        MembershipContext ctx, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<(IReadOnlyList<StorageDeviationView>, int)>.Fail(Errors.Forbidden());
        if (!string.IsNullOrWhiteSpace(status) && !Enum.TryParse<StorageDeviationStatus>(status, true, out _))
            return Result<(IReadOnlyList<StorageDeviationView>, int)>.Fail(Errors.Validation("Unknown storage deviation status."));
        var p = page <= 0 ? 1 : page;
        var size = pageSize is < 1 or > 200 ? 25 : pageSize;
        var result = await store.ListDeviationsAsync(ctx.OrgId, status, p, size, ct);
        var locs = (await locations.ListAsync(ctx.OrgId, null, ct)).ToDictionary(l => l.LocationId);
        var output = new List<StorageDeviationView>();
        foreach (var d in result.Items)
            output.Add(new StorageDeviationView(d.DeviationId, d.LocationId, locs.TryGetValue(d.LocationId, out var l) ? l.Name : "?",
                d.ReadingId, d.MeasurementType.ToString(), d.ObservedValue, d.Unit, d.AllowedMin, d.AllowedMax,
                d.DetectedAtUtc, d.Status.ToString(), d.AffectedLotsJson, d.EvaluatedAtUtc,
                d.EvaluatedByMembershipId.HasValue ? await store.GetMemberNameAsync(ctx.OrgId, d.EvaluatedByMembershipId.Value, ct) : null,
                d.ResolutionNote, RowVersionCodec.ToToken(d.RowVersion)));
        return Result<(IReadOnlyList<StorageDeviationView>, int)>.Ok((output, result.Total));
    }

    public async Task<Result<StorageDeviationView>> DecideDeviationAsync(MembershipContext ctx, Guid deviationId,
        StorageDeviationDecisionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.storage.manage")) return Result<StorageDeviationView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StorageDeviationView>.Fail(writable.Error);
        var row = await store.GetDeviationAsync(deviationId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<StorageDeviationView>.Fail(Errors.NotFound("storage-deviation", deviationId.ToString()));
        if (input.ExpectedRowVersion is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<StorageDeviationView>.Fail(Errors.Conflict("Storage deviation changed concurrently; refresh and retry."));
        var decision = (input.Decision ?? string.Empty).Trim().ToLowerInvariant();
        var note = Blank(input.Note);
        if (decision is "resolve" or "dismiss" && (note is null || note.Length < 3))
            return Result<StorageDeviationView>.Fail(Errors.Validation("Resolving or dismissing a deviation requires a note (min 3 characters)."));
        if (decision is "underreview" or "review")
        {
            row.Status = StorageDeviationStatus.UnderReview;
        }
        else if (decision is "resolve" or "dismiss")
        {
            row.Status = decision == "resolve" ? StorageDeviationStatus.Resolved : StorageDeviationStatus.Dismissed;
            // Release auto-generated quarantines for this deviation (explicit decision).
            var opens = await store.ListQuarantinesAsync(ctx.OrgId, null, null, "Open", 1, 500, ct);
            var targets = opens.Items.Where(q => q.SourceEventType == "StorageDeviation"
                && string.Equals(q.SourceReference, deviationId.ToString("N"), StringComparison.OrdinalIgnoreCase)).ToList();
            var releasedIds = targets.Select(t => t.QuarantineId).ToHashSet();
            foreach (var q in targets)
            {
                q.Status = QuarantineStatus.Released; q.ReviewedByMembershipId = ctx.MembershipId;
                q.ReviewedAtUtc = clock.UtcNow; q.DecisionNote = note;
                await store.UpdateQuarantineAsync(q, ct);
                await movements.AddAsync(new StockMovement
                {
                    MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = q.ItemId, LocationId = q.LocationId,
                    Type = StockMovementType.QuarantineRelease, Quantity = q.BaseQuantity, Unit = q.Unit,
                    LotId = q.LotId, Reference = $"STORAGE-DEV-RELEASE-{deviationId:N}",
                    Reason = note, ActorMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
                }, ct);
                if (q.LotId.HasValue)
                {
                    var lot = await lots.GetAsync(q.LotId.Value, ct);
                    if (lot is not null && lot.Status == InventoryLotStatus.Quarantined)
                    {
                        var otherOpenForLot = opens.Items.Count(x => x.Status == QuarantineStatus.Open
                            && x.LotId == q.LotId && !releasedIds.Contains(x.QuarantineId));
                        var holdsActive = (await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.InventoryLot, lot.LotId, ct)).Count > 0;
                        if (otherOpenForLot == 0 && !holdsActive)
                        {
                            lot.Status = InventoryLotStatus.Accepted;
                            lot.Notes = AppendNote(lot.Notes, $"Storage deviation resolved: {note}");
                            await lots.UpdateAsync(lot, ct);
                        }
                    }
                }
            }
        }
        else return Result<StorageDeviationView>.Fail(Errors.Validation("Decision must be UnderReview, Resolve or Dismiss."));
        row.EvaluatedByMembershipId = ctx.MembershipId; row.EvaluatedAtUtc = clock.UtcNow; row.ResolutionNote = note;
        await store.UpdateDeviationAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<StorageDeviationView>.Fail(Errors.Conflict("Storage deviation changed concurrently; refresh and retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.storage-deviation.decided", "storage-deviation", row.DeviationId,
            decision, note, ct);
        var loc = await locations.GetAsync(row.LocationId, ct);
        return Result<StorageDeviationView>.Ok(new StorageDeviationView(row.DeviationId, row.LocationId, loc?.Name ?? "?",
            row.ReadingId, row.MeasurementType.ToString(), row.ObservedValue, row.Unit, row.AllowedMin, row.AllowedMax,
            row.DetectedAtUtc, row.Status.ToString(), row.AffectedLotsJson, row.EvaluatedAtUtc,
            await store.GetMemberNameAsync(ctx.OrgId, ctx.MembershipId, ct), row.ResolutionNote, RowVersionCodec.ToToken(row.RowVersion)));
    }

    // ---- mappings ----
    private static InventorySettingsView ToSettingsView(InventorySettings s) => new(
        s.AdvancedInventoryEnabled, s.RequireBatchTracking, s.RequireExpiryTracking, s.DefaultSelectionPolicy.ToString(),
        s.ExpiryWarningDays, s.ExpirySafetyBufferDays, s.RequireIncomingInspection, s.AutoQuarantineOnStorageDeviation,
        s.AllowPartialReservations, s.RequireAdjustmentApproval, s.ValuationPolicy.ToString(), s.ValuationCurrency,
        s.RecallEnabled, s.ReplenishmentEnabled, s.UpdatedAtUtc, RowVersionCodec.ToToken(s.RowVersion));

    private static WarehouseView ToWarehouseView(InventoryWarehouse w, int locationCount, bool explicitMembers, string? managerName) => new(
        w.WarehouseId, w.Code, w.Name, w.Description, w.LocationReference, w.Status.ToString(), w.TimeZone,
        w.DefaultStoragePolicy, w.ManagerMembershipId, managerName, w.BranchId, locationCount, explicitMembers,
        w.CreatedAtUtc, w.UpdatedAtUtc, RowVersionCodec.ToToken(w.RowVersion));

    private static LocationProfileView ToLocationProfileView(StockLocation l, StorageLocationProfile? p) => new(
        l.LocationId, l.WarehouseId, l.Name, l.Code, l.LocationType.ToString(), l.IsQuarantine, l.IsActive,
        p?.AllowedCategoriesJson, p?.TempMinC, p?.TempMaxC, p?.HumidityMinPct, p?.HumidityMaxPct,
        p?.LightRestricted ?? false, p?.MoistureProtected ?? false, p?.CapacityQuantity, p?.CapacityUnit, p?.Notes,
        p is null ? null : RowVersionCodec.ToToken(p.RowVersion));

    private static ItemProfileView ToItemProfileView(InventoryItem item, MaterialInventoryProfile? p) => new(
        item.ItemId, item.Sku, item.Name, item.Category, item.Unit, item.TrackingMode.ToString(),
        item.ItemStatus.ToString(), item.RequiresExpiry, item.RequiresInspection, item.ReorderThreshold,
        (p?.Classification ?? InventoryClassification.StockItem).ToString(), p?.PurchaseUnit, p?.IssueUnit,
        p?.MinStock, p?.MaxStock, p?.ReorderPoint, p?.SafetyStock, p?.LeadTimeDays, p?.PreferredWarehouseId,
        p?.PreferredLocationId, p?.TempMinC, p?.TempMaxC, p?.HumidityMinPct, p?.HumidityMaxPct,
        p?.LightSensitive ?? false, p?.MoistureProtected ?? false, p?.ContainerRequirement, p?.SpecialHandling,
        p?.ManufacturerStorageInstructions, p?.StorageSourceDocument, (p?.ReturnPolicy ?? MaterialReturnPolicy.ReturnToStock).ToString(),
        p?.ReservationPolicy?.ToString(), p?.OpenedShelfLifeDays, p?.RequiresOpenedExpiry ?? false, p?.PolicyVersion ?? 1,
        p?.IsActive ?? true, p?.Notes, p?.UpdatedAtUtc ?? item.CreatedAtUtc,
        p is null ? null : RowVersionCodec.ToToken(p.RowVersion));

    private static ItemVariantView ToVariantView(InventoryItemVariant v) => new(
        v.VariantId, v.ItemId, v.Code, v.Name, v.Manufacturer, v.Model, v.Shade, v.Diameter, v.Thickness,
        v.AttributesJson, v.IsActive, v.CreatedAtUtc, RowVersionCodec.ToToken(v.RowVersion));

    private static UnitDefinitionView ToUnitView(InventoryUnitDefinition u) => new(
        u.UnitId, u.Code, u.Name, u.Dimension, u.Precision, u.Symbol, u.IsActive, u.IsSystemDefault);

    private static string AppendNote(string? existing, string note) =>
        string.IsNullOrWhiteSpace(existing) ? note : $"{existing} | {note}" is var s && s.Length <= 1000 ? s : (existing + " | " + note)[..1000];
}
