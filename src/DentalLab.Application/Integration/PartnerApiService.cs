// Batch93: versioned partner business APIs (v1). Narrow projections from
// existing stores — never domain entities, never internal fields. Reads only;
// the sole partner write path is inbound tracking callbacks.

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Catalog.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Finance.Ports;
using DentalLab.Application.Saas;
using DentalLab.Domain.Common;
using DentalLab.Domain.Integration;
using DentalLab.Domain.Saas;

namespace DentalLab.Application.Integration;

public sealed record ClinicProfileV1(string ClinicId, string Name, bool IsActive, int DentistCount);
public sealed record CaseStatusV1(string CaseNumber, string Status, string Priority, DateOnly? DueDate, string PatientRef, DateTimeOffset CreatedAtUtc);
public sealed record HandoffStatusV1(string CaseNumber, int AssetVersion, string Status, int? SourceRevision);
public sealed record ShipmentStatusV1(string ShipmentNumber, string CaseNumber, string Status, string? TrackingRef, DateTimeOffset? HandedOverAtUtc, DateTimeOffset? DeliveredAtUtc);
public sealed record CatalogItemV1(string Code, string Name, string Category, string Unit);
public sealed record InvoiceStatusV1(string InvoiceNumber, string CaseNumber, string Status, string Currency, decimal Total, decimal Paid, decimal Balance);

public sealed class PartnerApiService(
    IClinicStore clinics,
    IDentistStore dentists,
    ICaseStore cases,
    IProductionTaskStore tasks,
    IDesignHandoffStore handoffs,
    IShipmentStore shipments,
    ICatalogStore catalog,
    IInvoiceStore invoices,
    IPaymentStore payments,
    SaasEntitlementService entitlements)
{
    private async Task<Result> RequireApiAccessAsync(Guid orgId, CancellationToken ct)
    {
        var eval = await entitlements.EvaluateAsync(orgId, SaasFeatureKeys.ApiAccess, ct);
        return eval.Allowed ? Result.Ok() : Result.Fail(Errors.Forbidden($"API access is not entitled: {eval.Reason}"));
    }

    public async Task<Result<IReadOnlyList<ClinicProfileV1>>> ListClinicsAsync(
        PartnerContext pctx, CancellationToken ct = default)
    {
        if (!PartnerAuth.HasScope(pctx, PartnerScopes.CasesRead))
            return Result<IReadOnlyList<ClinicProfileV1>>.Fail(Errors.Forbidden("Scope not granted."));
        var entitled = await RequireApiAccessAsync(pctx.OrgId, ct);
        if (entitled.IsFailure) return Result<IReadOnlyList<ClinicProfileV1>>.Fail(entitled.Error!);
        var page = await clinics.SearchAsync(pctx.OrgId, null, true, 1, 50, ct);
        var counts = await dentists.CountByClinicAsync(pctx.OrgId, ct);
        return Result<IReadOnlyList<ClinicProfileV1>>.Ok(page.Items.Select(c => new ClinicProfileV1(
            c.ClinicId.ToString("N"), c.Name, c.IsActive,
            counts.TryGetValue(c.ClinicId, out var n) ? n : 0)).ToList());
    }

    public async Task<Result<IReadOnlyList<CaseStatusV1>>> ListCasesAsync(
        PartnerContext pctx, Guid clinicId, string? status, int page, CancellationToken ct = default)
    {
        if (!PartnerAuth.HasScope(pctx, PartnerScopes.CasesRead))
            return Result<IReadOnlyList<CaseStatusV1>>.Fail(Errors.Forbidden("Scope not granted."));
        var entitled = await RequireApiAccessAsync(pctx.OrgId, ct);
        if (entitled.IsFailure) return Result<IReadOnlyList<CaseStatusV1>>.Fail(entitled.Error!);
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != pctx.OrgId)
            return Result<IReadOnlyList<CaseStatusV1>>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        page = page <= 0 ? 1 : page;
        var found = await cases.SearchAsync(pctx.OrgId, null, status, null, clinicId,
            includeClosed: true, sort: "newest", page: page, pageSize: 50, ct: ct);
        return Result<IReadOnlyList<CaseStatusV1>>.Ok(found.Items.Select(k => new CaseStatusV1(
            k.CaseNumber, k.Status.ToString(), k.Priority.ToString(), k.DueDate, k.PatientRef, k.CreatedAtUtc)).ToList());
    }

    public async Task<Result<CaseStatusV1>> GetCaseAsync(
        PartnerContext pctx, string caseNumber, CancellationToken ct = default)
    {
        if (!PartnerAuth.HasScope(pctx, PartnerScopes.CasesRead))
            return Result<CaseStatusV1>.Fail(Errors.Forbidden("Scope not granted."));
        var entitled = await RequireApiAccessAsync(pctx.OrgId, ct);
        if (entitled.IsFailure) return Result<CaseStatusV1>.Fail(entitled.Error!);
        var found = await cases.SearchAsync(pctx.OrgId, caseNumber, null, null, null,
            includeClosed: true, sort: "newest", page: 1, pageSize: 5, ct: ct);
        var kase = found.Items.FirstOrDefault(c => string.Equals(c.CaseNumber, caseNumber, StringComparison.OrdinalIgnoreCase));
        if (kase is null)
            return Result<CaseStatusV1>.Fail(Errors.NotFound("case", caseNumber));
        return Result<CaseStatusV1>.Ok(new CaseStatusV1(
            kase.CaseNumber, kase.Status.ToString(), kase.Priority.ToString(), kase.DueDate, kase.PatientRef, kase.CreatedAtUtc));
    }

    public async Task<Result<HandoffStatusV1>> GetHandoffAsync(
        PartnerContext pctx, string caseNumber, CancellationToken ct = default)
    {
        if (!PartnerAuth.HasScope(pctx, PartnerScopes.HandoffsRead))
            return Result<HandoffStatusV1>.Fail(Errors.Forbidden("Scope not granted."));
        var entitled = await RequireApiAccessAsync(pctx.OrgId, ct);
        if (entitled.IsFailure) return Result<HandoffStatusV1>.Fail(entitled.Error!);
        var caseRes = await GetCaseAsync(pctx, caseNumber, ct);
        if (caseRes.IsFailure) return Result<HandoffStatusV1>.Fail(caseRes.Error!);
        var found = await cases.SearchAsync(pctx.OrgId, caseNumber, null, null, null,
            includeClosed: true, sort: "newest", page: 1, pageSize: 1, ct: ct);
        var kase = found.Items.First();
        var list = await handoffs.ListForCaseAsync(pctx.OrgId, kase.CaseId, ct);
        var h = list.OrderByDescending(x => x.AssetVersion).FirstOrDefault();
        if (h is null)
            return Result<HandoffStatusV1>.Fail(Errors.NotFound("handoff", caseNumber));
        return Result<HandoffStatusV1>.Ok(new HandoffStatusV1(
            kase.CaseNumber, h.AssetVersion, h.Status.ToString(), h.SourceRevisionNumber));
    }

    public async Task<Result<ShipmentStatusV1>> GetShipmentAsync(
        PartnerContext pctx, string shipmentNumber, CancellationToken ct = default)
    {
        if (!PartnerAuth.HasScope(pctx, PartnerScopes.ShipmentsRead))
            return Result<ShipmentStatusV1>.Fail(Errors.Forbidden("Scope not granted."));
        var entitled = await RequireApiAccessAsync(pctx.OrgId, ct);
        if (entitled.IsFailure) return Result<ShipmentStatusV1>.Fail(entitled.Error!);
        var shipment = await shipments.FindByNumberAsync(pctx.OrgId, shipmentNumber, ct);
        if (shipment is null)
            return Result<ShipmentStatusV1>.Fail(Errors.NotFound("shipment", shipmentNumber));
        var kase = await cases.GetAsync(shipment.CaseId, ct);
        if (kase is null || kase.OrgId != pctx.OrgId)
            return Result<ShipmentStatusV1>.Fail(Errors.NotFound("shipment", shipmentNumber));
        return Result<ShipmentStatusV1>.Ok(new ShipmentStatusV1(
            shipment.ShipmentNumber, kase.CaseNumber, shipment.Status.ToString(),
            shipment.TrackingRef, shipment.HandedOverAtUtc, shipment.DeliveredAtUtc));
    }

    public async Task<Result<IReadOnlyList<CatalogItemV1>>> ListCatalogAsync(
        PartnerContext pctx, CancellationToken ct = default)
    {
        if (!PartnerAuth.HasScope(pctx, PartnerScopes.CatalogRead))
            return Result<IReadOnlyList<CatalogItemV1>>.Fail(Errors.Forbidden("Scope not granted."));
        var entitled = await RequireApiAccessAsync(pctx.OrgId, ct);
        if (entitled.IsFailure) return Result<IReadOnlyList<CatalogItemV1>>.Fail(entitled.Error!);
        var page = await catalog.SearchAsync(pctx.OrgId, null, null, false, 1, 50, ct);
        return Result<IReadOnlyList<CatalogItemV1>>.Ok(page.Items.Select(i =>
            new CatalogItemV1(i.Code, i.Name, i.Category, i.Unit)).ToList());
    }

    public async Task<Result<IReadOnlyList<InvoiceStatusV1>>> ListInvoicesAsync(
        PartnerContext pctx, Guid clinicId, CancellationToken ct = default)
    {
        if (!PartnerAuth.HasScope(pctx, PartnerScopes.InvoicesRead))
            return Result<IReadOnlyList<InvoiceStatusV1>>.Fail(Errors.Forbidden("Scope not granted."));
        var entitled = await RequireApiAccessAsync(pctx.OrgId, ct);
        if (entitled.IsFailure) return Result<IReadOnlyList<InvoiceStatusV1>>.Fail(entitled.Error!);
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != pctx.OrgId)
            return Result<IReadOnlyList<InvoiceStatusV1>>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var page = await invoices.SearchAsync(pctx.OrgId, null, clinicId, null, 1, 50, ct);
        var out_ = new List<InvoiceStatusV1>();
        foreach (var inv in page.Items)
        {
            // Drafts are internal working state — never exposed externally.
            if (inv.Status == Domain.Finance.InvoiceStatus.Draft) continue;
            var kase = await cases.GetAsync(inv.CaseId, ct);
            if (kase is null || kase.OrgId != pctx.OrgId) continue;
            var paid = (await payments.ListByInvoiceAsync(pctx.OrgId, inv.InvoiceId, ct)).Sum(p => p.Amount);
            out_.Add(new InvoiceStatusV1(inv.InvoiceNumber, kase.CaseNumber, inv.Status.ToString(),
                inv.Currency, inv.Total, paid, inv.Total - paid));
        }
        return Result<IReadOnlyList<InvoiceStatusV1>>.Ok(out_);
    }
}
