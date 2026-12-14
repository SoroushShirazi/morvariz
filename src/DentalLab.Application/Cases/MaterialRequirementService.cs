// Phase 34: authoritative production material requirements. This service owns
// only the planned requirement. It never reserves, issues, consumes or changes
// stock; those actions remain in Inventory.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Inventory;
using CaseEntity = DentalLab.Domain.Cases.Case;

namespace DentalLab.Application.Cases;

public sealed class MaterialRequirementService(
    IProductionTaskStore tasks,
    ICaseStore cases,
    IInventoryItemStore items,
    IProductionMaterialRequirementStore requirements,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private static bool IsTerminal(ProductionTaskStatus status) =>
        status is ProductionTaskStatus.Completed or ProductionTaskStatus.Cancelled;

    private static MaterialRequirementView ToView(ProductionMaterialRequirement row, InventoryItem? item) =>
        new(row.RequirementId, row.TaskId, row.CaseId, row.ItemId,
            item?.Sku ?? "?", item?.Name ?? "?", item?.Unit ?? row.Unit,
            row.Quantity, row.Unit, row.LotPolicy.ToString(), row.Status.ToString(),
            row.Notes, row.CreatedByMembershipId, row.CreatedAtUtc,
            row.CancelledAtUtc, row.CancelReason);

    private async Task<Result<(ProductionTask Task, CaseEntity Case)>> LoadTaskAsync(
        MembershipContext ctx, Guid taskId, CancellationToken ct)
    {
        var task = await tasks.GetAsync(taskId, ct);
        if (task is null || task.OrgId != ctx.OrgId)
            return Result<(ProductionTask, CaseEntity)>.Fail(
                Errors.NotFound("production-task", taskId.ToString()));
        var kase = await cases.GetAsync(task.CaseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<(ProductionTask, CaseEntity)>.Fail(
                Errors.NotFound("case", task.CaseId.ToString()));
        if (ctx.BranchId.HasValue && kase.BranchId.HasValue && kase.BranchId != ctx.BranchId)
            return Result<(ProductionTask, CaseEntity)>.Fail(Errors.Forbidden());
        return Result<(ProductionTask, CaseEntity)>.Ok((task, kase));
    }

    public async Task<Result<IReadOnlyList<MaterialRequirementView>>> ListAsync(
        MembershipContext ctx, Guid taskId, bool includeCancelled = false,
        CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<IReadOnlyList<MaterialRequirementView>>.Fail(Errors.Forbidden());
        var loaded = await LoadTaskAsync(ctx, taskId, ct);
        if (loaded.IsFailure) return Result<IReadOnlyList<MaterialRequirementView>>.Fail(loaded.Error);
        var rows = await requirements.ListByTaskAsync(ctx.OrgId, taskId, !includeCancelled, ct);
        var output = new List<MaterialRequirementView>();
        foreach (var row in rows)
        {
            var item = await items.GetAsync(row.ItemId, ct);
            output.Add(ToView(row, item is not null && item.OrgId == ctx.OrgId ? item : null));
        }
        return Result<IReadOnlyList<MaterialRequirementView>>.Ok(output);
    }

    public async Task<Result<MaterialRequirementView>> CreateAsync(
        MembershipContext ctx, Guid taskId, CreateMaterialRequirementInput input,
        CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result<MaterialRequirementView>.Fail(Errors.Forbidden());
        var loaded = await LoadTaskAsync(ctx, taskId, ct);
        if (loaded.IsFailure) return Result<MaterialRequirementView>.Fail(loaded.Error);
        var task = loaded.Value.Task;
        if (IsTerminal(task.Status))
            return Result<MaterialRequirementView>.Fail(
                Errors.Conflict("Material requirements cannot be added to a completed or cancelled task."));
        if (input.ItemId == Guid.Empty)
            return Result<MaterialRequirementView>.Fail(Errors.Validation("An inventory item is required."));
        if (input.Quantity <= 0 || input.Quantity > 1_000_000m)
            return Result<MaterialRequirementView>.Fail(
                Errors.Validation("Required quantity must be between 0 and 1,000,000."));
        if (decimal.Round(input.Quantity, 4) != input.Quantity)
            return Result<MaterialRequirementView>.Fail(
                Errors.Validation("Required quantity supports at most 4 decimal places."));
        var item = await items.GetAsync(input.ItemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result<MaterialRequirementView>.Fail(
                Errors.NotFound("inventory-item", input.ItemId.ToString()));
        if (!item.IsActive || item.ItemStatus != InventoryItemStatus.Active)
            return Result<MaterialRequirementView>.Fail(
                Errors.Conflict("The inventory item is not active."));
        var unit = UnitsOfMeasure.Normalize(input.Unit ?? item.Unit);
        if (!string.Equals(unit, item.Unit, StringComparison.OrdinalIgnoreCase))
            return Result<MaterialRequirementView>.Fail(Errors.Validation(
                $"Requirement unit must match the inventory item unit '{item.Unit}'."));
        var lotPolicy = MaterialLotPolicy.Any;
        if (!string.IsNullOrWhiteSpace(input.LotPolicy)
            && !Enum.TryParse(input.LotPolicy, true, out lotPolicy))
            return Result<MaterialRequirementView>.Fail(
                Errors.Validation("Lot policy must be Any or EligibleLot."));
        var notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();
        if (notes is { Length: > 1000 })
            return Result<MaterialRequirementView>.Fail(
                Errors.Validation("Notes are limited to 1000 characters."));
        var existing = await requirements.FindActiveAsync(ctx.OrgId, taskId, item.ItemId, ct);
        if (existing is not null)
            return Result<MaterialRequirementView>.Fail(Errors.Conflict(
                "An active material requirement for this item already exists on the task."));
        var row = new ProductionMaterialRequirement
        {
            RequirementId = Guid.NewGuid(), OrgId = ctx.OrgId, CaseId = task.CaseId,
            TaskId = task.TaskId, ItemId = item.ItemId, Quantity = input.Quantity,
            Unit = item.Unit, LotPolicy = lotPolicy, Status = MaterialRequirementStatus.Active,
            Notes = notes, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await requirements.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<MaterialRequirementView>.Fail(Errors.Conflict(
                "A concurrent material requirement change occurred; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "production.material-requirement-created", "production-material-requirement",
            row.RequirementId.ToString(), "success",
            detail: $"{row.Quantity:0.####} {row.Unit} {item.Sku} on task {task.TaskId}", ct: ct);
        return Result<MaterialRequirementView>.Ok(ToView(row, item));
    }

    public async Task<Result<MaterialRequirementView>> CancelAsync(
        MembershipContext ctx, Guid taskId, Guid requirementId, string reason,
        CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result<MaterialRequirementView>.Fail(Errors.Forbidden());
        var loaded = await LoadTaskAsync(ctx, taskId, ct);
        if (loaded.IsFailure) return Result<MaterialRequirementView>.Fail(loaded.Error);
        var row = await requirements.GetAsync(requirementId, ct);
        if (row is null || row.OrgId != ctx.OrgId || row.TaskId != taskId)
            return Result<MaterialRequirementView>.Fail(
                Errors.NotFound("production-material-requirement", requirementId.ToString()));
        var item = await items.GetAsync(row.ItemId, ct);
        if (row.Status == MaterialRequirementStatus.Cancelled)
            return Result<MaterialRequirementView>.Ok(ToView(row, item));
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 500)
            return Result<MaterialRequirementView>.Fail(
                Errors.Validation("A cancellation reason of 3-500 characters is required."));
        row.Status = MaterialRequirementStatus.Cancelled;
        row.CancelReason = reason;
        row.CancelledAtUtc = clock.UtcNow;
        row.CancelledByMembershipId = ctx.MembershipId;
        await requirements.UpdateAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "production.material-requirement-cancelled", "production-material-requirement",
            row.RequirementId.ToString(), "success", reason: reason, ct: ct);
        return Result<MaterialRequirementView>.Ok(ToView(row, item));
    }
}
