// Module 05: frontend contract types for advanced production optimization.
// Shapes mirror the ASP.NET Core camelCase JSON contracts; storage stays UTC.

export interface OptimizationWeights {
  lateness: number;
  maxLateness: number;
  completionTime: number;
  workloadBalance: number;
  disruption: number;
}

export interface ApiState<T> {
  data: T | null;
  error: unknown;
  loading: boolean;
  refresh: () => void;
}

export interface OptimizationAllocationView {
  taskId: string;
  caseId: string;
  caseNumber: string;
  taskTitle: string;
  taskKind: string;
  taskPriority: string;
  operationKey?: string | null;
  operationName?: string | null;
  workcellId: string;
  workcellName: string;
  technicianMembershipId?: string | null;
  technicianName?: string | null;
  equipmentId?: string | null;
  equipmentName?: string | null;
  startUtc: string;
  endUtc: string;
  setupMinutes: number;
  processingMinutes: number;
  cleanupMinutes: number;
  minutes: number;
  dueAtUtc?: string | null;
  latenessMinutes: number;
  durationSource: string;
  locked: boolean;
  isManual: boolean;
  manualReason?: string | null;
  explanation: string;
}

export interface OptimizationUnscheduledView {
  taskId: string;
  caseId: string;
  caseNumber: string;
  taskTitle: string;
  code: string;
  detail: string;
  dueAtUtc?: string | null;
  relatedResourceId?: string | null;
}

export interface OptimizationCapacityRow {
  workcellId: string;
  workcellName: string;
  capacity: number;
  availableMinutes: number;
  plannedMinutes: number;
  reservedMinutes: number;
  actualMinutes: number;
  remainingMinutes: number;
  overloadedMinutes: number;
  plannedUtilizationPercent?: number | null;
}

export interface OptimizationObjectiveMetrics {
  lateCount: number;
  totalLatenessMinutes: number;
  maxLatenessMinutes: number;
  makespanMinutes: number;
  totalOccupiedMinutes: number;
  totalSetupMinutes: number;
  totalProcessingMinutes: number;
  totalCleanupMinutes: number;
  workloadSpreadMinutes: number;
  disruptionCount: number;
  weightedObjectiveCost: number;
  optimalityNote: string;
}

export interface OptimizationResult {
  status: string;
  algorithmName: string;
  algorithmVersion: string;
  priorityPolicy: string;
  horizonStartUtc: string;
  horizonEndUtc: string;
  allocations: OptimizationAllocationView[];
  unscheduled: OptimizationUnscheduledView[];
  warnings: string[];
  appliedHardConstraints: string[];
  weights: OptimizationWeights;
  metrics: OptimizationObjectiveMetrics;
  workload: { resourceType: string; resourceId: string; name: string; allocatedMinutes: number; taskCount: number }[];
  capacity: OptimizationCapacityRow[];
  durationMs: number;
}

export interface OptimizationRunView {
  runId: string;
  orgId: string;
  branchId?: string | null;
  status: string;
  algorithmName: string;
  algorithmVersion: string;
  priorityPolicy: string;
  defaultDurationMinutes: number;
  horizonDays: number;
  horizonStartUtc: string;
  horizonEndUtc: string;
  inputHash: string;
  weights: OptimizationWeights;
  appliedConstraints: string[];
  proposalPlanId?: string | null;
  proposalVersionId?: string | null;
  proposalVersionStatus?: string | null;
  proposalPlanStatus?: string | null;
  scheduledCount?: number | null;
  unscheduledCount?: number | null;
  lateCount?: number | null;
  errorCode?: string | null;
  errorMessage?: string | null;
  cancelRequested: boolean;
  createdAtUtc: string;
  startedAtUtc?: string | null;
  completedAtUtc?: string | null;
  durationMs?: number | null;
  decidedByMembershipId?: string | null;
  decidedAtUtc?: string | null;
  decisionNote?: string | null;
  publishedAtUtc?: string | null;
  publishedByMembershipId?: string | null;
  supersededByRunId?: string | null;
  rowVersion: string;
}

export interface OptimizationRunResultView {
  runId: string;
  status: string;
  errorCode?: string | null;
  errorMessage?: string | null;
  result?: OptimizationResult | null;
  proposalVersionStatus?: string | null;
  rowVersion: string;
}

export interface OptimizationRunListResponse {
  items: OptimizationRunView[];
  total: number;
}

export interface ScheduleExecutionStateView {
  taskId: string;
  taskStatus: string;
  taskStatusNote?: string | null;
  actualAssignedMembershipId?: string | null;
  actualAssignedName?: string | null;
  actualStartedAtUtc?: string | null;
  actualCompletedAtUtc?: string | null;
  isOverdue: boolean;
}

export interface ScheduleDetailView {
  run: OptimizationRunView;
  result?: OptimizationResult | null;
  isActiveSchedule: boolean;
  executionStates: ScheduleExecutionStateView[];
  priorVersions: OptimizationRunView[];
}

export interface SimulationTaskChangeView {
  taskId: string;
  caseId: string;
  caseNumber: string;
  taskTitle: string;
  changeType: string;
  before?: OptimizationAllocationView | null;
  after?: OptimizationAllocationView | null;
  afterUnscheduled?: OptimizationUnscheduledView | null;
  impact: string;
}

export interface SimulationComparisonView {
  baselineMetrics: OptimizationObjectiveMetrics;
  scenarioMetrics: OptimizationObjectiveMetrics;
  lateCountDelta: number;
  totalLatenessDelta: number;
  makespanDelta: number;
  scheduledDelta: number;
  unscheduledDelta: number;
  affectedTasks: SimulationTaskChangeView[];
  affectedCases: string[];
  displacedTaskTitles: string[];
  resourceConflicts: string[];
}

export interface SimulationResultEnvelope {
  baselineResult: OptimizationResult;
  scenarioResult: OptimizationResult;
  comparison: SimulationComparisonView;
  baselineSource: string;
}

export interface SimulationSummaryView {
  simulationId: string;
  orgId: string;
  branchId?: string | null;
  name: string;
  scenarioType: string;
  status: string;
  baseRunId?: string | null;
  inputHash: string;
  createdAtUtc: string;
  durationMs?: number | null;
  scenarioScheduledCount?: number | null;
  scenarioUnscheduledCount?: number | null;
  lateCountDelta?: number | null;
  makespanDelta?: number | null;
  rowVersion: string;
}

export interface SimulationRequestView {
  name: string;
  scenarioType: string;
  baseRunId?: string | null;
  branchId?: string | null;
  horizonDays?: number | null;
  horizonStartUtc?: string | null;
  defaultDurationMinutes?: number | null;
  priorityPolicy?: string | null;
  weights?: Partial<OptimizationWeights> | null;
  excludeEquipmentIds?: string[] | null;
  excludeWorkcellIds?: string[] | null;
  absentMembershipIds?: string[] | null;
  materialShortages?: { itemId: string; availableQuantity?: number | null }[] | null;
  additionalTasks?: SimulationVirtualTaskView[] | null;
}

export interface SimulationVirtualTaskView {
  title: string;
  estimatedMinutes: number;
  dueAtUtc?: string | null;
  priority?: string | null;
  requiredWorkcellId?: string | null;
  requiredWorkcellCategory?: string | null;
  requiredSkillId?: string | null;
  requiredEquipmentId?: string | null;
  canInterrupt?: boolean | null;
  setupMinutes?: number | null;
  cleanupMinutes?: number | null;
  materials?: { itemId: string; quantity: number; unit?: string | null; lotPolicy?: string | null }[] | null;
  caseId?: string | null;
}

export interface SimulationDetailsView {
  summary: SimulationSummaryView;
  request: SimulationRequestView;
  result?: SimulationResultEnvelope | null;
  weights: OptimizationWeights;
}

export interface PlanningTaskMaterialView {
  itemId: string;
  sku: string;
  name: string;
  unit: string;
  requiredQuantity: number;
  lotPolicy: string;
  availableQuantity: number;
  covered: boolean;
  note?: string | null;
}

export interface PlanningTaskView {
  taskId: string;
  caseId: string;
  caseNumber: string;
  title: string;
  kind: string;
  status: string;
  priority: string;
  statusNote?: string | null;
  dueDate?: string | null;
  dueAtUtc?: string | null;
  assignedMembershipId?: string | null;
  assignedName?: string | null;
  isOverdue: boolean;
  requiredSkillId?: string | null;
  requiredSkillName?: string | null;
  requiredWorkcellId?: string | null;
  requiredWorkcellName?: string | null;
  requiredWorkcellCategory?: string | null;
  requiredEquipmentId?: string | null;
  requiredEquipmentName?: string | null;
  plannedMinutes?: number | null;
  setupMinutes: number;
  cleanupMinutes: number;
  canInterrupt: boolean;
  requiresTechnician: boolean;
  routingVersionId?: string | null;
  operationKey?: string | null;
  operationName?: string | null;
  effectiveMinutes?: number | null;
  durationSource: string;
  materialRequirements: PlanningTaskMaterialView[];
  materialReadiness: string;
  blockedCode?: string | null;
}

export interface PlanningAtRiskCaseView {
  caseId: string;
  caseNumber: string;
  dueDate?: string | null;
  caseStatus: string;
  openTasks: number;
  overdueOpenTasks: number;
  scheduledLateTasks: number;
  latestPlannedEndUtc?: string | null;
  reasonCodes: string[];
}

export interface PlanningRecentChangeView {
  occurredAtUtc: string;
  caseId: string;
  caseNumber: string;
  action: string;
  detail?: string | null;
}

export interface ProductionInsightEvidenceView {
  label: string;
  value: string;
}

export interface ProductionInsightView {
  code: string;
  category: string;
  severity: string;
  condition: string;
  resourceType?: string | null;
  resourceId?: string | null;
  resourceName?: string | null;
  period: string;
  evidence: ProductionInsightEvidenceView[];
  affectedCases: string[];
  affectedTaskIds: string[];
  operationalImpact: string;
  suggestedAction?: string | null;
}

export interface PlanningOverviewView {
  orgId: string;
  branchId?: string | null;
  generatedAtUtc: string;
  businessDate: string;
  openTasks: number;
  inProgressTasks: number;
  blockedTasks: number;
  overdueOpenTasks: number;
  unassignedOpenTasks: number;
  acceptedCasesInProduction: number;
  overdueCases: number;
  dueSoonCases: number;
  pendingProposalCount: number;
  activeScheduleRunId?: string | null;
  activeSchedulePublishedAtUtc?: string | null;
  activeScheduledTasks: number;
  activeUnscheduledTasks: number;
  activeLateTasks: number;
  blockedTaskPreviews: PlanningTaskView[];
  atRiskCases: PlanningAtRiskCaseView[];
  capacity: OptimizationCapacityRow[];
  insights: ProductionInsightView[];
  recentChanges: PlanningRecentChangeView[];
}

export interface PlanningBacklogView {
  orgId: string;
  branchId?: string | null;
  generatedAtUtc: string;
  items: PlanningTaskView[];
  total: number;
}

export interface PlanningWorkcellResourceView {
  workcellId: string;
  name: string;
  code?: string | null;
  category?: string | null;
  branchId?: string | null;
  isActive: boolean;
  capacity: number;
  capacityUnit: string;
  profileNotes?: string | null;
  equipmentNames: string[];
  calendar?: CalendarView | null;
  effectiveCalendar?: CalendarView | null;
  effectiveCalendarSource: string;
  availableMinutesInWindow: number;
  plannedMinutesInWindow: number;
  reservedMinutesInWindow: number;
  actualMinutesInWindow: number;
  plannedUtilizationPercent?: number | null;
}

export interface PlanningEquipmentResourceView {
  equipmentId: string;
  name: string;
  category?: string | null;
  branchId?: string | null;
  available: boolean;
  availabilityState: string;
  availabilitySummary: string;
  workcellNames: string[];
  blockingReasons: string[];
  plannedMinutesInWindow: number;
  calendar?: CalendarView | null;
}

export interface PlanningTechnicianResourceView {
  membershipId: string;
  displayName: string;
  branchId?: string | null;
  isActive: boolean;
  skills: string[];
  hasVerifiedSkillEvidence: boolean;
  unavailableNow: boolean;
  unavailabilityReasons: string[];
  plannedMinutesInWindow: number;
  taskCountInWindow: number;
  calendar?: CalendarView | null;
}

export interface PlanningResourcesView {
  orgId: string;
  branchId?: string | null;
  generatedAtUtc: string;
  windowStartUtc: string;
  windowEndUtc: string;
  workcells: PlanningWorkcellResourceView[];
  equipment: PlanningEquipmentResourceView[];
  technicians: PlanningTechnicianResourceView[];
  calendars: CalendarView[];
  notes: string[];
}

export interface ProductionCapacityResourceRow {
  resourceId: string;
  name: string;
  resourceType: string;
  availableMinutes: number;
  plannedMinutes: number;
  reservedMinutes: number;
  actualMinutes: number;
  remainingMinutes: number;
  overloadedMinutes: number;
  plannedUtilizationPercent?: number | null;
}

export interface ProductionCapacityView {
  orgId: string;
  branchId?: string | null;
  fromUtc: string;
  toUtc: string;
  workcells: OptimizationCapacityRow[];
  technicians: ProductionCapacityResourceRow[];
  equipment: ProductionCapacityResourceRow[];
}

export interface CalendarShiftView {
  shiftId: string;
  dayOfWeek: number;
  startMinute: number;
  endMinute: number;
  breakStartMinute?: number | null;
  breakEndMinute?: number | null;
  isActive: boolean;
}

export interface CalendarExceptionView {
  exceptionId: string;
  date: string;
  kind: string;
  startMinute?: number | null;
  endMinute?: number | null;
  breakStartMinute?: number | null;
  breakEndMinute?: number | null;
  reason?: string | null;
}

export interface CalendarView {
  calendarId: string;
  branchId?: string | null;
  scopeKind: string;
  scopeId?: string | null;
  name: string;
  timeZoneId: string;
  isActive: boolean;
  shifts: CalendarShiftView[];
  exceptions: CalendarExceptionView[];
  updatedAtUtc: string;
  rowVersion: string;
}

export interface WorkcellProfileView {
  workcellId: string;
  workcellName: string;
  workcellCategory?: string | null;
  branchId?: string | null;
  isActive: boolean;
  capacity: number;
  capacityUnit: string;
  notes?: string | null;
  updatedAtUtc: string;
}

export interface ResourceUnavailabilityView {
  blockId: string;
  resourceKind: string;
  resourceId: string;
  resourceName?: string | null;
  startUtc: string;
  endUtc: string;
  reason: string;
  createdAtUtc: string;
}

export interface RoutingOperationDefinition {
  key: string;
  name: string;
  description?: string | null;
  requiredWorkcellId?: string | null;
  requiredWorkcellCategory?: string | null;
  requiredEquipmentId?: string | null;
  requiredSkillId?: string | null;
  estimatedMinutes: number;
  setupMinutes: number;
  cleanupMinutes: number;
  canInterrupt: boolean;
  requiresTechnician: boolean;
  priority?: string | null;
  qualityCheckpoint: boolean;
  predecessorKeys: string[];
  materials: { itemId: string; quantity: number; unit: string; lotPolicy: string }[];
}

export interface RoutingVersionSummaryView {
  versionId: string;
  versionNumber: number;
  status: string;
  snapshotHash: string;
  versionNotes?: string | null;
  createdAtUtc: string;
  publishedAtUtc?: string | null;
}

export interface RoutingVersionDetailsView {
  versionId: string;
  routingId: string;
  routingCode: string;
  routingName: string;
  productCategory: string;
  versionNumber: number;
  status: string;
  snapshotHash: string;
  versionNotes?: string | null;
  operations: RoutingOperationDefinition[];
  createdAtUtc: string;
  publishedAtUtc?: string | null;
}

export interface RoutingSummaryView {
  routingId: string;
  code: string;
  name: string;
  productCategory: string;
  description?: string | null;
  status: string;
  currentPublishedVersionId?: string | null;
  publishedVersionNumber?: number | null;
  draftVersionNumber?: number | null;
  versionCount: number;
  operationCount: number;
  updatedAtUtc: string;
}

export interface RoutingDetailsView {
  routingId: string;
  code: string;
  name: string;
  productCategory: string;
  description?: string | null;
  status: string;
  currentPublishedVersionId?: string | null;
  published?: RoutingVersionDetailsView | null;
  draft?: RoutingVersionDetailsView | null;
  versions: RoutingVersionSummaryView[];
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface AppliedRoutingView {
  snapshotId: string;
  caseId: string;
  routingId: string;
  routingVersionId: string;
  routingCode: string;
  routingName: string;
  productCategory: string;
  versionNumber: number;
  reused: boolean;
  taskIds: string[];
  appliedAtUtc: string;
}
