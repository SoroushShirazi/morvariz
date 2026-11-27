// Batch84: per-item QC observations on an inspection. Append-only evidence
// rows: the measured value is preserved separately from its evaluation.
// Expected references are inspector-configured, never tolerance claims;
// no clinical or regulatory conclusion is attached.

namespace DentalLab.Domain.Cases;

public sealed class InspectionObservation
{
    public Guid ObservationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid InspectionId { get; set; }
    /// <summary>What was observed, in the organization's own vocabulary
    /// (file identity, dimension, surface, shade record, documentation...).</summary>
    public string Item { get; set; } = string.Empty;
    /// <summary>Measured/recorded value, verbatim (never rounded by the system).</summary>
    public string ObservedValue { get; set; } = string.Empty;
    public string? Unit { get; set; }
    /// <summary>Inspector-configured expectation, if any. Not a tolerance,
    /// not a manufacturing rule.</summary>
    public string? Reference { get; set; }
    /// <summary>Inspector's evaluation: Pass, Fail, or Info. Null = recorded
    /// without evaluation.</summary>
    public string? Result { get; set; }
    /// <summary>Evidence file already linked to the inspection's case, if any.</summary>
    public Guid? EvidenceAssetId { get; set; }
    public Guid InspectorMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
