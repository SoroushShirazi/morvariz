// Module 10: batch lifecycle (open, split, repackage, merge), quantity/full-lot
// quarantine and expiry-aware batch views. All stock effects post to the existing
// StockMovements ledger; lot quantities remain derived.

using System.Data;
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

public sealed class BatchQuarantineService(
    IAdvancedInventoryStore store,
    IInventoryItemStore items,
    IStockLocationStore locations,
    IInventoryUnitConversionStore conversions,
    IInventoryLotStore lots,
    IStockMovementStore movements,
    IReservationStore reservations,
    IQualityHoldStore holds,
    IOrganizationStore orgs,
    NotificationService notifications,
    IAuditWriter audit,
    IOutboxWriter outbox,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<(IReadOnlyList<AdvancedLotView> Items, int Total)>> ListLotsAsync(MembershipContext ctx,
        Guid? itemId, string? status, string? query, string? expiryFilter, bool includeExpired,
        int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<(IReadOnlyList<AdvancedLotView>, int)>.Fail(Errors.Forbidden());
        if (!string.IsNullOrWhiteSpace(status) && !Enum.TryParse<InventoryLotStatus>(status, true, out _))
            return Result<(IReadOnlyList<AdvancedLotView>, int)>.Fail(Errors.Validation("Unknown lot status."));
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var p = page <= 0 ? 1 : page;
        var size = pageSize is < 1 or > 100 ? 25 : pageSize;
        var (rows, total) = await store.ListLotsAdvancedAsync(ctx.OrgId, itemId, status, query, expiryFilter,
            includeExpired, p, size, Today(clock), settings.ExpiryWarningDays, ct);
        var output = new List<AdvancedLotView>();
        foreach (var lot in rows) output.Add(await BuildLotViewAsync(ctx, lot, settings, ct));
        return Result<(IReadOnlyList<AdvancedLotView>, int)>.Ok((output, total));
    }

    public async Task<Result<AdvancedLotView>> GetLotAsync(MembershipContext ctx, Guid lotId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<AdvancedLotView>.Fail(Errors.Forbidden());
        var lot = await lots.GetAsync(lotId, ct);
        if (lot is null || lot.OrgId != ctx.OrgId) return Result<AdvancedLotView>.Fail(Errors.NotFound("lot", lotId.ToString()));
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        return Result<AdvancedLotView>.Ok(await BuildLotViewAsync(ctx, lot, settings, ct));
    }

    public async Task<AdvancedLotView> BuildLotViewAsync(MembershipContext ctx, InventoryLot lot,
        InventorySettings? settings, CancellationToken ct = default)
    {
        settings ??= await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var item = await items.GetAsync(lot.ItemId, ct);
        var today = Today(clock);
        var effectiveExpiry = EffectiveExpiry(lot);
        var isExpired = effectiveExpiry.HasValue && effectiveExpiry.Value < today;
        var expiringSoon = effectiveExpiry.HasValue && !isExpired && effectiveExpiry.Value <= today.AddDays(settings.ExpiryWarningDays);
        var expiryUnknown = (item?.RequiresExpiry ?? false) && !effectiveExpiry.HasValue;
        var activeHolds = await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.InventoryLot, lot.LotId, ct);
        var activeReservations = await reservations.ListActiveForLotAsync(ctx.OrgId, lot.LotId, 500, ct);
        var quantities = (await movements.LotQuantitiesAsync(ctx.OrgId, lot.ItemId, lot.LotId, ct)).Where(q => q.Quantity > 0).ToList();
        var locationRows = new List<LotLocationAvailabilityView>();
        decimal onHandTotal = 0m, reservedTotal = 0m, quarantinedTotal = 0m, availableTotal = 0m;
        foreach (var q in quantities)
        {
            var loc = await locations.GetAsync(q.LocationId, ct);
            if (loc is null || loc.OrgId != ctx.OrgId) continue;
            var locReserved = activeReservations.Where(r => r.LocationId == q.LocationId).Sum(r => r.RemainingQty);
            var locQuarantined = await store.QuarantinedQuantityAsync(ctx.OrgId, lot.ItemId, q.LocationId, lot.LotId, ct);
            var eligible = lot.Status == InventoryLotStatus.Accepted && !isExpired && !expiryUnknown && activeHolds.Count == 0;
            var available = eligible && !loc.IsQuarantine ? Math.Max(0m, q.Quantity - locReserved - locQuarantined) : 0m;
            onHandTotal += q.Quantity; reservedTotal += locReserved; quarantinedTotal += locQuarantined; availableTotal += available;
            locationRows.Add(new LotLocationAvailabilityView(loc.LocationId, loc.Name, loc.WarehouseId,
                q.Quantity, locReserved, locQuarantined, available, loc.IsQuarantine));
        }
        var genealogy = new List<GenealogyLinkView>();
        var asParent = await store.ListGenealogyAsync(ctx.OrgId, lot.LotId, null, ct);
        var asChild = await store.ListGenealogyAsync(ctx.OrgId, null, lot.LotId, ct);
        foreach (var g in asChild.Concat(asParent).GroupBy(g => g.GenealogyId).Select(g => g.First()))
            genealogy.Add(new GenealogyLinkView(g.GenealogyId, g.RelationType, g.ParentLotId, g.ChildLotId,
                g.Quantity, g.Unit, g.Note, g.CreatedAtUtc));
        string traceStatus;
        if (lot.ReceiptMovementId is null) traceStatus = "MissingSourceReference";
        else if (string.IsNullOrWhiteSpace(lot.ManufacturerLot) && string.IsNullOrWhiteSpace(lot.SupplierLot)) traceStatus = "PartiallyTraceable";
        else traceStatus = "Complete";
        return new AdvancedLotView(
            lot.LotId, lot.ItemId, item?.Sku ?? "?", item?.Name ?? "?", item?.Unit ?? "pc", lot.LotNumber,
            lot.SupplierLot, lot.ManufacturerLot, lot.SupplierId, lot.PurchaseOrderId, lot.VariantId,
            lot.ParentLotId, lot.SourceReceiptLineId, lot.Status.ToString(), lot.InspectionRequired,
            lot.ManufactureDate, lot.ExpiryDate, lot.UsableUntilDate, effectiveExpiry, isExpired, expiringSoon,
            expiryUnknown, lot.ReceivedAtUtc, lot.OpenedAtUtc, lot.OpenedByMembershipId, lot.PostOpeningExpiryDays,
            lot.OpenedPolicyNote, onHandTotal, reservedTotal, quarantinedTotal, availableTotal,
            activeHolds.Count > 0, traceStatus, locationRows, genealogy, lot.Notes, RowVersionCodec.ToToken(lot.RowVersion));
    }

    public async Task<Result<AdvancedLotView>> OpenBatchAsync(MembershipContext ctx, Guid lotId,
        OpenBatchInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.batch.manage")) return Result<AdvancedLotView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<AdvancedLotView>.Fail(writable.Error);
        var lot = await lots.GetAsync(lotId, ct);
        if (lot is null || lot.OrgId != ctx.OrgId) return Result<AdvancedLotView>.Fail(Errors.NotFound("lot", lotId.ToString()));
        if (lot.Status is InventoryLotStatus.Rejected or InventoryLotStatus.Recalled or InventoryLotStatus.Disposed or InventoryLotStatus.Depleted or InventoryLotStatus.AwaitingInspection)
            return Result<AdvancedLotView>.Fail(Errors.Conflict($"Lot {lot.LotNumber} is {lot.Status} and cannot be opened for use."));
        if (lot.OpenedAtUtc.HasValue) return Result<AdvancedLotView>.Fail(Errors.Conflict("Package was already opened for this lot."));
        var itemResult = await RequireItemAsync(items, ctx, lot.ItemId, ct);
        if (itemResult.IsFailure) return Result<AdvancedLotView>.Fail(itemResult.Error);
        var profile = await store.GetItemProfileAsync(ctx.OrgId, lot.ItemId, ct);
        var days = input.PostOpeningExpiryDays ?? profile?.OpenedShelfLifeDays;
        if (days is null or <= 0 or > 3650)
        {
            if (profile?.RequiresOpenedExpiry == true || input.PostOpeningExpiryDays.HasValue)
                return Result<AdvancedLotView>.Fail(Errors.Validation("Post-opening expiry days must be a configured positive policy."));
        }
        if (days.HasValue && (profile?.RequiresOpenedExpiry == true || input.PostOpeningExpiryDays.HasValue) && days is <= 0 or > 3650)
            return Result<AdvancedLotView>.Fail(Errors.Validation("Post-opening expiry days must be 1-3650."));
        var openedAt = input.OpenedAtUtc ?? clock.UtcNow;
        if (openedAt > clock.UtcNow.AddMinutes(5)) return Result<AdvancedLotView>.Fail(Errors.Validation("Opened time cannot be in the future."));
        if (openedAt < lot.ReceivedAtUtc) return Result<AdvancedLotView>.Fail(Errors.Validation("Opened time cannot be before receipt."));
        var usableUntil = days.HasValue ? DateOnly.FromDateTime(openedAt.UtcDateTime).AddDays(days.Value) : (DateOnly?)null;
        if (usableUntil.HasValue && lot.ExpiryDate.HasValue && usableUntil.Value > lot.ExpiryDate.Value)
            usableUntil = lot.ExpiryDate;
        if (usableUntil.HasValue && usableUntil.Value < Today(clock))
            return Result<AdvancedLotView>.Fail(Errors.Validation("The configured post-opening rule yields an already-expired usable date."));
        lot.OpenedAtUtc = openedAt; lot.OpenedByMembershipId = ctx.MembershipId;
        lot.PostOpeningExpiryDays = days; lot.UsableUntilDate = usableUntil;
        lot.OpenedPolicyNote = Blank(input.PolicyNote) ?? profile?.StorageSourceDocument ?? "Configured material policy";
        if (lot.OpenedPolicyNote is { Length: > 500 }) return Result<AdvancedLotView>.Fail(Errors.Validation("Policy note is limited to 500 characters."));
        await lots.UpdateAsync(lot, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<AdvancedLotView>.Fail(Errors.Conflict("Lot changed concurrently; refresh and retry.")); }
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.batch.opened", "inventory-lot", lotId,
            $"{lot.LotNumber};days={days};usableUntil={usableUntil:yyyy-MM-dd}", lot.OpenedPolicyNote, ct);
        await PublishEventAsync(outbox, ctx.OrgId, "inventory.batch.opened", null, "inventory-lot", lotId, lot.LotNumber, ct);
        await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.batch.manage",
            NotificationEvents.InventoryBatchOpened, "inventory-lot", lotId, null, ctx.MembershipId, $"{lotId:N}:opened", ct);
        return Result<AdvancedLotView>.Ok(await BuildLotViewAsync(ctx, lot, settings, ct));
    }

    public async Task<Result<AdvancedLotView>> SplitBatchAsync(MembershipContext ctx, Guid lotId,
        SplitBatchInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.batch.manage")) return Result<AdvancedLotView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<AdvancedLotView>.Fail(writable.Error);
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var opKey = Blank(input.OpKey);
        if (opKey is { Length: > 80 }) return Result<AdvancedLotView>.Fail(Errors.Validation("Operation key is limited to 80 characters."));
        var lineInputs = input.Lines ?? [];
        if (lineInputs.Count is < 1 or > 20) return Result<AdvancedLotView>.Fail(Errors.Validation("A split requires 1-20 lines."));
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var parent = await lots.GetAsync(lotId, ct);
            if (parent is null || parent.OrgId != ctx.OrgId) return Result<AdvancedLotView>.Fail(Errors.NotFound("lot", lotId.ToString()));
            if (parent.Status != InventoryLotStatus.Accepted) return Result<AdvancedLotView>.Fail(Errors.Conflict($"Lot {parent.LotNumber} is {parent.Status}; only Accepted lots can be split."));
            var itemResult = await RequireItemAsync(items, ctx, parent.ItemId, ct);
            if (itemResult.IsFailure) return Result<AdvancedLotView>.Fail(itemResult.Error);
            var item = itemResult.Value;
            if ((await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.InventoryLot, lotId, ct)).Count > 0)
                return Result<AdvancedLotView>.Fail(Errors.Conflict("Release the active quality hold before splitting the lot."));
            var opening = await store.ListQuarantinesAsync(ctx.OrgId, item.ItemId, lotId, "Open", 1, 20, ct);
            if (opening.Total > 0) return Result<AdvancedLotView>.Fail(Errors.Conflict("Resolve open quarantines before splitting the lot."));
            var expiry = EffectiveExpiry(parent);
            if (expiry.HasValue && expiry.Value < Today(clock)) return Result<AdvancedLotView>.Fail(Errors.Conflict("Expired lots cannot be split."));
            var profile = await store.GetItemProfileAsync(ctx.OrgId, item.ItemId, ct);
            var children = new List<AdvancedLotView>();
            foreach (var li in lineInputs)
            {
                var srcResult = await RequireLocationAsync(store, locations, ctx, li.SourceLocationId, true, ct);
                if (srcResult.IsFailure) return Result<AdvancedLotView>.Fail(srcResult.Error);
                var dstResult = await RequireLocationAsync(store, locations, ctx, li.DestinationLocationId, true, ct);
                if (dstResult.IsFailure) return Result<AdvancedLotView>.Fail(dstResult.Error);
                var src = srcResult.Value; var dst = dstResult.Value;
                if (src.LocationId == dst.LocationId) return Result<AdvancedLotView>.Fail(Errors.Validation("Split source and destination locations must differ."));
                var dstProfile = await store.GetLocationProfileAsync(ctx.OrgId, dst.LocationId, ct);
                var compat = StorageCompatibilityError(item, profile, dstProfile, dst.Name);
                if (compat is not null) return Result<AdvancedLotView>.Fail(compat);
                var conv = await ToBaseAsync(conversions, item, li.Quantity, li.Unit, Today(clock), ct);
                if (conv.IsFailure) return Result<AdvancedLotView>.Fail(conv.Error);
                var baseQty = conv.Value.BaseQuantity;
                var onHand = await movements.OnHandByLotAsync(ctx.OrgId, lotId, src.LocationId, ct);
                var reserved = await reservations.ReservedTotalForLotAsync(ctx.OrgId, item.ItemId, src.LocationId, lotId, ct);
                var quarantined = await store.QuarantinedQuantityAsync(ctx.OrgId, item.ItemId, src.LocationId, lotId, ct);
                if (baseQty > Math.Max(0m, onHand - reserved - quarantined))
                    return Result<AdvancedLotView>.Fail(Errors.Validation("Split quantity exceeds unreserved, unquarantined stock at the source location."));
                var lotNumber = Blank(li.NewLotNumber);
                if (lotNumber is null || lotNumber.Length > 50) return Result<AdvancedLotView>.Fail(Errors.Validation("Each split child requires a new lot number (1-50 characters)."));
                if (await lots.GetByNumberAsync(ctx.OrgId, item.ItemId, lotNumber, ct) is not null)
                    return Result<AdvancedLotView>.Fail(Errors.Conflict($"Lot number '{lotNumber}' already exists for this item."));
                var now = clock.UtcNow;
                var child = NewChildLot(parent, item, lotNumber, dst.LocationId, now, li.Note, profile);
                await lots.AddAsync(child, ct);
                var genealogyId = Guid.NewGuid();
                var outMovement = NewLotMovement(ctx, item, src.LocationId, StockMovementType.LotSplitOut, -baseQty,
                    parent, $"split:{genealogyId:N}:out", $"Split of {parent.LotNumber} to {lotNumber}", now);
                var inMovement = NewLotMovement(ctx, item, dst.LocationId, StockMovementType.LotSplitIn, baseQty,
                    child, $"split:{genealogyId:N}:in", $"Split from {parent.LotNumber}", now);
                await movements.AddAsync(outMovement, ct);
                await movements.AddAsync(inMovement, ct);
                await store.AddGenealogyAsync(new LotGenealogy
                {
                    GenealogyId = genealogyId, OrgId = ctx.OrgId, ParentLotId = parent.LotId, ChildLotId = child.LotId,
                    RelationType = "Split", Quantity = baseQty, Unit = item.Unit,
                    SourceMovementId = outMovement.MovementId, ChildMovementId = inMovement.MovementId,
                    Note = Blank(li.Note) ?? Blank(input.Note), CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
                }, ct);
                children.Add(await BuildLotViewAsync(ctx, child, settings, ct));
            }
            await uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.batch.split", "inventory-lot", lotId,
                $"{parent.LotNumber};children={children.Count}", null, ct);
            await PublishEventAsync(outbox, ctx.OrgId, "inventory.batch.split", null, "inventory-lot", lotId, parent.LotNumber, ct);
            return Result<AdvancedLotView>.Ok(children[0]);
        }
        catch (ConcurrencyConflictException)
        {
            /* transaction rolls back on dispose */
            return Result<AdvancedLotView>.Fail(Errors.Conflict("Batch changed concurrently; refresh and retry."));
        }
        finally { await tx.DisposeAsync(); }
    }

    public async Task<Result<AdvancedLotView>> RepackageBatchAsync(MembershipContext ctx, Guid lotId,
        RepackageBatchInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.batch.manage")) return Result<AdvancedLotView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<AdvancedLotView>.Fail(writable.Error);
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var newLotNumber = Blank(input.NewLotNumber);
        if (newLotNumber is null || newLotNumber.Length > 50)
            return Result<AdvancedLotView>.Fail(Errors.Validation("Repackaged child requires a new lot number (1-50 characters)."));
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var parent = await lots.GetAsync(lotId, ct);
            if (parent is null || parent.OrgId != ctx.OrgId) return Result<AdvancedLotView>.Fail(Errors.NotFound("lot", lotId.ToString()));
            if (parent.Status != InventoryLotStatus.Accepted) return Result<AdvancedLotView>.Fail(Errors.Conflict($"Lot {parent.LotNumber} is {parent.Status}; only Accepted lots can be repackaged."));
            var itemResult = await RequireItemAsync(items, ctx, parent.ItemId, ct);
            if (itemResult.IsFailure) return Result<AdvancedLotView>.Fail(itemResult.Error);
            var item = itemResult.Value;
            if ((await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.InventoryLot, lotId, ct)).Count > 0)
                return Result<AdvancedLotView>.Fail(Errors.Conflict("Release the active quality hold before repackaging."));
            if ((await store.ListQuarantinesAsync(ctx.OrgId, item.ItemId, lotId, "Open", 1, 20, ct)).Total > 0)
                return Result<AdvancedLotView>.Fail(Errors.Conflict("Resolve open quarantines before repackaging."));
            var expiry = EffectiveExpiry(parent);
            if (expiry.HasValue && expiry.Value < Today(clock)) return Result<AdvancedLotView>.Fail(Errors.Conflict("Expired lots cannot be repackaged."));
            var dstResult = await RequireLocationAsync(store, locations, ctx, input.DestinationLocationId, true, ct);
            if (dstResult.IsFailure) return Result<AdvancedLotView>.Fail(dstResult.Error);
            var dst = dstResult.Value;
            var profile = await store.GetItemProfileAsync(ctx.OrgId, item.ItemId, ct);
            var compat = StorageCompatibilityError(item, profile, await store.GetLocationProfileAsync(ctx.OrgId, dst.LocationId, ct), dst.Name);
            if (compat is not null) return Result<AdvancedLotView>.Fail(compat);
            if (input.ChildVariantId.HasValue)
            {
                var v = await store.GetVariantAsync(input.ChildVariantId.Value, ct);
                if (v is null || v.OrgId != ctx.OrgId || v.ItemId != item.ItemId || !v.IsActive)
                    return Result<AdvancedLotView>.Fail(Errors.Validation("Child variant is not active for this material."));
            }
            var conv = await ToBaseAsync(conversions, item, input.Quantity, input.Unit, Today(clock), ct);
            if (conv.IsFailure) return Result<AdvancedLotView>.Fail(conv.Error);
            var baseQty = conv.Value.BaseQuantity;
            Guid sourceLocationId;
            if (input.SourceLocationId.HasValue)
            {
                var srcResult = await RequireLocationAsync(store, locations, ctx, input.SourceLocationId.Value, true, ct);
                if (srcResult.IsFailure) return Result<AdvancedLotView>.Fail(srcResult.Error);
                sourceLocationId = srcResult.Value.LocationId;
            }
            else
            {
                var positions = (await movements.LotQuantitiesAsync(ctx.OrgId, item.ItemId, lotId, ct)).Where(q => q.Quantity > 0)
                    .OrderByDescending(q => q.Quantity).ToList();
                if (positions.Count == 0) return Result<AdvancedLotView>.Fail(Errors.Conflict("Lot has no physical stock to repackage."));
                sourceLocationId = positions[0].LocationId;
            }
            var onHand = await movements.OnHandByLotAsync(ctx.OrgId, lotId, sourceLocationId, ct);
            var reserved = await reservations.ReservedTotalForLotAsync(ctx.OrgId, item.ItemId, sourceLocationId, lotId, ct);
            var quarantined = await store.QuarantinedQuantityAsync(ctx.OrgId, item.ItemId, sourceLocationId, lotId, ct);
            if (baseQty > Math.Max(0m, onHand - reserved - quarantined))
                return Result<AdvancedLotView>.Fail(Errors.Validation("Repackage quantity exceeds unreserved, unquarantined stock at the source location."));
            if (await lots.GetByNumberAsync(ctx.OrgId, item.ItemId, newLotNumber, ct) is not null)
                return Result<AdvancedLotView>.Fail(Errors.Conflict($"Lot number '{newLotNumber}' already exists for this item."));
            var now = clock.UtcNow;
            var child = NewChildLot(parent, item, newLotNumber, dst.LocationId, now,
                string.Join("; ", new[] { Blank(input.PackageNote), Blank(input.Note) }.Where(x => x is not null)), profile);
            child.VariantId = input.ChildVariantId ?? parent.VariantId;
            await lots.AddAsync(child, ct);
            var genealogyId = Guid.NewGuid();
            var outMovement = NewLotMovement(ctx, item, sourceLocationId, StockMovementType.LotSplitOut, -baseQty,
                parent, $"repackage:{genealogyId:N}:out", $"Repackaged from {parent.LotNumber}", now);
            var inMovement = NewLotMovement(ctx, item, dst.LocationId, StockMovementType.LotSplitIn, baseQty,
                child, $"repackage:{genealogyId:N}:in", $"Repackaged as {newLotNumber}", now);
            await movements.AddAsync(outMovement, ct);
            await movements.AddAsync(inMovement, ct);
            await store.AddGenealogyAsync(new LotGenealogy
            {
                GenealogyId = genealogyId, OrgId = ctx.OrgId, ParentLotId = parent.LotId, ChildLotId = child.LotId,
                RelationType = "Repackage", Quantity = baseQty, Unit = item.Unit,
                SourceMovementId = outMovement.MovementId, ChildMovementId = inMovement.MovementId,
                Note = Blank(input.Note) ?? Blank(input.PackageNote), CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
            }, ct);
            await uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.batch.repackaged", "inventory-lot", lotId,
                $"{parent.LotNumber}->{newLotNumber};qty={baseQty:0.####} {item.Unit}", null, ct);
            await PublishEventAsync(outbox, ctx.OrgId, "inventory.batch.repackaged", null, "inventory-lot", child.LotId, newLotNumber, ct);
            return Result<AdvancedLotView>.Ok(await BuildLotViewAsync(ctx, child, settings, ct));
        }
        catch (ConcurrencyConflictException)
        {
            /* transaction rolls back on dispose */
            return Result<AdvancedLotView>.Fail(Errors.Conflict("Batch changed concurrently; refresh and retry."));
        }
        finally { await tx.DisposeAsync(); }
    }

    public async Task<Result<AdvancedLotView>> MergeBatchesAsync(MembershipContext ctx, MergeBatchInput input,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.batch.manage")) return Result<AdvancedLotView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<AdvancedLotView>.Fail(writable.Error);
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var sourceIds = (input.SourceLotIds ?? []).Distinct().ToList();
        if (sourceIds.Count < 2) return Result<AdvancedLotView>.Fail(Errors.Validation("Merge requires at least two source lots."));
        var newLotNumber = Blank(input.NewLotNumber);
        if (newLotNumber is null || newLotNumber.Length > 50)
            return Result<AdvancedLotView>.Fail(Errors.Validation("Merged lot requires a new lot number (1-50 characters)."));
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var sources = new List<InventoryLot>();
            foreach (var id in sourceIds)
            {
                var l = await lots.GetAsync(id, ct);
                if (l is null || l.OrgId != ctx.OrgId) return Result<AdvancedLotView>.Fail(Errors.NotFound("lot", id.ToString()));
                sources.Add(l);
            }
            var first = sources[0];
            var itemResult = await RequireItemAsync(items, ctx, first.ItemId, ct);
            if (itemResult.IsFailure) return Result<AdvancedLotView>.Fail(itemResult.Error);
            var item = itemResult.Value;
            if (sources.Any(s => s.ItemId != first.ItemId)) return Result<AdvancedLotView>.Fail(Errors.Validation("All merged lots must belong to the same material."));
            if (sources.Any(s => s.Status != InventoryLotStatus.Accepted)) return Result<AdvancedLotView>.Fail(Errors.Conflict("Only Accepted lots can be merged."));
            if (sources.Select(s => s.VariantId).Distinct().Count() > 1)
                return Result<AdvancedLotView>.Fail(Errors.Validation("Lots with different variants cannot be merged."));
            if (sources.Select(s => EffectiveExpiry(s)).Distinct().Count() > 1)
                return Result<AdvancedLotView>.Fail(Errors.Validation("Lots with different expiry/usable-until dates cannot be merged."));
            if (sources.Select(s => s.ManufacturerLot ?? string.Empty).Distinct().Count() > 1)
                return Result<AdvancedLotView>.Fail(Errors.Validation("Lots with different manufacturer lot numbers cannot be merged."));
            var expiry = EffectiveExpiry(first);
            if (expiry.HasValue && expiry.Value < Today(clock)) return Result<AdvancedLotView>.Fail(Errors.Conflict("Expired lots cannot be merged."));
            var dstResult = await RequireLocationAsync(store, locations, ctx, input.DestinationLocationId, true, ct);
            if (dstResult.IsFailure) return Result<AdvancedLotView>.Fail(dstResult.Error);
            var dst = dstResult.Value;
            var profile = await store.GetItemProfileAsync(ctx.OrgId, item.ItemId, ct);
            var compat = StorageCompatibilityError(item, profile, await store.GetLocationProfileAsync(ctx.OrgId, dst.LocationId, ct), dst.Name);
            if (compat is not null) return Result<AdvancedLotView>.Fail(compat);
            var conv = await ToBaseAsync(conversions, item, input.Quantity, input.Unit, Today(clock), ct);
            if (conv.IsFailure) return Result<AdvancedLotView>.Fail(conv.Error);
            var need = conv.Value.BaseQuantity;
            var availablePerSource = new List<(InventoryLot Lot, Guid LocationId, decimal Available)>();
            foreach (var s in sources)
            {
                if ((await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.InventoryLot, s.LotId, ct)).Count > 0)
                    return Result<AdvancedLotView>.Fail(Errors.Conflict($"Lot {s.LotNumber} has an active quality hold."));
                if ((await store.ListQuarantinesAsync(ctx.OrgId, item.ItemId, s.LotId, "Open", 1, 20, ct)).Total > 0)
                    return Result<AdvancedLotView>.Fail(Errors.Conflict($"Lot {s.LotNumber} has open quarantine records."));
                var positions = (await movements.LotQuantitiesAsync(ctx.OrgId, item.ItemId, s.LotId, ct))
                    .Where(q => q.Quantity > 0).OrderByDescending(q => q.Quantity).ToList();
                foreach (var p in positions)
                {
                    var reserved = await reservations.ReservedTotalForLotAsync(ctx.OrgId, item.ItemId, p.LocationId, s.LotId, ct);
                    var quarantined = await store.QuarantinedQuantityAsync(ctx.OrgId, item.ItemId, p.LocationId, s.LotId, ct);
                    var avail = Math.Max(0m, p.Quantity - reserved - quarantined);
                    if (avail > 0) { availablePerSource.Add((s, p.LocationId, avail)); break; }
                }
            }
            if (availablePerSource.Sum(a => a.Available) < need)
                return Result<AdvancedLotView>.Fail(Errors.Validation("Merge quantity exceeds available eligible stock across the source lots."));
            if (await lots.GetByNumberAsync(ctx.OrgId, item.ItemId, newLotNumber, ct) is not null)
                return Result<AdvancedLotView>.Fail(Errors.Conflict($"Lot number '{newLotNumber}' already exists for this item."));
            var now = clock.UtcNow;
            var child = NewChildLot(first, item, newLotNumber, dst.LocationId, now, Blank(input.Note), profile);
            child.ManufactureDate = sources.Select(s => s.ManufactureDate).FirstOrDefault(d => d.HasValue);
            child.ManufacturerLot = first.ManufacturerLot; child.SupplierLot = first.SupplierLot;
            child.ExpiryDate = first.ExpiryDate; child.UsableUntilDate = first.UsableUntilDate;
            child.OpenedAtUtc = first.OpenedAtUtc; child.OpenedByMembershipId = first.OpenedByMembershipId;
            child.PostOpeningExpiryDays = first.PostOpeningExpiryDays; child.OpenedPolicyNote = first.OpenedPolicyNote;
            await lots.AddAsync(child, ct);
            var remaining = need;
            var genealogies = 0;
            foreach (var src in availablePerSource)
            {
                if (remaining <= 0) break;
                var take = Math.Min(remaining, src.Available);
                if (take <= 0) continue;
                var geneId = Guid.NewGuid();
                var outM = NewLotMovement(ctx, item, src.LocationId, StockMovementType.LotSplitOut, -take,
                    src.Lot, $"merge:{geneId:N}:out", $"Merged into {newLotNumber}", now);
                await movements.AddAsync(outM, ct);
                await store.AddGenealogyAsync(new LotGenealogy
                {
                    GenealogyId = geneId, OrgId = ctx.OrgId, ParentLotId = src.Lot.LotId, ChildLotId = child.LotId,
                    RelationType = "Merge", Quantity = take, Unit = item.Unit, SourceMovementId = outM.MovementId,
                    Note = Blank(input.Note), CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
                }, ct);
                remaining -= take; genealogies++;
            }
            var inM = NewLotMovement(ctx, item, dst.LocationId, StockMovementType.LotSplitIn, need,
                child, $"merge:{Guid.NewGuid():N}:in", $"Merged from {sources.Count} lots", now);
            await movements.AddAsync(inM, ct);
            await uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.batch.merged", "inventory-lot", child.LotId,
                $"{newLotNumber};sources={genealogies};qty={need:0.####} {item.Unit}", null, ct);
            await PublishEventAsync(outbox, ctx.OrgId, "inventory.batch.merged", null, "inventory-lot", child.LotId, newLotNumber, ct);
            return Result<AdvancedLotView>.Ok(await BuildLotViewAsync(ctx, child, settings, ct));
        }
        catch (ConcurrencyConflictException)
        {
            /* transaction rolls back on dispose */
            return Result<AdvancedLotView>.Fail(Errors.Conflict("Batch changed concurrently; refresh and retry."));
        }
        finally { await tx.DisposeAsync(); }
    }

    private static InventoryLot NewChildLot(InventoryLot parent, InventoryItem item, string lotNumber,
        Guid destinationLocationId, DateTimeOffset now, string? note, MaterialInventoryProfile? profile)
    {
        var child = new InventoryLot
        {
            LotId = Guid.NewGuid(), OrgId = parent.OrgId, ItemId = parent.ItemId, LotNumber = lotNumber,
            SupplierLot = parent.SupplierLot, ManufacturerLot = parent.ManufacturerLot, SupplierId = parent.SupplierId,
            PurchaseOrderId = parent.PurchaseOrderId, VariantId = parent.VariantId, ParentLotId = parent.LotId,
            Status = parent.Status, InspectionRequired = parent.InspectionRequired,
            ManufactureDate = parent.ManufactureDate, ExpiryDate = parent.ExpiryDate,
            UsableUntilDate = parent.UsableUntilDate, OpenedAtUtc = parent.OpenedAtUtc,
            OpenedByMembershipId = parent.OpenedByMembershipId, PostOpeningExpiryDays = parent.PostOpeningExpiryDays,
            OpenedPolicyNote = parent.OpenedPolicyNote, ReceivedAtUtc = parent.ReceivedAtUtc,
            InitialLocationId = destinationLocationId, ReceiptMovementId = parent.ReceiptMovementId,
            Notes = note is null ? null : (note.Length > 1000 ? note[..1000] : note),
            CreatedByMembershipId = parent.CreatedByMembershipId, CreatedAtUtc = now
        };
        return child;
    }

    private static StockMovement NewLotMovement(MembershipContext ctx, InventoryItem item, Guid locationId,
        StockMovementType type, decimal quantity, InventoryLot lot, string opKey, string reason, DateTimeOffset now) =>
        new()
        {
            MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = item.ItemId, LocationId = locationId,
            Type = type, Quantity = quantity, Unit = item.Unit, Lot = lot.LotNumber, LotId = lot.LotId,
            ExpiryDate = lot.ExpiryDate, Reason = reason, Reference = $"LOT:{lot.LotNumber}",
            OpKey = opKey, ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
        };

    // ---- quarantine ----
    public async Task<Result<(IReadOnlyList<QuarantineView> Items, int Total)>> ListQuarantinesAsync(
        MembershipContext ctx, Guid? itemId, Guid? lotId, string? status, int page, int pageSize,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<(IReadOnlyList<QuarantineView>, int)>.Fail(Errors.Forbidden());
        if (!string.IsNullOrWhiteSpace(status) && !Enum.TryParse<QuarantineStatus>(status, true, out _))
            return Result<(IReadOnlyList<QuarantineView>, int)>.Fail(Errors.Validation("Unknown quarantine status."));
        var p = page <= 0 ? 1 : page;
        var size = pageSize is < 1 or > 100 ? 25 : pageSize;
        var result = await store.ListQuarantinesAsync(ctx.OrgId, itemId, lotId, status, p, size, ct);
        var output = new List<QuarantineView>();
        foreach (var q in result.Items) output.Add(await ToQuarantineViewAsync(ctx, q, ct));
        return Result<(IReadOnlyList<QuarantineView>, int)>.Ok((output, result.Total));
    }

    public async Task<Result<QuarantineView>> GetQuarantineAsync(MembershipContext ctx, Guid quarantineId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<QuarantineView>.Fail(Errors.Forbidden());
        var q = await store.GetQuarantineAsync(quarantineId, ct);
        if (q is null || q.OrgId != ctx.OrgId) return Result<QuarantineView>.Fail(Errors.NotFound("stock-quarantine", quarantineId.ToString()));
        return Result<QuarantineView>.Ok(await ToQuarantineViewAsync(ctx, q, ct));
    }

    public async Task<Result<QuarantineView>> CreateQuarantineAsync(MembershipContext ctx, CreateQuarantineInput input,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.quarantine.manage")) return Result<QuarantineView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QuarantineView>.Fail(writable.Error);
        var reason = (input.Reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000) return Result<QuarantineView>.Fail(Errors.Validation("A quarantine reason of 3-1000 characters is required."));
        var category = Blank(input.ReasonCategory) ?? "Other";
        if (category.Length > 40) return Result<QuarantineView>.Fail(Errors.Validation("Reason category is limited to 40 characters."));
        var sourceType = Blank(input.SourceEventType) ?? "Manual";
        if (sourceType.Length > 40) return Result<QuarantineView>.Fail(Errors.Validation("Source event type is limited to 40 characters."));
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var itemResult = await RequireItemAsync(items, ctx, input.ItemId, ct);
            if (itemResult.IsFailure) return Result<QuarantineView>.Fail(itemResult.Error);
            var item = itemResult.Value;
            var locResult = await RequireLocationAsync(store, locations, ctx, input.LocationId, true, ct);
            if (locResult.IsFailure) return Result<QuarantineView>.Fail(locResult.Error);
            var location = locResult.Value;
            InventoryLot? lot = null;
            if (input.LotId.HasValue)
            {
                lot = await lots.GetAsync(input.LotId.Value, ct);
                if (lot is null || lot.OrgId != ctx.OrgId || lot.ItemId != item.ItemId)
                    return Result<QuarantineView>.Fail(Errors.NotFound("lot", input.LotId.Value.ToString()));
            }
            if (item.TrackingMode == InventoryTrackingMode.Lot && lot is null)
                return Result<QuarantineView>.Fail(Errors.Validation("A lot is required for a lot-tracked item."));
            var conv = await ToBaseAsync(conversions, item, input.Quantity, input.Unit, Today(clock), ct);
            if (conv.IsFailure) return Result<QuarantineView>.Fail(conv.Error);
            var baseQty = conv.Value.BaseQuantity;
            var onHandAtLoc = lot is null
                ? await movements.OnHandAsync(ctx.OrgId, item.ItemId, location.LocationId, ct)
                : await movements.OnHandByLotAsync(ctx.OrgId, lot.LotId, location.LocationId, ct);
            var alreadyQuarantined = await store.QuarantinedQuantityAsync(ctx.OrgId, item.ItemId, location.LocationId, lot?.LotId, ct);
            if (baseQty > Math.Max(0m, onHandAtLoc - alreadyQuarantined))
                return Result<QuarantineView>.Fail(Errors.Validation("Quarantine quantity exceeds unquarantined physical stock at this location."));
            var wholeLot = input.WholeLot ?? false;
            if (wholeLot)
            {
                if (lot is null) return Result<QuarantineView>.Fail(Errors.Validation("Whole-lot quarantine requires a lot."));
                var totalLot = await movements.OnHandByLotAsync(ctx.OrgId, lot.LotId, null, ct);
                if (Math.Abs(onHandAtLoc - totalLot) > 0.0001m || Math.Abs(baseQty - totalLot) > 0.0001m)
                    return Result<QuarantineView>.Fail(Errors.Validation("Whole-lot quarantine requires the entire lot quantity to be at this location."));
            }
            var now = clock.UtcNow;
            var q = new StockQuarantine
            {
                QuarantineId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = item.ItemId, LotId = lot?.LotId,
                LocationId = location.LocationId, Quantity = input.Quantity, BaseQuantity = baseQty,
                Unit = item.Unit, ReasonCategory = category, Reason = reason, SourceEventType = sourceType,
                SourceReference = Blank(input.SourceReference), Status = QuarantineStatus.Open,
                CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
            };
            await store.AddQuarantineAsync(q, ct);
            await movements.AddAsync(new StockMovement
            {
                MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = item.ItemId, LocationId = location.LocationId,
                Type = StockMovementType.Quarantine, Quantity = baseQty, Unit = item.Unit,
                Lot = lot?.LotNumber, LotId = lot?.LotId, Reference = $"QRN:{q.QuarantineId:N}",
                Reason = reason, ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
            }, ct);
            if (wholeLot && lot is not null)
            {
                lot.Status = InventoryLotStatus.Quarantined;
                lot.Notes = AppendNote(lot.Notes, $"Quarantined: {reason}");
                await lots.UpdateAsync(lot, ct);
            }
            await uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.quarantine.created", "stock-quarantine", q.QuarantineId,
                $"{item.Sku};{lot?.LotNumber ?? "no-lot"};qty={baseQty:0.####} {item.Unit};{location.Name}", reason, ct);
            await PublishEventAsync(outbox, ctx.OrgId, "inventory.batch.quarantined", null, "stock-quarantine", q.QuarantineId,
                $"{item.Sku};{lot?.LotNumber}", ct);
            await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.quarantine.manage",
                NotificationEvents.InventoryBatchQuarantined, "stock-quarantine", q.QuarantineId, null,
                ctx.MembershipId, q.QuarantineId.ToString("N"), ct);
            return Result<QuarantineView>.Ok(await ToQuarantineViewAsync(ctx, q, ct));
        }
        catch (ConcurrencyConflictException)
        {
            /* transaction rolls back on dispose */
            return Result<QuarantineView>.Fail(Errors.Conflict("Stock changed concurrently; refresh and retry."));
        }
        finally { await tx.DisposeAsync(); }
    }

    public async Task<Result<QuarantineView>> DecideQuarantineAsync(MembershipContext ctx, Guid quarantineId,
        QuarantineDecisionInput input, CancellationToken ct = default)
    {
        var decision = (input.Decision ?? string.Empty).Trim().ToLowerInvariant();
        var release = decision == "release";
        if (release && !ctx.Has("inventory.quarantine.release")) return Result<QuarantineView>.Fail(Errors.Forbidden());
        if (!release && !ctx.Has("inventory.quarantine.manage")) return Result<QuarantineView>.Fail(Errors.Forbidden());
        if (decision is not ("release" or "reject" or "dispose"))
            return Result<QuarantineView>.Fail(Errors.Validation("Decision must be Release, Reject or Dispose."));
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QuarantineView>.Fail(writable.Error);
        var q = await store.GetQuarantineAsync(quarantineId, ct);
        if (q is null || q.OrgId != ctx.OrgId) return Result<QuarantineView>.Fail(Errors.NotFound("stock-quarantine", quarantineId.ToString()));
        if (input.ExpectedRowVersion is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, q.RowVersion))
            return Result<QuarantineView>.Fail(Errors.Conflict("Quarantine changed concurrently; refresh and retry."));
        if (q.Status != QuarantineStatus.Open) return Result<QuarantineView>.Fail(Errors.Conflict($"Quarantine is already {q.Status}."));
        var note = Blank(input.Note);
        if (!release && (note is null || note.Length < 3))
            return Result<QuarantineView>.Fail(Errors.Validation("Rejecting or disposing quarantine requires a note (min 3 characters)."));
        if (note is { Length: > 1000 }) return Result<QuarantineView>.Fail(Errors.Validation("Decision note is limited to 1000 characters."));
        var itemResult = await RequireItemAsync(items, ctx, q.ItemId, ct);
        if (itemResult.IsFailure) return Result<QuarantineView>.Fail(itemResult.Error);
        var item = itemResult.Value;
        InventoryLot? lot = q.LotId.HasValue ? await lots.GetAsync(q.LotId.Value, ct) : null;
        if (release && lot is not null)
        {
            var expiry = EffectiveExpiry(lot);
            if (expiry.HasValue && expiry.Value < Today(clock))
                return Result<QuarantineView>.Fail(Errors.Conflict("Expired stock cannot be released to available inventory."));
            if (lot.Status == InventoryLotStatus.Recalled)
                return Result<QuarantineView>.Fail(Errors.Conflict("Recalled lots cannot be released from quarantine."));
        }
        q.Status = release ? QuarantineStatus.Released : decision == "reject" ? QuarantineStatus.Rejected : QuarantineStatus.Disposed;
        q.ReviewedByMembershipId = ctx.MembershipId; q.ReviewedAtUtc = clock.UtcNow; q.DecisionNote = note;
        await store.UpdateQuarantineAsync(q, ct);
        await movements.AddAsync(new StockMovement
        {
            MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = q.ItemId, LocationId = q.LocationId,
            Type = StockMovementType.QuarantineRelease, Quantity = q.BaseQuantity, Unit = q.Unit,
            Lot = lot?.LotNumber, LotId = q.LotId, Reference = $"QRN-DECISION:{q.QuarantineId:N}",
            Reason = $"{q.Status}: {note}", ActorMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        }, ct);
        if (lot is not null && lot.Status == InventoryLotStatus.Quarantined)
        {
            var others = (await store.ListQuarantinesAsync(ctx.OrgId, q.ItemId, lot.LotId, "Open", 1, 100, ct)).Items
                .Where(x => x.QuarantineId != q.QuarantineId).ToList();
            var activeHold = (await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.InventoryLot, lot.LotId, ct)).Count > 0;
            if (others.Count == 0 && !activeHold)
            {
                if (release) lot.Status = InventoryLotStatus.Accepted;
                else if (decision == "reject") lot.Status = InventoryLotStatus.Rejected;
                else lot.Status = InventoryLotStatus.Rejected;
                lot.Notes = AppendNote(lot.Notes, $"Quarantine {q.Status}: {note ?? "released"}");
                await lots.UpdateAsync(lot, ct);
            }
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<QuarantineView>.Fail(Errors.Conflict("Quarantine changed concurrently; refresh and retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.quarantine.decided", "stock-quarantine", q.QuarantineId,
            $"{item.Sku};{q.Status};qty={q.BaseQuantity:0.####} {q.Unit}", note, ct);
        await PublishEventAsync(outbox, ctx.OrgId, release ? "inventory.batch.released" : "inventory.batch.quarantined",
            null, "stock-quarantine", q.QuarantineId, $"{item.Sku};{q.Status}", ct);
        await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.quarantine.manage",
            release ? NotificationEvents.InventoryBatchReleased : NotificationEvents.InventoryBatchQuarantined,
            "stock-quarantine", q.QuarantineId, null, ctx.MembershipId, $"{q.QuarantineId:N}:{q.Status}", ct);
        return Result<QuarantineView>.Ok(await ToQuarantineViewAsync(ctx, q, ct));
    }

    private async Task<QuarantineView> ToQuarantineViewAsync(MembershipContext ctx, StockQuarantine q, CancellationToken ct)
    {
        var item = await items.GetAsync(q.ItemId, ct);
        var lot = q.LotId.HasValue ? await lots.GetAsync(q.LotId.Value, ct) : null;
        var loc = await locations.GetAsync(q.LocationId, ct);
        return new QuarantineView(q.QuarantineId, q.ItemId, item?.Sku ?? "?", item?.Name ?? "?", q.LotId,
            lot?.LotNumber, q.LocationId, loc?.Name ?? "?", q.Quantity, q.BaseQuantity, q.Unit,
            q.ReasonCategory, q.Reason, q.SourceEventType, q.SourceReference, q.Status.ToString(),
            q.QualityHoldId, q.CreatedAtUtc, await store.GetMemberNameAsync(ctx.OrgId, q.CreatedByMembershipId, ct),
            q.ReviewedAtUtc, q.ReviewedByMembershipId.HasValue ? await store.GetMemberNameAsync(ctx.OrgId, q.ReviewedByMembershipId.Value, ct) : null,
            q.DecisionNote, RowVersionCodec.ToToken(q.RowVersion));
    }
}
