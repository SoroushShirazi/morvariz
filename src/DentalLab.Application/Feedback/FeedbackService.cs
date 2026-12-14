// G40 (fazes 391-400): satisfaction feedback on cases, optionally tied to a
// shipment. Submit needs cases.update (collaborators); reads need cases.read.
// Cross-org/unknown ids are blind 404s. Scores are recorded as given — no
// averages presented as ratings of record; recovery stays human (G05 flags).

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Feedback.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Dispatch;
using DentalLab.Domain.Feedback;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Feedback;

public sealed class FeedbackService(
    ICaseFeedbackStore feedback,
    ICaseStore cases,
    IShipmentStore shipments,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    ICustomerAccountStore accounts,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<FeedbackDetails>> SubmitAsync(
        MembershipContext ctx, Guid caseId, Guid? shipmentId, int score, string? comment,
        CancellationToken ct = default)
    {
        if (!ctx.Has("cases.update")) return Result<FeedbackDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<FeedbackDetails>.Fail(writable.Error);
        if (score is < 1 or > 5)
            return Result<FeedbackDetails>.Fail(Errors.Validation("Score must be between 1 and 5."));
        if (comment is not null && comment.Trim().Length > 1000)
            return Result<FeedbackDetails>.Fail(Errors.Validation("Comment is at most 1000 characters."));
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<FeedbackDetails>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (shipmentId.HasValue)
        {
            var shipment = await shipments.GetAsync(shipmentId.Value, ct);
            if (shipment is null || shipment.OrgId != ctx.OrgId || shipment.CaseId != caseId)
                return Result<FeedbackDetails>.Fail(Errors.Validation(
                    "Shipment must belong to this case."));
        }
        var entry = new CaseFeedback
        {
            OrgId = ctx.OrgId, CaseId = caseId, ShipmentId = shipmentId,
            Score = score, Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(),
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await feedback.AddAsync(entry, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "feedback.submitted",
            "case-feedback", entry.FeedbackId.ToString(), "success",
            detail: $"score {score} on {kase.CaseNumber}", ct: ct);
        return Result<FeedbackDetails>.Ok(await ToDetailsAsync(ctx.OrgId, entry, ct));
    }

    public async Task<Result<IReadOnlyList<FeedbackDetails>>> ListByCaseAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<IReadOnlyList<FeedbackDetails>>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<FeedbackDetails>>.Fail(Errors.NotFound("case", caseId.ToString()));
        var rows = await feedback.ListByCaseAsync(ctx.OrgId, caseId, ct);
        var details = new List<FeedbackDetails>();
        foreach (var r in rows)
            details.Add(await ToDetailsAsync(ctx.OrgId, r, ct));
        return Result<IReadOnlyList<FeedbackDetails>>.Ok(details);
    }

    public async Task<List<(CaseFeedback Entry, string CaseNumber)>> RecentLowAsync(
        Guid orgId, int maxScore, int cap, CancellationToken ct)
    {
        var rows = await feedback.ListRecentLowAsync(orgId, maxScore, cap, ct);
        var result = new List<(CaseFeedback, string)>();
        foreach (var r in rows)
        {
            var kase = await cases.GetAsync(r.CaseId, ct);
            if (kase is null || kase.OrgId != orgId) continue;
            result.Add((r, kase.CaseNumber));
        }
        return result;
    }

    private async Task<FeedbackDetails> ToDetailsAsync(Guid orgId, CaseFeedback entry, CancellationToken ct)
    {
        var kase = await cases.GetAsync(entry.CaseId, ct);
        return new FeedbackDetails(entry.FeedbackId, entry.CaseId, kase?.CaseNumber ?? "?",
            entry.ShipmentId, entry.Score, entry.Comment, entry.CreatedAtUtc);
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
    public async Task<Result<FeedbackDetails>> SubmitPortalAsync(MembershipContext ctx, Guid caseId, int score, string? comment, Guid? shipmentId, CancellationToken ct = default(CancellationToken))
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
            return Result<FeedbackDetails>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        }
        Membership membership = await memberships.GetAsync(ctx.MembershipId, ct);
        if (membership == null || membership.Status != MembershipStatus.Active || membership.OrgId != ctx.OrgId || membership.TokenVersion != ctx.TokenVersion)
        {
            return Result<FeedbackDetails>.Fail(Errors.AuthenticationFailed());
        }
        if (!CustomerAccountPolicy.AllowsPortalWrite((await accounts.GetByClinicAsync(ctx.OrgId, clinicId, ct))?.Status))
        {
            return Result<FeedbackDetails>.Fail(Errors.Forbidden("This customer account is read-only. New orders, messages and uploads are disabled."));
        }
        if ((score < 1 || score > 5) ? true : false)
        {
            return Result<FeedbackDetails>.Fail(Errors.Validation("Score must be between 1 and 5."));
        }
        if (comment != null && comment.Trim().Length > 1000)
        {
            return Result<FeedbackDetails>.Fail(Errors.Validation("Comment is at most 1000 characters."));
        }
        Case kase = await cases.GetAsync(caseId, ct);
        if (kase == null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
        {
            return Result<FeedbackDetails>.Fail(Errors.NotFound("case", caseId.ToString()));
        }
        if (kase.Status != CaseStatus.Completed)
        {
            return Result<FeedbackDetails>.Fail(Errors.Conflict("Feedback is accepted on completed cases only."));
        }
        if (shipmentId.HasValue)
        {
            Shipment shipment = await shipments.GetAsync(shipmentId.Value, ct);
            if (shipment == null || shipment.OrgId != ctx.OrgId || shipment.CaseId != caseId)
            {
                return Result<FeedbackDetails>.Fail(Errors.Validation("Shipment must belong to this case."));
            }
        }
        CaseFeedback entry = new CaseFeedback
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            ShipmentId = shipmentId,
            Score = score,
            Comment = (string.IsNullOrWhiteSpace(comment) ? null : comment.Trim()),
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await feedback.AddAsync(entry, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "feedback.submitted", "case-feedback", entry.FeedbackId.ToString(), "success", $"score {score} on {kase.CaseNumber}", null, null, ct);
        return Result<FeedbackDetails>.Ok(await ToDetailsAsync(ctx.OrgId, entry, ct));
    }

}
