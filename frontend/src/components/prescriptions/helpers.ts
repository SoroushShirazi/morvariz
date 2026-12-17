// Module 03: pure helpers for dynamic prescription forms (tested by vitest).

import { activeRules, effectiveValues, fieldMap, isRequiredNow } from './condition';
import {
  ATTACHMENT_CONTENT_TYPES,
  fieldLabel,
  isMultiValueField,
  localized,
  type PrescriptionFieldSchema,
  type PrescriptionTemplateSchema,
  type PrescriptionUploadView,
  type PrescriptionValueMap,
  type PrescriptionValidationIssue,
} from './model';

export interface PrescriptionFieldOption {
  value: string;
  label: string;
  hint?: string;
  active: boolean;
  systemCode?: string;
}

export interface PrescriptionFieldErrors {
  byField: Record<string, string[]>;
  general: string[];
}

export function fieldLabelWithLang(
  field: PrescriptionFieldSchema,
  lang: string,
  defaultLanguage: string,
): string {
  return fieldLabel(field, lang, defaultLanguage);
}

export function fieldHelp(field: PrescriptionFieldSchema, lang: string, defaultLanguage: string): string {
  return localized(field.helpTexts, lang, defaultLanguage, '');
}

export function fieldPlaceholder(field: PrescriptionFieldSchema, lang: string, defaultLanguage: string): string {
  return localized(field.placeholders, lang, defaultLanguage, '');
}

/** Resolve options for a choice field (static schema options or catalog lists). */
export function resolveFieldOptions(
  field: PrescriptionFieldSchema,
  lang: string,
  defaultLanguage: string,
  lookups?: {
    shadeSystems: { code: string; name: string; isActive: boolean }[];
    shadeValues: { code: string; name: string; systemCode: string; systemName: string; isActive: boolean }[];
    catalogItems: { itemId: string; code: string; name: string; category: string; unit: string; isActive: boolean }[];
    materials: { itemId: string; sku: string; name: string; manufacturer?: string | null; category: string; unit: string; isActive: boolean }[];
  } | null,
  values?: PrescriptionValueMap,
): PrescriptionFieldOption[] {
  const source = field.optionsSource ?? (field.type === 'catalogItem' ? 'catalogItems'
    : field.type === 'materialSelector' ? 'materials'
      : field.type === 'shadeSelector' ? 'shadeValues' : 'static');
  if (source === 'shadeSystems' && lookups) {
    return lookups.shadeSystems.filter((s) => s.isActive).map((s) => ({ value: s.code, label: s.name, active: true }));
  }
  if (source === 'shadeValues' && lookups) {
    const sysFromField = field.shadeSystemFieldKey && values && typeof values[field.shadeSystemFieldKey] === 'string'
      ? String(values[field.shadeSystemFieldKey])
      : null;
    const selectedSystem = (sysFromField || field.optionsFilter || '').trim();
    return lookups.shadeValues
      .filter((s) => s.isActive && (!selectedSystem || s.systemCode.toLowerCase() === selectedSystem.toLowerCase()))
      .map((s) => ({ value: s.code, label: `${s.name} · ${s.systemName}`, active: true, systemCode: s.systemCode }));
  }
  if (source === 'catalogItems' && lookups) {
    const filter = (field.optionsFilter ?? '').trim().toLowerCase();
    return lookups.catalogItems
      .filter((i) => i.isActive && (!filter || i.category.toLowerCase() === filter))
      .map((i) => ({ value: i.itemId, label: `${i.name} (${i.code})`, hint: i.category, active: true }));
  }
  if (source === 'materials' && lookups) {
    const filter = (field.optionsFilter ?? '').trim().toLowerCase();
    return lookups.materials
      .filter((m) => m.isActive && (!filter || m.category.toLowerCase() === filter))
      .map((m) => ({
        value: m.itemId,
        label: m.manufacturer ? `${m.name} — ${m.manufacturer}` : m.name,
        hint: m.sku,
        active: true,
      }));
  }
  return [...(field.options ?? [])]
    .filter((o) => o.isActive !== false)
    .map((o) => ({ value: o.value, label: localized(o.labels, lang, defaultLanguage, o.value), active: true }));
}

export function normalizedFieldDisplay(
  field: PrescriptionFieldSchema,
  value: unknown,
  lang: string,
  defaultLanguage: string,
  lookups?: Parameters<typeof resolveFieldOptions>[3],
  values?: PrescriptionValueMap,
  uploads?: Record<string, PrescriptionUploadView>,
): string {
  if (value === null || value === undefined || value === '') return '';
  if (field.type === 'boolean') return String(value) === 'true' ? '✓' : '—';
  if (field.type === 'toothSelector') {
    const list = Array.isArray(value) ? value.map(String) : [String(value)];
    return [...new Set(list.filter(Boolean))].join(', ');
  }
  if (field.type === 'attachment') {
    const list = Array.isArray(value) ? value.map(String) : [];
    return list.map((id) => uploads?.[id]?.fileName ?? id.slice(0, 8)).join(', ');
  }
  if (field.type === 'catalogItem' || field.type === 'materialSelector' || field.type === 'shadeSelector' || field.type === 'select' || field.type === 'radio' || field.type === 'multiselect' || field.type === 'checkboxGroup') {
    const options = resolveFieldOptions(field, lang, defaultLanguage, lookups, values);
    const byValue = new Map(options.map((o) => [o.value, o.label]));
    if (Array.isArray(value)) {
      return value.map((v) => byValue.get(String(v)) ?? String(v)).join('، ');
    }
    return byValue.get(String(value)) ?? String(value);
  }
  return String(value);
}

export function localizeIssue(
  issue: PrescriptionValidationIssue,
  lang: string,
  t: Record<string, string>,
): string {
  // Server messages are English descriptions; field errors map to localized
  // generic copy where possible, while preserving specific rule messages.
  const label = t[`rxIssue_${issue.code}` as keyof typeof t];
  if (typeof label === 'string' && label.length > 0) return label;
  if (issue.code === 'field_required' || issue.code === 'binding_required') return t.rxFieldRequired;
  if (issue.code === 'rule_required') return issue.message || t.rxFieldRequired;
  if (lang === 'en') return issue.message || t.rxFieldInvalid;
  return issue.message || t.rxFieldInvalid;
}

export function groupIssues(
  issues: PrescriptionValidationIssue[] | null | undefined,
): PrescriptionFieldErrors {
  const byField: Record<string, string[]> = {};
  const general: string[] = [];
  for (const issue of issues ?? []) {
    const key = issue.fieldKey && issue.fieldKey.trim().length > 0 ? issue.fieldKey : '';
    if (key) {
      (byField[key] ??= []).push(issue.message || issue.code);
    } else {
      general.push(issue.message || issue.code);
    }
  }
  return { byField, general };
}

/** Assign structural path errors from draft validation (e.g. values.x) to a field bucket. */
export function groupDraftIssues(issues: PrescriptionValidationIssue[]): PrescriptionFieldErrors {
  const byField: Record<string, string[]> = {};
  const general: string[] = [];
  for (const issue of issues) {
    let key = issue.fieldKey ?? '';
    if (!key && issue.path.startsWith('values.')) {
      const rest = issue.path.slice('values.'.length);
      key = rest.split('.')[0] ?? '';
    }
    if (key) (byField[key] ??= []).push(issue.message || issue.code);
    else general.push(issue.message || issue.code);
  }
  return { byField, general };
}

export function issuesFromProblem(
  error: unknown,
): { byField: Record<string, string[]>; general: string[] } {
  const out = { byField: {} as Record<string, string[]>, general: [] as string[] };
  const anyErr = error as { problem?: { errors?: Record<string, string[]>; detail?: string; title?: string; status?: number } } | null;
  const errors = anyErr?.problem?.errors;
  if (errors && typeof errors === 'object') {
    for (const [key, messages] of Object.entries(errors)) {
      if (!Array.isArray(messages) || messages.length === 0) continue;
      if (key === 'values' || key === 'schema' || key === 'general' || key === '') out.general.push(...messages);
      else if (key.startsWith('values.')) {
        const fieldKey = key.slice('values.'.length).split('.')[0];
        (out.byField[fieldKey] ??= []).push(...messages);
      } else (out.byField[key] ??= []).push(...messages);
    }
  }
  if (Object.keys(out.byField).length === 0 && out.general.length === 0 && anyErr?.problem) {
    const fallback = anyErr.problem.detail ?? anyErr.problem.title;
    if (fallback) out.general.push(fallback);
  }
  return out;
}

/** Client-side lightweight review check mirrors the safe mandatory rules;
 * no claim of server authority — server validation remains the gate. */
export function reviewChecklist(
  schema: PrescriptionTemplateSchema,
  values: PrescriptionValueMap,
  lang: string,
  defaultLanguage: string,
): { missing: { fieldKey: string; label: string }[]; rules: { key: string; message: string; fieldKeys: string[] }[] } {
  const effective = effectiveValues(schema, values);
  const fields = fieldMap(schema);
  const missing: { fieldKey: string; label: string }[] = [];
  for (const field of fields.values()) {
    if (!isRequiredNow(field, effective, fields)) continue;
    const value = effective[field.key];
    const empty = value === null || value === undefined
      || (typeof value === 'string' && value.trim() === '')
      || (Array.isArray(value) && value.length === 0);
    if (empty) missing.push({ fieldKey: field.key, label: fieldLabel(field, lang, defaultLanguage) });
  }
  const rulesOut: { key: string; message: string; fieldKeys: string[] }[] = [];
  for (const ruleKey of activeRules(schema, effective, fields)) {
    const rule = (schema.rules ?? []).find((r) => r.key === ruleKey);
    if (!rule) continue;
    const violations: string[] = [];
    for (const key of rule.requiredFields ?? []) {
      const val = effective[key];
      const empty = val === null || val === undefined
        || (typeof val === 'string' && val.trim() === '')
        || (Array.isArray(val) && val.length === 0);
      if (empty) violations.push(key);
    }
    for (const key of rule.forbiddenFields ?? []) {
      const val = effective[key];
      const empty = val === null || val === undefined
        || (typeof val === 'string' && val.trim() === '');
      if (!empty) violations.push(key);
    }
    if (violations.length > 0) {
      rulesOut.push({
        key: rule.key,
        message: localized(rule.message, lang, defaultLanguage, rule.key),
        fieldKeys: [...new Set(violations)],
      });
    }
  }
  return { missing, rules: rulesOut };
}

export function isHiddenValue(schema: PrescriptionTemplateSchema, fieldKey: string, values: PrescriptionValueMap): boolean {
  const effective = effectiveValues(schema, values);
  const field = fieldMap(schema).get(fieldKey);
  if (!field || !field.visibility) return false;
  return Object.prototype.hasOwnProperty.call(values, field.key) && !Object.prototype.hasOwnProperty.call(effective, field.key);
}

export function validateUploadCandidate(
  file: { name: string; type: string; size: number },
  field: PrescriptionFieldSchema,
  existingCount: number,
): string | null {
  const cfg = field.attachment;
  if (!cfg) return 'rxUploadConfigMissing';
  const allowed = cfg.allowedContentTypes ?? [];
  if (!allowed.includes(file.type)) return 'rxUploadFormatNotAllowed';
  if (file.size <= 0) return 'rxUploadEmpty';
  if (file.size > cfg.maxFileSizeBytes) return 'rxUploadTooLarge';
  if (existingCount >= cfg.maxFiles) return 'rxUploadMaxFiles';
  return null;
}

export function formatBytes(bytes: number): string {
  if (!Number.isFinite(bytes) || bytes <= 0) return '0 B';
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

export function formatContentTypes(types: string[] | undefined): string {
  return (types ?? [])
    .map((type) => ATTACHMENT_CONTENT_TYPES.find((entry) => entry.type === type)?.label ?? type)
    .join(', ');
}

export function newIdempotencyKey(prefix = 'rx'): string {
  try {
    if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
      return `${prefix}-${crypto.randomUUID()}`.slice(0, 100);
    }
  } catch {
    /* fall through to time-based key */
  }
  return `${prefix}-${Date.now()}-${Math.random().toString(36).slice(2, 12)}`.slice(0, 100);
}

export function downloadBlob(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  link.rel = 'noopener';
  document.body.appendChild(link);
  link.click();
  link.remove();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}

export function ensureFieldDefaults(
  schema: PrescriptionTemplateSchema,
  initial: PrescriptionValueMap = {},
): PrescriptionValueMap {
  const out: PrescriptionValueMap = { ...initial };
  for (const field of fieldMap(schema).values()) {
    if (out[field.key] !== undefined) continue;
    if (field.defaultValue !== null && field.defaultValue !== undefined && field.defaultValue !== '') {
      if (isMultiValueField(field) && field.type !== 'toothSelector' && field.type !== 'attachment') {
        out[field.key] = field.defaultValue.split(',').map((s) => s.trim()).filter(Boolean);
      } else out[field.key] = field.defaultValue;
    }
  }
  return out;
}
