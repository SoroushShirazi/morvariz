// MP14: persistence ports for immutable mesh analyses and reviewable findings.

using DentalLab.Domain.Files;

namespace DentalLab.Application.Mesh.Ports;

public interface IMeshAnalysisStore
{
    Task<MeshAnalysis?> GetAsync(Guid orgId, Guid analysisId, CancellationToken ct = default);
    Task<List<MeshAnalysis>> ListByAssetAsync(Guid orgId, Guid assetId, int cap, CancellationToken ct = default);
    Task<MeshAnalysis?> FindReusableAsync(
        Guid orgId, Guid assetId, int assetVersion, string analyzerVersion,
        string sourceSha256, CancellationToken ct = default);
    Task AddAsync(MeshAnalysis analysis, CancellationToken ct = default);
    Task AddFindingsAsync(IReadOnlyList<MeshAnalysisFinding> findings, CancellationToken ct = default);
    Task<List<MeshAnalysisFinding>> ListFindingsAsync(Guid orgId, Guid analysisId, CancellationToken ct = default);
    Task<MeshAnalysisFinding?> GetFindingAsync(Guid orgId, Guid findingId, CancellationToken ct = default);
    Task UpdateFindingAsync(MeshAnalysisFinding finding, CancellationToken ct = default);

    /// <summary>Derived-asset provenance for one analysis (immutable).</summary>
    Task<List<MeshDerivedAsset>> ListDerivedAsync(Guid orgId, Guid analysisId, CancellationToken ct = default);
    Task AddDerivedAsync(MeshDerivedAsset derived, CancellationToken ct = default);
}
