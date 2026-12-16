// FIN-1: invoice + payment lifecycle (REQ-FIN-01..04).
// Reads need finance.read; issue/cancel finance.invoice.issue; payments finance.payment.record.
// Every mutation is audited. Balances derive from invoice + payment rows (A8) — nothing
// financial is ever stored twice, nothing issued is ever physically deleted (A11).

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Commercial;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Finance.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Finance;
using DentalLab.Domain.Organization;
using System.Text.RegularExpressions;

namespace DentalLab.Application.Finance;

public sealed class FinanceService(
    IInvoiceStore invoices,
    IInvoiceLineStore invoiceLines,
    IPaymentStore payments,
    ICaseStore cases,
    ICaseLineStore caseLines,
    IClinicStore clinics,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    Integration.DeliveryService partnerEvents,
    CommercialService commercial)
{
    // ISO-4217 codes are normalized to Trim().ToUpperInvariant() and must match
    // /^[A-Z]{3}$/ (mirrors frontend formatMoney). Storage is decimal(19,4); money is
    // quantized to the currency's minor unit by FinanceMoney before it is stored.
    private static readonly Regex CurrencyCodePattern = new("^[A-Z]{3}$", RegexOptions.Compiled);
    // ISO-4217 zero-decimal codes (no minor unit): amounts must be whole units.
    // 2- and 3-decimal codes both fit within decimal(19,4) storage; display uses
    // the currency's own minor units via Intl, so no further restriction here.
    private static readonly HashSet<string> ZeroDecimalCurrencies = new(StringComparer.OrdinalIgnoreCase)
    {
        "BIF", "CLP", "DJF", "GNF", "ISK", "JPY", "KMF", "KRW",
        "PYG", "RWF", "UGX", "UYI", "VND", "VUV", "XAF", "XOF", "XPF"
    };
    public async Task<Result<(InvoiceDetails Details, bool Replay)>> CreateInvoiceAsync(
        MembershipContext ctx, Guid caseId, DateOnly? dueDate, decimal discountAmount,
        string? idempotencyKey = null, CancellationToken ct = default)
    {
        if (!ctx.Has("finance.invoice.issue")) return Result<(InvoiceDetails, bool)>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<(InvoiceDetails, bool)>.Fail(writable.Error);
        // A10: client idempotency keys are opaque, trimmed, max 100 chars (payment pattern).
        idempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        if (idempotencyKey is not null && idempotencyKey.Length > 100)
            return Result<(InvoiceDetails, bool)>.Fail(Errors.Validation("Idempotency key is limited to 100 characters."));
        if (discountAmount < 0)
            return Result<(InvoiceDetails, bool)>.Fail(Errors.Validation("Discount cannot be negative."));
        // Money is decimal(19,4): reject sub-tick precision instead of letting
        // SQL Server silently round the stored discount.
        if (((decimal.GetBits(discountAmount)[3] >> 16) & 0xFF) > 4)
            return Result<(InvoiceDetails, bool)>.Fail(Errors.Validation("Discount supports at most 4 decimal places."));

        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<(InvoiceDetails, bool)>.Fail(Errors.NotFound("case", caseId.ToString()));
        var branchDenialCreate = BranchScope.RequireBranchAccess(ctx, kase.BranchId);
        if (branchDenialCreate is not null) return Result<(InvoiceDetails, bool)>.Fail(branchDenialCreate);
        // A9: only accepted or completed cases carry price snapshots and can be billed.
        if (kase.Status != CaseStatus.Accepted && kase.Status != CaseStatus.Completed)
            return Result<(InvoiceDetails, bool)>.Fail(Errors.Conflict(
                $"Only accepted or completed cases can be invoiced (current: {kase.Status})."));

        // A10: idempotent creation — a retried request with a known key returns
        // the original invoice instead of a duplicate. A reused key with
        // different billing content is a crossed request (409).
        // The replay check runs BEFORE the A5 live-invoice guard: a retry must
        // replay the original instead of tripping the duplicate guard for its
        // own first attempt.
        if (idempotencyKey is not null)
        {
            var prior = await invoices.FindByIdempotencyKeyAsync(ctx.OrgId, idempotencyKey, ct);
            if (prior is not null)
            {
                if (prior.CaseId != caseId || prior.DiscountAmount != discountAmount || prior.DueDate != dueDate)
                    return Result<(InvoiceDetails, bool)>.Fail(Errors.Conflict(
                        "This idempotency key was already used for a different invoice."));
                return Result<(InvoiceDetails, bool)>.Ok((await ToDetailsAsync(ctx.OrgId, prior, ct), true));
            }
        }

        // A5: one live invoice per case; cancel/void first, then re-issue.
        var existing = await invoices.FindActiveByCaseAsync(ctx.OrgId, caseId, ct);
        if (existing is not null)
            return Result<(InvoiceDetails, bool)>.Fail(Errors.Conflict(
                $"Case already has invoice {existing.InvoiceNumber} ({existing.Status}). Cancel it before re-issuing.",
                "invoice.exists"));

        // A1: authoritative prices are the accept-time snapshots — never the live catalog.
        var lines = (await caseLines.ListByCaseAsync(ctx.OrgId, caseId, ct))
            .Where(l => l.Status == CaseLineStatus.Active).ToList();
        if (lines.Count == 0)
            return Result<(InvoiceDetails, bool)>.Fail(Errors.Validation("Cases without active lines cannot be invoiced."));
        var rawCurrency = lines[0].SnapshotCurrency;
        if (string.IsNullOrWhiteSpace(rawCurrency))
            return Result<(InvoiceDetails, bool)>.Fail(Errors.Validation("Case lines have no price snapshot yet."));
        // Normalize once (Trim + UPPER) so "usd" and "USD" bill as one currency;
        // mixed-case lines share the normalized code (A2 still forbids real mixes).
        var currency = NormalizeCurrency(rawCurrency);
        if (!CurrencyCodePattern.IsMatch(currency))
            return Result<(InvoiceDetails, bool)>.Fail(Errors.Validation(
                "Invoice currency must be a 3-letter ISO code."));
        foreach (var line in lines)
        {
            if (line.SnapshotUnitPrice is null || !string.Equals(NormalizeCurrency(line.SnapshotCurrency), currency, StringComparison.Ordinal))
                return Result<(InvoiceDetails, bool)>.Fail(Errors.Validation(
                    "Invoice lines must share one snapshot currency (A2: no currency conversion)."));
        }

        // Money is displayed and settled in the currency's minor unit: quantize every
        // invoice amount here so a 4-dp input can never produce a total nobody can pay.
        decimal subtotal = 0m;
        var priced = new List<(CaseLine Line, decimal UnitPrice, decimal LineTotal)>();
        foreach (var line in lines)
        {
            var unitPrice = FinanceMoney.RoundToMinorUnit(line.SnapshotUnitPrice!.Value, currency);
            var lineTotal = FinanceMoney.RoundToMinorUnit(unitPrice * line.Quantity, currency);
            priced.Add((line, unitPrice, lineTotal));
            subtotal += lineTotal;
        }
        subtotal = FinanceMoney.RoundToMinorUnit(subtotal, currency);
        if (discountAmount > subtotal)
            return Result<(InvoiceDetails, bool)>.Fail(Errors.Validation("Discount cannot exceed the subtotal."));
        var discount = FinanceMoney.RoundToMinorUnit(discountAmount, currency);
        if (discount > subtotal)
            return Result<(InvoiceDetails, bool)>.Fail(Errors.Validation("Discount cannot exceed the subtotal."));

        var invoice = new Invoice
        {
            OrgId = ctx.OrgId,
            InvoiceNumber = await NextInvoiceNumberAsync(ctx.OrgId, ct),
            CaseId = kase.CaseId,
            ClinicId = kase.ClinicId,
            Currency = currency,
            Subtotal = subtotal,
            DiscountAmount = discount,
            Total = subtotal - discount,
            Status = InvoiceStatus.Draft,
            DueDate = dueDate,
            IdempotencyKey = idempotencyKey,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await invoices.AddAsync(invoice, ct);
        // Effective date for provenance = the accept decision (A1 snapshot was
        // frozen there); fall back to creation time when unknown.
        var provenanceDate = kase.DecidedAtUtc is not null
            ? DateOnly.FromDateTime(kase.DecidedAtUtc.Value.UtcDateTime)
            : DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        foreach (var (line, unitPrice, lineTotal) in priced)
        {
            // Feature 42: capture the commercial terms in force on the accept
            // date alongside the authoritative snapshot. Provenance is
            // best-effort — a failure here must never block invoicing.
            CommercialQuote? terms = null;
            try
            {
                var evaluated = await commercial.EvaluateForProvenanceAsync(
                    ctx, line.CatalogItemId, kase.ClinicId, line.Quantity, provenanceDate, ct);
                if (evaluated.IsSuccess) terms = evaluated.Value;
            }
            catch (Exception)
            {
                terms = null;
            }

            await invoiceLines.AddAsync(new InvoiceLine
            {
                OrgId = ctx.OrgId,
                InvoiceId = invoice.InvoiceId,
                CaseLineId = line.CaseLineId,
                // Data-only composition (name · tooth · shade): no locale-specific
                // connectives, so the stored line reads the same in fa/en/ar/de.
                Description = ComposeLineDescription(line.SnapshotItemName, line.Tooth, line.Shade),
                Quantity = line.Quantity,
                UnitPrice = unitPrice,
                LineTotal = lineTotal,
                // Feature 42: provenance of the authoritative A1 snapshot. Never
                // recalculated from live commercial configuration.
                CommercialSnapshotJson = CommercialSnapshot.AcceptTime(
                    line.CaseLineId, unitPrice, currency, clock.UtcNow, terms),
                CreatedAtUtc = clock.UtcNow
            }, ct);
        }

        try { await uow.SaveChangesAsync(ct); }
        catch (Domain.Common.UniqueIndexConflictException ex) when (ex.IndexName == "UX_Invoice_Org_Key")
        {
            // Idempotency-key race: a duplicate request committed first. Re-read
            // by key — a missing row means the index report was stale, so fail
            // closed instead of inventing an invoice.
            if (idempotencyKey is null)
                return Result<(InvoiceDetails, bool)>.Fail(Errors.Conflict("Invoice changed concurrently; refresh and retry."));
            var raced = await invoices.FindByIdempotencyKeyAsync(ctx.OrgId, idempotencyKey, ct);
            if (raced is null)
                return Result<(InvoiceDetails, bool)>.Fail(Errors.Conflict("Invoice changed concurrently; refresh and retry."));
            if (raced.CaseId != caseId || raced.DiscountAmount != discountAmount || raced.DueDate != dueDate)
                return Result<(InvoiceDetails, bool)>.Fail(Errors.Conflict(
                    "This idempotency key was already used for a different invoice."));
            return Result<(InvoiceDetails, bool)>.Ok((await ToDetailsAsync(ctx.OrgId, raced, ct), true));
        }
        catch (Domain.Common.UniqueIndexConflictException ex) when (ex.IndexName == "UX_Invoice_Org_Number")
        {
            // Invoice-number race (unique index): one retry with a fresh number.
            // (UniqueIndexConflictException derives from ConcurrencyConflictException,
            // so the old generic catch already fired — this explicit branch documents
            // the index contract and keeps RowVersion losses on the path below.)
            invoice.InvoiceNumber = await NextInvoiceNumberAsync(ctx.OrgId, ct, retry: true);
            try { await uow.SaveChangesAsync(ct); }
            catch (Domain.Common.UniqueIndexConflictException inner) when (inner.IndexName == "UX_Invoice_Org_Number")
            { return Result<(InvoiceDetails, bool)>.Fail(Errors.Conflict("Invoice number collided concurrently; retry.")); }
            catch (ConcurrencyConflictException)
            { return Result<(InvoiceDetails, bool)>.Fail(Errors.Conflict("Invoice changed concurrently; refresh and retry.")); }
        }
        catch (ConcurrencyConflictException)
        {
            return Result<(InvoiceDetails, bool)>.Fail(Errors.Conflict("Invoice changed concurrently; refresh and retry."));
        }

        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "invoice.created",
            "invoice", invoice.InvoiceId.ToString(), "success", detail: invoice.InvoiceNumber, ct: ct);
        return Result<(InvoiceDetails, bool)>.Ok((await ToDetailsAsync(ctx.OrgId, invoice, ct), false));
    }

    public async Task<Result<InvoiceDetails>> IssueInvoiceAsync(
        MembershipContext ctx, Guid invoiceId, CancellationToken ct = default)
    {
        if (!ctx.Has("finance.invoice.issue")) return Result<InvoiceDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InvoiceDetails>.Fail(writable.Error);
        var invoice = await invoices.GetAsync(invoiceId, ct);
        if (invoice is null || invoice.OrgId != ctx.OrgId)
            return Result<InvoiceDetails>.Fail(Errors.NotFound("invoice", invoiceId.ToString()));
        if (invoice.Status != InvoiceStatus.Draft)
            return Result<InvoiceDetails>.Fail(Errors.Conflict(
                $"Only draft invoices can be issued (current: {invoice.Status})."));
        var issueCase = await cases.GetAsync(invoice.CaseId, ct);
        var branchDenialIssue = BranchScope.RequireBranchAccess(ctx, issueCase?.BranchId);
        if (branchDenialIssue is not null) return Result<InvoiceDetails>.Fail(branchDenialIssue);

        invoice.Status = InvoiceStatus.Issued;
        invoice.IssuedAtUtc = clock.UtcNow;
        invoice.UpdatedAtUtc = clock.UtcNow;
        // A fully discounted invoice totals zero: no payment can ever be recorded
        // against it (amounts must be > 0 and <= balance), so issuing it as
        // "Issued" would leave it in receivables forever. Settle it at issue.
        var settledAtIssue = invoice.Total <= 0m;
        if (settledAtIssue) invoice.Status = InvoiceStatus.Paid;
        var issuedStatus = settledAtIssue ? "Paid" : "Issued";
        await invoices.UpdateAsync(invoice, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<InvoiceDetails>.Fail(Errors.Conflict("Invoice changed concurrently; refresh and retry.")); }
        await partnerEvents.FanOutAsync(ctx.OrgId,
            Domain.Integration.PartnerEventTypes.InvoiceStatusChanged, $"invoice:{invoiceId:N}:{issuedStatus}", invoice.InvoiceNumber,
            System.Text.Json.JsonSerializer.Serialize(new { invoiceNumber = invoice.InvoiceNumber, status = issuedStatus, currency = invoice.Currency }), ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "invoice.issued",
            "invoice", invoice.InvoiceId.ToString(), "success", detail: invoice.InvoiceNumber, ct: ct);
        return Result<InvoiceDetails>.Ok(await ToDetailsAsync(ctx.OrgId, invoice, ct));
    }

    public async Task<Result<InvoiceDetails>> CancelInvoiceAsync(
        MembershipContext ctx, Guid invoiceId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("finance.invoice.issue")) return Result<InvoiceDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InvoiceDetails>.Fail(writable.Error);
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length < 3)
            return Result<InvoiceDetails>.Fail(Errors.Validation("A cancellation reason is required (min 3 characters)."));
        var invoice = await invoices.GetAsync(invoiceId, ct);
        if (invoice is null || invoice.OrgId != ctx.OrgId)
            return Result<InvoiceDetails>.Fail(Errors.NotFound("invoice", invoiceId.ToString()));
        var cancelCase = await cases.GetAsync(invoice.CaseId, ct);
        var branchDenialCancel = BranchScope.RequireBranchAccess(ctx, cancelCase?.BranchId);
        if (branchDenialCancel is not null) return Result<InvoiceDetails>.Fail(branchDenialCancel);
        // A6: paid invoices are terminal (no refund/credit flow exists to reverse
        // them); voids keep payment history. The message states this plainly.
        if (invoice.Status == InvoiceStatus.Paid)
            return Result<InvoiceDetails>.Fail(Errors.Conflict("Paid invoices cannot be cancelled."));
        if (invoice.Status == InvoiceStatus.Cancelled)
            return Result<InvoiceDetails>.Fail(Errors.Conflict("Invoice is already cancelled."));
        var paidTotal = await PaidTotalAsync(ctx.OrgId, invoiceId, ct);
        if (paidTotal > 0)
            return Result<InvoiceDetails>.Fail(Errors.Conflict(
                "Invoices with recorded payments cannot be cancelled; issue a credit/refund instead."));

        invoice.Status = InvoiceStatus.Cancelled;
        invoice.CancelReason = reason.Length > 1000 ? reason[..1000] : reason;
        invoice.UpdatedAtUtc = clock.UtcNow;
        await invoices.UpdateAsync(invoice, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<InvoiceDetails>.Fail(Errors.Conflict("Invoice changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "invoice.cancelled",
            "invoice", invoice.InvoiceId.ToString(), "success", detail: invoice.InvoiceNumber, reason: invoice.CancelReason, ct: ct);
        return Result<InvoiceDetails>.Ok(await ToDetailsAsync(ctx.OrgId, invoice, ct));
    }

    /// <summary>Records a payment. <c>Replay</c> is true when an idempotency key
    /// matched an existing row (no second row written).</summary>
    public async Task<Result<(PaymentDetails Details, bool Replay)>> RecordPaymentAsync(
        MembershipContext ctx, Guid invoiceId, decimal amount, string? method, string? reference,
        string? idempotencyKey, CancellationToken ct = default)
    {
        if (!ctx.Has("finance.payment.record")) return Result<(PaymentDetails, bool)>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<(PaymentDetails, bool)>.Fail(writable.Error);
        if (amount <= 0)
            return Result<(PaymentDetails, bool)>.Fail(Errors.Validation("Payment amount must be positive."));
        // Money is decimal(19,4): reject sub-tick precision instead of letting
        // SQL Server silently round the stored payment.
        if (HasExcessScale(amount))
            return Result<(PaymentDetails, bool)>.Fail(Errors.Validation("Payment amount supports at most 4 decimal places."));
        method = BlankToNull(method);
        if (method is not null && method.Length > 50)
            return Result<(PaymentDetails, bool)>.Fail(Errors.Validation("Payment method is limited to 50 characters."));
        reference = BlankToNull(reference);
        if (reference is not null && reference.Length > 100)
            return Result<(PaymentDetails, bool)>.Fail(Errors.Validation("Payment reference is limited to 100 characters."));
        idempotencyKey = BlankToNull(idempotencyKey);
        if (idempotencyKey is not null && idempotencyKey.Length > 100)
            return Result<(PaymentDetails, bool)>.Fail(Errors.Validation("Idempotency key is limited to 100 characters."));
        // Keys are opaque client strings: trimmed, otherwise case-sensitive
        // (Ordinal exact match). UX_Payment_Org_Key follows the database collation
        // (default SQL Server CI collations conflate case), so the Ordinal
        // comparisons below are authoritative — the DB index is a race guard only.

        // A10: replays with a known key return the original payment — never a second row.
        // The lookup runs before the invoice read, but mismatch validation runs after
        // the ownership check so a foreign invoice id stays a blind 404 (no key oracle).
        Payment? replay = null;
        if (idempotencyKey is not null)
            replay = await payments.FindByIdempotencyKeyAsync(ctx.OrgId, idempotencyKey, ct);

        var invoice = await invoices.GetAsync(invoiceId, ct);
        if (invoice is null || invoice.OrgId != ctx.OrgId)
            return Result<(PaymentDetails, bool)>.Fail(Errors.NotFound("invoice", invoiceId.ToString()));
        var payCase = await cases.GetAsync(invoice.CaseId, ct);
        var branchDenialPay = BranchScope.RequireBranchAccess(ctx, payCase?.BranchId);
        if (branchDenialPay is not null) return Result<(PaymentDetails, bool)>.Fail(branchDenialPay);

        if (replay is not null)
        {
            // Same key, different invoice: a crossed or retried request must never
            // report another invoice's payment as this invoice's success.
            if (replay.InvoiceId != invoiceId)
                return Result<(PaymentDetails, bool)>.Fail(Errors.Conflict(
                    "This idempotency key was already used for another invoice."));
            if (replay.Amount != amount)
                return Result<(PaymentDetails, bool)>.Fail(Errors.Validation(
                    "This idempotency key was already used for a different amount."));
            // Same key must mean the same payment: a reused key with different
            // method/reference is a crossed/retried request, never a replay (409).
            if (!string.Equals(replay.Method, method, StringComparison.Ordinal) ||
                !string.Equals(replay.Reference, reference, StringComparison.Ordinal))
                return Result<(PaymentDetails, bool)>.Fail(Errors.Conflict(
                    "This idempotency key was already used with different payment details."));
            return Result<(PaymentDetails, bool)>.Ok((ToPaymentDetails(replay), true));
        }

        if (invoice.Status != InvoiceStatus.Issued && invoice.Status != InvoiceStatus.PartiallyPaid)
            return Result<(PaymentDetails, bool)>.Fail(Errors.Conflict(
                $"Payments require an issued invoice (current: {invoice.Status})."));
        // Payments live on the currency's minor-unit grid: a 0.006 USD payment is
        // below the minimum unit and 10.005 is not a whole multiple of 0.01.
        var amountError = FinanceMoney.CheckPaymentAmount(amount, invoice.Currency);
        if (amountError is not null)
            return Result<(PaymentDetails, bool)>.Fail(Errors.Validation(amountError));

        var paid = await PaidTotalAsync(ctx.OrgId, invoiceId, ct);
        // Validate against the projected money view: the total the user sees is
        // quantized to the currency's minor unit, so the payment that covers it
        // must be accepted (a 99.996 total is shown and settled as 100.00).
        var totalView = FinanceMoney.RoundToMinorUnit(invoice.Total, invoice.Currency);
        var paidView = FinanceMoney.RoundToMinorUnit(paid, invoice.Currency);
        var balance = Math.Max(0m, totalView - paidView);
        // A4: overpayment is rejected outright — never silently credited.
        if (amount > balance)
            return Result<(PaymentDetails, bool)>.Fail(Errors.Validation(
                $"Payment of {amount:0.00} {invoice.Currency} exceeds the outstanding balance of {balance:0.00} {invoice.Currency}."));

        var payment = new Payment
        {
            OrgId = ctx.OrgId,
            InvoiceId = invoice.InvoiceId,
            Amount = amount,
            Currency = invoice.Currency,
            Method = method,
            Reference = reference,
            IdempotencyKey = idempotencyKey,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await payments.AddAsync(payment, ct);
        // A10: touch the invoice so concurrent payments serialize on RowVersion (A7 derive below).
        invoice.UpdatedAtUtc = clock.UtcNow;
        var paidAfterView = FinanceMoney.RoundToMinorUnit(paid + amount, invoice.Currency);
        if (Math.Max(0m, totalView - paidAfterView) <= 0m) invoice.Status = InvoiceStatus.Paid;
        else if (invoice.Status == InvoiceStatus.Issued) invoice.Status = InvoiceStatus.PartiallyPaid;
        await invoices.UpdateAsync(invoice, ct);

        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            // Either a parallel payment won the race, or this key landed twice (unique index).
            // Re-read: a replayed key returns the original; anything else is a real conflict.
            if (idempotencyKey is not null)
            {
                var raced = await payments.FindByIdempotencyKeyAsync(ctx.OrgId, idempotencyKey, ct);
                if (raced is not null)
                {
                    if (raced.InvoiceId != invoiceId)
                        return Result<(PaymentDetails, bool)>.Fail(Errors.Conflict(
                            "This idempotency key was already used for another invoice."));
                    if (raced.Amount != amount)
                        return Result<(PaymentDetails, bool)>.Fail(Errors.Validation(
                            "This idempotency key was already used for a different amount."));
                    if (!string.Equals(raced.Method, method, StringComparison.Ordinal) ||
                        !string.Equals(raced.Reference, reference, StringComparison.Ordinal))
                        return Result<(PaymentDetails, bool)>.Fail(Errors.Conflict(
                            "This idempotency key was already used with different payment details."));
                    return Result<(PaymentDetails, bool)>.Ok((ToPaymentDetails(raced), true));
                }
            }
            return Result<(PaymentDetails, bool)>.Fail(Errors.Conflict(
                "A concurrent payment changed this invoice; refresh the balance and retry."));
        }

        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "payment.recorded",
            "payment", payment.PaymentId.ToString(), "success",
            detail: $"{amount:0.00} {invoice.Currency} → {invoice.InvoiceNumber}", ct: ct);
        return Result<(PaymentDetails, bool)>.Ok((ToPaymentDetails(payment), false));
    }

    public async Task<Result<ClinicStatement>> StatementAsync(
        MembershipContext ctx, Guid clinicId, CancellationToken ct = default)
    {
        if (!ctx.Has("finance.read")) return Result<ClinicStatement>.Fail(Errors.Forbidden());
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<ClinicStatement>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        // All invoices, newest first (cap 500: statements are point-in-time reads;
        // clinics above that need date-bounded statements — recorded, not silently cut).
        var scopedBranch = BranchScope.IsScoped(ctx) ? ctx.BranchId : null;
        var result = await invoices.SearchAsync(ctx.OrgId, null, clinicId, null, 1, 500, ct, branchId: scopedBranch);
        var lines = new List<StatementLine>();
        foreach (var invoice in result.Items.OrderByDescending(i => i.CreatedAtUtc))
        {
            var paidRows = await payments.ListByInvoiceAsync(ctx.OrgId, invoice.InvoiceId, ct);
            decimal paid = 0m;
            foreach (var payment in paidRows) paid += payment.Amount;
            var money = MoneyView(invoice, paid);
            lines.Add(new StatementLine(
                invoice.InvoiceId, invoice.InvoiceNumber, invoice.CaseId,
                invoice.Status.ToString(), invoice.Currency, money.Total, money.Paid,
                money.Balance, invoice.DueDate, invoice.IssuedAtUtc, invoice.CreatedAtUtc));
        }
        // Outstanding = live receivables only (drafts are not owed, cancelled/paid are settled).
        // Currency keys are normalized to upper-invariant: stored currencies are already
        // upper (catalog forces it), but grouping stays case-insensitive so a mixed-case
        // legacy row can never split one currency into two buckets/totals.
        var totals = lines
            .Where(l => l.Status is "Issued" or "PartiallyPaid")
            .GroupBy(l => l.Currency.ToUpperInvariant())
            .Select(g => new StatementTotal(g.Key, g.Sum(l => l.Total), g.Sum(l => l.Paid), g.Sum(l => l.Balance)))
            .ToList();
        return Result<ClinicStatement>.Ok(new ClinicStatement(
            clinicId, clinic.Name, clock.UtcNow, lines, totals, result.Total > lines.Count));
    }

    public async Task<Result<CashForecast>> ForecastAsync(
        MembershipContext ctx, DateOnly? from, DateOnly? to, Guid? clinicId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("finance.read")) return Result<CashForecast>.Fail(Errors.Forbidden());
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var start = from ?? today;
        var end = to ?? today.AddDays(30);
        if (start > end)
            return Result<CashForecast>.Fail(Errors.Validation("Forecast start must not be after end."));
        if (end.DayNumber - start.DayNumber > 366)
            return Result<CashForecast>.Fail(Errors.Validation("Forecast period is at most 366 days."));
        string? clinicName = null;
        if (clinicId.HasValue)
        {
            var clinic = await clinics.GetAsync(clinicId.Value, ct);
            if (clinic is null || clinic.OrgId != ctx.OrgId)
                return Result<CashForecast>.Fail(Errors.NotFound("clinic", clinicId.Value.ToString()));
            clinicName = clinic.Name;
        }
        // Bounded read (cap 500, same as statements; truncation disclosed, not silent).
        // Currency map keys are case-insensitive (OrdinalIgnoreCase) and bucket keys are
        // upper-normalized, so mixed-case currency rows collapse into a single bucket per
        // (week, currency) instead of splitting "USD"/"usd" into phantom buckets.
        var forecastBranch = BranchScope.IsScoped(ctx) ? ctx.BranchId : null;
        var result = await invoices.SearchAsync(ctx.OrgId, null, clinicId, null, 1, 500, ct, branchId: forecastBranch);
        var collected = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var overdue = new List<ForecastLine>();
        var buckets = new Dictionary<(DateOnly Week, string Currency), List<ForecastLine>>();
        var eligibleByCurrency = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var undatedByCurrency = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var invoice in result.Items)
        {
            var paidRows = await payments.ListByInvoiceAsync(ctx.OrgId, invoice.InvoiceId, ct);
            decimal paid = 0m;
            foreach (var payment in paidRows)
            {
                paid += payment.Amount;
                var day = DateOnly.FromDateTime(payment.CreatedAtUtc.UtcDateTime);
                if (day >= start && day <= end)
                    collected[NormalizeCurrency(payment.Currency)] =
                        collected.GetValueOrDefault(NormalizeCurrency(payment.Currency)) + payment.Amount;
            }
            var balance = MoneyView(invoice, paid).Balance;
            if (invoice.Status is not (InvoiceStatus.Issued or InvoiceStatus.PartiallyPaid) || balance <= 0)
                continue;
            var currencyKey = NormalizeCurrency(invoice.Currency);
            eligibleByCurrency[currencyKey] =
                eligibleByCurrency.GetValueOrDefault(currencyKey) + balance;
            var clinicRow = await clinics.GetAsync(invoice.ClinicId, ct);
            var line = new ForecastLine(invoice.InvoiceId, invoice.InvoiceNumber,
                invoice.CaseId, invoice.ClinicId, clinicRow?.Name ?? "?", invoice.DueDate, balance,
                invoice.Status.ToString(), currencyKey);
            if (!invoice.DueDate.HasValue)
            {
                undatedByCurrency[currencyKey] =
                    undatedByCurrency.GetValueOrDefault(currencyKey) + balance;
                continue;
            }
            if (invoice.DueDate.Value < today)
            {
                overdue.Add(line);
                continue;
            }
            if (invoice.DueDate.Value < start || invoice.DueDate.Value > end)
                continue;
            // Monday-start buckets (DayOfWeek Sunday=0 → offset (dow+6)%7).
            var week = invoice.DueDate.Value.AddDays(-(((int)invoice.DueDate.Value.DayOfWeek + 6) % 7));
            var key = (week, currencyKey);
            if (!buckets.TryGetValue(key, out var list))
                buckets[key] = list = [];
            list.Add(line);
        }
        var currencies = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in collected.Keys) currencies.Add(c);
        foreach (var c in eligibleByCurrency.Keys) currencies.Add(c);
        var totals = new List<ForecastTotals>();
        foreach (var currency in currencies)
        {
            var expected = buckets.Where(b => string.Equals(b.Key.Currency, currency, StringComparison.OrdinalIgnoreCase)).Sum(b => b.Value.Sum(l => l.Balance));
            totals.Add(new ForecastTotals(currency.ToUpperInvariant(),
                collected.GetValueOrDefault(currency),
                overdue.Where(o => string.Equals(o.Currency, currency, StringComparison.OrdinalIgnoreCase)).Sum(o => o.Balance),
                expected,
                undatedByCurrency.GetValueOrDefault(currency),
                eligibleByCurrency.GetValueOrDefault(currency)));
        }
        var orderedBuckets = buckets
            .OrderBy(b => b.Key.Week).ThenBy(b => b.Key.Currency, StringComparer.OrdinalIgnoreCase)
            .Select(b => new ForecastBucket(b.Key.Week, b.Key.Currency,
                b.Value.Sum(l => l.Balance),
                b.Value.OrderBy(l => l.DueDate).ThenBy(l => l.InvoiceNumber).ToList()))
            .ToList();
        var orderedOverdue = overdue
            .OrderBy(o => o.DueDate).ThenBy(o => o.InvoiceNumber)
            .ToList();
        return Result<CashForecast>.Ok(new CashForecast(
            start, end, clinicId, clinicName, clock.UtcNow, totals,
            orderedBuckets, orderedOverdue, result.Total > result.Items.Count));
    }

    public async Task<Result<InvoiceDetails>> GetAsync(
        MembershipContext ctx, Guid invoiceId, CancellationToken ct = default)
    {
        if (!ctx.Has("finance.read")) return Result<InvoiceDetails>.Fail(Errors.Forbidden());
        var invoice = await invoices.GetAsync(invoiceId, ct);
        if (invoice is null || invoice.OrgId != ctx.OrgId)
            return Result<InvoiceDetails>.Fail(Errors.NotFound("invoice", invoiceId.ToString()));
        var readCase = await cases.GetAsync(invoice.CaseId, ct);
        if (!BranchScope.CanAccess(ctx, readCase?.BranchId))
            return Result<InvoiceDetails>.Fail(Errors.NotFound("invoice", invoiceId.ToString()));
        return Result<InvoiceDetails>.Ok(await ToDetailsAsync(ctx.OrgId, invoice, ct));
    }

    public async Task<Result<(IReadOnlyList<InvoiceSummary> Items, int Total)>> SearchAsync(
        MembershipContext ctx, Guid? caseId, Guid? clinicId, string? status,
        int page, int pageSize, CancellationToken ct = default, string? number = null, Guid? branchId = null)
    {
        if (!ctx.Has("finance.read")) return Result<(IReadOnlyList<InvoiceSummary>, int)>.Fail(Errors.Forbidden());
        var branchDenial = BranchScope.ResolveBranchFilter(ctx, branchId, out var effectiveBranch);
        if (branchDenial is not null) return Result<(IReadOnlyList<InvoiceSummary>, int)>.Fail(branchDenial);
        if (caseId.HasValue)
        {
            var kase = await cases.GetAsync(caseId.Value, ct);
            if (kase is null || kase.OrgId != ctx.OrgId)
                return Result<(IReadOnlyList<InvoiceSummary>, int)>.Fail(Errors.NotFound("case", caseId.Value.ToString()));
        }
        if (clinicId.HasValue)
        {
            var clinic = await clinics.GetAsync(clinicId.Value, ct);
            if (clinic is null || clinic.OrgId != ctx.OrgId)
                return Result<(IReadOnlyList<InvoiceSummary>, int)>.Fail(Errors.NotFound("clinic", clinicId.Value.ToString()));
        }
        InvoiceStatus? parsed = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<InvoiceStatus>(status, ignoreCase: true, out var st))
                return Result<(IReadOnlyList<InvoiceSummary>, int)>.Fail(Errors.Validation(
                    "Status must be Draft, Issued, PartiallyPaid, Paid, or Cancelled."));
            parsed = st;
        }
        var num = (number ?? string.Empty).Trim();
        if (num.Length > 50)
            return Result<(IReadOnlyList<InvoiceSummary>, int)>.Fail(Errors.Validation(
                "Invoice number search must be 50 characters or fewer."));
        var result = await invoices.SearchAsync(ctx.OrgId, caseId, clinicId, parsed?.ToString(),
            page <= 0 ? 1 : page, pageSize is < 1 or > 200 ? 50 : pageSize, ct,
            string.IsNullOrEmpty(num) ? null : num, effectiveBranch);
        var items = new List<InvoiceSummary>();
        foreach (var invoice in result.Items)
            items.Add(await ToSummaryAsync(ctx.OrgId, invoice, ct));
        return Result<(IReadOnlyList<InvoiceSummary>, int)>.Ok((items, result.Total));
    }

    private async Task<decimal> PaidTotalAsync(Guid orgId, Guid invoiceId, CancellationToken ct)
    {
        var rows = await payments.ListByInvoiceAsync(orgId, invoiceId, ct);
        decimal total = 0m;
        foreach (var payment in rows) total += payment.Amount;
        return total;
    }

    private async Task<InvoiceDetails> ToDetailsAsync(Guid orgId, Invoice invoice, CancellationToken ct)
    {
        var kase = await cases.GetAsync(invoice.CaseId, ct);
        var clinic = await clinics.GetAsync(invoice.ClinicId, ct);
        var rows = await invoiceLines.ListByInvoiceAsync(orgId, invoice.InvoiceId, ct);
        var paidRows = await payments.ListByInvoiceAsync(orgId, invoice.InvoiceId, ct);
        decimal paid = 0m;
        foreach (var payment in paidRows) paid += payment.Amount;
        var money = MoneyView(invoice, paid);
        return new InvoiceDetails(
            invoice.InvoiceId, invoice.InvoiceNumber, invoice.CaseId, kase?.CaseNumber ?? "?",
            invoice.ClinicId, clinic?.Name ?? "?", invoice.Currency,
            money.Subtotal, money.Discount, money.Total,
            money.Paid, money.Balance, invoice.Status.ToString(),
            invoice.IssuedAtUtc, invoice.DueDate, invoice.CancelReason,
            rows.Select(l => new InvoiceLineDetails(
                l.InvoiceLineId, l.CaseLineId, l.Description, l.Quantity, l.UnitPrice, l.LineTotal)).ToList(),
            paidRows.Select(ToPaymentDetails).ToList(),
            invoice.CreatedAtUtc);
    }

    private async Task<InvoiceSummary> ToSummaryAsync(Guid orgId, Invoice invoice, CancellationToken ct)
    {
        var kase = await cases.GetAsync(invoice.CaseId, ct);
        var clinic = await clinics.GetAsync(invoice.ClinicId, ct);
        var paid = await PaidTotalAsync(orgId, invoice.InvoiceId, ct);
        var money = MoneyView(invoice, paid);
        return new InvoiceSummary(
            invoice.InvoiceId, invoice.InvoiceNumber, invoice.CaseId, kase?.CaseNumber ?? "?",
            invoice.ClinicId, clinic?.Name ?? "?", invoice.Currency,
            money.Total, money.Paid, money.Balance, invoice.Status.ToString(),
            invoice.CreatedAtUtc);
    }

    /// <summary>Consistent money projection for every read model. A cancelled invoice
    /// keeps its totals as history but owes nothing; all figures are quantized to the
    /// currency's minor unit so displayed totals and payable balances agree.</summary>
    private static (decimal Subtotal, decimal Discount, decimal Total, decimal Paid, decimal Balance)
        MoneyView(Invoice invoice, decimal paid)
    {
        var subtotal = FinanceMoney.RoundToMinorUnit(invoice.Subtotal, invoice.Currency);
        var discount = FinanceMoney.RoundToMinorUnit(invoice.DiscountAmount, invoice.Currency);
        var total = FinanceMoney.RoundToMinorUnit(invoice.Total, invoice.Currency);
        var paidView = FinanceMoney.RoundToMinorUnit(paid, invoice.Currency);
        var balance = invoice.Status == InvoiceStatus.Cancelled
            ? 0m
            : Math.Max(0m, total - paidView);
        return (subtotal, discount, total, paidView, balance);
    }

    /// <summary>Data-only line composition (catalog name · tooth · shade) so the stored
    /// description carries no English connective words and renders unchanged in every UI
    /// locale and in the invoice PDF. Historical rows are never rewritten.</summary>
    private static string ComposeLineDescription(string? name, string? tooth, string? shade)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(name)) parts.Add(name.Trim());
        if (!string.IsNullOrWhiteSpace(tooth)) parts.Add(tooth.Trim());
        if (!string.IsNullOrWhiteSpace(shade)) parts.Add(shade.Trim());
        return parts.Count == 0 ? "?" : string.Join(" · ", parts);
    }

    private static PaymentDetails ToPaymentDetails(Payment payment) => new(
        payment.PaymentId, payment.Amount, payment.Currency, payment.Method, payment.Reference,
        payment.CreatedByMembershipId, payment.CreatedAtUtc);

    private async Task<string> NextInvoiceNumberAsync(Guid orgId, CancellationToken ct, bool retry = false)
    {
        var prefix = $"INV-{clock.UtcNow:yyyy}-";
        var seq = await invoices.CountForNumberPrefixAsync(orgId, prefix, ct) + (retry ? 2 : 1);
        var candidate = $"{prefix}{seq:D4}";
        return await invoices.NumberExistsAsync(orgId, candidate, ct)
            ? $"{prefix}{seq + 1:D4}"
            : candidate;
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

    private static string? BlankToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string NormalizeCurrency(string? value) =>
        (value ?? string.Empty).Trim().ToUpperInvariant();

    // Scale lives in bits 16-23 of decimal.GetBits()[3]; storage is decimal(19,4).
    // Rejects sub-tick precision that SQL Server would otherwise silently round.
    private static bool HasExcessScale(decimal value) =>
        ((decimal.GetBits(value)[3] >> 16) & 0xFF) > 4;
}
