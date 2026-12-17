// Module 02: Case Collaboration Center application service.
// Owns authorization gates (server-side, rechecked per call), visibility
// isolation, message lifecycle, mentions, read state, secure attachment
// revalidation, audit events, and notification integration.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Collaboration.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Files;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Portal;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Collaboration;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Files;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Collaboration;

public sealed class CollaborationService(
    ICollaborationStore store,
    ICaseStore cases,
    ICaseAssetLinkStore assetLinks,
    IAssetStore assets,
    DigitalAssetService digitalAssets,
    IMembershipStore memberships,
    IOrganizationStore orgs,
    IDentistPortalScopeStore portalScopes,
    ICustomerAccountStore accounts,
    IPortalNotificationPreferenceStore notificationPreferences,
    NotificationService notifications,
    ICaseTrackingRealtimePublisher realtime,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private sealed record Actor(
        Guid OrgId, Guid MembershipId, Guid UserId, string Side, Guid? ClinicId,
        bool IsOwner, IReadOnlyList<string> Permissions, int TokenVersion,
        bool CanInternal, bool CanClinicVisible, bool PortalCanCommunicate)
    {
        public bool IsClinic => Side == ConversationSides.Clinic;
        public bool CanAccessCollaboration => IsClinic ? CanClinicVisible : (CanInternal || CanClinicVisible);
    }

    private sealed record ConversationAccess(
        CaseConversation Conversation, Case Case, Actor Actor,
        CaseConversationParticipant? Participant);

    private sealed class RecipientState(CollabMemberIdentity identity)
    {
        public CollabMemberIdentity Identity { get; } = identity;
        public bool Mentioned { get; set; }
        public bool ParentAuthor { get; set; }
    }

    // ------------------------------------------------------------------
    // Actor / access gates
    // ------------------------------------------------------------------

    private async Task<Result<Actor>> ResolveActorAsync(
        MembershipContext ctx, bool write, CancellationToken ct)
    {
        var membership = await memberships.GetAsync(ctx.MembershipId, ct);
        if (membership is null || membership.OrgId != ctx.OrgId
            || membership.Status != MembershipStatus.Active
            || membership.TokenVersion != ctx.TokenVersion)
            return Result<Actor>.Fail(Errors.AuthenticationFailed());

        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null)
            return Result<Actor>.Fail(Errors.Forbidden("This organization is not available."));

        var scope = await portalScopes.GetByMembershipAsync(ctx.MembershipId, ct);
        if (scope is not null)
        {
            if (scope.OrgId != ctx.OrgId)
                return Result<Actor>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
            if (org.Status != OrgStatus.Active)
                return Result<Actor>.Fail(Errors.Forbidden(
                    "This organization is not available; contact the laboratory."));
            if (ctx.PortalClinicId is not { } clinicId || scope.ClinicId != clinicId || !ctx.Has("portal.read"))
                return Result<Actor>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
            var account = await accounts.GetByClinicAsync(ctx.OrgId, clinicId, ct);
            if (!CustomerAccountPolicy.AllowsPortalRead(account?.Status))
                return Result<Actor>.Fail(Errors.Forbidden(
                    "This customer account is closed. Contact the laboratory for assistance."));
            if (write && !CustomerAccountPolicy.AllowsPortalWrite(account?.Status))
                return Result<Actor>.Fail(Errors.Forbidden("This customer account is read-only."));
            return Result<Actor>.Ok(new Actor(
                ctx.OrgId, ctx.MembershipId, ctx.UserId, ConversationSides.Clinic, clinicId,
                ctx.IsOwner, ctx.Permissions, ctx.TokenVersion,
                CanInternal: false, CanClinicVisible: true,
                PortalCanCommunicate: ctx.Has("portal.communicate")));
        }

        if (write && org.Status != OrgStatus.Active)
            return Result<Actor>.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."));
        if (!ctx.Has("cases.read"))
            return Result<Actor>.Fail(Errors.Forbidden());
        return Result<Actor>.Ok(new Actor(
            ctx.OrgId, ctx.MembershipId, ctx.UserId, ConversationSides.Lab, null,
            ctx.IsOwner, ctx.Permissions, ctx.TokenVersion,
            CanInternal: ctx.Has("messages.internal"),
            CanClinicVisible: ctx.Has("messages.customer"),
            PortalCanCommunicate: false));
    }

    private async Task<Result<(Case Case, Actor Actor)>> EnsureCaseAsync(
        MembershipContext ctx, Guid caseId, bool write, CancellationToken ct)
    {
        var actorResult = await ResolveActorAsync(ctx, write, ct);
        if (actorResult.IsFailure) return Result<(Case, Actor)>.Fail(actorResult.Error!);
        var actor = actorResult.Value;
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<(Case, Actor)>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (actor.IsClinic && kase.ClinicId != actor.ClinicId)
            return Result<(Case, Actor)>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (!actor.CanAccessCollaboration)
            return Result<(Case, Actor)>.Fail(Errors.Forbidden(
                "You do not have permission to access case collaboration."));
        if (actor.IsClinic && write && !actor.PortalCanCommunicate)
            return Result<(Case, Actor)>.Fail(Errors.Forbidden(
                "Clinic communication requires portal.communicate."));
        return Result<(Case, Actor)>.Ok((kase, actor));
    }

    private async Task<Result<ConversationAccess>> EnsureConversationAsync(
        MembershipContext ctx, Guid? expectedCaseId, Guid conversationId, bool write,
        bool allowArchived, CancellationToken ct)
    {
        var actorResult = await ResolveActorAsync(ctx, write, ct);
        if (actorResult.IsFailure) return Result<ConversationAccess>.Fail(actorResult.Error!);
        var actor = actorResult.Value;

        var conversation = await store.GetConversationAsync(ctx.OrgId, conversationId, ct);
        if (conversation is null || conversation.OrgId != ctx.OrgId
            || (expectedCaseId.HasValue && conversation.CaseId != expectedCaseId.Value))
            return Result<ConversationAccess>.Fail(Errors.NotFound("conversation", conversationId.ToString()));

        if (conversation.VisibilityScope == ConversationVisibilities.Internal)
        {
            // Blind 404 for clinic callers: internal conversation existence is never disclosed.
            if (actor.Side != ConversationSides.Lab || !actor.CanInternal)
                return Result<ConversationAccess>.Fail(Errors.NotFound("conversation", conversationId.ToString()));
        }
        else if (conversation.VisibilityScope == ConversationVisibilities.ClinicVisible)
        {
            if (actor.IsClinic && !actor.CanClinicVisible)
                return Result<ConversationAccess>.Fail(Errors.Forbidden());
            if (!actor.IsClinic && !actor.CanClinicVisible)
                return Result<ConversationAccess>.Fail(Errors.Forbidden());
        }
        else
        {
            return Result<ConversationAccess>.Fail(Errors.NotFound("conversation", conversationId.ToString()));
        }

        var kase = await cases.GetAsync(conversation.CaseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId || kase.CaseId != conversation.CaseId)
            return Result<ConversationAccess>.Fail(Errors.NotFound("conversation", conversationId.ToString()));
        if (actor.IsClinic && (kase.ClinicId != actor.ClinicId || conversation.ClinicId != actor.ClinicId))
            return Result<ConversationAccess>.Fail(Errors.NotFound("conversation", conversationId.ToString()));

        CaseConversationParticipant? participant = null;
        if (conversation.VisibilityScope == ConversationVisibilities.Internal)
        {
            participant = await store.GetParticipantAsync(actor.OrgId, conversation.ConversationId, actor.MembershipId, ct);
            if (participant is null || participant.Status != ConversationParticipantStatuses.Active)
                return Result<ConversationAccess>.Fail(Errors.NotFound("conversation", conversationId.ToString()));
        }

        if (write && actor.IsClinic && !actor.PortalCanCommunicate)
            return Result<ConversationAccess>.Fail(Errors.Forbidden(
                "Clinic communication requires portal.communicate."));
        if (write && !allowArchived && conversation.Status == ConversationStatuses.Archived)
            return Result<ConversationAccess>.Fail(Errors.Conflict(
                "This conversation is archived; restore it before making changes."));

        return Result<ConversationAccess>.Ok(new ConversationAccess(conversation, kase, actor, participant));
    }

    private static bool CanWrite(ConversationAccess access) =>
        CollaborationPolicy.CanWriteConversation(
            access.Actor.Side == ConversationSides.Lab,
            access.Actor.CanInternal, access.Actor.CanClinicVisible,
            access.Actor.PortalCanCommunicate,
            access.Conversation.VisibilityScope, access.Conversation.Status);

    private static bool CanUseVisibility(Actor actor, string visibility) =>
        CollaborationPolicy.CanUseVisibilities(
            actor.Side == ConversationSides.Lab, actor.CanInternal, actor.CanClinicVisible, visibility);

    private async Task<CaseConversationParticipant> EnsureParticipantAsync(
        Actor actor, CaseConversation conversation, CancellationToken ct)
    {
        var existing = await store.GetParticipantAsync(actor.OrgId, conversation.ConversationId, actor.MembershipId, ct);
        if (existing is not null)
        {
            if (existing.Status != ConversationParticipantStatuses.Active)
            {
                existing.Status = ConversationParticipantStatuses.Active;
                existing.RemovedAtUtc = null;
                existing.JoinedAtUtc = clock.UtcNow;
                existing.Side = actor.Side;
                existing.UserId = actor.UserId;
            }
            return existing;
        }
        await store.EnsureParticipantAsync(actor.OrgId, conversation.ConversationId, actor.MembershipId,
            actor.UserId, actor.Side, clock.UtcNow, ct);
        return await store.GetParticipantAsync(actor.OrgId, conversation.ConversationId, actor.MembershipId, ct)
            ?? new CaseConversationParticipant
            {
                ConversationId = conversation.ConversationId,
                MembershipId = actor.MembershipId,
                OrgId = actor.OrgId,
                UserId = actor.UserId,
                Side = actor.Side,
                Role = ConversationParticipantRoles.Member,
                Status = ConversationParticipantStatuses.Active,
                JoinedAtUtc = clock.UtcNow
            };
    }

    // ------------------------------------------------------------------
    // Eligible audiences (used by mentions, participant add, notifications)
    // ------------------------------------------------------------------

    private async Task<Dictionary<Guid, CollabMemberIdentity>> ResolveEligibleAudienceAsync(
        Actor actor, CaseConversation conversation, Case kase, CancellationToken ct)
    {
        var result = new Dictionary<Guid, CollabMemberIdentity>();
        if (conversation.VisibilityScope == ConversationVisibilities.Internal)
        {
            var participants = await store.ListParticipantsAsync(actor.OrgId, conversation.ConversationId, ct);
            if (participants.Count == 0) return result;
            var lab = await store.ListEligibleLabMembersAsync(
                actor.OrgId, ["cases.read", "messages.internal"], ct);
            var labById = lab.ToDictionary(i => i.MembershipId);
            foreach (var p in participants)
                if (labById.TryGetValue(p.MembershipId, out var identity) && !identity.IsPortal)
                    result[p.MembershipId] = identity;
            return result;
        }

        var clinicMembers = await store.ListClinicPortalMembersAsync(actor.OrgId, kase.ClinicId, ct);
        foreach (var identity in clinicMembers.Where(i => i.ClinicId == kase.ClinicId && i.IsPortal))
            result[identity.MembershipId] = identity;
        var labMembers = await store.ListEligibleLabMembersAsync(
            actor.OrgId, ["cases.read", "messages.customer"], ct);
        foreach (var identity in labMembers.Where(i => !i.IsPortal))
            result[identity.MembershipId] = identity;
        return result;
    }

    private async Task<List<Guid>> RealtimeAudienceMembershipIdsAsync(
        ConversationAccess access, CancellationToken ct)
    {
        var ids = new HashSet<Guid> { access.Actor.MembershipId };
        var participants = await store.ListParticipantsAsync(
            access.Actor.OrgId, access.Conversation.ConversationId, ct);
        foreach (var p in participants) ids.Add(p.MembershipId);
        var audience = await ResolveEligibleAudienceAsync(
            access.Actor, access.Conversation, access.Case, ct);
        if (access.Conversation.VisibilityScope == ConversationVisibilities.ClinicVisible)
            foreach (var id in audience.Keys) ids.Add(id);
        return ids.ToList();
    }

    private async Task PublishHintAsync(
        ConversationAccess access, string kind, IReadOnlyList<Guid>? extraIds,
        CancellationToken ct)
    {
        try
        {
            var ids = await RealtimeAudienceMembershipIdsAsync(access, ct);
            if (extraIds is not null)
                foreach (var id in extraIds) if (!ids.Contains(id)) ids.Add(id);
            realtime.PublishToRecipients(access.Actor.OrgId, access.Conversation.CaseId, kind, ids);
        }
        catch
        {
            // Realtime hints are best-effort; REST persistence is authoritative.
        }
    }

    // ------------------------------------------------------------------
    // Conversations
    // ------------------------------------------------------------------

    public async Task<Result<CollabConversationPage>> ListConversationsAsync(
        MembershipContext ctx, Guid caseId, CollabConversationFilter filter, CancellationToken ct = default)
    {
        var gate = await EnsureCaseAsync(ctx, caseId, write: false, ct);
        if (gate.IsFailure) return Result<CollabConversationPage>.Fail(gate.Error!);
        var (kase, actor) = gate.Value;

        var allowed = new List<string>();
        if (actor.IsClinic)
        {
            allowed.Add(ConversationVisibilities.ClinicVisible);
        }
        else
        {
            if (actor.CanInternal) allowed.Add(ConversationVisibilities.Internal);
            if (actor.CanClinicVisible) allowed.Add(ConversationVisibilities.ClinicVisible);
        }
        if (allowed.Count == 0)
            return Result<CollabConversationPage>.Fail(Errors.Forbidden(
                "You do not have permission to access case collaboration."));

        if (!string.IsNullOrWhiteSpace(filter.Visibility))
        {
            if (!ConversationVisibilities.IsKnown(filter.Visibility))
                return Result<CollabConversationPage>.Fail(Errors.Validation("Unknown conversation visibility."));
            if (!allowed.Contains(filter.Visibility, StringComparer.Ordinal))
                return Result<CollabConversationPage>.Fail(actor.IsClinic
                    ? Errors.Forbidden("Internal discussions are available only to laboratory staff.")
                    : Errors.Forbidden("You do not have permission to view this conversation type."));
            allowed = [filter.Visibility];
        }
        if (!string.IsNullOrWhiteSpace(filter.Category) && !ConversationCategories.IsKnown(filter.Category))
            return Result<CollabConversationPage>.Fail(Errors.Validation("Unknown conversation category."));
        var search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim();
        if (search is { Length: > 200 })
            return Result<CollabConversationPage>.Fail(Errors.Validation("Search text must be 200 characters or fewer."));
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize <= 0 ? 25 : filter.PageSize, 1, CollaborationLimits.MaxPageSize);

        var result = await store.ListConversationsAsync(new CollabConversationListQuery(
            actor.OrgId, kase.CaseId, allowed, !actor.IsClinic,
            actor.IsClinic || actor.CanClinicVisible, actor.MembershipId,
            search, string.IsNullOrWhiteSpace(filter.Category) ? null : filter.Category.Trim(),
            filter.IncludeArchived, filter.OnlyArchived, page, pageSize), ct);

        var summaries = await MapConversationSummariesAsync(actor, result.Items, ct);
        return Result<CollabConversationPage>.Ok(
            new CollabConversationPage(summaries, result.Total, page, pageSize));
    }

    private async Task<IReadOnlyList<CollabConversationSummary>> MapConversationSummariesAsync(
        Actor actor, IReadOnlyList<CaseConversation> conversations, CancellationToken ct)
    {
        if (conversations.Count == 0) return [];
        var ids = conversations.Select(c => c.ConversationId).ToList();
        var lastMessages = await store.GetLastMessagesAsync(actor.OrgId, ids, ct);
        var messageCounts = await store.CountMessagesAsync(actor.OrgId, ids, ct);
        var unreadCounts = await store.CountUnreadAsync(actor.OrgId, ids, actor.MembershipId, ct);
        var participantCounts = await store.CountActiveParticipantsAsync(actor.OrgId, ids, ct);
        var participantRows = await store.ListParticipantsForConversationsAsync(actor.OrgId, ids, ct);

        var output = new List<CollabConversationSummary>(conversations.Count);
        foreach (var conversation in conversations)
        {
            lastMessages.TryGetValue(conversation.ConversationId, out var last);
            var mine = participantRows.FirstOrDefault(p =>
                p.ConversationId == conversation.ConversationId && p.MembershipId == actor.MembershipId);
            output.Add(new CollabConversationSummary(
                conversation.ConversationId,
                conversation.CaseId,
                conversation.Title,
                conversation.Category,
                conversation.VisibilityScope,
                conversation.Status,
                conversation.CreatedBySide,
                conversation.CreatedAtUtc,
                conversation.UpdatedAtUtc,
                last?.CreatedAtUtc ?? conversation.LastMessageAtUtc,
                last is null ? null : CollaborationPolicy.SafePreview(last.Body, last.Status),
                last?.AuthorSide,
                last?.AuthorMembershipId == actor.MembershipId,
                messageCounts.GetValueOrDefault(conversation.ConversationId),
                unreadCounts.GetValueOrDefault(conversation.ConversationId),
                participantCounts.GetValueOrDefault(conversation.ConversationId),
                mine?.Muted ?? false));
        }
        return output;
    }

    public async Task<Result<CollabConversationDetails>> CreateConversationAsync(
        MembershipContext ctx, Guid caseId, CollabCreateConversationInput input, CancellationToken ct = default)
    {
        var gate = await EnsureCaseAsync(ctx, caseId, write: true, ct);
        if (gate.IsFailure) return Result<CollabConversationDetails>.Fail(gate.Error!);
        var (kase, actor) = gate.Value;

        if (!CollaborationPolicy.IsValidTitle(input.Title))
            return Result<CollabConversationDetails>.Fail(Errors.Validation(
                $"Title must be {CollaborationLimits.MinTitleLength}-{CollaborationLimits.MaxTitleLength} characters."));
        if (!ConversationCategories.IsKnown(input.Category))
            return Result<CollabConversationDetails>.Fail(Errors.Validation("Unknown conversation category."));
        if (!ConversationVisibilities.IsKnown(input.Visibility))
            return Result<CollabConversationDetails>.Fail(Errors.Validation("Unknown conversation visibility."));
        if (input.Visibility == ConversationVisibilities.Internal && actor.IsClinic)
            return Result<CollabConversationDetails>.Fail(Errors.Forbidden(
                "Internal discussions are available only to laboratory staff."));
        if (!CanUseVisibility(actor, input.Visibility))
            return Result<CollabConversationDetails>.Fail(Errors.Forbidden(
                "You do not have permission to start this conversation type."));
        if (actor.IsClinic && !actor.PortalCanCommunicate)
            return Result<CollabConversationDetails>.Fail(Errors.Forbidden(
                "Clinic communication requires portal.communicate."));

        var requestedParticipants = (input.ParticipantMembershipIds ?? [])
            .Where(id => id != Guid.Empty).Distinct().ToList();
        if (requestedParticipants.Count > CollaborationLimits.MaxParticipantsPerConversation - 1)
            return Result<CollabConversationDetails>.Fail(Errors.Validation(
                "Too many participants were requested."));

        var participantCandidates = new Dictionary<Guid, CollabMemberIdentity>();
        if (requestedParticipants.Count > 0)
        {
            if (actor.IsClinic)
            {
                // Clinic staff may only add authorized clinic colleagues (never lab identities).
                var clinicMembers = await store.ListClinicPortalMembersAsync(actor.OrgId, kase.ClinicId, ct);
                foreach (var m in clinicMembers) participantCandidates[m.MembershipId] = m;
            }
            else
            {
                var required = new List<string> { "cases.read" };
                required.Add(input.Visibility == ConversationVisibilities.Internal
                    ? "messages.internal" : "messages.customer");
                var labMembers = await store.ListEligibleLabMembersAsync(actor.OrgId, required, ct);
                foreach (var m in labMembers) participantCandidates[m.MembershipId] = m;
                if (input.Visibility == ConversationVisibilities.ClinicVisible)
                {
                    var clinicMembers = await store.ListClinicPortalMembersAsync(actor.OrgId, kase.ClinicId, ct);
                    foreach (var m in clinicMembers) participantCandidates[m.MembershipId] = m;
                }
            }
            var invalid = requestedParticipants
                .Where(id => id != actor.MembershipId && !participantCandidates.ContainsKey(id)).ToList();
            if (invalid.Count > 0)
                return Result<CollabConversationDetails>.Fail(Errors.Validation(
                    "One or more participants are not eligible for this conversation."));
        }

        var now = clock.UtcNow;
        var conversation = new CaseConversation
        {
            ConversationId = Guid.NewGuid(),
            OrgId = actor.OrgId,
            CaseId = kase.CaseId,
            ClinicId = kase.ClinicId,
            Category = input.Category,
            Title = input.Title.Trim(),
            VisibilityScope = input.Visibility,
            Status = ConversationStatuses.Open,
            CreatedByMembershipId = actor.MembershipId,
            CreatedBySide = actor.Side,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        await store.AddConversationAsync(conversation, ct);

        var creator = new CaseConversationParticipant
        {
            ConversationId = conversation.ConversationId,
            MembershipId = actor.MembershipId,
            OrgId = actor.OrgId,
            UserId = actor.UserId,
            Side = actor.Side,
            Role = ConversationParticipantRoles.Owner,
            Status = ConversationParticipantStatuses.Active,
            JoinedAtUtc = now
        };
        await store.AddParticipantAsync(creator, ct);
        foreach (var membershipId in requestedParticipants.Where(id => id != actor.MembershipId))
        {
            var identity = participantCandidates[membershipId];
            await store.AddParticipantAsync(new CaseConversationParticipant
            {
                ConversationId = conversation.ConversationId,
                MembershipId = membershipId,
                OrgId = actor.OrgId,
                UserId = identity.UserId,
                Side = identity.IsPortal ? ConversationSides.Clinic : ConversationSides.Lab,
                Role = ConversationParticipantRoles.Member,
                Status = ConversationParticipantStatuses.Active,
                JoinedAtUtc = now
            }, ct);
        }

        await audit.WriteAsync(actor.OrgId, "membership", actor.MembershipId.ToString(),
            "collab.conversation-created", "collab-conversation",
            conversation.ConversationId.ToString(), "success",
            detail: $"{conversation.VisibilityScope}:{conversation.Category}", ct: ct);
        await uow.SaveChangesAsync(ct);

        var access = new ConversationAccess(conversation, kase, actor, creator);
        return await MapConversationDetailsAsync(access, ct);
    }

    public async Task<Result<CollabConversationDetails>> GetConversationAsync(
        MembershipContext ctx, Guid caseId, Guid conversationId, CancellationToken ct = default)
    {
        var gate = await EnsureConversationAsync(ctx, caseId, conversationId, write: false, allowArchived: true, ct);
        if (gate.IsFailure) return Result<CollabConversationDetails>.Fail(gate.Error!);
        return await MapConversationDetailsAsync(gate.Value, ct);
    }

    private async Task<Result<CollabConversationDetails>> MapConversationDetailsAsync(
        ConversationAccess access, CancellationToken ct)
    {
        var actor = access.Actor;
        var conversation = access.Conversation;
        var participants = await store.ListParticipantsAsync(actor.OrgId, conversation.ConversationId, ct);
        var mine = await store.GetParticipantAsync(actor.OrgId, conversation.ConversationId, actor.MembershipId, ct);
        var max = await store.GetMaxSequenceAsync(actor.OrgId, conversation.ConversationId, ct);
        var unreadMap = await store.CountUnreadAsync(actor.OrgId, [conversation.ConversationId], actor.MembershipId, ct);

        Dictionary<Guid, CollabMemberIdentity> identities = new();
        if (!actor.IsClinic && participants.Count > 0)
            identities = await store.GetMembershipIdentitiesAsync(
                actor.OrgId, participants.Select(p => p.MembershipId).ToList(), ct);

        var participantViews = participants.Select(p => new CollabParticipantView(
            p.Side,
            p.Role,
            p.MembershipId == actor.MembershipId,
            actor.IsClinic ? null : identities.GetValueOrDefault(p.MembershipId)?.DisplayName,
            p.JoinedAtUtc,
            p.Muted)).ToList();

        var canWrite = CanWrite(access);
        var canArchive = conversation.CreatedByMembershipId == actor.MembershipId
            || (!actor.IsClinic && CanUseVisibility(actor, conversation.VisibilityScope));
        var canManageParticipants = conversation.VisibilityScope == ConversationVisibilities.Internal
            && !actor.IsClinic
            && (conversation.CreatedByMembershipId == actor.MembershipId
                || participants.Any(p => p.MembershipId == actor.MembershipId
                                          && p.Role == ConversationParticipantRoles.Owner));

        return Result<CollabConversationDetails>.Ok(new CollabConversationDetails(
            conversation.ConversationId,
            conversation.CaseId,
            conversation.Title,
            conversation.Category,
            conversation.VisibilityScope,
            conversation.Status,
            conversation.CreatedBySide,
            conversation.CreatedAtUtc,
            conversation.UpdatedAtUtc,
            conversation.ArchivedAtUtc,
            mine is { Status: ConversationParticipantStatuses.Active } && mine.Muted,
            mine is { Status: ConversationParticipantStatuses.Active } ? mine.LastReadSequence : 0,
            max,
            unreadMap.GetValueOrDefault(conversation.ConversationId),
            participantViews,
            canWrite,
            canArchive,
            canManageParticipants));
    }

    public async Task<Result<CollabConversationDetails>> ArchiveConversationAsync(
        MembershipContext ctx, Guid caseId, Guid conversationId, CancellationToken ct = default)
    {
        var gate = await EnsureConversationAsync(ctx, caseId, conversationId, write: true, allowArchived: true, ct);
        if (gate.IsFailure) return Result<CollabConversationDetails>.Fail(gate.Error!);
        var access = gate.Value;
        var actor = access.Actor;
        var conversation = access.Conversation;
        var canArchive = !actor.IsClinic
            ? CanUseVisibility(actor, conversation.VisibilityScope)
            : conversation.CreatedByMembershipId == actor.MembershipId;
        if (!canArchive)
            return Result<CollabConversationDetails>.Fail(Errors.Forbidden(
                "You do not have permission to archive this conversation."));
        if (conversation.Status == ConversationStatuses.Archived)
            return await MapConversationDetailsAsync(access, ct);

        conversation.Status = ConversationStatuses.Archived;
        conversation.ArchivedAtUtc = clock.UtcNow;
        conversation.ArchivedByMembershipId = actor.MembershipId;
        conversation.UpdatedAtUtc = clock.UtcNow;
        await audit.WriteAsync(actor.OrgId, "membership", actor.MembershipId.ToString(),
            "collab.conversation-archived", "collab-conversation",
            conversation.ConversationId.ToString(), "success", ct: ct);
        await uow.SaveChangesAsync(ct);
        await PublishHintAsync(access, "collaboration", null, ct);
        return await MapConversationDetailsAsync(access, ct);
    }

    public async Task<Result<CollabConversationDetails>> RestoreConversationAsync(
        MembershipContext ctx, Guid caseId, Guid conversationId, CancellationToken ct = default)
    {
        var gate = await EnsureConversationAsync(ctx, caseId, conversationId, write: true, allowArchived: true, ct);
        if (gate.IsFailure) return Result<CollabConversationDetails>.Fail(gate.Error!);
        var access = gate.Value;
        var actor = access.Actor;
        var conversation = access.Conversation;
        var canArchive = !actor.IsClinic
            ? CanUseVisibility(actor, conversation.VisibilityScope)
            : conversation.CreatedByMembershipId == actor.MembershipId;
        if (!canArchive)
            return Result<CollabConversationDetails>.Fail(Errors.Forbidden(
                "You do not have permission to restore this conversation."));
        if (conversation.Status == ConversationStatuses.Open)
            return await MapConversationDetailsAsync(access, ct);

        conversation.Status = ConversationStatuses.Open;
        conversation.ArchivedAtUtc = null;
        conversation.ArchivedByMembershipId = null;
        conversation.UpdatedAtUtc = clock.UtcNow;
        await audit.WriteAsync(actor.OrgId, "membership", actor.MembershipId.ToString(),
            "collab.conversation-restored", "collab-conversation",
            conversation.ConversationId.ToString(), "success", ct: ct);
        await uow.SaveChangesAsync(ct);
        await PublishHintAsync(access, "collaboration", null, ct);
        return await MapConversationDetailsAsync(access, ct);
    }

    public async Task<Result<CollabConversationDetails>> SetMutedAsync(
        MembershipContext ctx, Guid caseId, Guid conversationId, bool muted, CancellationToken ct = default)
    {
        var gate = await EnsureConversationAsync(ctx, caseId, conversationId, write: false, allowArchived: true, ct);
        if (gate.IsFailure) return Result<CollabConversationDetails>.Fail(gate.Error!);
        var access = gate.Value;
        var participant = await EnsureParticipantAsync(access.Actor, access.Conversation, ct);
        participant.Muted = muted;
        await uow.SaveChangesAsync(ct);
        return await MapConversationDetailsAsync(access, ct);
    }

    public async Task<Result<long>> MarkReadAsync(
        MembershipContext ctx, Guid caseId, Guid conversationId, long lastReadSequence, CancellationToken ct = default)
    {
        if (lastReadSequence < 0)
            return Result<long>.Fail(Errors.Validation("lastReadSequence must be zero or greater."));
        var gate = await EnsureConversationAsync(ctx, caseId, conversationId, write: false, allowArchived: true, ct);
        if (gate.IsFailure) return Result<long>.Fail(gate.Error!);
        var access = gate.Value;
        var max = await store.GetMaxSequenceAsync(access.Actor.OrgId, access.Conversation.ConversationId, ct);
        var target = Math.Min(lastReadSequence, max);
        var participant = await EnsureParticipantAsync(access.Actor, access.Conversation, ct);
        if (target > participant.LastReadSequence) participant.LastReadSequence = target;
        participant.LastReadAtUtc = clock.UtcNow;
        await uow.SaveChangesAsync(ct);
        return Result<long>.Ok(participant.LastReadSequence);
    }

    // ------------------------------------------------------------------
    // Participants
    // ------------------------------------------------------------------

    public async Task<Result<IReadOnlyList<CollabEligibleParticipant>>> ListEligibleParticipantsAsync(
        MembershipContext ctx, Guid caseId, string visibility, string? query, CancellationToken ct = default)
    {
        var gate = await EnsureCaseAsync(ctx, caseId, write: false, ct);
        if (gate.IsFailure) return Result<IReadOnlyList<CollabEligibleParticipant>>.Fail(gate.Error!);
        var (kase, actor) = gate.Value;
        if (actor.IsClinic)
            return Result<IReadOnlyList<CollabEligibleParticipant>>.Fail(Errors.Forbidden(
                "Only laboratory staff can manage conversation participants."));
        if (!ConversationVisibilities.IsKnown(visibility))
            return Result<IReadOnlyList<CollabEligibleParticipant>>.Fail(Errors.Validation("Unknown conversation visibility."));
        if (!CanUseVisibility(actor, visibility))
            return Result<IReadOnlyList<CollabEligibleParticipant>>.Fail(Errors.Forbidden());
        var q = (query ?? string.Empty).Trim();
        if (q.Length > 100)
            return Result<IReadOnlyList<CollabEligibleParticipant>>.Fail(Errors.Validation("Search text must be 100 characters or fewer."));

        var output = new Dictionary<Guid, CollabEligibleParticipant>();
        var required = visibility == ConversationVisibilities.Internal
            ? new List<string> { "cases.read", "messages.internal" }
            : ["cases.read", "messages.customer"];
        var labMembers = await store.ListEligibleLabMembersAsync(actor.OrgId, required, ct);
        foreach (var m in labMembers.Where(m => m.MembershipId != actor.MembershipId))
            output[m.MembershipId] = new CollabEligibleParticipant(m.MembershipId, ConversationSides.Lab, m.DisplayName);
        if (visibility == ConversationVisibilities.ClinicVisible)
        {
            var clinicMembers = await store.ListClinicPortalMembersAsync(actor.OrgId, kase.ClinicId, ct);
            foreach (var m in clinicMembers)
                output[m.MembershipId] = new CollabEligibleParticipant(m.MembershipId, ConversationSides.Clinic, m.DisplayName);
        }
        return Result<IReadOnlyList<CollabEligibleParticipant>>.Ok(output.Values
            .Where(p => q.Length == 0 || p.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p.Side, StringComparer.Ordinal)
            .ThenBy(p => p.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Take(20).ToList());
    }

    public async Task<Result<CollabConversationDetails>> AddParticipantAsync(
        MembershipContext ctx, Guid caseId, Guid conversationId, Guid membershipId, CancellationToken ct = default)
    {
        var gate = await EnsureConversationAsync(ctx, caseId, conversationId, write: true, allowArchived: false, ct);
        if (gate.IsFailure) return Result<CollabConversationDetails>.Fail(gate.Error!);
        var access = gate.Value;
        var actor = access.Actor;
        var conversation = access.Conversation;
        if (actor.IsClinic)
            return Result<CollabConversationDetails>.Fail(Errors.Forbidden());
        if (conversation.VisibilityScope != ConversationVisibilities.Internal)
            return Result<CollabConversationDetails>.Fail(Errors.Validation(
                "Clinic-visible conversations include all authorized case members; only internal participant lists are managed explicitly."));
        var participants = await store.ListParticipantsAsync(actor.OrgId, conversation.ConversationId, ct);
        if (conversation.CreatedByMembershipId != actor.MembershipId
            && !participants.Any(p => p.MembershipId == actor.MembershipId && p.Role == ConversationParticipantRoles.Owner))
            return Result<CollabConversationDetails>.Fail(Errors.Forbidden(
                "Only the conversation owner can add participants."));
        if (membershipId == Guid.Empty || membershipId == actor.MembershipId)
            return Result<CollabConversationDetails>.Fail(Errors.Validation("Choose another eligible laboratory member."));
        if (participants.Count >= CollaborationLimits.MaxParticipantsPerConversation)
            return Result<CollabConversationDetails>.Fail(Errors.Conflict("This conversation has reached the participant limit."));

        var eligibleLab = await store.ListEligibleLabMembersAsync(
            actor.OrgId, ["cases.read", "messages.internal"], ct);
        var identity = eligibleLab.FirstOrDefault(m => m.MembershipId == membershipId && !m.IsPortal);
        if (identity is null)
            return Result<CollabConversationDetails>.Fail(Errors.Validation(
                "The selected member is not eligible for this internal conversation."));

        var existing = await store.GetParticipantAsync(actor.OrgId, conversation.ConversationId, membershipId, ct);
        if (existing is not null && existing.Status == ConversationParticipantStatuses.Active)
            return Result<CollabConversationDetails>.Fail(Errors.Conflict("This member is already a participant."));
        if (existing is not null)
        {
            existing.Status = ConversationParticipantStatuses.Active;
            existing.RemovedAtUtc = null;
            existing.JoinedAtUtc = clock.UtcNow;
            existing.Side = ConversationSides.Lab;
            existing.UserId = identity.UserId;
            existing.Role = ConversationParticipantRoles.Member;
        }
        else
        {
            await store.AddParticipantAsync(new CaseConversationParticipant
            {
                ConversationId = conversation.ConversationId,
                MembershipId = membershipId,
                OrgId = actor.OrgId,
                UserId = identity.UserId,
                Side = ConversationSides.Lab,
                Role = ConversationParticipantRoles.Member,
                Status = ConversationParticipantStatuses.Active,
                JoinedAtUtc = clock.UtcNow
            }, ct);
        }
        await audit.WriteAsync(actor.OrgId, "membership", actor.MembershipId.ToString(),
            "collab.participant-added", "collab-conversation", conversation.ConversationId.ToString(),
            "success", detail: membershipId.ToString(), ct: ct);
        await uow.SaveChangesAsync(ct);
        await PublishHintAsync(access, "collaboration", [membershipId], ct);
        return await MapConversationDetailsAsync(access, ct);
    }

    public async Task<Result<CollabConversationDetails>> RemoveParticipantAsync(
        MembershipContext ctx, Guid caseId, Guid conversationId, Guid membershipId, CancellationToken ct = default)
    {
        var gate = await EnsureConversationAsync(ctx, caseId, conversationId, write: true, allowArchived: false, ct);
        if (gate.IsFailure) return Result<CollabConversationDetails>.Fail(gate.Error!);
        var access = gate.Value;
        var actor = access.Actor;
        var conversation = access.Conversation;
        if (actor.IsClinic)
            return Result<CollabConversationDetails>.Fail(Errors.Forbidden());
        if (conversation.VisibilityScope != ConversationVisibilities.Internal)
            return Result<CollabConversationDetails>.Fail(Errors.Validation(
                "Clinic-visible conversation participation follows case authorization."));
        if (membershipId == conversation.CreatedByMembershipId)
            return Result<CollabConversationDetails>.Fail(Errors.Conflict(
                "The conversation owner cannot be removed; archive the conversation instead."));
        if (membershipId != actor.MembershipId
            && conversation.CreatedByMembershipId != actor.MembershipId
            && !(await store.ListParticipantsAsync(actor.OrgId, conversation.ConversationId, ct))
                .Any(p => p.MembershipId == actor.MembershipId && p.Role == ConversationParticipantRoles.Owner))
            return Result<CollabConversationDetails>.Fail(Errors.Forbidden(
                "Only the conversation owner can remove other participants."));

        var participant = await store.GetParticipantAsync(actor.OrgId, conversation.ConversationId, membershipId, ct);
        if (participant is null || participant.Status != ConversationParticipantStatuses.Active)
            return Result<CollabConversationDetails>.Fail(Errors.NotFound("participant", membershipId.ToString()));
        participant.Status = ConversationParticipantStatuses.Removed;
        participant.RemovedAtUtc = clock.UtcNow;
        await audit.WriteAsync(actor.OrgId, "membership", actor.MembershipId.ToString(),
            "collab.participant-removed", "collab-conversation", conversation.ConversationId.ToString(),
            "success", detail: membershipId.ToString(), ct: ct);
        await uow.SaveChangesAsync(ct);
        await PublishHintAsync(access, "collaboration", [membershipId], ct);
        return await MapConversationDetailsAsync(access, ct);
    }

    // ------------------------------------------------------------------
    // Messages
    // ------------------------------------------------------------------

    public async Task<Result<CollabMessagePage>> ListMessagesAsync(
        MembershipContext ctx, Guid caseId, Guid conversationId, long? afterSequence, long? beforeSequence,
        int take, CancellationToken ct = default)
    {
        if (afterSequence.HasValue && beforeSequence.HasValue)
            return Result<CollabMessagePage>.Fail(Errors.Validation(
                "Use either afterSequence or beforeSequence, not both."));
        if (afterSequence is < 0 || beforeSequence is < 0)
            return Result<CollabMessagePage>.Fail(Errors.Validation("Sequence cursors must be zero or greater."));
        var gate = await EnsureConversationAsync(ctx, caseId, conversationId, write: false, allowArchived: true, ct);
        if (gate.IsFailure) return Result<CollabMessagePage>.Fail(gate.Error!);
        var access = gate.Value;
        take = Math.Clamp(take <= 0 ? CollaborationLimits.DefaultPageSize : take, 1, CollaborationLimits.MaxPageSize);
        var result = await store.ListMessagesAsync(
            access.Actor.OrgId, access.Conversation.ConversationId, afterSequence, beforeSequence, take, ct);
        var views = await MapMessagesAsync(access, result.Items, ct);
        return Result<CollabMessagePage>.Ok(new CollabMessagePage(
            views, result.HasMoreOlder, result.HasMoreNewer, result.MaxSequence));
    }

    public async Task<Result<CollabMessageView>> GetMessageAsync(
        MembershipContext ctx, Guid caseId, Guid conversationId, Guid messageId, CancellationToken ct = default)
    {
        var gate = await EnsureConversationAsync(ctx, caseId, conversationId, write: false, allowArchived: true, ct);
        if (gate.IsFailure) return Result<CollabMessageView>.Fail(gate.Error!);
        var access = gate.Value;
        var message = await store.GetMessageAsync(access.Actor.OrgId, messageId, ct);
        if (message is null || message.ConversationId != access.Conversation.ConversationId
            || message.CaseId != access.Conversation.CaseId)
            return Result<CollabMessageView>.Fail(Errors.NotFound("message", messageId.ToString()));
        var views = await MapMessagesAsync(access, [message], ct);
        return Result<CollabMessageView>.Ok(views[0]);
    }

    public async Task<Result<CollabMessageView>> SendMessageAsync(
        MembershipContext ctx, Guid caseId, Guid conversationId, CollabSendMessageInput input, CancellationToken ct = default)
    {
        var gate = await EnsureConversationAsync(ctx, caseId, conversationId, write: true, allowArchived: false, ct);
        if (gate.IsFailure) return Result<CollabMessageView>.Fail(gate.Error!);
        var access = gate.Value;
        var actor = access.Actor;
        var conversation = access.Conversation;
        var kase = access.Case;

        if (!CanWrite(access))
            return Result<CollabMessageView>.Fail(Errors.Forbidden(
                "You do not have permission to post in this conversation."));

        var body = CollaborationPolicy.NormalizeBody(input.Body, out var bodyError);
        if (body is null)
            return Result<CollabMessageView>.Fail(Errors.Validation(bodyError ?? "Message body is required."));
        if (!CollaborationPolicy.IsValidClientMessageId(input.ClientMessageId, out var clientMessageId))
            return Result<CollabMessageView>.Fail(Errors.Validation(
                $"Client message id must be {CollaborationLimits.MaxClientMessageIdLength} characters or fewer."));

        if (clientMessageId is not null)
        {
            var replay = await store.FindByClientMessageIdAsync(
                actor.OrgId, conversation.ConversationId, actor.MembershipId, clientMessageId, ct);
            if (replay is not null)
            {
                if (replay.CaseId != conversation.CaseId || replay.VisibilityScope != conversation.VisibilityScope)
                    return Result<CollabMessageView>.Fail(Errors.Conflict(
                        "Client message id was already used for a different message."));
                var existingViews = await MapMessagesAsync(access, [replay], ct);
                return Result<CollabMessageView>.Ok(existingViews[0]);
            }
        }

        // Attachment references (max 5, unique, case-linked, clinic-visible requires explicit share).
        var assetIds = (input.AttachmentAssetIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        if (assetIds.Count > CollaborationLimits.MaxAttachmentsPerMessage)
            return Result<CollabMessageView>.Fail(Errors.Validation(
                $"A message may include at most {CollaborationLimits.MaxAttachmentsPerMessage} attachments."));
        var attachmentRows = new List<CaseMessageAttachment>();
        foreach (var assetId in assetIds)
        {
            var asset = await assets.GetAsync(assetId, ct);
            if (asset is null || asset.OrgId != actor.OrgId || asset.IsDeleted)
                return Result<CollabMessageView>.Fail(Errors.Validation(
                    "One or more attachments are unavailable."));
            var link = await assetLinks.GetLinkAsync(actor.OrgId, kase.CaseId, assetId, ct);
            if (link is null)
                return Result<CollabMessageView>.Fail(Errors.Validation(
                    "Attachments must be files already linked to this case."));
            if (conversation.VisibilityScope == ConversationVisibilities.ClinicVisible && !link.PortalVisible)
                return Result<CollabMessageView>.Fail(Errors.Validation(
                    "Attachments in a clinic-visible conversation must be explicitly shared with the clinic."));
            attachmentRows.Add(new CaseMessageAttachment
            {
                AttachmentId = Guid.NewGuid(),
                MessageId = Guid.Empty, // set once the message id exists
                ConversationId = conversation.ConversationId,
                OrgId = actor.OrgId,
                AssetId = asset.AssetId,
                AssetVersion = asset.Version,
                FileName = asset.FileName,
                ContentType = asset.ContentType,
                SizeBytes = asset.SizeBytes,
                CreatedByMembershipId = actor.MembershipId,
                CreatedAtUtc = clock.UtcNow
            });
        }

        // Parent message (one-level threads; reply to a reply normalizes to root).
        CaseMessage? parent = null;
        CaseMessage? root = null;
        Guid? parentId = null;
        if (input.ParentMessageId.HasValue)
        {
            parent = await store.GetMessageAsync(actor.OrgId, input.ParentMessageId.Value, ct);
            if (parent is null || parent.ConversationId != conversation.ConversationId
                || parent.CaseId != conversation.CaseId
                || parent.VisibilityScope != conversation.VisibilityScope)
                return Result<CollabMessageView>.Fail(Errors.NotFound("message", input.ParentMessageId.Value.ToString()));
            if (parent.Status == CaseMessageStatuses.Withdrawn)
                return Result<CollabMessageView>.Fail(Errors.Conflict("A withdrawn message cannot be replied to."));
            root = parent;
            if (parent.ParentMessageId.HasValue)
            {
                root = await store.GetMessageAsync(actor.OrgId, parent.ParentMessageId.Value, ct);
                if (root is null || root.ConversationId != conversation.ConversationId
                    || root.CaseId != conversation.CaseId
                    || root.VisibilityScope != conversation.VisibilityScope)
                    return Result<CollabMessageView>.Fail(Errors.Validation("The reply target is not available."));
                if (root.Status == CaseMessageStatuses.Withdrawn)
                    return Result<CollabMessageView>.Fail(Errors.Conflict("A withdrawn message cannot be replied to."));
            }
            parentId = root.MessageId;
        }

        // Mention validation against the authorized audience for this conversation + caller side.
        var mentionIds = (input.MentionMembershipIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        if (mentionIds.Count > CollaborationLimits.MaxMentionsPerMessage)
            return Result<CollabMessageView>.Fail(Errors.Validation(
                $"A message may mention at most {CollaborationLimits.MaxMentionsPerMessage} users."));
        var audience = await ResolveEligibleAudienceAsync(actor, conversation, kase, ct);
        Dictionary<Guid, CollabMemberIdentity> mentionAudience;
        if (actor.IsClinic)
        {
            mentionAudience = new Dictionary<Guid, CollabMemberIdentity>();
            var clinicMembers = await store.ListClinicPortalMembersAsync(actor.OrgId, kase.ClinicId, ct);
            foreach (var identity in clinicMembers.Where(i => i.ClinicId == kase.ClinicId && i.IsPortal))
                mentionAudience[identity.MembershipId] = identity;
        }
        else
        {
            mentionAudience = audience;
        }
        if (mentionIds.Any(id => !mentionAudience.ContainsKey(id)))
            return Result<CollabMessageView>.Fail(Errors.Validation(
                "One or more mentioned users are not eligible for this conversation."));

        var now = clock.UtcNow;
        var message = new CaseMessage
        {
            MessageId = Guid.NewGuid(),
            ConversationId = conversation.ConversationId,
            OrgId = actor.OrgId,
            CaseId = kase.CaseId,
            Sequence = await store.NextMessageSequenceAsync(ct),
            AuthorMembershipId = actor.MembershipId,
            AuthorUserId = actor.UserId,
            AuthorSide = actor.Side,
            ParentMessageId = parentId,
            Body = body,
            ContentType = CaseMessageContentTypes.Text,
            VisibilityScope = conversation.VisibilityScope,
            Status = CaseMessageStatuses.Published,
            ClientMessageId = clientMessageId,
            CreatedAtUtc = now
        };

        foreach (var attachment in attachmentRows) attachment.MessageId = message.MessageId;
        var mentionRows = mentionIds.Select(id =>
        {
            var identity = mentionAudience[id];
            return new CaseMessageMention
            {
                MentionId = Guid.NewGuid(),
                MessageId = message.MessageId,
                ConversationId = conversation.ConversationId,
                OrgId = actor.OrgId,
                MentionedMembershipId = id,
                MentionedUserId = identity.UserId,
                MentionedSide = identity.IsPortal ? ConversationSides.Clinic : ConversationSides.Lab,
                CreatedAtUtc = now
            };
        }).ToList();

        await EnsureParticipantAsync(actor, conversation, ct);
        // Mentioned clinic-visible audience members are auto-enrolled so read/mute state exists.
        if (conversation.VisibilityScope == ConversationVisibilities.ClinicVisible)
        {
            foreach (var mention in mentionRows)
            {
                var identity = mentionAudience[mention.MentionedMembershipId];
                await store.EnsureParticipantAsync(actor.OrgId, conversation.ConversationId,
                    mention.MentionedMembershipId, identity.UserId, mention.MentionedSide, now, ct);
            }
        }

        await store.AddMessageAsync(message, ct);
        await store.AddAttachmentsAsync(attachmentRows, ct);
        await store.AddMentionsAsync(mentionRows, ct);

        await audit.WriteAsync(actor.OrgId, "membership", actor.MembershipId.ToString(),
            "collab.message-posted", "collab-message", message.MessageId.ToString(), "success",
            detail: $"{conversation.VisibilityScope}:{conversation.ConversationId}", ct: ct);

        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (UniqueIndexConflictException)
        {
            if (clientMessageId is not null)
            {
                var replay = await store.FindByClientMessageIdAsync(
                    actor.OrgId, conversation.ConversationId, actor.MembershipId, clientMessageId, ct);
                if (replay is not null)
                {
                    var views = await MapMessagesAsync(access, [replay], ct);
                    return Result<CollabMessageView>.Ok(views[0]);
                }
            }
            return Result<CollabMessageView>.Fail(Errors.Conflict(
                "Message conflicted with a concurrent write; refresh and retry."));
        }
        catch (ConcurrencyConflictException)
        {
            return Result<CollabMessageView>.Fail(Errors.Conflict(
                "Conversation changed concurrently; refresh and retry."));
        }
        await store.TouchConversationAsync(actor.OrgId, conversation.ConversationId, now, ct);

        // Notification delivery is deliberately decoupled: message persistence succeeded.
        try
        {
            await NotifyMessageAsync(access, message, root, mentionRows, now, ct);
        }
        catch
        {
            // A failed notification must never erase or fail a persisted message.
        }
        await PublishHintAsync(access, "collaboration", null, ct);

        var mapped = await MapMessagesAsync(access, [message], ct);
        return Result<CollabMessageView>.Ok(mapped[0]);
    }

    private async Task NotifyMessageAsync(
        ConversationAccess access, CaseMessage message, CaseMessage? parent,
        IReadOnlyList<CaseMessageMention> mentions, DateTimeOffset now, CancellationToken ct)
    {
        var actor = access.Actor;
        var conversation = access.Conversation;
        var kase = access.Case;
        var recipients = new Dictionary<Guid, RecipientState>();
        var participants = await store.ListParticipantsAsync(actor.OrgId, conversation.ConversationId, ct);
        var mutedIds = participants.Where(p => p.Muted).Select(p => p.MembershipId).ToHashSet();
        var activeParticipantIds = participants.Select(p => p.MembershipId).ToList();
        var audience = await ResolveEligibleAudienceAsync(actor, conversation, kase, ct);

        void Add(CollabMemberIdentity identity, bool mentioned = false, bool parentAuthor = false)
        {
            if (identity.Status != MembershipStatus.Active) return;
            if (!recipients.TryGetValue(identity.MembershipId, out var state))
            {
                state = new RecipientState(identity);
                recipients[identity.MembershipId] = state;
            }
            state.Mentioned |= mentioned;
            state.ParentAuthor |= parentAuthor;
        }

        if (activeParticipantIds.Count > 0)
        {
            var identities = await store.GetMembershipIdentitiesAsync(actor.OrgId, activeParticipantIds, ct);
            foreach (var id in activeParticipantIds)
                if (identities.TryGetValue(id, out var identity) && audience.ContainsKey(id))
                    Add(identity);
        }

        if (conversation.VisibilityScope == ConversationVisibilities.ClinicVisible)
        {
            if (actor.IsClinic)
            {
                // Clinic message notifies the authorized laboratory side (messages.customer roster).
                var labMembers = await store.ListEligibleLabMembersAsync(
                    actor.OrgId, ["cases.read", "messages.customer"], ct);
                foreach (var identity in labMembers.Where(i => !i.IsPortal)) Add(identity);
            }
            else
            {
                // Lab message notifies every active clinic portal member of the case clinic.
                var clinicMembers = await store.ListClinicPortalMembersAsync(actor.OrgId, kase.ClinicId, ct);
                foreach (var identity in clinicMembers.Where(i => i.ClinicId == kase.ClinicId && i.IsPortal))
                    Add(identity);
            }
        }

        foreach (var mention in mentions)
        {
            if (audience.TryGetValue(mention.MentionedMembershipId, out var identity))
                Add(identity, mentioned: true);
        }
        if (parent is not null)
        {
            var identities = await store.GetMembershipIdentitiesAsync(
                actor.OrgId, [parent.AuthorMembershipId], ct);
            if (identities.TryGetValue(parent.AuthorMembershipId, out var identity)
                && audience.ContainsKey(identity.MembershipId))
                Add(identity, parentAuthor: true);
        }
        recipients.Remove(actor.MembershipId);

        foreach (var state in recipients.Values)
        {
            var identity = state.Identity;
            if (mutedIds.Contains(identity.MembershipId) && !state.Mentioned) continue;
            var eventType = state.Mentioned
                ? NotificationEvents.CollabMention
                : state.ParentAuthor ? NotificationEvents.CollabReply : NotificationEvents.CollabMessage;
            if (identity.IsPortal)
            {
                var stored = await notificationPreferences.GetAsync(identity.MembershipId, ct);
                var prefs = stored is null
                    ? PortalNotificationPreferences.Default
                    : new PortalNotificationPreferences(
                        stored.CaseUpdates, stored.Collaboration, stored.Delivery, stored.Billing);
                if (!prefs.Allows("case", eventType)) continue;
            }
            await notifications.CreateAsync(
                actor.OrgId, identity.UserId, eventType, "case",
                "collab-conversation", conversation.ConversationId, kase.CaseId,
                actor.MembershipId, ct,
                dedupeKey: $"{eventType}:collab-message:{message.MessageId:N}:{identity.UserId:N}");
        }
        await uow.SaveChangesAsync(ct);
    }

    public async Task<Result<CollabMessageView>> EditMessageAsync(
        MembershipContext ctx, Guid caseId, Guid conversationId, Guid messageId, string newBody, CancellationToken ct = default)
    {
        var gate = await EnsureConversationAsync(ctx, caseId, conversationId, write: true, allowArchived: false, ct);
        if (gate.IsFailure) return Result<CollabMessageView>.Fail(gate.Error!);
        var access = gate.Value;
        var actor = access.Actor;
        var conversation = access.Conversation;
        var message = await store.GetMessageAsync(actor.OrgId, messageId, ct);
        if (message is null || message.ConversationId != conversation.ConversationId
            || message.CaseId != conversation.CaseId)
            return Result<CollabMessageView>.Fail(Errors.NotFound("message", messageId.ToString()));
        if (message.AuthorMembershipId != actor.MembershipId)
            return Result<CollabMessageView>.Fail(Errors.Forbidden("Only the message author can edit this message."));
        if (!CanWrite(access))
            return Result<CollabMessageView>.Fail(Errors.Forbidden());
        if (message.Status == CaseMessageStatuses.Withdrawn)
            return Result<CollabMessageView>.Fail(Errors.Conflict("A withdrawn message cannot be edited."));
        var now = clock.UtcNow;
        if (!CollaborationPolicy.CanEditMessage(true, conversation.Status == ConversationStatuses.Open,
                message.Status, message.CreatedAtUtc, now))
            return Result<CollabMessageView>.Fail(Errors.Conflict(
                "The edit window for this message has closed."));
        var body = CollaborationPolicy.NormalizeBody(newBody, out var bodyError);
        if (body is null)
            return Result<CollabMessageView>.Fail(Errors.Validation(bodyError ?? "Message body is required."));
        if (body == message.Body)
        {
            var unchanged = await MapMessagesAsync(access, [message], ct);
            return Result<CollabMessageView>.Ok(unchanged[0]);
        }

        var revisionNumber = await store.GetMaxRevisionNumberAsync(actor.OrgId, message.MessageId, ct) + 1;
        await store.AddRevisionAsync(new CaseMessageRevision
        {
            RevisionId = Guid.NewGuid(),
            MessageId = message.MessageId,
            OrgId = actor.OrgId,
            RevisionNumber = revisionNumber,
            PreviousBody = message.Body,
            EditorMembershipId = actor.MembershipId,
            EditedAtUtc = now
        }, ct);
        message.Body = body;
        message.EditedAtUtc = now;
        await audit.WriteAsync(actor.OrgId, "membership", actor.MembershipId.ToString(),
            "collab.message-edited", "collab-message", message.MessageId.ToString(), "success",
            detail: $"revision:{revisionNumber}", ct: ct);
        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (UniqueIndexConflictException)
        {
            return Result<CollabMessageView>.Fail(Errors.Conflict(
                "Message changed concurrently; refresh and retry."));
        }
        catch (ConcurrencyConflictException)
        {
            return Result<CollabMessageView>.Fail(Errors.Conflict(
                "Message changed concurrently; refresh and retry."));
        }
        await store.TouchConversationAsync(actor.OrgId, conversation.ConversationId, now, ct);
        await PublishHintAsync(access, "collaboration", null, ct);
        var mapped = await MapMessagesAsync(access, [message], ct);
        return Result<CollabMessageView>.Ok(mapped[0]);
    }

    public async Task<Result<CollabMessageView>> WithdrawMessageAsync(
        MembershipContext ctx, Guid caseId, Guid conversationId, Guid messageId, CancellationToken ct = default)
    {
        var gate = await EnsureConversationAsync(ctx, caseId, conversationId, write: true, allowArchived: false, ct);
        if (gate.IsFailure) return Result<CollabMessageView>.Fail(gate.Error!);
        var access = gate.Value;
        var actor = access.Actor;
        var conversation = access.Conversation;
        var message = await store.GetMessageAsync(actor.OrgId, messageId, ct);
        if (message is null || message.ConversationId != conversation.ConversationId
            || message.CaseId != conversation.CaseId)
            return Result<CollabMessageView>.Fail(Errors.NotFound("message", messageId.ToString()));
        if (message.AuthorMembershipId != actor.MembershipId)
            return Result<CollabMessageView>.Fail(Errors.Forbidden("Only the message author can withdraw this message."));
        if (!CanWrite(access))
            return Result<CollabMessageView>.Fail(Errors.Forbidden());
        if (message.Status == CaseMessageStatuses.Withdrawn)
        {
            var already = await MapMessagesAsync(access, [message], ct);
            return Result<CollabMessageView>.Ok(already[0]);
        }

        message.Status = CaseMessageStatuses.Withdrawn;
        message.WithdrawnAtUtc = clock.UtcNow;
        message.WithdrawnByMembershipId = actor.MembershipId;
        await audit.WriteAsync(actor.OrgId, "membership", actor.MembershipId.ToString(),
            "collab.message-withdrawn", "collab-message", message.MessageId.ToString(), "success", ct: ct);
        await uow.SaveChangesAsync(ct);
        await store.TouchConversationAsync(actor.OrgId, conversation.ConversationId, clock.UtcNow, ct);
        await PublishHintAsync(access, "collaboration", null, ct);
        var mapped = await MapMessagesAsync(access, [message], ct);
        return Result<CollabMessageView>.Ok(mapped[0]);
    }

    public async Task<Result<CollabMessageView>> RemoveAttachmentAsync(
        MembershipContext ctx, Guid caseId, Guid conversationId, Guid messageId, Guid attachmentId, CancellationToken ct = default)
    {
        var gate = await EnsureConversationAsync(ctx, caseId, conversationId, write: true, allowArchived: false, ct);
        if (gate.IsFailure) return Result<CollabMessageView>.Fail(gate.Error!);
        var access = gate.Value;
        var actor = access.Actor;
        var conversation = access.Conversation;
        var message = await store.GetMessageAsync(actor.OrgId, messageId, ct);
        if (message is null || message.ConversationId != conversation.ConversationId
            || message.CaseId != conversation.CaseId)
            return Result<CollabMessageView>.Fail(Errors.NotFound("message", messageId.ToString()));
        if (message.AuthorMembershipId != actor.MembershipId)
            return Result<CollabMessageView>.Fail(Errors.Forbidden("Only the message author can remove its attachments."));
        var now = clock.UtcNow;
        if (message.Status != CaseMessageStatuses.Published
            || conversation.Status != ConversationStatuses.Open
            || !CollaborationPolicy.CanEditMessage(true, true, message.Status, message.CreatedAtUtc, now))
            return Result<CollabMessageView>.Fail(Errors.Conflict(
                "Attachments can only be removed by the author within the edit window."));
        var attachment = await store.GetAttachmentAsync(actor.OrgId, attachmentId, ct);
        if (attachment is null || attachment.MessageId != message.MessageId
            || attachment.ConversationId != conversation.ConversationId)
            return Result<CollabMessageView>.Fail(Errors.NotFound("attachment", attachmentId.ToString()));
        await store.RemoveAttachmentAsync(attachment, ct);
        await audit.WriteAsync(actor.OrgId, "membership", actor.MembershipId.ToString(),
            "collab.attachment-removed", "collab-message", message.MessageId.ToString(), "success",
            detail: attachment.AssetId.ToString(), ct: ct);
        await uow.SaveChangesAsync(ct);
        await store.TouchConversationAsync(actor.OrgId, conversation.ConversationId, clock.UtcNow, ct);
        await PublishHintAsync(access, "collaboration", null, ct);
        var mapped = await MapMessagesAsync(access, [message], ct);
        return Result<CollabMessageView>.Ok(mapped[0]);
    }

    public async Task<Result<IReadOnlyList<CollabRevisionView>>> ListRevisionsAsync(
        MembershipContext ctx, Guid caseId, Guid conversationId, Guid messageId, CancellationToken ct = default)
    {
        var gate = await EnsureConversationAsync(ctx, caseId, conversationId, write: false, allowArchived: true, ct);
        if (gate.IsFailure) return Result<IReadOnlyList<CollabRevisionView>>.Fail(gate.Error!);
        var access = gate.Value;
        var message = await store.GetMessageAsync(access.Actor.OrgId, messageId, ct);
        if (message is null || message.ConversationId != access.Conversation.ConversationId
            || message.CaseId != access.Conversation.CaseId)
            return Result<IReadOnlyList<CollabRevisionView>>.Fail(Errors.NotFound("message", messageId.ToString()));
        var revisions = await store.ListRevisionsAsync(access.Actor.OrgId, messageId, ct);
        if (revisions.Count == 0) return Result<IReadOnlyList<CollabRevisionView>>.Ok([]);
        var editorIds = revisions.Select(r => r.EditorMembershipId).Distinct().ToList();
        var identities = await store.GetMembershipIdentitiesAsync(access.Actor.OrgId, editorIds, ct);
        var views = revisions.Select(r =>
        {
            identities.TryGetValue(r.EditorMembershipId, out var identity);
            var side = identity?.IsPortal == true ? ConversationSides.Clinic : ConversationSides.Lab;
            return new CollabRevisionView(
                r.RevisionId, r.RevisionNumber, r.PreviousBody, side,
                access.Actor.IsClinic ? null : identity?.DisplayName, r.EditedAtUtc);
        }).ToList();
        return Result<IReadOnlyList<CollabRevisionView>>.Ok(views);
    }

    public async Task<Result<DownloadedAsset>> DownloadAttachmentAsync(
        MembershipContext ctx, Guid caseId, Guid conversationId, Guid messageId, Guid attachmentId,
        CancellationToken ct = default)
    {
        var gate = await EnsureConversationAsync(ctx, caseId, conversationId, write: false, allowArchived: true, ct);
        if (gate.IsFailure) return Result<DownloadedAsset>.Fail(gate.Error!);
        var access = gate.Value;
        var actor = access.Actor;
        var message = await store.GetMessageAsync(actor.OrgId, messageId, ct);
        if (message is null || message.ConversationId != access.Conversation.ConversationId
            || message.CaseId != access.Conversation.CaseId
            || message.VisibilityScope != access.Conversation.VisibilityScope)
            return Result<DownloadedAsset>.Fail(Errors.NotFound("attachment", attachmentId.ToString()));
        if (message.Status == CaseMessageStatuses.Withdrawn)
            return Result<DownloadedAsset>.Fail(Errors.NotFound("attachment", attachmentId.ToString()));
        var attachment = await store.GetAttachmentAsync(actor.OrgId, attachmentId, ct);
        if (attachment is null || attachment.MessageId != message.MessageId
            || attachment.ConversationId != access.Conversation.ConversationId)
            return Result<DownloadedAsset>.Fail(Errors.NotFound("attachment", attachmentId.ToString()));
        var asset = await assets.GetAsync(attachment.AssetId, ct);
        if (asset is null || asset.OrgId != actor.OrgId || asset.IsDeleted)
            return Result<DownloadedAsset>.Fail(Errors.NotFound("attachment", attachmentId.ToString()));
        var link = await assetLinks.GetLinkAsync(actor.OrgId, access.Case.CaseId, asset.AssetId, ct);
        if (link is null)
            return Result<DownloadedAsset>.Fail(Errors.NotFound("attachment", attachmentId.ToString()));
        if (actor.IsClinic)
            return await digitalAssets.DownloadPortalAsync(ctx, access.Case.CaseId, asset.AssetId, ct);
        if (!ctx.Has("assets.download"))
            return Result<DownloadedAsset>.Fail(Errors.Forbidden());
        return await digitalAssets.DownloadAsync(ctx, asset.AssetId, ct);
    }

    private async Task<List<CollabMessageView>> MapMessagesAsync(
        ConversationAccess access, IReadOnlyList<CaseMessage> messages, CancellationToken ct)
    {
        if (messages.Count == 0) return [];
        var actor = access.Actor;
        var conversation = access.Conversation;
        var kase = access.Case;
        var canWrite = CanWrite(access);
        var now = clock.UtcNow;
        var ids = messages.Select(m => m.MessageId).ToList();

        var attachments = await store.ListAttachmentsAsync(actor.OrgId, ids, ct);
        var attachmentsByMessage = attachments.GroupBy(a => a.MessageId)
            .ToDictionary(g => g.Key, g => g.ToList());
        var mentions = await store.ListMentionsAsync(actor.OrgId, ids, ct);
        var mentionsByMessage = mentions.GroupBy(m => m.MessageId)
            .ToDictionary(g => g.Key, g => g.ToList());
        var parentIds = messages.Where(m => m.ParentMessageId.HasValue)
            .Select(m => m.ParentMessageId!.Value).Distinct().ToList();
        var parents = (await store.GetMessagesAsync(actor.OrgId, parentIds, ct))
            .ToDictionary(m => m.MessageId);

        Dictionary<Guid, CollabMemberIdentity> identities = new();
        if (!actor.IsClinic)
        {
            var identityIds = messages.Select(m => m.AuthorMembershipId)
                .Concat(mentions.Select(m => m.MentionedMembershipId))
                .Concat(parents.Values.Select(p => p.AuthorMembershipId))
                .Distinct().ToList();
            identities = await store.GetMembershipIdentitiesAsync(actor.OrgId, identityIds, ct);
        }

        Dictionary<Guid, DigitalAsset> assetsById = new();
        Dictionary<Guid, CaseAssetLink> linksById = new();
        if (attachments.Count > 0)
        {
            var assetRows = await assetLinks.ListAssetsForCaseAsync(actor.OrgId, kase.CaseId, ct);
            assetsById = assetRows.GroupBy(a => a.AssetId).ToDictionary(g => g.Key, g => g.First());
            var linkRows = await assetLinks.ListLinksAsync(actor.OrgId, kase.CaseId, ct);
            linksById = linkRows.GroupBy(l => l.AssetId).ToDictionary(g => g.Key, g => g.First());
        }

        var views = new List<CollabMessageView>(messages.Count);
        foreach (var message in messages)
        {
            var isMine = message.AuthorMembershipId == actor.MembershipId;
            var withdrawn = message.Status == CaseMessageStatuses.Withdrawn;
            var messageAttachments = attachmentsByMessage.GetValueOrDefault(message.MessageId) ?? [];
            var attachmentViews = messageAttachments.Select(a =>
            {
                var hasAsset = assetsById.TryGetValue(a.AssetId, out var asset);
                var hasLink = linksById.TryGetValue(a.AssetId, out var link);
                var available = !withdrawn && hasAsset && asset is { IsDeleted: false }
                    && hasLink && link is not null && (!actor.IsClinic || link.PortalVisible);
                return new CollabAttachmentView(
                    a.AttachmentId, a.AssetId, a.FileName, a.ContentType, a.SizeBytes, a.AssetVersion,
                    available, available ? null : (withdrawn ? "withdrawn" : "unavailable"),
                    isMine && !withdrawn && canWrite && conversation.Status == ConversationStatuses.Open
                    && CollaborationPolicy.CanEditMessage(true, true, message.Status, message.CreatedAtUtc, now));
            }).ToList();

            var messageMentions = mentionsByMessage.GetValueOrDefault(message.MessageId) ?? [];
            var mentionViews = messageMentions.Select(m =>
            {
                var isMe = m.MentionedMembershipId == actor.MembershipId;
                var canReference = !actor.IsClinic || m.MentionedSide == ConversationSides.Clinic;
                identities.TryGetValue(m.MentionedMembershipId, out var identity);
                return new CollabMentionView(
                    canReference ? m.MentionedMembershipId : Guid.Empty,
                    m.MentionedSide,
                    actor.IsClinic ? null : identity?.DisplayName,
                    isMe,
                    canReference);
            }).ToList();

            CaseMessage? parent = null;
            if (message.ParentMessageId.HasValue)
                parents.TryGetValue(message.ParentMessageId.Value, out parent);
            if (parent is not null && (parent.ConversationId != conversation.ConversationId
                                       || parent.CaseId != conversation.CaseId))
                parent = null;

            identities.TryGetValue(message.AuthorMembershipId, out var authorIdentity);
            var canEdit = isMine && canWrite && CollaborationPolicy.CanEditMessage(
                isMine, conversation.Status == ConversationStatuses.Open, message.Status,
                message.CreatedAtUtc, now);
            var canWithdraw = isMine && canWrite && CollaborationPolicy.CanWithdrawMessage(
                isMine, conversation.Status == ConversationStatuses.Open, message.Status);

            views.Add(new CollabMessageView(
                message.MessageId,
                message.ConversationId,
                message.Sequence,
                withdrawn ? string.Empty : message.Body,
                message.ContentType,
                message.VisibilityScope,
                message.Status,
                message.ParentMessageId,
                parent?.AuthorSide,
                parent is null ? null : CollaborationPolicy.SafePreview(parent.Body, parent.Status),
                message.AuthorSide,
                actor.IsClinic ? null : authorIdentity?.DisplayName,
                isMine,
                message.CreatedAtUtc,
                message.EditedAtUtc,
                message.EditedAtUtc.HasValue,
                canEdit,
                canWithdraw,
                attachmentViews,
                mentionViews,
                messageMentions.Any(m => m.MentionedMembershipId == actor.MembershipId)));
        }
        return views;
    }

    // ------------------------------------------------------------------
    // Mentions / search
    // ------------------------------------------------------------------

    public async Task<Result<IReadOnlyList<CollabMentionCandidate>>> ListMentionCandidatesAsync(
        MembershipContext ctx, Guid caseId, Guid conversationId, string? query, CancellationToken ct = default)
    {
        var gate = await EnsureConversationAsync(ctx, caseId, conversationId, write: false, allowArchived: true, ct);
        if (gate.IsFailure) return Result<IReadOnlyList<CollabMentionCandidate>>.Fail(gate.Error!);
        var access = gate.Value;
        var actor = access.Actor;
        var q = (query ?? string.Empty).Trim();
        if (q.Length > 100)
            return Result<IReadOnlyList<CollabMentionCandidate>>.Fail(Errors.Validation("Search text must be 100 characters or fewer."));

        var audience = await ResolveEligibleAudienceAsync(actor, access.Conversation, access.Case, ct);
        IEnumerable<CollabMemberIdentity> eligible = audience.Values;
        if (access.Conversation.VisibilityScope == ConversationVisibilities.Internal)
        {
            var participants = await store.ListParticipantsAsync(
                actor.OrgId, access.Conversation.ConversationId, ct);
            var active = participants.Select(p => p.MembershipId).ToHashSet();
            eligible = eligible.Where(i => active.Contains(i.MembershipId));
        }
        else if (actor.IsClinic)
        {
            // Staff identities stay redacted from clinic mention suggestions;
            // clinic messages still notify the lab side through the existing
            // audience integration. Only authorized clinic colleagues appear.
            eligible = eligible.Where(i => i.IsPortal && i.ClinicId == access.Case.ClinicId);
        }
        var candidates = eligible
            .Where(i => i.MembershipId != actor.MembershipId && i.Status == MembershipStatus.Active)
            .Where(i => q.Length == 0 || i.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase))
            .OrderBy(i => i.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Take(20)
            .Select(i => new CollabMentionCandidate(
                i.MembershipId,
                i.IsPortal ? ConversationSides.Clinic : ConversationSides.Lab,
                i.DisplayName,
                null))
            .ToList();
        return Result<IReadOnlyList<CollabMentionCandidate>>.Ok(candidates);
    }

    public async Task<Result<CollabSearchPage>> SearchMessagesAsync(
        MembershipContext ctx, Guid caseId, string? search, string? category,
        DateTimeOffset? fromUtc, DateTimeOffset? toUtc, bool? hasAttachment,
        int page, int pageSize, CancellationToken ct = default)
    {
        var gate = await EnsureCaseAsync(ctx, caseId, write: false, ct);
        if (gate.IsFailure) return Result<CollabSearchPage>.Fail(gate.Error!);
        var (kase, actor) = gate.Value;
        var allowed = new List<string>();
        if (actor.IsClinic) allowed.Add(ConversationVisibilities.ClinicVisible);
        else
        {
            if (actor.CanInternal) allowed.Add(ConversationVisibilities.Internal);
            if (actor.CanClinicVisible) allowed.Add(ConversationVisibilities.ClinicVisible);
        }
        if (allowed.Count == 0)
            return Result<CollabSearchPage>.Fail(Errors.Forbidden());
        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (term is { Length: > 200 })
            return Result<CollabSearchPage>.Fail(Errors.Validation("Search text must be 200 characters or fewer."));
        if (!string.IsNullOrWhiteSpace(category) && !ConversationCategories.IsKnown(category))
            return Result<CollabSearchPage>.Fail(Errors.Validation("Unknown conversation category."));
        if (fromUtc.HasValue && toUtc.HasValue && fromUtc.Value > toUtc.Value)
            return Result<CollabSearchPage>.Fail(Errors.Validation("The start date must be before the end date."));
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize <= 0 ? 25 : pageSize, 1, 50);

        var result = await store.SearchMessagesAsync(new CollabMessageSearchQuery(
            actor.OrgId, kase.CaseId, allowed, !actor.IsClinic, actor.CanInternal,
            actor.MembershipId, term, string.IsNullOrWhiteSpace(category) ? null : category.Trim(),
            fromUtc, toUtc, hasAttachment, page, pageSize), ct);
        if (result.Items.Count == 0)
            return Result<CollabSearchPage>.Ok(new CollabSearchPage([], result.Total, page, pageSize));

        var ids = result.Items.Select(m => m.MessageId).ToList();
        var conversationIds = result.Items.Select(m => m.ConversationId).Distinct().ToList();
        var conversations = new Dictionary<Guid, CaseConversation>();
        foreach (var conversationId in conversationIds)
        {
            var c = await store.GetConversationAsync(actor.OrgId, conversationId, ct);
            if (c is not null && c.CaseId == kase.CaseId && c.OrgId == actor.OrgId) conversations[conversationId] = c;
        }
        var attachments = await store.ListAttachmentsAsync(actor.OrgId, ids, ct);
        var hasAttachmentByMessage = attachments.GroupBy(a => a.MessageId).Select(g => g.Key).ToHashSet();
        var items = new List<CollabSearchItem>();
        foreach (var message in result.Items)
        {
            if (!conversations.TryGetValue(message.ConversationId, out var conversation)) continue;
            if (actor.IsClinic && conversation.VisibilityScope != ConversationVisibilities.ClinicVisible) continue;
            items.Add(new CollabSearchItem(
                message.MessageId, message.ConversationId, conversation.Title,
                conversation.VisibilityScope, conversation.Category, message.Sequence,
                message.AuthorSide, message.AuthorMembershipId == actor.MembershipId,
                CollaborationPolicy.SafePreview(message.Body, message.Status, 160) ?? string.Empty,
                message.Status == CaseMessageStatuses.Withdrawn,
                hasAttachmentByMessage.Contains(message.MessageId),
                message.CreatedAtUtc));
        }
        return Result<CollabSearchPage>.Ok(new CollabSearchPage(items, result.Total, page, pageSize));
    }

    // ------------------------------------------------------------------
    // Streaming access recheck
    // ------------------------------------------------------------------

    public async Task<bool> CanStreamCaseAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        var gate = await EnsureCaseAsync(ctx, caseId, write: false, ct);
        return gate.IsSuccess && gate.Value.Actor.CanAccessCollaboration;
    }

    public async Task<bool> CanReadNotificationAsync(
        MembershipContext ctx, Guid conversationId, CancellationToken ct = default)
    {
        var gate = await EnsureConversationAsync(ctx, null, conversationId, write: false, allowArchived: true, ct);
        return gate.IsSuccess;
    }
}
