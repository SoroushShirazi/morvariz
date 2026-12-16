// M08: production store implementations (thin EF wrappers; rules live in ProductionService).

using DentalLab.Application.Cases.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Cases.Stores;

public sealed class ProductionTaskStore(OperationsDbContext db) : IProductionTaskStore
{
    public Task<ProductionTask?> GetAsync(Guid taskId, CancellationToken ct = default) =>
        db.ProductionTasks.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.TaskId == taskId, ct);

    public async Task<TaskPage> SearchAsync(Guid orgId, Guid? caseId, Guid? assignedTo, bool onlyUnassigned,
        string? status, string? kind, bool overdueOnly = false, DateOnly today = default,
        string? priority = null, string? sort = null,
        int page = 1, int pageSize = 50, CancellationToken ct = default, bool undatedOnly = false,
        Guid? branchId = null, string? query = null)
    {
        var q = db.ProductionTasks.IgnoreQueryFilters().AsNoTracking().Where(t => t.OrgId == orgId);
        if (caseId.HasValue) q = q.Where(t => t.CaseId == caseId.Value);
        if (branchId.HasValue)
            q = q.Where(t => db.Cases.IgnoreQueryFilters()
                .Any(c => c.OrgId == orgId && c.CaseId == t.CaseId && c.BranchId == branchId.Value));
        if (assignedTo.HasValue) q = q.Where(t => t.AssignedMembershipId == assignedTo.Value);
        if (onlyUnassigned) q = q.Where(t => t.AssignedMembershipId == null);
        if (status is not null && Enum.TryParse<ProductionTaskStatus>(status, ignoreCase: true, out var st))
            q = q.Where(t => t.Status == st);
        if (kind is not null && Enum.TryParse<ProductionTaskKind>(kind, ignoreCase: true, out var kd))
            q = q.Where(t => t.Kind == kd);
        if (priority is not null && Enum.TryParse<ProductionTaskPriority>(priority, ignoreCase: true, out var pr))
            q = q.Where(t => t.Priority == pr);
        if (overdueOnly)
            q = q.Where(t => t.DueDate != null && t.DueDate < today
                && t.Status != ProductionTaskStatus.Completed
                && t.Status != ProductionTaskStatus.Cancelled);
        if (undatedOnly)
            q = q.Where(t => t.DueDate == null);
        // Queue-wide text search (title/notes/status note), applied before paging
        // so a match on any page is found rather than silently missing.
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(t => t.Title.Contains(term)
                || (t.Notes != null && t.Notes.Contains(term))
                || (t.StatusNote != null && t.StatusNote.Contains(term)));
        }
        var total = await q.CountAsync(ct);
        IOrderedQueryable<ProductionTask> ordered = (sort ?? "created") switch
        {
            // Triage order: most urgent first, undated last, newest first within a band.
            "priority" => q.OrderByDescending(t => t.Priority)
                .ThenBy(t => t.DueDate == null).ThenBy(t => t.DueDate)
                .ThenByDescending(t => t.CreatedAtUtc),
            // Earliest due first, undated last.
            "due" => q.OrderBy(t => t.DueDate == null).ThenBy(t => t.DueDate)
                .ThenByDescending(t => t.CreatedAtUtc),
            _ => q.OrderByDescending(t => t.CreatedAtUtc),
        };
        var items = await ordered
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new TaskPage(items, total);
    }

    public Task<int> CountOpenAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.ProductionTasks.IgnoreQueryFilters().CountAsync(t => t.OrgId == orgId && t.CaseId == caseId &&
            (t.Status == ProductionTaskStatus.Open || t.Status == ProductionTaskStatus.InProgress ||
             t.Status == ProductionTaskStatus.Blocked), ct);

    public Task<List<ProductionTask>> ListByParentAsync(Guid orgId, Guid parentTaskId, CancellationToken ct) =>
        db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId && t.ParentTaskId == parentTaskId)
            .OrderBy(t => t.CreatedAtUtc).ToListAsync(ct);

    public Task AddAsync(ProductionTask task, CancellationToken ct = default)
    {
        db.ProductionTasks.Add(task);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(ProductionTask task, CancellationToken ct = default)
    {
        var tracked = db.ProductionTasks.Local.FirstOrDefault(x => x.TaskId == task.TaskId);
        if (tracked is not null && !ReferenceEquals(tracked, task))
            db.Entry(tracked).CurrentValues.SetValues(task);
        else if (db.Entry(task).State == EntityState.Detached)
            db.ProductionTasks.Update(task);
        return Task.CompletedTask;
    }
}

public sealed class TaskCommentStore(OperationsDbContext db) : ITaskCommentStore
{
    public Task<List<TaskComment>> ListByTaskAsync(Guid orgId, Guid taskId, CancellationToken ct = default) =>
        db.TaskComments.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.TaskId == taskId)
            .OrderBy(c => c.CreatedAtUtc).ToListAsync(ct);

    public Task AddAsync(TaskComment comment, CancellationToken ct = default)
    {
        db.TaskComments.Add(comment);
        return Task.CompletedTask;
    }
}

public sealed class TaskChecklistStore(OperationsDbContext db) : ITaskChecklistStore
{
    public Task<TaskChecklistItem?> GetAsync(Guid itemId, CancellationToken ct = default) =>
        db.TaskChecklistItems.IgnoreQueryFilters().FirstOrDefaultAsync(i => i.ItemId == itemId, ct);

    public Task<List<TaskChecklistItem>> ListByTaskAsync(Guid orgId, Guid taskId, CancellationToken ct = default) =>
        db.TaskChecklistItems.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId && i.TaskId == taskId)
            .OrderBy(i => i.Position).ThenBy(i => i.CreatedAtUtc).ToListAsync(ct);

    public Task<int> CountOpenAsync(Guid orgId, Guid taskId, CancellationToken ct = default) =>
        db.TaskChecklistItems.IgnoreQueryFilters()
            .CountAsync(i => i.OrgId == orgId && i.TaskId == taskId && !i.IsDone, ct);

    public Task AddAsync(TaskChecklistItem item, CancellationToken ct = default)
    {
        db.TaskChecklistItems.Add(item);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(TaskChecklistItem item, CancellationToken ct = default)
    {
        var tracked = db.TaskChecklistItems.Local.FirstOrDefault(x => x.ItemId == item.ItemId);
        if (tracked is not null && !ReferenceEquals(tracked, item))
            db.Entry(tracked).CurrentValues.SetValues(item);
        else if (db.Entry(item).State == EntityState.Detached)
            db.TaskChecklistItems.Update(item);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(TaskChecklistItem item, CancellationToken ct = default)
    {
        var tracked = db.TaskChecklistItems.Local.FirstOrDefault(x => x.ItemId == item.ItemId);
        db.TaskChecklistItems.Remove(tracked ?? item);
        return Task.CompletedTask;
    }
}

public sealed class TaskDependencyStore(OperationsDbContext db) : ITaskDependencyStore
{
    public Task<List<TaskDependency>> ListByTaskAsync(Guid orgId, Guid taskId, CancellationToken ct = default) =>
        db.TaskDependencies.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId && d.TaskId == taskId)
            .OrderBy(d => d.CreatedAtUtc).ToListAsync(ct);

    public Task<List<TaskDependency>> ListByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.TaskDependencies.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId && db.ProductionTasks.IgnoreQueryFilters()
                .Any(t => t.TaskId == d.TaskId && t.CaseId == caseId))
            .ToListAsync(ct);

    public Task<bool> ExistsAsync(Guid orgId, Guid taskId, Guid dependsOnTaskId, CancellationToken ct = default) =>
        db.TaskDependencies.IgnoreQueryFilters().AnyAsync(
            d => d.OrgId == orgId && d.TaskId == taskId && d.DependsOnTaskId == dependsOnTaskId, ct);

    public Task AddAsync(TaskDependency edge, CancellationToken ct = default)
    {
        db.TaskDependencies.Add(edge);
        return Task.CompletedTask;
    }

    public Task RemoveByKeyAsync(Guid orgId, Guid taskId, Guid dependsOnTaskId, CancellationToken ct = default)
    {
        // Key-based delete: never re-attaches a second instance when the context
        // already tracks this edge (G12-S1 precedent — tracked-entity conflict).
        var tracked = db.TaskDependencies.Local
            .FirstOrDefault(d => d.TaskId == taskId && d.DependsOnTaskId == dependsOnTaskId);
        if (tracked is not null)
        {
            db.TaskDependencies.Remove(tracked);
            return Task.CompletedTask;
        }
        var stub = new TaskDependency { TaskId = taskId, DependsOnTaskId = dependsOnTaskId, OrgId = orgId };
        db.TaskDependencies.Attach(stub);
        db.TaskDependencies.Remove(stub);
        return Task.CompletedTask;
    }
}

public sealed class QualityInspectionStore(OperationsDbContext db) : IQualityInspectionStore
{
    public Task<QualityInspection?> GetAsync(Guid inspectionId, CancellationToken ct = default) =>
        db.QualityInspections.IgnoreQueryFilters().FirstOrDefaultAsync(i => i.InspectionId == inspectionId, ct);

    public Task<List<QualityInspection>> ListForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.QualityInspections.IgnoreQueryFilters().AsNoTracking().Where(i => i.OrgId == orgId && i.CaseId == caseId)
            .OrderBy(i => i.CreatedAtUtc).ToListAsync(ct);

    public Task<List<QualityInspection>> ListRecentFailsAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.QualityInspections.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId && i.Verdict == InspectionVerdict.Fail)
            .OrderByDescending(i => i.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task<List<QualityInspection>> ListRecentAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.QualityInspections.IgnoreQueryFilters().AsNoTracking().Where(i => i.OrgId == orgId)
            .OrderByDescending(i => i.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task<List<Guid>> ListInspectedCaseIdsAsync(Guid orgId, CancellationToken ct = default) =>
        db.QualityInspections.IgnoreQueryFilters().AsNoTracking().Where(i => i.OrgId == orgId)
            .Select(i => i.CaseId).Distinct().ToListAsync(ct);

    public Task<List<QualityInspection>> ListPendingReviewAsync(Guid orgId, int cap,
        CancellationToken ct = default) =>
        db.QualityInspections.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId
                && (i.ReviewStatus == InspectionReviewStatus.PendingReview
                    || i.ReviewStatus == InspectionReviewStatus.ChangesRequested))
            .OrderBy(i => i.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddAsync(QualityInspection inspection, CancellationToken ct = default)
    {
        db.QualityInspections.Add(inspection);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(QualityInspection inspection, CancellationToken ct = default)
    {
        var tracked = db.QualityInspections.Local.FirstOrDefault(x => x.InspectionId == inspection.InspectionId);
        if (tracked is not null && !ReferenceEquals(tracked, inspection))
            db.Entry(tracked).CurrentValues.SetValues(inspection);
        else if (db.Entry(inspection).State == EntityState.Detached)
            db.QualityInspections.Update(inspection);
        return Task.CompletedTask;
    }
}

// Batch82: handoff store (thin EF wrapper; lifecycle rules live in DesignHandoffService).
public sealed class DesignHandoffStore(OperationsDbContext db) : IDesignHandoffStore
{
    public Task<DesignHandoff?> GetAsync(Guid handoffId, CancellationToken ct = default) =>
        db.DesignHandoffs.IgnoreQueryFilters().FirstOrDefaultAsync(h => h.HandoffId == handoffId, ct);

    public Task<List<DesignHandoff>> ListForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.DesignHandoffs.IgnoreQueryFilters().AsNoTracking()
            .Where(h => h.OrgId == orgId && h.CaseId == caseId)
            .OrderByDescending(h => h.CreatedAtUtc).ToListAsync(ct);

    public Task<List<DesignHandoff>> ListForTaskAsync(Guid orgId, Guid taskId, CancellationToken ct = default) =>
        db.DesignHandoffs.IgnoreQueryFilters().AsNoTracking()
            .Where(h => h.OrgId == orgId && h.TaskId == taskId)
            .OrderByDescending(h => h.CreatedAtUtc).ToListAsync(ct);

    // Batch83: team-visible incoming queue (Active handoffs with no receiving
    // task yet). Bounded newest-first; permission gating lives in the service.
    public Task<List<DesignHandoff>> ListIncomingAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.DesignHandoffs.IgnoreQueryFilters().AsNoTracking()
            .Where(h => h.OrgId == orgId && h.Status == DesignHandoffStatus.Active && h.TaskId == null)
            .OrderByDescending(h => h.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task<int> CountByStatusAsync(Guid orgId, string status, CancellationToken ct = default) =>
        Enum.TryParse<DesignHandoffStatus>(status, ignoreCase: true, out var st)
            ? db.DesignHandoffs.IgnoreQueryFilters().CountAsync(h => h.OrgId == orgId && h.Status == st, ct)
            : Task.FromResult(0);

    public Task<DesignHandoff?> FindActiveAsync(Guid orgId, Guid caseId, Guid assetId, int assetVersion, CancellationToken ct = default) =>
        db.DesignHandoffs.IgnoreQueryFilters().FirstOrDefaultAsync(h =>
            h.OrgId == orgId && h.CaseId == caseId && h.AssetId == assetId &&
            h.AssetVersion == assetVersion && h.Status == DesignHandoffStatus.Active, ct);

    public Task AddAsync(DesignHandoff handoff, CancellationToken ct = default)
    {
        db.DesignHandoffs.Add(handoff);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(DesignHandoff handoff, CancellationToken ct = default)
    {
        var tracked = db.DesignHandoffs.Local.FirstOrDefault(x => x.HandoffId == handoff.HandoffId);
        if (tracked is not null && !ReferenceEquals(tracked, handoff))
            db.Entry(tracked).CurrentValues.SetValues(handoff);
        else if (db.Entry(handoff).State == EntityState.Detached)
            db.DesignHandoffs.Update(handoff);
        return Task.CompletedTask;
    }
}

// Batch84: traveler store (thin EF wrapper; transitions live in ManufacturingService).
public sealed class ProductionOperationStore(OperationsDbContext db) : IProductionOperationStore
{
    public Task<ProductionOperation?> GetAsync(Guid operationId, CancellationToken ct = default) =>
        db.ProductionOperations.IgnoreQueryFilters().FirstOrDefaultAsync(o => o.OperationId == operationId, ct);

    public Task<List<ProductionOperation>> ListForTaskAsync(Guid orgId, Guid taskId, CancellationToken ct = default) =>
        db.ProductionOperations.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.OrgId == orgId && o.TaskId == taskId)
            .OrderBy(o => o.CreatedAtUtc).ToListAsync(ct);

    public Task<List<ProductionOperation>> ListForEquipmentAsync(Guid orgId, Guid equipmentId, DateTimeOffset? since, int cap, CancellationToken ct = default)
    {
        var q = db.ProductionOperations.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.OrgId == orgId && o.EquipmentId == equipmentId);
        if (since.HasValue) q = q.Where(o => o.CreatedAtUtc >= since.Value);
        return q.OrderByDescending(o => o.CreatedAtUtc).Take(cap).ToListAsync(ct);
    }

    public Task AddAsync(ProductionOperation operation, CancellationToken ct = default)
    {
        db.ProductionOperations.Add(operation);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(ProductionOperation operation, CancellationToken ct = default)
    {
        var tracked = db.ProductionOperations.Local.FirstOrDefault(x => x.OperationId == operation.OperationId);
        if (tracked is not null && !ReferenceEquals(tracked, operation))
            db.Entry(tracked).CurrentValues.SetValues(operation);
        else if (db.Entry(operation).State == EntityState.Detached)
            db.ProductionOperations.Update(operation);
        return Task.CompletedTask;
    }
}

// Phase 34: material requirement store (planned quantities; Inventory owns stock).
public sealed class ProductionMaterialRequirementStore(OperationsDbContext db)
    : IProductionMaterialRequirementStore
{
    public Task<ProductionMaterialRequirement?> GetAsync(Guid requirementId,
        CancellationToken ct = default) =>
        db.ProductionMaterialRequirements.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.RequirementId == requirementId, ct);

    public Task<List<ProductionMaterialRequirement>> ListByTaskAsync(Guid orgId, Guid taskId,
        bool activeOnly, CancellationToken ct = default)
    {
        var q = db.ProductionMaterialRequirements.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.TaskId == taskId);
        if (activeOnly) q = q.Where(r => r.Status == MaterialRequirementStatus.Active);
        return q.OrderBy(r => r.CreatedAtUtc).ToListAsync(ct);
    }

    public Task<ProductionMaterialRequirement?> FindActiveAsync(Guid orgId, Guid taskId,
        Guid itemId, CancellationToken ct = default) =>
        db.ProductionMaterialRequirements.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(r => r.OrgId == orgId && r.TaskId == taskId
                && r.ItemId == itemId && r.Status == MaterialRequirementStatus.Active, ct);

    public Task AddAsync(ProductionMaterialRequirement requirement,
        CancellationToken ct = default)
    {
        db.ProductionMaterialRequirements.Add(requirement);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(ProductionMaterialRequirement requirement,
        CancellationToken ct = default)
    {
        var tracked = db.ProductionMaterialRequirements.Local.FirstOrDefault(x => x.RequirementId == requirement.RequirementId);
        if (tracked is not null && !ReferenceEquals(tracked, requirement))
            db.Entry(tracked).CurrentValues.SetValues(requirement);
        else if (db.Entry(requirement).State == EntityState.Detached)
            db.ProductionMaterialRequirements.Update(requirement);
        return Task.CompletedTask;
    }
}

// Batch84: observation store (append-only; no updates or deletes by design).
public sealed class InspectionObservationStore(OperationsDbContext db) : IInspectionObservationStore
{
    public Task<List<InspectionObservation>> ListForInspectionAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default) =>
        db.InspectionObservations.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.OrgId == orgId && o.InspectionId == inspectionId)
            .OrderBy(o => o.CreatedAtUtc).ToListAsync(ct);

    public Task AddAsync(InspectionObservation observation, CancellationToken ct = default)
    {
        db.InspectionObservations.Add(observation);
        return Task.CompletedTask;
    }
}

// M38: saved-view store (thin EF wrapper; ownership + filter rules live in the service).
public sealed class TaskSavedViewStore(OperationsDbContext db) : ITaskSavedViewStore
{
    public Task<List<TaskSavedView>> ListByOwnerAsync(Guid orgId, Guid ownerMembershipId, CancellationToken ct = default) =>
        db.TaskSavedViews.IgnoreQueryFilters().AsNoTracking()
            .Where(v => v.OrgId == orgId && v.OwnerMembershipId == ownerMembershipId)
            .OrderBy(v => v.Name).ThenBy(v => v.CreatedAtUtc).ToListAsync(ct);

    public Task<TaskSavedView?> GetAsync(Guid viewId, CancellationToken ct = default) =>
        db.TaskSavedViews.IgnoreQueryFilters().FirstOrDefaultAsync(v => v.ViewId == viewId, ct);

    public Task<int> CountByOwnerAsync(Guid orgId, Guid ownerMembershipId, CancellationToken ct = default) =>
        db.TaskSavedViews.IgnoreQueryFilters()
            .CountAsync(v => v.OrgId == orgId && v.OwnerMembershipId == ownerMembershipId, ct);

    public Task AddAsync(TaskSavedView view, CancellationToken ct = default)
    {
        db.TaskSavedViews.Add(view);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(TaskSavedView view, CancellationToken ct = default)
    {
        var tracked = db.TaskSavedViews.Local.FirstOrDefault(x => x.ViewId == view.ViewId);
        if (tracked is not null && !ReferenceEquals(tracked, view))
            db.Entry(tracked).CurrentValues.SetValues(view);
        else if (db.Entry(view).State == EntityState.Detached)
            db.TaskSavedViews.Update(view);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(TaskSavedView view, CancellationToken ct = default)
    {
        var tracked = db.TaskSavedViews.Local.FirstOrDefault(x => x.ViewId == view.ViewId);
        db.TaskSavedViews.Remove(tracked ?? view);
        return Task.CompletedTask;
    }
}
