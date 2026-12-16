// G14-S1 equipment ports (Application owns the seams, Infrastructure implements them).

using DentalLab.Domain.Equipment;
using DentalLab.Domain.Files;
using DomainEquipment = DentalLab.Domain.Equipment.Equipment;

namespace DentalLab.Application.Equipment.Ports;

public interface IEquipmentStore
{
    Task<DomainEquipment?> GetAsync(Guid equipmentId, CancellationToken ct = default);
    Task<List<DomainEquipment>> ListByOrgAsync(Guid orgId, CancellationToken ct = default, Guid? branchId = null);
    /// <summary>B75: org-scoped registry search (name/serial/model substring +
    /// optional status/location). Bounded by the org's own rows; branch-aware
    /// callers pass branchId (forced for branch-scoped members).</summary>
    Task<List<DomainEquipment>> SearchAsync(Guid orgId, string? query, EquipmentStatus? status,
        string? location, CancellationToken ct = default, Guid? branchId = null);
    Task<bool> SerialExistsAsync(Guid orgId, string serial, Guid? excludeId = null, CancellationToken ct = default);
    /// <summary>Phase 32: asset tags are unique per organization when supplied.</summary>
    Task<bool> AssetTagExistsAsync(Guid orgId, string assetTag, Guid? excludeId = null, CancellationToken ct = default);
    Task AddAsync(DomainEquipment equipment, CancellationToken ct = default);
    Task UpdateAsync(DomainEquipment equipment, CancellationToken ct = default);
}

public interface IMaintenanceOrderStore
{
    Task<MaintenanceOrder?> GetAsync(Guid orderId, CancellationToken ct = default);
    Task<List<MaintenanceOrder>> ListByEquipmentAsync(Guid orgId, Guid equipmentId, CancellationToken ct = default);
    Task<List<MaintenanceOrder>> ListOverdueAsync(Guid orgId, DateOnly today, int cap, CancellationToken ct = default, Guid? branchId = null);
    /// <summary>B75: bounded org-wide order queue (status + optional due-date
    /// window). Powers the command center and the schedule view.</summary>
    Task<List<MaintenanceOrder>> ListByOrgAsync(Guid orgId, MaintenanceStatus? status,
        DateOnly? dueFrom, DateOnly? dueTo, int cap, CancellationToken ct = default, Guid? branchId = null);
    /// <summary>Phase 32: bounded batch load for availability/eligibility calculations.</summary>
    Task<List<MaintenanceOrder>> ListByEquipmentIdsAsync(Guid orgId, IReadOnlyCollection<Guid> equipmentIds,
        int cap, CancellationToken ct = default);
    Task AddAsync(MaintenanceOrder order, CancellationToken ct = default);
    Task UpdateAsync(MaintenanceOrder order, CancellationToken ct = default);
}

/// <summary>B75: equipment↔asset link rows (mirrors ICaseAssetLinkStore).</summary>
public interface IEquipmentAssetLinkStore
{
    Task<bool> ExistsAsync(Guid orgId, Guid equipmentId, Guid assetId, CancellationToken ct = default);
    Task<List<DigitalAsset>> ListAssetsForEquipmentAsync(Guid orgId, Guid equipmentId, CancellationToken ct = default);
    Task AddAsync(EquipmentAssetLink link, CancellationToken ct = default);
    Task RemoveAsync(Guid orgId, Guid equipmentId, Guid assetId, CancellationToken ct = default);
}
