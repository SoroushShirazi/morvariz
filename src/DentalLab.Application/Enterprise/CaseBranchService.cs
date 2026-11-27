// Batch88: case branch routing. BranchId is the current processing branch;
// it changes ONLY through recorded transfers (reason required), never
// silently and never by side effects. Tenant ownership stays OrgId.
// Feature 43: transfers gain an acceptance lifecycle (Pending → Accepted /
// Declined) and branch-scoped members are restricted to their own branch.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Enterprise.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Enterprise;

public sealed record BranchTransferDetails(
    Guid TransferId, Guid CaseId, Guid? FromBranchId, string? FromBranchName,
    Guid? ToBranchId, string? ToBranchName, string Status, string Reason,
    Guid ActorMembershipId, Guid? DecidedByMembershipId, DateTimeOffset? DecidedAtUtc,
    string? DecisionReason, DateTimeOffset CreatedAtUtc);

public sealed class CaseBranchService(
    ICaseStore cases,
    ICaseHistoryStore history,
    ICaseBranchTransferStore transfers,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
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

    private async Task<Result<Branch?>> LoadBranchAsync(MembershipContext ctx, Guid? branchId, CancellationToken ct)
    {
        if (!branchId.HasValue) return Result<Branch?>.OkOrNull(null);
        var branch = (await orgs.ListBranchesAsync(ctx.OrgId, ct)).FirstOrDefault(b => b.BranchId == branchId.Value);
        if (branch is null)
            return Result<Branch?>.Fail(Errors.NotFound("branch", branchId.Value.ToString()));
        return Result<Branch?>.Ok(branch);
    }

    public async Task<Result<IReadOnlyList<BranchTransferDetails>>> ListTransfersAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<IReadOnlyList<BranchTransferDetails>>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<BranchTransferDetails>>.Fail(Errors.NotFound("case", caseId.ToString()));
        // Feature 43: branch-scoped members only see transfers of their own branch.
        if (BranchScope.IsScoped(ctx) && kase.BranchId != ctx.BranchId)
            return Result<IReadOnlyList<BranchTransferDetails>>.Fail(Errors.NotFound("case", caseId.ToString()));
        var rows = await transfers.ListForCaseAsync(ctx.OrgId, caseId, ct);
        return Result<IReadOnlyList<BranchTransferDetails>>.Ok(await ToDetailsAsync(ctx.OrgId, rows, ct));
    }

    /// <summary>Pending transfers waiting to be received: branch-scoped members
    /// see their branch's inbox; org-wide members see the whole org.</summary>
    public async Task<Result<IReadOnlyList<BranchTransferDetails>>> ListPendingAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<IReadOnlyList<BranchTransferDetails>>.Fail(Errors.Forbidden());
        var rows = new List<CaseBranchTransfer>();
        if (ctx.BranchId.HasValue)
        {
            rows.AddRange(await transfers.ListPendingForBranchAsync(ctx.OrgId, ctx.BranchId.Value, ct));
        }
        else
        {
            foreach (var branch in await orgs.ListBranchesAsync(ctx.OrgId, ct))
                rows.AddRange(await transfers.ListPendingForBranchAsync(ctx.OrgId, branch.BranchId, ct));
            rows = rows.DistinctBy(t => t.TransferId).ToList();
        }
        return Result<IReadOnlyList<BranchTransferDetails>>.Ok(await ToDetailsAsync(ctx.OrgId, rows, ct));
    }

    /// <summary>Direct assignment (org admin path): moves the case immediately
    /// and records the transfer as Accepted.</summary>
    public async Task<Result<BranchTransferDetails>> AssignBranchAsync(
        MembershipContext ctx, Guid caseId, Guid? branchId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.assign")) return Result<BranchTransferDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<BranchTransferDetails>.Fail(writable.Error);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<BranchTransferDetails>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (BranchScope.IsScoped(ctx) && kase.BranchId != ctx.BranchId)
            return Result<BranchTransferDetails>.Fail(Errors.NotFound("case", caseId.ToString()));
        var loaded = await LoadBranchAsync(ctx, branchId, ct);
        if (loaded.IsFailure) return Result<BranchTransferDetails>.Fail(loaded.Error);
        if (loaded.Value is not null && !loaded.Value.IsActive)
            return Result<BranchTransferDetails>.Fail(Errors.Validation("Cases cannot be assigned to an inactive branch."));
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000)
            return Result<BranchTransferDetails>.Fail(Errors.Validation("A reason is required (3-1000 characters)."));
        if (kase.BranchId == branchId)
            return Result<BranchTransferDetails>.Fail(Errors.Conflict("The case is already assigned to this branch scope."));
        var transfer = await MoveCaseAsync(ctx, kase, branchId, reason, BranchTransferStatuses.Accepted, ct);
        if (transfer.IsFailure) return Result<BranchTransferDetails>.Fail(transfer.Error);
        return Result<BranchTransferDetails>.Ok(transfer.Value);
    }

    /// <summary>Feature 43: inter-branch transfer request. The case is NOT moved
    /// until the receiving branch accepts.</summary>
    public async Task<Result<BranchTransferDetails>> RequestTransferAsync(
        MembershipContext ctx, Guid caseId, Guid toBranchId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.assign")) return Result<BranchTransferDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<BranchTransferDetails>.Fail(writable.Error);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<BranchTransferDetails>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (BranchScope.IsScoped(ctx) && kase.BranchId != ctx.BranchId)
            return Result<BranchTransferDetails>.Fail(Errors.NotFound("case", caseId.ToString()));
        var target = await LoadBranchAsync(ctx, toBranchId, ct);
        if (target.IsFailure) return Result<BranchTransferDetails>.Fail(target.Error);
        if (target.Value is null || !target.Value.IsActive)
            return Result<BranchTransferDetails>.Fail(Errors.Validation("Transfers target an active branch."));
        if (kase.BranchId == toBranchId)
            return Result<BranchTransferDetails>.Fail(Errors.Conflict("The case is already in this branch."));
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000)
            return Result<BranchTransferDetails>.Fail(Errors.Validation("A reason is required (3-1000 characters)."));

        var transfer = new CaseBranchTransfer
        {
            TransferId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            FromBranchId = kase.BranchId,
            ToBranchId = toBranchId,
            Status = BranchTransferStatuses.Pending,
            Reason = reason,
            ActorMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await transfers.AddAsync(transfer, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = caseId, Action = "case.branch-transfer-requested",
            ActorMembershipId = ctx.MembershipId, Detail = reason, CreatedAtUtc = clock.UtcNow
        }, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "case.branch-transfer-requested",
            "case", caseId.ToString(), "success", detail: reason, ct: ct);
        return Result<BranchTransferDetails>.Ok((await ToDetailsAsync(ctx.OrgId, [transfer], ct)).Single());
    }

    /// <summary>Feature 43: the receiving branch (or an org-wide member) accepts
    /// a pending transfer — only then does the case move.</summary>
    public async Task<Result<BranchTransferDetails>> AcceptTransferAsync(
        MembershipContext ctx, Guid transferId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.assign")) return Result<BranchTransferDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<BranchTransferDetails>.Fail(writable.Error);
        var transfer = await transfers.GetAsync(transferId, ct);
        if (transfer is null || transfer.OrgId != ctx.OrgId)
            return Result<BranchTransferDetails>.Fail(Errors.NotFound("branch-transfer", transferId.ToString()));
        if (transfer.Status != BranchTransferStatuses.Pending)
            return Result<BranchTransferDetails>.Fail(Errors.Conflict(
                $"Only pending transfers can be accepted (current: {transfer.Status})."));
        // Branch-scoped members may only accept transfers INTO their own branch.
        if (BranchScope.IsScoped(ctx) && transfer.ToBranchId != ctx.BranchId)
            return Result<BranchTransferDetails>.Fail(Errors.NotFound("branch-transfer", transferId.ToString()));
        var kase = await cases.GetAsync(transfer.CaseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<BranchTransferDetails>.Fail(Errors.NotFound("case", transfer.CaseId.ToString()));
        var target = await LoadBranchAsync(ctx, transfer.ToBranchId, ct);
        if (target.IsFailure) return Result<BranchTransferDetails>.Fail(target.Error);
        if (target.Value is not null && !target.Value.IsActive)
            return Result<BranchTransferDetails>.Fail(Errors.Conflict("The target branch is no longer active."));

        transfer.Status = BranchTransferStatuses.Accepted;
        transfer.DecidedByMembershipId = ctx.MembershipId;
        transfer.DecidedAtUtc = clock.UtcNow;
        await transfers.UpdateAsync(transfer, ct);
        kase.BranchId = transfer.ToBranchId;
        await cases.UpdateAsync(kase, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = kase.CaseId, Action = "case.branch-transfer-accepted",
            ActorMembershipId = ctx.MembershipId, Detail = transfer.Reason, CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<BranchTransferDetails>.Fail(Errors.Conflict("Transfer changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "case.branch-transfer-accepted",
            "case", kase.CaseId.ToString(), "success", ct: ct);
        return Result<BranchTransferDetails>.Ok((await ToDetailsAsync(ctx.OrgId, [transfer], ct)).Single());
    }

    /// <summary>Feature 43: decline a pending transfer with a reason.</summary>
    public async Task<Result<BranchTransferDetails>> DeclineTransferAsync(
        MembershipContext ctx, Guid transferId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.assign")) return Result<BranchTransferDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<BranchTransferDetails>.Fail(writable.Error);
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000)
            return Result<BranchTransferDetails>.Fail(Errors.Validation("A decline reason is required (3-1000 characters)."));
        var transfer = await transfers.GetAsync(transferId, ct);
        if (transfer is null || transfer.OrgId != ctx.OrgId)
            return Result<BranchTransferDetails>.Fail(Errors.NotFound("branch-transfer", transferId.ToString()));
        if (transfer.Status != BranchTransferStatuses.Pending)
            return Result<BranchTransferDetails>.Fail(Errors.Conflict(
                $"Only pending transfers can be declined (current: {transfer.Status})."));
        if (BranchScope.IsScoped(ctx) && transfer.ToBranchId != ctx.BranchId)
            return Result<BranchTransferDetails>.Fail(Errors.NotFound("branch-transfer", transferId.ToString()));
        transfer.Status = BranchTransferStatuses.Declined;
        transfer.DecidedByMembershipId = ctx.MembershipId;
        transfer.DecidedAtUtc = clock.UtcNow;
        transfer.DecisionReason = reason;
        await transfers.UpdateAsync(transfer, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<BranchTransferDetails>.Fail(Errors.Conflict("Transfer changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "case.branch-transfer-declined",
            "case", transfer.CaseId.ToString(), "success", reason: reason, ct: ct);
        return Result<BranchTransferDetails>.Ok((await ToDetailsAsync(ctx.OrgId, [transfer], ct)).Single());
    }

    private async Task<Result<BranchTransferDetails>> MoveCaseAsync(
        MembershipContext ctx, Case kase, Guid? branchId, string reason, string status, CancellationToken ct)
    {
        var transfer = new CaseBranchTransfer
        {
            TransferId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = kase.CaseId,
            FromBranchId = kase.BranchId,
            ToBranchId = branchId,
            Status = status,
            Reason = reason,
            ActorMembershipId = ctx.MembershipId,
            DecidedByMembershipId = status == BranchTransferStatuses.Accepted ? ctx.MembershipId : null,
            DecidedAtUtc = status == BranchTransferStatuses.Accepted ? clock.UtcNow : null,
            CreatedAtUtc = clock.UtcNow
        };
        await transfers.AddAsync(transfer, ct);
        kase.BranchId = branchId;
        await cases.UpdateAsync(kase, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = kase.CaseId, Action = "case.branch-assigned",
            ActorMembershipId = ctx.MembershipId, Detail = reason, CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<BranchTransferDetails>.Fail(Errors.Conflict("Case changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "case.branch-assigned",
            "case", kase.CaseId.ToString(), "success", detail: reason, ct: ct);
        return Result<BranchTransferDetails>.Ok((await ToDetailsAsync(ctx.OrgId, [transfer], ct)).Single());
    }

    private async Task<List<BranchTransferDetails>> ToDetailsAsync(Guid orgId, IReadOnlyList<CaseBranchTransfer> rows, CancellationToken ct)
    {
        var branches = await orgs.ListBranchesAsync(orgId, ct);
        return rows.Select(t => new BranchTransferDetails(
            t.TransferId, t.CaseId, t.FromBranchId,
            t.FromBranchId.HasValue ? branches.FirstOrDefault(b => b.BranchId == t.FromBranchId.Value)?.Name : null,
            t.ToBranchId,
            t.ToBranchId.HasValue ? branches.FirstOrDefault(b => b.BranchId == t.ToBranchId.Value)?.Name : null,
            t.Status, t.Reason, t.ActorMembershipId, t.DecidedByMembershipId, t.DecidedAtUtc,
            t.DecisionReason, t.CreatedAtUtc)).ToList();
    }
}