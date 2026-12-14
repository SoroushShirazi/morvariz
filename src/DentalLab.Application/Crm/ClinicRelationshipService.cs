// G38 (fazes 371-380): clinic relationship intelligence (REQ-REL).
// Read-only aggregation over persisted rows: case history, deliveries, feedback,
// and (for finance.read callers) live balances. Every figure traces to real
// records; warnings fire only on counted records with drill-down targets.
// Core view needs crm.read + cases.read; deliveries need shipping.read and
// financial needs finance.read (absent sections stay null, never fabricated).

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Feedback.Ports;
using DentalLab.Application.Finance.Ports;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;
using DentalLab.Domain.Finance;

namespace DentalLab.Application.Crm;

public sealed class ClinicRelationshipService(
    IClinicStore clinics,
    ICaseStore cases,
    IShipmentStore shipments,
    ICaseFeedbackStore feedback,
    IInvoiceStore invoices,
    IPaymentStore payments,
    ISupportTicketStore tickets,
    IClock clock)
{
    private const int CaseCap = 200;
    private const int DeliveryCap = 200;
    private const int InvoiceCap = 500;
    private const int TicketCap = 20;

    public async Task<Result<ClinicIntelligence>> IntelligenceAsync(
        MembershipContext ctx, Guid clinicId, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read")) return Result<ClinicIntelligence>.Fail(Errors.Forbidden());
        if (!ctx.Has("cases.read")) return Result<ClinicIntelligence>.Fail(Errors.Forbidden());
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<ClinicIntelligence>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        // Status counts are cheap Total reads (pageSize 1, newest-first default sort).
        async Task<int> CountByStatusAsync(string status)
        {
            var page = await cases.SearchAsync(ctx.OrgId, null, status, null, clinicId,
                includeClosed: true, sort: "newest", page: 1, pageSize: 1, ct: ct);
            return page.Total;
        }
        var draft = await CountByStatusAsync("Draft");
        var submitted = await CountByStatusAsync("Submitted");
        var accepted = await CountByStatusAsync("Accepted");
        var completed = await CountByStatusAsync("Completed");
        var rejected = await CountByStatusAsync("Rejected");
        var cancelled = await CountByStatusAsync("Cancelled");
        var overduePage = await cases.SearchAsync(ctx.OrgId, null, null, null, clinicId,
            includeClosed: false, sort: "due", page: 1, pageSize: 1,
            dueTo: today.AddDays(-1), ct: ct);

        var casePage = await cases.SearchAsync(ctx.OrgId, null, null, null, clinicId,
            includeClosed: true, sort: "newest", page: 1, pageSize: CaseCap, ct: ct);
        var caseNumbers = casePage.Items.ToDictionary(c => c.CaseId, c => c.CaseNumber);
        var truncated = casePage.Total > casePage.Items.Count;

        ClinicDeliverySummary? deliveries = null;
        var onTime = 0;
        if (ctx.Has("shipping.read"))
        {
            async Task<int> CountShipmentsAsync(string status)
            {
                var found = await shipments.SearchAsync(ctx.OrgId, status, clinicId, null, 1, 1, ct);
                return found.Total;
            }
            var delivered = await CountShipmentsAsync("Delivered");
            var failed = await CountShipmentsAsync("Failed");
            var returned = await CountShipmentsAsync("Returned");
            var outForDelivery = await CountShipmentsAsync("HandedOver");
            var deliveredPage = await shipments.SearchAsync(ctx.OrgId, "Delivered", clinicId, null, 1, DeliveryCap, ct);
            truncated = truncated || deliveredPage.Total > deliveredPage.Items.Count;
            // On time = proof of delivery dated on or before the case due date
            // (undated cases cannot judge timeliness and stay out of the count).
            foreach (var shipment in deliveredPage.Items)
            {
                if (!shipment.DeliveredAtUtc.HasValue) continue;
                var kase = await cases.GetAsync(shipment.CaseId, ct);
                if (kase is null || kase.OrgId != ctx.OrgId || !kase.DueDate.HasValue) continue;
                if (DateOnly.FromDateTime(shipment.DeliveredAtUtc.Value.UtcDateTime) <= kase.DueDate.Value)
                    onTime++;
            }
            deliveries = new ClinicDeliverySummary(delivered, onTime, failed, returned, outForDelivery);
        }

        var feedbackCount = 0;
        var feedbackSum = 0;
        var unhappy = 0;
        var feedbackEntries = new List<(DateTimeOffset At, Guid CaseId, int Score, string? Comment)>();
        foreach (var kase in casePage.Items)
        {
            var rows = await feedback.ListByCaseAsync(ctx.OrgId, kase.CaseId, ct);
            foreach (var row in rows)
            {
                feedbackCount++;
                feedbackSum += row.Score;
                if (row.Score <= 2) unhappy++;
                feedbackEntries.Add((row.CreatedAtUtc, row.CaseId, row.Score, row.Comment));
            }
        }
        var recentFeedback = feedbackEntries
            .OrderByDescending(e => e.At).Take(3)
            .Select(e => new ClinicRecentFeedback(e.CaseId,
                caseNumbers.GetValueOrDefault(e.CaseId, "?"), e.Score, e.Comment, e.At))
            .ToList();

        List<ClinicBalance>? financial = null;
        var overdueBalanceCount = 0;
        if (ctx.Has("finance.read"))
        {
            var invoicePage = await invoices.SearchAsync(ctx.OrgId, null, clinicId, null, 1, InvoiceCap, ct);
            truncated = truncated || invoicePage.Total > invoicePage.Items.Count;
            var outstanding = new Dictionary<string, decimal>(StringComparer.Ordinal);
            var overdueMoney = new Dictionary<string, decimal>(StringComparer.Ordinal);
            foreach (var invoice in invoicePage.Items)
            {
                var paidRows = await payments.ListByInvoiceAsync(ctx.OrgId, invoice.InvoiceId, ct);
                decimal paid = 0m;
                foreach (var payment in paidRows) paid += payment.Amount;
                var balance = invoice.Total - paid;
                if (invoice.Status is not (InvoiceStatus.Issued or InvoiceStatus.PartiallyPaid)
                    || balance <= 0)
                    continue;
                outstanding[invoice.Currency] = outstanding.GetValueOrDefault(invoice.Currency) + balance;
                if (invoice.DueDate.HasValue && invoice.DueDate.Value < today)
                {
                    overdueMoney[invoice.Currency] = overdueMoney.GetValueOrDefault(invoice.Currency) + balance;
                    overdueBalanceCount++;
                }
            }
            financial = outstanding
                .OrderBy(kv => kv.Key)
                .Select(kv => new ClinicBalance(kv.Key, kv.Value, overdueMoney.GetValueOrDefault(kv.Key)))
                .ToList();
        }

        var warnings = new List<ClinicWarning>();
        if (overduePage.Total > 0) warnings.Add(new ClinicWarning("overdue-cases", overduePage.Total));
        if (deliveries is not null && deliveries.Failed > 0)
            warnings.Add(new ClinicWarning("failed-deliveries", deliveries.Failed));
        if (unhappy > 0) warnings.Add(new ClinicWarning("unhappy-feedback", unhappy));
        if (overdueBalanceCount > 0) warnings.Add(new ClinicWarning("overdue-balance", overdueBalanceCount));

        // Open support tickets for this clinic (perm-gated like every other section).
        List<ClinicTicketItem>? ticketItems = null;
        if (ctx.Has("support.manage"))
        {
            var openTickets = new List<ClinicTicketItem>();
            foreach (var status in new[] { "Open", "InProgress", "WaitingOnClinic" })
            {
                var ticketPage = await tickets.SearchAsync(ctx.OrgId, null, clinicId, null,
                    false, status, null, null, false, today, 1, TicketCap, ct);
                foreach (var t in ticketPage.Items)
                    openTickets.Add(new ClinicTicketItem(
                        t.TicketId, t.Title, t.Status.ToString(), t.CaseId, t.CreatedAtUtc));
                if (openTickets.Count >= TicketCap) break;
            }
            ticketItems = openTickets.OrderByDescending(t => t.CreatedAtUtc).ToList();
        }

        var recentCases = casePage.Items
            .OrderByDescending(c => c.CreatedAtUtc).Take(5)
            .Select(c => new ClinicRecentCase(c.CaseId, c.CaseNumber, c.Status.ToString(), c.CreatedAtUtc))
            .ToList();

        return Result<ClinicIntelligence>.Ok(new ClinicIntelligence(
            clinicId, clinic.Name, clock.UtcNow,
            new ClinicCaseSummary(casePage.Total, draft + submitted + accepted,
                completed, rejected + cancelled, overduePage.Total),
            deliveries,
            new ClinicFeedbackSummary(feedbackCount,
                feedbackCount == 0 ? null : (double)feedbackSum / feedbackCount, unhappy),
            financial, recentCases, recentFeedback, warnings, ticketItems, truncated));
    }
}
