// Feature 01 — Clinic Portal dashboard summary. Every value is derived from
// authoritative rows for the caller's server-forced clinic; no fabricated or
// cached metrics. Outstanding receivables are grouped by invoice currency and
// never combined across currencies.

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Finance.Ports;
using DentalLab.Application.Identity;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;

namespace DentalLab.Application.Portal;

public sealed record PortalOutstandingCurrency(string Currency, decimal Amount, int InvoiceCount);

public sealed record PortalRecentMessage(
    Guid CaseId, string CaseNumber, string Preview, bool IsMine, DateTimeOffset CreatedAtUtc);

public sealed record PortalDashboard(
    int ActiveCases,
    int AwaitingClinicAction,
    int InProduction,
    int CompletedCases,
    int OpenShipments,
    int OutstandingInvoiceCount,
    int PendingApprovals,
    IReadOnlyList<PortalOutstandingCurrency> OutstandingByCurrency,
    IReadOnlyList<PortalRecentMessage> RecentMessages);

public sealed class PortalDashboardService(
    ICaseStore cases,
    IInvoiceStore invoices,
    IPaymentStore payments,
    IShipmentStore shipments,
    ICaseAssetLinkStore assetLinks,
    ICaseHistoryStore caseHistory,
    IClinicStore clinics,
    ICustomerAccountStore customerAccounts)
{
    private static readonly string[] OpenShipmentStatuses = ["Draft", "Ready", "HandedOver"];

    public async Task<Result<PortalDashboard>> GetAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.read") || !ctx.PortalClinicId.HasValue)
            return Result<PortalDashboard>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        var clinicId = ctx.PortalClinicId.Value;
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<PortalDashboard>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var accountStatus = (await customerAccounts.GetByClinicAsync(ctx.OrgId, clinicId, ct))?.Status;
        if (!CustomerAccountPolicy.AllowsPortalRead(accountStatus))
            return Result<PortalDashboard>.Fail(Errors.Forbidden("This customer account is closed. Contact the laboratory for assistance."));

        var counts = await cases.CountByStatusForClinicAsync(ctx.OrgId, clinicId, ct);
        int Count(string status) => counts.TryGetValue(status, out var n) ? n : 0;
        var draft = Count(nameof(CaseStatus.Draft));
        var submitted = Count(nameof(CaseStatus.Submitted));
        var accepted = Count(nameof(CaseStatus.Accepted));
        var completed = Count(nameof(CaseStatus.Completed));

        var outstanding = new Dictionary<string, (decimal Amount, int Count)>(StringComparer.Ordinal);
        var openInvoices = await invoices.ListOutstandingByClinicAsync(ctx.OrgId, clinicId, ct);
        foreach (var invoice in openInvoices)
        {
            var paymentRows = await payments.ListByInvoiceAsync(ctx.OrgId, invoice.InvoiceId, ct);
            decimal paid = 0m;
            foreach (var p in paymentRows) paid += p.Amount;
            var balance = Math.Max(0m, invoice.Total - paid);
            if (balance <= 0m) continue;
            var key = string.IsNullOrWhiteSpace(invoice.Currency) ? "USD" : invoice.Currency;
            var current = outstanding.TryGetValue(key, out var agg) ? agg : (0m, 0);
            outstanding[key] = (current.Item1 + balance, current.Item2 + 1);
        }
        var totals = outstanding
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => new PortalOutstandingCurrency(kv.Key, kv.Value.Amount, kv.Value.Count))
            .ToList();
        var outstandingCount = totals.Sum(t => t.InvoiceCount);

        var openShipments = 0;
        foreach (var shipmentStatus in OpenShipmentStatuses)
        {
            var page = await shipments.SearchAsync(ctx.OrgId, shipmentStatus, clinicId, null, 1, 1, ct);
            openShipments += page.Total;
        }

        var pendingApprovals = await assetLinks.CountPortalPendingApprovalsForClinicAsync(ctx.OrgId, clinicId, ct);
        var recent = await caseHistory.ListRecentPortalMessagesForClinicAsync(ctx.OrgId, clinicId, 5, ct);
        var recentMessages = recent.Select(m =>
        {
            var flat = string.Join(' ', (m.Body ?? string.Empty).Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)).Trim();
            var preview = flat.Length > 140 ? flat[..139] + "…" : flat;
            return new PortalRecentMessage(m.CaseId, m.CaseNumber, preview, m.AuthorMembershipId == ctx.MembershipId, m.CreatedAtUtc);
        }).ToList();

        return Result<PortalDashboard>.Ok(new PortalDashboard(
            ActiveCases: submitted + accepted,
            AwaitingClinicAction: draft,
            InProduction: accepted,
            CompletedCases: completed,
            OpenShipments: openShipments,
            OutstandingInvoiceCount: outstandingCount,
            PendingApprovals: pendingApprovals,
            OutstandingByCurrency: totals,
            RecentMessages: recentMessages));
    }
}
