// Feature 01 — Clinic Portal pending-approval worklist. Uses the same
// authoritative definition as the dashboard count: portal-visible laboratory
// assets whose exact version has no clinic decision yet.

using DentalLab.Application.Crm;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;

namespace DentalLab.Application.Portal;

public sealed class PortalApprovalService(
    ICaseAssetLinkStore assetLinks,
    IClinicStore clinics,
    ICustomerAccountStore customerAccounts)
{
    public async Task<Result<IReadOnlyList<PendingPortalApproval>>> ListPendingAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.read") || !ctx.PortalClinicId.HasValue)
            return Result<IReadOnlyList<PendingPortalApproval>>.Fail(
                Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        var clinicId = ctx.PortalClinicId.Value;
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<PendingPortalApproval>>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var status = (await customerAccounts.GetByClinicAsync(ctx.OrgId, clinicId, ct))?.Status;
        if (!CustomerAccountPolicy.AllowsPortalRead(status))
            return Result<IReadOnlyList<PendingPortalApproval>>.Fail(
                Errors.Forbidden("This customer account is closed. Contact the laboratory for assistance."));
        var rows = await assetLinks.ListPortalPendingApprovalsForClinicAsync(ctx.OrgId, clinicId, 50, ct);
        return Result<IReadOnlyList<PendingPortalApproval>>.Ok(rows);
    }
}
