// Phase 29: read-only Control Tower queries over the authoritative source
// tables. No projection is maintained and no production record is written.
// Every count is a direct aggregate; drill-down rows are produced by the same
// filter definitions as the headline metric.

using DentalLab.Application.ProductionControl;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Quality;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.ProductionControl;

public sealed class EfProductionControlQueries(OperationsDbContext db) : IProductionControlQueries
{
    private static readonly ProductionTaskStatus[] OpenStatuses =
        [ProductionTaskStatus.Open, ProductionTaskStatus.InProgress, ProductionTaskStatus.Blocked];

    public async Task<ProductionControlOverview> GetOverviewAsync(
        ControlScope scope, CancellationToken ct = default)
    {
        var today = scope.BusinessDate;
        var dueSoonDate = today.AddDays(scope.DueSoonDays);
        var tasks = Tasks(scope);
        var openTasks = tasks.Where(t => OpenStatuses.Contains(t.Status));
        var cases = Cases(scope);

        var taskAgg = await openTasks.GroupBy(_ => 1)
            .Select(g => new
            {
                Open = g.Count(),
                Waiting = g.Count(t => t.Status == ProductionTaskStatus.Open),
                Active = g.Count(t => t.Status == ProductionTaskStatus.InProgress),
                Blocked = g.Count(t => t.Status == ProductionTaskStatus.Blocked),
                Overdue = g.Count(t => t.DueDate != null && t.DueDate < today),
                DueSoon = g.Count(t => t.DueDate != null && t.DueDate >= today && t.DueDate <= dueSoonDate),
                Unassigned = g.Count(t => t.AssignedMembershipId == null),
                Rework = g.Count(t => t.Kind == ProductionTaskKind.Rework),
                Undated = g.Count(t => t.DueDate == null)
            })
            .FirstOrDefaultAsync(ct);

        var caseAgg = await cases.Where(c => c.Status == CaseStatus.Accepted)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Active = g.Count(),
                Overdue = g.Count(c => c.DueDate != null && c.DueDate < today),
                Undated = g.Count(c => c.DueDate == null),
                NoBranch = g.Count(c => c.BranchId == null)
            })
            .FirstOrDefaultAsync(ct);

        var completed = await tasks.CountAsync(t =>
            t.CompletedAtUtc != null
            && t.CompletedAtUtc >= scope.PeriodFromUtc && t.CompletedAtUtc <= scope.PeriodToUtc, ct);

        var flowRaw = await tasks.GroupBy(t => t.Status)
            .Select(g => new
            {
                Status = g.Key,
                Count = g.Count(),
                Oldest = g.Min(t => t.CreatedAtUtc),
                Overdue = g.Count(t => OpenStatuses.Contains(t.Status)
                    && t.DueDate != null && t.DueDate < today),
                Unassigned = g.Count(t => OpenStatuses.Contains(t.Status)
                    && t.AssignedMembershipId == null)
            })
            .ToListAsync(ct);

        var totalTasks = flowRaw.Sum(f => f.Count);
        var flow = Enum.GetValues<ProductionTaskStatus>().Select(status =>
        {
            var row = flowRaw.FirstOrDefault(f => f.Status == status);
            var oldest = row is null ? 0 : (int)Math.Floor(
                Math.Max(0, (scope.PeriodToUtc - row.Oldest).TotalDays));
            return new ControlFlowRow(status.ToString(), row?.Count ?? 0, row?.Overdue ?? 0,
                row?.Unassigned ?? 0, row?.Count > 0 ? oldest : 0, totalTasks, "tasks");
        }).ToList();

        var queueRaw = await openTasks.GroupBy(t => t.AssignedMembershipId)
            .Select(g => new
            {
                MembershipId = g.Key,
                Total = g.Count(),
                Overdue = g.Count(t => t.DueDate != null && t.DueDate < today),
                Blocked = g.Count(t => t.Status == ProductionTaskStatus.Blocked),
                Oldest = g.Min(t => t.CreatedAtUtc)
            })
            .OrderByDescending(x => x.Total)
            .Take(8)
            .ToListAsync(ct);

        var queues = queueRaw.Select(q => new ControlQueueRow(
            q.MembershipId is null ? "unassigned" : "member",
            q.MembershipId, q.Total, q.Overdue, q.Blocked,
            (int)Math.Floor(Math.Max(0, (scope.PeriodToUtc - q.Oldest).TotalDays)))).ToList();

        var perBranchRaw = await tasks
            .Join(cases, t => t.CaseId, c => c.CaseId, (t, c) => new { t, c })
            .GroupBy(x => x.c.BranchId)
            .Select(g => new
            {
                BranchId = g.Key,
                Open = g.Count(x => OpenStatuses.Contains(x.t.Status)),
                Waiting = g.Count(x => x.t.Status == ProductionTaskStatus.Open),
                Active = g.Count(x => x.t.Status == ProductionTaskStatus.InProgress),
                Blocked = g.Count(x => x.t.Status == ProductionTaskStatus.Blocked),
                Overdue = g.Count(x => OpenStatuses.Contains(x.t.Status)
                    && x.t.DueDate != null && x.t.DueDate < today),
                DueSoon = g.Count(x => OpenStatuses.Contains(x.t.Status)
                    && x.t.DueDate != null && x.t.DueDate >= today && x.t.DueDate <= dueSoonDate),
                Completed = g.Count(x => x.t.CompletedAtUtc != null
                    && x.t.CompletedAtUtc >= scope.PeriodFromUtc && x.t.CompletedAtUtc <= scope.PeriodToUtc)
            })
            .ToListAsync(ct);

        var branchNames = await db.Branches.IgnoreQueryFilters()
            .Where(b => b.OrgId == scope.OrgId)
            .Select(b => new { b.BranchId, b.Name })
            .ToListAsync(ct);

        var branches = perBranchRaw
            .OrderByDescending(b => b.Open).ThenByDescending(b => b.Completed)
            .Select(b => new ControlBranchRow(
                b.BranchId,
                b.BranchId is null
                    ? "unassigned"
                    : branchNames.FirstOrDefault(n => n.BranchId == b.BranchId)?.Name ?? "unknown",
                b.Open, b.Waiting, b.Active, b.Blocked, b.Overdue, b.DueSoon, b.Completed, true))
            .ToList();

        var holds = await db.QualityHolds.IgnoreQueryFilters()
            .Where(h => h.OrgId == scope.OrgId && h.Status == QualityHoldStatus.Active)
            .OrderBy(h => h.CreatedAtUtc)
            .Take(50)
            .ToListAsync(ct);

        var taskScopeIds = holds.Where(h => h.ScopeKind == HoldScopeKind.Task)
            .Select(h => h.ScopeId).ToList();
        var holdTaskCaseIds = taskScopeIds.Count == 0
            ? new Dictionary<Guid, Guid>()
            : await db.ProductionTasks.IgnoreQueryFilters()
                .Where(t => t.OrgId == scope.OrgId && taskScopeIds.Contains(t.TaskId))
                .Select(t => new { t.TaskId, t.CaseId })
                .ToDictionaryAsync(x => x.TaskId, x => x.CaseId, ct);
        var directCaseIds = holds.Where(h => h.ScopeKind == HoldScopeKind.Case)
            .Select(h => h.ScopeId).ToList();
        var allHoldCaseIds = directCaseIds
            .Concat(holdTaskCaseIds.Values)
            .Distinct().ToList();
        var holdCases = await cases
            .Where(c => allHoldCaseIds.Contains(c.CaseId))
            .Select(c => new { c.CaseId, c.CaseNumber })
            .ToListAsync(ct);

        var blockers = new List<ControlBlockerRow>();
        foreach (var hold in holds)
        {
            var caseId = hold.ScopeKind switch
            {
                HoldScopeKind.Case => hold.ScopeId,
                HoldScopeKind.Task => holdTaskCaseIds.GetValueOrDefault(hold.ScopeId),
                _ => Guid.Empty
            };
            if (caseId == Guid.Empty) continue; // asset/shipment holds are not case-linked
            var match = holdCases.FirstOrDefault(c => c.CaseId == caseId);
            if (match is null) continue; // outside the caller's branch scope
            blockers.Add(new ControlBlockerRow(
                hold.HoldId, hold.ScopeKind.ToString(), hold.ScopeId, caseId, match.CaseNumber,
                hold.Reason, hold.CreatedAtUtc,
                (int)Math.Floor(Math.Max(0, (scope.PeriodToUtc - hold.CreatedAtUtc).TotalDays))));
        }

        var attention = await AttentionAsync(scope, today, dueSoonDate, 8, ct);
        var recent = await RecentAsync(scope, 8, ct);

        var completedTimes = await tasks
            .Where(t => t.CompletedAtUtc != null
                && t.CompletedAtUtc >= scope.PeriodFromUtc && t.CompletedAtUtc <= scope.PeriodToUtc)
            .Select(t => t.CompletedAtUtc!.Value)
            .ToListAsync(ct);
        var acceptedTimes = await cases
            .Where(c => c.Status == CaseStatus.Accepted && c.DecidedAtUtc != null
                && c.DecidedAtUtc >= scope.PeriodFromUtc && c.DecidedAtUtc <= scope.PeriodToUtc)
            .Select(c => c.DecidedAtUtc!.Value)
            .ToListAsync(ct);
        var lastDay = DateOnly.FromDateTime(scope.PeriodToUtc.UtcDateTime);
        var trend = Enumerable.Range(0, (int)Math.Round((scope.PeriodToUtc - scope.PeriodFromUtc).TotalDays) + 1)
            .Select(offset => lastDay.AddDays(-offset))
            .OrderBy(day => day)
            .Select(day => new ControlTrendPoint(
                day,
                completedTimes.Count(t => DateOnly.FromDateTime(t.UtcDateTime) == day),
                acceptedTimes.Count(t => DateOnly.FromDateTime(t.UtcDateTime) == day)))
            .ToList();

        var metrics = BuildMetrics(scope,
            taskAgg?.Open ?? 0, taskAgg?.Waiting ?? 0, taskAgg?.Active ?? 0, taskAgg?.Blocked ?? 0,
            taskAgg?.Overdue ?? 0, taskAgg?.DueSoon ?? 0, taskAgg?.Unassigned ?? 0,
            taskAgg?.Rework ?? 0, caseAgg?.Active ?? 0, caseAgg?.Overdue ?? 0,
            completed, blockers.Count);
        var dataQuality = new ControlDataQuality(
            caseAgg?.Undated ?? 0,
            caseAgg?.NoBranch ?? 0,
            taskAgg?.Unassigned ?? 0,
            taskAgg?.Undated ?? 0,
            BuildQualityCodes(caseAgg?.Undated ?? 0, caseAgg?.NoBranch ?? 0,
                taskAgg?.Unassigned ?? 0, taskAgg?.Undated ?? 0));

        var org = await db.Organizations.IgnoreQueryFilters()
            .Where(o => o.OrgId == scope.OrgId)
            .Select(o => new { o.TimeZone })
            .FirstOrDefaultAsync(ct);

        return new ProductionControlOverview(
            new ControlScopeView(scope.OrgId, scope.BranchId, scope.BusinessDate),
            scope.DueSoonDays,
            (int)Math.Round((scope.PeriodToUtc - scope.PeriodFromUtc).TotalDays),
            metrics, flow, queues, attention, blockers, branches, recent,
            trend,
            "Daily counts of task completions (CompletedAtUtc) and case acceptances (DecidedAtUtc) inside the selected window. "
            + "Days before those timestamps were captured are not reconstructable; no WIP history exists.",
            dataQuality,
            scope.PeriodToUtc, ProductionControlService.DataSource,
            ProductionControlService.RefreshMode,
            ProductionControlService.DefinitionVersion,
            org?.TimeZone ?? "UTC");
    }

    public async Task<ControlWorkItemPage> ListWorkItemsAsync(
        ControlScope scope, string state, string? search, int page, int pageSize,
        CancellationToken ct = default)
    {
        var today = scope.BusinessDate;
        var dueSoonDate = today.AddDays(scope.DueSoonDays);
        var tasks = Tasks(scope);
        var open = tasks.Where(t => OpenStatuses.Contains(t.Status));

        var filtered = state switch
        {
            "open" => open,
            "waiting" => open.Where(t => t.Status == ProductionTaskStatus.Open),
            "active" => open.Where(t => t.Status == ProductionTaskStatus.InProgress),
            "blocked" => open.Where(t => t.Status == ProductionTaskStatus.Blocked),
            "overdue" => open.Where(t => t.DueDate != null && t.DueDate < today),
            "dueSoon" => open.Where(t => t.DueDate != null && t.DueDate >= today && t.DueDate <= dueSoonDate),
            "unassigned" => open.Where(t => t.AssignedMembershipId == null),
            "rework" => open.Where(t => t.Kind == ProductionTaskKind.Rework),
            _ => tasks.Where(t => t.Status == ProductionTaskStatus.Completed
                && t.CompletedAtUtc != null
                && t.CompletedAtUtc >= scope.PeriodFromUtc && t.CompletedAtUtc <= scope.PeriodToUtc)
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filtered = filtered.Where(t => t.Title.Contains(term)
                || db.Cases.IgnoreQueryFilters().Any(c =>
                    c.CaseId == t.CaseId && c.CaseNumber.Contains(term)));
        }

        var total = await filtered.CountAsync(ct);
        var ordered = state == "completed"
            ? filtered.OrderByDescending(t => t.CompletedAtUtc)
            : filtered.OrderBy(t => t.DueDate == null).ThenBy(t => t.DueDate).ThenBy(t => t.CreatedAtUtc);

        var rows = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Join(Cases(scope), t => t.CaseId, c => c.CaseId, (t, c) => new { t, c })
            .Select(x => new
            {
                x.t.TaskId, x.t.CaseId, x.c.CaseNumber, CaseStatus = x.c.Status,
                Title = x.t.Title, Kind = x.t.Kind, TaskStatus = x.t.Status, x.t.Priority,
                x.t.AssignedMembershipId, x.t.DueDate, x.t.CreatedAtUtc, x.t.StartedAtUtc,
                x.t.StatusNote, x.c.BranchId
            })
            .ToListAsync(ct);

        var items = rows.Select(r => new ControlWorkItem(
            r.TaskId, r.CaseId, r.CaseNumber, r.CaseStatus.ToString(), r.Title,
            r.Kind.ToString(), r.TaskStatus.ToString(), r.Priority.ToString(),
            r.AssignedMembershipId, r.DueDate, r.CreatedAtUtc, r.StartedAtUtc,
            (int)Math.Floor(Math.Max(0, (scope.PeriodToUtc - r.CreatedAtUtc).TotalDays)),
            r.StatusNote, r.BranchId,
            ReasonsFor(r.TaskStatus.ToString(), r.Kind, r.DueDate, r.AssignedMembershipId, today, dueSoonDate)))
            .ToList();

        return new ControlWorkItemPage(items, total, page, pageSize, state,
            scope.DueSoonDays, scope.PeriodToUtc, ProductionControlService.DataSource);
    }

    public async Task<ControlCasePage> ListCasesAsync(
        ControlScope scope, string state, string? search, int page, int pageSize,
        CancellationToken ct = default)
    {
        var today = scope.BusinessDate;
        var cases = Cases(scope).Where(c => c.Status == CaseStatus.Accepted);
        if (state == "overdue")
            cases = cases.Where(c => c.DueDate != null && c.DueDate < today);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            cases = cases.Where(c => c.CaseNumber.Contains(term));
        }

        var total = await cases.CountAsync(ct);
        var rows = await cases
            .OrderBy(c => c.DueDate == null).ThenBy(c => c.DueDate).ThenBy(c => c.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new
            {
                c.CaseId, c.CaseNumber, c.Status, c.Priority, c.DueDate, c.BranchId, c.CreatedAtUtc,
                OpenTaskCount = db.ProductionTasks.IgnoreQueryFilters()
                    .Count(t => t.OrgId == scope.OrgId && t.CaseId == c.CaseId
                        && (t.Status == ProductionTaskStatus.Open
                            || t.Status == ProductionTaskStatus.InProgress
                            || t.Status == ProductionTaskStatus.Blocked)),
                TotalTaskCount = db.ProductionTasks.IgnoreQueryFilters()
                    .Count(t => t.OrgId == scope.OrgId && t.CaseId == c.CaseId)
            })
            .ToListAsync(ct);

        var branchNames = await db.Branches.IgnoreQueryFilters()
            .Where(b => b.OrgId == scope.OrgId)
            .Select(b => new { b.BranchId, b.Name })
            .ToListAsync(ct);

        var items = rows.Select(r => new ControlCaseRow(
            r.CaseId, r.CaseNumber, r.Status.ToString(), r.Priority.ToString(), r.DueDate,
            r.BranchId,
            r.BranchId is null ? null : branchNames.FirstOrDefault(b => b.BranchId == r.BranchId)?.Name,
            r.OpenTaskCount, r.TotalTaskCount,
            (int)Math.Floor(Math.Max(0, (scope.PeriodToUtc - r.CreatedAtUtc).TotalDays))))
            .ToList();

        return new ControlCasePage(items, total, page, pageSize, state,
            scope.PeriodToUtc, ProductionControlService.DataSource);
    }

    private IQueryable<ProductionTask> Tasks(ControlScope scope)
    {
        var tasks = db.ProductionTasks.IgnoreQueryFilters().Where(t => t.OrgId == scope.OrgId);
        var caseIds = Cases(scope).Select(c => c.CaseId);
        return tasks.Where(t => caseIds.Contains(t.CaseId));
    }

    private IQueryable<Case> Cases(ControlScope scope)
    {
        var cases = db.Cases.IgnoreQueryFilters().Where(c => c.OrgId == scope.OrgId);
        return scope.BranchId is { } branch ? cases.Where(c => c.BranchId == branch) : cases;
    }

    private async Task<IReadOnlyList<ControlWorkItem>> AttentionAsync(
        ControlScope scope, DateOnly today, DateOnly dueSoonDate, int take, CancellationToken ct)
    {
        var rows = await Tasks(scope)
            .Where(t => OpenStatuses.Contains(t.Status)
                && (t.Status == ProductionTaskStatus.Blocked
                    || (t.DueDate != null && t.DueDate <= dueSoonDate)))
            .OrderBy(t => t.DueDate == null)
            .ThenBy(t => t.DueDate)
            .ThenBy(t => t.CreatedAtUtc)
            .Take(take)
            .Join(Cases(scope), t => t.CaseId, c => c.CaseId, (t, c) => new { t, c })
            .Select(x => new
            {
                x.t.TaskId, x.t.CaseId, x.c.CaseNumber, CaseStatus = x.c.Status,
                Title = x.t.Title, Kind = x.t.Kind, TaskStatus = x.t.Status, x.t.Priority,
                x.t.AssignedMembershipId, x.t.DueDate, x.t.CreatedAtUtc, x.t.StartedAtUtc,
                x.t.StatusNote, x.c.BranchId
            })
            .ToListAsync(ct);

        return rows.Select(r => new ControlWorkItem(
            r.TaskId, r.CaseId, r.CaseNumber, r.CaseStatus.ToString(), r.Title,
            r.Kind.ToString(), r.TaskStatus.ToString(), r.Priority.ToString(),
            r.AssignedMembershipId, r.DueDate, r.CreatedAtUtc, r.StartedAtUtc,
            (int)Math.Floor(Math.Max(0, (scope.PeriodToUtc - r.CreatedAtUtc).TotalDays)),
            r.StatusNote, r.BranchId,
            ReasonsFor(r.TaskStatus.ToString(), r.Kind, r.DueDate, r.AssignedMembershipId, today, dueSoonDate)))
            .ToList();
    }

    private async Task<IReadOnlyList<ControlRecentRow>> RecentAsync(
        ControlScope scope, int take, CancellationToken ct)
    {
        var since = scope.PeriodToUtc.AddDays(-7);
        var completed = await Tasks(scope)
            .Where(t => t.CompletedAtUtc != null && t.CompletedAtUtc >= since)
            .OrderByDescending(t => t.CompletedAtUtc)
            .Take(take)
            .Join(Cases(scope), t => t.CaseId, c => c.CaseId, (t, c) => new { t, c })
            .Select(x => new ControlRecentRow("task.completed", x.c.CaseId, x.c.CaseNumber,
                x.t.Title, x.t.CompletedAtUtc!.Value))
            .ToListAsync(ct);

        var accepted = await Cases(scope)
            .Where(c => c.Status == CaseStatus.Accepted && c.DecidedAtUtc != null && c.DecidedAtUtc >= since)
            .OrderByDescending(c => c.DecidedAtUtc)
            .Take(take)
            .Select(c => new ControlRecentRow("case.accepted", c.CaseId, c.CaseNumber,
                null, c.DecidedAtUtc!.Value))
            .ToListAsync(ct);

        return completed.Concat(accepted)
            .OrderByDescending(r => r.AtUtc)
            .Take(take)
            .ToList();
    }

    private static List<ControlMetric> BuildMetrics(
        ControlScope scope, int open, int waiting, int active, int blocked,
        int overdue, int dueSoon, int unassigned, int rework,
        int activeCases, int overdueCases, int completed, int blockers)
    {
        var window = $"current as of read; deadline states use business date {scope.BusinessDate:yyyy-MM-dd}";

        return
        [
            new("work.open", "Open work items", open, "tasks",
                "ProductionTask status Open, InProgress or Blocked; branch via Case.BranchId; one row per task",
                window, "available", null, "waiting"),
            new("work.waiting", "Waiting to start", waiting, "tasks",
                "ProductionTask status Open (created but not started)", window, "available", null, "waiting"),
            new("work.active", "In progress", active, "tasks",
                "ProductionTask status InProgress (started, not completed)", window, "available", null, "active"),
            new("work.blocked", "Blocked work items", blocked, "tasks",
                "ProductionTask status Blocked; the block reason is the recorded StatusNote", window,
                "available", "Only recorded task blocks; active quality holds are listed separately", "blocked"),
            new("work.overdue", "Overdue work items", overdue, "tasks",
                "Open task with DueDate strictly before the business date", window, "available",
                "Tasks without a due date are excluded and counted under data quality", "overdue"),
            new("work.due-soon", $"Due within {scope.DueSoonDays} day(s)", dueSoon, "tasks",
                $"Open task with DueDate between today and today+{scope.DueSoonDays}",
                window, "available", "Threshold is selected in the UI and returned with the payload", "dueSoon"),
            new("work.unassigned", "Open without an assignee", unassigned, "tasks",
                "Open task with no AssignedMembershipId", window, "available",
                "Unassigned is not treated as a blocker", "unassigned"),
            new("work.rework-open", "Open rework tasks", rework, "tasks",
                "Open task of kind Rework (grounded in a failed inspection)", window, "available", null, "rework"),
            new("work.completed", $"Completed in {Math.Round((scope.PeriodToUtc - scope.PeriodFromUtc).TotalDays)} day(s)",
                completed, "tasks", "ProductionTask completed within the selected period by CompletedAtUtc",
                $"CompletedAtUtc between {scope.PeriodFromUtc:yyyy-MM-dd} and {scope.PeriodToUtc:yyyy-MM-dd}",
                "available", null, "completed"),
            new("cases.active", "Cases in production", activeCases, "cases",
                "Case status Accepted; counted once per case regardless of task count", window,
                "available", "Draft, Submitted, Rejected and Cancelled are not production", "cases"),
            new("cases.overdue", "Cases past due", overdueCases, "cases",
                "Accepted case with DueDate strictly before the business date", window, "available",
                "Cases without a due date are excluded", "casesOverdue"),
            new("quality.active-holds", "Active quality holds", blockers, "holds",
                "QualityHold status Active whose scope resolves to a case in this branch scope", window,
                "available", "Asset/shipment holds are not case-linked and are excluded", "blockers")
        ];
    }

    private static List<string> BuildQualityCodes(int undatedCases, int noBranch, int unassigned, int undatedTasks)
    {
        var codes = new List<string>();
        if (undatedCases > 0) codes.Add("cases.missing-due-date");
        if (noBranch > 0) codes.Add("cases.missing-branch");
        if (unassigned > 0) codes.Add("tasks.unassigned");
        if (undatedTasks > 0) codes.Add("tasks.missing-due-date");
        return codes;
    }

    private static List<string> ReasonsFor(
        string status, ProductionTaskKind kind, DateOnly? dueDate, Guid? assignee,
        DateOnly today, DateOnly dueSoonDate)
    {
        var reasons = new List<string>();
        if (status == nameof(ProductionTaskStatus.Blocked)) reasons.Add("blocked");
        if (dueDate is not null && dueDate < today) reasons.Add("overdue");
        else if (dueDate is not null && dueDate <= dueSoonDate) reasons.Add("dueSoon");
        if (status == nameof(ProductionTaskStatus.Open) && assignee is null) reasons.Add("unassigned");
        if (kind == ProductionTaskKind.Rework) reasons.Add("rework");
        return reasons;
    }
}


