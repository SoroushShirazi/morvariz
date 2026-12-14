// MP14: thin EF store for immutable mesh analyses and findings.
// Reads use IgnoreQueryFilters + explicit org checks; guards live in the service.

using DentalLab.Application.Mesh.Ports;
using DentalLab.Domain.Files;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Files;

public sealed class MeshAnalysisStore(OperationsDbContext db) : IMeshAnalysisStore
{
    public Task<MeshAnalysis?> GetAsync(Guid orgId, Guid analysisId, CancellationToken ct = default) =>
        db.MeshAnalyses.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.OrgId == orgId && a.AnalysisId == analysisId, ct);

    public Task<List<MeshAnalysis>> ListByAssetAsync(
        Guid orgId, Guid assetId, int cap, CancellationToken ct = default) =>
        db.MeshAnalyses.IgnoreQueryFilters()
            .Where(a => a.OrgId == orgId && a.AssetId == assetId)
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(Math.Clamp(cap, 1, 100)).ToListAsync(ct);

    public Task<MeshAnalysis?> FindReusableAsync(
        Guid orgId, Guid assetId, int assetVersion, string analyzerVersion,
        string sourceSha256, CancellationToken ct = default) =>
        db.MeshAnalyses.IgnoreQueryFilters()
            .Where(a => a.OrgId == orgId && a.AssetId == assetId && a.AssetVersion == assetVersion &&
                a.AnalyzerVersion == analyzerVersion && a.SourceSha256 == sourceSha256 &&
                (a.Status == MeshAnalysisStatuses.Completed || a.Status == MeshAnalysisStatuses.Unsupported))
            .OrderByDescending(a => a.CreatedAtUtc).FirstOrDefaultAsync(ct);

    public Task AddAsync(MeshAnalysis analysis, CancellationToken ct = default)
    {
        db.MeshAnalyses.Add(analysis);
        return Task.CompletedTask;
    }

    public Task AddFindingsAsync(IReadOnlyList<MeshAnalysisFinding> findings, CancellationToken ct = default)
    {
        if (findings.Count > 0) db.MeshAnalysisFindings.AddRange(findings);
        return Task.CompletedTask;
    }

    public Task<List<MeshAnalysisFinding>> ListFindingsAsync(
        Guid orgId, Guid analysisId, CancellationToken ct = default) =>
        db.MeshAnalysisFindings.IgnoreQueryFilters()
            .Where(f => f.OrgId == orgId && f.AnalysisId == analysisId)
            .OrderBy(f => f.Severity).ThenBy(f => f.Code).ToListAsync(ct);

    public Task<MeshAnalysisFinding?> GetFindingAsync(
        Guid orgId, Guid findingId, CancellationToken ct = default) =>
        db.MeshAnalysisFindings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.OrgId == orgId && f.FindingId == findingId, ct);

    public Task UpdateFindingAsync(MeshAnalysisFinding finding, CancellationToken ct = default)
    {
        if (db.Entry(finding).State == EntityState.Detached) db.MeshAnalysisFindings.Update(finding);
        return Task.CompletedTask;
    }

    public Task<List<MeshDerivedAsset>> ListDerivedAsync(
        Guid orgId, Guid analysisId, CancellationToken ct = default) =>
        db.MeshDerivedAssets.IgnoreQueryFilters()
            .Where(d => d.OrgId == orgId && d.AnalysisId == analysisId)
            .OrderByDescending(d => d.CreatedAtUtc).ToListAsync(ct);

    public Task AddDerivedAsync(MeshDerivedAsset derived, CancellationToken ct = default)
    {
        db.MeshDerivedAssets.Add(derived);
        return Task.CompletedTask;
    }
}
