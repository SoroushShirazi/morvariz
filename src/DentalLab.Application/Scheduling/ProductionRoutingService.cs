// Module 05: production routing templates, immutable routing versions and
// explicit routing application to accepted cases. Applying a routing creates
// real ProductionTasks through ProductionService and stores immutable planning
// metadata; it never starts or completes execution work.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Scheduling.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Scheduling;
using DentalLab.Application.Enterprise;

namespace DentalLab.Application.Scheduling;

public sealed class ProductionRoutingService(
    IProductionOptimizationStore store,
    CaseService cases,
    ProductionService production,
    IProductionTaskStore tasks,
    IAuditWriter audit,
    IOrganizationStore orgs,
    IClock clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly HashSet<string> Priorities = new(StringComparer.OrdinalIgnoreCase)
        { "Low", "Normal", "High", "Urgent" };

    public async Task<Result<IReadOnlyList<RoutingSummaryView>>> ListAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<IReadOnlyList<RoutingSummaryView>>.Fail(Errors.Forbidden());
        var routings = await store.ListRoutingsAsync(ctx.OrgId, ct);
        var output = new List<RoutingSummaryView>();
        foreach (var r in routings)
        {
            var versions = await store.ListRoutingVersionsAsync(ctx.OrgId, r.RoutingId, ct);
            output.Add(ToSummary(r, versions));
        }
        return Result<IReadOnlyList<RoutingSummaryView>>.Ok(output);
    }

    public async Task<Result<RoutingDetailsView>> GetAsync(
        MembershipContext ctx, Guid routingId, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<RoutingDetailsView>.Fail(Errors.Forbidden());
        var routing = await store.GetRoutingAsync(ctx.OrgId, routingId, ct);
        if (routing is null) return Result<RoutingDetailsView>.Fail(Errors.NotFound("routing", routingId.ToString()));
        var versions = await store.ListRoutingVersionsAsync(ctx.OrgId, routingId, ct);
        var published = versions.FirstOrDefault(v => v.VersionId == routing.CurrentPublishedVersionId);
        var draft = versions.FirstOrDefault(v => v.Status == ProductionRoutingStatuses.Draft);
        return Result<RoutingDetailsView>.Ok(new RoutingDetailsView(
            routing.RoutingId, routing.Code, routing.Name, routing.ProductCategory, routing.Description,
            routing.Status, routing.CurrentPublishedVersionId,
            published is null ? null : ToVersionDetails(routing, published),
            draft is null ? null : ToVersionDetails(routing, draft),
            versions.Select(ToVersionSummary).ToList(),
            routing.CreatedAtUtc.ToString("O"), routing.UpdatedAtUtc.ToString("O")));
    }

    public async Task<Result<RoutingVersionDetailsView>> GetVersionAsync(
        MembershipContext ctx, Guid routingId, Guid versionId, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<RoutingVersionDetailsView>.Fail(Errors.Forbidden());
        var routing = await store.GetRoutingAsync(ctx.OrgId, routingId, ct);
        if (routing is null) return Result<RoutingVersionDetailsView>.Fail(Errors.NotFound("routing", routingId.ToString()));
        var version = await store.GetRoutingVersionAsync(ctx.OrgId, versionId, ct);
        if (version is null || version.RoutingId != routingId)
            return Result<RoutingVersionDetailsView>.Fail(Errors.NotFound("routing-version", versionId.ToString()));
        return Result<RoutingVersionDetailsView>.Ok(ToVersionDetails(routing, version));
    }

    public async Task<Result<RoutingDetailsView>> CreateAsync(
        MembershipContext ctx, RoutingCreateInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<RoutingDetailsView>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<RoutingDetailsView>.Fail(writable.Error!);
        var code = (input.Code ?? string.Empty).Trim().ToUpperInvariant();
        if (code.Length is < 2 or > 40 || !code.All(c => char.IsLetterOrDigit(c) || c == '-'))
            return Result<RoutingDetailsView>.Fail(Errors.Validation("Routing code must be 2-40 letters, digits or dashes."));
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 200)
            return Result<RoutingDetailsView>.Fail(Errors.Validation("Routing name must be 2-200 characters."));
        var category = (input.ProductCategory ?? string.Empty).Trim();
        if (category.Length is < 1 or > 100)
            return Result<RoutingDetailsView>.Fail(Errors.Validation("Product category is required (1-100 characters)."));
        var description = Blank(input.Description);
        if (description is not null && description.Length > 1000)
            return Result<RoutingDetailsView>.Fail(Errors.Validation("Description is limited to 1000 characters."));
        if (await store.FindRoutingByCodeAsync(ctx.OrgId, code, null, ct) is not null)
            return Result<RoutingDetailsView>.Fail(Errors.Conflict($"Routing code '{code}' already exists."));
        var validated = await ValidateOperationsAsync(ctx.OrgId, input.Operations, ct);
        if (validated.IsFailure) return Result<RoutingDetailsView>.Fail(validated.Error!);
        var now = clock.UtcNow;
        var routing = new ProductionRouting
        {
            RoutingId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = code, Name = name,
            ProductCategory = category, Description = description,
            Status = ProductionRoutingStatuses.Draft, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        var version = new ProductionRoutingVersion
        {
            VersionId = Guid.NewGuid(), OrgId = ctx.OrgId, RoutingId = routing.RoutingId,
            VersionNumber = 1, Status = ProductionRoutingStatuses.Draft,
            OperationsJson = JsonSerializer.Serialize(validated.Value, Json),
            SnapshotHash = Hash(JsonSerializer.Serialize(validated.Value, Json)),
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
        };
        await store.AddRoutingAsync(routing, ct);
        await store.AddRoutingVersionAsync(version, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "production.routing.created", "production-routing", routing.RoutingId.ToString(),
            "success", detail: $"{code};operations={validated.Value.Count}", ct: ct);
        try { await store.SaveChangesAsync(ct); }
        catch (UniqueIndexConflictException)
        { return Result<RoutingDetailsView>.Fail(Errors.Conflict($"Routing code '{code}' already exists.")); }
        catch (ConcurrencyConflictException)
        { return Result<RoutingDetailsView>.Fail(Errors.Conflict("The routing changed concurrently; refresh and retry.")); }
        var loaded = await GetAsync(ctx, routing.RoutingId, ct);
        return loaded;
    }

    public async Task<Result<RoutingDetailsView>> UpdateDraftAsync(
        MembershipContext ctx, Guid routingId, RoutingDraftUpdateInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<RoutingDetailsView>.Fail(Errors.Forbidden());
        var routing = await store.GetRoutingAsync(ctx.OrgId, routingId, ct);
        if (routing is null) return Result<RoutingDetailsView>.Fail(Errors.NotFound("routing", routingId.ToString()));
        if (routing.Status == ProductionRoutingStatuses.Archived)
            return Result<RoutingDetailsView>.Fail(Errors.Conflict("Archived routings cannot be edited."));
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 200)
            return Result<RoutingDetailsView>.Fail(Errors.Validation("Routing name must be 2-200 characters."));
        var category = (input.ProductCategory ?? string.Empty).Trim();
        if (category.Length is < 1 or > 100)
            return Result<RoutingDetailsView>.Fail(Errors.Validation("Product category is required (1-100 characters)."));
        var description = Blank(input.Description);
        if (description is not null && description.Length > 1000)
            return Result<RoutingDetailsView>.Fail(Errors.Validation("Description is limited to 1000 characters."));
        var validated = await ValidateOperationsAsync(ctx.OrgId, input.Operations, ct);
        if (validated.IsFailure) return Result<RoutingDetailsView>.Fail(validated.Error!);
        var versions = await store.ListRoutingVersionsAsync(ctx.OrgId, routingId, ct);
        var draft = versions.FirstOrDefault(v => v.Status == ProductionRoutingStatuses.Draft);
        var now = clock.UtcNow;
        var operationsJson = JsonSerializer.Serialize(validated.Value, Json);
        if (draft is null)
        {
            draft = new ProductionRoutingVersion
            {
                VersionId = Guid.NewGuid(), OrgId = ctx.OrgId, RoutingId = routingId,
                VersionNumber = versions.Count == 0 ? 1 : versions.Max(v => v.VersionNumber) + 1,
                Status = ProductionRoutingStatuses.Draft, OperationsJson = operationsJson,
                SnapshotHash = Hash(operationsJson), CreatedByMembershipId = ctx.MembershipId,
                CreatedAtUtc = now
            };
            await store.AddRoutingVersionAsync(draft, ct);
        }
        else
        {
            var trackedDraft = await store.GetRoutingVersionAsync(ctx.OrgId, draft.VersionId, ct);
            if (trackedDraft is null)
                return Result<RoutingDetailsView>.Fail(Errors.NotFound("routing-version", draft.VersionId.ToString()));
            trackedDraft.OperationsJson = operationsJson;
            trackedDraft.SnapshotHash = Hash(operationsJson);
            await store.UpdateRoutingVersionAsync(trackedDraft, ct);
            draft = trackedDraft;
        }
        routing.Name = name;
        routing.ProductCategory = category;
        routing.Description = description;
        routing.UpdatedAtUtc = now;
        await store.UpdateRoutingAsync(routing, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "production.routing.draft-updated", "production-routing", routingId.ToString(),
            "success", detail: $"draft v{draft.VersionNumber};operations={validated.Value.Count}", ct: ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<RoutingDetailsView>.Fail(Errors.Conflict("The routing changed concurrently; refresh and retry.")); }
        return await GetAsync(ctx, routingId, ct);
    }

    public async Task<Result<RoutingDetailsView>> PublishAsync(
        MembershipContext ctx, Guid routingId, string? versionNotes = null, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<RoutingDetailsView>.Fail(Errors.Forbidden());
        var routing = await store.GetRoutingAsync(ctx.OrgId, routingId, ct);
        if (routing is null) return Result<RoutingDetailsView>.Fail(Errors.NotFound("routing", routingId.ToString()));
        if (routing.Status == ProductionRoutingStatuses.Archived)
            return Result<RoutingDetailsView>.Fail(Errors.Conflict("Archived routings cannot be published."));
        var versions = await store.ListRoutingVersionsAsync(ctx.OrgId, routingId, ct);
        var draftSummary = versions.FirstOrDefault(v => v.Status == ProductionRoutingStatuses.Draft);
        if (draftSummary is null)
            return Result<RoutingDetailsView>.Fail(Errors.Conflict("There is no draft routing version to publish."));
        var draft = await store.GetRoutingVersionAsync(ctx.OrgId, draftSummary.VersionId, ct);
        if (draft is null)
            return Result<RoutingDetailsView>.Fail(Errors.NotFound("routing-version", draftSummary.VersionId.ToString()));
        var operations = DeserializeOperations(draft.OperationsJson);
        if (operations.Count == 0)
            return Result<RoutingDetailsView>.Fail(Errors.Validation("A routing needs at least one operation before publishing."));
        var now = clock.UtcNow;
        foreach (var oldSummary in versions.Where(v =>
                     v.Status == ProductionRoutingStatuses.Published && v.VersionId != draft.VersionId))
        {
            var old = await store.GetRoutingVersionAsync(ctx.OrgId, oldSummary.VersionId, ct);
            if (old is null) continue;
            old.Status = ProductionRoutingStatuses.Archived;
            await store.UpdateRoutingVersionAsync(old, ct);
        }
        draft.Status = ProductionRoutingStatuses.Published;
        draft.PublishedAtUtc = now;
        if (!string.IsNullOrWhiteSpace(versionNotes))
            draft.VersionNotes = versionNotes.Trim()[..Math.Min(500, versionNotes.Trim().Length)];
        await store.UpdateRoutingVersionAsync(draft, ct);
        routing.CurrentPublishedVersionId = draft.VersionId;
        routing.Status = ProductionRoutingStatuses.Published;
        routing.UpdatedAtUtc = now;
        await store.UpdateRoutingAsync(routing, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "production.routing.published", "production-routing", routingId.ToString(),
            "success", detail: $"v{draft.VersionNumber};operations={operations.Count}", ct: ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<RoutingDetailsView>.Fail(Errors.Conflict("The routing changed concurrently; refresh and retry.")); }
        return await GetAsync(ctx, routingId, ct);
    }

    public async Task<Result<RoutingDetailsView>> ArchiveAsync(
        MembershipContext ctx, Guid routingId, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<RoutingDetailsView>.Fail(Errors.Forbidden());
        var routing = await store.GetRoutingAsync(ctx.OrgId, routingId, ct);
        if (routing is null) return Result<RoutingDetailsView>.Fail(Errors.NotFound("routing", routingId.ToString()));
        routing.Status = ProductionRoutingStatuses.Archived;
        routing.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateRoutingAsync(routing, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "production.routing.archived", "production-routing", routingId.ToString(), "success", ct: ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<RoutingDetailsView>.Fail(Errors.Conflict("The routing changed concurrently; refresh and retry.")); }
        return await GetAsync(ctx, routingId, ct);
    }

    public async Task<Result<AppliedRoutingView>> ApplyRoutingAsync(
        MembershipContext ctx, Guid caseId, ApplyRoutingRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage") || !ctx.Has("cases.read") || !ctx.Has("tasks.create") || !ctx.Has("tasks.update"))
            return Result<AppliedRoutingView>.Fail(Errors.Forbidden(
                "Applying a routing requires scheduling.manage, cases.read, tasks.create and tasks.update."));
        var caseResult = await cases.GetAsync(ctx, caseId, ct);
        if (caseResult.IsFailure) return Result<AppliedRoutingView>.Fail(caseResult.Error!);
        var kase = caseResult.Value;
        if (kase.Status != "Accepted")
            return Result<AppliedRoutingView>.Fail(Errors.Conflict(
                $"Routing can only be applied to an accepted production case (current: {kase.Status})."));
        var (version, routing, routingError) = await ResolveTargetVersionAsync(ctx, caseId, request, ct);
        if (routingError is not null) return Result<AppliedRoutingView>.Fail(routingError);
        var existing = await store.GetCaseRoutingSnapshotAsync(ctx.OrgId, caseId, ct);
        if (existing is not null)
        {
            if (existing.RoutingVersionId != version!.VersionId)
                return Result<AppliedRoutingView>.Fail(Errors.Conflict(
                    $"Case already has routing snapshot {existing.RoutingCode} v{existing.VersionNumber}; routing snapshots are immutable."));
            var details = await store.ListTaskPlanningDetailsForCaseAsync(ctx.OrgId, caseId, ct);
            // Replays return the same deterministic order as the first apply: the
            // immutable snapshot captured the operation order, and every task row
            // was created with the same CreatedAtUtc tick, so ordering by that
            // timestamp + random TaskId reshuffled the list.
            var operationOrder = SnapshotOperationOrder(existing.SnapshotJson);
            var ids = details.Where(d => d.RoutingVersionId == version.VersionId)
                .OrderBy(d => OperationIndexOf(operationOrder, d.OperationKey))
                .ThenBy(d => d.OperationKey ?? string.Empty, StringComparer.Ordinal)
                .ThenBy(d => d.TaskId)
                .Select(d => d.TaskId).ToList();
            return Result<AppliedRoutingView>.Ok(new AppliedRoutingView(
                existing.SnapshotId, caseId, existing.RoutingId, existing.RoutingVersionId,
                existing.RoutingCode, existing.RoutingName, existing.ProductCategory,
                existing.VersionNumber, true, ids, existing.AppliedAtUtc.ToString("O")));
        }
        var openTasks = await tasks.CountOpenAsync(ctx.OrgId, caseId, ct);
        if (openTasks > 0 && request.ConfirmManualTasksExist != true)
            return Result<AppliedRoutingView>.Fail(Errors.Conflict(
                "Case already has open production tasks; confirm adding routing operations explicitly.",
                "routing.confirm-required"));
        var operations = DeserializeOperations(version!.OperationsJson);
        if (operations.Count == 0)
            return Result<AppliedRoutingView>.Fail(Errors.Validation("The routing version has no operations."));
        var caseDueDate = kase.DueDate;
        var keyToTask = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var taskIds = new List<Guid>();
        var now = clock.UtcNow;
        foreach (var op in operations)
        {
            var title = op.Name.Length > 200 ? op.Name[..200] : op.Name;
            var notes = $"Routing {routing!.Code} v{version.VersionNumber} / {op.Key}"
                + (string.IsNullOrWhiteSpace(op.Description) ? "" : $": {op.Description}");
            if (notes.Length > 2000) notes = notes[..2000];
            var created = await production.CreateTaskAsync(ctx, caseId,
                new TaskInput(title, notes, null, caseDueDate, op.RequiredSkillId, op.Priority ?? "Normal"), ct);
            if (created.IsFailure) return Result<AppliedRoutingView>.Fail(created.Error!);
            keyToTask[op.Key] = created.Value.TaskId;
            taskIds.Add(created.Value.TaskId);
            await store.AddTaskPlanningDetailAsync(new TaskPlanningDetail
            {
                TaskId = created.Value.TaskId, OrgId = ctx.OrgId, CaseId = caseId,
                RoutingVersionId = version.VersionId, OperationKey = op.Key,
                OperationName = op.Name, RequiredWorkcellId = op.RequiredWorkcellId,
                RequiredWorkcellCategory = op.RequiredWorkcellCategory,
                RequiredEquipmentId = op.RequiredEquipmentId,
                RequiredSkillId = op.RequiredSkillId, PlannedMinutes = op.EstimatedMinutes,
                SetupMinutes = op.SetupMinutes, CleanupMinutes = op.CleanupMinutes,
                CanInterrupt = op.CanInterrupt, RequiresTechnician = op.RequiresTechnician,
                Notes = string.IsNullOrWhiteSpace(op.Description) ? null
                    : op.Description!.Length > 500 ? op.Description[..500] : op.Description,
                CreatedAtUtc = now, UpdatedAtUtc = now
            }, ct);
        }
        foreach (var op in operations)
        {
            foreach (var predKey in op.PredecessorKeys)
            {
                if (!keyToTask.TryGetValue(predKey, out var predTaskId)) continue;
                var edge = await production.AddDependencyAsync(ctx, keyToTask[op.Key], predTaskId, ct);
                if (edge.IsFailure) return Result<AppliedRoutingView>.Fail(edge.Error!);
            }
        }
        var snapshotJson = JsonSerializer.Serialize(new
        {
            routing.RoutingId, routing.Code, routing.Name, routing.ProductCategory,
            VersionId = version.VersionId, version.VersionNumber,
            Operations = operations
        }, Json);
        var snapshot = new CaseRoutingSnapshot
        {
            SnapshotId = Guid.NewGuid(), OrgId = ctx.OrgId, CaseId = caseId,
            RoutingId = routing!.RoutingId, RoutingVersionId = version.VersionId,
            RoutingCode = routing.Code, RoutingName = routing.Name,
            ProductCategory = routing.ProductCategory, VersionNumber = version.VersionNumber,
            SnapshotJson = snapshotJson, AppliedByMembershipId = ctx.MembershipId, AppliedAtUtc = now
        };
        await store.AddCaseRoutingSnapshotAsync(snapshot, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "production.routing.applied", "case", caseId.ToString(), "success",
            detail: $"{routing.Code} v{version.VersionNumber};tasks={taskIds.Count}", ct: ct);
        try { await store.SaveChangesAsync(ct); }
        catch (UniqueIndexConflictException)
        { return Result<AppliedRoutingView>.Fail(Errors.Conflict("A routing snapshot already exists for this case.")); }
        catch (ConcurrencyConflictException)
        { return Result<AppliedRoutingView>.Fail(Errors.Conflict("The case routing changed concurrently; refresh and retry.")); }
        return Result<AppliedRoutingView>.Ok(new AppliedRoutingView(
            snapshot.SnapshotId, caseId, routing.RoutingId, version.VersionId,
            routing.Code, routing.Name, routing.ProductCategory, version.VersionNumber,
            false, taskIds, now.ToString("O")));
    }

    private async Task<(ProductionRoutingVersion? Version, ProductionRouting? Routing, Error? Error)> ResolveTargetVersionAsync(
        MembershipContext ctx, Guid caseId, ApplyRoutingRequest request, CancellationToken ct)
    {
        if (request.RoutingVersionId is { } versionId)
        {
            var version = await store.GetRoutingVersionAsync(ctx.OrgId, versionId, ct);
            if (version is null) return (null, null, Errors.NotFound("routing-version", versionId.ToString()));
            if (request.RoutingId is { } rid && rid != version.RoutingId)
                return (null, null, Errors.Validation("RoutingVersionId does not belong to the requested routing."));
            if (version.Status != ProductionRoutingStatuses.Published)
                return (null, null, Errors.Validation("Only a published routing version can be applied."));
            var routing = await store.GetRoutingAsync(ctx.OrgId, version.RoutingId, ct);
            if (routing is null) return (null, null, Errors.NotFound("routing", version.RoutingId.ToString()));
            if (routing.Status == ProductionRoutingStatuses.Archived)
                return (null, null, Errors.Conflict("Archived routings cannot be applied to cases."));
            return (version, routing, null);
        }
        if (request.RoutingId is { } routingId)
        {
            var routing = await store.GetRoutingAsync(ctx.OrgId, routingId, ct);
            if (routing is null) return (null, null, Errors.NotFound("routing", routingId.ToString()));
            if (routing.Status != ProductionRoutingStatuses.Published || routing.CurrentPublishedVersionId is null)
                return (null, null, Errors.Conflict("Routing has no published version to apply."));
            var version = await store.GetRoutingVersionAsync(ctx.OrgId, routing.CurrentPublishedVersionId.Value, ct);
            if (version is null) return (null, null, Errors.Conflict("Published routing version is missing."));
            return (version, routing, null);
        }
        var categories = await store.GetCaseProductCategoriesAsync(ctx.OrgId, caseId, ct);
        var matches = new List<(ProductionRoutingVersion Version, ProductionRouting Routing)>();
        foreach (var category in categories)
        {
            var version = await store.FindPublishedRoutingForCategoryAsync(ctx.OrgId, category, ct);
            if (version is null) continue;
            var routing = await store.GetRoutingAsync(ctx.OrgId, version.RoutingId, ct);
            if (routing is not null && matches.All(m => m.Version.VersionId != version.VersionId))
                matches.Add((version, routing));
        }
        if (matches.Count == 0)
            return (null, null, Errors.Validation(
                "No published routing matches this case's product categories; publish a routing or specify routingId."));
        if (matches.Count > 1)
            return (null, null, Errors.Validation(
                "Multiple published routings match this case's categories; specify routingId explicitly."));
        return (matches[0].Version, matches[0].Routing, null);
    }

    private async Task<Result<List<RoutingOperationDefinition>>> ValidateOperationsAsync(
        Guid orgId, IReadOnlyList<RoutingOperationInput>? input, CancellationToken ct)
    {
        var ops = input ?? [];
        if (ops.Count == 0) return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation("At least one routing operation is required."));
        if (ops.Count > 30) return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation("A routing supports at most 30 operations."));
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var op in ops)
        {
            var key = (op.Key ?? string.Empty).Trim();
            if (key.Length is < 1 or > 40 || !key.All(c => char.IsLetterOrDigit(c) || c is '_' or '-'))
                return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation(
                    "Operation key must be 1-40 letters, digits, underscores or dashes."));
            if (!keys.Add(key))
                return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation($"Duplicate operation key '{key}'."));
            var name = (op.Name ?? string.Empty).Trim();
            if (name.Length is < 1 or > 120)
                return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation($"Operation '{key}' name must be 1-120 characters."));
            if (op.EstimatedMinutes is < 1 or > 1440)
                return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation($"Operation '{key}' estimated minutes must be 1-1440."));
            if (op.SetupMinutes is < 0 or > 480 || op.CleanupMinutes is < 0 or > 480)
                return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation($"Operation '{key}' setup/cleanup minutes must be 0-480."));
            if (op.RequiredWorkcellCategory is { Length: > 80 })
                return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation($"Operation '{key}' workcell category is limited to 80 characters."));
            var priority = Blank(op.Priority);
            if (priority is not null && !Priorities.Contains(priority))
                return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation(
                    $"Operation '{key}' priority must be Low, Normal, High or Urgent."));
            var desc = Blank(op.Description);
            if (desc is { Length: > 1000 })
                return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation($"Operation '{key}' description is limited to 1000 characters."));
        }
        var workcellIds = ops.Where(o => o.RequiredWorkcellId.HasValue).Select(o => o.RequiredWorkcellId!.Value).Distinct().ToList();
        var equipmentIds = ops.Where(o => o.RequiredEquipmentId.HasValue).Select(o => o.RequiredEquipmentId!.Value).Distinct().ToList();
        var skillIds = ops.Where(o => o.RequiredSkillId.HasValue).Select(o => o.RequiredSkillId!.Value).Distinct().ToList();
        var foundCells = (await store.ValidateWorkcellIdsAsync(orgId, workcellIds, ct)).ToHashSet();
        foreach (var id in workcellIds.Where(id => !foundCells.Contains(id)))
            return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation($"Required workcell {id} was not found in this organization."));
        var foundEq = (await store.ValidateEquipmentIdsAsync(orgId, equipmentIds, ct)).ToHashSet();
        foreach (var id in equipmentIds.Where(id => !foundEq.Contains(id)))
            return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation($"Required equipment {id} was not found in this organization."));
        var foundSkills = (await store.ValidateSkillIdsAsync(orgId, skillIds, ct)).ToHashSet();
        foreach (var id in skillIds.Where(id => !foundSkills.Contains(id)))
            return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation($"Required skill {id} was not found in this organization."));
        var itemIds = ops.SelectMany(o => o.Materials ?? []).Select(m => m.ItemId).Distinct().ToList();
        var items = (await store.GetInventoryItemsAsync(orgId, itemIds, ct)).ToDictionary(i => i.ItemId);
        var output = new List<RoutingOperationDefinition>();
        var normalizedPredecessors = new List<(string Key, List<string> Preds)>();
        foreach (var op in ops)
        {
            var key = op.Key.Trim();
            var preds = (op.PredecessorKeys ?? []).Select(p => (p ?? string.Empty).Trim())
                .Where(p => p.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (preds.Any(p => string.Equals(p, key, StringComparison.OrdinalIgnoreCase)))
                return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation($"Operation '{key}' cannot depend on itself."));
            if (preds.Any(p => !keys.Contains(p)))
                return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation($"Operation '{key}' references an unknown predecessor key."));
            var materials = new List<RoutingMaterialRequirementDefinition>();
            foreach (var m in op.Materials ?? [])
            {
                if (m.Quantity <= 0m || m.Quantity > 1_000_000m)
                    return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation($"Operation '{key}' material quantity must be positive."));
                if (!items.TryGetValue(m.ItemId, out var item))
                    return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation($"Operation '{key}' references an unknown inventory item."));
                var unit = string.IsNullOrWhiteSpace(m.Unit) ? item.Unit : m.Unit.Trim();
                if (!string.Equals(unit, item.Unit, StringComparison.OrdinalIgnoreCase))
                    return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation(
                        $"Operation '{key}' material unit '{unit}' must match inventory unit '{item.Unit}'."));
                var lotPolicy = string.IsNullOrWhiteSpace(m.LotPolicy) ? "Any" : m.LotPolicy.Trim();
                if (!lotPolicy.Equals("Any", StringComparison.OrdinalIgnoreCase)
                    && !lotPolicy.Equals("EligibleLot", StringComparison.OrdinalIgnoreCase))
                    return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation(
                        $"Operation '{key}' lot policy must be Any or EligibleLot."));
                materials.Add(new RoutingMaterialRequirementDefinition(m.ItemId, m.Quantity, item.Unit,
                    lotPolicy.Equals("EligibleLot", StringComparison.OrdinalIgnoreCase) ? "EligibleLot" : "Any"));
            }
            normalizedPredecessors.Add((key, preds));
            output.Add(new RoutingOperationDefinition(
                key, op.Name.Trim(), Blank(op.Description), op.RequiredWorkcellId,
                Blank(op.RequiredWorkcellCategory), op.RequiredEquipmentId, op.RequiredSkillId,
                op.EstimatedMinutes, op.SetupMinutes, op.CleanupMinutes,
                op.CanInterrupt, op.RequiresTechnician, Blank(op.Priority), op.QualityCheckpoint,
                preds, materials));
        }
        // Cycle detection over operation keys.
        var predMap = normalizedPredecessors.ToDictionary(x => x.Key, x => x.Preds, StringComparer.OrdinalIgnoreCase);
        var state = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        bool Visit(string key)
        {
            if (state.TryGetValue(key, out var s))
                return s != 1; // 1 = visiting -> cycle
            state[key] = 1;
            foreach (var pred in predMap.GetValueOrDefault(key) ?? [])
                if (!Visit(pred)) return false;
            state[key] = 2;
            return true;
        }
        foreach (var key in predMap.Keys)
            if (!Visit(key))
                return Result<List<RoutingOperationDefinition>>.Fail(Errors.Validation("Routing operation dependencies contain a cycle."));
        return Result<List<RoutingOperationDefinition>>.Ok(output);
    }

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        if (org is null) return Result.Fail(Errors.NotFound("organization", orgId.ToString()));
        if (org.Status != DentalLab.Domain.Organization.OrgStatus.Active)
            return Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."));
        return Result.Ok();
    }

    private static string? Blank(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private static string Hash(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    private static List<RoutingOperationDefinition> DeserializeOperations(string json)
    {
        try { return JsonSerializer.Deserialize<List<RoutingOperationDefinition>>(json, Json) ?? []; }
        catch (JsonException) { return []; }
    }

    private static IReadOnlyList<string> SnapshotOperationOrder(string? snapshotJson)
    {
        if (string.IsNullOrWhiteSpace(snapshotJson)) return [];
        try
        {
            using var doc = JsonDocument.Parse(snapshotJson);
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (!string.Equals(prop.Name, "operations", StringComparison.OrdinalIgnoreCase)
                    || prop.Value.ValueKind != JsonValueKind.Array) continue;
                var keys = new List<string>();
                foreach (var item in prop.Value.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    foreach (var field in item.EnumerateObject())
                    {
                        if (!string.Equals(field.Name, "key", StringComparison.OrdinalIgnoreCase)
                            || field.Value.ValueKind != JsonValueKind.String) continue;
                        var value = field.Value.GetString();
                        if (!string.IsNullOrWhiteSpace(value)) keys.Add(value);
                        break;
                    }
                }
                return keys;
            }
        }
        catch (JsonException) { }
        return [];
    }

    private static int OperationIndexOf(IReadOnlyList<string> order, string? operationKey)
    {
        if (string.IsNullOrWhiteSpace(operationKey)) return int.MaxValue;
        for (var i = 0; i < order.Count; i++)
            if (string.Equals(order[i], operationKey, StringComparison.OrdinalIgnoreCase)) return i;
        return int.MaxValue;
    }

    private static RoutingSummaryView ToSummary(ProductionRouting r, IReadOnlyList<ProductionRoutingVersion> versions)
    {
        var published = versions.FirstOrDefault(v => v.VersionId == r.CurrentPublishedVersionId);
        var draft = versions.FirstOrDefault(v => v.Status == ProductionRoutingStatuses.Draft);
        var count = published is not null ? DeserializeOperations(published.OperationsJson).Count
            : draft is not null ? DeserializeOperations(draft.OperationsJson).Count : 0;
        return new RoutingSummaryView(r.RoutingId, r.Code, r.Name, r.ProductCategory, r.Description,
            r.Status, r.CurrentPublishedVersionId, published?.VersionNumber, draft?.VersionNumber,
            versions.Count, count, r.UpdatedAtUtc.ToString("O"));
    }

    private static RoutingVersionSummaryView ToVersionSummary(ProductionRoutingVersion v) => new(
        v.VersionId, v.VersionNumber, v.Status, v.SnapshotHash, v.VersionNotes,
        v.CreatedAtUtc.ToString("O"), v.PublishedAtUtc?.ToString("O"));

    private static RoutingVersionDetailsView ToVersionDetails(ProductionRouting r, ProductionRoutingVersion v) => new(
        v.VersionId, r.RoutingId, r.Code, r.Name, r.ProductCategory, v.VersionNumber, v.Status,
        v.SnapshotHash, v.VersionNotes, DeserializeOperations(v.OperationsJson),
        v.CreatedAtUtc.ToString("O"), v.PublishedAtUtc?.ToString("O"));
}
