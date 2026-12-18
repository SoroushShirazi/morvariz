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
  'workforce-schedule-revalidation-required': { title: 'wf_ntf_development', hint: 'wf_nh_development' },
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
