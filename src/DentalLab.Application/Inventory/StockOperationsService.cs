// Module 10: controlled stock transfers (request -> approve -> dispatch -> in-transit
// -> partial/full receive / discrepancy) and requested/approved/posted stock
// adjustments. Every quantity change posts an explicit StockMovement; posted
// history is never rewritten.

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

public sealed class StockOperationsService(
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
    // ---- transfers ----
    public async Task<Result<(IReadOnlyList<StockTransferView> Items, int Total)>> ListTransfersAsync(
        MembershipContext ctx, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<(IReadOnlyList<StockTransferView>, int)>.Fail(Errors.Forbidden());
        if (!string.IsNullOrWhiteSpace(status) && !Enum.TryParse<StockTransferStatus>(status, true, out _))
            return Result<(IReadOnlyList<StockTransferView>, int)>.Fail(Errors.Validation("Unknown transfer status."));
        var p = page <= 0 ? 1 : page;
        var size = pageSize is < 1 or > 100 ? 25 : pageSize;
        var result = await store.ListTransfersAsync(ctx.OrgId, status, p, size, ct);
        var output = new List<StockTransferView>();
        foreach (var t in result.Items) output.Add(await ToTransferViewAsync(ctx, t, ct));
        return Result<(IReadOnlyList<StockTransferView>, int)>.Ok((output, result.Total));
    }

    public async Task<Result<StockTransferView>> GetTransferAsync(MembershipContext ctx, Guid transferId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<StockTransferView>.Fail(Errors.Forbidden());
        var row = await store.GetTransferAsync(transferId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<StockTransferView>.Fail(Errors.NotFound("stock-transfer", transferId.ToString()));
        return Result<StockTransferView>.Ok(await ToTransferViewAsync(ctx, row, ct));
    }

    public async Task<Result<StockTransferView>> CreateTransferAsync(MembershipContext ctx,
        CreateTransferInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.adjust")) return Result<StockTransferView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockTransferView>.Fail(writable.Error);
        if (input.SourceLocationId == input.DestinationLocationId)
            return Result<StockTransferView>.Fail(Errors.Validation("Source and destination locations must differ."));
        var srcResult = await RequireLocationAsync(store, locations, ctx, input.SourceLocationId, true, ct);
        if (srcResult.IsFailure) return Result<StockTransferView>.Fail(srcResult.Error);
        var dstResult = await RequireLocationAsync(store, locations, ctx, input.DestinationLocationId, true, ct);
        if (dstResult.IsFailure) return Result<StockTransferView>.Fail(dstResult.Error);
        var itemResult = await RequireItemAsync(items, ctx, input.ItemId, ct);
        if (itemResult.IsFailure) return Result<StockTransferView>.Fail(itemResult.Error);
        var item = itemResult.Value;
        var profile = await store.GetItemProfileAsync(ctx.OrgId, item.ItemId, ct);
        var dstCompat = StorageCompatibilityError(item, profile,
            await store.GetLocationProfileAsync(ctx.OrgId, dstResult.Value.LocationId, ct), dstResult.Value.Name);
        if (dstCompat is not null) return Result<StockTransferView>.Fail(dstCompat);
        var conv = await ToBaseAsync(conversions, item, input.Quantity, input.Unit, Today(clock), ct);
        if (conv.IsFailure) return Result<StockTransferView>.Fail(conv.Error);
        InventoryLot? lot = null;
        if (input.LotId.HasValue)
        {
            lot = await lots.GetAsync(input.LotId.Value, ct);
            if (lot is null || lot.OrgId != ctx.OrgId || lot.ItemId != item.ItemId)
                return Result<StockTransferView>.Fail(Errors.NotFound("lot", input.LotId.Value.ToString()));
        }
        if ((item.TrackingMode == InventoryTrackingMode.Lot || item.RequiresExpiry) && lot is null)
            return Result<StockTransferView>.Fail(Errors.Validation("A lot is required for this item."));
        var opKey = Blank(input.OpKey);
        if (opKey is { Length: > 80 }) return Result<StockTransferView>.Fail(Errors.Validation("Operation key is limited to 80 characters."));
        if (opKey is not null)
        {
            var replay = await store.FindTransferByOpKeyAsync(ctx.OrgId, opKey, ct);
            if (replay is not null) return Result<StockTransferView>.Ok(await ToTransferViewAsync(ctx, replay, ct));
        }
        var reference = Blank(input.Reference);
        if (reference is { Length: > 60 }) return Result<StockTransferView>.Fail(Errors.Validation("Transfer reference is limited to 60 characters."));
        if (reference is not null && await store.TransferReferenceExistsAsync(ctx.OrgId, reference, ct))
            return Result<StockTransferView>.Fail(Errors.Conflict($"Transfer reference '{reference}' already exists."));
        reference ??= $"TRF-{clock.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        var notes = Blank(input.Notes);
        if (notes is { Length: > 1000 }) return Result<StockTransferView>.Fail(Errors.Validation("Transfer notes are limited to 1000 characters."));
        var now = clock.UtcNow;
        var row = new StockTransferRecord
        {
            TransferId = Guid.NewGuid(), OrgId = ctx.OrgId, Reference = reference,
            SourceWarehouseId = srcResult.Value.WarehouseId, SourceLocationId = srcResult.Value.LocationId,
            DestinationWarehouseId = dstResult.Value.WarehouseId, DestinationLocationId = dstResult.Value.LocationId,
            ItemId = item.ItemId, LotId = lot?.LotId, Quantity = conv.Value.BaseQuantity, ReceivedQuantity = 0m,
            Unit = item.Unit, Status = StockTransferStatus.Requested, RequestedByMembershipId = ctx.MembershipId,
            RequestedAtUtc = now, Notes = notes, OpKey = opKey
        };
        await store.AddTransferAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<StockTransferView>.Fail(Errors.Conflict("Transfer reference or operation key already exists.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.transfer.requested", "stock-transfer", row.TransferId,
            $"{reference};{item.Sku};{row.Quantity:0.####} {item.Unit};{srcResult.Value.Name}->{dstResult.Value.Name}", notes, ct);
        await PublishEventAsync(outbox, ctx.OrgId, "inventory.transfer.requested", null, "stock-transfer", row.TransferId, reference, ct);
        return Result<StockTransferView>.Ok(await ToTransferViewAsync(ctx, row, ct));
    }

    public async Task<Result<StockTransferView>> ApproveTransferAsync(MembershipContext ctx, Guid transferId,
        TransferDecisionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.adjust.approve")) return Result<StockTransferView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockTransferView>.Fail(writable.Error);
        var row = await store.GetTransferAsync(transferId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<StockTransferView>.Fail(Errors.NotFound("stock-transfer", transferId.ToString()));
        if (input.ExpectedRowVersion is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<StockTransferView>.Fail(Errors.Conflict("Transfer changed concurrently; refresh and retry."));
        if (row.Status != StockTransferStatus.Requested)
            return Result<StockTransferView>.Fail(Errors.Conflict("Only a requested transfer can be approved."));
        if (row.RequestedByMembershipId == ctx.MembershipId)
            return Result<StockTransferView>.Fail(Errors.Forbidden("Transfer approval requires a different member from the requester."));
        row.Status = StockTransferStatus.Approved; row.ApprovedByMembershipId = ctx.MembershipId; row.ApprovedAtUtc = clock.UtcNow;
        await store.UpdateTransferAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<StockTransferView>.Fail(Errors.Conflict("Transfer changed concurrently; refresh and retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.transfer.approved", "stock-transfer", transferId, row.Reference, input.Note, ct);
        return Result<StockTransferView>.Ok(await ToTransferViewAsync(ctx, row, ct));
    }

    public async Task<Result<StockTransferView>> RejectTransferAsync(MembershipContext ctx, Guid transferId,
        TransferDecisionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.adjust.approve")) return Result<StockTransferView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockTransferView>.Fail(writable.Error);
        var row = await store.GetTransferAsync(transferId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<StockTransferView>.Fail(Errors.NotFound("stock-transfer", transferId.ToString()));
        if (input.ExpectedRowVersion is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<StockTransferView>.Fail(Errors.Conflict("Transfer changed concurrently; refresh and retry."));
        if (row.Status is not (StockTransferStatus.Requested or StockTransferStatus.Approved))
            return Result<StockTransferView>.Fail(Errors.Conflict($"Transfer is {row.Status} and cannot be rejected."));
        var note = Blank(input.Note);
        if (note is null || note.Length < 3) return Result<StockTransferView>.Fail(Errors.Validation("Rejection note (min 3 characters) is required."));
        row.Status = StockTransferStatus.Rejected; row.DiscrepancyNote = note;
        await store.UpdateTransferAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<StockTransferView>.Fail(Errors.Conflict("Transfer changed concurrently; refresh and retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.transfer.rejected", "stock-transfer", transferId, row.Reference, note, ct);
        return Result<StockTransferView>.Ok(await ToTransferViewAsync(ctx, row, ct));
    }

    public async Task<Result<StockTransferView>> DispatchTransferAsync(MembershipContext ctx, Guid transferId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.adjust")) return Result<StockTransferView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockTransferView>.Fail(writable.Error);
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var row = await store.GetTransferAsync(transferId, ct);
            if (row is null || row.OrgId != ctx.OrgId) return Result<StockTransferView>.Fail(Errors.NotFound("stock-transfer", transferId.ToString()));
            if (row.Status != StockTransferStatus.Approved)
                return Result<StockTransferView>.Fail(Errors.Conflict("Only an approved transfer can be dispatched."));
            var srcResult = await RequireLocationAsync(store, locations, ctx, row.SourceLocationId, true, ct);
            if (srcResult.IsFailure) return Result<StockTransferView>.Fail(srcResult.Error);
            var itemResult = await RequireItemAsync(items, ctx, row.ItemId, ct);
            if (itemResult.IsFailure) return Result<StockTransferView>.Fail(itemResult.Error);
            var item = itemResult.Value;
            InventoryLot? lot = row.LotId.HasValue ? await lots.GetAsync(row.LotId.Value, ct) : null;
            if (lot is not null)
            {
                if (lot.Status != InventoryLotStatus.Accepted)
                    return Result<StockTransferView>.Fail(Errors.Conflict($"Lot {lot.LotNumber} is {lot.Status} and cannot be transferred."));
                var expiry = EffectiveExpiry(lot);
                if (expiry.HasValue && expiry.Value < Today(clock))
                    return Result<StockTransferView>.Fail(Errors.Conflict($"Lot {lot.LotNumber} is expired."));
                if ((await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.InventoryLot, lot.LotId, ct)).Count > 0)
                    return Result<StockTransferView>.Fail(Errors.Conflict($"Lot {lot.LotNumber} has an active quality hold."));
            }
            var onHand = lot is null
                ? await movements.OnHandAsync(ctx.OrgId, item.ItemId, row.SourceLocationId, ct)
                : await movements.OnHandByLotAsync(ctx.OrgId, lot.LotId, row.SourceLocationId, ct);
            var reserved = lot is null
                ? await reservations.ReservedTotalAsync(ctx.OrgId, item.ItemId, row.SourceLocationId, ct)
                : await reservations.ReservedTotalForLotAsync(ctx.OrgId, item.ItemId, row.SourceLocationId, lot.LotId, ct);
            var quarantined = await store.QuarantinedQuantityAsync(ctx.OrgId, item.ItemId, row.SourceLocationId, lot?.LotId, ct);
            if (row.Quantity > Math.Max(0m, onHand - reserved - quarantined))
                return Result<StockTransferView>.Fail(Errors.Validation("Transfer quantity exceeds available unreserved, unquarantined stock at the source location."));
            var now = clock.UtcNow;
            var movement = new StockMovement
            {
                MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = item.ItemId, LocationId = row.SourceLocationId,
                Type = StockMovementType.TransferOut, Quantity = -row.Quantity, Unit = item.Unit,
                TransferId = row.TransferId, Lot = lot?.LotNumber, LotId = lot?.LotId, ExpiryDate = lot?.ExpiryDate,
                UnitCost = null, Reference = row.Reference, Reason = $"Transfer dispatch to {row.DestinationLocationId}",
                OpKey = $"transfer-dispatch:{row.TransferId:N}", ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
            };
            await movements.AddAsync(movement, ct);
            row.Status = StockTransferStatus.InTransit; row.DispatchedByMembershipId = ctx.MembershipId;
            row.DispatchedAtUtc = now; row.DispatchMovementId = movement.MovementId;
            await store.UpdateTransferAsync(row, ct);
            await uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.transfer.dispatched", "stock-transfer", transferId,
                $"{row.Reference};{item.Sku};{row.Quantity:0.####} {item.Unit}", null, ct);
            await PublishEventAsync(outbox, ctx.OrgId, "inventory.transfer.dispatched", null, "stock-transfer", transferId, row.Reference, ct);
            await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.warehouse.manage",
                NotificationEvents.InventoryTransferDispatched, "stock-transfer", transferId, null, ctx.MembershipId,
                $"{transferId:N}:dispatched", ct);
            return Result<StockTransferView>.Ok(await ToTransferViewAsync(ctx, row, ct));
        }
        catch (ConcurrencyConflictException)
        {
            /* transaction rolls back on dispose */
            return Result<StockTransferView>.Fail(Errors.Conflict("Transfer or stock changed concurrently; refresh and retry."));
        }
        finally { await tx.DisposeAsync(); }
    }

    public async Task<Result<StockTransferView>> ReceiveTransferAsync(MembershipContext ctx, Guid transferId,
        TransferReceiveInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.adjust")) return Result<StockTransferView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockTransferView>.Fail(writable.Error);
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var row = await store.GetTransferAsync(transferId, ct);
            if (row is null || row.OrgId != ctx.OrgId) return Result<StockTransferView>.Fail(Errors.NotFound("stock-transfer", transferId.ToString()));
            if (row.Status is not (StockTransferStatus.InTransit or StockTransferStatus.PartiallyReceived or StockTransferStatus.Discrepancy))
                return Result<StockTransferView>.Fail(Errors.Conflict($"Transfer is {row.Status} and cannot be received."));
            var dstResult = await RequireLocationAsync(store, locations, ctx, row.DestinationLocationId, true, ct);
            if (dstResult.IsFailure) return Result<StockTransferView>.Fail(dstResult.Error);
            var itemResult = await RequireItemAsync(items, ctx, row.ItemId, ct);
            if (itemResult.IsFailure) return Result<StockTransferView>.Fail(itemResult.Error);
            var item = itemResult.Value;
            var remaining = row.Quantity - row.ReceivedQuantity;
            if (remaining <= 0) return Result<StockTransferView>.Fail(Errors.Conflict("Transfer is already fully received."));
            var qtyIn = input.Quantity ?? remaining;
            if (qtyIn <= 0) return Result<StockTransferView>.Fail(Errors.Validation("Received quantity must be positive."));
            var conv = await ToBaseAsync(conversions, item, qtyIn, input.Unit ?? row.Unit, Today(clock), ct);
            if (conv.IsFailure) return Result<StockTransferView>.Fail(conv.Error);
            var baseQty = conv.Value.BaseQuantity;
            if (baseQty > remaining + 0.0001m)
                return Result<StockTransferView>.Fail(Errors.Validation($"Received quantity exceeds the remaining {remaining:0.####} {item.Unit}."));
            var profile = await store.GetItemProfileAsync(ctx.OrgId, item.ItemId, ct);
            var compat = StorageCompatibilityError(item, profile,
                await store.GetLocationProfileAsync(ctx.OrgId, row.DestinationLocationId, ct), dstResult.Value.Name);
            if (compat is not null) return Result<StockTransferView>.Fail(compat);
            InventoryLot? lot = row.LotId.HasValue ? await lots.GetAsync(row.LotId.Value, ct) : null;
            if (lot is not null)
            {
                if (lot.Status != InventoryLotStatus.Accepted)
                    return Result<StockTransferView>.Fail(Errors.Conflict($"Lot {lot.LotNumber} is {lot.Status} and cannot be received into available stock."));
                var expiry = EffectiveExpiry(lot);
                if (expiry.HasValue && expiry.Value < Today(clock))
                    return Result<StockTransferView>.Fail(Errors.Conflict($"Lot {lot.LotNumber} expired during transit; quarantine it instead of receiving as available."));
            }
            var now = clock.UtcNow;
            await movements.AddAsync(new StockMovement
            {
                MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = item.ItemId, LocationId = row.DestinationLocationId,
                Type = StockMovementType.TransferIn, Quantity = baseQty, Unit = item.Unit,
                EnteredQuantity = qtyIn, EnteredUnit = conv.Value.EnteredUnit, ConversionId = conv.Value.ConversionId,
                TransferId = row.TransferId, Lot = lot?.LotNumber, LotId = lot?.LotId, ExpiryDate = lot?.ExpiryDate,
                Reference = row.Reference, Reason = input.Note is null ? $"Transfer receipt {row.Reference}" : $"Transfer receipt: {input.Note}",
                OpKey = $"transfer-receive:{row.TransferId:N}:{row.ReceivedQuantity:0.####}:{baseQty:0.####}",
                ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
            }, ct);
            row.ReceivedQuantity += baseQty;
            row.ReceivedByMembershipId = ctx.MembershipId; row.ReceivedAtUtc = now;
            row.Status = row.ReceivedQuantity >= row.Quantity - 0.0001m ? StockTransferStatus.Received : StockTransferStatus.PartiallyReceived;
            await store.UpdateTransferAsync(row, ct);
            await uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.transfer.received", "stock-transfer", transferId,
                $"{row.Reference};{item.Sku};received={baseQty:0.####} {item.Unit};total={row.ReceivedQuantity:0.####}/{row.Quantity:0.####}", input.Note, ct);
            await PublishEventAsync(outbox, ctx.OrgId, "inventory.transfer.received", null, "stock-transfer", transferId, row.Reference, ct);
            await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.warehouse.manage",
                NotificationEvents.InventoryTransferReceived, "stock-transfer", transferId, null, ctx.MembershipId,
                $"{transferId:N}:{row.ReceivedQuantity:0.####}", ct);
            return Result<StockTransferView>.Ok(await ToTransferViewAsync(ctx, row, ct));
        }
        catch (ConcurrencyConflictException)
        {
            /* transaction rolls back on dispose */
            return Result<StockTransferView>.Fail(Errors.Conflict("Transfer changed concurrently; refresh and retry."));
        }
        finally { await tx.DisposeAsync(); }
    }

    public async Task<Result<StockTransferView>> ReportTransferDiscrepancyAsync(MembershipContext ctx, Guid transferId,
        TransferDiscrepancyInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.adjust")) return Result<StockTransferView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockTransferView>.Fail(writable.Error);
        var reason = (input.Reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000) return Result<StockTransferView>.Fail(Errors.Validation("A discrepancy reason of 3-1000 characters is required."));
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var row = await store.GetTransferAsync(transferId, ct);
            if (row is null || row.OrgId != ctx.OrgId) return Result<StockTransferView>.Fail(Errors.NotFound("stock-transfer", transferId.ToString()));
            if (row.Status is not (StockTransferStatus.InTransit or StockTransferStatus.PartiallyReceived or StockTransferStatus.Discrepancy))
                return Result<StockTransferView>.Fail(Errors.Conflict($"Transfer is {row.Status} and cannot report a receipt discrepancy."));
            var itemResult = await RequireItemAsync(items, ctx, row.ItemId, ct);
            if (itemResult.IsFailure) return Result<StockTransferView>.Fail(itemResult.Error);
            var item = itemResult.Value;
            if (input.ReceivedQuantity < 0) return Result<StockTransferView>.Fail(Errors.Validation("Received quantity cannot be negative."));
            var conv = await ToBaseAsync(conversions, item, input.ReceivedQuantity == 0 ? 0.000001m : input.ReceivedQuantity,
                input.Unit ?? row.Unit, Today(clock), ct);
            if (conv.IsFailure) return Result<StockTransferView>.Fail(conv.Error);
            var actualTotal = input.ReceivedQuantity == 0 ? 0m : conv.Value.BaseQuantity;
            if (actualTotal > row.Quantity + 0.0001m)
                return Result<StockTransferView>.Fail(Errors.Validation("Reported received quantity exceeds dispatched quantity."));
            if (actualTotal < row.ReceivedQuantity - 0.0001m)
                return Result<StockTransferView>.Fail(Errors.Validation("Reported received quantity cannot be lower than already received quantity."));
            var delta = actualTotal - row.ReceivedQuantity;
            var dstResult = await RequireLocationAsync(store, locations, ctx, row.DestinationLocationId, true, ct);
            if (dstResult.IsFailure) return Result<StockTransferView>.Fail(dstResult.Error);
            if (delta > 0)
            {
                InventoryLot? lot = row.LotId.HasValue ? await lots.GetAsync(row.LotId.Value, ct) : null;
                var now = clock.UtcNow;
                await movements.AddAsync(new StockMovement
                {
                    MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = item.ItemId, LocationId = row.DestinationLocationId,
                    Type = StockMovementType.TransferIn, Quantity = delta, Unit = item.Unit, TransferId = row.TransferId,
                    Lot = lot?.LotNumber, LotId = lot?.LotId, ExpiryDate = lot?.ExpiryDate, Reference = row.Reference,
                    Reason = $"Transfer receipt with discrepancy: {reason}",
                    OpKey = $"transfer-discrepancy:{row.TransferId:N}:{row.ReceivedQuantity:0.####}:{delta:0.####}",
                    ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
                }, ct);
            }
            row.ReceivedQuantity = actualTotal; row.DiscrepancyNote = reason;
            row.ReceivedByMembershipId = ctx.MembershipId; row.ReceivedAtUtc = clock.UtcNow;
            row.Status = StockTransferStatus.Discrepancy;
            await store.UpdateTransferAsync(row, ct);
            await uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.transfer.discrepancy", "stock-transfer", transferId,
                $"{row.Reference};dispatched={row.Quantity:0.####};received={actualTotal:0.####}", reason, ct);
            await PublishEventAsync(outbox, ctx.OrgId, "inventory.transfer.discrepancy", null, "stock-transfer", transferId, row.Reference, ct);
            await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.adjust.approve",
                NotificationEvents.InventoryTransferDiscrepancy, "stock-transfer", transferId, null, ctx.MembershipId,
                $"{transferId:N}:discrepancy", ct);
            return Result<StockTransferView>.Ok(await ToTransferViewAsync(ctx, row, ct));
        }
        catch (ConcurrencyConflictException)
        {
            /* transaction rolls back on dispose */
            return Result<StockTransferView>.Fail(Errors.Conflict("Transfer changed concurrently; refresh and retry."));
        }
        finally { await tx.DisposeAsync(); }
    }

    public async Task<Result<StockTransferView>> CancelTransferAsync(MembershipContext ctx, Guid transferId,
        TransferDecisionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.adjust")) return Result<StockTransferView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockTransferView>.Fail(writable.Error);
        var row = await store.GetTransferAsync(transferId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<StockTransferView>.Fail(Errors.NotFound("stock-transfer", transferId.ToString()));
        if (input.ExpectedRowVersion is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<StockTransferView>.Fail(Errors.Conflict("Transfer changed concurrently; refresh and retry."));
        if (row.Status is not (StockTransferStatus.Requested or StockTransferStatus.Approved))
            return Result<StockTransferView>.Fail(Errors.Conflict("Only requested/approved transfers can be cancelled; dispatched stock must be received or reported as a discrepancy."));
        var note = Blank(input.Note);
        row.Status = StockTransferStatus.Cancelled; if (note is not null) row.DiscrepancyNote = note;
        await store.UpdateTransferAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<StockTransferView>.Fail(Errors.Conflict("Transfer changed concurrently; refresh and retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.transfer.cancelled", "stock-transfer", transferId, row.Reference, note, ct);
        return Result<StockTransferView>.Ok(await ToTransferViewAsync(ctx, row, ct));
    }

    // ---- adjustments ----
    public async Task<Result<(IReadOnlyList<StockAdjustmentView> Items, int Total)>> ListAdjustmentsAsync(
        MembershipContext ctx, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<(IReadOnlyList<StockAdjustmentView>, int)>.Fail(Errors.Forbidden());
        if (!string.IsNullOrWhiteSpace(status) && !Enum.TryParse<StockAdjustmentStatus>(status, true, out _))
            return Result<(IReadOnlyList<StockAdjustmentView>, int)>.Fail(Errors.Validation("Unknown adjustment status."));
        var p = page <= 0 ? 1 : page;
        var size = pageSize is < 1 or > 100 ? 25 : pageSize;
        var result = await store.ListAdjustmentsAsync(ctx.OrgId, status, p, size, ct);
        var output = new List<StockAdjustmentView>();
        foreach (var a in result.Items) output.Add(await ToAdjustmentViewAsync(ctx, a, ct));
        return Result<(IReadOnlyList<StockAdjustmentView>, int)>.Ok((output, result.Total));
    }

    public async Task<Result<StockAdjustmentView>> GetAdjustmentAsync(MembershipContext ctx, Guid adjustmentId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<StockAdjustmentView>.Fail(Errors.Forbidden());
        var row = await store.GetAdjustmentAsync(adjustmentId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<StockAdjustmentView>.Fail(Errors.NotFound("stock-adjustment", adjustmentId.ToString()));
        return Result<StockAdjustmentView>.Ok(await ToAdjustmentViewAsync(ctx, row, ct));
    }

    public async Task<Result<StockAdjustmentView>> CreateAdjustmentAsync(MembershipContext ctx,
        CreateAdjustmentInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.adjust")) return Result<StockAdjustmentView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockAdjustmentView>.Fail(writable.Error);
        var itemResult = await RequireItemAsync(items, ctx, input.ItemId, ct);
        if (itemResult.IsFailure) return Result<StockAdjustmentView>.Fail(itemResult.Error);
        var item = itemResult.Value;
        var locResult = await RequireLocationAsync(store, locations, ctx, input.LocationId, true, ct);
        if (locResult.IsFailure) return Result<StockAdjustmentView>.Fail(locResult.Error);
        InventoryLot? lot = null;
        if (input.LotId.HasValue)
        {
            lot = await lots.GetAsync(input.LotId.Value, ct);
            if (lot is null || lot.OrgId != ctx.OrgId || lot.ItemId != item.ItemId)
                return Result<StockAdjustmentView>.Fail(Errors.NotFound("lot", input.LotId.Value.ToString()));
        }
        if (item.TrackingMode == InventoryTrackingMode.Lot && lot is null)
            return Result<StockAdjustmentView>.Fail(Errors.Validation("A lot is required for a lot-tracked item."));
        if (input.NewQuantity < 0) return Result<StockAdjustmentView>.Fail(Errors.Validation("New quantity cannot be negative."));
        var conv = await ToBaseAsync(conversions, item, input.NewQuantity == 0 ? 0.000001m : input.NewQuantity,
            input.Unit ?? item.Unit, Today(clock), ct);
        if (conv.IsFailure) return Result<StockAdjustmentView>.Fail(conv.Error);
        var newQty = input.NewQuantity == 0 ? 0m : conv.Value.BaseQuantity;
        var previous = lot is null
            ? await movements.OnHandAsync(ctx.OrgId, item.ItemId, locResult.Value.LocationId, ct)
            : await movements.OnHandByLotAsync(ctx.OrgId, lot.LotId, locResult.Value.LocationId, ct);
        var diff = newQty - previous;
        if (Math.Abs(diff) < 0.00005m) return Result<StockAdjustmentView>.Fail(Errors.Validation("New quantity equals current quantity; no adjustment is needed."));
        var category = Blank(input.ReasonCategory) ?? "Other";
        if (category.Length > 40) return Result<StockAdjustmentView>.Fail(Errors.Validation("Reason category is limited to 40 characters."));
        var reason = (input.Reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000) return Result<StockAdjustmentView>.Fail(Errors.Validation("An adjustment reason of 3-1000 characters is required."));
        var evidence = Blank(input.EvidenceReference);
        if (evidence is { Length: > 300 }) return Result<StockAdjustmentView>.Fail(Errors.Validation("Evidence reference is limited to 300 characters."));
        var opKey = Blank(input.OpKey);
        if (opKey is { Length: > 80 }) return Result<StockAdjustmentView>.Fail(Errors.Validation("Operation key is limited to 80 characters."));
        if (opKey is not null)
        {
            var replay = await store.FindAdjustmentByOpKeyAsync(ctx.OrgId, opKey, ct);
            if (replay is not null) return Result<StockAdjustmentView>.Ok(await ToAdjustmentViewAsync(ctx, replay, ct));
        }
        var reference = Blank(input.Reference);
        if (reference is { Length: > 60 }) return Result<StockAdjustmentView>.Fail(Errors.Validation("Adjustment reference is limited to 60 characters."));
        if (reference is not null && await store.AdjustmentReferenceExistsAsync(ctx.OrgId, reference, ct))
            return Result<StockAdjustmentView>.Fail(Errors.Conflict($"Adjustment reference '{reference}' already exists."));
        reference ??= $"ADJ-{clock.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        var now = clock.UtcNow;
        var row = new StockAdjustmentRecord
        {
            AdjustmentId = Guid.NewGuid(), OrgId = ctx.OrgId, Reference = reference, ItemId = item.ItemId,
            LotId = lot?.LotId, LocationId = locResult.Value.LocationId, PreviousQuantity = previous,
            NewQuantity = newQty, QuantityDifference = diff, Unit = item.Unit, ReasonCategory = category,
            Reason = reason, EvidenceReference = evidence, Status = StockAdjustmentStatus.Requested,
            RequestedByMembershipId = ctx.MembershipId, RequestedAtUtc = now, OpKey = opKey
        };
        await store.AddAdjustmentAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<StockAdjustmentView>.Fail(Errors.Conflict("Adjustment reference or operation key already exists.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.adjustment.requested", "stock-adjustment", row.AdjustmentId,
            $"{reference};{item.Sku};{previous:0.####}->{newQty:0.####} {item.Unit}", reason, ct);
        await PublishEventAsync(outbox, ctx.OrgId, "inventory.adjustment.requested", null, "stock-adjustment", row.AdjustmentId, reference, ct);
        await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.adjust.approve",
            NotificationEvents.InventoryAdjustmentRequested, "stock-adjustment", row.AdjustmentId, null, ctx.MembershipId,
            row.AdjustmentId.ToString("N"), ct);
        return Result<StockAdjustmentView>.Ok(await ToAdjustmentViewAsync(ctx, row, ct));
    }

    public async Task<Result<StockAdjustmentView>> ApproveAdjustmentAsync(MembershipContext ctx, Guid adjustmentId,
        AdjustmentDecisionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.adjust.approve")) return Result<StockAdjustmentView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockAdjustmentView>.Fail(writable.Error);
        var row = await store.GetAdjustmentAsync(adjustmentId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<StockAdjustmentView>.Fail(Errors.NotFound("stock-adjustment", adjustmentId.ToString()));
        if (input.ExpectedRowVersion is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<StockAdjustmentView>.Fail(Errors.Conflict("Adjustment changed concurrently; refresh and retry."));
        if (row.Status != StockAdjustmentStatus.Requested) return Result<StockAdjustmentView>.Fail(Errors.Conflict($"Only a requested adjustment can be approved (current {row.Status})."));
        if (row.RequestedByMembershipId == ctx.MembershipId)
            return Result<StockAdjustmentView>.Fail(Errors.Forbidden("Adjustment approval requires a different member from the requester."));
        row.Status = StockAdjustmentStatus.Approved; row.ApprovedByMembershipId = ctx.MembershipId;
        row.ApprovedAtUtc = clock.UtcNow; row.DecisionNote = Blank(input.Note);
        await store.UpdateAdjustmentAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<StockAdjustmentView>.Fail(Errors.Conflict("Adjustment changed concurrently; refresh and retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.adjustment.approved", "stock-adjustment", adjustmentId,
            row.Reference, row.DecisionNote, ct);
        await PublishEventAsync(outbox, ctx.OrgId, "inventory.adjustment.approved", null, "stock-adjustment", adjustmentId, row.Reference, ct);
        await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.adjust",
            NotificationEvents.InventoryAdjustmentApproved, "stock-adjustment", adjustmentId, null, ctx.MembershipId,
            $"{adjustmentId:N}:approved", ct);
        return Result<StockAdjustmentView>.Ok(await ToAdjustmentViewAsync(ctx, row, ct));
    }

    public async Task<Result<StockAdjustmentView>> RejectAdjustmentAsync(MembershipContext ctx, Guid adjustmentId,
        AdjustmentDecisionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.adjust.approve")) return Result<StockAdjustmentView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockAdjustmentView>.Fail(writable.Error);
        var row = await store.GetAdjustmentAsync(adjustmentId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<StockAdjustmentView>.Fail(Errors.NotFound("stock-adjustment", adjustmentId.ToString()));
        if (input.ExpectedRowVersion is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<StockAdjustmentView>.Fail(Errors.Conflict("Adjustment changed concurrently; refresh and retry."));
        if (row.Status != StockAdjustmentStatus.Requested) return Result<StockAdjustmentView>.Fail(Errors.Conflict($"Only a requested adjustment can be rejected (current {row.Status})."));
        if (row.RequestedByMembershipId == ctx.MembershipId)
            return Result<StockAdjustmentView>.Fail(Errors.Forbidden("Adjustment review requires a different member from the requester."));
        var note = Blank(input.Note);
        if (note is null || note.Length < 3) return Result<StockAdjustmentView>.Fail(Errors.Validation("Rejection note (min 3 characters) is required."));
        row.Status = StockAdjustmentStatus.Rejected; row.ApprovedByMembershipId = ctx.MembershipId;
        row.ApprovedAtUtc = clock.UtcNow; row.DecisionNote = note;
        await store.UpdateAdjustmentAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<StockAdjustmentView>.Fail(Errors.Conflict("Adjustment changed concurrently; refresh and retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.adjustment.rejected", "stock-adjustment", adjustmentId, row.Reference, note, ct);
        return Result<StockAdjustmentView>.Ok(await ToAdjustmentViewAsync(ctx, row, ct));
    }

    public async Task<Result<StockAdjustmentView>> PostAdjustmentAsync(MembershipContext ctx, Guid adjustmentId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.adjust")) return Result<StockAdjustmentView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<StockAdjustmentView>.Fail(writable.Error);
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var row = await store.GetAdjustmentAsync(adjustmentId, ct);
            if (row is null || row.OrgId != ctx.OrgId) return Result<StockAdjustmentView>.Fail(Errors.NotFound("stock-adjustment", adjustmentId.ToString()));
            if (row.Status != StockAdjustmentStatus.Approved)
                return Result<StockAdjustmentView>.Fail(Errors.Conflict("Only an approved adjustment can be posted."));
            if (row.ApprovedByMembershipId is null || row.ApprovedByMembershipId == row.RequestedByMembershipId)
                return Result<StockAdjustmentView>.Fail(Errors.Conflict("Adjustment requires independent approval before posting."));
            var itemResult = await RequireItemAsync(items, ctx, row.ItemId, ct);
            if (itemResult.IsFailure) return Result<StockAdjustmentView>.Fail(itemResult.Error);
            var item = itemResult.Value;
            var locResult = await RequireLocationAsync(store, locations, ctx, row.LocationId, true, ct);
            if (locResult.IsFailure) return Result<StockAdjustmentView>.Fail(locResult.Error);
            InventoryLot? lot = row.LotId.HasValue ? await lots.GetAsync(row.LotId.Value, ct) : null;
            var current = lot is null
                ? await movements.OnHandAsync(ctx.OrgId, item.ItemId, row.LocationId, ct)
                : await movements.OnHandByLotAsync(ctx.OrgId, lot.LotId, row.LocationId, ct);
            if (Math.Abs(current - row.PreviousQuantity) > 0.0001m)
                return Result<StockAdjustmentView>.Fail(Errors.Conflict("Stock changed since the adjustment was requested; reject/cancel and create a new adjustment against current stock."));
            var delta = row.NewQuantity - current;
            if (Math.Abs(delta) < 0.00005m)
                return Result<StockAdjustmentView>.Fail(Errors.Conflict("No difference remains to post."));
            var now = clock.UtcNow;
            var movement = new StockMovement
            {
                MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = item.ItemId, LocationId = row.LocationId,
                Type = StockMovementType.Adjust, Quantity = delta, Unit = item.Unit, Lot = lot?.LotNumber,
                LotId = lot?.LotId, ExpiryDate = lot?.ExpiryDate,
                Reason = $"{row.ReasonCategory}: {row.Reason}", Reference = row.Reference,
                OpKey = $"adjust-post:{row.AdjustmentId:N}", ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
            };
            await movements.AddAsync(movement, ct);
            row.Status = StockAdjustmentStatus.Posted; row.PostedByMembershipId = ctx.MembershipId;
            row.PostedAtUtc = now; row.MovementId = movement.MovementId;
            await store.UpdateAdjustmentAsync(row, ct);
            await uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.adjustment.posted", "stock-adjustment", adjustmentId,
                $"{row.Reference};{item.Sku};delta={delta:0.####} {item.Unit};prev={row.PreviousQuantity:0.####};new={row.NewQuantity:0.####}", row.Reason, ct);
            await PublishEventAsync(outbox, ctx.OrgId, "inventory.adjustment.posted", null, "stock-adjustment", adjustmentId, row.Reference, ct);
            return Result<StockAdjustmentView>.Ok(await ToAdjustmentViewAsync(ctx, row, ct));
        }
        catch (ConcurrencyConflictException)
        {
            /* transaction rolls back on dispose */
            return Result<StockAdjustmentView>.Fail(Errors.Conflict("Stock changed concurrently; refresh and retry."));
        }
        finally { await tx.DisposeAsync(); }
    }

    private async Task<StockTransferView> ToTransferViewAsync(MembershipContext ctx, StockTransferRecord t, CancellationToken ct)
    {
        var item = await items.GetAsync(t.ItemId, ct);
        var src = await locations.GetAsync(t.SourceLocationId, ct);
        var dst = await locations.GetAsync(t.DestinationLocationId, ct);
        var lot = t.LotId.HasValue ? await lots.GetAsync(t.LotId.Value, ct) : null;
        return new StockTransferView(t.TransferId, t.Reference, t.SourceWarehouseId, t.SourceLocationId, src?.Name ?? "?",
            t.DestinationWarehouseId, t.DestinationLocationId, dst?.Name ?? "?", t.ItemId, item?.Sku ?? "?",
            item?.Name ?? "?", t.LotId, lot?.LotNumber, t.Quantity, t.ReceivedQuantity, t.Unit, t.Status.ToString(),
            t.DiscrepancyNote, t.Notes, t.RequestedAtUtc, await store.GetMemberNameAsync(ctx.OrgId, t.RequestedByMembershipId, ct),
            t.ApprovedAtUtc, t.ApprovedByMembershipId.HasValue ? await store.GetMemberNameAsync(ctx.OrgId, t.ApprovedByMembershipId.Value, ct) : null,
            t.DispatchedAtUtc, t.DispatchedByMembershipId.HasValue ? await store.GetMemberNameAsync(ctx.OrgId, t.DispatchedByMembershipId.Value, ct) : null,
            t.ReceivedAtUtc, t.ReceivedByMembershipId.HasValue ? await store.GetMemberNameAsync(ctx.OrgId, t.ReceivedByMembershipId.Value, ct) : null,
            RowVersionCodec.ToToken(t.RowVersion));
    }

    private async Task<StockAdjustmentView> ToAdjustmentViewAsync(MembershipContext ctx, StockAdjustmentRecord a, CancellationToken ct)
    {
        var item = await items.GetAsync(a.ItemId, ct);
        var lot = a.LotId.HasValue ? await lots.GetAsync(a.LotId.Value, ct) : null;
        var loc = await locations.GetAsync(a.LocationId, ct);
        return new StockAdjustmentView(a.AdjustmentId, a.Reference, a.ItemId, item?.Sku ?? "?", item?.Name ?? "?",
            a.LotId, lot?.LotNumber, a.LocationId, loc?.Name ?? "?", a.PreviousQuantity, a.NewQuantity,
            a.QuantityDifference, a.Unit, a.ReasonCategory, a.Reason, a.EvidenceReference, a.Status.ToString(),
            a.RequestedAtUtc, await store.GetMemberNameAsync(ctx.OrgId, a.RequestedByMembershipId, ct),
            a.ApprovedAtUtc, a.ApprovedByMembershipId.HasValue ? await store.GetMemberNameAsync(ctx.OrgId, a.ApprovedByMembershipId.Value, ct) : null,
            a.DecisionNote, a.PostedAtUtc, a.PostedByMembershipId.HasValue ? await store.GetMemberNameAsync(ctx.OrgId, a.PostedByMembershipId.Value, ct) : null,
            a.MovementId, RowVersionCodec.ToToken(a.RowVersion));
    }
}
