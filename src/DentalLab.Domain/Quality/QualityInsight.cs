// MP26: persisted human review of a deterministic quality pattern.
// The insight is analytical support only: it never changes an inspection,
// NCR, hold, rework task, corrective action or clinical decision.

namespace DentalLab.Domain.Quality;

public enum QualityInsightState
{
    Reviewed = 0,
    Investigating = 1,
    Dismissed = 2
}

public sealed class QualityInsight
{
    public Guid InsightId { get; set; }
    public Guid OrgId { get; set; }
    /// <summary>Stable detector identity (kind + normalized scope). Recalculation
    /// updates last-seen evidence but never resets human review.</summary>
    public string InsightKey { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string ScopeLabel { get; set; } = string.Empty;
    public string MethodVersion { get; set; } = string.Empty;
    public QualityInsightState State { get; set; } = QualityInsightState.Reviewed;
    public string? Note { get; set; }
    public Guid? LinkedNcrId { get; set; }
    public Guid? LinkedActionId { get; set; }
    /// <summary>Bounded snapshot of source ids available when reviewed.</summary>
    public string EvidenceJson { get; set; } = "{}";
    public DateTimeOffset FirstDetectedAtUtc { get; set; }
    public DateTimeOffset LastDetectedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public Guid UpdatedByMembershipId { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
