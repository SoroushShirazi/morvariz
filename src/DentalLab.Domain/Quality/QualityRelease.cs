// Phase 35: product quality release. A release is an explicit quality
// authorization for a Case after final inspection review and prerequisite
// checks. It is not production completion and not shipment dispatch.

namespace DentalLab.Domain.Quality;

public enum QualityReleaseStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
    Restricted = 3
}

public sealed class QualityRelease
{
    public Guid ReleaseId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid CaseId { get; set; }
    public QualityReleaseStatus Status { get; set; } = QualityReleaseStatus.Pending;
    public Guid? FinalInspectionId { get; set; }
    public Guid? TemplateId { get; set; }
    public int? TemplateRevisionNumber { get; set; }
    public Guid RequestedByMembershipId { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; }
    public string? RequestNote { get; set; }
    /// <summary>Readiness checks captured when release was requested.</summary>
    public string RequestSnapshotJson { get; set; } = "[]";
    public Guid? DecidedByMembershipId { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public string? DecisionNote { get; set; }
    /// <summary>Readiness checks re-evaluated at decision time.</summary>
    public string? DecisionSnapshotJson { get; set; }
    public Guid? RestrictedByMembershipId { get; set; }
    public DateTimeOffset? RestrictedAtUtc { get; set; }
    public string? RestrictionReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
