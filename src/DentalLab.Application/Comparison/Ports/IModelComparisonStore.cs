// MP16: persistence port for immutable model comparisons.

using DentalLab.Domain.Files;

namespace DentalLab.Application.Comparison.Ports;

public interface IModelComparisonStore
{
    Task<MeshComparison?> GetAsync(Guid orgId, Guid comparisonId, CancellationToken ct = default);
    Task<List<MeshComparison>> ListForAssetsAsync(
        Guid orgId, IReadOnlyList<Guid> assetIds, CancellationToken ct = default);
    Task<MeshComparison?> FindReusableAsync(
        Guid orgId, Guid referenceAssetId, Guid targetAssetId,
        string referenceSha256, string targetSha256,
        string algorithmVersion, string configurationHash, CancellationToken ct = default);
    Task AddAsync(MeshComparison comparison, CancellationToken ct = default);
}
