// G14-S1 equipment registry + maintenance orders (REQ-EQP-01). Machines with
// model/serial/location/status; dated maintenance work with Open→Done|Cancelled
// terminal states; overdue = Open + due before the server date (no invented
// recurrence or SLA). Reads need equipment.read; registry writes need
// equipment.manage; retiring needs equipment.retire; closing orders needs
// maintenance.execute. Every mutation is audited. Cross-org ids are blind 404s.

using DentalLab.Application.Audit;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Equipment.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Files;
using DentalLab.Domain.Organization;
using DomainEquipment = DentalLab.Domain.Equipment.Equipment;

namespace DentalLab.Application.Equipment;

public sealed record EquipmentDetails(
    Guid EquipmentId, string Name, string? Model, string Serial, string? Location,
    string Status, string? StatusReason, DateTimeOffset CreatedAtUtc, Guid CreatedByMembershipId,
    DateTimeOffset? LastCalibrationAt = null, DateOnly? CalibrationDueAt = null, string? CalibrationNote = null);

public sealed record MaintenanceOrderDetails(
    Guid OrderId, Guid EquipmentId, string EquipmentName, string Title, string? Notes,
    DateOnly DueDate, string Status, string? CloseNote, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ClosedAtUtc, Guid CreatedByMembershipId, Guid? ClosedByMembershipId);

public sealed record EquipmentAssetDetails(
    Guid AssetId, string FileName, string ContentType, long SizeBytes,
    DateTimeOffset CreatedAtUtc, int Version);

public sealed class EquipmentService(
    IEquipmentStore equipment,
    IMaintenanceOrderStore orders,
    IEquipmentAssetLinkStore assetLinks,
    IAssetStore assets,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<EquipmentDetails>> RegisterAsync(
        MembershipContext ctx, string name, string? model, string serial,
        string? location, CancellationToken ct = default)
    {
        if (!ctx.Has("equipment.manage")) return Result<EquipmentDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<EquipmentDetails>.Fail(writable.Error);

        name = (name ?? string.Empty).Trim();
        if (name.Length < 1 || name.Length > 200)
            return Result<EquipmentDetails>.Fail(Errors.Validation("Equipment name is required (1-200 characters)."));
        serial = (serial ?? string.Empty).Trim();
        if (serial.Length < 1 || serial.Length > 100)
            return Result<EquipmentDetails>.Fail(Errors.Validation("Serial is required (1-100 characters)."));
        model = string.IsNullOrWhiteSpace(model) ? null : model.Trim();
        if (model is not null && model.Length > 100)
            return Result<EquipmentDetails>.Fail(Errors.Validation("Model is limited to 100 characters."));
        location = string.IsNullOrWhiteSpace(location) ? null : location.Trim();
        if (location is not null && location.Length > 200)
            return Result<EquipmentDetails>.Fail(Errors.Validation("Location is limited to 200 characters."));
        if (await equipment.SerialExistsAsync(ctx.OrgId, serial, null, ct))
            return Result<EquipmentDetails>.Fail(Errors.Conflict("An equipment with this serial already exists."));

        var row = new DomainEquipment
        {
            EquipmentId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Name = name,
            Model = model,
            Serial = serial,
            Location = location,
            Status = EquipmentStatus.Active,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await equipment.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<EquipmentDetails>.Fail(Errors.Conflict("The serial is already registered; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "equipment.registered",
            "equipment", row.EquipmentId.ToString(), "success", detail: $"{name} ({serial})", ct: ct);
        return Result<EquipmentDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<IReadOnlyList<EquipmentDetails>>> ListAsync(
        MembershipContext ctx, Guid? branchId = null, CancellationToken ct = default)
    {
        if (!ctx.Has("equipment.read")) return Result<IReadOnlyList<EquipmentDetails>>.Fail(Errors.Forbidden());
        var branchDenial = BranchScope.ResolveBranchFilter(ctx, branchId, out var effectiveBranch);
        if (branchDenial is not null) return Result<IReadOnlyList<EquipmentDetails>>.Fail(branchDenial);
        var rows = await equipment.ListByOrgAsync(ctx.OrgId, ct, effectiveBranch);
        return Result<IReadOnlyList<EquipmentDetails>>.Ok(
            rows.OrderBy(e => e.Name).Select(ToDetails).ToList());
    }

    public async Task<Result<EquipmentDetails>> GetAsync(
        MembershipContext ctx, Guid equipmentId, CancellationToken ct = default)
    {
        if (!ctx.Has("equipment.read")) return Result<EquipmentDetails>.Fail(Errors.Forbidden());
        var row = await equipment.GetAsync(equipmentId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<EquipmentDetails>.Fail(Errors.NotFound("equipment", equipmentId.ToString()));
        if (!BranchScope.CanAccess(ctx, row.BranchId))
            return Result<EquipmentDetails>.Fail(Errors.NotFound("equipment", equipmentId.ToString()));
        return Result<EquipmentDetails>.Ok(ToDetails(row));
    }

    public async Task<Result> TakeOutOfServiceAsync(
        MembershipContext ctx, Guid equipmentId, string reason, CancellationToken ct = default)
        => await ChangeStatusAsync(ctx, equipmentId, EquipmentStatus.OutOfService,
            reason, requireReason: true, "equipment.taken-out-of-service", ct);

    public async Task<Result> ReturnToServiceAsync(
        MembershipContext ctx, Guid equipmentId, CancellationToken ct = default)
        => await ChangeStatusAsync(ctx, equipmentId, EquipmentStatus.Active,
            null, requireReason: false, "equipment.returned-to-service", ct);

    public async Task<Result> RetireAsync(
        MembershipContext ctx, Guid equipmentId, string? reason, CancellationToken ct = default)
    {
        if (!ctx.Has("equipment.retire")) return Result.Fail(Errors.Forbidden());
        return await ChangeStatusAsync(ctx, equipmentId, EquipmentStatus.Retired,
            reason, requireReason: false, "equipment.retired", ct, skipManageCheck: true);
    }

    /// <summary>Batch84: records a calibration event (dates + evidence reference).
    /// Recording only: no status is derived, nothing expires automatically —
    /// unknown due date stays unknown.</summary>
    public async Task<Result<EquipmentDetails>> RecordCalibrationAsync(
        MembershipContext ctx, Guid equipmentId, DateTimeOffset? calibratedAt,
        DateOnly? dueAt, string? note, CancellationToken ct = default)
    {
        if (!ctx.Has("equipment.manage")) return Result<EquipmentDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<EquipmentDetails>.Fail(writable.Error);
        var row = await equipment.GetAsync(equipmentId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<EquipmentDetails>.Fail(Errors.NotFound("equipment", equipmentId.ToString()));
        var branchDenialCal = BranchScope.RequireBranchAccess(ctx, row.BranchId);
        if (branchDenialCal is not null) return Result<EquipmentDetails>.Fail(branchDenialCal);
        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note is not null && note.Length > 500)
            return Result<EquipmentDetails>.Fail(Errors.Validation("Calibration note is limited to 500 characters."));
        if (calibratedAt.HasValue && calibratedAt.Value > clock.UtcNow.AddMinutes(5))
            return Result<EquipmentDetails>.Fail(Errors.Validation("Calibration time cannot be in the future."));
        row.LastCalibrationAt = calibratedAt;
        row.CalibrationDueAt = dueAt;
        row.CalibrationNote = note;
        await equipment.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<EquipmentDetails>.Fail(Errors.Conflict("The equipment changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "equipment.calibrated",
            "equipment", equipmentId.ToString(), "success", ct: ct);
        return Result<EquipmentDetails>.Ok(ToDetails(row));
    }

    private async Task<Result> ChangeStatusAsync(
        MembershipContext ctx, Guid equipmentId, EquipmentStatus target, string? reason,
        bool requireReason, string auditAction, CancellationToken ct, bool skipManageCheck = false)
    {
        if (!skipManageCheck && !ctx.Has("equipment.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;

        var row = await equipment.GetAsync(equipmentId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("equipment", equipmentId.ToString()));
        var branchDenialStatus = BranchScope.RequireBranchAccess(ctx, row.BranchId);
        if (branchDenialStatus is not null) return Result.Fail(branchDenialStatus);
        if (row.Status == EquipmentStatus.Retired)
            return Result.Fail(Errors.Conflict("Retired equipment cannot change status."));
        if (row.Status == target)
            return Result.Ok(); // Deterministic no-op.

        reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (requireReason && (reason is null || reason.Length < 3))
            return Result.Fail(Errors.Validation("A reason of 3-1000 characters is required."));
        if (reason is not null && reason.Length > 1000)
            return Result.Fail(Errors.Validation("A reason of 3-1000 characters is required."));

        row.Status = target;
        if (target == EquipmentStatus.Retired) row.Lifecycle = EquipmentLifecycle.Retired;
        row.StatusReason = reason;
        await equipment.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result.Fail(Errors.Conflict("The equipment changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), auditAction,
            "equipment", equipmentId.ToString(), "success", detail: reason, ct: ct);
        return Result.Ok();
    }

    public async Task<Result<MaintenanceOrderDetails>> ScheduleMaintenanceAsync(
        MembershipContext ctx, Guid equipmentId, string title, string? notes,
        DateOnly dueDate, CancellationToken ct = default)
    {
        if (!ctx.Has("equipment.manage")) return Result<MaintenanceOrderDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<MaintenanceOrderDetails>.Fail(writable.Error);

        var machine = await equipment.GetAsync(equipmentId, ct);
        if (machine is null || machine.OrgId != ctx.OrgId)
            return Result<MaintenanceOrderDetails>.Fail(Errors.NotFound("equipment", equipmentId.ToString()));
        var branchDenialSched = BranchScope.RequireBranchAccess(ctx, machine.BranchId);
        if (branchDenialSched is not null) return Result<MaintenanceOrderDetails>.Fail(branchDenialSched);
        if (machine.Status == EquipmentStatus.Retired)
            return Result<MaintenanceOrderDetails>.Fail(Errors.Validation("Retired equipment takes no maintenance."));

        title = (title ?? string.Empty).Trim();
        if (title.Length < 1 || title.Length > 200)
            return Result<MaintenanceOrderDetails>.Fail(Errors.Validation("Maintenance title is required (1-200 characters)."));
        notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (notes is not null && notes.Length > 2000)
            return Result<MaintenanceOrderDetails>.Fail(Errors.Validation("Maintenance notes are limited to 2000 characters."));

        var order = new MaintenanceOrder
        {
            OrderId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            EquipmentId = equipmentId,
            Title = title,
            Notes = notes,
            DueDate = dueDate,
            Status = MaintenanceStatus.Open,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await orders.AddAsync(order, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "maintenance.scheduled",
            "equipment", equipmentId.ToString(), "success", detail: $"{title} due {dueDate:yyyy-MM-dd}", ct: ct);
        return Result<MaintenanceOrderDetails>.Ok(ToOrderDetails(order, machine.Name));
    }

    public async Task<Result<IReadOnlyList<MaintenanceOrderDetails>>> ListMaintenanceAsync(
        MembershipContext ctx, Guid equipmentId, CancellationToken ct = default)
    {
        if (!ctx.Has("equipment.read")) return Result<IReadOnlyList<MaintenanceOrderDetails>>.Fail(Errors.Forbidden());
        var machine = await equipment.GetAsync(equipmentId, ct);
        if (machine is null || machine.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<MaintenanceOrderDetails>>.Fail(Errors.NotFound("equipment", equipmentId.ToString()));
        if (!BranchScope.CanAccess(ctx, machine.BranchId))
            return Result<IReadOnlyList<MaintenanceOrderDetails>>.Fail(Errors.NotFound("equipment", equipmentId.ToString()));
        var rows = await orders.ListByEquipmentAsync(ctx.OrgId, equipmentId, ct);
        return Result<IReadOnlyList<MaintenanceOrderDetails>>.Ok(rows.Select(r => ToOrderDetails(r, machine.Name)).ToList());
    }

    /// <summary>B75: org-scoped registry search (name/serial/model substring +
    /// optional status/location). Unfiltered callers keep legacy full-list behavior.
    /// Branch-scoped members are restricted to their own branch.</summary>
    public async Task<Result<IReadOnlyList<EquipmentDetails>>> SearchAsync(
        MembershipContext ctx, string? query, string? status, string? location,
        CancellationToken ct = default, Guid? branchId = null)
    {
        if (!ctx.Has("equipment.read")) return Result<IReadOnlyList<EquipmentDetails>>.Fail(Errors.Forbidden());
        var branchDenial = BranchScope.ResolveBranchFilter(ctx, branchId, out var effectiveBranch);
        if (branchDenial is not null) return Result<IReadOnlyList<EquipmentDetails>>.Fail(branchDenial);
        EquipmentStatus? parsed = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<EquipmentStatus>(status, ignoreCase: true, out var s))
                return Result<IReadOnlyList<EquipmentDetails>>.Fail(Errors.Validation("Unknown equipment status."));
            parsed = s;
        }
        var q = (query ?? string.Empty).Trim();
        if (q.Length > 100)
            return Result<IReadOnlyList<EquipmentDetails>>.Fail(Errors.Validation("Search text must be 100 characters or fewer."));
        var loc = (location ?? string.Empty).Trim();
        if (loc.Length > 200)
            return Result<IReadOnlyList<EquipmentDetails>>.Fail(Errors.Validation("Location search must be 200 characters or fewer."));
        var rows = string.IsNullOrEmpty(q) && parsed is null && loc.Length == 0
            ? await equipment.ListByOrgAsync(ctx.OrgId, ct, effectiveBranch)
            : await equipment.SearchAsync(ctx.OrgId, q, parsed, loc, ct, effectiveBranch);
        return Result<IReadOnlyList<EquipmentDetails>>.Ok(
            rows.OrderBy(e => e.Name).Select(ToDetails).ToList());
    }

    public async Task<Result<IReadOnlyList<MaintenanceOrderDetails>>> ListOverdueAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("equipment.read")) return Result<IReadOnlyList<MaintenanceOrderDetails>>.Fail(Errors.Forbidden());
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var effectiveBranch = BranchScope.IsScoped(ctx) ? ctx.BranchId : null;
        var rows = await orders.ListOverdueAsync(ctx.OrgId, today, 50, ct, effectiveBranch);
        var machines = await equipment.ListByOrgAsync(ctx.OrgId, ct, effectiveBranch);
        var names = machines.ToDictionary(m => m.EquipmentId, m => m.Name);
        return Result<IReadOnlyList<MaintenanceOrderDetails>>.Ok(rows
            .Where(r => names.ContainsKey(r.EquipmentId))
            .Select(r => ToOrderDetails(r, names[r.EquipmentId])).ToList());
    }

    /// <summary>B75: bounded org-wide maintenance queue (status + optional
    /// due-date window). Cap 200, disclosed by callers when truncated.</summary>
    public async Task<Result<IReadOnlyList<MaintenanceOrderDetails>>> ListOrdersAsync(
        MembershipContext ctx, string? status, DateOnly? dueFrom, DateOnly? dueTo,
        CancellationToken ct = default)
    {
        if (!ctx.Has("equipment.read")) return Result<IReadOnlyList<MaintenanceOrderDetails>>.Fail(Errors.Forbidden());
        MaintenanceStatus? parsed = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<MaintenanceStatus>(status, ignoreCase: true, out var s))
                return Result<IReadOnlyList<MaintenanceOrderDetails>>.Fail(Errors.Validation("Unknown maintenance status."));
            parsed = s;
        }
        if (dueFrom.HasValue && dueTo.HasValue && dueFrom.Value > dueTo.Value)
            return Result<IReadOnlyList<MaintenanceOrderDetails>>.Fail(Errors.Validation("Due-from must not be after due-to."));
        var rows = await orders.ListByOrgAsync(ctx.OrgId, parsed, dueFrom, dueTo, 200, ct,
            BranchScope.IsScoped(ctx) ? ctx.BranchId : null);
        var machines = await equipment.ListByOrgAsync(ctx.OrgId, ct, BranchScope.IsScoped(ctx) ? ctx.BranchId : null);
        var names = machines.ToDictionary(m => m.EquipmentId, m => m.Name);
        return Result<IReadOnlyList<MaintenanceOrderDetails>>.Ok(rows
            .Where(r => names.ContainsKey(r.EquipmentId))
            .Select(r => ToOrderDetails(r, names[r.EquipmentId])).ToList());
    }

    public async Task<Result> CompleteMaintenanceAsync(
        MembershipContext ctx, Guid orderId, string note, CancellationToken ct = default)
        => await CloseMaintenanceAsync(ctx, orderId, note, MaintenanceStatus.Done,
            "maintenance.completed", ct);

    /// <summary>B75: link an existing org asset as an equipment document.
    /// Equipment-scoped: equipment.manage gates (asset stays under its own
    /// assets.read/upload rules for library operations).</summary>
    public async Task<Result> LinkAssetAsync(
        MembershipContext ctx, Guid equipmentId, Guid assetId, CancellationToken ct = default)
    {
        if (!ctx.Has("equipment.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var machine = await equipment.GetAsync(equipmentId, ct);
        if (machine is null || machine.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("equipment", equipmentId.ToString()));
        var branchDenialLink = BranchScope.RequireBranchAccess(ctx, machine.BranchId);
        if (branchDenialLink is not null) return Result.Fail(branchDenialLink);
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result.Fail(Errors.NotFound("asset", assetId.ToString()));
        if (await assetLinks.ExistsAsync(ctx.OrgId, equipmentId, assetId, ct))
            return Result.Fail(Errors.Conflict("This file is already linked to the equipment."));
        await assetLinks.AddAsync(new EquipmentAssetLink
        {
            EquipmentAssetLinkId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            EquipmentId = equipmentId,
            AssetId = assetId,
            CreatedAtUtc = clock.UtcNow,
            CreatedByMembershipId = ctx.MembershipId
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result.Fail(Errors.Conflict("The file was just linked; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "equipment.asset-linked",
            "equipment", equipmentId.ToString(), "success", detail: assetId.ToString(), ct: ct);
        return Result.Ok();
    }

    public async Task<Result> UnlinkAssetAsync(
        MembershipContext ctx, Guid equipmentId, Guid assetId, CancellationToken ct = default)
    {
        if (!ctx.Has("equipment.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var machine = await equipment.GetAsync(equipmentId, ct);
        if (machine is null || machine.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("equipment", equipmentId.ToString()));
        var branchDenialUnlink = BranchScope.RequireBranchAccess(ctx, machine.BranchId);
        if (branchDenialUnlink is not null) return Result.Fail(branchDenialUnlink);
        if (!await assetLinks.ExistsAsync(ctx.OrgId, equipmentId, assetId, ct))
            return Result.Fail(Errors.NotFound("attachment", assetId.ToString()));
        await assetLinks.RemoveAsync(ctx.OrgId, equipmentId, assetId, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "equipment.asset-unlinked",
            "equipment", equipmentId.ToString(), "success", detail: assetId.ToString(), ct: ct);
        return Result.Ok();
    }

    public async Task<Result<IReadOnlyList<EquipmentAssetDetails>>> ListAssetsAsync(
        MembershipContext ctx, Guid equipmentId, CancellationToken ct = default)
    {
        if (!ctx.Has("equipment.read")) return Result<IReadOnlyList<EquipmentAssetDetails>>.Fail(Errors.Forbidden());
        var machine = await equipment.GetAsync(equipmentId, ct);
        if (machine is null || machine.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<EquipmentAssetDetails>>.Fail(Errors.NotFound("equipment", equipmentId.ToString()));
        if (!BranchScope.CanAccess(ctx, machine.BranchId))
            return Result<IReadOnlyList<EquipmentAssetDetails>>.Fail(Errors.NotFound("equipment", equipmentId.ToString()));
        var rows = await assetLinks.ListAssetsForEquipmentAsync(ctx.OrgId, equipmentId, ct);
        return Result<IReadOnlyList<EquipmentAssetDetails>>.Ok(rows
            .Select(a => new EquipmentAssetDetails(
                a.AssetId, a.FileName, a.ContentType, a.SizeBytes, a.CreatedAtUtc, a.Version))
            .ToList());
    }

    public async Task<Result> CancelMaintenanceAsync(
        MembershipContext ctx, Guid orderId, string note, CancellationToken ct = default)
        => await CloseMaintenanceAsync(ctx, orderId, note, MaintenanceStatus.Cancelled,
            "maintenance.cancelled", ct);

    private async Task<Result> CloseMaintenanceAsync(
        MembershipContext ctx, Guid orderId, string note, MaintenanceStatus target,
        string auditAction, CancellationToken ct)
    {
        if (!ctx.Has("maintenance.execute")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;

        var order = await orders.GetAsync(orderId, ct);
        if (order is null || order.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("maintenance", orderId.ToString()));
        if (order.Status != MaintenanceStatus.Open)
            return Result.Fail(Errors.Conflict($"This order is already {order.Status}."));
        var orderMachine = await equipment.GetAsync(order.EquipmentId, ct);
        var branchDenialClose = BranchScope.RequireBranchAccess(ctx, orderMachine?.BranchId);
        if (branchDenialClose is not null) return Result.Fail(branchDenialClose);

        note = (note ?? string.Empty).Trim();
        if (note.Length < 3 || note.Length > 1000)
            return Result.Fail(Errors.Validation("A close note of 3-1000 characters is required."));

        order.Status = target;
        order.CloseNote = note;
        order.ClosedByMembershipId = ctx.MembershipId;
        order.ClosedAtUtc = clock.UtcNow;
        await orders.UpdateAsync(order, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result.Fail(Errors.Conflict("The order changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), auditAction,
            "equipment", order.EquipmentId.ToString(), "success", detail: orderId.ToString(),
            reason: note, ct: ct);
        return Result.Ok();
    }

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static EquipmentDetails ToDetails(DomainEquipment e) => new(
        e.EquipmentId, e.Name, e.Model, e.Serial, e.Location,
        e.Status.ToString(), e.StatusReason, e.CreatedAtUtc, e.CreatedByMembershipId,
        e.LastCalibrationAt, e.CalibrationDueAt, e.CalibrationNote);

    private static MaintenanceOrderDetails ToOrderDetails(MaintenanceOrder o, string equipmentName) => new(
        o.OrderId, o.EquipmentId, equipmentName, o.Title, o.Notes, o.DueDate,
        o.Status.ToString(), o.CloseNote, o.CreatedAtUtc, o.ClosedAtUtc,
        o.CreatedByMembershipId, o.ClosedByMembershipId);
}
