// Module 06: pure helpers for the workforce workspace (tones, form validation
// and payload construction). No React/DOM imports so Vitest can test them.

import type {
  CertificationTypeView, QualificationRequirementView, SkillCatalogItemView,
  SkillGapView, WorkforceSettingsView,
} from './workforceTypes';

/** Localized label for a server status/decision/risk/indicator code. Unknown
 * codes fall back to the raw code so a new server state is never blank. */
export function statusLabel(t: Record<string, unknown>, code: string | null | undefined): string {
  if (!code) return '';
  const value = t[`wf_st_${code}`];
  return typeof value === 'string' && value.length > 0 ? value : code;
}

export function keyedLabel(t: Record<string, unknown>, prefix: string, code: string | null | undefined): string {
  if (!code) return '';
  const value = t[`${prefix}${code}`];
  return typeof value === 'string' && value.length > 0 ? value : code;
}

export function methodLabel(t: Record<string, unknown>, method: string | null | undefined): string {
  if (!method) return '';
  return keyedLabel(t, 'wf_method_', method.replace(/\s+/g, ''));
}

export function docKindLabel(t: Record<string, unknown>, kind: string | null | undefined): string {
  return keyedLabel(t, 'wf_doc_', kind);
}

export function availabilityKindLabel(t: Record<string, unknown>, kind: string | null | undefined): string {
  return keyedLabel(t, 'wf_kind_', kind);
}

export function relationLabel(t: Record<string, unknown>, kind: string): string {
  return keyedLabel(t, 'wf_rel_', kind);
}

export function availabilityVisibilityLabel(t: Record<string, unknown>, visibility: string): string {
  return keyedLabel(t, 'wf_vis_', visibility);
}

export function modeLabel(t: Record<string, unknown>, mode: string): string {
  return keyedLabel(t, 'wf_mode_', mode);
}

export function unitKindLabel(t: Record<string, unknown>, kind: string): string {
  return keyedLabel(t, 'wf_unit_', kind);
}

export function dayLabel(t: Record<string, unknown>, day: number): string {
  const value = t[`wf_day_${day}`];
  return typeof value === 'string' ? value : String(day);
}

/** Presentation tone for a server status/decision/risk/indicator code. */
export function statusToneOf(code: string | null | undefined): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  switch (code) {
    case 'Active': case 'Verified': case 'Eligible': case 'Completed': case 'Approved':
    case 'AdequateCoverage': case 'Balanced': case 'Pass': case 'Resolved': case 'Renewed':
      return 'ok';
    case 'ConditionallyQualified': case 'EligibleWithConditions': case 'TemporarilyIneligible':
    case 'AwaitingVerification': case 'MissingRequiredCertification': case 'MissingRequiredProficiency':
    case 'PendingAssessment': case 'PendingVerification': case 'ExpiringSoon': case 'High':
    case 'Overloaded': case 'LimitedCoverage': case 'CoverageAtRisk': case 'InsufficientQualifiedCapacity':
    case 'UnderReview': case 'Suspended':
      return 'warn';
    case 'Rejected': case 'Expired': case 'Revoked': case 'Unqualified': case 'Unavailable':
    case 'NoCoverage': case 'CriticalCoverage': case 'Fail':
      return 'err';
    case 'Draft': case 'Submitted': case 'SelfDeclared': case 'Planned': case 'InProgress':
    case 'Open': case 'Acknowledged': case 'Pending': case 'OnHold': case 'AwaitingAssessment':
    case 'Underutilized': case 'Incomplete':
      return 'info';
    default:
      return 'mute';
  }
}

export function riskTone(risk: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  switch (risk) {
    case 'NoCoverage': return 'err';
    case 'CriticalCoverage': return 'err';
    case 'CoverageAtRisk': return 'warn';
    case 'LimitedCoverage': return 'warn';
    case 'AdequateCoverage': return 'ok';
    default: return 'mute';
  }
}

export function severityTone(severity: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  switch (severity.toLowerCase()) {
    case 'high': return 'err';
    case 'medium': return 'warn';
    case 'low': return 'info';
    default: return 'mute';
  }
}

export function workloadTone(indicator: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  switch (indicator) {
    case 'Balanced': return 'ok';
    case 'High': return 'warn';
    case 'Overloaded': return 'err';
    case 'Underutilized': return 'info';
    case 'Unavailable': return 'mute';
    case 'InsufficientQualifiedCapacity': return 'warn';
    default: return 'mute';
  }
}

export function indicatorTone(indicator: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  return workloadTone(indicator);
}

export function certificationTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  switch (status) {
    case 'Verified': return 'ok';
    case 'ExpiringSoon': return 'warn';
    case 'Expired':
    case 'Rejected':
    case 'Revoked': return 'err';
    case 'Suspended': return 'warn';
    case 'Submitted':
    case 'PendingVerification':
    case 'Renewed': return 'info';
    default: return 'mute';
  }
}

export function competencyTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  switch (status) {
    case 'Verified': return 'ok';
    case 'ConditionallyQualified': return 'warn';
    case 'Expired':
    case 'Revoked':
    case 'Rejected': return 'err';
    case 'Suspended': return 'warn';
    case 'PendingAssessment':
    case 'UnderReview':
    case 'SelfDeclared': return 'info';
    default: return 'mute';
  }
}

export function eligibilityTone(decision: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  switch (decision) {
    case 'Eligible': return 'ok';
    case 'EligibleWithConditions': return 'warn';
    case 'TemporarilyIneligible':
    case 'Unavailable':
    case 'AwaitingVerification':
    case 'MissingRequiredProficiency':
    case 'MissingRequiredCertification': return 'warn';
    case 'Suspended':
    case 'Unqualified': return 'err';
    default: return 'mute';
  }
}

export function matrixCellTone(state: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  switch (state) {
    case 'Verified': return 'ok';
    case 'Conditional':
    case 'ExpiringSoon': return 'warn';
    case 'Expired':
    case 'Suspended':
    case 'Revoked':
    case 'Rejected': return 'err';
    case 'SelfDeclared':
    case 'PendingVerification':
    case 'RequiresReview': return 'info';
    default: return 'mute';
  }
}

export function matrixStateKey(state: string): string {
  const map: Record<string, string> = {
    NoDeclaredSkill: 'wf_cell_none',
    Verified: 'wf_cell_verified',
    Conditional: 'wf_cell_conditional',
    ExpiringSoon: 'wf_cell_expiring',
    Expired: 'wf_cell_expired',
    Suspended: 'wf_cell_suspended',
    Revoked: 'wf_cell_revoked',
    Rejected: 'wf_cell_rejected',
    SelfDeclared: 'wf_cell_self_declared',
    PendingVerification: 'wf_cell_pending',
    RequiresReview: 'wf_cell_review',
  };
  return map[state] ?? 'wf_cell_none';
}

export function riskCategoryKey(_risk: string): string {
  return 'wf_cov_overall';
}

export function riskLabel(t: Record<string, unknown>, risk: string): string {
  return statusLabel(t, risk);
}

export function coverageGapTone(gap: SkillGapView): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  return riskTone(gap.riskCategory);
}

export function parseTimeToMinutes(value: string): number | null {
  const match = /^([01]\d|2[0-3]):([0-5]\d)$/.exec((value ?? '').trim());
  if (!match) return null;
  return Number(match[1]) * 60 + Number(match[2]);
}

export function minutesToTime(total: number): string {
  const clamped = Math.max(0, Math.min(1440, Math.round(total)));
  const h = Math.floor(clamped / 60);
  const m = clamped % 60;
  return `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`;
}

export function formatMinutesShort(minutes: number): string {
  const value = Math.max(0, Math.round(minutes));
  if (value < 60) return `${value}m`;
  const h = Math.floor(value / 60);
  const rest = value % 60;
  return rest === 0 ? `${h}h` : `${h}h ${rest}m`;
}

export function pageCount(total: number, pageSize: number): number {
  if (pageSize <= 0) return 1;
  return Math.max(1, Math.ceil(total / pageSize));
}

export function toDateInput(date: Date = new Date()): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

export function toDateTimeInput(date: Date = new Date()): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${toDateInput(date)}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

export function isoOrNull(local: string): string | null {
  if (!local.trim()) return null;
  const d = new Date(local);
  return Number.isNaN(d.getTime()) ? null : d.toISOString();
}

export function dateOnlyOrNull(value: string): string | null {
  const trimmed = value.trim();
  return /^\d{4}-\d{2}-\d{2}$/.test(trimmed) ? trimmed : null;
}

export interface SkillDraft {
  name: string;
  code: string;
  categoryId: string;
  description: string;
  defaultAssessmentMethod: string;
  defaultValidityDays: string;
}

export function validateSkillDraft(d: SkillDraft): boolean {
  const name = d.name.trim();
  if (name.length < 2 || name.length > 100) return false;
  if (d.defaultValidityDays.trim() !== '') {
    const n = Number(d.defaultValidityDays);
    if (!Number.isInteger(n) || n < 1 || n > 3650) return false;
  }
  return true;
}

export function buildSkillPayload(
  d: SkillDraft,
  existing?: SkillCatalogItemView | null,
): Record<string, unknown> {
  const validity = d.defaultValidityDays.trim() === '' ? null : Number(d.defaultValidityDays);
  return {
    name: d.name.trim(),
    code: d.code.trim() || null,
    categoryId: d.categoryId || null,
    description: d.description.trim() || null,
    parentSkillId: existing?.parentSkillId ?? null,
    defaultAssessmentMethod: d.defaultAssessmentMethod.trim() || null,
    defaultValidityDays: validity,
    requiredCertificationTypeId: existing?.requiredCertificationTypeId ?? null,
    relations: (existing?.relations ?? []).map((r) => ({
      relatedSkillId: r.relatedSkillId,
      relationKind: r.relationKind,
      minLevelOrdinal: r.minLevelOrdinal ?? null,
    })),
    applicabilities: (existing?.applicabilities ?? []).map((a) => ({
      scopeKind: a.scopeKind,
      scopeId: a.scopeId ?? null,
      scopeValue: a.scopeValue ?? null,
    })),
    changeNote: existing ? 'UI skill catalog update' : 'UI skill catalog create',
    expectedRowVersion: existing?.rowVersion ?? undefined,
  };
}

export interface RequirementDraft {
  name: string;
  operationKey: string;
  operationName: string;
  workcellId: string;
  mode: 'All' | 'Any';
  minLevel: string;
  skillIds: string[];
  requiredCertificationTypeId: string;
  requireCurrentCertification: boolean;
  requireWorkcenterAssignment: boolean;
  requireEquipmentAuthorization: boolean;
  notes: string;
}

export function validateRequirementDraft(d: RequirementDraft): boolean {
  const name = d.name.trim();
  if (name.length < 2 || name.length > 150) return false;
  if (!d.operationKey.trim() && !d.operationName.trim() && !d.workcellId) return false;
  if (d.skillIds.length === 0 && !d.requireCurrentCertification && !d.requireEquipmentAuthorization) return false;
  if (d.requireCurrentCertification && !d.requiredCertificationTypeId) return false;
  const level = d.minLevel.trim() === '' ? null : Number(d.minLevel);
  if (level !== null && (!Number.isInteger(level) || level < 1 || level > 20)) return false;
  if (d.mode !== 'All' && d.mode !== 'Any') return false;
  return true;
}

export function buildRequirementPayload(
  d: RequirementDraft,
  expectedRowVersion?: string | null,
  existing?: QualificationRequirementView | null,
): Record<string, unknown> {
  const level = d.minLevel.trim() === '' ? null : Number(d.minLevel);
  return {
    name: d.name.trim(),
    operationKey: d.operationKey.trim() || null,
    operationName: d.operationName.trim() || null,
    workcellId: d.workcellId || null,
    equipmentId: existing?.equipmentId ?? null,
    productCategory: existing?.productCategory ?? null,
    mode: d.mode,
    minLevelOrdinal: level,
    requireVerified: true,
    requireCurrentCertification: d.requireCurrentCertification,
    requiredCertificationTypeId: d.requiredCertificationTypeId || null,
    requireEquipmentAuthorization: d.requireEquipmentAuthorization,
    requireWorkcenterAssignment: d.requireWorkcenterAssignment,
    isActive: existing?.isActive ?? true,
    notes: d.notes.trim() || null,
    skills: d.skillIds.map((skillId) => ({ skillId, minLevelOrdinal: level ?? 1, requireVerified: true })),
    expectedRowVersion: expectedRowVersion ?? null,
  };
}

export interface CertTypeDraft {
  code: string;
  name: string;
  issuingOrganization: string;
  requiredIssuingBody: string;
  description: string;
  defaultValidityMonths: string;
  renewalRequirements: string;
  isMandatory: boolean;
}

export function validateCertTypeDraft(d: CertTypeDraft): boolean {
  return d.code.trim().length >= 1 && d.code.trim().length <= 64
    && d.name.trim().length >= 2 && d.name.trim().length <= 150
    && (d.defaultValidityMonths.trim() === ''
      || (Number.isInteger(Number(d.defaultValidityMonths)) && Number(d.defaultValidityMonths) >= 1
        && Number(d.defaultValidityMonths) <= 240));
}

export function buildCertTypePayload(
  d: CertTypeDraft,
  expectedRowVersion?: string | null,
  existing?: CertificationTypeView | null,
): Record<string, unknown> {
  return {
    code: d.code.trim(),
    name: d.name.trim(),
    issuingOrganization: d.issuingOrganization.trim() || null,
    requiredIssuingBody: d.requiredIssuingBody.trim() || null,
    description: d.description.trim() || null,
    category: existing?.category ?? null,
    defaultValidityMonths: d.defaultValidityMonths.trim() === '' ? null : Number(d.defaultValidityMonths),
    renewalRequirements: d.renewalRequirements.trim() || null,
    isMandatory: d.isMandatory,
    applicableOperations: existing?.applicableOperations ?? [],
    applicableSkillIds: existing?.applicableSkillIds ?? [],
    isActive: existing?.isActive ?? true,
    expectedRowVersion: expectedRowVersion ?? existing?.rowVersion ?? null,
  };
}

export interface AvailabilityDraft {
  membershipId: string;
  kind: string;
  startLocal: string;
  endLocal: string;
  visibility: 'Operational' | 'Private';
  reason: string;
  submit: boolean;
}

export function validateAvailabilityDraft(d: AvailabilityDraft): boolean {
  const start = isoOrNull(d.startLocal);
  const end = isoOrNull(d.endLocal);
  return Boolean(d.membershipId && d.kind && start && end && new Date(end) > new Date(start));
}

export function buildAvailabilityPayload(d: AvailabilityDraft): Record<string, unknown> {
  return {
    membershipId: d.membershipId || null,
    kind: d.kind,
    startUtc: isoOrNull(d.startLocal),
    endUtc: isoOrNull(d.endLocal),
    timeZoneId: 'UTC',
    visibility: d.visibility,
    reason: d.reason.trim() || null,
    submit: d.submit,
  };
}

export interface DevelopmentDraft {
  membershipId: string;
  targetSkillId: string;
  targetLevelOrdinal: string;
  objective: string;
  mentorMembershipId: string;
  targetCompletionDate: string;
  assessmentRequired: boolean;
}

export function validateDevelopmentDraft(d: DevelopmentDraft): boolean {
  const level = Number(d.targetLevelOrdinal);
  return Boolean(d.membershipId && d.targetSkillId && d.objective.trim().length >= 3
    && Number.isInteger(level) && level >= 1 && level <= 20);
}

export function buildDevelopmentPayload(d: DevelopmentDraft): Record<string, unknown> {
  return {
    membershipId: d.membershipId,
    targetSkillId: d.targetSkillId,
    currentLevelOrdinal: null,
    targetLevelOrdinal: Number(d.targetLevelOrdinal),
    objective: d.objective.trim(),
    mentorMembershipId: d.mentorMembershipId || null,
    supervisorMembershipId: null,
    targetCompletionDate: d.targetCompletionDate || null,
    assessmentRequired: d.assessmentRequired,
    milestones: [],
  };
}

export function skillIsLegacy(skill: SkillCatalogItemView): boolean {
  return skill.source === 'Legacy' || !skill.code;
}

export function targetLevelName(levels: Record<number, string>, ordinal: number): string {
  return levels[ordinal] ?? `Level ${ordinal}`;
}

export function settingsPayload(
  view: WorkforceSettingsView,
  patch: Partial<{
    separationOfDutiesEnabled: boolean;
    allowSelfApprovalException: boolean;
    expiryWarningDaysCsv: string;
    underutilizedPercent: number;
    highWorkloadPercent: number;
    overloadedPercent: number;
    enforceStrictVerificationOnAssignment: boolean;
  }>,
): Record<string, unknown> {
  return {
    separationOfDutiesEnabled: patch.separationOfDutiesEnabled ?? view.separationOfDutiesEnabled,
    allowSelfApprovalException: patch.allowSelfApprovalException ?? view.allowSelfApprovalException,
    expiryWarningDaysCsv: patch.expiryWarningDaysCsv ?? view.expiryWarningDaysCsv,
    underutilizedPercent: patch.underutilizedPercent ?? view.underutilizedPercent,
    highWorkloadPercent: patch.highWorkloadPercent ?? view.highWorkloadPercent,
    overloadedPercent: patch.overloadedPercent ?? view.overloadedPercent,
    enforceStrictVerificationOnAssignment:
      patch.enforceStrictVerificationOnAssignment ?? view.enforceStrictVerificationOnAssignment,
    expectedRowVersion: view.rowVersion,
  };
}
