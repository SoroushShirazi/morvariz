// Persistence seam for the workflow engine. Guards, transitions and audit live in
// WorkflowEngineService; this port only performs tenant-pinned reads/writes.

using DentalLab.Domain.Workflows;

namespace DentalLab.Application.Workflows.Engine;

public interface IWorkflowStore
{
    Task<List<WorkflowDefinition>> ListDefinitionsAsync(Guid orgId, CancellationToken ct = default);
    Task<WorkflowDefinition?> GetDefinitionAsync(Guid orgId, Guid definitionId, CancellationToken ct = default);
    Task AddDefinitionAsync(WorkflowDefinition definition, CancellationToken ct = default);
    Task UpdateDefinitionAsync(WorkflowDefinition definition, CancellationToken ct = default);
    Task<bool> DefinitionNameExistsAsync(Guid orgId, string name, Guid? exceptId, CancellationToken ct = default);

    Task<List<WorkflowVersion>> ListVersionsAsync(Guid orgId, Guid definitionId, CancellationToken ct = default);
    Task<WorkflowVersion?> GetVersionAsync(Guid orgId, Guid versionId, CancellationToken ct = default);
    Task<WorkflowVersion?> GetDraftVersionAsync(Guid orgId, Guid definitionId, CancellationToken ct = default);
    Task<WorkflowVersion?> GetPublishedVersionAsync(Guid orgId, Guid definitionId, CancellationToken ct = default);
    Task<int> NextVersionNumberAsync(Guid orgId, Guid definitionId, CancellationToken ct = default);
    Task AddVersionAsync(WorkflowVersion version, CancellationToken ct = default);
    Task UpdateVersionAsync(WorkflowVersion version, CancellationToken ct = default);
    Task ArchivePublishedVersionsAsync(Guid orgId, Guid definitionId, Guid exceptVersionId, CancellationToken ct = default);

    Task<List<WorkflowStage>> ListStagesAsync(Guid orgId, Guid versionId, CancellationToken ct = default);
    Task<List<WorkflowStage>> ListStagesByIdsAsync(Guid orgId, IReadOnlyCollection<Guid> stageIds, CancellationToken ct = default);
    Task<List<WorkflowTransition>> ListTransitionsAsync(Guid orgId, Guid versionId, CancellationToken ct = default);
    Task ReplaceGraphAsync(Guid orgId, Guid versionId, IReadOnlyList<WorkflowStage> stages,
        IReadOnlyList<WorkflowTransition> transitions, CancellationToken ct = default);

    Task<List<WorkflowInstance>> ListInstancesAsync(Guid orgId, Guid? caseId, string? status,
        int page, int pageSize, CancellationToken ct = default);
    Task<int> CountInstancesAsync(Guid orgId, Guid? caseId, string? status, CancellationToken ct = default);
    Task<List<WorkflowInstance>> ListInstancesByIdsAsync(Guid orgId, IReadOnlyCollection<Guid> instanceIds, CancellationToken ct = default);
    Task<WorkflowInstance?> GetInstanceAsync(Guid orgId, Guid instanceId, CancellationToken ct = default);
    Task AddInstanceAsync(WorkflowInstance instance, CancellationToken ct = default);
    Task UpdateInstanceAsync(WorkflowInstance instance, CancellationToken ct = default);

    Task<List<WorkflowStageInstance>> ListStageInstancesAsync(Guid orgId, Guid instanceId, CancellationToken ct = default);
    Task<WorkflowStageInstance?> GetStageInstanceAsync(Guid orgId, Guid stageInstanceId, CancellationToken ct = default);
    Task AddStageInstanceAsync(WorkflowStageInstance stageInstance, CancellationToken ct = default);
    Task UpdateStageInstanceAsync(WorkflowStageInstance stageInstance, CancellationToken ct = default);

    Task<WorkflowTask?> GetTaskAsync(Guid orgId, Guid taskId, CancellationToken ct = default);
    Task<WorkflowTask?> GetTaskByStageAsync(Guid orgId, Guid stageInstanceId, CancellationToken ct = default);
    Task<List<WorkflowTask>> ListTasksForInstanceAsync(Guid orgId, Guid instanceId, CancellationToken ct = default);
    Task<List<WorkflowTask>> ListTasksAsync(WorkflowTaskFilter filter, CancellationToken ct = default);
    Task<int> CountTasksAsync(WorkflowTaskFilter filter, CancellationToken ct = default);
    Task AddTaskAsync(WorkflowTask task, CancellationToken ct = default);
    Task UpdateTaskAsync(WorkflowTask task, CancellationToken ct = default);
    Task AddAssignmentAsync(WorkflowTaskAssignment assignment, CancellationToken ct = default);
    Task CloseAssignmentsAsync(Guid orgId, Guid taskId, DateTimeOffset atUtc, CancellationToken ct = default);
    Task<List<WorkflowTaskAssignment>> ListAssignmentsAsync(Guid orgId, Guid taskId, CancellationToken ct = default);

    Task AddHistoryAsync(WorkflowTransitionHistory history, CancellationToken ct = default);
    Task<List<WorkflowTransitionHistory>> ListHistoryAsync(Guid orgId, Guid instanceId, CancellationToken ct = default);

    Task<WorkflowCaseHeader?> GetCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<List<WorkflowCaseHeader>> ListCasesAsync(Guid orgId, IReadOnlyCollection<Guid> caseIds, CancellationToken ct = default);
    Task<List<WorkflowMemberView>> ListMembersAsync(Guid orgId, IReadOnlyCollection<Guid>? membershipIds, CancellationToken ct = default);
    Task<WorkflowMemberView?> GetMemberAsync(Guid orgId, Guid membershipId, CancellationToken ct = default);
    Task<List<WorkflowRoleView>> ListRolesAsync(Guid orgId, CancellationToken ct = default);
    Task<List<WorkflowUnitView>> ListUnitsAsync(Guid orgId, CancellationToken ct = default);
    Task<List<Guid>> ListRoleMemberIdsAsync(Guid orgId, Guid roleId, CancellationToken ct = default);
    Task<List<Guid>> ListUnitMemberIdsAsync(Guid orgId, Guid orgUnitId, CancellationToken ct = default);
    Task<List<Guid>> ListUnitIdsForMemberAsync(Guid orgId, Guid membershipId, CancellationToken ct = default);
    Task<bool> MembershipHasRoleAsync(Guid orgId, Guid membershipId, Guid roleId, CancellationToken ct = default);
    Task<bool> MembershipInUnitAsync(Guid orgId, Guid membershipId, Guid orgUnitId, CancellationToken ct = default);
    Task<int> CountOpenTasksAsync(Guid orgId, Guid membershipId, CancellationToken ct = default);
}
