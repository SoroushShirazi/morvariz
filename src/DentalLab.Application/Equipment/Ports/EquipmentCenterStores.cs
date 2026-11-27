// Phase 32: application-owned seams for the Equipment Intelligence Center.
// Facts are loaded in bounded batches for availability/eligibility calculations;
// mutations stay inside the caller's unit of work.

using DentalLab.Domain.Equipment;
using DomainEquipment = DentalLab.Domain.Equipment.Equipment;

namespace DentalLab.Application.Equipment.Ports;

public sealed record EquipmentCenterFilter(
    string? Query,
    Guid? BranchId,
    string? Category,
    EquipmentStatus? Status,
    EquipmentLifecycle? Lifecycle,
    int Cap);

public sealed record EquipmentCenterFacts(
    IReadOnlyList<Workcell> Workcells,
    IReadOnlyList<WorkcellEquipmentLink> WorkcellLinks,
    IReadOnlyList<EquipmentCapability> Capabilities,
    IReadOnlyList<EquipmentIncident> Incidents,
    IReadOnlyList<EquipmentDowntimeInterval> Downtime,
    IReadOnlyList<EquipmentCalibrationRecord> Calibrations,
    IReadOnlyList<EquipmentRestriction> Restrictions,
    IReadOnlyList<MaintenanceOrder> Maintenance,
    IReadOnlyList<EquipmentReturnToServiceDecision> ReturnToService);

public interface IEquipmentCenterStore
{
    Task<List<DomainEquipment>> ListAsync(Guid orgId, EquipmentCenterFilter filter, CancellationToken ct = default);
    Task<List<DomainEquipment>> ListByIdsAsync(Guid orgId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default);
    Task<EquipmentCenterFacts> LoadFactsAsync(Guid orgId, IReadOnlyCollection<Guid> equipmentIds,
        CancellationToken ct = default);

    Task<List<EquipmentLocationHistory>> ListLocationHistoryAsync(Guid orgId, Guid equipmentId,
        int cap, CancellationToken ct = default);
    Task AddLocationHistoryAsync(EquipmentLocationHistory history, CancellationToken ct = default);

    Task<List<EquipmentCapability>> ListCapabilitiesAsync(Guid orgId, Guid equipmentId,
        int cap, CancellationToken ct = default);
    Task<EquipmentCapability?> GetCapabilityAsync(Guid capabilityId, CancellationToken ct = default);
    Task AddCapabilityAsync(EquipmentCapability capability, CancellationToken ct = default);
    Task UpdateCapabilityAsync(EquipmentCapability capability, CancellationToken ct = default);

    Task<List<EquipmentIncident>> ListIncidentsAsync(Guid orgId, Guid equipmentId,
        int cap, CancellationToken ct = default);
    Task<EquipmentIncident?> GetIncidentAsync(Guid incidentId, CancellationToken ct = default);
    Task AddIncidentAsync(EquipmentIncident incident, CancellationToken ct = default);
    Task UpdateIncidentAsync(EquipmentIncident incident, CancellationToken ct = default);

    Task<List<EquipmentDowntimeInterval>> ListDowntimeAsync(Guid orgId, Guid equipmentId,
        int cap, CancellationToken ct = default);
    Task<EquipmentDowntimeInterval?> GetDowntimeAsync(Guid downtimeId, CancellationToken ct = default);
    Task<EquipmentDowntimeInterval?> GetOpenDowntimeAsync(Guid orgId, Guid equipmentId,
        CancellationToken ct = default);
    Task AddDowntimeAsync(EquipmentDowntimeInterval interval, CancellationToken ct = default);
    Task UpdateDowntimeAsync(EquipmentDowntimeInterval interval, CancellationToken ct = default);
    Task<List<EquipmentDowntimeAdjustment>> ListDowntimeAdjustmentsAsync(Guid orgId, Guid downtimeId,
        int cap, CancellationToken ct = default);
    Task AddDowntimeAdjustmentAsync(EquipmentDowntimeAdjustment adjustment, CancellationToken ct = default);

    Task<List<EquipmentCalibrationRecord>> ListCalibrationsAsync(Guid orgId, Guid equipmentId,
        int cap, CancellationToken ct = default);
    Task<EquipmentCalibrationRecord?> GetCalibrationAsync(Guid calibrationId, CancellationToken ct = default);
    Task AddCalibrationAsync(EquipmentCalibrationRecord record, CancellationToken ct = default);
    Task UpdateCalibrationAsync(EquipmentCalibrationRecord record, CancellationToken ct = default);

    Task<List<EquipmentRestriction>> ListRestrictionsAsync(Guid orgId, Guid equipmentId,
        int cap, CancellationToken ct = default);
    Task<EquipmentRestriction?> GetRestrictionAsync(Guid restrictionId, CancellationToken ct = default);
    Task AddRestrictionAsync(EquipmentRestriction restriction, CancellationToken ct = default);
    Task UpdateRestrictionAsync(EquipmentRestriction restriction, CancellationToken ct = default);

    Task<List<EquipmentReturnToServiceDecision>> ListReturnToServiceAsync(Guid orgId, Guid equipmentId,
        int cap, CancellationToken ct = default);
    Task AddReturnToServiceAsync(EquipmentReturnToServiceDecision decision, CancellationToken ct = default);

    Task<List<EquipmentMaintenanceChecklistItem>> ListChecklistAsync(Guid orgId, Guid orderId,
        CancellationToken ct = default);
    Task<EquipmentMaintenanceChecklistItem?> GetChecklistItemAsync(Guid checklistItemId,
        CancellationToken ct = default);
    Task AddChecklistItemAsync(EquipmentMaintenanceChecklistItem item, CancellationToken ct = default);
    Task UpdateChecklistItemAsync(EquipmentMaintenanceChecklistItem item, CancellationToken ct = default);

    Task<List<EquipmentMaintenancePart>> ListPartsAsync(Guid orgId, Guid orderId,
        CancellationToken ct = default);
    Task<bool> PartExistsAsync(Guid orgId, Guid orderId, Guid stockMovementId,
        CancellationToken ct = default);
    Task AddPartAsync(EquipmentMaintenancePart part, CancellationToken ct = default);
}
