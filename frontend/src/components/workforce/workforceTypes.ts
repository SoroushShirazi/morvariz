// Module 06: frontend contract types for Workforce & Skills Management.
// Mirrors the organization-scoped ASP.NET Core camelCase DTOs.

export interface ApiState<T> {
  data: T | null;
  error: unknown;
  loading: boolean;
  refresh: () => void;
}

export interface WorkforceSettingsView {
  separationOfDutiesEnabled: boolean;
  allowSelfApprovalException: boolean;
  expiryWarningDaysCsv: string;
  expiryWarningDays: number[];
  underutilizedPercent: number;
  highWorkloadPercent: number;
  overloadedPercent: number;
  enforceStrictVerificationOnAssignment: boolean;
  updatedAtUtc: string;
  rowVersion: string;
}

export interface SkillCategoryView {
  categoryId: string; code: string; name: string; description?: string | null;
  sortOrder: number; isActive: boolean; skillCount: number;
}
export interface SkillRelationView {
  relationId: string; relatedSkillId: string; relatedSkillName: string;
  relationKind: string; minLevelOrdinal?: number | null;
}
export interface SkillApplicabilityView {
  applicabilityId: string; scopeKind: string; scopeId?: string | null;
  scopeValue?: string | null; displayName?: string | null;
}
export interface SkillCatalogItemView {
  skillId: string; name: string; code?: string | null; categoryId?: string | null;
  categoryName?: string | null; description?: string | null; parentSkillId?: string | null;
  parentSkillName?: string | null; defaultAssessmentMethod?: string | null;
  defaultValidityDays?: number | null; requiredCertificationTypeId?: string | null;
  requiredCertificationName?: string | null; isActive: boolean; currentVersionNumber: number;
  source: string; relations: SkillRelationView[]; applicabilities: SkillApplicabilityView[];
  createdAtUtc: string; updatedAtUtc: string; rowVersion?: string | null;
}
export interface ProficiencyLevelView {
  levelId: string; frameworkId: string; code: string; name: string;
  description?: string | null; ordinal: number; assessmentCriteria?: string | null;
  isActive: boolean; rowVersion: string;
}
export interface ProficiencyFrameworkView {
  frameworkId: string; code: string; name: string; description?: string | null;
  isDefault: boolean; isActive: boolean; levels: ProficiencyLevelView[]; rowVersion: string;
}
export interface CertificationTypeView {
  certificationTypeId: string; code: string; name: string; issuingOrganization?: string | null;
  requiredIssuingBody?: string | null; description?: string | null; category?: string | null;
  defaultValidityMonths?: number | null; renewalRequirements?: string | null; isMandatory: boolean;
  applicableOperations: string[]; applicableSkillIds: string[]; isActive: boolean;
  updatedAtUtc: string; rowVersion: string;
}
export interface QualificationRequirementSkillView {
  skillId: string; skillName: string; minLevelOrdinal: number; requireVerified: boolean;
}
export interface QualificationRequirementView {
  requirementId: string; name: string; operationKey?: string | null;
  operationName?: string | null; workcellId?: string | null; workcellName?: string | null;
  equipmentId?: string | null; equipmentName?: string | null; productCategory?: string | null;
  mode: string; minLevelOrdinal?: number | null; requireVerified: boolean;
  requireCurrentCertification: boolean; requiredCertificationTypeId?: string | null;
  requiredCertificationTypeName?: string | null; requireEquipmentAuthorization: boolean;
  requireWorkcenterAssignment: boolean; isActive: boolean; notes?: string | null;
  skills: QualificationRequirementSkillView[]; createdAtUtc: string; updatedAtUtc: string; rowVersion: string;
}

export interface WorkforceWorkcellRefView {
  workcellId: string; name: string; code?: string | null; category?: string | null;
  branchId?: string | null; isActive: boolean;
}
export interface WorkforceOrgUnitRefView {
  orgUnitId: string; name: string; kind: string; description?: string | null;
  isLead: boolean; memberCount: number;
}
export interface TechnicianWorkcenterAssignmentView {
  assignmentId: string; workcellId: string; workcellName: string; workcellCategory?: string | null;
  isPrimary: boolean; effectiveFromUtc: string; effectiveToUtc?: string | null;
  notes?: string | null; isActive: boolean;
}
export interface TechnicianDirectoryItemView {
  membershipId: string; displayName: string; userName: string; email?: string | null;
  branchId?: string | null; professionalIdentifier?: string | null; jobTitle?: string | null;
  operationalStatus: string; membershipStatus: string; departmentId?: string | null;
  departmentName?: string | null; primaryWorkcellId?: string | null; primaryWorkcellName?: string | null;
  workcenters: WorkforceWorkcellRefView[]; verifiedSkillCount: number; pendingVerificationCount: number;
  verifiedSkills: string[]; certificationWarningCount: number; expiredCertificationCount: number;
  unavailableNow: boolean; unavailabilityLabel?: string | null; workloadIndicator: string;
  activeTaskCount: number; plannedMinutesNext7Days: number; availableMinutesNext7Days: number;
  lastProfileUpdateUtc: string; rowVersion?: string | null;
}
export interface TechnicianDirectoryPageView {
  items: TechnicianDirectoryItemView[]; total: number; page: number; pageSize: number;
  generatedAtUtc: string;
}
export interface TechnicianProfileView {
  membershipId: string; userId: string; displayName: string; userName: string;
  email?: string | null; branchId?: string | null; membershipStatus: string;
  operationalStatus: string; hasProfile: boolean; professionalIdentifier?: string | null;
  jobTitle?: string | null; professionalRole?: string | null; primaryDepartmentId?: string | null;
  primaryDepartmentName?: string | null; primaryWorkcellId?: string | null;
  primaryWorkcellName?: string | null; biography?: string | null; contactEmail?: string | null;
  contactPhone?: string | null; joinedAtUtc?: string | null;
  orgUnits: WorkforceOrgUnitRefView[]; workcenters: TechnicianWorkcenterAssignmentView[];
  verifiedSkillCount: number; pendingCompetencyCount: number; validCertificationCount: number;
  warningCertificationCount: number; expiredCertificationCount: number; createdAtUtc: string;
  updatedAtUtc: string; rowVersion?: string | null; lastUpdatedUtc: string;
}
export interface TechnicianStatusHistoryView {
  historyId: string; previousStatus: string; newStatus: string; reason: string;
  actorMembershipId: string; actorName?: string | null; occurredAtUtc: string;
}

export interface MemberCompetencyView {
  membershipId: string; memberName: string; skillId: string; skillName: string;
  skillCode?: string | null; categoryName?: string | null; status: string; effectiveStatus: string;
  level?: string | null; claimedLevelOrdinal?: number | null; claimedLevelName?: string | null;
  verifiedLevelOrdinal?: number | null; verifiedLevelName?: string | null;
  assessorMembershipId?: string | null; assessorName?: string | null;
  assessedAtUtc?: string | null; effectiveFromUtc?: string | null; expiresAtUtc?: string | null;
  nextAssessmentDueAtUtc?: string | null; evidenceDocumentId?: string | null;
  evidenceNote?: string | null; restrictions?: string | null; verificationSource?: string | null;
  updatedAtUtc: string; rowVersion: string;
}
export interface CompetencyHistoryView {
  historyId: string; previousStatus: string; newStatus: string;
  previousLevelOrdinal?: number | null; newLevelOrdinal?: number | null;
  actorMembershipId: string; actorName?: string | null; reason: string;
  evidenceReference?: string | null; assessmentId?: string | null; occurredAtUtc: string;
}
export interface CompetencyEvidenceView {
  evidenceId: string; kind: string; detail?: string | null; actorMembershipId: string;
  actorName?: string | null; createdAtUtc: string;
}
export interface CompetencyAssessmentView {
  assessmentId: string; membershipId: string; memberName: string; skillId: string;
  skillName: string; method: string; result: string; assessorMembershipId: string;
  assessorName?: string | null; scheduledForUtc?: string | null; completedAtUtc?: string | null;
  previousStatus: string; previousLevelOrdinal?: number | null; claimedLevelOrdinal?: number | null;
  assessedLevelOrdinal?: number | null; criteriaNotes?: string | null; evidenceNote?: string | null;
  evidenceDocumentId?: string | null; reviewerComments?: string | null;
  nextAssessmentDueAtUtc?: string | null; createdAtUtc: string; updatedAtUtc: string; rowVersion: string;
}
export interface CompetencyDetailView {
  competency: MemberCompetencyView; history: CompetencyHistoryView[];
  evidence: CompetencyEvidenceView[]; assessments: CompetencyAssessmentView[];
}

export interface TechnicianCertificationView {
  certificationId: string; membershipId: string; memberName: string;
  certificationTypeId: string; certificationTypeCode: string; certificationTypeName: string;
  certificateNumber?: string | null; issuingOrganization?: string | null;
  issueDate?: string | null; expiryDate?: string | null; status: string; effectiveStatus: string;
  daysToExpiry?: number | null; verificationMethod?: string | null;
  reviewerMembershipId?: string | null; reviewerName?: string | null;
  supportingDocumentId?: string | null; supportingDocumentName?: string | null;
  restrictions?: string | null; renewalStatus?: string | null; notes?: string | null;
  submittedAtUtc?: string | null; verifiedAtUtc?: string | null;
  renewalOfCertificationId?: string | null; supersededByCertificationId?: string | null;
  createdAtUtc: string; updatedAtUtc: string; rowVersion: string;
}
export interface CertificationStateHistoryView {
  historyId: string; previousStatus: string; newStatus: string; actorMembershipId: string;
  actorName?: string | null; note?: string | null; occurredAtUtc: string;
}
export interface TechnicianCertificationDetailView {
  certification: TechnicianCertificationView; history: CertificationStateHistoryView[];
}

export interface AvailabilityRecordView {
  availabilityId: string; membershipId: string; memberName: string; kind: string;
  startUtc: string; endUtc: string; timeZoneId: string; status: string;
  requestedByMembershipId: string; requestedByName?: string | null;
  reviewedByMembershipId?: string | null; reviewedByName?: string | null;
  reviewNote?: string | null; visibility: string; reason?: string | null;
  canReview: boolean; createdAtUtc: string; updatedAtUtc: string; rowVersion: string;
}
export interface LeaveRequestRefView {
  requestId: string; membershipId: string; memberName: string; kind: string;
  fromDate: string; toDate: string; status: string; note?: string | null;
}
export interface WorkforceShiftView {
  dayOfWeek: number; startMinute: number; endMinute: number;
  breakStartMinute?: number | null; breakEndMinute?: number | null;
}
export interface WorkforceCalendarExceptionView {
  date: string; kind: string; startMinute?: number | null; endMinute?: number | null;
  breakStartMinute?: number | null; breakEndMinute?: number | null;
}
export interface WorkforceShiftAssignmentView {
  membershipId: string; memberName: string; calendarId?: string | null; name: string;
  timeZoneId: string; isMembershipScoped: boolean; shifts: WorkforceShiftView[];
  exceptions: WorkforceCalendarExceptionView[];
}
export interface AvailabilityBlockView {
  membershipId: string; memberName: string; source: string; kind: string; status: string;
  startUtc: string; endUtc: string; safeLabel?: string | null; private: boolean;
}
export interface TechnicianAvailabilityBoardRow {
  membershipId: string; displayName: string; operationalStatus: string;
  departmentName?: string | null; primaryWorkcellName?: string | null;
  effectiveCalendarName: string; timeZoneId: string; shifts: WorkforceShiftView[];
  grossMinutes: number; breakMinutes: number; unavailableMinutes: number;
  availableMinutes: number; blocks: AvailabilityBlockView[];
}
export interface WorkforceAvailabilityBoardView {
  generatedAtUtc: string; fromUtc: string; toUtc: string;
  technicians: TechnicianAvailabilityBoardRow[]; records: AvailabilityRecordView[];
  approvedLeaves: LeaveRequestRefView[]; notes: string[];
}

export interface CapacityTotalsView {
  technicianCount: number; activeTechnicians: number; availableNowCount: number;
  unavailableNowCount: number; grossScheduledMinutes: number; breakMinutes: number;
  unavailableMinutes: number; availableMinutes: number; plannedMinutes: number;
  actualRecordedMinutes: number; remainingMinutes: number; overloadedMinutes: number;
  plannedUtilizationPercent?: number | null;
}
export interface WorkforceTechnicianCapacityView {
  membershipId: string; displayName: string; departmentName?: string | null;
  primaryWorkcellName?: string | null; operationalStatus: string; availableNow: boolean;
  grossScheduledMinutes: number; breakMinutes: number; unavailableMinutes: number;
  availableMinutes: number; plannedMinutes: number; actualRecordedMinutes: number;
  remainingMinutes: number; overloadedMinutes: number; plannedUtilizationPercent?: number | null;
  workloadIndicator: string; workloadReason: string; verifiedSkillCount: number;
  activeTaskCount: number; warnings: string[];
}
export interface WorkforceCapacityView {
  generatedAtUtc: string; fromUtc: string; toUtc: string; totals: CapacityTotalsView;
  technicians: WorkforceTechnicianCapacityView[]; thresholds: string[]; warnings: string[];
}
export interface QualificationBreakdownView {
  kind: string; id?: string | null; name?: string | null; plannedMinutes: number;
  actualMinutes: number; taskCount: number;
}
export interface WorkloadAssignmentTaskView {
  taskId: string; caseId: string; caseNumber: string; title: string; status: string;
  priority: string; dueDate?: string | null; isOverdue: boolean;
  plannedMinutes?: number | null; operationKey?: string | null;
  operationName?: string | null; workcellId?: string | null; workcellName?: string | null;
}
export interface WorkforceWorkloadView {
  membershipId: string; displayName: string; operationalStatus: string;
  departmentId?: string | null; departmentName?: string | null;
  primaryWorkcellId?: string | null; primaryWorkcellName?: string | null;
  generatedAtUtc: string; fromUtc: string; toUtc: string;
  grossScheduledMinutes: number; breakMinutes: number; unavailableMinutes: number;
  availableMinutes: number; plannedMinutes: number; actualRecordedMinutes: number;
  remainingMinutes: number; overloadedMinutes: number; plannedUtilizationPercent?: number | null;
  workloadIndicator: string; workloadReason: string; activeTaskCount: number;
  openTaskCount: number; inProgressTaskCount: number; blockedTaskCount: number;
  overdueTaskCount: number; completedTaskCount: number; cancelledTaskCount: number;
  assignedTasks: WorkloadAssignmentTaskView[];
  byWorkcenter: QualificationBreakdownView[]; bySkill: QualificationBreakdownView[];
  upcomingDeadlines: WorkloadAssignmentTaskView[]; thresholds: string[];
  availabilityWarnings: string[]; notes: string[];
}
export interface CapacityByWorkCenterView {
  workcellId: string; name: string; category?: string | null; branchId?: string | null;
  qualifiedTechnicianCount: number; assignedTechnicianCount: number;
  availableTechnicians: number; availableMinutes: number; plannedMinutes: number;
  remainingMinutes: number; plannedUtilizationPercent?: number | null;
  coverageRisk: string; reasons: string[];
}
export interface CapacityBySkillView {
  skillId: string; skillName: string; categoryName?: string | null;
  qualifiedTechnicianCount: number; availableTechnicians: number;
  verifiedValidCount: number; expiringCount: number; availableMinutes: number;
  plannedMinutes: number; remainingMinutes: number; coverageRisk: string; reasons: string[];
}
export interface CapacityByWorkCenterEnvelopeView {
  generatedAtUtc: string; fromUtc: string; toUtc: string; workcells: CapacityByWorkCenterView[];
}
export interface CapacityBySkillEnvelopeView {
  generatedAtUtc: string; fromUtc: string; toUtc: string; skills: CapacityBySkillView[];
}

export interface SkillMatrixColumnView {
  skillId: string; name: string; code?: string | null; categoryName?: string | null; isActive: boolean;
}
export interface SkillMatrixCellView {
  skillId: string; state: string; status?: string | null; verifiedLevelOrdinal?: number | null;
  verifiedLevelName?: string | null; claimedLevelOrdinal?: number | null;
  expiresAtUtc?: string | null; nextAssessmentDueAtUtc?: string | null;
  evidenceDocumentId?: string | null; assessorMembershipId?: string | null;
  assessorName?: string | null; updatedAtUtc?: string | null;
  restrictions?: string | null; rowVersion?: string | null;
}
export interface SkillMatrixRowView {
  membershipId: string; displayName: string; jobTitle?: string | null;
  departmentName?: string | null; primaryWorkcellName?: string | null;
  operationalStatus: string; cells: SkillMatrixCellView[];
}
export interface SkillMatrixView {
  columns: SkillMatrixColumnView[]; rows: SkillMatrixRowView[]; totalRows: number;
  page: number; pageSize: number; generatedAtUtc: string; notes: string[];
}
export interface ScoreReasonView { code: string; message: string }
export interface SkillGapView {
  code: string; riskCategory: string; severity: string; skillId?: string | null;
  skillName?: string | null; operationKey?: string | null; operationName?: string | null;
  workcellId?: string | null; workcellName?: string | null; requirementName?: string | null;
  requiredMinLevelOrdinal: number; qualifiedTechnicianCount: number;
  availableTechnicianCount: number; qualifiedTechnicianNames: string[];
  availableTechnicianNames: string[]; requiredCoveragePeriod: string; demandTaskCount: number;
  affectedTaskIds: string[]; reason: string; suggestedActions: string[]; detectedAtUtc: string;
}
export interface OperationCoverageView {
  operationKey: string; operationName: string; requirementCount: number;
  qualifiedTechnicianCount: number; availableTechnicianCount: number;
  qualifiedTechnicianNames: string[]; requiredSkillNames: string[]; coverageRisk: string;
  reasons: string[];
}
export interface SkillCoverageView {
  skillId: string; skillName: string; categoryName?: string | null; holdersCount: number;
  verifiedValidCount: number; availableTechnicianCount: number; expiringCount: number;
  coverageRisk: string; reasons: string[];
}
export interface WorkcenterCoverageView {
  workcellId: string; name: string; category?: string | null;
  assignedTechnicianCount: number; qualifiedTechnicianCount: number;
  availableTechnicianCount: number; coverageRisk: string; reasons: string[];
  affectedRequirementIds: string[];
}
export interface WorkforceCoverageView {
  generatedAtUtc: string; fromUtc: string; toUtc: string; overallRisk: string;
  operations: OperationCoverageView[]; skills: SkillCoverageView[];
  workcenters: WorkcenterCoverageView[]; gaps: SkillGapView[]; rules: string[];
}

export interface WorkforceAlertView {
  code: string; severity: string; category: string; title: string; detail: string;
  resourceType?: string | null; resourceId?: string | null; suggestedAction?: string | null;
}
export interface WorkforceOverviewActivityView {
  occurredAtUtc: string; kind: string; summary: string; membershipId?: string | null;
}
export interface WorkforceOverviewView {
  generatedAtUtc: string; fromUtc: string; toUtc: string; totalMembers: number;
  activeTechnicians: number; operationalActive: number; operationalSuspended: number;
  operationalInactive: number; operationalInvited: number; availableNow: number;
  unavailableNow: number; pendingDeclarations: number; pendingAssessments: number;
  underReviewCompetencies: number; verifiedCompetencies: number;
  expiringCertifications: number; expiredCertifications: number;
  pendingCertificationSubmissions: number; openRevalidations: number;
  pendingAvailabilityRequests: number; activeDevelopmentPlans: number;
  overdueDevelopmentMilestones: number; pendingAvailabilityCount: number;
  capacity: CapacityTotalsView; overallCoverageRisk: string;
  operationCoverage: OperationCoverageView[]; workcenterCoverage: WorkcenterCoverageView[];
  coverageGaps: SkillGapView[]; alerts: WorkforceAlertView[];
  recentActivity: WorkforceOverviewActivityView[]; sourceWarnings: string[];
  definitions: string[];
}

export interface DevelopmentMilestoneView {
  milestoneId: string; planId: string; title: string; dueDate?: string | null;
  status: string; isOverdue: boolean; evidenceNote?: string | null;
  evidenceDocumentId?: string | null; completedAtUtc?: string | null;
  createdAtUtc: string; updatedAtUtc: string; rowVersion: string;
}
export interface DevelopmentPlanView {
  planId: string; membershipId: string; memberName: string; targetSkillId: string;
  targetSkillName: string; currentSkillStatus?: string | null;
  currentLevelOrdinal?: number | null; currentLevelName?: string | null;
  targetLevelOrdinal: number; targetLevelName?: string | null; objective: string;
  mentorMembershipId?: string | null; mentorName?: string | null;
  supervisorMembershipId?: string | null; supervisorName?: string | null;
  targetCompletionDate?: string | null; status: string; assessmentRequired: boolean;
  reviewNotes?: string | null; createdAtUtc: string; updatedAtUtc: string;
  completedAtUtc?: string | null; milestones: DevelopmentMilestoneView[];
  rowVersion: string; qualificationNote: string;
}

export interface WorkforceDocumentView {
  documentId: string; membershipId: string; memberName: string; kind: string;
  fileName: string; contentType: string; sizeBytes: number; sha256: string;
  linkedEntityId?: string | null; uploadedByMembershipId: string;
  uploadedByName?: string | null; createdAtUtc: string;
}
export interface EligibilityReasonView {
  code: string; kind: string; message: string; skillId?: string | null;
  certificationTypeId?: string | null; requirementId?: string | null;
  resourceId?: string | null;
}
export interface EligibilityEvaluationView {
  membershipId: string; memberName: string; decision: string; summary: string;
  reasons: EligibilityReasonView[]; satisfied: string[]; missing: string[];
  expired: string[]; restricted: string[]; appliedRequirementIds: string[];
  profileVersionHash: string; evaluatedAtUtc: string;
}
export interface WorkforceRevalidationView {
  revalidationId: string; runId?: string | null; taskId?: string | null;
  membershipId: string; memberName: string; triggerEvent: string; reason: string;
  status: string; detectedAtUtc: string; resolvedAtUtc?: string | null;
  resolvedByMembershipId?: string | null; resolvedByName?: string | null;
  resolutionNote?: string | null; rowVersion: string;
}
export interface WorkforceExpiryScanResult {
  certificationsExpired: number; certificationWarningsSent: number;
  milestonesReminderSent: number; plansOverdueNotified: number;
  revalidationsCreated: number; notificationsSkipped: number;
  scannedAtUtc: string; competenciesExpired: number;
}
export interface MemberIdentityOption {
  membershipId: string; displayName: string; userName: string;
  operationalStatus?: string; jobTitle?: string | null;
}
