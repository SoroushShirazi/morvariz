// Module 10: controlled goods-receipt workflow (draft -> receiving -> partial/full ->
// incoming inspection -> accepted/rejected). Receipts post into the authoritative
// StockMovements ledger and never mutate a stored balance.

using System.Data;
using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Application.Procurement.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;
using static DentalLab.Application.Inventory.AdvancedInventorySupport;

namespace DentalLab.Application.Inventory;

public sealed class GoodsReceiptService(
    IAdvancedInventoryStore store,
    IInventoryItemStore items,
    IStockLocationStore locations,
    IInventoryUnitConversionStore conversions,
    IInventoryLotStore lots,
    IStockMovementStore movements,
    ISupplierStore suppliers,
    IQualityHoldStore holds,
    IOrganizationStore orgs,
    NotificationService notifications,
    IAuditWriter audit,
    IOutboxWriter outbox,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<(IReadOnlyList<GoodsReceiptView> Items, int Total)>> ListAsync(MembershipContext ctx,
        string? status, int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<(IReadOnlyList<GoodsReceiptView>, int)>.Fail(Errors.Forbidden());
        if (!string.IsNullOrWhiteSpace(status) && !Enum.TryParse<GoodsReceiptStatus>(status, true, out _))
            return Result<(IReadOnlyList<GoodsReceiptView>, int)>.Fail(Errors.Validation("Unknown receipt status."));
        var p = page <= 0 ? 1 : page;
        var size = pageSize is < 1 or > 100 ? 25 : pageSize;
        var result = await store.ListReceiptsAsync(ctx.OrgId, status, p, size, ct);
        var output = new List<GoodsReceiptView>();
        foreach (var r in result.Items) output.Add(await ToViewAsync(ctx, r, ct));
        return Result<(IReadOnlyList<GoodsReceiptView>, int)>.Ok((output, result.Total));
    }

    public async Task<Result<GoodsReceiptView>> GetAsync(MembershipContext ctx, Guid receiptId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<GoodsReceiptView>.Fail(Errors.Forbidden());
        var row = await store.GetReceiptAsync(receiptId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<GoodsReceiptView>.Fail(Errors.NotFound("goods-receipt", receiptId.ToString()));
        return Result<GoodsReceiptView>.Ok(await ToViewAsync(ctx, row, ct));
    }

    public async Task<Result<GoodsReceiptView>> CreateAsync(MembershipContext ctx, CreateGoodsReceiptInput input,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.receive")) return Result<GoodsReceiptView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<GoodsReceiptView>.Fail(writable.Error);
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        if (!settings.AdvancedInventoryEnabled) return Result<GoodsReceiptView>.Fail(Errors.Conflict("Advanced inventory is disabled for this organization."));
        var locationResult = await RequireLocationAsync(store, locations, ctx, input.LocationId, true, ct);
        if (locationResult.IsFailure) return Result<GoodsReceiptView>.Fail(locationResult.Error);
        var receiptLocation = locationResult.Value;
        if (input.WarehouseId.HasValue && receiptLocation.WarehouseId.HasValue && input.WarehouseId != receiptLocation.WarehouseId)
            return Result<GoodsReceiptView>.Fail(Errors.Validation("Receipt warehouse does not match the receiving location's warehouse."));
        if (input.WarehouseId.HasValue)
        {
            var access = await RequireWarehouseAccessAsync(store, ctx, input.WarehouseId, ct);
            if (access.IsFailure) return Result<GoodsReceiptView>.Fail(access.Error);
        }
        var sourceType = Blank(input.SourceType) ?? "Manual";
        if (sourceType.Length is < 2 or > 32) return Result<GoodsReceiptView>.Fail(Errors.Validation("Source type must be 2-32 characters."));
        if (input.SupplierId.HasValue)
        {
            var sup = await suppliers.GetAsync(input.SupplierId.Value, ct);
            if (sup is null || sup.OrgId != ctx.OrgId)
                return Result<GoodsReceiptView>.Fail(Errors.NotFound("supplier", input.SupplierId.Value.ToString()));
        }
        var lineInputs = input.Lines ?? [];
        if (lineInputs.Count is < 1 or > 100) return Result<GoodsReceiptView>.Fail(Errors.Validation("A receipt requires 1-100 lines."));
        var opKey = Blank(input.OpKey);
        if (opKey is { Length: > 100 }) return Result<GoodsReceiptView>.Fail(Errors.Validation("Operation key is limited to 100 characters."));
        if (opKey is not null)
        {
            var replay = await store.FindReceiptByOpKeyAsync(ctx.OrgId, opKey, ct);
            if (replay is not null) return Result<GoodsReceiptView>.Ok(await ToViewAsync(ctx, replay, ct));
        }
        var receiptDate = input.ReceiptDate ?? Today(clock);
        #pragma warning disable CS8602
        var purchaseRef = Blank(input.SourceReference);
        if (purchaseRef is { Length: > 120 }) return Result<GoodsReceiptView>.Fail(Errors.Validation("Source reference is limited to 120 characters."));
        if (input.DeliveryReference is { Length: > 120 }) return Result<GoodsReceiptView>.Fail(Errors.Validation("Delivery reference is limited to 120 characters."));
        if (input.SupplierReference is { Length: > 120 }) return Result<GoodsReceiptView>.Fail(Errors.Validation("Supplier reference is limited to 120 characters."));
        if (input.Notes is { Length: > 1000 }) return Result<GoodsReceiptView>.Fail(Errors.Validation("Receipt notes are limited to 1000 characters."));
        var reference = Blank(input.Reference);
        if (reference is not null && reference.Length > 60) return Result<GoodsReceiptView>.Fail(Errors.Validation("Receipt reference is limited to 60 characters."));
        if (reference is not null && await store.ReceiptReferenceExistsAsync(ctx.OrgId, reference, ct))
            return Result<GoodsReceiptView>.Fail(Errors.Conflict($"Goods receipt reference '{reference}' already exists."));
        reference ??= $"GRN-{clock.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        var lines = new List<GoodsReceiptLine>();
        var lineNumber = 0;
        foreach (var li in lineInputs)
        {
            lineNumber++;
            var itemResult = await RequireItemAsync(items, ctx, li.ItemId, ct);
            if (itemResult.IsFailure) return Result<GoodsReceiptView>.Fail(itemResult.Error);
            var item = itemResult.Value;
            if (!item.IsActive || item.ItemStatus != InventoryItemStatus.Active)
                return Result<GoodsReceiptView>.Fail(Errors.Validation($"Item {item.Sku} is not active for receiving."));
            var profile = await store.GetItemProfileAsync(ctx.OrgId, item.ItemId, ct);
            if ((profile?.Classification ?? InventoryClassification.StockItem) is InventoryClassification.Service or InventoryClassification.Virtual)
                return Result<GoodsReceiptView>.Fail(Errors.Validation($"Item {item.Sku} is classified as non-stock/service and cannot create physical inventory."));
            var destId = li.DestinationLocationId ?? input.LocationId;
            var destResult = destId == input.LocationId ? locationResult
                : await RequireLocationAsync(store, locations, ctx, destId, true, ct);
            if (destResult.IsFailure) return Result<GoodsReceiptView>.Fail(destResult.Error);
            var destLoc = destResult.Value;
            var destProfile = await store.GetLocationProfileAsync(ctx.OrgId, destLoc.LocationId, ct);
            var compat = StorageCompatibilityError(item, profile, destProfile, destLoc.Name);
            if (compat is not null) return Result<GoodsReceiptView>.Fail(compat);
            var conv = await ToBaseAsync(conversions, item, li.Quantity, li.Unit, receiptDate, ct);
            if (conv.IsFailure) return Result<GoodsReceiptView>.Fail(conv.Error);
            var (baseQty, enteredUnit, conversionId) = conv.Value;
            if (li.VariantId.HasValue)
            {
                var variant = await store.GetVariantAsync(li.VariantId.Value, ct);
                if (variant is null || variant.OrgId != ctx.OrgId || variant.ItemId != item.ItemId || !variant.IsActive)
                    return Result<GoodsReceiptView>.Fail(Errors.Validation("Selected material variant is not active for this item."));
            }
            var requiresLot = item.TrackingMode == InventoryTrackingMode.Lot || settings.RequireBatchTracking;
            var lotNumber = Blank(li.LotNumber);
            if (requiresLot && lotNumber is null)
                return Result<GoodsReceiptView>.Fail(Errors.Validation($"A lot number is required for {item.Sku}."));
            if (lotNumber is { Length: > 50 }) return Result<GoodsReceiptView>.Fail(Errors.Validation("Lot number is limited to 50 characters."));
            if (li.SupplierLot is { Length: > 50 }) return Result<GoodsReceiptView>.Fail(Errors.Validation("Supplier lot is limited to 50 characters."));
            if (li.ManufacturerLot is { Length: > 50 }) return Result<GoodsReceiptView>.Fail(Errors.Validation("Manufacturer lot is limited to 50 characters."));
            var requiresExpiry = item.RequiresExpiry || settings.RequireExpiryTracking;
            if (requiresExpiry && !li.ExpiryDate.HasValue)
                return Result<GoodsReceiptView>.Fail(Errors.Validation($"An expiry date is required for {item.Sku}."));
            if (li.ExpiryDate.HasValue && li.ExpiryDate.Value < Today(clock))
                return Result<GoodsReceiptView>.Fail(Errors.Validation("An already-expired lot cannot be received."));
            if (li.ManufactureDate.HasValue && li.ExpiryDate.HasValue && li.ManufactureDate > li.ExpiryDate)
                return Result<GoodsReceiptView>.Fail(Errors.Validation("Manufacture date cannot be after expiry date."));
            if ((li.UnitCost.HasValue) != (li.Currency is not null))
                return Result<GoodsReceiptView>.Fail(Errors.Validation("Unit cost and currency travel together."));
            if (li.Currency is not null && (li.Currency.Trim().Length != 3 || !li.Currency.Trim().All(char.IsLetter)))
                return Result<GoodsReceiptView>.Fail(Errors.Validation("Currency must be a 3-letter code."));
            if (li.UnitCost is < 0) return Result<GoodsReceiptView>.Fail(Errors.Validation("Unit cost cannot be negative."));
            if (li.Notes is { Length: > 1000 }) return Result<GoodsReceiptView>.Fail(Errors.Validation("Line notes are limited to 1000 characters."));
            var inspection = li.IncomingInspectionRequired ?? (item.RequiresInspection || settings.RequireIncomingInspection);
            if (lotNumber is not null)
            {
                var existing = await lots.GetByNumberAsync(ctx.OrgId, item.ItemId, lotNumber, ct);
                if (existing is not null)
                {
                    if (existing.Status is InventoryLotStatus.Rejected or InventoryLotStatus.Recalled
                        or InventoryLotStatus.Disposed or InventoryLotStatus.Depleted or InventoryLotStatus.AwaitingInspection or InventoryLotStatus.Quarantined)
                        return Result<GoodsReceiptView>.Fail(Errors.Conflict($"Lot '{lotNumber}' is {existing.Status} and cannot receive new stock."));
                    if (existing.ExpiryDate.HasValue && li.ExpiryDate.HasValue
                        && (existing.ExpiryDate.Value != li.ExpiryDate.Value || existing.ExpiryDate.Value < Today(clock)))
                        return Result<GoodsReceiptView>.Fail(Errors.Conflict("Existing lot expiry does not match this receipt."));
                    if ((existing.ManufacturerLot ?? "") != (Blank(li.ManufacturerLot) ?? "")
                        && !string.IsNullOrWhiteSpace(li.ManufacturerLot))
                        return Result<GoodsReceiptView>.Fail(Errors.Conflict("Existing lot manufacturer lot differs from this receipt."));
                }
            }
            lines.Add(new GoodsReceiptLine
            {
                LineId = Guid.NewGuid(), OrgId = ctx.OrgId, ReceiptId = Guid.Empty, LineNumber = lineNumber,
                ItemId = item.ItemId, VariantId = li.VariantId, Quantity = li.Quantity, Unit = enteredUnit,
                BaseQuantity = baseQty, ConversionId = conversionId, LotNumber = lotNumber,
                SupplierLot = Blank(li.SupplierLot), ManufacturerLot = Blank(li.ManufacturerLot),
                ManufactureDate = li.ManufactureDate, ExpiryDate = li.ExpiryDate, UnitCost = li.UnitCost,
                Currency = Blank(li.Currency)?.ToUpperInvariant(), DestinationLocationId = destLoc.LocationId,
                IncomingInspectionRequired = inspection,
                InspectionState = inspection ? ReceiptLineInspectionState.AwaitingInspection : ReceiptLineInspectionState.NotRequired,
                Notes = Blank(li.Notes)
            });
        }
        var now = clock.UtcNow;
        var receipt = new GoodsReceipt
        {
            ReceiptId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = receiptLocation.BranchId,
            Reference = reference, SourceType = sourceType, SourceReference = purchaseRef,
            SupplierId = input.SupplierId, SupplierReference = Blank(input.SupplierReference),
            DeliveryReference = Blank(input.DeliveryReference), WarehouseId = input.WarehouseId ?? receiptLocation.WarehouseId,
            LocationId = receiptLocation.LocationId, ReceiptDate = receiptDate, Status = GoodsReceiptStatus.Draft,
            Notes = Blank(input.Notes), OpKey = opKey, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
        };
        await store.AddReceiptAsync(receipt, ct);
        foreach (var line in lines) { line.ReceiptId = receipt.ReceiptId; await store.AddReceiptLineAsync(line, ct); }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<GoodsReceiptView>.Fail(Errors.Conflict("Receipt reference or operation key already exists.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.receipt.created", "goods-receipt", receipt.ReceiptId,
            $"{receipt.Reference};{lines.Count} lines;{receiptLocation.Name}", null, ct);
        await PublishEventAsync(outbox, ctx.OrgId, "inventory.receipt.created", null, "goods-receipt", receipt.ReceiptId, receipt.Reference, ct);
        await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.receipt.approve",
            NotificationEvents.InventoryReceiptCreated, "goods-receipt", receipt.ReceiptId, null, ctx.MembershipId,
            receipt.ReceiptId.ToString("N"), ct);
        return Result<GoodsReceiptView>.Ok(await ToViewAsync(ctx, receipt, ct));
    }

    public async Task<Result<GoodsReceiptView>> SubmitAsync(MembershipContext ctx, Guid receiptId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.receive")) return Result<GoodsReceiptView>.Fail(Errors.Forbidden());
        var row = await store.GetReceiptAsync(receiptId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<GoodsReceiptView>.Fail(Errors.NotFound("goods-receipt", receiptId.ToString()));
        if (row.Status != GoodsReceiptStatus.Draft) return Result<GoodsReceiptView>.Fail(Errors.Conflict("Only a draft receipt can be submitted."));
        row.Status = GoodsReceiptStatus.Receiving; row.SubmittedByMembershipId = ctx.MembershipId; row.SubmittedAtUtc = clock.UtcNow;
        await store.UpdateReceiptAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<GoodsReceiptView>.Fail(Errors.Conflict("Receipt changed concurrently; refresh and retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.receipt.submitted", "goods-receipt", receiptId, row.Reference, null, ct);
        return Result<GoodsReceiptView>.Ok(await ToViewAsync(ctx, row, ct));
    }

    public async Task<Result<GoodsReceiptView>> ReceiveAsync(MembershipContext ctx, Guid receiptId,
        ReceiveGoodsReceiptInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.receive")) return Result<GoodsReceiptView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<GoodsReceiptView>.Fail(writable.Error);
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var row = await store.GetReceiptAsync(receiptId, ct);
            if (row is null || row.OrgId != ctx.OrgId) return Result<GoodsReceiptView>.Fail(Errors.NotFound("goods-receipt", receiptId.ToString()));
            if (row.Status is GoodsReceiptStatus.Draft or GoodsReceiptStatus.Cancelled or GoodsReceiptStatus.Rejected)
                return Result<GoodsReceiptView>.Fail(Errors.Conflict("Receipt must be submitted (Receiving) before stock can be received."));
            var allLines = await store.ListReceiptLinesAsync(ctx.OrgId, receiptId, ct);
            var requested = input.Lines is { Count: > 0 } ? input.Lines : null;
            var now = clock.UtcNow;
            var nowDate = Today(clock);
            var newLots = new List<InventoryLot>();
            var touchedLines = new List<Guid>();
            foreach (var req in requested ?? allLines.Select(l => new ReceiveReceiptLineInput(l.LineId,
                l.BaseQuantity - l.ReceivedQuantity, null, null)).ToList())
            {
                var line = allLines.FirstOrDefault(l => l.LineId == req.LineId);
                if (line is null) return Result<GoodsReceiptView>.Fail(Errors.NotFound("goods-receipt-line", req.LineId.ToString()));
                if (line.InspectionState == ReceiptLineInspectionState.Rejected)
                    return Result<GoodsReceiptView>.Fail(Errors.Conflict("A rejected line cannot receive more stock."));
                if (req.Quantity <= 0) return Result<GoodsReceiptView>.Fail(Errors.Validation("Received quantity must be positive."));
                var itemResult = await RequireItemAsync(items, ctx, line.ItemId, ct);
                if (itemResult.IsFailure) return Result<GoodsReceiptView>.Fail(itemResult.Error);
                var item = itemResult.Value;
                var conv = await ToBaseAsync(conversions, item, req.Quantity, req.Unit ?? line.Unit, nowDate, ct);
                if (conv.IsFailure) return Result<GoodsReceiptView>.Fail(conv.Error);
                var (baseQty, enteredUnit, conversionId) = conv.Value;
                var remaining = line.BaseQuantity - line.ReceivedQuantity;
                if (baseQty > remaining + 0.0001m)
                    return Result<GoodsReceiptView>.Fail(Errors.Validation($"Received quantity exceeds the remaining {remaining:0.####} {item.Unit}."));
                var destId = line.DestinationLocationId ?? row.LocationId;
                var destResult = await RequireLocationAsync(store, locations, ctx, destId, true, ct);
                if (destResult.IsFailure) return Result<GoodsReceiptView>.Fail(destResult.Error);
                var dest = destResult.Value;
                var itemProfile = await store.GetItemProfileAsync(ctx.OrgId, item.ItemId, ct);
                var locProfile = await store.GetLocationProfileAsync(ctx.OrgId, dest.LocationId, ct);
                var compat = StorageCompatibilityError(item, itemProfile, locProfile, dest.Name);
                if (compat is not null) return Result<GoodsReceiptView>.Fail(compat);

                InventoryLot? lot = line.LotId.HasValue ? await lots.GetAsync(line.LotId.Value, ct) : null;
                if (lot is null && !string.IsNullOrWhiteSpace(line.LotNumber))
                {
                    var existing = await lots.GetByNumberAsync(ctx.OrgId, item.ItemId, line.LotNumber, ct);
                    if (existing is not null && existing.LotId != line.LotId) lot = existing;
                }
                if (lot is not null && lot.Status is InventoryLotStatus.Rejected or InventoryLotStatus.Recalled
                    or InventoryLotStatus.Disposed or InventoryLotStatus.Depleted or InventoryLotStatus.AwaitingInspection)
                    return Result<GoodsReceiptView>.Fail(Errors.Conflict($"Lot {lot.LotNumber} is {lot.Status} and cannot receive stock."));
                if (line.LotNumber is null)
                {
                    var lotRequired = item.TrackingMode == InventoryTrackingMode.Lot || settings.RequireBatchTracking;
                    if (lotRequired) return Result<GoodsReceiptView>.Fail(Errors.Validation("A lot number is required."));
                }
                else if (line.LotNumber.Length > 50)
                    return Result<GoodsReceiptView>.Fail(Errors.Validation("Lot number is limited to 50 characters."));
                if (line.ExpiryDate.HasValue && line.ExpiryDate.Value < nowDate)
                    return Result<GoodsReceiptView>.Fail(Errors.Validation("An expired lot cannot be received."));
                if (lot is null && line.LotNumber is not null)
                {
                    lot = new InventoryLot
                    {
                        LotId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = item.ItemId,
                        LotNumber = line.LotNumber, SupplierLot = line.SupplierLot, ManufacturerLot = line.ManufacturerLot,
                        SupplierId = row.SupplierId, VariantId = line.VariantId, SourceReceiptLineId = line.LineId,
                        Status = line.IncomingInspectionRequired ? InventoryLotStatus.AwaitingInspection : InventoryLotStatus.Accepted,
                        InspectionRequired = line.IncomingInspectionRequired, ManufactureDate = line.ManufactureDate,
                        ExpiryDate = line.ExpiryDate, ReceivedAtUtc = now, InitialLocationId = dest.LocationId,
                        Notes = line.Notes, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
                    };
                    await lots.AddAsync(lot, ct);
                    newLots.Add(lot);
                }
                else if (lot is not null)
                {
                    if (line.VariantId.HasValue && lot.VariantId.HasValue && line.VariantId != lot.VariantId)
                        return Result<GoodsReceiptView>.Fail(Errors.Conflict("Existing lot belongs to a different variant."));
                    lot.SupplierLot ??= line.SupplierLot;
                    lot.ManufacturerLot ??= line.ManufacturerLot;
                    lot.SupplierId ??= row.SupplierId;
                    lot.ExpiryDate ??= line.ExpiryDate;
                    lot.VariantId ??= line.VariantId;
                    await lots.UpdateAsync(lot, ct);
                }
                var movement = new StockMovement
                {
                    MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = item.ItemId, LocationId = dest.LocationId,
                    Type = StockMovementType.Receipt, Quantity = baseQty, Unit = item.Unit,
                    EnteredQuantity = req.Quantity, EnteredUnit = enteredUnit, ConversionId = conversionId,
                    Lot = lot?.LotNumber, LotId = lot?.LotId, GoodsReceiptLineId = line.LineId,
                    ExpiryDate = line.ExpiryDate, UnitCost = line.UnitCost, Currency = line.Currency,
                    Reference = row.Reference, Reason = req.Note ?? line.Notes,
                    OpKey = $"grn-receive:{line.LineId:N}:{line.ReceivedQuantity:0.####}:{baseQty:0.####}",
                    ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
                };
                await movements.AddAsync(movement, ct);
                line.ReceivedQuantity += baseQty;
                line.LotId = lot?.LotId;
                if (!line.IncomingInspectionRequired)
                {
                    line.InspectionState = ReceiptLineInspectionState.NotRequired;
                    line.AcceptedQuantity += baseQty;
                }
                else if (line.InspectionState != ReceiptLineInspectionState.Accepted)
                {
                    line.InspectionState = ReceiptLineInspectionState.AwaitingInspection;
                }
                if (lot is not null) lot.ReceiptMovementId ??= movement.MovementId;
                await store.UpdateReceiptLineAsync(line, ct);
                if (!touchedLines.Contains(line.LineId)) touchedLines.Add(line.LineId);
            }
            if (row.ReceivedByMembershipId is null)
            {
                row.ReceivedByMembershipId = ctx.MembershipId; row.ReceivedAtUtc = now;
            }
            row.Status = ComputeStatus(allLines);
            await store.UpdateReceiptAsync(row, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException)
            {
                /* transaction rolls back on dispose */
                return Result<GoodsReceiptView>.Fail(Errors.Conflict("Receipt changed concurrently; refresh and retry."));
            }
            await tx.CommitAsync(ct);
            await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.receipt.received", "goods-receipt", receiptId,
                $"{row.Reference};lines={touchedLines.Count};status={row.Status}", null, ct);
            await PublishEventAsync(outbox, ctx.OrgId, "inventory.receipt.received", null, "goods-receipt", receiptId, row.Reference, ct);
            foreach (var lot in newLots)
            {
                await PublishEventAsync(outbox, ctx.OrgId, "inventory.batch.created", null, "inventory-lot", lot.LotId, lot.LotNumber, ct);
                await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.batch.manage",
                    NotificationEvents.InventoryBatchCreated, "inventory-lot", lot.LotId, null, ctx.MembershipId,
                    lot.LotId.ToString("N"), ct);
            }
            if (row.Status == GoodsReceiptStatus.AwaitingInspection)
                await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.receipt.approve",
                    NotificationEvents.InventoryReceiptAwaitingInspection, "goods-receipt", receiptId, null,
                    ctx.MembershipId, receiptId.ToString("N"), ct);
            if (row.Status == GoodsReceiptStatus.Accepted)
                await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.receive",
                    NotificationEvents.InventoryReceiptAccepted, "goods-receipt", receiptId, null,
                    ctx.MembershipId, receiptId.ToString("N"), ct);
            return Result<GoodsReceiptView>.Ok(await ToViewAsync(ctx, row, ct));
        }
        finally { await tx.DisposeAsync(); }
    }

    public async Task<Result<GoodsReceiptView>> DecideLineAsync(MembershipContext ctx, Guid receiptId,
        ReceiptLineDecisionInput input, bool accept, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.receipt.approve") && !ctx.Has("quality.inspect"))
            return Result<GoodsReceiptView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<GoodsReceiptView>.Fail(writable.Error);
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var row = await store.GetReceiptAsync(receiptId, ct);
            if (row is null || row.OrgId != ctx.OrgId) return Result<GoodsReceiptView>.Fail(Errors.NotFound("goods-receipt", receiptId.ToString()));
            if (row.Status is GoodsReceiptStatus.Draft or GoodsReceiptStatus.Cancelled or GoodsReceiptStatus.Receiving)
                return Result<GoodsReceiptView>.Fail(Errors.Conflict("Receipt has no received stock awaiting inspection."));
            var lines = await store.ListReceiptLinesAsync(ctx.OrgId, receiptId, ct);
            var line = lines.FirstOrDefault(l => l.LineId == input.LineId);
            if (line is null) return Result<GoodsReceiptView>.Fail(Errors.NotFound("goods-receipt-line", input.LineId.ToString()));
            if (!line.IncomingInspectionRequired) return Result<GoodsReceiptView>.Fail(Errors.Conflict("This line does not require incoming inspection."));
            if (line.InspectionState is ReceiptLineInspectionState.Accepted or ReceiptLineInspectionState.Rejected)
                return Result<GoodsReceiptView>.Fail(Errors.Conflict($"Line is already {line.InspectionState}."));
            if (line.ReceivedQuantity <= 0)
                return Result<GoodsReceiptView>.Fail(Errors.Conflict("Line has no received stock to decide."));
            var note = Blank(input.Note);
            if (!accept && (note is null || note.Length < 3))
                return Result<GoodsReceiptView>.Fail(Errors.Validation("Rejecting a receipt line requires a reason (min 3 characters)."));
            if (note is { Length: > 1000 }) return Result<GoodsReceiptView>.Fail(Errors.Validation("Inspection note is limited to 1000 characters."));
            var lot = line.LotId.HasValue ? await lots.GetAsync(line.LotId.Value, ct) : null;
            if (accept)
            {
                if (lot is not null)
                {
                    if (lot.Status is InventoryLotStatus.Recalled or InventoryLotStatus.Disposed or InventoryLotStatus.Rejected)
                        return Result<GoodsReceiptView>.Fail(Errors.Conflict($"Lot {lot.LotNumber} is {lot.Status} and cannot be accepted."));
                    if ((await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.InventoryLot, lot.LotId, ct)).Count > 0)
                        return Result<GoodsReceiptView>.Fail(Errors.Conflict("Release the active quality hold through the Quality workflow before accepting the lot."));
                    lot.Status = InventoryLotStatus.Accepted;
                    await lots.UpdateAsync(lot, ct);
                }
                line.InspectionState = ReceiptLineInspectionState.Accepted;
                line.AcceptedQuantity = line.ReceivedQuantity;
                line.RejectedQuantity = 0m;
                line.InspectionReference = Blank(input.InspectionReference) ?? line.InspectionReference;
                if (note is not null) line.Notes = AppendNote(line.Notes, note);
                await store.UpdateReceiptLineAsync(line, ct);
                row.ApprovedByMembershipId ??= ctx.MembershipId; row.ApprovedAtUtc ??= clock.UtcNow;
                await store.UpdateReceiptAsync(row, ct);
                row.Status = ComputeStatus(lines);
                await uow.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.receipt-line.accepted", "goods-receipt", receiptId,
                    $"{row.Reference};line={line.LineId};qty={line.ReceivedQuantity:0.####}", note, ct);
                await PublishEventAsync(outbox, ctx.OrgId, "inventory.receipt.accepted", null, "goods-receipt", receiptId, row.Reference, ct);
                await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.receive",
                    NotificationEvents.InventoryReceiptAccepted, "goods-receipt", receiptId, null, ctx.MembershipId,
                    $"{receiptId:N}:{line.LineId:N}", ct);
                if (lot is not null)
                    await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.batch.manage",
                        NotificationEvents.InventoryBatchReleased, "inventory-lot", lot.LotId, null, ctx.MembershipId,
                        $"{lot.LotId:N}:receipt", ct);
            }
            else
            {
                if (lot is not null)
                {
                    if (lot.Status is InventoryLotStatus.Disposed or InventoryLotStatus.Recalled)
                        return Result<GoodsReceiptView>.Fail(Errors.Conflict($"Lot {lot.LotNumber} is {lot.Status}."));
                    lot.Status = InventoryLotStatus.Rejected;
                    lot.Notes = AppendNote(lot.Notes, $"Receipt rejected: {note}");
                    await lots.UpdateAsync(lot, ct);
                }
                line.InspectionState = ReceiptLineInspectionState.Rejected;
                line.RejectedQuantity = line.ReceivedQuantity;
                line.AcceptedQuantity = 0m;
                line.InspectionReference = Blank(input.InspectionReference) ?? line.InspectionReference;
                line.Notes = AppendNote(line.Notes, $"Rejected: {note}");
                await store.UpdateReceiptLineAsync(line, ct);
                row.ApprovedByMembershipId ??= ctx.MembershipId; row.ApprovedAtUtc ??= clock.UtcNow;
                row.Status = ComputeStatus(lines);
                await store.UpdateReceiptAsync(row, ct);
                await uow.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.receipt-line.rejected", "goods-receipt", receiptId,
                    $"{row.Reference};line={line.LineId};qty={line.ReceivedQuantity:0.####}", note, ct);
                await PublishEventAsync(outbox, ctx.OrgId, "inventory.receipt.rejected", null, "goods-receipt", receiptId, row.Reference, ct);
                await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.receive",
                    NotificationEvents.InventoryReceiptRejected, "goods-receipt", receiptId, null, ctx.MembershipId,
                    $"{receiptId:N}:{line.LineId:N}", ct);
                if (lot is not null)
                    await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.batch.manage",
                        NotificationEvents.InventoryBatchQuarantined, "inventory-lot", lot.LotId, null, ctx.MembershipId,
                        $"{lot.LotId:N}:receipt-rejected", ct);
            }
            return Result<GoodsReceiptView>.Ok(await ToViewAsync(ctx, row, ct));
        }
        catch (ConcurrencyConflictException)
        {
            /* transaction rolls back on dispose */
            return Result<GoodsReceiptView>.Fail(Errors.Conflict("Receipt changed concurrently; refresh and retry."));
        }
        finally { await tx.DisposeAsync(); }
    }

    private static GoodsReceiptStatus ComputeStatus(IReadOnlyList<GoodsReceiptLine> lines)
    {
        if (lines.Count == 0) return GoodsReceiptStatus.Draft;
        var anyReceived = lines.Any(l => l.ReceivedQuantity > 0);
        if (!anyReceived) return GoodsReceiptStatus.Receiving;
        var allReceived = lines.All(l => l.ReceivedQuantity + 0.0001m >= l.BaseQuantity);
        if (!allReceived) return GoodsReceiptStatus.PartiallyReceived;
        if (lines.Any(l => l.InspectionState == ReceiptLineInspectionState.AwaitingInspection))
            return GoodsReceiptStatus.AwaitingInspection;
        var accepted = lines.Sum(l => l.AcceptedQuantity);
        var rejected = lines.Sum(l => l.RejectedQuantity);
        if (rejected > 0 && accepted <= 0) return GoodsReceiptStatus.Rejected;
        if (rejected > 0 && lines.Any(l => l.InspectionState == ReceiptLineInspectionState.Rejected)) return GoodsReceiptStatus.PartiallyRejected;
        if (accepted > 0 && rejected == 0 && lines.All(l => l.InspectionState is ReceiptLineInspectionState.Accepted or ReceiptLineInspectionState.NotRequired))
            return GoodsReceiptStatus.Accepted;
        return GoodsReceiptStatus.AwaitingInspection;
    }

    private async Task<GoodsReceiptView> ToViewAsync(MembershipContext ctx, GoodsReceipt row, CancellationToken ct)
    {
        var lines = await store.ListReceiptLinesAsync(ctx.OrgId, row.ReceiptId, ct);
        var location = await locations.GetAsync(row.LocationId, ct);
        var lineViews = new List<GoodsReceiptLineView>();
        foreach (var l in lines)
        {
            var item = await items.GetAsync(l.ItemId, ct);
            InventoryLot? lot = l.LotId.HasValue ? await lots.GetAsync(l.LotId.Value, ct) : null;
            lineViews.Add(new GoodsReceiptLineView(l.LineId, l.LineNumber, l.ItemId, item?.Sku ?? "?", item?.Name ?? "?",
                l.Unit, l.VariantId, l.Quantity, l.ReceivedQuantity, l.AcceptedQuantity, l.RejectedQuantity,
                l.BaseQuantity, l.LotNumber, l.SupplierLot, l.ManufacturerLot, l.ManufactureDate, l.ExpiryDate,
                l.UnitCost, l.Currency, l.DestinationLocationId, l.IncomingInspectionRequired,
                l.InspectionState.ToString(), l.LotId, lot?.Status.ToString(), l.InspectionReference, l.Notes));
        }
        return new GoodsReceiptView(row.ReceiptId, row.Reference, row.SourceType, row.SourceReference, row.SupplierId,
            row.SupplierReference, row.DeliveryReference, row.WarehouseId, row.LocationId, location?.Name ?? "?",
            row.ReceiptDate, row.Status.ToString(), row.Notes, row.CreatedAtUtc,
            await store.GetMemberNameAsync(ctx.OrgId, row.CreatedByMembershipId, ct), row.SubmittedAtUtc,
            row.ReceivedAtUtc, row.ApprovedAtUtc, lineViews, RowVersionCodec.ToToken(row.RowVersion));
    }
}
