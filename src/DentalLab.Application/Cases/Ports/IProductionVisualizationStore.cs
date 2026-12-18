// Application port (module-local contract lives under a Ports namespace).

using DentalLab.Application.Identity;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Cases.Ports;

/// <summary>Infrastructure seam for the composed read model. Implementations
/// must apply OrgId explicitly (tenant isolation) and must not mutate state.</summary>
public interface IProductionVisualizationStore
{
    Task<ProductionVisualizationOverview> GetOverviewAsync(
        Guid orgId, Guid? branchId = null, CancellationToken ct = default);
    Task<(IReadOnlyList<ProductionJobSummary> Items, int Total)> ListJobsAsync(
        Guid orgId, ProductionVisualizationScope scope, ProductionVisualizationQuery query,
        CancellationToken ct = default);
    Task<ProductionJobDetail?> GetJobAsync(
        Guid orgId, Guid taskId, ProductionVisualizationScope scope,
        CancellationToken ct = default);
}
