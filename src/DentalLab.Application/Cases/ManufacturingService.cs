// Batch84: manufacturing traveler. Operations are recorded steps of a
// production task — explicit transitions, no mandatory workflow, no planned
// durations. Equipment/material references are validated display links
// (ADR-0008), never live machine state or implied consumption.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Equipment.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Cases;

public sealed record OperationDetails(
    Guid OperationId, Guid TaskId, string Type, string Status,
    Guid? EquipmentId, Guid? OperatorMembershipId,
    DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc,
    string? Outcome, Guid? MovementId,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed class ManufacturingService(
    IProductionOperationStore operations,
    IProductionTaskStore tasks,
    ICaseHistoryStore history,
    IMembershipStore memberships,
    IEquipmentStore equipment,
    IStockMovementStore movements,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static bool IsTerminal(ProductionTaskStatus s) =>
        s is ProductionTaskStatus.Completed or ProductionTaskStatus.Cancelled;

    public async Task<Result<IReadOnlyList<OperationDetails>>> ListAsync(
        MembershipContext ctx, Guid caseId, Guid taskId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<IReadOnlyList<OperationDetails>>.Fail(Errors.Forbidden());
        var task = await tasks.GetAsync(taskId, ct);
        if (task is null || task.OrgId != ctx.OrgId || task.CaseId != caseId)
            return Result<IReadOnlyList<OperationDetails>>.Fail(Errors.NotFound("task", taskId.ToString()));
        var rows = await operations.ListForTaskAsync(ctx.OrgId, taskId, ct);
        return Result<IReadOnlyList<OperationDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<OperationDetails>> CreateAsync(
        MembershipContext ctx, Guid caseId, Guid taskId, string type, Guid? equipmentId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result<OperationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<OperationDetails>.Fail(writable.Error);
        var task = await tasks.GetAsync(taskId, ct);
        if (task is null || task.OrgId != ctx.OrgId || task.CaseId != caseId)
            return Result<OperationDetails>.Fail(Errors.NotFound("task", taskId.ToString()));
        if (IsTerminal(task.Status))
            return Result<OperationDetails>.Fail(Errors.Conflict("Operations cannot be recorded on a terminal task."));
        type = (type ?? string.Empty).Trim();
        if (type.Length is < 1 or > 64)
            return Result<OperationDetails>.Fail(Errors.Validation("Operation type is required (1-64 characters)."));
        if (equipmentId.HasValue)
        {
            var eq = await equipment.GetAsync(equipmentId.Value, ct);
            if (eq is null || eq.OrgId != ctx.OrgId)
                return Result<OperationDetails>.Fail(Errors.NotFound("equipment", equipmentId.Value.ToString()));
        }
        var op = new ProductionOperation
        {
            OperationId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            TaskId = taskId,
            Type = type,
            Status = ProductionOperationStatus.Pending,
            EquipmentId = equipmentId,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await operations.AddAsync(op, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = task.CaseId, Action = "case.operation-recorded",
            ActorMembershipId = ctx.MembershipId, Detail = type, CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<OperationDetails>.Fail(Errors.Conflict("Operation changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "operation.recorded",
            "task", taskId.ToString(), "success", detail: type, ct: ct);
        return Result<OperationDetails>.Ok(ToDetails(op));
    }

    public async Task<Result<OperationDetails>> StartAsync(
        MembershipContext ctx, Guid caseId, Guid taskId, Guid operationId, Guid? operatorMembershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result<OperationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<OperationDetails>.Fail(writable.Error);
        var (task, op, failure) = await LoadAsync(ctx, caseId, taskId, operationId, ct);
        if (failure is not null) return Result<OperationDetails>.Fail(failure);
        if (op!.Status != ProductionOperationStatus.Pending)
            return Result<OperationDetails>.Fail(Errors.Conflict(
                $"Only a pending operation can start (current: {op.Status})."));
        Guid? assignee = null;
        if (operatorMembershipId.HasValue)
        {
            var member = await memberships.GetAsync(operatorMembershipId.Value, ct);
            if (member is null || member.OrgId != ctx.OrgId || member.Status != Domain.Identity.MembershipStatus.Active)
                return Result<OperationDetails>.Fail(Errors.Validation(
                    "Operator must be an active member of this organization."));
            assignee = member.MembershipId;
        }
        op.Status = ProductionOperationStatus.InProgress;
        op.OperatorMembershipId = assignee ?? op.OperatorMembershipId;
        op.StartedAtUtc = clock.UtcNow;
        await operations.UpdateAsync(op, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = task!.CaseId, Action = "case.operation-started",
            ActorMembershipId = ctx.MembershipId, Detail = op.Type, CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<OperationDetails>.Fail(Errors.Conflict("Operation changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "operation.started",
            "task", taskId.ToString(), "success", detail: op.Type, ct: ct);
        return Result<OperationDetails>.Ok(ToDetails(op));
    }

    public async Task<Result<OperationDetails>> CompleteAsync(
        MembershipContext ctx, Guid caseId, Guid taskId, Guid operationId, string? outcome, Guid? movementId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result<OperationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<OperationDetails>.Fail(writable.Error);
        var (task, op, failure) = await LoadAsync(ctx, caseId, taskId, operationId, ct);
        if (failure is not null) return Result<OperationDetails>.Fail(failure);
        if (op!.Status is not (ProductionOperationStatus.Pending or ProductionOperationStatus.InProgress))
            return Result<OperationDetails>.Fail(Errors.Conflict(
                $"Only a pending or in-progress operation can complete (current: {op.Status})."));
        var note = (outcome ?? string.Empty).Trim();
        if (note.Length > 1000)
            return Result<OperationDetails>.Fail(Errors.Validation("Outcome is limited to 1000 characters."));
        if (movementId.HasValue)
        {
            var movement = await movements.GetAsync(movementId.Value, ct);
            if (movement is null || movement.OrgId != ctx.OrgId)
                return Result<OperationDetails>.Fail(Errors.NotFound("movement", movementId.Value.ToString()));
        }
        op.Status = ProductionOperationStatus.Done;
        op.Outcome = string.IsNullOrEmpty(note) ? null : note;
        op.MovementId = movementId ?? op.MovementId;
        op.CompletedAtUtc = clock.UtcNow;
        await operations.UpdateAsync(op, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = task!.CaseId, Action = "case.operation-completed",
            ActorMembershipId = ctx.MembershipId, Detail = op.Type, CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<OperationDetails>.Fail(Errors.Conflict("Operation changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "operation.completed",
            "task", taskId.ToString(), "success", detail: op.Type, ct: ct);
        return Result<OperationDetails>.Ok(ToDetails(op));
    }

    public async Task<Result<OperationDetails>> SkipAsync(
        MembershipContext ctx, Guid caseId, Guid taskId, Guid operationId, string? reason, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result<OperationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<OperationDetails>.Fail(writable.Error);
        var (task, op, failure) = await LoadAsync(ctx, caseId, taskId, operationId, ct);
        if (failure is not null) return Result<OperationDetails>.Fail(failure);
        if (op!.Status != ProductionOperationStatus.Pending)
            return Result<OperationDetails>.Fail(Errors.Conflict(
                $"Only a pending operation can be skipped (current: {op.Status})."));
        reason = (reason ?? string.Empty).Trim();
        op.Status = ProductionOperationStatus.Skipped;
        op.Outcome = string.IsNullOrEmpty(reason) ? null : reason[..Math.Min(reason.Length, 1000)];
        op.CompletedAtUtc = clock.UtcNow;
        await operations.UpdateAsync(op, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = task!.CaseId, Action = "case.operation-skipped",
            ActorMembershipId = ctx.MembershipId, Detail = op.Type, CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<OperationDetails>.Fail(Errors.Conflict("Operation changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "operation.skipped",
            "task", taskId.ToString(), "success", detail: op.Type, ct: ct);
        return Result<OperationDetails>.Ok(ToDetails(op));
    }

    private async Task<(ProductionTask? Task, ProductionOperation? Op, Error? Failure)> LoadAsync(
        MembershipContext ctx, Guid caseId, Guid taskId, Guid operationId, CancellationToken ct)
    {
        var task = await tasks.GetAsync(taskId, ct);
        if (task is null || task.OrgId != ctx.OrgId || task.CaseId != caseId)
            return (null, null, Errors.NotFound("task", taskId.ToString()));
        if (IsTerminal(task.Status))
            return (null, null, Errors.Conflict("The parent task is terminal; operations are frozen."));
        var op = await operations.GetAsync(operationId, ct);
        if (op is null || op.OrgId != ctx.OrgId || op.TaskId != taskId)
            return (null, null, Errors.NotFound("operation", operationId.ToString()));
        return (task, op, null);
    }

    private static OperationDetails ToDetails(ProductionOperation o) => new(
        o.OperationId, o.TaskId, o.Type, o.Status.ToString(), o.EquipmentId, o.OperatorMembershipId,
        o.StartedAtUtc, o.CompletedAtUtc, o.Outcome, o.MovementId,
        o.CreatedByMembershipId, o.CreatedAtUtc);
}
