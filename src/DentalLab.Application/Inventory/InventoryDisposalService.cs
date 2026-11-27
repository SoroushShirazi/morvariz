// Phase 33: authorized lot disposal. The only stock effect is one negative
// Waste movement in the existing ledger; the disposal record preserves reason,
// process reference, actor and movement link.

using System.Data;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Inventory;

public sealed class InventoryDisposalService(
    IInventoryItemStore items,
    IStockLocationStore locations,
    IStockMovementStore movements,
    IReservationStore reservations,
    IInventoryLotStore lots,
    IInventoryUnitConversionStore conversions,
    IInventoryDisposalStore disposals,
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

    private async Task<Result<decimal>> ToBaseAsync(InventoryItem item, decimal quantity,
        string? unit, CancellationToken ct)
    {
        if (quantity <= 0) return Result<decimal>.Fail(Errors.Validation("Quantity must be positive."));
        var entered = UnitsOfMeasure.Normalize(unit);
        if (entered.Length == 0) entered = item.Unit;
        if (!UnitsOfMeasure.IsSupported(entered))
            return Result<decimal>.Fail(Errors.Validation("Unknown unit of measure."));
        if (entered == item.Unit) return Result<decimal>.Ok(quantity);
        var forward = await conversions.FindApprovedAsync(item.OrgId, item.ItemId, entered,
            item.Unit, Today(clock), ct);
        if (forward is not null)
        {
            var value = quantity * forward.Factor;
            return decimal.Round(value, 4) == value
                ? Result<decimal>.Ok(value)
                : Result<decimal>.Fail(Errors.Validation("Conversion produces more than four decimal places."));
        }
        var inverse = await conversions.FindApprovedAsync(item.OrgId, item.ItemId, item.Unit,
            entered, Today(clock), ct);
        if (inverse is null || inverse.Factor <= 0)
            return Result<decimal>.Fail(Errors.Validation(
                $"No approved conversion from '{entered}' to base unit '{item.Unit}' exists."));
        var divided = quantity / inverse.Factor;
        return decimal.Round(divided, 4) == divided
            ? Result<decimal>.Ok(divided)
            : Result<decimal>.Fail(Errors.Validation("Conversion produces more than four decimal places."));
    }

    public async Task<Result<InventoryDisposalDetails>> DisposeAsync(
        MembershipContext ctx, Guid lotId, Guid locationId, decimal quantity, string? unit,
        string reason, string? processReference, string? notes, string? opKey,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.adjust")) return Result<InventoryDisposalDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InventoryDisposalDetails>.Fail(writable.Error);
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000)
            return Result<InventoryDisposalDetails>.Fail(Errors.Validation(
                "A disposal reason of 3-1000 characters is required."));
        processReference = Blank(processReference);
        if (processReference is not null && processReference.Length > 100)
            return Result<InventoryDisposalDetails>.Fail(Errors.Validation(
                "Process reference is limited to 100 characters."));
        notes = Blank(notes);
        if (notes is not null && notes.Length > 1000)
            return Result<InventoryDisposalDetails>.Fail(Errors.Validation("Notes are limited to 1000 characters."));
        opKey = Blank(opKey);
        if (opKey is not null && opKey.Length > 100)
            return Result<InventoryDisposalDetails>.Fail(Errors.Validation("Operation key is limited to 100 characters."));
        if (opKey is not null)
        {
            var replay = await disposals.FindByOpKeyAsync(ctx.OrgId, opKey, ct);
            if (replay is not null) return Result<InventoryDisposalDetails>.Ok(await ToDetailsAsync(ctx, replay, ct));
        }

        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var lot = await lots.GetAsync(lotId, ct);
        if (lot is null || lot.OrgId != ctx.OrgId)
            return Result<InventoryDisposalDetails>.Fail(Errors.NotFound("lot", lotId.ToString()));
        if (lot.Status == InventoryLotStatus.Disposed)
            return Result<InventoryDisposalDetails>.Fail(Errors.Conflict("This lot is already disposed."));
        var item = await items.GetAsync(lot.ItemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result<InventoryDisposalDetails>.Fail(Errors.NotFound("inventory-item", lot.ItemId.ToString()));
        var location = await locations.GetAsync(locationId, ct);
        if (location is null || location.OrgId != ctx.OrgId || !location.IsActive)
            return Result<InventoryDisposalDetails>.Fail(Errors.NotFound("stock-location", locationId.ToString()));
        var converted = await ToBaseAsync(item, quantity, unit, ct);
        if (converted.IsFailure) return Result<InventoryDisposalDetails>.Fail(converted.Error);
        var baseQuantity = converted.Value;
        var onHand = await movements.OnHandByLotAsync(ctx.OrgId, lot.LotId, locationId, ct);
        var reserved = await reservations.ReservedTotalForLotAsync(ctx.OrgId, item.ItemId,
            locationId, lot.LotId, ct);
        if (onHand - reserved < baseQuantity)
            return Result<InventoryDisposalDetails>.Fail(Errors.Validation(
                "Disposal quantity exceeds the unreserved stock at this location."));

        var now = clock.UtcNow;
        var movement = new StockMovement
        {
            MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = item.ItemId,
            LocationId = locationId, Type = StockMovementType.Waste, Quantity = -baseQuantity,
            Unit = item.Unit, EnteredQuantity = quantity,
            EnteredUnit = UnitsOfMeasure.Normalize(unit).Length == 0 ? item.Unit : UnitsOfMeasure.Normalize(unit),
            Lot = lot.LotNumber, LotId = lot.LotId, ExpiryDate = lot.ExpiryDate,
            Reason = $"Disposal: {reason}", Reference = processReference, OpKey = opKey,
            ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
        };
        await movements.AddAsync(movement, ct);
        var disposal = new InventoryDisposal
        {
            DisposalId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = item.ItemId,
            LotId = lot.LotId, LocationId = locationId, Quantity = baseQuantity,
            Unit = item.Unit, Reason = reason, ProcessReference = processReference,
            Notes = notes, MovementId = movement.MovementId, OpKey = opKey,
            ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
        };
        await disposals.AddAsync(disposal, ct);
        var totalAfter = await movements.OnHandByLotAsync(ctx.OrgId, lot.LotId, null, ct) - baseQuantity;
        if (totalAfter <= 0)
        {
            lot.Status = InventoryLotStatus.Disposed;
            await lots.UpdateAsync(lot, ct);
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<InventoryDisposalDetails>.Fail(Errors.Conflict("Stock changed concurrently; refresh and retry.")); }
        await tx.CommitAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.lot-disposed",
            "inventory-lot", lot.LotId.ToString(), "success",
            detail: $"{baseQuantity:0.####} {item.Unit} {item.Sku}", reason: reason, ct: ct);
        return Result<InventoryDisposalDetails>.Ok(await ToDetailsAsync(ctx, disposal, ct));
    }

    public async Task<Result<IReadOnlyList<InventoryDisposalDetails>>> ListByLotAsync(
        MembershipContext ctx, Guid lotId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read"))
            return Result<IReadOnlyList<InventoryDisposalDetails>>.Fail(Errors.Forbidden());
        var lot = await lots.GetAsync(lotId, ct);
        if (lot is null || lot.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<InventoryDisposalDetails>>.Fail(Errors.NotFound("lot", lotId.ToString()));
        var rows = await disposals.ListByLotAsync(ctx.OrgId, lotId, 200, ct);
        var output = new List<InventoryDisposalDetails>();
        foreach (var row in rows) output.Add(await ToDetailsAsync(ctx, row, ct));
        return Result<IReadOnlyList<InventoryDisposalDetails>>.Ok(output);
    }

    private async Task<InventoryDisposalDetails> ToDetailsAsync(MembershipContext ctx,
        InventoryDisposal disposal, CancellationToken ct)
    {
        var location = await locations.GetAsync(disposal.LocationId, ct);
        return new InventoryDisposalDetails(disposal.DisposalId, disposal.ItemId, disposal.LotId,
            disposal.LocationId, location?.OrgId == ctx.OrgId ? location.Name : "?",
            disposal.Quantity, disposal.Unit, disposal.Reason, disposal.ProcessReference,
            disposal.Notes, disposal.MovementId, disposal.ActorMembershipId, disposal.CreatedAtUtc);
    }
}
