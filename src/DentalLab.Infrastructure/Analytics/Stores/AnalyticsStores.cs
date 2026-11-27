// Batch94: analytics stores (thin EF wrappers; rules live in services).

using DentalLab.Application.Analytics.Ports;
using DentalLab.Domain.Analytics;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Analytics.Stores;

public sealed class SavedReportStore(OperationsDbContext db) : ISavedReportStore
{
    public Task<SavedReport?> GetAsync(Guid reportId, CancellationToken ct = default) =>
        db.SavedReports.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.ReportId == reportId, ct);

    public Task<List<SavedReport>> ListForOwnerAsync(Guid orgId, Guid ownerMembershipId, CancellationToken ct = default) =>
        db.SavedReports.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.OwnerMembershipId == ownerMembershipId)
            .OrderByDescending(r => r.UpdatedAtUtc).ToListAsync(ct);

    public Task<List<SavedReport>> ListVisibleAsync(Guid orgId, Guid membershipId, int cap, CancellationToken ct = default) =>
        db.SavedReports.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && (r.OwnerMembershipId == membershipId || r.IsShared))
            .OrderByDescending(r => r.UpdatedAtUtc).Take(Math.Clamp(cap, 1, 500)).ToListAsync(ct);

    public Task<List<SavedReport>> ListAllAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.SavedReports.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId).OrderByDescending(r => r.UpdatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddAsync(SavedReport row, CancellationToken ct = default)
    {
        db.SavedReports.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(SavedReport row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.SavedReports.Update(row);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(SavedReport row, CancellationToken ct = default)
    {
        db.SavedReports.Remove(row);
        return Task.CompletedTask;
    }
}

// Feature 44: persisted execution artifacts (thin EF wrappers; rules live in services).
public sealed class ReportRunStore(OperationsDbContext db) : IReportRunStore
{
    public Task<ReportRun?> GetAsync(Guid runId, CancellationToken ct = default) =>
        db.ReportRuns.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.RunId == runId, ct);

    public Task<List<ReportRun>> ListForReportAsync(Guid orgId, Guid reportId, int cap, CancellationToken ct = default) =>
        db.ReportRuns.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.ReportId == reportId)
            .OrderByDescending(r => r.CreatedAtUtc).Take(Math.Clamp(cap, 1, 200)).ToListAsync(ct);

    public Task AddAsync(ReportRun row, CancellationToken ct = default)
    {
        db.ReportRuns.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(ReportRun row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.ReportRuns.Update(row);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(ReportRun row, CancellationToken ct = default)
    {
        // Composed services may hold a different tracked instance for the same
        // key; delete that one instead of attaching a duplicate.
        var tracked = db.ChangeTracker.Entries<ReportRun>()
            .FirstOrDefault(e => e.Entity.RunId == row.RunId);
        if (tracked is not null) tracked.State = EntityState.Deleted;
        else db.ReportRuns.Remove(row);
        return Task.CompletedTask;
    }
}

// Feature 44: recurring execution subscriptions.
public sealed class ReportScheduleStore(OperationsDbContext db) : IReportScheduleStore
{
    public Task<ReportSchedule?> GetAsync(Guid scheduleId, CancellationToken ct = default) =>
        db.ReportSchedules.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.ScheduleId == scheduleId, ct);

    public Task<List<ReportSchedule>> ListForReportAsync(Guid orgId, Guid reportId, CancellationToken ct = default) =>
        db.ReportSchedules.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId && s.ReportId == reportId)
            .OrderByDescending(s => s.CreatedAtUtc).ToListAsync(ct);

    public Task<List<ReportSchedule>> ListDueAsync(DateTimeOffset now, int cap, CancellationToken ct = default) =>
        db.ReportSchedules.IgnoreQueryFilters()
            .Where(s => s.Enabled && s.NextRunAtUtc <= now)
            .OrderBy(s => s.NextRunAtUtc).Take(Math.Clamp(cap, 1, 100)).ToListAsync(ct);

    public Task AddAsync(ReportSchedule row, CancellationToken ct = default)
    {
        db.ReportSchedules.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(ReportSchedule row, CancellationToken ct = default)
    {
        // Same-scope double writes (schedule, then re-read + update) stage two
        // instances for one key; reconcile onto the tracked one instead of
        // throwing a tracking conflict (mirrors RemoveAsync below).
        var tracked = db.ChangeTracker.Entries<ReportSchedule>()
            .FirstOrDefault(e => e.Entity.ScheduleId == row.ScheduleId);
        if (tracked is null)
        {
            if (db.Entry(row).State == EntityState.Detached) db.ReportSchedules.Update(row);
        }
        else if (!ReferenceEquals(tracked.Entity, row))
        {
            db.Entry(tracked.Entity).CurrentValues.SetValues(row);
        }
        return Task.CompletedTask;
    }

    public Task RemoveAsync(ReportSchedule row, CancellationToken ct = default)
    {
        var tracked = db.ChangeTracker.Entries<ReportSchedule>()
            .FirstOrDefault(e => e.Entity.ScheduleId == row.ScheduleId);
        if (tracked is not null) tracked.State = EntityState.Deleted;
        else db.ReportSchedules.Remove(row);
        return Task.CompletedTask;
    }

    public Task DetachAsync(ReportSchedule row, CancellationToken ct = default)
    {
        db.Entry(row).State = EntityState.Detached;
        return Task.CompletedTask;
    }
}
