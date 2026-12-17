// Module 03: structured non-code condition + cross-field rule editors for the
// prescription template builder. Builds only the closed condition AST.

import { Plus, Trash2 } from 'lucide-react';
import { useLang } from '../../i18n/lang';
import { SecondaryButton, Select, TextInput } from '../ui';
import {
  conditionSummary,
  fieldLabel,
  localized,
  newPrescriptionField,
  PRESCRIPTION_OPERATORS,
  type PrescriptionCondition,
  type PrescriptionFieldRuleSchema,
  type PrescriptionFieldSchema,
  type PrescriptionLocalizedMap,
} from './model';

function isGroup(condition: PrescriptionCondition): boolean {
  return typeof condition.combinator === 'string' && condition.combinator.trim().length > 0;
}

function defaultClause(fields: PrescriptionFieldSchema[], selfKey?: string | null): PrescriptionCondition {
  const first = fields.find((f) => f.key !== selfKey) ?? fields[0] ?? newPrescriptionField({
    key: 'field', type: 'text', labels: { en: 'Field' }, order: 1,
  });
  return { field: first.key, operator: 'exists' };
}

export function PrescriptionConditionEditor({
  value,
  onChange,
  fields,
  selfKey,
  disabled = false,
}: {
  value?: PrescriptionCondition | null;
  onChange: (next: PrescriptionCondition | null) => void;
  fields: PrescriptionFieldSchema[];
  selfKey?: string | null;
  disabled?: boolean;
}) {
  const { t, lang } = useLang();
  const available = fields.filter((f) => f.key !== selfKey);
  const operatorLabels: Record<string, string> = {
    equals: t.rxOpEquals,
    notEquals: t.rxOpNotEquals,
    in: t.rxOpIn,
    notIn: t.rxOpNotIn,
    exists: t.rxOpExists,
    notExists: t.rxOpNotExists,
    greaterThan: t.rxOpGreaterThan,
    lessThan: t.rxOpLessThan,
  };

  if (!value) {
    return (
      <button
        type="button"
        disabled={disabled}
        onClick={() => {
          if (available.length === 0) return;
          onChange({ combinator: 'and', children: [defaultClause(fields, selfKey)] });
        }}
        className="inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-sm)] border border-dashed border-[var(--border-strong)] bg-[var(--surface)] px-3 py-2 text-xs font-semibold hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] disabled:opacity-50"
      >
        <Plus aria-hidden className="h-3.5 w-3.5" />
        {t.rxAddConditionGroup}
      </button>
    );
  }

  const group: PrescriptionCondition = isGroup(value)
    ? value
    : { combinator: 'and', children: [value] };
  const children = group.children ?? [];
  const combinator = group.combinator?.toLowerCase() === 'or' ? 'or' : 'and';

  function commit(patch: Partial<PrescriptionCondition>) {
    onChange({ ...group, combinator, children, ...patch });
  }

  function updateClause(index: number, patch: Partial<PrescriptionCondition>) {
    const next = children.map((child, i) => (i === index ? { ...child, ...patch } : child));
    commit({ children: next });
  }

  function removeClause(index: number) {
    const next = children.filter((_, i) => i !== index);
    onChange(next.length === 0 ? null : { ...group, combinator, children: next });
  }

  return (
    <div className="flex min-w-0 flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
      <div className="flex flex-wrap items-end justify-between gap-2">
        <label className="flex min-w-[150px] flex-1 flex-col gap-1 text-[0.6875rem] font-semibold st-mute">
          {t.rxCombinator}
          <Select
            value={combinator}
            disabled={disabled}
            aria-label={t.rxCombinator}
            onChange={(e) => commit({ combinator: e.target.value })}
          >
            <option value="and">{t.rxAnd}</option>
            <option value="or">{t.rxOr}</option>
          </Select>
        </label>
        {!disabled ? (
          <button
            type="button"
            onClick={() => onChange(null)}
            className="inline-flex min-h-[44px] items-center gap-1 rounded-[var(--r-sm)] px-2.5 text-xs font-semibold text-[var(--err)] hover:bg-[var(--err-soft)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
          >
            <Trash2 aria-hidden className="h-3.5 w-3.5" />
            {t.rxClearCondition}
          </button>
        ) : null}
      </div>
      <ul className="flex min-w-0 flex-col gap-2">
        {children.map((child, index) => {
          if (isGroup(child)) {
            return (
              <li key={index} className="flex min-w-0 flex-wrap items-center gap-2 rounded-[var(--r-sm)] bg-[var(--surface)] p-2 text-xs">
                <code className="min-w-0 flex-1 break-all">{conditionSummary(child)}</code>
                {!disabled ? (
                  <button
                    type="button"
                    aria-label={t.rxRemove}
                    onClick={() => removeClause(index)}
                    className="grid h-11 w-11 place-items-center rounded-[var(--r-sm)] text-[var(--err)] hover:bg-[var(--err-soft)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                  >
                    <Trash2 aria-hidden className="h-3.5 w-3.5" />
                  </button>
                ) : null}
              </li>
            );
          }
          const op = child.operator ?? 'exists';
          const needsValue = op !== 'exists' && op !== 'notExists';
          const multi = op === 'in' || op === 'notIn';
          return (
            <li key={index} className="flex min-w-0 flex-wrap items-end gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2">
              <label className="flex min-w-[130px] flex-1 flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                {t.rxFieldReference}
                <Select
                  value={child.field ?? ''}
                  disabled={disabled}
                  aria-label={t.rxFieldReference}
                  onChange={(e) => updateClause(index, {
                    field: e.target.value,
                    operator: op,
                    value: op === 'exists' || op === 'notExists' ? undefined : child.value ?? '',
                    values: multi ? child.values ?? [] : undefined,
                  })}
                >
                  {available.length === 0 ? <option value="">{t.rxNoFields}</option> : null}
                  {available.map((f) => (
                    <option key={f.key} value={f.key}>{fieldLabel(f, lang, undefined)} ({f.key})</option>
                  ))}
                </Select>
              </label>
              <label className="flex min-w-[110px] flex-1 flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                {t.rxOperator}
                <Select
                  value={op}
                  disabled={disabled}
                  aria-label={t.rxOperator}
                  onChange={(e) => {
                    const nextOp = e.target.value;
                    const nextMulti = nextOp === 'in' || nextOp === 'notIn';
                    updateClause(index, {
                      operator: nextOp,
                      value: nextOp === 'exists' || nextOp === 'notExists' ? undefined : child.value ?? '',
                      values: nextMulti ? child.values ?? [] : undefined,
                    });
                  }}
                >
                  {PRESCRIPTION_OPERATORS.map((operator) => (
                    <option key={operator} value={operator}>{operatorLabels[operator]}</option>
                  ))}
                </Select>
              </label>
              {needsValue ? (
                <label className="flex min-w-[140px] flex-[1.2] flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                  {multi ? t.rxConditionValues : t.rxConditionValue}
                  <TextInput
                    value={multi ? (child.values ?? []).join(', ') : (child.value ?? '')}
                    disabled={disabled}
                    aria-label={multi ? t.rxConditionValues : t.rxConditionValue}
                    placeholder={multi ? t.rxCommaValues : t.rxConditionValue}
                    onChange={(e) => {
                      if (multi) {
                        const list = e.target.value.split(',').map((s) => s.trim()).filter(Boolean);
                        updateClause(index, { values: list });
                      } else {
                        updateClause(index, { value: e.target.value });
                      }
                    }}
                  />
                </label>
              ) : null}
              {!disabled ? (
                <button
                  type="button"
                  aria-label={t.rxRemove}
                  title={t.rxRemove}
                  onClick={() => removeClause(index)}
                  className="grid h-11 w-11 shrink-0 place-items-center rounded-[var(--r-sm)] text-[var(--err)] hover:bg-[var(--err-soft)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                >
                  <Trash2 aria-hidden className="h-3.5 w-3.5" />
                </button>
              ) : null}
            </li>
          );
        })}
      </ul>
      {!disabled ? (
        <SecondaryButton
          type="button"
          disabled={available.length === 0}
          onClick={() => commit({ children: [...children, defaultClause(fields, selfKey)] })}
          className="!min-h-[44px] self-start text-xs"
        >
          <Plus aria-hidden className="h-3.5 w-3.5" />
          {t.rxAddClause}
        </SecondaryButton>
      ) : null}
    </div>
  );
}

function setLocalized(map: PrescriptionLocalizedMap, lang: string, value: string, supported: string[]): PrescriptionLocalizedMap {
  const next: PrescriptionLocalizedMap = { ...map, [lang]: value };
  for (const code of supported) {
    if (typeof next[code] !== 'string' || next[code].trim().length === 0) next[code] = value;
  }
  return next;
}

export function PrescriptionRulesEditor({
  rules,
  onChange,
  fields,
  editLang,
  supportedLanguages,
  defaultLanguage,
  disabled = false,
}: {
  rules: PrescriptionFieldRuleSchema[];
  onChange: (rules: PrescriptionFieldRuleSchema[]) => void;
  fields: PrescriptionFieldSchema[];
  editLang: string;
  supportedLanguages: string[];
  defaultLanguage: string;
  disabled?: boolean;
}) {
  const { t, lang } = useLang();

  function addRule() {
    let i = rules.length + 1;
    const keys = new Set(rules.map((r) => r.key));
    let key = `rule_${i}`;
    while (keys.has(key)) { i += 1; key = `rule_${i}`; }
    const label = t.rxRules;
    onChange([
      ...rules,
      {
        key,
        when: null,
        requiredFields: [],
        forbiddenFields: [],
        message: localizedMapAll(supportedLanguages, label),
      },
    ]);
  }

  function updateRule(index: number, patch: Partial<PrescriptionFieldRuleSchema>) {
    onChange(rules.map((rule, i) => (i === index ? { ...rule, ...patch } : rule)));
  }

  function toggleList(index: number, prop: 'requiredFields' | 'forbiddenFields', key: string) {
    const rule = rules[index];
    const current = rule[prop] ?? [];
    const next = current.includes(key) ? current.filter((x) => x !== key) : [...current, key];
    updateRule(index, { [prop]: next });
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      {rules.length === 0 ? (
        <p className="text-xs st-mute">{t.rxNoChanges}</p>
      ) : (
        <ol className="flex min-w-0 flex-col gap-3">
          {rules.map((rule, index) => (
            <li key={rule.key || index} className="flex min-w-0 flex-col gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
              <div className="flex flex-wrap items-end gap-2">
                <label className="flex min-w-[150px] flex-1 flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                  {t.rxRuleKey}
                  <TextInput
                    value={rule.key}
                    disabled={disabled}
                    dir="ltr"
                    maxLength={64}
                    aria-label={t.rxRuleKey}
                    onChange={(e) => updateRule(index, { key: e.target.value.trim() })}
                  />
                </label>
                {!disabled ? (
                  <button
                    type="button"
                    onClick={() => onChange(rules.filter((_, i) => i !== index))}
                    className="inline-flex min-h-[44px] items-center gap-1 rounded-[var(--r-sm)] px-2.5 text-xs font-semibold text-[var(--err)] hover:bg-[var(--err-soft)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                  >
                    <Trash2 aria-hidden className="h-3.5 w-3.5" />
                    {t.rxRemove}
                  </button>
                ) : null}
              </div>
              <div className="flex min-w-0 flex-col gap-1">
                <span className="text-[0.625rem] font-semibold st-mute">{t.rxRuleWhenHint ?? t.rxCombinator}</span>
                <PrescriptionConditionEditor
                  value={rule.when}
                  onChange={(when) => updateRule(index, { when })}
                  fields={fields}
                  disabled={disabled}
                />
              </div>
              <div className="grid gap-2 sm:grid-cols-2">
                {(['requiredFields', 'forbiddenFields'] as const).map((prop) => (
                  <fieldset key={prop} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2">
                    <legend className="px-1 text-[0.6875rem] font-semibold">
                      {prop === 'requiredFields' ? t.rxRuleRequiredFields : t.rxRuleForbiddenFields}
                    </legend>
                    <div className="flex flex-wrap gap-1">
                      {fields.map((field) => {
                        const checked = (rule[prop] ?? []).includes(field.key);
                        return (
                          <label
                            key={field.key}
                            className={`inline-flex min-h-[44px] cursor-pointer items-center gap-1.5 rounded-[var(--r-pill)] border px-2.5 text-[0.6875rem] font-semibold ${
                              checked
                                ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                                : 'border-[var(--border)] bg-[var(--surface)] hover:border-[var(--accent)]'
                            }`}
                          >
                            <input
                              type="checkbox"
                              checked={checked}
                              disabled={disabled}
                              onChange={() => toggleList(index, prop, field.key)}
                              className="h-3.5 w-3.5 accent-[var(--accent)]"
                            />
                            <span className="break-words">{fieldLabel(field, lang, defaultLanguage)}</span>
                          </label>
                        );
                      })}
                    </div>
                  </fieldset>
                ))}
              </div>
              <label className="flex min-w-0 flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                {t.rxRuleMessage} ({editLang.toUpperCase()})
                <TextInput
                  value={localized(rule.message, editLang, defaultLanguage, '')}
                  disabled={disabled}
                  maxLength={300}
                  onChange={(e) => updateRule(index, { message: setLocalized(rule.message ?? {}, editLang, e.target.value, supportedLanguages) })}
                />
              </label>
            </li>
          ))}
        </ol>
      )}
      {!disabled ? (
        <SecondaryButton type="button" onClick={addRule} className="self-start text-xs">
          <Plus aria-hidden className="h-3.5 w-3.5" />
          {t.rxAddRule}
        </SecondaryButton>
      ) : null}
    </div>
  );
}

export function localizedMapAll(langs: string[], value: string): PrescriptionLocalizedMap {
  const out: PrescriptionLocalizedMap = {};
  for (const lang of langs) out[lang] = value;
  return out;
}

export function setLocalizedValue(
  map: PrescriptionLocalizedMap,
  lang: string,
  value: string,
  supported: string[],
): PrescriptionLocalizedMap {
  return setLocalized(map, lang, value, supported);
}
