// Batch89: customer timeline + commercial + reorder + metrics. All read-only
// compositions over persisted rows; every event cites its source table.
// No reconstructed history, no satisfaction inference, no volume ranking.

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Feedback.Ports;
using DentalLab.Application.Finance.Ports;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Crm;

public sealed record CustomerTimelineEvent(
    string Kind, string Label, string? Detail, Guid? CaseId, string? CaseNumber,
    DateTimeOffset At, string Source);

public sealed record CustomerTimeline(IReadOnlyList<CustomerTimelineEvent> Events, bool Truncated);

public sealed class CustomerTimelineService(
    IClinicStore clinics,
    IClinicContactStore contacts,
    IDentistStore dentists,
    IClinicNoteStore notes,
    ICaseStore cases,
    IShipmentStore shipments,
    ISupportTicketStore tickets,
    IInvoiceStore invoices,
    IPaymentStore payments,
    ICaseFeedbackStore feedback,
    ClinicAgreementService agreements,
    IClock clock)
{
    private const int Cap = 100;

    public async Task<Result<CustomerTimeline>> GetAsync(
        MembershipContext ctx, Guid clinicId, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read")) return Result<CustomerTimeline>.Fail(Errors.Forbidden());
        if (!ctx.Has("cases.read")) return Result<CustomerTimeline>.Fail(Errors.Forbidden());
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<CustomerTimeline>.Fail(Errors.NotFound("clinic", clinicId.ToString()));

        var events = new List<CustomerTimelineEvent>();
        var truncated = false;

        events.Add(new CustomerTimelineEvent("clinic", "Clinic record", clinic.Name, null, null, clinic.CreatedAtUtc, "crm.Clinics"));

        foreach (var c in await contacts.ListForClinicAsync(ctx.OrgId, clinicId, true, ct))
            events.Add(new CustomerTimelineEvent("contact", "Contact added", $"{c.FullName} · {c.Category}", null, null, c.CreatedAtUtc, "crm.ClinicContacts"));

        foreach (var d in await dentists.ListByClinicAsync(ctx.OrgId, clinicId, true, ct))
            events.Add(new CustomerTimelineEvent("dentist", "Dentist linked", d.FullName, null, null, d.CreatedAtUtc, "crm.Dentists"));

        if (ctx.Has("crm.read"))
        {
            foreach (var a in await agreements.ListForClinicAsync(ctx, clinicId, ct).ContinueWith(t => t.Result.IsSuccess ? t.Result.Value : []))
                events.Add(new CustomerTimelineEvent("commercial", "Agreement reference", a.Reference, null, null, a.CreatedAtUtc, "crm.ClinicAgreements"));
        }

        var casePage = await cases.SearchAsync(ctx.OrgId, null, null, null, clinicId,
            includeClosed: true, sort: "newest", page: 1, pageSize: Cap, ct: ct);
        truncated = casePage.Total > casePage.Items.Count;
        foreach (var k in casePage.Items)
        {
            events.Add(new CustomerTimelineEvent("order", "Prescription submitted", k.CaseNumber, k.CaseId, k.CaseNumber, k.CreatedAtUtc, "cases.Cases"));
            foreach (var f in await feedback.ListByCaseAsync(ctx.OrgId, k.CaseId, ct))
                events.Add(new CustomerTimelineEvent("feedback", "Feedback recorded", $"Score {f.Score}", k.CaseId, k.CaseNumber, f.CreatedAtUtc, "cases.CaseFeedbacks"));
        }

        if (ctx.Has("shipping.read"))
        {
            var ships = await shipments.SearchAsync(ctx.OrgId, null, clinicId, null, 1, Cap, ct);
            truncated = truncated || ships.Total > ships.Items.Count;
            foreach (var s in ships.Items)
            {
                if (s.Status == Domain.Dispatch.ShipmentStatus.Delivered && s.DeliveredAtUtc.HasValue)
                    events.Add(new CustomerTimelineEvent("delivery", "Case delivered", s.ShipmentNumber, s.CaseId, null, s.DeliveredAtUtc.Value, "dispatch.Shipments"));
                else if (s.Status == Domain.Dispatch.ShipmentStatus.Failed)
                    events.Add(new CustomerTimelineEvent("delivery", "Delivery failed", s.ShipmentNumber, s.CaseId, null, s.CreatedAtUtc, "dispatch.Shipments"));
            }
        }

        if (ctx.Has("support.manage"))
        {
            var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
            foreach (var st in new[] { "Open", "InProgress", "WaitingOnClinic", "Resolved", "Closed" })
            {
                var tp = await tickets.SearchAsync(ctx.OrgId, null, clinicId, null, false, st, null, null, false, today, 1, 20, ct);
                foreach (var t in tp.Items)
                {
                    events.Add(new CustomerTimelineEvent("ticket", "Ticket opened", t.Title, t.CaseId, null, t.CreatedAtUtc, "cases.SupportTickets"));
                    if (t.ResolvedAtUtc.HasValue)
                        events.Add(new CustomerTimelineEvent("ticket", "Ticket resolved", t.Title, t.CaseId, null, t.ResolvedAtUtc.Value, "cases.SupportTickets"));
                }
            }
        }

        if (ctx.Has("finance.read"))
        {
            var inv = await invoices.SearchAsync(ctx.OrgId, null, clinicId, null, 1, Cap, ct);
            truncated = truncated || inv.Total > inv.Items.Count;
            foreach (var i in inv.Items)
            {
                if (i.IssuedAtUtc.HasValue)
                    events.Add(new CustomerTimelineEvent("invoice", "Invoice issued", i.InvoiceNumber, i.CaseId, null, i.IssuedAtUtc.Value, "billing.Invoices"));
                foreach (var p in await payments.ListByInvoiceAsync(ctx.OrgId, i.InvoiceId, ct))
                    events.Add(new CustomerTimelineEvent("payment", "Payment recorded", i.InvoiceNumber, i.CaseId, null, p.CreatedAtUtc, "billing.Payments"));
            }
        }

        foreach (var n in await notes.ListForClinicAsync(ctx.OrgId, clinicId, Cap, ct))
            events.Add(new CustomerTimelineEvent("note", "Internal note", n.Category, n.CaseId, null, n.CreatedAtUtc, "crm.ClinicNotes"));

        var ordered = events.OrderByDescending(e => e.At).Take(Cap).ToList();
        return Result<CustomerTimeline>.Ok(new CustomerTimeline(ordered, truncated || events.Count > ordered.Count));
    }
}

public sealed record ReorderLine(Guid CatalogItemId, string ItemCode, string ItemName, int Quantity);
public sealed record ReorderSuggestion(
    Guid SourceCaseId, string SourceCaseNumber, string ClinicName,
    string? ContactName, IReadOnlyList<ReorderLine> Lines, string Warning);

public sealed class ReorderService(
    IClinicStore clinics,
    ICaseStore cases,
    ICaseLineStore lines,
    Catalog.Ports.ICatalogStore items)
{
    public async Task<Result<ReorderSuggestion>> SuggestAsync(
        MembershipContext ctx, Guid clinicId, Guid sourceCaseId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<ReorderSuggestion>.Fail(Errors.Forbidden());
        if (!ctx.Has("crm.read")) return Result<ReorderSuggestion>.Fail(Errors.Forbidden());
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<ReorderSuggestion>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var kase = await cases.GetAsync(sourceCaseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
            return Result<ReorderSuggestion>.Fail(Errors.NotFound("case", sourceCaseId.ToString()));
        var caseLines = await lines.ListByCaseAsync(ctx.OrgId, sourceCaseId, ct);
        var out_ = new List<ReorderLine>();
        foreach (var l in caseLines.Take(50))
        {
            var item = await items.GetAsync(l.CatalogItemId, ct);
            if (item is null || item.OrgId != ctx.OrgId) continue;
            out_.Add(new ReorderLine(l.CatalogItemId, item.Code, item.Name, l.Quantity));
        }
        return Result<ReorderSuggestion>.Ok(new ReorderSuggestion(
            kase.CaseId, kase.CaseNumber, clinic.Name, clinic.ContactName, out_,
            "Service selection only. Clinical details (patient, tooth, shade) must be re-entered; nothing is copied as truth."));
    }
}

public sealed record CustomerMetric(string Key, string Label, string Value, string Unit, string Basis, string Window, string Exclusions);

public sealed class CustomerMetricsService(
    IClinicStore clinics,
    IDentistStore dentists,
    ICaseStore cases,
    ISupportTicketStore tickets,
    IShipmentStore shipments,
    IInvoiceStore invoices,
    ICaseFeedbackStore feedback,
    IClock clock)
{
    public async Task<Result<IReadOnlyList<CustomerMetric>>> GetAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read")) return Result<IReadOnlyList<CustomerMetric>>.Fail(Errors.Forbidden());
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var from = today.AddDays(-30);
        var all = await clinics.SearchAsync(ctx.OrgId, null, true, 1, 500, ct);
        var active = all.Items.Count(c => c.IsActive);
        var withCases = 0;
        var repeat = 0;
        foreach (var c in all.Items.Take(100))
        {
            var page = await cases.SearchAsync(ctx.OrgId, null, null, null, c.ClinicId, true, "newest", 1, 10, ct: ct);
            if (page.Total > 0) withCases++;
            if (page.Total > 1) repeat++;
        }
        var out_ = new List<CustomerMetric>
        {
            new("clinics.active", "Active clinics", active.ToString(), "clinics",
                "rows in crm.Clinics where IsActive", "current snapshot", "capped at 500"),
            new("clinics.with-cases", "Clinics with cases", withCases.ToString(), "clinics",
                "distinct clinics with >=1 case (any status)", "all history", "first 100 clinics scanned"),
            new("orders.repeat", "Repeat-ordering clinics", repeat.ToString(), "clinics",
                "clinics with >1 case", "all history", "first 100 clinics scanned, no satisfaction claim"),
        };
        if (ctx.Has("support.manage"))
        {
            var open = 0; var resolved = 0;
            foreach (var st in new[] { "Open", "InProgress", "WaitingOnClinic" })
                open += (await tickets.SearchAsync(ctx.OrgId, null, null, null, false, st, null, null, false, today, 1, 1, ct)).Total;
            resolved += (await tickets.SearchAsync(ctx.OrgId, null, null, null, false, "Resolved", null, null, false, today, 1, 1, ct)).Total;
            out_.Add(new("tickets.open", "Open support requests", open.ToString(), "tickets", "tickets in Open/InProgress/WaitingOnClinic", "current snapshot", "org scope"));
            out_.Add(new("tickets.resolved", "Resolved tickets", resolved.ToString(), "tickets", "tickets in Resolved", "current snapshot", "org scope"));
        }
        if (ctx.Has("shipping.read"))
        {
            var delivered = (await shipments.SearchAsync(ctx.OrgId, "Delivered", null, null, 1, 1, ct)).Total;
            out_.Add(new("deliveries.recorded", "Recorded deliveries", delivered.ToString(), "shipments", "shipments in Delivered", "all history", "org scope"));
        }
        if (ctx.Has("finance.read"))
        {
            var issued = (await invoices.SearchAsync(ctx.OrgId, null, null, "Issued", 1, 1, ct)).Total;
            out_.Add(new("invoices.issued", "Issued invoices", issued.ToString(), "invoices", "invoices in Issued", "current snapshot", "org scope"));
        }
        var fb = 0;
        foreach (var c in all.Items.Take(50))
        {
            var page = await cases.SearchAsync(ctx.OrgId, null, null, null, c.ClinicId, true, "newest", 1, 5, ct: ct);
            foreach (var k in page.Items)
                fb += (await feedback.ListByCaseAsync(ctx.OrgId, k.CaseId, ct)).Count;
        }
        out_.Add(new("feedback.records", "Feedback records", fb.ToString(), "feedback rows", "rows in cases.CaseFeedbacks", "scanned window", "first 50 clinics × 5 cases; never a satisfaction score"));
        _ = from;
        return Result<IReadOnlyList<CustomerMetric>>.Ok(out_);
    }
}
