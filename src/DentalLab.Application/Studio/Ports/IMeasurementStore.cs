// Studio: measurement persistence port (thin store; rules live in StudioService).

using DentalLab.Domain.Studio;

namespace DentalLab.Application.Studio.Ports;

public interface IMeasurementStore
{
    Task<List<CaseMeasurement>> ListAsync(
        Guid orgId, Guid caseId, Guid? assetId, CancellationToken ct = default);

    Task<CaseMeasurement?> GetAsync(Guid orgId, Guid measurementId, CancellationToken ct = default);

    Task AddAsync(CaseMeasurement measurement, CancellationToken ct = default);

    Task UpdateAsync(CaseMeasurement measurement, CancellationToken ct = default);

    /// <summary>Hard delete: returns true when a row was actually removed (idempotent callers).</summary>
    Task<bool> DeleteAsync(Guid orgId, Guid caseId, Guid measurementId, CancellationToken ct = default);

    Task<MeasurementUnitDeclaration?> GetUnitDeclarationAsync(
        Guid orgId, Guid assetId, int assetVersion, string sourceSha256, CancellationToken ct = default);

    Task AddUnitDeclarationAsync(MeasurementUnitDeclaration declaration, CancellationToken ct = default);
}
