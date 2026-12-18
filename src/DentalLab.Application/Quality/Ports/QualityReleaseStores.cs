// Phase 35: product release persistence seam. Releases are quality-owned
// decisions; Case, Production, Shipment and Inventory facts stay in their owners.

using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality.Ports;

public interface IQualityReleaseStore
{
    Task<QualityRelease?> GetAsync(Guid releaseId, CancellationToken ct = default);
    Task<List<QualityRelease>> ListForCaseAsync(Guid orgId, Guid caseId,
        CancellationToken ct = default);
    Task<QualityRelease?> FindPendingAsync(Guid orgId, Guid caseId,
        CancellationToken ct = default);
    Task<QualityRelease?> FindApprovedAsync(Guid orgId, Guid caseId,
        CancellationToken ct = default);
    Task<(List<QualityRelease> Items, int Total)> SearchAsync(Guid orgId, string? status,
        Guid? caseId, int page, int pageSize, CancellationToken ct = default);
    Task AddAsync(QualityRelease release, CancellationToken ct = default);
    Task UpdateAsync(QualityRelease release, CancellationToken ct = default);
}
