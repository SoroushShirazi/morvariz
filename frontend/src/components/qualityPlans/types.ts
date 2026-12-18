// Module 07 frontend contract types mirroring advanced quality API DTOs.

export interface QualityProgramSettings {
  requirePublishedPlanForAcceptedCases: boolean;
  allowConditionalAcceptance: boolean;
  updatedAtUtc: string;
  rowVersion: string;
}

export interface QualityStage {
  stageId: string;
  code: string;
  name: string;
  description?: string | null;
  sequence: number;
  productCategory?: string | null;
  processKey?: string | null;
  isMandatory: boolean;
  requiresApproval: boolean;
  gateBehavior: string;
  requiredSkillId?: string | null;
  minProficiencyOrdinal?: number | null;
  requiredCertificationTypeId?: string | null;
  requiredPermission?: string | null;
  isActive: boolean;
  prerequisiteStageIds: string[];
  updatedAtUtc: string;
  rowVersion: string;
}

export interface QualityInspectorRequirement {
  skillId?: string | null;
  minLevelOrdinal?: number | null;
  certificationTypeId?: string | null;
  workcenterRequirementId?: string | null;
  requiredPermission?: string | null;
}

export interface QualityConditionRule {
  field: string;
  operator: string;
  value?: string | null;
  values?: string[] | null;
}

export interface QualityConditionGroup {
  mode: string;
  rules?: QualityConditionRule[] | null;
  groups?: QualityConditionGroup[] | null;
}

export interface QualityTemplateField {
  id: string;
  code: string;
  label: string;
  type: string;
  required: boolean;
  description?: string | null;
  instructions?: string | null;
  options?: string[] | null;
  unit?: string | null;
  min?: number | null;
  max?: number | null;
  target?: number | null;
  tolerance?: number | null;
  minInclusive?: boolean | null;
  maxInclusive?: boolean | null;
  precision?: number | null;
  instrumentRequired?: string | null;
  allowNa: boolean;
  allowConditional: boolean;
  criticality?: string | null;
  failureCategory?: string | null;
  evidenceRule?: string | null;
  evidenceOnResults?: string[] | null;
  condition?: QualityConditionGroup | null;
  order?: number | null;
}

export interface QualityTemplateSection {
  id: string;
  title: string;
  description?: string | null;
  order: number;
  fields: QualityTemplateField[];
}

export interface QualityTemplateSchema {
  sections: QualityTemplateSection[];
  reviewRequired?: boolean;
  instructions?: string | null;
  inspectorRequirements?: QualityInspectorRequirement | null;
}

export interface InspectionTemplateVersionView {
  templateVersionId: string;
  templateId: string;
  versionNumber: number;
  status: string;
  changeReason?: string | null;
  schema: QualityTemplateSchema;
  createdByMembershipId: string;
  createdAtUtc: string;
  submittedAtUtc?: string | null;
  approvedAtUtc?: string | null;
  publishedAtUtc?: string | null;
  supersededAtUtc?: string | null;
  updatedAtUtc: string;
  rowVersion: string;
}

export interface InspectionTemplateView {
  templateId: string;
  code: string;
  name: string;
  description?: string | null;
  category?: string | null;
  status: string;
  currentVersionId?: string | null;
  currentVersionNumber: number;
  versionCount: number;
  createdByMembershipId: string;
  createdAtUtc: string;
  updatedAtUtc: string;
  rowVersion: string;
  currentVersion?: InspectionTemplateVersionView | null;
}

export interface QualityStageBindingView {
  stageCode: string;
  stageName: string;
  stageId: string;
  templateId: string;
  templateCode: string;
  templateName: string;
  templateVersionId: string;
  templateVersionNumber: number;
  mandatory: boolean;
  requiresReview: boolean;
  gateBehavior: string;
  allowConditionalAcceptance: boolean;
  inspectorRequirements?: QualityInspectorRequirement | null;
}

export interface QualityPlanRuleView {
  ruleId: string;
  ruleKind: string;
  matchValue?: string | null;
  matchId?: string | null;
}

export interface QualityPlanVersionView {
  planVersionId: string;
  planId: string;
  versionNumber: number;
  status: string;
  priority: number;
  isMandatory: boolean;
  allowConditionalAcceptance: boolean;
  changeReason?: string | null;
  effectiveFromUtc?: string | null;
  effectiveToUtc?: string | null;
  stages: QualityStageBindingView[];
  rules: QualityPlanRuleView[];
  submittedAtUtc?: string | null;
  submittedByMembershipId?: string | null;
  approvedAtUtc?: string | null;
  approvedByMembershipId?: string | null;
  publishedAtUtc?: string | null;
  publishedByMembershipId?: string | null;
  supersededAtUtc?: string | null;
  supersededByVersionId?: string | null;
  createdByMembershipId: string;
  createdAtUtc: string;
  updatedAtUtc: string;
  rowVersion: string;
}

export interface QualityPlanView {
  planId: string;
  code: string;
  name: string;
  description?: string | null;
  ownerMembershipId: string;
  ownerName?: string | null;
  status: string;
  currentVersionId?: string | null;
  currentVersionNumber: number;
  versionCount: number;
  createdByMembershipId: string;
  createdAtUtc: string;
  updatedAtUtc: string;
  rowVersion: string;
  currentVersion?: QualityPlanVersionView | null;
}

export interface QualityCaseContextView {
  caseId: string;
  caseNumber: string;
  caseStatus: string;
  branchId?: string | null;
  productCategories: string[];
  restorationTypes: string[];
  materials: string[];
  implantSystems: string[];
  processKeys: string[];
  workcellIds: string[];
  equipmentCategories: string[];
  evaluatedAtUtc: string;
}

export interface ApplicablePlanView {
  planId: string;
  code: string;
  name: string;
  planVersionId: string;
  versionNumber: number;
  priority: number;
  isMandatory: boolean;
  allowConditionalAcceptance: boolean;
  stages: QualityStageBindingView[];
  matchedRules: QualityPlanRuleView[];
  reasons: string[];
}

export interface ApplicabilityConflictView {
  code: string;
  message: string;
  planCodes: string[];
}

export interface QualityApplicabilityResultView {
  caseId: string;
  decision: string;
  summary: string;
  context: QualityCaseContextView;
  plans: ApplicablePlanView[];
  conflicts: ApplicabilityConflictView[];
  evaluatedAtUtc: string;
}

export interface QualityInspectionValueView {
  fieldCode: string;
  fieldLabel: string;
  fieldType: string;
  valueText?: string | null;
  numericValue?: number | null;
  enteredUnit?: string | null;
  normalizedUnit?: string | null;
  normalizedValue?: number | null;
  min?: number | null;
  max?: number | null;
  minInclusive: boolean;
  maxInclusive: boolean;
  status?: string | null;
  message?: string | null;
  criticality?: string | null;
  evaluation?: unknown;
  recordedByMembershipId: string;
  recordedAtUtc: string;
  rowVersion: string;
}

export interface QualityInspectionEvidenceView {
  evidenceId: string;
  inspectionId: string;
  fieldCode?: string | null;
  description?: string | null;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  sha256: string;
  uploadedByMembershipId: string;
  createdAtUtc: string;
}

export interface QualityInspectionAssignmentView {
  assignmentId: string;
  inspectionId: string;
  membershipId: string;
  memberName?: string | null;
  role: string;
  action: string;
  reason?: string | null;
  actorMembershipId: string;
  occurredAtUtc: string;
}

export interface QualityFieldExplanationView {
  fieldCode: string;
  fieldLabel: string;
  fieldType: string;
  status: string;
  active: boolean;
  required: boolean;
  criticality: string;
  message?: string | null;
  rawValue?: string | null;
  normalizedValue?: number | null;
  normalizedUnit?: string | null;
  min?: number | null;
  max?: number | null;
  minInclusive: boolean;
  maxInclusive: boolean;
  evidenceRule?: string | null;
  evidenceCount: number;
  evidenceSatisfied: boolean;
}

export interface QualityDecisionExplanationView {
  outcome: string;
  summary: string;
  passedFields: string[];
  failedFields: string[];
  missingFields: string[];
  invalidFields: string[];
  missingEvidenceFields: string[];
  warnings: string[];
  appliedPolicyCodes: string[];
  reviewRequired: boolean;
  conditionalAccepted: boolean;
  conditionalValidUntilUtc?: string | null;
  conditionalRestrictions?: string | null;
  fields: QualityFieldExplanationView[];
}

export interface PlanInspectionListItemView {
  inspectionId: string;
  caseId: string;
  caseNumber?: string | null;
  taskId?: string | null;
  planId: string;
  planCode?: string | null;
  planName?: string | null;
  planVersionId: string;
  planVersionNumber: number;
  templateId: string;
  templateCode?: string | null;
  templateName?: string | null;
  templateVersionId: string;
  templateVersionNumber: number;
  stageCode: string;
  stageName: string;
  stageSequence: number;
  status: string;
  decisionOutcome: string;
  decisionSummary?: string | null;
  priority?: string | null;
  dueDateUtc?: string | null;
  assignedInspectorMembershipId?: string | null;
  assignedInspectorName?: string | null;
  inspectorMembershipId?: string | null;
  inspectorName?: string | null;
  reviewerMembershipId?: string | null;
  reviewerName?: string | null;
  reviewNote?: string | null;
  operationKey?: string | null;
  workcellId?: string | null;
  originalInspectionId?: string | null;
  reworkTaskId?: string | null;
  holdId?: string | null;
  nonconformanceId?: string | null;
  startedAtUtc?: string | null;
  submittedAtUtc?: string | null;
  decidedAtUtc?: string | null;
  completedAtUtc?: string | null;
  conditionalValidUntilUtc?: string | null;
  conditionalRestrictions?: string | null;
  conditionalReason?: string | null;
  createdByMembershipId: string;
  createdAtUtc: string;
  updatedAtUtc: string;
  rowVersion: string;
}

export interface PlanInspectionDetailView {
  summary: PlanInspectionListItemView;
  snapshotSchema: QualityTemplateSchema;
  draftValues: Record<string, unknown>;
  results: QualityInspectionValueView[];
  evidence: QualityInspectionEvidenceView[];
  assignments: QualityInspectionAssignmentView[];
  decision?: QualityDecisionExplanationView | null;
  evidenceNote?: string | null;
  nonconformances: QualityPlanNonconformanceView[];
  activeHold?: QualityPlanHoldView | null;
}

export interface PlanInspectionPageView {
  items: PlanInspectionListItemView[];
  total: number;
  page: number;
  pageSize: number;
}

export interface PlanInspectionBatchView {
  caseId: string;
  applicability: QualityApplicabilityResultView;
  inspections: PlanInspectionListItemView[];
  createdCount: number;
  existingCount: number;
}

export interface QualityPlanNonconformanceView {
  ncrId: string;
  caseId: string;
  caseNumber?: string | null;
  inspectionId?: string | null;
  planVersionId?: string | null;
  templateVersionId?: string | null;
  failedCriteria: string[];
  category: string;
  severity: string;
  title: string;
  description: string;
  evidenceId?: string | null;
  status: string;
  disposition: string;
  dispositionNote?: string | null;
  assignedToMembershipId?: string | null;
  assignedToName?: string | null;
  reworkTaskId?: string | null;
  reinspectionId?: string | null;
  resolutionNote?: string | null;
  createdByMembershipId: string;
  createdAtUtc: string;
  updatedAtUtc: string;
  closedAtUtc?: string | null;
  rowVersion: string;
}

export interface QualityPlanNonconformancePageView {
  items: QualityPlanNonconformanceView[];
  total: number;
  page: number;
  pageSize: number;
}

export interface QualityPlanHoldView {
  holdId: string;
  caseId: string;
  caseNumber?: string | null;
  inspectionId?: string | null;
  ncrId?: string | null;
  scopeKind: string;
  scopeId: string;
  reason: string;
  trigger: string;
  requiredAction: string;
  status: string;
  assignedToMembershipId?: string | null;
  assignedToName?: string | null;
  legacyHoldId?: string | null;
  createdByMembershipId: string;
  createdAtUtc: string;
  updatedAtUtc: string;
  releasedByMembershipId?: string | null;
  releasedAtUtc?: string | null;
  releaseNote?: string | null;
  rowVersion: string;
}

export interface QualityPlanHoldPageView {
  items: QualityPlanHoldView[];
  total: number;
  page: number;
  pageSize: number;
}

export interface ReleaseCheckView {
  key: string;
  status: string;
  summary: string;
  sourceDomain: string;
  sourceReference?: string | null;
  details: string[];
  statusCode?: string;
  summaryCode?: string;
  blockerCodes?: string[] | null;
  detailValues?: string[] | null;
}

export interface QualityReleaseQueueItemView {
  releaseId: string;
  caseId: string;
  caseNumber: string;
  branchId?: string | null;
  status: string;
  finalInspectionId?: string | null;
  requestNote?: string | null;
  requestedByMembershipId: string;
  requestedByName?: string | null;
  requestedAtUtc: string;
  decidedByMembershipId?: string | null;
  decidedByName?: string | null;
  decidedAtUtc?: string | null;
  decisionNote?: string | null;
  restrictedByMembershipId?: string | null;
  restrictedAtUtc?: string | null;
  restrictionReason?: string | null;
  requestChecks: ReleaseCheckView[];
  decisionChecks: ReleaseCheckView[];
}

export interface QualityReleaseQueuePageView {
  items: QualityReleaseQueueItemView[];
  total: number;
  page: number;
  pageSize: number;
}

export interface AnalyticsMetricView {
  code: string;
  labelCode: string;
  value: number;
  unitCode: string;
  source: string;
  calculationRule: string;
  window: string;
}

export interface StageAnalyticsRowView {
  stageCode: string;
  stageName: string;
  total: number;
  passed: number;
  failed: number;
  underReview: number;
  incomplete: number;
  conditionallyAccepted: number;
  cancelled: number;
  passRate?: number | null;
}

export interface PlanAnalyticsRowView {
  planId: string;
  planCode: string;
  planName: string;
  total: number;
  passed: number;
  failed: number;
  underReview: number;
  incomplete: number;
  conditionallyAccepted: number;
}

export interface NcrAnalyticsRowView {
  key: string;
  total: number;
  open: number;
  reworkRequired: number;
  closed: number;
}

export interface SeverityAnalyticsRowView {
  severity: string;
  total: number;
}

export interface MeasurementStatsView {
  fieldCode: string;
  fieldLabel: string;
  unit: string;
  sampleCount: number;
  outOfToleranceCount: number;
  minimum?: number | null;
  maximum?: number | null;
  average?: number | null;
  median?: number | null;
  excludedReasons: string[];
}

export interface PlanCoverageRowView {
  planId: string;
  planCode: string;
  planName: string;
  publishedVersions: number;
  assignedInspections: number;
  passedInspections: number;
  pendingInspections: number;
  activeHolds: number;
  openNonconformances: number;
}

export interface QualityAnalyticsOverviewView {
  fromUtc: string;
  toUtc: string;
  generatedAtUtc: string;
  metrics: AnalyticsMetricView[];
  inspectionsByStage: StageAnalyticsRowView[];
  inspectionsByPlan: PlanAnalyticsRowView[];
  nonconformancesByCategory: NcrAnalyticsRowView[];
  nonconformancesBySeverity: SeverityAnalyticsRowView[];
  measurementStatistics: MeasurementStatsView[];
  planCoverage: PlanCoverageRowView[];
  definitions: string[];
}

export interface QualityCommandCenterOverviewView {
  generatedAtUtc: string;
  totalPlans: number;
  publishedPlans: number;
  publishedTemplates: number;
  draftPlans: number;
  totalInspections: number;
  draftInspections: number;
  awaitingReview: number;
  failedInspections: number;
  passedInspections: number;
  activeHolds: number;
  openNonconformances: number;
  reworkAwaitingExecution: number;
  reinspectionRequired: number;
  pendingReleases: number;
  upcomingInspections: PlanInspectionListItemView[];
  reviewQueue: PlanInspectionListItemView[];
  activePlanHolds: QualityPlanHoldView[];
  openPlanNonconformances: QualityPlanNonconformanceView[];
  definitions: string[];
}
