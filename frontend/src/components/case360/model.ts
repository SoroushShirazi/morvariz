// Module 04: Case 360 workspace contracts + pure presentation helpers.
// Mirrors the read-only composition API 1:1; every helper is pure and testable.

import { tx } from '../../i18n/lang';
import type { Dict, Lang } from '../../i18n/strings';
import { auditActionLabel } from '../../i18n/eventLabels';

export type Tone = 'ok' | 'warn' | 'err' | 'info' | 'mute' | 'craft';
export type Case360Mode = 'staff' | 'portal';

export type SectionStatus = 'Available' | 'Forbidden' | 'Unavailable' | (string & {});

export interface CaseWorkspaceSection<T> {
  status: SectionStatus;
  data: T | null;
  errorCode?: string | null;
}

export type AvailableSection<T> = CaseWorkspaceSection<T> & { data: T };

export type CaseWorkspaceSectionState = 'available' | 'forbidden' | 'unavailable';

export interface CaseWorkspaceHeader {
  caseId: string;
  caseNumber: string;
  displayTitle: string;
  clinicId: string;
  clinicName: string;
  dentistName?: string | null;
  patientRef: string;
  status: string;
  customerStatus?: string | null;
  statusDescriptionKey?: string | null;
  priority: string;
  dueDate?: string | null;
  assignedMembershipId?: string | null;
  assignedName?: string | null;
  branchId?: string | null;
  branchName?: string | null;
  numberingSystem: string;
  lineCount: number;
  revisionCount?: number | null;
  categories: string[];
  currentPrescriptionReference?: string | null;
  currentPrescriptionVersion?: number | null;
  currentPrescriptionRevision?: number | null;
  createdAtUtc: string;
  submittedAtUtc?: string | null;
  decidedAtUtc?: string | null;
  lastActivityAtUtc?: string | null;
}

export interface CaseWorkspaceMilestone {
  code: string;
  state: string;
  reopened: boolean;
  completedAtUtc?: string | null;
  source?: string | null;
  sequence: number;
}

export interface CaseWorkspaceOverview {
  stage: string;
  dueState: string;
  attentionCount: number;
  primaryAttentionCode?: string | null;
  customerStatus?: string | null;
  customerActionRequired: boolean;
  milestones?: CaseWorkspaceMilestone[] | null;
}

export interface CaseWorkspaceHighlight {
  binding: string;
  label: string;
  displayValue: string;
}

export interface CaseWorkspaceRevisionRef {
  submissionId: string;
  revisionNumber: number;
  templateVersionNumber: number;
  status: string;
  submittedAtUtc: string;
  isCurrent: boolean;
}

export interface CaseWorkspacePrescriptionSummary {
  latestSubmissionId?: string | null;
  parentSubmissionId?: string | null;
  revisionNumber?: number | null;
  templateVersionNumber?: number | null;
  templateCode?: string | null;
  templateName?: string | null;
  productCategory?: string | null;
  templateVersionStatus?: string | null;
  patientRef?: string | null;
  priority?: string | null;
  dueDate?: string | null;
  submittedAtUtc?: string | null;
  submissionStatus?: string | null;
  teeth: string[];
  highlights: CaseWorkspaceHighlight[];
  revisions: CaseWorkspaceRevisionRef[];
  openAmendmentRequestId?: string | null;
  openAmendmentReason?: string | null;
  openAmendmentSubmissionId?: string | null;
}

export interface CaseWorkspaceFileSummary {
  assetId: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  version: number;
  createdAtUtc: string;
  uploadedByMembershipId?: string | null;
  uploadedByName?: string | null;
  role?: string | null;
  portalVisible?: boolean | null;
  supersedesAssetId?: string | null;
  isLatestVersion: boolean;
}

export interface CaseWorkspaceFilesSummary {
  totalAssets: number;
  latestVersion: number;
  portalVisibleCount: number;
  recent: CaseWorkspaceFileSummary[];
}

export interface CaseWorkspaceConversationPreview {
  conversationId: string;
  title: string;
  category: string;
  visibility: string;
  status: string;
  createdAtUtc: string;
  updatedAtUtc: string;
  lastMessageAtUtc?: string | null;
  lastMessagePreview?: string | null;
  lastMessageAuthorSide?: string | null;
  lastMessageIsMine: boolean;
  messageCount: number;
  unreadCount: number;
  participantCount: number;
  isMuted: boolean;
}

export interface CaseWorkspaceCollaborationSummary {
  totalConversations: number;
  unreadCount: number;
  clinicVisibleCount: number;
  internalCount: number;
  recent: CaseWorkspaceConversationPreview[];
}

export interface CaseWorkspaceTask {
  taskId: string;
  title: string;
  kind: string;
  status: string;
  priority: string;
  parentTaskId?: string | null;
  sourceInspectionId?: string | null;
  assignedMembershipId?: string | null;
  assignedName?: string | null;
  requiredSkillId?: string | null;
  dueDate?: string | null;
  statusNote?: string | null;
  createdAtUtc: string;
  startedAtUtc?: string | null;
  completedAtUtc?: string | null;
  isOverdue: boolean;
}

export interface CaseWorkspaceOperation {
  operationId: string;
  taskId: string;
  taskTitle: string;
  type: string;
  status: string;
  equipmentId?: string | null;
  operatorMembershipId?: string | null;
  operatorName?: string | null;
  startedAtUtc?: string | null;
  completedAtUtc?: string | null;
  outcome?: string | null;
  createdAtUtc: string;
}

export interface CaseWorkspaceAllocation {
  allocationId: string;
  taskId: string;
  taskTitle: string;
  workcellId: string;
  workcellName: string;
  startUtc: string;
  endUtc: string;
  minutes: number;
  locked: boolean;
  isManual: boolean;
}

export interface CaseWorkspaceWorkforceAssignment {
  taskId: string;
  technicianMembershipId?: string | null;
  technicianName?: string | null;
  jobTitle?: string | null;
  verifiedSkills: string[];
  assignmentStatus: string;
  operationName?: string | null;
  plannedStartUtc?: string | null;
  plannedEndUtc?: string | null;
  workcellName?: string | null;
  qualificationSummary?: string | null;
}

export interface CaseWorkspaceProductionSummary {
  totalTasks: number;
  open: number;
  inProgress: number;
  blocked: number;
  completed: number;
  cancelled: number;
  reworkActive: number;
  overdueOpen: number;
  tasks: CaseWorkspaceTask[];
  recentOperations: CaseWorkspaceOperation[];
  scheduleAllocations: CaseWorkspaceAllocation[];
  workforceAssignments?: CaseWorkspaceWorkforceAssignment[] | null;
}

export interface CaseWorkspaceInspectionObservation {
  observationId: string;
  item: string;
  observedValue: string;
  unit?: string | null;
  reference?: string | null;
  result?: string | null;
  evidenceAssetId?: string | null;
  createdAtUtc: string;
}

export interface CaseWorkspaceInspection {
  inspectionId: string;
  taskId?: string | null;
  taskTitle?: string | null;
  verdict: string;
  reason?: string | null;
  inspectorMembershipId: string;
  inspectorName?: string | null;
  createdAtUtc: string;
  templateId?: string | null;
  templateRevisionNumber?: number | null;
  reviewStatus: string;
  reviewedByMembershipId?: string | null;
  reviewedByName?: string | null;
  reviewedAtUtc?: string | null;
  reviewNote?: string | null;
  observations: CaseWorkspaceInspectionObservation[];
}

export interface CaseWorkspaceQualityRelease {
  releaseId: string;
  status: string;
  finalInspectionId?: string | null;
  templateId?: string | null;
  templateRevisionNumber?: number | null;
  requestedByMembershipId: string;
  requestedByName?: string | null;
  requestedAtUtc: string;
  requestNote?: string | null;
  decidedByMembershipId?: string | null;
  decidedByName?: string | null;
  decidedAtUtc?: string | null;
  decisionNote?: string | null;
  restrictedByMembershipId?: string | null;
  restrictedByName?: string | null;
  restrictedAtUtc?: string | null;
  restrictionReason?: string | null;
}

export interface CaseWorkspaceNonconformance {
  ncrId: string;
  inspectionId: string;
  taskId?: string | null;
  category: string;
  title: string;
  description: string;
  status: string;
  evidenceAssetId?: string | null;
  ownerMembershipId?: string | null;
  ownerName?: string | null;
  reworkTaskId?: string | null;
  resolutionNote?: string | null;
  createdAtUtc: string;
}

export interface CaseWorkspaceQualityHold {
  holdId: string;
  scopeKind: string;
  scopeId: string;
  reason: string;
  createdAtUtc: string;
}

export interface CaseWorkspaceQualitySummary {
  totalInspections: number;
  passed: number;
  failed: number;
  pendingReview: number;
  approved: number;
  rejected: number;
  openNonconformances: number;
  inspections: CaseWorkspaceInspection[];
  releases: CaseWorkspaceQualityRelease[];
  nonconformances: CaseWorkspaceNonconformance[];
  activeHolds: CaseWorkspaceQualityHold[];
}

export interface CaseWorkspaceApproval {
  approvalId: string;
  assetId: string;
  fileName?: string | null;
  assetVersion: number;
  decision: string;
  reason: string;
  createdByMembershipId?: string | null;
  createdByName?: string | null;
  createdAtUtc: string;
  isPinned: boolean;
  portalVisible: boolean;
}

export interface CaseWorkspaceRevisionRequest {
  requestId: string;
  assetId: string;
  fileName?: string | null;
  body: string;
  status: string;
  tooth?: string | null;
  createdByMembershipId?: string | null;
  createdByName?: string | null;
  createdAtUtc: string;
  resolvedAtUtc?: string | null;
  resolutionNote?: string | null;
}

export interface CaseWorkspaceApprovalSummary {
  pendingRevisionCount: number;
  approvedCount: number;
  rejectedCount: number;
  pinnedApprovalId?: string | null;
  approvals: CaseWorkspaceApproval[];
  revisionRequests: CaseWorkspaceRevisionRequest[];
}

export interface CaseWorkspaceShipment {
  shipmentId: string;
  shipmentNumber: string;
  caseId: string;
  caseNumber: string;
  clinicId: string;
  clinicName: string;
  status: string;
  method?: string | null;
  trackingRef?: string | null;
  addressSnapshot?: string | null;
  receiverName?: string | null;
  proofNote?: string | null;
  failureReason?: string | null;
  returnReason?: string | null;
  handedOverAtUtc?: string | null;
  deliveredAtUtc?: string | null;
  createdAtUtc: string;
}

export interface CaseWorkspaceDeliverySummary {
  latestStatus?: string | null;
  totalShipments: number;
  shipments: CaseWorkspaceShipment[];
}

export interface CaseWorkspacePayment {
  paymentId: string;
  amount: number;
  currency: string;
  method?: string | null;
  reference?: string | null;
  createdAtUtc: string;
}

export interface CaseWorkspaceInvoice {
  invoiceId: string;
  invoiceNumber: string;
  currency: string;
  subtotal: number;
  discountAmount: number;
  total: number;
  paidAmount: number;
  balance: number;
  status: string;
  issuedAtUtc?: string | null;
  dueDate?: string | null;
  createdAtUtc: string;
  payments: CaseWorkspacePayment[];
}

export interface CaseWorkspaceMoneyTotal {
  currency: string;
  invoiced: number;
  paid: number;
  outstanding: number;
}

export interface CaseWorkspaceFinancialSummary {
  invoices: CaseWorkspaceInvoice[];
  totals: CaseWorkspaceMoneyTotal[];
  overdueInvoiceCount: number;
}

export interface CaseWorkspaceTimelineItem {
  id: string;
  sourceType: string;
  eventType: string;
  category: string;
  visibility: string;
  occurredAtUtc: string;
  actorMembershipId?: string | null;
  actorName?: string | null;
  actorSide: string;
  isMine: boolean;
  detail?: string | null;
  relatedType?: string | null;
  relatedId?: string | null;
  versionLabel?: string | null;
  description: string;
}

export interface CaseWorkspaceTimelinePage {
  items: CaseWorkspaceTimelineItem[];
  nextCursor?: string | null;
  hasMore: boolean;
  pageSize: number;
}

export interface CaseAttentionItem {
  code: string;
  category: string;
  priority: string;
  section: string;
  reason: string;
  relatedId?: string | null;
  relatedType?: string | null;
  href?: string | null;
  parameters: Record<string, string>;
}

export interface CaseWorkspaceAction {
  key: string;
  category: string;
  href: string;
  style: string;
  enabled: boolean;
}

export interface CaseWorkspaceView {
  caseId: string;
  header: CaseWorkspaceHeader;
  overview: CaseWorkspaceOverview;
  prescription: CaseWorkspaceSection<CaseWorkspacePrescriptionSummary>;
  files: CaseWorkspaceSection<CaseWorkspaceFilesSummary>;
  collaboration: CaseWorkspaceSection<CaseWorkspaceCollaborationSummary>;
  production: CaseWorkspaceSection<CaseWorkspaceProductionSummary>;
  quality: CaseWorkspaceSection<CaseWorkspaceQualitySummary>;
  approvals: CaseWorkspaceSection<CaseWorkspaceApprovalSummary>;
  delivery: CaseWorkspaceSection<CaseWorkspaceDeliverySummary>;
  financial: CaseWorkspaceSection<CaseWorkspaceFinancialSummary>;
  attention: CaseAttentionItem[];
  actions: CaseWorkspaceAction[];
  timeline: CaseWorkspaceSection<CaseWorkspaceTimelinePage>;
  generatedAtUtc: string;
}

export interface CaseWorkspaceAttentionView {
  caseId: string;
  items: CaseAttentionItem[];
  generatedAtUtc: string;
}

// ------------------------------------------------------------------
// Pure helpers
// ------------------------------------------------------------------

function text(t: Dict, key: string): string | undefined {
  return (t as unknown as Record<string, string>)[key];
}

export function isSectionAvailable<T>(
  section: CaseWorkspaceSection<T> | null | undefined,
): section is AvailableSection<T> {
  return !!section && section.status === 'Available' && section.data !== null && section.data !== undefined;
}

export function sectionState<T>(section: CaseWorkspaceSection<T> | null | undefined): CaseWorkspaceSectionState {
  if (section && section.status === 'Forbidden') return 'forbidden';
  if (isSectionAvailable(section)) return 'available';
  return 'unavailable';
}

export function humanizeCode(code: string): string {
  const flat = code.replace(/[._-]+/g, ' ').trim();
  if (!flat) return code;
  return flat.charAt(0).toUpperCase() + flat.slice(1);
}

export function priorityTone(priority: string): Tone {
  if (priority === 'High' || priority === 'Urgent' || priority === 'Rush') return 'err';
  if (priority === 'Medium' || priority === 'Normal') return 'info';
  if (priority === 'Low') return 'mute';
  return 'mute';
}

export function statusTone(status: string): Tone {
  switch (status) {
    case 'Accepted':
    case 'Completed':
    case 'Approved':
    case 'Pass':
    case 'Paid':
    case 'Delivered':
    case 'Ready':
    case 'Resolved':
    case 'Closed':
      return 'ok';
    case 'Submitted':
    case 'InProgress':
    case 'HandedOver':
    case 'Issued':
    case 'PartiallyPaid':
    case 'Pending':
    case 'PendingReview':
    case 'Open':
      return 'info';
    case 'Rejected':
    case 'Cancelled':
    case 'Failed':
    case 'Returned':
    case 'Overdue':
    case 'ChangesRequested':
    case 'Restricted':
      return 'err';
    case 'Blocked':
    case 'Paused':
    case 'OnHold':
    case 'Draft':
    case 'Rework':
      return 'warn';
    default:
      return 'mute';
  }
}

export function dueStateTone(dueState: string): Tone {
  if (dueState === 'Overdue') return 'err';
  if (dueState === 'DueSoon') return 'warn';
  if (dueState === 'OnTrack') return 'ok';
  return 'mute';
}

export function stageLabel(t: Dict, stage: string | null | undefined): string {
  if (!stage) return text(t, 'wsStage_Unknown') ?? '';
  return text(t, `wsStage_${stage}`) ?? text(t, 'wsStage_Unknown') ?? stage;
}

export function dueStateLabel(t: Dict, dueState: string | null | undefined): string {
  if (!dueState) return text(t, 'wsDue_None') ?? '';
  return text(t, `wsDue_${dueState}`) ?? dueState;
}

export function milestoneCodeLabel(t: Dict, code: string): string {
  return text(t, `wsMileCode_${code}`) ?? humanizeCode(code);
}

export function milestoneStateLabel(t: Dict, state: string): string {
  return text(t, `wsMileState_${state}`) ?? humanizeCode(state);
}

export function priorityLabel(t: Dict, priority: string | null | undefined): string {
  if (!priority) return '';
  return text(t, `wsPrio${priority}`) ?? text(t, `wsPrio_${priority}`) ?? priority;
}

export function taskKindLabel(t: Dict, kind: string): string {
  return text(t, `wsKind${kind}`) ?? kind;
}

/** Statuses that StatusText does not cover; everything else uses the shared
 * localized status dictionary through <StatusText>. */
const SPECIAL_STATUS_KEYS: Record<string, string> = {
  Pass: 'wsQualityStatusPass',
  Fail: 'wsQualityStatusFail',
  PendingReview: 'wsQualityStatusPendingReview',
  ChangesRequested: 'wsQualityStatusChangesRequested',
  Restricted: 'wsQualityStatusRestricted',
};

export function specialStatusLabel(t: Dict, code: string): string | null {
  const key = SPECIAL_STATUS_KEYS[code];
  if (!key) return null;
  return text(t, key) ?? code;
}

export function categoryLabel(t: Dict, category: string | null | undefined): string {
  if (!category) return '';
  return text(t, `wsCat_${category}`) ?? humanizeCode(category);
}

export function visibilityLabel(t: Dict, visibility: string): string {
  if (visibility === 'CLINIC_VISIBLE') return text(t, 'wsVisible_Clinic') ?? visibility;
  if (visibility === 'INTERNAL') return text(t, 'wsVisible_Internal') ?? visibility;
  return visibility;
}

export function actorSideLabel(t: Dict, side: string | null | undefined): string {
  if (!side) return text(t, 'wsSide_System') ?? '';
  return text(t, `wsSide_${side}`) ?? side;
}

const ATTENTION_KEYS: Record<string, string> = {
  'case.due-overdue': 'wsAtt_case_due_overdue',
  'case.due-soon': 'wsAtt_case_due_soon',
  'case.awaiting-acceptance': 'wsAtt_case_awaiting_acceptance',
  'case.unassigned': 'wsAtt_case_unassigned',
  'files.missing-source': 'wsAtt_files_missing_source',
  'prescription.amendment-open': 'wsAtt_prescription_amendment_open_lab',
  'collaboration.unread': 'wsAtt_collaboration_unread',
  'production.task-blocked': 'wsAtt_production_task_blocked',
  'production.task-overdue': 'wsAtt_production_task_overdue',
  'quality.hold-active': 'wsAtt_quality_hold_active',
  'quality.rework-missing': 'wsAtt_quality_rework_missing',
  'quality.inspection-failed': 'wsAtt_quality_inspection_failed',
  'quality.inspection-pending-review': 'wsAtt_quality_inspection_pending_review',
  'quality.ncr-open': 'wsAtt_quality_ncr_open',
  'quality.release-pending': 'wsAtt_quality_release_pending',
  'quality.release-attention': 'wsAtt_quality_release_attention',
  'approval.revision-pending': 'wsAtt_approval_revision_pending',
  'delivery.failed': 'wsAtt_delivery_failed',
  'delivery.returned': 'wsAtt_delivery_returned',
  'finance.invoice-overdue': 'wsAtt_finance_invoice_overdue',
};

const ATTENTION_REQUIRED: Record<string, string[]> = {
  'case.due-overdue': ['days', 'dueDate'],
  'case.due-soon': ['days', 'dueDate'],
  'collaboration.unread': ['count'],
  'production.task-blocked': ['subject', 'count'],
  'production.task-overdue': ['subject', 'dueDate', 'count'],
  'quality.hold-active': ['subject', 'count'],
  'quality.inspection-failed': ['subject'],
  'quality.ncr-open': ['subject'],
  'quality.release-pending': ['status'],
  'quality.release-attention': ['status'],
  'approval.revision-pending': ['count'],
  'delivery.failed': ['shipmentNumber'],
  'delivery.returned': ['shipmentNumber'],
  'finance.invoice-overdue': ['count'],
};

/** Localized, explainable attention reason. Falls back to the server-authored
 * English reason whenever a code is unknown or a factual parameter is missing. */
export function attentionReason(
  t: Dict,
  item: Pick<CaseAttentionItem, 'code' | 'reason' | 'parameters'>,
  mode: Case360Mode = 'staff',
): string {
  let key = ATTENTION_KEYS[item.code];
  if (item.code === 'prescription.amendment-open') {
    key = mode === 'portal' ? 'wsAtt_prescription_amendment_open_clinic' : 'wsAtt_prescription_amendment_open_lab';
  }
  if (!key) return item.reason || item.code;
  const params = item.parameters ?? {};
  for (const param of ATTENTION_REQUIRED[item.code] ?? []) {
    if (!params[param]) return item.reason || text(t, key) || item.code;
  }
  const template = text(t, key);
  if (!template) return item.reason || item.code;
  return tx(template, params) || item.reason || item.code;
}

export function attentionTone(priority: string): Tone {
  if (priority === 'High') return 'err';
  if (priority === 'Medium') return 'warn';
  return 'info';
}

const ACTION_KEYS: Record<string, string> = {
  'open-case-desk': 'wsAct_open_case_desk',
  'submit-case': 'wsAct_submit_case',
  'decide-case': 'wsAct_decide_case',
  'assign-case': 'wsAct_assign_case',
  'open-prescription': 'wsAct_open_prescription',
  'request-prescription-revision': 'wsAct_request_prescription_revision',
  'upload-file': 'wsAct_upload_file',
  'open-collaboration': 'wsAct_open_collaboration',
  'open-production': 'wsAct_open_production',
  'open-quality': 'wsAct_open_quality',
  'open-approvals': 'wsAct_open_approvals',
  'open-delivery': 'wsAct_open_delivery',
  'open-financial': 'wsAct_open_financial',
  'open-timeline': 'wsAct_open_timeline',
  'open-case': 'wsAct_open_case',
  'amend-prescription': 'wsAct_amend_prescription',
};

export function actionLabel(t: Dict, key: string): string {
  const label = ACTION_KEYS[key];
  return (label ? text(t, label) : undefined) ?? humanizeCode(key);
}

export function actionStyleClass(style: string): string {
  const base =
    'inline-flex min-h-[44px] max-w-full items-center justify-center gap-1.5 rounded-[var(--r-pill)] px-3.5 py-2 text-center text-sm font-semibold transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]';
  if (style === 'primary') {
    return `${base} bg-[var(--accent)] text-[var(--on-accent)] shadow-[var(--shadow-1)] hover:opacity-90`;
  }
  if (style === 'secondary') {
    return `${base} border border-[var(--border-strong)] bg-[var(--surface)] text-[var(--ink)] hover:bg-[var(--surface-tint)]`;
  }
  return `${base} text-[var(--accent-ink)] underline-offset-4 hover:underline`;
}

const EVENT_KEYS: Record<string, string> = {
  'case.created': 'wsEvt_case_created',
  'case.submitted': 'wsEvt_case_submitted',
  'case.accepted': 'wsEvt_case_accepted',
  'case.rejected': 'wsEvt_case_rejected',
  'case.revised': 'wsEvt_case_revised',
  'case.cancelled': 'wsEvt_case_cancelled',
  'case.completed': 'wsEvt_case_completed',
  'case.qc-passed': 'wsEvt_case_qc_passed',
  'case.qc-failed': 'wsEvt_case_qc_failed',
  'case.rework-created': 'wsEvt_case_rework_created',
  'case.operation-started': 'wsEvt_case_operation_started',
  'case.operation-completed': 'wsEvt_case_operation_completed',
  'case.operation-skipped': 'wsEvt_case_operation_skipped',
  'case.operation-recorded': 'wsEvt_case_operation_recorded',
  'case.design-revision-created': 'wsEvt_case_design_revision_created',
  'case.review-requested': 'wsEvt_case_review_requested',
  'prescription.submitted': 'wsEvt_prescription_submitted',
  'prescription.amended': 'wsEvt_prescription_amended',
  'prescription.amendment-requested': 'wsEvt_prescription_amendment_requested',
  'collab.message': 'wsEvt_collab_message',
  'collab.message-withdrawn': 'wsEvt_collab_message_withdrawn',
  'note.message': 'wsEvt_note_message',
  'note.internal': 'wsEvt_note_internal',
  'file.attached': 'wsEvt_file_attached',
  'approval.decided': 'wsEvt_approval_decided',
  'shipment.created': 'wsEvt_shipment_created',
  'shipment.dispatched': 'wsEvt_shipment_dispatched',
  'shipment.delivered': 'wsEvt_shipment_delivered',
  'shipment.failed': 'wsEvt_shipment_failed',
  'shipment.returned': 'wsEvt_shipment_returned',
  'finance.invoice-created': 'wsEvt_finance_invoice_created',
  'finance.invoice-issued': 'wsEvt_finance_invoice_issued',
  'finance.payment-recorded': 'wsEvt_finance_payment_recorded',
};

export function eventTypeLabel(t: Dict, lang: Lang, eventType: string): string {
  const key = EVENT_KEYS[eventType];
  if (key) {
    const label = text(t, key);
    if (label) return label;
  }
  const shared = auditActionLabel(eventType, lang);
  if (shared && shared !== eventType) return shared;
  return humanizeCode(eventType);
}

export function eventCategoryLabel(t: Dict, item: Pick<CaseWorkspaceTimelineItem, 'category' | 'eventType'>): string {
  const category = item.category || (item.eventType.startsWith('case.') ? 'case' : '');
  return categoryLabel(t, category) || category;
}

/** Append a timeline page without duplicating rows already rendered. */
export function mergeTimelinePages(
  current: CaseWorkspaceTimelineItem[],
  incoming: CaseWorkspaceTimelineItem[],
): CaseWorkspaceTimelineItem[] {
  const seen = new Set(current.map((item) => item.id));
  const merged = [...current];
  for (const item of incoming) {
    if (seen.has(item.id)) continue;
    seen.add(item.id);
    merged.push(item);
  }
  return merged;
}

export function formatByteSize(sizeBytes: number): string {
  if (!Number.isFinite(sizeBytes) || sizeBytes < 0) return '0 B';
  if (sizeBytes < 1024) return `${Math.round(sizeBytes)} B`;
  if (sizeBytes < 1024 * 1024) return `${(sizeBytes / 1024).toFixed(1)} KB`;
  return `${(sizeBytes / (1024 * 1024)).toFixed(1)} MB`;
}

export function shipmentMethodLabel(t: Dict, method: string | null | undefined): string {
  if (!method) return '';
  const key = `wsMethod_${method}`;
  return text(t, key) ?? method;
}
