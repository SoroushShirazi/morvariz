// Batch91: workforce ports (Application owns the seams, Infrastructure implements).

using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce.Ports;

public interface ISkillEvidenceStore
{
    Task<List<SkillEvidence>> ListForMemberAsync(Guid orgId, Guid membershipId, int cap, CancellationToken ct = default);
    Task<List<SkillEvidence>> ListForSkillAsync(Guid orgId, Guid membershipId, Guid skillId, int cap, CancellationToken ct = default);
    Task AddAsync(SkillEvidence row, CancellationToken ct = default);
}

public interface ITrainingCourseStore
{
    Task<TrainingCourse?> GetAsync(Guid courseId, CancellationToken ct = default);
    Task<List<TrainingCourse>> SearchAsync(Guid orgId, string? query, string? status, int cap, CancellationToken ct = default);
    Task AddAsync(TrainingCourse row, CancellationToken ct = default);
    Task UpdateAsync(TrainingCourse row, CancellationToken ct = default);
}

public interface ITrainingCourseRevisionStore
{
    Task<TrainingCourseRevision?> GetAsync(Guid courseId, int revisionNumber, CancellationToken ct = default);
    Task<List<TrainingCourseRevision>> ListForCourseAsync(Guid orgId, Guid courseId, CancellationToken ct = default);
    Task AddAsync(TrainingCourseRevision row, CancellationToken ct = default);
}

public interface ICourseEnrollmentStore
{
    Task<CourseEnrollment?> GetAsync(Guid enrollmentId, CancellationToken ct = default);
    Task<List<CourseEnrollment>> ListForMemberAsync(Guid orgId, Guid membershipId, int cap, CancellationToken ct = default);
    Task<List<CourseEnrollment>> ListForCourseAsync(Guid orgId, Guid courseId, int cap, CancellationToken ct = default);
    Task AddAsync(CourseEnrollment row, CancellationToken ct = default);
    Task UpdateAsync(CourseEnrollment row, CancellationToken ct = default);
}

public interface IAssessmentStore
{
    Task<Assessment?> GetAsync(Guid assessmentId, CancellationToken ct = default);
    Task<List<Assessment>> ListForMemberAsync(Guid orgId, Guid membershipId, int cap, CancellationToken ct = default);
    Task<List<Assessment>> ListForOrgAsync(Guid orgId, bool pendingOnly, int cap, CancellationToken ct = default);
    Task AddAsync(Assessment row, CancellationToken ct = default);
    Task UpdateAsync(Assessment row, CancellationToken ct = default);
}

public interface IEquipmentAuthorizationStore
{
    Task<EquipmentAuthorization?> GetAsync(Guid authorizationId, CancellationToken ct = default);
    Task<List<EquipmentAuthorization>> ListForMemberAsync(Guid orgId, Guid membershipId, int cap, CancellationToken ct = default);
    Task<List<EquipmentAuthorization>> ListForEquipmentAsync(Guid orgId, Guid equipmentId, int cap, CancellationToken ct = default);
    Task AddAsync(EquipmentAuthorization row, CancellationToken ct = default);
    Task UpdateAsync(EquipmentAuthorization row, CancellationToken ct = default);
}

public interface IProcedureAcknowledgmentStore
{
    Task<ProcedureAcknowledgment?> FindAsync(Guid orgId, Guid membershipId, Guid docId, int revisionNumber, CancellationToken ct = default);
    Task<List<ProcedureAcknowledgment>> ListForMemberAsync(Guid orgId, Guid membershipId, int cap, CancellationToken ct = default);
    Task AddAsync(ProcedureAcknowledgment row, CancellationToken ct = default);
}

public interface ITrainingRequirementStore
{
    Task<TrainingRequirement?> GetAsync(Guid requirementId, CancellationToken ct = default);
    Task<List<TrainingRequirement>> ListActiveAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task AddAsync(TrainingRequirement row, CancellationToken ct = default);
    Task UpdateAsync(TrainingRequirement row, CancellationToken ct = default);
}
