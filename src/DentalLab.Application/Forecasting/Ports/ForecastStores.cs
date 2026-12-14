// MP25: forecasting persistence/read seams. Infrastructure loads bounded,
// org-scoped rows; Application owns every calculation and decision.

using DentalLab.Domain.Cases;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Forecasting;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Forecasting.Ports;

public sealed record ForecastRawData(
    int Cap,
    IReadOnlyList<ProductionTask> Tasks,
    IReadOnlyList<ProductionOperation> Operations,
    IReadOnlyList<Case> Cases,
    IReadOnlyList<Workcell> Workcells,
    IReadOnlyList<WorkcellEquipmentLink> WorkcellLinks,
    IReadOnlyList<DentalLab.Domain.Equipment.Equipment> Equipment,
    IReadOnlyList<QualityHold> Holds,
    IReadOnlyList<QualityInspection> Inspections,
    IReadOnlyList<TaskDependency> Dependencies);

public interface IForecastDataStore
{
    Task<ForecastRawData> LoadAsync(Guid orgId, DateTimeOffset since, CancellationToken ct = default);
}

public interface IForecastStore
{
    Task<ForecastRun?> GetRunAsync(Guid orgId, Guid runId, CancellationToken ct = default);
    Task<ForecastRun?> FindByDedupeAsync(Guid orgId, string dedupeKey, CancellationToken ct = default);
    Task<IReadOnlyList<ForecastRun>> ListRunsAsync(
        Guid orgId, string? targetKey, string? scopeKind, Guid? scopeId, int take,
        CancellationToken ct = default);
    Task AddRunAsync(ForecastRun run, CancellationToken ct = default);
    Task AddPointsAsync(IReadOnlyList<ForecastPoint> points, CancellationToken ct = default);
    Task<IReadOnlyList<ForecastPoint>> ListPointsAsync(
        Guid orgId, Guid runId, CancellationToken ct = default);

    Task<ForecastScenario?> GetScenarioAsync(Guid orgId, Guid scenarioId, CancellationToken ct = default);
    Task<IReadOnlyList<ForecastScenario>> ListScenariosAsync(
        Guid orgId, int take, CancellationToken ct = default);
    Task AddScenarioAsync(ForecastScenario scenario, CancellationToken ct = default);

    Task AddFeedbackAsync(ForecastFeedback feedback, CancellationToken ct = default);
    Task<IReadOnlyList<ForecastFeedback>> ListFeedbackAsync(
        Guid orgId, int take, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}
