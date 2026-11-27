// Batch84: manufacturing traveler rows. One operation is one recorded step
// of one production task — never a parallel task system, never mandatory
// steps. Operation types are operator-recorded free text (no invented
// mandatory workflow); timestamps are recorded, never planned durations.

namespace DentalLab.Domain.Cases;

public enum ProductionOperationStatus
{
    Pending = 0,
    InProgress = 1,
    Done = 2,
    Skipped = 3
}

public sealed class ProductionOperation
{
    public Guid OperationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid TaskId { get; set; }
    /// <summary>Operator-recorded step (mill, print, sinter, polish...).
    /// Free text: the organization defines its own vocabulary.</summary>
    public string Type { get; set; } = string.Empty;
    public ProductionOperationStatus Status { get; set; } = ProductionOperationStatus.Pending;
    /// <summary>Equipment used, if any. Display reference only (ADR-0008).</summary>
    public Guid? EquipmentId { get; set; }
    public Guid? OperatorMembershipId { get; set; }
    public DateTimeOffset? StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    /// <summary>Recorded outcome, deviation, or skip rationale.</summary>
    public string? Outcome { get; set; }
    /// <summary>Material consumption recorded for this operation, if any.
    /// References an existing movement; never implies unrecorded usage.</summary>
    public Guid? MovementId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
