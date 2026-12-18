// Module 06: Workforce & Skills Management domain.
//
// Ownership:
//   * Technician identity remains Membership/User in the Identity module.
//   * Skill catalog remains the existing identity.Skills table; this module
//     adds taxonomy/profile/version rows keyed to SkillId (no second catalog).
//   * MemberSkill is evolved in place into the authoritative competency record
//     (claimed vs assessed vs verified, validity window, provenance).
//   * Qualification requirements, assessments, certifications, availability
//     approvals, development plans, private evidence metadata and schedule
//     revalidation markers live in the workforce schema.
//
// Rules are intentionally explicit and append-only for history. Selecting or
// declaring a skill never verifies it; completion of a development plan never
// verifies it; only a human verification/assessment decision changes the
// verified state. Expiry is evaluated from stored timestamps at read/plan time
// so a stale status can never keep an expired qualification eligible.

namespace DentalLab.Domain.Workforce;

public static class WorkforceOperationalStatuses
{
    public const string Invited = "Invited";
    public const string Active = "Active";
    public const string Inactive = "Inactive";
    public const string Suspended = "Suspended";
    public const string Archived = "Archived";
    public static readonly string[] All = [Invited, Active, Inactive, Suspended, Archived];
    public static bool IsKnown(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
    public static bool IsOperational(string? value) => value == Active;
}

public static class CompetencyStatuses
{
    public const string LegacyUnverified = "LegacyUnverified";
    public const string SelfDeclared = "SelfDeclared";
    public const string PendingAssessment = "PendingAssessment";
    public const string UnderReview = "UnderReview";
    public const string Verified = "Verified";
    public const string ConditionallyQualified = "ConditionallyQualified";
    public const string Expired = "Expired";
    public const string Suspended = "Suspended";
    public const string Revoked = "Revoked";
    public const string Rejected = "Rejected";

    public static readonly string[] All =
    [
        LegacyUnverified, SelfDeclared, PendingAssessment, UnderReview, Verified,
        ConditionallyQualified, Expired, Suspended, Revoked, Rejected
    ];

    public static bool IsKnown(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
    public static bool IsVerifiedState(string? value) => value is Verified or ConditionallyQualified;
    public static bool IsPending(string? value) => value is SelfDeclared or PendingAssessment or UnderReview;
    public static bool IsTerminalOrRevoked(string? value) => value is Revoked or Suspended or Rejected;
}

public static class CompetencyVerificationSources
{
    public const string LegacyGrant = "LegacyGrant";
    public const string LegacyAssessment = "LegacyAssessment";
    public const string LegacyEvidence = "LegacyEvidence";
    public const string Module06 = "Module06";
    public const string Migration = "Migration";
    public static bool IsKnown(string? value) =>
        value is LegacyGrant or LegacyAssessment or LegacyEvidence or Module06 or Migration;
}

public static class CompetencyAssessmentResults
{
    public const string Pending = "Pending";
    public const string Pass = "Pass";
    public const string Fail = "Fail";
    public const string Incomplete = "Incomplete";
    public static readonly string[] All = [Pending, Pass, Fail, Incomplete];
    public static bool IsKnown(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}

public static class CertificationStatuses
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string PendingVerification = "PendingVerification";
    public const string Verified = "Verified";
    public const string Rejected = "Rejected";
    public const string ExpiringSoon = "ExpiringSoon";
    public const string Expired = "Expired";
    public const string Suspended = "Suspended";
    public const string Revoked = "Revoked";
    public const string Superseded = "Superseded";
    public const string Renewed = "Renewed";

    public static readonly string[] All =
    [
        Draft, Submitted, PendingVerification, Verified, Rejected, ExpiringSoon,
        Expired, Suspended, Revoked, Superseded, Renewed
    ];

    public static bool IsKnown(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
    public static bool IsActiveVerified(string? value) => value is Verified or ExpiringSoon;
    public static bool IsTerminal(string? value) => value is Rejected or Revoked or Superseded or Renewed;
}

public static class CertificationRenewalStatuses
{
    public const string Requested = "Requested";
    public const string EvidenceSubmitted = "EvidenceSubmitted";
    public const string UnderReview = "UnderReview";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public static readonly string[] All = [Requested, EvidenceSubmitted, UnderReview, Approved, Rejected];
    public static bool IsKnown(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}

public static class AvailabilityKinds
{
    public const string PlannedAbsence = "PlannedAbsence";
    public const string Training = "Training";
    public const string TemporaryUnavailability = "TemporaryUnavailability";
    public const string SpecialAvailability = "SpecialAvailability";
    public const string UnplannedAbsence = "UnplannedAbsence";
    public const string ApprovedLeave = "ApprovedLeave";
    public const string SickLeave = "SickLeave";

    public static readonly string[] All =
    [
        PlannedAbsence, Training, TemporaryUnavailability, SpecialAvailability,
        UnplannedAbsence, ApprovedLeave, SickLeave
    ];

    public static bool IsKnown(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}

public static class AvailabilityStatuses
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Cancelled = "Cancelled";
    public static readonly string[] All = [Draft, Submitted, Approved, Rejected, Cancelled];
    public static bool IsKnown(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
    public static bool IsActive(string? value) => value is Submitted or Approved;
}

public static class AvailabilityVisibilities
{
    public const string Operational = "Operational";
    public const string Private = "Private";
    public static readonly string[] All = [Operational, Private];
    public static bool IsKnown(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}

public static class DevelopmentPlanStatuses
{
    public const string Draft = "Draft";
    public const string Planned = "Planned";
    public const string InProgress = "InProgress";
    public const string OnHold = "OnHold";
    public const string AwaitingAssessment = "AwaitingAssessment";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
        [Draft, Planned, InProgress, OnHold, AwaitingAssessment, Completed, Cancelled];

    public static bool IsKnown(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
    public static bool IsTerminal(string? value) => value is Completed or Cancelled;
}

public static class DevelopmentMilestoneStatuses
{
    public const string Pending = "Pending";
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
    public static readonly string[] All = [Pending, InProgress, Completed];
    public static bool IsKnown(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}

public static class QualificationRequirementModes
{
    public const string All = "All";
    public const string Any = "Any";
    public static readonly string[] AllModes = [All, Any];
    public static bool IsKnown(string? value) => value is All or Any;
}

public static class SkillRelationKinds
{
    public const string Prerequisite = "Prerequisite";
    public const string Related = "Related";
    public const string Equivalent = "Equivalent";
    public static readonly string[] All = [Prerequisite, Related, Equivalent];
    public static bool IsKnown(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}

public static class SkillApplicabilityScopes
{
    public const string Operation = "Operation";
    public const string ProductCategory = "ProductCategory";
    public const string Workcell = "Workcell";
    public static readonly string[] All = [Operation, ProductCategory, Workcell];
    public static bool IsKnown(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}

public static class RevalidationStatuses
{
    public const string Open = "Open";
    public const string Acknowledged = "Acknowledged";
    public const string Resolved = "Resolved";
    public static readonly string[] All = [Open, Acknowledged, Resolved];
    public static bool IsKnown(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}

public static class AssignmentHistoryActions
{
    public const string Assigned = "Assigned";
    public const string Reassigned = "Reassigned";
    public const string Unassigned = "Unassigned";
    public const string Scheduled = "Scheduled";
    public const string Published = "Published";
    public const string ManualMoved = "ManualMoved";
    public const string ManualReassigned = "ManualReassigned";
}

public static class WorkloadIndicators
{
    public const string Underutilized = "Underutilized";
    public const string Balanced = "Balanced";
    public const string High = "High";
    public const string Overloaded = "Overloaded";
    public const string Unavailable = "Unavailable";
    public const string InsufficientQualifiedCapacity = "InsufficientQualifiedCapacity";
}

public static class CoverageRisks
{
    public const string NoCoverage = "NoCoverage";
    public const string CriticalCoverage = "CriticalCoverage";
    public const string LimitedCoverage = "LimitedCoverage";
    public const string AdequateCoverage = "AdequateCoverage";
    public const string CoverageAtRisk = "CoverageAtRisk";
    public static readonly string[] All = [NoCoverage, CriticalCoverage, LimitedCoverage, AdequateCoverage, CoverageAtRisk];
}

public static class WorkforceDocumentKinds
{
    public const string Certificate = "Certificate";
    public const string AssessmentEvidence = "AssessmentEvidence";
    public const string TrainingEvidence = "TrainingEvidence";
    public const string QualificationRecord = "QualificationRecord";
    public const string Other = "Other";
    public static readonly string[] All = [Certificate, AssessmentEvidence, TrainingEvidence, QualificationRecord, Other];
    public static bool IsKnown(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}

// ---------------------------------------------------------------------------
// Skill taxonomy and proficiency framework
// ---------------------------------------------------------------------------

public sealed class SkillCategory
{
    public Guid CategoryId { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>1:1 extension of the existing identity.Skills catalog row. No
/// second skill catalog is created; the owning Skill row stays in Identity.</summary>
public sealed class SkillDefinitionProfile
{
    public Guid SkillId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? CategoryId { get; set; }
    public string? Code { get; set; }
    public string? Description { get; set; }
    public Guid? ParentSkillId { get; set; }
    public string? DefaultAssessmentMethod { get; set; }
    public int? DefaultValidityDays { get; set; }
    public Guid? RequiredCertificationTypeId { get; set; }
    public bool IsActive { get; set; } = true;
    public int CurrentVersionNumber { get; set; } = 1;
    public string Source { get; set; } = "Module06";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class SkillDefinitionVersion
{
    public Guid VersionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid SkillId { get; set; }
    public int VersionNumber { get; set; }
    public string SnapshotJson { get; set; } = "{}";
    public string? ChangeNote { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class SkillRelation
{
    public Guid RelationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid SkillId { get; set; }
    public Guid RelatedSkillId { get; set; }
    public string RelationKind { get; set; } = SkillRelationKinds.Prerequisite;
    public int? MinLevelOrdinal { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class SkillApplicability
{
    public Guid ApplicabilityId { get; set; }
    public Guid OrgId { get; set; }
    public Guid SkillId { get; set; }
    public string ScopeKind { get; set; } = SkillApplicabilityScopes.Operation;
    /// <summary>Workcell reference when ScopeKind=Workcell.</summary>
    public Guid? ScopeId { get; set; }
    /// <summary>Operation key/name or product category when applicable.</summary>
    public string? ScopeValue { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class ProficiencyFramework
{
    public Guid FrameworkId { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ProficiencyLevel
{
    public Guid LevelId { get; set; }
    public Guid OrgId { get; set; }
    public Guid FrameworkId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int Ordinal { get; set; }
    public string? AssessmentCriteria { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = [];
}

// ---------------------------------------------------------------------------
// Technician profile and organizational assignment
// ---------------------------------------------------------------------------

public sealed class TechnicianProfile
{
    /// <summary>Shared primary key with Membership (identity is never duplicated).</summary>
    public Guid MembershipId { get; set; }
    public Guid OrgId { get; set; }
    public string? ProfessionalIdentifier { get; set; }
    public string? JobTitle { get; set; }
    public string? ProfessionalRole { get; set; }
    public Guid? PrimaryDepartmentId { get; set; }
    public Guid? PrimaryWorkcellId { get; set; }
    public string? Biography { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public DateTimeOffset? JoinedAtUtc { get; set; }
    public string OperationalStatus { get; set; } = WorkforceOperationalStatuses.Active;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class TechnicianStatusHistory
{
    public Guid HistoryId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public string PreviousStatus { get; set; } = string.Empty;
    public string NewStatus { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public Guid ActorMembershipId { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
}

public sealed class TechnicianWorkcenterAssignment
{
    public Guid AssignmentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid WorkcellId { get; set; }
    public bool IsPrimary { get; set; }
    public DateTimeOffset EffectiveFromUtc { get; set; }
    public DateTimeOffset? EffectiveToUtc { get; set; }
    public string? Notes { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public Guid? EndedByMembershipId { get; set; }
    public DateTimeOffset? EndedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

// ---------------------------------------------------------------------------
// Competency assessment and provenance history
// ---------------------------------------------------------------------------

public sealed class CompetencyAssessment
{
    public Guid AssessmentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid SkillId { get; set; }
    public string Method { get; set; } = "Practical";
    public string Result { get; set; } = CompetencyAssessmentResults.Pending;
    public Guid AssessorMembershipId { get; set; }
    public DateTimeOffset? ScheduledForUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public string PreviousStatus { get; set; } = CompetencyStatuses.LegacyUnverified;
    public int? PreviousLevelOrdinal { get; set; }
    public int? ClaimedLevelOrdinal { get; set; }
    public int? AssessedLevelOrdinal { get; set; }
    public string? CriteriaNotes { get; set; }
    public string? EvidenceNote { get; set; }
    public Guid? EvidenceDocumentId { get; set; }
    public string? ReviewerComments { get; set; }
    public DateTimeOffset? NextAssessmentDueAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CompetencyStateHistory
{
    public Guid HistoryId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid SkillId { get; set; }
    public string PreviousStatus { get; set; } = string.Empty;
    public string NewStatus { get; set; } = string.Empty;
    public int? PreviousLevelOrdinal { get; set; }
    public int? NewLevelOrdinal { get; set; }
    public Guid ActorMembershipId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? EvidenceReference { get; set; }
    public Guid? AssessmentId { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
}

// ---------------------------------------------------------------------------
// Certification management
// ---------------------------------------------------------------------------

public sealed class CertificationType
{
    public Guid CertificationTypeId { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? IssuingOrganization { get; set; }
    public string? RequiredIssuingBody { get; set; }
    public string? Description { get; set; }
    public string? Category { get; set; }
    public int? DefaultValidityMonths { get; set; }
    public string? RenewalRequirements { get; set; }
    public bool IsMandatory { get; set; }
    public string ApplicableOperationsJson { get; set; } = "[]";
    public string ApplicableSkillIdsJson { get; set; } = "[]";
    public bool IsActive { get; set; } = true;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class TechnicianCertification
{
    public Guid CertificationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid CertificationTypeId { get; set; }
    public string? CertificateNumber { get; set; }
    public string? IssuingOrganization { get; set; }
    public DateOnly? IssueDate { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    /// <summary>Lifecycle state: Draft, Submitted, PendingVerification, Verified,
    /// Rejected, Expired, Suspended, Revoked, Superseded. ExpiringSoon is a
    /// computed view state from ExpiryDate + configured warning thresholds.</summary>
    public string Status { get; set; } = CertificationStatuses.Draft;
    public string? VerificationMethod { get; set; }
    public Guid? ReviewerMembershipId { get; set; }
    public Guid? SupportingDocumentId { get; set; }
    public string? Restrictions { get; set; }
    public string? RenewalStatus { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public DateTimeOffset? VerifiedAtUtc { get; set; }
    public Guid? RenewalOfCertificationId { get; set; }
    public Guid? SupersededByCertificationId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CertificationStateHistory
{
    public Guid HistoryId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CertificationId { get; set; }
    public string PreviousStatus { get; set; } = string.Empty;
    public string NewStatus { get; set; } = string.Empty;
    public Guid ActorMembershipId { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
}

// ---------------------------------------------------------------------------
// Qualification requirements
// ---------------------------------------------------------------------------

public sealed class QualificationRequirement
{
    public Guid RequirementId { get; set; }
    public Guid OrgId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? OperationKey { get; set; }
    public string? OperationName { get; set; }
    public Guid? WorkcellId { get; set; }
    public Guid? EquipmentId { get; set; }
    public string? ProductCategory { get; set; }
    /// <summary>All = every associated skill required; Any = one of the associated skills suffices.</summary>
    public string Mode { get; set; } = QualificationRequirementModes.All;
    /// <summary>Minimum verified proficiency ordinal applied as a floor to every skill row.</summary>
    public int? MinLevelOrdinal { get; set; }
    public bool RequireVerified { get; set; } = true;
    public bool RequireCurrentCertification { get; set; }
    public Guid? RequiredCertificationTypeId { get; set; }
    public bool RequireEquipmentAuthorization { get; set; }
    public bool RequireWorkcenterAssignment { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class QualificationRequirementSkill
{
    public Guid RequirementId { get; set; }
    public Guid OrgId { get; set; }
    public Guid SkillId { get; set; }
    public int MinLevelOrdinal { get; set; } = 1;
    public bool RequireVerified { get; set; } = true;
}

// ---------------------------------------------------------------------------
// Workforce availability (approved leave remains in LeaveRequest)
// ---------------------------------------------------------------------------

public sealed class TechnicianAvailability
{
    public Guid AvailabilityId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public string Kind { get; set; } = AvailabilityKinds.TemporaryUnavailability;
    public DateTimeOffset StartUtc { get; set; }
    public DateTimeOffset EndUtc { get; set; }
    public string TimeZoneId { get; set; } = "UTC";
    public string Status { get; set; } = AvailabilityStatuses.Draft;
    public Guid RequestedByMembershipId { get; set; }
    public Guid? ReviewedByMembershipId { get; set; }
    public string? ReviewNote { get; set; }
    public string Visibility { get; set; } = AvailabilityVisibilities.Operational;
    public string? Reason { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

// ---------------------------------------------------------------------------
// Development plans
// ---------------------------------------------------------------------------

public sealed class SkillDevelopmentPlan
{
    public Guid PlanId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid TargetSkillId { get; set; }
    public int? CurrentLevelOrdinal { get; set; }
    public int TargetLevelOrdinal { get; set; } = 1;
    public string Objective { get; set; } = string.Empty;
    public Guid? MentorMembershipId { get; set; }
    public Guid? SupervisorMembershipId { get; set; }
    public DateOnly? TargetCompletionDate { get; set; }
    public string Status { get; set; } = DevelopmentPlanStatuses.Draft;
    public bool AssessmentRequired { get; set; } = true;
    public string? ReviewNotes { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class DevelopmentMilestone
{
    public Guid MilestoneId { get; set; }
    public Guid OrgId { get; set; }
    public Guid PlanId { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateOnly? DueDate { get; set; }
    public string Status { get; set; } = DevelopmentMilestoneStatuses.Pending;
    public string? EvidenceNote { get; set; }
    public Guid? EvidenceDocumentId { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

// ---------------------------------------------------------------------------
// Private workforce documents (bytes live in IFileStore, never SQL/public URLs)
// ---------------------------------------------------------------------------

public sealed class WorkforceDocument
{
    public Guid DocumentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public string Kind { get; set; } = WorkforceDocumentKinds.Other;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Sha256 { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
    public Guid? LinkedEntityId { get; set; }
    public Guid UploadedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

// ---------------------------------------------------------------------------
// Schedule revalidation markers (never rewrite an active schedule)
// ---------------------------------------------------------------------------

public sealed class WorkforceScheduleRevalidation
{
    public Guid RevalidationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? RunId { get; set; }
    public Guid? TaskId { get; set; }
    public Guid MembershipId { get; set; }
    public string TriggerEvent { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = RevalidationStatuses.Open;
    public DateTimeOffset DetectedAtUtc { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public Guid? ResolvedByMembershipId { get; set; }
    public string? ResolutionNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

// ---------------------------------------------------------------------------
// Workforce configuration and assignment history
// ---------------------------------------------------------------------------

public sealed class WorkforceSettings
{
    public Guid OrgId { get; set; }
    public bool SeparationOfDutiesEnabled { get; set; } = true;
    /// <summary>Explicit small-laboratory exception: when enabled, a manager
    /// with both manage and approval permissions may act as assessor with a
    /// mandatory reason; every exception is audited.</summary>
    public bool AllowSelfApprovalException { get; set; }
    public string ExpiryWarningDaysCsv { get; set; } = "90,60,30,7";
    public int UnderutilizedPercent { get; set; } = 40;
    public int HighWorkloadPercent { get; set; } = 85;
    public int OverloadedPercent { get; set; } = 100;
    public bool EnforceStrictVerificationOnAssignment { get; set; }
    public Guid? UpdatedByMembershipId { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public IReadOnlyList<int> WarningDays() => ExpiryWarningDaysCsv
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(s => int.TryParse(s, out var n) ? n : -1)
        .Where(n => n is >= 0 and <= 3650)
        .Distinct().OrderByDescending(n => n).ToList();
}

public sealed class TechnicianAssignmentHistory
{
    public Guid HistoryId { get; set; }
    public Guid OrgId { get; set; }
    public Guid TaskId { get; set; }
    public Guid CaseId { get; set; }
    public string? OperationKey { get; set; }
    public string? OperationName { get; set; }
    public Guid? TechnicianMembershipId { get; set; }
    public Guid? PreviousTechnicianMembershipId { get; set; }
    public string Source { get; set; } = "Production";
    public string Action { get; set; } = AssignmentHistoryActions.Assigned;
    public int? PlannedMinutes { get; set; }
    public DateTimeOffset? StartUtc { get; set; }
    public DateTimeOffset? EndUtc { get; set; }
    public string? Reason { get; set; }
    public string QualificationSnapshotJson { get; set; } = "{}";
    public Guid ActorMembershipId { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
}
