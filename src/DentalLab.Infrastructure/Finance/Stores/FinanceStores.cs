// FIN-1: finance store implementations (thin EF wrappers; guards live in FinanceService).
// Reads use IgnoreQueryFilters + explicit org checks (defense in depth, M04 convention).

using DentalLab.Application.Finance.Ports;
using DentalLab.Domain.Finance;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Finance.Stores;

public sealed class InvoiceStore(OperationsDbContext db) : IInvoiceStore
{
    public async Task<Invoice?> GetAsync(Guid invoiceId, CancellationToken ct = default) =>
        await db.Invoices.IgnoreQueryFilters().SingleOrDefaultAsync(i => i.InvoiceId == invoiceId, ct);

    public async Task<InvoicePage> SearchAsync(Guid orgId, Guid? caseId, Guid? clinicId, string? status,
        int page, int pageSize, CancellationToken ct = default, string? number = null, Guid? branchId = null)
    {
        var query = db.Invoices.IgnoreQueryFilters().AsNoTracking().Where(i => i.OrgId == orgId);
        if (caseId.HasValue) query = query.Where(i => i.CaseId == caseId.Value);
        if (clinicId.HasValue) query = query.Where(i => i.ClinicId == clinicId.Value);
        if (status is not null) query = query.Where(i => i.Status.ToString() == status);
        if (!string.IsNullOrWhiteSpace(number))
        {
            var needle = number.Trim();
            query = query.Where(i => i.InvoiceNumber.Contains(needle));
        }
        if (branchId.HasValue) query = query.Where(i =>
            db.Cases.IgnoreQueryFilters().Any(c => c.CaseId == i.CaseId && c.BranchId == branchId.Value));
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(i => i.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new InvoicePage(items, total);
    }

    public async Task<InvoicePage> SearchPortalAsync(Guid orgId, Guid clinicId, Guid? caseId, string? status,
        int page, int pageSize, CancellationToken ct = default)
    {
        var query = db.Invoices.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId && i.ClinicId == clinicId && i.Status != InvoiceStatus.Draft);
        if (caseId.HasValue) query = query.Where(i => i.CaseId == caseId.Value);
        if (status is not null)
        {
            if (string.Equals(status, "outstanding", StringComparison.OrdinalIgnoreCase))
                query = query.Where(i => i.Status == InvoiceStatus.Issued || i.Status == InvoiceStatus.PartiallyPaid);
            else
                query = query.Where(i => i.Status.ToString() == status);
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(i => i.IssuedAtUtc ?? i.CreatedAtUtc)
            .ThenByDescending(i => i.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new InvoicePage(items, total);
    }

    public async Task<List<Invoice>> ListOutstandingByClinicAsync(
        Guid orgId, Guid clinicId, CancellationToken ct = default) =>
        await db.Invoices.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId && i.ClinicId == clinicId
                && (i.Status == InvoiceStatus.Issued || i.Status == InvoiceStatus.PartiallyPaid))
            .ToListAsync(ct);

    public async Task<int> CountForNumberPrefixAsync(Guid orgId, string prefix, CancellationToken ct = default) =>
        await db.Invoices.IgnoreQueryFilters().AsNoTracking().CountAsync(i => i.OrgId == orgId && i.InvoiceNumber.StartsWith(prefix), ct);

    public async Task<bool> NumberExistsAsync(Guid orgId, string invoiceNumber, CancellationToken ct = default) =>
        await db.Invoices.IgnoreQueryFilters().AsNoTracking().AnyAsync(i => i.OrgId == orgId && i.InvoiceNumber == invoiceNumber, ct);

    public async Task<Invoice?> FindActiveByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        await db.Invoices.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(
            i => i.OrgId == orgId && i.CaseId == caseId && i.Status != InvoiceStatus.Cancelled, ct);

    public async Task<Invoice?> FindByIdempotencyKeyAsync(Guid orgId, string key, CancellationToken ct = default) =>
        await db.Invoices.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(
            i => i.OrgId == orgId && i.IdempotencyKey == key, ct);

    public async Task AddAsync(Invoice invoice, CancellationToken ct = default) =>
        await db.Invoices.AddAsync(invoice, ct);

    public Task UpdateAsync(Invoice invoice, CancellationToken ct = default)
    {
        var tracked = db.Invoices.Local.FirstOrDefault(x => x.InvoiceId == invoice.InvoiceId);
        if (tracked is not null && !ReferenceEquals(tracked, invoice))
            db.Entry(tracked).CurrentValues.SetValues(invoice);
        else if (db.Entry(invoice).State == EntityState.Detached)
            db.Invoices.Update(invoice);
        return Task.CompletedTask;
    }
}

public sealed class InvoiceLineStore(OperationsDbContext db) : IInvoiceLineStore
{
    public async Task<List<InvoiceLine>> ListByInvoiceAsync(Guid orgId, Guid invoiceId, CancellationToken ct = default) =>
        await db.InvoiceLines.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && l.InvoiceId == invoiceId)
            .OrderBy(l => l.CreatedAtUtc).ToListAsync(ct);

    public async Task AddAsync(InvoiceLine line, CancellationToken ct = default) =>
        await db.InvoiceLines.AddAsync(line, ct);
}

public sealed class PaymentStore(OperationsDbContext db) : IPaymentStore
{
    public async Task<Payment?> GetAsync(Guid paymentId, CancellationToken ct = default) =>
        await db.Payments.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(p => p.PaymentId == paymentId, ct);

    public async Task<List<Payment>> ListByInvoiceAsync(Guid orgId, Guid invoiceId, CancellationToken ct = default) =>
        await db.Payments.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId && p.InvoiceId == invoiceId)
            .OrderBy(p => p.CreatedAtUtc).ToListAsync(ct);

    // Case-sensitive (Ordinal) at the app layer: the SQL `=` follows the database
    // collation (default SQL Server CI collations conflate case), so callers must
    // re-compare Method/Reference/Amount with Ordinal after this lookup.
    public async Task<Payment?> FindByIdempotencyKeyAsync(Guid orgId, string key, CancellationToken ct = default) =>
        await db.Payments.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(p => p.OrgId == orgId && p.IdempotencyKey == key, ct);

    public async Task AddAsync(Payment payment, CancellationToken ct = default) =>
        await db.Payments.AddAsync(payment, ct);
}
