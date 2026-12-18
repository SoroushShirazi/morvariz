// Module 09: Job Costing & Profitability API projections (stable camelCase).
export interface MemberOption { membershipId: string; userName: string }
export interface CostingSettings {
  reportingCurrency: string; revenueBasis: string; targetGrossMarginPercent: number;
  lowMarginThresholdPercent: number; varianceTolerancePercent: number;
  costingEnabled: boolean; estimatesEnabled: boolean; laborCostingEnabled: boolean;
  equipmentCostingEnabled: boolean; overheadEnabled: boolean; analyticsEnabled: boolean;
  wipEnabled: boolean; requireApprovedEstimateForFinalization: boolean;
  requireProductionCompletionForFinalization: boolean; requireFinalizationApproval: boolean;
  requireOverheadAllocationForFinalization: boolean; requiredCostCategories: string[];
  materialCategoryRules: Record<string, string>; updatedAtUtc: string; rowVersion?: string | null;
}
export interface CostCategory {
  categoryId: string; code: string; name: string; description?: string | null;
  classification: string; kind: string; costBehavior: string; defaultAllocationMethod: string;
  isActive: boolean; isSystemDefault: boolean; effectiveFrom: string; effectiveTo?: string | null;
  sortOrder: number; rowVersion?: string | null;
}
export interface CostPolicy {
  policyId: string; code: string; name: string; description?: string | null; version: number;
  status: string; costingMethod: string; roundingPolicy: string; varianceThresholdPercent: number;
  requiredSourceData: string[]; changeReason?: string | null; effectiveFrom: string; effectiveTo?: string | null;
  approvedByMembershipId?: string | null; approvedByName?: string | null; approvedAtUtc?: string | null;
  submittedAtUtc?: string | null; publishedAtUtc?: string | null; createdByMembershipId: string;
  createdByName?: string | null; createdAtUtc: string; updatedAtUtc: string; rowVersion?: string | null;
}
export interface CostRate {
  rateId: string; name: string; description?: string | null; rateType: string; scopeType: string;
  resourceId?: string | null; resourceName?: string | null; workcellId?: string | null;
  costCategoryCode?: string | null; amount: number; currency: string; rateUnit: string; version: number;
  status: string; effectiveFrom: string; effectiveTo?: string | null; sourceDocument: string;
  notes?: string | null; approvedByName?: string | null; approvedAtUtc?: string | null;
  publishedAtUtc?: string | null; createdByMembershipId: string; createdByName?: string | null;
  createdAtUtc: string; updatedAtUtc: string; rowVersion?: string | null;
}
export interface ExchangeRate {
  exchangeRateId: string; fromCurrency: string; toCurrency: string; rate: number;
  effectiveDate: string; source: string; notes?: string | null; version: number; status: string;
  createdByName?: string | null; createdAtUtc: string; rowVersion?: string | null;
}
export interface CostEstimateLine {
  estimateLineId: string; categoryCode: string; categoryName: string; classification: string;
  kind: string; description: string; sourceType: string; sourceRecordId?: string | null;
  quantity: number; unit: string; unitRate?: number | null; rateSource: string;
  assumptionNote?: string | null; amount: number; missingRate: boolean;
}
export interface CostEstimateVersion {
  estimateVersionId: string; versionNumber: number; status: string; completeness: string;
  costingCurrency: string; totalDirect: number; totalIndirect: number; totalCost: number;
  totalMaterial: number; totalConsumables: number; totalLabor: number; totalEquipment: number;
  totalExternalServices: number; totalRework: number; totalScrap: number;
  totalPackagingDelivery: number; totalOverhead: number; missingInputs: string[];
  calculationSnapshotJson: string; changeReason?: string | null; submittedAtUtc?: string | null;
  approvedAtUtc?: string | null; rejectedAtUtc?: string | null; rejectionReason?: string | null;
  createdByName?: string | null; createdAtUtc: string; updatedAtUtc: string; rowVersion?: string | null;
  lines: CostEstimateLine[];
}
export interface CostEstimate {
  estimateId: string; caseId: string; caseNumber: string; title: string; currency: string;
  policyId: string; policyCode: string; policyVersion: number; status: string;
  currentVersionNumber: number; currentVersionId?: string | null; currentVersion?: CostEstimateVersion | null;
  createdByName?: string | null; createdAtUtc: string; updatedAtUtc: string; rowVersion?: string | null;
}
export interface CostEntry {
  entryId: string; caseId?: string | null; caseNumber?: string | null; productionTaskId?: string | null;
  workcenterId?: string | null; equipmentId?: string | null; equipmentName?: string | null;
  technicianMembershipId?: string | null; categoryCode: string; categoryName: string;
  classification: string; costKind: string; sourceModule: string; sourceRecordType: string;
  sourceRecordId?: string | null; sourceReference: string; description: string; quantity: number;
  unit: string; unitRate?: number | null; originalAmount: number; originalCurrency: string;
  exchangeRate?: number | null; exchangeRateId?: string | null; exchangeRateDate?: string | null;
  convertedAmount?: number | null; reportingCurrency: string; entryState: string;
  isAllocation: boolean; isAdjustment: boolean; isRework: boolean; isManual: boolean;
  reversalOfEntryId?: string | null; reversedByEntryId?: string | null;
  relatedNonconformanceId?: string | null; relatedCapaActionId?: string | null;
  effectiveDate: string; recordedAtUtc: string; recordedByName?: string | null;
  calculationSnapshotJson: string; notes?: string | null; rowVersion?: string | null;
}
export interface CostEntryPage {
  items: CostEntry[]; total: number; page: number; pageSize: number;
  reportingCurrency: string; generatedAtUtc: string;
}
export interface CostEntryHistory {
  historyId: string; entryId: string; action: string; actorName?: string | null;
  occurredAtUtc: string; reason?: string | null; detailsJson?: string | null;
}
export interface CostAdjustment {
  adjustmentId: string; caseId: string; caseNumber: string; originalEntryId?: string | null;
  description: string; amount: number; currency: string; convertedAmount?: number | null;
  exchangeRate?: number | null; reportingCurrency: string; categoryCode: string;
  categoryName: string; classification: string; costKind: string; effectiveDate: string;
  reason: string; evidenceReference: string; status: string; requestedByName?: string | null;
  requestedAtUtc: string; decidedByName?: string | null; decidedAtUtc?: string | null;
  decisionNote?: string | null; resultingEntryId?: string | null;
  resultingFinalizationId?: string | null; rowVersion?: string | null;
}
export interface LaborEntry {
  laborEntryId: string; caseId: string; caseNumber: string; taskId?: string | null;
  workcenterId?: string | null; technicianMembershipId: string; technicianName?: string | null;
  workDate: string; startAtUtc: string; endAtUtc: string; breakMinutes: number;
  durationMinutes: number; durationHours: number; laborCategory: string; isRework: boolean;
  note?: string | null; status: string; adjustmentOfLaborEntryId?: string | null;
  adjustmentReason?: string | null; costEntryId?: string | null; missingRate: boolean;
  rejectionReason?: string | null; approvedByName?: string | null; approvedAtUtc?: string | null;
  createdAtUtc: string; rowVersion?: string | null;
}
export interface EquipmentUsage {
  usageId: string; caseId: string; caseNumber: string; equipmentId: string;
  equipmentName?: string | null; workDate: string; startedAtUtc: string; endedAtUtc: string;
  setupMinutes: number; runtimeMinutes: number; billableMinutes: number; note?: string | null;
  status: string; adjustmentOfUsageId?: string | null; costEntryId?: string | null;
  missingRate: boolean; rejectionReason?: string | null; approvedByName?: string | null;
  createdAtUtc: string; rowVersion?: string | null;
}
export interface SharedBatchAllocation {
  allocationId: string; caseId: string; caseNumber: string; quantity: number;
  runtimeMinutes?: number | null; shareFactor?: number | null; allocatedCost?: number | null;
  costEntryId?: string | null;
}
export interface SharedBatch {
  batchId: string; equipmentId: string; equipmentName?: string | null; workDate: string;
  startedAtUtc: string; endedAtUtc: string; setupMinutes: number; runtimeMinutes: number;
  billableMinutes: number; totalQuantity: number; allocationMethod: string; note?: string | null;
  status: string; missingRate: boolean; approvedByName?: string | null;
  allocations: SharedBatchAllocation[]; createdAtUtc: string; rowVersion?: string | null;
}
export interface OverheadPolicy {
  policyId: string; code: string; name: string; description?: string | null; categoryId: string;
  categoryCode: string; categoryName: string; classification: string; allocationMethod: string;
  rate?: number | null; formulaJson?: string | null; currency: string; sourceDocument: string;
  effectiveFrom: string; effectiveTo?: string | null; version: number; status: string;
  approvedByName?: string | null; createdAtUtc: string; rowVersion?: string | null;
}
export interface OverheadAllocation {
  allocationId: string; policyId: string; policyVersion: number; runKey: string; caseId?: string | null;
  caseNumber?: string | null; periodStart: string; periodEnd: string; categoryCode: string;
  allocationMethod: string; sourceExpenseAmount: number; sourceReference: string;
  basisTotal: number; basisValue: number; totalPool: number; allocatedAmount: number;
  currency: string; status: string; costEntryId?: string | null; createdAtUtc: string;
  rowVersion?: string | null;
}
export interface OverheadAllocationRun {
  policyId: string; policyCode: string; policyVersion: number; periodStart: string; periodEnd: string;
  runKey: string; totalPool: number; totalAllocated?: number; currency: string;
  allocations: OverheadAllocation[];
}
export interface Requirement { code: string; passed: boolean; message: string; }
export interface Readiness {
  caseId: string; caseNumber: string; costingStatus: string; ready: boolean;
  requirements: Requirement[]; warnings: string[]; verifiedActualCost: number;
  reportingCurrency: string; verifiedEntryCount: number; provisionalEntryCount: number;
  unconvertedEntryCount: number; activeFinalizationStatus?: string | null;
  activeFinalizationVersion?: number | null; finalizedCost?: number | null;
  estimatedCost?: number | null;
}
export interface FinalizationView {
  finalizationId: string; caseId: string; caseNumber: string; version: number; status: string;
  reportingCurrency: string; revenueBasis: string; totalCost: number; directCost: number;
  indirectCost: number; revenueAmount: number; grossProfit?: number | null;
  grossMarginPercent?: number | null; variableCost?: number | null; contributionMargin?: number | null;
  completeness: string; outstandingExclusions?: string | null; costEntryIds: string[];
  componentBreakdown: Record<string, number>; snapshotJson: string;
  supersedesFinalizationId?: string | null; requestedByName?: string | null;
  requestedAtUtc: string; decidedByName?: string | null; decidedAtUtc?: string | null;
  decisionNote?: string | null; reopenedByName?: string | null; reopenedAtUtc?: string | null;
  reopenReason?: string | null; rowVersion?: string | null;
}
export interface ReconciliationFinding {
  code: string; severity: string; message: string; entryId?: string | null;
  sourceReference?: string | null;
}
export interface ReconciliationView {
  reconciliationId: string; caseId: string; caseNumber: string; finalizationId?: string | null;
  overallStatus: string; findings: ReconciliationFinding[]; checkedByName?: string | null;
  checkedAtUtc: string;
}
export interface VarianceView {
  outcome: string; estimatedCost?: number | null; actualCost?: number | null;
  absoluteVariance?: number | null; percentageVariance?: number | null;
  tolerancePercent?: number | null; reportingCurrency: string; explanation: string;
  drivers: string[]; estimateAvailable: boolean; actualAvailable: boolean;
  estimateCompleteness: string; actualIncludesProvisional: boolean;
  actualIncludesUnconverted: boolean;
}
export interface ProfitabilityView {
  caseId: string; caseNumber: string; revenueBasis: string; basis: string;
  reportingCurrency: string; revenueAvailable: boolean; revenueAmount?: number | null;
  invoicedAmount?: number | null; approvedSellingAmount?: number | null;
  paidAmount?: number | null; outstandingAmount?: number | null;
  comparableCost?: number | null; grossProfit?: number | null;
  grossMarginPercent?: number | null; variableCost?: number | null;
  contributionMargin?: number | null; targetGrossMarginPercent: number;
  lowMarginThresholdPercent: number; marginCategory: string;
  unavailableReason?: string | null; warnings: string[]; costBasisLabel?: string | null;
  finalized: boolean;
}
export interface BreakdownRow {
  classification: string; kind: string; categoryCode: string; categoryName: string;
  verifiedCost: number; provisionalOriginalAmount: number; entryCount: number;
  sharePercent: number;
}
export interface CostIssue {
  issueId: string; caseId?: string | null; caseNumber?: string | null; sourceModule: string;
  sourceRecordType: string; sourceRecordId?: string | null; category: string;
  description: string; status: string; detectedAtUtc: string; resolvedAtUtc?: string | null;
  snapshotJson: string;
}
export interface JobDetail {
  caseId: string; caseNumber: string; clinicId: string; clinicName: string;
  branchId?: string | null; caseStatus: string; dueDate?: string | null;
  acceptedAtUtc?: string | null; costingStatus: string; reportingCurrency: string;
  revenueBasis: string; lines: { caseLineId: string; itemName?: string | null; category: string; tooth: string; shade: string; quantity: number; snapshotUnitPrice?: number | null; snapshotCurrency?: string | null; status: string }[];
  approvedEstimate?: CostEstimate | null; latestEstimate?: CostEstimate | null;
  entries: CostEntry[]; breakdown: BreakdownRow[]; verifiedActualCost: number;
  provisionalAmount: number; unconvertedEntryCount: number; variance: VarianceView;
  profitability: ProfitabilityView; readiness: Readiness;
  activeFinalization?: FinalizationView | null; finalizations: FinalizationView[];
  openIssues: CostIssue[]; warnings: string[]; generatedAtUtc: string;
}
export interface JobListItem {
  caseId: string; caseNumber: string; clinicId: string; clinicName: string;
  branchId?: string | null; caseStatus: string; productName: string;
  productCategory?: string | null; quantity: number; costingStatus: string;
  reportingCurrency: string; hasApprovedEstimate: boolean; estimatedCost?: number | null;
  verifiedActualCost: number; finalizedCost?: number | null;
  costVarianceAmount?: number | null; costVariancePercent?: number | null;
  varianceOutcome: string; revenueBasis: string; revenueAmount?: number | null;
  paidAmount?: number | null; outstandingAmount?: number | null;
  grossProfit?: number | null; grossMarginPercent?: number | null;
  marginCategory: string; profitabilityBasis: string; provisional: boolean;
  openIssues: number; entryCount: number; activeFinalizationVersion?: number | null;
  activeFinalizationStatus?: string | null; lastCostUpdateUtc: string;
  reworkCost?: number | null; activeFinalizationId?: string | null;
}
export interface JobPage {
  items: JobListItem[]; total: number; page: number; pageSize: number;
  reportingCurrency: string; revenueBasis: string; generatedAtUtc: string;
}
export interface CostingOverview {
  reportingCurrency: string; revenueBasis: string; targetGrossMarginPercent: number;
  lowMarginThresholdPercent: number; activeJobs: number; jobsWithApprovedEstimate: number;
  jobsAwaitingFinalization: number; finalizedJobs: number; totalEstimatedCost: number;
  totalVerifiedActualCost: number; totalFinalizedCost: number; wipCost: number;
  totalRevenue: number; grossMarginPercent?: number | null; lossMakingJobs: number;
  belowTargetJobs: number; jobsWithUnavailableMargin: number; provisionalEntryCount: number;
  unconvertedEntryCount: number; openDataIssues: number; reworkCost: number; scrapCost: number;
  totalCostVarianceAmount?: number | null; totalCostVariancePercent?: number | null;
  finalizationQueue: JobListItem[]; lossMakingJobsList: JobListItem[];
  highVarianceJobs: JobListItem[]; costDrivers: BreakdownRow[]; definitions: string[];
  generatedAtUtc: string;
}
export interface WipRow {
  caseId: string; caseNumber: string; clinicName: string; productName: string;
  status: string; wipState: string; accumulatedActualCost: number; provisionalCost: number;
  estimatedCost?: number | null; reservedInventoryValue?: number | null;
  plannedFutureCost?: number | null; reportingCurrency: string; entryCount: number;
  lastCostUpdateUtc: string; classification: string;
}
export interface WipOverview {
  reportingCurrency: string; includedJobs: number; totalWipCost: number;
  totalProvisionalCost: number; items: WipRow[]; definitions: string[]; generatedAtUtc: string;
}
export interface ProfitabilityOverview {
  reportingCurrency: string; revenueBasis: string; targetGrossMarginPercent: number;
  lowMarginThresholdPercent: number; totalEstimatedCost: number; totalVerifiedActualCost: number;
  totalFinalizedCost: number; wipCost: number; totalRevenue: number;
  grossProfit?: number | null; grossMarginPercent?: number | null; finalizedJobs: number;
  preliminaryJobs: number; jobsWithUnavailableMargin: number; lossMakingJobs: number;
  belowTargetJobs: number; totalInvoiced: number; totalPaid: number; totalOutstanding: number;
  reworkCost: number; definitions: string[]; generatedAtUtc: string;
}
export interface ClinicProfitabilityRow {
  clinicId: string; clinicName: string; casesCount: number; finalizedCases: number;
  revenue: number; comparableCost: number; grossProfit?: number | null;
  grossMarginPercent?: number | null; reworkCost: number; paidAmount: number;
  outstandingAmount: number; averageOrderValue?: number | null; marginCategory: string;
  unavailableCases: number;
}
export interface ProductProfitabilityRow {
  productCode: string; productName: string; productCategory: string; casesCount: number;
  units: number; revenue: number; comparableCost: number; grossProfit?: number | null;
  grossMarginPercent?: number | null; estimatedCost: number; actualCost: number;
  costVariancePercent?: number | null; reworkCost: number; marginCategory: string;
  unavailableCases: number;
}
export interface WorkcenterProfitabilityRow {
  workcenterId?: string | null; workcenterName: string; casesCount: number;
  recordedCostEntries: number; laborCost: number; equipmentCost: number;
  materialAndReworkCost: number; directCost: number; laborHours?: number | null;
  machineHours?: number | null; reworkCost: number; operationsRecorded: number; notes: string;
}
export interface ReportPayload<T> {
  reportingCurrency: string; revenueBasis: string; targetGrossMarginPercent: number;
  rows: T[]; definitions: string[]; generatedAtUtc: string;
}
export interface VarianceAnalytics {
  reportingCurrency: string; totalEstimatedCost: number; totalActualCost: number;
  totalVariance: number; totalVariancePercent?: number | null;
  byOutcome: Record<string, number>; byCategory: { categoryCode: string; categoryName: string; estimatedCost: number; actualCost: number; variance: number; variancePercent?: number | null }[];
  worstOverruns: { caseId: string; caseNumber: string; outcome: string; estimatedCost?: number | null; actualCost?: number | null; absoluteVariance?: number | null; percentageVariance?: number | null; reportingCurrency: string; drivers: string[] }[];
  definitions: string[]; generatedAtUtc: string;
}
export interface CostTrends {
  reportingCurrency: string; revenueBasis: string;
  points: { period: string; jobsCount: number; estimatedCost: number; actualCost: number; finalizedCost: number; revenue: number; grossMarginPercent?: number | null; reworkCost: number }[];
  definitions: string[]; generatedAtUtc: string;
}
export interface ReworkAnalytics {
  reportingCurrency: string; totalReworkCost: number; totalScrapCost: number;
  totalVerifiedActualCost: number; reworkSharePercent?: number | null;
  rows: { caseId?: string | null; caseNumber?: string | null; nonconformanceId?: string | null; capaActionId?: string | null; sourceModule: string; categoryCode: string; description: string; amount: number; currency: string; isScrap: boolean; recordedAtUtc: string }[];
  byCategory: Record<string, number>; definitions: string[]; generatedAtUtc: string;
}
export interface EstimationAccuracy {
  jobsWithApprovedEstimate: number; jobsWithVerifiedActual: number; comparableJobs: number;
  averageVariancePercent?: number | null; averageAbsoluteVariancePercent?: number | null;
  tolerancePercent: number; withinToleranceCount: number; outsideToleranceCount: number;
  byProduct: { productCode: string; productName: string; comparableJobs: number; averageVariancePercent?: number | null; averageAbsoluteVariancePercent?: number | null; withinTolerance: number }[];
  definitions: string[]; generatedAtUtc: string;
}
export interface PricingIntelligence {
  reportingCurrency: string; revenueBasis: string; targetGrossMarginPercent: number;
  products: { productCode: string; productName: string; productCategory: string; casesWithEstimate: number; averageEstimatedCost?: number | null; averageActualCost?: number | null; costVariationPercent?: number | null; currentSellingPrice?: number | null; currency: string; marginAtCurrentPricePercent?: number | null; indicativePriceAtTargetMargin?: number | null; actualHistoricalMarginPercent?: number | null; alerts: string[] }[];
  definitions: string[]; generatedAtUtc: string;
}
export interface MaintenanceIssue { issueId: string; caseId?: string | null; caseNumber?: string | null; sourceModule: string; sourceRecordType: string; category: string; description: string; status: string; detectedAtUtc: string; resolvedAtUtc?: string | null; }
