// Module 10: shared advanced inventory helpers: foundation seeding, warehouse
// authorization, unit conversion, audit/outbox/notification plumbing and mapping.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Events;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Inventory;

public sealed record InventoryIntegrationEvent(
    Guid EventId, string EventName, int EventVersion, Guid TenantId, Guid CorrelationId,
    DateTimeOffset OccurredAtUtc, Guid? CaseId, string ResourceType, Guid? ResourceId, string Detail)
    : IIntegrationEvent;

internal static class AdvancedInventorySupport
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true, WriteIndented = false
    };

    public static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    public static DateOnly Today(IClock clock) => DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
    public static DateOnly? EffectiveExpiry(InventoryLot lot) => lot.UsableUntilDate ?? lot.ExpiryDate;

    public static string Serialize(object value) => JsonSerializer.Serialize(value, Json);

    public static async Task AuditAsync(IAuditWriter audit, Guid orgId, Guid actorMembershipId,
        string action, string resourceType, Guid? resourceId, string? detail, string? reason,
        CancellationToken ct)
    {
        await audit.WriteAsync(orgId, "membership", actorMembershipId.ToString(), action,
            resourceType, resourceId?.ToString() ?? orgId.ToString(), "success", detail: detail, reason: reason, ct: ct);
    }

    public static async Task PublishEventAsync(IOutboxWriter outbox, Guid orgId, string eventName,
        Guid? caseId, string resourceType, Guid? resourceId, string detail, CancellationToken ct)
    {
        try
        {
            await outbox.EnqueueAsync(new InventoryIntegrationEvent(
                Guid.NewGuid(), eventName, 1, orgId, Guid.NewGuid(), DateTimeOffset.UtcNow,
                caseId, resourceType, resourceId, detail), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Audit rows remain authoritative; outbox delivery is best-effort here.
        }
    }

    public static async Task NotifyPermissionAsync(NotificationService notifications,
        IAdvancedInventoryStore store, Guid orgId, string permission, string eventType,
        string resourceType, Guid? resourceId, Guid? caseId, Guid? actorMembershipId,
        string? dedupeSuffix, CancellationToken ct)
    {
        try
        {
            var recipients = await store.ListMembersByPermissionAsync(orgId, permission, ct);
            foreach (var recipient in recipients)
            {
                if (recipient.UserId == Guid.Empty) continue;
                var key = $"{eventType}:{resourceType}:{resourceId?.ToString("N") ?? "none"}:{recipient.UserId:N}"
                    + (string.IsNullOrWhiteSpace(dedupeSuffix) ? "" : $":{dedupeSuffix}");
                await notifications.CreateAsync(orgId, recipient.UserId, eventType, "production",
                    resourceType, resourceId, caseId, actorMembershipId, ct, dedupeKey: key);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            /* best-effort notification */
        }
    }

    public static async Task<InventorySettings> EnsureFoundationAsync(IAdvancedInventoryStore store,
        IStockLocationStore locations, IUnitOfWork uow, IClock clock, Guid orgId, Guid actorMembershipId,
        CancellationToken ct)
    {
        var settings = await store.GetSettingsAsync(orgId, ct);
        if (settings is null)
        {
            settings = new InventorySettings
            {
                OrgId = orgId, UpdatedAtUtc = clock.UtcNow, UpdatedByMembershipId = actorMembershipId
            };
            await store.AddSettingsAsync(settings, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException) { settings = await store.GetSettingsAsync(orgId, ct) ?? settings; }
        }
        if ((await store.ListUnitsAsync(orgId, ct)).Count == 0)
        {
            foreach (var code in UnitsOfMeasure.All.OrderBy(x => x))
            {
                if (await store.UnitCodeExistsAsync(orgId, code, ct)) continue;
                var dimension = UnitsOfMeasure.Dimension(code);
                await store.AddUnitAsync(new InventoryUnitDefinition
                {
                    UnitId = Guid.NewGuid(), OrgId = orgId, Code = code,
                    Name = UnitName(code), Dimension = dimension == "unknown" ? "count" : dimension,
                    Precision = dimension == "count" ? 4 : 4, Symbol = code,
                    IsActive = true, IsSystemDefault = true, CreatedAtUtc = clock.UtcNow
                }, ct);
            }
            try { await uow.SaveChangesAsync(ct); } catch (ConcurrencyConflictException) { }
        }
        if ((await store.ListWarehousesAsync(orgId, ct)).Count == 0)
        {
            await store.AddWarehouseAsync(new InventoryWarehouse
            {
                WarehouseId = Guid.NewGuid(), OrgId = orgId, Code = "MAIN", Name = "Main Warehouse",
                Description = "Default organization warehouse", Status = InventoryWarehouseStatus.Active,
                CreatedByMembershipId = actorMembershipId, CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow
            }, ct);
            try { await uow.SaveChangesAsync(ct); } catch (ConcurrencyConflictException) { }
        }
        return settings;
    }

    private static string UnitName(string code) => code switch
    {
        "g" => "Gram", "kg" => "Kilogram", "mg" => "Milligram", "ml" => "Milliliter",
        "l" => "Liter", "pc" => "Piece", "pack" => "Pack", "box" => "Box", "set" => "Set",
        "pair" => "Pair", "disc" => "Disc", "block" => "Block", "bottle" => "Bottle",
        "tube" => "Tube", "cartridge" => "Cartridge", "roll" => "Roll", "m" => "Meter",
        "cm" => "Centimeter", "mm" => "Millimeter", _ => code
    };

    public static async Task<Result> RequireWarehouseAccessAsync(IAdvancedInventoryStore store,
        MembershipContext ctx, Guid? warehouseId, CancellationToken ct)
    {
        if (!warehouseId.HasValue) return Result.Ok();
        var warehouse = await store.GetWarehouseAsync(warehouseId.Value, ct);
        if (warehouse is null || warehouse.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("inventory-warehouse", warehouseId.Value.ToString()));
        if (warehouse.Status != InventoryWarehouseStatus.Active)
            return Result.Fail(Errors.Conflict("The warehouse is inactive."));
        if (ctx.IsOwner) return Result.Ok();
        if (ctx.BranchId.HasValue && warehouse.BranchId.HasValue && ctx.BranchId != warehouse.BranchId)
            return Result.Fail(Errors.Forbidden());
        if (await store.WarehouseHasExplicitMembersAsync(ctx.OrgId, warehouse.WarehouseId, ct)
            && !await store.IsWarehouseMemberAsync(ctx.OrgId, warehouse.WarehouseId, ctx.MembershipId, ct))
            return Result.Fail(Errors.Forbidden());
        return Result.Ok();
    }

    public static async Task<Result<StockLocation>> RequireLocationAsync(IAdvancedInventoryStore store,
        IStockLocationStore locations, MembershipContext ctx, Guid locationId, bool requireActive,
        CancellationToken ct)
    {
        var location = await locations.GetAsync(locationId, ct);
        if (location is null || location.OrgId != ctx.OrgId)
            return Result<StockLocation>.Fail(Errors.NotFound("stock-location", locationId.ToString()));
        if (requireActive && !location.IsActive)
            return Result<StockLocation>.Fail(Errors.Validation("Location is deactivated."));
        var access = await RequireWarehouseAccessAsync(store, ctx, location.WarehouseId, ct);
        if (access.IsFailure) return Result<StockLocation>.Fail(access.Error);
        if (ctx.BranchId.HasValue && location.BranchId.HasValue && ctx.BranchId != location.BranchId)
            return Result<StockLocation>.Fail(Errors.Forbidden());
        return Result<StockLocation>.Ok(location);
    }

    public static async Task<Result<(decimal BaseQuantity, string EnteredUnit, Guid? ConversionId)>> ToBaseAsync(
        IInventoryUnitConversionStore conversions, InventoryItem item, decimal quantity, string? unit,
        DateOnly today, CancellationToken ct)
    {
        if (quantity <= 0 || quantity > 1_000_000)
            return Result<(decimal, string, Guid?)>.Fail(Errors.Validation("Quantity must be positive and within range."));
        var entered = UnitsOfMeasure.Normalize(unit);
        if (entered.Length == 0) entered = item.Unit;
        if (!UnitsOfMeasure.IsSupported(entered))
            return Result<(decimal, string, Guid?)>.Fail(Errors.Validation("Unknown unit of measure."));
        if (entered == item.Unit)
            return Result<(decimal, string, Guid?)>.Ok((quantity, entered, null));
        var forward = await conversions.FindApprovedAsync(item.OrgId, item.ItemId, entered, item.Unit, today, ct);
        if (forward is not null)
        {
            var value = quantity * forward.Factor;
            if (decimal.Round(value, 4) != value)
                return Result<(decimal, string, Guid?)>.Fail(Errors.Validation("Conversion produces more than four decimal places."));
            return Result<(decimal, string, Guid?)>.Ok((value, entered, forward.ConversionId));
        }
        var inverse = await conversions.FindApprovedAsync(item.OrgId, item.ItemId, item.Unit, entered, today, ct);
        if (inverse is null || inverse.Factor <= 0)
            return Result<(decimal, string, Guid?)>.Fail(Errors.Validation(
                $"No approved conversion from '{entered}' to base unit '{item.Unit}' exists."));
        var divided = quantity / inverse.Factor;
        if (decimal.Round(divided, 4) != divided)
            return Result<(decimal, string, Guid?)>.Fail(Errors.Validation("Conversion produces more than four decimal places."));
        return Result<(decimal, string, Guid?)>.Ok((divided, entered, inverse.ConversionId));
    }

    public static async Task<Result<InventoryItem>> RequireItemAsync(IInventoryItemStore items,
        MembershipContext ctx, Guid itemId, CancellationToken ct)
    {
        var item = await items.GetAsync(itemId, ct);
        return item is null || item.OrgId != ctx.OrgId
            ? Result<InventoryItem>.Fail(Errors.NotFound("inventory-item", itemId.ToString()))
            : Result<InventoryItem>.Ok(item);
    }

    public static async Task<Result> RequireWritableAsync(IOrganizationStore orgs, Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    public static string AppendNote(string? existing, string note, int max = 1000)
    {
        var combined = string.IsNullOrWhiteSpace(existing) ? note : $"{existing} | {note}";
        return combined.Length <= max ? combined : combined[..max];
    }

    public static Error? StorageCompatibilityError(InventoryItem item, MaterialInventoryProfile? profile,
        StorageLocationProfile? locationProfile, string? locationName)
    {
        if (locationProfile is null) return null;
        var name = locationName ?? "location";
        if (!string.IsNullOrWhiteSpace(locationProfile.AllowedCategoriesJson))
        {
            try
            {
                var allowed = System.Text.Json.JsonSerializer.Deserialize<List<string>>(locationProfile.AllowedCategoriesJson) ?? [];
                if (allowed.Count > 0 && !allowed.Any(a => string.Equals(a, item.Category, StringComparison.OrdinalIgnoreCase)))
                    return Errors.Validation($"Material category '{item.Category}' is not allowed at {name}.");
            }
            catch (System.Text.Json.JsonException) { }
        }
        if (profile is null) return null;
        if (profile.LightSensitive && !locationProfile.LightRestricted)
            return Errors.Validation($"Light-sensitive material cannot be stored at {name}: location is not light-restricted.");
        if (profile.MoistureProtected && !locationProfile.MoistureProtected)
            return Errors.Validation($"Moisture-protected material cannot be stored at {name}: location lacks moisture protection.");
        if (profile.TempMinC.HasValue && locationProfile.TempMaxC.HasValue && locationProfile.TempMaxC < profile.TempMinC)
            return Errors.Validation($"Material requires minimum {profile.TempMinC}C but {name} maximum is {locationProfile.TempMaxC}C.");
        if (profile.TempMaxC.HasValue && locationProfile.TempMinC.HasValue && locationProfile.TempMinC > profile.TempMaxC)
            return Errors.Validation($"Material requires maximum {profile.TempMaxC}C but {name} minimum is {locationProfile.TempMinC}C.");
        if (profile.HumidityMinPct.HasValue && locationProfile.HumidityMaxPct.HasValue && locationProfile.HumidityMaxPct < profile.HumidityMinPct)
            return Errors.Validation($"Material requires minimum humidity {profile.HumidityMinPct}% but {name} maximum is {locationProfile.HumidityMaxPct}%.");
        if (profile.HumidityMaxPct.HasValue && locationProfile.HumidityMinPct.HasValue && locationProfile.HumidityMinPct > profile.HumidityMaxPct)
            return Errors.Validation($"Material requires maximum humidity {profile.HumidityMaxPct}% but {name} minimum is {locationProfile.HumidityMinPct}%.");
        return null;
    }
}
