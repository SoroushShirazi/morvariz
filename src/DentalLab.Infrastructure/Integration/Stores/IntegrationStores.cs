// Batch86: integration stores (thin EF wrappers; rules live in the services).

using DentalLab.Application.Integration.Ports;
using DentalLab.Domain.Integration;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Integration.Stores;

public sealed class ExternalSystemStore(OperationsDbContext db) : IExternalSystemStore
{
    public Task<ExternalSystem?> GetAsync(Guid connectorId, CancellationToken ct = default) =>
        db.ExternalSystems.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.ConnectorId == connectorId, ct);

    public Task<ExternalSystem?> GetByNameAsync(Guid orgId, string name, CancellationToken ct = default) =>
        db.ExternalSystems.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.OrgId == orgId && s.Name == name, ct);

    public Task<List<ExternalSystem>> SearchAsync(Guid orgId, string? query, ExternalSystemCategory? category,
        ConnectorStatus? status, int cap, CancellationToken ct = default)
    {
        var q = db.ExternalSystems.IgnoreQueryFilters().AsNoTracking().Where(s => s.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            q = q.Where(s => s.Name.Contains(needle) || (s.Vendor != null && s.Vendor.Contains(needle)));
        }
        if (category.HasValue) q = q.Where(s => s.Category == category.Value);
        if (status.HasValue) q = q.Where(s => s.Status == status.Value);
        return q.OrderBy(s => s.Name).ThenBy(s => s.CreatedAtUtc).Take(cap).ToListAsync(ct);
    }

    public Task AddAsync(ExternalSystem system, CancellationToken ct = default)
    {
        db.ExternalSystems.Add(system);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(ExternalSystem system, CancellationToken ct = default)
    {
        if (db.Entry(system).State == EntityState.Detached) db.ExternalSystems.Update(system);
        return Task.CompletedTask;
    }
}

public sealed class ExchangePackageStore(OperationsDbContext db) : IExchangePackageStore
{
    public Task<ExchangePackage?> GetAsync(Guid packageId, CancellationToken ct = default) =>
        db.ExchangePackages.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.PackageId == packageId, ct);

    public Task<List<ExchangePackage>> ListForCaseAsync(Guid orgId, Guid caseId, int cap, CancellationToken ct = default) =>
        db.ExchangePackages.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId && p.CaseId == caseId)
            .OrderByDescending(p => p.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task<List<ExchangePackage>> ListRecentAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.ExchangePackages.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId)
            .OrderByDescending(p => p.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddAsync(ExchangePackage package, CancellationToken ct = default)
    {
        db.ExchangePackages.Add(package);
        return Task.CompletedTask;
    }
}

public sealed class IntegrationJobStore(OperationsDbContext db) : IIntegrationJobStore
{
    public Task<IntegrationJob?> GetAsync(Guid jobId, CancellationToken ct = default) =>
        db.IntegrationJobs.IgnoreQueryFilters().FirstOrDefaultAsync(j => j.JobId == jobId, ct);

    public Task<IntegrationJob?> GetByKeyAsync(Guid orgId, string idempotencyKey, CancellationToken ct = default) =>
        db.IntegrationJobs.IgnoreQueryFilters()
            .FirstOrDefaultAsync(j => j.OrgId == orgId && j.IdempotencyKey == idempotencyKey, ct);

    public Task<List<IntegrationJob>> ListForConnectorAsync(Guid orgId, Guid connectorId, int cap, CancellationToken ct = default) =>
        db.IntegrationJobs.IgnoreQueryFilters().AsNoTracking()
            .Where(j => j.OrgId == orgId && j.ConnectorId == connectorId)
            .OrderByDescending(j => j.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task<List<IntegrationJob>> ListRecentAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.IntegrationJobs.IgnoreQueryFilters().AsNoTracking()
            .Where(j => j.OrgId == orgId)
            .OrderByDescending(j => j.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddAsync(IntegrationJob job, CancellationToken ct = default)
    {
        db.IntegrationJobs.Add(job);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(IntegrationJob job, CancellationToken ct = default)
    {
        if (db.Entry(job).State == EntityState.Detached) db.IntegrationJobs.Update(job);
        return Task.CompletedTask;
    }
}
