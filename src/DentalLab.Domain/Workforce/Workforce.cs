// Batch91: workforce capability + training academy. Provenance is explicit:
// declarations never silently become verifications; completions never imply
// licenses; authorizations are human decisions with recorded evidence.

namespace DentalLab.Domain.Workforce;

public static class SkillEvidenceKind
{
    public const string Declared = "Declared";
    public const string ManagerEntered = "ManagerEntered";
    public const string EvidenceSubmitted = "EvidenceSubmitted";
    public const string Verified = "Verified";
    public const string Revoked = "Revoked";

    public static readonly string[] All = [Declared, ManagerEntered, EvidenceSubmitted, Verified, Revoked];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

/// <summary>Append-only provenance event for a member↔skill relationship.</summary>
public sealed class SkillEvidence
{
    public Guid EvidenceId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid SkillId { get; set; }
    public string Kind { get; set; } = SkillEvidenceKind.Declared;
    public string? Detail { get; set; }
    public Guid ActorMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public static class CourseStatus
{
    public const string Draft = "Draft";
    public const string Published = "Published";
    public const string Archived = "Archived";

    public static readonly string[] All = [Draft, Published, Archived];
}

public sealed class TrainingCourse
{
    public Guid CourseId { get; set; }
    public Guid OrgId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Status { get; set; } = CourseStatus.Draft;
    public int CurrentRevision { get; set; } = 1;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Immutable course snapshot. Procedure references pin exact TechDoc
/// revisions; historic enrollments keep the revision they ran against.</summary>
public sealed class TrainingCourseRevision
{
    public Guid RevisionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CourseId { get; set; }
    public int RevisionNumber { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Body { get; set; }
    public Guid? ProcedureDocId { get; set; }
    public int? ProcedureRevision { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public static class EnrollmentStatus
{
    public const string Enrolled = "Enrolled";
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All = [Enrolled, InProgress, Completed, Cancelled];
}

public sealed class CourseEnrollment
{
    public Guid EnrollmentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CourseId { get; set; }
    public int RevisionNumber { get; set; }
    public Guid MembershipId { get; set; }
    public string Status { get; set; } = EnrollmentStatus.Enrolled;
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class AssessmentKind
{
    public const string Knowledge = "Knowledge";
    public const string ProcedureAck = "ProcedureAck";
    public const string Practical = "Practical";
    public const string Equipment = "Equipment";
    public const string Workflow = "Workflow";
    public const string Quality = "Quality";

    public static readonly string[] All = [Knowledge, ProcedureAck, Practical, Equipment, Workflow, Quality];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

public static class AssessmentResult
{
    public const string Pending = "Pending";
    public const string Pass = "Pass";
    public const string Fail = "Fail";

    public static readonly string[] All = [Pending, Pass, Fail];
}

public sealed class Assessment
{
    public Guid AssessmentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid? SkillId { get; set; }
    public Guid? CourseId { get; set; }
    public Guid? EnrollmentId { get; set; }
    public Guid? ProcedureDocId { get; set; }
    public int? ProcedureRevision { get; set; }
    public Guid? EquipmentId { get; set; }
    public string Kind { get; set; } = AssessmentKind.Knowledge;
    public Guid AssessorMembershipId { get; set; }
    public string Result { get; set; } = AssessmentResult.Pending;
    public string? Evidence { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class AuthorizationStatus
{
    public const string Active = "Active";
    public const string Suspended = "Suspended";
    public const string Revoked = "Revoked";

    public static readonly string[] All = [Active, Suspended, Revoked];
}

public sealed class EquipmentAuthorization
{
    public Guid AuthorizationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid EquipmentId { get; set; }
    public string Operation { get; set; } = string.Empty;
    public string? Scope { get; set; }
    public string? Evidence { get; set; }
    public string Status { get; set; } = AuthorizationStatus.Active;
    public Guid DecidedByMembershipId { get; set; }
    public DateTimeOffset DecidedAtUtc { get; set; }
    public DateTimeOffset? ValidUntilUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ProcedureAcknowledgment
{
    public Guid AckId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid DocId { get; set; }
    public int RevisionNumber { get; set; }
    public bool Required { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public static class RequirementSource
{
    public const string Organization = "Organization";
    public const string Procedure = "Procedure";
    public const string Equipment = "Equipment";
    public const string Suggested = "Suggested";

    public static readonly string[] All = [Organization, Procedure, Equipment, Suggested];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

public sealed class TrainingRequirement
{
    public Guid RequirementId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? SkillId { get; set; }
    public Guid? ProcedureDocId { get; set; }
    public Guid? EquipmentId { get; set; }
    public Guid? CourseId { get; set; }
    public string Source { get; set; } = RequirementSource.Organization;
    public bool IsMandatory { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid OwnerMembershipId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
