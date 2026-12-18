// Module 08: CAPA investigation collaboration reuses Module 02 Case
// Collaboration Center. Internal visibility is mandatory; conversation access,
// permissions and message validation remain owned by CollaborationService.

using System.Data;
using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Capa.Ports;
using DentalLab.Application.Collaboration;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Capa;
using DentalLab.Domain.Collaboration;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Capa;

public sealed class CapaCollaborationService(
    ICapaStore store,
    CollaborationService collaboration,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow)
{
    public async Task<Result<CapaCollaborationLinkView>> CreateInternalConversationAsync(
        MembershipContext ctx, Guid capaId, CapaCreateCollaborationRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaCollaborationLinkView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaCollaborationLinkView>.Fail(writable.Error);
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<CapaCollaborationLinkView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        if (ctx.BranchId.HasValue && capa.BranchId.HasValue && ctx.BranchId != capa.BranchId)
            return Result<CapaCollaborationLinkView>.Fail(Errors.Forbidden());
        if (!CapaStatuses.IsOpen(capa.Status))
            return Result<CapaCollaborationLinkView>.Fail(Errors.Conflict("Closed CAPAs cannot open new internal discussions."));
        if (!capa.CaseId.HasValue)
            return Result<CapaCollaborationLinkView>.Fail(Errors.Validation(
                "Link a case-backed source before opening an internal CAPA discussion."));
        var title = CapaSupport.Trim(input.Title);
        if (title.Length is < 3 or > 120)
            return Result<CapaCollaborationLinkView>.Fail(Errors.Validation("Discussion title is required (3-120 characters)."));
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        // Module 02 owns internal visibility, membership, permissions and audit.
        var created = await collaboration.CreateConversationAsync(ctx, capa.CaseId.Value,
            new CollabCreateConversationInput(title, ConversationCategories.Quality,
                ConversationVisibilities.Internal, input.ParticipantMembershipIds ?? []), ct);
        if (created.IsFailure) return Result<CapaCollaborationLinkView>.Fail(created.Error);
        var link = new CapaCollaborationLink
        {
            LinkId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = capaId, CaseId = capa.CaseId.Value,
            ConversationId = created.Value.ConversationId, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        await store.AddCollaborationLinkAsync(link, ct);
        await uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.collaboration.linked", "capa", capaId,
            $"conversation={link.ConversationId}", ct);
        return Result<CapaCollaborationLinkView>.Ok(new CapaCollaborationLinkView(
            link.LinkId, link.CapaId, link.CaseId, link.ConversationId, link.CreatedByMembershipId, link.CreatedAtUtc));
    }

    public async Task<Result<CollabConversationDetails>> GetConversationAsync(
        MembershipContext ctx, Guid capaId, Guid linkId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<CollabConversationDetails>.Fail(Errors.Forbidden());
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<CollabConversationDetails>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<CollabConversationDetails>.Fail(branchDenied);
        var link = (await store.ListCollaborationLinksAsync(ctx.OrgId, capaId, ct)).FirstOrDefault(l => l.LinkId == linkId);
        if (link is null) return Result<CollabConversationDetails>.Fail(Errors.NotFound("capa-collaboration-link", linkId.ToString()));
        return await collaboration.GetConversationAsync(ctx, link.CaseId, link.ConversationId, ct);
    }

    public async Task<Result<CollabMessageView>> SendMessageAsync(
        MembershipContext ctx, Guid capaId, Guid linkId, CapaCollaborationMessageRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<CollabMessageView>.Fail(Errors.Forbidden());
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<CollabMessageView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<CollabMessageView>.Fail(branchDenied);
        var link = (await store.ListCollaborationLinksAsync(ctx.OrgId, capaId, ct)).FirstOrDefault(l => l.LinkId == linkId);
        if (link is null) return Result<CollabMessageView>.Fail(Errors.NotFound("capa-collaboration-link", linkId.ToString()));
        // CollaborationService enforces messages.internal, participant membership and visibility.
        var sent = await collaboration.SendMessageAsync(ctx, link.CaseId, link.ConversationId,
            new CollabSendMessageInput(input.Body, input.ParentMessageId, input.ClientMessageId), ct);
        if (sent.IsSuccess)
            await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.collaboration.message-posted",
                "capa", capaId, $"conversation={link.ConversationId};message={sent.Value.MessageId}", ct);
        return sent;
    }
}
