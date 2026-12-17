// Feature 01 — Clinic Portal billing visibility (read-only).
// Clinics can see issued invoices and payment status for their own clinic only.
// Draft invoices and internal cost/membership fields are never exposed. Access
// is gated by explicit billing permissions on top of portal.read, and the
// clinic is always forced from the server-side portal scope.

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Finance.Ports;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Finance;

namespace DentalLab.Application.Portal;

public sealed record PortalInvoiceSummary(
    Guid InvoiceId, string InvoiceNumber, Guid CaseId, string CaseNumber,
    string Currency, decimal Total, decimal PaidAmount, decimal Balance,
    string Status, DateTimeOffset? IssuedAtUtc, DateOnly? DueDate, DateTimeOffset CreatedAtUtc);

public sealed record PortalInvoiceLine(
    Guid InvoiceLineId, string Description, int Quantity, decimal UnitPrice, decimal LineTotal);

public sealed record PortalPayment(
    Guid PaymentId, decimal Amount, string Currency, string? Method, string? Reference,
    DateTimeOffset CreatedAtUtc);

public sealed record PortalInvoiceDetails(
    Guid InvoiceId, string InvoiceNumber, Guid CaseId, string CaseNumber,
    string Currency, decimal Subtotal, decimal DiscountAmount, decimal Total,
    decimal PaidAmount, decimal Balance, string Status, DateTimeOffset? IssuedAtUtc,
    DateOnly? DueDate, DateTimeOffset CreatedAtUtc,
    IReadOnlyList<PortalInvoiceLine> Lines, IReadOnlyList<PortalPayment> Payments);

public sealed record PortalInvoicePage(IReadOnlyList<PortalInvoiceSummary> Items, int Total);

public sealed record PortalPaymentList(Guid InvoiceId, string InvoiceNumber, string Currency, IReadOnlyList<PortalPayment> Items);

public sealed class PortalBillingService(
    IInvoiceStore invoices,
    IInvoiceLineStore invoiceLines,
    IPaymentStore payments,
    ICaseStore cases,
    IClinicStore clinics,
    ICustomerAccountStore customerAccounts)
{
    private static readonly HashSet<string> PortalStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(InvoiceStatus.Issued), nameof(InvoiceStatus.PartiallyPaid),
        nameof(InvoiceStatus.Paid), nameof(InvoiceStatus.Cancelled), "outstanding"
    };

    private async Task<Result<Guid>> AuthorizeAsync(
        MembershipContext ctx, string requiredPermission, CancellationToken ct)
    {
        if (!ctx.Has("portal.read") || !ctx.PortalClinicId.HasValue)
            return Result<Guid>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        if (!ctx.Has(requiredPermission))
            return Result<Guid>.Fail(Errors.Forbidden());
        var clinicId = ctx.PortalClinicId.Value;
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<Guid>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var status = (await customerAccounts.GetByClinicAsync(ctx.OrgId, clinicId, ct))?.Status;
        if (!CustomerAccountPolicy.AllowsPortalRead(status))
            return Result<Guid>.Fail(Errors.Forbidden("This customer account is closed. Contact the laboratory for assistance."));
        return Result<Guid>.Ok(clinicId);
    }

    private static decimal PaidOf(IReadOnlyList<Payment> rows)
    {
        decimal paid = 0m;
        foreach (var p in rows) paid += p.Amount;
        return paid;
    }

    private static decimal BalanceOf(Invoice invoice, decimal paid) =>
        invoice.Status == InvoiceStatus.Cancelled ? 0m : Math.Max(0m, invoice.Total - paid);

    private static PortalPayment ToPayment(Payment p) => new(
        p.PaymentId, p.Amount, p.Currency, p.Method, p.Reference, p.CreatedAtUtc);

    private async Task<PortalInvoiceDetails> ToDetailsAsync(Invoice invoice, CancellationToken ct)
    {
        var lines = await invoiceLines.ListByInvoiceAsync(invoice.OrgId, invoice.InvoiceId, ct);
        var payRows = await payments.ListByInvoiceAsync(invoice.OrgId, invoice.InvoiceId, ct);
        var paid = PaidOf(payRows);
        var kase = await cases.GetAsync(invoice.CaseId, ct);
        return new PortalInvoiceDetails(
            invoice.InvoiceId, invoice.InvoiceNumber, invoice.CaseId, kase?.CaseNumber ?? "?",
            invoice.Currency, invoice.Subtotal, invoice.DiscountAmount, invoice.Total,
            paid, BalanceOf(invoice, paid), invoice.Status.ToString(), invoice.IssuedAtUtc,
            invoice.DueDate, invoice.CreatedAtUtc,
            lines.Select(l => new PortalInvoiceLine(l.InvoiceLineId, l.Description, l.Quantity, l.UnitPrice, l.LineTotal)).ToList(),
            payRows.OrderBy(p => p.CreatedAtUtc).Select(ToPayment).ToList());
    }

    public async Task<Result<PortalInvoicePage>> ListInvoicesAsync(
        MembershipContext ctx, Guid? caseId, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        var auth = await AuthorizeAsync(ctx, "portal.invoices.read", ct);
        if (auth.IsFailure) return Result<PortalInvoicePage>.Fail(auth.Error!);
        var clinicId = auth.Value;
        string? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            var match = PortalStatuses.FirstOrDefault(s => string.Equals(s, status.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match is null)
                return Result<PortalInvoicePage>.Fail(Errors.Validation(
                    "Status must be Issued, PartiallyPaid, Paid, or Cancelled."));
            parsedStatus = match;
        }
        if (caseId.HasValue)
        {
            var kase = await cases.GetAsync(caseId.Value, ct);
            if (kase is null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
                return Result<PortalInvoicePage>.Fail(Errors.NotFound("case", caseId.Value.ToString()));
        }
        page = page <= 0 ? 1 : page;
        pageSize = pageSize is < 1 or > 100 ? 20 : pageSize;
        var result = await invoices.SearchPortalAsync(ctx.OrgId, clinicId, caseId, parsedStatus, page, pageSize, ct);
        var items = new List<PortalInvoiceSummary>(result.Items.Count);
        foreach (var invoice in result.Items)
        {
            var payRows = await payments.ListByInvoiceAsync(ctx.OrgId, invoice.InvoiceId, ct);
            var paid = PaidOf(payRows);
            var kase = await cases.GetAsync(invoice.CaseId, ct);
            items.Add(new PortalInvoiceSummary(
                invoice.InvoiceId, invoice.InvoiceNumber, invoice.CaseId, kase?.CaseNumber ?? "?",
                invoice.Currency, invoice.Total, paid, BalanceOf(invoice, paid),
                invoice.Status.ToString(), invoice.IssuedAtUtc, invoice.DueDate, invoice.CreatedAtUtc));
        }
        return Result<PortalInvoicePage>.Ok(new PortalInvoicePage(items, result.Total));
    }

    public async Task<Result<PortalInvoiceDetails>> GetInvoiceAsync(
        MembershipContext ctx, Guid invoiceId, CancellationToken ct = default)
    {
        var auth = await AuthorizeAsync(ctx, "portal.invoices.read", ct);
        if (auth.IsFailure) return Result<PortalInvoiceDetails>.Fail(auth.Error!);
        var invoice = await invoices.GetAsync(invoiceId, ct);
        if (invoice is null || invoice.OrgId != ctx.OrgId || invoice.ClinicId != auth.Value
            || invoice.Status == InvoiceStatus.Draft)
            return Result<PortalInvoiceDetails>.Fail(Errors.NotFound("invoice", invoiceId.ToString()));
        return Result<PortalInvoiceDetails>.Ok(await ToDetailsAsync(invoice, ct));
    }

    public async Task<Result<PortalPaymentList>> ListPaymentsAsync(
        MembershipContext ctx, Guid invoiceId, CancellationToken ct = default)
    {
        var auth = await AuthorizeAsync(ctx, "portal.payments.read", ct);
        if (auth.IsFailure) return Result<PortalPaymentList>.Fail(auth.Error!);
        var invoice = await invoices.GetAsync(invoiceId, ct);
        if (invoice is null || invoice.OrgId != ctx.OrgId || invoice.ClinicId != auth.Value
            || invoice.Status == InvoiceStatus.Draft)
            return Result<PortalPaymentList>.Fail(Errors.NotFound("invoice", invoiceId.ToString()));
        var rows = await payments.ListByInvoiceAsync(ctx.OrgId, invoice.InvoiceId, ct);
        var items = rows.OrderBy(p => p.CreatedAtUtc).Select(ToPayment).ToList();
        return Result<PortalPaymentList>.Ok(new PortalPaymentList(
            invoice.InvoiceId, invoice.InvoiceNumber, invoice.Currency, items));
    }
}
