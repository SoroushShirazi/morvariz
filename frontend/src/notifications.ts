// B68: notification presentation copy. Event types render localized templates;
// unknown types/categories fall back generically (never crash, never raw HTML).
// Timestamps render locale-aware via formatDateTime; actor names resolve through
// the members roster where users.read permits (id-prefix fallback otherwise).

import type { Dict } from './i18n/strings';
import { tx } from './i18n/lang';

export interface Notif {
  notificationId: string;
  eventType: string;
  category: string;
  resourceType?: string | null;
  resourceId?: string | null;
  caseId?: string | null;
  actorMembershipId?: string | null;
  createdAtUtc: string;
  readAtUtc?: string | null;
}

/** Broadcast after inbox mutations so the shell bell refreshes (no polling). */
export const NOTIF_CHANGED_EVENT = 'dl:notifications-changed';

export function notifyNotificationsChanged(): void {
  try {
    window.dispatchEvent(new CustomEvent(NOTIF_CHANGED_EVENT));
  } catch {
    /* ignore */
  }
}

const COPY: Record<string, { title: keyof Dict; hint: keyof Dict }> = {
  'case-assigned': { title: 'notifTitleCaseAssigned', hint: 'notifHintCaseAssigned' },
  'task-assigned': { title: 'notifTitleTaskAssigned', hint: 'notifHintTaskAssigned' },
  'qc-failed': { title: 'notifTitleQcFailed', hint: 'notifHintQcFailed' },
  'rework-created': { title: 'notifTitleReworkCreated', hint: 'notifHintReworkCreated' },
  'review-requested': { title: 'notifTitleReviewRequested', hint: 'notifHintReviewRequested' },
  'review-resolved': { title: 'notifTitleReviewResolved', hint: 'notifHintReviewResolved' },
  'review-rejected': { title: 'notifTitleReviewRejected', hint: 'notifHintReviewRejected' },
  'review-session-invited': { title: 'notifTitleReviewSessionInvited', hint: 'notifHintReviewSessionInvited' },
  'review-item-assigned': { title: 'notifTitleReviewItemAssigned', hint: 'notifHintReviewItemAssigned' },
  'review-comment-added': { title: 'notifTitleReviewCommentAdded', hint: 'notifHintReviewCommentAdded' },
  'review-session-closed': { title: 'notifTitleReviewSessionClosed', hint: 'notifHintReviewSessionClosed' },
  'review-annotation-added': { title: 'notifTitleReviewAnnotationAdded', hint: 'notifHintReviewAnnotationAdded' },
  'review-annotation-resolved': { title: 'notifTitleReviewAnnotationResolved', hint: 'notifHintReviewAnnotationResolved' },
  'collab-file-shared': { title: 'notifTitleCollabFileShared', hint: 'notifHintCollabFileShared' },
  'collab-approval-decided': { title: 'notifTitleCollabApprovalDecided', hint: 'notifHintCollabApprovalDecided' },
  'collab-message': { title: 'notifTitleCollabMessage', hint: 'notifHintCollabMessage' },
  'collab-reply': { title: 'notifTitleCollabReply', hint: 'notifHintCollabReply' },
  'collab-mention': { title: 'notifTitleCollabMention', hint: 'notifHintCollabMention' },
  'tracking-update': { title: 'notifTitleTrackingUpdate', hint: 'notifHintTrackingUpdate' },
  'tracking-delay': { title: 'notifTitleTrackingDelay', hint: 'notifHintTrackingDelay' },
  'tracking-delay-resolved': { title: 'notifTitleTrackingDelayResolved', hint: 'notifHintTrackingDelayResolved' },
  'tracking-reply': { title: 'notifTitleTrackingReply', hint: 'notifHintTrackingReply' },
  'tracking-customer-comment': { title: 'notifTitleTrackingCustomerComment', hint: 'notifHintTrackingCustomerComment' },
  'workflow-task-assigned': { title: 'notifTitleWorkflowTaskAssigned', hint: 'notifHintWorkflowTaskAssigned' },
  'member-joined': { title: 'notifTitleMemberJoined', hint: 'notifHintMemberJoined' },
  'ticket-assigned': { title: 'notifTitleTicketAssigned', hint: 'notifHintTicketAssigned' },
  'ticket-waiting': { title: 'notifTitleTicketWaiting', hint: 'notifHintTicketWaiting' },
  'ticket-responded': { title: 'notifTitleTicketResponded', hint: 'notifHintTicketResponded' },
  'ticket-resolved': { title: 'notifTitleTicketResolved', hint: 'notifHintTicketResolved' },
  'ticket-closed': { title: 'notifTitleTicketClosed', hint: 'notifHintTicketClosed' },
  'training-enrolled': { title: 'notifTitleTrainingEnrolled', hint: 'notifHintTrainingEnrolled' },
  'assessment-assigned': { title: 'notifTitleAssessmentAssigned', hint: 'notifHintAssessmentAssigned' },
  'assessment-decided': { title: 'notifTitleAssessmentDecided', hint: 'notifHintAssessmentDecided' },
  'authorization-decided': { title: 'notifTitleAuthorizationDecided', hint: 'notifHintAuthorizationDecided' },
  'acknowledgment-required': { title: 'notifTitleAcknowledgmentRequired', hint: 'notifHintAcknowledgmentRequired' },
  'report-ready': { title: 'notifTitleReportReady', hint: 'notifHintReportReady' },
  'billing-update': { title: 'notifTitleBillingUpdate', hint: 'notifHintBillingUpdate' },
  'prescription-submitted': { title: 'rxNotifTitleSubmitted', hint: 'rxNotifHintSubmitted' },
  'prescription-amendment-requested': { title: 'rxNotifTitleAmendmentRequested', hint: 'rxNotifHintAmendmentRequested' },
  'prescription-amendment-submitted': { title: 'rxNotifTitleAmendmentSubmitted', hint: 'rxNotifHintAmendmentSubmitted' },
  'workforce-competency-submitted': { title: 'wf_ntf_competency', hint: 'wf_nh_competency' },
  'workforce-evidence-requested': { title: 'wf_ntf_competency', hint: 'wf_nh_competency' },
  'workforce-assessment-scheduled': { title: 'wf_ntf_assessment', hint: 'wf_nh_assessment' },
  'workforce-assessment-completed': { title: 'wf_ntf_assessment', hint: 'wf_nh_assessment' },
  'workforce-competency-verified': { title: 'wf_ntf_competency', hint: 'wf_nh_competency' },
  'workforce-competency-rejected': { title: 'wf_ntf_competency', hint: 'wf_nh_competency' },
  'workforce-competency-suspended': { title: 'wf_ntf_competency', hint: 'wf_nh_competency' },
  'workforce-competency-expired': { title: 'wf_ntf_competency', hint: 'wf_nh_competency' },
  'workforce-certification-submitted': { title: 'wf_ntf_certification', hint: 'wf_nh_certification' },
  'workforce-certification-verified': { title: 'wf_ntf_certification', hint: 'wf_nh_certification' },
  'workforce-certification-rejected': { title: 'wf_ntf_certification', hint: 'wf_nh_certification' },
  'workforce-certification-suspended': { title: 'wf_ntf_certification', hint: 'wf_nh_certification' },
  'workforce-certification-expiring': { title: 'wf_ntf_certification', hint: 'wf_nh_certification' },
  'workforce-certification-expired': { title: 'wf_ntf_certification', hint: 'wf_nh_certification' },
  'workforce-certification-renewal-submitted': { title: 'wf_ntf_certification', hint: 'wf_nh_certification' },
  'workforce-certification-renewal-decided': { title: 'wf_ntf_certification', hint: 'wf_nh_certification' },
  'workforce-availability-submitted': { title: 'wf_ntf_availability', hint: 'wf_nh_availability' },
  'workforce-availability-decided': { title: 'wf_ntf_availability', hint: 'wf_nh_availability' },
  'workforce-development-milestone-due': { title: 'wf_ntf_development', hint: 'wf_nh_development' },
  'workforce-development-plan-overdue': { title: 'wf_ntf_development', hint: 'wf_nh_development' },
  'workforce-coverage-risk': { title: 'wf_ntf_development', hint: 'wf_nh_development' },
  'quality-plan-published': { title: 'qp_notifTitlePlanPublished', hint: 'qp_notifHintPlanPublished' },
  'quality-inspection-assigned': { title: 'qp_notifTitleInspectionAssigned', hint: 'qp_notifHintInspectionAssigned' },
  'quality-inspection-submitted': { title: 'qp_notifTitleInspectionSubmitted', hint: 'qp_notifHintInspectionSubmitted' },
  'quality-inspection-passed': { title: 'qp_notifTitleInspectionPassed', hint: 'qp_notifHintInspectionPassed' },
  'quality-inspection-failed': { title: 'qp_notifTitleInspectionFailed', hint: 'qp_notifHintInspectionFailed' },
  'quality-review-required': { title: 'qp_notifTitleReviewRequired', hint: 'qp_notifHintReviewRequired' },
  'quality-evidence-requested': { title: 'qp_notifTitleEvidenceRequested', hint: 'qp_notifHintEvidenceRequested' },
  'quality-reinspection-requested': { title: 'qp_notifTitleReinspectionRequested', hint: 'qp_notifHintReinspectionRequested' },
  'quality-nonconformance-created': { title: 'qp_notifTitleNcrCreated', hint: 'qp_notifHintNcrCreated' },
  'quality-rework-assigned': { title: 'qp_notifTitleReworkAssigned', hint: 'qp_notifHintReworkAssigned' },
  'quality-hold-created': { title: 'qp_notifTitleHoldCreated', hint: 'qp_notifHintHoldCreated' },
  'quality-hold-released': { title: 'qp_notifTitleHoldReleased', hint: 'qp_notifHintHoldReleased' },
  'quality-release-requested': { title: 'qp_notifTitleReleaseRequested', hint: 'qp_notifHintReleaseRequested' },
  'quality-release-approved': { title: 'qp_notifTitleReleaseApproved', hint: 'qp_notifHintReleaseApproved' },
  'quality-release-rejected': { title: 'qp_notifTitleReleaseRejected', hint: 'qp_notifHintReleaseRejected' },
  'workforce-schedule-revalidation-required': { title: 'wf_ntf_development', hint: 'wf_nh_development' },
  'capa-created': { title: 'capa_notif_created', hint: 'capa_notif_created_hint' },
  'capa-submitted': { title: 'capa_notif_submitted', hint: 'capa_notif_submitted_hint' },
  'capa-assigned': { title: 'capa_notif_assigned', hint: 'capa_notif_assigned_hint' },
  'capa-risk-escalated': { title: 'capa_notif_risk', hint: 'capa_notif_risk_hint' },
  'capa-containment-created': { title: 'capa_notif_containment', hint: 'capa_notif_containment_hint' },
  'capa-containment-overdue': { title: 'capa_notif_containment', hint: 'capa_notif_containment_hint' },
  'capa-containment-completed': { title: 'capa_notif_containment', hint: 'capa_notif_containment_hint' },
  'capa-investigation-started': { title: 'capa_notif_investigation', hint: 'capa_notif_investigation_hint' },
  'capa-finding-submitted': { title: 'capa_notif_finding', hint: 'capa_notif_finding_hint' },
  'capa-rootcause-proposed': { title: 'capa_notif_cause', hint: 'capa_notif_cause_hint' },
  'capa-rootcause-approved': { title: 'capa_notif_cause', hint: 'capa_notif_cause_hint' },
  'capa-rootcause-rejected': { title: 'capa_notif_cause', hint: 'capa_notif_cause_hint' },
  'capa-action-created': { title: 'capa_notif_action', hint: 'capa_notif_action_hint' },
  'capa-action-assigned': { title: 'capa_notif_action', hint: 'capa_notif_action_hint' },
  'capa-action-overdue': { title: 'capa_notif_action_overdue', hint: 'capa_notif_action_overdue_hint' },
  'capa-action-blocked': { title: 'capa_notif_action_blocked', hint: 'capa_notif_action_blocked_hint' },
  'capa-action-completed': { title: 'capa_notif_action_completed', hint: 'capa_notif_action_completed_hint' },
  'capa-preventive-action-approved': { title: 'capa_notif_action', hint: 'capa_notif_action_hint' },
  'capa-effectiveness-due': { title: 'capa_notif_effectiveness_due', hint: 'capa_notif_effectiveness_due_hint' },
  'capa-effectiveness-failed': { title: 'capa_notif_effectiveness_failed', hint: 'capa_notif_effectiveness_failed_hint' },
  'capa-effectiveness-approved': { title: 'capa_notif_effectiveness_approved', hint: 'capa_notif_effectiveness_approved_hint' },
  'capa-closure-requested': { title: 'capa_notif_closure', hint: 'capa_notif_closure_hint' },
  'capa-closed': { title: 'capa_notif_closed', hint: 'capa_notif_closed_hint' },
  'capa-reopened': { title: 'capa_notif_reopened', hint: 'capa_notif_reopened_hint' },
  'capa-related-incident-detected': { title: 'capa_notif_recurrence', hint: 'capa_notif_recurrence_hint' },
  'capa-recurrence-review-due': { title: 'capa_notif_recurrence', hint: 'capa_notif_recurrence_hint' },
  'costing-estimate-created': { title: 'cost_notif_estimate_title', hint: 'cost_notif_estimate_hint' },
  'costing-estimate-submitted': { title: 'cost_notif_estimate_title', hint: 'cost_notif_estimate_hint' },
  'costing-estimate-revised': { title: 'cost_notif_estimate_title', hint: 'cost_notif_estimate_hint' },
  'costing-estimate-approved': { title: 'cost_notif_estimate_title', hint: 'cost_notif_estimate_hint' },
  'costing-variance-detected': { title: 'cost_notif_risk_title', hint: 'cost_notif_risk_hint' },
  'costing-source-received': { title: 'cost_notif_entry_title', hint: 'cost_notif_entry_hint' },
  'costing-entry-created': { title: 'cost_notif_entry_title', hint: 'cost_notif_entry_hint' },
  'costing-entry-adjusted': { title: 'cost_notif_entry_title', hint: 'cost_notif_entry_hint' },
  'costing-entry-reversed': { title: 'cost_notif_entry_title', hint: 'cost_notif_entry_hint' },
  'costing-material-updated': { title: 'cost_notif_entry_title', hint: 'cost_notif_entry_hint' },
  'costing-labor-recorded': { title: 'cost_notif_labor_title', hint: 'cost_notif_labor_hint' },
  'costing-equipment-recorded': { title: 'cost_notif_equipment_title', hint: 'cost_notif_equipment_hint' },
  'costing-overhead-allocated': { title: 'cost_notif_overhead_title', hint: 'cost_notif_overhead_hint' },
  'costing-finalization-ready': { title: 'cost_notif_finalization_title', hint: 'cost_notif_finalization_hint' },
  'costing-finalized': { title: 'cost_notif_finalization_title', hint: 'cost_notif_finalization_hint' },
  'costing-reopened': { title: 'cost_notif_finalization_title', hint: 'cost_notif_finalization_hint' },
  'costing-reconciliation-failed': { title: 'cost_notif_risk_title', hint: 'cost_notif_risk_hint' },
  'costing-low-margin': { title: 'cost_notif_risk_title', hint: 'cost_notif_risk_hint' },
  'costing-negative-margin': { title: 'cost_notif_risk_title', hint: 'cost_notif_risk_hint' },
  'costing-missing-data': { title: 'cost_notif_missing_title', hint: 'cost_notif_missing_hint' },
  'costing-policy-approved': { title: 'cost_notif_policy_title', hint: 'cost_notif_policy_hint' },
  'costing-rate-approved': { title: 'cost_notif_policy_title', hint: 'cost_notif_policy_hint' },
  'inventory-receipt-created': { title: 'ai_notif_receipt_title', hint: 'ai_notif_receipt_hint' },
  'inventory-receipt-awaiting-inspection': { title: 'ai_notif_receipt_title', hint: 'ai_notif_receipt_inspect' },
  'inventory-receipt-accepted': { title: 'ai_notif_receipt_title', hint: 'ai_notif_receipt_accepted' },
  'inventory-receipt-rejected': { title: 'ai_notif_receipt_title', hint: 'ai_notif_receipt_rejected' },
  'inventory-batch-created': { title: 'ai_notif_batch_title', hint: 'ai_notif_batch_created' },
  'inventory-batch-opened': { title: 'ai_notif_batch_title', hint: 'ai_notif_batch_opened' },
  'inventory-batch-expiring': { title: 'ai_notif_batch_title', hint: 'ai_notif_batch_expiring' },
  'inventory-batch-expired': { title: 'ai_notif_batch_title', hint: 'ai_notif_batch_expired' },
  'inventory-batch-quarantined': { title: 'ai_notif_batch_title', hint: 'ai_notif_batch_quarantined' },
  'inventory-batch-released': { title: 'ai_notif_batch_title', hint: 'ai_notif_batch_released' },
  'inventory-batch-recalled': { title: 'ai_notif_recall_title', hint: 'ai_notif_recall_created' },
  'inventory-reservation-created': { title: 'ai_notif_reservation_title', hint: 'ai_notif_reservation_created' },
  'inventory-reservation-allocated': { title: 'ai_notif_reservation_title', hint: 'ai_notif_reservation_allocated' },
  'inventory-reservation-released': { title: 'ai_notif_reservation_title', hint: 'ai_notif_reservation_released' },
  'inventory-shortage-detected': { title: 'ai_notif_shortage_title', hint: 'ai_notif_shortage_hint' },
  'inventory-material-issued': { title: 'ai_notif_material_title', hint: 'ai_notif_material_issued' },
  'inventory-material-consumed': { title: 'ai_notif_material_title', hint: 'ai_notif_material_consumed' },
  'inventory-material-returned': { title: 'ai_notif_material_title', hint: 'ai_notif_material_returned' },
  'inventory-waste-recorded': { title: 'ai_notif_waste_title', hint: 'ai_notif_waste_hint' },
  'inventory-transfer-dispatched': { title: 'ai_notif_transfer_title', hint: 'ai_notif_transfer_dispatched' },
  'inventory-transfer-received': { title: 'ai_notif_transfer_title', hint: 'ai_notif_transfer_received' },
  'inventory-transfer-discrepancy': { title: 'ai_notif_transfer_title', hint: 'ai_notif_transfer_discrepancy' },
  'inventory-adjustment-requested': { title: 'ai_notif_adjustment_title', hint: 'ai_notif_adjustment_requested' },
  'inventory-adjustment-approved': { title: 'ai_notif_adjustment_title', hint: 'ai_notif_adjustment_approved' },
  'inventory-count-completed': { title: 'ai_notif_count_title', hint: 'ai_notif_count_completed' },
  'inventory-reconciliation-failed': { title: 'ai_notif_reconciliation_title', hint: 'ai_notif_reconciliation_failed' },
  'inventory-replenishment-alert': { title: 'ai_notif_replenishment_title', hint: 'ai_notif_replenishment_alert' },
  'inventory-storage-deviation': { title: 'ai_notif_storage_title', hint: 'ai_notif_storage_deviation' },
  'inventory-recall-impact-updated': { title: 'ai_notif_recall_title', hint: 'ai_notif_recall_updated' },
};

export function eventCopy(eventType: string, t: Dict): { title: string; hint: string } {
  const entry = COPY[eventType];
  if (!entry) return { title: t.notifTitleUnknown, hint: `${t.notifHintUnknown} (${eventType})` };
  return { title: t[entry.title] as string, hint: t[entry.hint] as string };
}

export function categoryLabel(category: string, t: Dict): string {
  switch (category) {
    case 'case': return t.notifCatCase;
    case 'production': return t.notifCatProduction;
    case 'quality': return t.notifCatQuality;
    case 'design': return t.notifCatDesign;
    case 'support': return t.notifCatSupport;
    case 'workflow': return t.notifCatWorkflow;
    case 'workforce': return t.notifCatWorkforce;
    case 'analytics': return t.notifCatAnalytics;
    case 'billing': return t.notifCatBilling;
    default: return category;
  }
}

/**
 * Action-required is a deterministic property of the event type, distinct from
 * priority and from read state. Request/assignment/failure events imply a next
 * step for the recipient; resolution/closure/decision/enrollment events are
 * informational (their outcome is already known). No severity is invented.
 */
const ACTIONABLE = new Set([
  'case-assigned',
  'task-assigned',
  'qc-failed',
  'rework-created',
  'review-requested',
  'review-session-invited',
  'review-item-assigned',
  'review-comment-added',
  'ticket-assigned',
  'ticket-waiting',
  'ticket-responded',
  'review-annotation-added',
  'collab-file-shared',
  'collab-mention',
  'collab-reply',
  'tracking-delay',
  'tracking-reply',
  'tracking-customer-comment',
  'workflow-task-assigned',
  'assessment-assigned',
  'acknowledgment-required',
  'prescription-amendment-requested',
  'workforce-evidence-requested',
  'workforce-assessment-scheduled',
  'workforce-certification-expiring',
  'workforce-availability-submitted',
  'workforce-development-milestone-due',
  'workforce-schedule-revalidation-required',
  'quality-inspection-assigned',
  'quality-inspection-failed',
  'quality-review-required',
  'quality-evidence-requested',
  'quality-reinspection-requested',
  'quality-nonconformance-created',
  'quality-rework-assigned',
  'quality-hold-created',
  'quality-release-requested',
  'capa-assigned',
  'capa-containment-overdue',
  'capa-finding-submitted',
  'capa-rootcause-proposed',
  'capa-action-created',
  'capa-action-assigned',
  'capa-action-overdue',
  'capa-action-blocked',
  'capa-effectiveness-due',
  'capa-effectiveness-failed',
  'capa-closure-requested',
  'capa-reopened',
  'capa-related-incident-detected',
  'capa-recurrence-review-due',
  'costing-estimate-submitted',
  'costing-entry-created',
  'costing-entry-adjusted',
  'costing-labor-recorded',
  'costing-equipment-recorded',
  'costing-overhead-allocated',
  'costing-finalization-ready',
  'costing-finalized',
  'costing-reopened',
  'costing-reconciliation-failed',
  'costing-low-margin',
  'costing-negative-margin',
  'costing-missing-data',
  'costing-policy-approved',
  'costing-rate-approved',
  'inventory-receipt-awaiting-inspection',
  'inventory-batch-expiring',
  'inventory-batch-expired',
  'inventory-batch-quarantined',
  'inventory-batch-recalled',
  'inventory-shortage-detected',
  'inventory-transfer-discrepancy',
  'inventory-adjustment-requested',
  'inventory-reconciliation-failed',
  'inventory-replenishment-alert',
  'inventory-storage-deviation',
  'inventory-recall-impact-updated',
]);

export function isActionRequired(eventType: string): boolean {
  return ACTIONABLE.has(eventType);
}

/** Local calendar day key (yyyy-m-d) for feed grouping. Display only — the
 * stored UTC instant is never altered. */
export function dayKeyLocal(iso: string): string | null {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return null;
  return `${d.getFullYear()}-${d.getMonth() + 1}-${d.getDate()}`;
}

export function unreadLabel(unread: number, t: Dict): string {
  return tx(t.unreadBadge, { count: unread });
}
