// G31 (fazes 301-310): time-off requests (leave/sick) with human approval.
// Draft → Submitted → Approved/Rejected; Cancel from Draft/Submitted.
// Requesters act on their own rows; reviewers need users.manage and can never
// approve their own request (SoD). Overlapping Submitted/Approved ranges for
// the same member are rejected (integrity, not policy). No balances accrue —
// no accrual policy exists, so none is invented. Every transition is audited.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Identity;

public sealed record LeaveRequestDetails(
    Guid RequestId, Guid MembershipId, string MemberName, string Kind,
    DateOnly FromDate, DateOnly ToDate, int Days, string? Reason, string Status,
    Guid? ReviewedByMembershipId, string? ReviewNote, bool CanReview,
    DateTimeOffset CreatedAtUtc);

public sealed class LeaveService(
    IMembershipStore memberships,
    ILeaveRequestStore leaves,
    IUserAccounts users,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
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

    public async Task<Result<LeaveRequestDetails>> CreateAsync(
        MembershipContext ctx, string kind, DateOnly from, DateOnly to, string? reason,
        CancellationToken ct = default)
    {
        var member = await memberships.GetAsync(ctx.MembershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId || member.Status != MembershipStatus.Active)
            return Result<LeaveRequestDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<LeaveRequestDetails>.Fail(writable.Error);
        if (!Enum.TryParse<LeaveKind>(kind, out var parsed))
            return Result<LeaveRequestDetails>.Fail(Errors.Validation("Unknown leave kind."));
        if (to < from)
            return Result<LeaveRequestDetails>.Fail(Errors.Validation("The end date cannot precede the start date."));
        reason = BlankToNull(reason);
        if (reason is { Length: > 500 })
            return Result<LeaveRequestDetails>.Fail(Errors.Validation("Reason is too long (max 500)."));

        var mine = await leaves.ListByMemberAsync(ctx.OrgId, ctx.MembershipId, ct);
        if (mine.Any(r => r.Status is LeaveRequestStatus.Submitted or LeaveRequestStatus.Approved
                          && r.FromDate <= to && from <= r.ToDate))
            return Result<LeaveRequestDetails>.Fail(Errors.Conflict(
                "This range overlaps an already submitted or approved request."));

        var request = new LeaveRequest
        {
            RequestId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            MembershipId = ctx.MembershipId,
            Kind = parsed,
            FromDate = from,
            ToDate = to,
            Reason = reason,
            Status = LeaveRequestStatus.Draft,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow,
        };
        await leaves.AddAsync(request, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "leave.created",
            "leave-request", request.RequestId.ToString(), "success", ct: ct);
        return Result<LeaveRequestDetails>.Ok(await ToDetailsAsync(ctx, request, ct));
    }

    public async Task<Result<IReadOnlyList<LeaveRequestDetails>>> ListAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var rows = ctx.Has("users.manage")
            ? await leaves.ListByOrgAsync(ctx.OrgId, ct)
            : await leaves.ListByMemberAsync(ctx.OrgId, ctx.MembershipId, ct);
        var details = new List<LeaveRequestDetails>();
        foreach (var r in rows.OrderByDescending(r => r.CreatedAtUtc))
        {
            ct.ThrowIfCancellationRequested();
            details.Add(await ToDetailsAsync(ctx, r, ct));
        }
        return Result<IReadOnlyList<LeaveRequestDetails>>.Ok(details);
    }

    public async Task<Result<LeaveRequestDetails>> SubmitAsync(
        MembershipContext ctx, Guid requestId, CancellationToken ct = default)
    {
        var request = await OwnOrManagedAsync(ctx, requestId, ct);
        if (request.IsFailure) return Result<LeaveRequestDetails>.Fail(request.Error);
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<LeaveRequestDetails>.Fail(writable.Error);
        var row = request.Value!;
        if (row.Status != LeaveRequestStatus.Draft)
            return Result<LeaveRequestDetails>.Fail(Errors.Conflict("Only draft requests can be submitted."));
        row.Status = LeaveRequestStatus.Submitted;
        row.UpdatedAtUtc = clock.UtcNow;
        await leaves.UpdateAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "leave.submitted",
            "leave-request", row.RequestId.ToString(), "success", ct: ct);
        return Result<LeaveRequestDetails>.Ok(await ToDetailsAsync(ctx, row, ct));
    }

    public async Task<Result<LeaveRequestDetails>> ApproveAsync(
        MembershipContext ctx, Guid requestId, string? note, CancellationToken ct = default)
    {
        var review = await ReviewableAsync(ctx, requestId, ct);
        if (review.IsFailure) return Result<LeaveRequestDetails>.Fail(review.Error);
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<LeaveRequestDetails>.Fail(writable.Error);
        var row = review.Value!;
        row.Status = LeaveRequestStatus.Approved;
        row.ReviewedByMembershipId = ctx.MembershipId;
        row.ReviewNote = BlankToNull(note);
        row.UpdatedAtUtc = clock.UtcNow;
        await leaves.UpdateAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "leave.approved",
            "leave-request", row.RequestId.ToString(), "success", ct: ct);
        return Result<LeaveRequestDetails>.Ok(await ToDetailsAsync(ctx, row, ct));
    }

    public async Task<Result<LeaveRequestDetails>> RejectAsync(
        MembershipContext ctx, Guid requestId, string note, CancellationToken ct = default)
    {
        var review = await ReviewableAsync(ctx, requestId, ct);
        if (review.IsFailure) return Result<LeaveRequestDetails>.Fail(review.Error);
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<LeaveRequestDetails>.Fail(writable.Error);
        if (string.IsNullOrWhiteSpace(note))
            return Result<LeaveRequestDetails>.Fail(Errors.Validation("A rejection reason is required."));
        var row = review.Value!;
        row.Status = LeaveRequestStatus.Rejected;
        row.ReviewedByMembershipId = ctx.MembershipId;
        row.ReviewNote = note.Trim();
        row.UpdatedAtUtc = clock.UtcNow;
        await leaves.UpdateAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "leave.rejected",
            "leave-request", row.RequestId.ToString(), "success", ct: ct);
        return Result<LeaveRequestDetails>.Ok(await ToDetailsAsync(ctx, row, ct));
    }

    public async Task<Result<LeaveRequestDetails>> CancelAsync(
        MembershipContext ctx, Guid requestId, CancellationToken ct = default)
    {
        var request = await OwnOrManagedAsync(ctx, requestId, ct);
        if (request.IsFailure) return Result<LeaveRequestDetails>.Fail(request.Error);
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<LeaveRequestDetails>.Fail(writable.Error);
        var row = request.Value!;
        if (row.Status is not (LeaveRequestStatus.Draft or LeaveRequestStatus.Submitted))
            return Result<LeaveRequestDetails>.Fail(Errors.Conflict("Only draft or submitted requests can be cancelled."));
        row.Status = LeaveRequestStatus.Cancelled;
        row.UpdatedAtUtc = clock.UtcNow;
        await leaves.UpdateAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "leave.cancelled",
            "leave-request", row.RequestId.ToString(), "success", ct: ct);
        return Result<LeaveRequestDetails>.Ok(await ToDetailsAsync(ctx, row, ct));
    }

    private async Task<Result<LeaveRequest>> OwnOrManagedAsync(
        MembershipContext ctx, Guid requestId, CancellationToken ct)
    {
        var row = await leaves.GetAsync(requestId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<LeaveRequest>.Fail(Errors.NotFound("leave-request", requestId.ToString()));
        if (row.MembershipId != ctx.MembershipId && !ctx.Has("users.manage"))
            return Result<LeaveRequest>.Fail(Errors.Forbidden());
        return Result<LeaveRequest>.Ok(row);
    }

    private async Task<Result<LeaveRequest>> ReviewableAsync(
        MembershipContext ctx, Guid requestId, CancellationToken ct)
    {
        var row = await leaves.GetAsync(requestId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<LeaveRequest>.Fail(Errors.NotFound("leave-request", requestId.ToString()));
        if (!ctx.Has("users.manage"))
            return Result<LeaveRequest>.Fail(Errors.Forbidden());
        if (row.MembershipId == ctx.MembershipId)
            return Result<LeaveRequest>.Fail(Errors.Conflict("Reviewers cannot decide their own request."));
        if (row.Status != LeaveRequestStatus.Submitted)
            return Result<LeaveRequest>.Fail(Errors.Conflict("Only submitted requests can be reviewed."));
        return Result<LeaveRequest>.Ok(row);
    }

    private async Task<LeaveRequestDetails> ToDetailsAsync(
        MembershipContext ctx, LeaveRequest row, CancellationToken ct)
    {
        string name = "?";
        var member = await memberships.GetAsync(row.MembershipId, ct);
        if (member is not null && member.OrgId == ctx.OrgId)
            name = (await users.FindByIdAsync(member.UserId, ct))?.UserName ?? "?";
        return new LeaveRequestDetails(
            row.RequestId, row.MembershipId, name, row.Kind.ToString(),
            row.FromDate, row.ToDate, row.ToDate.DayNumber - row.FromDate.DayNumber + 1,
            row.Reason, row.Status.ToString(), row.ReviewedByMembershipId, row.ReviewNote,
            ctx.Has("users.manage") && row.Status == LeaveRequestStatus.Submitted
                && row.MembershipId != ctx.MembershipId,
            row.CreatedAtUtc);
    }

    private static string? BlankToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
