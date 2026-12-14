// MP23: read-model seams. Infrastructure loads bounded, org-scoped rows; the
// Application service performs the transparent calculations and insight rules.

using DentalLab.Domain.Cases;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Quality;
using DentalLab.Domain.Workflows;

namespace DentalLab.Application.Workflows.Ports;

public sealed record WorkflowRawData(
    int Cap,
    IReadOnlyList<ProductionTask> Tasks,
    IReadOnlyList<ProductionOperation> Operations,
    IReadOnlyList<TaskDependency> Dependencies,
    IReadOnlyList<QualityInspection> Inspections,
    IReadOnlyList<QualityHold> Holds,
    IReadOnlyList<DesignHandoff> Handoffs,
    IReadOnlyList<CaseEvent> CaseEvents,
    IReadOnlyList<Case> Cases,
    IReadOnlyList<Workcell> Workcells,
    IReadOnlyList<WorkcellEquipmentLink> WorkcellLinks,
    IReadOnlyDictionary<Guid, string> MemberNames,
    IReadOnlyDictionary<Guid, string> CaseNumbers,
    IReadOnlyDictionary<Guid, string> InspectionReasons);

public sealed record WorkflowReadScope(
    bool IncludeCases,
    bool IncludeQuality,
    bool IncludeEquipment);

public interface IWorkflowIntelligenceStore
{
    Task<WorkflowRawData> LoadAsync(
        Guid orgId, DateTimeOffset since, WorkflowReadScope scope,
        CancellationToken ct = default);
}

public interface IWorkflowInsightReviewStore
{
    Task<IReadOnlyList<WorkflowInsightReview>> ListLatestForKeysAsync(
        Guid orgId, IReadOnlyList<string> insightKeys, CancellationToken ct = default);
    Task AddAsync(WorkflowInsightReview review, CancellationToken ct = default);
}
