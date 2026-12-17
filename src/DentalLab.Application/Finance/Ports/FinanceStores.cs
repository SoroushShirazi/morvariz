// FIN-1: finance ports (Application owns the seams, Infrastructure implements).
// Mutations participate in the caller's unit of work (single DbContext, ADR-0008 M04 amendment).

using DentalLab.Domain.Finance;

namespace DentalLab.Application.Finance.Ports;

public sealed record InvoicePage(IReadOnlyList<Invoice> Items, int Total);

public interface IInvoiceStore
{
    Task<Invoice?> GetAsync(Guid invoiceId, CancellationToken ct = default);
    Task<InvoicePage> SearchAsync(Guid orgId, Guid? caseId, Guid? clinicId, string? status,
        int page, int pageSize, CancellationToken ct = default, string? number = null, Guid? branchId = null);
    /// <summary>Feature 01: clinic-portal invoice list. Draft invoices are
    /// internal working documents and are never returned to the clinic; records
    /// are always scoped to one clinic and one organization.</summary>
    Task<InvoicePage> SearchPortalAsync(Guid orgId, Guid clinicId, Guid? caseId, string? status,
        int page, int pageSize, CancellationToken ct = default);
    /// <summary>Feature 01: outstanding (Issued / PartiallyPaid) invoices for one
    /// clinic, used by the portal dashboard summary.</summary>
    Task<List<Invoice>> ListOutstandingByClinicAsync(Guid orgId, Guid clinicId, CancellationToken ct = default);
    Task<int> CountForNumberPrefixAsync(Guid orgId, string prefix, CancellationToken ct = default);
    Task<bool> NumberExistsAsync(Guid orgId, string invoiceNumber, CancellationToken ct = default);
    Task<Invoice?> FindActiveByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<Invoice?> FindByIdempotencyKeyAsync(Guid orgId, string key, CancellationToken ct = default);
    Task AddAsync(Invoice invoice, CancellationToken ct = default);
    Task UpdateAsync(Invoice invoice, CancellationToken ct = default);
}

public interface IInvoiceLineStore
{
    Task<List<InvoiceLine>> ListByInvoiceAsync(Guid orgId, Guid invoiceId, CancellationToken ct = default);
    Task AddAsync(InvoiceLine line, CancellationToken ct = default);
}

public interface IPaymentStore
{
    Task<Payment?> GetAsync(Guid paymentId, CancellationToken ct = default);
    Task<List<Payment>> ListByInvoiceAsync(Guid orgId, Guid invoiceId, CancellationToken ct = default);
    Task<Payment?> FindByIdempotencyKeyAsync(Guid orgId, string key, CancellationToken ct = default);
    Task AddAsync(Payment payment, CancellationToken ct = default);
}
