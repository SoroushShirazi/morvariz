// Batch87: nonconformance, investigation, corrective action, quality holds.
// A nonconformance grounds in a FAILED inspection (never a generic label).
// Investigations separate symptom from confirmed cause; corrective actions
// separate completion from verification; holds are explicit authorized
// scopes — never org-wide, never silent, never automatic.

namespace DentalLab.Domain.Quality;

public enum NonconformanceStatus
{
    Open = 0,
    UnderInvestigation = 1,
    ActionRequired = 2,
    InRework = 3,
    AwaitingVerification = 4,
    Resolved = 5,
    Closed = 6
}

public sealed class Nonconformance
{
    public Guid NcrId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    /// <summary>Grounding failed inspection (required; same case).</summary>
    public Guid InspectionId { get; set; }
    public Guid? TaskId { get; set; }
    public Guid? OperationId { get; set; }
    public Guid? EquipmentId { get; set; }
    /// <summary>Material batch reference via the consuming/producing movement.</summary>
    public Guid? MaterialMovementId { get; set; }
    /// <summary>Organization vocabulary (free text; never a clinical conclusion).</summary>
    public string Category { get; set; } = "Unknown";
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Guid? EvidenceAssetId { get; set; }
    public Guid ReporterMembershipId { get; set; }
    public Guid? OwnerMembershipId { get; set; }
    public NonconformanceStatus Status { get; set; } = NonconformanceStatus.Open;
    public Guid? ReworkTaskId { get; set; }
    public string? ResolutionNote { get; set; }
    /// <summary>Client idempotency key (replays return the original row).</summary>
    public string? OpKey { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public enum InvestigationStatus
{
    Open = 0,
    Closed = 1
}

public enum CauseStatus
{
    Unknown = 0,
    Possible = 1,
    Confirmed = 2
}

public sealed class QualityInvestigation
{
    public Guid InvestigationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid NcrId { get; set; }
    public Guid OwnerMembershipId { get; set; }
    public InvestigationStatus Status { get; set; } = InvestigationStatus.Open;
    public DateTimeOffset StartedAtUtc { get; set; }
    public string? Findings { get; set; }
    public string? Cause { get; set; }
    public CauseStatus CauseStatus { get; set; } = CauseStatus.Unknown;
    public Guid? ReviewerMembershipId { get; set; }
    public DateTimeOffset? ClosedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public enum CorrectiveActionStatus
{
    Open = 0,
    Completed = 1,
    Verified = 2,
    Closed = 3
}

/// <summary>Phase 35: effectiveness is a separate judgement from implementation.
/// A verified action can be reviewed more than once; history is append-only.</summary>
public enum CapaEffectivenessResult
{
    Effective = 0,
    PartiallyEffective = 1,
    Ineffective = 2,
    Inconclusive = 3
}

public sealed class CorrectiveAction
{
    public Guid ActionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid InvestigationId { get; set; }
    public string Title { get; set; } = string.Empty;
    public Guid ResponsibleMembershipId { get; set; }
    public DateOnly? DueDate { get; set; }
    public CorrectiveActionStatus Status { get; set; } = CorrectiveActionStatus.Open;
    public Guid? EvidenceAssetId { get; set; }
    public string? CompletionNote { get; set; }
    public string? VerificationResult { get; set; }
    public Guid? VerifiedByMembershipId { get; set; }
    public DateTimeOffset? VerifiedAtUtc { get; set; }
    /// <summary>Latest effectiveness judgement; null means not reviewed.</summary>
    public CapaEffectivenessResult? EffectivenessResult { get; set; }
    public Guid? EffectivenessReviewId { get; set; }
    public DateTimeOffset? EffectivenessReviewedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CapaEffectivenessReview
{
    public Guid ReviewId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ActionId { get; set; }
    /// <summary>User-supplied method used to judge effectiveness (no defaults).</summary>
    public string Method { get; set; } = string.Empty;
    public DateOnly WindowStart { get; set; }
    public DateOnly WindowEnd { get; set; }
    public CapaEffectivenessResult Result { get; set; }
    public Guid? EvidenceAssetId { get; set; }
    public string Note { get; set; } = string.Empty;
    public Guid ReviewerMembershipId { get; set; }
    public DateTimeOffset ReviewedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public enum QualityHoldStatus
{
    Active = 0,
    Released = 1
}

public enum HoldScopeKind
{
    Case = 0,
    Task = 1,
    Asset = 2,
    Shipment = 3,
    /// <summary>Phase 33: quality restriction scoped to an inventory lot.</summary>
    InventoryLot = 4
}

public sealed class QualityHold
{
    public Guid HoldId { get; set; }
    public Guid OrgId { get; set; }
    public HoldScopeKind ScopeKind { get; set; }
    public Guid ScopeId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public QualityHoldStatus Status { get; set; } = QualityHoldStatus.Active;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public Guid? ReleasedByMembershipId { get; set; }
    public DateTimeOffset? ReleasedAtUtc { get; set; }
    public string? ReleaseNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
