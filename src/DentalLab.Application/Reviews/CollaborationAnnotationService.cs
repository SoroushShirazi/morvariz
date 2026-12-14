// Feature 39: 2D image annotations. Session-scoped, asset-version-bound,
// normalized coordinates. Visibility is inherited from the session; every
// read/write requires active session participation, and portal callers
// additionally pass the portal asset-visibility gate per annotation target.
// Rows are immutable except the Open/Resolved lifecycle with notes.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Portal;
using DentalLab.Application.Reviews.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Reviews;

namespace DentalLab.Application.Reviews;

public sealed record PortalAnnotationView(
    Guid AnnotationId, Guid SessionId, Guid CaseId, Guid AssetId, int AssetVersion,
    double X, double Y, string Body, string Status, bool IsMine, string Side,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? ResolvedAtUtc, string? ResolutionNote, bool CanResolve);

public sealed class CollaborationAnnotationService(
    ICollaborationAnnotationStore annotations,
    IReviewStore reviews,
    ICaseStore cases,
    IAssetStore assets,
    ICaseAssetLinkStore links,
    IMembershipStore memberships,
    IDentistPortalScopeStore portalScopes,
    ICustomerAccountStore accounts,
    IOrganizationStore orgs,
    NotificationService notifications,
    ICaseTrackingRealtimePublisher tracking,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private sealed record Access(
        ReviewSession Session, bool IsPortal, bool CanWrite);

    private async Task<Result<Access>> EnsureAccessAsync(
        MembershipContext ctx, Guid sessionId, bool requireJoined, bool write, CancellationToken ct)
    {
        // Portal routes must always present a clinic scope: a scope-less caller
        // (even with cases.read via owner bypass) must never take the staff
        // branch on a /portal/* path.
        if (ctx.PortalClinicId is null)
            return Result<Access>.Fail(Errors.Forbidden(
                "Portal access requires a clinic-scoped membership."));
        var isPortal = true;
        if (!ctx.Has("portal.read"))
            return Result<Access>.Fail(Errors.Forbidden());
        {
            var membership = await memberships.GetAsync(ctx.MembershipId, ct);
            if (membership is null || membership.Status != MembershipStatus.Active
                || membership.OrgId != ctx.OrgId || membership.TokenVersion != ctx.TokenVersion)
                return Result<Access>.Fail(Errors.AuthenticationFailed());
            var scope = await portalScopes.GetByMembershipAsync(ctx.MembershipId, ct);
            if (scope is null || scope.OrgId != ctx.OrgId || scope.ClinicId != ctx.PortalClinicId)
                return Result<Access>.Fail(Errors.Forbidden(
                    "Portal access requires a clinic-scoped membership."));
        }
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null || org.Status != OrgStatus.Active)
            return Result<Access>.Fail(Errors.Forbidden(
                "This organization is not available; contact the laboratory."));
        var session = await reviews.GetSessionAsync(ctx.OrgId, sessionId, ct);
        if (session is null)
            return Result<Access>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        var kase = await cases.GetAsync(session.CaseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId
            || (isPortal && kase.ClinicId != ctx.PortalClinicId))
            return Result<Access>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        var participant = await reviews.GetParticipantAsync(ctx.OrgId, sessionId, ctx.MembershipId, ct);
        if (participant is null || participant.Status == ReviewParticipantStatuses.Removed)
            return Result<Access>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        if (requireJoined && participant.Status != ReviewParticipantStatuses.Joined)
            return Result<Access>.Fail(Errors.Conflict("Join the review session before contributing."));
        var canWrite = true;
        if (isPortal)
        {
            var account = await accounts.GetByClinicAsync(ctx.OrgId, kase.ClinicId, ct);
            if (!CustomerAccountPolicy.AllowsPortalRead(account?.Status))
                return Result<Access>.Fail(Errors.Forbidden(
                    "This customer account is closed. Contact the laboratory for assistance."));
            canWrite = CustomerAccountPolicy.AllowsPortalWrite(account?.Status);
            var link = await links.GetLinkAsync(ctx.OrgId, session.CaseId, session.AssetId, ct);
            if (link is null || !link.PortalVisible)
                return Result<Access>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        }
        if (write)
        {
            var writable = await EnsureWritableAsync(ctx.OrgId, ct);
            if (writable.IsFailure) return Result<Access>.Fail(writable.Error);
            if (isPortal && !canWrite)
                return Result<Access>.Fail(Errors.Forbidden(
                    "This customer account is read-only. New orders, messages and uploads are disabled."));
        }
        return Result<Access>.Ok(new Access(session, isPortal, canWrite));
    }

    private async Task<string> MapSideAsync(Guid membershipId, CancellationToken ct) =>
        await portalScopes.GetByMembershipAsync(membershipId, ct) is not null ? "Clinic" : "Laboratory";

    private async Task<bool> TargetVisibleAsync(
        MembershipContext ctx, Access access, Guid assetId, CancellationToken ct)
    {
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted) return false;
        var link = await links.GetLinkAsync(ctx.OrgId, access.Session.CaseId, assetId, ct);
        if (link is null) return false;
        if (!access.IsPortal) return true;
        return link.PortalVisible || asset.UploadedByMembershipId == ctx.MembershipId;
    }

    private async Task<PortalAnnotationView> ToViewAsync(
        MembershipContext ctx, CollaborationAnnotation a, CancellationToken ct) => new(
        a.AnnotationId, a.SessionId, a.CaseId, a.AssetId, a.AssetVersion, a.X, a.Y,
        a.Body, a.Status, a.CreatedByMembershipId == ctx.MembershipId,
        await MapSideAsync(a.CreatedByMembershipId, ct),
        a.CreatedAtUtc, a.UpdatedAtUtc, a.ResolvedAtUtc, a.ResolutionNote,
        a.Status == CollaborationAnnotationStatuses.Open);

    public async Task<Result<IReadOnlyList<PortalAnnotationView>>> ListAsync(
        MembershipContext ctx, Guid sessionId, Guid? assetId, CancellationToken ct = default)
    {
        var access = await EnsureAccessAsync(ctx, sessionId, requireJoined: false, write: false, ct);
        if (access.IsFailure) return Result<IReadOnlyList<PortalAnnotationView>>.Fail(access.Error);
        var rows = await annotations.ListBySessionAsync(ctx.OrgId, sessionId, ct);
        if (assetId.HasValue) rows = rows.Where(a => a.AssetId == assetId.Value).ToList();
        var result = new List<PortalAnnotationView>();
        foreach (var row in rows)
        {
            if (access.Value.IsPortal && !await TargetVisibleAsync(ctx, access.Value, row.AssetId, ct)) continue;
            result.Add(await ToViewAsync(ctx, row, ct));
        }
        return Result<IReadOnlyList<PortalAnnotationView>>.Ok(result);
    }

    public async Task<Result<PortalAnnotationView>> CreateAsync(
        MembershipContext ctx, Guid sessionId, Guid assetId, double x, double y, string body,
        CancellationToken ct = default)
    {
        var access = await EnsureAccessAsync(ctx, sessionId, requireJoined: true, write: true, ct);
        if (access.IsFailure) return Result<PortalAnnotationView>.Fail(access.Error);
        if (double.IsNaN(x) || double.IsNaN(y) || x is < 0 or > 1 || y is < 0 or > 1)
            return Result<PortalAnnotationView>.Fail(Errors.Validation("Annotation coordinates must be normalized (0-1)."));
        body = (body ?? string.Empty).Trim();
        if (body.Length is < 1 or > 2000)
            return Result<PortalAnnotationView>.Fail(Errors.Validation("Annotation text must be 1-2000 characters."));
        if (access.Value.Session.Status != ReviewSessionStatuses.Open)
            return Result<PortalAnnotationView>.Fail(Errors.Conflict("Only an open review session can receive annotations."));
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<PortalAnnotationView>.Fail(Errors.NotFound("asset", assetId.ToString()));
        var link = await links.GetLinkAsync(ctx.OrgId, access.Value.Session.CaseId, assetId, ct);
        if (link is null)
            return Result<PortalAnnotationView>.Fail(Errors.Validation("The annotation must target a file linked to this case."));
        if (access.Value.IsPortal && !link.PortalVisible && asset.UploadedByMembershipId != ctx.MembershipId)
            return Result<PortalAnnotationView>.Fail(Errors.NotFound("asset", assetId.ToString()));
        var row = new CollaborationAnnotation
        {
            AnnotationId = Guid.NewGuid(), OrgId = ctx.OrgId, SessionId = sessionId,
            CaseId = access.Value.Session.CaseId, AssetId = asset.AssetId, AssetVersion = asset.Version,
            X = x, Y = y, Body = body, Status = CollaborationAnnotationStatuses.Open,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await annotations.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<PortalAnnotationView>.Fail(Errors.Conflict("The annotation could not be saved; retry the operation.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "review.annotation-created",
            "review-session", sessionId.ToString(), "success",
            detail: $"asset={assetId} v{asset.Version} ({x:0.###},{y:0.###})", ct: ct);
        await uow.SaveChangesAsync(ct);
        await NotifyJoinedAsync(ctx, access.Value.Session, NotificationEvents.ReviewAnnotationAdded, row.AnnotationId, ct);
        await PublishAsync(ctx, access.Value.Session, ct);
        return Result<PortalAnnotationView>.Ok(await ToViewAsync(ctx, row, ct));
    }

    public async Task<Result<PortalAnnotationView>> ResolveAsync(
        MembershipContext ctx, Guid annotationId, string note, CancellationToken ct = default)
    {
        var found = await LoadForWriteAsync(ctx, annotationId, ct);
        if (found.IsFailure) return Result<PortalAnnotationView>.Fail(found.Error);
        var (session, row) = found.Value;
        if (row.Status != CollaborationAnnotationStatuses.Open)
            return Result<PortalAnnotationView>.Fail(Errors.Conflict("The annotation is already resolved."));
        note = (note ?? string.Empty).Trim();
        if (note.Length is < 3 or > 1000)
            return Result<PortalAnnotationView>.Fail(Errors.Validation("A resolution note of 3-1000 characters is required."));
        row.Status = CollaborationAnnotationStatuses.Resolved;
        row.ResolvedByMembershipId = ctx.MembershipId;
        row.ResolvedAtUtc = clock.UtcNow;
        row.ResolutionNote = note;
        row.UpdatedAtUtc = clock.UtcNow;
        await annotations.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<PortalAnnotationView>.Fail(Errors.Conflict("The annotation changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "review.annotation-resolved",
            "review-session", session.SessionId.ToString(), "success",
            detail: row.AnnotationId.ToString(), ct: ct);
        await uow.SaveChangesAsync(ct);
        await NotifyJoinedAsync(ctx, session, NotificationEvents.ReviewAnnotationResolved, row.AnnotationId, ct);
        await PublishAsync(ctx, session, ct);
        return Result<PortalAnnotationView>.Ok(await ToViewAsync(ctx, row, ct));
    }

    public async Task<Result<PortalAnnotationView>> ReopenAsync(
        MembershipContext ctx, Guid annotationId, string? note, CancellationToken ct = default)
    {
        var found = await LoadForWriteAsync(ctx, annotationId, ct);
        if (found.IsFailure) return Result<PortalAnnotationView>.Fail(found.Error);
        var (session, row) = found.Value;
        if (row.Status != CollaborationAnnotationStatuses.Resolved)
            return Result<PortalAnnotationView>.Fail(Errors.Conflict("Only a resolved annotation can be reopened."));
        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note is not null && note.Length is < 3 or > 1000)
            return Result<PortalAnnotationView>.Fail(Errors.Validation("A reopen note of 3-1000 characters is required."));
        row.Status = CollaborationAnnotationStatuses.Open;
        row.ResolvedByMembershipId = null;
        row.ResolvedAtUtc = null;
        row.ResolutionNote = note;
        row.UpdatedAtUtc = clock.UtcNow;
        await annotations.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<PortalAnnotationView>.Fail(Errors.Conflict("The annotation changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "review.annotation-reopened",
            "review-session", session.SessionId.ToString(), "success",
            detail: row.AnnotationId.ToString(), ct: ct);
        await uow.SaveChangesAsync(ct);
        await PublishAsync(ctx, session, ct);
        return Result<PortalAnnotationView>.Ok(await ToViewAsync(ctx, row, ct));
    }

    private async Task<Result<(ReviewSession Session, CollaborationAnnotation Row)>> LoadForWriteAsync(
        MembershipContext ctx, Guid annotationId, CancellationToken ct)
    {
        var row = await annotations.GetAsync(ctx.OrgId, annotationId, ct);
        if (row is null) return Result<(ReviewSession, CollaborationAnnotation)>.Fail(
            Errors.NotFound("annotation", annotationId.ToString()));
        var access = await EnsureAccessAsync(ctx, row.SessionId, requireJoined: true, write: true, ct);
        if (access.IsFailure) return Result<(ReviewSession, CollaborationAnnotation)>.Fail(access.Error);
        if (access.Value.Session.Status != ReviewSessionStatuses.Open)
            return Result<(ReviewSession, CollaborationAnnotation)>.Fail(
                Errors.Conflict("Only an open review session can be changed."));
        return Result<(ReviewSession, CollaborationAnnotation)>.Ok((access.Value.Session, row));
    }

    private async Task NotifyJoinedAsync(
        MembershipContext ctx, ReviewSession session, string eventType, Guid uniqueId,
        CancellationToken ct)
    {
        var participants = await reviews.ListParticipantsAsync(ctx.OrgId, session.SessionId, ct);
        foreach (var p in participants.Where(p => p.Status == ReviewParticipantStatuses.Joined
            && p.MembershipId != ctx.MembershipId).Take(50))
        {
            var member = await memberships.GetAsync(p.MembershipId, ct);
            if (member is null || member.OrgId != ctx.OrgId || member.UserId == Guid.Empty) continue;
            _ = await notifications.CreateAsync(ctx.OrgId, member.UserId, eventType, "design",
                "review-session", session.SessionId, session.CaseId, ctx.MembershipId, ct,
                dedupeKey: $"{eventType}:review-session:{uniqueId:N}:{member.UserId:N}");
        }
    }

    private async Task PublishAsync(MembershipContext ctx, ReviewSession session, CancellationToken ct)
    {
        var recipients = (await reviews.ListParticipantsAsync(ctx.OrgId, session.SessionId, ct))
            .Where(p => p.Status == ReviewParticipantStatuses.Joined && p.MembershipId != ctx.MembershipId)
            .Select(p => p.MembershipId).Distinct().ToList();
        if (recipients.Count == 0) return;
        tracking.PublishToRecipients(ctx.OrgId, session.CaseId, "annotation", recipients);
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
}
