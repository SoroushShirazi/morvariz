// Module 02: pure collaboration UI helpers (tested by vitest).

import type { Dict } from '../i18n/strings';
import { formatCount } from '../i18n/format';
import { tx, type Lang } from '../i18n/lang';

export const COLLAB_CATEGORIES = [
  'General', 'PrescriptionClarification', 'Production', 'DesignFeedback', 'Quality', 'Delivery',
] as const;

export interface CollabConversationSummary {
  conversationId: string;
  caseId: string;
  title: string;
  category: string;
  visibility: string;
  status: string;
  createdBySide: string;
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

export interface CollabConversationPage {
  items: CollabConversationSummary[];
  total: number;
  page: number;
  pageSize: number;
}

export interface CollabParticipantView {
  side: string;
  role: string;
  isMine: boolean;
  displayName?: string | null;
  joinedAtUtc: string;
  muted: boolean;
}

export interface CollabConversationDetails {
  conversationId: string;
  caseId: string;
  title: string;
  category: string;
  visibility: string;
  status: string;
  createdBySide: string;
  createdAtUtc: string;
  updatedAtUtc: string;
  archivedAtUtc?: string | null;
  isMuted: boolean;
  lastReadSequence: number;
  maxSequence: number;
  unreadCount: number;
  participants: CollabParticipantView[];
  canWrite: boolean;
  canArchive: boolean;
  canManageParticipants: boolean;
}

export interface CollabAttachmentView {
  attachmentId: string;
  assetId: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  version: number;
  available: boolean;
  unavailableReason?: string | null;
  canRemove: boolean;
}

export interface CollabMentionView {
  membershipId: string;
  side: string;
  displayName?: string | null;
  isMe: boolean;
  hasMembershipReference: boolean;
}

export interface CollabMessageView {
  messageId: string;
  conversationId: string;
  sequence: number;
  body: string;
  contentType: string;
  visibility: string;
  status: string;
  parentMessageId?: string | null;
  parentAuthorSide?: string | null;
  parentPreview?: string | null;
  authorSide: string;
  authorDisplayName?: string | null;
  isMine: boolean;
  createdAtUtc: string;
  editedAtUtc?: string | null;
  isEdited: boolean;
  canEdit: boolean;
  canWithdraw: boolean;
  attachments: CollabAttachmentView[];
  mentions: CollabMentionView[];
  mentionedMe: boolean;
}

export interface CollabMessagePage {
  items: CollabMessageView[];
  hasMoreOlder: boolean;
  hasMoreNewer: boolean;
  maxSequence: number;
}

export interface CollabRevisionView {
  revisionId: string;
  revisionNumber: number;
  previousBody: string;
  editorSide: string;
  editorDisplayName?: string | null;
  editedAtUtc: string;
}

export interface CollabMentionCandidate {
  membershipId: string;
  side: string;
  displayName: string;
  role?: string | null;
}

export interface CollabEligibleParticipant {
  membershipId: string;
  side: string;
  displayName: string;
}

export interface PendingUpload {
  assetId: string;
  fileName: string;
  sizeBytes: number;
  version: number;
}

export function categoryLabel(t: Dict, category: string): string {
  switch (category) {
    case 'PrescriptionClarification': return t.ccCatPrescriptionClarification;
    case 'Production': return t.ccCatProduction;
    case 'DesignFeedback': return t.ccCatDesignFeedback;
    case 'Quality': return t.ccCatQuality;
    case 'Delivery': return t.ccCatDelivery;
    case 'General': return t.ccCatGeneral;
    default: return category;
  }
}

export function visibilityLabel(t: Dict, visibility: string): string {
  return visibility === 'Internal' ? t.ccVisInternal : t.ccVisClinicVisible;
}

export function sideLabel(t: Dict, side: string): string {
  return side === 'Clinic' ? t.ccSideClinic : t.ccSideLab;
}

export function messageAuthorLabel(t: Dict, message: CollabMessageView): string {
  if (message.isMine) return t.ccYou;
  if (message.authorDisplayName) return message.authorDisplayName;
  return sideLabel(t, message.authorSide);
}

export function parentAuthorLabel(t: Dict, message: CollabMessageView): string {
  if (message.parentAuthorSide === 'Clinic') return t.ccSideClinic;
  if (message.parentAuthorSide === 'Lab') return t.ccSideLab;
  return t.ccParticipants;
}

export function unreadLabel(t: Dict, count: number): string {
  return tx(t.ccMessageCount, { n: count });
}

export function partitionLabel(t: Dict, count: number): string {
  return tx(t.ccParticipantCount, { n: count });
}

/** Merge server message pages without duplicates, keeping sequence order. */
export function mergeMessages(
  existing: CollabMessageView[],
  incoming: CollabMessageView[],
): CollabMessageView[] {
  const map = new Map<string, CollabMessageView>();
  for (const item of existing) map.set(item.messageId, item);
  for (const item of incoming) map.set(item.messageId, item);
  return [...map.values()].sort((a, b) => a.sequence - b.sequence);
}

/** Find an active @mention token ending at the cursor. */
export function findMentionTrigger(
  text: string, cursor: number,
): { start: number; query: string } | null {
  const before = text.slice(0, Math.max(0, Math.min(cursor, text.length)));
  const match = before.match(/(?:^|\s)@([^\s@]{0,40})$/);
  if (!match) return null;
  return { start: before.length - match[1].length - 1, query: match[1] };
}

/** Replace an @token with the chosen display name and a trailing space. */
export function insertMention(
  text: string, start: number, end: number, displayName: string,
): { text: string; cursor: number } {
  const inserted = `@${displayName} `;
  const tail = text.slice(end);
  const rest = tail.startsWith(' ') || tail.startsWith('\t') ? tail.slice(1) : tail;
  const next = `${text.slice(0, start)}${inserted}${rest}`;
  return { text: next, cursor: start + inserted.length };
}

export function formatFileSize(bytes: number, lang: Lang): string {
  if (bytes < 1024) return `${formatCount(bytes, lang)} B`;
  if (bytes < 1024 * 1024) return `${formatCount(Math.max(1, Math.round(bytes / 1024)), lang)} KB`;
  return `${formatCount(Math.max(1, Math.round((bytes / (1024 * 1024)) * 10) / 10), lang)} MB`;
}

export function isPreviewable(contentType: string): boolean {
  return contentType === 'image/png' || contentType === 'image/jpeg' || contentType === 'application/pdf';
}

export function downloadFileNameFromDisposition(header: string | null, fallback: string): string {
  if (!header) return fallback;
  const star = /filename\*=UTF-8''([^;]+)/i.exec(header);
  if (star) {
    try { return decodeURIComponent(star[1]); } catch { /* fallthrough */ }
  }
  const plain = /filename="?([^";]+)"?/i.exec(header);
  return plain ? plain[1] : fallback;
}
