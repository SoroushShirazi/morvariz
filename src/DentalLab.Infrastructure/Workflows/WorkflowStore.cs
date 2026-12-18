// 2026-11-12: EF implementation of the workflow engine store. Guards live in
// WorkflowEngineService; this class pins every query to the organization.

using DentalLab.Application.Workflows.Engine;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Workflows;
using DentalLab.Infrastructure.Identity;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using DentalLab.Application.Workflows.Engine.Ports;

namespace DentalLab.Infrastructure.Workflows;

public sealed class WorkflowStore(OperationsDbContext db) : IWorkflowStore
{
    public Task<List<WorkflowDefinition>> ListDefinitionsAsync(Guid orgId, CancellationToken ct = default) =>
        db.WorkflowDefinitions.AsNoTracking().IgnoreQueryFilters()
            .Where(d => d.OrgId == orgId)
            .OrderByDescending(d => d.UpdatedAtUtc)
            .ToListAsync(ct);

    public Task<WorkflowDefinition?> GetDefinitionAsync(Guid orgId, Guid definitionId, CancellationToken ct = default) =>
        db.WorkflowDefinitions.IgnoreQueryFilters().FirstOrDefaultAsync(d => d.OrgId == orgId && d.WorkflowDefinitionId == definitionId, ct);

    public Task AddDefinitionAsync(WorkflowDefinition definition, CancellationToken ct = default)
    {
        db.WorkflowDefinitions.Add(definition);
        return Task.CompletedTask;
    }

    public Task UpdateDefinitionAsync(WorkflowDefinition definition, CancellationToken ct = default)
    {
        db.WorkflowDefinitions.Update(definition);
        return Task.CompletedTask;
    }

    public Task<bool> DefinitionNameExistsAsync(
        Guid orgId, string name, Guid? exceptId, CancellationToken ct = default) =>
        db.WorkflowDefinitions.AsNoTracking().IgnoreQueryFilters()
            .AnyAsync(d => d.OrgId == orgId && d.Name == name
                && (exceptId == null || d.WorkflowDefinitionId != exceptId), ct);

    public Task<List<WorkflowVersion>> ListVersionsAsync(
        Guid orgId, Guid definitionId, CancellationToken ct = default) =>
        db.WorkflowVersions.AsNoTracking().IgnoreQueryFilters()
            .Where(v => v.OrgId == orgId && v.WorkflowDefinitionId == definitionId)
            .OrderByDescending(v => v.VersionNumber)
            .ToListAsync(ct);

    public Task<WorkflowVersion?> GetVersionAsync(Guid orgId, Guid versionId, CancellationToken ct = default) =>
        db.WorkflowVersions.IgnoreQueryFilters().FirstOrDefaultAsync(v => v.OrgId == orgId && v.WorkflowVersionId == versionId, ct);

    public Task<WorkflowVersion?> GetDraftVersionAsync(
        Guid orgId, Guid definitionId, CancellationToken ct = default) =>
        db.WorkflowVersions.AsNoTracking().IgnoreQueryFilters().FirstOrDefaultAsync(v => v.OrgId == orgId
            && v.WorkflowDefinitionId == definitionId && v.Status == WorkflowVersionStatus.Draft, ct);

    public Task<WorkflowVersion?> GetPublishedVersionAsync(
        Guid orgId, Guid definitionId, CancellationToken ct = default) =>
        db.WorkflowVersions.AsNoTracking().IgnoreQueryFilters().FirstOrDefaultAsync(v => v.OrgId == orgId
            && v.WorkflowDefinitionId == definitionId && v.Status == WorkflowVersionStatus.Published, ct);

    public async Task<int> NextVersionNumberAsync(
        Guid orgId, Guid definitionId, CancellationToken ct = default)
    {
        var max = await db.WorkflowVersions.AsNoTracking().IgnoreQueryFilters()
            .Where(v => v.OrgId == orgId && v.WorkflowDefinitionId == definitionId)
            .MaxAsync(v => (int?)v.VersionNumber, ct);
        return (max ?? 0) + 1;
    }

    public Task AddVersionAsync(WorkflowVersion version, CancellationToken ct = default)
    {
        db.WorkflowVersions.Add(version);
        return Task.CompletedTask;
    }

    public Task UpdateVersionAsync(WorkflowVersion version, CancellationToken ct = default)
    {
        db.WorkflowVersions.Update(version);
        return Task.CompletedTask;
    }

    public async Task ArchivePublishedVersionsAsync(
        Guid orgId, Guid definitionId, Guid exceptVersionId, CancellationToken ct = default)
    {
        var rows = await db.WorkflowVersions.IgnoreQueryFilters()
            .Where(v => v.OrgId == orgId && v.WorkflowDefinitionId == definitionId
                && v.Status == WorkflowVersionStatus.Published
                && v.WorkflowVersionId != exceptVersionId)
            .ToListAsync(ct);
        foreach (var row in rows) row.Status = WorkflowVersionStatus.Archived;
    }

    public Task<List<WorkflowStage>> ListStagesAsync(
        Guid orgId, Guid versionId, CancellationToken ct = default) =>
        db.WorkflowStages.AsNoTracking().IgnoreQueryFilters()
            .Where(s => s.OrgId == orgId && s.WorkflowVersionId == versionId)
            .OrderBy(s => s.SortOrder).ToListAsync(ct);

    public Task<List<WorkflowStage>> ListStagesByIdsAsync(
        Guid orgId, IReadOnlyCollection<Guid> stageIds, CancellationToken ct = default) =>
        db.WorkflowStages.AsNoTracking().IgnoreQueryFilters()
            .Where(s => s.OrgId == orgId && stageIds.Contains(s.WorkflowStageId))
            .ToListAsync(ct);

    public Task<List<WorkflowTransition>> ListTransitionsAsync(
        Guid orgId, Guid versionId, CancellationToken ct = default) =>
        db.WorkflowTransitions.AsNoTracking().IgnoreQueryFilters()
            .Where(t => t.OrgId == orgId && t.WorkflowVersionId == versionId)
            .OrderBy(t => t.SortOrder).ToListAsync(ct);

    public async Task ReplaceGraphAsync(
        Guid orgId, Guid versionId, IReadOnlyList<WorkflowStage> stages,
        IReadOnlyList<WorkflowTransition> transitions, CancellationToken ct = default)
    {
        var oldStages = await db.WorkflowStages.IgnoreQueryFilters()
            .Where(s => s.OrgId == orgId && s.WorkflowVersionId == versionId).ToListAsync(ct);
        var oldTransitions = await db.WorkflowTransitions.IgnoreQueryFilters()
            .Where(t => t.OrgId == orgId && t.WorkflowVersionId == versionId).ToListAsync(ct);
        db.WorkflowTransitions.RemoveRange(oldTransitions);
        db.WorkflowStages.RemoveRange(oldStages);

        foreach (var stage in stages)
        {
            stage.OrgId = orgId;
            stage.WorkflowVersionId = versionId;
            db.WorkflowStages.Add(stage);
        }
        foreach (var transition in transitions)
        {
            transition.OrgId = orgId;
            transition.WorkflowVersionId = versionId;
            db.WorkflowTransitions.Add(transition);
        }
    }

    public async Task<List<WorkflowInstance>> ListInstancesAsync(
        Guid orgId, Guid? caseId, string? status, int page, int pageSize,
        CancellationToken ct = default)
    {
        var q = db.WorkflowInstances.AsNoTracking().IgnoreQueryFilters().Where(i => i.OrgId == orgId);
        if (caseId is { } id) q = q.Where(i => i.CaseId == id);
        if (Enum.TryParse<WorkflowInstanceStatus>(status, true, out var parsed))
            q = q.Where(i => i.Status == parsed);
        return await q.OrderByDescending(i => i.StartedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
    }

    public async Task<int> CountInstancesAsync(
        Guid orgId, Guid? caseId, string? status, CancellationToken ct = default)
    {
        var q = db.WorkflowInstances.AsNoTracking().IgnoreQueryFilters().Where(i => i.OrgId == orgId);
        if (caseId is { } id) q = q.Where(i => i.CaseId == id);
        if (Enum.TryParse<WorkflowInstanceStatus>(status, true, out var parsed))
            q = q.Where(i => i.Status == parsed);
        return await q.CountAsync(ct);
    }

    public Task<List<WorkflowInstance>> ListInstancesByIdsAsync(
        Guid orgId, IReadOnlyCollection<Guid> instanceIds, CancellationToken ct = default) =>
        db.WorkflowInstances.AsNoTracking().IgnoreQueryFilters()
            .Where(i => i.OrgId == orgId && instanceIds.Contains(i.WorkflowInstanceId))
            .ToListAsync(ct);

    public Task<WorkflowInstance?> GetInstanceAsync(
        Guid orgId, Guid instanceId, CancellationToken ct = default) =>
        db.WorkflowInstances.IgnoreQueryFilters().FirstOrDefaultAsync(
            i => i.OrgId == orgId && i.WorkflowInstanceId == instanceId, ct);

    public Task AddInstanceAsync(WorkflowInstance instance, CancellationToken ct = default)
    {
        db.WorkflowInstances.Add(instance);
        return Task.CompletedTask;
    }

    public Task UpdateInstanceAsync(WorkflowInstance instance, CancellationToken ct = default)
    {
        db.WorkflowInstances.Update(instance);
        return Task.CompletedTask;
    }

    public Task<List<WorkflowStageInstance>> ListStageInstancesAsync(
        Guid orgId, Guid instanceId, CancellationToken ct = default) =>
        db.WorkflowStageInstances.AsNoTracking().IgnoreQueryFilters()
            .Where(s => s.OrgId == orgId && s.WorkflowInstanceId == instanceId)
            .OrderBy(s => s.Sequence).ToListAsync(ct);

    public Task<WorkflowStageInstance?> GetStageInstanceAsync(
        Guid orgId, Guid stageInstanceId, CancellationToken ct = default) =>
        db.WorkflowStageInstances.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.OrgId == orgId
            && s.WorkflowStageInstanceId == stageInstanceId, ct);

    public Task AddStageInstanceAsync(WorkflowStageInstance stageInstance, CancellationToken ct = default)
    {
        db.WorkflowStageInstances.Add(stageInstance);
        return Task.CompletedTask;
    }

    public Task UpdateStageInstanceAsync(WorkflowStageInstance stageInstance, CancellationToken ct = default)
    {
        db.WorkflowStageInstances.Update(stageInstance);
        return Task.CompletedTask;
    }

    public Task<WorkflowTask?> GetTaskAsync(Guid orgId, Guid taskId, CancellationToken ct = default) =>
        db.WorkflowTasks.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.OrgId == orgId && t.WorkflowTaskId == taskId, ct);

    public Task<WorkflowTask?> GetTaskByStageAsync(
        Guid orgId, Guid stageInstanceId, CancellationToken ct = default) =>
        db.WorkflowTasks.AsNoTracking().IgnoreQueryFilters().OrderByDescending(t => t.CreatedAtUtc)
            .FirstOrDefaultAsync(t => t.OrgId == orgId && t.WorkflowStageInstanceId == stageInstanceId, ct);

    public Task<List<WorkflowTask>> ListTasksForInstanceAsync(
        Guid orgId, Guid instanceId, CancellationToken ct = default) =>
        db.WorkflowTasks.AsNoTracking().IgnoreQueryFilters()
            .Where(t => t.OrgId == orgId && t.WorkflowInstanceId == instanceId)
            .OrderBy(t => t.CreatedAtUtc).ToListAsync(ct);

    public Task<List<WorkflowTask>> ListTasksAsync(WorkflowTaskFilter filter, CancellationToken ct = default) =>
        ApplyFilter(filter).OrderBy(t => t.DueAtUtc == null).ThenBy(t => t.DueAtUtc)
            .ThenByDescending(t => t.CreatedAtUtc)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .ToListAsync(ct);

    public Task<int> CountTasksAsync(WorkflowTaskFilter filter, CancellationToken ct = default) =>
        ApplyFilter(filter).CountAsync(ct);

    private IQueryable<WorkflowTask> ApplyFilter(WorkflowTaskFilter filter)
    {
        var q = db.WorkflowTasks.AsNoTracking().IgnoreQueryFilters().Where(t => t.OrgId == filter.OrgId);
        var memberIds = filter.MembershipIds?.ToList() ?? [];
        var unitIds = filter.OrgUnitIds?.ToList() ?? [];
        if (memberIds.Count > 0 || unitIds.Count > 0 || filter.IncludeUnassigned)
        {
            q = q.Where(t =>
                (memberIds.Count > 0 && t.AssignedMembershipId != null
                    && memberIds.Contains(t.AssignedMembershipId.Value))
                || (unitIds.Count > 0 && t.AssignedOrgUnitId != null
                    && unitIds.Contains(t.AssignedOrgUnitId.Value))
                || (filter.IncludeUnassigned && t.AssignedMembershipId == null
                    && t.AssignedOrgUnitId == null));
        }
        if (filter.Statuses is { Count: > 0 })
        {
            var statuses = filter.Statuses
                .Select(s => Enum.TryParse<WorkflowTaskStatus>(s, true, out var parsed) ? parsed : (WorkflowTaskStatus?)null)
                .Where(s => s.HasValue).Select(s => s!.Value).ToList();
            q = q.Where(t => statuses.Contains(t.Status));
        }
        if (filter.OverdueOnly)
        {
            var now = DateTimeOffset.UtcNow;
            q = q.Where(t => t.DueAtUtc != null && t.DueAtUtc < now);
        }
        if (filter.CaseId is { } caseId) q = q.Where(t => t.CaseId == caseId);
        if (filter.CompletedByMembershipId is { } completedBy)
            q = q.Where(t => t.CompletedByMembershipId == completedBy);
        return q;
    }

    public Task AddTaskAsync(WorkflowTask task, CancellationToken ct = default)
    {
        db.WorkflowTasks.Add(task);
        return Task.CompletedTask;
    }

    public Task UpdateTaskAsync(WorkflowTask task, CancellationToken ct = default)
    {
        db.WorkflowTasks.Update(task);
        return Task.CompletedTask;
    }

    public Task AddAssignmentAsync(WorkflowTaskAssignment assignment, CancellationToken ct = default)
    {
        db.WorkflowTaskAssignments.Add(assignment);
        return Task.CompletedTask;
    }

    public async Task CloseAssignmentsAsync(
        Guid orgId, Guid taskId, DateTimeOffset atUtc, CancellationToken ct = default)
    {
        var rows = await db.WorkflowTaskAssignments.IgnoreQueryFilters()
            .Where(a => a.OrgId == orgId && a.WorkflowTaskId == taskId && a.UnassignedAtUtc == null)
            .ToListAsync(ct);
        foreach (var row in rows) row.UnassignedAtUtc = atUtc;
    }

    public Task<List<WorkflowTaskAssignment>> ListAssignmentsAsync(
        Guid orgId, Guid taskId, CancellationToken ct = default) =>
        db.WorkflowTaskAssignments.AsNoTracking().IgnoreQueryFilters()
            .Where(a => a.OrgId == orgId && a.WorkflowTaskId == taskId)
            .OrderByDescending(a => a.AssignedAtUtc).ToListAsync(ct);

    public Task AddHistoryAsync(WorkflowTransitionHistory history, CancellationToken ct = default)
    {
        db.WorkflowTransitionHistories.Add(history);
        return Task.CompletedTask;
    }

    public Task<List<WorkflowTransitionHistory>> ListHistoryAsync(
        Guid orgId, Guid instanceId, CancellationToken ct = default) =>
        db.WorkflowTransitionHistories.AsNoTracking().IgnoreQueryFilters()
            .Where(h => h.OrgId == orgId && h.WorkflowInstanceId == instanceId)
            .OrderBy(h => h.CreatedAtUtc).ToListAsync(ct);

    public Task<WorkflowCaseHeader?> GetCaseAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.Cases.AsNoTracking().IgnoreQueryFilters()
            .Where(c => c.OrgId == orgId && c.CaseId == caseId)
            .Select(c => new WorkflowCaseHeader(
                c.CaseId, c.OrgId, c.CaseNumber, c.Status.ToString(), c.Priority.ToString(), c.DueDate))
            .FirstOrDefaultAsync(ct);

    public Task<List<WorkflowCaseHeader>> ListCasesAsync(
        Guid orgId, IReadOnlyCollection<Guid> caseIds, CancellationToken ct = default) =>
        db.Cases.AsNoTracking().IgnoreQueryFilters()
            .Where(c => c.OrgId == orgId && caseIds.Contains(c.CaseId))
            .Select(c => new WorkflowCaseHeader(
                c.CaseId, c.OrgId, c.CaseNumber, c.Status.ToString(), c.Priority.ToString(), c.DueDate))
            .ToListAsync(ct);

    public async Task<List<WorkflowMemberView>> ListMembersAsync(
        Guid orgId, IReadOnlyCollection<Guid>? membershipIds, CancellationToken ct = default)
    {
        var members = db.Memberships.AsNoTracking().IgnoreQueryFilters()
            .Where(m => m.OrgId == orgId && m.Status == MembershipStatus.Active);
        if (membershipIds is { Count: > 0 })
        {
            var ids = membershipIds.ToList();
            members = members.Where(m => ids.Contains(m.MembershipId));
        }
        var rows = await (
            from m in members
            join u in db.Users.IgnoreQueryFilters() on m.UserId equals u.Id into users
            from u in users.DefaultIfEmpty()
            select new
            {
                m.MembershipId,
                m.UserId,
                Name = u == null ? null : u.DisplayName,
                Email = u == null ? null : u.Email
            }).ToListAsync(ct);
        return rows.Select(r => new WorkflowMemberView(
            r.MembershipId, r.UserId,
            string.IsNullOrWhiteSpace(r.Name) ? (r.Email ?? r.UserId.ToString()) : r.Name!,
            r.Email)).ToList();
    }

    public async Task<WorkflowMemberView?> GetMemberAsync(
        Guid orgId, Guid membershipId, CancellationToken ct = default)
    {
        var member = await db.Memberships.AsNoTracking().IgnoreQueryFilters().FirstOrDefaultAsync(
            m => m.OrgId == orgId && m.MembershipId == membershipId
                && m.Status == MembershipStatus.Active, ct);
        if (member is null) return null;
        var user = await db.Users.AsNoTracking().IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Id == member.UserId, ct);
        return new WorkflowMemberView(membershipId, member.UserId,
            string.IsNullOrWhiteSpace(user?.DisplayName) ? (user?.Email ?? member.UserId.ToString()) : user!.DisplayName,
            user?.Email);
    }

    public Task<List<WorkflowRoleView>> ListRolesAsync(Guid orgId, CancellationToken ct = default) =>
        db.OrgRoles.AsNoTracking().IgnoreQueryFilters().Where(r => r.OrgId == orgId).OrderBy(r => r.Name)
            .Select(r => new WorkflowRoleView(r.RoleId, r.Name)).ToListAsync(ct);

    public Task<List<WorkflowUnitView>> ListUnitsAsync(Guid orgId, CancellationToken ct = default) =>
        db.OrgUnits.AsNoTracking().IgnoreQueryFilters().Where(u => u.OrgId == orgId && u.IsActive)
            .OrderBy(u => u.SortOrder).ThenBy(u => u.Name)
            .Select(u => new WorkflowUnitView(u.OrgUnitId, u.Name, u.Kind.ToString())).ToListAsync(ct);

    public async Task<List<Guid>> ListRoleMemberIdsAsync(
        Guid orgId, Guid roleId, CancellationToken ct = default)
    {
        var roleExists = await db.OrgRoles.AsNoTracking().IgnoreQueryFilters()
            .AnyAsync(r => r.OrgId == orgId && r.RoleId == roleId, ct);
        if (!roleExists) return [];
        var memberIds = await db.MembershipRoleGrants.AsNoTracking().IgnoreQueryFilters()
            .Where(g => g.RoleId == roleId).Select(g => g.MembershipId).ToListAsync(ct);
        return await db.Memberships.AsNoTracking().IgnoreQueryFilters()
            .Where(m => m.OrgId == orgId && m.Status == MembershipStatus.Active
                && memberIds.Contains(m.MembershipId))
            .Select(m => m.MembershipId).ToListAsync(ct);
    }

    public Task<List<Guid>> ListUnitMemberIdsAsync(
        Guid orgId, Guid orgUnitId, CancellationToken ct = default) =>
        (from m in db.OrgUnitMembers.AsNoTracking().IgnoreQueryFilters()
         join membership in db.Memberships.AsNoTracking().IgnoreQueryFilters()
             on m.MembershipId equals membership.MembershipId
         where m.OrgId == orgId && m.OrgUnitId == orgUnitId
             && membership.OrgId == orgId && membership.Status == MembershipStatus.Active
         select m.MembershipId).Distinct().ToListAsync(ct);

    public Task<List<Guid>> ListUnitIdsForMemberAsync(
        Guid orgId, Guid membershipId, CancellationToken ct = default) =>
        (from m in db.OrgUnitMembers.AsNoTracking().IgnoreQueryFilters()
         join unit in db.OrgUnits.AsNoTracking().IgnoreQueryFilters() on m.OrgUnitId equals unit.OrgUnitId
         where m.OrgId == orgId && m.MembershipId == membershipId
             && unit.OrgId == orgId && unit.IsActive
         select m.OrgUnitId).Distinct().ToListAsync(ct);

    public async Task<bool> MembershipHasRoleAsync(
        Guid orgId, Guid membershipId, Guid roleId, CancellationToken ct = default)
    {
        var roleExists = await db.OrgRoles.AsNoTracking().IgnoreQueryFilters()
            .AnyAsync(r => r.OrgId == orgId && r.RoleId == roleId, ct);
        if (!roleExists) return false;
        var memberExists = await db.Memberships.AsNoTracking().IgnoreQueryFilters().AnyAsync(
            m => m.OrgId == orgId && m.MembershipId == membershipId
                && m.Status == MembershipStatus.Active, ct);
        return memberExists && await db.MembershipRoleGrants.AsNoTracking().IgnoreQueryFilters()
            .AnyAsync(g => g.MembershipId == membershipId && g.RoleId == roleId, ct);
    }

    public Task<bool> MembershipInUnitAsync(
        Guid orgId, Guid membershipId, Guid orgUnitId, CancellationToken ct = default) =>
        (from m in db.OrgUnitMembers.AsNoTracking().IgnoreQueryFilters()
         join unit in db.OrgUnits.AsNoTracking().IgnoreQueryFilters() on m.OrgUnitId equals unit.OrgUnitId
         where m.OrgId == orgId && m.MembershipId == membershipId
             && m.OrgUnitId == orgUnitId && unit.OrgId == orgId && unit.IsActive
         select m.OrgUnitMemberId).AnyAsync(ct);

    public Task<int> CountOpenTasksAsync(
        Guid orgId, Guid membershipId, CancellationToken ct = default) =>
        db.WorkflowTasks.AsNoTracking().IgnoreQueryFilters().CountAsync(t => t.OrgId == orgId
            && t.AssignedMembershipId == membershipId
            && (t.Status == WorkflowTaskStatus.New || t.Status == WorkflowTaskStatus.InProgress
                || t.Status == WorkflowTaskStatus.Paused || t.Status == WorkflowTaskStatus.WaitingApproval), ct);
}
