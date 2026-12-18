// Module 06: API/application contracts for Workforce & Skills Management.
// Stable identifiers stay GUIDs/codes; every user-visible label is localized by
// the frontend, while organization-authored names (skills, certifications,
// departments) are returned verbatim.

using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

// ---- Settings ----
public sealed record WorkforceSettingsView(
    bool SeparationOfDutiesEnabled, bool AllowSelfApprovalException,
    string ExpiryWarningDaysCsv, IReadOnlyList<int> ExpiryWarningDays,
    int UnderutilizedPercent, int HighWorkloadPercent, int OverloadedPercent,
    bool EnforceStrictVerificationOnAssignment, string UpdatedAtUtc, string RowVersion);

public sealed record WorkforceSettingsInput(
    bool? SeparationOfDutiesEnabled, bool? AllowSelfApprovalException,
    string? ExpiryWarningDaysCsv, int? UnderutilizedPercent, int? HighWorkloadPercent,
    int? OverloadedPercent, bool? EnforceStrictVerificationOnAssignment, string? ExpectedRowVersion);

// ---- Skill taxonomy / proficiency framework ----
public sealed record SkillCategoryView(
    Guid CategoryId, string Code, string Name, string? Description, int SortOrder,
    bool IsActive, int SkillCount);
public sealed record SkillCategoryInput(string Code, string Name, string? Description, int? SortOrder, bool? IsActive);

public sealed record SkillRelationInput(Guid RelatedSkillId, string RelationKind, int? MinLevelOrdinal);
public sealed record SkillRelationView(
    Guid RelationId, Guid RelatedSkillId, string RelatedSkillName, string RelationKind, int? MinLevelOrdinal);
public sealed record SkillApplicabilityInput(string ScopeKind, Guid? ScopeId, string? ScopeValue);
public sealed record SkillApplicabilityView(
    Guid ApplicabilityId, string ScopeKind, Guid? ScopeId, string? ScopeValue, string? DisplayName);

public sealed record SkillCatalogItemView(
    Guid SkillId, string Name, string? Code, Guid? CategoryId, string? CategoryName, string? Description,
    Guid? ParentSkillId, string? ParentSkillName, string? DefaultAssessmentMethod, int? DefaultValidityDays,
    Guid? RequiredCertificationTypeId, string? RequiredCertificationName, bool IsActive,
    int CurrentVersionNumber, string Source, IReadOnlyList<SkillRelationView> Relations,
    IReadOnlyList<SkillApplicabilityView> Applicabilities, string CreatedAtUtc, string UpdatedAtUtc,
    string? RowVersion);

public sealed record SkillCatalogCreateInput(
    string Name, string? Code, Guid? CategoryId, string? Description, Guid? ParentSkillId,
    string? DefaultAssessmentMethod, int? DefaultValidityDays, Guid? RequiredCertificationTypeId,
    IReadOnlyList<SkillRelationInput>? Relations, IReadOnlyList<SkillApplicabilityInput>? Applicabilities,
    string? ChangeNote);

public sealed record SkillCatalogUpdateInput(
    string Name, string? Code, Guid? CategoryId, string? Description, Guid? ParentSkillId,
    string? DefaultAssessmentMethod, int? DefaultValidityDays, Guid? RequiredCertificationTypeId,
    IReadOnlyList<SkillRelationInput>? Relations, IReadOnlyList<SkillApplicabilityInput>? Applicabilities,
    string? ChangeNote, string? ExpectedRowVersion);

public sealed record SkillStatusInput(bool IsActive, string? Note);
public sealed record SkillDefinitionVersionView(
    Guid VersionId, int VersionNumber, string? ChangeNote, string CreatedAtUtc);

public sealed record ProficiencyLevelView(
    Guid LevelId, Guid FrameworkId, string Code, string Name, string? Description, int Ordinal,
    string? AssessmentCriteria, bool IsActive, string RowVersion);
public sealed record ProficiencyLevelInput(
    string Code, string Name, string? Description, int Ordinal, string? AssessmentCriteria, bool? IsActive);
public sealed record ProficiencyFrameworkView(
    Guid FrameworkId, string Code, string Name, string? Description, bool IsDefault, bool IsActive,
    IReadOnlyList<ProficiencyLevelView> Levels, string RowVersion);
public sealed record ProficiencyFrameworkInput(
    string Code, string Name, string? Description, bool? IsDefault, bool? IsActive,
    IReadOnlyList<ProficiencyLevelInput>? Levels, string? ExpectedRowVersion);

public sealed record CertificationTypeView(
    Guid CertificationTypeId, string Code, string Name, string? IssuingOrganization, string? RequiredIssuingBody,
    string? Description, string? Category, int? DefaultValidityMonths, string? RenewalRequirements,
    bool IsMandatory, IReadOnlyList<string> ApplicableOperations, IReadOnlyList<Guid> ApplicableSkillIds,
    bool IsActive, string UpdatedAtUtc, string RowVersion);
public sealed record CertificationTypeInput(
    string Code, string Name, string? IssuingOrganization, string? RequiredIssuingBody, string? Description,
    string? Category, int? DefaultValidityMonths, string? RenewalRequirements, bool? IsMandatory,
    IReadOnlyList<string>? ApplicableOperations, IReadOnlyList<Guid>? ApplicableSkillIds, bool? IsActive,
    string? ExpectedRowVersion);

public sealed record QualificationRequirementSkillInput(Guid SkillId, int? MinLevelOrdinal, bool? RequireVerified);
public sealed record QualificationRequirementInput(
    string Name, string? OperationKey, string? OperationName, Guid? WorkcellId, Guid? EquipmentId,
    string? ProductCategory, string Mode, int? MinLevelOrdinal, bool? RequireVerified,
    bool? RequireCurrentCertification, Guid? RequiredCertificationTypeId, bool? RequireEquipmentAuthorization,
    bool? RequireWorkcenterAssignment, bool? IsActive, string? Notes,
    IReadOnlyList<QualificationRequirementSkillInput> Skills, string? ExpectedRowVersion);
public sealed record QualificationRequirementSkillView(
    Guid SkillId, string SkillName, int MinLevelOrdinal, bool RequireVerified);
public sealed record QualificationRequirementView(
    Guid RequirementId, string Name, string? OperationKey, string? OperationName, Guid? WorkcellId,
    string? WorkcellName, Guid? EquipmentId, string? EquipmentName, string? ProductCategory, string Mode,
    int? MinLevelOrdinal, bool RequireVerified, bool RequireCurrentCertification,
    Guid? RequiredCertificationTypeId, string? RequiredCertificationTypeName,
    bool RequireEquipmentAuthorization, bool RequireWorkcenterAssignment, bool IsActive, string? Notes,
    IReadOnlyList<QualificationRequirementSkillView> Skills, string CreatedAtUtc, string UpdatedAtUtc,
    string RowVersion);

// ---- Directory / profile / org ----
public sealed record TechnicianDirectoryPageView(
    IReadOnlyList<TechnicianDirectoryItemView> Items, int Total, int Page, int PageSize, string GeneratedAtUtc);
public sealed record TechnicianDirectoryItemView(
    Guid MembershipId, string DisplayName, string UserName, string? Email, Guid? BranchId,
    string? ProfessionalIdentifier, string? JobTitle, string OperationalStatus, string MembershipStatus,
    Guid? DepartmentId, string? DepartmentName, Guid? PrimaryWorkcellId, string? PrimaryWorkcellName,
    IReadOnlyList<WorkforceWorkcellRefView> Workcenters, int VerifiedSkillCount, int PendingVerificationCount,
    IReadOnlyList<string> VerifiedSkills, int CertificationWarningCount, int ExpiredCertificationCount,
    bool UnavailableNow, string? UnavailabilityLabel, string WorkloadIndicator, int ActiveTaskCount,
    int PlannedMinutesNext7Days, int AvailableMinutesNext7Days, string LastProfileUpdateUtc, string? RowVersion);

public sealed record WorkforceWorkcellRefView(Guid WorkcellId, string Name, string? Code, string? Category, Guid? BranchId, bool IsActive);
public sealed record WorkforceOrgUnitRefView(
    Guid OrgUnitId, string Name, string Kind, string? Description, bool IsLead, int MemberCount);
public sealed record WorkforceOrgUnitInput(
    string Name, string Kind, Guid? ParentId, Guid? ManagerMembershipId, string? Description, int? SortOrder, bool? IsActive);
public sealed record WorkforceOrgUnitMemberInput(Guid MembershipId, bool? IsLead);

public sealed record TechnicianWorkcenterAssignmentView(
    Guid AssignmentId, Guid WorkcellId, string WorkcellName, string? WorkcellCategory,
    bool IsPrimary, string EffectiveFromUtc, string? EffectiveToUtc, string? Notes, bool IsActive);
public sealed record TechnicianWorkcenterAssignInput(
    Guid WorkcellId, bool? IsPrimary, DateTimeOffset? EffectiveFromUtc, string? Notes);

public sealed record TechnicianStatusHistoryView(
    Guid HistoryId, string PreviousStatus, string NewStatus, string Reason,
    Guid ActorMembershipId, string? ActorName, string OccurredAtUtc);

public sealed record TechnicianProfileView(
    Guid MembershipId, Guid UserId, string DisplayName, string UserName, string? Email, Guid? BranchId,
    string MembershipStatus, string OperationalStatus, bool HasProfile,
    string? ProfessionalIdentifier, string? JobTitle, string? ProfessionalRole,
    Guid? PrimaryDepartmentId, string? PrimaryDepartmentName, Guid? PrimaryWorkcellId,
    string? PrimaryWorkcellName, string? Biography, string? ContactEmail, string? ContactPhone,
    string? JoinedAtUtc, IReadOnlyList<WorkforceOrgUnitRefView> OrgUnits,
    IReadOnlyList<TechnicianWorkcenterAssignmentView> Workcenters,
    int VerifiedSkillCount, int PendingCompetencyCount, int ValidCertificationCount,
    int WarningCertificationCount, int ExpiredCertificationCount, string CreatedAtUtc,
    string UpdatedAtUtc, string? RowVersion, string LastUpdatedUtc);

public sealed record TechnicianCreateProfileInput(
    Guid MembershipId, string? ProfessionalIdentifier, string? JobTitle, string? ProfessionalRole,
    Guid? PrimaryDepartmentId, Guid? PrimaryWorkcellId, string? Biography, string? ContactEmail,
    string? ContactPhone, DateTimeOffset? JoinedAtUtc);
public sealed record TechnicianProfileUpdateInput(
    string? ProfessionalIdentifier, string? JobTitle, string? ProfessionalRole,
    Guid? PrimaryDepartmentId, Guid? PrimaryWorkcellId, string? Biography, string? ContactEmail,
    string? ContactPhone, DateTimeOffset? JoinedAtUtc, string? ExpectedRowVersion);
public sealed record TechnicianStatusInput(string Status, string Reason, string? ExpectedRowVersion);

// ---- Competencies / assessments ----
public sealed record MemberCompetencyView(
    Guid MembershipId, string MemberName, Guid SkillId, string SkillName, string? SkillCode, string? CategoryName,
    string Status, string EffectiveStatus, string? Level, int? ClaimedLevelOrdinal, string? ClaimedLevelName,
    int? VerifiedLevelOrdinal, string? VerifiedLevelName, Guid? AssessorMembershipId, string? AssessorName,
    string? AssessedAtUtc, string? EffectiveFromUtc, string? ExpiresAtUtc, string? NextAssessmentDueAtUtc,
    Guid? EvidenceDocumentId, string? EvidenceNote, string? Restrictions, string? VerificationSource,
    string UpdatedAtUtc, string RowVersion);

public sealed record CompetencyHistoryView(
    Guid HistoryId, string PreviousStatus, string NewStatus, int? PreviousLevelOrdinal, int? NewLevelOrdinal,
    Guid ActorMembershipId, string? ActorName, string Reason, string? EvidenceReference, Guid? AssessmentId,
    string OccurredAtUtc);

public sealed record CompetencyEvidenceView(
    Guid EvidenceId, string Kind, string? Detail, Guid ActorMembershipId, string? ActorName, string CreatedAtUtc);

public sealed record CompetencyDetailView(
    MemberCompetencyView Competency, IReadOnlyList<CompetencyHistoryView> History,
    IReadOnlyList<CompetencyEvidenceView> Evidence, IReadOnlyList<CompetencyAssessmentView> Assessments);

public sealed record CompetencyDeclarationInput(int? ClaimedLevelOrdinal, string? EvidenceNote, Guid? EvidenceDocumentId);
public sealed record CompetencySubmitInput(string? EvidenceNote, Guid? EvidenceDocumentId);
public sealed record CompetencyEvidenceRequestInput(string Note);
public sealed record CompetencyApproveInput(
    int VerifiedLevelOrdinal, DateTimeOffset? EffectiveFromUtc, DateTimeOffset? ExpiresAtUtc,
    string? Restrictions, DateTimeOffset? NextAssessmentDueAtUtc, bool? ConditionallyQualified,
    string Note, string? ExpectedRowVersion);
public sealed record CompetencyRejectInput(string Reason);
public sealed record CompetencyReassessInput(string Note, DateTimeOffset? ScheduledForUtc, Guid? AssessorMembershipId);

public sealed record CompetencyAssessmentView(
    Guid AssessmentId, Guid MembershipId, string MemberName, Guid SkillId, string SkillName, string Method,
    string Result, Guid AssessorMembershipId, string? AssessorName, string? ScheduledForUtc,
    string? CompletedAtUtc, string PreviousStatus, int? PreviousLevelOrdinal, int? ClaimedLevelOrdinal,
    int? AssessedLevelOrdinal, string? CriteriaNotes, string? EvidenceNote, Guid? EvidenceDocumentId,
    string? ReviewerComments, string? NextAssessmentDueAtUtc, string CreatedAtUtc, string UpdatedAtUtc,
    string RowVersion);

public sealed record CompetencyAssessmentCreateInput(
    Guid MembershipId, Guid SkillId, string Method, Guid AssessorMembershipId,
    DateTimeOffset? ScheduledForUtc, string? CriteriaNotes, int? ClaimedLevelOrdinal,
    string? EvidenceNote, Guid? EvidenceDocumentId);
public sealed record CompetencyAssessmentUpdateInput(
    string? Method, Guid? AssessorMembershipId, DateTimeOffset? ScheduledForUtc, string? CriteriaNotes,
    string? ExpectedRowVersion);
public sealed record CompetencyAssessmentCompleteInput(
    string Result, int? AssessedLevelOrdinal, DateTimeOffset? EffectiveFromUtc, DateTimeOffset? ExpiresAtUtc,
    string? Restrictions, string? EvidenceNote, Guid? EvidenceDocumentId, string? ReviewerComments,
    DateTimeOffset? NextAssessmentDueAtUtc, string Note, string? ExpectedRowVersion);

// ---- Certifications ----
public sealed record TechnicianCertificationView(
    Guid CertificationId, Guid MembershipId, string MemberName, Guid CertificationTypeId,
    string CertificationTypeCode, string CertificationTypeName, string? CertificateNumber,
    string? IssuingOrganization, DateOnly? IssueDate, DateOnly? ExpiryDate, string Status,
    string EffectiveStatus, int? DaysToExpiry, string? VerificationMethod, Guid? ReviewerMembershipId,
    string? ReviewerName, Guid? SupportingDocumentId, string? SupportingDocumentName, string? Restrictions,
    string? RenewalStatus, string? Notes, string? SubmittedAtUtc, string? VerifiedAtUtc,
    Guid? RenewalOfCertificationId, Guid? SupersededByCertificationId, string CreatedAtUtc,
    string UpdatedAtUtc, string RowVersion);

public sealed record CertificationStateHistoryView(
    Guid HistoryId, string PreviousStatus, string NewStatus, Guid ActorMembershipId, string? ActorName,
    string? Note, string OccurredAtUtc);

public sealed record TechnicianCertificationDetailView(
    TechnicianCertificationView Certification, IReadOnlyList<CertificationStateHistoryView> History);

public sealed record TechnicianCertificationCreateInput(
    Guid MembershipId, Guid CertificationTypeId, string? CertificateNumber, string? IssuingOrganization,
    DateOnly? IssueDate, DateOnly? ExpiryDate, Guid? SupportingDocumentId, string? Notes);
public sealed record TechnicianCertificationSubmitInput(string? Note);
public sealed record TechnicianCertificationVerifyInput(
    string? VerificationMethod, string? CertificateNumber, string? IssuingOrganization,
    DateOnly? IssueDate, DateOnly? ExpiryDate, string? Restrictions, string Note, string? ExpectedRowVersion);
public sealed record TechnicianCertificationRejectInput(string Reason, string? ExpectedRowVersion);
public sealed record TechnicianCertificationRenewInput(
    string? CertificateNumber, string? IssuingOrganization, DateOnly? IssueDate, DateOnly? ExpiryDate,
    Guid? SupportingDocumentId, string? Notes, string? ExpectedRowVersion);
public sealed record TechnicianCertificationStatusInput(string Status, string Reason, string? ExpectedRowVersion);

// ---- Availability / shifts ----
public sealed record AvailabilityRequestInput(
    Guid? MembershipId, string Kind, DateTimeOffset StartUtc, DateTimeOffset EndUtc,
    string? TimeZoneId, string? Visibility, string? Reason, bool? Submit);
public sealed record AvailabilityUpdateInput(
    string Kind, DateTimeOffset StartUtc, DateTimeOffset EndUtc, string? Visibility, string? Reason,
    string? ExpectedRowVersion);
public sealed record AvailabilityDecisionInput(string? Note, string? ExpectedRowVersion);

public sealed record AvailabilityRecordView(
    Guid AvailabilityId, Guid MembershipId, string MemberName, string Kind, string StartUtc, string EndUtc,
    string TimeZoneId, string Status, Guid RequestedByMembershipId, string? RequestedByName,
    Guid? ReviewedByMembershipId, string? ReviewedByName, string? ReviewNote, string Visibility,
    string? Reason, bool CanReview, string CreatedAtUtc, string UpdatedAtUtc, string RowVersion);

public sealed record LeaveRequestRefView(
    Guid RequestId, Guid MembershipId, string MemberName, string Kind, DateOnly FromDate, DateOnly ToDate,
    string Status, string? Note);

public sealed record WorkforceShiftView(int DayOfWeek, int StartMinute, int EndMinute, int? BreakStartMinute, int? BreakEndMinute);
public sealed record WorkforceCalendarExceptionView(
    DateOnly Date, string Kind, int? StartMinute, int? EndMinute, int? BreakStartMinute, int? BreakEndMinute);
public sealed record WorkforceShiftAssignmentView(
    Guid MembershipId, string MemberName, Guid? CalendarId, string Name, string TimeZoneId,
    bool IsMembershipScoped, IReadOnlyList<WorkforceShiftView> Shifts,
    IReadOnlyList<WorkforceCalendarExceptionView> Exceptions);
public sealed record WorkforceShiftAssignmentInput(
    string Name, string TimeZoneId, IReadOnlyList<WorkforceShiftView> Shifts,
    IReadOnlyList<WorkforceCalendarExceptionView>? Exceptions);
public sealed record WorkforceShiftSaveInput(Guid MembershipId, WorkforceShiftAssignmentInput Calendar);

public sealed record AvailabilityBlockView(
    Guid MembershipId, string MemberName, string Source, string Kind, string Status,
    string StartUtc, string EndUtc, string? SafeLabel, bool Private);
public sealed record TechnicianAvailabilityBoardRow(
    Guid MembershipId, string DisplayName, string OperationalStatus, string? DepartmentName,
    string? PrimaryWorkcellName, string EffectiveCalendarName, string TimeZoneId,
    IReadOnlyList<WorkforceShiftView> Shifts, int GrossMinutes, int BreakMinutes,
    int UnavailableMinutes, int AvailableMinutes, IReadOnlyList<AvailabilityBlockView> Blocks);
public sealed record WorkforceAvailabilityBoardView(
    DateTimeOffset GeneratedAtUtc, DateTimeOffset FromUtc, DateTimeOffset ToUtc,
    IReadOnlyList<TechnicianAvailabilityBoardRow> Technicians,
    IReadOnlyList<AvailabilityRecordView> Records,
    IReadOnlyList<LeaveRequestRefView> ApprovedLeaves, IReadOnlyList<string> Notes);

// ---- Capacity / workload / assignments ----
public sealed record CapacityTotalsView(
    int TechnicianCount, int ActiveTechnicians, int AvailableNowCount, int UnavailableNowCount,
    int GrossScheduledMinutes, int BreakMinutes, int UnavailableMinutes, int AvailableMinutes,
    int PlannedMinutes, int ActualRecordedMinutes, int RemainingMinutes, int OverloadedMinutes,
    double? PlannedUtilizationPercent);
public sealed record WorkforceTechnicianCapacityView(
    Guid MembershipId, string DisplayName, string? DepartmentName, string? PrimaryWorkcellName,
    string OperationalStatus, bool AvailableNow, int GrossScheduledMinutes, int BreakMinutes,
    int UnavailableMinutes, int AvailableMinutes, int PlannedMinutes, int ActualRecordedMinutes,
    int RemainingMinutes, int OverloadedMinutes, double? PlannedUtilizationPercent,
    string WorkloadIndicator, string WorkloadReason, int VerifiedSkillCount, int ActiveTaskCount,
    IReadOnlyList<string> Warnings);
public sealed record WorkforceCapacityView(
    DateTimeOffset GeneratedAtUtc, DateTimeOffset FromUtc, DateTimeOffset ToUtc, CapacityTotalsView Totals,
    IReadOnlyList<WorkforceTechnicianCapacityView> Technicians,
    IReadOnlyList<string> Thresholds, IReadOnlyList<string> Warnings);

public sealed record QualificationBreakdownView(
    string Kind, Guid? Id, string? Name, int PlannedMinutes, int ActualMinutes, int TaskCount);
public sealed record WorkloadAssignmentTaskView(
    Guid TaskId, Guid CaseId, string CaseNumber, string Title, string Status, string Priority,
    DateOnly? DueDate, bool IsOverdue, int? PlannedMinutes, string? OperationKey, string? OperationName,
    Guid? WorkcellId, string? WorkcellName);
public sealed record WorkforceWorkloadView(
    Guid MembershipId, string DisplayName, string OperationalStatus, Guid? DepartmentId, string? DepartmentName,
    Guid? PrimaryWorkcellId, string? PrimaryWorkcellName, DateTimeOffset GeneratedAtUtc,
    DateTimeOffset FromUtc, DateTimeOffset ToUtc, int GrossScheduledMinutes, int BreakMinutes,
    int UnavailableMinutes, int AvailableMinutes, int PlannedMinutes, int ActualRecordedMinutes,
    int RemainingMinutes, int OverloadedMinutes, double? PlannedUtilizationPercent,
    string WorkloadIndicator, string WorkloadReason, int ActiveTaskCount, int OpenTaskCount,
    int InProgressTaskCount, int BlockedTaskCount, int OverdueTaskCount, int CompletedTaskCount,
    int CancelledTaskCount, IReadOnlyList<WorkloadAssignmentTaskView> AssignedTasks,
    IReadOnlyList<QualificationBreakdownView> ByWorkcenter, IReadOnlyList<QualificationBreakdownView> BySkill,
    IReadOnlyList<WorkloadAssignmentTaskView> UpcomingDeadlines, IReadOnlyList<string> Thresholds,
    IReadOnlyList<string> AvailabilityWarnings, IReadOnlyList<string> Notes);

public sealed record WorkforceAssignmentHistoryView(
    Guid HistoryId, Guid TaskId, Guid CaseId, string? CaseNumber, string? TaskTitle, string? OperationKey,
    string? OperationName, Guid? TechnicianMembershipId, string? TechnicianName,
    Guid? PreviousTechnicianMembershipId, string? PreviousTechnicianName, string Action, string Source,
    int? PlannedMinutes, string? StartUtc, string? EndUtc, string? Reason, Guid ActorMembershipId,
    string? ActorName, string OccurredAtUtc);

public sealed record WorkforceAssignmentListView(
    DateTimeOffset GeneratedAtUtc, IReadOnlyList<WorkloadAssignmentTaskView> CurrentAssignments,
    IReadOnlyList<WorkforceAssignmentHistoryView> History, int TotalCurrent, int TotalHistory);

public sealed record CapacityByWorkCenterView(
    Guid WorkcellId, string Name, string? Category, Guid? BranchId, int QualifiedTechnicianCount,
    int AssignedTechnicianCount, int AvailableTechnicians, int AvailableMinutes, int PlannedMinutes,
    int RemainingMinutes, double? PlannedUtilizationPercent, string CoverageRisk, IReadOnlyList<string> Reasons);

public sealed record CapacityBySkillView(
    Guid SkillId, string SkillName, string? CategoryName, int QualifiedTechnicianCount,
    int AvailableTechnicians, int VerifiedValidCount, int ExpiringCount, int AvailableMinutes,
    int PlannedMinutes, int RemainingMinutes, string CoverageRisk, IReadOnlyList<string> Reasons);

public sealed record CapacityByWorkCenterEnvelopeView(
    DateTimeOffset GeneratedAtUtc, DateTimeOffset FromUtc, DateTimeOffset ToUtc,
    IReadOnlyList<CapacityByWorkCenterView> Workcells);
public sealed record CapacityBySkillEnvelopeView(
    DateTimeOffset GeneratedAtUtc, DateTimeOffset FromUtc, DateTimeOffset ToUtc,
    IReadOnlyList<CapacityBySkillView> Skills);

// ---- Matrix / coverage / gaps ----
public sealed record SkillMatrixColumnView(Guid SkillId, string Name, string? Code, string? CategoryName, bool IsActive);
public sealed record SkillMatrixCellView(
    Guid SkillId, string State, string? Status, int? VerifiedLevelOrdinal, string? VerifiedLevelName,
    int? ClaimedLevelOrdinal, string? ExpiresAtUtc, string? NextAssessmentDueAtUtc, Guid? EvidenceDocumentId,
    Guid? AssessorMembershipId, string? AssessorName, string? UpdatedAtUtc, string? Restrictions, string? RowVersion);
public sealed record SkillMatrixRowView(
    Guid MembershipId, string DisplayName, string? JobTitle, string? DepartmentName,
    string? PrimaryWorkcellName, string OperationalStatus, IReadOnlyList<SkillMatrixCellView> Cells);
public sealed record SkillMatrixView(
    IReadOnlyList<SkillMatrixColumnView> Columns, IReadOnlyList<SkillMatrixRowView> Rows,
    int TotalRows, int Page, int PageSize, DateTimeOffset GeneratedAtUtc, IReadOnlyList<string> Notes);

public sealed record CoverageReasonView(string Code, string Message);
public sealed record SkillGapView(
    string Code, string RiskCategory, string Severity, Guid? SkillId, string? SkillName,
    string? OperationKey, string? OperationName, Guid? WorkcellId, string? WorkcellName,
    string? RequirementName, int RequiredMinLevelOrdinal, int QualifiedTechnicianCount,
    int AvailableTechnicianCount, IReadOnlyList<string> QualifiedTechnicianNames,
    IReadOnlyList<string> AvailableTechnicianNames, string RequiredCoveragePeriod,
    int DemandTaskCount, IReadOnlyList<Guid> AffectedTaskIds, string Reason,
    IReadOnlyList<string> SuggestedActions, string DetectedAtUtc);

public sealed record OperationCoverageView(
    string OperationKey, string OperationName, int RequirementCount, int QualifiedTechnicianCount,
    int AvailableTechnicianCount, IReadOnlyList<string> QualifiedTechnicianNames,
    IReadOnlyList<string> RequiredSkillNames, string CoverageRisk, IReadOnlyList<string> Reasons);
public sealed record SkillCoverageView(
    Guid SkillId, string SkillName, string? CategoryName, int HoldersCount, int VerifiedValidCount,
    int AvailableTechnicianCount, int ExpiringCount, string CoverageRisk, IReadOnlyList<string> Reasons);
public sealed record WorkcenterCoverageView(
    Guid WorkcellId, string Name, string? Category, int AssignedTechnicianCount,
    int QualifiedTechnicianCount, int AvailableTechnicianCount, string CoverageRisk,
    IReadOnlyList<string> Reasons, IReadOnlyList<Guid> AffectedRequirementIds);
public sealed record WorkforceCoverageView(
    DateTimeOffset GeneratedAtUtc, DateTimeOffset FromUtc, DateTimeOffset ToUtc,
    string OverallRisk, IReadOnlyList<OperationCoverageView> Operations,
    IReadOnlyList<SkillCoverageView> Skills, IReadOnlyList<WorkcenterCoverageView> Workcenters,
    IReadOnlyList<SkillGapView> Gaps, IReadOnlyList<string> Rules);

// ---- Overview ----
public sealed record WorkforceAlertView(
    string Code, string Severity, string Category, string Title, string Detail,
    string? ResourceType, Guid? ResourceId, string? SuggestedAction);
public sealed record WorkforceOverviewActivityView(
    string OccurredAtUtc, string Kind, string Summary, Guid? MembershipId);
public sealed record WorkforceOverviewView(
    DateTimeOffset GeneratedAtUtc, DateTimeOffset FromUtc, DateTimeOffset ToUtc,
    int TotalMembers, int ActiveTechnicians, int OperationalActive, int OperationalSuspended,
    int OperationalInactive, int OperationalInvited, int AvailableNow, int UnavailableNow,
    int PendingDeclarations, int PendingAssessments, int UnderReviewCompetencies, int VerifiedCompetencies,
    int ExpiringCertifications, int ExpiredCertifications, int PendingCertificationSubmissions,
    int OpenRevalidations, int PendingAvailabilityRequests, int ActiveDevelopmentPlans,
    int OverdueDevelopmentMilestones, int PendingAvailabilityCount,
    CapacityTotalsView Capacity, string OverallCoverageRisk,
    IReadOnlyList<OperationCoverageView> OperationCoverage,
    IReadOnlyList<WorkcenterCoverageView> WorkcenterCoverage,
    IReadOnlyList<SkillGapView> CoverageGaps,
    IReadOnlyList<WorkforceAlertView> Alerts,
    IReadOnlyList<WorkforceOverviewActivityView> RecentActivity,
    IReadOnlyList<string> SourceWarnings, IReadOnlyList<string> Definitions);

// ---- Development plans ----
public sealed record DevelopmentMilestoneView(
    Guid MilestoneId, Guid PlanId, string Title, DateOnly? DueDate, string Status,
    bool IsOverdue, string? EvidenceNote, Guid? EvidenceDocumentId, string? CompletedAtUtc,
    string CreatedAtUtc, string UpdatedAtUtc, string RowVersion);
public sealed record DevelopmentPlanView(
    Guid PlanId, Guid MembershipId, string MemberName, Guid TargetSkillId, string TargetSkillName,
    string? CurrentSkillStatus, int? CurrentLevelOrdinal, string? CurrentLevelName,
    int TargetLevelOrdinal, string? TargetLevelName, string Objective, Guid? MentorMembershipId,
    string? MentorName, Guid? SupervisorMembershipId, string? SupervisorName, DateOnly? TargetCompletionDate,
    string Status, bool AssessmentRequired, string? ReviewNotes, string CreatedAtUtc, string UpdatedAtUtc,
    string? CompletedAtUtc, IReadOnlyList<DevelopmentMilestoneView> Milestones, string RowVersion,
    string QualificationNote);
public sealed record DevelopmentPlanCreateInput(
    Guid MembershipId, Guid TargetSkillId, int? CurrentLevelOrdinal, int TargetLevelOrdinal,
    string Objective, Guid? MentorMembershipId, Guid? SupervisorMembershipId,
    DateOnly? TargetCompletionDate, bool? AssessmentRequired, IReadOnlyList<DevelopmentMilestoneInput>? Milestones);
public sealed record DevelopmentPlanUpdateInput(
    string Objective, int TargetLevelOrdinal, Guid? MentorMembershipId, Guid? SupervisorMembershipId,
    DateOnly? TargetCompletionDate, string Status, bool? AssessmentRequired, string? ReviewNotes,
    string? Note, string? ExpectedRowVersion);
public sealed record DevelopmentMilestoneInput(string Title, DateOnly? DueDate);
public sealed record DevelopmentMilestoneUpdateInput(
    string Title, DateOnly? DueDate, string Status, string? EvidenceNote, Guid? EvidenceDocumentId,
    string? ExpectedRowVersion);

// ---- Documents ----
public sealed record WorkforceDocumentView(
    Guid DocumentId, Guid MembershipId, string MemberName, string Kind, string FileName, string ContentType,
    long SizeBytes, string Sha256, Guid? LinkedEntityId, Guid UploadedByMembershipId, string? UploadedByName,
    string CreatedAtUtc);
public sealed record WorkforceDocumentFile(
    Guid DocumentId, string FileName, string ContentType, long SizeBytes, Stream Content) : IDisposable
{
    public void Dispose() => Content.Dispose();
}

// ---- Eligibility ----
public sealed record EligibilityCheckInput(
    Guid MembershipId, Guid? TaskId, string? OperationKey, string? OperationName,
    Guid? WorkcellId, Guid? EquipmentId, string? RequiredOperation,
    DateTimeOffset? FromUtc, DateTimeOffset? ToUtc);
public sealed record EligibilityReasonView(
    string Code, string Kind, string Message, Guid? SkillId, Guid? CertificationTypeId,
    Guid? RequirementId, Guid? ResourceId);
public sealed record EligibilityEvaluationView(
    Guid MembershipId, string MemberName, string Decision, string Summary,
    IReadOnlyList<EligibilityReasonView> Reasons, IReadOnlyList<string> Satisfied,
    IReadOnlyList<string> Missing, IReadOnlyList<string> Expired, IReadOnlyList<string> Restricted,
    IReadOnlyList<Guid> AppliedRequirementIds, string ProfileVersionHash, string EvaluatedAtUtc);

// ---- Revalidation ----
public sealed record WorkforceRevalidationView(
    Guid RevalidationId, Guid? RunId, Guid? TaskId, Guid MembershipId, string MemberName,
    string TriggerEvent, string Reason, string Status, string DetectedAtUtc,
    string? ResolvedAtUtc, Guid? ResolvedByMembershipId, string? ResolvedByName, string? ResolutionNote,
    string RowVersion);
public sealed record WorkforceRevalidationResolveInput(string Status, string? Note, string? ExpectedRowVersion);

// ---- Job / maintenance ----
public sealed record WorkforceExpiryScanResult(
    int CertificationsExpired, int CertificationWarningsSent, int MilestonesReminderSent,
    int PlansOverdueNotified, int RevalidationsCreated, int NotificationsSkipped, string ScannedAtUtc,
    int CompetenciesExpired = 0);

public static class WorkforceJobTypes
{
    public const string MaintenanceScan = "workforce.maintenance-scan";
}
