// Phase 28: authoring, validation, simulation and version governance. AI
// authoring is deterministic template selection over the real catalog because
// this deployment has no generative provider. Drafts are never published or
// enabled by generation.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Automation.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Automation;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Automation;

public sealed class AutomationService(
    IAutomationStore store,
    AutomationScheduleService schedules,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Result<AutomationCatalog> GetCatalog(MembershipContext ctx)
    {
        if (!ctx.Has("automation.read")) return Result<AutomationCatalog>.Fail(Errors.Forbidden());
        return Result<AutomationCatalog>.Ok(AutomationCatalogRegistry.Snapshot());
    }

    public async Task<Result<List<AutomationDefinitionView>>> ListAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("automation.read")) return Result<List<AutomationDefinitionView>>.Fail(Errors.Forbidden());
        var rows = await store.ListDefinitionsAsync(ctx.OrgId, ct);
        return Result<List<AutomationDefinitionView>>.Ok(rows.Select(ToView).ToList());
    }

    public async Task<Result<AutomationDetailView>> GetAsync(
        MembershipContext ctx, Guid automationId, CancellationToken ct = default)
    {
        if (!ctx.Has("automation.read")) return Result<AutomationDetailView>.Fail(Errors.Forbidden());
        var definition = await store.GetDefinitionAsync(ctx.OrgId, automationId, ct);
        if (definition is null)
            return Result<AutomationDetailView>.Fail(Errors.NotFound("automation", automationId.ToString()));
        var versions = await store.ListVersionsAsync(ctx.OrgId, automationId, ct);
        var draft = versions.FirstOrDefault(v => v.Status is "Draft" or "Rejected");
        var focus = draft ?? versions.FirstOrDefault(v => v.VersionId == definition.PublishedVersionId) ?? versions.FirstOrDefault();
        var graph = focus is null ? null : AutomationGraphEngine.Deserialize(focus.GraphJson);
        var validation = focus is null ? null : AutomationGraphEngine.Validate(focus.TriggerKey, graph ?? new AutomationGraph([], []));
        return Result<AutomationDetailView>.Ok(new AutomationDetailView(
            ToView(definition), draft is null ? null : ToView(draft),
            versions.Select(ToView).ToList(), graph,
            validation?.RiskLevel ?? 0, validation?.Permissions ?? []));
    }

    public async Task<Result<AutomationDetailView>> CreateAsync(
        MembershipContext ctx, AutomationDefinitionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("automation.manage")) return Result<AutomationDetailView>.Fail(Errors.Forbidden());
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 160)
            return Result<AutomationDetailView>.Fail(Errors.Validation("Automation name must be 2-160 characters."));
        var trigger = AutomationCatalogRegistry.Trigger(input.TriggerKey);
        if (trigger is null)
            return Result<AutomationDetailView>.Fail(Errors.Validation("Unknown trigger."));
        var graph = Normalize(input.Graph, input.TriggerKey);
        var definition = new AutomationDefinition
        {
            AutomationId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            BranchId = input.BranchId,
            Name = name,
            Description = (input.Description ?? string.Empty).Trim(),
            Category = string.IsNullOrWhiteSpace(input.Category) ? "Administration" : input.Category.Trim(),
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow,
            Activation = AutomationActivation.Disabled
        };
        var version = new AutomationVersion
        {
            VersionId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            AutomationId = definition.AutomationId,
            VersionNumber = 1,
            TriggerKey = trigger.Key,
            GraphJson = AutomationGraphEngine.Serialize(graph),
            Status = nameof(AutomationVersionStatus.Draft),
            ChangeSummary = "Initial draft",
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await store.AddDefinitionAsync(definition, ct);
        await store.AddVersionAsync(version, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "automation.created", "automation", definition.AutomationId.ToString(), "success",
            detail: $"{definition.Name};trigger={trigger.Key}", ct: ct);
        await store.SaveChangesAsync(ct);
        return await GetAsync(ctx, definition.AutomationId, ct);
    }

    public async Task<Result> DeleteAsync(
        MembershipContext ctx, Guid automationId, CancellationToken ct = default)
    {
        if (!ctx.Has("automation.manage")) return Result.Fail(Errors.Forbidden());
        var definition = await store.GetDefinitionAsync(ctx.OrgId, automationId, ct);
        if (definition is null) return Result.Fail(Errors.NotFound("automation", automationId.ToString()));
        if (definition.Activation is AutomationActivation.Enabled or AutomationActivation.Retired)
            return Result.Fail(Errors.Conflict(
                $"A {definition.Activation.ToString().ToLowerInvariant()} automation cannot be deleted."));
        var versions = await store.ListVersionsAsync(ctx.OrgId, automationId, ct);
        if (definition.PublishedVersionId is not null
            || versions.Any(v => v.Status == nameof(AutomationVersionStatus.Published)))
            return Result.Fail(Errors.Conflict("An automation with a published version cannot be deleted."));
        await store.DeleteDefinitionAsync(definition, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "automation.deleted", "automation", automationId.ToString(), "success",
            detail: definition.Name, ct: ct);
        await store.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result<AutomationDetailView>> UpdateDraftAsync(
        MembershipContext ctx, Guid automationId, AutomationDraftUpdate input, CancellationToken ct = default)
    {
        if (!ctx.Has("automation.manage")) return Result<AutomationDetailView>.Fail(Errors.Forbidden());
        var definition = await store.GetDefinitionAsync(ctx.OrgId, automationId, ct);
        if (definition is null) return Result<AutomationDetailView>.Fail(Errors.NotFound("automation", automationId.ToString()));
        if (definition.Activation == AutomationActivation.Retired)
            return Result<AutomationDetailView>.Fail(Errors.Conflict("A retired automation cannot be edited."));
        var versions = await store.ListVersionsAsync(ctx.OrgId, automationId, ct);
        var version = versions.FirstOrDefault(v => v.Status is "Draft" or "Rejected");
        if (version is null)
        {
            version = new AutomationVersion
            {
                VersionId = Guid.NewGuid(), OrgId = ctx.OrgId, AutomationId = automationId,
                VersionNumber = await store.NextVersionNumberAsync(ctx.OrgId, automationId, ct),
                TriggerKey = versions.FirstOrDefault()?.TriggerKey ?? "manual.start",
                Status = nameof(AutomationVersionStatus.Draft),
                CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
            };
            await store.AddVersionAsync(version, ct);
        }
        if (!string.IsNullOrWhiteSpace(input.ExpectedRowVersion)
            && !string.Equals(input.ExpectedRowVersion, Convert.ToBase64String(version.RowVersion), StringComparison.Ordinal))
            return Result<AutomationDetailView>.Fail(Errors.Conflict(
                "This draft changed in another session. Reload before saving."));
        var trigger = versions.FirstOrDefault()?.TriggerKey ?? version.TriggerKey;
        version.GraphJson = AutomationGraphEngine.Serialize(Normalize(input.Graph, trigger));
        version.Status = nameof(AutomationVersionStatus.Draft);
        version.SubmittedAtUtc = null;
        version.DecidedAtUtc = null;
        version.DecidedByMembershipId = null;
        version.ChangeSummary = string.IsNullOrWhiteSpace(input.ChangeSummary) ? "Draft updated" : input.ChangeSummary.Trim()[..Math.Min(200, input.ChangeSummary.Trim().Length)];
        definition.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateVersionAsync(version, ct);
        await store.UpdateDefinitionAsync(definition, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "automation.draft-updated", "automation", automationId.ToString(), "success",
            detail: $"v{version.VersionNumber}", ct: ct);
        await store.SaveChangesAsync(ct);
        return await GetAsync(ctx, automationId, ct);
    }

    public async Task<Result<AutomationValidationResult>> ValidateAsync(
        MembershipContext ctx, Guid automationId, CancellationToken ct = default)
    {
        if (!ctx.Has("automation.read")) return Result<AutomationValidationResult>.Fail(Errors.Forbidden());
        var version = await DraftOrPublishedAsync(ctx.OrgId, automationId, ct);
        if (version is null) return Result<AutomationValidationResult>.Fail(Errors.NotFound("automation", automationId.ToString()));
        var graph = AutomationGraphEngine.Deserialize(version.GraphJson) ?? new AutomationGraph([], []);
        var result = AutomationGraphEngine.Validate(version.TriggerKey, graph);
        version.ValidationJson = JsonSerializer.Serialize(result, Json);
        if (version.Status == nameof(AutomationVersionStatus.Draft))
        {
            await store.UpdateVersionAsync(version, ct);
            await store.SaveChangesAsync(ct);
        }
        return Result<AutomationValidationResult>.Ok(result);
    }

    public async Task<Result<AutomationSimulationResult>> SimulateAsync(
        MembershipContext ctx, Guid automationId, AutomationSimulationRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has("automation.read")) return Result<AutomationSimulationResult>.Fail(Errors.Forbidden());
        var version = await DraftOrPublishedAsync(ctx.OrgId, automationId, ct);
        if (version is null) return Result<AutomationSimulationResult>.Fail(Errors.NotFound("automation", automationId.ToString()));
        var graph = AutomationGraphEngine.Deserialize(version.GraphJson) ?? new AutomationGraph([], []);
        var validation = AutomationGraphEngine.Validate(version.TriggerKey, graph);
        if (!validation.Valid)
            return Result<AutomationSimulationResult>.Fail(Errors.Validation(
                "The automation graph is invalid. Fix validation errors before simulation."));
        var vars = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["event.action"] = request.EventAction ?? string.Empty,
            ["event.resourceId"] = request.ResourceId?.ToString() ?? string.Empty,
            ["event.detail"] = request.Detail ?? string.Empty,
            ["execution.id"] = "simulation",
            ["actor.membershipId"] = ctx.MembershipId.ToString()
        };
        var steps = new List<AutomationSimulationStep>();
        var current = graph.Nodes.First(n => n.Type == "trigger");
        var warnings = new List<string>();
        var visited = 0;
        while (current is not null && visited++ < AutomationGraphEngine.MaxNodes)
        {
            if (current.Type == "trigger")
                steps.Add(new(current.Id, current.Type, current.Key, "succeeded", "Trigger payload accepted."));
            else if (current.Type == "condition")
            {
                var field = AutomationGraphEngine.Field(current, "field");
                var op = AutomationGraphEngine.Field(current, "operator");
                var expected = AutomationGraphEngine.Field(current, "value");
                var result = AutomationGraphEngine.Evaluate(field, op, expected, vars);
                steps.Add(new(current.Id, current.Type, current.Key, "succeeded",
                    $"{field} {op} {(string.IsNullOrEmpty(expected) ? "(empty)" : expected)} -> {result}"));
                current = Next(graph, current.Id, result ? "true" : "false");
                continue;
            }
            else if (current.Type == "action")
            {
                var action = AutomationCatalogRegistry.Action(AutomationGraphEngine.Field(current, "actionKey"));
                steps.Add(new(current.Id, current.Type, current.Key, "planned",
                    action is null ? "Unknown action" : $"{action.Name} — preview only; no side effect."));
            }
            else if (current.Type == "end")
            {
                steps.Add(new(current.Id, current.Type, null, "succeeded", "End reached."));
                current = null;
                continue;
            }
            current = Next(graph, current.Id, null);
        }
        var resultView = new AutomationSimulationResult(true, version.TriggerKey, steps,
            warnings, "deterministic-simulation-v1", SideEffects: false);
        version.SimulationJson = JsonSerializer.Serialize(resultView, Json);
        if (version.Status == nameof(AutomationVersionStatus.Draft))
        {
            await store.UpdateVersionAsync(version, ct);
            await store.SaveChangesAsync(ct);
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "automation.simulated", "automation", automationId.ToString(), "success",
            detail: $"v{version.VersionNumber};steps={steps.Count};sideEffects=false", ct: ct);
        await store.SaveChangesAsync(ct);
        return Result<AutomationSimulationResult>.Ok(resultView);
    }

    public async Task<Result<AutomationDetailView>> SubmitAsync(
        MembershipContext ctx, Guid automationId, CancellationToken ct = default)
    {
        if (!ctx.Has("automation.manage")) return Result<AutomationDetailView>.Fail(Errors.Forbidden());
        var definition = await store.GetDefinitionAsync(ctx.OrgId, automationId, ct);
        if (definition is null) return Result<AutomationDetailView>.Fail(Errors.NotFound("automation", automationId.ToString()));
        var versions = await store.ListVersionsAsync(ctx.OrgId, automationId, ct);
        var version = versions.FirstOrDefault(v => v.Status is "Draft" or "Rejected");
        if (version is null) return Result<AutomationDetailView>.Fail(Errors.Conflict("No editable draft exists."));
        var graph = AutomationGraphEngine.Deserialize(version.GraphJson) ?? new AutomationGraph([], []);
        var validation = AutomationGraphEngine.Validate(version.TriggerKey, graph);
        if (!validation.Valid)
            return Result<AutomationDetailView>.Fail(Errors.Validation("Fix validation errors before review."));
        version.Status = nameof(AutomationVersionStatus.InReview);
        version.SubmittedAtUtc = clock.UtcNow;
        version.ValidationJson = JsonSerializer.Serialize(validation, Json);
        await store.UpdateVersionAsync(version, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "automation.submitted", "automation", automationId.ToString(), "success",
            detail: $"v{version.VersionNumber};risk={validation.RiskLevel}", ct: ct);
        await store.SaveChangesAsync(ct);
        return await GetAsync(ctx, automationId, ct);
    }

    public async Task<Result<AutomationDetailView>> DecideAsync(
        MembershipContext ctx, Guid automationId, Guid versionId, AutomationDecisionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("automation.approve-gate")) return Result<AutomationDetailView>.Fail(Errors.Forbidden());
        var version = await store.GetVersionAsync(ctx.OrgId, versionId, ct);
        if (version is null || version.AutomationId != automationId)
            return Result<AutomationDetailView>.Fail(Errors.NotFound("version", versionId.ToString()));
        if (version.Status != nameof(AutomationVersionStatus.InReview))
            return Result<AutomationDetailView>.Fail(Errors.Conflict("Only a version in review can be decided."));
        var decision = (input.Decision ?? string.Empty).Trim();
        if (decision is not ("Approve" or "Reject"))
            return Result<AutomationDetailView>.Fail(Errors.Validation("Decision must be Approve or Reject."));
        if (decision == "Reject" && string.IsNullOrWhiteSpace(input.Note))
            return Result<AutomationDetailView>.Fail(Errors.Validation("A rejection note is required."));
        version.Status = decision == "Approve"
            ? nameof(AutomationVersionStatus.Approved) : nameof(AutomationVersionStatus.Rejected);
        version.DecidedByMembershipId = ctx.MembershipId;
        version.DecidedAtUtc = clock.UtcNow;
        await store.AddApprovalAsync(new AutomationApproval
        {
            ApprovalId = Guid.NewGuid(), OrgId = ctx.OrgId, AutomationId = automationId,
            VersionId = versionId, Decision = decision, ReviewerMembershipId = ctx.MembershipId,
            Note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim()[..Math.Min(1000, input.Note.Trim().Length)],
            CreatedAtUtc = clock.UtcNow
        }, ct);
        await store.UpdateVersionAsync(version, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "automation.review-decided", "automation", automationId.ToString(), "success",
            detail: $"v{version.VersionNumber};decision={decision}", ct: ct);
        await store.SaveChangesAsync(ct);
        return await GetAsync(ctx, automationId, ct);
    }

    public async Task<Result<AutomationDetailView>> PublishAsync(
        MembershipContext ctx, Guid automationId, Guid versionId, CancellationToken ct = default)
    {
        if (!ctx.Has("automation.manage")) return Result<AutomationDetailView>.Fail(Errors.Forbidden());
        var definition = await store.GetDefinitionAsync(ctx.OrgId, automationId, ct);
        if (definition is null) return Result<AutomationDetailView>.Fail(Errors.NotFound("automation", automationId.ToString()));
        var version = await store.GetVersionAsync(ctx.OrgId, versionId, ct);
        if (version is null || version.AutomationId != automationId)
            return Result<AutomationDetailView>.Fail(Errors.NotFound("version", versionId.ToString()));
        if (version.Status != nameof(AutomationVersionStatus.Approved))
            return Result<AutomationDetailView>.Fail(Errors.Conflict("Only an approved version can be published."));
        var graph = AutomationGraphEngine.Deserialize(version.GraphJson) ?? new AutomationGraph([], []);
        var validation = AutomationGraphEngine.Validate(version.TriggerKey, graph);
        if (!validation.Valid)
            return Result<AutomationDetailView>.Fail(Errors.Conflict("The graph no longer validates."));
        version.Status = nameof(AutomationVersionStatus.Published);
        version.PublishedAtUtc = clock.UtcNow;
        definition.PublishedVersionId = versionId;
        definition.Activation = AutomationActivation.Disabled;
        definition.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateVersionAsync(version, ct);
        await store.UpdateDefinitionAsync(definition, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "automation.published", "automation", automationId.ToString(), "success",
            detail: $"v{version.VersionNumber}", ct: ct);
        await store.SaveChangesAsync(ct);
        return await GetAsync(ctx, automationId, ct);
    }

    public async Task<Result<AutomationDetailView>> SetActivationAsync(
        MembershipContext ctx, Guid automationId, string action, CancellationToken ct = default)
    {
        if (action is "retire")
        {
            if (!ctx.Has("automation.disable")) return Result<AutomationDetailView>.Fail(Errors.Forbidden());
        }
        else if (!ctx.Has("automation.manage")) return Result<AutomationDetailView>.Fail(Errors.Forbidden());
        var definition = await store.GetDefinitionAsync(ctx.OrgId, automationId, ct);
        if (definition is null) return Result<AutomationDetailView>.Fail(Errors.NotFound("automation", automationId.ToString()));
        if (definition.PublishedVersionId is null)
            return Result<AutomationDetailView>.Fail(Errors.Conflict("Publish an approved version first."));
        definition.Activation = action switch
        {
            "enable" => AutomationActivation.Enabled,
            "pause" => AutomationActivation.Paused,
            "resume" => AutomationActivation.Enabled,
            "disable" => AutomationActivation.Disabled,
            "retire" => AutomationActivation.Retired,
            _ => definition.Activation
        };
        if (action is "retire") definition.Activation = AutomationActivation.Retired;
        definition.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateDefinitionAsync(definition, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            $"automation.{action}", "automation", automationId.ToString(), "success",
            detail: definition.Activation.ToString(), ct: ct);
        await store.SaveChangesAsync(ct);
        if (action is "enable" or "resume" or "pause" or "disable" or "retire")
        {
            var version = await store.GetVersionAsync(ctx.OrgId, definition.PublishedVersionId!.Value, ct);
            if (version is not null)
                await schedules.EnsureAsync(ctx.OrgId, automationId, version,
                    action is "enable" or "resume", ct);
        }
        return await GetAsync(ctx, automationId, ct);
    }

    public Result<AutomationGeneratedDraft> GenerateDraft(MembershipContext ctx, AutomationDraftRequest request)
    {
        if (!ctx.Has("automation.manage"))
            return Result<AutomationGeneratedDraft>.Fail(Errors.Forbidden());
        var prompt = (request.Prompt ?? string.Empty).Trim();
        if (prompt.Length is < 10 or > 1000)
            return Result<AutomationGeneratedDraft>.Fail(Errors.Validation("Describe the automation in 10-1000 characters."));
        var q = prompt.ToLowerInvariant();
        var triggerKey = q.Contains("new case") || q.Contains("case is created") || q.Contains("case created")
            ? "case.created"
            : q.Contains("nonconformance") || q.Contains("ncr")
                ? "quality.ncr.created"
                : q.Contains("document") && q.Contains("upload")
                    ? "document.uploaded"
                    : q.Contains("daily") || q.Contains("every day")
                        ? "schedule.daily"
                        : "manual.start";
        var actionKey = q.Contains("task") ? "task.create" : "notification.send";
        var trigger = AutomationCatalogRegistry.Trigger(triggerKey)!;
        var action = AutomationCatalogRegistry.Action(actionKey)!;
        var triggerNode = new AutomationGraphNode("trigger", "trigger", triggerKey,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["triggerKey"] = triggerKey,
                ["time"] = triggerKey.StartsWith("schedule", StringComparison.Ordinal) ? "09:00" : string.Empty,
                ["timezone"] = triggerKey.StartsWith("schedule", StringComparison.Ordinal) ? "UTC" : string.Empty
            }, 24, 120);
        var actionConfig = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["actionKey"] = actionKey,
            ["template"] = actionKey == "notification.send"
                ? "Review requested for {{event.action}} {{event.resourceId}}"
                : "Automation task"
        };
        if (actionKey == "task.create")
        {
            actionConfig["caseId"] = "{{event.resourceId}}";
            actionConfig["title"] = "Automation follow-up";
            actionConfig["priority"] = "Normal";
        }
        var actionNode = new AutomationGraphNode("action-1", "action", actionKey,
            actionConfig, 230, 120);
        var endNode = new AutomationGraphNode("end", "end", null,
            new Dictionary<string, string>(), 440, 120);
        var graph = new AutomationGraph(
            [triggerNode, actionNode, endNode],
            [
                new("e1", "trigger", "action-1", null),
                new("e2", "action-1", "end", null)
            ]);
        var missing = new List<string>();
        if (actionKey == "notification.send")
        {
            missing.Add("recipientMembershipId");
            missing.Add("eventType");
            missing.Add("category");
        }
        var warnings = new List<string>
        {
            "Generated by deterministic keyword templates over the registered catalog.",
            "No LLM is configured; every proposed node resolves to a real trigger/action key."
        };
        return Result<AutomationGeneratedDraft>.Ok(new AutomationGeneratedDraft(
            $"Draft: {prompt[..Math.Min(70, prompt.Length)]}",
            prompt, trigger.Key, graph, missing, warnings,
            "deterministic-template-v1", Generative: false,
            $"When {trigger.Name.ToLowerInvariant()}, run {action.Name.ToLowerInvariant()}. "
            + "This is an editable draft; review, validate, simulate and approve it before publication."));
    }

    public async Task<Result<AutomationVersionComparison>> CompareAsync(
        MembershipContext ctx, Guid automationId, Guid leftVersionId, Guid rightVersionId, CancellationToken ct = default)
    {
        if (!ctx.Has("automation.read")) return Result<AutomationVersionComparison>.Fail(Errors.Forbidden());
        var left = await store.GetVersionAsync(ctx.OrgId, leftVersionId, ct);
        var right = await store.GetVersionAsync(ctx.OrgId, rightVersionId, ct);
        if (left is null || right is null || left.AutomationId != automationId || right.AutomationId != automationId)
            return Result<AutomationVersionComparison>.Fail(Errors.NotFound("version", leftVersionId.ToString()));
        var changes = new List<string>();
        if (left.TriggerKey != right.TriggerKey)
            changes.Add($"Trigger: {left.TriggerKey} -> {right.TriggerKey}");
        var lg = AutomationGraphEngine.Deserialize(left.GraphJson) ?? new AutomationGraph([], []);
        var rg = AutomationGraphEngine.Deserialize(right.GraphJson) ?? new AutomationGraph([], []);
        var ln = lg.Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        var rn = rg.Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        foreach (var id in ln.Keys.Except(rn.Keys)) changes.Add($"Removed node {id}");
        foreach (var id in rn.Keys.Except(ln.Keys)) changes.Add($"Added node {id} ({rn[id].Type}:{rn[id].Key})");
        foreach (var id in ln.Keys.Intersect(rn.Keys))
        {
            if (JsonSerializer.Serialize(ln[id].Config) != JsonSerializer.Serialize(rn[id].Config))
                changes.Add($"Changed configuration of {id}");
        }
        return Result<AutomationVersionComparison>.Ok(new AutomationVersionComparison(
            leftVersionId, rightVersionId, changes, true));
    }

    private async Task<AutomationVersion?> DraftOrPublishedAsync(Guid orgId, Guid automationId, CancellationToken ct)
    {
        var definition = await store.GetDefinitionAsync(orgId, automationId, ct);
        if (definition is null) return null;
        var versions = await store.ListVersionsAsync(orgId, automationId, ct);
        return versions.FirstOrDefault(v => v.Status is "Draft" or "Rejected")
            ?? versions.FirstOrDefault(v => v.VersionId == definition.PublishedVersionId)
            ?? versions.FirstOrDefault();
    }

    private static AutomationGraph Normalize(AutomationGraph graph, string triggerKey)
    {
        var nodes = graph.Nodes.Select(n => n.Type == "trigger"
            ? n with { Key = triggerKey, Config = new Dictionary<string, string>(n.Config, StringComparer.Ordinal) { ["triggerKey"] = triggerKey } }
            : n).ToList();
        return new AutomationGraph(nodes, graph.Edges);
    }

    private static AutomationGraphNode? Next(AutomationGraph graph, string from, string? label)
    {
        var edge = graph.Edges.FirstOrDefault(e => e.From == from
            && (label is null || string.Equals(e.Label, label, StringComparison.OrdinalIgnoreCase)));
        return edge is null ? null : graph.Nodes.FirstOrDefault(n => n.Id == edge.To);
    }

    private static AutomationDefinitionView ToView(AutomationDefinition d) => new(
        d.AutomationId, d.Name, d.Description, d.Category, d.BranchId, d.Activation.ToString(),
        d.PublishedVersionId, d.CreatedByMembershipId, d.CreatedAtUtc, d.UpdatedAtUtc,
        Convert.ToBase64String(d.RowVersion));

    private static AutomationVersionView ToView(AutomationVersion v) => new(
        v.VersionId, v.VersionNumber, v.TriggerKey, v.Status, v.ValidationJson, v.SimulationJson,
        v.ChangeSummary, v.CreatedByMembershipId, v.CreatedAtUtc, v.SubmittedAtUtc,
        v.DecidedByMembershipId, v.DecidedAtUtc, v.PublishedAtUtc,
        Convert.ToBase64String(v.RowVersion));
}
