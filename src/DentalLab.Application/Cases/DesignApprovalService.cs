// G09-S2 design approvals (REQ-DSN-01/03). A decision binds one exact asset
// version on one case; rows are immutable and old decisions stand when a new
// version arrives. Pinning is explicit and separate: approving never pins, and
// the pin (at most one per case) only moves or clears by explicit action.
// Approvals never change case workflow state (notes precedent).
// Reads need cases.read; decisions and pin moves need cases.update; every
// mutation is audited and recorded in case history. Cross-org ids are blind 404s.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Portal;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Files;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Cases;

public sealed record DesignApprovalDetails(
    Guid ApprovalId, Guid CaseId, Guid AssetId, int AssetVersion, string Decision,
    string Reason, Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed record CaseApprovals(
    IReadOnlyList<DesignApprovalDetails> Items, Guid? PinnedApprovalId);

public sealed class DesignApprovalService(
    ICaseStore cases,
    IAssetStore assets,
    ICaseAssetLinkStore caseAssets,
    IDesignApprovalStore approvals,
    ICaseHistoryStore history,
    IOrganizationStore orgs,
    ICustomerAccountStore accounts,
    IDentistPortalScopeStore portalScopes,
    IMembershipStore memberships,
    NotificationService notifications,
    ICaseTrackingRealtimePublisher tracking,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public sealed record PortalApprovalView(
        Guid ApprovalId, Guid CaseId, Guid AssetId, int AssetVersion, string FileName,
        string Decision, string Reason, bool IsMine, string Side, DateTimeOffset CreatedAtUtc);

    public sealed record PortalApprovalList(IReadOnlyList<PortalApprovalView> Items, Guid? PinnedApprovalId);

    public async Task<Result<DesignApprovalDetails>> ApproveAsync(
        MembershipContext ctx, Guid caseId, Guid assetId, string decision,
        string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.update")) return Result<DesignApprovalDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<DesignApprovalDetails>.Fail(writable.Error);

        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<DesignApprovalDetails>.Fail(Errors.NotFound("case", caseId.ToString()));

        // REQ-DSN-01: a decision must bind an exact version — vague approves are 422.
        if (assetId == Guid.Empty)
            return Result<DesignApprovalDetails>.Fail(Errors.Validation("An approval must bind a case file version."));
        if (decision is not (DesignDecisions.Approved or DesignDecisions.Rejected))
            return Result<DesignApprovalDetails>.Fail(Errors.Validation("Decision must be Approved or Rejected."));
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length < 3 || reason.Length > 1000)
            return Result<DesignApprovalDetails>.Fail(Errors.Validation("A decision reason of 3-1000 characters is required."));

        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<DesignApprovalDetails>.Fail(Errors.NotFound("asset", assetId.ToString()));
        if (!await caseAssets.ExistsAsync(ctx.OrgId, caseId, assetId, ct))
            return Result<DesignApprovalDetails>.Fail(Errors.Validation("An approval must bind a file linked to this case."));

        var approval = new DesignApproval
        {
            ApprovalId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            AssetId = assetId,
            AssetVersion = asset.Version,
            Decision = decision,
            Reason = reason,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await approvals.AddAsync(approval, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = "case.design-approved",
            ActorMembershipId = ctx.MembershipId,
            Reason = reason,
            Detail = $"{decision} v{asset.Version} {asset.FileName}",
            CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<DesignApprovalDetails>.Fail(Errors.Conflict("The approval could not be saved; retry the operation."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "design.approved",
            "case", caseId.ToString(), "success",
            detail: $"{decision} v{asset.Version} {asset.FileName}", reason: reason, ct: ct);
        return Result<DesignApprovalDetails>.Ok(ToDetails(approval));
    }

    public async Task<Result<CaseApprovals>> ListAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<CaseApprovals>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<CaseApprovals>.Fail(Errors.NotFound("case", caseId.ToString()));
        var rows = await approvals.ListByCaseAsync(ctx.OrgId, caseId, ct);
        var pin = await approvals.GetPinAsync(ctx.OrgId, caseId, ct);
        return Result<CaseApprovals>.Ok(new CaseApprovals(
            rows.Select(ToDetails).ToList(), pin?.ApprovalId));
    }

    public async Task<Result> PinAsync(
        MembershipContext ctx, Guid caseId, Guid approvalId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.update")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;

        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        var approval = await approvals.GetAsync(approvalId, ct);
        if (approval is null || approval.OrgId != ctx.OrgId || approval.CaseId != caseId)
            return Result.Fail(Errors.NotFound("approval", approvalId.ToString()));

        var existing = await approvals.GetPinAsync(ctx.OrgId, caseId, ct);
        if (existing is not null && existing.ApprovalId == approvalId)
            return Result.Ok(); // Deterministic no-op: already pinned, no duplicate event.

        await approvals.SetPinAsync(new CaseDesignPin
        {
            PinId = existing?.PinId ?? Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            ApprovalId = approvalId,
            PinnedByMembershipId = ctx.MembershipId,
            PinnedAtUtc = clock.UtcNow
        }, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = "case.design-pinned",
            ActorMembershipId = ctx.MembershipId,
            Detail = $"{approval.Decision} v{approval.AssetVersion}",
            CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result.Fail(Errors.Conflict("The pin changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "design.pinned",
            "case", caseId.ToString(), "success", detail: approvalId.ToString(), ct: ct);
        return Result.Ok();
    }

    public async Task<Result> UnpinAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.update")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;

        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        var existing = await approvals.GetPinAsync(ctx.OrgId, caseId, ct);
        if (existing is null)
            return Result.Ok(); // Deterministic no-op: nothing pinned.

        await approvals.ClearPinAsync(ctx.OrgId, caseId, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = "case.design-unpinned",
            ActorMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "design.unpinned",
            "case", caseId.ToString(), "success", ct: ct);
        return Result.Ok();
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

    private static DesignApprovalDetails ToDetails(DesignApproval a) => new(
        a.ApprovalId, a.CaseId, a.AssetId, a.AssetVersion, a.Decision,
        a.Reason, a.CreatedByMembershipId, a.CreatedAtUtc);

    private async Task<Result<(Case Case, bool CanWrite)>> EnsurePortalCaseAsync(MembershipContext ctx, Guid caseId, CancellationToken ct)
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
            return Result<(Case, bool)>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        }
        Membership membership = await memberships.GetAsync(ctx.MembershipId, ct);
        if (membership == null || membership.Status != MembershipStatus.Active || membership.OrgId != ctx.OrgId || membership.TokenVersion != ctx.TokenVersion)
        {
            return Result<(Case, bool)>.Fail(Errors.AuthenticationFailed());
        }
        DentistPortalScope scope = await portalScopes.GetByMembershipAsync(ctx.MembershipId, ct);
        if (scope == null || scope.OrgId != ctx.OrgId || scope.ClinicId != clinicId)
        {
            return Result<(Case, bool)>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        }
        Organization org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org == null || org.Status != OrgStatus.Active)
        {
            return Result<(Case, bool)>.Fail(Errors.Forbidden("This organization is not available; contact the laboratory."));
        }
        Case kase = await cases.GetAsync(caseId, ct);
        if (kase == null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
        {
            return Result<(Case, bool)>.Fail(Errors.NotFound("case", caseId.ToString()));
        }
        CustomerAccount account = await accounts.GetByClinicAsync(ctx.OrgId, clinicId, ct);
        if (!CustomerAccountPolicy.AllowsPortalRead(account?.Status))
        {
            return Result<(Case, bool)>.Fail(Errors.Forbidden("This customer account is closed. Contact the laboratory for assistance."));
        }
        return Result<(Case, bool)>.Ok((kase, CustomerAccountPolicy.AllowsPortalWrite(account?.Status)));
    }

    private async Task<string> MapSideAsync(Guid membershipId, CancellationToken ct)
    {
        return (await portalScopes.GetByMembershipAsync(membershipId, ct) != null) ? "Clinic" : "Laboratory";
    }

    private async Task<PortalApprovalView?> ToPortalApprovalViewAsync(MembershipContext ctx, DesignApproval approval, CancellationToken ct)
    {
        DigitalAsset asset = await assets.GetAsync(approval.AssetId, ct);
        if (asset == null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
        {
            return null;
        }
        CaseAssetLink link = await caseAssets.GetLinkAsync(ctx.OrgId, approval.CaseId, asset.AssetId, ct);
        bool mine = approval.CreatedByMembershipId == ctx.MembershipId;
        if ((link == null || !link.PortalVisible) && !mine)
        {
            return null;
        }
        Guid approvalId = approval.ApprovalId;
        Guid caseId = approval.CaseId;
        Guid assetId = asset.AssetId;
        int assetVersion = approval.AssetVersion;
        string fileName = asset.FileName;
        string decision = approval.Decision;
        string reason = approval.Reason;
        bool isMine = mine;
        return new PortalApprovalView(approvalId, caseId, assetId, assetVersion, fileName, decision, reason, isMine, await MapSideAsync(approval.CreatedByMembershipId, ct), approval.CreatedAtUtc);
    }

    public async Task<Result<PortalApprovalList>> ListMyApprovalsAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default(CancellationToken))
    {
        Result<(Case Case, bool CanWrite)> access = await EnsurePortalCaseAsync(ctx, caseId, ct);
        if (access.IsFailure)
        {
            return Result<PortalApprovalList>.Fail(access.Error);
        }
        List<DesignApproval> rows = await approvals.ListByCaseAsync(ctx.OrgId, caseId, ct);
        CaseDesignPin pin = await approvals.GetPinAsync(ctx.OrgId, caseId, ct);
        List<PortalApprovalView> items = new List<PortalApprovalView>();
        foreach (DesignApproval row in rows.OrderByDescending((DesignApproval r) => r.CreatedAtUtc))
        {
            PortalApprovalView view = await ToPortalApprovalViewAsync(ctx, row, ct);
            if ((object)view != null)
            {
                items.Add(view);
            }
        }
        return Result<PortalApprovalList>.Ok(new PortalApprovalList(items, pin?.ApprovalId));
    }

    public async Task<Result<PortalApprovalView>> DecideMyApprovalAsync(MembershipContext ctx, Guid caseId, Guid assetId, string decision, string reason, CancellationToken ct = default(CancellationToken))
    {
        if (!ctx.Has("portal.read") || !ctx.Has("portal.approve"))
            return Result<PortalApprovalView>.Fail(Errors.Forbidden("Portal approval requires read and approve access."));
        Result<(Case Case, bool CanWrite)> access = await EnsurePortalCaseAsync(ctx, caseId, ct);
        if (access.IsFailure)
        {
            return Result<PortalApprovalView>.Fail(access.Error);
        }
        if (!access.Value.CanWrite)
        {
            return Result<PortalApprovalView>.Fail(Errors.Forbidden("This customer account is read-only. New orders, messages and uploads are disabled."));
        }
        Result writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure)
        {
            return Result<PortalApprovalView>.Fail(writable.Error);
        }
        if ((!(decision == "Approved") && !(decision == "Rejected")) || 1 == 0)
        {
            return Result<PortalApprovalView>.Fail(Errors.Validation("Decision must be Approved or Rejected."));
        }
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length < 3 || reason.Length > 1000)
        {
            return Result<PortalApprovalView>.Fail(Errors.Validation("A decision reason of 3-1000 characters is required."));
        }
        DigitalAsset asset = await assets.GetAsync(assetId, ct);
        if (asset == null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
        {
            return Result<PortalApprovalView>.Fail(Errors.NotFound("asset", assetId.ToString()));
        }
        CaseAssetLink link = await caseAssets.GetLinkAsync(ctx.OrgId, caseId, asset.AssetId, ct);
        if (link == null)
        {
            return Result<PortalApprovalView>.Fail(Errors.Validation("An approval must bind a file linked to this case."));
        }
        if (!link.PortalVisible && asset.UploadedByMembershipId != ctx.MembershipId)
        {
            return Result<PortalApprovalView>.Fail(Errors.NotFound("asset", assetId.ToString()));
        }
        DesignApproval approval = new DesignApproval
        {
            ApprovalId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            AssetId = asset.AssetId,
            AssetVersion = asset.Version,
            Decision = decision,
            Reason = reason,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await approvals.AddAsync(approval, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = "case.design-approved",
            ActorMembershipId = ctx.MembershipId,
            Reason = reason,
            Detail = $"{decision} v{asset.Version} {asset.FileName}",
            CreatedAtUtc = clock.UtcNow
        }, ct);
        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return Result<PortalApprovalView>.Fail(Errors.Conflict("The approval could not be saved; retry the operation."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "design.approved", "case", caseId.ToString(), "success", $"{decision} v{asset.Version} {asset.FileName}", reason, null, ct);
        await uow.SaveChangesAsync(ct);
        tracking.Publish(ctx.OrgId, access.Value.Case.ClinicId, caseId, "approval", approval.ApprovalId);
        return Result<PortalApprovalView>.Ok(await ToPortalApprovalViewAsync(ctx, approval, ct));
    }
}
