// Phase 28: persistence seam for definitions, versions, executions, approvals
// and schedules. Every query is tenant-scoped.

using DentalLab.Domain.Automation;

namespace DentalLab.Application.Automation.Ports;

public interface IAutomationStore
{
    Task<AutomationDefinition?> GetDefinitionAsync(Guid orgId, Guid automationId, CancellationToken ct = default);
    Task<List<AutomationDefinition>> ListDefinitionsAsync(Guid orgId, CancellationToken ct = default);
    Task AddDefinitionAsync(AutomationDefinition definition, CancellationToken ct = default);
    Task UpdateDefinitionAsync(AutomationDefinition definition, CancellationToken ct = default);
    Task DeleteDefinitionAsync(AutomationDefinition definition, CancellationToken ct = default);

    Task<AutomationVersion?> GetVersionAsync(Guid orgId, Guid versionId, CancellationToken ct = default);
    Task<List<AutomationVersion>> ListVersionsAsync(Guid orgId, Guid automationId, CancellationToken ct = default);
    Task<int> NextVersionNumberAsync(Guid orgId, Guid automationId, CancellationToken ct = default);
    Task AddVersionAsync(AutomationVersion version, CancellationToken ct = default);
    Task UpdateVersionAsync(AutomationVersion version, CancellationToken ct = default);

    Task AddApprovalAsync(AutomationApproval approval, CancellationToken ct = default);
    Task<List<AutomationApproval>> ListApprovalsAsync(Guid orgId, Guid automationId, CancellationToken ct = default);

    Task AddExecutionAsync(AutomationExecution execution, CancellationToken ct = default);
    Task UpdateExecutionAsync(AutomationExecution execution, CancellationToken ct = default);
    Task<AutomationExecution?> GetExecutionAsync(Guid orgId, Guid executionId, CancellationToken ct = default);
    Task<bool> IsCancelRequestedAsync(Guid orgId, Guid executionId, CancellationToken ct = default);
    Task<AutomationExecution?> FindExecutionByKeyAsync(Guid orgId, string key, CancellationToken ct = default);
    Task<List<AutomationExecution>> ListExecutionsAsync(Guid orgId, Guid automationId, int take, CancellationToken ct = default);
    Task AddNodeExecutionAsync(AutomationNodeExecution node, CancellationToken ct = default);
    Task<List<AutomationNodeExecution>> ListNodeExecutionsAsync(Guid orgId, Guid executionId, CancellationToken ct = default);

    Task AddScheduleAsync(AutomationSchedule schedule, CancellationToken ct = default);
    Task UpdateScheduleAsync(AutomationSchedule schedule, CancellationToken ct = default);
    Task<List<AutomationSchedule>> ListSchedulesAsync(Guid orgId, Guid automationId, CancellationToken ct = default);
    Task<List<AutomationSchedule>> ListDueSchedulesAsync(DateTimeOffset nowUtc, int take, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}
