// Studio: measurement store (thin EF wrapper; guards live in StudioService).
// Reads use IgnoreQueryFilters + explicit org checks (defense in depth, M04 convention).

using DentalLab.Application.Studio.Ports;
using DentalLab.Domain.Studio;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Studio;

public sealed class MeasurementStore(OperationsDbContext db) : IMeasurementStore
{
    public Task<List<CaseMeasurement>> ListAsync(
        Guid orgId, Guid caseId, Guid? assetId, CancellationToken ct = default)
    {
        var q = db.CaseMeasurements.IgnoreQueryFilters()
            .Where(m => m.OrgId == orgId && m.CaseId == caseId);
        if (assetId.HasValue) q = q.Where(m => m.AssetId == assetId.Value);
        return q.OrderBy(m => m.CreatedAtUtc).ToListAsync(ct);
    }

    public Task<CaseMeasurement?> GetAsync(Guid orgId, Guid measurementId, CancellationToken ct = default) =>
        db.CaseMeasurements.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.OrgId == orgId && m.CaseMeasurementId == measurementId, ct);

    public Task AddAsync(CaseMeasurement measurement, CancellationToken ct = default)
    {
        db.CaseMeasurements.Add(measurement);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(CaseMeasurement measurement, CancellationToken ct = default)
    {
        db.CaseMeasurements.Update(measurement);
        return Task.CompletedTask;
    }

    public Task<MeasurementUnitDeclaration?> GetUnitDeclarationAsync(
        Guid orgId, Guid assetId, int assetVersion, string sourceSha256, CancellationToken ct = default) =>
        db.MeasurementUnitDeclarations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.OrgId == orgId && d.AssetId == assetId &&
                d.AssetVersion == assetVersion && d.SourceSha256 == sourceSha256, ct);

    public Task AddUnitDeclarationAsync(MeasurementUnitDeclaration declaration, CancellationToken ct = default)
    {
        db.MeasurementUnitDeclarations.Add(declaration);
        return Task.CompletedTask;
    }

    public async Task<bool> DeleteAsync(
        Guid orgId, Guid caseId, Guid measurementId, CancellationToken ct = default)
    {
        var removed = await db.CaseMeasurements.IgnoreQueryFilters()
            .Where(m => m.OrgId == orgId && m.CaseId == caseId && m.CaseMeasurementId == measurementId)
            .ExecuteDeleteAsync(ct);
        return removed > 0;
    }
}
