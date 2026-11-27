// Phase 28: EF store. Every tenant-facing read pins OrgId; only the scheduler's
// due-query is a deliberately system-scoped read.

using DentalLab.Application.Automation.Ports;
using DentalLab.Domain.Automation;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Automation.Stores;

public sealed class EfAutomationStore(OperationsDbContext db) : IAutomationStore
{
    public Task<AutomationDefinition?> GetDefinitionAsync(Guid orgId, Guid automationId, CancellationToken ct = default) =>
        db.AutomationDefinitions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.OrgId == orgId && d.AutomationId == automationId, ct);

    public Task<List<AutomationDefinition>> ListDefinitionsAsync(Guid orgId, CancellationToken ct = default) =>
        db.AutomationDefinitions.IgnoreQueryFilters()
            .Where(d => d.OrgId == orgId).OrderByDescending(d => d.UpdatedAtUtc).ToListAsync(ct);

    public async Task AddDefinitionAsync(AutomationDefinition definition, CancellationToken ct = default) =>
        await db.AutomationDefinitions.AddAsync(definition, ct);

    public Task UpdateDefinitionAsync(AutomationDefinition definition, CancellationToken ct = default)
    {
        if (db.Entry(definition).State == EntityState.Detached) db.AutomationDefinitions.Update(definition);
        return Task.CompletedTask;
    }

    // Only reachable for definitions that were never published, so versions are
    // draft/rejected artefacts. Approvals/schedules are owned by the definition
    // and would otherwise be orphaned; executions can only reference published
    // versions, so none can exist here. Everything stays in the caller's unit of
    // work so the deletion and its audit row commit together.
    public async Task DeleteDefinitionAsync(AutomationDefinition definition, CancellationToken ct = default)
    {
        var versions = await db.AutomationVersions.IgnoreQueryFilters()
            .Where(v => v.OrgId == definition.OrgId && v.AutomationId == definition.AutomationId)
            .ToListAsync(ct);
        var approvals = await db.AutomationApprovals.IgnoreQueryFilters()
            .Where(a => a.OrgId == definition.OrgId && a.AutomationId == definition.AutomationId)
            .ToListAsync(ct);
        var schedules = await db.AutomationSchedules.IgnoreQueryFilters()
            .Where(s => s.OrgId == definition.OrgId && s.AutomationId == definition.AutomationId)
            .ToListAsync(ct);
        db.AutomationVersions.RemoveRange(versions);
        db.AutomationApprovals.RemoveRange(approvals);
        db.AutomationSchedules.RemoveRange(schedules);
        db.AutomationDefinitions.Remove(definition);
    }

    public Task<AutomationVersion?> GetVersionAsync(Guid orgId, Guid versionId, CancellationToken ct = default) =>
        db.AutomationVersions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(v => v.OrgId == orgId && v.VersionId == versionId, ct);

    public Task<List<AutomationVersion>> ListVersionsAsync(Guid orgId, Guid automationId, CancellationToken ct = default) =>
        db.AutomationVersions.IgnoreQueryFilters()
            .Where(v => v.OrgId == orgId && v.AutomationId == automationId)
            .OrderByDescending(v => v.VersionNumber).ToListAsync(ct);

    public async Task<int> NextVersionNumberAsync(Guid orgId, Guid automationId, CancellationToken ct = default)
    {
        var max = await db.AutomationVersions.IgnoreQueryFilters()
            .Where(v => v.OrgId == orgId && v.AutomationId == automationId)
            .MaxAsync(v => (int?)v.VersionNumber, ct) ?? 0;
        return max + 1;
    }

    public async Task AddVersionAsync(AutomationVersion version, CancellationToken ct = default) =>
        await db.AutomationVersions.AddAsync(version, ct);

    public Task UpdateVersionAsync(AutomationVersion version, CancellationToken ct = default)
    {
        if (db.Entry(version).State == EntityState.Detached) db.AutomationVersions.Update(version);
        return Task.CompletedTask;
    }

    public async Task AddApprovalAsync(AutomationApproval approval, CancellationToken ct = default) =>
        await db.AutomationApprovals.AddAsync(approval, ct);

    public Task<List<AutomationApproval>> ListApprovalsAsync(Guid orgId, Guid automationId, CancellationToken ct = default) =>
        db.AutomationApprovals.IgnoreQueryFilters()
            .Where(a => a.OrgId == orgId && a.AutomationId == automationId)
            .OrderByDescending(a => a.CreatedAtUtc).ToListAsync(ct);

    public async Task AddExecutionAsync(AutomationExecution execution, CancellationToken ct = default) =>
        await db.AutomationExecutions.AddAsync(execution, ct);

    public Task UpdateExecutionAsync(AutomationExecution execution, CancellationToken ct = default)
    {
        if (db.Entry(execution).State == EntityState.Detached) db.AutomationExecutions.Update(execution);
        return Task.CompletedTask;
    }

    public Task<AutomationExecution?> GetExecutionAsync(Guid orgId, Guid executionId, CancellationToken ct = default) =>
        db.AutomationExecutions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(e => e.OrgId == orgId && e.ExecutionId == executionId, ct);

    public Task<bool> IsCancelRequestedAsync(Guid orgId, Guid executionId, CancellationToken ct = default) =>
        db.AutomationExecutions.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId && e.ExecutionId == executionId)
            .Select(e => e.CancelRequestedAtUtc != null)
            .FirstOrDefaultAsync(ct);

    public Task<AutomationExecution?> FindExecutionByKeyAsync(Guid orgId, string key, CancellationToken ct = default) =>
        db.AutomationExecutions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(e => e.OrgId == orgId && e.IdempotencyKey == key, ct);

    public Task<List<AutomationExecution>> ListExecutionsAsync(
        Guid orgId, Guid automationId, int take, CancellationToken ct = default) =>
        db.AutomationExecutions.IgnoreQueryFilters()
            .Where(e => e.OrgId == orgId && e.AutomationId == automationId)
            .OrderByDescending(e => e.StartedAtUtc).Take(Math.Clamp(take, 1, 200)).ToListAsync(ct);

    public async Task AddNodeExecutionAsync(AutomationNodeExecution node, CancellationToken ct = default) =>
        await db.AutomationNodeExecutions.AddAsync(node, ct);

    public Task<List<AutomationNodeExecution>> ListNodeExecutionsAsync(
        Guid orgId, Guid executionId, CancellationToken ct = default) =>
        db.AutomationNodeExecutions.IgnoreQueryFilters()
            .Where(n => n.OrgId == orgId && n.ExecutionId == executionId)
            .OrderBy(n => n.StartedAtUtc).ToListAsync(ct);

    public async Task AddScheduleAsync(AutomationSchedule schedule, CancellationToken ct = default) =>
        await db.AutomationSchedules.AddAsync(schedule, ct);

    public Task UpdateScheduleAsync(AutomationSchedule schedule, CancellationToken ct = default)
    {
        if (db.Entry(schedule).State == EntityState.Detached) db.AutomationSchedules.Update(schedule);
        return Task.CompletedTask;
    }

    public Task<List<AutomationSchedule>> ListSchedulesAsync(
        Guid orgId, Guid automationId, CancellationToken ct = default) =>
        db.AutomationSchedules.IgnoreQueryFilters()
            .Where(s => s.OrgId == orgId && s.AutomationId == automationId)
            .OrderByDescending(s => s.CreatedAtUtc).ToListAsync(ct);

    public Task<List<AutomationSchedule>> ListDueSchedulesAsync(
        DateTimeOffset nowUtc, int take, CancellationToken ct = default) =>
        db.AutomationSchedules.IgnoreQueryFilters()
            .Where(s => s.Enabled && s.NextRunUtc <= nowUtc)
            .OrderBy(s => s.NextRunUtc).Take(Math.Clamp(take, 1, 100)).ToListAsync(ct);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
