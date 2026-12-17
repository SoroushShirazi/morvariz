// Feature 01 — Clinic Portal delivery view: clinic-scoped shipment list with
// status/tracking metadata and links to the owning case. No internal staff data.

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;

namespace DentalLab.Application.Portal;

public sealed record PortalShipmentSummary(
    Guid ShipmentId, string ShipmentNumber, Guid CaseId, string CaseNumber,
    string Status, string? Method, string? TrackingRef, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? HandedOverAtUtc, DateTimeOffset? DeliveredAtUtc);

public sealed class PortalDeliveryService(
    IShipmentStore shipments,
    ICaseStore cases,
    IClinicStore clinics,
    ICustomerAccountStore customerAccounts)
{
    public async Task<Result<IReadOnlyList<PortalShipmentSummary>>> ListShipmentsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.read") || !ctx.PortalClinicId.HasValue)
            return Result<IReadOnlyList<PortalShipmentSummary>>.Fail(
                Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        var clinicId = ctx.PortalClinicId.Value;
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<PortalShipmentSummary>>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var status = (await customerAccounts.GetByClinicAsync(ctx.OrgId, clinicId, ct))?.Status;
        if (!CustomerAccountPolicy.AllowsPortalRead(status))
            return Result<IReadOnlyList<PortalShipmentSummary>>.Fail(
                Errors.Forbidden("This customer account is closed. Contact the laboratory for assistance."));
        var page = await shipments.SearchAsync(ctx.OrgId, null, clinicId, null, 1, 100, ct);
        var items = new List<PortalShipmentSummary>();
        foreach (var s in page.Items)
        {
            var kase = await cases.GetAsync(s.CaseId, ct);
            if (kase is null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId) continue;
            items.Add(new PortalShipmentSummary(
                s.ShipmentId, s.ShipmentNumber, s.CaseId, kase.CaseNumber, s.Status.ToString(),
                s.Method?.ToString(), s.TrackingRef, s.CreatedAtUtc, s.HandedOverAtUtc, s.DeliveredAtUtc));
        }
        return Result<IReadOnlyList<PortalShipmentSummary>>.Ok(items);
    }
}
