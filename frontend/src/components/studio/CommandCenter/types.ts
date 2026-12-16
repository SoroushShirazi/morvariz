// Studio Command Center — shared row shapes and honest-state helpers.
//
// Every shape mirrors an existing authorized endpoint (org cases, org tasks,
// case attachments, case notes, case handoffs, org audit); this module adds
// no new backend call. Tone helpers map stable server codes to Pill tones;
// unknown codes degrade to a neutral tone while <StatusText /> still renders
// the raw server code — never blank, never invented.

import type { PillTone } from '../../ui';
import { ApiError } from '../../../api/client';

export interface CommandCaseRow {
  caseId: string;
  caseNumber: string;
  status: string;
  clinicName: string;
  patientRef: string;
  priority: string;
  dueDate?: string | null;
  assignedMembershipId?: string | null;
  lineCount: number;
}

export interface CommandTaskRow {
  taskId: string;
  caseId: string;
  kind: string;
  title: string;
  status: string;
  priority: string;
  assignedMembershipId?: string | null;
  dueDate?: string | null;
  statusNote?: string | null;
}

export interface CommandAttachment {
  assetId: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  createdAtUtc: string;
  version?: number | null;
}

export interface CommandNote {
  caseNoteId: string;
  authorMembershipId: string;
  body: string;
  createdAtUtc: string;
  kind: string;
  attachmentAssetId?: string | null;
}

export interface CommandHandoff {
  handoffId: string;
  assetVersion: number;
  taskId: string | null;
  status: string;
  note: string | null;
  createdAtUtc: string;
}

export interface CommandAudit {
  id: string;
  action: string;
  actorId: string;
  outcome: string;
  occurredAtUtc: string;
}

export interface RosterMember {
  membershipId: string;
  userName: string;
}

/** A 403 is a permission state, never an error state: calm, no data leaked. */
export function isForbidden(error: unknown): boolean {
  return error instanceof ApiError && error.problem.status === 403;
}

/** Display name for an assignee; falls back to a short id island, never blank. */
export function memberShortName(
  roster: RosterMember[] | null | undefined,
  membershipId: string | null | undefined,
  unassignedLabel: string,
): string {
  if (!membershipId) return unassignedLabel;
  const found = (roster ?? []).find((m) => m.membershipId === membershipId);
  return found ? found.userName : membershipId.slice(0, 8);
}

export function caseTone(status: string): PillTone {
  if (status === 'Completed') return 'ok';
  if (status === 'Submitted') return 'warn';
  if (status === 'Accepted') return 'info';
  if (status === 'Rejected') return 'err';
  return 'mute';
}

export function taskTone(status: string): PillTone {
  if (status === 'Blocked') return 'err';
  if (status === 'Completed') return 'ok';
  if (status === 'InProgress') return 'warn';
  if (status === 'Open') return 'info';
  return 'mute';
}
