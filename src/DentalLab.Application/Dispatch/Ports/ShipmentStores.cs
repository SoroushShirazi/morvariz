// G36: shipment store seams (Application owns, Infrastructure implements).

using DentalLab.Domain.Dispatch;

namespace DentalLab.Application.Dispatch.Ports;

public sealed record ShipmentPage(IReadOnlyList<Shipment> Items, int Total);

public interface IShipmentStore
{
    Task<Shipment?> GetAsync(Guid shipmentId, CancellationToken ct = default);
    Task<ShipmentPage> SearchAsync(Guid orgId, string? status, Guid? clinicId, string? query,
        int page, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<Shipment>> ListByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<Shipment?> FindLiveByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<Shipment?> FindByNumberAsync(Guid orgId, string shipmentNumber, CancellationToken ct = default);
    Task<int> CountForNumberPrefixAsync(Guid orgId, string prefix, CancellationToken ct = default);
    Task<bool> NumberExistsAsync(Guid orgId, string shipmentNumber, CancellationToken ct = default);
    Task AddAsync(Shipment shipment, CancellationToken ct = default);
    Task UpdateAsync(Shipment shipment, CancellationToken ct = default);
}
