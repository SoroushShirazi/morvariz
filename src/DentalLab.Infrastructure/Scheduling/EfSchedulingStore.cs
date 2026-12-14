// Phase 30: EF implementation of the scheduling source and plan store.

using DentalLab.Application.Scheduling;
using DentalLab.Application.Scheduling.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Quality;
using DentalLab.Domain.Scheduling;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Scheduling;

public sealed class EfSchedulingStore(OperationsDbContext db) : ISchedulingStore
{
    public async Task<SchedulingSourceSnapshot> GetSnapshotAsync(
        Guid orgId, Guid? branchId, DateTimeOffset now, CancellationToken ct = default)
    {
        var casesQuery = db.Cases.IgnoreQueryFilters()
            .Where(c => c.OrgId == orgId && c.Status == CaseStatus.Accepted);
        if (branchId is { } branch) casesQuery = casesQuery.Where(c => c.BranchId == branch);

        var rows = await db.ProductionTasks.IgnoreQueryFilters()
            .Where(t => t.OrgId == orgId
                && (t.Status == ProductionTaskStatus.Open || t.Status == ProductionTaskStatus.InProgress))
            .Join(casesQuery, t => t.CaseId, c => c.CaseId, (t, c) => new
            {
                t.TaskId, t.CaseId, c.CaseNumber, t.Title, t.Kind, t.Status, t.Priority,
                t.CreatedAtUtc, TaskDueDate = t.DueDate, CaseDueDate = c.DueDate, t.RequiredSkillId, t.StartedAtUtc, t.CompletedAtUtc
            })
            .ToListAsync(ct);

        var taskIds = rows.Select(r => r.TaskId).ToList();
        var heldTaskIds = await db.QualityHolds.IgnoreQueryFilters()
            .Where(h => h.OrgId == orgId && h.Status == QualityHoldStatus.Active
                && h.ScopeKind == HoldScopeKind.Task && taskIds.Contains(h.ScopeId))
            .Select(h => h.ScopeId).Distinct().ToListAsync(ct);
        var heldCaseIds = await db.QualityHolds.IgnoreQueryFilters()
            .Where(h => h.OrgId == orgId && h.Status == QualityHoldStatus.Active
                && h.ScopeKind == HoldScopeKind.Case)
            .Select(h => h.ScopeId).Distinct().ToListAsync(ct);

        var workcellsQuery = db.Workcells.IgnoreQueryFilters()
            .Where(w => w.OrgId == orgId && w.IsActive);
        if (branchId is not null) workcellsQuery = workcellsQuery.Where(w => w.BranchId == branchId || w.BranchId == null);
        var resources = await workcellsQuery
            .OrderBy(w => w.Name)
            .Select(w => new SchedulingResource(w.WorkcellId, w.Name, w.BranchId))
            .ToListAsync(ct);

        var dependencies = await db.TaskDependencies.IgnoreQueryFilters()
            .Where(d => d.OrgId == orgId && taskIds.Contains(d.TaskId) && taskIds.Contains(d.DependsOnTaskId))
            .Select(d => new SchedulingDependency(d.TaskId, d.DependsOnTaskId))
            .ToListAsync(ct);

        var tasks = rows.Select(r =>
        {
            var due = r.TaskDueDate ?? r.CaseDueDate;
            var dueAt = due is { } d
                ? new DateTimeOffset(d.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero)
                : (DateTimeOffset?)null;
            return new SchedulingTaskInput(
                r.TaskId, r.CaseId, r.CaseNumber, r.Title, r.Kind.ToString(), r.Status.ToString(),
                (int)r.Priority, r.CreatedAtUtc, dueAt, r.RequiredSkillId);
        }).ToList();

        var blocked = new Dictionary<Guid, string>();
        foreach (var row in rows)
        {
            if (heldTaskIds.Contains(row.TaskId) || heldCaseIds.Contains(row.CaseId))
                blocked[row.TaskId] = "quality-hold";
        }

        var executed = await db.ProductionTasks.IgnoreQueryFilters()
            .Where(t => t.OrgId == orgId && t.StartedAtUtc != null)
            .Join(casesQuery, t => t.CaseId, c => c.CaseId, (t, c) => new
            {
                t.TaskId, c.CaseNumber, t.Title, t.Status,
                Start = t.StartedAtUtc!.Value, End = t.CompletedAtUtc,
                DueDate = t.DueDate ?? c.DueDate
            })
            .ToListAsync(ct);
        var actuals = executed.ToDictionary(e => e.TaskId,
            e => (e.Start, e.End ?? e.Start, string.Empty));
        var info = rows.ToDictionary(r => r.TaskId, r => (
            r.CaseNumber, r.Title, r.Status.ToString(),
            (string?)((r.TaskDueDate ?? r.CaseDueDate)?.ToString("yyyy-MM-dd"))));
        foreach (var e in executed)
            info.TryAdd(e.TaskId, (e.CaseNumber, e.Title, e.Status.ToString(),
                e.DueDate?.ToString("yyyy-MM-dd")));

        return new SchedulingSourceSnapshot(tasks, resources, dependencies, blocked, actuals, info);
    }

    public async Task<CurrentScheduleAllocation?> FindCurrentAllocationForTaskAsync(
        Guid orgId, Guid taskId, CancellationToken ct = default, Guid? branchId = null)
    {
        var query = from p in db.SchedulePlans.IgnoreQueryFilters()
                    join v in db.ScheduleVersions.IgnoreQueryFilters() on p.CurrentVersionId equals v.VersionId
                    join a in db.ScheduleAllocations.IgnoreQueryFilters() on v.VersionId equals a.VersionId
                    where p.OrgId == orgId && a.OrgId == orgId && a.TaskId == taskId
                        && (p.Status == "Published" || p.Status == "Active")
                        && v.Status == "Published"
                    select new { p, v, a };
        if (branchId.HasValue)
            query = query.Where(x => x.p.BranchId == branchId || x.p.BranchId == null);
        var row = (await query
            .OrderByDescending(x => x.v.VersionNumber)
            .FirstOrDefaultAsync(ct));
        return row is null ? null : new CurrentScheduleAllocation(row.a, row.p.PlanId,
            row.p.Name, row.p.Status, row.v.VersionId, row.v.VersionNumber, row.v.Status,
            row.v.PublishedAtUtc);
    }

    public Task<SchedulePlan?> GetPlanAsync(Guid orgId, Guid planId, CancellationToken ct = default) =>
        db.SchedulePlans.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.OrgId == orgId && p.PlanId == planId, ct);

    public Task<List<SchedulePlan>> ListPlansAsync(Guid orgId, CancellationToken ct = default) =>
        db.SchedulePlans.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId).OrderByDescending(p => p.UpdatedAtUtc).ToListAsync(ct);

    public async Task AddPlanAsync(SchedulePlan plan, CancellationToken ct = default) =>
        await db.SchedulePlans.AddAsync(plan, ct);

    public Task UpdatePlanAsync(SchedulePlan plan, CancellationToken ct = default)
    {
        if (db.Entry(plan).State == EntityState.Detached) db.SchedulePlans.Update(plan);
        return Task.CompletedTask;
    }

    public Task<ScheduleVersion?> GetVersionAsync(Guid orgId, Guid versionId, CancellationToken ct = default) =>
        db.ScheduleVersions.IgnoreQueryFilters().FirstOrDefaultAsync(v => v.OrgId == orgId && v.VersionId == versionId, ct);

    public Task<ScheduleVersion?> GetCurrentVersionAsync(SchedulePlan plan, CancellationToken ct = default) =>
        plan.CurrentVersionId is null
            ? Task.FromResult<ScheduleVersion?>(null)
            : GetVersionAsync(plan.OrgId, plan.CurrentVersionId.Value, ct);

    public async Task<Dictionary<Guid, ScheduleVersion>> GetCurrentVersionsAsync(
        Guid orgId, IReadOnlyList<Guid> planIds, CancellationToken ct = default)
    {
        if (planIds.Count == 0) return new Dictionary<Guid, ScheduleVersion>();
        var rows = await (from p in db.SchedulePlans.IgnoreQueryFilters()
                          join v in db.ScheduleVersions.IgnoreQueryFilters()
                              on p.CurrentVersionId equals v.VersionId
                          where p.OrgId == orgId && planIds.Contains(p.PlanId)
                          select v).ToListAsync(ct);
        return rows.GroupBy(v => v.PlanId).ToDictionary(g => g.Key, g => g.First());
    }

    public Task<List<ScheduleVersion>> ListVersionsAsync(Guid orgId, Guid planId, CancellationToken ct = default) =>
        db.ScheduleVersions.IgnoreQueryFilters()
            .Where(v => v.OrgId == orgId && v.PlanId == planId)
            .OrderByDescending(v => v.VersionNumber).ToListAsync(ct);

    public async Task<int> NextVersionNumberAsync(Guid orgId, Guid planId, CancellationToken ct = default)
    {
        var max = await db.ScheduleVersions.IgnoreQueryFilters()
            .Where(v => v.OrgId == orgId && v.PlanId == planId)
            .MaxAsync(v => (int?)v.VersionNumber, ct) ?? 0;
        return max + 1;
    }

    public async Task AddVersionAsync(ScheduleVersion version, CancellationToken ct = default) =>
        await db.ScheduleVersions.AddAsync(version, ct);

    public Task UpdateVersionAsync(ScheduleVersion version, CancellationToken ct = default)
    {
        if (db.Entry(version).State == EntityState.Detached) db.ScheduleVersions.Update(version);
        return Task.CompletedTask;
    }

    public Task<List<ScheduleAllocation>> ListAllocationsAsync(
        Guid orgId, Guid versionId, CancellationToken ct = default) =>
        db.ScheduleAllocations.IgnoreQueryFilters()
            .Where(a => a.OrgId == orgId && a.VersionId == versionId)
            .OrderBy(a => a.StartUtc).ToListAsync(ct);

    public async Task AddAllocationAsync(ScheduleAllocation allocation, CancellationToken ct = default) =>
        await db.ScheduleAllocations.AddAsync(allocation, ct);

    public async Task RemoveAllocationsAsync(Guid orgId, Guid versionId, CancellationToken ct = default)
    {
        var rows = await db.ScheduleAllocations.IgnoreQueryFilters()
            .Where(a => a.OrgId == orgId && a.VersionId == versionId).ToListAsync(ct);
        db.ScheduleAllocations.RemoveRange(rows);
    }

    public Task<List<ScheduleAllocation>> ListOverlappingAllocationsAsync(
        Guid orgId, Guid workcellId, DateTimeOffset start, DateTimeOffset end,
        Guid excludeVersionId, CancellationToken ct = default) =>
        db.ScheduleAllocations.IgnoreQueryFilters()
            .Where(a => a.OrgId == orgId && a.WorkcellId == workcellId
                && a.VersionId != excludeVersionId
                && a.StartUtc < end && start < a.EndUtc)
            .ToListAsync(ct);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);

    // Feature 37: published allocations for a case (portal tracking timeline).
    public async Task<List<PublishedCaseAllocation>> ListPublishedAllocationsForCaseAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default, Guid? branchId = null)
    {
        var query = from p in db.SchedulePlans.IgnoreQueryFilters()
                    join v in db.ScheduleVersions.IgnoreQueryFilters() on p.PlanId equals v.PlanId
                    join a in db.ScheduleAllocations.IgnoreQueryFilters() on v.VersionId equals a.VersionId
                    where p.OrgId == orgId && a.OrgId == orgId && a.CaseId == caseId &&
                        (p.Status == "Published" || p.Status == "Active") &&
                        (v.Status == "Published" || v.Status == "Superseded")
                    select new { p, v, a };
        if (branchId.HasValue)
            query = query.Where(x => x.p.BranchId == branchId || x.p.BranchId == null);
        var rows = await query
            .OrderByDescending(x => x.v.VersionNumber)
            .ThenBy(x => x.a.StartUtc)
            .ToListAsync(ct);
        return rows.Select(r => new PublishedCaseAllocation(
            r.a, r.p.PlanId, r.p.Name, r.p.Status, r.v.VersionId, r.v.VersionNumber,
            r.v.Status, r.v.PublishedAtUtc, r.p.CurrentVersionId == r.v.VersionId)).ToList();
    }

    public async Task<List<ScheduleAllocation>> ListPublishedAllocationsAsync(
        Guid orgId, Guid? branchId, Guid? excludeVersionId, CancellationToken ct = default)
    {
        var query = from p in db.SchedulePlans.IgnoreQueryFilters()
                    join v in db.ScheduleVersions.IgnoreQueryFilters() on p.CurrentVersionId equals v.VersionId
                    join a in db.ScheduleAllocations.IgnoreQueryFilters() on v.VersionId equals a.VersionId
                    where p.OrgId == orgId && a.OrgId == orgId
                        && (p.Status == "Published" || p.Status == "Active")
                        && v.Status == "Published"
                    select new { p, a };
        if (excludeVersionId.HasValue)
            query = query.Where(x => x.a.VersionId != excludeVersionId.Value);
        if (branchId.HasValue)
            query = query.Where(x => x.p.BranchId == branchId || x.p.BranchId == null);
        return await query.Select(x => x.a).ToListAsync(ct);
    }
}
