// MP17: collaborative 3D review application service.
// Durable sessions pin one exact immutable asset version; anchors are validated
// against that geometry; comments/assignments/lifecycle are persisted; presence is
// authenticated polling with expiry. No formal approval or production state is
// changed by this service.

using System.Security.Cryptography;
using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Comparison.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Files;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Mesh;
using DentalLab.Application.Mesh.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Portal;
using DentalLab.Application.Reviews.Ports;
using DentalLab.Application.Studio.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Files;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Reviews;
using DentalLab.Domain.Studio;

namespace DentalLab.Application.Reviews;

public sealed record ReviewAnchorInput(
    Guid AssetId, int AssetVersion, string Sha256,
    double X, double Y, double Z, string? ObjectName = null, int? FaceIndex = null);

public sealed record ReviewAnchorView(
    Guid AssetId, int AssetVersion, string Sha256,
    double X, double Y, double Z, string? ObjectName, int? FaceIndex,
    string CoordinateSpace, double SurfaceDistance, double Tolerance);

public sealed record CreateReviewSessionInput(
    Guid AssetId, string Title, string? Scope, Guid? DesignRevisionId,
    IReadOnlyList<Guid>? InvitedMembershipIds);

public sealed record ReviewParticipantView(
    Guid MembershipId, string Role, string Status,
    Guid InvitedByMembershipId, DateTimeOffset InvitedAtUtc,
    DateTimeOffset? JoinedAtUtc, DateTimeOffset? RemovedAtUtc);

public sealed record ReviewAssignmentView(
    Guid AssignmentId, Guid AssignedToMembershipId, Guid AssignedByMembershipId,
    DateTimeOffset AssignedAtUtc, DateTimeOffset? EndedAtUtc,
    Guid? EndedByMembershipId, string? Note);

public sealed record ReviewCommentView(
    Guid CommentId, Guid ItemId, Guid AuthorMembershipId, string Body,
    Guid? ParentCommentId, DateTimeOffset CreatedAtUtc, DateTimeOffset? EditedAtUtc);

public sealed record ReviewEvidenceView(
    string Kind, Guid Id, string Title, string Detail, string? Unit, DateTimeOffset? AtUtc);

public sealed record ReviewItemSummary(
    Guid ItemId, string Category, string Title, string Body, string Status, string? Tooth,
    ReviewAnchorView? Anchor, Guid? AssigneeMembershipId,
    int CommentCount, Guid CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? ResolvedAtUtc, Guid? ResolvedByMembershipId, string? ResolutionNote,
    Guid? MeasurementId, Guid? MeshAnalysisId, Guid? MeshFindingId, Guid? ComparisonId);

public sealed record ReviewItemDetails(
    ReviewItemSummary Item, IReadOnlyList<ReviewCommentView> Comments,
    IReadOnlyList<ReviewAssignmentView> Assignments,
    IReadOnlyList<ReviewEvidenceView> Evidence);

public sealed record ReviewActivityView(
    Guid ActivityId, Guid? ItemId, Guid ActorMembershipId,
    string Action, string Detail, DateTimeOffset CreatedAtUtc);

public sealed record ReviewVersionRef(
    Guid AssetId, int Version, string FileName, DateTimeOffset CreatedAtUtc);

public sealed record ReviewSessionSummary(
    Guid SessionId, Guid CaseId, Guid AssetId, int AssetVersion,
    string AssetFileName, string Title, string Status,
    int OpenItemCount, int ResolvedItemCount, int ParticipantCount,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ClosedAtUtc);

public sealed record ReviewSessionDetails(
    Guid SessionId, Guid CaseId, string CaseNumber,
    Guid? DesignId, Guid? DesignRevisionId, int? DesignRevisionNumber,
    Guid AssetId, int AssetVersion, string AssetSha256, string AssetFileName,
    string Title, string Scope, string Status,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ClosedAtUtc, Guid? ClosedByMembershipId, DateTimeOffset? ReopenedAtUtc,
    IReadOnlyList<ReviewParticipantView> Participants,
    IReadOnlyList<ReviewItemSummary> Items,
    IReadOnlyList<ReviewActivityView> Activity,
    ReviewVersionRef? NewerVersion,
    string RowVersion);

public sealed record CreateReviewItemInput(
    string Category, string Title, string? Body, string? Tooth,
    ReviewAnchorInput? Anchor, Guid? MeasurementId, Guid? MeshAnalysisId,
    Guid? MeshFindingId, Guid? ComparisonId, Guid? AssigneeMembershipId);

public sealed record CreateReviewCommentInput(string Body, Guid? ParentCommentId);

public sealed record AssignReviewItemInput(Guid? AssigneeMembershipId, string? Note);

public sealed record ChangeReviewItemStatusInput(string Status, string? Note);

public sealed record ReviewPresenceMember(
    Guid MembershipId, int ConnectionCount, DateTimeOffset LastSeenUtc, bool Online);

public sealed record ReviewPresenceResult(
    IReadOnlyList<ReviewPresenceMember> Participants,
    DateTimeOffset ServerNowUtc, int OnlineWindowSeconds);

public sealed class ReviewService(
    IReviewStore reviews,
    IAssetStore assets,
    IFileStore files,
    ICaseAssetLinkStore links,
    ICaseStore cases,
    IRestorationDesignStore designs,
    IMeasurementStore measurements,
    IMeshAnalysisStore analyses,
    IModelComparisonStore comparisons,
    IMembershipStore memberships,
    IOrganizationStore orgs,
    ICustomerAccountStore accounts,
    IDentistPortalScopeStore portalScopes,
    ICaseTrackingRealtimePublisher tracking,
    NotificationService notifications,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private sealed record PortalCaseAccess(Case Case, bool CanWrite);

    public const int PresenceOnlineWindowSeconds = 45;
    private const int MaxItems = 500;
    private const int MaxParticipants = 50;
    private const int MaxComments = 500;
    private const int MaxActivity = 100;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    // ---------------- session ----------------

    public async Task<Result<ReviewSessionSummary>> CreateSessionAsync(
        MembershipContext ctx, Guid caseId, CreateReviewSessionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("design.review")) return Result<ReviewSessionSummary>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ReviewSessionSummary>.Fail(writable.Error);

        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<ReviewSessionSummary>.Fail(Errors.NotFound("case", caseId.ToString()));
        var asset = await assets.GetAsync(input.AssetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<ReviewSessionSummary>.Fail(Errors.NotFound("asset", input.AssetId.ToString()));
        if (!await links.ExistsAsync(ctx.OrgId, caseId, asset.AssetId, ct))
            return Result<ReviewSessionSummary>.Fail(Errors.Validation("The asset is not linked to this case."));

        var title = (input.Title ?? string.Empty).Trim();
        if (title.Length is < 3 or > 200)
            return Result<ReviewSessionSummary>.Fail(Errors.Validation("Title must be 3-200 characters."));
        var scope = (input.Scope ?? string.Empty).Trim();
        if (scope.Length > 2000)
            return Result<ReviewSessionSummary>.Fail(Errors.Validation("Scope must be at most 2000 characters."));

        Guid? designId = null;
        int? revisionNumber = null;
        if (input.DesignRevisionId is Guid revisionId)
        {
            var revisionRows = await designs.ListRevisionsAsync(ctx.OrgId, caseId, ct);
            var revision = revisionRows.FirstOrDefault(r => r.RevisionId == revisionId);
            if (revision is null)
                return Result<ReviewSessionSummary>.Fail(Errors.NotFound("design-revision", revisionId.ToString()));
            designId = revision.DesignId;
            revisionNumber = revision.RevisionNumber;
        }

        var session = new ReviewSession
        {
            SessionId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            DesignId = designId,
            DesignRevisionId = input.DesignRevisionId,
            DesignRevisionNumber = revisionNumber,
            AssetId = asset.AssetId,
            AssetVersion = asset.Version,
            AssetSha256 = asset.Sha256,
            AssetFileName = asset.FileName,
            Title = title,
            Scope = scope,
            Status = ReviewSessionStatuses.Open,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await reviews.AddSessionAsync(session, ct);
        await reviews.AddParticipantAsync(new ReviewParticipant
        {
            ParticipantId = Guid.NewGuid(),
            SessionId = session.SessionId,
            OrgId = ctx.OrgId,
            MembershipId = ctx.MembershipId,
            Role = ReviewParticipantRoles.Initiator,
            Status = ReviewParticipantStatuses.Joined,
            InvitedByMembershipId = ctx.MembershipId,
            InvitedAtUtc = clock.UtcNow,
            JoinedAtUtc = clock.UtcNow
        }, ct);
        await AddActivityAsync(ctx, session.SessionId, null, ReviewActions.SessionCreated,
            $"pinned v{asset.Version} ({asset.FileName})", ct);

        var invited = (input.InvitedMembershipIds ?? [])
            .Where(id => id != Guid.Empty && id != ctx.MembershipId)
            .Distinct()
            .Take(MaxParticipants - 1)
            .ToList();
        foreach (var membershipId in invited)
        {
            var member = await memberships.GetAsync(membershipId, ct);
            if (member is null || member.OrgId != ctx.OrgId || member.Status != MembershipStatus.Active)
                return Result<ReviewSessionSummary>.Fail(
                    Errors.Validation("Every invited participant must be an active member of this organization."));
            var participant = new ReviewParticipant
            {
                ParticipantId = Guid.NewGuid(),
                SessionId = session.SessionId,
                OrgId = ctx.OrgId,
                MembershipId = membershipId,
                Role = ReviewParticipantRoles.Reviewer,
                Status = ReviewParticipantStatuses.Invited,
                InvitedByMembershipId = ctx.MembershipId,
                InvitedAtUtc = clock.UtcNow
            };
            await reviews.AddParticipantAsync(participant, ct);
            await AddActivityAsync(ctx, session.SessionId, null, ReviewActions.ParticipantInvited,
                membershipId.ToString(), ct);
            await NotifyAsync(ctx.OrgId, member.UserId, NotificationEvents.ReviewSessionInvited,
                participant.ParticipantId, session.SessionId, caseId, ctx.MembershipId, ct);
        }

        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "review.session-created", "review-session", session.SessionId.ToString(), "success",
            detail: $"case={caseId}; asset={asset.AssetId}; v{asset.Version}; invited={invited.Count}", ct: ct);
    await PublishSessionHintAsync(ctx, session, "review", ct, invited);
        await uow.SaveChangesAsync(ct);
        return Result<ReviewSessionSummary>.Ok(ToSummary(session, 0, 0, invited.Count + 1));
    }

    public async Task<Result<IReadOnlyList<ReviewSessionSummary>>> ListSessionsAsync(
        MembershipContext ctx, Guid caseId, Guid? assetId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<IReadOnlyList<ReviewSessionSummary>>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<ReviewSessionSummary>>.Fail(Errors.NotFound("case", caseId.ToString()));
        var rows = await reviews.ListSessionsAsync(ctx.OrgId, caseId, assetId, ct);
        var result = new List<ReviewSessionSummary>();
        foreach (var session in rows)
        {
            var participant = await reviews.GetParticipantAsync(ctx.OrgId, session.SessionId, ctx.MembershipId, ct);
            if (participant is null || participant.Status == ReviewParticipantStatuses.Removed) continue;
            var items = await reviews.ListItemsAsync(ctx.OrgId, session.SessionId, ct);
            var participants = await reviews.ListParticipantsAsync(ctx.OrgId, session.SessionId, ct);
            var active = participants.Count(p => p.Status != ReviewParticipantStatuses.Removed);
            result.Add(ToSummary(session,
                items.Count(i => ReviewItemStatuses.IsOpen(i.Status)),
                items.Count(i => i.Status == ReviewItemStatuses.Resolved),
                active));
        }
        return Result<IReadOnlyList<ReviewSessionSummary>>.Ok(result);
    }

    public async Task<Result<ReviewSessionDetails>> GetSessionAsync(
        MembershipContext ctx, Guid sessionId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<ReviewSessionDetails>.Fail(Errors.Forbidden());
        var session = await reviews.GetSessionAsync(ctx.OrgId, sessionId, ct);
        if (session is null) return Result<ReviewSessionDetails>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        var participant = await reviews.GetParticipantAsync(ctx.OrgId, sessionId, ctx.MembershipId, ct);
        if (participant is null || participant.Status == ReviewParticipantStatuses.Removed)
            return Result<ReviewSessionDetails>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        return Result<ReviewSessionDetails>.Ok(await BuildSessionDetailsAsync(ctx, session, ct));
    }

    public async Task<Result<ReviewSessionDetails>> JoinSessionAsync(
        MembershipContext ctx, Guid sessionId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<ReviewSessionDetails>.Fail(Errors.Forbidden());
        var session = await reviews.GetSessionAsync(ctx.OrgId, sessionId, ct);
        if (session is null) return Result<ReviewSessionDetails>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        var participant = await reviews.GetParticipantAsync(ctx.OrgId, sessionId, ctx.MembershipId, ct);
        if (participant is null || participant.Status == ReviewParticipantStatuses.Removed)
            return Result<ReviewSessionDetails>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        if (participant.Status == ReviewParticipantStatuses.Invited)
        {
            participant.Status = ReviewParticipantStatuses.Joined;
            participant.JoinedAtUtc = clock.UtcNow;
            await reviews.UpdateParticipantAsync(participant, ct);
            await AddActivityAsync(ctx, sessionId, null, ReviewActions.ParticipantJoined,
                ctx.MembershipId.ToString(), ct);
            await uow.SaveChangesAsync(ct);
    await PublishSessionHintAsync(ctx, session, "review", ct);
        }
        return Result<ReviewSessionDetails>.Ok(await BuildSessionDetailsAsync(ctx, session, ct));
    }

    public async Task<Result<ReviewParticipantView>> InviteParticipantAsync(
        MembershipContext ctx, Guid sessionId, Guid membershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("design.review")) return Result<ReviewParticipantView>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ReviewParticipantView>.Fail(writable.Error);
        var session = await reviews.GetSessionAsync(ctx.OrgId, sessionId, ct);
        if (session is null) return Result<ReviewParticipantView>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        if (session.Status != ReviewSessionStatuses.Open)
            return Result<ReviewParticipantView>.Fail(Errors.Conflict("Only an open review session can be changed."));
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId || member.Status != MembershipStatus.Active)
            return Result<ReviewParticipantView>.Fail(Errors.Validation("The participant must be an active member of this organization."));
        var existing = await reviews.GetParticipantAsync(ctx.OrgId, sessionId, membershipId, ct);
        if (existing is not null && existing.Status != ReviewParticipantStatuses.Removed)
            return Result<ReviewParticipantView>.Fail(Errors.Conflict("This member is already a session participant."));
        var activeCount = (await reviews.ListParticipantsAsync(ctx.OrgId, sessionId, ct))
            .Count(p => p.Status != ReviewParticipantStatuses.Removed);
        if (activeCount >= MaxParticipants)
            return Result<ReviewParticipantView>.Fail(Errors.Conflict("This review session has reached its participant limit."));
        var participant = existing ?? new ReviewParticipant
        {
            ParticipantId = Guid.NewGuid(), SessionId = sessionId, OrgId = ctx.OrgId,
            MembershipId = membershipId, InvitedByMembershipId = ctx.MembershipId,
            InvitedAtUtc = clock.UtcNow
        };
        participant.Status = ReviewParticipantStatuses.Invited;
        participant.Role = ReviewParticipantRoles.Reviewer;
        participant.RemovedAtUtc = null;
        participant.JoinedAtUtc = null;
        if (existing is null) await reviews.AddParticipantAsync(participant, ct);
        else await reviews.UpdateParticipantAsync(participant, ct);
        await AddActivityAsync(ctx, sessionId, null, ReviewActions.ParticipantInvited, membershipId.ToString(), ct);
        await NotifyAsync(ctx.OrgId, member.UserId, NotificationEvents.ReviewSessionInvited,
            participant.ParticipantId, sessionId, session.CaseId, ctx.MembershipId, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "review.participant-invited", "review-session", sessionId.ToString(), "success",
            detail: membershipId.ToString(), ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<ReviewParticipantView>.Ok(ToParticipantView(participant));
    }

    public async Task<Result> RemoveParticipantAsync(
        MembershipContext ctx, Guid sessionId, Guid membershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("design.review")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var session = await reviews.GetSessionAsync(ctx.OrgId, sessionId, ct);
        if (session is null) return Result.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        if (session.CreatedByMembershipId == membershipId)
            return Result.Fail(Errors.Conflict("The session initiator cannot be removed."));
        var participant = await reviews.GetParticipantAsync(ctx.OrgId, sessionId, membershipId, ct);
        if (participant is null || participant.Status == ReviewParticipantStatuses.Removed)
            return Result.Fail(Errors.NotFound("participant", membershipId.ToString()));
        participant.Status = ReviewParticipantStatuses.Removed;
        participant.RemovedAtUtc = clock.UtcNow;
        await reviews.UpdateParticipantAsync(participant, ct);
        await AddActivityAsync(ctx, sessionId, null, ReviewActions.ParticipantLeft, membershipId.ToString(), ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "review.participant-removed", "review-session", sessionId.ToString(), "success",
            detail: membershipId.ToString(), ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result<ReviewSessionDetails>> CloseSessionAsync(
        MembershipContext ctx, Guid sessionId, CancellationToken ct = default)
    {
        if (!ctx.Has("design.review")) return Result<ReviewSessionDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ReviewSessionDetails>.Fail(writable.Error);
        var session = await reviews.GetSessionAsync(ctx.OrgId, sessionId, ct);
        if (session is null) return Result<ReviewSessionDetails>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        if (session.Status != ReviewSessionStatuses.Open)
            return Result<ReviewSessionDetails>.Fail(Errors.Conflict("Only an open session can be closed."));
        var items = await reviews.ListItemsAsync(ctx.OrgId, sessionId, ct);
        var unresolved = items.Count(i => ReviewItemStatuses.IsOpen(i.Status));
        if (unresolved > 0)
            return Result<ReviewSessionDetails>.Fail(Errors.Conflict(
                $"{unresolved} review item(s) are still open. Resolve or dismiss them before closing the session."));
        session.Status = ReviewSessionStatuses.Closed;
        session.ClosedAtUtc = clock.UtcNow;
        session.ClosedByMembershipId = ctx.MembershipId;
        await AddActivityAsync(ctx, sessionId, null, ReviewActions.SessionClosed, string.Empty, ct);
        var participantRows = await reviews.ListParticipantsAsync(ctx.OrgId, sessionId, ct);
        foreach (var participant in participantRows.Where(p => p.Status == ReviewParticipantStatuses.Joined && p.MembershipId != ctx.MembershipId))
        {
            var member = await memberships.GetAsync(participant.MembershipId, ct);
            if (member is not null) await NotifyAsync(ctx.OrgId, member.UserId,
                NotificationEvents.ReviewSessionClosed, sessionId, sessionId, session.CaseId,
                ctx.MembershipId, ct);
        }
        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return Result<ReviewSessionDetails>.Fail(Errors.Conflict("The session changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "review.session-closed", "review-session", sessionId.ToString(), "success",
            detail: $"{items.Count} item(s)", ct: ct);
    await PublishSessionHintAsync(ctx, session, "review", ct);
        await uow.SaveChangesAsync(ct);
        return Result<ReviewSessionDetails>.Ok(await BuildSessionDetailsAsync(ctx, session, ct));
    }

    public async Task<Result<ReviewSessionDetails>> ReopenSessionAsync(
        MembershipContext ctx, Guid sessionId, CancellationToken ct = default)
    {
        if (!ctx.Has("design.review")) return Result<ReviewSessionDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ReviewSessionDetails>.Fail(writable.Error);
        var session = await reviews.GetSessionAsync(ctx.OrgId, sessionId, ct);
        if (session is null) return Result<ReviewSessionDetails>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        if (session.Status != ReviewSessionStatuses.Closed)
            return Result<ReviewSessionDetails>.Fail(Errors.Conflict("Only a closed session can be reopened."));
        session.Status = ReviewSessionStatuses.Open;
        session.ReopenedAtUtc = clock.UtcNow;
        session.ClosedAtUtc = null;
        session.ClosedByMembershipId = null;
        await AddActivityAsync(ctx, sessionId, null, ReviewActions.SessionReopened, string.Empty, ct);
        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return Result<ReviewSessionDetails>.Fail(Errors.Conflict("The session changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "review.session-reopened", "review-session", sessionId.ToString(), "success", ct: ct);
    await PublishSessionHintAsync(ctx, session, "review", ct);
        await uow.SaveChangesAsync(ct);
        return Result<ReviewSessionDetails>.Ok(await BuildSessionDetailsAsync(ctx, session, ct));
    }

    // ---------------- items / threads ----------------

    public async Task<Result<ReviewItemDetails>> CreateItemAsync(
        MembershipContext ctx, Guid sessionId, CreateReviewItemInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("design.review")) return Result<ReviewItemDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ReviewItemDetails>.Fail(writable.Error);
        var session = await reviews.GetSessionAsync(ctx.OrgId, sessionId, ct);
        if (session is null) return Result<ReviewItemDetails>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        var actor = await RequireJoinedAsync(ctx, session, ct);
        if (actor.IsFailure) return Result<ReviewItemDetails>.Fail(actor.Error);
        if (session.Status != ReviewSessionStatuses.Open)
            return Result<ReviewItemDetails>.Fail(Errors.Conflict("Only an open review session can receive items."));

        var category = (input.Category ?? string.Empty).Trim();
        if (!ReviewItemCategories.All.Contains(category, StringComparer.Ordinal))
            return Result<ReviewItemDetails>.Fail(Errors.Validation("Unknown review item category."));
        var title = (input.Title ?? string.Empty).Trim();
        if (title.Length is < 3 or > 300)
            return Result<ReviewItemDetails>.Fail(Errors.Validation("Title must be 3-300 characters."));
        var body = (input.Body ?? string.Empty).Trim();
        if (body.Length > 4000)
            return Result<ReviewItemDetails>.Fail(Errors.Validation("Body must be at most 4000 characters."));
        var tooth = string.IsNullOrWhiteSpace(input.Tooth) ? null : input.Tooth.Trim();
        if (tooth is { Length: > 10 })
            return Result<ReviewItemDetails>.Fail(Errors.Validation("Tooth reference must be at most 10 characters."));

        ReviewAnchorView? anchor = null;
        if (input.Anchor is not null)
        {
            var validated = await ValidateAnchorAsync(session, input.Anchor, ct);
            if (validated.IsFailure) return Result<ReviewItemDetails>.Fail(validated.Error);
            anchor = validated.Value;
        }

        var evidence = await ValidateEvidenceAsync(ctx, session, input, ct);
        if (evidence.IsFailure) return Result<ReviewItemDetails>.Fail(evidence.Error);

        if (input.AssigneeMembershipId is Guid assigneeId)
        {
            var assignee = await reviews.GetParticipantAsync(ctx.OrgId, sessionId, assigneeId, ct);
            if (assignee is null || assignee.Status == ReviewParticipantStatuses.Removed)
                return Result<ReviewItemDetails>.Fail(Errors.Validation("The assignee must be a session participant."));
        }

        var item = new ReviewItem
        {
            ItemId = Guid.NewGuid(),
            SessionId = sessionId,
            OrgId = ctx.OrgId,
            Category = category,
            Title = title,
            Body = body,
            Status = ReviewItemStatuses.Open,
            Tooth = tooth,
            AnchorJson = anchor is null ? null : JsonSerializer.Serialize(anchor, JsonOptions),
            MeasurementId = input.MeasurementId,
            MeshAnalysisId = input.MeshAnalysisId,
            MeshFindingId = input.MeshFindingId,
            ComparisonId = input.ComparisonId,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await reviews.AddItemAsync(item, ct);
        await AddActivityAsync(ctx, sessionId, item.ItemId, ReviewActions.ItemCreated,
            $"{category}: {title}", ct);
        if (input.AssigneeMembershipId is Guid newAssignee)
        {
            await reviews.AddAssignmentAsync(new ReviewAssignment
            {
                AssignmentId = Guid.NewGuid(), SessionId = sessionId, ItemId = item.ItemId,
                OrgId = ctx.OrgId, AssignedToMembershipId = newAssignee,
                AssignedByMembershipId = ctx.MembershipId, AssignedAtUtc = clock.UtcNow
            }, ct);
            await AddActivityAsync(ctx, sessionId, item.ItemId, ReviewActions.Assigned,
                newAssignee.ToString(), ct);
            await NotifyMembershipAsync(ctx, newAssignee, NotificationEvents.ReviewItemAssigned,
                item.ItemId, sessionId, session.CaseId, ct);
        }
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "review.item-created", "review-item", item.ItemId.ToString(), "success",
            detail: $"session={sessionId}; category={category}", ct: ct);
    await PublishSessionHintAsync(ctx, session, "review", ct);
        await uow.SaveChangesAsync(ct);
        return Result<ReviewItemDetails>.Ok(await BuildItemDetailsAsync(ctx, session, item, ct));
    }

    public async Task<Result<ReviewItemDetails>> GetItemAsync(
        MembershipContext ctx, Guid sessionId, Guid itemId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<ReviewItemDetails>.Fail(Errors.Forbidden());
        var session = await reviews.GetSessionAsync(ctx.OrgId, sessionId, ct);
        if (session is null) return Result<ReviewItemDetails>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        var actor = await RequireParticipantAsync(ctx, session, ct);
        if (actor.IsFailure) return Result<ReviewItemDetails>.Fail(actor.Error);
        var item = await reviews.GetItemAsync(ctx.OrgId, sessionId, itemId, ct);
        if (item is null) return Result<ReviewItemDetails>.Fail(Errors.NotFound("review-item", itemId.ToString()));
        return Result<ReviewItemDetails>.Ok(await BuildItemDetailsAsync(ctx, session, item, ct));
    }

    public async Task<Result<ReviewCommentView>> AddCommentAsync(
        MembershipContext ctx, Guid sessionId, Guid itemId, CreateReviewCommentInput input,
        CancellationToken ct = default)
    {
        if (!ctx.Has("design.review")) return Result<ReviewCommentView>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ReviewCommentView>.Fail(writable.Error);
        var session = await reviews.GetSessionAsync(ctx.OrgId, sessionId, ct);
        if (session is null) return Result<ReviewCommentView>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        var actor = await RequireJoinedAsync(ctx, session, ct);
        if (actor.IsFailure) return Result<ReviewCommentView>.Fail(actor.Error);
        if (session.Status != ReviewSessionStatuses.Open)
            return Result<ReviewCommentView>.Fail(Errors.Conflict("Only an open review session can receive comments."));
        var item = await reviews.GetItemAsync(ctx.OrgId, sessionId, itemId, ct);
        if (item is null) return Result<ReviewCommentView>.Fail(Errors.NotFound("review-item", itemId.ToString()));
        if (item.Status is ReviewItemStatuses.Resolved or ReviewItemStatuses.Dismissed)
            return Result<ReviewCommentView>.Fail(Errors.Conflict("Reopen the review item before adding a new comment."));
        var body = (input.Body ?? string.Empty).Trim();
        if (body.Length is < 1 or > 4000)
            return Result<ReviewCommentView>.Fail(Errors.Validation("Comment must be 1-4000 characters."));
        Guid? parentId = input.ParentCommentId;
        if (parentId is Guid pid)
        {
            var parentRows = await reviews.ListCommentsAsync(ctx.OrgId, sessionId, itemId, ct);
            if (parentRows.All(c => c.CommentId != pid))
                return Result<ReviewCommentView>.Fail(Errors.Validation("The parent comment does not belong to this item."));
        }
        var comment = new ReviewComment
        {
            CommentId = Guid.NewGuid(), SessionId = sessionId, ItemId = itemId, OrgId = ctx.OrgId,
            AuthorMembershipId = ctx.MembershipId, Body = body, ParentCommentId = parentId,
            CreatedAtUtc = clock.UtcNow
        };
        await reviews.AddCommentAsync(comment, ct);
        if (item.Status == ReviewItemStatuses.Open)
        {
            item.Status = ReviewItemStatuses.InDiscussion;
            item.UpdatedAtUtc = clock.UtcNow;
            await reviews.UpdateItemAsync(item, ct);
        }
        await AddActivityAsync(ctx, sessionId, itemId, ReviewActions.CommentAdded,
            parentId is null ? "new comment" : "reply", ct);
        var participants = await reviews.ListParticipantsAsync(ctx.OrgId, sessionId, ct);
        foreach (var p in participants.Where(p => p.Status == ReviewParticipantStatuses.Joined && p.MembershipId != ctx.MembershipId).Take(MaxParticipants))
            await NotifyMembershipAsync(ctx, p.MembershipId, NotificationEvents.ReviewCommentAdded,
                comment.CommentId, sessionId, session.CaseId, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "review.comment-added", "review-item", itemId.ToString(), "success",
            detail: $"session={sessionId}", ct: ct);
        await uow.SaveChangesAsync(ct);
        await PublishSessionHintAsync(ctx, session, "review", ct);
        return Result<ReviewCommentView>.Ok(ToCommentView(comment));
    }

    public async Task<Result<ReviewAssignmentView>> AssignAsync(
        MembershipContext ctx, Guid sessionId, Guid itemId, AssignReviewItemInput input,
        CancellationToken ct = default)
    {
        if (!ctx.Has("design.review")) return Result<ReviewAssignmentView>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ReviewAssignmentView>.Fail(writable.Error);
        var session = await reviews.GetSessionAsync(ctx.OrgId, sessionId, ct);
        if (session is null) return Result<ReviewAssignmentView>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        var actor = await RequireJoinedAsync(ctx, session, ct);
        if (actor.IsFailure) return Result<ReviewAssignmentView>.Fail(actor.Error);
        if (session.Status != ReviewSessionStatuses.Open)
            return Result<ReviewAssignmentView>.Fail(Errors.Conflict("Only an open review session can be changed."));
        var item = await reviews.GetItemAsync(ctx.OrgId, sessionId, itemId, ct);
        if (item is null) return Result<ReviewAssignmentView>.Fail(Errors.NotFound("review-item", itemId.ToString()));
        if (input.AssigneeMembershipId is Guid assigneeId)
        {
            var participant = await reviews.GetParticipantAsync(ctx.OrgId, sessionId, assigneeId, ct);
            if (participant is null || participant.Status == ReviewParticipantStatuses.Removed)
                return Result<ReviewAssignmentView>.Fail(Errors.Validation("The assignee must be a session participant."));
        }
        var active = await reviews.GetActiveAssignmentAsync(ctx.OrgId, sessionId, itemId, ct);
        if (active is not null)
        {
            active.EndedAtUtc = clock.UtcNow;
            active.EndedByMembershipId = ctx.MembershipId;
            await reviews.UpdateAssignmentAsync(active, ct);
            // Persist the unassignment before any early return: a bare Ok() here
            // used to report success while the row kept its old EndedAtUtc null.
            await uow.SaveChangesAsync(ct);
        }
        await PublishSessionHintAsync(ctx, session, "review", ct);
        if (input.AssigneeMembershipId is not Guid newAssignee)
            return Result<ReviewAssignmentView>.Ok(ToAssignmentView(active ?? new ReviewAssignment
            {
                AssignmentId = Guid.Empty, SessionId = sessionId, ItemId = itemId, OrgId = ctx.OrgId,
                AssignedToMembershipId = Guid.Empty, AssignedByMembershipId = ctx.MembershipId,
                AssignedAtUtc = clock.UtcNow
            }));
        var assignment = new ReviewAssignment
        {
            AssignmentId = Guid.NewGuid(), SessionId = sessionId, ItemId = itemId, OrgId = ctx.OrgId,
            AssignedToMembershipId = newAssignee, AssignedByMembershipId = ctx.MembershipId,
            AssignedAtUtc = clock.UtcNow,
            Note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim()
        };
        await reviews.AddAssignmentAsync(assignment, ct);
        await AddActivityAsync(ctx, sessionId, itemId, ReviewActions.Assigned, newAssignee.ToString(), ct);
        await NotifyMembershipAsync(ctx, newAssignee, NotificationEvents.ReviewItemAssigned,
            itemId, sessionId, session.CaseId, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "review.item-assigned", "review-item", itemId.ToString(), "success",
            detail: newAssignee.ToString(), ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<ReviewAssignmentView>.Ok(ToAssignmentView(assignment));
    }

    public async Task<Result<ReviewItemDetails>> ChangeStatusAsync(
        MembershipContext ctx, Guid sessionId, Guid itemId, ChangeReviewItemStatusInput input,
        CancellationToken ct = default)
    {
        if (!ctx.Has("design.review")) return Result<ReviewItemDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ReviewItemDetails>.Fail(writable.Error);
        var session = await reviews.GetSessionAsync(ctx.OrgId, sessionId, ct);
        if (session is null) return Result<ReviewItemDetails>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        var actor = await RequireJoinedAsync(ctx, session, ct);
        if (actor.IsFailure) return Result<ReviewItemDetails>.Fail(actor.Error);
        if (session.Status != ReviewSessionStatuses.Open)
            return Result<ReviewItemDetails>.Fail(Errors.Conflict("Only an open review session can be changed."));
        var item = await reviews.GetItemAsync(ctx.OrgId, sessionId, itemId, ct);
        if (item is null) return Result<ReviewItemDetails>.Fail(Errors.NotFound("review-item", itemId.ToString()));
        var next = (input.Status ?? string.Empty).Trim();
        if (!ReviewItemStatuses.All.Contains(next, StringComparer.Ordinal))
            return Result<ReviewItemDetails>.Fail(Errors.Validation("Unknown review item status."));
        var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
        if (next is ReviewItemStatuses.Resolved or ReviewItemStatuses.Dismissed)
        {
            if (note is null || note.Length is < 3 or > 1000)
                return Result<ReviewItemDetails>.Fail(Errors.Validation("A resolution or dismissal note of 3-1000 characters is required."));
        }
        if (next == ReviewItemStatuses.Open && item.Status is not (ReviewItemStatuses.Resolved or ReviewItemStatuses.Dismissed or ReviewItemStatuses.InDiscussion))
            return Result<ReviewItemDetails>.Fail(Errors.Conflict("This item cannot be reopened from its current state."));
        if (next == ReviewItemStatuses.InDiscussion && item.Status is not (ReviewItemStatuses.Open or ReviewItemStatuses.InDiscussion))
            return Result<ReviewItemDetails>.Fail(Errors.Conflict("Only an open item can enter discussion."));
        if (next is ReviewItemStatuses.Resolved or ReviewItemStatuses.Dismissed &&
            item.Status is ReviewItemStatuses.Resolved or ReviewItemStatuses.Dismissed)
            return Result<ReviewItemDetails>.Fail(Errors.Conflict("The item is already closed; reopen it before recording another decision."));
        var previous = item.Status;
        item.Status = next;
        item.UpdatedAtUtc = clock.UtcNow;
        if (next is ReviewItemStatuses.Resolved or ReviewItemStatuses.Dismissed)
        {
            item.ResolvedAtUtc = clock.UtcNow;
            item.ResolvedByMembershipId = ctx.MembershipId;
            item.ResolutionNote = note;
        }
        else if (next == ReviewItemStatuses.Open)
        {
            item.ResolvedAtUtc = null;
            item.ResolvedByMembershipId = null;
            item.ResolutionNote = note;
        }
        await reviews.UpdateItemAsync(item, ct);
        await AddActivityAsync(ctx, sessionId, itemId, ReviewActions.StatusChanged,
            $"{previous} -> {next}{(note is null ? string.Empty : $": {note}")}", ct);
        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return Result<ReviewItemDetails>.Fail(Errors.Conflict("The review item changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "review.item-status-changed", "review-item", itemId.ToString(), "success",
            detail: $"{previous}->{next}", ct: ct);
    await PublishSessionHintAsync(ctx, session, "review", ct);
        await uow.SaveChangesAsync(ct);
        return Result<ReviewItemDetails>.Ok(await BuildItemDetailsAsync(ctx, session, item, ct));
    }

    // ---------------- presence ----------------

    public async Task<Result<ReviewPresenceResult>> HeartbeatAsync(
        MembershipContext ctx, Guid sessionId, Guid connectionId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<ReviewPresenceResult>.Fail(Errors.Forbidden());
        if (connectionId == Guid.Empty)
            return Result<ReviewPresenceResult>.Fail(Errors.Validation("A connection id is required."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ReviewPresenceResult>.Fail(writable.Error);
        var session = await reviews.GetSessionAsync(ctx.OrgId, sessionId, ct);
        if (session is null) return Result<ReviewPresenceResult>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        var actor = await RequireJoinedAsync(ctx, session, ct);
        if (actor.IsFailure) return Result<ReviewPresenceResult>.Fail(actor.Error);
        var current = await reviews.GetPresenceAsync(ctx.OrgId, sessionId, connectionId, ct);
        if (current is null)
        {
            await reviews.AddPresenceAsync(new ReviewPresenceConnection
            {
                ConnectionId = connectionId, SessionId = sessionId, OrgId = ctx.OrgId,
                MembershipId = ctx.MembershipId, ConnectedAtUtc = clock.UtcNow,
                LastSeenAtUtc = clock.UtcNow
            }, ct);
        }
        else
        {
            if (current.MembershipId != ctx.MembershipId)
                return Result<ReviewPresenceResult>.Fail(Errors.Forbidden());
            current.LastSeenAtUtc = clock.UtcNow;
            await reviews.UpdatePresenceAsync(current, ct);
        }
        await reviews.PrunePresenceAsync(ctx.OrgId, sessionId, clock.UtcNow.AddHours(-1), ct);
        await uow.SaveChangesAsync(ct);
        return Result<ReviewPresenceResult>.Ok(await BuildPresenceAsync(ctx, sessionId, ct));
    }

    public async Task<Result<ReviewPresenceResult>> LeavePresenceAsync(
        MembershipContext ctx, Guid sessionId, Guid connectionId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<ReviewPresenceResult>.Fail(Errors.Forbidden());
        var session = await reviews.GetSessionAsync(ctx.OrgId, sessionId, ct);
        if (session is null) return Result<ReviewPresenceResult>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
        await reviews.DeletePresenceAsync(ctx.OrgId, sessionId, connectionId, ct);
        await uow.SaveChangesAsync(ct);
        return Result<ReviewPresenceResult>.Ok(await BuildPresenceAsync(ctx, sessionId, ct));
    }

    // ---------------- helpers ----------------

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private async Task<Result<ReviewParticipant>> RequireParticipantAsync(
        MembershipContext ctx, ReviewSession session, CancellationToken ct)
    {
        var participant = await reviews.GetParticipantAsync(ctx.OrgId, session.SessionId, ctx.MembershipId, ct);
        return participant is null || participant.Status == ReviewParticipantStatuses.Removed
            ? Result<ReviewParticipant>.Fail(Errors.NotFound("review-session", session.SessionId.ToString()))
            : Result<ReviewParticipant>.Ok(participant);
    }

    private async Task<Result<ReviewParticipant>> RequireJoinedAsync(
        MembershipContext ctx, ReviewSession session, CancellationToken ct)
    {
        var participant = await RequireParticipantAsync(ctx, session, ct);
        if (participant.IsFailure) return participant;
        return participant.Value.Status != ReviewParticipantStatuses.Joined
            ? Result<ReviewParticipant>.Fail(Errors.Conflict("Join the review session before contributing."))
            : participant;
    }

    private async Task<ReviewSessionDetails> BuildSessionDetailsAsync(
        MembershipContext ctx, ReviewSession session, CancellationToken ct)
    {
        var kase = await cases.GetAsync(session.CaseId, ct);
        var participants = await reviews.ListParticipantsAsync(ctx.OrgId, session.SessionId, ct);
        var itemRows = await reviews.ListItemsAsync(ctx.OrgId, session.SessionId, ct);
        var items = new List<ReviewItemSummary>();
        foreach (var item in itemRows.Take(MaxItems))
        {
            var count = await reviews.CountCommentsAsync(ctx.OrgId, session.SessionId, item.ItemId, ct);
            var assignment = await reviews.GetActiveAssignmentAsync(ctx.OrgId, session.SessionId, item.ItemId, ct);
            items.Add(ToItemSummary(item, count, assignment?.AssignedToMembershipId));
        }
        var activity = (await reviews.ListActivityAsync(ctx.OrgId, session.SessionId, MaxActivity, ct))
            .Select(ToActivityView).ToList();
        ReviewVersionRef? newer = null;
        var chain = await assets.ListVersionChainAsync(ctx.OrgId, session.AssetId, ct);
        var newerAsset = chain.Where(a => a.Version > session.AssetVersion).OrderByDescending(a => a.Version).FirstOrDefault();
        if (newerAsset is not null)
            newer = new ReviewVersionRef(newerAsset.AssetId, newerAsset.Version, newerAsset.FileName, newerAsset.CreatedAtUtc);
        return new ReviewSessionDetails(
            session.SessionId, session.CaseId, kase?.CaseNumber ?? string.Empty,
            session.DesignId, session.DesignRevisionId, session.DesignRevisionNumber,
            session.AssetId, session.AssetVersion, session.AssetSha256, session.AssetFileName,
            session.Title, session.Scope, session.Status,
            session.CreatedByMembershipId, session.CreatedAtUtc,
            session.ClosedAtUtc, session.ClosedByMembershipId, session.ReopenedAtUtc,
            participants.Select(ToParticipantView).ToList(), items, activity, newer,
            Convert.ToBase64String(session.RowVersion));
    }

    private async Task<ReviewItemDetails> BuildItemDetailsAsync(
        MembershipContext ctx, ReviewSession session, ReviewItem item, CancellationToken ct)
    {
        var comments = (await reviews.ListCommentsAsync(ctx.OrgId, session.SessionId, item.ItemId, ct))
            .Take(MaxComments).Select(ToCommentView).ToList();
        var assignments = (await reviews.ListAssignmentsAsync(ctx.OrgId, session.SessionId, item.ItemId, ct))
            .Select(ToAssignmentView).ToList();
        var active = await reviews.GetActiveAssignmentAsync(ctx.OrgId, session.SessionId, item.ItemId, ct);
        var evidence = await BuildEvidenceAsync(ctx, session, item, ct);
        return new ReviewItemDetails(
            ToItemSummary(item, comments.Count, active?.AssignedToMembershipId),
            comments, assignments, evidence);
    }

    private static ReviewSessionSummary ToSummary(
        ReviewSession s, int open, int resolved, int participants) => new(
        s.SessionId, s.CaseId, s.AssetId, s.AssetVersion, s.AssetFileName, s.Title, s.Status,
        open, resolved, participants, s.CreatedByMembershipId, s.CreatedAtUtc, s.ClosedAtUtc);

    private static ReviewParticipantView ToParticipantView(ReviewParticipant p) => new(
        p.MembershipId, p.Role, p.Status, p.InvitedByMembershipId, p.InvitedAtUtc,
        p.JoinedAtUtc, p.RemovedAtUtc);

    private static ReviewCommentView ToCommentView(ReviewComment c) => new(
        c.CommentId, c.ItemId, c.AuthorMembershipId, c.Body, c.ParentCommentId,
        c.CreatedAtUtc, c.EditedAtUtc);

    private static ReviewAssignmentView ToAssignmentView(ReviewAssignment a) => new(
        a.AssignmentId, a.AssignedToMembershipId, a.AssignedByMembershipId,
        a.AssignedAtUtc, a.EndedAtUtc, a.EndedByMembershipId, a.Note);

    private static ReviewActivityView ToActivityView(ReviewActivity a) => new(
        a.ActivityId, a.ItemId, a.ActorMembershipId, a.Action, a.Detail, a.CreatedAtUtc);

    private static ReviewItemSummary ToItemSummary(
        ReviewItem i, int comments, Guid? assignee) => new(
        i.ItemId, i.Category, i.Title, i.Body, i.Status, i.Tooth,
        DeserializeAnchor(i.AnchorJson), assignee, comments, i.CreatedByMembershipId,
        i.CreatedAtUtc, i.UpdatedAtUtc, i.ResolvedAtUtc, i.ResolvedByMembershipId,
        i.ResolutionNote, i.MeasurementId, i.MeshAnalysisId, i.MeshFindingId, i.ComparisonId);

    private static ReviewAnchorView? DeserializeAnchor(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<ReviewAnchorView>(json, JsonOptions); }
        catch (JsonException) { return null; }
    }

    private static ReviewPresenceMember ToPresenceMember(
        Guid membershipId, int connections, DateTimeOffset lastSeen, DateTimeOffset now) =>
        new(membershipId, connections, lastSeen, now - lastSeen <= TimeSpan.FromSeconds(PresenceOnlineWindowSeconds));

    private async Task<ReviewPresenceResult> BuildPresenceAsync(
        MembershipContext ctx, Guid sessionId, CancellationToken ct)
    {
        var participants = await reviews.ListParticipantsAsync(ctx.OrgId, sessionId, ct);
        var joined = participants.Where(p => p.Status == ReviewParticipantStatuses.Joined)
            .Select(p => p.MembershipId).ToHashSet();
        var rows = (await reviews.ListPresenceAsync(ctx.OrgId, sessionId, ct))
            .Where(r => joined.Contains(r.MembershipId)).ToList();
        var now = clock.UtcNow;
        var members = rows.GroupBy(r => r.MembershipId)
            .Select(g => ToPresenceMember(g.Key, g.Count(), g.Max(r => r.LastSeenAtUtc), now))
            .OrderByDescending(m => m.Online).ThenByDescending(m => m.LastSeenUtc).ToList();
        return new ReviewPresenceResult(members, now, PresenceOnlineWindowSeconds);
    }

    private async Task<Result<ReviewAnchorView>> ValidateAnchorAsync(
        ReviewSession session, ReviewAnchorInput input, CancellationToken ct)
    {
        if (input.AssetId != session.AssetId || input.AssetVersion != session.AssetVersion ||
            !string.Equals(input.Sha256, session.AssetSha256, StringComparison.OrdinalIgnoreCase))
            return Result<ReviewAnchorView>.Fail(Errors.Conflict(
                "The spatial anchor does not belong to the pinned asset version."));
        var values = new[] { input.X, input.Y, input.Z };
        if (values.Any(v => !double.IsFinite(v) || Math.Abs(v) > 1e9))
            return Result<ReviewAnchorView>.Fail(Errors.Validation("Anchor coordinates are invalid."));
        var asset = await assets.GetAsync(session.AssetId, ct);
        if (asset is null || asset.OrgId != session.OrgId || asset.IsDeleted)
            return Result<ReviewAnchorView>.Fail(Errors.NotFound("asset", session.AssetId.ToString()));
        byte[] bytes;
        try
        {
            var opened = await files.OpenReadAsync(asset.StorageKey, session.OrgId, ct);
            if (opened.IsFailure) return Result<ReviewAnchorView>.Fail(opened.Error);
            await using var stream = opened.Value.Content;
            var read = await MeshIo.ReadBoundedAsync(stream, (int)MeshLimits.MaxFileBytes, ct);
            if (read.IsFailure) return Result<ReviewAnchorView>.Fail(read.Error);
            bytes = read.Value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Storage outage (not a missing key: that is the store's not-found above).
            return Result<ReviewAnchorView>.Fail(Errors.DependencyUnavailable("file storage"));
        }
        var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if (!string.Equals(sha, session.AssetSha256, StringComparison.OrdinalIgnoreCase))
            return Result<ReviewAnchorView>.Fail(Errors.Conflict("The pinned source no longer matches its recorded SHA-256."));
        var detection = MeshFormatParser.Detect(bytes, asset.FileName);
        if (!detection.Supported)
            return Result<ReviewAnchorView>.Fail(Errors.Validation(
                "Spatial anchors require a server-supported mesh format (STL, OBJ, or ASCII PLY)."));
        MeshData mesh;
        try { mesh = MeshFormatParser.Parse(bytes, detection.Format, asset.FileName); }
        catch (MeshParseException ex) { return Result<ReviewAnchorView>.Fail(Errors.Validation(ex.Message)); }
        if (mesh.Vertices.Count == 0 || mesh.Triangles.Count == 0)
            return Result<ReviewAnchorView>.Fail(Errors.Validation("The pinned mesh has no triangles to anchor against."));
        var tolerance = AnchorTolerance(mesh);
        var distance = NearestTriangleDistance(mesh, input.X, input.Y, input.Z);
        if (!double.IsFinite(distance) || distance > tolerance)
            return Result<ReviewAnchorView>.Fail(Errors.Validation(
                "The spatial anchor is not on the pinned mesh surface."));
        return Result<ReviewAnchorView>.Ok(new ReviewAnchorView(
            session.AssetId, session.AssetVersion, session.AssetSha256,
            input.X, input.Y, input.Z, input.ObjectName, input.FaceIndex,
            "mesh-local", distance, tolerance));
    }

    private static double AnchorTolerance(MeshData mesh)
    {
        var min = new[] { double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity };
        var max = new[] { double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity };
        foreach (var p in mesh.Vertices)
        {
            min[0] = Math.Min(min[0], p.X); max[0] = Math.Max(max[0], p.X);
            min[1] = Math.Min(min[1], p.Y); max[1] = Math.Max(max[1], p.Y);
            min[2] = Math.Min(min[2], p.Z); max[2] = Math.Max(max[2], p.Z);
        }
        var diag = Math.Sqrt(
            Math.Pow(max[0] - min[0], 2) + Math.Pow(max[1] - min[1], 2) + Math.Pow(max[2] - min[2], 2));
        return Math.Max(0.01, diag * 0.005);
    }

    private static double NearestTriangleDistance(MeshData mesh, double x, double y, double z)
    {
        var best = double.PositiveInfinity;
        foreach (var t in mesh.Triangles)
        {
            var a = mesh.Vertices[t[0]];
            var b = mesh.Vertices[t[1]];
            var c = mesh.Vertices[t[2]];
            var d = PointTriangleDistanceSquared(x, y, z, a, b, c);
            if (d < best) best = d;
        }
        return double.IsFinite(best) ? Math.Sqrt(best) : double.PositiveInfinity;
    }

    private static double PointTriangleDistanceSquared(
        double px, double py, double pz, MeshPoint a, MeshPoint b, MeshPoint c)
    {
        var abx = b.X - a.X; var aby = b.Y - a.Y; var abz = b.Z - a.Z;
        var acx = c.X - a.X; var acy = c.Y - a.Y; var acz = c.Z - a.Z;
        var apx = px - a.X; var apy = py - a.Y; var apz = pz - a.Z;
        var d1 = abx * apx + aby * apy + abz * apz;
        var d2 = acx * apx + acy * apy + acz * apz;
        if (d1 <= 0 && d2 <= 0) return Sq(apx, apy, apz);
        var bpx = px - b.X; var bpy = py - b.Y; var bpz = pz - b.Z;
        var d3 = abx * bpx + aby * bpy + abz * bpz;
        var d4 = acx * bpx + acy * bpy + acz * bpz;
        if (d3 >= 0 && d4 <= d3) return Sq(bpx, bpy, bpz);
        var vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0)
        {
            var v = d1 / (d1 - d3);
            return Sq(px - (a.X + abx * v), py - (a.Y + aby * v), pz - (a.Z + abz * v));
        }
        var cpx = px - c.X; var cpy = py - c.Y; var cpz = pz - c.Z;
        var d5 = abx * cpx + aby * cpy + abz * cpz;
        var d6 = acx * cpx + acy * cpy + acz * cpz;
        if (d6 >= 0 && d5 <= d6) return Sq(cpx, cpy, cpz);
        var vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0)
        {
            var w = d2 / (d2 - d6);
            return Sq(px - (a.X + acx * w), py - (a.Y + acy * w), pz - (a.Z + acz * w));
        }
        var va = d3 * d6 - d5 * d4;
        if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0)
        {
            var w = (d4 - d3) / ((d4 - d3) + (d5 - d6));
            return Sq(px - (b.X + (c.X - b.X) * w), py - (b.Y + (c.Y - b.Y) * w), pz - (b.Z + (c.Z - b.Z) * w));
        }
        var denom = 1d / (va + vb + vc);
        var vv = vb * denom;
        var ww = vc * denom;
        return Sq(px - (a.X + abx * vv + acx * ww), py - (a.Y + aby * vv + acy * ww), pz - (a.Z + abz * vv + acz * ww));
    }

    private static double Sq(double x, double y, double z) => x * x + y * y + z * z;

    private async Task<Result> ValidateEvidenceAsync(
        MembershipContext ctx, ReviewSession session, CreateReviewItemInput input, CancellationToken ct)
    {
        if (input.MeasurementId is Guid measurementId)
        {
            var m = await measurements.GetAsync(ctx.OrgId, measurementId, ct);
            if (m is null || m.CaseId != session.CaseId || m.AssetId != session.AssetId ||
                m.AssetVersion != session.AssetVersion ||
                !string.Equals(m.SourceSha256, session.AssetSha256, StringComparison.OrdinalIgnoreCase))
                return Result.Fail(Errors.Validation("The measurement does not belong to the pinned asset version."));
        }
        if (input.MeshFindingId is Guid findingId)
        {
            var finding = await analyses.GetFindingAsync(ctx.OrgId, findingId, ct);
            if (finding is null || finding.AnalysisId != input.MeshAnalysisId)
                return Result.Fail(Errors.Validation("The finding does not belong to the selected analysis."));
            var analysis = await analyses.GetAsync(ctx.OrgId, finding.AnalysisId, ct);
            if (analysis is null || analysis.AssetId != session.AssetId ||
                analysis.AssetVersion != session.AssetVersion ||
                !string.Equals(analysis.SourceSha256, session.AssetSha256, StringComparison.OrdinalIgnoreCase))
                return Result.Fail(Errors.Validation("The analysis does not belong to the pinned asset version."));
        }
        else if (input.MeshAnalysisId is Guid analysisId)
        {
            var analysis = await analyses.GetAsync(ctx.OrgId, analysisId, ct);
            if (analysis is null || analysis.AssetId != session.AssetId ||
                analysis.AssetVersion != session.AssetVersion ||
                !string.Equals(analysis.SourceSha256, session.AssetSha256, StringComparison.OrdinalIgnoreCase))
                return Result.Fail(Errors.Validation("The analysis does not belong to the pinned asset version."));
        }
        if (input.ComparisonId is Guid comparisonId)
        {
            var comparison = await comparisons.GetAsync(ctx.OrgId, comparisonId, ct);
            if (comparison is null)
                return Result.Fail(Errors.Validation("The comparison was not found."));
            var matchesTarget = comparison.TargetAssetId == session.AssetId && comparison.TargetVersion == session.AssetVersion;
            var matchesReference = comparison.ReferenceAssetId == session.AssetId && comparison.ReferenceVersion == session.AssetVersion;
            if (!matchesTarget && !matchesReference)
                return Result.Fail(Errors.Validation("The comparison does not include the pinned asset version."));
        }
        return Result.Ok();
    }

    private async Task<IReadOnlyList<ReviewEvidenceView>> BuildEvidenceAsync(
        MembershipContext ctx, ReviewSession session, ReviewItem item, CancellationToken ct)
    {
        var rows = new List<ReviewEvidenceView>();
        if (item.MeasurementId is Guid measurementId)
        {
            var m = await measurements.GetAsync(ctx.OrgId, measurementId, ct);
            if (m is not null)
                rows.Add(new ReviewEvidenceView("measurement", m.CaseMeasurementId, m.Label,
                    $"{m.Type} Â· {m.Method} Â· v{m.AssetVersion?.ToString() ?? "?"}",
                    m.UnitLabel, m.CreatedAtUtc));
        }
        if (item.MeshFindingId is Guid findingId)
        {
            var f = await analyses.GetFindingAsync(ctx.OrgId, findingId, ct);
            if (f is not null)
                rows.Add(new ReviewEvidenceView("finding", f.FindingId, f.Title,
                    $"{f.Severity} Â· {f.Category} Â· {f.Disposition}", null, null));
            if (item.MeshAnalysisId is Guid analysisId)
            {
                var analysis = await analyses.GetAsync(ctx.OrgId, analysisId, ct);
                if (analysis is not null)
                    rows.Add(new ReviewEvidenceView("analysis", analysis.AnalysisId,
                        $"{analysis.DetectedFormat} analysis",
                        $"{analysis.AnalyzerVersion} Â· v{analysis.AssetVersion} Â· {analysis.Status}",
                        null, analysis.CompletedAtUtc ?? analysis.CreatedAtUtc));
            }
        }
        else if (item.MeshAnalysisId is Guid analysisId2)
        {
            var analysis = await analyses.GetAsync(ctx.OrgId, analysisId2, ct);
            if (analysis is not null)
                rows.Add(new ReviewEvidenceView("analysis", analysis.AnalysisId,
                    $"{analysis.DetectedFormat} analysis",
                    $"{analysis.AnalyzerVersion} Â· v{analysis.AssetVersion} Â· {analysis.Status}",
                    null, analysis.CompletedAtUtc ?? analysis.CreatedAtUtc));
        }
        if (item.ComparisonId is Guid comparisonId)
        {
            var c = await comparisons.GetAsync(ctx.OrgId, comparisonId, ct);
            if (c is not null)
                rows.Add(new ReviewEvidenceView("comparison", c.ComparisonId,
                    $"v{c.ReferenceVersion} -> v{c.TargetVersion}",
                    $"{c.Status} Â· {c.Compatibility} Â· {c.AlgorithmVersion}",
                    null, c.CreatedAtUtc));
        }
        return rows;
    }

    private async Task AddActivityAsync(
        MembershipContext ctx, Guid sessionId, Guid? itemId, string action, string detail,
        CancellationToken ct)
    {
        await reviews.AddActivityAsync(new ReviewActivity
        {
            ActivityId = Guid.NewGuid(), SessionId = sessionId, OrgId = ctx.OrgId,
            ItemId = itemId, ActorMembershipId = ctx.MembershipId,
            Action = action, Detail = detail, CreatedAtUtc = clock.UtcNow
        }, ct);
    }

    private async Task NotifyAsync(
        Guid orgId, Guid recipientUserId, string eventType, Guid uniqueId,
        Guid sessionId, Guid caseId, Guid actorMembershipId, CancellationToken ct)
    {
        if (recipientUserId == Guid.Empty) return;
        var dedupeKey = $"{eventType}:review-session:{uniqueId:N}:{recipientUserId:N}";
        await notifications.CreateAsync(orgId, recipientUserId, eventType, "design",
            "review-session", sessionId, caseId, actorMembershipId, ct, dedupeKey);
    }

    private async Task NotifyMembershipAsync(
        MembershipContext ctx, Guid membershipId, string eventType, Guid uniqueId,
        Guid sessionId, Guid caseId, CancellationToken ct)
    {
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId) return;
        var dedupeKey = $"{eventType}:review-session:{uniqueId:N}:{member.UserId:N}";
        await notifications.CreateAsync(ctx.OrgId, member.UserId, eventType, "design",
            "review-session", sessionId, caseId, ctx.MembershipId, ct, dedupeKey);
    }


	private async Task<Result<PortalCaseAccess>> EnsurePortalCaseAsync(MembershipContext ctx, Guid caseId, bool write, CancellationToken ct)
	{
		Guid clinicId = default;
		int num2;
		if (ctx.Has("portal.read"))
		{
			Guid? portalClinicId = ctx.PortalClinicId;
			int num;
			if (portalClinicId.HasValue)
			{
				clinicId = portalClinicId.GetValueOrDefault();
				num = 1;
			}
			else
			{
				num = 0;
			}
			num2 = ((num == 0) ? 1 : 0);
		}
		else
		{
			num2 = 1;
		}
		if (num2 != 0)
		{
			return Result<PortalCaseAccess>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
		}
		Membership membership = await memberships.GetAsync(ctx.MembershipId, ct);
		if (membership == null || membership.Status != MembershipStatus.Active || membership.OrgId != ctx.OrgId || membership.TokenVersion != ctx.TokenVersion)
		{
			return Result<PortalCaseAccess>.Fail(Errors.AuthenticationFailed());
		}
		DentistPortalScope scope = await portalScopes.GetByMembershipAsync(ctx.MembershipId, ct);
		if (scope == null || scope.OrgId != ctx.OrgId || scope.ClinicId != clinicId)
		{
			return Result<PortalCaseAccess>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
		}
		Organization org = await orgs.GetAsync(ctx.OrgId, ct);
		if (org == null || org.Status != OrgStatus.Active)
		{
			return Result<PortalCaseAccess>.Fail(Errors.Forbidden("This organization is not available; contact the laboratory."));
		}
		CustomerAccount account = await accounts.GetByClinicAsync(ctx.OrgId, clinicId, ct);
		if (!CustomerAccountPolicy.AllowsPortalRead(account?.Status))
		{
			return Result<PortalCaseAccess>.Fail(Errors.Forbidden("This customer account is closed. Contact the laboratory for assistance."));
		}
		if (write && !CustomerAccountPolicy.AllowsPortalWrite(account?.Status))
		{
			return Result<PortalCaseAccess>.Fail(Errors.Forbidden("This customer account is read-only. New orders, messages and uploads are disabled."));
		}
		Case kase = await cases.GetAsync(caseId, ct);
		if (kase == null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
		{
			return Result<PortalCaseAccess>.Fail(Errors.NotFound("case", caseId.ToString()));
		}
		return Result<PortalCaseAccess>.Ok(new PortalCaseAccess(kase, CustomerAccountPolicy.AllowsPortalWrite(account?.Status)));
	}

	private async Task<Result<(ReviewSession Session, Case Case, ReviewParticipant Participant)>> EnsurePortalSessionAsync(MembershipContext ctx, Guid sessionId, bool requireJoined, bool write, CancellationToken ct)
	{
		if (!ctx.Has("portal.read") || !ctx.PortalClinicId.HasValue)
		{
			return Result<(ReviewSession, Case, ReviewParticipant)>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
		}
		ReviewSession session = await reviews.GetSessionAsync(ctx.OrgId, sessionId, ct);
		if (session == null)
		{
			return Result<(ReviewSession, Case, ReviewParticipant)>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
		}
		Result<PortalCaseAccess> access = await EnsurePortalCaseAsync(ctx, session.CaseId, write, ct);
		if (access.IsFailure)
		{
			return Result<(ReviewSession, Case, ReviewParticipant)>.Fail(access.Error);
		}
		ReviewParticipant participant = await reviews.GetParticipantAsync(ctx.OrgId, sessionId, ctx.MembershipId, ct);
		if (participant == null || participant.Status == "Removed")
		{
			return Result<(ReviewSession, Case, ReviewParticipant)>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
		}
		if (requireJoined && participant.Status != "Joined")
		{
			return Result<(ReviewSession, Case, ReviewParticipant)>.Fail(Errors.Conflict("Join the review session before contributing."));
		}
		CaseAssetLink link = await links.GetLinkAsync(ctx.OrgId, session.CaseId, session.AssetId, ct);
		if (link == null || !link.PortalVisible)
		{
			return Result<(ReviewSession, Case, ReviewParticipant)>.Fail(Errors.NotFound("review-session", sessionId.ToString()));
		}
		return Result<(ReviewSession, Case, ReviewParticipant)>.Ok((session, access.Value.Case, participant));
	}

	private async Task<string> MapSideAsync(Guid membershipId, CancellationToken ct)
	{
		return (await portalScopes.GetByMembershipAsync(membershipId, ct) != null) ? "Clinic" : "Laboratory";
	}

	private async Task<PortalReviewParticipantView> ToPortalParticipantViewAsync(MembershipContext ctx, ReviewParticipant p, CancellationToken ct)
	{
		bool isMine = p.MembershipId == ctx.MembershipId;
		return new PortalReviewParticipantView(isMine, await MapSideAsync(p.MembershipId, ct), p.Role, p.Status, p.JoinedAtUtc);
	}

	private async Task<PortalReviewSessionSummary> ToPortalSessionSummaryAsync(MembershipContext ctx, ReviewSession session, CancellationToken ct)
	{
		Case kase = await cases.GetAsync(session.CaseId, ct);
		List<ReviewItem> items = await reviews.ListItemsAsync(ctx.OrgId, session.SessionId, ct);
		List<ReviewParticipant> active = (await reviews.ListParticipantsAsync(ctx.OrgId, session.SessionId, ct)).Where((ReviewParticipant p) => p.Status != "Removed").ToList();
		ReviewParticipant mine = active.FirstOrDefault((ReviewParticipant p) => p.MembershipId == ctx.MembershipId);
		return new PortalReviewSessionSummary(LastActivityAtUtc: (await reviews.ListActivityAsync(ctx.OrgId, session.SessionId, 1, ct)).Select((ReviewActivity a) => a.CreatedAtUtc).DefaultIfEmpty().Max(), SessionId: session.SessionId, CaseId: session.CaseId, CaseNumber: kase?.CaseNumber ?? string.Empty, AssetId: session.AssetId, AssetVersion: session.AssetVersion, AssetFileName: session.AssetFileName, Title: session.Title, Status: session.Status, OpenItemCount: Enumerable.Count(items, (ReviewItem i) => ReviewItemStatuses.IsOpen(i.Status)), ResolvedItemCount: Enumerable.Count(items, (ReviewItem i) => i.Status == "Resolved"), ParticipantCount: active.Count, MyRole: mine?.Role ?? string.Empty, MyStatus: mine?.Status ?? string.Empty, CreatedByMembershipId: session.CreatedByMembershipId, CreatedAtUtc: session.CreatedAtUtc, ClosedAtUtc: session.ClosedAtUtc);
	}

	private async Task<PortalReviewSessionDetails> ToPortalSessionDetailsAsync(MembershipContext ctx, ReviewSession session, CancellationToken ct)
	{
		Case kase = await cases.GetAsync(session.CaseId, ct);
		List<ReviewParticipant> active = (await reviews.ListParticipantsAsync(ctx.OrgId, session.SessionId, ct)).Where((ReviewParticipant reviewParticipant) => reviewParticipant.Status != "Removed").ToList();
		ReviewParticipant mine = active.FirstOrDefault((ReviewParticipant reviewParticipant) => reviewParticipant.MembershipId == ctx.MembershipId);
		List<PortalReviewParticipantView> portalParticipants = new List<PortalReviewParticipantView>();
		foreach (ReviewParticipant p in active)
		{
			List<PortalReviewParticipantView> list = portalParticipants;
			list.Add(await ToPortalParticipantViewAsync(ctx, p, ct));
		}
		List<ReviewItem> itemRows = await reviews.ListItemsAsync(ctx.OrgId, session.SessionId, ct);
		List<PortalReviewItemSummary> portalItems = new List<PortalReviewItemSummary>();
		foreach (ReviewItem item in itemRows.Take(500))
		{
			int count = await reviews.CountCommentsAsync(ctx.OrgId, session.SessionId, item.ItemId, ct);
			ReviewAssignment assignment = await reviews.GetActiveAssignmentAsync(ctx.OrgId, session.SessionId, item.ItemId, ct);
			List<PortalReviewItemSummary> list2 = portalItems;
			list2.Add(await ToPortalItemSummaryAsync(ctx, item, count, assignment?.AssignedToMembershipId, ct));
		}
		List<ReviewActivity> activity = (await reviews.ListActivityAsync(ctx.OrgId, session.SessionId, 100, ct)).ToList();
		List<PortalReviewActivityView> portalActivity = new List<PortalReviewActivityView>();
		foreach (ReviewActivity a in activity)
		{
			List<PortalReviewActivityView> list3 = portalActivity;
			list3.Add(await ToPortalActivityViewAsync(ctx, a, ct));
		}
		ReviewVersionRef newer = null;
		DigitalAsset newerAsset = (from digitalAsset in await assets.ListVersionChainAsync(ctx.OrgId, session.AssetId, ct)
			where digitalAsset.Version > session.AssetVersion
			orderby digitalAsset.Version descending
			select digitalAsset).FirstOrDefault();
		if (newerAsset != null)
		{
			newer = new ReviewVersionRef(newerAsset.AssetId, newerAsset.Version, newerAsset.FileName, newerAsset.CreatedAtUtc);
		}
		return new PortalReviewSessionDetails(session.SessionId, session.CaseId, kase?.CaseNumber ?? string.Empty, session.AssetId, session.AssetVersion, session.AssetFileName, session.Title, session.Scope, session.Status, mine?.Role ?? string.Empty, mine?.Status ?? string.Empty, session.CreatedAtUtc, session.ClosedAtUtc, portalParticipants, portalItems, portalActivity, newer);
	}

	private async Task<PortalReviewItemSummary> ToPortalItemSummaryAsync(MembershipContext ctx, ReviewItem item, int commentCount, Guid? assigneeMembershipId, CancellationToken ct)
	{
		string assigneeSide = null;
		bool assignedToMe = false;
		Guid assignee = default;
		int num;
		if (assigneeMembershipId.HasValue)
		{
			assignee = assigneeMembershipId.GetValueOrDefault();
			num = 1;
		}
		else
		{
			num = 0;
		}
		if (num != 0)
		{
			assignedToMe = assignee == ctx.MembershipId;
			assigneeSide = await MapSideAsync(assignee, ct);
		}
		return new PortalReviewItemSummary(item.ItemId, item.Category, item.Title, item.Body, item.Status, item.Tooth, DeserializeAnchor(item.AnchorJson), assigneeMembershipId.HasValue, assignedToMe, assigneeSide, commentCount, item.CreatedByMembershipId == ctx.MembershipId, item.CreatedAtUtc, item.UpdatedAtUtc, item.ResolvedAtUtc, item.ResolutionNote);
	}

	private async Task<PortalReviewCommentView> ToPortalCommentViewAsync(MembershipContext ctx, ReviewComment c, CancellationToken ct)
	{
		Guid commentId = c.CommentId;
		Guid itemId = c.ItemId;
		bool isMine = c.AuthorMembershipId == ctx.MembershipId;
		return new PortalReviewCommentView(commentId, itemId, isMine, await MapSideAsync(c.AuthorMembershipId, ct), c.Body, c.ParentCommentId, c.CreatedAtUtc, c.EditedAtUtc);
	}

	private async Task<PortalReviewAssignmentView> ToPortalAssignmentViewAsync(MembershipContext ctx, ReviewAssignment a, CancellationToken ct)
	{
		Guid assignmentId = a.AssignmentId;
		bool isMine = a.AssignedToMembershipId == ctx.MembershipId;
		return new PortalReviewAssignmentView(assignmentId, isMine, await MapSideAsync(a.AssignedToMembershipId, ct), a.AssignedAtUtc, a.EndedAtUtc, a.Note);
	}

	private async Task<PortalReviewActivityView> ToPortalActivityViewAsync(MembershipContext ctx, ReviewActivity a, CancellationToken ct)
	{
		Guid activityId = a.ActivityId;
		Guid? itemId = a.ItemId;
		bool isMine = a.ActorMembershipId == ctx.MembershipId;
		return new PortalReviewActivityView(activityId, itemId, isMine, await MapSideAsync(a.ActorMembershipId, ct), a.Action, a.CreatedAtUtc);
	}

	private async Task PublishSessionHintAsync(MembershipContext ctx, ReviewSession session, string kind, CancellationToken ct, IReadOnlyList<Guid>? explicitRecipients = null)
	{
		List<Guid> recipients = ((explicitRecipients == null) ? (from p in await reviews.ListParticipantsAsync(ctx.OrgId, session.SessionId, ct)
			where p.Status == "Joined" && p.MembershipId != ctx.MembershipId
			select p.MembershipId).Distinct().ToList() : (from id in explicitRecipients.Distinct()
			where id != ctx.MembershipId
			select id).ToList());
		if (recipients.Count != 0)
		{
			tracking.PublishToRecipients(ctx.OrgId, session.CaseId, kind, recipients);
		}
	}

	public async Task<bool> CanAccessSessionAsync(MembershipContext ctx, Guid sessionId, CancellationToken ct = default(CancellationToken))
	{
		// Mirrors EnsurePortalSessionAsync + EnsurePortalCaseAsync (perm +
		// membership + scope + org-active + account + case binding +
		// participant + portal-visible link); read-only so false instead of
		// typed errors.
		if (!ctx.Has("portal.read") || !ctx.PortalClinicId.HasValue)
			return false;
		var clinicId = ctx.PortalClinicId.Value;
		var membership = await memberships.GetAsync(ctx.MembershipId, ct);
		if (membership is null || membership.Status != MembershipStatus.Active
			|| membership.OrgId != ctx.OrgId || membership.TokenVersion != ctx.TokenVersion)
			return false;
		var scope = await portalScopes.GetByMembershipAsync(ctx.MembershipId, ct);
		if (scope is null || scope.OrgId != ctx.OrgId || scope.ClinicId != clinicId)
			return false;
		var org = await orgs.GetAsync(ctx.OrgId, ct);
		if (org is null || org.Status != OrgStatus.Active)
			return false;
		var account = await accounts.GetByClinicAsync(ctx.OrgId, clinicId, ct);
		if (!CustomerAccountPolicy.AllowsPortalRead(account?.Status))
			return false;
		ReviewSession session = await reviews.GetSessionAsync(ctx.OrgId, sessionId, ct);
		if (session == null)
		{
			return false;
		}
		Case kase = await cases.GetAsync(session.CaseId, ct);
		if (kase == null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
		{
			return false;
		}
		ReviewParticipant participant = await reviews.GetParticipantAsync(ctx.OrgId, sessionId, ctx.MembershipId, ct);
		if (participant == null || participant.Status == "Removed")
		{
			return false;
		}
		return (await links.GetLinkAsync(ctx.OrgId, session.CaseId, session.AssetId, ct))?.PortalVisible ?? false;
	}

	public async Task<Result<IReadOnlyList<PortalReviewSessionSummary>>> ListMySessionsAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default(CancellationToken))
	{
		Result<PortalCaseAccess> access = await EnsurePortalCaseAsync(ctx, caseId, write: false, ct);
		if (access.IsFailure)
		{
			return Result<IReadOnlyList<PortalReviewSessionSummary>>.Fail(access.Error);
		}
		List<ReviewSession> rows = await reviews.ListSessionsAsync(ctx.OrgId, caseId, null, ct);
		List<PortalReviewSessionSummary> result = new List<PortalReviewSessionSummary>();
		foreach (ReviewSession session in rows)
		{
			ReviewParticipant participant = await reviews.GetParticipantAsync(ctx.OrgId, session.SessionId, ctx.MembershipId, ct);
			if (participant != null && !(participant.Status == "Removed"))
			{
				CaseAssetLink link = await links.GetLinkAsync(ctx.OrgId, session.CaseId, session.AssetId, ct);
				if (link != null && link.PortalVisible)
				{
					List<PortalReviewSessionSummary> list = result;
					list.Add(await ToPortalSessionSummaryAsync(ctx, session, ct));
				}
			}
		}
		return Result<IReadOnlyList<PortalReviewSessionSummary>>.Ok(result.OrderByDescending((PortalReviewSessionSummary s) => s.LastActivityAtUtc ?? s.CreatedAtUtc).ToList());
	}

	public async Task<Result<PortalReviewSessionDetails>> GetMySessionAsync(MembershipContext ctx, Guid sessionId, CancellationToken ct = default(CancellationToken))
	{
		Result<(ReviewSession Session, Case Case, ReviewParticipant Participant)> found = await EnsurePortalSessionAsync(ctx, sessionId, requireJoined: false, write: false, ct);
		if (found.IsFailure)
		{
			return Result<PortalReviewSessionDetails>.Fail(found.Error);
		}
		return Result<PortalReviewSessionDetails>.Ok(await ToPortalSessionDetailsAsync(ctx, found.Value.Session, ct));
	}

	public async Task<Result<PortalReviewSessionDetails>> JoinMySessionAsync(MembershipContext ctx, Guid sessionId, CancellationToken ct = default(CancellationToken))
	{
		Result<(ReviewSession Session, Case Case, ReviewParticipant Participant)> found = await EnsurePortalSessionAsync(ctx, sessionId, requireJoined: false, write: true, ct);
		if (found.IsFailure)
		{
			return Result<PortalReviewSessionDetails>.Fail(found.Error);
		}
		var (session, _, participant) = found.Value;
		if (participant.Status == "Invited")
		{
			participant.Status = "Joined";
			participant.JoinedAtUtc = clock.UtcNow;
			await reviews.UpdateParticipantAsync(participant, ct);
			await AddActivityAsync(ctx, sessionId, null, "participant-joined", ctx.MembershipId.ToString(), ct);
			await uow.SaveChangesAsync(ct);
		}
		await PublishSessionHintAsync(ctx, session, "review", ct);
		return Result<PortalReviewSessionDetails>.Ok(await ToPortalSessionDetailsAsync(ctx, session, ct));
	}

	public async Task<Result<PortalReviewSessionSummary>> CreateMySessionAsync(MembershipContext ctx, Guid caseId, CreateReviewSessionInput input, CancellationToken ct = default(CancellationToken))
	{
		Result<PortalCaseAccess> access = await EnsurePortalCaseAsync(ctx, caseId, write: true, ct);
		if (access.IsFailure)
		{
			return Result<PortalReviewSessionSummary>.Fail(access.Error);
		}
		DigitalAsset asset = await assets.GetAsync(input.AssetId, ct);
		if (asset == null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
		{
			return Result<PortalReviewSessionSummary>.Fail(Errors.NotFound("asset", input.AssetId.ToString()));
		}
		if (!(await links.ExistsAsync(ctx.OrgId, caseId, asset.AssetId, ct)))
		{
			return Result<PortalReviewSessionSummary>.Fail(Errors.Validation("The asset is not linked to this case."));
		}
		CaseAssetLink link = await links.GetLinkAsync(ctx.OrgId, caseId, asset.AssetId, ct);
		bool sharedByMe = asset.UploadedByMembershipId == ctx.MembershipId;
		if ((link == null || !link.PortalVisible) && !sharedByMe)
		{
			return Result<PortalReviewSessionSummary>.Fail(Errors.NotFound("asset", input.AssetId.ToString()));
		}
		string title = (input.Title ?? string.Empty).Trim();
		int length = title.Length;
		if ((length < 3 || length > 200) ? true : false)
		{
			return Result<PortalReviewSessionSummary>.Fail(Errors.Validation("Title must be 3-200 characters."));
		}
		string scope = (input.Scope ?? string.Empty).Trim();
		if (scope.Length > 2000)
		{
			return Result<PortalReviewSessionSummary>.Fail(Errors.Validation("Scope must be at most 2000 characters."));
		}
		ReviewSession session = new ReviewSession
		{
			SessionId = Guid.NewGuid(),
			OrgId = ctx.OrgId,
			CaseId = caseId,
			AssetId = asset.AssetId,
			AssetVersion = asset.Version,
			AssetSha256 = asset.Sha256,
			AssetFileName = asset.FileName,
			Title = title,
			Scope = scope,
			Status = "Open",
			CreatedByMembershipId = ctx.MembershipId,
			CreatedAtUtc = clock.UtcNow
		};
		await reviews.AddSessionAsync(session, ct);
		await reviews.AddParticipantAsync(new ReviewParticipant
		{
			ParticipantId = Guid.NewGuid(),
			SessionId = session.SessionId,
			OrgId = ctx.OrgId,
			MembershipId = ctx.MembershipId,
			Role = "Initiator",
			Status = "Joined",
			InvitedByMembershipId = ctx.MembershipId,
			InvitedAtUtc = clock.UtcNow,
			JoinedAtUtc = clock.UtcNow
		}, ct);
		await AddActivityAsync(ctx, session.SessionId, null, "session-created", $"pinned v{asset.Version} ({asset.FileName})", ct);
		List<Guid> invited = (input.InvitedMembershipIds ?? Array.Empty<Guid>()).Where((Guid id) => id != Guid.Empty && id != ctx.MembershipId).Distinct().Take(49)
			.ToList();
		foreach (Guid membershipId in invited)
		{
			Membership member = await memberships.GetAsync(membershipId, ct);
			if (member == null || member.OrgId != ctx.OrgId || member.Status != MembershipStatus.Active)
			{
				return Result<PortalReviewSessionSummary>.Fail(Errors.Validation("Every invited participant must be an active member of this organization."));
			}
			await reviews.AddParticipantAsync(new ReviewParticipant
			{
				ParticipantId = Guid.NewGuid(),
				SessionId = session.SessionId,
				OrgId = ctx.OrgId,
				MembershipId = membershipId,
				Role = "Reviewer",
				Status = "Invited",
				InvitedByMembershipId = ctx.MembershipId,
				InvitedAtUtc = clock.UtcNow
			}, ct);
			await AddActivityAsync(ctx, session.SessionId, null, "participant-invited", membershipId.ToString(), ct);
			await NotifyMembershipAsync(ctx, membershipId, "review-session-invited", session.SessionId, session.SessionId, caseId, ct);
		}
		int autoInvited = 0;
		if (invited.Count < 49)
		{
			foreach (Membership candidate in (await memberships.ListByOrgAsync(ctx.OrgId, ct)).Where((Membership m) => m.Status == MembershipStatus.Active && m.MembershipId != ctx.MembershipId && !invited.Contains(m.MembershipId)))
			{
				if (invited.Count + autoInvited >= 49)
				{
					break;
				}
				if (await portalScopes.GetByMembershipAsync(candidate.MembershipId, ct) == null)
				{
					bool flag = !(await memberships.GetPermissionsAsync(candidate.MembershipId, ct)).Contains("design.review");
					bool flag2 = flag;
					if (flag2)
					{
						flag2 = !(await memberships.IsOwnerAsync(candidate.MembershipId, ct));
					}
					if (!flag2)
					{
						await reviews.AddParticipantAsync(new ReviewParticipant
						{
							ParticipantId = Guid.NewGuid(),
							SessionId = session.SessionId,
							OrgId = ctx.OrgId,
							MembershipId = candidate.MembershipId,
							Role = "Reviewer",
							Status = "Invited",
							InvitedByMembershipId = ctx.MembershipId,
							InvitedAtUtc = clock.UtcNow
						}, ct);
						await AddActivityAsync(ctx, session.SessionId, null, "participant-invited", candidate.MembershipId.ToString(), ct);
						await NotifyMembershipAsync(ctx, candidate.MembershipId, "review-session-invited", session.SessionId, session.SessionId, caseId, ct);
						autoInvited++;
					}
				}
			}
		}
		await uow.SaveChangesAsync(ct);
		await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "review.session-created", "review-session", session.SessionId.ToString(), "success", $"case={caseId}; asset={asset.AssetId}; v{asset.Version}; invited={invited.Count}; autoInvited={autoInvited}", null, null, ct);
		await uow.SaveChangesAsync(ct);
		await PublishSessionHintAsync(ctx, session, "review", ct);
		return Result<PortalReviewSessionSummary>.Ok(await ToPortalSessionSummaryAsync(ctx, session, ct));
	}

	public async Task<Result<PortalReviewItemDetails>> CreateMyItemAsync(MembershipContext ctx, Guid sessionId, CreateReviewItemInput input, CancellationToken ct = default(CancellationToken))
	{
		Result<(ReviewSession Session, Case Case, ReviewParticipant Participant)> found = await EnsurePortalSessionAsync(ctx, sessionId, requireJoined: true, write: true, ct);
		if (found.IsFailure)
		{
			return Result<PortalReviewItemDetails>.Fail(found.Error);
		}
		var (session, _, _) = found.Value;
		if (session.Status != "Open")
		{
			return Result<PortalReviewItemDetails>.Fail(Errors.Conflict("Only an open review session can receive items."));
		}
		string category = (input.Category ?? string.Empty).Trim();
		if (!ReviewItemCategories.All.Contains(category, StringComparer.Ordinal))
		{
			return Result<PortalReviewItemDetails>.Fail(Errors.Validation("Unknown review item category."));
		}
		string title = (input.Title ?? string.Empty).Trim();
		int length = title.Length;
		if ((length < 3 || length > 300) ? true : false)
		{
			return Result<PortalReviewItemDetails>.Fail(Errors.Validation("Title must be 3-300 characters."));
		}
		string body = (input.Body ?? string.Empty).Trim();
		if (body.Length > 4000)
		{
			return Result<PortalReviewItemDetails>.Fail(Errors.Validation("Body must be at most 4000 characters."));
		}
		string tooth = (string.IsNullOrWhiteSpace(input.Tooth) ? null : input.Tooth.Trim());
		if (tooth != null && tooth.Length > 10)
		{
			return Result<PortalReviewItemDetails>.Fail(Errors.Validation("Tooth reference must be at most 10 characters."));
		}
		ReviewAnchorView anchor = null;
		if ((object)input.Anchor != null)
		{
			Result<ReviewAnchorView> validated = await ValidateAnchorAsync(session, input.Anchor, ct);
			if (validated.IsFailure)
			{
				return Result<PortalReviewItemDetails>.Fail(validated.Error);
			}
			anchor = validated.Value;
		}
		Result evidence = await ValidateEvidenceAsync(ctx, session, input, ct);
		if (evidence.IsFailure)
		{
			return Result<PortalReviewItemDetails>.Fail(evidence.Error);
		}
		Guid? assigneeMembershipId = input.AssigneeMembershipId;
		Guid assigneeId = default;
		int num;
		if (assigneeMembershipId.HasValue)
		{
			assigneeId = assigneeMembershipId.GetValueOrDefault();
			num = 1;
		}
		else
		{
			num = 0;
		}
		if (num != 0)
		{
			ReviewParticipant assignee = await reviews.GetParticipantAsync(ctx.OrgId, sessionId, assigneeId, ct);
			if (assignee == null || assignee.Status == "Removed")
			{
				return Result<PortalReviewItemDetails>.Fail(Errors.Validation("The assignee must be a session participant."));
			}
		}
		ReviewItem item = new ReviewItem
		{
			ItemId = Guid.NewGuid(),
			SessionId = sessionId,
			OrgId = ctx.OrgId,
			Category = category,
			Title = title,
			Body = body,
			Status = "Open",
			Tooth = tooth,
			AnchorJson = (((object)anchor == null) ? null : JsonSerializer.Serialize(anchor, JsonOptions)),
			MeasurementId = input.MeasurementId,
			MeshAnalysisId = input.MeshAnalysisId,
			MeshFindingId = input.MeshFindingId,
			ComparisonId = input.ComparisonId,
			CreatedByMembershipId = ctx.MembershipId,
			CreatedAtUtc = clock.UtcNow,
			UpdatedAtUtc = clock.UtcNow
		};
		await reviews.AddItemAsync(item, ct);
		await AddActivityAsync(ctx, sessionId, item.ItemId, "item-created", category + ": " + title, ct);
		assigneeMembershipId = input.AssigneeMembershipId;
		Guid newAssignee = default;
		int num2;
		if (assigneeMembershipId.HasValue)
		{
			newAssignee = assigneeMembershipId.GetValueOrDefault();
			num2 = 1;
		}
		else
		{
			num2 = 0;
		}
		if (num2 != 0)
		{
			await reviews.AddAssignmentAsync(new ReviewAssignment
			{
				AssignmentId = Guid.NewGuid(),
				SessionId = sessionId,
				ItemId = item.ItemId,
				OrgId = ctx.OrgId,
				AssignedToMembershipId = newAssignee,
				AssignedByMembershipId = ctx.MembershipId,
				AssignedAtUtc = clock.UtcNow
			}, ct);
			await AddActivityAsync(ctx, sessionId, item.ItemId, "assigned", newAssignee.ToString(), ct);
			await NotifyMembershipAsync(ctx, newAssignee, "review-item-assigned", item.ItemId, sessionId, session.CaseId, ct);
		}
		await uow.SaveChangesAsync(ct);
		await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "review.item-created", "review-item", item.ItemId.ToString(), "success", $"session={sessionId}; category={category}", null, null, ct);
		await uow.SaveChangesAsync(ct);
		await PublishSessionHintAsync(ctx, session, "review", ct);
		return Result<PortalReviewItemDetails>.Ok(await GetPortalItemDetailsAsync(ctx, session, item, ct));
	}

	public async Task<Result<PortalReviewItemDetails>> GetMyItemAsync(MembershipContext ctx, Guid sessionId, Guid itemId, CancellationToken ct = default(CancellationToken))
	{
		Result<(ReviewSession Session, Case Case, ReviewParticipant Participant)> found = await EnsurePortalSessionAsync(ctx, sessionId, requireJoined: false, write: false, ct);
		if (found.IsFailure)
		{
			return Result<PortalReviewItemDetails>.Fail(found.Error);
		}
		ReviewSession session = found.Value.Session;
		ReviewItem item = await reviews.GetItemAsync(ctx.OrgId, sessionId, itemId, ct);
		if (item == null)
		{
			return Result<PortalReviewItemDetails>.Fail(Errors.NotFound("review-item", itemId.ToString()));
		}
		return Result<PortalReviewItemDetails>.Ok(await GetPortalItemDetailsAsync(ctx, session, item, ct));
	}

	public async Task<Result<PortalReviewCommentView>> PostMyCommentAsync(MembershipContext ctx, Guid sessionId, Guid itemId, CreateReviewCommentInput input, CancellationToken ct = default(CancellationToken))
	{
		Result<(ReviewSession Session, Case Case, ReviewParticipant Participant)> found = await EnsurePortalSessionAsync(ctx, sessionId, requireJoined: true, write: true, ct);
		if (found.IsFailure)
		{
			return Result<PortalReviewCommentView>.Fail(found.Error);
		}
		var (session, _, _) = found.Value;
		if (session.Status != "Open")
		{
			return Result<PortalReviewCommentView>.Fail(Errors.Conflict("Only an open review session can receive comments."));
		}
		ReviewItem item = await reviews.GetItemAsync(ctx.OrgId, sessionId, itemId, ct);
		if (item == null)
		{
			return Result<PortalReviewCommentView>.Fail(Errors.NotFound("review-item", itemId.ToString()));
		}
		string status = item.Status;
		if ((status == "Resolved" || status == "Dismissed") ? true : false)
		{
			return Result<PortalReviewCommentView>.Fail(Errors.Conflict("Reopen the review item before adding a new comment."));
		}
		string body = (input.Body ?? string.Empty).Trim();
		int length = body.Length;
		if ((length < 1 || length > 4000) ? true : false)
		{
			return Result<PortalReviewCommentView>.Fail(Errors.Validation("Comment must be 1-4000 characters."));
		}
		Guid? parentId = input.ParentCommentId;
		Guid pid = default;
		int num;
		if (parentId.HasValue)
		{
			pid = parentId.GetValueOrDefault();
			num = 1;
		}
		else
		{
			num = 0;
		}
		if (num != 0 && (await reviews.ListCommentsAsync(ctx.OrgId, sessionId, itemId, ct)).All((ReviewComment c) => c.CommentId != pid))
		{
			return Result<PortalReviewCommentView>.Fail(Errors.Validation("The parent comment does not belong to this item."));
		}
		ReviewComment comment = new ReviewComment
		{
			CommentId = Guid.NewGuid(),
			SessionId = sessionId,
			ItemId = itemId,
			OrgId = ctx.OrgId,
			AuthorMembershipId = ctx.MembershipId,
			Body = body,
			ParentCommentId = parentId,
			CreatedAtUtc = clock.UtcNow
		};
		await reviews.AddCommentAsync(comment, ct);
		if (item.Status == "Open")
		{
			item.Status = "InDiscussion";
			item.UpdatedAtUtc = clock.UtcNow;
			await reviews.UpdateItemAsync(item, ct);
		}
		await AddActivityAsync(ctx, sessionId, itemId, "comment-added", (!parentId.HasValue) ? "new comment" : "reply", ct);
		await NotifyJoinedAsync(ctx, session, "review-comment-added", comment.CommentId, ct);
		await uow.SaveChangesAsync(ct);
		await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "review.comment-added", "review-item", itemId.ToString(), "success", $"session={sessionId}", null, null, ct);
		await uow.SaveChangesAsync(ct);
		await PublishSessionHintAsync(ctx, session, "review", ct);
		return Result<PortalReviewCommentView>.Ok(await ToPortalCommentViewAsync(ctx, comment, ct));
	}

	public async Task<Result<PortalReviewItemDetails>> ChangeMyItemStatusAsync(MembershipContext ctx, Guid sessionId, Guid itemId, ChangeReviewItemStatusInput input, CancellationToken ct = default(CancellationToken))
	{
		Result<(ReviewSession Session, Case Case, ReviewParticipant Participant)> found = await EnsurePortalSessionAsync(ctx, sessionId, requireJoined: true, write: true, ct);
		if (found.IsFailure)
		{
			return Result<PortalReviewItemDetails>.Fail(found.Error);
		}
		var (session, _, _) = found.Value;
		if (session.Status != "Open")
		{
			return Result<PortalReviewItemDetails>.Fail(Errors.Conflict("Only an open review session can be changed."));
		}
		ReviewItem item = await reviews.GetItemAsync(ctx.OrgId, sessionId, itemId, ct);
		if (item == null)
		{
			return Result<PortalReviewItemDetails>.Fail(Errors.NotFound("review-item", itemId.ToString()));
		}
		string next = (input.Status ?? string.Empty).Trim();
		if (!ReviewItemStatuses.All.Contains(next, StringComparer.Ordinal))
		{
			return Result<PortalReviewItemDetails>.Fail(Errors.Validation("Unknown review item status."));
		}
		string note = (string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim());
		string text = next;
		bool flag3;
		if ((text == "Resolved" || text == "Dismissed") ? true : false)
		{
			bool flag = note == null;
			bool flag2 = flag;
			if (!flag2)
			{
				int length = note.Length;
				flag3 = ((length < 3 || length > 1000) ? true : false);
				flag2 = flag3;
			}
			if (flag2)
			{
				return Result<PortalReviewItemDetails>.Fail(Errors.Validation("A resolution or dismissal note of 3-1000 characters is required."));
			}
		}
		bool flag4 = next == "Open";
		bool flag5 = flag4;
		if (flag5)
		{
			switch (item.Status)
			{
			case "Resolved":
			case "Dismissed":
			case "InDiscussion":
				flag3 = true;
				break;
			default:
				flag3 = false;
				break;
			}
			flag5 = !flag3;
		}
		if (flag5)
		{
			return Result<PortalReviewItemDetails>.Fail(Errors.Conflict("This item cannot be reopened from its current state."));
		}
		bool flag6 = next == "InDiscussion";
		bool flag7 = flag6;
		if (flag7)
		{
			text = item.Status;
			flag3 = ((text == "Open" || text == "InDiscussion") ? true : false);
			flag7 = !flag3;
		}
		if (flag7)
		{
			return Result<PortalReviewItemDetails>.Fail(Errors.Conflict("Only an open item can enter discussion."));
		}
		text = next;
		flag3 = ((text == "Resolved" || text == "Dismissed") ? true : false);
		bool flag8 = flag3;
		bool flag9 = flag8;
		if (flag9)
		{
			text = item.Status;
			bool flag10 = ((text == "Resolved" || text == "Dismissed") ? true : false);
			flag9 = flag10;
		}
		if (flag9)
		{
			return Result<PortalReviewItemDetails>.Fail(Errors.Conflict("The item is already closed; reopen it before recording another decision."));
		}
		string previous = item.Status;
		item.Status = next;
		item.UpdatedAtUtc = clock.UtcNow;
		text = next;
		if ((text == "Resolved" || text == "Dismissed") ? true : false)
		{
			item.ResolvedAtUtc = clock.UtcNow;
			item.ResolvedByMembershipId = ctx.MembershipId;
			item.ResolutionNote = note;
		}
		else if (next == "Open")
		{
			item.ResolvedAtUtc = null;
			item.ResolvedByMembershipId = null;
			item.ResolutionNote = note;
		}
		await reviews.UpdateItemAsync(item, ct);
		await AddActivityAsync(ctx, sessionId, itemId, "status-changed", previous + " -> " + next + ((note == null) ? string.Empty : (": " + note)), ct);
		try
		{
			await uow.SaveChangesAsync(ct);
		}
		catch (ConcurrencyConflictException)
		{
			return Result<PortalReviewItemDetails>.Fail(Errors.Conflict("The review item changed concurrently; refresh and retry."));
		}
		await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "review.item-status-changed", "review-item", itemId.ToString(), "success", previous + "->" + next, null, null, ct);
		await uow.SaveChangesAsync(ct);
		switch (next)
		{
		case "Resolved":
		case "Dismissed":
		case "Open":
			flag3 = true;
			break;
		default:
			flag3 = false;
			break;
		}
		if (flag3)
		{
			ReviewService reviewService = this;
			MembershipContext ctx2 = ctx;
			ReviewSession session2 = session;
			string eventType;
			if (next == "Dismissed")
			{
				eventType = "review-rejected";
			}
			else
			{
				eventType = ((next == "Open") ? "review-requested" : "review-resolved");
			}
			await reviewService.NotifyJoinedAsync(ctx2, session2, eventType, itemId, ct);
		}
		await PublishSessionHintAsync(ctx, session, "review", ct);
		return Result<PortalReviewItemDetails>.Ok(await GetPortalItemDetailsAsync(ctx, session, item, ct));
	}

	public async Task<Result<PortalReviewAssignmentView>> AssignMyItemAsync(MembershipContext ctx, Guid sessionId, Guid itemId, AssignReviewItemInput input, CancellationToken ct = default(CancellationToken))
	{
		Result<(ReviewSession Session, Case Case, ReviewParticipant Participant)> found = await EnsurePortalSessionAsync(ctx, sessionId, requireJoined: true, write: true, ct);
		if (found.IsFailure)
		{
			return Result<PortalReviewAssignmentView>.Fail(found.Error);
		}
		var (session, _, _) = found.Value;
		if (session.Status != "Open")
		{
			return Result<PortalReviewAssignmentView>.Fail(Errors.Conflict("Only an open review session can be changed."));
		}
		if (await reviews.GetItemAsync(ctx.OrgId, sessionId, itemId, ct) == null)
		{
			return Result<PortalReviewAssignmentView>.Fail(Errors.NotFound("review-item", itemId.ToString()));
		}
		Guid? assigneeMembershipId = input.AssigneeMembershipId;
		Guid assigneeId = default;
		int num;
		if (assigneeMembershipId.HasValue)
		{
			assigneeId = assigneeMembershipId.GetValueOrDefault();
			num = 1;
		}
		else
		{
			num = 0;
		}
		if (num != 0)
		{
			ReviewParticipant assignee = await reviews.GetParticipantAsync(ctx.OrgId, sessionId, assigneeId, ct);
			if (assignee == null || assignee.Status == "Removed")
			{
				return Result<PortalReviewAssignmentView>.Fail(Errors.Validation("The assignee must be a session participant."));
			}
		}
		ReviewAssignment active = await reviews.GetActiveAssignmentAsync(ctx.OrgId, sessionId, itemId, ct);
		if (active != null)
		{
			active.EndedAtUtc = clock.UtcNow;
			active.EndedByMembershipId = ctx.MembershipId;
			await reviews.UpdateAssignmentAsync(active, ct);
		}
		assigneeMembershipId = input.AssigneeMembershipId;
		Guid newAssignee = default;
		int num2;
		if (assigneeMembershipId.HasValue)
		{
			newAssignee = assigneeMembershipId.GetValueOrDefault();
			num2 = 1;
		}
		else
		{
			num2 = 0;
		}
		if (num2 == 0)
		{
			return Result<PortalReviewAssignmentView>.Ok(await ToPortalAssignmentViewAsync(ctx, active ?? new ReviewAssignment
			{
				AssignmentId = Guid.Empty,
				SessionId = sessionId,
				ItemId = itemId,
				OrgId = ctx.OrgId,
				AssignedToMembershipId = Guid.Empty,
				AssignedByMembershipId = ctx.MembershipId,
				AssignedAtUtc = clock.UtcNow
			}, ct));
		}
		ReviewAssignment assignment = new ReviewAssignment
		{
			AssignmentId = Guid.NewGuid(),
			SessionId = sessionId,
			ItemId = itemId,
			OrgId = ctx.OrgId,
			AssignedToMembershipId = newAssignee,
			AssignedByMembershipId = ctx.MembershipId,
			AssignedAtUtc = clock.UtcNow,
			Note = (string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim())
		};
		await reviews.AddAssignmentAsync(assignment, ct);
		await AddActivityAsync(ctx, sessionId, itemId, "assigned", newAssignee.ToString(), ct);
		await NotifyMembershipAsync(ctx, newAssignee, "review-item-assigned", itemId, sessionId, session.CaseId, ct);
		await uow.SaveChangesAsync(ct);
		await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "review.item-assigned", "review-item", itemId.ToString(), "success", newAssignee.ToString(), null, null, ct);
		await uow.SaveChangesAsync(ct);
		await PublishSessionHintAsync(ctx, session, "review", ct);
		return Result<PortalReviewAssignmentView>.Ok(await ToPortalAssignmentViewAsync(ctx, assignment, ct));
	}

	public async Task<Result<ReviewPresenceResult>> HeartbeatMyPresenceAsync(MembershipContext ctx, Guid sessionId, Guid connectionId, CancellationToken ct = default(CancellationToken))
	{
		if (connectionId == Guid.Empty)
		{
			return Result<ReviewPresenceResult>.Fail(Errors.Validation("A connection id is required."));
		}
		Result<(ReviewSession Session, Case Case, ReviewParticipant Participant)> found = await EnsurePortalSessionAsync(ctx, sessionId, requireJoined: true, write: false, ct);
		if (found.IsFailure)
		{
			return Result<ReviewPresenceResult>.Fail(found.Error);
		}
		_ = found.Value.Session;
		ReviewPresenceConnection current = await reviews.GetPresenceAsync(ctx.OrgId, sessionId, connectionId, ct);
		if (current == null)
		{
			await reviews.AddPresenceAsync(new ReviewPresenceConnection
			{
				ConnectionId = connectionId,
				SessionId = sessionId,
				OrgId = ctx.OrgId,
				MembershipId = ctx.MembershipId,
				ConnectedAtUtc = clock.UtcNow,
				LastSeenAtUtc = clock.UtcNow
			}, ct);
		}
		else
		{
			if (current.MembershipId != ctx.MembershipId)
			{
				return Result<ReviewPresenceResult>.Fail(Errors.Forbidden());
			}
			current.LastSeenAtUtc = clock.UtcNow;
			await reviews.UpdatePresenceAsync(current, ct);
		}
		await reviews.PrunePresenceAsync(ctx.OrgId, sessionId, clock.UtcNow.AddHours(-1.0), ct);
		await uow.SaveChangesAsync(ct);
		return Result<ReviewPresenceResult>.Ok(await BuildPresenceAsync(ctx, sessionId, ct));
	}

	public async Task<Result<ReviewPresenceResult>> LeaveMyPresenceAsync(MembershipContext ctx, Guid sessionId, Guid connectionId, CancellationToken ct = default(CancellationToken))
	{
		Result<(ReviewSession Session, Case Case, ReviewParticipant Participant)> found = await EnsurePortalSessionAsync(ctx, sessionId, requireJoined: false, write: false, ct);
		if (found.IsFailure)
		{
			return Result<ReviewPresenceResult>.Fail(found.Error);
		}
		await reviews.DeletePresenceAsync(ctx.OrgId, sessionId, connectionId, ct);
		await uow.SaveChangesAsync(ct);
		return Result<ReviewPresenceResult>.Ok(await BuildPresenceAsync(ctx, found.Value.Session.SessionId, ct));
	}

	private async Task<PortalReviewItemDetails> GetPortalItemDetailsAsync(MembershipContext ctx, ReviewSession session, ReviewItem item, CancellationToken ct)
	{
		List<ReviewComment> comments = (await reviews.ListCommentsAsync(ctx.OrgId, session.SessionId, item.ItemId, ct)).Take(500).ToList();
		List<PortalReviewCommentView> portalComments = new List<PortalReviewCommentView>();
		foreach (ReviewComment c in comments)
		{
			List<PortalReviewCommentView> list = portalComments;
			list.Add(await ToPortalCommentViewAsync(ctx, c, ct));
		}
		List<ReviewAssignment> assignments = (await reviews.ListAssignmentsAsync(ctx.OrgId, session.SessionId, item.ItemId, ct)).ToList();
		List<PortalReviewAssignmentView> portalAssignments = new List<PortalReviewAssignmentView>();
		foreach (ReviewAssignment a in assignments)
		{
			List<PortalReviewAssignmentView> list2 = portalAssignments;
			list2.Add(await ToPortalAssignmentViewAsync(ctx, a, ct));
		}
		ReviewAssignment active = await reviews.GetActiveAssignmentAsync(ctx.OrgId, session.SessionId, item.ItemId, ct);
		return new PortalReviewItemDetails(Evidence: await BuildEvidenceAsync(ctx, session, item, ct), Item: await ToPortalItemSummaryAsync(ctx, item, comments.Count, active?.AssignedToMembershipId, ct), Comments: portalComments, Assignments: portalAssignments);
	}

    private async Task NotifyJoinedAsync(MembershipContext ctx, ReviewSession session, string eventType, Guid uniqueId, CancellationToken ct)
    {
        foreach (var item in (await reviews.ListParticipantsAsync(ctx.OrgId, session.SessionId, ct))
            .Where(p => p.Status == "Joined" && p.MembershipId != ctx.MembershipId).Take(50))
        {
            await NotifyMembershipAsync(ctx, item.MembershipId, eventType, uniqueId, session.SessionId, session.CaseId, ct);
        }
    }
}
