// Authoring side of the configurable workflow engine:
// definitions -> immutable published versions -> editable draft graph.
// Every guard is server-side; foreign ids are blind 404s via the tenant filter
// plus explicit OrgId comparisons.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Workflows;
using DentalLab.Application.Workflows.Engine.Ports;

namespace DentalLab.Application.Workflows.Engine;

public sealed partial class WorkflowEngineService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IWorkflowStore _store;
    private readonly IOrganizationStore _orgs;
    private readonly IUnitOfWork _uow;
    private readonly IAuditWriter _audit;
    private readonly IClock _clock;
    private readonly NotificationService _notifications;

    public WorkflowEngineService(
        IWorkflowStore store,
        IOrganizationStore orgs,
        IUnitOfWork uow,
        IAuditWriter audit,
        IClock clock,
        NotificationService notifications)
    {
        _store = store;
        _orgs = orgs;
        _uow = uow;
        _audit = audit;
        _clock = clock;
        _notifications = notifications;
    }

    // ------------------------------------------------------------------ list/get

    public async Task<Result<List<WorkflowDefinitionView>>> ListAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("workflow.read")) return Result<List<WorkflowDefinitionView>>.Fail(Errors.Forbidden());
        var definitions = await _store.ListDefinitionsAsync(ctx.OrgId, ct);
        var result = new List<WorkflowDefinitionView>(definitions.Count);
        foreach (var definition in definitions)
        {
            var versions = await _store.ListVersionsAsync(ctx.OrgId, definition.WorkflowDefinitionId, ct);
            result.Add(ToView(definition, versions));
        }
        return Result<List<WorkflowDefinitionView>>.Ok(result);
    }

    public async Task<Result<WorkflowDefinitionDetail>> GetAsync(
        MembershipContext ctx, Guid definitionId, CancellationToken ct = default)
    {
        if (!ctx.Has("workflow.read"))
            return Result<WorkflowDefinitionDetail>.Fail(Errors.Forbidden());
        var definition = await _store.GetDefinitionAsync(ctx.OrgId, definitionId, ct);
        if (definition is null)
            return Result<WorkflowDefinitionDetail>.Fail(Errors.NotFound("workflow-definition", definitionId.ToString()));

        var versions = await _store.ListVersionsAsync(ctx.OrgId, definitionId, ct);
        var draft = versions.FirstOrDefault(v => v.Status == WorkflowVersionStatus.Draft);
        var focus = draft
            ?? versions.FirstOrDefault(v => v.WorkflowVersionId == definition.PublishedVersionId)
            ?? versions.FirstOrDefault();

        IReadOnlyList<WorkflowStage> stages = [];
        IReadOnlyList<WorkflowTransition> transitions = [];
        var errors = new List<string>();
        if (focus is not null)
        {
            stages = await _store.ListStagesAsync(ctx.OrgId, focus.WorkflowVersionId, ct);
            transitions = await _store.ListTransitionsAsync(ctx.OrgId, focus.WorkflowVersionId, ct);
            if (focus.Status == WorkflowVersionStatus.Draft)
                errors = ValidateGraph(stages, transitions);
        }

        var members = await _store.ListMembersAsync(ctx.OrgId, null, ct);
        var roles = await _store.ListRolesAsync(ctx.OrgId, ct);
        var units = await _store.ListUnitsAsync(ctx.OrgId, ct);
        var memberNames = members.ToDictionary(m => m.MembershipId, m => m.DisplayName);
        var roleNames = roles.ToDictionary(r => r.RoleId, r => r.Name);
        var unitNames = units.ToDictionary(u => u.OrgUnitId, u => u.Name);

        return Result<WorkflowDefinitionDetail>.Ok(new WorkflowDefinitionDetail(
            ToView(definition, versions),
            draft is null ? null : ToView(draft),
            versions.Select(ToView).ToList(),
            stages.OrderBy(s => s.SortOrder).Select(s => ToStageView(s, memberNames, roleNames, unitNames)).ToList(),
            transitions.OrderBy(t => t.SortOrder).Select(ToTransitionView).ToList(),
            errors));
    }

    // ------------------------------------------------------------------ create

    public async Task<Result<WorkflowDefinitionDetail>> CreateAsync(
        MembershipContext ctx, WorkflowDefinitionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("workflow.manage"))
            return Result<WorkflowDefinitionDetail>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<WorkflowDefinitionDetail>.Fail(writable.Error);

        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 160)
            return Result<WorkflowDefinitionDetail>.Fail(Errors.Validation("Workflow name must be 2-160 characters."));
        if (await _store.DefinitionNameExistsAsync(ctx.OrgId, name, null, ct))
            return Result<WorkflowDefinitionDetail>.Fail(Errors.Conflict("A workflow with this name already exists."));

        var now = _clock.UtcNow;
        var definition = new WorkflowDefinition
        {
            WorkflowDefinitionId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Name = name,
            Description = TrimOrNull(input.Description, 2000),
            Category = string.IsNullOrWhiteSpace(input.Category) ? "General" : input.Category.Trim()[..Math.Min(64, input.Category.Trim().Length)],
            IsActive = true,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        var version = new WorkflowVersion
        {
            WorkflowVersionId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            WorkflowDefinitionId = definition.WorkflowDefinitionId,
            VersionNumber = 1,
            Status = WorkflowVersionStatus.Draft,
            ChangeSummary = "Initial draft",
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now
        };
        await _store.AddDefinitionAsync(definition, ct);
        await _store.AddVersionAsync(version, ct);

        var start = NewStage(version, "start", "Start", WorkflowStageType.Start, 0, 120, 40);
        var task = NewStage(version, "process", "Process", WorkflowStageType.Task, 1, 320, 40);
        var end = NewStage(version, "end", "End", WorkflowStageType.End, 2, 520, 40);
        await _store.ReplaceGraphAsync(ctx.OrgId, version.WorkflowVersionId,
        [
            start, task, end
        ],
        [
            NewTransition(version, start, task, WorkflowTransitionOutcome.Complete, "Start", 0),
            NewTransition(version, task, end, WorkflowTransitionOutcome.Complete, "Done", 1)
        ], ct);

        await _audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "workflow.created", "workflow-definition", definition.WorkflowDefinitionId.ToString(),
            "success", detail: name, ct: ct);
        await _uow.SaveChangesAsync(ct);
        return await GetAsync(ctx, definition.WorkflowDefinitionId, ct);
    }

    // ------------------------------------------------------------------ draft

    public async Task<Result<WorkflowDefinitionDetail>> UpdateDraftAsync(
        MembershipContext ctx, Guid definitionId, WorkflowDraftInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("workflow.manage"))
            return Result<WorkflowDefinitionDetail>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<WorkflowDefinitionDetail>.Fail(writable.Error);

        var definition = await _store.GetDefinitionAsync(ctx.OrgId, definitionId, ct);
        if (definition is null)
            return Result<WorkflowDefinitionDetail>.Fail(Errors.NotFound("workflow-definition", definitionId.ToString()));

        var versions = await _store.ListVersionsAsync(ctx.OrgId, definitionId, ct);
        var draft = versions.FirstOrDefault(v => v.Status == WorkflowVersionStatus.Draft);
        var cloned = false;
        if (draft is null)
        {
            var published = versions.FirstOrDefault(v => v.Status == WorkflowVersionStatus.Published)
                ?? versions.OrderByDescending(v => v.VersionNumber).FirstOrDefault();
            draft = new WorkflowVersion
            {
                WorkflowVersionId = Guid.NewGuid(),
                OrgId = ctx.OrgId,
                WorkflowDefinitionId = definitionId,
                VersionNumber = (versions.Count == 0 ? 0 : versions.Max(v => v.VersionNumber)) + 1,
                Status = WorkflowVersionStatus.Draft,
                ChangeSummary = "New draft from published version",
                CreatedByMembershipId = ctx.MembershipId,
                CreatedAtUtc = _clock.UtcNow
            };
            await _store.AddVersionAsync(draft, ct);
            cloned = true;

            if (published is not null)
            {
                var oldStages = await _store.ListStagesAsync(ctx.OrgId, published.WorkflowVersionId, ct);
                var oldTransitions = await _store.ListTransitionsAsync(ctx.OrgId, published.WorkflowVersionId, ct);
                var map = oldStages.ToDictionary(
                    s => s.WorkflowStageId,
                    s => new WorkflowStage
                    {
                        WorkflowStageId = Guid.NewGuid(),
                        OrgId = ctx.OrgId,
                        WorkflowVersionId = draft.WorkflowVersionId,
                        StageKey = s.StageKey,
                        Name = s.Name,
                        Description = s.Description,
                        StageType = s.StageType,
                        SortOrder = s.SortOrder,
                        PositionX = s.PositionX,
                        PositionY = s.PositionY,
                        AssignmentMode = s.AssignmentMode,
                        AssigneeMembershipId = s.AssigneeMembershipId,
                        AssigneeRoleId = s.AssigneeRoleId,
                        AssigneeOrgUnitId = s.AssigneeOrgUnitId,
                        DueHours = s.DueHours,
                        Priority = s.Priority,
                        AllowReturn = s.AllowReturn,
                        FormSchemaJson = s.FormSchemaJson,
                        ChecklistJson = s.ChecklistJson
                    });
                await _store.ReplaceGraphAsync(ctx.OrgId, draft.WorkflowVersionId,
                    map.Values.ToList(),
                    oldTransitions.Select(t => new WorkflowTransition
                    {
                        WorkflowTransitionId = Guid.NewGuid(),
                        OrgId = ctx.OrgId,
                        WorkflowVersionId = draft.WorkflowVersionId,
                        FromStageId = map[t.FromStageId].WorkflowStageId,
                        ToStageId = map[t.ToStageId].WorkflowStageId,
                        Label = t.Label,
                        Outcome = t.Outcome,
                        ConditionJson = t.ConditionJson,
                        SortOrder = t.SortOrder
                    }).ToList(), ct);
                // Commit the cloned graph before the edit below re-reads it:
                // ReplaceGraphAsync diffs against persisted rows, so without an
                // intermediate save the second replace would not see the clone
                // and would insert duplicate stage keys (unique index → 409).
                await _uow.SaveChangesAsync(ct);
            }
        }

        var normalized = NormalizeGraph(input);
        if (normalized.Errors.Count > 0)
            return Result<WorkflowDefinitionDetail>.Fail(Errors.Validation(string.Join(" · ", normalized.Errors)));

        // A graph save must not destroy a version that instances already pin.
        if (draft.Status != WorkflowVersionStatus.Draft)
            return Result<WorkflowDefinitionDetail>.Fail(Errors.Conflict("Only a draft version can be edited."));

        await _store.ReplaceGraphAsync(ctx.OrgId, draft.WorkflowVersionId,
            normalized.Stages, normalized.Transitions, ct);
        if (!cloned)
        {
            draft.ChangeSummary = TrimOrNull(input.ChangeSummary, 400) ?? "Draft updated";
            await _store.UpdateVersionAsync(draft, ct);
        }
        definition.UpdatedAtUtc = _clock.UtcNow;
        await _store.UpdateDefinitionAsync(definition, ct);
        await _audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "workflow.draft-updated", "workflow-definition", definitionId.ToString(), "success",
            detail: $"v{draft.VersionNumber}", ct: ct);
        await _uow.SaveChangesAsync(ct);
        return await GetAsync(ctx, definitionId, ct);
    }

    public async Task<Result<WorkflowValidationResult>> ValidateAsync(
        MembershipContext ctx, Guid definitionId, CancellationToken ct = default)
    {
        if (!ctx.Has("workflow.read"))
            return Result<WorkflowValidationResult>.Fail(Errors.Forbidden());
        var definition = await _store.GetDefinitionAsync(ctx.OrgId, definitionId, ct);
        if (definition is null)
            return Result<WorkflowValidationResult>.Fail(Errors.NotFound("workflow-definition", definitionId.ToString()));
        var versions = await _store.ListVersionsAsync(ctx.OrgId, definitionId, ct);
        var focus = versions.FirstOrDefault(v => v.Status == WorkflowVersionStatus.Draft)
            ?? versions.FirstOrDefault(v => v.WorkflowVersionId == definition.PublishedVersionId);
        if (focus is null)
            return Result<WorkflowValidationResult>.Fail(Errors.NotFound("workflow-version", definitionId.ToString()));
        var stages = await _store.ListStagesAsync(ctx.OrgId, focus.WorkflowVersionId, ct);
        var transitions = await _store.ListTransitionsAsync(ctx.OrgId, focus.WorkflowVersionId, ct);
        var errors = ValidateGraph(stages, transitions);
        return Result<WorkflowValidationResult>.Ok(new WorkflowValidationResult(errors.Count == 0, errors));
    }

    public async Task<Result<WorkflowDefinitionDetail>> PublishAsync(
        MembershipContext ctx, Guid definitionId, string? changeSummary, CancellationToken ct = default)
    {
        if (!ctx.Has("workflow.publish"))
            return Result<WorkflowDefinitionDetail>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<WorkflowDefinitionDetail>.Fail(writable.Error);

        var definition = await _store.GetDefinitionAsync(ctx.OrgId, definitionId, ct);
        if (definition is null)
            return Result<WorkflowDefinitionDetail>.Fail(Errors.NotFound("workflow-definition", definitionId.ToString()));
        var versions = await _store.ListVersionsAsync(ctx.OrgId, definitionId, ct);
        var draft = versions.FirstOrDefault(v => v.Status == WorkflowVersionStatus.Draft);
        if (draft is null)
            return Result<WorkflowDefinitionDetail>.Fail(Errors.Conflict("There is no draft to publish."));
        var stages = await _store.ListStagesAsync(ctx.OrgId, draft.WorkflowVersionId, ct);
        var transitions = await _store.ListTransitionsAsync(ctx.OrgId, draft.WorkflowVersionId, ct);
        var errors = ValidateGraph(stages, transitions);
        if (errors.Count > 0)
            return Result<WorkflowDefinitionDetail>.Fail(Errors.Validation(string.Join(" · ", errors)));

        await _store.ArchivePublishedVersionsAsync(ctx.OrgId, definitionId, draft.WorkflowVersionId, ct);
        draft.Status = WorkflowVersionStatus.Published;
        draft.PublishedAtUtc = _clock.UtcNow;
        draft.PublishedByMembershipId = ctx.MembershipId;
        if (!string.IsNullOrWhiteSpace(changeSummary))
            draft.ChangeSummary = changeSummary.Trim()[..Math.Min(400, changeSummary.Trim().Length)];
        await _store.UpdateVersionAsync(draft, ct);
        definition.PublishedVersionId = draft.WorkflowVersionId;
        definition.UpdatedAtUtc = _clock.UtcNow;
        await _store.UpdateDefinitionAsync(definition, ct);
        await _audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "workflow.published", "workflow-definition", definitionId.ToString(), "success",
            detail: $"v{draft.VersionNumber}", ct: ct);
        await _uow.SaveChangesAsync(ct);
        return await GetAsync(ctx, definitionId, ct);
    }

    // ------------------------------------------------------------------ helpers

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await _orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static WorkflowDefinitionView ToView(
        WorkflowDefinition definition, IReadOnlyList<WorkflowVersion> versions)
    {
        var published = versions.FirstOrDefault(v => v.WorkflowVersionId == definition.PublishedVersionId)
            ?? versions.FirstOrDefault(v => v.Status == WorkflowVersionStatus.Published);
        var draft = versions.FirstOrDefault(v => v.Status == WorkflowVersionStatus.Draft);
        return new WorkflowDefinitionView(
            definition.WorkflowDefinitionId, definition.Name, definition.Description,
            definition.Category, definition.IsActive, definition.PublishedVersionId,
            published?.VersionNumber, draft?.WorkflowVersionId, draft?.VersionNumber,
            versions.Count, definition.UpdatedAtUtc);
    }

    private static WorkflowVersionView ToView(WorkflowVersion version) => new(
        version.WorkflowVersionId, version.VersionNumber, version.Status.ToString(),
        version.ChangeSummary, version.CreatedAtUtc, version.PublishedAtUtc);

    private static WorkflowStageView ToStageView(
        WorkflowStage stage, IReadOnlyDictionary<Guid, string> memberNames,
        IReadOnlyDictionary<Guid, string> roleNames, IReadOnlyDictionary<Guid, string> unitNames) => new(
        stage.WorkflowStageId, stage.StageKey, stage.Name, stage.Description,
        stage.StageType.ToString(), stage.SortOrder, stage.PositionX, stage.PositionY,
        stage.AssignmentMode.ToString(), stage.AssigneeMembershipId,
        stage.AssigneeMembershipId is { } m && memberNames.TryGetValue(m, out var mn) ? mn : null,
        stage.AssigneeRoleId,
        stage.AssigneeRoleId is { } r && roleNames.TryGetValue(r, out var rn) ? rn : null,
        stage.AssigneeOrgUnitId,
        stage.AssigneeOrgUnitId is { } u && unitNames.TryGetValue(u, out var un) ? un : null,
        stage.DueHours, stage.Priority.ToString(), stage.AllowReturn,
        ParseFormFields(stage.FormSchemaJson), ParseChecklist(stage.ChecklistJson));

    private static WorkflowTransitionView ToTransitionView(WorkflowTransition t) => new(
        t.WorkflowTransitionId, t.FromStageId, t.ToStageId, t.Label, t.Outcome.ToString(),
        ParseConditions(t.ConditionJson), t.SortOrder);

    internal static IReadOnlyList<WorkflowFormFieldView> ParseFormFields(string json)
    {
        try
        {
            var rows = JsonSerializer.Deserialize<List<WorkflowFormFieldInput>>(json, Json) ?? [];
            return rows.Where(r => !string.IsNullOrWhiteSpace(r.Key))
                .Select(r => new WorkflowFormFieldView(
                    r.Key.Trim(), string.IsNullOrWhiteSpace(r.Label) ? r.Key.Trim() : r.Label.Trim(),
                    string.IsNullOrWhiteSpace(r.Type) ? "text" : r.Type.Trim(),
                    r.Required, r.Options ?? []))
                .ToList();
        }
        catch (JsonException) { return []; }
    }

    internal static IReadOnlyList<WorkflowChecklistItemView> ParseChecklist(string json)
    {
        try
        {
            var rows = JsonSerializer.Deserialize<List<WorkflowChecklistItemInput>>(json, Json) ?? [];
            return rows.Where(r => !string.IsNullOrWhiteSpace(r.Key))
                .Select(r => new WorkflowChecklistItemView(
                    r.Key.Trim(), string.IsNullOrWhiteSpace(r.Label) ? r.Key.Trim() : r.Label.Trim(), r.Required))
                .ToList();
        }
        catch (JsonException) { return []; }
    }

    internal static IReadOnlyList<WorkflowConditionView> ParseConditions(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            var rows = JsonSerializer.Deserialize<List<WorkflowConditionInput>>(json, Json) ?? [];
            return rows.Select(r => new WorkflowConditionView(r.Field, r.Operator, r.Value)).ToList();
        }
        catch (JsonException) { return []; }
    }

    private static string? TrimOrNull(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed[..Math.Min(max, trimmed.Length)];
    }

    private static WorkflowStage NewStage(
        WorkflowVersion version, string key, string name, WorkflowStageType type,
        int order, double x, double y) => new()
    {
        WorkflowStageId = Guid.NewGuid(),
        OrgId = version.OrgId,
        WorkflowVersionId = version.WorkflowVersionId,
        StageKey = key,
        Name = name,
        StageType = type,
        SortOrder = order,
        PositionX = x,
        PositionY = y
    };

    private static WorkflowTransition NewTransition(
        WorkflowVersion version, WorkflowStage from, WorkflowStage to,
        WorkflowTransitionOutcome outcome, string? label, int order) => new()
    {
        WorkflowTransitionId = Guid.NewGuid(),
        OrgId = version.OrgId,
        WorkflowVersionId = version.WorkflowVersionId,
        FromStageId = from.WorkflowStageId,
        ToStageId = to.WorkflowStageId,
        Outcome = outcome,
        Label = label,
        SortOrder = order
    };

    private sealed record NormalizedGraph(
        List<WorkflowStage> Stages, List<WorkflowTransition> Transitions, List<string> Errors);

    private NormalizedGraph NormalizeGraph(WorkflowDraftInput input)
    {
        var errors = new List<string>();
        var stageInputs = input.Stages ?? [];
        var transitionInputs = input.Transitions ?? [];
        if (stageInputs.Count == 0) errors.Add("At least one stage is required.");
        if (stageInputs.Count > 100) errors.Add("A workflow can contain at most 100 stages.");
        if (transitionInputs.Count > 300) errors.Add("A workflow can contain at most 300 transitions.");

        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in stageInputs)
        {
            var key = (s.StageKey ?? string.Empty).Trim();
            if (key.Length is < 1 or > 64) errors.Add("Each stage needs a key of 1-64 characters.");
            else if (!keys.Add(key)) errors.Add($"Duplicate stage key '{key}'.");
            if (string.IsNullOrWhiteSpace(s.Name) || s.Name.Trim().Length > 160)
                errors.Add($"Stage '{key}' needs a name of 1-160 characters.");
            if (!Enum.TryParse<WorkflowStageType>(s.StageType, true, out _))
                errors.Add($"Stage '{key}' has an unknown type.");
            if (!Enum.TryParse<WorkflowAssignmentMode>(s.AssignmentMode, true, out _))
                errors.Add($"Stage '{key}' has an unknown assignment mode.");
            if (s.DueHours is < 0 or > 8760) errors.Add($"Stage '{key}' due hours must be 0-8760.");
            var fields = s.FormFields ?? [];
            if (fields.Count > 40) errors.Add($"Stage '{key}' has too many form fields.");
            if (fields.Select(f => f.Key?.Trim().ToLowerInvariant()).Any(string.IsNullOrWhiteSpace))
                errors.Add($"Stage '{key}' has a form field without a key.");
            var checklist = s.Checklist ?? [];
            if (checklist.Count > 60) errors.Add($"Stage '{key}' has too many checklist items.");
            if (checklist.Select(c => c.Key?.Trim().ToLowerInvariant()).Any(string.IsNullOrWhiteSpace))
                errors.Add($"Stage '{key}' has a checklist item without a key.");
        }

        foreach (var t in transitionInputs)
        {
            if (!keys.Contains((t.FromStageKey ?? string.Empty).Trim())
                || !keys.Contains((t.ToStageKey ?? string.Empty).Trim()))
                errors.Add("A transition points to a stage key that does not exist.");
            if (string.Equals(t.FromStageKey?.Trim(), t.ToStageKey?.Trim(), StringComparison.OrdinalIgnoreCase))
                errors.Add("A stage cannot transition to itself.");
            if (!Enum.TryParse<WorkflowTransitionOutcome>(t.Outcome, true, out _))
                errors.Add("A transition has an unknown outcome.");
            foreach (var c in t.Conditions ?? [])
            {
                if (!WorkflowConditionFields.Contains(c.Field))
                    errors.Add($"Condition field '{c.Field}' is not supported.");
                if (!WorkflowConditionOperators.Contains((c.Operator ?? string.Empty).ToLowerInvariant()))
                    errors.Add($"Condition operator '{c.Operator}' is not supported.");
            }
        }

        if (errors.Count > 0) return new NormalizedGraph([], [], errors);

        var stages = new List<WorkflowStage>();
        var byKey = new Dictionary<string, WorkflowStage>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in stageInputs.OrderBy(s => s.SortOrder))
        {
            Enum.TryParse<WorkflowStageType>(s.StageType, true, out var type);
            Enum.TryParse<WorkflowAssignmentMode>(s.AssignmentMode, true, out var mode);
            Enum.TryParse<WorkflowPriority>(s.Priority, true, out var priority);
            var stage = new WorkflowStage
            {
                WorkflowStageId = Guid.NewGuid(),
                WorkflowVersionId = Guid.Empty,
                StageKey = s.StageKey.Trim(),
                Name = s.Name.Trim(),
                Description = TrimOrNull(s.Description, 2000),
                StageType = type,
                SortOrder = s.SortOrder,
                PositionX = Math.Max(0, s.PositionX),
                PositionY = Math.Max(0, s.PositionY),
                AssignmentMode = mode,
                AssigneeMembershipId = s.AssigneeMembershipId,
                AssigneeRoleId = s.AssigneeRoleId,
                AssigneeOrgUnitId = s.AssigneeOrgUnitId,
                DueHours = s.DueHours,
                Priority = priority,
                AllowReturn = s.AllowReturn,
                FormSchemaJson = JsonSerializer.Serialize(
                    (s.FormFields ?? []).Select(f => new WorkflowFormFieldInput(
                        f.Key.Trim(), string.IsNullOrWhiteSpace(f.Label) ? f.Key.Trim() : f.Label.Trim(),
                        string.IsNullOrWhiteSpace(f.Type) ? "text" : f.Type.Trim(), f.Required, f.Options)).ToList(), Json),
                ChecklistJson = JsonSerializer.Serialize(
                    (s.Checklist ?? []).Select(c => new WorkflowChecklistItemInput(
                        c.Key.Trim(), string.IsNullOrWhiteSpace(c.Label) ? c.Key.Trim() : c.Label.Trim(), c.Required)).ToList(), Json)
            };
            stages.Add(stage);
            byKey[stage.StageKey] = stage;
        }

        var transitions = transitionInputs.Select((t, i) =>
        {
            Enum.TryParse<WorkflowTransitionOutcome>(t.Outcome, true, out var outcome);
            return new WorkflowTransition
            {
                WorkflowTransitionId = Guid.NewGuid(),
                WorkflowVersionId = Guid.Empty,
                FromStageId = byKey[t.FromStageKey.Trim()].WorkflowStageId,
                ToStageId = byKey[t.ToStageKey.Trim()].WorkflowStageId,
                Label = TrimOrNull(t.Label, 160),
                Outcome = outcome,
                ConditionJson = (t.Conditions ?? []).Count == 0
                    ? null
                    : JsonSerializer.Serialize((t.Conditions ?? []).Select(c => new WorkflowConditionInput(
                        c.Field, c.Operator.ToLowerInvariant(), c.Value)).ToList(), Json),
                SortOrder = t.SortOrder == 0 ? i : t.SortOrder
            };
        }).ToList();

        return new NormalizedGraph(stages, transitions, []);
    }

    internal static readonly IReadOnlySet<string> WorkflowConditionFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "case.priority", "case.status", "case.dueInDays", "case.hasDueDate", "instance.startedDaysAgo"
    };

    internal static readonly IReadOnlySet<string> WorkflowConditionOperators = new HashSet<string>(StringComparer.Ordinal)
    {
        "eq", "neq", "in", "gt", "gte", "lt", "lte", "exists"
    };

    internal static List<string> ValidateGraph(
        IReadOnlyList<WorkflowStage> stages, IReadOnlyList<WorkflowTransition> transitions)
    {
        var errors = new List<string>();
        if (stages.Count == 0) return ["The workflow has no stages."];
        var starts = stages.Where(s => s.StageType == WorkflowStageType.Start).ToList();
        var ends = stages.Where(s => s.StageType == WorkflowStageType.End).ToList();
        if (starts.Count != 1) errors.Add("Exactly one Start stage is required.");
        if (ends.Count == 0) errors.Add("At least one End stage is required.");
        if (!stages.Any(s => s.StageType is WorkflowStageType.Task or WorkflowStageType.Approval))
            errors.Add("At least one Task or Approval stage is required before publishing.");
        if (stages.Select(s => s.StageKey).Distinct(StringComparer.OrdinalIgnoreCase).Count() != stages.Count)
            errors.Add("Stage keys must be unique.");

        var byId = stages.ToDictionary(s => s.WorkflowStageId);
        foreach (var t in transitions)
        {
            if (!byId.ContainsKey(t.FromStageId) || !byId.ContainsKey(t.ToStageId))
                errors.Add("A transition references a stage outside this version.");
            if (t.FromStageId == t.ToStageId)
                errors.Add("A stage cannot transition to itself.");
        }
        if (starts.Count == 1)
        {
            var start = starts[0];
            if (transitions.Any(t => t.ToStageId == start.WorkflowStageId))
                errors.Add("The Start stage cannot have incoming transitions.");
            if (!transitions.Any(t => t.FromStageId == start.WorkflowStageId))
                errors.Add("The Start stage needs an outgoing transition.");
        }
        foreach (var stage in stages)
        {
            var outgoing = transitions.Where(t => t.FromStageId == stage.WorkflowStageId).ToList();
            if (stage.StageType == WorkflowStageType.End)
            {
                if (outgoing.Count > 0) errors.Add($"End stage '{stage.Name}' cannot have outgoing transitions.");
                continue;
            }
            if (outgoing.Count == 0) errors.Add($"Stage '{stage.Name}' has no outgoing transition.");
            if (stage.StageType == WorkflowStageType.Approval)
            {
                if (!outgoing.Any(t => t.Outcome == WorkflowTransitionOutcome.Approve))
                    errors.Add($"Approval stage '{stage.Name}' needs an Approve transition.");
                if (!outgoing.Any(t => t.Outcome == WorkflowTransitionOutcome.Reject))
                    errors.Add($"Approval stage '{stage.Name}' needs a Reject transition (rework path).");
            }
            if (stage.AssignmentMode == WorkflowAssignmentMode.Auto
                && stage.AssigneeRoleId is null && stage.AssigneeOrgUnitId is null)
                errors.Add($"Stage '{stage.Name}' uses automatic assignment but has no role or unit.");
            if (stage.AssignmentMode == WorkflowAssignmentMode.Group && stage.AssigneeOrgUnitId is null)
                errors.Add($"Stage '{stage.Name}' uses group assignment but has no unit.");
        }
        return errors;
    }
}
