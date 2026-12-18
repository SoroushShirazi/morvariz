import type { Dict } from '../../i18n/strings';
import { statusText } from '../ui';

export const FIELD_TYPES = [
  'ShortText', 'LongText', 'Integer', 'Decimal', 'Boolean', 'SingleSelect', 'MultiSelect',
  'Radio', 'Checkbox', 'Date', 'Time', 'DateTime', 'File', 'Image', 'NumericMeasurement',
  'PassFail', 'PassFailNA', 'Rating',
] as const;

export const MEASUREMENT_UNITS = [
  'mm', 'um', 'cm', 'm', 'deg', 'g', 'mg', 'kg', 'c', 'f', 'min', 's', 'pct', 'ph', 'hz', 'mpa', 'other',
] as const;

export const RULE_KINDS = [
  'ProductCategory', 'RestorationType', 'Material', 'Process', 'WorkCenter',
  'EquipmentCategory', 'CaseOverride', 'Default',
] as const;

export const GATE_BEHAVIORS = ['None', 'BeforeNextStage', 'BeforeRelease', 'BeforeDispatch'] as const;
export const CRITICALITIES = ['Critical', 'Major', 'Minor'] as const;
export const FAILURE_CATEGORIES = [
  'DimensionalDeviation', 'SurfaceDefect', 'MaterialDefect', 'DesignIssue', 'ManufacturingIssue',
  'ProcessDeviation', 'MissingEvidence', 'IncompleteInspection', 'EquipmentIssue', 'Other',
] as const;
export const EVIDENCE_RULES = ['Never', 'Always', 'OnFailure', 'OnSelectedResult'] as const;
export const DISPOSITIONS = [
  'Rework', 'Repair', 'Reinspect', 'Reject', 'Scrap', 'ReturnForClarification', 'Other',
] as const;
export const SCOPES = ['Case', 'Inspection', 'Task', 'ProductionOrder'] as const;
export const SEVERITIES = ['Low', 'Moderate', 'Major', 'High', 'Critical'] as const;
export const PRIORITIES = ['Low', 'Normal', 'High', 'Urgent'] as const;
export const QUALITY_PERMISSIONS = [
  'quality.inspect', 'quality.review', 'quality.release', 'quality.override', 'quality.export',
  'quality.plans.manage', 'quality.plans.approve',
] as const;

const STATUS_TONES: Record<string, string> = {
  Passed: 'ok', Closed: 'ok', Released: 'ok', Approved: 'ok', Published: 'ok', Active: 'ok',
  Ready: 'ok', Pass: 'ok', Completed: 'ok',
  Failed: 'err', Rejected: 'err', Blocked: 'err', Conflict: 'err', MissingPlan: 'err', Restricted: 'err',
  UnderReview: 'warn', InReview: 'warn', Pending: 'warn', PendingReview: 'warn', Submitted: 'warn',
  ConditionallyAccepted: 'warn', Warning: 'warn', OnHold: 'warn', AwaitingReview: 'warn',
  AwaitingRework: 'warn', AwaitingReinspection: 'warn', ReleaseRequested: 'warn',
  DispositionPending: 'warn', ReworkRequired: 'warn', RetestRequired: 'warn',
  Draft: 'mute', Assigned: 'info', InProgress: 'info', Open: 'info', Superseded: 'mute',
  Archived: 'mute', Cancelled: 'mute', Withdrawn: 'mute', None: 'mute', NotRequired: 'mute',
};

export function statusTone(code: string): string {
  return STATUS_TONES[code] ?? 'mute';
}

export function qualityStatusLabel(t: Dict, code: string): string {
  const key = `qp_st_${code}`;
  const localized = (t as Record<string, string>)[key];
  if (localized) return localized;
  const shared = statusText(t as unknown as Record<string, unknown>, code);
  return shared === code ? code : shared;
}

export function statusPillTone(code: string): 'ok' | 'err' | 'warn' | 'info' | 'mute' | 'craft' {
  const tone = statusTone(code);
  return tone === 'ok' || tone === 'err' || tone === 'warn' || tone === 'info' || tone === 'craft' ? tone : 'mute';
}

export function actionRequiredLabel(eventType: string): boolean {
  return [
    'quality-inspection-assigned', 'quality-inspection-failed', 'quality-review-required',
    'quality-evidence-requested', 'quality-reinspection-requested', 'quality-rework-assigned',
    'quality-hold-created', 'quality-release-requested',
  ].includes(eventType);
}

export function saveBlob(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const anchor = document.createElement('a');
  anchor.href = url;
  anchor.download = fileName;
  document.body.appendChild(anchor);
  anchor.click();
  anchor.remove();
  URL.revokeObjectURL(url);
}

export function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

export function toIsoOrNull(value: string): string | null {
  if (!value.trim()) return null;
  const d = new Date(value);
  return Number.isNaN(d.getTime()) ? null : d.toISOString();
}

export function defaultDateTimeLocal(daysFromNow = 7): string {
  const d = new Date(Date.now() + daysFromNow * 86400000);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

export function defaultDateInput(daysFromNow = 2): string {
  const d = new Date(Date.now() + daysFromNow * 86400000);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
}

export function splitMulti(value: unknown): string[] {
  if (Array.isArray(value)) return value.map((v) => String(v)).filter(Boolean);
  if (typeof value === 'string') return value.split(',').map((v) => v.trim()).filter(Boolean);
  return [];
}

export function fieldOptionsText(options?: string[] | null): string {
  return (options ?? []).join(', ');
}

export function parseOptions(text: string): string[] {
  return text.split(',').map((s) => s.trim()).filter(Boolean);
}
