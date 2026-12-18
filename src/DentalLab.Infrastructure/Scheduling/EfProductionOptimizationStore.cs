// Module 05: EF implementation of production optimization persistence and
// bounded read models. Planning reads are explicit-org scoped and read-only;
// they never mutate production execution, inventory or schedules.

using DentalLab.Application.Scheduling;
using DentalLab.Application.Scheduling.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Quality;
using DentalLab.Domain.Scheduling;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Scheduling;

public sealed class EfProductionOptimizationStore(OperationsDbContext db) : IProductionOptimizationStore
{
    // ---- Routings ----
    public Task<ProductionRouting?> GetRoutingAsync(Guid orgId, Guid routingId, CancellationToken ct = default) =>
        db.ProductionRoutings.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.OrgId == orgId && r.RoutingId == routingId, ct);

    public Task<ProductionRouting?> FindRoutingByCodeAsync(Guid orgId, string code, Guid? exceptId = null, CancellationToken ct = default) =>
        db.ProductionRoutings.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(r => r.OrgId == orgId && r.Code == code && (exceptId == null || r.RoutingId != exceptId), ct);

    public Task<List<ProductionRouting>> ListRoutingsAsync(Guid orgId, CancellationToken ct = default) =>
        db.ProductionRoutings.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId).OrderBy(r => r.Name).ThenBy(r => r.RoutingId).ToListAsync(ct);

    public async Task AddRoutingAsync(ProductionRouting routing, CancellationToken ct = default) =>
        await db.ProductionRoutings.AddAsync(routing, ct);

    public Task UpdateRoutingAsync(ProductionRouting routing, CancellationToken ct = default)
    {
        if (db.Entry(routing).State == EntityState.Detached) db.ProductionRoutings.Update(routing);
        return Task.CompletedTask;
    }

    public Task<List<ProductionRoutingVersion>> ListRoutingVersionsAsync(Guid orgId, Guid routingId, CancellationToken ct = default) =>
        db.ProductionRoutingVersions.IgnoreQueryFilters().AsNoTracking()
            .Where(v => v.OrgId == orgId && v.RoutingId == routingId)
            .OrderByDescending(v => v.VersionNumber).ToListAsync(ct);

    public Task<ProductionRoutingVersion?> GetRoutingVersionAsync(Guid orgId, Guid versionId, CancellationToken ct = default) =>
        db.ProductionRoutingVersions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(v => v.OrgId == orgId && v.VersionId == versionId, ct);

    public async Task<ProductionRoutingVersion?> FindPublishedRoutingForCategoryAsync(Guid orgId, string category, CancellationToken ct = default)
    {
        var lower = category.Trim().ToLower();
        var routing = await db.ProductionRoutings.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.Status == ProductionRoutingStatuses.Published
                && r.ProductCategory.ToLower() == lower && r.CurrentPublishedVersionId != null)
            .OrderBy(r => r.Code).FirstOrDefaultAsync(ct);
        if (routing?.CurrentPublishedVersionId is not { } vid) return null;
        return await db.ProductionRoutingVersions.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(v => v.OrgId == orgId && v.VersionId == vid && v.Status == ProductionRoutingStatuses.Published, ct);
    }

    public async Task AddRoutingVersionAsync(ProductionRoutingVersion version, CancellationToken ct = default) =>
        await db.ProductionRoutingVersions.AddAsync(version, ct);

    public Task UpdateRoutingVersionAsync(ProductionRoutingVersion version, CancellationToken ct = default)
    {
        if (db.Entry(version).State == EntityState.Detached) db.ProductionRoutingVersions.Update(version);
        return Task.CompletedTask;
    }

    public async Task<List<string>> GetCaseProductCategoriesAsync(Guid orgId, Guid caseId, CancellationToken ct = default)
    {
        var rows = await (
            from l in db.CaseLines.IgnoreQueryFilters().AsNoTracking()
            join c in db.CatalogItems.IgnoreQueryFilters().AsNoTracking() on l.CatalogItemId equals c.ItemId
            where l.OrgId == orgId && l.CaseId == caseId && l.Status == CaseLineStatus.Active
                && c.OrgId == orgId
            select c.Category).Distinct().ToListAsync(ct);
        return rows.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<List<Guid>> ValidateSkillIdsAsync(Guid orgId, IReadOnlyCollection<Guid> skillIds, CancellationToken ct = default)
    {
        var ids = skillIds.Distinct().ToList();
        if (ids.Count == 0) return [];
        return await db.Skills.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId && ids.Contains(s.SkillId))
            .Select(s => s.SkillId).ToListAsync(ct);
    }

    public async Task<List<Guid>> ValidateWorkcellIdsAsync(Guid orgId, IReadOnlyCollection<Guid> workcellIds, CancellationToken ct = default)
    {
        var ids = workcellIds.Distinct().ToList();
        if (ids.Count == 0) return [];
        return await db.Workcells.IgnoreQueryFilters().AsNoTracking()
            .Where(w => w.OrgId == orgId && ids.Contains(w.WorkcellId))
            .Select(w => w.WorkcellId).ToListAsync(ct);
    }

    public async Task<List<Guid>> ValidateEquipmentIdsAsync(Guid orgId, IReadOnlyCollection<Guid> equipmentIds, CancellationToken ct = default)
    {
        var ids = equipmentIds.Distinct().ToList();
        if (ids.Count == 0) return [];
        return await db.Equipment.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId && ids.Contains(e.EquipmentId))
            .Select(e => e.EquipmentId).ToListAsync(ct);
    }

    // ---- Routing snapshots + task planning details ----
    public Task<CaseRoutingSnapshot?> GetCaseRoutingSnapshotAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.CaseRoutingSnapshots.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(s => s.OrgId == orgId && s.CaseId == caseId, ct);

    public async Task AddCaseRoutingSnapshotAsync(CaseRoutingSnapshot snapshot, CancellationToken ct = default) =>
        await db.CaseRoutingSnapshots.AddAsync(snapshot, ct);

    public Task<TaskPlanningDetail?> GetTaskPlanningDetailAsync(Guid orgId, Guid taskId, CancellationToken ct = default) =>
        db.TaskPlanningDetails.IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.OrgId == orgId && d.TaskId == taskId, ct);

    public Task<List<TaskPlanningDetail>> ListTaskPlanningDetailsForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.TaskPlanningDetails.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId && d.CaseId == caseId).ToListAsync(ct);

    public async Task AddTaskPlanningDetailAsync(TaskPlanningDetail detail, CancellationToken ct = default) =>
        await db.TaskPlanningDetails.AddAsync(detail, ct);

    public Task UpdateTaskPlanningDetailAsync(TaskPlanningDetail detail, CancellationToken ct = default)
    {
        if (db.Entry(detail).State == EntityState.Detached) db.TaskPlanningDetails.Update(detail);
        return Task.CompletedTask;
    }

    // ---- Calendars / profiles / unavailability ----
    public Task<List<ProductionCalendar>> ListCalendarsAsync(Guid orgId, bool activeOnly = false, CancellationToken ct = default)
    {
        var query = db.ProductionCalendars.IgnoreQueryFilters().AsNoTracking().Where(c => c.OrgId == orgId);
        if (activeOnly) query = query.Where(c => c.IsActive);
        return query.OrderBy(c => c.ScopeKind).ThenBy(c => c.Name).ThenBy(c => c.CalendarId).ToListAsync(ct);
    }

    public Task<ProductionCalendar?> GetCalendarAsync(Guid orgId, Guid calendarId, CancellationToken ct = default) =>
        db.ProductionCalendars.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.OrgId == orgId && c.CalendarId == calendarId, ct);

    public async Task AddCalendarAsync(ProductionCalendar calendar, CancellationToken ct = default) =>
        await db.ProductionCalendars.AddAsync(calendar, ct);

    public Task UpdateCalendarAsync(ProductionCalendar calendar, CancellationToken ct = default)
    {
        if (db.Entry(calendar).State == EntityState.Detached) db.ProductionCalendars.Update(calendar);
        return Task.CompletedTask;
    }

    public Task<List<CalendarShift>> ListCalendarShiftsAsync(Guid orgId, IReadOnlyCollection<Guid>? calendarIds = null, CancellationToken ct = default)
    {
        var query = db.CalendarShifts.IgnoreQueryFilters().AsNoTracking().Where(s => s.OrgId == orgId);
        if (calendarIds is not null)
        {
            var ids = calendarIds.ToList();
            query = query.Where(s => ids.Contains(s.CalendarId));
        }
        return query.OrderBy(s => s.CalendarId).ThenBy(s => s.DayOfWeek).ThenBy(s => s.StartMinute).ToListAsync(ct);
    }

    public Task<List<CalendarException>> ListCalendarExceptionsAsync(Guid orgId, IReadOnlyCollection<Guid>? calendarIds = null, CancellationToken ct = default)
    {
        var query = db.CalendarExceptions.IgnoreQueryFilters().AsNoTracking().Where(e => e.OrgId == orgId);
        if (calendarIds is not null)
        {
            var ids = calendarIds.ToList();
            query = query.Where(e => ids.Contains(e.CalendarId));
        }
        return query.OrderBy(e => e.CalendarId).ThenBy(e => e.Date).ToListAsync(ct);
    }

    public async Task ReplaceCalendarShiftsAsync(Guid orgId, Guid calendarId, IReadOnlyList<CalendarShift> shifts, CancellationToken ct = default)
    {
        var existing = await db.CalendarShifts.IgnoreQueryFilters()
            .Where(s => s.OrgId == orgId && s.CalendarId == calendarId).ToListAsync(ct);
        db.CalendarShifts.RemoveRange(existing);
        if (shifts.Count > 0) await db.CalendarShifts.AddRangeAsync(shifts, ct);
    }

    public async Task ReplaceCalendarExceptionsAsync(Guid orgId, Guid calendarId, IReadOnlyList<CalendarException> exceptions, CancellationToken ct = default)
    {
        var existing = await db.CalendarExceptions.IgnoreQueryFilters()
            .Where(e => e.OrgId == orgId && e.CalendarId == calendarId).ToListAsync(ct);
        db.CalendarExceptions.RemoveRange(existing);
        if (exceptions.Count > 0) await db.CalendarExceptions.AddRangeAsync(exceptions, ct);
    }

    public Task<List<WorkcellProfile>> ListWorkcellProfilesAsync(Guid orgId, CancellationToken ct = default) =>
        db.WorkcellProfiles.IgnoreQueryFilters().AsNoTracking().Where(p => p.OrgId == orgId).ToListAsync(ct);

    public Task<WorkcellProfile?> GetWorkcellProfileAsync(Guid orgId, Guid workcellId, CancellationToken ct = default) =>
        db.WorkcellProfiles.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.OrgId == orgId && p.WorkcellId == workcellId, ct);

    public async Task UpsertWorkcellProfileAsync(WorkcellProfile profile, CancellationToken ct = default)
    {
        var existing = await db.WorkcellProfiles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.OrgId == profile.OrgId && p.WorkcellId == profile.WorkcellId, ct);
        if (existing is null) await db.WorkcellProfiles.AddAsync(profile, ct);
        else
        {
            existing.Capacity = profile.Capacity;
            existing.CapacityUnit = profile.CapacityUnit;
            existing.Notes = profile.Notes;
            existing.UpdatedByMembershipId = profile.UpdatedByMembershipId;
            existing.UpdatedAtUtc = profile.UpdatedAtUtc;
        }
    }

    public Task<List<ResourceUnavailability>> ListUnavailabilityAsync(Guid orgId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default) =>
        db.ResourceUnavailabilities.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.OrgId == orgId && u.StartUtc < toUtc && u.EndUtc > fromUtc)
            .OrderBy(u => u.StartUtc).ToListAsync(ct);

    public async Task AddUnavailabilityAsync(ResourceUnavailability block, CancellationToken ct = default) =>
        await db.ResourceUnavailabilities.AddAsync(block, ct);

    public Task<ResourceUnavailability?> GetUnavailabilityAsync(Guid orgId, Guid blockId, CancellationToken ct = default) =>
        db.ResourceUnavailabilities.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.OrgId == orgId && u.BlockId == blockId, ct);

    public Task RemoveUnavailabilityAsync(ResourceUnavailability block, CancellationToken ct = default)
    {
        if (db.Entry(block).State == EntityState.Detached) db.ResourceUnavailabilities.Remove(block);
        else db.ResourceUnavailabilities.Remove(block);
        return Task.CompletedTask;
    }

    // ---- Planning source reads ----
    public async Task<List<PlanningTaskSourceRow>> GetSchedulableTaskSourcesAsync(Guid orgId, Guid? branchId, CancellationToken ct = default)
    {
        var caseQuery = db.Cases.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.Status == CaseStatus.Accepted);
        if (branchId.HasValue) caseQuery = caseQuery.Where(c => c.BranchId == branchId.Value);
        var rows = await (
            from t in db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
            join c in caseQuery on t.CaseId equals c.CaseId
            where t.OrgId == orgId && (t.Status == ProductionTaskStatus.Open || t.Status == ProductionTaskStatus.Blocked)
            select new
            {
                t.TaskId, t.OrgId, t.CaseId, c.CaseNumber, c.ClinicId, c.BranchId,
                CaseStatus = c.Status, CaseDueDate = c.DueDate, CasePriority = c.Priority,
                t.Title, t.Notes, t.Kind, TaskStatus = t.Status, TaskPriority = t.Priority,
                TaskDueDate = t.DueDate, t.AssignedMembershipId, t.RequiredSkillId, t.StatusNote,
                t.CreatedByMembershipId, t.CreatedAtUtc, t.StartedAtUtc, t.CompletedAtUtc
            }).ToListAsync(ct);
        var ids = rows.Select(r => r.TaskId).ToList();
        var details = await db.TaskPlanningDetails.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId && ids.Contains(d.TaskId))
            .ToDictionaryAsync(d => d.TaskId, ct);
        var materials = ids.Count == 0
            ? new List<ProductionMaterialRequirement>()
            : await db.ProductionMaterialRequirements.IgnoreQueryFilters().AsNoTracking()
                .Where(m => m.OrgId == orgId && ids.Contains(m.TaskId) && m.Status == MaterialRequirementStatus.Active)
                .ToListAsync(ct);
        var matByTask = materials.GroupBy(m => m.TaskId).ToDictionary(g => g.Key, g => (IReadOnlyList<ProductionMaterialRequirement>)g.ToList());
        var caseIds = rows.Select(r => r.CaseId).Distinct().ToList();
        var activeCaseHolds = caseIds.Count == 0
            ? new HashSet<Guid>()
            : (await db.QualityHolds.IgnoreQueryFilters().AsNoTracking()
                .Where(h => h.OrgId == orgId && h.Status == QualityHoldStatus.Active
                    && h.ScopeKind == HoldScopeKind.Case && caseIds.Contains(h.ScopeId))
                .Select(h => h.ScopeId).ToListAsync(ct)).ToHashSet();
        var activeTaskHolds = ids.Count == 0
            ? new HashSet<Guid>()
            : (await db.QualityHolds.IgnoreQueryFilters().AsNoTracking()
                .Where(h => h.OrgId == orgId && h.Status == QualityHoldStatus.Active
                    && h.ScopeKind == HoldScopeKind.Task && ids.Contains(h.ScopeId))
                .Select(h => h.ScopeId).ToListAsync(ct)).ToHashSet();
        return rows.Select(r => new PlanningTaskSourceRow(
            r.TaskId, r.OrgId, r.CaseId, r.CaseNumber, r.ClinicId, r.BranchId,
            r.CaseStatus.ToString(), r.CaseDueDate, (int)r.CasePriority, r.Title, r.Notes, r.Kind.ToString(),
            r.TaskStatus.ToString(), (int)r.TaskPriority, r.TaskDueDate, r.AssignedMembershipId, r.RequiredSkillId,
            r.StatusNote, r.CreatedByMembershipId, r.CreatedAtUtc, r.StartedAtUtc, r.CompletedAtUtc,
            activeCaseHolds.Contains(r.CaseId) || activeTaskHolds.Contains(r.TaskId),
            details.GetValueOrDefault(r.TaskId),
            matByTask.GetValueOrDefault(r.TaskId) ?? [])).ToList();
    }

    public async Task<List<PlanningDependencySourceRow>> GetDependenciesForTasksAsync(Guid orgId, IReadOnlyCollection<Guid> taskIds, CancellationToken ct = default)
    {
        var ids = taskIds.Distinct().ToList();
        if (ids.Count == 0) return [];
        var rows = await (
            from d in db.TaskDependencies.IgnoreQueryFilters().AsNoTracking()
            join p in db.ProductionTasks.IgnoreQueryFilters().AsNoTracking() on d.DependsOnTaskId equals p.TaskId
            join c in db.Cases.IgnoreQueryFilters().AsNoTracking() on p.CaseId equals c.CaseId
            where d.OrgId == orgId && ids.Contains(d.TaskId) && p.OrgId == orgId
            select new PlanningDependencySourceRow(
                d.TaskId, d.DependsOnTaskId, p.Title, p.Status.ToString(), c.CaseNumber)).ToListAsync(ct);
        return rows;
    }

    public async Task<List<PlanningDependencyStateRow>> GetDependencyPredecessorsAsync(Guid orgId, Guid taskId, CancellationToken ct = default)
    {
        return await (
            from d in db.TaskDependencies.IgnoreQueryFilters().AsNoTracking()
            join p in db.ProductionTasks.IgnoreQueryFilters().AsNoTracking() on d.DependsOnTaskId equals p.TaskId
            where d.OrgId == orgId && d.TaskId == taskId && p.OrgId == orgId
            select new PlanningDependencyStateRow(d.TaskId, d.DependsOnTaskId, p.Title, p.Status.ToString())).ToListAsync(ct);
    }

    public async Task<List<PlanningWorkcellSourceRow>> GetWorkcellsAsync(Guid orgId, Guid? branchId = null, CancellationToken ct = default)
    {
        var query = db.Workcells.IgnoreQueryFilters().AsNoTracking().Where(w => w.OrgId == orgId);
        if (branchId.HasValue) query = query.Where(w => w.BranchId == branchId.Value || w.BranchId == null);
        var cells = await query.ToListAsync(ct);
        var profiles = await db.WorkcellProfiles.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId).ToDictionaryAsync(p => p.WorkcellId, ct);
        return cells.OrderBy(c => c.Name, StringComparer.Ordinal).ThenBy(c => c.WorkcellId).Select(c =>
        {
            profiles.TryGetValue(c.WorkcellId, out var p);
            return new PlanningWorkcellSourceRow(c.WorkcellId, c.OrgId, c.BranchId, c.Name, c.Code,
                c.Category, c.IsActive, Math.Max(1, p?.Capacity ?? 1), p?.CapacityUnit ?? "parallel-slots", p?.Notes);
        }).ToList();
    }

    public async Task<List<PlanningMemberRow>> GetTechnicianSourcesAsync(
        Guid orgId, Guid? branchId, DateOnly fromDate, DateOnly toDate, CancellationToken ct = default)
    {
        var portalMembers = db.DentistPortalScopes.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId).Select(s => s.MembershipId);
        var memberQuery = db.Memberships.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.Status == MembershipStatus.Active
                && !portalMembers.Contains(m.MembershipId));
        if (branchId.HasValue)
            memberQuery = memberQuery.Where(m => m.BranchId == null || m.BranchId == branchId.Value);
        var members = await memberQuery.ToListAsync(ct);
        var userIds = members.Select(m => m.UserId).Distinct().ToList();
        var userIdSet = userIds.ToHashSet();
        var users = await db.Users.AsNoTracking().Where(u => userIdSet.Contains(u.Id))
            .Select(u => new { u.Id, u.DisplayName, u.UserName, u.Email }).ToListAsync(ct);
        var userMap = users.ToDictionary(u => u.Id);
        var memberIds = members.Select(m => m.MembershipId).ToList();
        var skills = await (
            from ms in db.MemberSkills.IgnoreQueryFilters().AsNoTracking()
            join s in db.Skills.IgnoreQueryFilters().AsNoTracking() on ms.SkillId equals s.SkillId
            where ms.OrgId == orgId && memberIds.Contains(ms.MembershipId) && s.OrgId == orgId
            select new { ms.MembershipId, ms.SkillId, s.Name }).ToListAsync(ct);
        var verifiedCounts = await db.SkillEvidence.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId && memberIds.Contains(e.MembershipId) && e.Kind == "Verified")
            .GroupBy(e => e.MembershipId)
            .Select(g => new { MembershipId = g.Key, Count = g.Select(e => e.SkillId).Distinct().Count() })
            .ToDictionaryAsync(x => x.MembershipId, x => x.Count, ct);
        var leaves = await db.LeaveRequests.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && memberIds.Contains(l.MembershipId)
                && l.Status == LeaveRequestStatus.Approved
                && l.FromDate <= toDate && l.ToDate >= fromDate)
            .ToListAsync(ct);
        var leavesByMember = leaves.GroupBy(l => l.MembershipId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<LeaveRequest>)g.ToList());
        var skillsByMember = skills.GroupBy(s => s.MembershipId).ToDictionary(g => g.Key, g => g.ToList());
        return members.OrderBy(m => m.MembershipId).Select(m =>
        {
            userMap.TryGetValue(m.UserId, out var u);
            var name = !string.IsNullOrWhiteSpace(u?.DisplayName) ? u!.DisplayName!
                : !string.IsNullOrWhiteSpace(u?.UserName) ? u!.UserName!
                : !string.IsNullOrWhiteSpace(u?.Email) ? u!.Email!
                : m.MembershipId.ToString("N")[..8];
            var mine = skillsByMember.GetValueOrDefault(m.MembershipId) ?? [];
            return new PlanningMemberRow(m.MembershipId, m.UserId, name, m.BranchId, m.Status.ToString(),
                mine.Select(s => s.SkillId).Distinct().ToList(),
                mine.Select(s => s.Name).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList(),
                verifiedCounts.GetValueOrDefault(m.MembershipId),
                leavesByMember.GetValueOrDefault(m.MembershipId) ?? []);
        }).ToList();
    }

    public async Task<PlanningOverviewFacts> GetOverviewFactsAsync(Guid orgId, Guid? branchId, DateOnly today, CancellationToken ct = default)
    {
        var casesQuery = db.Cases.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.Status == CaseStatus.Accepted);
        if (branchId.HasValue) casesQuery = casesQuery.Where(c => c.BranchId == branchId.Value);
        var cases = await casesQuery.Select(c => new { c.CaseId, c.Status, c.DueDate }).ToListAsync(ct);
        var taskRows = await (
            from t in db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
            join c in casesQuery on t.CaseId equals c.CaseId
            where t.OrgId == orgId
            select new
            {
                t.TaskId, t.CaseId, c.CaseNumber, t.Title, TaskStatus = t.Status,
                TaskPriority = t.Priority, t.DueDate, CaseDueDate = c.DueDate, t.AssignedMembershipId, t.RequiredSkillId,
                t.StatusNote, t.CreatedAtUtc, t.StartedAtUtc, t.CompletedAtUtc, t.CreatedByMembershipId
            }).ToListAsync(ct);
        var open = taskRows.Count(t => t.TaskStatus == ProductionTaskStatus.Open);
        var inProgress = taskRows.Count(t => t.TaskStatus == ProductionTaskStatus.InProgress);
        var blocked = taskRows.Count(t => t.TaskStatus == ProductionTaskStatus.Blocked);
        var overdueOpen = taskRows.Count(t => t.TaskStatus is ProductionTaskStatus.Open or ProductionTaskStatus.InProgress or ProductionTaskStatus.Blocked
            && (t.DueDate ?? t.CaseDueDate) is { } d && d < today);
        var unassignedOpen = taskRows.Count(t => t.TaskStatus == ProductionTaskStatus.Open && t.AssignedMembershipId == null);
        var overdueCases = cases.Count(c => c.DueDate is { } d && d < today);
        var dueSoonCases = cases.Count(c => c.DueDate is { } d && d >= today && d <= today.AddDays(3));
        var blockedSamples = taskRows.Where(t => t.TaskStatus == ProductionTaskStatus.Blocked)
            .OrderBy(t => t.DueDate ?? DateOnly.MaxValue).ThenBy(t => t.TaskId).Take(5)
            .Select(t => new PlanningTaskSourceRow(
                t.TaskId, orgId, t.CaseId, t.CaseNumber, Guid.Empty, branchId,
                "Accepted", t.DueDate, (int)t.TaskPriority, t.Title, null, "Standard", t.TaskStatus.ToString(),
                (int)t.TaskPriority, t.DueDate, t.AssignedMembershipId, t.RequiredSkillId, t.StatusNote,
                t.CreatedByMembershipId, t.CreatedAtUtc, t.StartedAtUtc, t.CompletedAtUtc, false, null, []))
            .ToList();
        var overdueSamples = taskRows.Where(t => t.TaskStatus is ProductionTaskStatus.Open or ProductionTaskStatus.InProgress or ProductionTaskStatus.Blocked
                && (t.DueDate ?? t.CaseDueDate) is { } d && d < today)
            .OrderBy(t => t.DueDate ?? t.CaseDueDate ?? DateOnly.MaxValue).ThenBy(t => t.TaskId).Take(5)
            .Select(t => new PlanningTaskSourceRow(
                t.TaskId, orgId, t.CaseId, t.CaseNumber, Guid.Empty, branchId,
                "Accepted", t.CaseDueDate, (int)t.TaskPriority, t.Title, null, "Standard", t.TaskStatus.ToString(),
                (int)t.TaskPriority, t.DueDate, t.AssignedMembershipId, t.RequiredSkillId, t.StatusNote,
                t.CreatedByMembershipId, t.CreatedAtUtc, t.StartedAtUtc, t.CompletedAtUtc, false, null, []))
            .ToList();
        return new PlanningOverviewFacts(open, inProgress, blocked, overdueOpen, unassignedOpen,
            cases.Count, overdueCases, dueSoonCases, blockedSamples, overdueSamples);
    }

    public async Task<List<PlanningTaskStateRow>> GetTaskStatesAsync(Guid orgId, IReadOnlyCollection<Guid> taskIds, CancellationToken ct = default)
    {
        var ids = taskIds.Distinct().ToList();
        if (ids.Count == 0) return [];
        return await (
            from t in db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
            join c in db.Cases.IgnoreQueryFilters().AsNoTracking() on t.CaseId equals c.CaseId
            where t.OrgId == orgId && ids.Contains(t.TaskId) && c.OrgId == orgId
            select new PlanningTaskStateRow(t.TaskId, t.CaseId, c.CaseNumber, t.Title, t.Status.ToString(),
                t.StatusNote, t.AssignedMembershipId, t.DueDate, t.StartedAtUtc, t.CompletedAtUtc)).ToListAsync(ct);
    }

    public async Task<List<PlanningRecentEventRow>> GetRecentProductionEventsAsync(Guid orgId, Guid? branchId, int take, CancellationToken ct = default)
    {
        take = Math.Clamp(take, 1, 50);
        var caseQuery = db.Cases.IgnoreQueryFilters().AsNoTracking().Where(c => c.OrgId == orgId);
        if (branchId.HasValue) caseQuery = caseQuery.Where(c => c.BranchId == branchId.Value);
        return await (
            from e in db.CaseEvents.IgnoreQueryFilters().AsNoTracking()
            join c in caseQuery on e.CaseId equals c.CaseId
            where e.OrgId == orgId && (e.Action.StartsWith("case.task-")
                || e.Action.StartsWith("case.operation-")
                || e.Action.StartsWith("case.qc-")
                || e.Action.StartsWith("case.rework-")
                || e.Action.StartsWith("case.quality-release-"))
            orderby e.CreatedAtUtc descending
            select new PlanningRecentEventRow(e.CreatedAtUtc, e.CaseId, c.CaseNumber, e.Action, e.Detail)).Take(take).ToListAsync(ct);
    }

    public Task<List<PlanningMemberSkillRow>> GetSkillNamesAsync(Guid orgId, IReadOnlyCollection<Guid> skillIds, CancellationToken ct = default)
    {
        var ids = skillIds.Distinct().ToList();
        if (ids.Count == 0) return Task.FromResult(new List<PlanningMemberSkillRow>());
        return db.Skills.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId && ids.Contains(s.SkillId))
            .Select(s => new PlanningMemberSkillRow(s.SkillId, s.SkillId, s.Name)).ToListAsync(ct);
    }

    public async Task<List<Guid>> GetMemberUserIdsForPermissionAsync(Guid orgId, string permission, CancellationToken ct = default)
    {
        return await (
            from m in db.Memberships.IgnoreQueryFilters().AsNoTracking()
            join g in db.MembershipRoleGrants.IgnoreQueryFilters().AsNoTracking() on m.MembershipId equals g.MembershipId
            join p in db.RolePermissions.IgnoreQueryFilters().AsNoTracking() on g.RoleId equals p.RoleId
            where m.OrgId == orgId && m.Status == MembershipStatus.Active && p.Permission == permission
            select m.UserId).Distinct().ToListAsync(ct);
    }

    public Task<Guid?> GetUserIdForMembershipAsync(Guid orgId, Guid membershipId, CancellationToken ct = default) =>
        db.Memberships.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.MembershipId == membershipId)
            .Select(m => (Guid?)m.UserId).FirstOrDefaultAsync(ct);

    public async Task<List<PlanningInventoryItemRow>> GetInventoryItemsAsync(Guid orgId, IReadOnlyCollection<Guid> itemIds, CancellationToken ct = default)
    {
        var ids = itemIds.Distinct().ToList();
        if (ids.Count == 0) return [];
        return await db.InventoryItems.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId && ids.Contains(i.ItemId))
            .Select(i => new PlanningInventoryItemRow(i.ItemId, i.Sku, i.Name, i.Unit,
                i.ItemStatus == InventoryItemStatus.Active)).ToListAsync(ct);
    }

    // ---- Optimization runs ----
    public Task<OptimizationRun?> GetRunAsync(Guid orgId, Guid runId, CancellationToken ct = default) =>
        db.OptimizationRuns.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.OrgId == orgId && r.RunId == runId, ct);

    public async Task<OptimizationRun?> ReloadRunAsync(Guid orgId, Guid runId, CancellationToken ct = default)
    {
        var tracked = db.OptimizationRuns.Local
            .FirstOrDefault(r => r.OrgId == orgId && r.RunId == runId);
        if (tracked is not null)
        {
            await db.Entry(tracked).ReloadAsync(ct);
            return tracked;
        }
        return await db.OptimizationRuns.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.OrgId == orgId && r.RunId == runId, ct);
    }

    public Task<OptimizationRun?> FindRunByIdempotencyKeyAsync(Guid orgId, string key, CancellationToken ct = default) =>
        db.OptimizationRuns.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.OrgId == orgId && r.IdempotencyKey == key, ct);

    public Task<List<OptimizationRun>> ListRunsAsync(Guid orgId, Guid? branchId, int take, CancellationToken ct = default)
    {
        take = Math.Clamp(take, 1, 100);
        var query = db.OptimizationRuns.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId);
        if (branchId.HasValue) query = query.Where(r => r.BranchId == branchId.Value);
        return query.OrderByDescending(r => r.CreatedAtUtc).ThenByDescending(r => r.RunId).Take(take).ToListAsync(ct);
    }

    public Task<List<OptimizationRun>> ListPublishedRunsAsync(Guid orgId, Guid? branchId, CancellationToken ct = default)
    {
        var query = db.OptimizationRuns.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.Status == OptimizationRunStatuses.Published);
        if (branchId.HasValue) query = query.Where(r => r.BranchId == branchId.Value);
        return query.OrderByDescending(r => r.PublishedAtUtc).ThenByDescending(r => r.CreatedAtUtc).ToListAsync(ct);
    }

    public Task<List<OptimizationRun>> ListPublishedAndSupersededRunsAsync(Guid orgId, Guid? branchId, int take, CancellationToken ct = default)
    {
        take = Math.Clamp(take, 1, 100);
        var query = db.OptimizationRuns.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId
                && (r.Status == OptimizationRunStatuses.Published || r.Status == OptimizationRunStatuses.Superseded));
        if (branchId.HasValue) query = query.Where(r => r.BranchId == branchId.Value);
        return query.OrderByDescending(r => r.PublishedAtUtc ?? r.CreatedAtUtc)
            .ThenByDescending(r => r.CreatedAtUtc).Take(take).ToListAsync(ct);
    }

    public Task<int> CountPendingRunsAsync(Guid orgId, Guid? branchId, CancellationToken ct = default)
    {
        var query = db.OptimizationRuns.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && (r.Status == OptimizationRunStatuses.Proposed
                || r.Status == OptimizationRunStatuses.UnderReview
                || r.Status == OptimizationRunStatuses.Approved));
        if (branchId.HasValue) query = query.Where(r => r.BranchId == branchId.Value);
        return query.CountAsync(ct);
    }

    // ---- Activations ----
    public Task<ProductionScheduleActivation?> GetActivationAsync(Guid orgId, Guid branchKey, CancellationToken ct = default) =>
        db.ProductionScheduleActivations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.OrgId == orgId && a.BranchKey == branchKey, ct);

    public async Task AddActivationAsync(ProductionScheduleActivation activation, CancellationToken ct = default) =>
        await db.ProductionScheduleActivations.AddAsync(activation, ct);

    public Task UpdateActivationAsync(ProductionScheduleActivation activation, CancellationToken ct = default)
    {
        if (db.Entry(activation).State == EntityState.Detached) db.ProductionScheduleActivations.Update(activation);
        return Task.CompletedTask;
    }

    public async Task<List<ScheduleAllocation>> ListPublishedAllocationsExcludingAsync(
        Guid orgId, Guid? branchId, IReadOnlyCollection<Guid> excludeVersionIds, CancellationToken ct = default)
    {
        var excluded = excludeVersionIds.ToList();
        return await (
            from p in db.SchedulePlans.IgnoreQueryFilters().AsNoTracking()
            join v in db.ScheduleVersions.IgnoreQueryFilters().AsNoTracking() on p.CurrentVersionId equals v.VersionId
            join a in db.ScheduleAllocations.IgnoreQueryFilters().AsNoTracking() on v.VersionId equals a.VersionId
            where p.OrgId == orgId && a.OrgId == orgId
                && (p.Status == "Published" || p.Status == "Active") && v.Status == "Published"
                && !excluded.Contains(v.VersionId)
                && (branchId == null || p.BranchId == branchId || p.BranchId == null)
            select a).ToListAsync(ct);
    }

    public async Task<List<PlanningCaseRow>> GetAcceptedCasesAsync(Guid orgId, Guid? branchId, CancellationToken ct = default)
    {
        var query = db.Cases.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.Status == CaseStatus.Accepted);
        if (branchId.HasValue) query = query.Where(c => c.BranchId == branchId.Value || c.BranchId == null);
        var rows = await query.Select(c => new { c.CaseId, c.CaseNumber, c.DueDate, c.Status, c.BranchId, c.Priority })
            .ToListAsync(ct);
        return rows.Select(c => new PlanningCaseRow(c.CaseId, c.CaseNumber, c.DueDate,
            c.Status.ToString(), c.BranchId, c.Priority.ToString())).ToList();
    }

    public async Task AddRunAsync(OptimizationRun run, CancellationToken ct = default) =>
        await db.OptimizationRuns.AddAsync(run, ct);

    public Task UpdateRunAsync(OptimizationRun run, CancellationToken ct = default)
    {
        if (db.Entry(run).State == EntityState.Detached) db.OptimizationRuns.Update(run);
        return Task.CompletedTask;
    }

    public Task<int> CountPublishedRunsAsync(Guid orgId, CancellationToken ct = default) =>
        db.OptimizationRuns.IgnoreQueryFilters().CountAsync(r =>
            r.OrgId == orgId && r.Status == OptimizationRunStatuses.Published, ct);

    // ---- Simulations ----
    public Task<OptimizationSimulation?> GetSimulationAsync(Guid orgId, Guid simulationId, CancellationToken ct = default) =>
        db.OptimizationSimulations.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.OrgId == orgId && s.SimulationId == simulationId, ct);

    public Task<List<OptimizationSimulation>> ListSimulationsAsync(Guid orgId, Guid? branchId, int take, CancellationToken ct = default)
    {
        take = Math.Clamp(take, 1, 100);
        var query = db.OptimizationSimulations.IgnoreQueryFilters().AsNoTracking().Where(s => s.OrgId == orgId);
        if (branchId.HasValue) query = query.Where(s => s.BranchId == branchId.Value);
        return query.OrderByDescending(s => s.CreatedAtUtc).ThenByDescending(s => s.SimulationId).Take(take).ToListAsync(ct);
    }

    public async Task AddSimulationAsync(OptimizationSimulation simulation, CancellationToken ct = default) =>
        await db.OptimizationSimulations.AddAsync(simulation, ct);

    public Task UpdateSimulationAsync(OptimizationSimulation simulation, CancellationToken ct = default)
    {
        if (db.Entry(simulation).State == EntityState.Detached) db.OptimizationSimulations.Update(simulation);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
