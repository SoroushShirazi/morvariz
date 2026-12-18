// Module 08: CAPA frontend API projections (stable camelCase contracts).
// Domain entities never reach the UI; every decision is made by the server.

export interface CapaSettings {
  enabled: boolean; advancedRcaEnabled: boolean; mandatoryRootCauseReview: boolean;
  requireActionApproval: boolean; requireEffectivenessVerification: boolean;
  recurrenceMonitoringEnabled: boolean; analyticsEnabled: boolean;
  requireIndependentRootCauseReview: boolean; requireIndependentEffectivenessVerification: boolean;
  containmentReviewIntervalDays: number; updatedAtUtc: string; rowVersion: string;
}
export interface CapaClassification {
  classificationId: string; code: string; name: string; description?: string | null;
  defaultPriority?: string | null; isActive: boolean; sortOrder: number; updatedAtUtc: string; rowVersion: string;
}
export interface RiskScaleOption { code: string; label: string; ordinal: number; }
export interface RiskDimension { code: string; label: string; scale: RiskScaleOption[]; }
export interface RiskThreshold { category: string; minScore: number; maxScore: number; }
export interface RiskModelConfiguration { dimensions: RiskDimension[]; thresholds: RiskThreshold[]; }
export interface CapaRiskModel {
  riskModelId: string; code: string; name: string; description?: string | null; method: string;
  configuration: RiskModelConfiguration; limitations?: string | null; version: number; isActive: boolean;
  approvedByMembershipId?: string | null; approvedByName?: string | null; approvedAtUtc?: string | null;
  createdByMembershipId: string; createdAtUtc: string; updatedAtUtc: string; rowVersion: string;
}
export interface CapaListItem {
  capaId: string; reference: string; title: string; caseId?: string | null; caseNumber?: string | null;
  classificationCode: string; classificationName: string; status: string; priority: string; severity?: string | null;
  currentRiskCategory?: string | null; residualRiskCategory?: string | null; ownerMembershipId?: string | null;
  ownerName?: string | null; sourceReference?: string | null; sourceType?: string | null;
  targetCompletionDate?: string | null; isOverdue: boolean; createdAtUtc: string; updatedAtUtc: string;
  openActions: number; overdueActions: number; rowVersion: string;
}
export interface CapaPage { items: CapaListItem[]; total: number; page: number; pageSize: number; generatedAtUtc: string; }
export interface CapaDetail {
  capaId: string; reference: string; title: string; caseId?: string | null; caseNumber?: string | null;
  branchId?: string | null; classificationId: string; classificationCode: string; classificationName: string;
  status: string; priority: string; priorityReason: string; severity?: string | null; visibility: string;
  departmentOrgUnitId?: string | null; workCenterId?: string | null; ownerName?: string | null;
  responsibleManagerName?: string | null; ownerMembershipId?: string | null; responsibleManagerMembershipId?: string | null;
  targetCompletionDate?: string | null; initialRiskCategory?: string | null; currentRiskCategory?: string | null;
  residualRiskCategory?: string | null; problemStatementSubmitted: boolean; problemStatementApproved: boolean;
  problemStatementApprovedAtUtc?: string | null; closedAtUtc?: string | null; lastReopenedAtUtc?: string | null;
  reopenedCount: number; sourceCount: number; containmentCount: number; evidenceCount: number; findingCount: number;
  rootCauseCount: number; actionCount: number; openActionCount: number; effectivenessPlanCount: number;
  effectivenessCheckCount: number; relatedIncidentCount: number; statusHistoryCount: number;
  createdByMembershipId: string; createdByName?: string | null; createdAtUtc: string; updatedAtUtc: string; rowVersion: string;
}
export interface CapaSourceCandidate {
  sourceType: string; sourceId?: string | null; reference: string; title: string; summary: string;
  caseId?: string | null; caseNumber?: string | null; branchId?: string | null; category?: string | null;
  severity?: string | null; occurredAtUtc?: string | null; dimensions: Record<string, string>; snapshotJson: string;
}
export interface CapaSourceReference {
  sourceRefId: string; sourceType: string; sourceId?: string | null; sourceReference: string;
  sourceTitle: string; relationship: string; rationale: string; sourceSnapshotJson: string;
  linkedByMembershipId: string; linkedByName?: string | null; linkedAtUtc: string;
}
export interface CapaRelatedIncident {
  relationId: string; capaId: string; sourceType: string; sourceId: string; sourceReference: string;
  sourceTitle: string; state: string; matchedDimensions: string[]; rationale?: string | null;
  reviewedByMembershipId?: string | null; reviewedByName?: string | null; reviewedAtUtc?: string | null; createdAtUtc: string;
}
export interface CapaProblemStatement {
  statementId: string; capaId: string; version: number; whatHappened: string; expectedOutcome: string;
  actualOutcome: string; detectedWhere: string; detectedAtUtc?: string | null; detectionMethod: string;
  productProcessInvolved: string; supportingRecords: string; isConfirmed: boolean; confirmationNotes?: string | null;
  immediateImpact: string; recordedByMembershipId: string; recordedByName?: string | null; recordedAtUtc: string;
}
export interface CapaScopeAssessment {
  scopeId: string; capaId: string; version: number; scopeType: string; scopeDescription: string;
  knownAffected: string[]; potentiallyAffected: string[]; inspected: string[]; excluded: string[];
  exclusionReasons: string; remainingUncertainties: string; status: string; recordedByMembershipId: string;
  recordedByName?: string | null; recordedAtUtc: string;
}
export interface CapaImpactAssessment {
  impactId: string; capaId: string; version: number; affectedProducts: string; productionDelays: string;
  rework: string; scrap: string; additionalInspection: string; deliveryDelays: string; materialWaste: string;
  equipmentDowntime: string; customerDissatisfaction: string; operationalDisruption: string;
  additionalCostAmount?: number | null; additionalCostCurrency?: string | null; otherImpacts: string; notes: string;
  recordedByMembershipId: string; recordedByName?: string | null; recordedAtUtc: string;
}
export interface CapaContainmentView {
  containmentId: string; capaId: string; reference: string; description: string; targetScope: string;
  affectedRecordIds: string[]; ownerMembershipId: string; ownerName?: string | null; priority: string;
  status: string; requiredApproval: boolean; integrationType: string; caseId?: string | null;
  integrationTargetId?: string | null; linkedQualityHoldId?: string | null; linkedQualityHoldStatus?: string | null;
  evidenceIds: string[]; targetCompletionDate?: string | null; completedAtUtc?: string | null;
  completedByMembershipId?: string | null; completionNote?: string | null; reviewDate?: string | null;
  nextReviewDate?: string | null; lastReviewedAtUtc?: string | null; lastReviewNote?: string | null;
  releaseReason?: string | null; releasedByMembershipId?: string | null; releasedAtUtc?: string | null;
  createdByMembershipId: string; createdAtUtc: string; updatedAtUtc: string; rowVersion: string;
}
export interface CapaRiskAssessmentView {
  assessmentId: string; capaId: string; riskModelId: string; modelVersion: number; kind: string;
  inputs: Record<string, string>; score?: number | null; category: string; rationale: string;
  evidenceIds: string[]; assessorMembershipId: string; assessorName?: string | null; assessedAtUtc: string;
  status: string; submittedAtUtc?: string | null; reviewerMembershipId?: string | null; reviewerName?: string | null;
  reviewedAtUtc?: string | null; reviewNote?: string | null; rowVersion: string;
}
export interface CapaInvestigationView {
  investigationId: string; capaId: string; status: string; objective: string; mainQuestions: string[];
  scopeSummary: string; requiredEvidence: string; startDate?: string | null; targetCompletionDate?: string | null;
  leadInvestigatorMembershipId: string; leadInvestigatorName?: string | null; reviewerMembershipId?: string | null;
  reviewerName?: string | null; conclusionOutcome?: string | null; confirmedProblem?: string | null;
  scopeConclusion?: string | null; impactConclusion?: string | null; verifiedRootCauseSummary?: string | null;
  contributingFactorsSummary?: string | null; unresolvedUncertainties?: string | null;
  supportingEvidenceIds: string[]; contradictoryEvidenceIds: string[]; recommendedActionAreas?: string | null;
  submittedByMembershipId?: string | null; submittedAtUtc?: string | null; approvedByMembershipId?: string | null;
  approvedAtUtc?: string | null; reviewNote?: string | null; createdByMembershipId: string;
  createdAtUtc: string; updatedAtUtc: string; rowVersion: string;
}
export interface CapaParticipantView {
  participantId: string; investigationId: string; membershipId: string; memberName?: string | null;
  role: string; responsibility: string; addedByMembershipId: string; addedAtUtc: string;
}
export interface CapaActivityView {
  activityId: string; investigationId: string; capaId: string; kind: string; description: string;
  records: string[]; outcome?: string | null; performedByMembershipId: string; performedByName?: string | null;
  performedAtUtc: string;
}
export interface CapaEvidenceView {
  evidenceId: string; capaId: string; investigationId?: string | null; activityId?: string | null;
  actionId?: string | null; findingId?: string | null; rootCauseId?: string | null; checkId?: string | null;
  category: string; title: string; description?: string | null; sourceReference?: string | null;
  fileName: string; contentType: string; sizeBytes: number; sha256: string;
  uploadedByMembershipId: string; uploadedByName?: string | null; uploadedAtUtc: string; version: number;
}
export interface CapaFindingView {
  findingId: string; capaId: string; investigationId: string; reference: string; description: string;
  category: string; confidence?: string | null; evidenceIds: string[]; sourceRecords: string[];
  status: string; submittedByMembershipId?: string | null; submittedAtUtc?: string | null;
  reviewedByMembershipId?: string | null; reviewedByName?: string | null; reviewedAtUtc?: string | null;
  reviewNote?: string | null; createdByMembershipId: string; createdAtUtc: string; updatedAtUtc: string; rowVersion: string;
}
export interface CapaRcaAnalysisView {
  analysisId: string; capaId: string; investigationId: string; method: string; methodVersion: number;
  title: string; data: Record<string, unknown>; status: string; createdByMembershipId: string;
  createdAtUtc: string; updatedAtUtc: string; rowVersion: string;
}
export interface CapaRootCauseView {
  rootCauseId: string; capaId: string; investigationId: string; reference: string; description: string;
  category: string; processReference?: string | null; equipmentId?: string | null; materialReference?: string | null;
  productionOperation?: string | null; competencyReference?: string | null; howItExplains: string;
  supportingEvidenceIds: string[]; contradictoryEvidenceIds: string[]; alternativeExplanations: string;
  reproductionTestingNotes: string; necessaryContributingFactors: string; sufficientJustification: string;
  status: string; proposedByMembershipId: string; proposedByName?: string | null; proposedAtUtc: string;
  submittedAtUtc?: string | null; reviewerMembershipId?: string | null; reviewerName?: string | null;
  validatedAtUtc?: string | null; validationNote?: string | null; supersededByRootCauseId?: string | null;
  rowVersion: string;
}
export interface CapaContributingFactorView {
  factorId: string; capaId: string; rootCauseId?: string | null; investigationId: string; category: string;
  description: string; evidenceIds: string[]; necessary: boolean; status: string; createdByMembershipId: string;
  createdAtUtc: string; reviewedByMembershipId?: string | null; reviewedAtUtc?: string | null; rowVersion: string;
}
export interface CapaActionApprovalView {
  approvalId: string; actionId: string; decision: string; reviewerMembershipId: string;
  reviewerName?: string | null; decidedAtUtc: string; reason: string; actionStatusSnapshot: string;
}
export interface CapaActionDependencyView {
  dependencyId: string; actionId: string; dependsOnActionId: string; dependsOnTitle?: string | null;
  dependsOnStatus?: string | null; createdByMembershipId: string; createdAtUtc: string;
}
export interface CapaActionView {
  actionId: string; capaId: string; rootCauseId?: string | null; type: string; category: string;
  title: string; description: string; expectedOutcome: string; rationale: string; ownerMembershipId: string;
  ownerName?: string | null; departmentOrgUnitId?: string | null; workcellId?: string | null;
  targetScope: string; affectedRecordIds: string[]; priority: string; targetStartDate?: string | null;
  originalDueDate?: string | null; dueDate?: string | null; actualStartAtUtc?: string | null;
  completedAtUtc?: string | null; completedByMembershipId?: string | null; completionNote?: string | null;
  requiresEvidence: boolean; status: string; blockedReason?: string | null; blockedAtUtc?: string | null;
  changeType: string; changeTargetId?: string | null; changeTargetReference?: string | null;
  changePlan?: Record<string, unknown> | null; changeStatus: string; changeVerifiedAtUtc?: string | null;
  changeFailureReason?: string | null; preventiveCoverage?: PreventiveCoverageTarget[] | null;
  implementationEvidenceIds: string[]; approvals: CapaActionApprovalView[];
  dependsOn: CapaActionDependencyView[]; isOverdue: boolean; isBlockedByDependency: boolean;
  isBlockedByChange: boolean; createdByMembershipId: string; createdAtUtc: string; updatedAtUtc: string; rowVersion: string;
}
export interface PreventiveCoverageTarget { targetKey: string; targetLabel: string; status: string; note?: string | null; }
export interface CapaActionHistoryView {
  historyId: string; actionId: string; action: string; actorMembershipId: string; actorName?: string | null;
  occurredAtUtc: string; reason?: string | null; detailsJson?: string | null;
}
export interface CapaDeadlineExtensionView {
  extensionId: string; actionId: string; previousDueDate: string; requestedDueDate: string;
  reason: string; requestedByMembershipId: string; requestedAtUtc: string; status: string;
  decidedByMembershipId?: string | null; decidedAtUtc?: string | null; decisionNote?: string | null; rowVersion: string;
}
export interface CapaCriterionView {
  code: string; metric: string; baselineValue?: number | null; targetValue: number;
  comparison: string; unit?: string | null; dataSource: string; minimumSampleSize?: number | null;
}
export interface CapaEffectivenessPlanView {
  planId: string; capaId: string; expectedOutcome: string; criteria: CapaCriterionView[];
  baseline: unknown; observationStartDate: string; observationEndDate: string; reviewFrequency: string;
  requiredEvidence: boolean; verifierMembershipId?: string | null; verifierName?: string | null;
  status: string; submittedAtUtc?: string | null; approvedAtUtc?: string | null;
  approvedByMembershipId?: string | null; approvalNote?: string | null; createdByMembershipId: string;
  createdAtUtc: string; updatedAtUtc: string; rowVersion: string;
}
export interface CapaMeasurementInput {
  criterionCode: string; actualValue?: number | null; sampleSize?: number | null;
  dataSource?: string | null; note?: string | null;
}
export interface CapaEffectivenessCheckView {
  checkId: string; capaId: string; planId: string; periodStart: string; periodEnd: string;
  measurements: CapaMeasurementInput[]; dataSources: string; sampleSize?: number | null;
  evidenceIds: string[]; evaluationJson: string; computedResult: string; result: string;
  status: string; submittedByMembershipId?: string | null; submittedAtUtc?: string | null;
  reviewerMembershipId?: string | null; reviewerName?: string | null; reviewedAtUtc?: string | null;
  reviewNote?: string | null; createdByMembershipId: string; createdAtUtc: string; updatedAtUtc: string; rowVersion: string;
}
export interface CapaRecurrenceMonitorView {
  monitorId: string; capaId: string; scope: string; indicators: string[];
  observationPeriodDays: number; startDate: string; endDate: string; ownerMembershipId: string;
  ownerName?: string | null; status: string; lastCheckedAtUtc?: string | null;
  lastCheckSummary?: string | null; createdByMembershipId: string; createdAtUtc: string;
  updatedAtUtc: string; rowVersion: string;
}
export interface CapaClosureRequirementView {
  code: string; satisfied: boolean; summary: string; targetType?: string | null; targetId?: string | null;
}
export interface CapaClosureReadinessView {
  capaId: string; eligible: boolean; summary: string; requirements: CapaClosureRequirementView[];
  pendingDecisionId?: string | null; generatedAtUtc: string;
}
export interface CapaClosureDecisionView {
  decisionId: string; capaId: string; decision: string; previousStatus: string;
  requestedByMembershipId?: string | null; requestedByName?: string | null; requestedAtUtc: string;
  requestSummary: string; finalRiskAssessmentId?: string | null; effectivenessSummary: string;
  unresolvedLimitations: string; postClosureMonitoring: string; reviewerMembershipId?: string | null;
  reviewerName?: string | null; reviewedAtUtc?: string | null; reviewNote?: string | null; rowVersion: string;
}
export interface CapaReopeningRecordView {
  reopenId: string; capaId: string; priorClosureDecisionId?: string | null; reason: string;
  actorMembershipId: string; actorName?: string | null; reopenedAtUtc: string;
  newScope?: string | null; updatedActionRequirements?: string | null;
}
export interface CapaCollaborationLinkView {
  linkId: string; capaId: string; caseId: string; conversationId: string;
  createdByMembershipId: string; createdAtUtc: string;
}
export interface CapaStatusHistoryView {
  historyId: string; fromStatus?: string | null; toStatus: string; actorMembershipId: string;
  actorName?: string | null; occurredAtUtc: string; reason: string;
  linkedRecordType?: string | null; linkedRecordId?: string | null; metadataJson?: string | null;
}
export interface CapaCountRowView {
  key: string; label?: string | null; count: number; drilldownIds: string[];
}
export interface CapaMetricView {
  code: string; labelCode: string; value: number; unitCode: string; definition: string; window: string;
}
export interface CapaCommandCenterOverviewView {
  generatedAtUtc: string; openCapas: number; underInvestigation: number; containmentPending: number;
  rootCausesAwaitingReview: number; actionPlansAwaitingApproval: number; actionsInProgress: number;
  overdueActions: number; effectivenessChecksPending: number; awaitingClosure: number; reopened: number;
  highRiskCapas: number; criticalRiskCapas: number; criticalAndHighRisk: CapaListItem[];
  overdueActionItems: CapaActionView[]; awaitingClosureItems: CapaListItem[]; definitions: string[];
}
export interface CapaAnalyticsOverviewView {
  fromUtc: string; toUtc: string; generatedAtUtc: string; metrics: CapaMetricView[];
  byStatus: CapaCountRowView[]; byRisk: CapaCountRowView[]; byClassification: CapaCountRowView[];
  definitions: string[];
}
export interface CapaRootCauseAnalyticsView {
  generatedAtUtc: string; verifiedByCategory: CapaCountRowView[]; proposedByCategory: CapaCountRowView[];
  contributingFactorsByCategory: CapaCountRowView[]; inconclusiveInvestigations: CapaCountRowView[];
  definitions: string[];
}
export interface CapaActionAnalyticsView {
  generatedAtUtc: string; byTypeAndCategory: CapaCountRowView[]; byStatus: CapaCountRowView[];
  effectiveActions: CapaCountRowView[]; failedEffectivenessActions: CapaCountRowView[];
  repeatedlyExtendedActions: CapaCountRowView[]; reopenedActions: CapaCountRowView[];
  definitions: string[];
}
export interface CapaEffectivenessAnalyticsView {
  generatedAtUtc: string; metrics: CapaMetricView[]; byResult: CapaCountRowView[];
  byResultAndActionType: CapaCountRowView[]; definitions: string[];
}
export interface CapaRecurrenceAnalyticsView {
  generatedAtUtc: string; byState: CapaCountRowView[]; bySourceType: CapaCountRowView[];
  confirmedRecurrences: number; confirmedSharedRootCauses: number; activeMonitors: number;
  confirmedRows: CapaRelatedIncident[]; definitions: string[];
}
export interface CapaDurationRowView {
  status: string; averageHours: number; samples: number; capaIds: string[];
}
export interface CapaDurationAnalyticsView {
  generatedAtUtc: string; metrics: CapaMetricView[]; timeInStatusHours: CapaDurationRowView[];
  extensionReasons: CapaCountRowView[]; definitions: string[];
}
export interface CapaOverdueAnalyticsView {
  generatedAtUtc: string; overdueActions: CapaActionView[]; overdueContainments: CapaContainmentView[];
  overdueCapas: CapaListItem[]; pendingChecks: CapaEffectivenessCheckView[]; definitions: string[];
}
export interface CollabConversation {
  conversationId: string; caseId: string; title: string; category: string; visibility: string; status: string;
  participants?: { side: string; role: string; displayName?: string | null; isMine: boolean }[];
}
export interface CollabMessage {
  messageId: string; conversationId: string; sequence: number; body: string; authorSide: string;
  authorDisplayName?: string | null; isMine: boolean; createdAtUtc: string;
}
export interface MemberOption { membershipId: string; userName: string; }
