// Feature 45: commercial stores (price book, checkout intents, payments,
// webhook inbox, plan-change requests) and the SQL Server quota lock.

using DentalLab.Application.Saas.Ports;
using DentalLab.Domain.Saas;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Saas.Stores;

public sealed class PlanPriceStore(OperationsDbContext db) : IPlanPriceStore
{
    public Task<List<SaasPlanPrice>> ListAsync(CancellationToken ct = default) =>
        db.SaasPlanPrices.IgnoreQueryFilters().AsNoTracking()
            .OrderBy(p => p.PlanCode).ThenBy(p => p.Interval).ThenBy(p => p.Currency)
            .ThenByDescending(p => p.EffectiveFromUtc).ThenByDescending(p => p.CreatedAtUtc).ToListAsync(ct);

    public Task<List<SaasPlanPrice>> ListByPlanAsync(string planCode, CancellationToken ct = default) =>
        db.SaasPlanPrices.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.PlanCode == planCode)
            .OrderBy(p => p.Interval).ThenBy(p => p.Currency)
            .ThenByDescending(p => p.EffectiveFromUtc).ThenByDescending(p => p.CreatedAtUtc).ToListAsync(ct);

    public Task<SaasPlanPrice?> FindEffectiveAsync(
        string planCode, string interval, string currency, DateTimeOffset atUtc, CancellationToken ct = default) =>
        db.SaasPlanPrices.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.PlanCode == planCode && p.Interval == interval && p.Currency == currency
                && p.EffectiveFromUtc <= atUtc && (p.EffectiveToUtc == null || p.EffectiveToUtc > atUtc))
            .OrderByDescending(p => p.EffectiveFromUtc)
            .ThenByDescending(p => p.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);

    public Task<SaasPlanPrice?> GetAsync(Guid priceId, CancellationToken ct = default) =>
        db.SaasPlanPrices.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.PriceId == priceId, ct);

    public Task AddAsync(SaasPlanPrice row, CancellationToken ct = default)
    {
        db.SaasPlanPrices.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(SaasPlanPrice row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.SaasPlanPrices.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class SaasBillingIntentStore(OperationsDbContext db) : ISaasBillingIntentStore
{
    public Task<SaasBillingIntent?> GetAsync(Guid checkoutId, CancellationToken ct = default) =>
        db.SaasBillingIntents.IgnoreQueryFilters().FirstOrDefaultAsync(i => i.CheckoutId == checkoutId, ct);

    public Task<List<SaasBillingIntent>> ListByOrgAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.SaasBillingIntents.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId)
            .OrderByDescending(i => i.CreatedAtUtc).Take(Math.Clamp(cap, 1, 200)).ToListAsync(ct);

    public Task AddAsync(SaasBillingIntent row, CancellationToken ct = default)
    {
        db.SaasBillingIntents.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(SaasBillingIntent row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.SaasBillingIntents.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class SaasPaymentStore(OperationsDbContext db) : ISaasPaymentStore
{
    public Task<List<SaasPaymentRecord>> ListByOrgAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.SaasPayments.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId)
            .OrderByDescending(p => p.OccurredAtUtc).Take(Math.Clamp(cap, 1, 500)).ToListAsync(ct);

    public Task<List<SaasPaymentRecord>> ListAllAsync(int cap, CancellationToken ct = default) =>
        db.SaasPayments.IgnoreQueryFilters().AsNoTracking()
            .OrderByDescending(p => p.OccurredAtUtc).Take(Math.Clamp(cap, 1, 2000)).ToListAsync(ct);

    public Task<SaasPaymentRecord?> FindByProviderPaymentIdAsync(
        string provider, string providerPaymentId, CancellationToken ct = default) =>
        db.SaasPayments.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Provider == provider && p.ProviderPaymentId == providerPaymentId, ct);

    public Task AddAsync(SaasPaymentRecord row, CancellationToken ct = default)
    {
        db.SaasPayments.Add(row);
        return Task.CompletedTask;
    }
}

public sealed class SaasBillingEventStore(OperationsDbContext db) : ISaasBillingEventStore
{
    public Task<SaasBillingEvent?> GetAsync(string provider, string providerEventId, CancellationToken ct = default) =>
        db.SaasBillingEvents.IgnoreQueryFilters()
            .FirstOrDefaultAsync(e => e.Provider == provider && e.ProviderEventId == providerEventId, ct);

    public Task AddAsync(SaasBillingEvent row, CancellationToken ct = default)
    {
        db.SaasBillingEvents.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(SaasBillingEvent row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.SaasBillingEvents.Update(row);
        return Task.CompletedTask;
    }

    public Task<List<SaasBillingEvent>> ListRecentAsync(int cap, CancellationToken ct = default) =>
        db.SaasBillingEvents.IgnoreQueryFilters().AsNoTracking()
            .OrderByDescending(e => e.ReceivedAtUtc).Take(Math.Clamp(cap, 1, 200)).ToListAsync(ct);
}

public sealed class SaasPlanChangeStore(OperationsDbContext db) : ISaasPlanChangeStore
{
    public Task<SaasPlanChangeRequest?> GetAsync(Guid requestId, CancellationToken ct = default) =>
        db.SaasPlanChangeRequests.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.RequestId == requestId, ct);

    public Task<List<SaasPlanChangeRequest>> ListByOrgAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.SaasPlanChangeRequests.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId)
            .OrderByDescending(r => r.RequestedAtUtc).Take(Math.Clamp(cap, 1, 200)).ToListAsync(ct);

    public Task<List<SaasPlanChangeRequest>> ListPendingAsync(int cap, CancellationToken ct = default) =>
        db.SaasPlanChangeRequests.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.Status == SaasPlanChangeStatus.Pending)
            .OrderBy(r => r.RequestedAtUtc).Take(Math.Clamp(cap, 1, 500)).ToListAsync(ct);

    public Task<List<SaasPlanChangeRequest>> ListApprovedPeriodEndAsync(int cap, CancellationToken ct = default) =>
        db.SaasPlanChangeRequests.IgnoreQueryFilters()
            .Where(r => r.Status == SaasPlanChangeStatus.Approved
                && r.EffectiveMode == SaasPlanChangeEffective.PeriodEnd
                && r.AppliedRevision == null)
            .OrderBy(r => r.RequestedAtUtc).Take(Math.Clamp(cap, 1, 500)).ToListAsync(ct);

    public Task AddAsync(SaasPlanChangeRequest row, CancellationToken ct = default)
    {
        db.SaasPlanChangeRequests.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(SaasPlanChangeRequest row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.SaasPlanChangeRequests.Update(row);
        return Task.CompletedTask;
    }
}

/// <summary>Transaction-owned app lock (sp_getapplock). Serializes quota
/// check + insert per organization; released by commit/rollback.</summary>
public sealed class SaasQuotaLockStore(OperationsDbContext db) : ISaasQuotaLockStore
{
    public async Task AcquireAsync(Guid orgId, CancellationToken ct = default)
    {
        var resource = $"saas-quota:{orgId:N}";
        // sp_getapplock returns 0/1 on success and a negative code on timeout,
        // deadlock or error. The batch MUST throw on a negative code; otherwise
        // the guard would silently run without serializing concurrent creates.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"DECLARE @r int; EXEC @r = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000; IF @r < 0 THROW 50001, 'saas quota lock not acquired', 1;", ct);
    }
}
