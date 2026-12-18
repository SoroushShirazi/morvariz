// Module 06: application ports for workforce management. Services own rules;
// Infrastructure owns EF/SQL, schedule/calendar ingestion and private files.

using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Scheduling;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce.Ports;

public sealed record WorkforceMemberIdentityRow(
    Guid MembershipId, Guid UserId, string UserName, string DisplayName, string Email,
    Guid? BranchId, string MembershipStatus, DateTimeOffset CreatedAtUtc);

public sealed record WorkforceWorkcellRow(
    Guid WorkcellId, string Name, string? Code, string? Category, Guid? BranchId, bool IsActive);

public sealed record WorkforceRequirementBundle(
    QualificationRequirement Requirement, IReadOnlyList<QualificationRequirementSkill> Skills);

public sealed record WorkforceTaskFactRow(
    Guid TaskId, Guid CaseId, string CaseNumber, Guid? BranchId, string Title, string Kind,
    string Status, string Priority, Guid? AssignedMembershipId, DateOnly? DueDate,
    Guid? RequiredSkillId, DateOnly? CaseDueDate, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc,
    Guid? RequiredWorkcellId, Guid? RequiredEquipmentId, string? OperationKey,
    string? OperationName, int? PlannedMinutes);

public sealed record WorkforceActualOperationRow(
    Guid OperationId, Guid TaskId, Guid CaseId, string Type, Guid? EquipmentId,
    Guid? OperatorMembershipId, DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc,
    string Status);

public sealed record WorkforceUnavailableIntervalRow(
    Guid MembershipId, DateTimeOffset StartUtc, DateTimeOffset EndUtc, string Source, string? Reason);

public sealed record WorkforceSkillEvidenceKey(Guid MembershipId, Guid SkillId);

public sealed record WorkforceRunSnapshotRow(
    Guid RunId, Guid? BranchId, string Status, DateTimeOffset? PublishedAtUtc,
    IReadOnlyList<WorkforceRunAllocationRow> Allocations);

public sealed record WorkforceRunAllocationRow(
    Guid TaskId, Guid CaseId, string TaskTitle, Guid WorkcellId, string WorkcellName,
    Guid? TechnicianMembershipId, Guid? EquipmentId, string? OperationKey, string? OperationName,
    DateTimeOffset StartUtc, DateTimeOffset EndUtc, int Minutes, bool Locked, bool IsManual);

public sealed record WorkforceInterval(DateTimeOffset StartUtc, DateTimeOffset EndUtc);

public sealed record WorkforceShiftInput(
    int DayOfWeek, int StartMinute, int EndMinute, int? BreakStartMinute, int? BreakEndMinute);

public sealed record WorkforceCalendarExceptionInput(
    DateOnly Date, string Kind, int? StartMinute, int? EndMinute,
    int? BreakStartMinute, int? BreakEndMinute, string? Reason);

public sealed record WorkforceMemberSchedule(
    Guid MembershipId, string Source, IReadOnlyList<WorkforceInterval> WithBreaks,
    IReadOnlyList<WorkforceInterval> WithoutBreaks, int BreakMinutes,
    IReadOnlyList<string> Warnings, string? CalendarName = null, string? TimeZoneId = null,
    IReadOnlyList<WorkforceShiftInput>? Shifts = null);

public sealed record WorkforceScheduleBatch(
    Guid OrgId, string DefaultTimeZoneId, bool FallbackUsed,
    IReadOnlyList<WorkforceMemberSchedule> Members, IReadOnlyList<string> Warnings);

public sealed record WorkforceMembershipCalendarView(
    Guid? CalendarId, string Name, string TimeZoneId, bool IsMembershipScoped,
    IReadOnlyList<WorkforceShiftInput> Shifts, IReadOnlyList<WorkforceCalendarExceptionInput> Exceptions);

public interface IWorkforceSchedulePort
{
    Task<WorkforceScheduleBatch> GetScheduleContextAsync(
        Guid orgId, Guid? branchId, IReadOnlyCollection<Guid> membershipIds,
        DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default);

    Task<WorkforceMembershipCalendarView?> GetEffectiveCalendarAsync(
        Guid orgId, Guid membershipId, Guid? branchId, CancellationToken ct = default);

    Task<Result> SaveMembershipCalendarAsync(
        Guid orgId, Guid membershipId, string name, string timeZoneId,
        IReadOnlyList<WorkforceShiftInput> shifts,
        IReadOnlyList<WorkforceCalendarExceptionInput> exceptions,
        Guid actorMembershipId, CancellationToken ct = default);

    Task<List<WorkforceRunSnapshotRow>> ListRunsForRevalidationAsync(
        Guid orgId, CancellationToken ct = default);
}

public interface IWorkforceManagementStore
{
    // Settings
    Task<WorkforceSettings?> GetSettingsAsync(Guid orgId, CancellationToken ct = default);
    Task AddSettingsAsync(WorkforceSettings row, CancellationToken ct = default);
    Task UpdateSettingsAsync(WorkforceSettings row, CancellationToken ct = default);

    // Skill catalog (canonical Skill row + Module 06 profile)
    Task<List<Skill>> ListSkillsAsync(Guid orgId, CancellationToken ct = default);
    Task<Skill?> GetSkillAsync(Guid orgId, Guid skillId, CancellationToken ct = default);
    Task AddSkillAsync(Skill skill, CancellationToken ct = default);
    Task UpdateSkillAsync(Skill skill, CancellationToken ct = default);
    Task<List<SkillCategory>> ListSkillCategoriesAsync(Guid orgId, CancellationToken ct = default);
    Task<SkillCategory?> GetSkillCategoryAsync(Guid orgId, Guid categoryId, CancellationToken ct = default);
    Task AddSkillCategoryAsync(SkillCategory row, CancellationToken ct = default);
    Task UpdateSkillCategoryAsync(SkillCategory row, CancellationToken ct = default);
    Task<List<SkillDefinitionProfile>> ListSkillProfilesAsync(Guid orgId, CancellationToken ct = default);
    Task<SkillDefinitionProfile?> GetSkillProfileAsync(Guid orgId, Guid skillId, CancellationToken ct = default);
    Task AddSkillProfileAsync(SkillDefinitionProfile row, CancellationToken ct = default);
    Task UpdateSkillProfileAsync(SkillDefinitionProfile row, CancellationToken ct = default);
    Task<List<SkillDefinitionVersion>> ListSkillVersionsAsync(
        Guid orgId, Guid? skillId, CancellationToken ct = default);
    Task AddSkillVersionAsync(SkillDefinitionVersion row, CancellationToken ct = default);
    Task<List<SkillRelation>> ListSkillRelationsAsync(Guid orgId, Guid? skillId, CancellationToken ct = default);
    Task AddSkillRelationAsync(SkillRelation row, CancellationToken ct = default);
    Task RemoveSkillRelationAsync(SkillRelation row, CancellationToken ct = default);
    Task<List<SkillApplicability>> ListSkillApplicabilitiesAsync(
        Guid orgId, Guid? skillId, CancellationToken ct = default);
    Task AddSkillApplicabilityAsync(SkillApplicability row, CancellationToken ct = default);
    Task RemoveSkillApplicabilityAsync(SkillApplicability row, CancellationToken ct = default);

    // Proficiency framework
    Task<List<ProficiencyFramework>> ListProficiencyFrameworksAsync(Guid orgId, CancellationToken ct = default);
    Task<ProficiencyFramework?> GetProficiencyFrameworkAsync(Guid orgId, Guid frameworkId, CancellationToken ct = default);
    Task AddProficiencyFrameworkAsync(ProficiencyFramework row, CancellationToken ct = default);
    Task UpdateProficiencyFrameworkAsync(ProficiencyFramework row, CancellationToken ct = default);
    Task<List<ProficiencyLevel>> ListProficiencyLevelsAsync(
        Guid orgId, Guid? frameworkId, CancellationToken ct = default);
    Task<ProficiencyLevel?> GetProficiencyLevelAsync(Guid orgId, Guid levelId, CancellationToken ct = default);
    Task AddProficiencyLevelAsync(ProficiencyLevel row, CancellationToken ct = default);
    Task UpdateProficiencyLevelAsync(ProficiencyLevel row, CancellationToken ct = default);

    // Certification type catalog
    Task<List<CertificationType>> ListCertificationTypesAsync(
        Guid orgId, bool activeOnly = false, CancellationToken ct = default);
    Task<CertificationType?> GetCertificationTypeAsync(Guid orgId, Guid typeId, CancellationToken ct = default);
    Task AddCertificationTypeAsync(CertificationType row, CancellationToken ct = default);
    Task UpdateCertificationTypeAsync(CertificationType row, CancellationToken ct = default);

    // Qualification requirements
    Task<List<WorkforceRequirementBundle>> ListRequirementsAsync(
        Guid orgId, bool activeOnly = false, CancellationToken ct = default);
    Task<WorkforceRequirementBundle?> GetRequirementAsync(Guid orgId, Guid requirementId, CancellationToken ct = default);
    Task AddRequirementAsync(QualificationRequirement row, IReadOnlyList<QualificationRequirementSkill> skills, CancellationToken ct = default);
    Task UpdateRequirementAsync(QualificationRequirement row, IReadOnlyList<QualificationRequirementSkill> skills, CancellationToken ct = default);

    // Identity-linked technician profiles / org / work centers
    Task<List<WorkforceMemberIdentityRow>> ListMemberIdentitiesAsync(Guid orgId, CancellationToken ct = default);
    Task<WorkforceMemberIdentityRow?> GetMemberIdentityAsync(Guid orgId, Guid membershipId, CancellationToken ct = default);
    Task<List<Guid>> ListPortalMembershipIdsAsync(Guid orgId, CancellationToken ct = default);
    Task<List<WorkforceSkillEvidenceKey>> ListVerifiedSkillEvidenceKeysAsync(Guid orgId, CancellationToken ct = default);
    Task<List<TechnicianProfile>> ListProfilesAsync(Guid orgId, CancellationToken ct = default);
    Task<TechnicianProfile?> GetProfileAsync(Guid orgId, Guid membershipId, CancellationToken ct = default);
    Task AddProfileAsync(TechnicianProfile row, CancellationToken ct = default);
    Task UpdateProfileAsync(TechnicianProfile row, CancellationToken ct = default);
    Task<List<TechnicianStatusHistory>> ListStatusHistoryAsync(Guid orgId, Guid membershipId, CancellationToken ct = default);
    Task AddStatusHistoryAsync(TechnicianStatusHistory row, CancellationToken ct = default);
    Task<List<WorkforceWorkcellRow>> ListWorkcellsAsync(Guid orgId, CancellationToken ct = default);
    Task<List<OrgUnit>> ListOrgUnitsAsync(Guid orgId, CancellationToken ct = default);
    Task<OrgUnit?> GetOrgUnitAsync(Guid orgId, Guid unitId, CancellationToken ct = default);
    Task AddOrgUnitAsync(OrgUnit row, CancellationToken ct = default);
    Task UpdateOrgUnitAsync(OrgUnit row, CancellationToken ct = default);
    Task<List<OrgUnitMember>> ListOrgUnitMembersAsync(Guid orgId, Guid? unitId = null, CancellationToken ct = default);
    Task AddOrgUnitMemberAsync(OrgUnitMember row, CancellationToken ct = default);
    Task RemoveOrgUnitMemberAsync(OrgUnitMember row, CancellationToken ct = default);
    Task<List<TechnicianWorkcenterAssignment>> ListWorkcenterAssignmentsAsync(
        Guid orgId, Guid? membershipId = null, bool activeOnly = false, CancellationToken ct = default);
    Task<TechnicianWorkcenterAssignment?> GetWorkcenterAssignmentAsync(Guid orgId, Guid assignmentId, CancellationToken ct = default);
    Task AddWorkcenterAssignmentAsync(TechnicianWorkcenterAssignment row, CancellationToken ct = default);
    Task UpdateWorkcenterAssignmentAsync(TechnicianWorkcenterAssignment row, CancellationToken ct = default);

    // Competencies, assessments, evidence and history
    Task<List<MemberSkill>> ListMemberSkillsAsync(Guid orgId, Guid? membershipId = null, CancellationToken ct = default);
    Task<MemberSkill?> GetMemberSkillAsync(Guid orgId, Guid membershipId, Guid skillId, CancellationToken ct = default);
    Task AddMemberSkillAsync(MemberSkill row, CancellationToken ct = default);
    Task UpdateMemberSkillAsync(MemberSkill row, CancellationToken ct = default);
    Task<List<SkillEvidence>> ListSkillEvidenceAsync(Guid orgId, Guid membershipId, Guid? skillId = null, CancellationToken ct = default);
    Task AddSkillEvidenceAsync(SkillEvidence row, CancellationToken ct = default);
    Task<List<CompetencyStateHistory>> ListCompetencyHistoryAsync(
        Guid orgId, Guid membershipId, Guid? skillId = null, CancellationToken ct = default);
    Task AddCompetencyHistoryAsync(CompetencyStateHistory row, CancellationToken ct = default);
    Task<List<CompetencyAssessment>> ListCompetencyAssessmentsAsync(
        Guid orgId, Guid? membershipId = null, Guid? assessorMembershipId = null,
        bool? pendingOnly = null, int take = 200, CancellationToken ct = default);
    Task<CompetencyAssessment?> GetCompetencyAssessmentAsync(Guid orgId, Guid assessmentId, CancellationToken ct = default);
    Task AddCompetencyAssessmentAsync(CompetencyAssessment row, CancellationToken ct = default);
    Task UpdateCompetencyAssessmentAsync(CompetencyAssessment row, CancellationToken ct = default);

    // Technician certifications
    Task<List<TechnicianCertification>> ListTechnicianCertificationsAsync(
        Guid orgId, Guid? membershipId = null, CancellationToken ct = default);
    Task<TechnicianCertification?> GetTechnicianCertificationAsync(Guid orgId, Guid certificationId, CancellationToken ct = default);
    Task AddTechnicianCertificationAsync(TechnicianCertification row, CancellationToken ct = default);
    Task UpdateTechnicianCertificationAsync(TechnicianCertification row, CancellationToken ct = default);
    Task<List<CertificationStateHistory>> ListCertificationHistoryAsync(
        Guid orgId, Guid certificationId, CancellationToken ct = default);
    Task AddCertificationHistoryAsync(CertificationStateHistory row, CancellationToken ct = default);

    // Availability, approved leave, manual unavailability and equipment authorizations
    Task<List<TechnicianAvailability>> ListAvailabilityAsync(
        Guid orgId, Guid? membershipId = null, DateTimeOffset? fromUtc = null,
        DateTimeOffset? toUtc = null, CancellationToken ct = default);
    Task<TechnicianAvailability?> GetAvailabilityAsync(Guid orgId, Guid availabilityId, CancellationToken ct = default);
    Task AddAvailabilityAsync(TechnicianAvailability row, CancellationToken ct = default);
    Task UpdateAvailabilityAsync(TechnicianAvailability row, CancellationToken ct = default);
    Task<List<LeaveRequest>> ListLeavesAsync(
        Guid orgId, IReadOnlyCollection<Guid>? membershipIds, DateOnly fromDate, DateOnly toDate,
        bool approvedOnly = true, CancellationToken ct = default);
    Task<List<ResourceUnavailability>> ListManualUnavailabilityAsync(
        Guid orgId, IReadOnlyCollection<Guid>? membershipIds, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        CancellationToken ct = default);
    Task<List<EquipmentAuthorization>> ListEquipmentAuthorizationsAsync(
        Guid orgId, IReadOnlyCollection<Guid>? membershipIds = null, CancellationToken ct = default);

    // Development plans and milestones
    Task<List<SkillDevelopmentPlan>> ListDevelopmentPlansAsync(
        Guid orgId, Guid? membershipId = null, CancellationToken ct = default);
    Task<SkillDevelopmentPlan?> GetDevelopmentPlanAsync(Guid orgId, Guid planId, CancellationToken ct = default);
    Task AddDevelopmentPlanAsync(SkillDevelopmentPlan row, CancellationToken ct = default);
    Task UpdateDevelopmentPlanAsync(SkillDevelopmentPlan row, CancellationToken ct = default);
    Task<List<DevelopmentMilestone>> ListMilestonesAsync(
        Guid orgId, Guid? planId = null, CancellationToken ct = default);
    Task<DevelopmentMilestone?> GetMilestoneAsync(Guid orgId, Guid milestoneId, CancellationToken ct = default);
    Task AddMilestoneAsync(DevelopmentMilestone row, CancellationToken ct = default);
    Task UpdateMilestoneAsync(DevelopmentMilestone row, CancellationToken ct = default);

    // Private document metadata
    Task<List<WorkforceDocument>> ListDocumentsAsync(
        Guid orgId, Guid? membershipId = null, CancellationToken ct = default);
    Task<WorkforceDocument?> GetDocumentAsync(Guid orgId, Guid documentId, CancellationToken ct = default);
    Task AddDocumentAsync(WorkforceDocument row, CancellationToken ct = default);

    // Production facts, assignment history and revalidation markers
    Task<List<WorkforceTaskFactRow>> ListTaskFactsAsync(
        Guid orgId, Guid? branchId = null, IReadOnlyCollection<Guid>? membershipIds = null,
        DateTimeOffset? fromUtc = null, DateTimeOffset? toUtc = null, CancellationToken ct = default);
    Task<List<WorkforceActualOperationRow>> ListActualOperationsAsync(
        Guid orgId, IReadOnlyCollection<Guid>? membershipIds, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        CancellationToken ct = default);
    Task AddAssignmentHistoryAsync(TechnicianAssignmentHistory row, CancellationToken ct = default);
    Task<List<TechnicianAssignmentHistory>> ListAssignmentHistoryAsync(
        Guid orgId, Guid? membershipId = null, Guid? taskId = null, int take = 200, CancellationToken ct = default);
    Task<List<WorkforceScheduleRevalidation>> ListRevalidationsAsync(
        Guid orgId, string? status = null, Guid? membershipId = null, Guid? runId = null,
        int take = 200, CancellationToken ct = default);
    Task<WorkforceScheduleRevalidation?> GetRevalidationAsync(Guid orgId, Guid revalidationId, CancellationToken ct = default);
    Task AddRevalidationAsync(WorkforceScheduleRevalidation row, CancellationToken ct = default);
    Task UpdateRevalidationAsync(WorkforceScheduleRevalidation row, CancellationToken ct = default);
    Task<List<Guid>> ListUserIdsForPermissionAsync(Guid orgId, string permission, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
