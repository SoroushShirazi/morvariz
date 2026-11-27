// G09-S3 revision requests: version-anchored review text with an explicit
// lifecycle (Open → Resolved | Open → Rejected, terminal, no reopen). Requests
// never mutate workflow state and never auto-close on new versions. Reads need
// cases.read; create/resolve/reject need cases.update; every mutation is
// audited and recorded in case history. Cross-org ids are blind 404s.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Cases;

public sealed record DesignRevisionRequestDetails(
    Guid RequestId, Guid CaseId, Guid AssetId, int AssetVersion, string Body,
    string Status, string? ResolutionNote, Guid CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc, Guid? ResolvedByMembershipId, DateTimeOffset? ResolvedAtUtc,
    string? Tooth = null);

public sealed class DesignRevisionService(
    ICaseStore cases,
    IAssetStore assets,
    ICaseAssetLinkStore caseAssets,
    IDesignRevisionRequestStore requests,
    ICaseHistoryStore history,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    NotificationService notifications,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<DesignRevisionRequestDetails>> CreateAsync(
        MembershipContext ctx, Guid caseId, Guid assetId, string body,
        CancellationToken ct = default)
        => await CreateAsync(ctx, caseId, assetId, body, null, ct);

    public async Task<Result<DesignRevisionRequestDetails>> CreateAsync(
        MembershipContext ctx, Guid caseId, Guid assetId, string body, string? tooth,
        CancellationToken ct = default)
    {
        if (!ctx.Has("cases.update")) return Result<DesignRevisionRequestDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<DesignRevisionRequestDetails>.Fail(writable.Error);

        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<DesignRevisionRequestDetails>.Fail(Errors.NotFound("case", caseId.ToString()));

        // A request must anchor to an exact linked version — vague requests are 422.
        if (assetId == Guid.Empty)
            return Result<DesignRevisionRequestDetails>.Fail(Errors.Validation("A revision request must target a case file version."));
        body = (body ?? string.Empty).Trim();
        if (body.Length < 1 || body.Length > 2000)
            return Result<DesignRevisionRequestDetails>.Fail(Errors.Validation("Request text must be 1-2000 characters."));
        var normalizedTooth = string.IsNullOrWhiteSpace(tooth) ? null : tooth.Trim();
        if (normalizedTooth is not null && !ToothNumbering.IsValidFdi(normalizedTooth))
            return Result<DesignRevisionRequestDetails>.Fail(
                Errors.Validation("Tooth must be FDI notation (11-48 permanent, 51-85 deciduous)."));

        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<DesignRevisionRequestDetails>.Fail(Errors.NotFound("asset", assetId.ToString()));
        if (!await caseAssets.ExistsAsync(ctx.OrgId, caseId, assetId, ct))
            return Result<DesignRevisionRequestDetails>.Fail(Errors.Validation("A revision request must target a file linked to this case."));

        var request = new DesignRevisionRequest
        {
            RequestId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            AssetId = assetId,
            AssetVersion = asset.Version,
            Body = body,
            Tooth = normalizedTooth,
            Status = RevisionRequestStatuses.Open,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await requests.AddAsync(request, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = "case.review-requested",
            ActorMembershipId = ctx.MembershipId,
            Detail = $"v{asset.Version} {asset.FileName}",
            CreatedAtUtc = clock.UtcNow
        }, ct);
        // B68: case-assignee inbox (same UoW; idempotent per key). No assignee → no
        // legitimate reviewer on record → no notification (never broadcast).
        await NotifyMemberAsync(ctx, caseId, kase.AssignedMembershipId,
            NotificationEvents.ReviewRequested, "design", "review", request.RequestId, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<DesignRevisionRequestDetails>.Fail(Errors.Conflict("The request could not be saved; retry the operation."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "review.requested",
            "case", caseId.ToString(), "success", detail: $"v{asset.Version} {asset.FileName}", ct: ct);
        return Result<DesignRevisionRequestDetails>.Ok(ToDetails(request));
    }

    public async Task<Result<IReadOnlyList<DesignRevisionRequestDetails>>> ListAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<IReadOnlyList<DesignRevisionRequestDetails>>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<DesignRevisionRequestDetails>>.Fail(Errors.NotFound("case", caseId.ToString()));
        var rows = await requests.ListByCaseAsync(ctx.OrgId, caseId, ct);
        return Result<IReadOnlyList<DesignRevisionRequestDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result> ResolveAsync(
        MembershipContext ctx, Guid caseId, Guid requestId, string resolutionNote,
        CancellationToken ct = default)
        => await CloseAsync(ctx, caseId, requestId, resolutionNote, RevisionRequestStatuses.Resolved,
            "case.review-resolved", "review.resolved", ct);

    public async Task<Result> RejectAsync(
        MembershipContext ctx, Guid caseId, Guid requestId, string resolutionNote,
        CancellationToken ct = default)
        => await CloseAsync(ctx, caseId, requestId, resolutionNote, RevisionRequestStatuses.Rejected,
            "case.review-rejected", "review.rejected", ct);

    private async Task<Result> CloseAsync(
        MembershipContext ctx, Guid caseId, Guid requestId, string resolutionNote,
        string status, string eventAction, string auditAction, CancellationToken ct)
    {
        if (!ctx.Has("cases.update")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;

        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        var request = await requests.GetAsync(requestId, ct);
        if (request is null || request.OrgId != ctx.OrgId || request.CaseId != caseId)
            return Result.Fail(Errors.NotFound("revision-request", requestId.ToString()));
        if (request.Status != RevisionRequestStatuses.Open)
            return Result.Fail(Errors.Conflict($"This request is already {request.Status}."));

        resolutionNote = (resolutionNote ?? string.Empty).Trim();
        if (resolutionNote.Length < 3 || resolutionNote.Length > 1000)
            return Result.Fail(Errors.Validation("A resolution note of 3-1000 characters is required."));

        request.Status = status;
        request.ResolutionNote = resolutionNote;
        request.ResolvedByMembershipId = ctx.MembershipId;
        request.ResolvedAtUtc = clock.UtcNow;
        await requests.UpdateAsync(request, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = eventAction,
            ActorMembershipId = ctx.MembershipId,
            Reason = resolutionNote,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        // B68: request-creator inbox (same UoW; idempotent per key).
        await NotifyMemberAsync(ctx, caseId, request.CreatedByMembershipId,
            status == RevisionRequestStatuses.Resolved
                ? NotificationEvents.ReviewResolved
                : NotificationEvents.ReviewRejected,
            "design", "review", request.RequestId, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result.Fail(Errors.Conflict("The request changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), auditAction,
            "case", caseId.ToString(), "success", detail: requestId.ToString(),
            reason: resolutionNote, ct: ct);
        return Result.Ok();
    }

    /// <summary>B68 member inbox for review events. Same-UoW idempotent creation;
    /// inactive/foreign members, empty ids, and the acting user are skipped.</summary>
    private async Task NotifyMemberAsync(
        MembershipContext ctx, Guid caseId, Guid? recipientMembershipId,
        string eventType, string category, string resourceType, Guid resourceId,
        CancellationToken ct)
    {
        if (!recipientMembershipId.HasValue) return;
        var member = await memberships.GetAsync(recipientMembershipId.Value, ct);
        if (member is null || member.OrgId != ctx.OrgId
            || member.Status != Domain.Identity.MembershipStatus.Active) return;
        if (member.UserId == Guid.Empty || member.UserId == ctx.UserId) return;
        _ = await notifications.CreateAsync(ctx.OrgId, member.UserId, eventType, category,
            resourceType, resourceId, caseId, ctx.MembershipId, ct,
            dedupeKey: $"{eventType}:{resourceType}:{resourceId:N}:{member.UserId:N}");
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

    private static DesignRevisionRequestDetails ToDetails(DesignRevisionRequest r) => new(
        r.RequestId, r.CaseId, r.AssetId, r.AssetVersion, r.Body, r.Status,
        r.ResolutionNote, r.CreatedByMembershipId, r.CreatedAtUtc,
        r.ResolvedByMembershipId, r.ResolvedAtUtc, r.Tooth);
}
