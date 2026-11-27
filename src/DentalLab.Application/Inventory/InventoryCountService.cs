// Phase 33 Stage 6: cycle count application service. A count is a physical
// observation workflow; only an approved variance posts an Adjust movement.
// The ledger remains the sole owner of quantities.

using System.Data;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Inventory;

public sealed class InventoryCountService(
    IInventoryItemStore items,
    IStockLocationStore locations,
    IStockMovementStore movements,
    IInventoryLotStore lots,
    IInventoryCountStore counts,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    public async Task<Result<InventoryCountDetails>> CreateCountAsync(
        MembershipContext ctx, Guid locationId, Guid? itemId, Guid? lotId, bool blindCount,
        string? notes, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.count.perform")) return Result<InventoryCountDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InventoryCountDetails>.Fail(writable.Error);

        var location = await locations.GetAsync(locationId, ct);
        if (location is null || location.OrgId != ctx.OrgId)
            return Result<InventoryCountDetails>.Fail(Errors.NotFound("stock-location", locationId.ToString()));
        if (!location.IsActive)
            return Result<InventoryCountDetails>.Fail(Errors.Validation("Counts require an active location."));

        InventoryItem? item = null;
        InventoryLot? lot = null;
        if (lotId.HasValue)
        {
            if (!itemId.HasValue)
                return Result<InventoryCountDetails>.Fail(Errors.Validation("A lot count requires an item."));
            lot = await lots.GetAsync(lotId.Value, ct);
            if (lot is null || lot.OrgId != ctx.OrgId || lot.ItemId != itemId.Value)
                return Result<InventoryCountDetails>.Fail(Errors.NotFound("lot", lotId.Value.ToString()));
        }
        if (itemId.HasValue)
        {
            item = await items.GetAsync(itemId.Value, ct);
            if (item is null || item.OrgId != ctx.OrgId)
                return Result<InventoryCountDetails>.Fail(Errors.NotFound("inventory-item", itemId.Value.ToString()));
        }
        notes = Blank(notes);
        if (notes is not null && notes.Length > 1000)
            return Result<InventoryCountDetails>.Fail(Errors.Validation("Count notes are limited to 1000 characters."));

        var snapshot = await movements.PhysicalQuantitiesAsync(ctx.OrgId, locationId, itemId, lotId, ct);
        if (snapshot.Count == 0)
            return Result<InventoryCountDetails>.Fail(Errors.Validation(
                "No physical stock exists in this scope; nothing to count."));

        var now = clock.UtcNow;
        var session = new InventoryCountSession
        {
            CountId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = location.BranchId,
            LocationId = locationId, ItemId = itemId, LotId = lotId,
            Scope = lotId.HasValue ? InventoryCountScope.Lot
                : itemId.HasValue ? InventoryCountScope.Item : InventoryCountScope.Location,
            BlindCount = blindCount, Status = InventoryCountStatus.Draft,
            Notes = notes, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
        };
        await counts.AddAsync(session, ct);
        foreach (var row in snapshot)
        {
            var rowItem = item ?? await items.GetAsync(row.ItemId, ct);
            if (rowItem is null) continue;
            await counts.AddLineAsync(new InventoryCountLine
            {
                LineId = Guid.NewGuid(), OrgId = ctx.OrgId, CountId = session.CountId,
                ItemId = row.ItemId, LotId = row.LotId, LocationId = locationId,
                ExpectedQuantity = row.Quantity, Unit = rowItem.Unit
            }, ct);
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<InventoryCountDetails>.Fail(Errors.Conflict("Count state changed; refresh and retry.")); }

        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.count-created",
            "inventory-count", session.CountId.ToString(), "success",
            detail: $"{snapshot.Count} lines at {location.Name}", ct: ct);
        return await GetCountAsync(ctx, session.CountId, ct);
    }

    public async Task<Result<InventoryCountDetails>> StartCountAsync(
        MembershipContext ctx, Guid countId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.count.perform")) return Result<InventoryCountDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InventoryCountDetails>.Fail(writable.Error);
        var session = await counts.GetAsync(countId, ct);
        if (session is null || session.OrgId != ctx.OrgId)
            return Result<InventoryCountDetails>.Fail(Errors.NotFound("inventory-count", countId.ToString()));
        if (session.Status != InventoryCountStatus.Draft)
            return Result<InventoryCountDetails>.Fail(Errors.Conflict("Only a draft count can be started."));

        session.Status = InventoryCountStatus.Counting;
        session.StartedAtUtc = clock.UtcNow;
        await counts.UpdateAsync(session, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.count-started",
            "inventory-count", countId.ToString(), "success", ct: ct);
        return await GetCountAsync(ctx, countId, ct);
    }

    public async Task<Result<InventoryCountDetails>> RecordLineAsync(
        MembershipContext ctx, Guid countId, Guid lineId, decimal countedQuantity,
        string? reason, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.count.perform")) return Result<InventoryCountDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InventoryCountDetails>.Fail(writable.Error);
        if (countedQuantity < 0)
            return Result<InventoryCountDetails>.Fail(Errors.Validation("Counted quantity cannot be negative."));
        reason = Blank(reason);
        if (reason is not null && reason.Length > 500)
            return Result<InventoryCountDetails>.Fail(Errors.Validation("Count reason is limited to 500 characters."));

        var session = await counts.GetAsync(countId, ct);
        if (session is null || session.OrgId != ctx.OrgId)
            return Result<InventoryCountDetails>.Fail(Errors.NotFound("inventory-count", countId.ToString()));
        if (session.Status != InventoryCountStatus.Counting)
            return Result<InventoryCountDetails>.Fail(Errors.Conflict("Count lines can only be recorded while counting."));
        var line = await counts.GetLineAsync(ctx.OrgId, countId, lineId, ct);
        if (line is null)
            return Result<InventoryCountDetails>.Fail(Errors.NotFound("inventory-count-line", lineId.ToString()));

        line.CountedQuantity = countedQuantity;
        line.Variance = countedQuantity - line.ExpectedQuantity;
        line.Reason = reason;
        line.CountedByMembershipId = ctx.MembershipId;
        line.CountedAtUtc = clock.UtcNow;
        await counts.UpdateLineAsync(line, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<InventoryCountDetails>.Fail(Errors.Conflict("Count line changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.count-line-recorded",
            "inventory-count", countId.ToString(), "success",
            detail: $"{countedQuantity:0.####} {line.Unit}", ct: ct);
        return await GetCountAsync(ctx, countId, ct);
    }

    public async Task<Result<InventoryCountDetails>> SubmitCountAsync(
        MembershipContext ctx, Guid countId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.count.perform")) return Result<InventoryCountDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InventoryCountDetails>.Fail(writable.Error);
        var session = await counts.GetAsync(countId, ct);
        if (session is null || session.OrgId != ctx.OrgId)
            return Result<InventoryCountDetails>.Fail(Errors.NotFound("inventory-count", countId.ToString()));
        if (session.Status != InventoryCountStatus.Counting)
            return Result<InventoryCountDetails>.Fail(Errors.Conflict("Only a counting session can be submitted."));
        var lines = await counts.ListLinesAsync(ctx.OrgId, countId, ct);
        var uncounted = lines.Count(l => !l.CountedQuantity.HasValue);
        if (uncounted > 0)
            return Result<InventoryCountDetails>.Fail(Errors.Validation(
                $"{uncounted} count line(s) are still uncounted."));

        session.Status = InventoryCountStatus.Review;
        session.SubmittedAtUtc = clock.UtcNow;
        await counts.UpdateAsync(session, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.count-submitted",
            "inventory-count", countId.ToString(), "success", ct: ct);
        return await GetCountAsync(ctx, countId, ct);
    }

    public async Task<Result<InventoryCountDetails>> ApproveCountAsync(
        MembershipContext ctx, Guid countId, string? note, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.count.approve")) return Result<InventoryCountDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InventoryCountDetails>.Fail(writable.Error);
        note = Blank(note);
        if (note is not null && note.Length > 500)
            return Result<InventoryCountDetails>.Fail(Errors.Validation("Approval note is limited to 500 characters."));

        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var session = await counts.GetAsync(countId, ct);
        if (session is null || session.OrgId != ctx.OrgId)
            return Result<InventoryCountDetails>.Fail(Errors.NotFound("inventory-count", countId.ToString()));
        if (session.Status != InventoryCountStatus.Review)
            return Result<InventoryCountDetails>.Fail(Errors.Conflict("Only a submitted count can be approved."));
        var lines = await counts.ListLinesAsync(ctx.OrgId, countId, ct);
        if (lines.Count == 0)
            return Result<InventoryCountDetails>.Fail(Errors.Validation("The count has no lines."));
        // A variance is an unaudited correction unless someone explains it: require a
        // reason on every non-zero line, or an explicit approval note covering it.
        if (lines.Any(l => l.CountedQuantity.HasValue
                && l.CountedQuantity.Value != l.ExpectedQuantity
                && string.IsNullOrWhiteSpace(l.Reason)
                && note is null))
            return Result<InventoryCountDetails>.Fail(Errors.Validation(
                "Every non-zero variance needs a reason before the count can be approved."));

        // Live operations during counting: if the ledger moved after the snapshot,
        // the count is stale. Never silently adjust to an old expected quantity.
        var currentRows = await movements.PhysicalQuantitiesAsync(ctx.OrgId, session.LocationId, null, null, ct);
        var current = currentRows.ToDictionary(r => (r.ItemId, r.LotId), r => r.Quantity);
        foreach (var line in lines)
        {
            current.TryGetValue((line.ItemId, line.LotId), out var currentQty);
            if (currentQty != line.ExpectedQuantity)
                return Result<InventoryCountDetails>.Fail(Errors.Conflict(
                    "Stock changed at this location after the count snapshot. Start a new count; no adjustment was posted."));
        }

        var now = clock.UtcNow;
        foreach (var line in lines)
        {
            var counted = line.CountedQuantity!.Value;
            var variance = counted - line.ExpectedQuantity;
            line.Variance = variance;
            await counts.UpdateLineAsync(line, ct);
            if (variance == 0) continue;
            var item = await items.GetAsync(line.ItemId, ct);
            if (item is null || item.OrgId != ctx.OrgId)
                return Result<InventoryCountDetails>.Fail(Errors.NotFound("inventory-item", line.ItemId.ToString()));
            InventoryLot? lot = line.LotId.HasValue ? await lots.GetAsync(line.LotId.Value, ct) : null;
            var reason = $"Cycle count {session.CountId:N}: {line.Reason ?? note ?? "approved variance"}";
            if (reason.Length > 1000) reason = reason[..1000];
            var movement = new StockMovement
            {
                MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = line.ItemId,
                LocationId = session.LocationId, Type = StockMovementType.Adjust,
                Quantity = variance, Unit = item.Unit, Lot = lot?.LotNumber, LotId = line.LotId,
                ExpiryDate = lot?.ExpiryDate, Reason = reason,
                Reference = $"COUNT-{session.CountId:N}", OpKey = $"count-line-{line.LineId:N}",
                ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
            };
            await movements.AddAsync(movement, ct);
            line.AdjustmentMovementId = movement.MovementId;
            await counts.UpdateLineAsync(line, ct);
        }
        session.Status = InventoryCountStatus.Completed;
        session.CompletedAtUtc = now;
        session.CompletedByMembershipId = ctx.MembershipId;
        await counts.UpdateAsync(session, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<InventoryCountDetails>.Fail(Errors.Conflict("Count changed concurrently; refresh and retry.")); }
        await tx.CommitAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.count-approved",
            "inventory-count", countId.ToString(), "success",
            reason: note, detail: $"{lines.Count} lines", ct: ct);
        return await GetCountAsync(ctx, countId, ct);
    }

    public async Task<Result<InventoryCountDetails>> CancelCountAsync(
        MembershipContext ctx, Guid countId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.count.perform")) return Result<InventoryCountDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InventoryCountDetails>.Fail(writable.Error);
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 500)
            return Result<InventoryCountDetails>.Fail(Errors.Validation("A cancellation reason of 3-500 characters is required."));
        var session = await counts.GetAsync(countId, ct);
        if (session is null || session.OrgId != ctx.OrgId)
            return Result<InventoryCountDetails>.Fail(Errors.NotFound("inventory-count", countId.ToString()));
        if (session.Status is InventoryCountStatus.Completed or InventoryCountStatus.Cancelled)
            return Result<InventoryCountDetails>.Fail(Errors.Conflict($"Count is already {session.Status}."));
        session.Status = InventoryCountStatus.Cancelled;
        await counts.UpdateAsync(session, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "inventory.count-cancelled",
            "inventory-count", countId.ToString(), "success", reason: reason, ct: ct);
        return await GetCountAsync(ctx, countId, ct);
    }

    public async Task<Result<InventoryCountDetails>> GetCountAsync(
        MembershipContext ctx, Guid countId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<InventoryCountDetails>.Fail(Errors.Forbidden());
        var session = await counts.GetAsync(countId, ct);
        if (session is null || session.OrgId != ctx.OrgId)
            return Result<InventoryCountDetails>.Fail(Errors.NotFound("inventory-count", countId.ToString()));
        return Result<InventoryCountDetails>.Ok(await ToDetailsAsync(ctx, session, ct));
    }

    public async Task<Result<(IReadOnlyList<InventoryCountSummary> Items, int Total)>> SearchCountsAsync(
        MembershipContext ctx, string? status, Guid? locationId, int page, int pageSize,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read"))
            return Result<(IReadOnlyList<InventoryCountSummary>, int)>.Fail(Errors.Forbidden());
        if (!string.IsNullOrWhiteSpace(status)
            && !Enum.TryParse<InventoryCountStatus>(status, true, out _))
            return Result<(IReadOnlyList<InventoryCountSummary>, int)>.Fail(Errors.Validation("Unknown count status."));
        var result = await counts.SearchAsync(ctx.OrgId, status, locationId,
            page <= 0 ? 1 : page, pageSize is < 1 or > 200 ? 25 : pageSize, ct);
        var output = new List<InventoryCountSummary>();
        foreach (var session in result.Items) output.Add(await ToSummaryAsync(ctx, session, ct));
        return Result<(IReadOnlyList<InventoryCountSummary>, int)>.Ok((output, result.Total));
    }

    private async Task<InventoryCountSummary> ToSummaryAsync(
        MembershipContext ctx, InventoryCountSession session, CancellationToken ct)
    {
        var location = await locations.GetAsync(session.LocationId, ct);
        var item = session.ItemId.HasValue ? await items.GetAsync(session.ItemId.Value, ct) : null;
        var lot = session.LotId.HasValue ? await lots.GetAsync(session.LotId.Value, ct) : null;
        var lines = await counts.ListLinesAsync(ctx.OrgId, session.CountId, ct);
        return new InventoryCountSummary(session.CountId, session.BranchId, session.LocationId,
            location?.Name ?? "?", session.ItemId,
            item is not null && item.OrgId == ctx.OrgId ? item.Sku : null,
            item is not null && item.OrgId == ctx.OrgId ? item.Name : null,
            session.LotId, lot?.LotNumber, session.Scope.ToString(), session.BlindCount,
            session.Status.ToString(), session.Notes, session.CreatedByMembershipId,
            session.CreatedAtUtc, session.StartedAtUtc, session.SubmittedAtUtc,
            session.CompletedAtUtc, lines.Count, lines.Count(l => l.CountedQuantity.HasValue));
    }

    private async Task<InventoryCountDetails> ToDetailsAsync(
        MembershipContext ctx, InventoryCountSession session, CancellationToken ct)
    {
        var location = await locations.GetAsync(session.LocationId, ct);
        var item = session.ItemId.HasValue ? await items.GetAsync(session.ItemId.Value, ct) : null;
        var lot = session.LotId.HasValue ? await lots.GetAsync(session.LotId.Value, ct) : null;
        var hideExpected = session.BlindCount
            && session.Status is InventoryCountStatus.Draft or InventoryCountStatus.Counting;
        var lines = await counts.ListLinesAsync(ctx.OrgId, session.CountId, ct);
        var output = new List<InventoryCountLineDetails>();
        foreach (var line in lines)
        {
            var lineItem = item?.ItemId == line.ItemId ? item : await items.GetAsync(line.ItemId, ct);
            var lineLot = line.LotId.HasValue ? await lots.GetAsync(line.LotId.Value, ct) : null;
            output.Add(new InventoryCountLineDetails(line.LineId, line.ItemId,
                lineItem?.Sku ?? "?", lineItem?.Name ?? "?", line.LotId, lineLot?.LotNumber,
                hideExpected ? null : line.ExpectedQuantity,
                line.CountedQuantity,
                hideExpected ? null : line.Variance,
                line.Unit, line.Reason, line.CountedByMembershipId, line.CountedAtUtc,
                line.AdjustmentMovementId));
        }
        return new InventoryCountDetails(session.CountId, session.BranchId, session.LocationId,
            location?.Name ?? "?", session.ItemId,
            item is not null && item.OrgId == ctx.OrgId ? item.Sku : null,
            item is not null && item.OrgId == ctx.OrgId ? item.Name : null,
            session.LotId, lot?.LotNumber, session.Scope.ToString(), session.BlindCount,
            session.Status.ToString(), session.Notes, session.CreatedByMembershipId,
            session.CreatedAtUtc, session.StartedAtUtc, session.SubmittedAtUtc,
            session.CompletedAtUtc, hideExpected, output, clock.UtcNow);
    }
}
