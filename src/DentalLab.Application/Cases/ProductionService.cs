// M08: production service — task lifecycle, assignment, QC verdicts and rework.
// Lifecycle (enforced here, never in the UI):
//   Open -> InProgress (start; requires an assignee)
//   Open|InProgress -> Blocked (block; requires a reason)
//   Blocked -> InProgress (unblock)
//   Open|InProgress|Blocked -> Completed (complete; requires a completion note)
//   Open|Blocked -> Cancelled (cancel; tasks.cancel)
//   Reassign any non-terminal state (tasks.assign; target must be an active org member)
// Tasks exist only on Accepted cases: production starts at acceptance in this domain.
// Inspections are append-only verdicts on Accepted cases (quality.inspect); Fail requires a
// reason and a Fail may spawn exactly one rework task via CreateReworkAsync (idempotent per
// inspection: a second call for the same inspection returns the existing task).
// Tenant isolation: every id is re-checked against ctx.OrgId; foreign ids are blind 404s.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Cases;

public sealed record TaskDetails(
    Guid TaskId, Guid CaseId, string Kind, string? SourceInspectionId, string Title, string? Notes,
    string Status, Guid? AssignedMembershipId, Guid? RequiredSkillId, DateOnly? DueDate, string? StatusNote,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc,
    string Priority = "Normal", Guid? ParentTaskId = null,
    // Base64 rowversion token (see RowVersionCodec) — echo as expectedRowVersion on updates.
    string? RowVersion = null);

public sealed record TaskInput(
    string Title, string? Notes, Guid? AssignedMembershipId, DateOnly? DueDate,
    Guid? RequiredSkillId = null, string? Priority = null);

public sealed record TaskUpdate(
    string? Title, string? Notes, DateOnly? DueDate, bool ClearDueDate, string? Priority,
    Guid? ParentTaskId = null, bool ClearParent = false);

// M38: bulk-operation result. Per-record outcomes — partial failures are data,
// never silent: callers get succeeded ids plus each failure's code + message.
public sealed record BulkTaskItem(Guid TaskId, string Status);
public sealed record BulkTaskFailure(Guid TaskId, string Code, string Message);
public sealed record BulkTaskResult(
    IReadOnlyList<BulkTaskItem> Succeeded, IReadOnlyList<BulkTaskFailure> Failed);

// G13: checklist step DTO (position assigned server-side, append-only order).
public sealed record ChecklistItemDetails(
    Guid ItemId, Guid TaskId, string Text, bool IsDone, int Position,
    DateTimeOffset? DoneAtUtc);

// Task discussion entry DTO (flat chronological thread, author attribution,
// optional reference to a file already linked to the task's case).
public sealed record TaskCommentDetails(
    Guid CommentId, Guid TaskId, Guid AuthorMembershipId, string Body, Guid? AttachmentAssetId,
    DateTimeOffset CreatedAtUtc);

// REQ-TSK-01: dependency edge DTO (titles resolved for display; links are ids).
public sealed record TaskDependencyDetails(
    Guid TaskId, Guid DependsOnTaskId, string DependsOnTitle, string DependsOnStatus,
    DateTimeOffset CreatedAtUtc);

public sealed record InspectionDetails(
    Guid InspectionId, Guid CaseId, Guid? TaskId, string Verdict, string? Reason,
    Guid InspectorMembershipId, DateTimeOffset CreatedAtUtc,
    Guid? TemplateId = null, int? TemplateRevisionNumber = null,
    string ReviewStatus = "PendingReview", Guid? ReviewedByMembershipId = null,
    DateTimeOffset? ReviewedAtUtc = null, string? ReviewNote = null);

// G15: quality summary over recent inspections (rule-based rates, no judgments).
public sealed record QualityDefect(
    string Reason, int Count);

public sealed record QualityFailure(
    Guid InspectionId, Guid CaseId, string CaseNumber, string? Reason,
    DateTimeOffset CreatedAtUtc);

public sealed record QualitySummary(
    int Inspected, int Passed, int Failed, double FailRate,
    int ReworkTasks, IReadOnlyList<QualityDefect> TopDefects,
    IReadOnlyList<QualityFailure> RecentFailures);

/// <summary>Phase 41: accepted cases with zero recorded inspections. Closed
/// cases are excluded by design (nothing to inspect anymore); the accepted
/// window is bounded like the quality summary's recent window.</summary>
public sealed record PendingInspectionCase(
    Guid CaseId, string CaseNumber, string PatientRef, string Priority,
    DateOnly? DueDate);

public sealed class ProductionService(
    IProductionTaskStore tasks,
    ITaskChecklistStore checklist,
    ITaskDependencyStore dependencies,
    ITaskCommentStore comments,
    IQualityInspectionStore inspections,
    ICaseStore cases,
    ICaseHistoryStore history,
    IMembershipStore memberships,
    ISkillStore skills,
    DentalLab.Application.Files.Ports.IAssetStore assets,
    DentalLab.Application.Files.Ports.ICaseAssetLinkStore caseAssets,
    DentalLab.Application.Quality.Ports.IQualityTemplateStore qualityTemplates,
    DentalLab.Application.Quality.Ports.IQualityTemplateRevisionStore qualityTemplateRevisions,
    IWorkforceAssignmentGate workforceGate,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs,
    NotificationService notifications)
{
    private static bool IsTerminal(ProductionTaskStatus s) =>
        s is ProductionTaskStatus.Completed or ProductionTaskStatus.Cancelled;

    private async Task<Result> CheckWorkforceAssignmentAsync(
        MembershipContext ctx, Guid membershipId, Guid taskId, Guid? requiredSkillId,
        string? operationKey, string? operationName, Guid? workcellId, Guid? equipmentId, CancellationToken ct)
    {
        var gate = await workforceGate.CheckAsync(new WorkforceAssignmentCheckRequest(
            ctx.OrgId, membershipId, taskId, requiredSkillId, operationKey, operationName,
            workcellId, equipmentId), ct);
        if (gate.Allowed) return Result.Ok();
        var detail = string.Join(" ", new[] { gate.Summary }.Concat(gate.Reasons)
            .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct());
        if (detail.Length > 1000) detail = detail[..1000];
        return Result.Fail(Errors.Validation(detail));
    }

    private async Task RecordWorkforceAssignmentAsync(
        MembershipContext ctx, Guid taskId, Guid caseId, Guid? technicianId, Guid? previousTechnicianId,
        string action, string? reason, Guid? requiredSkillId, string? operationKey = null,
        string? operationName = null, Guid? workcellId = null, Guid? equipmentId = null,
        int? plannedMinutes = null, DateTimeOffset? startUtc = null, DateTimeOffset? endUtc = null)
    {
        await workforceGate.RecordAssignmentAsync(new WorkforceAssignmentHistoryRequest(
            ctx.OrgId, taskId, caseId, ctx.MembershipId, technicianId, previousTechnicianId,
            action, "Production", reason, requiredSkillId, operationKey, operationName,
            workcellId, equipmentId, plannedMinutes, startUtc, endUtc));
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

    public async Task<Result<TaskPage>> SearchTasksAsync(
        MembershipContext ctx, Guid? caseId, string? assignedTo, string? status, string? kind,
        bool overdueOnly = false, string? priority = null, string? sort = null,
        int page = 1, int pageSize = 50, CancellationToken ct = default, bool undatedOnly = false,
        string? query = null)
    {
        if (!ctx.Has("tasks.read")) return Result<TaskPage>.Fail(Errors.Forbidden());
        if (query is { Length: > 100 })
            return Result<TaskPage>.Fail(Errors.Validation("Task search is limited to 100 characters."));
        if (caseId.HasValue)
        {
            var kase = await cases.GetAsync(caseId.Value, ct);
            if (kase is null || kase.OrgId != ctx.OrgId || !Enterprise.BranchScope.CanAccess(ctx, kase.BranchId))
                return Result<TaskPage>.Fail(Errors.NotFound("case", caseId.Value.ToString()));
        }
        if (status is not null && !Enum.TryParse<ProductionTaskStatus>(status, ignoreCase: true, out _))
            return Result<TaskPage>.Fail(Errors.Validation("Unknown task status filter."));
        if (kind is not null && !Enum.TryParse<ProductionTaskKind>(kind, ignoreCase: true, out _))
            return Result<TaskPage>.Fail(Errors.Validation("Unknown task kind filter."));
        if (priority is not null && !Enum.TryParse<ProductionTaskPriority>(priority, ignoreCase: true, out _))
            return Result<TaskPage>.Fail(Errors.Validation("Unknown task priority filter."));
        if (sort is not null && sort is not ("due" or "priority" or "created"))
            return Result<TaskPage>.Fail(Errors.Validation("Task sort must be due, priority, or created."));

        Guid? assigneeId = null;
        var onlyUnassigned = false;
        if (!string.IsNullOrWhiteSpace(assignedTo))
        {
            if (string.Equals(assignedTo, "me", StringComparison.OrdinalIgnoreCase))
                assigneeId = ctx.MembershipId;
            else if (string.Equals(assignedTo, "unassigned", StringComparison.OrdinalIgnoreCase))
                onlyUnassigned = true;
            else if (Guid.TryParse(assignedTo, out var parsed))
            {
                var member = await memberships.GetAsync(parsed, ct);
                if (member is null || member.OrgId != ctx.OrgId || member.Status != Domain.Identity.MembershipStatus.Active)
                    return Result<TaskPage>.Ok(new TaskPage([], 0));
                assigneeId = parsed;
            }
            else return Result<TaskPage>.Fail(Errors.Validation("Unknown assignee filter."));
        }

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var scopedBranch = Enterprise.BranchScope.IsScoped(ctx) ? ctx.BranchId : null;
        var result = await tasks.SearchAsync(ctx.OrgId, caseId, assigneeId, onlyUnassigned, status, kind,
            overdueOnly, today, priority, sort,
            page <= 0 ? 1 : page, pageSize is < 1 or > 200 ? 50 : pageSize, ct, undatedOnly, scopedBranch,
            query: query);
        return Result<TaskPage>.Ok(result);
    }

    public async Task<Result<TaskDetails>> CreateTaskAsync(
        MembershipContext ctx, Guid caseId, TaskInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.create")) return Result<TaskDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TaskDetails>.Fail(writable.Error);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<TaskDetails>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (kase.Status != CaseStatus.Accepted)
            return Result<TaskDetails>.Fail(Errors.Conflict(
                $"Production tasks require an accepted case (current: {kase.Status})."));

        var title = (input.Title ?? string.Empty).Trim();
        if (title.Length < 1 || title.Length > 200)
            return Result<TaskDetails>.Fail(Errors.Validation("Task title is required (1-200 characters)."));
        var notes = BlankToNull(input.Notes);
        if (notes is not null && notes.Length > 2000)
            return Result<TaskDetails>.Fail(Errors.Validation("Task notes are limited to 2000 characters."));
        var priority = ProductionTaskPriority.Normal;
        if (input.Priority is not null)
        {
            if (!Enum.TryParse<ProductionTaskPriority>(input.Priority, ignoreCase: true, out var parsed))
                return Result<TaskDetails>.Fail(Errors.Validation("Unknown task priority (Low, Normal, High, Urgent)."));
            priority = parsed;
        }

        Guid? assignee = null;
        if (input.AssignedMembershipId.HasValue)
        {
            var member = await memberships.GetAsync(input.AssignedMembershipId.Value, ct);
            if (member is null || member.OrgId != ctx.OrgId || member.Status != Domain.Identity.MembershipStatus.Active)
                return Result<TaskDetails>.Fail(Errors.Validation("Assignment requires an active member of this organization."));
            assignee = member.MembershipId;
        }

        Domain.Identity.Skill? requiredSkill = null;
        if (input.RequiredSkillId.HasValue)
        {
            var resolved = await ResolveRequiredSkillAsync(ctx, input.RequiredSkillId.Value, ct);
            if (resolved.IsFailure) return Result<TaskDetails>.Fail(resolved.Error);
            requiredSkill = resolved.Value;
        }
        if (assignee.HasValue)
        {
            var holds = await MemberHoldsSkillAsync(ctx, assignee.Value, requiredSkill, ct);
            if (holds.IsFailure) return Result<TaskDetails>.Fail(holds.Error);
            var gate = await CheckWorkforceAssignmentAsync(ctx, assignee.Value, Guid.Empty, requiredSkill?.SkillId,
                null, null, null, null, ct);
            if (gate.IsFailure) return Result<TaskDetails>.Fail(gate.Error);
        }

        var task = new ProductionTask
        {
            TaskId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Kind = ProductionTaskKind.Standard,
            Title = title,
            Notes = notes,
            Status = ProductionTaskStatus.Open,
            Priority = priority,
            AssignedMembershipId = assignee,
            RequiredSkillId = requiredSkill?.SkillId,
            DueDate = input.DueDate,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await tasks.AddAsync(task, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = caseId, Action = "case.task-created",
            ActorMembershipId = ctx.MembershipId, Detail = title, CreatedAtUtc = clock.UtcNow
        }, ct);
        await NotifyAssigneeAsync(ctx, caseId, task.TaskId, assignee, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "task.created",
            "case", caseId.ToString(), "success", detail: title, ct: ct);
        if (assignee.HasValue)
            await RecordWorkforceAssignmentAsync(ctx, task.TaskId, caseId, assignee, null, "Assigned",
                "Task created with assignee", requiredSkill?.SkillId);
        return Result<TaskDetails>.Ok(ToDetails(task));
    }

    /// <summary>Validates a subtask link: same case+org, parent is top-level and
    /// non-terminal, no self-link, and the task itself has no subtasks
    /// (keeps the tree exactly one level deep — cycles impossible).</summary>
    private async Task<Result<Guid?>> ResolveParentAsync(
        MembershipContext ctx, ProductionTask task, Guid parentTaskId, CancellationToken ct)
    {
        if (parentTaskId == Guid.Empty)
            return Result<Guid?>.Fail(Errors.Validation("Unknown parent task."));
        if (parentTaskId == task.TaskId)
            return Result<Guid?>.Fail(Errors.Validation("A task cannot be its own subtask."));
        var parent = await tasks.GetAsync(parentTaskId, ct);
        if (parent is null || parent.OrgId != ctx.OrgId)
            return Result<Guid?>.Fail(Errors.NotFound("task", parentTaskId.ToString()));
        if (parent.CaseId != task.CaseId)
            return Result<Guid?>.Fail(Errors.Validation("Subtasks must belong to the same case."));
        if (parent.ParentTaskId.HasValue)
            return Result<Guid?>.Fail(Errors.Validation("Only top-level tasks may have subtasks."));
        if (IsTerminal(parent.Status))
            return Result<Guid?>.Fail(Errors.Conflict(
                $"Completed or cancelled tasks cannot take subtasks (current: {parent.Status})."));
        var children = await tasks.ListByParentAsync(ctx.OrgId, task.TaskId, ct);
        if (children.Count > 0)
            return Result<Guid?>.Fail(Errors.Conflict("Tasks with subtasks cannot themselves become subtasks."));
        return Result<Guid?>.Ok(parent.TaskId);
    }

    /// <summary>Field-level task edit (title, notes, due date, priority, parent link).
    /// Status never moves here — transitions stay on their gated endpoints.
    /// Null fields are left unchanged; empty notes clear; due date clears only
    /// via ClearDueDate. Terminal tasks accept edits (documentation fixes).</summary>
    public async Task<Result<TaskDetails>> UpdateTaskAsync(
        MembershipContext ctx, Guid taskId, TaskUpdate input, CancellationToken ct = default,
        string? expectedRowVersion = null)
    {
        if (!ctx.Has("tasks.update")) return Result<TaskDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TaskDetails>.Fail(writable.Error);
        var task = await LoadTaskAsync(ctx, taskId, ct);
        if (task is null) return Result<TaskDetails>.Fail(Errors.NotFound("task", taskId.ToString()));

        // Optional optimistic concurrency: a caller that read a version must still hold it,
        // otherwise a concurrent edit would be silently overwritten (last write wins).
        // EF's own rowversion check still guards the save below (race after this read).
        if (!RowVersionCodec.Matches(expectedRowVersion, task.RowVersion))
            return Result<TaskDetails>.Fail(Errors.Conflict("This task changed in another session; reload before saving."));

        var changes = new List<string>();
        if (input.Title is not null)
        {
            var title = input.Title.Trim();
            if (title.Length < 1 || title.Length > 200)
                return Result<TaskDetails>.Fail(Errors.Validation("Task title is required (1-200 characters)."));
            if (!string.Equals(title, task.Title, StringComparison.Ordinal))
            {
                task.Title = title;
                changes.Add("title");
            }
        }
        if (input.Notes is not null)
        {
            var notes = BlankToNull(input.Notes);
            if (notes is not null && notes.Length > 2000)
                return Result<TaskDetails>.Fail(Errors.Validation("Task notes are limited to 2000 characters."));
            if (notes != task.Notes)
            {
                task.Notes = notes;
                changes.Add("notes");
            }
        }
        if (input is { ClearDueDate: true, DueDate: not null })
            return Result<TaskDetails>.Fail(Errors.Validation("Specify either a due date or clearDueDate, not both."));
        if (input is { ClearParent: true, ParentTaskId: not null })
            return Result<TaskDetails>.Fail(Errors.Validation("Specify either a parent task or clearParent, not both."));
        if (input.ClearDueDate)
        {
            if (task.DueDate.HasValue)
            {
                task.DueDate = null;
                changes.Add("due date cleared");
            }
        }
        else if (input.DueDate.HasValue && input.DueDate != task.DueDate)
        {
            task.DueDate = input.DueDate;
            changes.Add($"due {input.DueDate:yyyy-MM-dd}");
        }
        if (input.Priority is not null)
        {
            if (!Enum.TryParse<ProductionTaskPriority>(input.Priority, ignoreCase: true, out var parsed))
                return Result<TaskDetails>.Fail(Errors.Validation("Unknown task priority (Low, Normal, High, Urgent)."));
            if (parsed != task.Priority)
            {
                task.Priority = parsed;
                changes.Add($"priority {parsed}");
            }
        }
        if (input.ClearParent)
        {
            if (task.ParentTaskId.HasValue)
            {
                task.ParentTaskId = null;
                changes.Add("detached from parent task");
            }
        }
        else if (input.ParentTaskId.HasValue)
        {
            var link = await ResolveParentAsync(ctx, task, input.ParentTaskId.Value, ct);
            if (link.IsFailure) return Result<TaskDetails>.Fail(link.Error);
            if (link.Value != task.ParentTaskId)
            {
                task.ParentTaskId = link.Value;
                changes.Add("attached as subtask");
            }
        }

        if (changes.Count == 0) return Result<TaskDetails>.Ok(ToDetails(task));
        return await SaveTaskAsync(ctx, task, "case.task-updated", string.Join(", ", changes), ct);
    }

    /// <summary>Create a subtask under a top-level parent (case/org inherited).
    /// Single-level only: the parent must itself have no parent.</summary>
    public async Task<Result<TaskDetails>> CreateSubtaskAsync(
        MembershipContext ctx, Guid parentTaskId, TaskInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.create")) return Result<TaskDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TaskDetails>.Fail(writable.Error);
        var parent = await LoadTaskAsync(ctx, parentTaskId, ct);
        if (parent is null) return Result<TaskDetails>.Fail(Errors.NotFound("task", parentTaskId.ToString()));
        if (parent.ParentTaskId.HasValue)
            return Result<TaskDetails>.Fail(Errors.Validation("Only top-level tasks may have subtasks."));
        if (IsTerminal(parent.Status))
            return Result<TaskDetails>.Fail(Errors.Conflict(
                $"Completed or cancelled tasks cannot take subtasks (current: {parent.Status})."));
        var kase = await cases.GetAsync(parent.CaseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<TaskDetails>.Fail(Errors.NotFound("case", parent.CaseId.ToString()));
        if (kase.Status != CaseStatus.Accepted)
            return Result<TaskDetails>.Fail(Errors.Conflict(
                $"Production tasks require an accepted case (current: {kase.Status})."));

        var title = (input.Title ?? string.Empty).Trim();
        if (title.Length < 1 || title.Length > 200)
            return Result<TaskDetails>.Fail(Errors.Validation("Task title is required (1-200 characters)."));
        var notes = BlankToNull(input.Notes);
        if (notes is not null && notes.Length > 2000)
            return Result<TaskDetails>.Fail(Errors.Validation("Task notes are limited to 2000 characters."));
        var priority = ProductionTaskPriority.Normal;
        if (input.Priority is not null)
        {
            if (!Enum.TryParse<ProductionTaskPriority>(input.Priority, ignoreCase: true, out var parsed))
                return Result<TaskDetails>.Fail(Errors.Validation("Unknown task priority (Low, Normal, High, Urgent)."));
            priority = parsed;
        }

        Guid? assignee = null;
        if (input.AssignedMembershipId.HasValue)
        {
            var member = await memberships.GetAsync(input.AssignedMembershipId.Value, ct);
            if (member is null || member.OrgId != ctx.OrgId || member.Status != Domain.Identity.MembershipStatus.Active)
                return Result<TaskDetails>.Fail(Errors.Validation("Assignment requires an active member of this organization."));
            assignee = member.MembershipId;
        }

        Domain.Identity.Skill? requiredSkill = null;
        if (input.RequiredSkillId.HasValue)
        {
            var resolved = await ResolveRequiredSkillAsync(ctx, input.RequiredSkillId.Value, ct);
            if (resolved.IsFailure) return Result<TaskDetails>.Fail(resolved.Error);
            requiredSkill = resolved.Value;
        }
        if (assignee.HasValue)
        {
            var holds = await MemberHoldsSkillAsync(ctx, assignee.Value, requiredSkill, ct);
            if (holds.IsFailure) return Result<TaskDetails>.Fail(holds.Error);
            var gate = await CheckWorkforceAssignmentAsync(ctx, assignee.Value, Guid.Empty, requiredSkill?.SkillId,
                null, null, null, null, ct);
            if (gate.IsFailure) return Result<TaskDetails>.Fail(gate.Error);
        }

        var task = new ProductionTask
        {
            TaskId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = parent.CaseId,
            Kind = ProductionTaskKind.Standard,
            Title = title,
            Notes = notes,
            Status = ProductionTaskStatus.Open,
            Priority = priority,
            ParentTaskId = parent.TaskId,
            AssignedMembershipId = assignee,
            RequiredSkillId = requiredSkill?.SkillId,
            DueDate = input.DueDate,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await tasks.AddAsync(task, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = parent.CaseId, Action = "case.task-created",
            ActorMembershipId = ctx.MembershipId, Detail = $"{title} (subtask of {parent.Title})", CreatedAtUtc = clock.UtcNow
        }, ct);
        await NotifyAssigneeAsync(ctx, parent.CaseId, task.TaskId, assignee, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "task.created",
            "task", task.TaskId.ToString(), "success", detail: title, ct: ct);
        if (assignee.HasValue)
            await RecordWorkforceAssignmentAsync(ctx, task.TaskId, parent.CaseId, assignee, null, "Assigned",
                "Subtask created with assignee", requiredSkill?.SkillId);
        return Result<TaskDetails>.Ok(ToDetails(task));
    }

    public async Task<Result<IReadOnlyList<TaskDetails>>> ListSubtasksAsync(
        MembershipContext ctx, Guid taskId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<IReadOnlyList<TaskDetails>>.Fail(Errors.Forbidden());
        if (await LoadTaskAsync(ctx, taskId, ct) is null)
            return Result<IReadOnlyList<TaskDetails>>.Fail(Errors.NotFound("task", taskId.ToString()));
        var items = await tasks.ListByParentAsync(ctx.OrgId, taskId, ct);
        return Result<IReadOnlyList<TaskDetails>>.Ok(items.Select(ToDetails).ToList());
    }

    public async Task<Result<TaskDetails>> StartTaskAsync(
        MembershipContext ctx, Guid taskId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result<TaskDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TaskDetails>.Fail(writable.Error);
        var task = await LoadTaskAsync(ctx, taskId, ct);
        if (task is null) return Result<TaskDetails>.Fail(Errors.NotFound("task", taskId.ToString()));
        if (task.Status != ProductionTaskStatus.Open)
            return Result<TaskDetails>.Fail(Errors.Conflict($"Only open tasks can start (current: {task.Status})."));
        if (task.AssignedMembershipId is null)
            return Result<TaskDetails>.Fail(Errors.Conflict("Assign the task before starting it."));
        if (task.AssignedMembershipId != ctx.MembershipId && !ctx.Has("tasks.assign"))
            return Result<TaskDetails>.Fail(Errors.Forbidden("Only the assignee or a dispatcher may start this task."));
        if (task.RequiredSkillId.HasValue)
        {
            var required = await skills.GetAsync(task.RequiredSkillId.Value, ct);
            if (required is null || required.OrgId != ctx.OrgId)
                return Result<TaskDetails>.Fail(Errors.NotFound("skill", task.RequiredSkillId.Value.ToString()));
            var holds = await MemberHoldsSkillAsync(ctx, task.AssignedMembershipId.Value, required, ct);
            if (holds.IsFailure) return Result<TaskDetails>.Fail(holds.Error);
        }
        var startGate = await CheckWorkforceAssignmentAsync(ctx, task.AssignedMembershipId.Value, task.TaskId,
            task.RequiredSkillId, null, null, null, null, ct);
        if (startGate.IsFailure) return Result<TaskDetails>.Fail(startGate.Error);
        var startBlocker = await FirstIncompleteDependencyAsync(ctx, task.TaskId, ct);
        if (startBlocker is not null)
            return Result<TaskDetails>.Fail(Errors.Conflict(
                $"Waiting on '{startBlocker.Title}' (current: {startBlocker.Status}) — complete it or remove the dependency."));

        task.Status = ProductionTaskStatus.InProgress;
        task.StartedAtUtc = clock.UtcNow;
        return await SaveTaskAsync(ctx, task, "case.task-started", task.Title, ct);
    }

    public async Task<Result<TaskDetails>> SetRequiredSkillAsync(
        MembershipContext ctx, Guid taskId, Guid? skillId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result<TaskDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TaskDetails>.Fail(writable.Error);
        var task = await LoadTaskAsync(ctx, taskId, ct);
        if (task is null) return Result<TaskDetails>.Fail(Errors.NotFound("task", taskId.ToString()));
        if (IsTerminal(task.Status))
            return Result<TaskDetails>.Fail(Errors.Conflict($"Terminal tasks cannot change requirements (current: {task.Status})."));

        Domain.Identity.Skill? requiredSkill = null;
        if (skillId.HasValue)
        {
            var resolved = await ResolveRequiredSkillAsync(ctx, skillId.Value, ct);
            if (resolved.IsFailure) return Result<TaskDetails>.Fail(resolved.Error);
            requiredSkill = resolved.Value;
        }
        if (task.AssignedMembershipId.HasValue)
        {
            var holds = await MemberHoldsSkillAsync(ctx, task.AssignedMembershipId.Value, requiredSkill, ct);
            if (holds.IsFailure) return Result<TaskDetails>.Fail(holds.Error);
            var gate = await CheckWorkforceAssignmentAsync(ctx, task.AssignedMembershipId.Value, task.TaskId,
                requiredSkill?.SkillId, null, null, null, null, ct);
            if (gate.IsFailure) return Result<TaskDetails>.Fail(gate.Error);
        }

        task.RequiredSkillId = requiredSkill?.SkillId;
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "case.task-requirement-set",
            "case", task.CaseId.ToString(), "success",
            detail: requiredSkill is null ? "cleared" : requiredSkill.Name, ct: ct);
        return Result<TaskDetails>.Ok(ToDetails(task));
    }

    private async Task<Result<Domain.Identity.Skill>> ResolveRequiredSkillAsync(
        MembershipContext ctx, Guid skillId, CancellationToken ct)
    {
        var skill = await skills.GetAsync(skillId, ct);
        if (skill is null || skill.OrgId != ctx.OrgId)
            return Result<Domain.Identity.Skill>.Fail(Errors.NotFound("skill", skillId.ToString()));
        return Result<Domain.Identity.Skill>.Ok(skill);
    }

    private async Task<Result> MemberHoldsSkillAsync(
        MembershipContext ctx, Guid membershipId, Domain.Identity.Skill? required, CancellationToken ct)
    {
        if (required is null) return Result.Ok();
        var grants = await skills.ListMemberSkillsAsync(ctx.OrgId, membershipId, ct);
        return grants.Any(g => g.SkillId == required.SkillId)
            ? Result.Ok()
            : Result.Fail(Errors.Validation(
                $"Assignment requires the '{required.Name}' skill, which this member does not hold."));
    }

    public async Task<Result<TaskDetails>> BlockTaskAsync(
        MembershipContext ctx, Guid taskId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result<TaskDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TaskDetails>.Fail(writable.Error);
        var task = await LoadTaskAsync(ctx, taskId, ct);
        if (task is null) return Result<TaskDetails>.Fail(Errors.NotFound("task", taskId.ToString()));
        if (task.Status is not (ProductionTaskStatus.Open or ProductionTaskStatus.InProgress))
            return Result<TaskDetails>.Fail(Errors.Conflict($"Only open or running tasks can block (current: {task.Status})."));
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length < 1 || reason.Length > 2000)
            return Result<TaskDetails>.Fail(Errors.Validation("A block reason is required (1-2000 characters)."));

        task.Status = ProductionTaskStatus.Blocked;
        task.StatusNote = reason;
        return await SaveTaskAsync(ctx, task, "case.task-blocked", reason, ct);
    }

    public async Task<Result<TaskDetails>> UnblockTaskAsync(
        MembershipContext ctx, Guid taskId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result<TaskDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TaskDetails>.Fail(writable.Error);
        var task = await LoadTaskAsync(ctx, taskId, ct);
        if (task is null) return Result<TaskDetails>.Fail(Errors.NotFound("task", taskId.ToString()));
        if (task.Status != ProductionTaskStatus.Blocked)
            return Result<TaskDetails>.Fail(Errors.Conflict($"Only blocked tasks can resume (current: {task.Status})."));

        task.Status = ProductionTaskStatus.InProgress;
        if (task.StartedAtUtc is null) task.StartedAtUtc = clock.UtcNow;
        return await SaveTaskAsync(ctx, task, "case.task-resumed", task.Title, ct);
    }

    public async Task<Result<TaskDetails>> CompleteTaskAsync(
        MembershipContext ctx, Guid taskId, string note, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result<TaskDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TaskDetails>.Fail(writable.Error);
        var task = await LoadTaskAsync(ctx, taskId, ct);
        if (task is null) return Result<TaskDetails>.Fail(Errors.NotFound("task", taskId.ToString()));
        if (task.Status == ProductionTaskStatus.Blocked)
            return Result<TaskDetails>.Fail(Errors.Conflict(
                "This task is blocked — resume it before completing."));
        if (task.Status is not (ProductionTaskStatus.Open or ProductionTaskStatus.InProgress))
            return Result<TaskDetails>.Fail(Errors.Conflict($"Only active tasks can complete (current: {task.Status})."));
        // Completion must honour the same ownership/skill gate as StartTaskAsync:
        // otherwise a member without the required skill could finish skilled work
        // through the complete path and unlock quality release.
        if (task.AssignedMembershipId is not null
            && task.AssignedMembershipId != ctx.MembershipId
            && !ctx.Has("tasks.assign"))
            return Result<TaskDetails>.Fail(Errors.Forbidden("Only the assignee or a dispatcher may complete this task."));
        if (task.RequiredSkillId.HasValue)
        {
            var required = await skills.GetAsync(task.RequiredSkillId.Value, ct);
            if (required is null || required.OrgId != ctx.OrgId)
                return Result<TaskDetails>.Fail(Errors.NotFound("skill", task.RequiredSkillId.Value.ToString()));
            var actor = task.AssignedMembershipId ?? ctx.MembershipId;
            var holds = await MemberHoldsSkillAsync(ctx, actor, required, ct);
            if (holds.IsFailure) return Result<TaskDetails>.Fail(holds.Error);
        }
        note = (note ?? string.Empty).Trim();
        if (note.Length < 1 || note.Length > 2000)
            return Result<TaskDetails>.Fail(Errors.Validation("A completion note is required (1-2000 characters)."));
        // G13 completion guardrail: open checklist items block completion (server-enforced).
        var open = await checklist.CountOpenAsync(ctx.OrgId, taskId, ct);
        if (open > 0)
            return Result<TaskDetails>.Fail(Errors.Conflict(
                $"{open} checklist item(s) still open — complete them before finishing the task."));
        // REQ-TSK-01: incomplete dependencies block completion (server-enforced).
        var completeBlocker = await FirstIncompleteDependencyAsync(ctx, task.TaskId, ct);
        if (completeBlocker is not null)
            return Result<TaskDetails>.Fail(Errors.Conflict(
                $"Waiting on '{completeBlocker.Title}' (current: {completeBlocker.Status}) — complete it or remove the dependency."));
        // Single-level subtask guardrail: finish the breakdown first.
        var openSubtasks = (await tasks.ListByParentAsync(ctx.OrgId, task.TaskId, ct))
            .Count(s => s.Status is not (ProductionTaskStatus.Completed or ProductionTaskStatus.Cancelled));
        if (openSubtasks > 0)
            return Result<TaskDetails>.Fail(Errors.Conflict(
                $"{openSubtasks} subtask(s) still open — complete or cancel them before finishing this task."));

        task.Status = ProductionTaskStatus.Completed;
        task.StatusNote = note;
        task.CompletedAtUtc = clock.UtcNow;
        return await SaveTaskAsync(ctx, task, "case.task-completed", note, ct);
    }

    public async Task<Result<TaskDetails>> CancelTaskAsync(
        MembershipContext ctx, Guid taskId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.cancel")) return Result<TaskDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TaskDetails>.Fail(writable.Error);
        var task = await LoadTaskAsync(ctx, taskId, ct);
        if (task is null) return Result<TaskDetails>.Fail(Errors.NotFound("task", taskId.ToString()));
        if (task.Status is not (ProductionTaskStatus.Open or ProductionTaskStatus.Blocked))
            return Result<TaskDetails>.Fail(Errors.Conflict($"Only open or blocked tasks can cancel (current: {task.Status})."));

        task.Status = ProductionTaskStatus.Cancelled;
        return await SaveTaskAsync(ctx, task, "case.task-cancelled", task.Title, ct);
    }

    public async Task<Result<TaskDetails>> ReassignTaskAsync(
        MembershipContext ctx, Guid taskId, Guid membershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.assign")) return Result<TaskDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TaskDetails>.Fail(writable.Error);
        var task = await LoadTaskAsync(ctx, taskId, ct);
        if (task is null) return Result<TaskDetails>.Fail(Errors.NotFound("task", taskId.ToString()));
        if (IsTerminal(task.Status))
            return Result<TaskDetails>.Fail(Errors.Conflict($"Terminal tasks cannot be reassigned (current: {task.Status})."));
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId || member.Status != Domain.Identity.MembershipStatus.Active)
            return Result<TaskDetails>.Fail(Errors.Validation("Assignment requires an active member of this organization."));
        if (task.RequiredSkillId.HasValue)
        {
            var required = await skills.GetAsync(task.RequiredSkillId.Value, ct);
            if (required is null || required.OrgId != ctx.OrgId)
                return Result<TaskDetails>.Fail(Errors.NotFound("skill", task.RequiredSkillId.Value.ToString()));
            var holds = await MemberHoldsSkillAsync(ctx, member.MembershipId, required, ct);
            if (holds.IsFailure) return Result<TaskDetails>.Fail(holds.Error);
        }
        var previousAssignee = task.AssignedMembershipId;
        var reassignGate = await CheckWorkforceAssignmentAsync(ctx, member.MembershipId, task.TaskId,
            task.RequiredSkillId, null, null, null, null, ct);
        if (reassignGate.IsFailure) return Result<TaskDetails>.Fail(reassignGate.Error);

        task.AssignedMembershipId = member.MembershipId;
        await NotifyAssigneeAsync(ctx, task.CaseId, task.TaskId, member.MembershipId, ct);
        var reassignOutcome = await SaveTaskAsync(ctx, task, "case.task-reassigned", membershipId.ToString(), ct);
        if (reassignOutcome.IsSuccess)
            await RecordWorkforceAssignmentAsync(ctx, task.TaskId, task.CaseId, member.MembershipId,
                previousAssignee, "Reassigned", "Task reassigned via production workflow", task.RequiredSkillId);
        return reassignOutcome;
    }

    // M38: safe bulk operations. Every record reuses the single-task transition
    // (same permission, ownership, skill, dependency and note/reason guards);
    // partial failures are reported per record — never silently ignored.
    // Bounded to 50 ids per call so one request cannot stampede the queue.
    public async Task<Result<BulkTaskResult>> BulkReassignAsync(
        MembershipContext ctx, IReadOnlyList<Guid> taskIds, Guid membershipId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.assign")) return Result<BulkTaskResult>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<BulkTaskResult>.Fail(writable.Error);
        var ids = NormalizeBulkIds(taskIds);
        if (ids.IsFailure) return Result<BulkTaskResult>.Fail(ids.Error);
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId || member.Status != Domain.Identity.MembershipStatus.Active)
            return Result<BulkTaskResult>.Fail(Errors.Validation(
                "Assignment requires an active member of this organization."));
        var succeeded = new List<BulkTaskItem>();
        var failed = new List<BulkTaskFailure>();
        foreach (var id in ids.Value!)
        {
            var outcome = await ReassignTaskAsync(ctx, id, membershipId, ct);
            if (outcome.IsSuccess) succeeded.Add(new BulkTaskItem(id, outcome.Value!.Status));
            else failed.Add(new BulkTaskFailure(id, outcome.Error!.Code, outcome.Error!.Message ?? outcome.Error.Code));
        }
        return Result<BulkTaskResult>.Ok(new BulkTaskResult(succeeded, failed));
    }

    public async Task<Result<BulkTaskResult>> BulkTransitionAsync(
        MembershipContext ctx, IReadOnlyList<Guid> taskIds, string action, string? note,
        CancellationToken ct = default)
    {
        var op = (action ?? string.Empty).Trim().ToLowerInvariant();
        if (op is not ("start" or "block" or "unblock" or "complete" or "cancel"))
            return Result<BulkTaskResult>.Fail(Errors.Validation(
                "Unknown bulk action. Use start, block, unblock, complete or cancel."));
        // Fail fast when the actor lacks the action permission entirely, exactly
        // like the single-task endpoints (per-record checks still apply below).
        var required = op == "cancel" ? "tasks.cancel" : "tasks.update";
        if (!ctx.Has(required)) return Result<BulkTaskResult>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<BulkTaskResult>.Fail(writable.Error);
        var ids = NormalizeBulkIds(taskIds);
        if (ids.IsFailure) return Result<BulkTaskResult>.Fail(ids.Error);
        var succeeded = new List<BulkTaskItem>();
        var failed = new List<BulkTaskFailure>();
        foreach (var id in ids.Value!)
        {
            Result<TaskDetails> outcome = op switch
            {
                "start" => await StartTaskAsync(ctx, id, ct),
                "block" => await BlockTaskAsync(ctx, id, note ?? string.Empty, ct),
                "unblock" => await UnblockTaskAsync(ctx, id, ct),
                "complete" => await CompleteTaskAsync(ctx, id, note ?? string.Empty, ct),
                _ => await CancelTaskAsync(ctx, id, ct),
            };
            if (outcome.IsSuccess) succeeded.Add(new BulkTaskItem(id, outcome.Value!.Status));
            else failed.Add(new BulkTaskFailure(id, outcome.Error!.Code, outcome.Error!.Message ?? outcome.Error.Code));
        }
        return Result<BulkTaskResult>.Ok(new BulkTaskResult(succeeded, failed));
    }

    private static Result<IReadOnlyList<Guid>> NormalizeBulkIds(IReadOnlyList<Guid>? taskIds)
    {
        if (taskIds is null || taskIds.Count == 0)
            return Result<IReadOnlyList<Guid>>.Fail(Errors.Validation("Select at least one task."));
        var distinct = taskIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinct.Count == 0)
            return Result<IReadOnlyList<Guid>>.Fail(Errors.Validation("Select at least one task."));
        if (distinct.Count > 50)
            return Result<IReadOnlyList<Guid>>.Fail(Errors.Validation("Bulk actions are limited to 50 tasks per call."));
        return Result<IReadOnlyList<Guid>>.Ok(distinct);
    }

    public async Task<Result<QualitySummary>> QualitySummaryAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<QualitySummary>.Fail(Errors.Forbidden());
        // Bounded recent window (200): rates describe recent work, not all history.
        var recent = await inspections.ListRecentAsync(ctx.OrgId, 200, ct);
        var passed = recent.Count(i => i.Verdict == InspectionVerdict.Pass);
        var failed = recent.Count(i => i.Verdict == InspectionVerdict.Fail);
        var inspected = recent.Count;
        var rework = await tasks.SearchAsync(ctx.OrgId, null, null, false, null, "Rework", overdueOnly: false, today: default, page: 1, pageSize: 1, ct: ct);
        var defects = recent
            .Where(i => i.Verdict == InspectionVerdict.Fail)
            .GroupBy(i => string.IsNullOrWhiteSpace(i.Reason) ? "unspecified" : i.Reason.Trim())
            .Select(g => new QualityDefect(g.Key, g.Count()))
            .OrderByDescending(d => d.Count)
            .Take(5)
            .ToList();
        var failures = new List<QualityFailure>();
        foreach (var f in recent.Where(i => i.Verdict == InspectionVerdict.Fail).Take(8))
        {
            var kase = await cases.GetAsync(f.CaseId, ct);
            if (kase is null || kase.OrgId != ctx.OrgId) continue;
            failures.Add(new QualityFailure(f.InspectionId, f.CaseId, kase.CaseNumber, f.Reason, f.CreatedAtUtc));
        }
        return Result<QualitySummary>.Ok(new QualitySummary(
            inspected, passed, failed,
            inspected == 0 ? 0 : (double)failed / inspected,
            rework.Total, defects, failures));
    }

    /// <summary>Phase 41: accepted cases with zero recorded inspections. The
    /// accepted set is bounded (200, due-sorted) like the summary's window;
    /// pagination applies after the inspected set is excluded.</summary>
    public async Task<Result<(IReadOnlyList<PendingInspectionCase> Items, int Total)>> PendingInspectionsAsync(
        MembershipContext ctx, int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<(IReadOnlyList<PendingInspectionCase> Items, int Total)>.Fail(Errors.Forbidden());
        page = page <= 0 ? 1 : page;
        pageSize = pageSize is < 1 or > 200 ? 50 : pageSize;
        var accepted = await cases.SearchAsync(ctx.OrgId, null, "Accepted", null, null,
            false, "due", 1, 200, ct: ct);
        var inspected = new HashSet<Guid>(await inspections.ListInspectedCaseIdsAsync(ctx.OrgId, ct));
        var pending = accepted.Items
            .Where(k => !inspected.Contains(k.CaseId))
            .Select(k => new PendingInspectionCase(k.CaseId, k.CaseNumber, k.PatientRef,
                k.Priority.ToString(), k.DueDate))
            .ToList();
        return Result<(IReadOnlyList<PendingInspectionCase> Items, int Total)>.Ok((
            pending.Skip((page - 1) * pageSize).Take(pageSize).ToList(), pending.Count));
    }

    public async Task<Result<IReadOnlyList<InspectionDetails>>> ListInspectionsAsync(        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<IReadOnlyList<InspectionDetails>>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<InspectionDetails>>.Fail(Errors.NotFound("case", caseId.ToString()));
        var rows = await inspections.ListForCaseAsync(ctx.OrgId, caseId, ct);
        return Result<IReadOnlyList<InspectionDetails>>.Ok(rows.Select(ToInspectionDetails).ToList());
    }

    public async Task<Result<InspectionDetails>> RecordInspectionAsync(
        MembershipContext ctx, Guid caseId, Guid? taskId, string verdict, string? reason,
        Guid? templateId = null, int? templateRevisionNumber = null,
        CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<InspectionDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InspectionDetails>.Fail(writable.Error);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<InspectionDetails>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (kase.Status != CaseStatus.Accepted)
            return Result<InspectionDetails>.Fail(Errors.Conflict(
                $"Inspections require an accepted case (current: {kase.Status})."));
        if (!Enum.TryParse<InspectionVerdict>(verdict, ignoreCase: true, out var parsed))
            return Result<InspectionDetails>.Fail(Errors.Validation("Verdict must be Pass or Fail."));
        reason = BlankToNull(reason);
        if (parsed == InspectionVerdict.Fail && reason is null)
            return Result<InspectionDetails>.Fail(Errors.Validation("A fail verdict requires a reason."));
        if (reason is not null && reason.Length > 1000)
            return Result<InspectionDetails>.Fail(Errors.Validation("The reason is limited to 1000 characters."));

        ProductionTask? task = null;
        if (taskId.HasValue)
        {
            task = await tasks.GetAsync(taskId.Value, ct);
            if (task is null || task.OrgId != ctx.OrgId || task.CaseId != caseId)
                return Result<InspectionDetails>.Fail(Errors.NotFound("task", taskId.Value.ToString()));
        }

        QualityTemplate? template = null;
        QualityTemplateRevision? templateRevision = null;
        if (templateId.HasValue || templateRevisionNumber.HasValue)
        {
            if (!templateId.HasValue || !templateRevisionNumber.HasValue)
                return Result<InspectionDetails>.Fail(Errors.Validation(
                    "Template and template revision travel together (record both or neither)."));
            template = await qualityTemplates.GetAsync(templateId.Value, ct);
            if (template is null || template.OrgId != ctx.OrgId)
                return Result<InspectionDetails>.Fail(Errors.NotFound("template", templateId.Value.ToString()));
            if (template.Status != QualityTemplateStatus.Released)
                return Result<InspectionDetails>.Fail(Errors.Conflict(
                    $"Only a released template can stamp inspections (current: {template.Status})."));
            var revs = await qualityTemplateRevisions.ListForTemplateAsync(ctx.OrgId, templateId.Value, ct);
            templateRevision = revs.FirstOrDefault(r => r.RevisionNumber == templateRevisionNumber.Value);
            if (templateRevision is null)
                return Result<InspectionDetails>.Fail(Errors.NotFound("template-revision", templateRevisionNumber.Value.ToString()));
            if (template.CurrentRevisionId != templateRevision.RevisionId)
                return Result<InspectionDetails>.Fail(Errors.Conflict(
                    "Inspections stamp the template's current revision; superseded revisions stay on their original inspections."));
        }

        var inspection = new QualityInspection
        {
            InspectionId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            TaskId = task?.TaskId,
            Verdict = parsed,
            Reason = reason,
            TemplateId = template?.TemplateId,
            TemplateRevisionNumber = templateRevision?.RevisionNumber,
            InspectorMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await inspections.AddAsync(inspection, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = caseId,
            Action = parsed == InspectionVerdict.Pass ? "case.qc-passed" : "case.qc-failed",
            ActorMembershipId = ctx.MembershipId, Detail = reason, CreatedAtUtc = clock.UtcNow
        }, ct);
        if (parsed == InspectionVerdict.Fail)
            await NotifyQcFailAsync(ctx, kase, task, inspection.InspectionId, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            parsed == InspectionVerdict.Pass ? "qc.passed" : "qc.failed",
            "case", caseId.ToString(), "success", detail: reason, ct: ct);
        return Result<InspectionDetails>.Ok(ToInspectionDetails(inspection));
    }

    /// <summary>
    /// Creates the rework task for a failed inspection. Idempotent per inspection: repeating the
    /// call returns the already-created task instead of duplicating work.
    /// </summary>
    public async Task<Result<TaskDetails>> CreateReworkAsync(
        MembershipContext ctx, Guid caseId, Guid inspectionId, TaskInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.create")) return Result<TaskDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TaskDetails>.Fail(writable.Error);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<TaskDetails>.Fail(Errors.NotFound("case", caseId.ToString()));
        var inspection = await inspections.GetAsync(inspectionId, ct);
        if (inspection is null || inspection.OrgId != ctx.OrgId || inspection.CaseId != caseId)
            return Result<TaskDetails>.Fail(Errors.NotFound("inspection", inspectionId.ToString()));
        if (inspection.Verdict != InspectionVerdict.Fail)
            return Result<TaskDetails>.Fail(Errors.Conflict("Rework requires a failed inspection."));

        var existing = (await tasks.SearchAsync(ctx.OrgId, caseId, null, false, null, "Rework", overdueOnly: false, today: default, page: 1, pageSize: 200, ct: ct))
            .Items.FirstOrDefault(t => t.SourceInspectionId == inspectionId);
        if (existing is not null) return Result<TaskDetails>.Ok(ToDetails(existing));

        var title = (input.Title ?? string.Empty).Trim();
        if (title.Length < 1 || title.Length > 200)
            return Result<TaskDetails>.Fail(Errors.Validation("Task title is required (1-200 characters)."));
        var priority = ProductionTaskPriority.Normal;
        if (input.Priority is not null)
        {
            if (!Enum.TryParse<ProductionTaskPriority>(input.Priority, ignoreCase: true, out var parsed))
                return Result<TaskDetails>.Fail(Errors.Validation("Unknown task priority (Low, Normal, High, Urgent)."));
            priority = parsed;
        }

        Guid? assignee = null;
        Guid assigneeUser = Guid.Empty;
        if (input.AssignedMembershipId.HasValue)
        {
            var member = await memberships.GetAsync(input.AssignedMembershipId.Value, ct);
            if (member is null || member.OrgId != ctx.OrgId || member.Status != Domain.Identity.MembershipStatus.Active)
                return Result<TaskDetails>.Fail(Errors.Validation("Assignment requires an active member of this organization."));
            assignee = member.MembershipId;
            assigneeUser = member.UserId;
        }

        Domain.Identity.Skill? requiredSkill = null;
        if (input.RequiredSkillId.HasValue)
        {
            var resolved = await ResolveRequiredSkillAsync(ctx, input.RequiredSkillId.Value, ct);
            if (resolved.IsFailure) return Result<TaskDetails>.Fail(resolved.Error);
            requiredSkill = resolved.Value;
        }
        if (assignee.HasValue)
        {
            var holds = await MemberHoldsSkillAsync(ctx, assignee.Value, requiredSkill, ct);
            if (holds.IsFailure) return Result<TaskDetails>.Fail(holds.Error);
        }

        var task = new ProductionTask
        {
            TaskId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Kind = ProductionTaskKind.Rework,
            SourceInspectionId = inspectionId,
            Title = title,
            Notes = BlankToNull(input.Notes),
            Status = ProductionTaskStatus.Open,
            Priority = priority,
            AssignedMembershipId = assignee,
            RequiredSkillId = requiredSkill?.SkillId,
            DueDate = input.DueDate,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await tasks.AddAsync(task, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = caseId, Action = "case.rework-created",
            ActorMembershipId = ctx.MembershipId, Detail = title, CreatedAtUtc = clock.UtcNow
        }, ct);
        // B68: rework assignee inbox (creation path only — the idempotent early-return
        // above notifies nothing). A rework row implies its assignment: no separate
        // task-assigned row for the same action.
        if (assigneeUser != Guid.Empty && assigneeUser != ctx.UserId)
            _ = await notifications.CreateAsync(ctx.OrgId, assigneeUser, NotificationEvents.ReworkCreated,
                "quality", "task", task.TaskId, caseId, ctx.MembershipId, ct,
                dedupeKey: $"{NotificationEvents.ReworkCreated}:task:{task.TaskId:N}:{assigneeUser:N}");
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "task.rework-created",
            "case", caseId.ToString(), "success", detail: title, ct: ct);
        return Result<TaskDetails>.Ok(ToDetails(task));
    }

    /// <summary>Module 07: create an idempotent rework task for a failed advanced quality-plan
    /// inspection. The source inspection reference is validated by the quality service; this
    /// method owns task creation/rules exactly like legacy rework.</summary>
    public async Task<Result<TaskDetails>> CreateQualityReworkTaskAsync(
        MembershipContext ctx, Guid caseId, Guid sourceInspectionId, TaskInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.create")) return Result<TaskDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TaskDetails>.Fail(writable.Error);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<TaskDetails>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (kase.Status != CaseStatus.Accepted)
            return Result<TaskDetails>.Fail(Errors.Conflict("Rework requires an accepted case in production."));
        if (sourceInspectionId == Guid.Empty)
            return Result<TaskDetails>.Fail(Errors.Validation("A source inspection reference is required."));
        var existing = (await tasks.SearchAsync(ctx.OrgId, caseId, null, false, null, "Rework", overdueOnly: false,
                today: default, page: 1, pageSize: 200, ct: ct))
            .Items.FirstOrDefault(t => t.SourceInspectionId == sourceInspectionId);
        if (existing is not null) return Result<TaskDetails>.Ok(ToDetails(existing));
        var title = (input.Title ?? string.Empty).Trim();
        if (title.Length < 1 || title.Length > 200)
            return Result<TaskDetails>.Fail(Errors.Validation("Task title is required (1-200 characters)."));
        var priority = ProductionTaskPriority.Normal;
        if (input.Priority is not null)
        {
            if (!Enum.TryParse<ProductionTaskPriority>(input.Priority, ignoreCase: true, out var parsed))
                return Result<TaskDetails>.Fail(Errors.Validation("Unknown task priority (Low, Normal, High, Urgent)."));
            priority = parsed;
        }
        Guid? assignee = null;
        Guid assigneeUser = Guid.Empty;
        if (input.AssignedMembershipId.HasValue)
        {
            var member = await memberships.GetAsync(input.AssignedMembershipId.Value, ct);
            if (member is null || member.OrgId != ctx.OrgId || member.Status != Domain.Identity.MembershipStatus.Active)
                return Result<TaskDetails>.Fail(Errors.Validation("Assignment requires an active member of this organization."));
            assignee = member.MembershipId;
            assigneeUser = member.UserId;
        }
        Domain.Identity.Skill? requiredSkill = null;
        if (input.RequiredSkillId.HasValue)
        {
            var resolved = await ResolveRequiredSkillAsync(ctx, input.RequiredSkillId.Value, ct);
            if (resolved.IsFailure) return Result<TaskDetails>.Fail(resolved.Error);
            requiredSkill = resolved.Value;
        }
        if (assignee.HasValue)
        {
            var holds = await MemberHoldsSkillAsync(ctx, assignee.Value, requiredSkill, ct);
            if (holds.IsFailure) return Result<TaskDetails>.Fail(holds.Error);
        }
        var task = new ProductionTask
        {
            TaskId = Guid.NewGuid(), OrgId = ctx.OrgId, CaseId = caseId,
            Kind = ProductionTaskKind.Rework, SourceInspectionId = sourceInspectionId,
            Title = title, Notes = BlankToNull(input.Notes), Status = ProductionTaskStatus.Open,
            Priority = priority, AssignedMembershipId = assignee,
            RequiredSkillId = requiredSkill?.SkillId, DueDate = input.DueDate,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await tasks.AddAsync(task, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = caseId, Action = "case.rework-created",
            ActorMembershipId = ctx.MembershipId, Detail = title, CreatedAtUtc = clock.UtcNow
        }, ct);
        if (assigneeUser != Guid.Empty && assigneeUser != ctx.UserId)
            _ = await notifications.CreateAsync(ctx.OrgId, assigneeUser, NotificationEvents.ReworkCreated,
                "quality", "task", task.TaskId, caseId, ctx.MembershipId, ct,
                dedupeKey: $"{NotificationEvents.ReworkCreated}:task:{task.TaskId:N}:{assigneeUser:N}");
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "task.rework-created",
            "case", caseId.ToString(), "success", detail: title, ct: ct);
        return Result<TaskDetails>.Ok(ToDetails(task));
    }

    private async Task<ProductionTask?> LoadTaskAsync(
        MembershipContext ctx, Guid taskId, CancellationToken ct)
    {
        var task = await tasks.GetAsync(taskId, ct);
        if (task is null || task.OrgId != ctx.OrgId) return null;
        var kase = await cases.GetAsync(task.CaseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId) return null;
        if (!Enterprise.BranchScope.CanAccess(ctx, kase.BranchId)) return null;
        return task;
    }

    // G13: task checklists. Reads need tasks.read; mutations need tasks.update
    // and a non-terminal task. Done-toggles are progress (audited only via the
    // completing transition); structural add/remove are audited per item.

    public async Task<Result<IReadOnlyList<ChecklistItemDetails>>> ListChecklistAsync(
        MembershipContext ctx, Guid taskId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<IReadOnlyList<ChecklistItemDetails>>.Fail(Errors.Forbidden());
        if (await LoadTaskAsync(ctx, taskId, ct) is null)
            return Result<IReadOnlyList<ChecklistItemDetails>>.Fail(Errors.NotFound("task", taskId.ToString()));
        var items = await checklist.ListByTaskAsync(ctx.OrgId, taskId, ct);
        return Result<IReadOnlyList<ChecklistItemDetails>>.Ok(items.Select(ToChecklistDetails).ToList());
    }

    public async Task<Result<ChecklistItemDetails>> AddChecklistItemAsync(
        MembershipContext ctx, Guid taskId, string text, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result<ChecklistItemDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ChecklistItemDetails>.Fail(writable.Error);
        var task = await LoadTaskAsync(ctx, taskId, ct);
        if (task is null) return Result<ChecklistItemDetails>.Fail(Errors.NotFound("task", taskId.ToString()));
        if (IsTerminal(task.Status))
            return Result<ChecklistItemDetails>.Fail(Errors.Conflict("Checklists cannot change on a finished task."));
        text = (text ?? string.Empty).Trim();
        if (text.Length < 1 || text.Length > 200)
            return Result<ChecklistItemDetails>.Fail(Errors.Validation("Checklist text is required (1-200 characters)."));

        var existing = await checklist.ListByTaskAsync(ctx.OrgId, taskId, ct);
        var item = new TaskChecklistItem
        {
            ItemId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            TaskId = taskId,
            Text = text,
            IsDone = false,
            Position = existing.Count == 0 ? 0 : existing.Max(i => i.Position) + 1,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
        };
        await checklist.AddAsync(item, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "task.checklist-added",
            "task", taskId.ToString(), "success", detail: text, ct: ct);
        return Result<ChecklistItemDetails>.Ok(ToChecklistDetails(item));
    }

    public async Task<Result<ChecklistItemDetails>> SetChecklistItemDoneAsync(
        MembershipContext ctx, Guid taskId, Guid itemId, bool done, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result<ChecklistItemDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ChecklistItemDetails>.Fail(writable.Error);
        var resolved = await ResolveItemAsync(ctx, taskId, itemId, ct);
        if (resolved.IsFailure) return Result<ChecklistItemDetails>.Fail(resolved.Error);
        var (task, item) = resolved.Value!;
        if (IsTerminal(task.Status))
            return Result<ChecklistItemDetails>.Fail(Errors.Conflict("Checklists cannot change on a finished task."));
        item.IsDone = done;
        item.DoneAtUtc = done ? clock.UtcNow : null;
        await checklist.UpdateAsync(item, ct);
        await uow.SaveChangesAsync(ct);
        return Result<ChecklistItemDetails>.Ok(ToChecklistDetails(item));
    }

    public async Task<Result> RemoveChecklistItemAsync(
        MembershipContext ctx, Guid taskId, Guid itemId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result.Fail(writable.Error);
        var resolved = await ResolveItemAsync(ctx, taskId, itemId, ct);
        if (resolved.IsFailure) return Result.Fail(resolved.Error);
        var (task, item) = resolved.Value!;
        if (IsTerminal(task.Status))
            return Result.Fail(Errors.Conflict("Checklists cannot change on a finished task."));
        await checklist.RemoveAsync(item, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "task.checklist-removed",
            "task", taskId.ToString(), "success", detail: item.Text, ct: ct);
        return Result.Ok();
    }

    // Task discussion: flat append-only thread. Reads need tasks.read;
    // posting needs tasks.update on a non-terminal task.
    public async Task<Result<IReadOnlyList<TaskCommentDetails>>> ListCommentsAsync(
        MembershipContext ctx, Guid taskId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<IReadOnlyList<TaskCommentDetails>>.Fail(Errors.Forbidden());
        if (await LoadTaskAsync(ctx, taskId, ct) is null)
            return Result<IReadOnlyList<TaskCommentDetails>>.Fail(Errors.NotFound("task", taskId.ToString()));
        var items = await comments.ListByTaskAsync(ctx.OrgId, taskId, ct);
        return Result<IReadOnlyList<TaskCommentDetails>>.Ok(items
            .OrderBy(c => c.CreatedAtUtc)
            .Select(c => new TaskCommentDetails(
                c.CommentId, c.TaskId, c.AuthorMembershipId, c.Body, c.AttachmentAssetId, c.CreatedAtUtc))
            .ToList());
    }

    public async Task<Result<TaskCommentDetails>> PostCommentAsync(
        MembershipContext ctx, Guid taskId, string body, Guid? attachmentAssetId = null,
        CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result<TaskCommentDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TaskCommentDetails>.Fail(writable.Error);
        var task = await LoadTaskAsync(ctx, taskId, ct);
        if (task is null) return Result<TaskCommentDetails>.Fail(Errors.NotFound("task", taskId.ToString()));
        if (IsTerminal(task.Status))
            return Result<TaskCommentDetails>.Fail(Errors.Conflict("Comments cannot be added to a finished task."));
        body = (body ?? string.Empty).Trim();
        if (body.Length < 1 || body.Length > 2000)
            return Result<TaskCommentDetails>.Fail(Errors.Validation("Comment must be 1-2000 characters."));
        if (attachmentAssetId.HasValue)
        {
            var asset = await assets.GetAsync(attachmentAssetId.Value, ct);
            if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
                return Result<TaskCommentDetails>.Fail(Errors.NotFound("asset", attachmentAssetId.Value.ToString()));
            if (!await caseAssets.ExistsAsync(ctx.OrgId, task.CaseId, asset.AssetId, ct))
                return Result<TaskCommentDetails>.Fail(Errors.Validation("Attachments must be files linked to the task's case."));
        }
        var comment = new TaskComment
        {
            CommentId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            TaskId = task.TaskId,
            AuthorMembershipId = ctx.MembershipId,
            Body = body,
            AttachmentAssetId = attachmentAssetId,
            CreatedAtUtc = clock.UtcNow
        };
        await comments.AddAsync(comment, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "task.comment-added",
            "task", taskId.ToString(), "success", ct: ct);
        return Result<TaskCommentDetails>.Ok(new TaskCommentDetails(
            comment.CommentId, comment.TaskId, comment.AuthorMembershipId, comment.Body,
            comment.AttachmentAssetId, comment.CreatedAtUtc));
    }

    // REQ-TSK-01: task dependencies. Reads need tasks.read; mutations need
    // tasks.update and a non-terminal task. Links are same-case only; cycles
    // are rejected; start/complete require every dependency Completed.

    public async Task<Result<IReadOnlyList<TaskDependencyDetails>>> ListDependenciesAsync(
        MembershipContext ctx, Guid taskId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<IReadOnlyList<TaskDependencyDetails>>.Fail(Errors.Forbidden());
        if (await LoadTaskAsync(ctx, taskId, ct) is null)
            return Result<IReadOnlyList<TaskDependencyDetails>>.Fail(Errors.NotFound("task", taskId.ToString()));
        var edges = await dependencies.ListByTaskAsync(ctx.OrgId, taskId, ct);
        var details = new List<TaskDependencyDetails>();
        foreach (var edge in edges)
        {
            var dep = await tasks.GetAsync(edge.DependsOnTaskId, ct);
            if (dep is null || dep.OrgId != ctx.OrgId) continue;
            details.Add(new TaskDependencyDetails(
                edge.TaskId, edge.DependsOnTaskId, dep.Title, dep.Status.ToString(), edge.CreatedAtUtc));
        }
        return Result<IReadOnlyList<TaskDependencyDetails>>.Ok(details);
    }

    public async Task<Result<TaskDependencyDetails>> AddDependencyAsync(
        MembershipContext ctx, Guid taskId, Guid dependsOnTaskId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result<TaskDependencyDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TaskDependencyDetails>.Fail(writable.Error);
        var task = await LoadTaskAsync(ctx, taskId, ct);
        if (task is null) return Result<TaskDependencyDetails>.Fail(Errors.NotFound("task", taskId.ToString()));
        if (IsTerminal(task.Status))
            return Result<TaskDependencyDetails>.Fail(Errors.Conflict("Dependencies cannot change on a finished task."));
        if (dependsOnTaskId == taskId)
            return Result<TaskDependencyDetails>.Fail(Errors.Validation("A task cannot depend on itself."));
        var prerequisite = await LoadTaskAsync(ctx, dependsOnTaskId, ct);
        if (prerequisite is null)
            return Result<TaskDependencyDetails>.Fail(Errors.NotFound("task", dependsOnTaskId.ToString()));
        if (prerequisite.CaseId != task.CaseId)
            return Result<TaskDependencyDetails>.Fail(Errors.Validation("Dependencies must stay within the same case."));
        if (await dependencies.ExistsAsync(ctx.OrgId, taskId, dependsOnTaskId, ct))
            return Result<TaskDependencyDetails>.Fail(Errors.Conflict("This dependency already exists."));
        if (await CreatesCycleAsync(ctx, task.CaseId, taskId, dependsOnTaskId, ct))
            return Result<TaskDependencyDetails>.Fail(Errors.Conflict(
                "This link would create a dependency cycle."));

        var edge = new TaskDependency
        {
            TaskId = taskId,
            DependsOnTaskId = dependsOnTaskId,
            OrgId = ctx.OrgId,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await dependencies.AddAsync(edge, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<TaskDependencyDetails>.Fail(Errors.Conflict("This dependency already exists."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "task.dependency-added",
            "task", taskId.ToString(), "success", detail: prerequisite.Title, ct: ct);
        return Result<TaskDependencyDetails>.Ok(new TaskDependencyDetails(
            taskId, dependsOnTaskId, prerequisite.Title, prerequisite.Status.ToString(), edge.CreatedAtUtc));
    }

    public async Task<Result> RemoveDependencyAsync(
        MembershipContext ctx, Guid taskId, Guid dependsOnTaskId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result.Fail(writable.Error);
        var task = await LoadTaskAsync(ctx, taskId, ct);
        if (task is null) return Result.Fail(Errors.NotFound("task", taskId.ToString()));
        if (IsTerminal(task.Status))
            return Result.Fail(Errors.Conflict("Dependencies cannot change on a finished task."));
        var edge = (await dependencies.ListByTaskAsync(ctx.OrgId, taskId, ct))
            .FirstOrDefault(d => d.DependsOnTaskId == dependsOnTaskId);
        if (edge is null) return Result.Fail(Errors.NotFound("dependency", dependsOnTaskId.ToString()));
        await dependencies.RemoveByKeyAsync(ctx.OrgId, taskId, dependsOnTaskId, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "task.dependency-removed",
            "task", taskId.ToString(), "success", detail: dependsOnTaskId.ToString(), ct: ct);
        return Result.Ok();
    }

    private async Task<bool> CreatesCycleAsync(
        MembershipContext ctx, Guid caseId, Guid taskId, Guid dependsOnTaskId, CancellationToken ct)
    {
        // New edge taskId -> dependsOnTaskId cycles iff dependsOnTaskId reaches taskId.
        var edges = await dependencies.ListByCaseAsync(ctx.OrgId, caseId, ct);
        var visited = new HashSet<Guid>();
        var stack = new Stack<Guid>();
        stack.Push(dependsOnTaskId);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (current == taskId) return true;
            if (!visited.Add(current)) continue;
            foreach (var edge in edges.Where(e => e.TaskId == current))
                stack.Push(edge.DependsOnTaskId);
        }
        return false;
    }

    private async Task<ProductionTask?> FirstIncompleteDependencyAsync(
        MembershipContext ctx, Guid taskId, CancellationToken ct)
    {
        foreach (var edge in await dependencies.ListByTaskAsync(ctx.OrgId, taskId, ct))
        {
            var dep = await tasks.GetAsync(edge.DependsOnTaskId, ct);
            if (dep is null || dep.OrgId != ctx.OrgId) continue;
            if (dep.Status != ProductionTaskStatus.Completed)
                return dep;
        }
        return null;
    }

    private async Task<Result<(ProductionTask Task, TaskChecklistItem Item)>> ResolveItemAsync(
        MembershipContext ctx, Guid taskId, Guid itemId, CancellationToken ct)
    {
        var task = await LoadTaskAsync(ctx, taskId, ct);
        if (task is null) return Result<(ProductionTask, TaskChecklistItem)>.Fail(
            Errors.NotFound("task", taskId.ToString()));
        var item = await checklist.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId || item.TaskId != taskId)
            return Result<(ProductionTask, TaskChecklistItem)>.Fail(
                Errors.NotFound("checklist-item", itemId.ToString()));
        return Result<(ProductionTask, TaskChecklistItem)>.Ok((task, item));
    }

    private static ChecklistItemDetails ToChecklistDetails(TaskChecklistItem i) => new(
        i.ItemId, i.TaskId, i.Text, i.IsDone, i.Position, i.DoneAtUtc);

    /// <summary>B68 QC-fail inbox. Recipient: inspected task's assignee, else the case
    /// assignee (the person who must act). No legitimate recipient → no notification.</summary>
    private async Task NotifyQcFailAsync(
        MembershipContext ctx, Case kase, ProductionTask? task, Guid inspectionId, CancellationToken ct)
    {
        Guid? recipientMembershipId = task?.AssignedMembershipId ?? kase.AssignedMembershipId;
        if (!recipientMembershipId.HasValue) return;
        var member = await memberships.GetAsync(recipientMembershipId.Value, ct);
        if (member is null || member.OrgId != ctx.OrgId
            || member.Status != Domain.Identity.MembershipStatus.Active) return;
        if (member.UserId == Guid.Empty || member.UserId == ctx.UserId) return;
        _ = await notifications.CreateAsync(ctx.OrgId, member.UserId, NotificationEvents.QcFailed,
            "quality", "inspection", inspectionId, kase.CaseId, ctx.MembershipId, ct,
            dedupeKey: $"{NotificationEvents.QcFailed}:inspection:{inspectionId:N}:{member.UserId:N}");
    }

    /// <summary>B68 assignee inbox for task assignment. Same-UoW idempotent creation;
    /// inactive/foreign members, empty ids, and self-assignment are skipped.</summary>
    private async Task NotifyAssigneeAsync(
        MembershipContext ctx, Guid caseId, Guid taskId, Guid? assigneeMembershipId, CancellationToken ct)
    {
        if (!assigneeMembershipId.HasValue) return;
        var member = await memberships.GetAsync(assigneeMembershipId.Value, ct);
        if (member is null || member.OrgId != ctx.OrgId
            || member.Status != Domain.Identity.MembershipStatus.Active) return;
        if (member.UserId == Guid.Empty || member.UserId == ctx.UserId) return;
        _ = await notifications.CreateAsync(ctx.OrgId, member.UserId, NotificationEvents.TaskAssigned,
            "production", "task", taskId, caseId, ctx.MembershipId, ct,
            dedupeKey: $"{NotificationEvents.TaskAssigned}:task:{taskId:N}:{member.UserId:N}");
    }

    private async Task<Result<TaskDetails>> SaveTaskAsync(
        MembershipContext ctx, ProductionTask task, string action, string? detail, CancellationToken ct)
    {
        await tasks.UpdateAsync(task, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = task.CaseId, Action = action,
            ActorMembershipId = ctx.MembershipId, Detail = detail, CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TaskDetails>.Fail(Errors.Conflict("Task changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), action,
            "task", task.TaskId.ToString(), "success", ct: ct);
        return Result<TaskDetails>.Ok(ToDetails(task));
    }

    private static string? BlankToNull(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static TaskDetails ToDetails(ProductionTask t) => new(
        t.TaskId, t.CaseId, t.Kind.ToString(), t.SourceInspectionId?.ToString(), t.Title, t.Notes,
        t.Status.ToString(), t.AssignedMembershipId, t.RequiredSkillId, t.DueDate, t.StatusNote,
        t.CreatedByMembershipId, t.CreatedAtUtc, t.StartedAtUtc, t.CompletedAtUtc,
        t.Priority.ToString(), t.ParentTaskId, RowVersionCodec.ToToken(t.RowVersion));

    private static InspectionDetails ToInspectionDetails(QualityInspection i) => new(
        i.InspectionId, i.CaseId, i.TaskId, i.Verdict.ToString(), i.Reason,
        i.InspectorMembershipId, i.CreatedAtUtc, i.TemplateId, i.TemplateRevisionNumber,
        i.ReviewStatus.ToString(), i.ReviewedByMembershipId, i.ReviewedAtUtc, i.ReviewNote);
}
