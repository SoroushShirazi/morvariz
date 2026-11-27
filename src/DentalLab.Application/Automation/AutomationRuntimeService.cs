// Phase 28: governed runtime. Manual, audit-event and schedule entry points all
// use the same executor. The graph is validated before execution; the exact
// published version is pinned; every node attempt is persisted.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Automation.Ports;
using DentalLab.Application.Cases;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Domain.Automation;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Automation;

public sealed class AutomationRuntimeService(
    IAutomationStore store,
    AutomationScheduleService schedules,
    IMembershipStore memberships,
    IOrganizationStore orgs,
    ProductionService production,
    NotificationService notifications,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<AutomationExecutionDetail>> ExecuteManualAsync(
        MembershipContext ctx, Guid automationId, AutomationManualExecutionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("automation.manage")) return Result<AutomationExecutionDetail>.Fail(Errors.Forbidden());
        var definition = await store.GetDefinitionAsync(ctx.OrgId, automationId, ct);
        if (definition is null) return Result<AutomationExecutionDetail>.Fail(Errors.NotFound("automation", automationId.ToString()));
        if (definition.BranchId is not null && definition.BranchId != ctx.BranchId)
            return Result<AutomationExecutionDetail>.Fail(Errors.Conflict(
                "This automation is scoped to a branch the caller is not working in."));
        if (definition.Activation != AutomationActivation.Enabled)
            return Result<AutomationExecutionDetail>.Fail(Errors.Conflict("Enable the automation before running it."));
        if (definition.PublishedVersionId is null)
            return Result<AutomationExecutionDetail>.Fail(Errors.Conflict("The automation has no published version."));
        var version = await store.GetVersionAsync(ctx.OrgId, definition.PublishedVersionId.Value, ct);
        if (version is null) return Result<AutomationExecutionDetail>.Fail(Errors.NotFound("version", definition.PublishedVersionId.Value.ToString()));
        var key = $"manual:{automationId:N}:{Guid.NewGuid():N}";
        var triggerKind = input.EventAction is null ? "manual" : "event";
        var vars = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["event.action"] = input.EventAction ?? "manual.start",
            ["event.resourceId"] = input.ResourceId?.ToString() ?? string.Empty,
            ["event.detail"] = input.Detail ?? string.Empty,
            ["actor.membershipId"] = ctx.MembershipId.ToString()
        };
        return await RunAsync(definition, version, triggerKind, key, ctx.MembershipId, vars, 0, ct);
    }

    public async Task HandleAuditEventAsync(AuditRecorded @event, CancellationToken ct = default)
    {
        if (@event.TenantId == Guid.Empty) return;
        var definitions = await store.ListDefinitionsAsync(@event.TenantId, ct);
        foreach (var definition in definitions.Where(d => d.Activation == AutomationActivation.Enabled
                     && d.PublishedVersionId is not null))
        {
            var version = await store.GetVersionAsync(@event.TenantId, definition.PublishedVersionId!.Value, ct);
            if (version is null) continue;
            if (!string.Equals(version.TriggerKey, @event.Action, StringComparison.Ordinal)) continue;
            if (definition.BranchId is not null)
            {
                if (!Guid.TryParse(@event.ActorId, out var actorMembershipId)) continue;
                var actor = await memberships.GetAsync(actorMembershipId, ct);
                if (actor is null || actor.OrgId != @event.TenantId || actor.BranchId != definition.BranchId) continue;
            }
            var key = $"audit:{@event.EventId:N}:{definition.AutomationId:N}";
            var vars = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["event.action"] = @event.Action,
                ["event.resourceId"] = @event.ResourceId,
                ["event.detail"] = @event.Detail ?? string.Empty,
                ["actor.membershipId"] = definition.CreatedByMembershipId.ToString()
            };
            await RunAsync(definition, version, "event", key, definition.CreatedByMembershipId, vars, 1, ct);
        }
    }

    public async Task<Result<AutomationExecutionDetail>> CancelAsync(
        MembershipContext ctx, Guid executionId, CancellationToken ct = default)
    {
        if (!ctx.Has("automation.disable")) return Result<AutomationExecutionDetail>.Fail(Errors.Forbidden());
        var execution = await store.GetExecutionAsync(ctx.OrgId, executionId, ct);
        if (execution is null)
            return Result<AutomationExecutionDetail>.Fail(Errors.NotFound("execution", executionId.ToString()));
        if (execution.Status is nameof(AutomationExecutionStatus.Succeeded)
            or nameof(AutomationExecutionStatus.Failed)
            or nameof(AutomationExecutionStatus.Cancelled)
            or nameof(AutomationExecutionStatus.Skipped))
            return Result<AutomationExecutionDetail>.Fail(Errors.Conflict(
                "This execution already finished; cancellation cannot undo completed steps."));
        var now = clock.UtcNow;
        execution.CancelRequestedAtUtc = now;
        if (execution.Status == nameof(AutomationExecutionStatus.Pending))
        {
            execution.Status = nameof(AutomationExecutionStatus.Cancelled);
            execution.CompletedAtUtc = now;
            execution.ErrorCategory = "cancelled";
            execution.ErrorMessage = "Cancelled before the first step ran.";
        }
        await store.UpdateExecutionAsync(execution, ct);
        await store.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "automation.execution.cancel-requested", "automation-execution", executionId.ToString(),
            "success", detail: execution.Status, ct: ct);
        await store.SaveChangesAsync(ct);
        return Result<AutomationExecutionDetail>.Ok(await DetailAsync(ctx.OrgId, execution, ct));
    }

    public async Task<Result<AutomationExecutionDetail>> RetryFailedAsync(
        MembershipContext ctx, Guid executionId, CancellationToken ct = default)
    {
        if (!ctx.Has("automation.manage")) return Result<AutomationExecutionDetail>.Fail(Errors.Forbidden());
        var previous = await store.GetExecutionAsync(ctx.OrgId, executionId, ct);
        if (previous is null) return Result<AutomationExecutionDetail>.Fail(Errors.NotFound("execution", executionId.ToString()));
        if (previous.Status != nameof(AutomationExecutionStatus.Failed))
            return Result<AutomationExecutionDetail>.Fail(Errors.Conflict("Only a failed execution can be retried."));
        var nodes = await store.ListNodeExecutionsAsync(ctx.OrgId, executionId, ct);
        if (nodes.Any(n => n.NodeType == "action" && n.Status == nameof(AutomationNodeStatus.Succeeded)))
            return Result<AutomationExecutionDetail>.Fail(Errors.Conflict(
                "This run already completed a side-effecting action; automatic replay is not safe. Create a new run after review."));
        var definition = await store.GetDefinitionAsync(ctx.OrgId, previous.AutomationId, ct);
        if (definition is null || definition.Activation != AutomationActivation.Enabled || definition.PublishedVersionId is null)
            return Result<AutomationExecutionDetail>.Fail(Errors.Conflict("The automation is not enabled with a published version."));
        if (definition.PublishedVersionId != previous.VersionId)
            return Result<AutomationExecutionDetail>.Fail(Errors.Conflict(
                "A newer version is published. Retry is deliberately blocked to avoid changing behavior."));
        var version = await store.GetVersionAsync(ctx.OrgId, previous.VersionId, ct);
        if (version is null) return Result<AutomationExecutionDetail>.Fail(Errors.NotFound("version", previous.VersionId.ToString()));
        var input = JsonSerializer.Deserialize<Dictionary<string, string>>(previous.InputJson, Json)
            ?? new Dictionary<string, string>();
        var key = $"retry:{executionId:N}:{Guid.NewGuid():N}";
        return await RunAsync(definition, version, previous.TriggerKind, key,
            ctx.MembershipId, input, previous.ChainDepth, ct);
    }

    public async Task<int> RunDueSchedulesAsync(CancellationToken ct = default)
    {
        var due = await store.ListDueSchedulesAsync(clock.UtcNow, 50, ct);
        var ran = 0;
        foreach (var schedule in due)
        {
            var definition = await store.GetDefinitionAsync(schedule.OrgId, schedule.AutomationId, ct);
            if (definition is null || definition.Activation != AutomationActivation.Enabled || definition.PublishedVersionId is null)
            {
                schedule.Enabled = false;
                await store.UpdateScheduleAsync(schedule, ct);
                await store.SaveChangesAsync(ct);
                continue;
            }
            var version = await store.GetVersionAsync(schedule.OrgId, definition.PublishedVersionId.Value, ct);
            if (version is null) continue;
            await schedules.AdvanceAsync(schedule, ct);
            var vars = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["event.action"] = version.TriggerKey,
                ["event.resourceId"] = string.Empty,
                ["event.detail"] = "scheduled",
                ["actor.membershipId"] = definition.CreatedByMembershipId.ToString()
            };
            await RunAsync(definition, version, "schedule",
                $"schedule:{schedule.ScheduleId:N}:{schedule.NextRunUtc:O}",
                definition.CreatedByMembershipId, vars, 0, ct);
            ran++;
        }
        return ran;
    }

    private async Task<Result<AutomationExecutionDetail>> RunAsync(
        AutomationDefinition definition, AutomationVersion version, string triggerKind,
        string idempotencyKey, Guid membershipId,
        Dictionary<string, string> vars, int chainDepth, CancellationToken ct)
    {
        var existing = await store.FindExecutionByKeyAsync(definition.OrgId, idempotencyKey, ct);
        if (existing is not null)
            return Result<AutomationExecutionDetail>.Ok(await DetailAsync(definition.OrgId, existing, ct));
        if (chainDepth > AutomationCatalogRegistry.MaxChainDepth)
            return Result<AutomationExecutionDetail>.Fail(Errors.Conflict(
                "Automation chain depth limit reached; refusing to continue a possible loop."));

        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != definition.OrgId || member.Status != MembershipStatus.Active)
            return Result<AutomationExecutionDetail>.Fail(Errors.Conflict(
                "The execution principal is no longer an active member."));
        var org = await orgs.GetAsync(definition.OrgId, ct);
        if (org is null || org.Status != OrgStatus.Active)
            return Result<AutomationExecutionDetail>.Fail(Errors.Conflict(
                "The organization is suspended; automation execution is blocked."));
        var ctx = new MembershipContext(member.UserId, member.MembershipId, member.OrgId, member.BranchId,
            await memberships.IsOwnerAsync(member.MembershipId),
            await memberships.GetPermissionsAsync(member.MembershipId), member.TokenVersion);
        var graph = AutomationGraphEngine.Deserialize(version.GraphJson);
        if (graph is null) return Result<AutomationExecutionDetail>.Fail(Errors.Validation("The stored graph is invalid."));
        var validation = AutomationGraphEngine.Validate(version.TriggerKey, graph);
        if (!validation.Valid)
            return Result<AutomationExecutionDetail>.Fail(Errors.Validation("The published graph is invalid."));

        var execution = new AutomationExecution
        {
            ExecutionId = Guid.NewGuid(), OrgId = definition.OrgId, AutomationId = definition.AutomationId,
            VersionId = version.VersionId, TriggerKey = version.TriggerKey, TriggerKind = triggerKind,
            Status = nameof(AutomationExecutionStatus.Running), InitiatingMembershipId = membershipId,
            IdempotencyKey = idempotencyKey, InputJson = JsonSerializer.Serialize(vars, Json),
            StartedAtUtc = clock.UtcNow, ChainDepth = chainDepth
        };
        vars["execution.id"] = execution.ExecutionId.ToString();
        await store.AddExecutionAsync(execution, ct);
        await store.SaveChangesAsync(ct);
        await audit.WriteAsync(definition.OrgId, "membership", membershipId.ToString(),
            "automation.execution.started", "automation-execution", execution.ExecutionId.ToString(),
            "success", detail: $"automation={definition.AutomationId:N};version={version.VersionNumber};trigger={version.TriggerKey}", ct: ct);
        await store.SaveChangesAsync(ct);

        var current = graph.Nodes.FirstOrDefault(n => n.Type == "trigger");
        var visited = 0;
        while (current is not null && visited++ < AutomationGraphEngine.MaxNodes)
        {
            if (await store.IsCancelRequestedAsync(definition.OrgId, execution.ExecutionId, ct))
                return Result<AutomationExecutionDetail>.Ok(
                    await CancelRunningAsync(definition, execution, membershipId, visited, ct));
            var nodeRow = new AutomationNodeExecution
            {
                NodeExecutionId = Guid.NewGuid(), OrgId = definition.OrgId,
                ExecutionId = execution.ExecutionId, NodeId = current.Id, NodeType = current.Type,
                NodeKey = current.Key, Status = nameof(AutomationNodeStatus.Running),
                InputJson = JsonSerializer.Serialize(current.Config, Json), StartedAtUtc = clock.UtcNow
            };
            await store.AddNodeExecutionAsync(nodeRow, ct);
            await store.SaveChangesAsync(ct);
            try
            {
                if (current.Type == "trigger")
                {
                    nodeRow.Status = nameof(AutomationNodeStatus.Succeeded);
                    nodeRow.OutputJson = JsonSerializer.Serialize(new { accepted = true }, Json);
                    current = Next(graph, current.Id, null);
                }
                else if (current.Type == "condition")
                {
                    var field = AutomationGraphEngine.Field(current, "field");
                    var op = AutomationGraphEngine.Field(current, "operator");
                    var expected = AutomationGraphEngine.Field(current, "value");
                    var result = AutomationGraphEngine.Evaluate(field, op, expected, vars);
                    nodeRow.Status = nameof(AutomationNodeStatus.Succeeded);
                    nodeRow.OutputJson = JsonSerializer.Serialize(new { result }, Json);
                    current = Next(graph, current.Id, result ? "true" : "false");
                }
                else if (current.Type == "action")
                {
                    var actionKey = AutomationGraphEngine.Field(current, "actionKey");
                    var action = AutomationCatalogRegistry.Action(actionKey);
                    if (action is null) throw new InvalidOperationException("Unknown action contract.");
                    if (!ctx.Has(action.RequiredPermission))
                        throw new UnauthorizedAccessException(
                            $"The execution principal lacks {action.RequiredPermission}.");
                    var output = actionKey == "notification.send"
                        ? await RunNotificationAsync(ctx, definition, execution, current, vars, ct)
                        : await RunTaskAsync(ctx, definition, execution, current, vars, ct);
                    nodeRow.Status = nameof(AutomationNodeStatus.Succeeded);
                    nodeRow.OutputJson = JsonSerializer.Serialize(output, Json);
                    current = Next(graph, current.Id, null);
                }
                else
                {
                    nodeRow.Status = nameof(AutomationNodeStatus.Succeeded);
                    current = null;
                }
                nodeRow.CompletedAtUtc = clock.UtcNow;
                await store.SaveChangesAsync(ct);
            }
            catch (Exception ex)
            {
                nodeRow.Status = nameof(AutomationNodeStatus.Failed);
                nodeRow.ErrorCategory = Classify(ex);
                nodeRow.ErrorMessage = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
                nodeRow.CompletedAtUtc = clock.UtcNow;
                execution.Status = nameof(AutomationExecutionStatus.Failed);
                execution.ErrorCategory = nodeRow.ErrorCategory;
                execution.ErrorMessage = nodeRow.ErrorMessage;
                execution.CompletedAtUtc = clock.UtcNow;
                await store.UpdateExecutionAsync(execution, ct);
                await store.SaveChangesAsync(ct);
                await audit.WriteAsync(definition.OrgId, "membership", membershipId.ToString(),
                    "automation.execution.failed", "automation-execution", execution.ExecutionId.ToString(),
                    "failure", detail: $"{nodeRow.ErrorCategory};node={nodeRow.NodeId}", ct: ct);
                await store.SaveChangesAsync(ct);
                return Result<AutomationExecutionDetail>.Ok(await DetailAsync(definition.OrgId, execution, ct));
            }
        }

        execution.Status = nameof(AutomationExecutionStatus.Succeeded);
        execution.CompletedAtUtc = clock.UtcNow;
        await store.UpdateExecutionAsync(execution, ct);
        await store.SaveChangesAsync(ct);
        await audit.WriteAsync(definition.OrgId, "membership", membershipId.ToString(),
            "automation.execution.succeeded", "automation-execution", execution.ExecutionId.ToString(),
            "success", detail: $"nodes={visited}", ct: ct);
        await store.SaveChangesAsync(ct);
        return Result<AutomationExecutionDetail>.Ok(await DetailAsync(definition.OrgId, execution, ct));
    }

    private async Task<object> RunNotificationAsync(
        MembershipContext ctx, AutomationDefinition definition, AutomationExecution execution,
        AutomationGraphNode node, IReadOnlyDictionary<string, string> vars, CancellationToken ct)
    {
        var recipientId = ParseGuid(AutomationGraphEngine.ResolveTemplate(
            AutomationGraphEngine.Field(node, "recipientMembershipId"), vars));
        if (recipientId is null) throw new InvalidOperationException("A valid recipient membership is required.");
        var recipient = await memberships.GetAsync(recipientId.Value, ct);
        if (recipient is null || recipient.OrgId != ctx.OrgId || recipient.Status != MembershipStatus.Active)
            throw new InvalidOperationException("The notification recipient is not an active member of this organization.");
        var eventType = AutomationGraphEngine.Field(node, "eventType");
        var category = AutomationGraphEngine.Field(node, "category");
        var created = await notifications.CreateAsync(ctx.OrgId, recipient.UserId,
            eventType!, category!, "automation", definition.AutomationId, null, ctx.MembershipId,
            ct, dedupeKey: $"{eventType}:automation:{execution.ExecutionId:N}:{node.Id}:{recipient.UserId:N}");
        if (created.IsFailure) throw new InvalidOperationException(created.Error!.Message);
        await uow.SaveChangesAsync(ct);
        return new { notificationId = created.Value.NotificationId };
    }

    private async Task<object> RunTaskAsync(
        MembershipContext ctx, AutomationDefinition definition, AutomationExecution execution,
        AutomationGraphNode node, IReadOnlyDictionary<string, string> vars, CancellationToken ct)
    {
        var caseText = AutomationGraphEngine.ResolveTemplate(AutomationGraphEngine.Field(node, "caseId"), vars);
        if (!Guid.TryParse(caseText, out var caseId))
            throw new InvalidOperationException("A valid case id is required for task creation.");
        var assignee = ParseGuid(AutomationGraphEngine.ResolveTemplate(
            AutomationGraphEngine.Field(node, "assigneeMembershipId"), vars));
        var title = AutomationGraphEngine.ResolveTemplate(AutomationGraphEngine.Field(node, "title"), vars);
        if (string.IsNullOrWhiteSpace(title)) title = "Automation follow-up";
        var notes = AutomationGraphEngine.ResolveTemplate(AutomationGraphEngine.Field(node, "notes"), vars);
        var priority = AutomationGraphEngine.ResolveTemplate(AutomationGraphEngine.Field(node, "priority"), vars);
        var created = await production.CreateTaskAsync(ctx, caseId,
            new TaskInput(title, string.IsNullOrWhiteSpace(notes) ? null : notes, assignee, null, null,
                string.IsNullOrWhiteSpace(priority) ? "Normal" : priority), ct);
        if (created.IsFailure) throw new InvalidOperationException(created.Error!.Message);
        return new { taskId = created.Value.TaskId, caseId };
    }

    private async Task<AutomationExecutionDetail> CancelRunningAsync(
        AutomationDefinition definition, AutomationExecution execution,
        Guid membershipId, int visited, CancellationToken ct)
    {
        execution.Status = nameof(AutomationExecutionStatus.Cancelled);
        execution.CompletedAtUtc = clock.UtcNow;
        execution.ErrorCategory = "cancelled";
        execution.ErrorMessage = "Cancellation requested; execution stopped at a safe boundary.";
        await store.UpdateExecutionAsync(execution, ct);
        await store.SaveChangesAsync(ct);
        await audit.WriteAsync(definition.OrgId, "membership", membershipId.ToString(),
            "automation.execution.cancelled", "automation-execution", execution.ExecutionId.ToString(),
            "success", detail: $"stoppedAfter={Math.Max(0, visited - 1)}", ct: ct);
        await store.SaveChangesAsync(ct);
        return await DetailAsync(definition.OrgId, execution, ct);
    }

    private async Task<AutomationExecutionDetail> DetailAsync(
        Guid orgId, AutomationExecution execution, CancellationToken ct)
    {
        var nodes = await store.ListNodeExecutionsAsync(orgId, execution.ExecutionId, ct);
        return new AutomationExecutionDetail(
            ToSummary(execution),
            nodes.Select(n => new AutomationNodeExecutionView(
                n.NodeExecutionId, n.NodeId, n.NodeType, n.NodeKey, n.Status, n.Attempt,
                n.InputJson, n.OutputJson, n.ErrorCategory, n.ErrorMessage,
                n.StartedAtUtc, n.CompletedAtUtc)).ToList(),
            execution.InputJson);
    }

    public async Task<Result<AutomationExecutionDetail>> GetExecutionAsync(
        MembershipContext ctx, Guid executionId, CancellationToken ct = default)
    {
        if (!ctx.Has("automation.read")) return Result<AutomationExecutionDetail>.Fail(Errors.Forbidden());
        var execution = await store.GetExecutionAsync(ctx.OrgId, executionId, ct);
        return execution is null
            ? Result<AutomationExecutionDetail>.Fail(Errors.NotFound("execution", executionId.ToString()))
            : Result<AutomationExecutionDetail>.Ok(await DetailAsync(ctx.OrgId, execution, ct));
    }

    public async Task<Result<List<AutomationExecutionSummary>>> ListExecutionsAsync(
        MembershipContext ctx, Guid automationId, CancellationToken ct = default)
    {
        if (!ctx.Has("automation.read")) return Result<List<AutomationExecutionSummary>>.Fail(Errors.Forbidden());
        var rows = await store.ListExecutionsAsync(ctx.OrgId, automationId, 100, ct);
        return Result<List<AutomationExecutionSummary>>.Ok(rows.Select(ToSummary).ToList());
    }

    private static AutomationExecutionSummary ToSummary(AutomationExecution e) => new(
        e.ExecutionId, e.AutomationId, e.VersionId, e.TriggerKey, e.TriggerKind, e.Status,
        e.InitiatingMembershipId, e.StartedAtUtc, e.CompletedAtUtc, e.ErrorCategory, e.ErrorMessage,
        e.CancelRequestedAtUtc);

    private static AutomationGraphNode? Next(AutomationGraph graph, string from, string? label)
    {
        var edge = graph.Edges.FirstOrDefault(e => e.From == from
            && (label is null || string.Equals(e.Label, label, StringComparison.OrdinalIgnoreCase)));
        return edge is null ? null : graph.Nodes.FirstOrDefault(n => n.Id == edge.To);
    }

    private static Guid? ParseGuid(string? value) =>
        Guid.TryParse(value, out var id) && id != Guid.Empty ? id : null;

    private static string Classify(Exception ex) => ex switch
    {
        UnauthorizedAccessException => "authorization",
        InvalidOperationException => "business-rule",
        TimeoutException => "timeout",
        OperationCanceledException => "cancelled",
        _ => "runtime"
    };
}
