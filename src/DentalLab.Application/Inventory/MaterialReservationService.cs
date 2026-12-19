// Module 10: inventory availability evaluation and batch-aware material reservations
// (FEFO/FIFO/specific batch). Allocation creates existing Reservation rows and
// Reserve ledger markers so production execution and issue workflows share the
// same reservation authority. No stock is consumed by reservation creation.

using System.Data;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;
using static DentalLab.Application.Inventory.AdvancedInventorySupport;

namespace DentalLab.Application.Inventory;

public interface IInventoryAvailabilityProvider
{
    Task<Result<AvailabilityEvaluationView>> EvaluateAsync(Guid orgId, Guid itemId, decimal quantity, string? unit,
        string? policy, Guid? warehouseId, Guid? specificLotId, string? specificReason, CancellationToken ct = default);
}

public sealed class MaterialReservationService(
    IAdvancedInventoryStore store,
    IInventoryItemStore items,
    IStockLocationStore locations,
    IInventoryUnitConversionStore conversions,
    IInventoryLotStore lots,
    IStockMovementStore movements,
    IReservationStore reservations,
    IQualityHoldStore holds,
    ICaseStore cases,
    IProductionTaskStore tasks,
    IOrganizationStore orgs,
    NotificationService notifications,
    IAuditWriter audit,
    IOutboxWriter outbox,
    IUnitOfWork uow,
    IClock clock) : IInventoryAvailabilityProvider
{
    public async Task<Result<AvailabilityEvaluationView>> EvaluateAvailabilityAsync(MembershipContext ctx,
        AvailabilityEvaluateInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<AvailabilityEvaluationView>.Fail(Errors.Forbidden());
        return await EvaluateCoreAsync(ctx, ctx.OrgId, input.ItemId, input.Quantity, input.Unit, input.Policy,
            input.WarehouseId, input.SpecificLotId, input.SpecificReason, ct);
    }

    public Task<Result<AvailabilityEvaluationView>> EvaluateAsync(Guid orgId, Guid itemId, decimal quantity,
        string? unit, string? policy, Guid? warehouseId, Guid? specificLotId, string? specificReason,
        CancellationToken ct = default) =>
        EvaluateCoreAsync(null, orgId, itemId, quantity, unit, policy, warehouseId, specificLotId, specificReason, ct);

    private async Task<Result<AvailabilityEvaluationView>> EvaluateCoreAsync(MembershipContext? accessCtx, Guid orgId, Guid itemId,
        decimal quantity, string? unit, string? policyText, Guid? warehouseId, Guid? specificLotId,
        string? specificReason, CancellationToken ct)
    {
        var item = await items.GetAsync(itemId, ct);
        if (item is null || item.OrgId != orgId) return Result<AvailabilityEvaluationView>.Fail(Errors.NotFound("inventory-item", itemId.ToString()));
        var settings = await store.GetSettingsAsync(orgId, ct);
        var today = Today(clock);
        var profile = await store.GetItemProfileAsync(orgId, itemId, ct);
        var conv = await ToBaseAsync(conversions, item, quantity, unit, today, ct);
        if (conv.IsFailure) return Result<AvailabilityEvaluationView>.Fail(conv.Error);
        var required = conv.Value.BaseQuantity;
        var policy = ParsePolicy(policyText) ?? profile?.ReservationPolicy ?? settings?.DefaultSelectionPolicy ?? StockSelectionPolicy.Fefo;
        if (policy == StockSelectionPolicy.SpecificBatch && !specificLotId.HasValue)
            return Result<AvailabilityEvaluationView>.Fail(Errors.Validation("SpecificBatch selection requires a specificLotId."));
        if (specificLotId.HasValue)
        {
            var specific = await lots.GetAsync(specificLotId.Value, ct);
            if (specific is null || specific.OrgId != orgId || specific.ItemId != itemId)
                return Result<AvailabilityEvaluationView>.Fail(Errors.NotFound("lot", specificLotId.Value.ToString()));
            if (policy != StockSelectionPolicy.SpecificBatch) policy = StockSelectionPolicy.SpecificBatch;
        }
        if (warehouseId.HasValue)
        {
            if (accessCtx is not null)
            {
                var whAccess = await RequireWarehouseAccessAsync(store, accessCtx, warehouseId, ct);
                if (whAccess.IsFailure) return Result<AvailabilityEvaluationView>.Fail(whAccess.Error);
            }
            var wh = await store.GetWarehouseAsync(warehouseId.Value, ct);
            if (wh is null || wh.OrgId != orgId) return Result<AvailabilityEvaluationView>.Fail(Errors.NotFound("inventory-warehouse", warehouseId.Value.ToString()));
            if (wh.Status != InventoryWarehouseStatus.Active) return Result<AvailabilityEvaluationView>.Fail(Errors.Conflict("Warehouse is inactive."));
        }
        var warningDays = settings?.ExpiryWarningDays ?? 30;
        var bufferDays = settings?.ExpirySafetyBufferDays ?? 0;
        var safetyDate = today.AddDays(Math.Max(0, bufferDays));
        var classification = profile?.Classification ?? InventoryClassification.StockItem;
        var tracked = item.TrackingMode == InventoryTrackingMode.Lot || (settings?.RequireBatchTracking ?? false) || item.RequiresExpiry;
        var excluded = new List<ExcludedBatchView>();
        var candidates = new List<CandidateInternal>();
        var notes = new List<string>
        {
            $"Selection policy: {policy}. Availability = eligible on-hand − active reservations − open quarantines; expired, recalled, rejected, quarantined, hold-blocked or storage-incompatible stock is excluded.",
            bufferDays > 0 ? $"Expiry safety buffer: {bufferDays} day(s); batches expiring before {safetyDate:yyyy-MM-dd} are excluded from automatic allocation." : "No expiry safety buffer configured (0 days).",
            "Reservations commit available stock; they are not consumption. Consumption occurs only through material issue and consumption workflows."
        };
        if (!item.IsActive || item.ItemStatus != InventoryItemStatus.Active)
            return Result<AvailabilityEvaluationView>.Ok(new AvailabilityEvaluationView(itemId, item.Sku, item.Name, item.Unit,
                required, 0m, 0m, 0m, 0m, required, policy.ToString(), false, [], [], notes, clock.UtcNow));
        if (classification is InventoryClassification.NonStockConsumable or InventoryClassification.Service
            or InventoryClassification.Virtual or InventoryClassification.Discontinued)
        {
            notes.Add($"Material classification is {classification}; it is not stocked in physical inventory.");
            return Result<AvailabilityEvaluationView>.Ok(new AvailabilityEvaluationView(itemId, item.Sku, item.Name, item.Unit,
                required, 0m, 0m, 0m, 0m, required, policy.ToString(), false, [], [], notes, clock.UtcNow));
        }
        var locationRows = await locations.ListAsync(orgId, true, ct);
        var locProfiles = (await store.ListLocationProfilesAsync(orgId, ct)).ToDictionary(p => p.LocationId);
        var warehouseRows = (await store.ListWarehousesAsync(orgId, ct)).ToDictionary(w => w.WarehouseId);
        var accessibleLocations = new List<StockLocation>();
        var warehouseMemberDenied = new Dictionary<Guid, bool>();
        foreach (var loc in locationRows.OrderBy(l => l.Name))
        {
            if (warehouseId.HasValue && loc.WarehouseId.HasValue && loc.WarehouseId != warehouseId) continue;
            if (loc.WarehouseId.HasValue && warehouseRows.TryGetValue(loc.WarehouseId.Value, out var wh))
            {
                if (wh.Status != InventoryWarehouseStatus.Active) continue;
                if (accessCtx is not null && !accessCtx.IsOwner)
                {
                    if (wh.BranchId is { } bid && accessCtx.BranchId.HasValue && bid != accessCtx.BranchId) continue;
                    if (!warehouseMemberDenied.TryGetValue(wh.WarehouseId, out var denied))
                    {
                        denied = await store.WarehouseHasExplicitMembersAsync(orgId, wh.WarehouseId, ct)
                            && !await store.IsWarehouseMemberAsync(orgId, wh.WarehouseId, accessCtx.MembershipId, ct);
                        warehouseMemberDenied[wh.WarehouseId] = denied;
                    }
                    if (denied) continue;
                }
            }
            accessibleLocations.Add(loc);
        }
        decimal onHandTotal = 0m, reservedTotal = 0m, quarantinedTotal = 0m;
        if (!tracked)
        {
            foreach (var loc in accessibleLocations)
            {
                var locCompatible = StorageCompatibilityError(item, profile, locProfiles.GetValueOrDefault(loc.LocationId), loc.Name);
                var onHand = await movements.OnHandAsync(orgId, itemId, loc.LocationId, ct);
                var reserved = await reservations.ReservedTotalAsync(orgId, itemId, loc.LocationId, ct);
                var quarantined = await store.QuarantinedQuantityAsync(orgId, itemId, loc.LocationId, null, ct);
                onHandTotal += onHand; reservedTotal += reserved; quarantinedTotal += quarantined;
                if (onHand <= 0) continue;
                var reason = loc.IsQuarantine ? "Quarantine location"
                    : locCompatible?.Message ?? (policy == StockSelectionPolicy.SpecificBatch && !specificLotId.HasValue ? "Not a specific batch item" : null);
                if (reason is not null) { excluded.Add(new ExcludedBatchView(null, null, loc.LocationId, loc.Name, reason)); continue; }
                var available = Math.Max(0m, onHand - reserved - quarantined);
                if (available <= 0) { excluded.Add(new ExcludedBatchView(null, null, loc.LocationId, loc.Name, "Fully reserved or quarantined")); continue; }
                candidates.Add(new CandidateInternal(null, null, loc.LocationId, loc.Name, loc.WarehouseId, onHand,
                    reserved, quarantined, available, null, DateTimeOffset.MaxValue, ""));
            }
        }
        else
        {
            var lotRows = await lots.ListByItemAsync(orgId, itemId, 500, ct);
            foreach (var lot in lotRows)
            {
                var effectiveExpiry = EffectiveExpiry(lot);
                var lotPositions = (await movements.LotQuantitiesAsync(orgId, itemId, lot.LotId, ct)).Where(q => q.Quantity > 0).ToList();
                if (lotPositions.Count == 0) continue;
                var activeHolds = await holds.ListActiveForScopeAsync(orgId, HoldScopeKind.InventoryLot, lot.LotId, ct);
                foreach (var pos in lotPositions)
                {
                    var loc = accessibleLocations.FirstOrDefault(l => l.LocationId == pos.LocationId);
                    if (loc is null) continue;
                    var reserved = await reservations.ReservedTotalForLotAsync(orgId, itemId, loc.LocationId, lot.LotId, ct);
                    var quarantined = await store.QuarantinedQuantityAsync(orgId, itemId, loc.LocationId, lot.LotId, ct);
                    onHandTotal += pos.Quantity; reservedTotal += reserved; quarantinedTotal += quarantined;
                    string? reason = null;
                    if (specificLotId.HasValue && lot.LotId != specificLotId.Value) reason = "Not the requested specific batch";
                    else if (loc.IsQuarantine) reason = "Quarantine location";
                    else if (lot.Status != InventoryLotStatus.Accepted) reason = $"Lot status {lot.Status}";
                    else if (effectiveExpiry.HasValue && effectiveExpiry.Value < today) reason = $"Expired on {effectiveExpiry:yyyy-MM-dd}";
                    else if (item.RequiresExpiry && !effectiveExpiry.HasValue) reason = "Expiry date unknown for expiry-required material";
                    else if (effectiveExpiry.HasValue && effectiveExpiry.Value < safetyDate) reason = $"Within expiry safety buffer (expires {effectiveExpiry:yyyy-MM-dd})";
                    else if (activeHolds.Count > 0) reason = "Active quality hold";
                    else
                    {
                        var compat = StorageCompatibilityError(item, profile, locProfiles.GetValueOrDefault(loc.LocationId), loc.Name);
                        if (compat is not null) reason = compat.Message;
                    }
                    var available = Math.Max(0m, pos.Quantity - reserved - quarantined);
                    if (reason is null && available <= 0) reason = "Fully reserved or quarantined";
                    if (reason is not null)
                    {
                        excluded.Add(new ExcludedBatchView(lot.LotId, lot.LotNumber, loc.LocationId, loc.Name, reason));
                        continue;
                    }
                    candidates.Add(new CandidateInternal(lot.LotId, lot.LotNumber, loc.LocationId, loc.Name, loc.WarehouseId,
                        pos.Quantity, reserved, quarantined, available, effectiveExpiry, lot.ReceivedAtUtc, ""));
                }
            }
        }
        // Deterministic ordering by policy.
        if (policy == StockSelectionPolicy.Fefo)
            candidates = candidates.OrderBy(c => c.Expiry ?? DateOnly.MaxValue).ThenBy(c => c.ReceivedAtUtc)
                .ThenBy(c => c.LocationName, StringComparer.Ordinal).ToList();
        else if (policy == StockSelectionPolicy.Fifo)
            candidates = candidates.OrderBy(c => c.ReceivedAtUtc).ThenBy(c => c.Expiry ?? DateOnly.MaxValue)
                .ThenBy(c => c.LocationName, StringComparer.Ordinal).ToList();
        else
            candidates = candidates.OrderBy(c => c.Expiry ?? DateOnly.MaxValue)
                .ThenBy(c => c.LocationName, StringComparer.Ordinal).ToList();
        var remaining = required;
        var eligibleViews = new List<BatchSelectionCandidateView>();
        decimal previewAllocated = 0m;
        foreach (var c in candidates.Take(200))
        {
            var allocatable = c.Available;
            var allocated = Math.Min(remaining, allocatable);
            int? daysToExpiry = c.Expiry.HasValue ? c.Expiry.Value.DayNumber - today.DayNumber : null;
            var reason = policy switch
            {
                StockSelectionPolicy.Fefo => $"FEFO: expires {c.Expiry:yyyy-MM-dd} ({(daysToExpiry.HasValue ? daysToExpiry + "d" : "no expiry")}), received {c.ReceivedAtUtc:yyyy-MM-dd}",
                StockSelectionPolicy.Fifo => $"FIFO: received {c.ReceivedAtUtc:yyyy-MM-dd}, expires {c.Expiry?.ToString("yyyy-MM-dd") ?? "n/a"}",
                _ => $"Specific batch selected{(string.IsNullOrWhiteSpace(specificReason) ? "" : $": {specificReason!.Trim()}")}"
            };
            eligibleViews.Add(new BatchSelectionCandidateView(c.LotId ?? Guid.Empty, c.LotNumber, c.LocationId, c.LocationName,
                c.WarehouseId, c.OnHand, c.Reserved, c.Quarantined, c.Available, allocatable, allocated,
                allocated > 0 ? reason : null, c.Expiry, c.Expiry));
            if (allocated > 0) { remaining -= allocated; previewAllocated += allocated; }
        }
        var shortage = Math.Max(0m, required - previewAllocated);
        return Result<AvailabilityEvaluationView>.Ok(new AvailabilityEvaluationView(itemId, item.Sku, item.Name, item.Unit,
            required, onHandTotal, reservedTotal, quarantinedTotal, Math.Max(0m, previewAllocated), shortage,
            policy.ToString(), shortage <= 0, eligibleViews, excluded.Take(200).ToList(), notes, clock.UtcNow));
    }

    private sealed record CandidateInternal(Guid? LotId, string? LotNumber, Guid LocationId, string LocationName,
        Guid? WarehouseId, decimal OnHand, decimal Reserved, decimal Quarantined, decimal Available,
        DateOnly? Expiry, DateTimeOffset ReceivedAtUtc, string Note);

    private static StockSelectionPolicy? ParsePolicy(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        return Enum.TryParse<StockSelectionPolicy>(text.Trim(), true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed : null;
    }

    // ---- reservation requests ----
    public async Task<Result<(IReadOnlyList<MaterialReservationView> Items, int Total)>> ListRequestsAsync(
        MembershipContext ctx, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<(IReadOnlyList<MaterialReservationView>, int)>.Fail(Errors.Forbidden());
        if (!string.IsNullOrWhiteSpace(status) && !Enum.TryParse<ReservationRequestStatus>(status, true, out _))
            return Result<(IReadOnlyList<MaterialReservationView>, int)>.Fail(Errors.Validation("Unknown reservation status."));
        var p = page <= 0 ? 1 : page;
        var size = pageSize is < 1 or > 100 ? 25 : pageSize;
        var result = await store.ListReservationRequestsAsync(ctx.OrgId, status, p, size, ct);
        var output = new List<MaterialReservationView>();
        foreach (var r in result.Items) output.Add(await ToReservationViewAsync(ctx, r, ct));
        return Result<(IReadOnlyList<MaterialReservationView>, int)>.Ok((output, result.Total));
    }

    public async Task<Result<MaterialReservationView>> GetRequestAsync(MembershipContext ctx, Guid requestId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<MaterialReservationView>.Fail(Errors.Forbidden());
        var r = await store.GetReservationRequestAsync(requestId, ct);
        if (r is null || r.OrgId != ctx.OrgId) return Result<MaterialReservationView>.Fail(Errors.NotFound("material-reservation", requestId.ToString()));
        return Result<MaterialReservationView>.Ok(await ToReservationViewAsync(ctx, r, ct));
    }

    public async Task<Result<MaterialReservationView>> CreateRequestAsync(MembershipContext ctx,
        CreateReservationRequestInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.reserve")) return Result<MaterialReservationView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<MaterialReservationView>.Fail(writable.Error);
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        if (!settings.AdvancedInventoryEnabled) return Result<MaterialReservationView>.Fail(Errors.Conflict("Advanced inventory is disabled for this organization."));
        var itemResult = await RequireItemAsync(items, ctx, input.ItemId, ct);
        if (itemResult.IsFailure) return Result<MaterialReservationView>.Fail(itemResult.Error);
        var item = itemResult.Value;
        var conv = await ToBaseAsync(conversions, item, input.Quantity, input.Unit, Today(clock), ct);
        if (conv.IsFailure) return Result<MaterialReservationView>.Fail(conv.Error);
        if (input.RequiredAtUtc.HasValue && input.RequiredAtUtc.Value < clock.UtcNow.AddMinutes(-1))
            return Result<MaterialReservationView>.Fail(Errors.Validation("Required date cannot be in the past."));
        var refError = await ValidateCaseTaskAsync(ctx, input.CaseId, input.TaskId, ct);
        if (refError is not null) return Result<MaterialReservationView>.Fail(refError);
        if (input.WarehouseId.HasValue)
        {
            var access = await RequireWarehouseAccessAsync(store, ctx, input.WarehouseId, ct);
            if (access.IsFailure) return Result<MaterialReservationView>.Fail(access.Error);
        }
        var policy = ParsePolicy(input.Policy) ?? settings.DefaultSelectionPolicy;
        if (policy == StockSelectionPolicy.SpecificBatch && !input.SpecificLotId.HasValue)
            return Result<MaterialReservationView>.Fail(Errors.Validation("SpecificBatch policy requires specificLotId."));
        var note = Blank(input.Note);
        if (note is { Length: > 1000 }) return Result<MaterialReservationView>.Fail(Errors.Validation("Reservation note is limited to 1000 characters."));
        var opKey = Blank(input.OpKey);
        if (opKey is { Length: > 80 }) return Result<MaterialReservationView>.Fail(Errors.Validation("Operation key is limited to 80 characters."));
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            if (opKey is not null)
            {
                var replay = await store.FindReservationRequestByOpKeyAsync(ctx.OrgId, opKey, ct);
                if (replay is not null) return Result<MaterialReservationView>.Ok(await ToReservationViewAsync(ctx, replay, ct));
            }
            var reference = Blank(input.Reference);
            if (reference is { Length: > 60 }) return Result<MaterialReservationView>.Fail(Errors.Validation("Reservation reference is limited to 60 characters."));
            if (reference is not null && await store.ReservationReferenceExistsAsync(ctx.OrgId, reference, ct))
                return Result<MaterialReservationView>.Fail(Errors.Conflict($"Reservation reference '{reference}' already exists."));
            reference ??= $"RES-{clock.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
            var eval = await EvaluateCoreAsync(ctx, ctx.OrgId, input.ItemId, input.Quantity, input.Unit, policy.ToString(),
                input.WarehouseId, input.SpecificLotId, input.SpecificReason, ct);
            if (eval.IsFailure) return Result<MaterialReservationView>.Fail(eval.Error);
            var now = clock.UtcNow;
            var header = new MaterialReservationRequest
            {
                ReservationRequestId = Guid.NewGuid(), OrgId = ctx.OrgId, Reference = reference, ItemId = input.ItemId,
                RequiredQuantity = input.Quantity, Unit = item.Unit, BaseQuantity = conv.Value.BaseQuantity,
                AllocatedQuantity = 0m, ShortageQuantity = conv.Value.BaseQuantity, CaseId = input.CaseId,
                TaskId = input.TaskId, WarehouseId = input.WarehouseId, RequiredAtUtc = input.RequiredAtUtc,
                SelectionPolicy = policy, Status = ReservationRequestStatus.PendingAllocation, Note = note,
                OpKey = opKey, RequestedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
            };
            await store.AddReservationRequestAsync(header, ct);
            var allocationsCreated = 0;
            var allocated = 0m;
            var allocIndex = 0;
            if (settings.AllowPartialReservations || eval.Value.Shortage <= 0)
            {
                foreach (var c in eval.Value.Eligible.Where(c => (c.Allocated ?? 0m) > 0m))
                {
                    await AddAllocationAsync(ctx, item, header, c, c.Allocated!.Value, c.SelectionReason ?? policy.ToString(), allocIndex, now, ct);
                    allocated += c.Allocated!.Value;
                    allocIndex++;
                    allocationsCreated++;
                }
            }
            else if (note is not null)
            {
                header.Note = AppendNote(note, "Partial reservations disabled; no allocation was created while shortage exists.", 1000);
            }
            var allocations = await store.ListReservationAllocationsAsync(ctx.OrgId, header.ReservationRequestId, ct);
            header.AllocatedQuantity = allocated;
            header.ShortageQuantity = Math.Max(0m, header.BaseQuantity - header.AllocatedQuantity);
            header.Status = header.AllocatedQuantity >= header.BaseQuantity - 0.0001m
                ? ReservationRequestStatus.Allocated
                : header.AllocatedQuantity > 0m ? ReservationRequestStatus.PartiallyAllocated : ReservationRequestStatus.PendingAllocation;
            await store.UpdateReservationRequestAsync(header, ct);
            await uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.reservation.created", "material-reservation",
                header.ReservationRequestId, $"{item.Sku};req={header.BaseQuantity:0.####};alloc={header.AllocatedQuantity:0.####};shortage={header.ShortageQuantity:0.####};{policy}",
                header.Note, ct);
            await PublishEventAsync(outbox, ctx.OrgId, "inventory.reservation.created", header.CaseId, "material-reservation",
                header.ReservationRequestId, $"{item.Sku};{header.Status}", ct);
            await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.reserve",
                NotificationEvents.InventoryReservationCreated, "material-reservation", header.ReservationRequestId,
                header.CaseId, ctx.MembershipId, header.ReservationRequestId.ToString("N"), ct);
            if (header.ShortageQuantity > 0)
                await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.reserve",
                    NotificationEvents.InventoryShortageDetected, "material-reservation", header.ReservationRequestId,
                    header.CaseId, ctx.MembershipId, $"{header.ReservationRequestId:N}:shortage", ct);
            return Result<MaterialReservationView>.Ok(await ToReservationViewAsync(ctx, header, ct));
        }
        catch (ConcurrencyConflictException ex)
        {
            /* transaction rolls back on dispose */
            return Result<MaterialReservationView>.Fail(Errors.Conflict(ex.Message.Contains("Stock changed concurrently", StringComparison.Ordinal)
                ? "Stock changed concurrently while reserving; refresh and retry."
                : $"Reservation conflict: {ex.Message}"));
        }
        finally { await tx.DisposeAsync(); }
    }

    public async Task<Result<MaterialReservationView>> AllocateAsync(MembershipContext ctx, Guid requestId,
        ReservationAllocateInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.reserve")) return Result<MaterialReservationView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<MaterialReservationView>.Fail(writable.Error);
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var header = await store.GetReservationRequestAsync(requestId, ct);
            if (header is null || header.OrgId != ctx.OrgId) return Result<MaterialReservationView>.Fail(Errors.NotFound("material-reservation", requestId.ToString()));
            if (header.Status is ReservationRequestStatus.Released or ReservationRequestStatus.Cancelled
                or ReservationRequestStatus.Consumed or ReservationRequestStatus.Expired)
                return Result<MaterialReservationView>.Fail(Errors.Conflict($"Reservation is {header.Status} and cannot be allocated."));
            if (header.AllocatedQuantity >= header.BaseQuantity - 0.0001m)
                return Result<MaterialReservationView>.Fail(Errors.Conflict("Reservation is already fully allocated."));
            var itemResult = await RequireItemAsync(items, ctx, header.ItemId, ct);
            if (itemResult.IsFailure) return Result<MaterialReservationView>.Fail(itemResult.Error);
            var item = itemResult.Value;
            var remaining = header.BaseQuantity - header.AllocatedQuantity;
            var policy = ParsePolicy(input.Policy) ?? header.SelectionPolicy;
            if (policy == StockSelectionPolicy.SpecificBatch && !input.SpecificLotId.HasValue)
                return Result<MaterialReservationView>.Fail(Errors.Validation("SpecificBatch allocation requires specificLotId."));
            var eval = await EvaluateCoreAsync(ctx, ctx.OrgId, header.ItemId, remaining, item.Unit, policy.ToString(),
                header.WarehouseId, input.SpecificLotId, input.SpecificReason, ct);
            if (eval.IsFailure) return Result<MaterialReservationView>.Fail(eval.Error);
            var existing = await store.ListReservationAllocationsAsync(ctx.OrgId, requestId, ct);
            if (!settings.AllowPartialReservations && eval.Value.Shortage > 0)
                return Result<MaterialReservationView>.Fail(Errors.Conflict("Insufficient eligible stock and partial reservations are disabled."));
            var now = clock.UtcNow;
            var index = existing.Count;
            var added = 0m;
            foreach (var c in eval.Value.Eligible.Where(c => (c.Allocated ?? 0m) > 0m))
            {
                await AddAllocationAsync(ctx, item, header, c, c.Allocated!.Value,
                    c.SelectionReason ?? policy.ToString(), index, now, ct);
                added += c.Allocated!.Value;
                index++;
            }
            header.AllocatedQuantity = existing.Sum(a => a.Quantity) + added;
            header.ShortageQuantity = Math.Max(0m, header.BaseQuantity - header.AllocatedQuantity);
            header.SelectionPolicy = policy;
            header.Status = header.AllocatedQuantity >= header.BaseQuantity - 0.0001m
                ? ReservationRequestStatus.Allocated
                : header.AllocatedQuantity > 0m ? ReservationRequestStatus.PartiallyAllocated : ReservationRequestStatus.PendingAllocation;
            await store.UpdateReservationRequestAsync(header, ct);
            await uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.reservation.allocated", "material-reservation",
                requestId, $"{item.Sku};alloc={header.AllocatedQuantity:0.####};shortage={header.ShortageQuantity:0.####};{policy}", null, ct);
            await PublishEventAsync(outbox, ctx.OrgId, "inventory.reservation.allocated", header.CaseId, "material-reservation",
                requestId, $"{item.Sku};{header.Status}", ct);
            if (header.ShortageQuantity > 0)
                await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.reserve",
                    NotificationEvents.InventoryShortageDetected, "material-reservation", requestId, header.CaseId,
                    ctx.MembershipId, $"{requestId:N}:shortage:{header.AllocatedQuantity:0.####}", ct);
            return Result<MaterialReservationView>.Ok(await ToReservationViewAsync(ctx, header, ct));
        }
        catch (ConcurrencyConflictException)
        {
            /* transaction rolls back on dispose */
            return Result<MaterialReservationView>.Fail(Errors.Conflict("Stock changed concurrently while allocating; refresh and retry."));
        }
        finally { await tx.DisposeAsync(); }
    }

    private async Task AddAllocationAsync(MembershipContext ctx, InventoryItem item, MaterialReservationRequest header,
        BatchSelectionCandidateView candidate, decimal quantity, string reason, int index, DateTimeOffset now, CancellationToken ct)
    {
        var reservation = new Reservation
        {
            ReservationId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = item.ItemId, LocationId = candidate.LocationId,
            Quantity = quantity, RemainingQty = quantity, CaseId = header.CaseId, TaskId = header.TaskId,
            LotId = candidate.LotId == Guid.Empty ? null : candidate.LotId, Lot = candidate.LotNumber,
            Status = ReservationStatus.Active, OpKey = $"req:{header.ReservationRequestId:N}:{index}",
            Note = header.Note, ExpiryDate = candidate.ExpiryDate, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
        };
        await reservations.AddAsync(reservation, ct);
        await movements.AddAsync(new StockMovement
        {
            MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = item.ItemId, LocationId = candidate.LocationId,
            Type = StockMovementType.Reserve, Quantity = quantity, Unit = item.Unit, CaseId = header.CaseId,
            TaskId = header.TaskId, ReservationId = reservation.ReservationId, Lot = candidate.LotNumber,
            LotId = reservation.LotId, ExpiryDate = candidate.ExpiryDate, Reference = header.Reference,
            Reason = $"Reservation {header.Reference}", OpKey = $"req-res:{header.ReservationRequestId:N}:{index}",
            ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
        }, ct);
        await store.AddReservationAllocationAsync(new MaterialReservationAllocation
        {
            AllocationId = Guid.NewGuid(), OrgId = ctx.OrgId, ReservationRequestId = header.ReservationRequestId,
            ReservationId = reservation.ReservationId, LotId = reservation.LotId, LotNumber = candidate.LotNumber,
            LocationId = candidate.LocationId, Quantity = quantity, Unit = item.Unit,
            AppliedPolicy = ParsePolicy(header.SelectionPolicy.ToString()) ?? header.SelectionPolicy,
            SelectionReason = reason.Length > 500 ? reason[..500] : reason, CreatedAtUtc = now
        }, ct);
    }

    public async Task<Result<MaterialReservationView>> ConfirmAsync(MembershipContext ctx, Guid requestId,
        ReservationDecisionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.reserve")) return Result<MaterialReservationView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<MaterialReservationView>.Fail(writable.Error);
        var header = await store.GetReservationRequestAsync(requestId, ct);
        if (header is null || header.OrgId != ctx.OrgId) return Result<MaterialReservationView>.Fail(Errors.NotFound("material-reservation", requestId.ToString()));
        if (input.ExpectedRowVersion is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, header.RowVersion))
            return Result<MaterialReservationView>.Fail(Errors.Conflict("Reservation changed concurrently; refresh and retry."));
        if (header.Status is not (ReservationRequestStatus.Allocated or ReservationRequestStatus.PartiallyAllocated))
            return Result<MaterialReservationView>.Fail(Errors.Conflict($"Only allocated reservations can be confirmed (current {header.Status})."));
        if (header.AllocatedQuantity <= 0) return Result<MaterialReservationView>.Fail(Errors.Conflict("Reservation has no allocated stock to confirm."));
        header.Status = ReservationRequestStatus.Confirmed;
        header.Note = input.Reason is not null ? AppendNote(header.Note, input.Reason, 1000) : header.Note;
        await store.UpdateReservationRequestAsync(header, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<MaterialReservationView>.Fail(Errors.Conflict("Reservation changed concurrently; refresh and retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.reservation.confirmed", "material-reservation",
            requestId, $"{header.Reference};alloc={header.AllocatedQuantity:0.####}", input.Reason, ct);
        return Result<MaterialReservationView>.Ok(await ToReservationViewAsync(ctx, header, ct));
    }

    public Task<Result<MaterialReservationView>> ReleaseAsync(MembershipContext ctx, Guid requestId,
        ReservationDecisionInput input, CancellationToken ct = default) =>
        ReleaseOrCancelAsync(ctx, requestId, input, false, ct);

    public Task<Result<MaterialReservationView>> CancelAsync(MembershipContext ctx, Guid requestId,
        ReservationDecisionInput input, CancellationToken ct = default) =>
        ReleaseOrCancelAsync(ctx, requestId, input, true, ct);

    private async Task<Result<MaterialReservationView>> ReleaseOrCancelAsync(MembershipContext ctx, Guid requestId,
        ReservationDecisionInput input, bool cancel, CancellationToken ct)
    {
        if (!ctx.Has("inventory.reserve")) return Result<MaterialReservationView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<MaterialReservationView>.Fail(writable.Error);
        var reason = (input.Reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000) return Result<MaterialReservationView>.Fail(Errors.Validation("A reason of 3-1000 characters is required."));
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var header = await store.GetReservationRequestAsync(requestId, ct);
            if (header is null || header.OrgId != ctx.OrgId) return Result<MaterialReservationView>.Fail(Errors.NotFound("material-reservation", requestId.ToString()));
            if (input.ExpectedRowVersion is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, header.RowVersion))
                return Result<MaterialReservationView>.Fail(Errors.Conflict("Reservation changed concurrently; refresh and retry."));
            if (header.Status is ReservationRequestStatus.Released or ReservationRequestStatus.Cancelled
                or ReservationRequestStatus.Consumed or ReservationRequestStatus.Expired)
                return Result<MaterialReservationView>.Fail(Errors.Conflict($"Reservation is already {header.Status}."));
            var item = await items.GetAsync(header.ItemId, ct);
            if (item is null || item.OrgId != ctx.OrgId) return Result<MaterialReservationView>.Fail(Errors.NotFound("inventory-item", header.ItemId.ToString()));
            var allocations = await store.ListReservationAllocationsAsync(ctx.OrgId, requestId, ct);
            var now = clock.UtcNow;
            foreach (var a in allocations)
            {
                var res = await reservations.GetAsync(a.ReservationId, ct);
                if (res is null || res.OrgId != ctx.OrgId) continue;
                if (res.Status != ReservationStatus.Active) continue;
                var released = res.RemainingQty;
                res.RemainingQty = 0m; res.Status = ReservationStatus.Released; res.ReleaseReason = reason; res.ClosedAtUtc = now;
                await reservations.UpdateAsync(res, ct);
                if (released > 0)
                {
                    await movements.AddAsync(new StockMovement
                    {
                        MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = item.ItemId, LocationId = a.LocationId,
                        Type = StockMovementType.Release, Quantity = released, Unit = item.Unit, CaseId = header.CaseId,
                        TaskId = header.TaskId, ReservationId = res.ReservationId, Lot = a.LotNumber, LotId = a.LotId,
                        Reference = header.Reference, Reason = reason, OpKey = $"req-release:{a.AllocationId:N}",
                        ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
                    }, ct);
                }
            }
            header.Status = cancel ? ReservationRequestStatus.Cancelled : ReservationRequestStatus.Released;
            header.ClosedAtUtc = now;
            header.Note = AppendNote(header.Note, reason, 1000);
            await store.UpdateReservationRequestAsync(header, ct);
            await uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, cancel ? "inventory.reservation.cancelled" : "inventory.reservation.released",
                "material-reservation", requestId, $"{item.Sku};released={header.AllocatedQuantity:0.####}", reason, ct);
            await PublishEventAsync(outbox, ctx.OrgId, "inventory.reservation.released", header.CaseId, "material-reservation",
                requestId, $"{item.Sku};{header.Status}", ct);
            await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.reserve",
                NotificationEvents.InventoryReservationReleased, "material-reservation", requestId, header.CaseId,
                ctx.MembershipId, $"{requestId:N}:{header.Status}", ct);
            return Result<MaterialReservationView>.Ok(await ToReservationViewAsync(ctx, header, ct));
        }
        catch (ConcurrencyConflictException)
        {
            /* transaction rolls back on dispose */
            return Result<MaterialReservationView>.Fail(Errors.Conflict("Reservation changed concurrently; refresh and retry."));
        }
        finally { await tx.DisposeAsync(); }
    }

    private async Task<Error?> ValidateCaseTaskAsync(MembershipContext ctx, Guid? caseId, Guid? taskId, CancellationToken ct)
    {
        if (caseId.HasValue)
        {
            var kase = await cases.GetAsync(caseId.Value, ct);
            if (kase is null || kase.OrgId != ctx.OrgId) return Errors.NotFound("case", caseId.Value.ToString());
            if (kase.Status is not (CaseStatus.Accepted or CaseStatus.Completed))
                return Errors.Conflict("Reservations require an accepted or completed case.");
        }
        if (taskId.HasValue)
        {
            var task = await tasks.GetAsync(taskId.Value, ct);
            if (task is null || task.OrgId != ctx.OrgId) return Errors.NotFound("production-task", taskId.Value.ToString());
            if (caseId.HasValue && task.CaseId != caseId.Value) return Errors.Validation("Task does not belong to the given case.");
            if (task.Status is ProductionTaskStatus.Completed or ProductionTaskStatus.Cancelled)
                return Errors.Conflict("Reservations require an open production task.");
        }
        return null;
    }

    private static int AllocationIndex(string? opKey)
    {
        if (string.IsNullOrWhiteSpace(opKey)) return int.MaxValue;
        var separator = opKey.LastIndexOf(':');
        if (separator < 0 || separator == opKey.Length - 1) return int.MaxValue;
        return int.TryParse(opKey[(separator + 1)..], out var index) && index >= 0 ? index : int.MaxValue;
    }

    private async Task<MaterialReservationView> ToReservationViewAsync(MembershipContext ctx,
        MaterialReservationRequest header, CancellationToken ct)
    {
        var item = await items.GetAsync(header.ItemId, ct);
        var caseRow = header.CaseId.HasValue ? await cases.GetAsync(header.CaseId.Value, ct) : null;
        var locs = (await locations.ListAsync(ctx.OrgId, null, ct)).ToDictionary(l => l.LocationId);
        var rawAllocations = await store.ListReservationAllocationsAsync(ctx.OrgId, header.ReservationRequestId, ct);
        // Allocations are written in policy order (FEFO/FIFO/specific) under one timestamp.
        // Re-read them in the persisted allocation-sequence order encoded in the reservation
        // op-key so API/UI explanations stay deterministic across SQL query plans.
        var allocationRows = new List<(MaterialReservationAllocation A, Reservation? R, int Index)>();
        foreach (var a in rawAllocations)
        {
            var res = await reservations.GetAsync(a.ReservationId, ct);
            allocationRows.Add((a, res, AllocationIndex(res?.OpKey)));
        }
        var allocations = allocationRows
            .OrderBy(x => x.Index).ThenBy(x => x.A.CreatedAtUtc).ThenBy(x => x.A.AllocationId)
            .Select(x => (x.A, x.R)).ToList();
        var allocViews = new List<ReservationAllocationView>();
        var allTerminalNoRemaining = allocations.Count > 0;
        var anyConsumed = false;
        var anyReleased = false;
        var anyActive = false;
        foreach (var (a, res) in allocations)
        {
            var status = res?.Status.ToString() ?? "Unknown";
            if (res is null) { allTerminalNoRemaining = false; }
            else
            {
                if (res.RemainingQty > 0 && res.Status == ReservationStatus.Active) { allTerminalNoRemaining = false; anyActive = true; }
                if (res.Status is ReservationStatus.Consumed or ReservationStatus.Fulfilled) anyConsumed = true;
                if (res.Status == ReservationStatus.Released) anyReleased = true;
            }
            allocViews.Add(new ReservationAllocationView(a.AllocationId, a.ReservationId, a.LotId, a.LotNumber,
                a.LocationId, locs.TryGetValue(a.LocationId, out var l) ? l.Name : "?", a.Quantity, a.Unit,
                a.AppliedPolicy.ToString(), a.SelectionReason, status, res?.RemainingQty ?? 0m, a.CreatedAtUtc));
        }
        var effective = header.Status.ToString();
        if (header.Status is ReservationRequestStatus.Allocated or ReservationRequestStatus.PartiallyAllocated
            or ReservationRequestStatus.Confirmed or ReservationRequestStatus.PendingAllocation && allocations.Count > 0)
        {
            if (allTerminalNoRemaining && !anyActive)
                effective = anyConsumed ? ReservationRequestStatus.Consumed.ToString() : anyReleased ? ReservationRequestStatus.Released.ToString() : header.Status.ToString();
        }
        return new MaterialReservationView(header.ReservationRequestId, header.Reference, header.ItemId,
            item?.Sku ?? "?", item?.Name ?? "?", header.RequiredQuantity, header.Unit, header.BaseQuantity,
            header.AllocatedQuantity, header.ShortageQuantity, header.CaseId, caseRow?.CaseNumber, header.TaskId,
            header.WarehouseId, header.RequiredAtUtc, header.SelectionPolicy.ToString(), header.Status.ToString(), effective,
            header.Note, header.CreatedAtUtc, header.ClosedAtUtc, allocViews, RowVersionCodec.ToToken(header.RowVersion));
    }
}
