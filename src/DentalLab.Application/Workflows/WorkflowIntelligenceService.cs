// MP23: deterministic workflow intelligence. The service never mutates a
// case/task/operation; it reads bounded, org-scoped rows and computes only
// metrics with an explicit timestamp basis. Insights are transparent rules over
// those measurements and always carry sample size, evidence and limitations.

using DentalLab.Application.AI;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Workflows.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Quality;
using DentalLab.Domain.Workflows;

namespace DentalLab.Application.Workflows;

public sealed class WorkflowIntelligenceService(
    IWorkflowIntelligenceStore store,
    IWorkflowInsightReviewStore reviews,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private const int MaxPageSize = 100;
    private const int InsightSampleFloor = 5;
    private const int ReworkBaselineFloor = 20;

    private static readonly string[] ProductionEventActions =
    [
        "case.task-created", "case.task-started", "case.task-blocked",
        "case.task-resumed", "case.task-completed", "case.task-cancelled",
        "case.task-reassigned",
    ];

    private static readonly string[] CaseEventActions =
    [
        "case.submitted", "case.accepted", "case.rejected", "case.revised",
        "case.completed", "case.cancelled",
    ];

    public async Task<Result<WorkflowOverview>> GetOverviewAsync(
        MembershipContext ctx, string? workflow, int days, CancellationToken ct = default)
    {
        var allowed = AllowedWorkflows(ctx);
        if (allowed.Count == 0) return Result<WorkflowOverview>.Fail(Errors.Forbidden());
        var selected = allowed.Contains(workflow) ? workflow! : allowed[0];
        days = Math.Clamp(days, 1, 365);
        var now = clock.UtcNow;
        var since = now.AddDays(-days);
        var raw = await store.LoadAsync(ctx.OrgId, since, ScopeOf(ctx), ct);

        var definitions = allowed.Select(key => key == WorkflowKeys.Production
            ? BuildProductionDefinition(raw, now, since)
            : BuildCaseDefinition(raw, now, since)).ToList();
        var definition = definitions.Single(d => d.Key == selected);

        var insights = selected == WorkflowKeys.Production
            ? BuildProductionInsights(ctx, raw, now, since, days)
            : BuildCaseInsights(ctx, raw, now, since, days);
        insights = await AttachReviewsAsync(ctx, insights, ct);

        var overview = selected == WorkflowKeys.Production
            ? BuildProductionOverview(ctx, raw, definitions, definition, insights, now, since, days)
            : BuildCaseOverview(ctx, raw, definitions, definition, insights, now, since, days);
        return Result<WorkflowOverview>.Ok(overview);
    }

    public async Task<Result<WorkflowInstancePage>> ListInstancesAsync(
        MembershipContext ctx, string? workflow, string? status, string? kind,
        string? assignedTo, string? workcell, string? query, int page, int pageSize,
        int days, CancellationToken ct = default)
    {
        var allowed = AllowedWorkflows(ctx);
        if (allowed.Count == 0) return Result<WorkflowInstancePage>.Fail(Errors.Forbidden());
        var selected = allowed.Contains(workflow) ? workflow! : allowed[0];
        days = Math.Clamp(days, 1, 365);
        page = page <= 0 ? 1 : page;
        pageSize = pageSize is < 1 or > MaxPageSize ? 25 : pageSize;
        var now = clock.UtcNow;
        var since = now.AddDays(-days);
        var raw = await store.LoadAsync(ctx.OrgId, since, ScopeOf(ctx), ct);
        var limitations = new List<string>
        {
            "wfLimitReadOnly", "wfLimitNoSla", "wfLimitNoRootCause",
            "wfLimitBoundedHistory",
        };

        if (selected == WorkflowKeys.Case)
        {
            var rows = BuildCaseInstances(ctx, raw, now, status, assignedTo, query);
            return Result<WorkflowInstancePage>.Ok(new WorkflowInstancePage(
                selected, rows.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
                rows.Count, page, pageSize, now, limitations));
        }

        var workcellMap = BuildWorkcellMap(raw);
        var operationsByTask = raw.Operations.GroupBy(o => o.TaskId)
            .ToDictionary(g => g.Key, g => g.ToList());
        var depsByTask = raw.Dependencies.GroupBy(d => d.TaskId)
            .ToDictionary(g => g.Key, g => g.ToList());
        var tasksById = raw.Tasks.ToDictionary(t => t.TaskId);
        var activeHolds = raw.Holds.Where(h => h.Status == QualityHoldStatus.Active).ToList();
        var rows2 = new List<WorkflowInstanceRow>();

        foreach (var task in raw.Tasks)
        {
            if (!string.IsNullOrWhiteSpace(status)
                && !string.Equals(task.Status.ToString(), status, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!string.IsNullOrWhiteSpace(kind)
                && !string.Equals(task.Kind.ToString(), kind, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!string.IsNullOrWhiteSpace(assignedTo)
                && !string.Equals(task.AssignedMembershipId?.ToString(), assignedTo,
                    StringComparison.OrdinalIgnoreCase))
                continue;
            var ops = operationsByTask.GetValueOrDefault(task.TaskId, []);
            var workcellNames = ops.Select(o => o.EquipmentId)
                .Where(id => id.HasValue)
                .Select(id => workcellMap.GetValueOrDefault(id!.Value))
                .Where(w => w is not null)
                .Select(w => w!.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(2).ToList();
            if (!string.IsNullOrWhiteSpace(workcell)
                && !workcellNames.Any(n => n.Contains(workcell, StringComparison.OrdinalIgnoreCase)))
                continue;
            var caseNumber = raw.CaseNumbers.GetValueOrDefault(task.CaseId);
            if (!string.IsNullOrWhiteSpace(query)
                && !task.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                && !(caseNumber?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false))
                continue;

            var deps = depsByTask.GetValueOrDefault(task.TaskId, []);
            var blocking = deps.Count(d =>
                tasksById.TryGetValue(d.DependsOnTaskId, out var dep)
                && dep.Status != ProductionTaskStatus.Completed);
            var holds = activeHolds.Where(h =>
                (h.ScopeKind == HoldScopeKind.Case && h.ScopeId == task.CaseId)
                || (h.ScopeKind == HoldScopeKind.Task && h.ScopeId == task.TaskId)).ToList();
            var blocker = task.Status == ProductionTaskStatus.Blocked
                ? task.StatusNote
                : holds.Count > 0 ? holds[0].Reason
                : blocking > 0 ? FirstBlockingDependency(deps, tasksById)
                : null;
            var age = task.Status switch
            {
                ProductionTaskStatus.Open => WorkflowMath.HoursBetween(task.CreatedAtUtc, now),
                ProductionTaskStatus.InProgress when task.StartedAtUtc.HasValue =>
                    WorkflowMath.HoursBetween(task.StartedAtUtc.Value, now),
                _ => (double?)null,
            };
            var stageEntered = task.Status switch
            {
                ProductionTaskStatus.Open => task.CreatedAtUtc,
                ProductionTaskStatus.InProgress => task.StartedAtUtc,
                ProductionTaskStatus.Completed => task.CompletedAtUtc,
                _ => null,
            };
            rows2.Add(new WorkflowInstanceRow(
                WorkflowKeys.Production, task.TaskId.ToString(), task.TaskId, task.CaseId,
                caseNumber, task.Title, task.Status.ToString(), task.Kind.ToString(),
                task.Priority.ToString(), task.AssignedMembershipId,
                task.AssignedMembershipId.HasValue
                    ? raw.MemberNames.GetValueOrDefault(task.AssignedMembershipId.Value) : null,
                workcellNames.Count == 0 ? null : string.Join(" · ", workcellNames),
                task.CreatedAtUtc, stageEntered, age,
                task.Status == ProductionTaskStatus.Blocked ? "wfAgeNotInstrumented"
                    : age.HasValue ? "wfAgeMeasured" : "wfAgeUnavailable",
                task.CompletedAtUtc,
                task.CompletedAtUtc.HasValue
                    ? WorkflowMath.HoursBetween(task.CreatedAtUtc, task.CompletedAtUtc.Value) : null,
                deps.Count, blocking, blocker, task.Kind == ProductionTaskKind.Rework,
                CopilotRoutes.CadCamJob(ctx.OrgId, task.TaskId)));
        }

        var ordered = rows2
            .OrderBy(r => r.Status == "Blocked" ? 0
                : r.Status == "Open" ? 1
                : r.Status == "InProgress" ? 2
                : r.Status == "Completed" ? 3 : 4)
            .ThenByDescending(r => r.AgeHours ?? r.LifetimeHours ?? 0)
            .ToList();
        return Result<WorkflowInstancePage>.Ok(new WorkflowInstancePage(
            selected, ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            ordered.Count, page, pageSize, now, limitations));
    }

    public async Task<Result<WorkflowInsightReviewInfo>> ReviewInsightAsync(
        MembershipContext ctx, WorkflowInsightReviewRequest request, CancellationToken ct = default)
    {
        var allowed = AllowedWorkflows(ctx);
        if (allowed.Count == 0) return Result<WorkflowInsightReviewInfo>.Fail(Errors.Forbidden());
        var workflow = allowed.Contains(request.Workflow) ? request.Workflow! : allowed[0];
        var status = (request.Status ?? string.Empty).Trim();
        if (status is not (WorkflowInsightStatuses.Reviewed
            or WorkflowInsightStatuses.Investigating or WorkflowInsightStatuses.Dismissed))
            return Result<WorkflowInsightReviewInfo>.Fail(
                Errors.Validation("Status must be Reviewed, Investigating, or Dismissed."));
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note is { Length: > 1000 })
            return Result<WorkflowInsightReviewInfo>.Fail(
                Errors.Validation("Review note is limited to 1000 characters."));
        var key = (request.InsightKey ?? string.Empty).Trim();
        if (key.Length is < 1 or > 200)
            return Result<WorkflowInsightReviewInfo>.Fail(Errors.Validation("Unknown insight key."));

        var overview = await GetOverviewAsync(ctx, workflow, request.Days, ct);
        if (overview.IsFailure) return Result<WorkflowInsightReviewInfo>.Fail(overview.Error!);
        if (!overview.Value.Insights.Any(i => i.Key == key))
            return Result<WorkflowInsightReviewInfo>.Fail(Errors.Validation(
                "That insight is not present in the current observation window; refresh first."));

        var now = clock.UtcNow;
        var row = new WorkflowInsightReview
        {
            ReviewId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            InsightKey = key,
            WorkflowKey = workflow,
            Status = status,
            Note = note,
            ReviewerMembershipId = ctx.MembershipId,
            CreatedAtUtc = now,
        };
        await reviews.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<WorkflowInsightReviewInfo>.Fail(
            Errors.Conflict("Insight review changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "workflow.insight-reviewed", "workflow-insight", key, "success",
            detail: status, ct: ct);
        return Result<WorkflowInsightReviewInfo>.Ok(
            new WorkflowInsightReviewInfo(key, status, note, now));
    }

    // ---- workflow definitions ------------------------------------------------

    private static List<string> AllowedWorkflows(MembershipContext ctx)
    {
        var keys = new List<string>();
        if (ctx.Has("tasks.read")) keys.Add(WorkflowKeys.Production);
        if (ctx.Has("cases.read")) keys.Add(WorkflowKeys.Case);
        return keys;
    }

    private static WorkflowReadScope ScopeOf(MembershipContext ctx) => new(
        IncludeCases: ctx.Has("cases.read"),
        IncludeQuality: ctx.Has("quality.read"),
        IncludeEquipment: ctx.Has("equipment.read"));

    private static WorkflowDefinitionInfo BuildProductionDefinition(
        WorkflowRawData raw, DateTimeOffset now, DateTimeOffset since)
    {
        var open = raw.Tasks.Where(t => t.Status == ProductionTaskStatus.Open).ToList();
        var inProgress = raw.Tasks.Where(t => t.Status == ProductionTaskStatus.InProgress).ToList();
        var blocked = raw.Tasks.Where(t => t.Status == ProductionTaskStatus.Blocked).ToList();
        var completed = raw.Tasks.Where(t => t.Status == ProductionTaskStatus.Completed).ToList();
        var cancelled = raw.Tasks.Where(t => t.Status == ProductionTaskStatus.Cancelled).ToList();
        var openAges = open.Select(t => WorkflowMath.HoursBetween(t.CreatedAtUtc, now)).ToList();
        var progressAges = inProgress.Where(t => t.StartedAtUtc.HasValue)
            .Select(t => WorkflowMath.HoursBetween(t.StartedAtUtc!.Value, now)).ToList();

        var stages = new List<WorkflowStageInfo>
        {
            new("open", "wfStageOpen", false, "CreatedAtUtc", open.Count, open.Count,
                WorkflowMath.Median(openAges), openAges.Count, open.Count, null),
            new("inProgress", "wfStageInProgress", false, "StartedAtUtc", inProgress.Count,
                inProgress.Count, WorkflowMath.Median(progressAges), progressAges.Count,
                inProgress.Count, "wfLimitFirstStart"),
            new("blocked", "wfStageBlocked", false, null, blocked.Count, blocked.Count,
                null, 0, blocked.Count, "wfLimitBlockedAge"),
            new("completed", "wfStageCompleted", true, "CompletedAtUtc", completed.Count, 0,
                null, 0, 0, null),
            new("cancelled", "wfStageCancelled", true, null, cancelled.Count, 0,
                null, 0, 0, "wfLimitCancelledTime"),
        };

        int Count(string action) => raw.CaseEvents.Count(e =>
            e.Action == action && e.CreatedAtUtc >= since);
        var transitions = new List<WorkflowTransitionInfo>
        {
            new("open", "inProgress", "wfTriggerStart", Count("case.task-started"),
                "case.task-started", null),
            new("active", "blocked", "wfTriggerBlock", Count("case.task-blocked"),
                "case.task-blocked", "wfLimitTransitionSource"),
            new("blocked", "inProgress", "wfTriggerResume", Count("case.task-resumed"),
                "case.task-resumed", null),
            new("active", "completed", "wfTriggerComplete", Count("case.task-completed"),
                "case.task-completed", "wfLimitTransitionSource"),
            new("openOrBlocked", "cancelled", "wfTriggerCancel", Count("case.task-cancelled"),
                "case.task-cancelled", "wfLimitTransitionSource"),
        };
        return new WorkflowDefinitionInfo(
            WorkflowKeys.Production, "wfProductionName", "wfProductionDescription",
            "cases.ProductionTasks + cases.ProductionOperations + cases.ProductionEvents",
            "production-v1", stages, transitions,
            raw.Tasks.Count, open.Count + inProgress.Count + blocked.Count);
    }

    private static WorkflowDefinitionInfo BuildCaseDefinition(
        WorkflowRawData raw, DateTimeOffset now, DateTimeOffset since)
    {
        var draft = raw.Cases.Where(c => c.Status == CaseStatus.Draft).ToList();
        var submitted = raw.Cases.Where(c => c.Status == CaseStatus.Submitted).ToList();
        var accepted = raw.Cases.Where(c => c.Status == CaseStatus.Accepted).ToList();
        var rejected = raw.Cases.Where(c => c.Status == CaseStatus.Rejected).ToList();
        var cancelled = raw.Cases.Where(c => c.Status == CaseStatus.Cancelled).ToList();
        var completed = raw.Cases.Where(c => c.Status == CaseStatus.Completed).ToList();
        var draftAges = draft.Select(c => WorkflowMath.HoursBetween(c.CreatedAtUtc, now)).ToList();
        var submittedAges = submitted.Where(c => c.SubmittedAtUtc.HasValue)
            .Select(c => WorkflowMath.HoursBetween(c.SubmittedAtUtc!.Value, now)).ToList();
        var acceptedAges = accepted.Where(c => c.DecidedAtUtc.HasValue)
            .Select(c => WorkflowMath.HoursBetween(c.DecidedAtUtc!.Value, now)).ToList();

        var stages = new List<WorkflowStageInfo>
        {
            new("draft", "wfStageDraft", false, "CreatedAtUtc", draft.Count, draft.Count,
                WorkflowMath.Median(draftAges), draftAges.Count, draft.Count, null),
            new("submitted", "wfStageSubmitted", false, "SubmittedAtUtc", submitted.Count,
                submitted.Count, WorkflowMath.Median(submittedAges), submittedAges.Count,
                submitted.Count, "wfLimitSubmittedTimestamp"),
            new("accepted", "wfStageAccepted", false, "DecidedAtUtc", accepted.Count,
                accepted.Count, WorkflowMath.Median(acceptedAges), acceptedAges.Count,
                accepted.Count, "wfLimitDecisionTimestamp"),
            new("rejected", "wfStageRejected", true, "DecidedAtUtc", rejected.Count, 0,
                null, 0, 0, "wfLimitDecisionTimestamp"),
            new("cancelled", "wfStageCancelled", true, "DecidedAtUtc", cancelled.Count, 0,
                null, 0, 0, "wfLimitDecisionTimestamp"),
            new("completed", "wfStageCompleted", true, "DecidedAtUtc", completed.Count, 0,
                null, 0, 0, "wfLimitDecisionTimestamp"),
        };

        int Count(string action) => raw.CaseEvents.Count(e =>
            e.Action == action && e.CreatedAtUtc >= since);
        var transitions = new List<WorkflowTransitionInfo>
        {
            new("draft", "submitted", "wfTriggerSubmit", Count("case.submitted"),
                "case.submitted", null),
            new("submitted", "accepted", "wfTriggerAccept", Count("case.accepted"),
                "case.accepted", null),
            new("submitted", "rejected", "wfTriggerReject", Count("case.rejected"),
                "case.rejected", null),
            new("accepted", "submitted", "wfTriggerRevise", Count("case.revised"),
                "case.revised", "wfLimitRevisionSource"),
            new("active", "completed", "wfTriggerComplete", Count("case.completed"),
                "case.completed", "wfLimitTransitionSource"),
            new("active", "cancelled", "wfTriggerCancel", Count("case.cancelled"),
                "case.cancelled", "wfLimitTransitionSource"),
        };
        return new WorkflowDefinitionInfo(
            WorkflowKeys.Case, "wfCaseName", "wfCaseDescription",
            "cases.Cases + cases.CaseEvents", "case-v1", stages, transitions,
            raw.Cases.Count, draft.Count + submitted.Count + accepted.Count);
    }

    // ---- overview builders ---------------------------------------------------

    private WorkflowOverview BuildProductionOverview(
        MembershipContext ctx, WorkflowRawData raw, IReadOnlyList<WorkflowDefinitionInfo> definitions,
        WorkflowDefinitionInfo definition, IReadOnlyList<WorkflowInsightInfo> insights,
        DateTimeOffset now, DateTimeOffset since, int days)
    {
        var open = raw.Tasks.Where(t => t.Status == ProductionTaskStatus.Open).ToList();
        var progress = raw.Tasks.Where(t => t.Status == ProductionTaskStatus.InProgress).ToList();
        var blocked = raw.Tasks.Where(t => t.Status == ProductionTaskStatus.Blocked).ToList();
        var completed = raw.Tasks.Where(t => t.Status == ProductionTaskStatus.Completed).ToList();
        var active = open.Concat(progress).Concat(blocked).ToList();
        var openAges = open.Select(t => WorkflowMath.HoursBetween(t.CreatedAtUtc, now)).ToList();
        var progressAges = progress.Where(t => t.StartedAtUtc.HasValue)
            .Select(t => WorkflowMath.HoursBetween(t.StartedAtUtc!.Value, now)).ToList();
        var lifetimes = completed.Where(t => t.CompletedAtUtc.HasValue)
            .Select(t => WorkflowMath.HoursBetween(t.CreatedAtUtc, t.CompletedAtUtc!.Value)).ToList();
        var activeSpans = completed.Where(t => t.StartedAtUtc.HasValue && t.CompletedAtUtc.HasValue)
            .Select(t => WorkflowMath.HoursBetween(t.StartedAtUtc!.Value, t.CompletedAtUtc!.Value)).ToList();
        var completedCases = raw.Cases.Where(c => c.Status == CaseStatus.Completed
            && c.SubmittedAtUtc.HasValue && c.DecidedAtUtc.HasValue).ToList();
        var caseCycles = completedCases
            .Select(c => WorkflowMath.HoursBetween(c.SubmittedAtUtc!.Value, c.DecidedAtUtc!.Value)).ToList();
        var tasksById = raw.Tasks.ToDictionary(t => t.TaskId);
        var blockedDeps = raw.Dependencies.Count(d =>
            tasksById.TryGetValue(d.DependsOnTaskId, out var dep)
            && dep.Status != ProductionTaskStatus.Completed);
        var activeHandoffs = raw.Handoffs.Count(h => h.Status == DesignHandoffStatus.Active);
        var incoming = raw.Handoffs.Count(h => h.Status == DesignHandoffStatus.Active
            && h.TaskId is null);
        var metrics = new WorkflowOverviewMetrics(
            raw.Tasks.Count, active.Count,
            raw.Tasks.Count(t => t.CreatedAtUtc >= since),
            completed.Count(t => t.CompletedAtUtc >= since),
            raw.CaseEvents.Count(e => e.Action == "case.task-cancelled" && e.CreatedAtUtc >= since),
            blocked.Count,
            raw.Tasks.Count(t => t.Kind == ProductionTaskKind.Rework
                && (t.Status is ProductionTaskStatus.Open or ProductionTaskStatus.InProgress
                    or ProductionTaskStatus.Blocked)),
            raw.Inspections.Count, raw.Inspections.Count(i => i.Verdict == InspectionVerdict.Fail),
            raw.Holds.Count(h => h.Status == QualityHoldStatus.Active),
            raw.Dependencies.Count, blockedDeps, activeHandoffs, incoming,
            WorkflowMath.Median(openAges), openAges.Count,
            WorkflowMath.Median(progressAges), progressAges.Count,
            WorkflowMath.Median(lifetimes), lifetimes.Count,
            WorkflowMath.Median(activeSpans), activeSpans.Count,
            WorkflowMath.Median(caseCycles), caseCycles.Count);

        return new WorkflowOverview(
            WorkflowKeys.Production, now, since, days, raw.Cap, definitions, definition, metrics,
            insights, BuildWorkcells(raw, since), BuildWorkload(raw, now), BuildRework(ctx, raw),
            BuildDependencies(ctx, raw), BuildHandoffs(ctx, raw, now), BuildProductionCoverage(raw, now), new List<string>
            {
                "wfLimitReadOnly", "wfLimitNoSla", "wfLimitNoRootCause",
                "wfLimitBoundedHistory", "wfLimitTaskEventsAggregate",
                "wfLimitBlockedAge", "wfLimitWorkcellAttribution",
                "wfLimitHandoffCompletion",
            },
            new WorkflowPermissions(ctx.Has("cases.read"), ctx.Has("quality.read"),
                ctx.Has("equipment.read"), ctx.Has("tasks.read")));
    }

    private WorkflowOverview BuildCaseOverview(
        MembershipContext ctx, WorkflowRawData raw, IReadOnlyList<WorkflowDefinitionInfo> definitions,
        WorkflowDefinitionInfo definition, IReadOnlyList<WorkflowInsightInfo> insights,
        DateTimeOffset now, DateTimeOffset since, int days)
    {
        var active = raw.Cases.Count(c => c.Status is CaseStatus.Draft
            or CaseStatus.Submitted or CaseStatus.Accepted);
        var completedCases = raw.Cases.Where(c => c.Status == CaseStatus.Completed
            && c.SubmittedAtUtc.HasValue && c.DecidedAtUtc.HasValue).ToList();
        var cycles = completedCases
            .Select(c => WorkflowMath.HoursBetween(c.SubmittedAtUtc!.Value, c.DecidedAtUtc!.Value)).ToList();
        var metrics = new WorkflowOverviewMetrics(
            raw.Cases.Count, active,
            raw.Cases.Count(c => c.CreatedAtUtc >= since),
            raw.Cases.Count(c => c.Status == CaseStatus.Completed && c.DecidedAtUtc >= since),
            raw.Cases.Count(c => c.Status == CaseStatus.Cancelled && c.DecidedAtUtc >= since),
            0, 0, raw.Inspections.Count,
            raw.Inspections.Count(i => i.Verdict == InspectionVerdict.Fail),
            raw.Holds.Count(h => h.Status == QualityHoldStatus.Active),
            0, 0, 0, 0,
            null, 0, null, 0, null, 0, null, 0,
            WorkflowMath.Median(cycles), cycles.Count);

        return new WorkflowOverview(
            WorkflowKeys.Case, now, since, days, raw.Cap, definitions, definition, metrics,
            insights, [], [], [], [], [], BuildCaseCoverage(raw),
            new List<string>
            {
                "wfLimitReadOnly", "wfLimitNoSla", "wfLimitNoRootCause",
                "wfLimitBoundedHistory", "wfLimitDecisionTimestamp",
                "wfLimitCaseHistory",
            },
            new WorkflowPermissions(true, ctx.Has("quality.read"),
                ctx.Has("equipment.read"), true));
    }

    // ---- insight rules -------------------------------------------------------

    private List<WorkflowInsightInfo> BuildProductionInsights(
        MembershipContext ctx, WorkflowRawData raw, DateTimeOffset now,
        DateTimeOffset since, int days)
    {
        var insights = new List<WorkflowInsightInfo>();
        var open = raw.Tasks.Where(t => t.Status == ProductionTaskStatus.Open).ToList();
        var progress = raw.Tasks.Where(t => t.Status == ProductionTaskStatus.InProgress
            && t.StartedAtUtc.HasValue).ToList();
        var blocked = raw.Tasks.Where(t => t.Status == ProductionTaskStatus.Blocked).ToList();
        var completed = raw.Tasks.Where(t => t.Status == ProductionTaskStatus.Completed
            && t.CompletedAtUtc.HasValue).ToList();
        var lifetimes = completed
            .Select(t => WorkflowMath.HoursBetween(t.CreatedAtUtc, t.CompletedAtUtc!.Value)).ToList();
        var activeSpans = completed.Where(t => t.StartedAtUtc.HasValue)
            .Select(t => WorkflowMath.HoursBetween(t.StartedAtUtc!.Value, t.CompletedAtUtc!.Value)).ToList();
        var openAges = open.Select(t => WorkflowMath.HoursBetween(t.CreatedAtUtc, now)).ToList();
        var progressAges = progress.Select(t => WorkflowMath.HoursBetween(t.StartedAtUtc!.Value, now)).ToList();

        void AddQueueInsight(
            string code, string stage, IReadOnlyList<ProductionTask> candidates,
            IReadOnlyList<double> ages, double? baseline, int baselineSample,
            string limitationKey)
        {
            if (baseline is null || baselineSample < InsightSampleFloor || ages.Count == 0)
                return;
            var older = candidates.Zip(ages).Where(x => x.Second > baseline.Value)
                .OrderByDescending(x => x.Second).Take(5).ToList();
            if (older.Count == 0) return;
            insights.Add(new WorkflowInsightInfo(
                InsightKey(WorkflowKeys.Production, code, stage, since, days), code,
                WorkflowKeys.Production, stage, "attention", "limited",
                older.Count, candidates.Count, WorkflowMath.Median(ages), "hours",
                baseline, "wfRecommendQueueAge", older.Select(x => TaskEvidence(ctx, raw, x.First)).ToList(),
                new List<string> { limitationKey, "wfLimitCompletedBaseline", "wfLimitNoRootCause" },
                null, null, null));
        }

        AddQueueInsight("queue-age-open", "open", open, openAges,
            WorkflowMath.Percentile(lifetimes, 75), lifetimes.Count,
            "wfLimitOpenAgeBasis");
        AddQueueInsight("queue-age-inprogress", "inProgress", progress, progressAges,
            WorkflowMath.Percentile(activeSpans, 75), activeSpans.Count,
            "wfLimitFirstStart");

        if (blocked.Count > 0)
        {
            insights.Add(new WorkflowInsightInfo(
                InsightKey(WorkflowKeys.Production, "blocked-work", "blocked", since, days),
                "blocked-work", WorkflowKeys.Production, "blocked", "attention", "limited",
                blocked.Count, Math.Max(blocked.Count, raw.Tasks.Count(t => t.Status
                    is ProductionTaskStatus.Open or ProductionTaskStatus.InProgress
                        or ProductionTaskStatus.Blocked)),
                blocked.Count, "tasks", null, "wfRecommendBlocked",
                blocked.OrderByDescending(t => t.CreatedAtUtc).Take(5)
                    .Select(t => TaskEvidence(ctx, raw, t)).ToList(),
                new List<string> { "wfLimitBlockedAge", "wfLimitStatusNote", "wfLimitNoRootCause" },
                null, null, null));
        }

        var tasksById = raw.Tasks.ToDictionary(t => t.TaskId);
        var blockingEdges = raw.Dependencies
            .Where(d => tasksById.TryGetValue(d.DependsOnTaskId, out var dep)
                && dep.Status != ProductionTaskStatus.Completed)
            .ToList();
        if (blockingEdges.Count > 0)
        {
            insights.Add(new WorkflowInsightInfo(
                InsightKey(WorkflowKeys.Production, "dependency-blocker", null, since, days),
                "dependency-blocker", WorkflowKeys.Production, null, "attention", "limited",
                blockingEdges.Count, raw.Dependencies.Count, blockingEdges.Count, "edges", null,
                "wfRecommendDependency",
                blockingEdges.Take(5).Select(d =>
                    DependencyEvidence(ctx, raw, d, tasksById)).ToList(),
                new List<string> { "wfLimitDependencyCurrent", "wfLimitNoRootCause" },
                null, null, null));
        }

        var rework = raw.Tasks.Where(t => t.Kind == ProductionTaskKind.Rework).ToList();
        if (rework.Count > 0)
        {
            var reworkWindow = rework.Count(t => t.CreatedAtUtc >= since);
            var allWindow = raw.Tasks.Count(t => t.CreatedAtUtc >= since);
            insights.Add(new WorkflowInsightInfo(
                InsightKey(WorkflowKeys.Production, "rework-recorded", null, since, days),
                "rework-recorded", WorkflowKeys.Production, null, "info", "limited",
                reworkWindow, allWindow,
                allWindow == 0 ? null : 100.0 * reworkWindow / allWindow, "percent", null,
                "wfRecommendRework",
                rework.OrderByDescending(t => t.CreatedAtUtc).Take(5)
                    .Select(t => TaskEvidence(ctx, raw, t)).ToList(),
                new List<string> { "wfLimitReworkDenominator", "wfLimitNoRootCause" },
                null, null, null));
        }

        var activeHandoffs = raw.Handoffs.Where(h => h.Status == DesignHandoffStatus.Active).ToList();
        var incoming = activeHandoffs.Where(h => h.TaskId is null).ToList();
        if (incoming.Count > 0)
        {
            var ages = incoming.Select(h => WorkflowMath.HoursBetween(h.CreatedAtUtc, now)).ToList();
            insights.Add(new WorkflowInsightInfo(
                InsightKey(WorkflowKeys.Production, "handoff-unclaimed", null, since, days),
                "handoff-unclaimed", WorkflowKeys.Production, null, "attention", "limited",
                incoming.Count, activeHandoffs.Count, WorkflowMath.Median(ages), "hours", null,
                "wfRecommendHandoff",
                incoming.OrderBy(h => h.CreatedAtUtc).Take(5)
                    .Select(h => HandoffEvidence(ctx, raw, h)).ToList(),
                new List<string> { "wfLimitHandoffCompletion", "wfLimitNoRootCause" },
                null, null, null));
        }

        var failed = raw.Inspections.Where(i => i.Verdict == InspectionVerdict.Fail).ToList();
        if (failed.Count >= InsightSampleFloor)
        {
            insights.Add(new WorkflowInsightInfo(
                InsightKey(WorkflowKeys.Production, "quality-failures", null, since, days),
                "quality-failures", WorkflowKeys.Production, null, "attention", "limited",
                failed.Count, raw.Inspections.Count,
                raw.Inspections.Count == 0 ? null : 100.0 * failed.Count / raw.Inspections.Count,
                "percent", null, "wfRecommendQuality",
                failed.OrderByDescending(i => i.CreatedAtUtc).Take(5)
                    .Select(i => InspectionEvidence(ctx, i, raw)).ToList(),
                new List<string> { "wfLimitQualityCause", "wfLimitReworkLink" },
                null, null, null));
        }

        return insights;
    }

    private List<WorkflowInsightInfo> BuildCaseInsights(
        MembershipContext ctx, WorkflowRawData raw, DateTimeOffset now,
        DateTimeOffset since, int days)
    {
        var completed = raw.Cases.Where(c => c.Status == CaseStatus.Completed
            && c.SubmittedAtUtc.HasValue && c.DecidedAtUtc.HasValue).ToList();
        var cycles = completed
            .Select(c => WorkflowMath.HoursBetween(c.SubmittedAtUtc!.Value, c.DecidedAtUtc!.Value)).ToList();
        var submitted = raw.Cases.Where(c => c.Status == CaseStatus.Submitted
            && c.SubmittedAtUtc.HasValue).ToList();
        var ages = submitted.Select(c => WorkflowMath.HoursBetween(c.SubmittedAtUtc!.Value, now)).ToList();
        if (cycles.Count < InsightSampleFloor || ages.Count == 0) return [];
        var baseline = WorkflowMath.Percentile(cycles, 75);
        if (baseline is null) return [];
        var older = submitted.Zip(ages).Where(x => x.Second > baseline.Value)
            .OrderByDescending(x => x.Second).Take(5).ToList();
        if (older.Count == 0) return [];
        return
        [
            new WorkflowInsightInfo(
                InsightKey(WorkflowKeys.Case, "submitted-aging", "submitted", since, days),
                "submitted-aging", WorkflowKeys.Case, "submitted", "attention", "limited",
                older.Count, submitted.Count, WorkflowMath.Median(ages), "hours", baseline,
                "wfRecommendSubmitted",
                older.Select(x => CaseEvidence(ctx, raw, x.First)).ToList(),
                new List<string> { "wfLimitSubmittedTimestamp", "wfLimitDecisionTimestamp",
                    "wfLimitCompletedBaseline", "wfLimitNoRootCause" },
                null, null, null),
        ];
    }

    // ---- supporting builders -------------------------------------------------

    private static List<WorkflowWorkloadRow> BuildWorkload(
        WorkflowRawData raw, DateTimeOffset now)
    {
        var active = raw.Tasks.Where(t => t.Status is ProductionTaskStatus.Open
            or ProductionTaskStatus.InProgress or ProductionTaskStatus.Blocked).ToList();
        return active.GroupBy(t => t.AssignedMembershipId)
            .Select(group =>
            {
                var tasks = group.ToList();
                var ages = tasks.Select(t => t.Status switch
                {
                    ProductionTaskStatus.Open => WorkflowMath.HoursBetween(t.CreatedAtUtc, now),
                    ProductionTaskStatus.InProgress when t.StartedAtUtc.HasValue =>
                        WorkflowMath.HoursBetween(t.StartedAtUtc.Value, now),
                    _ => (double?)null,
                }).Where(v => v.HasValue).Select(v => v!.Value).ToList();
                return new WorkflowWorkloadRow(
                    group.Key,
                    group.Key.HasValue ? raw.MemberNames.GetValueOrDefault(group.Key.Value) : null,
                    tasks.Count,
                    tasks.Count(t => t.Status == ProductionTaskStatus.Open),
                    tasks.Count(t => t.Status == ProductionTaskStatus.InProgress),
                    tasks.Count(t => t.Status == ProductionTaskStatus.Blocked),
                    tasks.Count(t => t.Kind == ProductionTaskKind.Rework),
                    WorkflowMath.Median(ages), ages.Count);
            })
            .OrderByDescending(r => r.ActiveTasks)
            .ThenBy(r => r.MemberName ?? "", StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<WorkflowWorkcellRow> BuildWorkcells(WorkflowRawData raw, DateTimeOffset since)
    {
        var links = raw.WorkcellLinks.GroupBy(l => l.WorkcellId)
            .ToDictionary(g => g.Key, g => g.ToList());
        var tasksById = raw.Tasks.ToDictionary(t => t.TaskId);
        var rows = new List<WorkflowWorkcellRow>();
        foreach (var workcell in raw.Workcells.Where(w => w.IsActive)
                     .OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase))
        {
            var equipmentIds = links.GetValueOrDefault(workcell.WorkcellId, [])
                .Select(l => l.EquipmentId).ToHashSet();
            var ops = raw.Operations.Where(o => o.EquipmentId.HasValue
                && equipmentIds.Contains(o.EquipmentId.Value)).ToList();
            var opTasks = ops.Select(o => o.TaskId).Distinct()
                .Where(id => tasksById.TryGetValue(id, out var t)
                    && (t.Status is ProductionTaskStatus.Open or ProductionTaskStatus.InProgress
                        or ProductionTaskStatus.Blocked))
                .ToList();
            var done = ops.Where(o => o.Status == ProductionOperationStatus.Done
                && o.CompletedAtUtc.HasValue && o.CompletedAtUtc.Value >= since).ToList();
            var durations = done.Where(o => o.StartedAtUtc.HasValue)
                .Select(o => WorkflowMath.HoursBetween(o.StartedAtUtc!.Value, o.CompletedAtUtc!.Value))
                .ToList();
            rows.Add(new WorkflowWorkcellRow(
                workcell.WorkcellId, workcell.Name, equipmentIds.Count,
                opTasks.Count, ops.Count(o => o.Status == ProductionOperationStatus.InProgress),
                done.Count, WorkflowMath.Median(durations), durations.Count));
        }
        return rows.OrderByDescending(r => r.ActiveTasks).ThenBy(r => r.Name).ToList();
    }

    private static List<WorkflowReworkRow> BuildRework(
        MembershipContext ctx, WorkflowRawData raw) =>
        raw.Tasks.Where(t => t.Kind == ProductionTaskKind.Rework)
            .OrderByDescending(t => t.CreatedAtUtc).Take(50)
            .Select(t => new WorkflowReworkRow(
                t.TaskId, t.CaseId, raw.CaseNumbers.GetValueOrDefault(t.CaseId),
                t.Title, t.Status.ToString(), t.CreatedAtUtc, t.CompletedAtUtc,
                t.SourceInspectionId,
                t.SourceInspectionId.HasValue
                    ? raw.InspectionReasons.GetValueOrDefault(t.SourceInspectionId.Value) : null,
                CopilotRoutes.CadCamJob(ctx.OrgId, t.TaskId)))
            .ToList();

    private static List<WorkflowDependencyRow> BuildDependencies(
        MembershipContext ctx, WorkflowRawData raw)
    {
        var tasksById = raw.Tasks.ToDictionary(t => t.TaskId);
        return raw.Dependencies
            .Where(d => tasksById.ContainsKey(d.TaskId) && tasksById.ContainsKey(d.DependsOnTaskId))
            .Select(d =>
            {
                var task = tasksById[d.TaskId];
                var dep = tasksById[d.DependsOnTaskId];
                return new WorkflowDependencyRow(
                    task.TaskId, task.Title, task.Status.ToString(),
                    dep.TaskId, dep.Title, dep.Status.ToString(),
                    dep.Status != ProductionTaskStatus.Completed,
                    raw.CaseNumbers.GetValueOrDefault(task.CaseId),
                    CopilotRoutes.CadCamJob(ctx.OrgId, task.TaskId));
            })
            .OrderByDescending(d => d.Blocking).ThenBy(d => d.TaskTitle)
            .Take(100).ToList();
    }

    private static List<WorkflowHandoffRow> BuildHandoffs(
        MembershipContext ctx, WorkflowRawData raw, DateTimeOffset now) =>
        raw.Handoffs.OrderByDescending(h => h.CreatedAtUtc).Take(50)
            .Select(h => new WorkflowHandoffRow(
                h.HandoffId, h.CaseId, raw.CaseNumbers.GetValueOrDefault(h.CaseId),
                h.Status.ToString(), h.TaskId, h.CreatedAtUtc,
                WorkflowMath.HoursBetween(h.CreatedAtUtc, now),
                $"/org/{ctx.OrgId}/cases/{h.CaseId}"))
            .ToList();

    private static List<WorkflowCoverage> BuildProductionCoverage(
        WorkflowRawData raw, DateTimeOffset now)
    {
        var open = raw.Tasks.Count(t => t.Status == ProductionTaskStatus.Open);
        var progress = raw.Tasks.Count(t => t.Status == ProductionTaskStatus.InProgress);
        var progressMeasured = raw.Tasks.Count(t => t.Status == ProductionTaskStatus.InProgress
            && t.StartedAtUtc.HasValue);
        var blocked = raw.Tasks.Count(t => t.Status == ProductionTaskStatus.Blocked);
        var completed = raw.Tasks.Count(t => t.Status == ProductionTaskStatus.Completed);
        var completedMeasured = raw.Tasks.Count(t => t.Status == ProductionTaskStatus.Completed
            && t.CompletedAtUtc.HasValue);
        var spans = raw.Tasks.Count(t => t.Status == ProductionTaskStatus.Completed
            && t.StartedAtUtc.HasValue && t.CompletedAtUtc.HasValue);
        var doneOps = raw.Operations.Where(o => o.Status == ProductionOperationStatus.Done).ToList();
        var doneMeasured = doneOps.Count(o => o.StartedAtUtc.HasValue && o.CompletedAtUtc.HasValue);
        var activeTasks = raw.Tasks.Count(t => t.Status is ProductionTaskStatus.Open
            or ProductionTaskStatus.InProgress or ProductionTaskStatus.Blocked);
        var attributed = raw.Tasks.Count(t => (t.Status is ProductionTaskStatus.Open
            or ProductionTaskStatus.InProgress or ProductionTaskStatus.Blocked)
            && raw.Operations.Any(o => o.TaskId == t.TaskId && o.EquipmentId.HasValue
                && raw.WorkcellLinks.Any(l => l.EquipmentId == o.EquipmentId)));
        return
        [
            new("task-open-age", open, open, "measured", "wfCoverageCreatedAt"),
            new("task-inprogress-age", progress, progressMeasured,
                progressMeasured == progress ? "measured" : "partial", "wfCoverageFirstStart"),
            new("task-blocked-age", blocked, 0, "not-instrumented", "wfCoverageBlockedAge"),
            new("task-lifetime", completed, completedMeasured,
                completedMeasured == completed ? "measured" : "partial", "wfCoverageCompletedAt"),
            new("task-active-span", completed, spans,
                spans == completed ? "measured" : "partial", "wfCoverageFirstStart"),
            new("operation-duration", doneOps.Count, doneMeasured,
                doneMeasured == doneOps.Count ? "measured" : "partial", "wfCoverageOperationTimes"),
            new("workcell-attribution", activeTasks, attributed,
                attributed == activeTasks ? "measured" : "partial", "wfCoverageWorkcellAttribution"),
        ];
    }

    private static List<WorkflowCoverage> BuildCaseCoverage(WorkflowRawData raw)
    {
        var submitted = raw.Cases.Count(c => c.Status == CaseStatus.Submitted);
        var submittedMeasured = raw.Cases.Count(c => c.Status == CaseStatus.Submitted
            && c.SubmittedAtUtc.HasValue);
        var closed = raw.Cases.Count(c => c.Status is CaseStatus.Completed
            or CaseStatus.Rejected or CaseStatus.Cancelled);
        var closedMeasured = raw.Cases.Count(c => (c.Status is CaseStatus.Completed
            or CaseStatus.Rejected or CaseStatus.Cancelled) && c.DecidedAtUtc.HasValue);
        var cycleEligible = raw.Cases.Count(c => c.Status == CaseStatus.Completed
            && c.SubmittedAtUtc.HasValue && c.DecidedAtUtc.HasValue);
        return
        [
            new("case-submitted-age", submitted, submittedMeasured,
                submittedMeasured == submitted ? "measured" : "partial", "wfCoverageSubmittedAt"),
            new("case-decision-time", closed, closedMeasured,
                closedMeasured == closed ? "measured" : "partial", "wfCoverageDecidedAt"),
            new("case-cycle", cycleEligible, cycleEligible, "measured", "wfCoverageCaseCycle"),
        ];
    }

    private static List<WorkflowInstanceRow> BuildCaseInstances(
        MembershipContext ctx, WorkflowRawData raw, DateTimeOffset now,
        string? status, string? assignedTo, string? query)
    {
        var rows = new List<WorkflowInstanceRow>();
        foreach (var c in raw.Cases)
        {
            if (!string.IsNullOrWhiteSpace(status)
                && !string.Equals(c.Status.ToString(), status, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!string.IsNullOrWhiteSpace(assignedTo)
                && !string.Equals(c.AssignedMembershipId?.ToString(), assignedTo,
                    StringComparison.OrdinalIgnoreCase))
                continue;
            if (!string.IsNullOrWhiteSpace(query)
                && !c.CaseNumber.Contains(query, StringComparison.OrdinalIgnoreCase))
                continue;
            var entered = c.Status switch
            {
                CaseStatus.Draft => c.CreatedAtUtc,
                CaseStatus.Submitted => c.SubmittedAtUtc,
                CaseStatus.Accepted => c.DecidedAtUtc,
                _ => c.DecidedAtUtc,
            };
            var age = c.Status switch
            {
                CaseStatus.Draft => WorkflowMath.HoursBetween(c.CreatedAtUtc, now),
                CaseStatus.Submitted when c.SubmittedAtUtc.HasValue =>
                    WorkflowMath.HoursBetween(c.SubmittedAtUtc.Value, now),
                CaseStatus.Accepted when c.DecidedAtUtc.HasValue =>
                    WorkflowMath.HoursBetween(c.DecidedAtUtc.Value, now),
                _ => (double?)null,
            };
            rows.Add(new WorkflowInstanceRow(
                WorkflowKeys.Case, c.CaseId.ToString(), c.CaseId, c.CaseId, c.CaseNumber,
                c.CaseNumber, c.Status.ToString(), null, c.Priority.ToString(),
                c.AssignedMembershipId,
                c.AssignedMembershipId.HasValue
                    ? raw.MemberNames.GetValueOrDefault(c.AssignedMembershipId.Value) : null,
                null, c.CreatedAtUtc, entered, age,
                age.HasValue ? "wfAgeMeasured" : "wfAgeUnavailable",
                c.Status is CaseStatus.Rejected or CaseStatus.Cancelled or CaseStatus.Completed
                    ? c.DecidedAtUtc : null,
                c.Status == CaseStatus.Completed && c.SubmittedAtUtc.HasValue
                    && c.DecidedAtUtc.HasValue
                    ? WorkflowMath.HoursBetween(c.SubmittedAtUtc.Value, c.DecidedAtUtc.Value) : null,
                0, 0, null, false, $"/org/{ctx.OrgId}/cases/{c.CaseId}"));
        }
        return rows.OrderByDescending(r => r.AgeHours ?? r.LifetimeHours ?? 0).ToList();
    }

    private async Task<List<WorkflowInsightInfo>> AttachReviewsAsync(
        MembershipContext ctx, List<WorkflowInsightInfo> insights, CancellationToken ct)
    {
        if (insights.Count == 0) return insights;
        var keys = insights.Select(i => i.Key).ToList();
        var rows = await reviews.ListLatestForKeysAsync(ctx.OrgId, keys, ct);
        var latest = rows.GroupBy(r => r.InsightKey)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.CreatedAtUtc).First());
        return insights.Select(i =>
        {
            var review = latest.GetValueOrDefault(i.Key);
            return review is null ? i : i with
            {
                ReviewStatus = review.Status,
                ReviewNote = review.Note,
                ReviewedAtUtc = review.CreatedAtUtc,
            };
        }).ToList();
    }

    private static string InsightKey(
        string workflow, string code, string? stage, DateTimeOffset since, int days) =>
        $"{workflow}:{code}:{stage ?? "all"}:{since:yyyyMMdd}:{days}";

    private static WorkflowEvidence TaskEvidence(
        MembershipContext ctx, WorkflowRawData raw, ProductionTask task) =>
        new("production-task", task.TaskId.ToString(), task.Title,
            $"{task.Status} · {task.Kind}"
            + (task.Status == ProductionTaskStatus.Blocked && task.StatusNote is not null
                ? $" · {task.StatusNote}" : "")
            + (task.AssignedMembershipId.HasValue
                ? $" · {raw.MemberNames.GetValueOrDefault(task.AssignedMembershipId.Value)}" : ""),
            CopilotRoutes.CadCamJob(ctx.OrgId, task.TaskId), task.CreatedAtUtc, task.Status.ToString());

    private static WorkflowEvidence DependencyEvidence(
        MembershipContext ctx, WorkflowRawData raw, TaskDependency edge,
        IReadOnlyDictionary<Guid, ProductionTask> tasks)
    {
        var task = tasks[edge.TaskId];
        var dep = tasks[edge.DependsOnTaskId];
        return new WorkflowEvidence(
            "task-dependency", $"{edge.TaskId}:{edge.DependsOnTaskId}",
            $"{task.Title} → {dep.Title}",
            $"Depends on {dep.Status}", CopilotRoutes.CadCamJob(ctx.OrgId, task.TaskId),
            edge.CreatedAtUtc, dep.Status.ToString());
    }

    private static WorkflowEvidence HandoffEvidence(
        MembershipContext ctx, WorkflowRawData raw, DesignHandoff handoff) =>
        new("design-handoff", handoff.HandoffId.ToString(),
            $"Handoff v{handoff.AssetVersion}",
            handoff.TaskId is null ? "No receiving task" : "Linked to a production task",
            $"/org/{ctx.OrgId}/cases/{handoff.CaseId}", handoff.CreatedAtUtc,
            handoff.Status.ToString());

    private static WorkflowEvidence InspectionEvidence(
        MembershipContext ctx, QualityInspection inspection, WorkflowRawData raw) =>
        new("quality-inspection", inspection.InspectionId.ToString(),
            $"Inspection {inspection.Verdict}",
            inspection.Reason ?? "No reason recorded",
            $"/org/{ctx.OrgId}/cases/{inspection.CaseId}/presentation?section=quality",
            inspection.CreatedAtUtc, inspection.Verdict.ToString());

    private static WorkflowEvidence CaseEvidence(
        MembershipContext ctx, WorkflowRawData raw, Case kase) =>
        new("case", kase.CaseId.ToString(), kase.CaseNumber,
            $"{kase.Status} · {kase.Priority}",
            $"/org/{ctx.OrgId}/cases/{kase.CaseId}", kase.CreatedAtUtc, kase.Status.ToString());

    private static string? FirstBlockingDependency(
        IReadOnlyList<TaskDependency> deps,
        IReadOnlyDictionary<Guid, ProductionTask> tasks)
    {
        foreach (var d in deps)
        {
            if (tasks.TryGetValue(d.DependsOnTaskId, out var dep)
                && dep.Status != ProductionTaskStatus.Completed)
                return dep.Title;
        }
        return null;
    }

    private static Dictionary<Guid, Workcell> BuildWorkcellMap(WorkflowRawData raw)
    {
        var cells = raw.Workcells.ToDictionary(w => w.WorkcellId);
        var map = new Dictionary<Guid, Workcell>();
        foreach (var link in raw.WorkcellLinks)
            if (cells.TryGetValue(link.WorkcellId, out var cell))
                map[link.EquipmentId] = cell;
        return map;
    }
}
