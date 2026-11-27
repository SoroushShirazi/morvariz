// G14-S1: equipment request contracts (DTOs are NOT domain entities — mass assignment is
// allowlisted per endpoint by binding exactly these shapes). Calibration, downtime
// windows and assignment guards are deferred scopes.

namespace DentalLab.Api.Equipment;

public sealed record RegisterEquipmentRequest(
    string Name, string? Model, string Serial, string? Location);

public sealed record EquipmentStatusRequest(string? Reason);

public sealed record ScheduleMaintenanceRequest(
    string Title, string? Notes, DateOnly DueDate);

public sealed record CloseMaintenanceRequest(string Note);

public sealed record LinkEquipmentAssetRequest(Guid AssetId);

// Batch84: calibration recording (dates + evidence reference only;
// no enforcement, no metrology claims).
public sealed record RecordCalibrationRequest(
    DateTimeOffset? CalibratedAt, DateOnly? DueAt, string? Note);
