// Batch92: governance stores (thin EF wrappers; rules live in services).

using DentalLab.Application.Governance.Ports;
using DentalLab.Domain.Governance;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Governance.Stores;

public sealed class GovernanceScopeStore(OperationsDbContext db) : IGovernanceScopeStore
{
    public Task<GovernanceScope?> GetAsync(Guid orgId, CancellationToken ct = default) =>
        db.GovernanceScopes.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.OrgId == orgId, ct);

    public Task AddAsync(GovernanceScope row, CancellationToken ct = default)
    {
        db.GovernanceScopes.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(GovernanceScope row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.GovernanceScopes.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class RegulatorySourceStore(OperationsDbContext db) : IRegulatorySourceStore
{
    public Task<List<RegulatorySource>> ListAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.RegulatorySources.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId).OrderByDescending(s => s.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddAsync(RegulatorySource row, CancellationToken ct = default)
    {
        db.RegulatorySources.Add(row);
        return Task.CompletedTask;
    }
}

public sealed class RiskStore(OperationsDbContext db) : IRiskStore
{
    public Task<RiskEntry?> GetAsync(Guid riskId, CancellationToken ct = default) =>
        db.RiskEntries.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.RiskId == riskId, ct);

    public Task<List<RiskEntry>> ListAsync(Guid orgId, string? status, int cap, CancellationToken ct = default)
    {
        var q = db.RiskEntries.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId);
        if (status is not null) q = q.Where(r => r.Status == status);
        return q.OrderByDescending(r => r.CreatedAtUtc).Take(cap).ToListAsync(ct);
    }

    public Task AddAsync(RiskEntry row, CancellationToken ct = default)
    {
        db.RiskEntries.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(RiskEntry row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.RiskEntries.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class ChangeStore(OperationsDbContext db) : IChangeStore
{
    public Task<ChangeRecord?> GetAsync(Guid changeId, CancellationToken ct = default) =>
        db.ChangeRecords.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.ChangeId == changeId, ct);

    public Task<List<ChangeRecord>> ListAsync(Guid orgId, string? status, int cap, CancellationToken ct = default)
    {
        var q = db.ChangeRecords.IgnoreQueryFilters().AsNoTracking().Where(c => c.OrgId == orgId);
        if (status is not null) q = q.Where(c => c.Status == status);
        return q.OrderByDescending(c => c.CreatedAtUtc).Take(cap).ToListAsync(ct);
    }

    public Task AddAsync(ChangeRecord row, CancellationToken ct = default)
    {
        db.ChangeRecords.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(ChangeRecord row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.ChangeRecords.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class SecurityControlStore(OperationsDbContext db) : ISecurityControlStore
{
    public Task<List<SecurityControl>> ListAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.SecurityControls.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId).OrderBy(c => c.Area).Take(cap).ToListAsync(ct);

    public Task AddAsync(SecurityControl row, CancellationToken ct = default)
    {
        db.SecurityControls.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(SecurityControl row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.SecurityControls.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class SecurityIncidentStore(OperationsDbContext db) : ISecurityIncidentStore
{
    public Task<SecurityIncident?> GetAsync(Guid incidentId, CancellationToken ct = default) =>
        db.SecurityIncidents.IgnoreQueryFilters().FirstOrDefaultAsync(i => i.IncidentId == incidentId, ct);

    public Task<List<SecurityIncident>> ListAsync(Guid orgId, string? status, int cap, CancellationToken ct = default)
    {
        var q = db.SecurityIncidents.IgnoreQueryFilters().AsNoTracking().Where(i => i.OrgId == orgId);
        if (status is not null) q = q.Where(i => i.Status == status);
        return q.OrderByDescending(i => i.CreatedAtUtc).Take(cap).ToListAsync(ct);
    }

    public Task AddAsync(SecurityIncident row, CancellationToken ct = default)
    {
        db.SecurityIncidents.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(SecurityIncident row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.SecurityIncidents.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class PrivacyDataStore(OperationsDbContext db) : IPrivacyDataStore
{
    public Task<List<PrivacyDataItem>> ListAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.PrivacyDataItems.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId).OrderBy(p => p.Category).Take(cap).ToListAsync(ct);

    public Task AddAsync(PrivacyDataItem row, CancellationToken ct = default)
    {
        db.PrivacyDataItems.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(PrivacyDataItem row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.PrivacyDataItems.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class RetentionPolicyStore(OperationsDbContext db) : IRetentionPolicyStore
{
    public Task<List<RetentionPolicy>> ListAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.RetentionPolicies.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId).OrderBy(p => p.RecordKind).Take(cap).ToListAsync(ct);

    public Task AddAsync(RetentionPolicy row, CancellationToken ct = default)
    {
        db.RetentionPolicies.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(RetentionPolicy row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.RetentionPolicies.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class DataRequestStore(OperationsDbContext db) : IDataRequestStore
{
    public Task<DataRequest?> GetAsync(Guid requestId, CancellationToken ct = default) =>
        db.DataRequests.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.RequestId == requestId, ct);

    public Task<List<DataRequest>> ListAsync(Guid orgId, string? status, int cap, CancellationToken ct = default)
    {
        var q = db.DataRequests.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId);
        if (status is not null) q = q.Where(r => r.Status == status);
        return q.OrderByDescending(r => r.CreatedAtUtc).Take(cap).ToListAsync(ct);
    }

    public Task AddAsync(DataRequest row, CancellationToken ct = default)
    {
        db.DataRequests.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(DataRequest row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.DataRequests.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class InternalReviewStore(OperationsDbContext db) : IInternalReviewStore
{
    public Task<InternalReview?> GetAsync(Guid reviewId, CancellationToken ct = default) =>
        db.InternalReviews.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.ReviewId == reviewId, ct);

    public Task<List<InternalReview>> ListAsync(Guid orgId, string? status, int cap, CancellationToken ct = default)
    {
        var q = db.InternalReviews.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId);
        if (status is not null) q = q.Where(r => r.Status == status);
        return q.OrderByDescending(r => r.CreatedAtUtc).Take(cap).ToListAsync(ct);
    }

    public Task AddAsync(InternalReview row, CancellationToken ct = default)
    {
        db.InternalReviews.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(InternalReview row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.InternalReviews.Update(row);
        return Task.CompletedTask;
    }
}
