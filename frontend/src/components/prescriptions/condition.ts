// Module 03: safe declarative condition AST evaluator + effective-value
// resolution. Mirror of PrescriptionConditionEvaluator.cs; evaluates only the
// closed comparator set against JSON-like values. No eval/Function/regex/SQL.

import type {
  PrescriptionCondition,
  PrescriptionFieldSchema,
  PrescriptionTemplateSchema,
  PrescriptionValueMap,
} from './model';

function isGroup(condition: PrescriptionCondition): boolean {
  return typeof condition.combinator === 'string' && condition.combinator.trim().length > 0;
}

function hasValue(value: unknown): boolean {
  if (value === null || value === undefined) return false;
  if (typeof value === 'string') return value.trim().length > 0;
  if (Array.isArray(value)) return value.length > 0;
  if (typeof value === 'object') return Object.keys(value as Record<string, unknown>).length > 0;
  return true;
}

function scalarEquals(actual: unknown, expected: string | null | undefined, type: string): boolean {
  if (expected === null || expected === undefined) return false;
  if (typeof actual === 'boolean') {
    return actual ? expected.toLowerCase() === 'true' : expected.toLowerCase() === 'false';
  }
  if (typeof actual === 'number') {
    const parsed = Number(expected);
    return Number.isFinite(parsed) && actual === parsed;
  }
  if (typeof actual === 'string') {
    const exp = type === 'select' || type === 'radio' || type === 'shadeSelector' || type === 'catalogItem' || type === 'materialSelector'
      ? expected.trim()
      : expected.trim();
    return actual.trim() === exp;
  }
  return false;
}

function matches(actual: unknown, expected: string | null | undefined, type: string, field?: PrescriptionFieldSchema): boolean {
  if (expected === null || expected === undefined) return false;
  if (Array.isArray(actual)) {
    // For selector fields (catalog/material) the stored value is a scalar id
    // even when multiple is set; an array condition matches any element.
    return actual.some((item) => scalarEquals(item, expected, type));
  }
  if (type === 'toothSelector' && field?.multiple) {
    return Array.isArray(actual) && (actual as unknown[]).some((item) => scalarEquals(item, expected, 'text'));
  }
  return scalarEquals(actual, expected, type);
}

function compare(actual: unknown, expected: string | null | undefined, type: string): number {
  if (expected === null || expected === undefined) return 0;
  if (type === 'date' || type === 'datetime') {
    if (typeof actual !== 'string') return 0;
    const a = Date.parse(type === 'date' ? `${actual}T00:00:00Z` : actual);
    const b = Date.parse(type === 'date' ? `${expected}T00:00:00Z` : expected);
    if (!Number.isFinite(a) || !Number.isFinite(b)) return 0;
    return a === b ? 0 : a > b ? 1 : -1;
  }
  const left = typeof actual === 'number' ? actual : Number(String(actual ?? '').trim());
  const right = Number(expected);
  if (String(actual ?? '').trim() === '' || !Number.isFinite(left) || expected.trim() === '' || !Number.isFinite(right)) return 0;
  return left === right ? 0 : left > right ? 1 : -1;
}

export function evaluateCondition(
  condition: PrescriptionCondition | null | undefined,
  values: PrescriptionValueMap,
  fields: ReadonlyMap<string, PrescriptionFieldSchema>,
): boolean {
  if (!condition) return true;
  if (isGroup(condition)) {
    const children = condition.children ?? [];
    if (children.length === 0) return false;
    return condition.combinator?.trim().toLowerCase() === 'or'
      ? children.some((child) => evaluateCondition(child, values, fields))
      : children.every((child) => evaluateCondition(child, values, fields));
  }
  if (!condition.field || !condition.operator) return false;
  const field = fields.get(condition.field);
  const type = field?.type ?? 'text';
  const actual = values[condition.field];
  const present = actual !== null && actual !== undefined;
  const op = condition.operator;
  if (op === 'exists') return present && hasValue(actual);
  if (op === 'notExists') return !present || !hasValue(actual);
  if (op === 'equals') return present && matches(actual, condition.value, type, field);
  if (op === 'notEquals') return !present || !matches(actual, condition.value, type, field);
  if (op === 'in') return present && (condition.values ?? []).some((value) => matches(actual, value, type, field));
  if (op === 'notIn') return !present || !(condition.values ?? []).some((value) => matches(actual, value, type, field));
  if (op === 'greaterThan') return present && compare(actual, condition.value, type) > 0;
  if (op === 'lessThan') return present && compare(actual, condition.value, type) < 0;
  return false;
}

export function fieldMap(schema: PrescriptionTemplateSchema): Map<string, PrescriptionFieldSchema> {
  const out = new Map<string, PrescriptionFieldSchema>();
  for (const section of schema.sections ?? []) {
    for (const field of section.fields ?? []) {
      if (!out.has(field.key)) out.set(field.key, field);
    }
  }
  return out;
}

/**
 * Effective values: fields hidden by visibility conditions are omitted before
 * later conditions evaluate, matching server-side behavior. Dependencies are
 * resolved in declaration order; cyclic schemas cannot be published, and
 * cycles simply evaluate with the values present so far.
 */
export function effectiveValues(
  schema: PrescriptionTemplateSchema,
  rawValues: PrescriptionValueMap,
): PrescriptionValueMap {
  const fields = fieldMap(schema);
  const effective: PrescriptionValueMap = {};
  for (const section of [...(schema.sections ?? [])].sort((a, b) => a.order - b.order)) {
    for (const field of [...(section.fields ?? [])].sort((a, b) => a.order - b.order)) {
      if (!Object.prototype.hasOwnProperty.call(rawValues, field.key)) continue;
      const value = rawValues[field.key];
      if (value === null || value === undefined) continue;
      if (field.visibility && !evaluateCondition(field.visibility, effective, fields)) continue;
      effective[field.key] = value;
    }
  }
  return effective;
}

export function computeVisibility(
  schema: PrescriptionTemplateSchema,
  rawValues: PrescriptionValueMap,
): Record<string, boolean> {
  const fields = fieldMap(schema);
  const effective: PrescriptionValueMap = {};
  const visibility: Record<string, boolean> = {};
  for (const section of [...(schema.sections ?? [])].sort((a, b) => a.order - b.order)) {
    for (const field of [...(section.fields ?? [])].sort((a, b) => a.order - b.order)) {
      const visible = !field.visibility || evaluateCondition(field.visibility, effective, fields);
      visibility[field.key] = visible;
      if (!visible) continue;
      const value = rawValues[field.key];
      if (value !== null && value !== undefined) effective[field.key] = value;
    }
  }
  return visibility;
}

/** Remove values for hidden fields (only keys present in the value map). */
export function pruneHiddenValues(
  schema: PrescriptionTemplateSchema,
  rawValues: PrescriptionValueMap,
): PrescriptionValueMap {
  const visibility = computeVisibility(schema, rawValues);
  const out: PrescriptionValueMap = {};
  for (const [key, value] of Object.entries(rawValues)) {
    if (visibility[key] === false) continue;
    out[key] = value;
  }
  return out;
}

export function isRequiredNow(
  field: PrescriptionFieldSchema,
  effective: PrescriptionValueMap,
  fields: ReadonlyMap<string, PrescriptionFieldSchema>,
): boolean {
  if (field.required) return true;
  return !!field.requiredWhen && evaluateCondition(field.requiredWhen, effective, fields);
}

export function activeRules(
  schema: PrescriptionTemplateSchema,
  effective: PrescriptionValueMap,
  fields: ReadonlyMap<string, PrescriptionFieldSchema>,
): Set<string> {
  const active = new Set<string>();
  for (const rule of schema.rules ?? []) {
    if (!rule.when || evaluateCondition(rule.when, effective, fields)) active.add(rule.key);
  }
  return active;
}
