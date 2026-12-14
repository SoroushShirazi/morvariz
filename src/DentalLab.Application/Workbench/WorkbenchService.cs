// B68 (Batch69): personal workbench aggregation. Read-only composition over EXISTING
// service searches — every permission check, tenant pin, and validation is inherited,
// never re-implemented. Recipient is always the server-side ctx (me/unassigned/owner
// pins). Bounded multi-source merges (cases, rework, reviews) carry documented caps;
// single-status buckets use native paging and exact totals.

using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Notifications;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Workbench;

public static class WorkbenchBuckets
{
    public const string TaskOpen = "task-open";
    public const string TaskProgress = "task-progress";
    public const string TaskBlocked = "task-blocked";
    public const string TicketOpen = "ticket-open";
    public const string TicketProgress = "ticket-progress";
    public const string TicketWaiting = "ticket-waiting";
    public const string CasesMine = "cases-mine";
    public const string ReviewsMine = "reviews-mine";
    public const string ReworkMine = "rework-mine";
    public const string TaskUnassigned = "task-unassigned";
    public const string TicketUnassigned = "ticket-unassigned";
    // Batch83: team-visible queues backed by bounded org queries.
    public const string HandoffIncoming = "handoff-incoming";
    public const string ReworkTeam = "rework-team";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        TaskOpen, TaskProgress, TaskBlocked, TicketOpen, TicketProgress, TicketWaiting,
        CasesMine, ReviewsMine, ReworkMine, TaskUnassigned, TicketUnassigned,
        HandoffIncoming, ReworkTeam
    };
}

/// <summary>Presentation classification only — never persisted, never a domain state.</summary>
public static class WorkbenchReasons
{
    public const string Assigned = "assigned";
    public const string ActionRequired = "action-required";
    public const string InProgress = "in-progress";
    public const string Blocked = "blocked";
    public const string Waiting = "waiting";
    public const string ReviewOpen = "review-open";
}

public sealed record WorkItem(
    string Kind, Guid Id, string Title, string Status,
    Guid? CaseId, string? CaseNumber, DateTimeOffset CreatedAtUtc, DateOnly? DueDate,
    string Reason);

public sealed record WorkbenchItemPage(IReadOnlyList<WorkItem> Items, int Total);

public sealed record WorkbenchOverview(
    int? TasksOpen, int? TasksInProgress, int? TasksBlocked,
    int? TicketsOpen, int? TicketsInProgress, int? TicketsWaiting,
    int? CasesMine, int? ReviewsMine, int? ReworkMine, int? NotificationsUnread,
    int? TasksUnassigned, int? TicketsUnassigned,
    int? HandoffsIncoming = null, int? ReworkTeam = null);

public sealed class WorkbenchService(
    CaseService cases,
    ProductionService tasks,
    SupportDeskService desk,
    NotificationService notifications,
    IDesignRevisionRequestStore reviews,
    IDesignHandoffStore handoffs)
{
    private const int MergeCap = 100;
    private const int ReviewCap = 200;

    public async Task<Result<WorkbenchOverview>> GetOverviewAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var canTasks = ctx.Has("tasks.read");
        var canTickets = ctx.Has("support.manage");
        var canCases = ctx.Has("cases.read");
        var canNotif = ctx.Has("notifications.read");

        async Task<int?> CountTasksAsync(string status)
        {
            if (!canTasks) return null;
            var r = await tasks.SearchTasksAsync(ctx, null, "me", status, "Standard", false, null, null, 1, 1, ct);
            return r.IsSuccess ? r.Value.Total : (int?)null;
        }

        async Task<int?> CountTicketsAsync(string status)
        {
            if (!canTickets) return null;
            var r = await desk.SearchAsync(ctx, null, null, "me", status, null, null, false, 1, 1, ct);
            return r.IsSuccess ? r.Value.Total : (int?)null;
        }

        int? casesMine = null;
        if (canCases)
        {
            var accepted = await cases.SearchAsync(ctx, null, "Accepted", null, null, true, "created", 1, 1, "me", null, ct);
            var submitted = await cases.SearchAsync(ctx, null, "Submitted", null, null, true, "created", 1, 1, "me", null, ct);
            if (accepted.IsSuccess && submitted.IsSuccess) casesMine = accepted.Value.Total + submitted.Value.Total;
        }

        int? reviewsMine = null;
        if (canCases)
            reviewsMine = (await reviews.ListOpenForCaseAssigneeAsync(ctx.OrgId, ctx.MembershipId, ReviewCap, ct)).Count;

        int? reworkMine = null;
        if (canTasks)
        {
            var open = await tasks.SearchTasksAsync(ctx, null, "me", "Open", "Rework", false, null, null, 1, 1, ct);
            var prog = await tasks.SearchTasksAsync(ctx, null, "me", "InProgress", "Rework", false, null, null, 1, 1, ct);
            var blocked = await tasks.SearchTasksAsync(ctx, null, "me", "Blocked", "Rework", false, null, null, 1, 1, ct);
            if (open.IsSuccess && prog.IsSuccess && blocked.IsSuccess)
                reworkMine = open.Value.Total + prog.Value.Total + blocked.Value.Total;
        }

        int? unread = null;
        if (canNotif)
        {
            var r = await notifications.CountUnreadAsync(ctx, ct);
            if (r.IsSuccess) unread = r.Value;
        }

        int? tasksUnassigned = null;
        if (ctx.Has("tasks.assign"))
        {
            var r = await tasks.SearchTasksAsync(ctx, null, "unassigned", "Open", null, false, null, null, 1, 1, ct);
            if (r.IsSuccess) tasksUnassigned = r.Value.Total;
        }

        int? ticketsUnassigned = null;
        if (ctx.Has("support.assign"))
        {
            var r = await desk.SearchAsync(ctx, null, null, "unassigned", "Open", null, null, false, 1, 1, ct);
            if (r.IsSuccess) ticketsUnassigned = r.Value.Total;
        }

        // Batch83: team queues (bounded; null when the caller may not see them).
        int? handoffsIncoming = null;
        if (ctx.Has("tasks.read"))
            handoffsIncoming = (await handoffs.ListIncomingAsync(ctx.OrgId, 1, ct)).Count;
        int? reworkTeam = null;
        if (ctx.Has("tasks.read"))
        {
            var r = await tasks.SearchTasksAsync(ctx, null, null, "Open", "Rework", false, null, null, 1, 1, ct);
            if (r.IsSuccess) reworkTeam = r.Value.Total;
        }

        return Result<WorkbenchOverview>.Ok(new WorkbenchOverview(
            await CountTasksAsync("Open"), await CountTasksAsync("InProgress"), await CountTasksAsync("Blocked"),
            await CountTicketsAsync("Open"), await CountTicketsAsync("InProgress"), await CountTicketsAsync("WaitingOnClinic"),
            casesMine, reviewsMine, reworkMine, unread, tasksUnassigned, ticketsUnassigned,
            handoffsIncoming, reworkTeam));
    }

    public async Task<Result<WorkbenchItemPage>> GetItemsAsync(
        MembershipContext ctx, string bucket, int page, int pageSize, CancellationToken ct = default)
    {
        if (!WorkbenchBuckets.All.Contains(bucket))
            return Result<WorkbenchItemPage>.Fail(Errors.Validation("Unknown workbench section."));
        if (page <= 0) page = 1;
        if (pageSize is < 1 or > 200) pageSize = 50;

        return bucket switch
        {
            WorkbenchBuckets.TaskOpen => await TaskBucketAsync(ctx, "Open", WorkbenchReasons.ActionRequired, page, pageSize, "Standard", ct),
            WorkbenchBuckets.TaskProgress => await TaskBucketAsync(ctx, "InProgress", WorkbenchReasons.InProgress, page, pageSize, "Standard", ct),
            WorkbenchBuckets.TaskBlocked => await TaskBucketAsync(ctx, "Blocked", WorkbenchReasons.Blocked, page, pageSize, "Standard", ct),
            WorkbenchBuckets.ReworkMine => await ReworkBucketAsync(ctx, page, pageSize, ct),
            WorkbenchBuckets.TicketOpen => await TicketBucketAsync(ctx, "Open", WorkbenchReasons.ActionRequired, page, pageSize, ct),
            WorkbenchBuckets.TicketProgress => await TicketBucketAsync(ctx, "InProgress", WorkbenchReasons.InProgress, page, pageSize, ct),
            WorkbenchBuckets.TicketWaiting => await TicketBucketAsync(ctx, "WaitingOnClinic", WorkbenchReasons.Waiting, page, pageSize, ct),
            WorkbenchBuckets.CasesMine => await CasesBucketAsync(ctx, page, pageSize, ct),
            WorkbenchBuckets.ReviewsMine => await ReviewsBucketAsync(ctx, page, pageSize, ct),
            WorkbenchBuckets.TaskUnassigned => await UnassignedTaskBucketAsync(ctx, page, pageSize, ct),
            WorkbenchBuckets.TicketUnassigned => await UnassignedTicketBucketAsync(ctx, page, pageSize, ct),
            WorkbenchBuckets.HandoffIncoming => await HandoffIncomingBucketAsync(ctx, page, pageSize, ct),
            WorkbenchBuckets.ReworkTeam => await ReworkTeamBucketAsync(ctx, page, pageSize, ct),
            _ => Result<WorkbenchItemPage>.Fail(Errors.Validation("Unknown workbench section.")),
        };
    }

    private async Task<Result<WorkbenchItemPage>> TaskBucketAsync(
        MembershipContext ctx, string status, string reason, int page, int pageSize,
        string? kind, CancellationToken ct)
    {
        if (!ctx.Has("tasks.read")) return Result<WorkbenchItemPage>.Fail(Errors.Forbidden());
        var r = await tasks.SearchTasksAsync(ctx, null, "me", status, kind, false, null, "created", page, pageSize, ct);
        if (r.IsFailure) return Result<WorkbenchItemPage>.Fail(r.Error);
        return Result<WorkbenchItemPage>.Ok(new WorkbenchItemPage(
            r.Value.Items.Select(t => new WorkItem(
                t.Kind == ProductionTaskKind.Rework ? "rework" : "task", t.TaskId, t.Title, t.Status.ToString(),
                t.CaseId, null, t.CreatedAtUtc, t.DueDate, reason)).ToList(),
            r.Value.Total));
    }

    private async Task<Result<WorkbenchItemPage>> ReworkBucketAsync(
        MembershipContext ctx, int page, int pageSize, CancellationToken ct)
    {
        if (!ctx.Has("tasks.read")) return Result<WorkbenchItemPage>.Fail(Errors.Forbidden());
        // Bounded merge (documented cap): rework across its three active states, newest first.
        var merged = new List<WorkItem>();
        foreach (var status in new[] { "Open", "InProgress", "Blocked" })
        {
            var r = await tasks.SearchTasksAsync(ctx, null, "me", status, "Rework", false, null, "created", 1, MergeCap, ct);
            if (r.IsFailure) return Result<WorkbenchItemPage>.Fail(r.Error);
            merged.AddRange(r.Value.Items.Select(t => new WorkItem(
                "rework", t.TaskId, t.Title, t.Status.ToString(), t.CaseId, null,
                t.CreatedAtUtc, t.DueDate,
                status == "Open" ? WorkbenchReasons.ActionRequired
                : status == "Blocked" ? WorkbenchReasons.Blocked : WorkbenchReasons.InProgress)));
        }
        var ordered = merged.OrderByDescending(i => i.CreatedAtUtc).ToList();
        return Result<WorkbenchItemPage>.Ok(new WorkbenchItemPage(
            ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList(), ordered.Count));
    }

    private async Task<Result<WorkbenchItemPage>> TicketBucketAsync(
        MembershipContext ctx, string status, string reason, int page, int pageSize, CancellationToken ct)
    {
        if (!ctx.Has("support.manage")) return Result<WorkbenchItemPage>.Fail(Errors.Forbidden());
        var r = await desk.SearchAsync(ctx, null, null, "me", status, null, null, false, page, pageSize, ct);
        if (r.IsFailure) return Result<WorkbenchItemPage>.Fail(r.Error);
        return Result<WorkbenchItemPage>.Ok(new WorkbenchItemPage(
            r.Value.Items.Select(t => new WorkItem(
                "ticket", t.TicketId, t.Title, t.Status.ToString(), t.CaseId, null,
                t.CreatedAtUtc, t.DueDate, reason)).ToList(),
            r.Value.Total));
    }

    private async Task<Result<WorkbenchItemPage>> CasesBucketAsync(
        MembershipContext ctx, int page, int pageSize, CancellationToken ct)
    {
        if (!ctx.Has("cases.read")) return Result<WorkbenchItemPage>.Fail(Errors.Forbidden());
        // Bounded merge (documented cap): assigned cases in actionable states, newest first.
        var merged = new List<WorkItem>();
        foreach (var status in new[] { "Accepted", "Submitted" })
        {
            var r = await cases.SearchAsync(ctx, null, status, null, null, true, "created", 1, MergeCap, "me", null, ct);
            if (r.IsFailure) return Result<WorkbenchItemPage>.Fail(r.Error);
            merged.AddRange(r.Value.Items.Select(c => new WorkItem(
                "case", c.CaseId, $"Case {c.CaseNumber}", c.Status, c.CaseId, c.CaseNumber,
                c.CreatedAtUtc, c.DueDate, WorkbenchReasons.Assigned)));
        }
        var ordered = merged.OrderByDescending(i => i.CreatedAtUtc).ToList();
        return Result<WorkbenchItemPage>.Ok(new WorkbenchItemPage(
            ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList(), ordered.Count));
    }

    private async Task<Result<WorkbenchItemPage>> ReviewsBucketAsync(
        MembershipContext ctx, int page, int pageSize, CancellationToken ct)
    {
        if (!ctx.Has("cases.read")) return Result<WorkbenchItemPage>.Fail(Errors.Forbidden());
        var rows = await reviews.ListOpenForCaseAssigneeAsync(ctx.OrgId, ctx.MembershipId, ReviewCap, ct);
        var items = rows
            .OrderByDescending(r => r.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(r => new WorkItem(
                "review", r.RequestId,
                string.IsNullOrWhiteSpace(r.Body) ? "Review request" : r.Body.Length > 120 ? r.Body[..120] + "…" : r.Body,
                r.Status, r.CaseId, null, r.CreatedAtUtc, null, WorkbenchReasons.ReviewOpen))
            .ToList();
        return Result<WorkbenchItemPage>.Ok(new WorkbenchItemPage(items, rows.Count));
    }

    private async Task<Result<WorkbenchItemPage>> UnassignedTaskBucketAsync(
        MembershipContext ctx, int page, int pageSize, CancellationToken ct)
    {
        if (!ctx.Has("tasks.assign")) return Result<WorkbenchItemPage>.Fail(Errors.Forbidden());
        var r = await tasks.SearchTasksAsync(ctx, null, "unassigned", "Open", null, false, null, "created", page, pageSize, ct);
        if (r.IsFailure) return Result<WorkbenchItemPage>.Fail(r.Error);
        return Result<WorkbenchItemPage>.Ok(new WorkbenchItemPage(
            r.Value.Items.Select(t => new WorkItem(
                t.Kind == ProductionTaskKind.Rework ? "rework" : "task", t.TaskId, t.Title, t.Status.ToString(),
                t.CaseId, null, t.CreatedAtUtc, t.DueDate, WorkbenchReasons.Assigned)).ToList(),
            r.Value.Total));
    }

    private async Task<Result<WorkbenchItemPage>> UnassignedTicketBucketAsync(
        MembershipContext ctx, int page, int pageSize, CancellationToken ct)
    {
        if (!ctx.Has("support.assign")) return Result<WorkbenchItemPage>.Fail(Errors.Forbidden());
        var r = await desk.SearchAsync(ctx, null, null, "unassigned", "Open", null, null, false, page, pageSize, ct);
        if (r.IsFailure) return Result<WorkbenchItemPage>.Fail(r.Error);
        return Result<WorkbenchItemPage>.Ok(new WorkbenchItemPage(
            r.Value.Items.Select(t => new WorkItem(
                "ticket", t.TicketId, t.Title, t.Status.ToString(), t.CaseId, null,
                t.CreatedAtUtc, t.DueDate, WorkbenchReasons.Assigned)).ToList(),
            r.Value.Total));
    }

    // Batch83: team-visible incoming handoffs (Active, no receiving task).
    // Bounded newest-first page; case navigation resolves the record.
    private async Task<Result<WorkbenchItemPage>> HandoffIncomingBucketAsync(
        MembershipContext ctx, int page, int pageSize, CancellationToken ct)
    {
        if (!ctx.Has("tasks.read")) return Result<WorkbenchItemPage>.Fail(Errors.Forbidden());
        const int cap = 100;
        var rows = await handoffs.ListIncomingAsync(ctx.OrgId, cap, ct);
        var items = rows.Select(h => new WorkItem(
            "handoff", h.HandoffId, $"Handoff v{h.AssetVersion}", h.Status.ToString(),
            h.CaseId, null, h.CreatedAtUtc, null, WorkbenchReasons.ActionRequired)).ToList();
        return Result<WorkbenchItemPage>.Ok(new WorkbenchItemPage(
            items.Skip((page - 1) * pageSize).Take(pageSize).ToList(), items.Count));
    }

    // Batch83: team-visible rework across all assignees (Open only —
    // InProgress/Blocked rework stays personal via rework-mine).
    private async Task<Result<WorkbenchItemPage>> ReworkTeamBucketAsync(
        MembershipContext ctx, int page, int pageSize, CancellationToken ct)
    {
        if (!ctx.Has("tasks.read")) return Result<WorkbenchItemPage>.Fail(Errors.Forbidden());
        var r = await tasks.SearchTasksAsync(ctx, null, null, "Open", "Rework", false, null, "created", page, pageSize, ct);
        if (r.IsFailure) return Result<WorkbenchItemPage>.Fail(r.Error);
        return Result<WorkbenchItemPage>.Ok(new WorkbenchItemPage(
            r.Value.Items.Select(t => new WorkItem(
                "rework", t.TaskId, t.Title, t.Status.ToString(), t.CaseId, null,
                t.CreatedAtUtc, t.DueDate, WorkbenchReasons.ActionRequired)).ToList(),
            r.Value.Total));
    }
}
