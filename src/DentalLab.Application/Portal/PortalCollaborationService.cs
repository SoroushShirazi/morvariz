// Feature 39: read-only collaboration context, history and shared-file
// projections for the clinic portal. Composes existing services and stores;
// owns no state, mutates nothing. Every row is re-authorized at read time.
// Pending work is derived client-side from these same authorized lists.

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Reviews;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Portal;

public sealed record PortalCollabFileView(
    Guid AssetId, string FileName, string ContentType, long SizeBytes,
    DateTimeOffset CreatedAtUtc, string Origin);

public sealed record PortalCollabHistoryItem(
    string Id, string Kind, string TitleKey, DateTimeOffset OccurredAtUtc,
    bool IsMine, string Side, string? Detail, Guid? RelatedId);

public sealed class PortalCollaborationService(
    ICaseStore cases,
    ICaseHistoryStore history,
    ICaseAssetLinkStore assetLinks,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    IDentistPortalScopeStore portalScopes,
    ICustomerAccountStore accounts,
    ReviewService reviews)
{
    private async Task<Result<Case>> EnsurePortalCaseAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct)
    {
        if (!ctx.Has("portal.read") || ctx.PortalClinicId is not { } clinicId)
            return Result<Case>.Fail(Errors.Forbidden(
                "Portal access requires a clinic-scoped membership."));
        var membership = await memberships.GetAsync(ctx.MembershipId, ct);
        if (membership is null || membership.Status != MembershipStatus.Active
            || membership.OrgId != ctx.OrgId || membership.TokenVersion != ctx.TokenVersion)
            return Result<Case>.Fail(Errors.AuthenticationFailed());
        var scope = await portalScopes.GetByMembershipAsync(ctx.MembershipId, ct);
        if (scope is null || scope.OrgId != ctx.OrgId || scope.ClinicId != clinicId)
            return Result<Case>.Fail(Errors.Forbidden(
                "Portal access requires a clinic-scoped membership."));
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null || org.Status != OrgStatus.Active)
            return Result<Case>.Fail(Errors.Forbidden(
                "This organization is not available; contact the laboratory."));
        var account = await accounts.GetByClinicAsync(ctx.OrgId, clinicId, ct);
        if (!CustomerAccountPolicy.AllowsPortalRead(account?.Status))
            return Result<Case>.Fail(Errors.Forbidden(
                "This customer account is closed. Contact the laboratory for assistance."));
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
            return Result<Case>.Fail(Errors.NotFound("case", caseId.ToString()));
        return Result<Case>.Ok(kase);
    }

    private async Task<string> MapSideAsync(Guid membershipId, CancellationToken ct) =>
        await portalScopes.GetByMembershipAsync(membershipId, ct) is not null ? "Clinic" : "Laboratory";

    /// <summary>Authorized collaborators across my sessions: me first, then one
    /// entry per side+role. Never raw membership ids.</summary>
    public async Task<Result<IReadOnlyList<PortalReviewParticipantView>>> ListMyParticipantsAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        var access = await EnsurePortalCaseAsync(ctx, caseId, ct);
        if (access.IsFailure) return Result<IReadOnlyList<PortalReviewParticipantView>>.Fail(access.Error);
        var sessions = await reviews.ListMySessionsAsync(ctx, caseId, ct);
        if (sessions.IsFailure) return Result<IReadOnlyList<PortalReviewParticipantView>>.Ok([]);
        var mine = new List<PortalReviewParticipantView>();
        var others = new Dictionary<(bool IsMine, string Side, string Role, string Status), PortalReviewParticipantView>();
        foreach (var session in sessions.Value)
        {
            var details = await reviews.GetMySessionAsync(ctx, session.SessionId, ct);
            if (details.IsFailure) continue;
            foreach (var p in details.Value.Participants)
            {
                if (p.IsMine)
                {
                    if (!mine.Any()) mine.Add(p);
                    continue;
                }
                others.TryAdd((p.IsMine, p.Side, p.Role, p.Status), p);
            }
        }
        return Result<IReadOnlyList<PortalReviewParticipantView>>.Ok([.. mine, .. others.Values]);
    }

    private static readonly IReadOnlyDictionary<string, (string Kind, string TitleKey)> HistoryEventMap =
        new Dictionary<string, (string, string)>(StringComparer.Ordinal)
        {
            ["case.ticket-created"] = ("ticket.created", "trkEvtTicketCreated"),
            ["case.ticket-started"] = ("ticket.started", "trkEvtTicketStarted"),
            ["case.ticket-waiting"] = ("ticket.waiting", "trkEvtTicketWaiting"),
            ["case.ticket-resumed"] = ("ticket.resumed", "trkEvtTicketResumed"),
            ["case.ticket-resolved"] = ("ticket.resolved", "trkEvtTicketResolved"),
            ["case.ticket-closed"] = ("ticket.closed", "trkEvtTicketClosed"),
            ["case.ticket-cancelled"] = ("ticket.cancelled", "trkEvtTicketCancelled"),
            ["case.ticket-assigned"] = ("ticket.assigned", "trkEvtTicketAssigned"),
            ["case.design-approved"] = ("approval.decided", "trkEvtDesignApproved"),
            ["case.design-pinned"] = ("approval.pinned", "trkEvtDesignPinned"),
            ["case.design-unpinned"] = ("approval.unpinned", "trkEvtDesignUnpinned"),
            ["case.design-revision-created"] = ("revision.requested", "trkEvtDesignRevision"),
        };

    /// <summary>Feature 39 collaboration history: session activity plus
    /// ticket/design case events, merged newest-first, bounded take.</summary>
    public async Task<Result<IReadOnlyList<PortalCollabHistoryItem>>> GetMyHistoryAsync(
        MembershipContext ctx, Guid caseId, int take, CancellationToken ct = default)
    {
        var access = await EnsurePortalCaseAsync(ctx, caseId, ct);
        if (access.IsFailure) return Result<IReadOnlyList<PortalCollabHistoryItem>>.Fail(access.Error);
        take = Math.Clamp(take <= 0 ? 25 : take, 1, 100);
        var items = new List<PortalCollabHistoryItem>();

        var sessions = await reviews.ListMySessionsAsync(ctx, caseId, ct);
        if (sessions.IsSuccess)
        {
            foreach (var session in sessions.Value)
            {
                var details = await reviews.GetMySessionAsync(ctx, session.SessionId, ct);
                if (details.IsFailure) continue;
                foreach (var a in details.Value.Activity)
                {
                    items.Add(new PortalCollabHistoryItem(
                        $"review:{session.SessionId:N}:{a.ActivityId:N}", "review.activity",
                        $"trkRevAct{a.Action}", a.CreatedAtUtc, a.IsMine, a.Side,
                        null, session.SessionId));
                }
            }
        }

        var events = await history.ListEventsAsync(ctx.OrgId, caseId, ct);
        foreach (var e in events.Where(e => HistoryEventMap.ContainsKey(e.Action)))
        {
            var map = HistoryEventMap[e.Action];
            items.Add(new PortalCollabHistoryItem(
                $"event:{e.CaseEventId:N}", map.Kind, map.TitleKey, e.CreatedAtUtc,
                e.ActorMembershipId == ctx.MembershipId,
                e.ActorMembershipId == ctx.MembershipId
                    ? "Clinic" : await MapSideAsync(e.ActorMembershipId, ct),
                // Raw event details contain internal data (assignee membership
                // ids, design revision summaries). The portal history exposes
                // the clinic-safe kind/time/side only.
                Detail: null, RelatedId: null));
        }

        return Result<IReadOnlyList<PortalCollabHistoryItem>>.Ok(
            items.OrderByDescending(i => i.OccurredAtUtc).Take(take).ToList());
    }

    /// <summary>Feature 39 file exchange view: portal-visible case files plus
    /// the pinned asset of every session I participate in. Removing a
    /// discussion link never deletes the underlying asset.</summary>
    public async Task<Result<IReadOnlyList<PortalCollabFileView>>> ListMySharedFilesAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        var access = await EnsurePortalCaseAsync(ctx, caseId, ct);
        if (access.IsFailure) return Result<IReadOnlyList<PortalCollabFileView>>.Fail(access.Error);
        var rows = await assetLinks.ListPortalAssetsForCaseAsync(ctx.OrgId, caseId, ct);
        var files = rows.Select(a => new PortalCollabFileView(
            a.AssetId, a.FileName, a.ContentType, a.SizeBytes, a.CreatedAtUtc, "case-file")).ToList();

        var sessions = await reviews.ListMySessionsAsync(ctx, caseId, ct);
        if (sessions.IsSuccess)
        {
            foreach (var session in sessions.Value)
            {
                var details = await reviews.GetMySessionAsync(ctx, session.SessionId, ct);
                if (details.IsFailure) continue;
                var d = details.Value;
                if (!files.Any(f => f.AssetId == d.AssetId))
                    files.Add(new PortalCollabFileView(
                        d.AssetId, d.AssetFileName, "review-pin", 0, d.CreatedAtUtc, "review-session"));
            }
        }
        return Result<IReadOnlyList<PortalCollabFileView>>.Ok(
            files.OrderByDescending(f => f.CreatedAtUtc).ToList());
    }
}
