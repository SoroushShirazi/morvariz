// M08: production store contracts (thin stores; lifecycle rules live in ProductionService).

using DentalLab.Domain.Cases;

namespace DentalLab.Application.Cases.Ports;

public sealed record TaskPage(IReadOnlyList<ProductionTask> Items, int Total);

public interface IProductionTaskStore
{
    Task<ProductionTask?> GetAsync(Guid taskId, CancellationToken ct = default);
    Task<TaskPage> SearchAsync(Guid orgId, Guid? caseId, Guid? assignedTo, bool onlyUnassigned,
        string? status, string? kind, bool overdueOnly = false, DateOnly today = default,
        string? priority = null, string? sort = null,
        int page = 1, int pageSize = 50, CancellationToken ct = default, bool undatedOnly = false,
        Guid? branchId = null, string? query = null);
    Task<List<ProductionTask>> ListByParentAsync(Guid orgId, Guid parentTaskId, CancellationToken ct = default);
    Task<int> CountOpenAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task AddAsync(ProductionTask task, CancellationToken ct = default);
    Task UpdateAsync(ProductionTask task, CancellationToken ct = default);
}

public interface ITaskDependencyStore
{
    Task<List<TaskDependency>> ListByTaskAsync(Guid orgId, Guid taskId, CancellationToken ct = default);
    Task<List<TaskDependency>> ListByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<bool> ExistsAsync(Guid orgId, Guid taskId, Guid dependsOnTaskId, CancellationToken ct = default);
    Task AddAsync(TaskDependency edge, CancellationToken ct = default);
    Task RemoveByKeyAsync(Guid orgId, Guid taskId, Guid dependsOnTaskId, CancellationToken ct = default);
}

// M38: saved task-queue views (private per membership; filter shape validated by the service).
public interface ITaskSavedViewStore
{
    Task<List<TaskSavedView>> ListByOwnerAsync(Guid orgId, Guid ownerMembershipId, CancellationToken ct = default);
    Task<TaskSavedView?> GetAsync(Guid viewId, CancellationToken ct = default);
    Task<int> CountByOwnerAsync(Guid orgId, Guid ownerMembershipId, CancellationToken ct = default);
    Task AddAsync(TaskSavedView view, CancellationToken ct = default);
    Task UpdateAsync(TaskSavedView view, CancellationToken ct = default);
    Task RemoveAsync(TaskSavedView view, CancellationToken ct = default);
}

public interface ITaskChecklistStore
{
    Task<TaskChecklistItem?> GetAsync(Guid itemId, CancellationToken ct = default);
    Task<List<TaskChecklistItem>> ListByTaskAsync(Guid orgId, Guid taskId, CancellationToken ct = default);
    Task<int> CountOpenAsync(Guid orgId, Guid taskId, CancellationToken ct = default);
    Task AddAsync(TaskChecklistItem item, CancellationToken ct = default);
    Task UpdateAsync(TaskChecklistItem item, CancellationToken ct = default);
    Task RemoveAsync(TaskChecklistItem item, CancellationToken ct = default);
}

public interface ITaskCommentStore
{
    Task<List<TaskComment>> ListByTaskAsync(Guid orgId, Guid taskId, CancellationToken ct = default);
    Task AddAsync(TaskComment comment, CancellationToken ct = default);
}

public interface IQualityInspectionStore
{
    Task<QualityInspection?> GetAsync(Guid inspectionId, CancellationToken ct = default);
    Task<List<QualityInspection>> ListForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<List<QualityInspection>> ListRecentFailsAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task<List<QualityInspection>> ListRecentAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task<List<Guid>> ListInspectedCaseIdsAsync(Guid orgId, CancellationToken ct = default);
    Task<List<QualityInspection>> ListPendingReviewAsync(Guid orgId, int cap,
        CancellationToken ct = default);
    Task AddAsync(QualityInspection inspection, CancellationToken ct = default);
    Task UpdateAsync(QualityInspection inspection, CancellationToken ct = default);
}

// Batch84: manufacturing traveler rows (thin store; transitions live in ManufacturingService).
public interface IProductionOperationStore
{
    Task<ProductionOperation?> GetAsync(Guid operationId, CancellationToken ct = default);
    Task<List<ProductionOperation>> ListForTaskAsync(Guid orgId, Guid taskId, CancellationToken ct = default);
    /// <summary>Batch87: org-wide operations for one equipment instance
    /// (bounded, newest-first) for equipment impact analysis.</summary>
    Task<List<ProductionOperation>> ListForEquipmentAsync(Guid orgId, Guid equipmentId, DateTimeOffset? since, int cap, CancellationToken ct = default);
    Task AddAsync(ProductionOperation operation, CancellationToken ct = default);
    Task UpdateAsync(ProductionOperation operation, CancellationToken ct = default);
}

// Batch84: per-item QC observations (thin store; rules live in QualityObservationService).
public interface IInspectionObservationStore
{
    Task<List<InspectionObservation>> ListForInspectionAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default);
    Task AddAsync(InspectionObservation observation, CancellationToken ct = default);
}

// Batch82: durable design→production transfer records (thin store; rules live in DesignHandoffService).
public interface IDesignHandoffStore
{
    Task<DesignHandoff?> GetAsync(Guid handoffId, CancellationToken ct = default);
    Task<List<DesignHandoff>> ListForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<List<DesignHandoff>> ListForTaskAsync(Guid orgId, Guid taskId, CancellationToken ct = default);
    Task<DesignHandoff?> FindActiveAsync(Guid orgId, Guid caseId, Guid assetId, int assetVersion, CancellationToken ct = default);
    Task<List<DesignHandoff>> ListIncomingAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task<int> CountByStatusAsync(Guid orgId, string status, CancellationToken ct = default);
    Task AddAsync(DesignHandoff handoff, CancellationToken ct = default);
    Task UpdateAsync(DesignHandoff handoff, CancellationToken ct = default);
}
