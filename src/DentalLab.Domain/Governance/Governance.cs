// Batch92: governance records. Evidence management only — never a compliance
// certificate generator. Applicability is human-determined; unknown stays unknown.

namespace DentalLab.Domain.Governance;

public static class ApplicabilityStatus
{
    public const string Unassessed = "Unassessed";
    public const string UnderReview = "UnderReview";
    public const string Confirmed = "Confirmed";
    public const string NotApplicable = "NotApplicable";

    public static readonly string[] All = [Unassessed, UnderReview, Confirmed, NotApplicable];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

/// <summary>Organization-declared scope. Jurisdictions and roles are stated by
/// authorized review — never inferred from browser location or activity.</summary>
public sealed class GovernanceScope
{
    public Guid ScopeId { get; set; }
    public Guid OrgId { get; set; }
    public string OperatingJurisdictions { get; set; } = string.Empty;
    public string? DestinationJurisdictions { get; set; }
    public string? ManufacturingLocation { get; set; }
    public string LegalManufacturerStatus { get; set; } = ApplicabilityStatus.Unassessed;
    public string? LegalManufacturerNote { get; set; }
    public Guid? ReviewedByMembershipId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Source-backed research log. One row per consulted source; nothing
/// here certifies anything.</summary>
public sealed class RegulatorySource
{
    public Guid SourceId { get; set; }
    public Guid OrgId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public DateOnly? RevisionDate { get; set; }
    public DateOnly RetrievedDate { get; set; }
    public string Jurisdiction { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Scope { get; set; } = string.Empty;
    public string Applicability { get; set; } = ApplicabilityStatus.Unassessed;
    public string? Section { get; set; }
    public string? Interpretation { get; set; }
    public string VerificationStatus { get; set; } = "RequiresReview";
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public static class RiskStatus
{
    public const string Open = "Open";
    public const string InReview = "InReview";
    public const string Mitigated = "Mitigated";
    public const string Accepted = "Accepted";
    public const string Closed = "Closed";

    public static readonly string[] All = [Open, InReview, Mitigated, Accepted, Closed];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

public sealed class RiskEntry
{
    public Guid RiskId { get; set; }
    public Guid OrgId { get; set; }
    public string Identifier { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string? Source { get; set; }
    public string? AffectedProcess { get; set; }
    public string? AffectedResources { get; set; }
    public string? Consequence { get; set; }
    public string? ExistingControls { get; set; }
    public string? Evidence { get; set; }
    public Guid? OwnerMembershipId { get; set; }
    public string? AssessmentMethod { get; set; }
    public DateOnly? ReviewDate { get; set; }
    public string? Mitigation { get; set; }
    public string? Residual { get; set; }
    public string Status { get; set; } = RiskStatus.Open;
    public Guid? DecidedByMembershipId { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class ChangeStatus
{
    public const string Draft = "Draft";
    public const string UnderReview = "UnderReview";
    public const string Approved = "Approved";
    public const string Implementing = "Implementing";
    public const string Implemented = "Implemented";
    public const string Verified = "Verified";
    public const string Closed = "Closed";
    public const string Rejected = "Rejected";
    public const string Withdrawn = "Withdrawn";

    public static readonly string[] All = [Draft, UnderReview, Approved, Implementing, Implemented, Verified, Closed, Rejected, Withdrawn];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

public sealed class ChangeRecord
{
    public Guid ChangeId { get; set; }
    public Guid OrgId { get; set; }
    public string Identifier { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Guid RequestedByMembershipId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Scope { get; set; }
    public string? AffectedRecords { get; set; }
    public string? Impact { get; set; }
    public Guid? ReviewerMembershipId { get; set; }
    public string? Decision { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public DateTimeOffset? ImplementedAtUtc { get; set; }
    public string? Verification { get; set; }
    public string? RollbackPlan { get; set; }
    public string Status { get; set; } = ChangeStatus.Draft;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class SecurityControl
{
    public Guid ControlId { get; set; }
    public Guid OrgId { get; set; }
    public string Area { get; set; } = string.Empty;
    public string Objective { get; set; } = string.Empty;
    public string Implementation { get; set; } = string.Empty;
    public string? Evidence { get; set; }
    public Guid? OwnerMembershipId { get; set; }
    public string? VerificationMethod { get; set; }
    public string? KnownGap { get; set; }
    public DateOnly? ReviewDate { get; set; }
    public string Status { get; set; } = "Active";
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class IncidentStatus
{
    public const string Observation = "Observation";
    public const string Suspected = "Suspected";
    public const string Confirmed = "Confirmed";
    public const string Resolved = "Resolved";

    public static readonly string[] All = [Observation, Suspected, Confirmed, Resolved];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

public sealed class SecurityIncident
{
    public Guid IncidentId { get; set; }
    public Guid OrgId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public DateTimeOffset DiscoveredAtUtc { get; set; }
    public Guid? ReportedByMembershipId { get; set; }
    public string? AffectedSystem { get; set; }
    public string Category { get; set; } = string.Empty;
    public string? Evidence { get; set; }
    public string? Scope { get; set; }
    public string? Impact { get; set; }
    public string? Containment { get; set; }
    public string? Investigation { get; set; }
    public string? Resolution { get; set; }
    public string? LessonsLearned { get; set; }
    public string Status { get; set; } = IncidentStatus.Observation;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class PrivacyDataItem
{
    public Guid ItemId { get; set; }
    public Guid OrgId { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string Purpose { get; set; } = string.Empty;
    public string Scope { get; set; } = string.Empty;
    public string Recipients { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string? ExternalTransfers { get; set; }
    public bool Sensitive { get; set; }
    public string? RetentionPolicyRef { get; set; }
    public string? LegalBasisRef { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class RetentionPolicy
{
    public Guid PolicyId { get; set; }
    public Guid OrgId { get; set; }
    public string RecordKind { get; set; } = string.Empty;
    public string? BusinessRetention { get; set; }
    public bool LegalHold { get; set; }
    public string? Archival { get; set; }
    public string? DeletionEligibility { get; set; }
    public Guid? OwnerMembershipId { get; set; }
    public DateOnly? ReviewedAt { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class DataRequestStatus
{
    public const string Received = "Received";
    public const string UnderReview = "UnderReview";
    public const string Responded = "Responded";
    public const string Completed = "Completed";
    public const string Rejected = "Rejected";

    public static readonly string[] All = [Received, UnderReview, Responded, Completed, Rejected];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

public sealed class DataRequest
{
    public Guid RequestId { get; set; }
    public Guid OrgId { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Scope { get; set; } = string.Empty;
    public string Status { get; set; } = DataRequestStatus.Received;
    public bool IdentityVerified { get; set; }
    public string? Sources { get; set; }
    public string? Review { get; set; }
    public string? Response { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class InternalReview
{
    public Guid ReviewId { get; set; }
    public Guid OrgId { get; set; }
    public string Scope { get; set; } = string.Empty;
    public string Objective { get; set; } = string.Empty;
    public Guid ReviewerMembershipId { get; set; }
    public DateOnly? ReviewDate { get; set; }
    public string? EvidenceRequested { get; set; }
    public string? EvidenceReviewed { get; set; }
    public string? Findings { get; set; }
    public string? Actions { get; set; }
    public string? Conclusion { get; set; }
    public string? FollowUp { get; set; }
    public string Status { get; set; } = "Open";
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
