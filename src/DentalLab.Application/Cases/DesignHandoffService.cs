// Batch82: durable design→production transfer. A handoff pins one exact
// asset version for one case and optionally links the receiving production
// task. Lifecycle (enforced here, never in the UI):
//   create (Active) -> Cancelled (cancel; tasks.cancel)
//   create (Active) + supersede link -> old becomes Superseded, new is Active
// Handoffs never copy model bytes, never approve clinical/manufacturing
// suitability, and never modify tasks, inspections, approvals, or assets.
// Tenant isolation: every id is re-checked against ctx.OrgId; foreign ids
// are blind 404s.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Cases;

public sealed record HandoffDetails(
    Guid HandoffId, Guid CaseId, Guid AssetId, int AssetVersion, Guid? TaskId,
    Guid? SupersedesHandoffId, string? Note, string Status,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc, int? SourceRevisionNumber = null);

public sealed record HandoffCheck(string Name, bool Passed, string Detail);

public sealed record HandoffPreflight(
    Guid CaseId, Guid AssetId, int AssetVersion,
    IReadOnlyList<HandoffCheck> Checks, bool Ready,
    HandoffDetails? ExistingActive, string? LatestApproval, int OpenReviews,
    int RevisionCount = 0);

public sealed class DesignHandoffService(
    IDesignHandoffStore handoffs,
    ICaseStore cases,
    ICaseHistoryStore history,
    IProductionTaskStore tasks,
    IDesignApprovalStore approvals,
    IDesignRevisionRequestStore reviews,
    IAssetStore assets,
    ICaseAssetLinkStore caseAssets,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs,
    Integration.DeliveryService partnerEvents)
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

    public async Task<Result<IReadOnlyList<HandoffDetails>>> ListAsync(
        MembershipContext ctx, Guid caseId, Guid? taskId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<IReadOnlyList<HandoffDetails>>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<HandoffDetails>>.Fail(Errors.NotFound("case", caseId.ToString()));
        var rows = taskId.HasValue
            ? await handoffs.ListForTaskAsync(ctx.OrgId, taskId.Value, ct)
            : await handoffs.ListForCaseAsync(ctx.OrgId, caseId, ct);
        rows = rows.Where(h => h.CaseId == caseId).OrderByDescending(h => h.CreatedAtUtc).ToList();
        return Result<IReadOnlyList<HandoffDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<HandoffPreflight>> PreflightAsync(
        MembershipContext ctx, Guid caseId, Guid assetId, int assetVersion, Guid? taskId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<HandoffPreflight>.Fail(Errors.Forbidden());
        var checks = new List<HandoffCheck>();
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<HandoffPreflight>.Fail(Errors.NotFound("case", caseId.ToString()));
        var caseOk = kase.Status == CaseStatus.Accepted;
        checks.Add(new HandoffCheck("case-accepted",
            caseOk, caseOk ? $"Case {kase.CaseNumber} is Accepted." : $"Case {kase.CaseNumber} is {kase.Status}; production input requires Accepted."));

        var asset = await assets.GetAsync(assetId, ct);
        var assetOk = asset is not null && asset.OrgId == ctx.OrgId && !asset.IsDeleted;
        checks.Add(new HandoffCheck("asset-available",
            assetOk, assetOk ? $"{asset!.FileName} is available." : "Asset is missing, deleted, or in another organization."));
        var linked = assetOk && await caseAssets.ExistsAsync(ctx.OrgId, caseId, assetId, ct);
        checks.Add(new HandoffCheck("asset-linked",
            linked, linked ? "Asset is linked to this case." : "Asset is not linked to this case."));
        var versionOk = assetOk && asset!.Version == assetVersion;
        checks.Add(new HandoffCheck("version-exact",
            versionOk, versionOk
                ? $"Version {assetVersion} is the current stored version."
                : $"Requested v{assetVersion} does not match stored v{(assetOk ? asset!.Version : 0)}; refresh and pick the exact version."));

        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        checks.Add(new HandoffCheck("org-writable",
            writable.IsSuccess, writable.IsSuccess ? "Organization can receive production input." : "Organization is suspended; writes are blocked."));

        var existing = assetOk && linked && versionOk
            ? await handoffs.FindActiveAsync(ctx.OrgId, caseId, assetId, assetVersion, ct)
            : null;
        checks.Add(new HandoffCheck("no-duplicate",
            existing is null, existing is null
                ? "No active handoff for this exact version."
                : "An active handoff already transfers this exact version (duplicate blocked)."));

        var taskOk = true;
        var taskDetail = "No receiving task linked; the handoff will wait in the incoming queue.";
        if (taskId.HasValue)
        {
            var task = await tasks.GetAsync(taskId.Value, ct);
            taskOk = task is not null && task.OrgId == ctx.OrgId && task.CaseId == caseId
                && task.Status is not (ProductionTaskStatus.Completed or ProductionTaskStatus.Cancelled);
            taskDetail = taskOk ? $"Receiving task '{task!.Title}' ({task.Status})."
                : "Task is missing, terminal, or belongs to another case/organization.";
        }
        checks.Add(new HandoffCheck("task-ready", taskOk, taskDetail));

        string? latestApproval = null;
        if (assetOk && linked)
        {
            var all = await approvals.ListByCaseAsync(ctx.OrgId, caseId, ct);
            var match = all.Where(a => a.AssetId == assetId).OrderByDescending(a => a.CreatedAtUtc).FirstOrDefault();
            if (match is not null) latestApproval = $"{match.Decision} v{match.AssetVersion}";
        }
        var openReviews = 0;
        if (assetOk && linked)
            openReviews = (await reviews.ListByCaseAsync(ctx.OrgId, caseId, ct)).Count(r => r.AssetId == assetId && r.Status == RevisionRequestStatuses.Open);

        var revisionCount = (await history.ListRevisionsAsync(ctx.OrgId, caseId, ct)).Count;

        var ready = checks.All(c => c.Passed);
        return Result<HandoffPreflight>.Ok(new HandoffPreflight(
            caseId, assetId, assetVersion, checks, ready,
            existing is null ? null : ToDetails(existing), latestApproval, openReviews, revisionCount));
    }

    public async Task<Result<HandoffDetails>> CreateAsync(
        MembershipContext ctx, Guid caseId, Guid assetId, int assetVersion, Guid? taskId,
        Guid? supersedesHandoffId, string? note, int? sourceRevisionNumber = null, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.create")) return Result<HandoffDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<HandoffDetails>.Fail(writable.Error);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<HandoffDetails>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (kase.Status != CaseStatus.Accepted)
            return Result<HandoffDetails>.Fail(Errors.Conflict(
                $"Handoffs require an accepted case (current: {kase.Status})."));
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<HandoffDetails>.Fail(Errors.NotFound("asset", assetId.ToString()));
        if (!await caseAssets.ExistsAsync(ctx.OrgId, caseId, assetId, ct))
            return Result<HandoffDetails>.Fail(Errors.NotFound("asset", assetId.ToString()));
        if (asset.Version != assetVersion)
            return Result<HandoffDetails>.Fail(Errors.Validation(
                $"Version mismatch: requested v{assetVersion}, stored v{asset.Version}. Pick the exact version."));
        ProductionTask? task = null;
        if (taskId.HasValue)
        {
            task = await tasks.GetAsync(taskId.Value, ct);
            if (task is null || task.OrgId != ctx.OrgId || task.CaseId != caseId
                || task.Status is ProductionTaskStatus.Completed or ProductionTaskStatus.Cancelled)
                return Result<HandoffDetails>.Fail(Errors.NotFound("task", taskId.Value.ToString()));
        }
        DesignHandoff? supersedes = null;
        if (supersedesHandoffId.HasValue)
        {
            supersedes = await handoffs.GetAsync(supersedesHandoffId.Value, ct);
            if (supersedes is null || supersedes.OrgId != ctx.OrgId || supersedes.CaseId != caseId)
                return Result<HandoffDetails>.Fail(Errors.NotFound("handoff", supersedesHandoffId.Value.ToString()));
            if (supersedes.Status != DesignHandoffStatus.Active)
                return Result<HandoffDetails>.Fail(Errors.Conflict("Only an active handoff can be superseded."));
            if (supersedes.AssetId == assetId && supersedes.AssetVersion == assetVersion)
                return Result<HandoffDetails>.Fail(Errors.Validation("A handoff cannot supersede itself."));
        }
        var trimmed = note?.Trim();
        if (trimmed is not null && trimmed.Length > 2000)
            return Result<HandoffDetails>.Fail(Errors.Validation("Handoff note is limited to 2000 characters."));
        if (sourceRevisionNumber.HasValue)
        {
            if (sourceRevisionNumber.Value < 1)
                return Result<HandoffDetails>.Fail(Errors.Validation("Source revision number must be positive."));
            var revisions = await history.ListRevisionsAsync(ctx.OrgId, caseId, ct);
            if (revisions.All(r => r.RevisionNumber != sourceRevisionNumber.Value))
                return Result<HandoffDetails>.Fail(Errors.NotFound("revision", sourceRevisionNumber.Value.ToString()));
        }

        var handoff = new DesignHandoff
        {
            HandoffId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            AssetId = assetId,
            AssetVersion = assetVersion,
            TaskId = task?.TaskId,
            SupersedesHandoffId = supersedes?.HandoffId,
            SourceRevisionNumber = sourceRevisionNumber,
            Note = string.IsNullOrEmpty(trimmed) ? null : trimmed,
            Status = DesignHandoffStatus.Active,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await handoffs.AddAsync(handoff, ct);
        if (supersedes is not null)
        {
            supersedes.Status = DesignHandoffStatus.Superseded;
            await handoffs.UpdateAsync(supersedes, ct);
            await history.AddEventAsync(new CaseEvent
            {
                OrgId = ctx.OrgId, CaseId = caseId, Action = "case.handoff-superseded",
                ActorMembershipId = ctx.MembershipId,
                Detail = $"v{supersedes.AssetVersion} superseded by v{assetVersion}",
                CreatedAtUtc = clock.UtcNow
            }, ct);
        }
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = caseId, Action = "case.handoff-created",
            ActorMembershipId = ctx.MembershipId,
            Detail = $"v{assetVersion}{(task is null ? " (incoming)" : $" → {task.Title}")}",
            CreatedAtUtc = clock.UtcNow
        }, ct);
        await partnerEvents.FanOutAsync(ctx.OrgId,
            Domain.Integration.PartnerEventTypes.HandoffCreated, $"handoff:{handoff.HandoffId:N}", kase.CaseNumber,
            System.Text.Json.JsonSerializer.Serialize(new { caseNumber = kase.CaseNumber, assetVersion }), ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<HandoffDetails>.Fail(Errors.Conflict("Handoff changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "handoff.created",
            "case", caseId.ToString(), "success", detail: $"v{assetVersion}", ct: ct);
        return Result<HandoffDetails>.Ok(ToDetails(handoff));
    }

    public async Task<Result<HandoffDetails>> CancelAsync(
        MembershipContext ctx, Guid caseId, Guid handoffId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.cancel")) return Result<HandoffDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<HandoffDetails>.Fail(writable.Error);
        var handoff = await handoffs.GetAsync(handoffId, ct);
        if (handoff is null || handoff.OrgId != ctx.OrgId || handoff.CaseId != caseId)
            return Result<HandoffDetails>.Fail(Errors.NotFound("handoff", handoffId.ToString()));
        if (handoff.Status != DesignHandoffStatus.Active)
            return Result<HandoffDetails>.Fail(Errors.Conflict("Only an active handoff can be cancelled."));
        handoff.Status = DesignHandoffStatus.Cancelled;
        await handoffs.UpdateAsync(handoff, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = caseId, Action = "case.handoff-cancelled",
            ActorMembershipId = ctx.MembershipId,
            Detail = $"v{handoff.AssetVersion}",
            CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<HandoffDetails>.Fail(Errors.Conflict("Handoff changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "handoff.cancelled",
            "case", caseId.ToString(), "success", ct: ct);
        return Result<HandoffDetails>.Ok(ToDetails(handoff));
    }

    private static HandoffDetails ToDetails(DesignHandoff h) => new(
        h.HandoffId, h.CaseId, h.AssetId, h.AssetVersion, h.TaskId,
        h.SupersedesHandoffId, h.Note, h.Status.ToString(),
        h.CreatedByMembershipId, h.CreatedAtUtc, h.SourceRevisionNumber);
}
