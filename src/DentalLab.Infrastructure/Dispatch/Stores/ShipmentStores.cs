// G36: shipment store implementations (thin EF wrappers; guards live in ShipmentService).
// Reads use IgnoreQueryFilters + explicit org checks (defense in depth, M04 convention).

using DentalLab.Application.Dispatch.Ports;
using DentalLab.Domain.Dispatch;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Dispatch.Stores;

public sealed class ShipmentStore(OperationsDbContext db) : IShipmentStore
{
    private static readonly ShipmentStatus[] Live =
        [ShipmentStatus.Draft, ShipmentStatus.Ready, ShipmentStatus.HandedOver];

    public async Task<Shipment?> GetAsync(Guid shipmentId, CancellationToken ct = default) =>
        await db.Shipments.IgnoreQueryFilters().SingleOrDefaultAsync(s => s.ShipmentId == shipmentId, ct);

    public async Task<ShipmentPage> SearchAsync(Guid orgId, string? status, Guid? clinicId, string? query,
        int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.Shipments.IgnoreQueryFilters().AsNoTracking().Where(s => s.OrgId == orgId);
        if (status is not null) q = q.Where(s => s.Status.ToString() == status);
        if (clinicId.HasValue) q = q.Where(s => s.ClinicId == clinicId.Value);
        if (!string.IsNullOrWhiteSpace(query))
            q = q.Where(s => s.ShipmentNumber.Contains(query) || s.TrackingRef != null && s.TrackingRef.Contains(query));
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(s => s.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new ShipmentPage(items, total);
    }

    public async Task<IReadOnlyList<Shipment>> ListByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        await db.Shipments.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId && s.CaseId == caseId)
            .OrderByDescending(s => s.CreatedAtUtc).ToListAsync(ct);

    public async Task<Shipment?> FindLiveByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        await db.Shipments.IgnoreQueryFilters().SingleOrDefaultAsync(
            s => s.OrgId == orgId && s.CaseId == caseId && Live.Contains(s.Status), ct);

    public async Task<Shipment?> FindByNumberAsync(Guid orgId, string shipmentNumber, CancellationToken ct = default) =>
        await db.Shipments.IgnoreQueryFilters().SingleOrDefaultAsync(
            s => s.OrgId == orgId && s.ShipmentNumber == shipmentNumber, ct);

    public async Task<int> CountForNumberPrefixAsync(Guid orgId, string prefix, CancellationToken ct = default) =>
        await db.Shipments.IgnoreQueryFilters().AsNoTracking().CountAsync(s => s.OrgId == orgId && s.ShipmentNumber.StartsWith(prefix), ct);

    public async Task<bool> NumberExistsAsync(Guid orgId, string shipmentNumber, CancellationToken ct = default) =>
        await db.Shipments.IgnoreQueryFilters().AsNoTracking().AnyAsync(s => s.OrgId == orgId && s.ShipmentNumber == shipmentNumber, ct);

    public async Task AddAsync(Shipment shipment, CancellationToken ct = default) =>
        await db.Shipments.AddAsync(shipment, ct);

    public Task UpdateAsync(Shipment shipment, CancellationToken ct = default)
    {
        db.Shipments.Update(shipment);
        return Task.CompletedTask;
    }
}
