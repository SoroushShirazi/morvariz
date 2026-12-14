// MP26: bounded, org-pinned read model and insight-review persistence.
// Application owns every calculation; infrastructure only loads rows.

using DentalLab.Domain.Cases;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.QualityIntelligence.Ports;

public sealed record QualityAnalyticsRawData(
    int Cap,
    IReadOnlyList<QualityInspection> Inspections,
    IReadOnlyList<InspectionObservation> Observations,
    IReadOnlyList<Nonconformance> Nonconformances,
    IReadOnlyList<QualityInvestigation> Investigations,
    IReadOnlyList<CorrectiveAction> CorrectiveActions,
    IReadOnlyList<QualityHold> Holds,
    IReadOnlyList<ProductionTask> Tasks,
    IReadOnlyList<ProductionOperation> Operations,
    IReadOnlyList<Case> Cases,
    IReadOnlyList<QualityTemplate> Templates,
    IReadOnlyList<QualityTemplateRevision> Revisions,
    IReadOnlyList<DentalLab.Domain.Equipment.Equipment> Equipment,
    IReadOnlyList<Workcell> Workcells,
    IReadOnlyList<WorkcellEquipmentLink> WorkcellLinks,
    IReadOnlyList<StockMovement> StockMovements,
    IReadOnlyList<InventoryItem> InventoryItems);

public interface IQualityAnalyticsStore
{
    Task<QualityAnalyticsRawData> LoadAsync(
        Guid orgId, DateTimeOffset since, CancellationToken ct = default);
}

public interface IQualityInsightStore
{
    Task<QualityInsight?> GetByKeyAsync(
        Guid orgId, string insightKey, CancellationToken ct = default);
    Task<IReadOnlyList<QualityInsight>> ListAsync(
        Guid orgId, int take, CancellationToken ct = default);
    Task AddAsync(QualityInsight insight, CancellationToken ct = default);
    Task UpdateAsync(QualityInsight insight, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
