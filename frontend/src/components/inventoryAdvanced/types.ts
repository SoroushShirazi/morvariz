// Module 10: Advanced Inventory & Traceability API projections (camelCase JSON).

export interface PageResult<T> { items: T[]; total: number }

export interface InventorySettings {
  advancedInventoryEnabled: boolean; requireBatchTracking: boolean; requireExpiryTracking: boolean;
  defaultSelectionPolicy: string; expiryWarningDays: number; expirySafetyBufferDays: number;
  requireIncomingInspection: boolean; autoQuarantineOnStorageDeviation: boolean;
  allowPartialReservations: boolean; requireAdjustmentApproval: boolean;
  valuationPolicy: string; valuationCurrency: string; recallEnabled: boolean;
  replenishmentEnabled: boolean; updatedAtUtc: string; rowVersion?: string | null;
}

export interface Warehouse {
  warehouseId: string; code: string; name: string; description?: string | null;
  locationReference?: string | null; status: string; timeZone?: string | null;
  defaultStoragePolicy?: string | null; managerMembershipId?: string | null;
  managerName?: string | null; branchId?: string | null; locationCount: number;
  explicitMembershipOnly: boolean; createdAtUtc: string; updatedAtUtc: string;
  rowVersion?: string | null;
}

export interface WarehouseMember {
  warehouseId: string; membershipId: string; memberName?: string | null; assignedAtUtc: string;
}

export interface LocationProfile {
  locationId: string; warehouseId?: string | null; locationName: string; locationCode?: string | null;
  locationType: string; isQuarantine: boolean; isActive: boolean; allowedCategoriesJson?: string | null;
  tempMinC?: number | null; tempMaxC?: number | null; humidityMinPct?: number | null;
  humidityMaxPct?: number | null; lightRestricted: boolean; moistureProtected: boolean;
  capacityQuantity?: number | null; capacityUnit?: string | null; notes?: string | null;
  rowVersion?: string | null;
}

export interface ItemProfile {
  itemId: string; sku: string; name: string; category: string; unit: string;
  trackingMode: string; itemStatus: string; requiresExpiry: boolean; requiresInspection: boolean;
  reorderThreshold?: number | null; classification: string; purchaseUnit?: string | null;
  issueUnit?: string | null; minStock?: number | null; maxStock?: number | null;
  reorderPoint?: number | null; safetyStock?: number | null; leadTimeDays?: number | null;
  preferredWarehouseId?: string | null; preferredLocationId?: string | null;
  tempMinC?: number | null; tempMaxC?: number | null; humidityMinPct?: number | null;
  humidityMaxPct?: number | null; lightSensitive: boolean; moistureProtected: boolean;
  containerRequirement?: string | null; specialHandling?: string | null;
  manufacturerStorageInstructions?: string | null; storageSourceDocument?: string | null;
  returnPolicy: string; reservationPolicy?: string | null; openedShelfLifeDays?: number | null;
  requiresOpenedExpiry: boolean; policyVersion: number; isActive: boolean; notes?: string | null;
  updatedAtUtc: string; rowVersion?: string | null;
}

export interface ItemVariant {
  variantId: string; itemId: string; code: string; name: string; manufacturer?: string | null;
  model?: string | null; shade?: string | null; diameter?: string | null;
  thickness?: string | null; attributesJson?: string | null; isActive: boolean;
  createdAtUtc: string; rowVersion?: string | null;
}

export interface UnitDefinition {
  unitId: string; code: string; name: string; dimension: string; precision: number;
  symbol: string; isActive: boolean; isSystemDefault: boolean;
}

export interface GoodsReceiptLineInput {
  itemId: string; variantId?: string | null; quantity: number; unit?: string | null;
  lotNumber?: string | null; supplierLot?: string | null; manufacturerLot?: string | null;
  manufactureDate?: string | null; expiryDate?: string | null; unitCost?: number | null;
  currency?: string | null; destinationLocationId?: string | null;
  incomingInspectionRequired?: boolean | null; notes?: string | null;
}

export interface GoodsReceiptLine {
  lineId: string; lineNumber: number; itemId: string; itemSku: string; itemName: string;
  unit: string; variantId?: string | null; quantity: number; receivedQuantity: number;
  acceptedQuantity: number; rejectedQuantity: number; baseQuantity: number;
  lotNumber?: string | null; supplierLot?: string | null; manufacturerLot?: string | null;
  manufactureDate?: string | null; expiryDate?: string | null; unitCost?: number | null;
  currency?: string | null; destinationLocationId?: string | null;
  incomingInspectionRequired: boolean; inspectionState: string; lotId?: string | null;
  lotStatus?: string | null; inspectionReference?: string | null; notes?: string | null;
}

export interface GoodsReceipt {
  receiptId: string; reference: string; sourceType: string; sourceReference?: string | null;
  supplierId?: string | null; supplierReference?: string | null; deliveryReference?: string | null;
  warehouseId?: string | null; locationId: string; locationName: string; receiptDate: string;
  status: string; notes?: string | null; createdAtUtc: string; createdByName?: string | null;
  submittedAtUtc?: string | null; receivedAtUtc?: string | null; approvedAtUtc?: string | null;
  lines: GoodsReceiptLine[]; rowVersion?: string | null;
}

export interface LotLocationAvailability {
  locationId: string; locationName: string; warehouseId?: string | null; onHand: number;
  reserved: number; quarantined: number; available: number; isQuarantineLocation: boolean;
}

export interface GenealogyLink {
  genealogyId: string; relationType: string; parentLotId: string; childLotId: string;
  quantity: number; unit: string; note?: string | null; createdAtUtc: string;
}

export interface AdvancedLot {
  lotId: string; itemId: string; itemSku: string; itemName: string; itemUnit: string;
  lotNumber: string; supplierLot?: string | null; manufacturerLot?: string | null;
  supplierId?: string | null; purchaseOrderId?: string | null; variantId?: string | null;
  parentLotId?: string | null; sourceReceiptLineId?: string | null; status: string;
  inspectionRequired: boolean; manufactureDate?: string | null; expiryDate?: string | null;
  usableUntilDate?: string | null; effectiveExpiryDate?: string | null; isExpired: boolean;
  expiringSoon: boolean; expiryUnknown: boolean; receivedAtUtc: string;
  openedAtUtc?: string | null; openedByMembershipId?: string | null;
  postOpeningExpiryDays?: number | null; openedPolicyNote?: string | null;
  onHand: number; reserved: number; quarantined: number; available: number;
  hasActiveQualityHold: boolean; traceabilityStatus: string;
  locations: LotLocationAvailability[]; genealogy: GenealogyLink[]; notes?: string | null;
  rowVersion?: string | null;
}

export interface Quarantine {
  quarantineId: string; itemId: string; itemSku: string; itemName: string;
  lotId?: string | null; lotNumber?: string | null; locationId: string; locationName: string;
  quantity: number; baseQuantity: number; unit: string; reasonCategory: string; reason: string;
  sourceEventType: string; sourceReference?: string | null; status: string;
  qualityHoldId?: string | null; createdAtUtc: string; createdByName?: string | null;
  reviewedAtUtc?: string | null; reviewedByName?: string | null; decisionNote?: string | null;
  rowVersion?: string | null;
}

export interface SelectionCandidate {
  lotId: string; lotNumber: string; locationId: string; locationName: string;
  warehouseId?: string | null; onHand: number; reserved: number; quarantined: number;
  available: number; allocatable: number; allocated?: number | null;
  selectionReason?: string | null; expiryDate?: string | null; usableUntilDate?: string | null;
}

export interface ExcludedBatch {
  lotId?: string | null; lotNumber?: string | null; locationId: string;
  locationName?: string | null; reason: string;
}

export interface AvailabilityEvaluation {
  itemId: string; itemSku: string; itemName: string; unit: string;
  requiredBaseQuantity: number; onHand: number; reserved: number; quarantined: number;
  eligibleAvailable: number; shortage: number; policy: string; canFulfil: boolean;
  eligible: SelectionCandidate[]; excluded: ExcludedBatch[]; notes: string[];
  generatedAtUtc: string;
}

export interface ReservationAllocation {
  allocationId: string; reservationId: string; lotId?: string | null; lotNumber?: string | null;
  locationId: string; locationName: string; quantity: number; unit: string;
  appliedPolicy: string; selectionReason: string; reservationStatus: string;
  remainingQuantity: number; createdAtUtc: string;
}

export interface ReservationRequest {
  reservationRequestId: string; reference: string; itemId: string; itemSku: string;
  itemName: string; requiredQuantity: number; unit: string; baseQuantity: number;
  allocatedQuantity: number; shortageQuantity: number; caseId?: string | null;
  caseNumber?: string | null; taskId?: string | null; warehouseId?: string | null;
  requiredAtUtc?: string | null; selectionPolicy: string; status: string;
  effectiveStatus: string; note?: string | null; createdAtUtc: string;
  closedAtUtc?: string | null; allocations: ReservationAllocation[];
  rowVersion?: string | null;
}

export interface StockTransfer {
  transferId: string; reference: string; sourceWarehouseId?: string | null;
  sourceLocationId: string; sourceLocationName: string;
  destinationWarehouseId?: string | null; destinationLocationId: string;
  destinationLocationName: string; itemId: string; itemSku: string; itemName: string;
  lotId?: string | null; lotNumber?: string | null; quantity: number;
  receivedQuantity: number; unit: string; status: string; discrepancyNote?: string | null;
  notes?: string | null; requestedAtUtc: string; requestedByName?: string | null;
  approvedAtUtc?: string | null; approvedByName?: string | null;
  dispatchedAtUtc?: string | null; dispatchedByName?: string | null;
  receivedAtUtc?: string | null; receivedByName?: string | null; rowVersion?: string | null;
}

export interface StockAdjustment {
  adjustmentId: string; reference: string; itemId: string; itemSku: string; itemName: string;
  lotId?: string | null; lotNumber?: string | null; locationId: string; locationName: string;
  previousQuantity: number; newQuantity: number; quantityDifference: number; unit: string;
  reasonCategory: string; reason: string; evidenceReference?: string | null; status: string;
  requestedAtUtc: string; requestedByName?: string | null; approvedAtUtc?: string | null;
  approvedByName?: string | null; decisionNote?: string | null;
  postedAtUtc?: string | null; postedByName?: string | null; movementId?: string | null;
  rowVersion?: string | null;
}

export interface StorageReading {
  readingId: string; locationId: string; locationName: string; measurementType: string;
  value: number; unit: string; recordedAtUtc: string; source: string; alertState: string;
  deviationId?: string | null; notes?: string | null; recordedByName?: string | null;
}

export interface StorageDeviation {
  deviationId: string; locationId: string; locationName: string; readingId?: string | null;
  measurementType: string; observedValue: number; unit: string; allowedMin?: number | null;
  allowedMax?: number | null; detectedAtUtc: string; status: string;
  affectedLotsJson?: string | null; evaluatedAtUtc?: string | null;
  evaluatedByName?: string | null; resolutionNote?: string | null; rowVersion?: string | null;
}

export interface RecallAction {
  actionId: string; actionType: string; status: string; targetReference?: string | null;
  detailsJson?: string | null; performedAtUtc: string; performedByName?: string | null;
}

export interface RecallCase {
  caseId: string; caseNumber: string; caseStatus: string; confidence: string;
  evidence: string;
}

export interface RecallImpact {
  recallId: string; reference: string; lotId: string; lotNumber: string;
  manufacturerLot?: string | null; itemId: string; itemSku: string; itemName: string;
  unit: string; traceabilityStatus: string; onHand: number; reserved: number;
  quarantined: number; available: number; issuedOutstanding: number; consumed: number;
  returned: number; wasted: number; disposed: number;
  stock: { locationId: string; locationName: string; quantity: number; reserved: number; available: number }[];
  issues: { issueId: string; caseId: string; caseNumber?: string | null; taskId?: string | null; lotNumber?: string | null; issuedQuantity: number; consumedQuantity: number; returnedQuantity: number; wastedQuantity: number; remainingQuantity: number; status: string; issuedAtUtc: string; reference?: string | null }[];
  confirmedCases: RecallCase[]; potentialCases: RecallCase[];
  activeReservationIds: string[]; unresolvedGaps: string[]; notes: string[];
  generatedAtUtc: string;
}

export interface BatchRecall {
  recallId: string; reference: string; actionType: string; lotId: string;
  lotNumber: string; manufacturerLot?: string | null; itemId: string; itemSku: string;
  itemName: string; sourceType: string; sourceReference?: string | null; reason: string;
  severity: string; status: string; requiredContainment?: string | null;
  linkedCapaActionId?: string | null; linkedNonconformanceId?: string | null;
  impactJson?: string | null; impactGeneratedAtUtc?: string | null;
  initiatedAtUtc: string; initiatedByName?: string | null; reviewedAtUtc?: string | null;
  reviewedByName?: string | null; reviewedNote?: string | null;
  closedAtUtc?: string | null; closedByName?: string | null; closureNote?: string | null;
  actions: RecallAction[]; rowVersion?: string | null;
}

export interface TraceMovement {
  movementId: string; type: string; quantity: number; unit: string;
  locationId?: string | null; locationName?: string | null; lotId?: string | null;
  lotNumber?: string | null; caseId?: string | null; caseNumber?: string | null;
  taskId?: string | null; reservationId?: string | null; unitCost?: number | null;
  currency?: string | null; reference?: string | null; reason?: string | null;
  createdAtUtc: string;
}

export interface TraceIssue {
  issueId: string; itemId: string; itemSku: string; itemName: string;
  lotId?: string | null; lotNumber?: string | null; locationId: string;
  locationName: string; caseId?: string | null; caseNumber?: string | null;
  taskId?: string | null; quantity: number; unit: string; consumedQuantity: number;
  returnedQuantity: number; wastedQuantity: number; remainingQuantity: number;
  status: string; issuedAtUtc: string; reference?: string | null; notes?: string | null;
}

export interface TraceDisposition {
  transactionId: string; issueId: string; kind: string; quantity: number; unit: string;
  reason: string; movementId?: string | null; destinationLocationId?: string | null;
  destinationLocationName?: string | null; createdAtUtc: string;
}

export interface BatchTrace {
  lot: AdvancedLot; traceabilityStatus: string; movements: TraceMovement[];
  issues: TraceIssue[]; dispositions: TraceDisposition[]; cases: RecallCase[];
  taskIds: string[]; genealogy: GenealogyLink[]; gaps: string[]; notes: string[];
  generatedAtUtc: string;
}

export interface CaseTraceMaterial {
  itemId: string; itemSku: string; itemName: string; lotId?: string | null;
  lotNumber?: string | null; manufacturerLot?: string | null; supplierLot?: string | null;
  receiptLineId?: string | null; receiptId?: string | null; receiptReference?: string | null;
  expiryDate?: string | null; usableUntilDate?: string | null; lotStatus?: string | null;
  issuedQuantity: number; consumedQuantity: number; returnedQuantity: number;
  wastedQuantity: number; remainingQuantity: number; movementReference?: string | null;
  qualityState?: string | null; traceabilityStatus: string; legacyUntracked: boolean;
  gaps: string[];
}

export interface CaseTrace {
  caseId: string; caseNumber: string; caseStatus: string; clinicId?: string | null;
  issues: TraceIssue[]; materials: CaseTraceMaterial[]; movements: TraceMovement[];
  dispatches: { dispatchId: string; dispatchNumber: string; status: string; carrier?: string | null; trackingNumber?: string | null; dispatchedAtUtc?: string | null }[];
  traceabilityStatus: string; gaps: string[]; notes: string[]; generatedAtUtc: string;
}

export interface ManufacturerLotTrace {
  manufacturerLot: string; lots: AdvancedLot[]; cases: RecallCase[];
  issues: TraceIssue[]; traceabilityStatus: string; gaps: string[]; notes: string[];
  generatedAtUtc: string;
}

export interface ReceiptTrace {
  receiptId: string; reference: string; status: string; sourceType: string;
  sourceReference?: string | null; supplierReference?: string | null;
  receivedAtUtc?: string | null; batches: BatchTrace[]; traceabilityStatus: string;
  gaps: string[]; notes: string[]; generatedAtUtc: string;
}

export interface InventoryOverview {
  reportingCurrency: string; activeMaterials: number; stockItems: number;
  lotTrackedItems: number; warehouseCount: number; locationCount: number;
  onHandUnits: number; reservedUnits: number; availableUnits: number;
  awaitingInspectionUnits: number; quarantinedUnits: number; expiredUnits: number;
  expiringSoonLots: number; expiredLots: number; quarantinedLots: number;
  openReceipts: number; activeTransfers: number; pendingCounts: number;
  activeReservations: number; openQuarantines: number; openRecalls: number;
  openStorageDeviations: number; lowStockItems: number; unvaluedStockItems: number;
  totalInventoryValue?: number | null; valuationStatus: string; valuationPolicy: string;
  recentMovements: TraceMovement[]; notes: string[]; generatedAtUtc: string;
}

export interface ValuationLine {
  itemId: string; itemSku: string; itemName: string; lotId?: string | null;
  lotNumber?: string | null; locationId: string; locationName: string;
  quantity: number; unitCost?: number | null; value?: number | null;
  currency?: string | null; costSource?: string | null; movementId?: string | null;
  effectiveDate?: string | null; valued: boolean; limitation?: string | null;
}

export interface Valuation {
  reportingCurrency: string; valuationPolicy: string; totalOnHandQuantity: number;
  valuedQuantity: number; unvaluedQuantity: number; totalValue?: number | null;
  status: string; lines: ValuationLine[]; definitions: string[];
  generatedAtUtc: string;
}

export interface KeyCount {
  key: string; label: string; quantity: number; count: number; value?: number | null;
}

export interface InventoryAnalytics {
  reportingCurrency: string; totalMovements: number; movementsByType: KeyCount[];
  consumptionByItem: KeyCount[]; wasteByItem: KeyCount[];
  totalConsumedQuantity: number; totalWastedQuantity: number;
  consumptionValue?: number | null;
  turnover: { period: string; receiptCount: number; issueCount: number; receiptQuantity: number; issueQuantity: number; consumedQuantity: number; wastedQuantity: number; closingOnHand: number }[];
  expiryRisk: { lotId: string; lotNumber: string; itemSku: string; itemName: string; onHand: number; effectiveExpiryDate?: string | null; daysToExpiry?: number | null; status: string }[];
  traceabilityCompleteness: { status: string; lotCount: number; onHandQuantity: number; notes: string[] }[];
  definitions: string[]; generatedAtUtc: string;
}

export interface ReplenishmentSuggestion {
  itemId: string; itemSku: string; itemName: string; unit: string;
  preferredWarehouseId?: string | null; preferredLocationId?: string | null;
  onHand: number; reserved: number; quarantined: number; available: number;
  reorderPoint?: number | null; minStock?: number | null; maxStock?: number | null;
  safetyStock?: number | null; leadTimeDays?: number | null; forecastDemand: number;
  expectedIncoming: number; suggestedReplenishment: number; expiringQuantity?: number | null;
  historicalConsumption: number; alertCount: number; status: string;
  reasons: string[]; notes: string[];
}

export interface Replenishment {
  reportingCurrency: string; suggestions: ReplenishmentSuggestion[];
  allItems: ReplenishmentSuggestion[]; definitions: string[]; generatedAtUtc: string;
}

export interface ReconciliationCheck {
  code: string; title: string; status: string; issueCount: number; detail: string;
}

export interface ReconciliationFinding {
  code: string; severity: string; message: string; itemId?: string | null;
  locationId?: string | null; lotId?: string | null; movementId?: string | null;
  reference?: string | null;
}

export interface InventoryReconciliation {
  overallStatus: string; checkedAtUtc: string; checks: ReconciliationCheck[];
  findings: ReconciliationFinding[]; notes: string[];
}

export interface MaintenanceResult {
  expiringNotified: number; expiredMarked: number; replenishmentAlerts: number;
  reconciliationStatus: string; reconciliationFindings: number; scannedAtUtc: string;
  messages: string[];
}
