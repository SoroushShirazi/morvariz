// G14-S1 equipment store implementations (thin EF wrappers; guards live in EquipmentService).
// Reads use IgnoreQueryFilters + explicit org checks (defense in depth, M04 convention).

using DentalLab.Application.Equipment.Ports;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Files;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using DomainEquipment = DentalLab.Domain.Equipment.Equipment;

namespace DentalLab.Infrastructure.Equipment.Stores;

public sealed class EquipmentStore(OperationsDbContext db) : IEquipmentStore
{
    public Task<DomainEquipment?> GetAsync(Guid equipmentId, CancellationToken ct = default) =>
        db.Equipment.IgnoreQueryFilters().FirstOrDefaultAsync(e => e.EquipmentId == equipmentId, ct);

    // Unbounded registry search: master data (tens of rows per org), but never
    // return an open-ended set to the caller. The 1000-row cap is 10x headroom
    // over any realistic fleet; the UI filters client-side on the returned set.
    public Task<List<DomainEquipment>> ListByOrgAsync(Guid orgId, CancellationToken ct = default, Guid? branchId = null)
    {
        var q = db.Equipment.IgnoreQueryFilters().AsNoTracking().Where(e => e.OrgId == orgId);
        if (branchId.HasValue) q = q.Where(e => e.BranchId == branchId.Value);
        return q.OrderBy(e => e.Name).Take(1000).ToListAsync(ct);
    }

    public Task<List<DomainEquipment>> SearchAsync(Guid orgId, string? query, EquipmentStatus? status,
        string? location, CancellationToken ct = default, Guid? branchId = null)
    {
        var q = (query ?? string.Empty).Trim();
        var loc = (location ?? string.Empty).Trim();
        var rows = db.Equipment.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId
                && (!branchId.HasValue || e.BranchId == branchId.Value)
                && (!status.HasValue || e.Status == status.Value)
                && (loc.Length == 0 || (e.Location != null && e.Location.Contains(loc)))
                && (q.Length == 0 || e.Name.Contains(q) || e.Serial.Contains(q)
                    || (e.Model != null && e.Model.Contains(q))));
        return rows
            .OrderBy(e => e.Name).Take(1000).ToListAsync(ct);
    }

    public Task<bool> SerialExistsAsync(Guid orgId, string serial, Guid? excludeId = null, CancellationToken ct = default) =>
        db.Equipment.IgnoreQueryFilters().AnyAsync(
            e => e.OrgId == orgId && e.Serial == serial && (excludeId == null || e.EquipmentId != excludeId), ct);

    public Task<bool> AssetTagExistsAsync(Guid orgId, string assetTag, Guid? excludeId = null, CancellationToken ct = default) =>
        db.Equipment.IgnoreQueryFilters().AnyAsync(
            e => e.OrgId == orgId && e.AssetTag == assetTag && (excludeId == null || e.EquipmentId != excludeId), ct);

    public Task AddAsync(DomainEquipment equipment, CancellationToken ct = default)
    {
        db.Equipment.Add(equipment);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(DomainEquipment equipment, CancellationToken ct = default)
    {
        var tracked = db.Equipment.Local.FirstOrDefault(x => x.EquipmentId == equipment.EquipmentId);
        if (tracked is not null && !ReferenceEquals(tracked, equipment))
            db.Entry(tracked).CurrentValues.SetValues(equipment);
        else if (db.Entry(equipment).State == EntityState.Detached)
            db.Equipment.Update(equipment);
        return Task.CompletedTask;
    }
}

public sealed class MaintenanceOrderStore(OperationsDbContext db) : IMaintenanceOrderStore
{
    public Task<MaintenanceOrder?> GetAsync(Guid orderId, CancellationToken ct = default) =>
        db.MaintenanceOrders.IgnoreQueryFilters().FirstOrDefaultAsync(o => o.OrderId == orderId, ct);

    public Task<List<MaintenanceOrder>> ListByEquipmentAsync(Guid orgId, Guid equipmentId, CancellationToken ct = default) =>
        db.MaintenanceOrders.IgnoreQueryFilters().AsNoTracking().Where(o => o.OrgId == orgId && o.EquipmentId == equipmentId)
            .OrderBy(o => o.DueDate).ToListAsync(ct);

    public Task<List<MaintenanceOrder>> ListOverdueAsync(Guid orgId, DateOnly today, int cap, CancellationToken ct = default, Guid? branchId = null)
    {
        var q = db.MaintenanceOrders.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.OrgId == orgId && o.Status == MaintenanceStatus.Open && o.DueDate < today);
        if (branchId.HasValue) q = q.Where(o =>
            db.Equipment.IgnoreQueryFilters().Any(e => e.EquipmentId == o.EquipmentId && e.BranchId == branchId.Value));
        return q.OrderBy(o => o.DueDate).Take(cap).ToListAsync(ct);
    }

    public Task<List<MaintenanceOrder>> ListByOrgAsync(Guid orgId, MaintenanceStatus? status,
        DateOnly? dueFrom, DateOnly? dueTo, int cap, CancellationToken ct = default, Guid? branchId = null)
    {
        var q = db.MaintenanceOrders.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.OrgId == orgId
                && (!status.HasValue || o.Status == status.Value)
                && (!dueFrom.HasValue || o.DueDate >= dueFrom.Value)
                && (!dueTo.HasValue || o.DueDate <= dueTo.Value));
        if (branchId.HasValue) q = q.Where(o =>
            db.Equipment.IgnoreQueryFilters().Any(e => e.EquipmentId == o.EquipmentId && e.BranchId == branchId.Value));
        return q.OrderBy(o => o.DueDate).Take(cap).ToListAsync(ct);
    }

    public Task<List<MaintenanceOrder>> ListByEquipmentIdsAsync(Guid orgId,
        IReadOnlyCollection<Guid> equipmentIds, int cap, CancellationToken ct = default)
    {
        if (equipmentIds.Count == 0) return Task.FromResult(new List<MaintenanceOrder>());
        return db.MaintenanceOrders.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.OrgId == orgId && equipmentIds.Contains(o.EquipmentId))
            .OrderBy(o => o.DueDate).Take(cap).ToListAsync(ct);
    }

    public Task AddAsync(MaintenanceOrder order, CancellationToken ct = default)
    {
        db.MaintenanceOrders.Add(order);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(MaintenanceOrder order, CancellationToken ct = default)
    {
        var tracked = db.MaintenanceOrders.Local.FirstOrDefault(x => x.OrderId == order.OrderId);
        if (tracked is not null && !ReferenceEquals(tracked, order))
            db.Entry(tracked).CurrentValues.SetValues(order);
        else if (db.Entry(order).State == EntityState.Detached)
            db.MaintenanceOrders.Update(order);
        return Task.CompletedTask;
    }
}

public sealed class EquipmentAssetLinkStore(OperationsDbContext db) : IEquipmentAssetLinkStore
{
    public Task<bool> ExistsAsync(Guid orgId, Guid equipmentId, Guid assetId, CancellationToken ct = default) =>
        db.EquipmentAssetLinks.IgnoreQueryFilters().AnyAsync(
            l => l.OrgId == orgId && l.EquipmentId == equipmentId && l.AssetId == assetId, ct);

    public async Task<List<DigitalAsset>> ListAssetsForEquipmentAsync(Guid orgId, Guid equipmentId, CancellationToken ct = default)
    {
        var ids = await db.EquipmentAssetLinks.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && l.EquipmentId == equipmentId)
            .Select(l => l.AssetId).ToListAsync(ct);
        if (ids.Count == 0) return [];
        return await db.DigitalAssets.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && ids.Contains(a.AssetId) && !a.IsDeleted)
            .OrderByDescending(a => a.CreatedAtUtc).ToListAsync(ct);
    }

    public Task AddAsync(EquipmentAssetLink link, CancellationToken ct = default)
    {
        db.EquipmentAssetLinks.Add(link);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(Guid orgId, Guid equipmentId, Guid assetId, CancellationToken ct = default) =>
        db.EquipmentAssetLinks.IgnoreQueryFilters()
            .Where(l => l.OrgId == orgId && l.EquipmentId == equipmentId && l.AssetId == assetId)
            .ExecuteDeleteAsync(ct);
}

// Phase 32: Equipment Intelligence Center persistence. Reads are bounded and
// tenant-scoped; writes participate in the caller's unit of work.
public sealed class EquipmentCenterStore(OperationsDbContext db) : IEquipmentCenterStore
{
    public Task<List<DomainEquipment>> ListAsync(Guid orgId, EquipmentCenterFilter filter,
        CancellationToken ct = default)
    {
        var q = (filter.Query ?? string.Empty).Trim();
        var category = (filter.Category ?? string.Empty).Trim();
        return db.Equipment.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId
                && (!filter.BranchId.HasValue || e.BranchId == filter.BranchId)
                && (!filter.Status.HasValue || e.Status == filter.Status.Value)
                && (!filter.Lifecycle.HasValue || e.Lifecycle == filter.Lifecycle.Value)
                && (category.Length == 0 || (e.Category != null && e.Category == category))
                && (q.Length == 0
                    || e.Name.Contains(q)
                    || e.Serial.Contains(q)
                    || (e.Model != null && e.Model.Contains(q))
                    || (e.AssetTag != null && e.AssetTag.Contains(q))
                    || (e.Manufacturer != null && e.Manufacturer.Contains(q))))
            .OrderBy(e => e.Name).Take(filter.Cap).ToListAsync(ct);
    }

    public Task<List<DomainEquipment>> ListByIdsAsync(Guid orgId, IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default)
    {
        if (ids.Count == 0) return Task.FromResult(new List<DomainEquipment>());
        return db.Equipment.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId && ids.Contains(e.EquipmentId))
            .OrderBy(e => e.Name).ToListAsync(ct);
    }

    public async Task<EquipmentCenterFacts> LoadFactsAsync(Guid orgId, IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default)
    {
        if (ids.Count == 0)
            return new EquipmentCenterFacts([], [], [], [], [], [], [], [], []);
        var now = DateTimeOffset.UtcNow;
        var workcells = await db.Workcells.IgnoreQueryFilters().AsNoTracking()
            .Where(w => w.OrgId == orgId).Take(1000).ToListAsync(ct);
        var links = await db.WorkcellEquipmentLinks.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && ids.Contains(l.EquipmentId)).ToListAsync(ct);
        var capabilities = await db.EquipmentCapabilities.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && ids.Contains(c.EquipmentId)).Take(3000).ToListAsync(ct);
        var incidents = await db.EquipmentIncidents.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId && ids.Contains(i.EquipmentId)
                && (i.Status != EquipmentIncidentStatus.Closed
                    && i.Status != EquipmentIncidentStatus.Cancelled
                    || i.ReportedAtUtc >= now.AddDays(-365)))
            .OrderByDescending(i => i.ReportedAtUtc).Take(3000).ToListAsync(ct);
        var downtime = await db.EquipmentDowntimeIntervals.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId && ids.Contains(d.EquipmentId))
            .OrderByDescending(d => d.StartedAtUtc).Take(3000).ToListAsync(ct);
        var calibrations = await db.EquipmentCalibrationRecords.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && ids.Contains(c.EquipmentId))
            .OrderByDescending(c => c.PerformedAtUtc).Take(3000).ToListAsync(ct);
        var restrictions = await db.EquipmentRestrictions.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && ids.Contains(r.EquipmentId))
            .OrderByDescending(r => r.AppliedAtUtc).Take(3000).ToListAsync(ct);
        var maintenance = await db.MaintenanceOrders.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.OrgId == orgId && ids.Contains(o.EquipmentId))
            .OrderBy(o => o.DueDate).Take(3000).ToListAsync(ct);
        var rts = await db.EquipmentReturnToServiceDecisions.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId && ids.Contains(d.EquipmentId))
            .OrderByDescending(d => d.DecidedAtUtc).Take(1000).ToListAsync(ct);
        return new EquipmentCenterFacts(workcells, links, capabilities, incidents, downtime,
            calibrations, restrictions, maintenance, rts);
    }

    public Task<List<EquipmentLocationHistory>> ListLocationHistoryAsync(Guid orgId, Guid equipmentId,
        int cap, CancellationToken ct = default) =>
        db.EquipmentLocationHistory.IgnoreQueryFilters().AsNoTracking()
            .Where(h => h.OrgId == orgId && h.EquipmentId == equipmentId)
            .OrderByDescending(h => h.RecordedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddLocationHistoryAsync(EquipmentLocationHistory history, CancellationToken ct = default)
    {
        db.EquipmentLocationHistory.Add(history);
        return Task.CompletedTask;
    }

    public Task<List<EquipmentCapability>> ListCapabilitiesAsync(Guid orgId, Guid equipmentId,
        int cap, CancellationToken ct = default) =>
        db.EquipmentCapabilities.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.EquipmentId == equipmentId)
            .OrderBy(c => c.OperationCode).ThenByDescending(c => c.EffectiveFrom)
            .Take(cap).ToListAsync(ct);

    public Task<EquipmentCapability?> GetCapabilityAsync(Guid capabilityId, CancellationToken ct = default) =>
        db.EquipmentCapabilities.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.CapabilityId == capabilityId, ct);

    public Task AddCapabilityAsync(EquipmentCapability capability, CancellationToken ct = default)
    {
        db.EquipmentCapabilities.Add(capability);
        return Task.CompletedTask;
    }

    public Task UpdateCapabilityAsync(EquipmentCapability capability, CancellationToken ct = default)
    {
        if (db.Entry(capability).State == EntityState.Detached) db.EquipmentCapabilities.Update(capability);
        return Task.CompletedTask;
    }

    public Task<List<EquipmentIncident>> ListIncidentsAsync(Guid orgId, Guid equipmentId,
        int cap, CancellationToken ct = default) =>
        db.EquipmentIncidents.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId && i.EquipmentId == equipmentId)
            .OrderByDescending(i => i.ReportedAtUtc).Take(cap).ToListAsync(ct);

    public Task<EquipmentIncident?> GetIncidentAsync(Guid incidentId, CancellationToken ct = default) =>
        db.EquipmentIncidents.IgnoreQueryFilters().FirstOrDefaultAsync(i => i.IncidentId == incidentId, ct);

    public Task AddIncidentAsync(EquipmentIncident incident, CancellationToken ct = default)
    {
        db.EquipmentIncidents.Add(incident);
        return Task.CompletedTask;
    }

    public Task UpdateIncidentAsync(EquipmentIncident incident, CancellationToken ct = default)
    {
        if (db.Entry(incident).State == EntityState.Detached) db.EquipmentIncidents.Update(incident);
        return Task.CompletedTask;
    }

    public Task<List<EquipmentDowntimeInterval>> ListDowntimeAsync(Guid orgId, Guid equipmentId,
        int cap, CancellationToken ct = default) =>
        db.EquipmentDowntimeIntervals.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId && d.EquipmentId == equipmentId)
            .OrderByDescending(d => d.StartedAtUtc).Take(cap).ToListAsync(ct);

    public Task<EquipmentDowntimeInterval?> GetDowntimeAsync(Guid downtimeId, CancellationToken ct = default) =>
        db.EquipmentDowntimeIntervals.IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.DowntimeId == downtimeId, ct);

    public Task<EquipmentDowntimeInterval?> GetOpenDowntimeAsync(Guid orgId, Guid equipmentId,
        CancellationToken ct = default) =>
        db.EquipmentDowntimeIntervals.IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.OrgId == orgId && d.EquipmentId == equipmentId && d.EndedAtUtc == null, ct);

    public Task AddDowntimeAsync(EquipmentDowntimeInterval interval, CancellationToken ct = default)
    {
        db.EquipmentDowntimeIntervals.Add(interval);
        return Task.CompletedTask;
    }

    public Task UpdateDowntimeAsync(EquipmentDowntimeInterval interval, CancellationToken ct = default)
    {
        if (db.Entry(interval).State == EntityState.Detached) db.EquipmentDowntimeIntervals.Update(interval);
        return Task.CompletedTask;
    }

    public Task<List<EquipmentDowntimeAdjustment>> ListDowntimeAdjustmentsAsync(Guid orgId, Guid downtimeId,
        int cap, CancellationToken ct = default) =>
        db.EquipmentDowntimeAdjustments.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.DowntimeId == downtimeId)
            .OrderByDescending(a => a.RecordedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddDowntimeAdjustmentAsync(EquipmentDowntimeAdjustment adjustment, CancellationToken ct = default)
    {
        db.EquipmentDowntimeAdjustments.Add(adjustment);
        return Task.CompletedTask;
    }

    public Task<List<EquipmentCalibrationRecord>> ListCalibrationsAsync(Guid orgId, Guid equipmentId,
        int cap, CancellationToken ct = default) =>
        db.EquipmentCalibrationRecords.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.EquipmentId == equipmentId)
            .OrderByDescending(c => c.PerformedAtUtc).Take(cap).ToListAsync(ct);

    public Task<EquipmentCalibrationRecord?> GetCalibrationAsync(Guid calibrationId, CancellationToken ct = default) =>
        db.EquipmentCalibrationRecords.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.CalibrationId == calibrationId, ct);

    public Task AddCalibrationAsync(EquipmentCalibrationRecord record, CancellationToken ct = default)
    {
        db.EquipmentCalibrationRecords.Add(record);
        return Task.CompletedTask;
    }

    public Task UpdateCalibrationAsync(EquipmentCalibrationRecord record, CancellationToken ct = default)
    {
        if (db.Entry(record).State == EntityState.Detached) db.EquipmentCalibrationRecords.Update(record);
        return Task.CompletedTask;
    }

    public Task<List<EquipmentRestriction>> ListRestrictionsAsync(Guid orgId, Guid equipmentId,
        int cap, CancellationToken ct = default) =>
        db.EquipmentRestrictions.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.EquipmentId == equipmentId)
            .OrderByDescending(r => r.AppliedAtUtc).Take(cap).ToListAsync(ct);

    public Task<EquipmentRestriction?> GetRestrictionAsync(Guid restrictionId, CancellationToken ct = default) =>
        db.EquipmentRestrictions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.RestrictionId == restrictionId, ct);

    public Task AddRestrictionAsync(EquipmentRestriction restriction, CancellationToken ct = default)
    {
        db.EquipmentRestrictions.Add(restriction);
        return Task.CompletedTask;
    }

    public Task UpdateRestrictionAsync(EquipmentRestriction restriction, CancellationToken ct = default)
    {
        if (db.Entry(restriction).State == EntityState.Detached) db.EquipmentRestrictions.Update(restriction);
        return Task.CompletedTask;
    }

    public Task<List<EquipmentReturnToServiceDecision>> ListReturnToServiceAsync(Guid orgId, Guid equipmentId,
        int cap, CancellationToken ct = default) =>
        db.EquipmentReturnToServiceDecisions.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId && d.EquipmentId == equipmentId)
            .OrderByDescending(d => d.DecidedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddReturnToServiceAsync(EquipmentReturnToServiceDecision decision, CancellationToken ct = default)
    {
        db.EquipmentReturnToServiceDecisions.Add(decision);
        return Task.CompletedTask;
    }

    public Task<List<EquipmentMaintenanceChecklistItem>> ListChecklistAsync(Guid orgId, Guid orderId,
        CancellationToken ct = default) =>
        db.EquipmentMaintenanceChecklistItems.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId && i.OrderId == orderId)
            .OrderBy(i => i.Sequence).ToListAsync(ct);

    public Task<EquipmentMaintenanceChecklistItem?> GetChecklistItemAsync(Guid checklistItemId,
        CancellationToken ct = default) =>
        db.EquipmentMaintenanceChecklistItems.IgnoreQueryFilters()
            .FirstOrDefaultAsync(i => i.ChecklistItemId == checklistItemId, ct);

    public Task AddChecklistItemAsync(EquipmentMaintenanceChecklistItem item, CancellationToken ct = default)
    {
        db.EquipmentMaintenanceChecklistItems.Add(item);
        return Task.CompletedTask;
    }

    public Task UpdateChecklistItemAsync(EquipmentMaintenanceChecklistItem item, CancellationToken ct = default)
    {
        if (db.Entry(item).State == EntityState.Detached) db.EquipmentMaintenanceChecklistItems.Update(item);
        return Task.CompletedTask;
    }

    public Task<List<EquipmentMaintenancePart>> ListPartsAsync(Guid orgId, Guid orderId,
        CancellationToken ct = default) =>
        db.EquipmentMaintenanceParts.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId && p.OrderId == orderId)
            .OrderBy(p => p.CreatedAtUtc).ToListAsync(ct);

    public Task<bool> PartExistsAsync(Guid orgId, Guid orderId, Guid stockMovementId,
        CancellationToken ct = default) =>
        db.EquipmentMaintenanceParts.IgnoreQueryFilters()
            .AnyAsync(p => p.OrgId == orgId && p.OrderId == orderId && p.StockMovementId == stockMovementId, ct);

    public Task AddPartAsync(EquipmentMaintenancePart part, CancellationToken ct = default)
    {
        db.EquipmentMaintenanceParts.Add(part);
        return Task.CompletedTask;
    }
}
