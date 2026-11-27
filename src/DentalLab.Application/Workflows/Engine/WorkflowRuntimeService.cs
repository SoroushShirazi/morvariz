// Runtime side of the workflow engine: start, stage activation, assignment,
// task actions, approvals, rework returns, pause/resume/cancel and history.
// Every action is authorized server-side against the current membership plus the
// task/stage assignment; a client can never move a stage it does not own.

using System.Text.Json;
using DentalLab.Application.Identity;
using DentalLab.Application.Notifications;
using DentalLab.Domain.Common;
using DentalLab.Domain.Workflows;

namespace DentalLab.Application.Workflows.Engine;

public sealed partial class WorkflowEngineService
{
    private static readonly string[] OpenTaskStatuses =
        ["New", "InProgress", "Paused", "WaitingApproval"];

    // ------------------------------------------------------------------ instances

    public async Task<Result<WorkflowInstanceDetail>> StartAsync(
        MembershipContext ctx, Guid caseId, StartWorkflowInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("workflow.read")) return Result<WorkflowInstanceDetail>.Fail(Errors.Forbidden());
        if (!ctx.Has("workflow.execute") && !ctx.Has("workflow.manage"))
            return Result<WorkflowInstanceDetail>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<WorkflowInstanceDetail>.Fail(writable.Error);

        var header = await _store.GetCaseAsync(ctx.OrgId, caseId, ct);
        if (header is null) return Result<WorkflowInstanceDetail>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (header.Status is "Cancelled" or "Completed")
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("A closed case cannot start a workflow."));

        WorkflowDefinition? definition;
        if (input.WorkflowDefinitionId is { } requested)
        {
            definition = await _store.GetDefinitionAsync(ctx.OrgId, requested, ct);
        }
        else
        {
            var all = await _store.ListDefinitionsAsync(ctx.OrgId, ct);
            definition = all.FirstOrDefault(d => d.IsActive && d.PublishedVersionId is not null);
        }
        if (definition is null)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Validation("No published workflow is available."));
        if (!definition.IsActive)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("This workflow is archived."));
        if (definition.PublishedVersionId is not { } publishedId)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Validation("The workflow has no published version."));

        var version = await _store.GetVersionAsync(ctx.OrgId, publishedId, ct);
        if (version is null || version.Status != WorkflowVersionStatus.Published)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("The published version is not available."));

        var existing = await _store.ListInstancesAsync(ctx.OrgId, caseId, null, 1, 100, ct);
        if (existing.Any(i => i.Status is WorkflowInstanceStatus.Running or WorkflowInstanceStatus.Paused))
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("This case already has an active workflow."));

        var stages = await _store.ListStagesAsync(ctx.OrgId, version.WorkflowVersionId, ct);
        var start = stages.FirstOrDefault(s => s.StageType == WorkflowStageType.Start);
        if (start is null)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Validation("The workflow has no Start stage."));

        var now = _clock.UtcNow;
        var instance = new WorkflowInstance
        {
            WorkflowInstanceId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            WorkflowDefinitionId = definition.WorkflowDefinitionId,
            WorkflowVersionId = version.WorkflowVersionId,
            CaseId = caseId,
            Status = WorkflowInstanceStatus.Running,
            StartedByMembershipId = ctx.MembershipId,
            StartedAtUtc = now
        };
        await _store.AddInstanceAsync(instance, ct);
        await _store.AddHistoryAsync(new WorkflowTransitionHistory
        {
            WorkflowTransitionHistoryId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            WorkflowInstanceId = instance.WorkflowInstanceId,
            ToStageId = start.WorkflowStageId,
            Action = "started",
            ActorMembershipId = ctx.MembershipId,
            Note = $"{definition.Name} v{version.VersionNumber}",
            CreatedAtUtc = now
        }, ct);

        var stageInstances = new List<WorkflowStageInstance>
        {
            new()
            {
                WorkflowStageInstanceId = Guid.NewGuid(),
                OrgId = ctx.OrgId,
                WorkflowInstanceId = instance.WorkflowInstanceId,
                WorkflowStageId = start.WorkflowStageId,
                Status = WorkflowStageInstanceStatus.Completed,
                Attempt = 1,
                ActivatedAtUtc = now,
                CompletedAtUtc = now,
                CompletedByMembershipId = ctx.MembershipId,
                Outcome = "started"
            }
        };
        await _store.AddStageInstanceAsync(stageInstances[0], ct);

        var transitions = await _store.ListTransitionsAsync(ctx.OrgId, version.WorkflowVersionId, ct);
        await AdvanceAsync(ctx, instance, stages, transitions, start, stageInstances[0],
            "Complete", null, null, stageInstances, null, 0, ct);
        await TryCompleteAsync(instance, stageInstances, ctx, 0, ct);

        await _audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "workflow.started", "workflow-instance", instance.WorkflowInstanceId.ToString(), "success",
            detail: $"case={header.CaseNumber};workflow={definition.Name};v{version.VersionNumber}", ct: ct);
        await _uow.SaveChangesAsync(ct);
        return await GetInstanceAsync(ctx, instance.WorkflowInstanceId, ct);
    }

    public async Task<Result<List<WorkflowInstanceView>>> ListInstancesAsync(
        MembershipContext ctx, Guid? caseId, string? status, int page, int pageSize,
        CancellationToken ct = default)
    {
        if (!ctx.Has("workflow.read")) return Result<List<WorkflowInstanceView>>.Fail(Errors.Forbidden());
        page = page <= 0 ? 1 : page;
        pageSize = pageSize is < 1 or > 200 ? 50 : pageSize;
        var instances = await _store.ListInstancesAsync(ctx.OrgId, caseId, status, page, pageSize, ct);
        var views = new List<WorkflowInstanceView>(instances.Count);
        foreach (var instance in instances)
            views.Add(await ToInstanceViewAsync(ctx.OrgId, instance, ct));
        return Result<List<WorkflowInstanceView>>.Ok(views);
    }

    public async Task<Result<WorkflowInstanceDetail>> GetInstanceAsync(
        MembershipContext ctx, Guid instanceId, CancellationToken ct = default)
    {
        if (!ctx.Has("workflow.read")) return Result<WorkflowInstanceDetail>.Fail(Errors.Forbidden());
        var instance = await _store.GetInstanceAsync(ctx.OrgId, instanceId, ct);
        if (instance is null)
            return Result<WorkflowInstanceDetail>.Fail(Errors.NotFound("workflow-instance", instanceId.ToString()));
        var stageInstances = await _store.ListStageInstancesAsync(ctx.OrgId, instanceId, ct);
        var tasks = await _store.ListTasksForInstanceAsync(ctx.OrgId, instanceId, ct);
        var history = await _store.ListHistoryAsync(ctx.OrgId, instanceId, ct);
        var stages = await _store.ListStagesAsync(ctx.OrgId, instance.WorkflowVersionId, ct);
        var stageById = stages.ToDictionary(s => s.WorkflowStageId);
        var members = await _store.ListMembersAsync(ctx.OrgId,
            tasks.Where(t => t.AssignedMembershipId.HasValue).Select(t => t.AssignedMembershipId!.Value)
                .Concat(history.Where(h => h.ActorMembershipId.HasValue).Select(h => h.ActorMembershipId!.Value))
                .Distinct().ToList(), ct);
        var memberNames = members.ToDictionary(m => m.MembershipId, m => m.DisplayName);
        var units = await _store.ListUnitsAsync(ctx.OrgId, ct);
        var unitNames = units.ToDictionary(u => u.OrgUnitId, u => u.Name);
        var header = await _store.GetCaseAsync(ctx.OrgId, instance.CaseId, ct);
        var workflow = await _store.GetDefinitionAsync(ctx.OrgId, instance.WorkflowDefinitionId, ct);
        var version = await _store.GetVersionAsync(ctx.OrgId, instance.WorkflowVersionId, ct);

        var taskByStage = tasks.GroupBy(t => t.WorkflowStageInstanceId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(t => t.CreatedAtUtc).First());
        var stageViews = stageInstances.OrderBy(s => s.Sequence).Select(si =>
        {
            stageById.TryGetValue(si.WorkflowStageId, out var stage);
            taskByStage.TryGetValue(si.WorkflowStageInstanceId, out var task);
            return new WorkflowStageInstanceView(
                si.WorkflowStageInstanceId, si.WorkflowStageId,
                stage?.StageKey ?? "?", stage?.Name ?? "?", stage?.StageType.ToString() ?? "?",
                si.Status.ToString(), si.Attempt, si.ForkStageInstanceId,
                si.ActivatedAtUtc, si.DueAtUtc, si.CompletedAtUtc, si.Outcome, si.Notes,
                task is null ? null : ToTaskView(task, stage, header, workflow, memberNames, unitNames));
        }).ToList();

        var actions = new List<string>();
        if (instance.Status == WorkflowInstanceStatus.Running) actions.Add("pause");
        if (instance.Status == WorkflowInstanceStatus.Paused) actions.Add("resume");
        if (instance.Status is WorkflowInstanceStatus.Running or WorkflowInstanceStatus.Paused) actions.Add("cancel");
        if (instance.Status == WorkflowInstanceStatus.Running)
        {
            foreach (var task in tasks.Where(t => IsOpen(t.Status)))
            {
                var taskStageInstance = stageInstances.FirstOrDefault(
                    s => s.WorkflowStageInstanceId == task.WorkflowStageInstanceId);
                var stage = taskStageInstance is null
                    ? null
                    : stageById.GetValueOrDefault(taskStageInstance.WorkflowStageId);
                var can = task.AssignedMembershipId == ctx.MembershipId
                    || (task.AssignedOrgUnitId.HasValue && await _store.MembershipInUnitAsync(ctx.OrgId, ctx.MembershipId, task.AssignedOrgUnitId.Value, ct))
                    || ctx.Has("workflow.manage")
                    || (task.AssignedMembershipId is null && task.AssignedOrgUnitId is null && ctx.Has("workflow.execute"))
                    || (stage?.AssigneeMembershipId == ctx.MembershipId)
                    || (stage?.AssigneeRoleId is { } roleId && await _store.MembershipHasRoleAsync(ctx.OrgId, ctx.MembershipId, roleId, ct))
                    || (stage?.AssigneeOrgUnitId is { } unitId && await _store.MembershipInUnitAsync(ctx.OrgId, ctx.MembershipId, unitId, ct));
                if (!can) continue;
                if (task.Status == WorkflowTaskStatus.New) actions.Add("start");
                if (task.Status == WorkflowTaskStatus.InProgress) actions.Add("task-pause");
                if (task.Status == WorkflowTaskStatus.Paused) actions.Add("task-resume");
                if (stage?.StageType == WorkflowStageType.Approval)
                {
                    actions.Add("approve");
                    actions.Add("reject");
                }
                else
                {
                    actions.Add("complete");
                }
                if (stage?.AllowReturn == true) actions.Add("return");
                if (ctx.Has("workflow.manage")) actions.Add("assign");
            }
        }

        var instanceView = ToInstanceView(instance, workflow, version, header, stageInstances, stages, tasks);
        return Result<WorkflowInstanceDetail>.Ok(new WorkflowInstanceDetail(
            instanceView, stageViews,
            tasks.OrderByDescending(t => t.CreatedAtUtc)
                .Select(t =>
                {
                    var si = stageInstances.FirstOrDefault(s => s.WorkflowStageInstanceId == t.WorkflowStageInstanceId);
                    var stage = si is null ? null : stageById.GetValueOrDefault(si.WorkflowStageId);
                    return ToTaskView(t, stage, header, workflow, memberNames, unitNames);
                }).ToList(),
            history.OrderBy(h => h.CreatedAtUtc).Select(h => new WorkflowHistoryView(
                h.WorkflowTransitionHistoryId, h.FromStageId,
                h.FromStageId is { } f && stageById.TryGetValue(f, out var fs) ? fs.Name : null,
                h.ToStageId,
                h.ToStageId is { } t && stageById.TryGetValue(t, out var ts) ? ts.Name : null,
                h.Action, h.Outcome, h.ActorMembershipId,
                h.ActorMembershipId is { } a && memberNames.TryGetValue(a, out var an) ? an : null,
                h.Note, h.CreatedAtUtc)).ToList(),
            actions.Distinct().ToList()));
    }

    // ------------------------------------------------------------------ task list

    public async Task<Result<WorkflowTaskViewPage>> ListTasksAsync(
        MembershipContext ctx, string bucket, int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read") && !ctx.Has("workflow.read"))
            return Result<WorkflowTaskViewPage>.Fail(Errors.Forbidden());
        bucket = (bucket ?? "my").Trim().ToLowerInvariant();
        page = page <= 0 ? 1 : page;
        pageSize = pageSize is < 1 or > 200 ? 50 : pageSize;
        var unitIds = await _store.ListUnitIdsForMemberAsync(ctx.OrgId, ctx.MembershipId, ct);
        WorkflowTaskFilter filter = bucket switch
        {
            "my" => new WorkflowTaskFilter(ctx.OrgId, [ctx.MembershipId], null,
                OpenTaskStatuses, Page: page, PageSize: pageSize),
            "team" => new WorkflowTaskFilter(ctx.OrgId, null, unitIds, OpenTaskStatuses,
                IncludeUnassigned: ctx.Has("workflow.manage") || ctx.Has("workflow.execute"),
                Page: page, PageSize: pageSize),
            "done" => new WorkflowTaskFilter(ctx.OrgId, [ctx.MembershipId], null,
                ["Completed", "Rejected", "Cancelled"], Page: page, PageSize: pageSize),
            "overdue" => new WorkflowTaskFilter(ctx.OrgId, [ctx.MembershipId], unitIds,
                OpenTaskStatuses, OverdueOnly: true, Page: page, PageSize: pageSize),
            // An approval stage may be created unassigned (manual assignment is
            // not exposed anywhere), so the pending queue includes unassigned
            // approvals exactly like the team queue does: otherwise the approval
            // exists in Team Tasks but is invisible under Pending Approval.
            "pending-approval" => new WorkflowTaskFilter(ctx.OrgId, [ctx.MembershipId], unitIds,
                ["WaitingApproval"],
                IncludeUnassigned: ctx.Has("workflow.manage") || ctx.Has("workflow.execute"),
                Page: page, PageSize: pageSize),
            _ => new WorkflowTaskFilter(ctx.OrgId, [ctx.MembershipId], null,
                OpenTaskStatuses, Page: page, PageSize: pageSize)
        };
        var tasks = await _store.ListTasksAsync(filter, ct);
        var total = await _store.CountTasksAsync(filter, ct);
        if (tasks.Count == 0) return Result<WorkflowTaskViewPage>.Ok(new WorkflowTaskViewPage([], total));

        var instanceIds = tasks.Select(t => t.WorkflowInstanceId).Distinct().ToList();
        var instances = await _store.ListInstancesByIdsAsync(ctx.OrgId, instanceIds, ct);
        var instanceById = instances.ToDictionary(i => i.WorkflowInstanceId);
        var definitions = await _store.ListDefinitionsAsync(ctx.OrgId, ct);
        var definitionById = definitions.ToDictionary(d => d.WorkflowDefinitionId);
        var cases = await _store.ListCasesAsync(ctx.OrgId, tasks.Select(t => t.CaseId).Distinct().ToList(), ct);
        var caseById = cases.ToDictionary(c => c.CaseId);
        var members = await _store.ListMembersAsync(ctx.OrgId,
            tasks.Where(t => t.AssignedMembershipId.HasValue).Select(t => t.AssignedMembershipId!.Value)
                .Distinct().ToList(), ct);
        var memberNames = members.ToDictionary(m => m.MembershipId, m => m.DisplayName);
        var units = await _store.ListUnitsAsync(ctx.OrgId, ct);
        var unitNames = units.ToDictionary(u => u.OrgUnitId, u => u.Name);

        var views = new List<WorkflowTaskView>(tasks.Count);
        foreach (var task in tasks)
        {
            instanceById.TryGetValue(task.WorkflowInstanceId, out var instance);
            definitionById.TryGetValue(instance?.WorkflowDefinitionId ?? Guid.Empty, out var definition);
            caseById.TryGetValue(task.CaseId, out var header);
            var stageInstances = instance is null ? [] : await _store.ListStageInstancesAsync(ctx.OrgId, instance.WorkflowInstanceId, ct);
            var si = stageInstances.FirstOrDefault(s => s.WorkflowStageInstanceId == task.WorkflowStageInstanceId);
            WorkflowStage? stage = null;
            if (instance is not null && si is not null)
            {
                var stages = await _store.ListStagesAsync(ctx.OrgId, instance.WorkflowVersionId, ct);
                stage = stages.FirstOrDefault(s => s.WorkflowStageId == si.WorkflowStageId);
            }
            views.Add(ToTaskView(task, stage, header, definition, memberNames, unitNames));
        }
        return Result<WorkflowTaskViewPage>.Ok(new WorkflowTaskViewPage(views, total));
    }

    // ------------------------------------------------------------------ task actions

    public async Task<Result<WorkflowInstanceDetail>> StartTaskAsync(
        MembershipContext ctx, Guid taskId, CancellationToken ct = default)
    {
        var loaded = await LoadTaskContextAsync(ctx, taskId, ct);
        if (loaded.Error is not null) return Result<WorkflowInstanceDetail>.Fail(loaded.Error);
        var (task, instance, stageInstance, stage, stages, transitions, stageInstances) = loaded.Value;
        if (instance.Status != WorkflowInstanceStatus.Running)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("The workflow is not running."));
        if (task.Status != WorkflowTaskStatus.New)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("Only a new task can be started."));
        if (!await CanActAsync(ctx, task, stage, ct))
            return Result<WorkflowInstanceDetail>.Fail(Errors.Forbidden());

        task.Status = WorkflowTaskStatus.InProgress;
        task.StartedAtUtc ??= _clock.UtcNow;
        stageInstance.Status = WorkflowStageInstanceStatus.Active;
        await _store.UpdateTaskAsync(task, ct);
        await _store.UpdateStageInstanceAsync(stageInstance, ct);
        await _store.AddHistoryAsync(NewHistory(ctx, instance, stageInstance, stage,
            "task.started", null, null, task.WorkflowTaskId), ct);
        await _uow.SaveChangesAsync(ct);
        return await GetInstanceAsync(ctx, instance.WorkflowInstanceId, ct);
    }

    public async Task<Result<WorkflowInstanceDetail>> CompleteTaskAsync(
        MembershipContext ctx, Guid taskId, WorkflowTaskActionInput input, CancellationToken ct = default)
    {
        var loaded = await LoadTaskContextAsync(ctx, taskId, ct);
        if (loaded.Error is not null) return Result<WorkflowInstanceDetail>.Fail(loaded.Error);
        var (task, instance, stageInstance, stage, stages, transitions, stageInstances) = loaded.Value;
        if (stage.StageType == WorkflowStageType.Approval)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Validation("An approval stage must be approved or rejected."));
        return await FinishTaskAsync(ctx, task, instance, stageInstance, stage, stages, transitions,
            stageInstances, "Complete", "completed", input, ct);
    }

    public async Task<Result<WorkflowInstanceDetail>> ApproveTaskAsync(
        MembershipContext ctx, Guid taskId, WorkflowTaskActionInput input, CancellationToken ct = default)
    {
        var loaded = await LoadTaskContextAsync(ctx, taskId, ct);
        if (loaded.Error is not null) return Result<WorkflowInstanceDetail>.Fail(loaded.Error);
        var (task, instance, stageInstance, stage, stages, transitions, stageInstances) = loaded.Value;
        if (stage.StageType != WorkflowStageType.Approval)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Validation("Only an approval stage can be approved."));
        if (!transitions.Any(t => t.FromStageId == stage.WorkflowStageId && t.Outcome == WorkflowTransitionOutcome.Approve))
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("This approval stage has no approve transition."));
        return await FinishTaskAsync(ctx, task, instance, stageInstance, stage, stages, transitions,
            stageInstances, "Approve", "approved", input, ct);
    }

    public async Task<Result<WorkflowInstanceDetail>> RejectTaskAsync(
        MembershipContext ctx, Guid taskId, WorkflowRejectInput input, CancellationToken ct = default)
    {
        var reason = (input.Reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Validation("A rejection reason of 3-1000 characters is required."));
        var loaded = await LoadTaskContextAsync(ctx, taskId, ct);
        if (loaded.Error is not null) return Result<WorkflowInstanceDetail>.Fail(loaded.Error);
        var (task, instance, stageInstance, stage, stages, transitions, stageInstances) = loaded.Value;
        if (stage.StageType != WorkflowStageType.Approval)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Validation("Only an approval stage can be rejected."));
        if (!transitions.Any(t => t.FromStageId == stage.WorkflowStageId && t.Outcome == WorkflowTransitionOutcome.Reject))
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("This approval stage has no reject transition."));
        var action = new WorkflowTaskActionInput(reason, input.DoneChecklistKeys);
        return await FinishTaskAsync(ctx, task, instance, stageInstance, stage, stages, transitions,
            stageInstances, "Reject", "rejected", action, ct);
    }

    private async Task<Result<WorkflowInstanceDetail>> FinishTaskAsync(
        MembershipContext ctx, WorkflowTask task, WorkflowInstance instance,
        WorkflowStageInstance stageInstance, WorkflowStage stage,
        IReadOnlyList<WorkflowStage> stages, IReadOnlyList<WorkflowTransition> transitions,
        List<WorkflowStageInstance> stageInstances, string outcome, string historyAction,
        WorkflowTaskActionInput input, CancellationToken ct)
    {
        if (instance.Status != WorkflowInstanceStatus.Running)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("The workflow is not running."));
        if (!IsOpen(task.Status))
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("This task is already closed."));
        // A paused task carries an open block reason: finishing it directly
        // would silently discard the blocker. Resume (which clears the
        // reason) before completing, approving, or rejecting.
        if (task.Status == WorkflowTaskStatus.Paused || task.BlockReason is not null)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict(
                "This task is paused with an open block reason — resume it before finishing."));
        if (!await CanActAsync(ctx, task, stage, ct))
            return Result<WorkflowInstanceDetail>.Fail(Errors.Forbidden());

        var check = ApplyChecklistAndForm(task, stage, input);
        if (check is not null) return Result<WorkflowInstanceDetail>.Fail(check);

        var now = _clock.UtcNow;
        task.Status = outcome == "Reject" ? WorkflowTaskStatus.Rejected : WorkflowTaskStatus.Completed;
        task.Outcome = outcome == "Approve" ? "approved" : outcome == "Reject" ? "rejected" : "completed";
        task.CompletedAtUtc = now;
        task.CompletedByMembershipId = ctx.MembershipId;
        task.StartedAtUtc ??= now;
        task.BlockReason = outcome == "Reject" ? (input.Note ?? string.Empty).Trim() : task.BlockReason;
        stageInstance.Status = outcome == "Reject"
            ? WorkflowStageInstanceStatus.Rejected
            : WorkflowStageInstanceStatus.Completed;
        stageInstance.CompletedAtUtc = now;
        stageInstance.CompletedByMembershipId = ctx.MembershipId;
        stageInstance.Outcome = task.Outcome;
        stageInstance.Notes = input.Note;
        await _store.UpdateTaskAsync(task, ct);
        await _store.UpdateStageInstanceAsync(stageInstance, ct);
        await _store.AddHistoryAsync(NewHistory(ctx, instance, stageInstance, stage,
            "task." + historyAction, task.Outcome, input.Note, task.WorkflowTaskId), ct);

        await AdvanceAsync(ctx, instance, stages, transitions, stage, stageInstance,
            outcome, task.WorkflowTaskId, input.Note, stageInstances, null, 0, ct);
        await TryCompleteAsync(instance, stageInstances, ctx, 0, ct);
        await _audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "workflow.task." + historyAction, "workflow-task", task.WorkflowTaskId.ToString(), "success",
            detail: $"instance={instance.WorkflowInstanceId}", ct: ct);
        await _uow.SaveChangesAsync(ct);
        return await GetInstanceAsync(ctx, instance.WorkflowInstanceId, ct);
    }

    public async Task<Result<WorkflowInstanceDetail>> ReturnTaskAsync(
        MembershipContext ctx, Guid taskId, WorkflowReturnInput input, CancellationToken ct = default)
    {
        var reason = (input.Reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Validation("A return reason of 3-1000 characters is required."));
        var loaded = await LoadTaskContextAsync(ctx, taskId, ct);
        if (loaded.Error is not null) return Result<WorkflowInstanceDetail>.Fail(loaded.Error);
        var (task, instance, stageInstance, stage, stages, transitions, stageInstances) = loaded.Value;
        if (!stage.AllowReturn)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("This stage does not allow returning to a previous stage."));
        if (instance.Status != WorkflowInstanceStatus.Running)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("The workflow is not running."));
        if (!IsOpen(task.Status))
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("This task is already closed."));
        // Same blocked-task invariant as FinishTaskAsync: returning cancels
        // the task, which must not silently discard an open block reason.
        if (task.Status == WorkflowTaskStatus.Paused || task.BlockReason is not null)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict(
                "This task is paused with an open block reason — resume it before returning."));
        if (!await CanActAsync(ctx, task, stage, ct))
            return Result<WorkflowInstanceDetail>.Fail(Errors.Forbidden());

        var targetStage = stages.FirstOrDefault(s => s.WorkflowStageId == input.ToStageId);
        if (targetStage is null)
            return Result<WorkflowInstanceDetail>.Fail(Errors.NotFound("workflow-stage", input.ToStageId.ToString()));
        var targetInstance = stageInstances
            .Where(s => s.WorkflowStageId == targetStage.WorkflowStageId
                && s.Status == WorkflowStageInstanceStatus.Completed)
            .OrderByDescending(s => s.CompletedAtUtc).FirstOrDefault();
        if (targetInstance is null)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Validation("The target stage has not been completed yet."));

        var now = _clock.UtcNow;
        task.Status = WorkflowTaskStatus.Cancelled;
        task.Outcome = "returned";
        task.CompletedAtUtc = now;
        task.CompletedByMembershipId = ctx.MembershipId;
        stageInstance.Status = WorkflowStageInstanceStatus.Cancelled;
        stageInstance.Outcome = "returned";
        stageInstance.CompletedAtUtc = now;
        stageInstance.Notes = reason;
        await _store.UpdateTaskAsync(task, ct);
        await _store.UpdateStageInstanceAsync(stageInstance, ct);
        await _store.AddHistoryAsync(new WorkflowTransitionHistory
        {
            WorkflowTransitionHistoryId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            WorkflowInstanceId = instance.WorkflowInstanceId,
            FromStageId = stage.WorkflowStageId,
            ToStageId = targetStage.WorkflowStageId,
            TaskId = task.WorkflowTaskId,
            Action = "task.returned",
            Outcome = "returned",
            ActorMembershipId = ctx.MembershipId,
            Note = reason,
            CreatedAtUtc = now
        }, ct);

        await ActivateStageAsync(ctx, instance, targetStage, stages, transitions, stageInstances,
            targetInstance.ForkStageInstanceId, 1, ct);
        await _uow.SaveChangesAsync(ct);
        return await GetInstanceAsync(ctx, instance.WorkflowInstanceId, ct);
    }

    public async Task<Result<WorkflowInstanceDetail>> PauseTaskAsync(
        MembershipContext ctx, Guid taskId, string? reason, CancellationToken ct = default)
    {
        var loaded = await LoadTaskContextAsync(ctx, taskId, ct);
        if (loaded.Error is not null) return Result<WorkflowInstanceDetail>.Fail(loaded.Error);
        var (task, instance, stageInstance, stage, _, _, _) = loaded.Value;
        if (task.Status != WorkflowTaskStatus.InProgress)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("Only an in-progress task can be paused."));
        if (!await CanActAsync(ctx, task, stage, ct))
            return Result<WorkflowInstanceDetail>.Fail(Errors.Forbidden());
        task.Status = WorkflowTaskStatus.Paused;
        task.BlockReason = (reason ?? string.Empty).Trim() is { Length: > 0 } r ? r[..Math.Min(1000, r.Length)] : null;
        await _store.UpdateTaskAsync(task, ct);
        await _store.AddHistoryAsync(NewHistory(ctx, instance, stageInstance, stage,
            "task.paused", null, task.BlockReason, task.WorkflowTaskId), ct);
        await _uow.SaveChangesAsync(ct);
        return await GetInstanceAsync(ctx, instance.WorkflowInstanceId, ct);
    }

    public async Task<Result<WorkflowInstanceDetail>> ResumeTaskAsync(
        MembershipContext ctx, Guid taskId, CancellationToken ct = default)
    {
        var loaded = await LoadTaskContextAsync(ctx, taskId, ct);
        if (loaded.Error is not null) return Result<WorkflowInstanceDetail>.Fail(loaded.Error);
        var (task, instance, stageInstance, stage, _, _, _) = loaded.Value;
        if (task.Status != WorkflowTaskStatus.Paused)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("Only a paused task can be resumed."));
        if (!await CanActAsync(ctx, task, stage, ct))
            return Result<WorkflowInstanceDetail>.Fail(Errors.Forbidden());
        task.Status = WorkflowTaskStatus.InProgress;
        task.BlockReason = null;
        await _store.UpdateTaskAsync(task, ct);
        await _store.AddHistoryAsync(NewHistory(ctx, instance, stageInstance, stage,
            "task.resumed", null, null, task.WorkflowTaskId), ct);
        await _uow.SaveChangesAsync(ct);
        return await GetInstanceAsync(ctx, instance.WorkflowInstanceId, ct);
    }

    public async Task<Result<WorkflowInstanceDetail>> AssignTaskAsync(
        MembershipContext ctx, Guid taskId, WorkflowAssignInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("workflow.manage") && !ctx.Has("workflow.assign"))
            return Result<WorkflowInstanceDetail>.Fail(Errors.Forbidden());
        var loaded = await LoadTaskContextAsync(ctx, taskId, ct);
        if (loaded.Error is not null) return Result<WorkflowInstanceDetail>.Fail(loaded.Error);
        var (task, instance, stageInstance, stage, _, _, _) = loaded.Value;
        if (!IsOpen(task.Status))
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("This task is already closed."));
        if (input.MembershipId is null && input.OrgUnitId is null)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Validation("Choose a member or an organizational unit."));

        if (input.MembershipId is { } membershipId)
        {
            var member = await _store.GetMemberAsync(ctx.OrgId, membershipId, ct);
            if (member is null)
                return Result<WorkflowInstanceDetail>.Fail(Errors.NotFound("membership", membershipId.ToString()));
        }
        if (input.OrgUnitId is { } unitId)
        {
            var units = await _store.ListUnitsAsync(ctx.OrgId, ct);
            if (units.All(u => u.OrgUnitId != unitId))
                return Result<WorkflowInstanceDetail>.Fail(Errors.NotFound("org-unit", unitId.ToString()));
        }

        var now = _clock.UtcNow;
        await _store.CloseAssignmentsAsync(ctx.OrgId, taskId, now, ct);
        task.AssignedMembershipId = input.MembershipId;
        task.AssignedOrgUnitId = input.OrgUnitId;
        await _store.UpdateTaskAsync(task, ct);
        await _store.AddAssignmentAsync(new WorkflowTaskAssignment
        {
            WorkflowTaskAssignmentId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            WorkflowTaskId = taskId,
            MembershipId = input.MembershipId ?? Guid.Empty,
            Kind = WorkflowTaskAssignmentKind.Assignee,
            AssignedByMembershipId = ctx.MembershipId,
            AssignedAtUtc = now,
            Reason = string.IsNullOrWhiteSpace(input.Reason) ? null : input.Reason.Trim()[..Math.Min(500, input.Reason.Trim().Length)]
        }, ct);
        await _store.AddHistoryAsync(NewHistory(ctx, instance, stageInstance, stage,
            "task.reassigned", null, input.Reason, task.WorkflowTaskId), ct);
        await NotifyAssignmentAsync(ctx, instance, stageInstance, stage, task, now, ct);
        await _uow.SaveChangesAsync(ct);
        return await GetInstanceAsync(ctx, instance.WorkflowInstanceId, ct);
    }

    // ------------------------------------------------------------------ instance actions

    public async Task<Result<WorkflowInstanceDetail>> PauseInstanceAsync(
        MembershipContext ctx, Guid instanceId, CancellationToken ct = default)
    {
        if (!ctx.Has("workflow.manage") && !ctx.Has("workflow.execute"))
            return Result<WorkflowInstanceDetail>.Fail(Errors.Forbidden());
        var instance = await _store.GetInstanceAsync(ctx.OrgId, instanceId, ct);
        if (instance is null) return Result<WorkflowInstanceDetail>.Fail(Errors.NotFound("workflow-instance", instanceId.ToString()));
        if (instance.Status != WorkflowInstanceStatus.Running)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("Only a running workflow can be paused."));
        instance.Status = WorkflowInstanceStatus.Paused;
        instance.PausedAtUtc = _clock.UtcNow;
        await _store.UpdateInstanceAsync(instance, ct);
        await _store.AddHistoryAsync(new WorkflowTransitionHistory
        {
            WorkflowTransitionHistoryId = Guid.NewGuid(), OrgId = ctx.OrgId,
            WorkflowInstanceId = instanceId, Action = "paused",
            ActorMembershipId = ctx.MembershipId, CreatedAtUtc = _clock.UtcNow
        }, ct);
        await _uow.SaveChangesAsync(ct);
        return await GetInstanceAsync(ctx, instanceId, ct);
    }

    public async Task<Result<WorkflowInstanceDetail>> ResumeInstanceAsync(
        MembershipContext ctx, Guid instanceId, CancellationToken ct = default)
    {
        if (!ctx.Has("workflow.manage") && !ctx.Has("workflow.execute"))
            return Result<WorkflowInstanceDetail>.Fail(Errors.Forbidden());
        var instance = await _store.GetInstanceAsync(ctx.OrgId, instanceId, ct);
        if (instance is null) return Result<WorkflowInstanceDetail>.Fail(Errors.NotFound("workflow-instance", instanceId.ToString()));
        if (instance.Status != WorkflowInstanceStatus.Paused)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("Only a paused workflow can be resumed."));
        instance.Status = WorkflowInstanceStatus.Running;
        instance.PausedAtUtc = null;
        await _store.UpdateInstanceAsync(instance, ct);
        await _store.AddHistoryAsync(new WorkflowTransitionHistory
        {
            WorkflowTransitionHistoryId = Guid.NewGuid(), OrgId = ctx.OrgId,
            WorkflowInstanceId = instanceId, Action = "resumed",
            ActorMembershipId = ctx.MembershipId, CreatedAtUtc = _clock.UtcNow
        }, ct);
        await _uow.SaveChangesAsync(ct);
        return await GetInstanceAsync(ctx, instanceId, ct);
    }

    public async Task<Result<WorkflowInstanceDetail>> CancelInstanceAsync(
        MembershipContext ctx, Guid instanceId, string? reason, CancellationToken ct = default)
    {
        if (!ctx.Has("workflow.manage"))
            return Result<WorkflowInstanceDetail>.Fail(Errors.Forbidden());
        var instance = await _store.GetInstanceAsync(ctx.OrgId, instanceId, ct);
        if (instance is null) return Result<WorkflowInstanceDetail>.Fail(Errors.NotFound("workflow-instance", instanceId.ToString()));
        if (instance.Status is WorkflowInstanceStatus.Completed or WorkflowInstanceStatus.Cancelled)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Conflict("This workflow is already closed."));
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length is < 3 or > 1000)
            return Result<WorkflowInstanceDetail>.Fail(Errors.Validation("A cancellation reason of 3-1000 characters is required."));

        var now = _clock.UtcNow;
        instance.Status = WorkflowInstanceStatus.Cancelled;
        instance.CancelledAtUtc = now;
        instance.CancelReason = reason.Trim();
        var stageInstances = await _store.ListStageInstancesAsync(ctx.OrgId, instanceId, ct);
        foreach (var si in stageInstances.Where(s => s.Status is WorkflowStageInstanceStatus.Active
                     or WorkflowStageInstanceStatus.Pending or WorkflowStageInstanceStatus.WaitingApproval))
        {
            si.Status = WorkflowStageInstanceStatus.Cancelled;
            si.CompletedAtUtc = now;
            si.CompletedByMembershipId = ctx.MembershipId;
            si.Outcome = "cancelled";
            await _store.UpdateStageInstanceAsync(si, ct);
        }
        var tasks = await _store.ListTasksForInstanceAsync(ctx.OrgId, instanceId, ct);
        foreach (var task in tasks.Where(t => IsOpen(t.Status)))
        {
            task.Status = WorkflowTaskStatus.Cancelled;
            task.CompletedAtUtc = now;
            task.CompletedByMembershipId = ctx.MembershipId;
            task.Outcome = "cancelled";
            await _store.UpdateTaskAsync(task, ct);
        }
        await _store.UpdateInstanceAsync(instance, ct);
        await _store.AddHistoryAsync(new WorkflowTransitionHistory
        {
            WorkflowTransitionHistoryId = Guid.NewGuid(), OrgId = ctx.OrgId,
            WorkflowInstanceId = instanceId, Action = "cancelled", Outcome = "cancelled",
            ActorMembershipId = ctx.MembershipId, Note = reason.Trim(), CreatedAtUtc = now
        }, ct);
        await _audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "workflow.cancelled", "workflow-instance", instanceId.ToString(), "success", reason: reason.Trim(), ct: ct);
        await _uow.SaveChangesAsync(ct);
        return await GetInstanceAsync(ctx, instanceId, ct);
    }

    // ------------------------------------------------------------------ engine internals

    private async Task AdvanceAsync(
        MembershipContext ctx, WorkflowInstance instance, IReadOnlyList<WorkflowStage> stages,
        IReadOnlyList<WorkflowTransition> transitions, WorkflowStage fromStage,
        WorkflowStageInstance fromStageInstance, string outcome, Guid? taskId, string? note,
        List<WorkflowStageInstance> stageInstances, Guid? forkId, int depth, CancellationToken ct)
    {
        if (depth > 60) return;
        var outgoing = transitions
            .Where(t => t.FromStageId == fromStage.WorkflowStageId)
            .OrderBy(t => t.SortOrder).ToList();
        if (outgoing.Count == 0) return;

        List<WorkflowTransition> chosen;
        if (fromStage.StageType == WorkflowStageType.Parallel)
        {
            chosen = outgoing.Where(t => t.Outcome != WorkflowTransitionOutcome.Reject).ToList();
        }
        else if (fromStage.StageType == WorkflowStageType.Condition)
        {
            var values = await BuildConditionContextAsync(instance, ct);
            var matched = outgoing.Where(t => EvaluateConditions(t.ConditionJson, values)).ToList();
            chosen = matched.Count > 0
                ? [matched[0]]
                : outgoing.Where(t => string.IsNullOrWhiteSpace(t.ConditionJson)).Take(1).ToList();
            if (chosen.Count == 0) chosen = [outgoing[0]];
        }
        else if (outcome == "Reject")
        {
            chosen = outgoing.Where(t => t.Outcome == WorkflowTransitionOutcome.Reject).Take(1).ToList();
        }
        else
        {
            var wanted = outcome == "Approve"
                ? WorkflowTransitionOutcome.Approve
                : WorkflowTransitionOutcome.Complete;
            chosen = outgoing.Where(t => t.Outcome == wanted).Take(1).ToList();
            if (chosen.Count == 0)
                chosen = outgoing.Where(t => t.Outcome == WorkflowTransitionOutcome.Complete).Take(1).ToList();
        }

        foreach (var transition in chosen)
        {
            var target = stages.FirstOrDefault(s => s.WorkflowStageId == transition.ToStageId);
            if (target is null) continue;
            await _store.AddHistoryAsync(new WorkflowTransitionHistory
            {
                WorkflowTransitionHistoryId = Guid.NewGuid(),
                OrgId = ctx.OrgId,
                WorkflowInstanceId = instance.WorkflowInstanceId,
                FromStageId = fromStage.WorkflowStageId,
                ToStageId = target.WorkflowStageId,
                TaskId = taskId,
                Action = "stage.transition",
                Outcome = transition.Outcome.ToString(),
                ActorMembershipId = ctx.MembershipId,
                Note = note,
                CreatedAtUtc = _clock.UtcNow
            }, ct);
            await ActivateStageAsync(ctx, instance, target, stages, transitions, stageInstances,
                forkId ?? (fromStage.StageType == WorkflowStageType.Parallel
                    ? fromStageInstance.WorkflowStageInstanceId
                    : null), depth + 1, ct);
        }
    }

    private async Task ActivateStageAsync(
        MembershipContext ctx, WorkflowInstance instance, WorkflowStage stage,
        IReadOnlyList<WorkflowStage> stages, IReadOnlyList<WorkflowTransition> transitions,
        List<WorkflowStageInstance> stageInstances, Guid? forkStageInstanceId, int depth,
        CancellationToken ct)
    {
        if (stage.StageType == WorkflowStageType.End)
        {
            var end = NewStageInstance(instance, stage, WorkflowStageInstanceStatus.Completed,
                forkStageInstanceId, stageInstances);
            end.ActivatedAtUtc = _clock.UtcNow;
            end.CompletedAtUtc = _clock.UtcNow;
            end.CompletedByMembershipId = ctx.MembershipId;
            end.Outcome = "completed";
            stageInstances.Add(end);
            await _store.AddStageInstanceAsync(end, ct);
            return;
        }

        var si = NewStageInstance(instance, stage,
            stage.StageType == WorkflowStageType.Approval
                ? WorkflowStageInstanceStatus.WaitingApproval
                : WorkflowStageInstanceStatus.Active,
            forkStageInstanceId, stageInstances);
        si.ActivatedAtUtc = _clock.UtcNow;
        if (stage.DueHours is > 0)
            si.DueAtUtc = _clock.UtcNow.AddHours(stage.DueHours.Value);
        stageInstances.Add(si);
        await _store.AddStageInstanceAsync(si, ct);

        if (stage.StageType is WorkflowStageType.Notification or WorkflowStageType.Condition
            or WorkflowStageType.Parallel)
        {
            if (stage.StageType == WorkflowStageType.Notification)
                await NotifyStageAsync(ctx, instance, stage, si, ct);
            si.Status = WorkflowStageInstanceStatus.Completed;
            si.CompletedAtUtc = _clock.UtcNow;
            si.CompletedByMembershipId = ctx.MembershipId;
            si.Outcome = "automatic";
            await _store.UpdateStageInstanceAsync(si, ct);
            await AdvanceAsync(ctx, instance, stages, transitions, stage, si,
                "Complete", null, null, stageInstances, null, depth + 1, ct);
            return;
        }

        var assigned = await ResolveAssignmentAsync(ctx, stage, ct);
        var task = new WorkflowTask
        {
            WorkflowTaskId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            WorkflowInstanceId = instance.WorkflowInstanceId,
            WorkflowStageInstanceId = si.WorkflowStageInstanceId,
            CaseId = instance.CaseId,
            Title = stage.Name,
            Description = stage.Description,
            Status = stage.StageType == WorkflowStageType.Approval
                ? WorkflowTaskStatus.WaitingApproval
                : WorkflowTaskStatus.New,
            Priority = stage.Priority,
            AssignmentMode = stage.AssignmentMode,
            AssignedMembershipId = assigned.MembershipId,
            AssignedOrgUnitId = assigned.OrgUnitId,
            DueAtUtc = si.DueAtUtc,
            ChecklistStateJson = BuildChecklistState(stage.ChecklistJson),
            FormDataJson = "{}",
            CreatedAtUtc = _clock.UtcNow
        };
        await _store.AddTaskAsync(task, ct);
        if (assigned.MembershipId is { } memberId)
        {
            await _store.AddAssignmentAsync(new WorkflowTaskAssignment
            {
                WorkflowTaskAssignmentId = Guid.NewGuid(),
                OrgId = ctx.OrgId,
                WorkflowTaskId = task.WorkflowTaskId,
                MembershipId = memberId,
                Kind = WorkflowTaskAssignmentKind.Assignee,
                AssignedByMembershipId = ctx.MembershipId,
                AssignedAtUtc = _clock.UtcNow,
                Reason = "workflow-assignment"
            }, ct);
        }
        await NotifyAssignmentAsync(ctx, instance, si, stage, task, _clock.UtcNow, ct);
    }

    private WorkflowStageInstance NewStageInstance(
        WorkflowInstance instance, WorkflowStage stage, WorkflowStageInstanceStatus status,
        Guid? forkStageInstanceId, IReadOnlyList<WorkflowStageInstance> existing) => new()
    {
        WorkflowStageInstanceId = Guid.NewGuid(),
        OrgId = instance.OrgId,
        WorkflowInstanceId = instance.WorkflowInstanceId,
        WorkflowStageId = stage.WorkflowStageId,
        Status = status,
        Attempt = existing.Count(s => s.WorkflowStageId == stage.WorkflowStageId) + 1,
        ForkStageInstanceId = forkStageInstanceId,
        Sequence = existing.Count + 1
    };

    private async Task<(Guid? MembershipId, Guid? OrgUnitId)> ResolveAssignmentAsync(
        MembershipContext ctx, WorkflowStage stage, CancellationToken ct)
    {
        if (stage.AssignmentMode == WorkflowAssignmentMode.Group)
        {
            return stage.AssigneeOrgUnitId is { } unitId ? (null, unitId) : (null, null);
        }
        if (stage.AssignmentMode == WorkflowAssignmentMode.Manual)
        {
            if (stage.AssigneeMembershipId is { } memberId
                && await _store.GetMemberAsync(ctx.OrgId, memberId, ct) is not null)
                return (memberId, null);
            return (null, null);
        }

        var candidates = new List<Guid>();
        if (stage.AssigneeRoleId is { } roleId)
            candidates = await _store.ListRoleMemberIdsAsync(ctx.OrgId, roleId, ct);
        else if (stage.AssigneeOrgUnitId is { } unitId)
            candidates = await _store.ListUnitMemberIdsAsync(ctx.OrgId, unitId, ct);
        candidates = candidates.Distinct().ToList();
        if (candidates.Count == 0) return (null, null);

        Guid? best = null;
        var bestLoad = int.MaxValue;
        foreach (var candidate in candidates)
        {
            var load = await _store.CountOpenTasksAsync(ctx.OrgId, candidate, ct);
            if (load < bestLoad) { bestLoad = load; best = candidate; }
        }
        return (best, null);
    }

    private async Task<bool> CanActAsync(
        MembershipContext ctx, WorkflowTask task, WorkflowStage stage, CancellationToken ct)
    {
        if (ctx.Has("workflow.manage")) return true;
        if (task.AssignedMembershipId == ctx.MembershipId) return true;
        if (task.AssignedOrgUnitId is { } taskUnit
            && await _store.MembershipInUnitAsync(ctx.OrgId, ctx.MembershipId, taskUnit, ct)) return true;
        if (stage.AssigneeMembershipId == ctx.MembershipId) return true;
        if (stage.AssigneeRoleId is { } roleId
            && await _store.MembershipHasRoleAsync(ctx.OrgId, ctx.MembershipId, roleId, ct)) return true;
        if (stage.AssigneeOrgUnitId is { } stageUnit
            && await _store.MembershipInUnitAsync(ctx.OrgId, ctx.MembershipId, stageUnit, ct)) return true;
        if (task.AssignedMembershipId is null && task.AssignedOrgUnitId is null && ctx.Has("workflow.execute"))
            return true;
        return false;
    }

    private Error? ApplyChecklistAndForm(
        WorkflowTask task, WorkflowStage stage, WorkflowTaskActionInput input)
    {
        var schema = ParseFormFields(stage.FormSchemaJson);
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(task.FormDataJson))
        {
            try
            {
                var existing = JsonSerializer.Deserialize<Dictionary<string, string>>(task.FormDataJson, Json);
                if (existing is not null)
                    foreach (var pair in existing) values[pair.Key] = pair.Value;
            }
            catch (JsonException) { }
        }
        if (input.FormValues is not null)
        {
            foreach (var pair in input.FormValues)
            {
                if (schema.All(f => f.Key != pair.Key)) continue;
                values[pair.Key] = (pair.Value ?? string.Empty).Trim();
            }
        }
        foreach (var field in schema.Where(f => f.Required))
        {
            if (!values.TryGetValue(field.Key, out var value) || string.IsNullOrWhiteSpace(value))
                return Errors.Validation($"Field '{field.Label}' is required.");
        }
        task.FormDataJson = JsonSerializer.Serialize(values, Json);

        List<TaskChecklistState> checklist;
        try
        {
            checklist = JsonSerializer.Deserialize<List<TaskChecklistState>>(task.ChecklistStateJson, Json) ?? [];
        }
        catch (JsonException) { checklist = []; }
        var doneKeys = (input.DoneChecklistKeys ?? [])
            .Where(k => !string.IsNullOrWhiteSpace(k)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var now = _clock.UtcNow;
        for (var i = 0; i < checklist.Count; i++)
        {
            var item = checklist[i];
            if (doneKeys.Contains(item.Key) && !item.Done)
                checklist[i] = item with { Done = true, DoneAtUtc = now };
        }
        var missing = checklist.Where(c => c.Required && !c.Done).ToList();
        if (missing.Count > 0)
            return Errors.Validation("Complete the required checklist: " + string.Join(", ", missing.Select(m => m.Label)));
        task.ChecklistStateJson = JsonSerializer.Serialize(checklist, Json);
        return null;
    }

    private async Task TryCompleteAsync(
        WorkflowInstance instance, IReadOnlyList<WorkflowStageInstance> stageInstances,
        MembershipContext ctx, int depth, CancellationToken ct)
    {
        if (depth > 5 || instance.Status != WorkflowInstanceStatus.Running) return;
        if (stageInstances.Any(s => s.Status is WorkflowStageInstanceStatus.Active
            or WorkflowStageInstanceStatus.Pending or WorkflowStageInstanceStatus.WaitingApproval))
            return;
        instance.Status = WorkflowInstanceStatus.Completed;
        instance.CompletedAtUtc = _clock.UtcNow;
        await _store.UpdateInstanceAsync(instance, ct);
        await _store.AddHistoryAsync(new WorkflowTransitionHistory
        {
            WorkflowTransitionHistoryId = Guid.NewGuid(), OrgId = ctx.OrgId,
            WorkflowInstanceId = instance.WorkflowInstanceId, Action = "completed",
            Outcome = "completed", ActorMembershipId = ctx.MembershipId,
            CreatedAtUtc = _clock.UtcNow
        }, ct);
    }

    private async Task<Dictionary<string, string>> BuildConditionContextAsync(
        WorkflowInstance instance, CancellationToken ct)
    {
        var header = await _store.GetCaseAsync(instance.OrgId, instance.CaseId, ct);
        var dueInDays = header?.DueDate is { } due
            ? Math.Max(0, due.DayNumber - DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime).DayNumber)
            : 9999;
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["case.priority"] = header?.Priority ?? "Normal",
            ["case.status"] = header?.Status ?? "Unknown",
            ["case.dueInDays"] = dueInDays.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["case.hasDueDate"] = header?.DueDate is null ? "false" : "true",
            ["instance.startedDaysAgo"] = Math.Max(0,
                (int)(_clock.UtcNow - instance.StartedAtUtc).TotalDays).ToString(
                    System.Globalization.CultureInfo.InvariantCulture)
        };
    }

    internal static bool EvaluateConditions(string? json, IReadOnlyDictionary<string, string> values)
    {
        if (string.IsNullOrWhiteSpace(json)) return true;
        List<WorkflowConditionInput> conditions;
        try
        {
            conditions = JsonSerializer.Deserialize<List<WorkflowConditionInput>>(json, Json) ?? [];
        }
        catch (JsonException) { return false; }
        foreach (var condition in conditions)
        {
            if (!WorkflowConditionFields.Contains(condition.Field)) return false;
            if (!values.TryGetValue(condition.Field, out var actual)) return false;
            var expected = condition.Value ?? string.Empty;
            var op = (condition.Operator ?? "eq").ToLowerInvariant();
            var match = op switch
            {
                "exists" => true,
                "eq" => string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase),
                "neq" => !string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase),
                "in" => expected.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Any(v => string.Equals(v, actual, StringComparison.OrdinalIgnoreCase)),
                "gt" => Compare(actual, expected) > 0,
                "gte" => Compare(actual, expected) >= 0,
                "lt" => Compare(actual, expected) < 0,
                "lte" => Compare(actual, expected) <= 0,
                _ => false
            };
            if (!match) return false;
        }
        return true;
    }

    private static int Compare(string actual, string expected)
    {
        if (decimal.TryParse(actual, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var a)
            && decimal.TryParse(expected, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var b))
            return a.CompareTo(b);
        return string.Compare(actual, expected, StringComparison.OrdinalIgnoreCase);
    }

    private async Task NotifyStageAsync(
        MembershipContext ctx, WorkflowInstance instance, WorkflowStage stage,
        WorkflowStageInstance stageInstance, CancellationToken ct)
    {
        var recipients = new List<Guid>();
        var unitId = stage.AssigneeOrgUnitId;
        if (unitId is { } unit) recipients.AddRange(await _store.ListUnitMemberIdsAsync(ctx.OrgId, unit, ct));
        if (stage.AssigneeMembershipId is { } member) recipients.Add(member);
        foreach (var membershipId in recipients.Distinct())
            await NotifyMemberAsync(ctx, instance, stageInstance, stage, null, membershipId, ct);
    }

    private async Task NotifyAssignmentAsync(
        MembershipContext ctx, WorkflowInstance instance, WorkflowStageInstance stageInstance,
        WorkflowStage stage, WorkflowTask task, DateTimeOffset now, CancellationToken ct)
    {
        var recipients = new List<Guid>();
        if (task.AssignedMembershipId is { } member) recipients.Add(member);
        if (task.AssignedOrgUnitId is { } unit)
            recipients.AddRange(await _store.ListUnitMemberIdsAsync(ctx.OrgId, unit, ct));
        foreach (var membershipId in recipients.Distinct())
            await NotifyMemberAsync(ctx, instance, stageInstance, stage, task, membershipId, ct);
    }

    private async Task NotifyMemberAsync(
        MembershipContext ctx, WorkflowInstance instance, WorkflowStageInstance stageInstance,
        WorkflowStage stage, WorkflowTask? task, Guid membershipId, CancellationToken ct)
    {
        var member = await _store.GetMemberAsync(ctx.OrgId, membershipId, ct);
        if (member is null || member.UserId is null || member.UserId == Guid.Empty) return;
        var resourceId = task?.WorkflowTaskId ?? stageInstance.WorkflowStageInstanceId;
        var dedupe = $"{NotificationEvents.WorkflowTaskAssigned}:workflow-task:{resourceId:N}:{member.UserId:N}";
        await _notifications.CreateAsync(ctx.OrgId, member.UserId.Value,
            NotificationEvents.WorkflowTaskAssigned, "workflow", "workflow-task", resourceId,
            instance.CaseId, ctx.MembershipId, ct, dedupe);
    }

    private WorkflowTransitionHistory NewHistory(
        MembershipContext ctx, WorkflowInstance instance, WorkflowStageInstance si,
        WorkflowStage stage, string action, string? outcome, string? note, Guid? taskId = null) => new()
    {
        WorkflowTransitionHistoryId = Guid.NewGuid(),
        OrgId = ctx.OrgId,
        WorkflowInstanceId = instance.WorkflowInstanceId,
        FromStageId = stage.WorkflowStageId,
        TaskId = taskId,
        Action = action,
        Outcome = outcome,
        ActorMembershipId = ctx.MembershipId,
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(2000, note.Trim().Length)],
        CreatedAtUtc = _clock.UtcNow
    };

    private async Task<WorkflowInstanceView> ToInstanceViewAsync(
        Guid orgId, WorkflowInstance instance, CancellationToken ct)
    {
        var definition = await _store.GetDefinitionAsync(orgId, instance.WorkflowDefinitionId, ct);
        var version = await _store.GetVersionAsync(orgId, instance.WorkflowVersionId, ct);
        var header = await _store.GetCaseAsync(orgId, instance.CaseId, ct);
        var stages = await _store.ListStagesAsync(orgId, instance.WorkflowVersionId, ct);
        var stageInstances = await _store.ListStageInstancesAsync(orgId, instance.WorkflowInstanceId, ct);
        var tasks = await _store.ListTasksForInstanceAsync(orgId, instance.WorkflowInstanceId, ct);
        return ToInstanceView(instance, definition, version, header, stageInstances, stages, tasks);
    }

    private static WorkflowInstanceView ToInstanceView(
        WorkflowInstance instance, WorkflowDefinition? definition, WorkflowVersion? version,
        WorkflowCaseHeader? header, IReadOnlyList<WorkflowStageInstance> stageInstances,
        IReadOnlyList<WorkflowStage> stages, IReadOnlyList<WorkflowTask> tasks)
    {
        var stageById = stages.ToDictionary(s => s.WorkflowStageId);
        var active = stageInstances.Where(s => s.Status is WorkflowStageInstanceStatus.Active
            or WorkflowStageInstanceStatus.WaitingApproval).ToList();
        var names = active.Select(s => stageById.GetValueOrDefault(s.WorkflowStageId)?.Name)
            .Where(n => n is not null).Cast<string>().Distinct().ToList();
        var current = names.Count == 0 ? null : string.Join(" + ", names);
        return new WorkflowInstanceView(
            instance.WorkflowInstanceId, instance.WorkflowDefinitionId,
            definition?.Name ?? "?", instance.WorkflowVersionId, version?.VersionNumber ?? 0,
            instance.CaseId, header?.CaseNumber ?? "?", instance.Status.ToString(),
            instance.StartedAtUtc, instance.CompletedAtUtc, names, current,
            tasks.Count(t => IsOpen(t.Status)));
    }

    public static WorkflowTaskView ToTaskView(
        WorkflowTask task, WorkflowStage? stage, WorkflowCaseHeader? header,
        WorkflowDefinition? definition, IReadOnlyDictionary<Guid, string> memberNames,
        IReadOnlyDictionary<Guid, string> unitNames)
    {
        var form = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(task.FormDataJson, Json);
            if (parsed is not null)
                foreach (var pair in parsed) form[pair.Key] = pair.Value;
        }
        catch (JsonException) { }
        List<TaskChecklistState> checklist;
        try
        {
            checklist = JsonSerializer.Deserialize<List<TaskChecklistState>>(task.ChecklistStateJson, Json) ?? [];
        }
        catch (JsonException) { checklist = []; }
        return new WorkflowTaskView(
            task.WorkflowTaskId, task.WorkflowInstanceId, task.WorkflowStageInstanceId,
            task.CaseId, header?.CaseNumber, definition?.WorkflowDefinitionId ?? Guid.Empty,
            definition?.Name, task.Title, task.Description,
            stage?.StageType.ToString(), stage?.AllowReturn ?? false, task.Status.ToString(),
            task.Priority.ToString(), task.AssignmentMode.ToString(),
            task.AssignedMembershipId,
            task.AssignedMembershipId is { } m && memberNames.TryGetValue(m, out var mn) ? mn : null,
            task.AssignedOrgUnitId,
            task.AssignedOrgUnitId is { } u && unitNames.TryGetValue(u, out var un) ? un : null,
            task.DueAtUtc,
            task.DueAtUtc is { } due && IsOpen(task.Status) && due < DateTimeOffset.UtcNow,
            task.StartedAtUtc, task.CompletedAtUtc, task.Outcome, task.BlockReason,
            form,
            checklist.Select(c => new WorkflowTaskChecklistView(
                c.Key, c.Label, c.Required, c.Done, c.DoneByMembershipId, c.DoneAtUtc)).ToList(),
            task.CreatedAtUtc);
    }

    private static string BuildChecklistState(string json)
    {
        var items = ParseChecklist(json);
        return JsonSerializer.Serialize(items.Select(i => new TaskChecklistState(
            i.Key, i.Label, i.Required, false, null, null)).ToList(), Json);
    }

    private static bool IsOpen(WorkflowTaskStatus status) => status is
        WorkflowTaskStatus.New or WorkflowTaskStatus.InProgress
        or WorkflowTaskStatus.Paused or WorkflowTaskStatus.WaitingApproval;

    private sealed record TaskChecklistState(
        string Key, string Label, bool Required, bool Done,
        Guid? DoneByMembershipId, DateTimeOffset? DoneAtUtc);

    private sealed record TaskContext(
        WorkflowTask Task, WorkflowInstance Instance, WorkflowStageInstance StageInstance,
        WorkflowStage Stage, IReadOnlyList<WorkflowStage> Stages,
        IReadOnlyList<WorkflowTransition> Transitions, List<WorkflowStageInstance> StageInstances);

    private sealed record TaskContextResult(TaskContext? Value, Error? Error);

    private async Task<TaskContextResult> LoadTaskContextAsync(
        MembershipContext ctx, Guid taskId, CancellationToken ct)
    {
        var task = await _store.GetTaskAsync(ctx.OrgId, taskId, ct);
        if (task is null)
            return new TaskContextResult(null, Errors.NotFound("workflow-task", taskId.ToString()));
        var instance = await _store.GetInstanceAsync(ctx.OrgId, task.WorkflowInstanceId, ct);
        if (instance is null)
            return new TaskContextResult(null, Errors.NotFound("workflow-instance", task.WorkflowInstanceId.ToString()));
        var stageInstances = await _store.ListStageInstancesAsync(ctx.OrgId, instance.WorkflowInstanceId, ct);
        var stageInstance = stageInstances.FirstOrDefault(s => s.WorkflowStageInstanceId == task.WorkflowStageInstanceId);
        if (stageInstance is null)
            return new TaskContextResult(null, Errors.NotFound("workflow-stage-instance", task.WorkflowStageInstanceId.ToString()));
        var stages = await _store.ListStagesAsync(ctx.OrgId, instance.WorkflowVersionId, ct);
        var stage = stages.FirstOrDefault(s => s.WorkflowStageId == stageInstance.WorkflowStageId);
        if (stage is null)
            return new TaskContextResult(null, Errors.NotFound("workflow-stage", stageInstance.WorkflowStageId.ToString()));
        var transitions = await _store.ListTransitionsAsync(ctx.OrgId, instance.WorkflowVersionId, ct);
        return new TaskContextResult(new TaskContext(
            task, instance, stageInstance, stage, stages, transitions, stageInstances), null);
    }
}
