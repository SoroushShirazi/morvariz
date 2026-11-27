// Batch89: commercial view — agreements + price lists + overrides + statement.
// Read-only; prices come from pricing configuration, never invented; invoice
// snapshots are never rewritten by config changes.

using DentalLab.Application.Catalog;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Crm;

public sealed record CommercialView(
    IReadOnlyList<ClinicAgreementDetails> Agreements,
    IReadOnlyList<PriceListDetails> PriceLists,
    IReadOnlyList<ClinicOverrideDetails> Overrides,
    string Note);

public sealed class ClinicCommercialService(
    IClinicStore clinics,
    ClinicAgreementService agreements,
    PricingService pricing,
    FinanceService finance)
{
    public async Task<Result<CommercialView>> GetAsync(
        MembershipContext ctx, Guid clinicId, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read")) return Result<CommercialView>.Fail(Errors.Forbidden());
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<CommercialView>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var ag = await agreements.ListForClinicAsync(ctx, clinicId, ct);
        var listRes = ctx.Has("pricing.read")
            ? await pricing.ListListsAsync(ctx, ct)
            : Result<IReadOnlyList<PriceListDetails>>.Ok([]);
        var ovRes = ctx.Has("pricing.read")
            ? await pricing.ListClinicOverridesAsync(ctx, clinicId, ct)
            : Result<IReadOnlyList<ClinicOverrideDetails>>.Ok([]);
        return Result<CommercialView>.Ok(new CommercialView(
            ag.IsSuccess ? ag.Value! : [],
            listRes.IsSuccess ? listRes.Value! : [],
            ovRes.IsSuccess ? ovRes.Value! : [],
            "Agreements are references only. Prices resolve override → covering active list → base. Invoice snapshots never change."));
    }
}
