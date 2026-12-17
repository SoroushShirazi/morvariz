// Batch89: portal commercial — clinic-scoped agreement references only.
// No prices, no internal notes, no other clinics. Dedicated projection.

using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Portal;

public sealed record PortalAgreement(string Reference, DateOnly? ValidFrom, DateOnly? ValidTo, bool IsActive);

public sealed class PortalCommercialService(
    IClinicStore clinics,
    ClinicAgreementService agreements)
{
    public async Task<Result<IReadOnlyList<PortalAgreement>>> GetMyAgreementsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.read") || !ctx.PortalClinicId.HasValue)
            return Result<IReadOnlyList<PortalAgreement>>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        var clinicId = ctx.PortalClinicId.Value;
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<PortalAgreement>>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var rows = await agreements.ListForPortalAsync(ctx, clinicId, ct);
        if (rows.IsFailure) return Result<IReadOnlyList<PortalAgreement>>.Fail(rows.Error!);
        return Result<IReadOnlyList<PortalAgreement>>.Ok(rows.Value!
            .Where(a => a.IsActive)
            .Select(a => new PortalAgreement(a.Reference, a.ValidFrom, a.ValidTo, a.IsActive))
            .ToList());
    }
}
