// MP16: EF store for immutable model comparisons.

using DentalLab.Application.Comparison.Ports;
using DentalLab.Domain.Files;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Files;

public sealed class ModelComparisonStore(OperationsDbContext db) : IModelComparisonStore
{
    public Task<MeshComparison?> GetAsync(Guid orgId, Guid comparisonId, CancellationToken ct = default) =>
        db.MeshComparisons.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.OrgId == orgId && c.ComparisonId == comparisonId, ct);

    public Task<List<MeshComparison>> ListForAssetsAsync(
        Guid orgId, IReadOnlyList<Guid> assetIds, CancellationToken ct = default) =>
        db.MeshComparisons.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId &&
                (assetIds.Contains(c.TargetAssetId) || assetIds.Contains(c.ReferenceAssetId)))
            .OrderByDescending(c => c.CreatedAtUtc).Take(100).ToListAsync(ct);

    public Task<MeshComparison?> FindReusableAsync(
        Guid orgId, Guid referenceAssetId, Guid targetAssetId,
        string referenceSha256, string targetSha256,
        string algorithmVersion, string configurationHash, CancellationToken ct = default) =>
        db.MeshComparisons.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.ReferenceAssetId == referenceAssetId &&
                c.TargetAssetId == targetAssetId && c.ReferenceSha256 == referenceSha256 &&
                c.TargetSha256 == targetSha256 && c.AlgorithmVersion == algorithmVersion &&
                c.ConfigurationHash == configurationHash &&
                (c.Status == MeshComparisonStatuses.Completed ||
                 c.Status == MeshComparisonStatuses.CompletedWithLimitations ||
                 c.Status == MeshComparisonStatuses.Incompatible))
            .OrderByDescending(c => c.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);

    public Task AddAsync(MeshComparison comparison, CancellationToken ct = default)
    {
        db.MeshComparisons.Add(comparison);
        return Task.CompletedTask;
    }
}
