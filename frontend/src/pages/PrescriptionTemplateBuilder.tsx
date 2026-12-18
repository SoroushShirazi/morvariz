// Module 03: premium configurable prescription template builder.
// Declarative schema editing only (sections, fields, safe conditions,
// cross-field rules, attachments, lookups, validation, preview, publish,
// immutable version history + compare). No code is evaluated or stored.

import { useEffect, useMemo, useState } from 'react';
import { Link, useParams } from 'react-router';
import {
  AlertTriangle, ArrowLeft, CheckCircle2, ChevronDown, ChevronUp, Copy, Eye,
  Monitor, Plus, RefreshCw, Save, Send, Smartphone, Trash2, X,
} from 'lucide-react';
import { api } from '../api/client';
import { useLang } from '../i18n/lang';
import { strings } from '../i18n/strings';
import { formatDateTime } from '../i18n/format';
import {
  Button, Empty, ErrorBox, Page, Pill, SecondaryButton, Section, SegmentedControl, Select, Skeleton, TextArea, TextInput,
} from '../components/ui';
import { useApi } from '../components/useApi';
import {
  PrescriptionConditionEditor, PrescriptionRulesEditor, setLocalizedValue,
} from '../components/prescriptions/PrescriptionTemplateEditors';
import { PrescriptionFormRenderer, RX_OPERATOR_LABEL_KEYS } from '../components/prescriptions/PrescriptionFormRenderer';
import {
  ATTACHMENT_CONTENT_TYPES, cloneSchema, compatibleBindingsForType, conditionSummary, fieldLabel,
  localized, newPrescriptionField, newPrescriptionSchema, optionsSourceForType,
  PRESCRIPTION_FIELD_TYPES, PRESCRIPTION_LANGUAGES,
  sectionLabel, type PrescriptionFieldSchema,
  type PrescriptionLookupCatalog, type PrescriptionSchemaCompatibilityNote,
  type PrescriptionSchemaFieldChange, type PrescriptionTemplateDetails, type PrescriptionTemplateSchema,
  type PrescriptionTemplateValidateView, type PrescriptionTemplateVersionDetail,
  type PrescriptionTemplateVersionSummary, type PrescriptionVersionCompareView, type PrescriptionValueMap,
} from '../components/prescriptions/model';

function statusTone(status: string): 'ok' | 'warn' | 'mute' {
  if (status === 'Published') return 'ok';
  if (status === 'Draft') return 'warn';
  return 'mute';
}

function langName(code: string): string {
  if (code === 'fa') return 'فارسی';
  if (code === 'ar') return 'العربية';
  if (code === 'de') return 'Deutsch';
  if (code === 'ru') return 'Русский';
  return 'English';
}

function statusText(t: Record<string, string>, status: string): string {
  if (status === 'Draft') return t.rxStatusDraft;
  if (status === 'Published') return t.rxStatusPublished;
  if (status === 'Archived') return t.rxStatusArchived;
  return status;
}

function coreDict(lang: string) {
  const key = (PRESCRIPTION_LANGUAGES as readonly string[]).includes(lang) ? lang : 'en';
  return strings[key as keyof typeof strings];
}

function labelsForCore(kind: string, supported: string[]): Record<string, string> {
  const map: Record<string, string> = {};
  const keyMap: Record<string, keyof (typeof strings)['en']> = {
    patient: 'rxCorePatient',
    product: 'rxCoreProduct',
    teeth: 'rxCoreTeeth',
    shadeSystem: 'rxCoreShadeSystem',
    shade: 'rxCoreShade',
    material: 'rxCoreMaterial',
    priority: 'rxCorePriority',
    dueDate: 'rxCoreDueDate',
    notes: 'rxCoreNotes',
    scan: 'rxCoreScan',
    quantity: 'rxCoreQuantity',
  };
  for (const lang of supported) {
    const dict = coreDict(lang);
    const key = keyMap[kind];
    map[lang] = (key ? dict[key] : dict.rxFieldLabel) || kind;
  }
  return map;
}

function uniqueKey(base: string, existing: Set<string>): string {
  const clean = base.toLowerCase().replace(/[^a-z0-9_]/g, '_').replace(/^[^a-z]+/, '') || 'field';
  if (!existing.has(clean)) return clean.slice(0, 60);
  let i = 2;
  while (existing.has(`${clean}_${i}`) && i < 100) i += 1;
  return `${clean}_${i}`.slice(0, 64);
}

function normalizeForSave(schema: PrescriptionTemplateSchema): PrescriptionTemplateSchema {
  const next = cloneSchema(schema);
  const supported = next.supportedLanguages.length > 0 ? next.supportedLanguages : [next.defaultLanguage];
  next.defaultLanguage = supported.includes(next.defaultLanguage) ? next.defaultLanguage : supported[0];
  next.name = localized(next.nameTranslations, next.defaultLanguage, undefined, next.name);
  next.description = localized(next.descriptionTranslations, next.defaultLanguage, undefined, next.description);
  if (next.supportedLanguages.length === 0) next.supportedLanguages = [next.defaultLanguage];
  next.sections = [...(next.sections ?? [])].map((section, si) => ({
    ...section,
    order: si + 1,
    fields: [...(section.fields ?? [])].map((field, fi) => ({ ...field, order: fi + 1 })),
  }));
  return next;
}

function backfillLanguage(schema: PrescriptionTemplateSchema, langCode: string): PrescriptionTemplateSchema {
  const next = cloneSchema(schema);
  const fallback = (map: Record<string, string> | undefined): Record<string, string> => {
    const copy = { ...(map ?? {}) };
    if (copy[langCode]?.trim()) return copy;
    const donor = localized(copy, next.defaultLanguage, undefined, '');
    if (donor) copy[langCode] = donor;
    return copy;
  };
  next.nameTranslations = fallback(next.nameTranslations);
  next.descriptionTranslations = fallback(next.descriptionTranslations);
  next.sections = next.sections.map((section) => ({
    ...section,
    labels: fallback(section.labels),
    helpTexts: fallback(section.helpTexts),
    fields: section.fields.map((field) => ({
      ...field,
      labels: fallback(field.labels),
      helpTexts: fallback(field.helpTexts),
      placeholders: fallback(field.placeholders),
      options: field.options.map((opt) => ({ ...opt, labels: fallback(opt.labels) })),
    })),
  }));
  next.rules = next.rules.map((rule) => ({ ...rule, message: fallback(rule.message) }));
  return next;
}

function FieldTypeBadge({ type }: { type: string }) {
  return (
    <code className="rounded-[var(--r-sm)] bg-[var(--bg-deep)] px-1.5 py-0.5 text-[0.625rem] font-bold text-[var(--ink)]" dir="ltr">
      {type}
    </code>
  );
}

function FieldInspector({
  field,
  schema,
  editLang,
  disabled,
  onChange,
  onKeyChange,
  onRemove,
  onDuplicate,
}: {
  field: PrescriptionFieldSchema;
  schema: PrescriptionTemplateSchema;
  editLang: string;
  disabled: boolean;
  onChange: (patch: Partial<PrescriptionFieldSchema>) => void;
  onKeyChange: (key: string) => void;
  onRemove: () => void;
  onDuplicate: () => void;
}) {
  const { t, lang } = useLang();
  const allFields = schema.sections.flatMap((s) => s.fields);
  const supported = schema.supportedLanguages;
  const defaultLanguage = schema.defaultLanguage;
  const compatible = compatibleBindingsForType(field.type);
  const source = field.optionsSource ?? optionsSourceForType(field.type, field.binding) ?? '';
  const isChoice = ['select', 'radio', 'multiselect', 'checkboxGroup'].includes(field.type);
  const isText = ['text', 'textarea', 'email', 'phone'].includes(field.type);
  const isNumeric = ['integer', 'decimal', 'number'].includes(field.type);
  const isDate = field.type === 'date' || field.type === 'datetime';
  const isMultiItem = ['toothSelector', 'attachment', 'multiselect', 'checkboxGroup'].includes(field.type);
  const v = field.validation ?? {};
  const cfg = field.attachment ?? { category: 'Scan', allowedContentTypes: ['application/pdf', 'image/png', 'image/jpeg', 'model/stl'], maxFiles: 3, maxFileSizeBytes: 20 * 1024 * 1024 };

  function numOrNull(raw: string): number | null {
    if (raw.trim() === '') return null;
    const n = Number(raw);
    return Number.isFinite(n) ? n : null;
  }

  function updateValidation(key: keyof NonNullable<PrescriptionFieldSchema['validation']>, value: number | string | null) {
    const next = { ...(field.validation ?? {}) };
    if (value === null || value === '') delete next[key];
    else (next as Record<string, unknown>)[key] = value;
    onChange({ validation: Object.keys(next).length > 0 ? next : null });
  }

  function changeType(nextType: string) {
    const nextSource = optionsSourceForType(nextType, field.binding);
    const patch: Partial<PrescriptionFieldSchema> = {
      type: nextType,
      optionsSource: nextSource,
      options: [],
      validation: nextType === 'toothSelector' ? { minItems: 1, maxItems: 52 } : null,
      attachment: nextType === 'attachment' ? cfg : null,
      shadeSystemFieldKey: nextType === 'shadeSelector' ? field.shadeSystemFieldKey ?? null : null,
      multiple: ['multiselect', 'checkboxGroup', 'toothSelector', 'attachment'].includes(nextType),
    };
    if (isChoiceType(nextType) && nextSource === 'static') patch.options = defaultStaticOptions(supported);
    if (field.binding && !compatibleBindingsForType(nextType).includes(field.binding)) patch.binding = null;
    onChange(patch);
  }

  function changeBinding(nextBinding: string) {
    const binding = nextBinding || null;
    const nextSource = binding === 'shadeSystem' ? 'shadeSystems' : optionsSourceForType(field.type, binding);
    const patch: Partial<PrescriptionFieldSchema> = { binding, optionsSource: nextSource };
    if (binding === 'priority') {
      patch.optionsSource = 'static';
      if (!field.options || field.options.length === 0) {
        patch.options = [
          { value: 'Normal', labels: Object.fromEntries(supported.map((l) => [l, 'Normal'])), isActive: true },
          { value: 'Rush', labels: Object.fromEntries(supported.map((l) => [l, 'Rush'])), isActive: true },
        ];
      }
    }
    if (binding === 'quantity') {
      patch.validation = {
        ...(field.validation ?? {}),
        min: field.validation?.min ?? 1,
        max: field.validation?.max ?? 32,
      };
    }
    if (field.type === 'catalogItem') patch.optionsSource = 'catalogItems';
    if (field.type === 'materialSelector') patch.optionsSource = 'materials';
    if (field.type === 'shadeSelector') patch.optionsSource = 'shadeValues';
    onChange(patch);
  }

  function updateLocalized(mapKey: 'labels' | 'helpTexts' | 'placeholders', value: string) {
    onChange({
      [mapKey]: setLocalizedValue(field[mapKey] ?? {}, editLang, value, supported),
    });
  }

  function updateOption(index: number, patch: Partial<PrescriptionFieldSchema['options'][number]>) {
    const options = field.options.map((opt, i) => (i === index ? { ...opt, ...patch } : opt));
    onChange({ options });
  }

  function addOption() {
    const value = `option${field.options.length + 1}`;
    onChange({
      options: [
        ...field.options,
        {
          value,
          labels: Object.fromEntries(supported.map((l) => [l, value])),
          isActive: true,
        },
      ],
    });
  }

  const shadeSystemFields = allFields.filter((f) => f.key !== field.key
    && (f.binding === 'shadeSystem' || f.optionsSource === 'shadeSystems'));

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="min-w-0">
          <p className="text-xs font-bold uppercase tracking-wide st-mute">{t.rxInspector}</p>
          <p className="break-all text-sm font-bold">
            {fieldLabel(field, lang, defaultLanguage)} <span className="text-xs font-normal st-faint">({field.key})</span>
          </p>
        </div>
        {!disabled ? (
          <div className="flex flex-wrap gap-1">
            <button
              type="button"
              aria-label={t.rxRuleKey + ' ' + t.rxDuplicateTemplate}
              title={t.rxDuplicateTemplate}
              onClick={onDuplicate}
              className="grid h-11 w-11 place-items-center rounded-[var(--r-sm)] border border-[var(--border)] hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
            >
              <Copy aria-hidden className="h-4 w-4" />
            </button>
            <button
              type="button"
              aria-label={t.rxRemove}
              title={t.rxRemove}
              onClick={onRemove}
              className="grid h-11 w-11 place-items-center rounded-[var(--r-sm)] border border-[var(--border)] text-[var(--err)] hover:bg-[var(--err-soft)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
            >
              <Trash2 aria-hidden className="h-4 w-4" />
            </button>
          </div>
        ) : null}
      </div>

      <div className="grid min-w-0 gap-2 sm:grid-cols-2 xl:grid-cols-1">
        <label className="flex min-w-0 flex-col gap-1 text-[0.6875rem] font-semibold st-mute">
          {t.rxFieldKey}
          <TextInput
            value={field.key}
            disabled={disabled}
            dir="ltr"
            maxLength={64}
            onChange={(e) => onKeyChange(e.target.value.trim())}
          />
        </label>
        <label className="flex min-w-0 flex-col gap-1 text-[0.6875rem] font-semibold st-mute">
          {t.rxFieldType}
          <Select value={field.type} disabled={disabled} onChange={(e) => changeType(e.target.value)}>
            {PRESCRIPTION_FIELD_TYPES.map((type) => (
              <option key={type} value={type}>{type}</option>
            ))}
          </Select>
        </label>
        <label className="flex min-w-0 flex-col gap-1 text-[0.6875rem] font-semibold st-mute">
          {t.rxFieldLabel} ({editLang.toUpperCase()})
          <TextInput
            value={localized(field.labels, editLang, defaultLanguage, '')}
            disabled={disabled}
            maxLength={120}
            onChange={(e) => updateLocalized('labels', e.target.value)}
          />
        </label>
        <label className="flex min-w-0 flex-col gap-1 text-[0.6875rem] font-semibold st-mute">
          {t.rxFieldHelp} ({editLang.toUpperCase()})
          <TextInput
            value={localized(field.helpTexts, editLang, defaultLanguage, '')}
            disabled={disabled}
            maxLength={240}
            onChange={(e) => updateLocalized('helpTexts', e.target.value)}
          />
        </label>
        <label className="flex min-w-0 flex-col gap-1 text-[0.6875rem] font-semibold st-mute">
          {t.rxFieldPlaceholder} ({editLang.toUpperCase()})
          <TextInput
            value={localized(field.placeholders, editLang, defaultLanguage, '')}
            disabled={disabled}
            maxLength={120}
            onChange={(e) => updateLocalized('placeholders', e.target.value)}
          />
        </label>
        <label className="flex min-w-0 flex-col gap-1 text-[0.6875rem] font-semibold st-mute">
          {t.rxFieldBinding}
          <Select value={field.binding ?? ''} disabled={disabled} onChange={(e) => changeBinding(e.target.value)}>
            <option value="">{t.rxNoBinding}</option>
            {compatible.map((binding) => (
              <option key={binding} value={binding}>{binding}</option>
            ))}
          </Select>
        </label>
      </div>

      <div className="flex flex-wrap items-center gap-x-4 gap-y-1">
        <label className="inline-flex min-h-[44px] cursor-pointer items-center gap-2 text-xs font-semibold">
          <input
            type="checkbox"
            checked={field.required}
            disabled={disabled}
            onChange={(e) => onChange({ required: e.target.checked })}
            className="h-4 w-4 accent-[var(--accent)]"
          />
          {t.rxFieldRequiredSetting}
        </label>
        {field.type === 'toothSelector' ? (
          <label className="inline-flex min-h-[44px] cursor-pointer items-center gap-2 text-xs font-semibold">
            <input
              type="checkbox"
              checked={field.multiple}
              disabled={disabled}
              onChange={(e) => onChange({ multiple: e.target.checked })}
              className="h-4 w-4 accent-[var(--accent)]"
            />
            {t.rxFieldMultiple}
          </label>
        ) : null}
        {field.type !== 'catalogItem' && field.type !== 'materialSelector' && field.type !== 'shadeSelector' && field.type !== 'toothSelector' && field.type !== 'attachment' && source !== 'static' && source !== '' ? (
          <span className="text-[0.6875rem] st-mute">{t.rxOptionsSource}: <code>{source}</code></span>
        ) : null}
      </div>

      {isChoice ? (
        <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
          <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
            <span className="text-xs font-bold">{t.rxOptionsSource}</span>
            {source === 'static' ? (
              <SecondaryButton type="button" disabled={disabled} onClick={addOption} className="!min-h-[44px] px-2.5 text-xs">
                <Plus aria-hidden className="h-3.5 w-3.5" />
                {t.rxAddOption}
              </SecondaryButton>
            ) : (
              <Pill tone="info">{source}</Pill>
            )}
          </div>
          {source === 'static' ? (
            <ul className="flex min-w-0 flex-col gap-2">
              {field.options.map((opt, index) => (
                <li key={index} className="flex min-w-0 flex-wrap items-end gap-1.5 rounded-[var(--r-sm)] bg-[var(--surface)] p-2">
                  <label className="flex min-w-[90px] flex-1 flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                    {t.rxOptionValue}
                    <TextInput
                      value={opt.value}
                      disabled={disabled}
                      dir="ltr"
                      maxLength={120}
                      onChange={(e) => updateOption(index, { value: e.target.value.trim() })}
                    />
                  </label>
                  <label className="flex min-w-[110px] flex-1 flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                    {t.rxOptionLabel} ({editLang.toUpperCase()})
                    <TextInput
                      value={localized(opt.labels, editLang, defaultLanguage, opt.value)}
                      disabled={disabled}
                      maxLength={120}
                      onChange={(e) => updateOption(index, {
                        labels: setLocalizedValue(opt.labels ?? {}, editLang, e.target.value, supported),
                      })}
                    />
                  </label>
                  <label className="inline-flex min-h-[44px] cursor-pointer items-center gap-1.5 text-[0.625rem] font-semibold">
                    <input
                      type="checkbox"
                      checked={opt.isActive}
                      disabled={disabled}
                      onChange={(e) => updateOption(index, { isActive: e.target.checked })}
                      className="h-3.5 w-3.5 accent-[var(--accent)]"
                    />
                    {t.rxLookupActive}
                  </label>
                  {!disabled ? (
                    <button
                      type="button"
                      aria-label={t.rxRemoveOption}
                      title={t.rxRemoveOption}
                      onClick={() => onChange({ options: field.options.filter((_, i) => i !== index) })}
                      className="grid h-11 w-11 place-items-center rounded-[var(--r-sm)] text-[var(--err)] hover:bg-[var(--err-soft)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                    >
                      <X aria-hidden className="h-3.5 w-3.5" />
                    </button>
                  ) : null}
                </li>
              ))}
              {field.options.length === 0 ? <p className="text-xs st-mute">{t.rxSelectOption}</p> : null}
            </ul>
          ) : (
            <p className="text-xs st-mute">{t.rxOptionsSource}: {source}</p>
          )}
        </div>
      ) : null}

      {field.type === 'catalogItem' || field.type === 'materialSelector' ? (
        <label className="flex min-w-0 flex-col gap-1 text-[0.6875rem] font-semibold st-mute">
          {t.rxOptionsFilter}
          <TextInput
            value={field.optionsFilter ?? ''}
            disabled={disabled}
            maxLength={64}
            onChange={(e) => onChange({ optionsFilter: e.target.value.trim() || null })}
          />
        </label>
      ) : null}

      {field.type === 'shadeSelector' ? (
        <label className="flex min-w-0 flex-col gap-1 text-[0.6875rem] font-semibold st-mute">
          {t.rxShadeSystemField}
          <Select
            value={field.shadeSystemFieldKey ?? ''}
            disabled={disabled}
            onChange={(e) => onChange({ shadeSystemFieldKey: e.target.value || null })}
          >
            <option value="">{t.rxNoShadeSystemField}</option>
            {shadeSystemFields.map((f) => (
              <option key={f.key} value={f.key}>{fieldLabel(f, lang, defaultLanguage)} ({f.key})</option>
            ))}
          </Select>
        </label>
      ) : null}

      {field.type === 'attachment' ? (
        <div className="flex min-w-0 flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
          <p className="text-xs font-bold">{t.rxAttachmentConfig}</p>
          <div className="grid gap-2 sm:grid-cols-2 xl:grid-cols-1">
            <label className="flex flex-col gap-1 text-[0.625rem] font-semibold st-mute">
              {t.rxAttachmentCategory}
              <TextInput
                value={cfg.category ?? ''}
                disabled={disabled}
                maxLength={60}
                onChange={(e) => onChange({ attachment: { ...cfg, category: e.target.value.trim() || null } })}
              />
            </label>
            <label className="flex flex-col gap-1 text-[0.625rem] font-semibold st-mute">
              {t.rxAttachmentMaxFiles}
              <TextInput
                type="number"
                dir="ltr"
                min={1}
                max={10}
                value={String(cfg.maxFiles)}
                disabled={disabled}
                onChange={(e) => onChange({ attachment: { ...cfg, maxFiles: Math.max(1, Math.min(10, Number(e.target.value) || 1)) } })}
              />
            </label>
            <label className="flex flex-col gap-1 text-[0.625rem] font-semibold st-mute">
              {t.rxAttachmentMaxSize}
              <TextInput
                type="number"
                dir="ltr"
                min={1}
                max={50}
                value={String(Math.round(cfg.maxFileSizeBytes / (1024 * 1024)))}
                disabled={disabled}
                onChange={(e) => {
                  const mb = Math.max(1, Math.min(50, Number(e.target.value) || 1));
                  onChange({ attachment: { ...cfg, maxFileSizeBytes: mb * 1024 * 1024 } });
                }}
              />
            </label>
          </div>
          <fieldset className="min-w-0">
            <legend className="mb-1 text-[0.625rem] font-semibold st-mute">{t.rxAllowedFormats}</legend>
            <div className="flex flex-wrap gap-1.5">
              {ATTACHMENT_CONTENT_TYPES.map((fmt) => {
                const checked = cfg.allowedContentTypes.includes(fmt.type);
                return (
                  <label
                    key={fmt.type}
                    className={`inline-flex min-h-[44px] cursor-pointer items-center gap-1.5 rounded-[var(--r-pill)] border px-2.5 text-[0.6875rem] font-semibold ${
                      checked
                        ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                        : 'border-[var(--border)] bg-[var(--surface)]'
                    }`}
                  >
                    <input
                      type="checkbox"
                      checked={checked}
                      disabled={disabled}
                      onChange={(e) => {
                        const next = e.target.checked
                          ? [...cfg.allowedContentTypes, fmt.type]
                          : cfg.allowedContentTypes.filter((x) => x !== fmt.type);
                        onChange({ attachment: { ...cfg, allowedContentTypes: [...new Set(next)] } });
                      }}
                      className="h-3.5 w-3.5 accent-[var(--accent)]"
                    />
                    {fmt.label}
                  </label>
                );
              })}
            </div>
          </fieldset>
        </div>
      ) : null}

      <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
        <p className="mb-2 text-xs font-bold">{t.rxValidationLimits}</p>
        <div className="grid gap-2 sm:grid-cols-2 xl:grid-cols-2">
          {isText ? (
            <>
              <label className="flex flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                {t.rxMinLength}
                <TextInput type="number" dir="ltr" min={0} value={v.minLength ?? ''} disabled={disabled} onChange={(e) => updateValidation('minLength', numOrNull(e.target.value))} />
              </label>
              <label className="flex flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                {t.rxMaxLength}
                <TextInput type="number" dir="ltr" min={0} value={v.maxLength ?? ''} disabled={disabled} onChange={(e) => updateValidation('maxLength', numOrNull(e.target.value))} />
              </label>
            </>
          ) : null}
          {isNumeric ? (
            <>
              <label className="flex flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                {t.rxMin}
                <TextInput type="number" dir="ltr" value={v.min ?? ''} disabled={disabled} onChange={(e) => updateValidation('min', numOrNull(e.target.value))} />
              </label>
              <label className="flex flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                {t.rxMax}
                <TextInput type="number" dir="ltr" value={v.max ?? ''} disabled={disabled} onChange={(e) => updateValidation('max', numOrNull(e.target.value))} />
              </label>
              {field.type !== 'integer' ? (
                <label className="flex flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                  {t.rxDecimalPlaces}
                  <TextInput type="number" dir="ltr" min={0} max={6} value={v.decimalPlaces ?? ''} disabled={disabled} onChange={(e) => updateValidation('decimalPlaces', numOrNull(e.target.value))} />
                </label>
              ) : null}
            </>
          ) : null}
          {isMultiItem ? (
            <>
              <label className="flex flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                {t.rxMinItems}
                <TextInput type="number" dir="ltr" min={0} max={52} value={v.minItems ?? ''} disabled={disabled} onChange={(e) => updateValidation('minItems', numOrNull(e.target.value))} />
              </label>
              <label className="flex flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                {t.rxMaxItems}
                <TextInput type="number" dir="ltr" min={0} max={52} value={v.maxItems ?? ''} disabled={disabled} onChange={(e) => updateValidation('maxItems', numOrNull(e.target.value))} />
              </label>
            </>
          ) : null}
          {isDate ? (
            <>
              <label className="flex flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                {t.rxMinDate}
                <TextInput type="date" dir="ltr" value={v.minDate ?? ''} disabled={disabled} onChange={(e) => updateValidation('minDate', e.target.value || null)} />
              </label>
              <label className="flex flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                {t.rxMaxDate}
                <TextInput type="date" dir="ltr" value={v.maxDate ?? ''} disabled={disabled} onChange={(e) => updateValidation('maxDate', e.target.value || null)} />
              </label>
            </>
          ) : null}
        </div>
        {!isText && !isNumeric && !isMultiItem && !isDate ? (
          <p className="text-xs st-mute">{t.rxNoChanges}</p>
        ) : null}
      </div>

      <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
        <p className="mb-1.5 text-xs font-bold">{t.rxVisibilityCondition}</p>
        <PrescriptionConditionEditor
          value={field.visibility}
          onChange={(visibility) => onChange({ visibility })}
          fields={allFields}
          selfKey={field.key}
          disabled={disabled}
        />
        <p className="mb-1.5 mt-3 text-xs font-bold">{t.rxRequiredWhenCondition}</p>
        <PrescriptionConditionEditor
          value={field.requiredWhen}
          onChange={(requiredWhen) => onChange({ requiredWhen })}
          fields={allFields}
          selfKey={field.key}
          disabled={disabled}
        />
      </div>
    </div>
  );
}

function isChoiceType(type: string): boolean {
  return ['select', 'radio', 'multiselect', 'checkboxGroup'].includes(type);
}

function defaultStaticOptions(supported: string[]) {
  return [
    { value: 'option1', labels: Object.fromEntries(supported.map((l) => [l, 'Option 1'])), isActive: true },
    { value: 'option2', labels: Object.fromEntries(supported.map((l) => [l, 'Option 2'])), isActive: true },
  ];
}

function CoreQuickAdd({
  schema,
  disabled,
  onAdd,
}: {
  schema: PrescriptionTemplateSchema;
  disabled: boolean;
  onAdd: (kind: string) => void;
}) {
  const { t } = useLang();
  const existing = new Set(schema.sections.flatMap((s) => s.fields).map((f) => f.key));
  const cores = [
    ['patient', 'rxCorePatient', 'patient_ref'],
    ['product', 'rxCoreProduct', 'product'],
    ['teeth', 'rxCoreTeeth', 'teeth'],
    ['shadeSystem', 'rxCoreShadeSystem', 'shade_system'],
    ['shade', 'rxCoreShade', 'shade'],
    ['material', 'rxCoreMaterial', 'material'],
    ['priority', 'rxCorePriority', 'priority'],
    ['dueDate', 'rxCoreDueDate', 'due_date'],
    ['notes', 'rxCoreNotes', 'notes'],
    ['scan', 'rxCoreScan', 'scan'],
    ['quantity', 'rxCoreQuantity', 'quantity'],
  ] as const;
  return (
    <div className="flex min-w-0 flex-col gap-2 rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] p-2.5">
      <div>
        <p className="text-xs font-bold">{t.rxQuickAdd}</p>
        <p className="mt-0.5 text-[0.6875rem] st-mute">{t.rxQuickAddHint}</p>
      </div>
      <div className="flex flex-wrap gap-1.5">
        {cores.map(([kind, key, fieldKey]) => {
          const added = existing.has(fieldKey);
          return (
            <button
              key={kind}
              type="button"
              disabled={disabled || added}
              onClick={() => onAdd(kind)}
              className={`inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-pill)] border px-3 text-xs font-semibold transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] ${
                added
                  ? 'border-[var(--border)] bg-[var(--surface)] st-faint'
                  : 'border-[var(--border-strong)] bg-[var(--surface)] hover:border-[var(--accent)] hover:bg-[var(--accent-soft)]'
              }`}
            >
              {added ? <CheckCircle2 aria-hidden className="h-3.5 w-3.5" /> : <Plus aria-hidden className="h-3.5 w-3.5" />}
              {(t as unknown as Record<string, string>)[key] ?? kind}
            </button>
          );
        })}
      </div>
    </div>
  );
}

function VersionHistoryPanel({
  orgId,
  templateId,
  versionsToken,
}: {
  orgId: string;
  templateId: string;
  versionsToken: number;
}) {
  const { t, lang } = useLang();
  const versions = useApi<PrescriptionTemplateVersionSummary[]>(
    orgId && templateId ? `/orgs/${orgId}/prescriptions/templates/${templateId}/versions` : null,
  );
  const [fromId, setFromId] = useState('');
  const [toId, setToId] = useState('');
  const [compare, setCompare] = useState<PrescriptionVersionCompareView | null>(null);
  const [compareBusy, setCompareBusy] = useState(false);
  const [compareError, setCompareError] = useState<unknown>(null);
  const [viewedVersion, setViewedVersion] = useState<PrescriptionTemplateVersionDetail | null>(null);
  const [viewError, setViewError] = useState<unknown>(null);
  const [token, setToken] = useState(versionsToken);

  useEffect(() => {
    if (versionsToken !== token) {
      setToken(versionsToken);
      versions.refresh();
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [versionsToken]);

  useEffect(() => {
    const list = versions.data ?? [];
    if (list.length === 0) { setFromId(''); setToId(''); return; }
    const byVersion = [...list].sort((a, b) => a.versionNumber - b.versionNumber);
    const newest = byVersion[byVersion.length - 1];
    const previous = byVersion.length > 1 ? byVersion[byVersion.length - 2] : newest;
    setFromId((prev) => (prev && list.some((v) => v.versionId === prev) ? prev : previous.versionId));
    setToId((prev) => (prev && list.some((v) => v.versionId === prev) ? prev : newest.versionId));
  }, [versions.data]);

  async function runCompare() {
    if (!fromId || !toId || compareBusy) return;
    setCompareBusy(true);
    setCompareError(null);
    try {
      const result = await api<PrescriptionVersionCompareView>(
        `/orgs/${orgId}/prescriptions/templates/${templateId}/compare?from=${fromId}&to=${toId}`,
      );
      setCompare(result);
    } catch (err) {
      setCompareError(err);
    } finally {
      setCompareBusy(false);
    }
  }

  async function viewVersion(versionId: string) {
    setViewError(null);
    try {
      const detail = await api<PrescriptionTemplateVersionDetail>(
        `/orgs/${orgId}/prescriptions/templates/${templateId}/versions/${versionId}`,
      );
      setViewedVersion(detail);
    } catch (err) {
      setViewError(err);
    }
  }

  const list = versions.data ?? [];
  const operatorLabel = (op: string) => {
    const key = RX_OPERATOR_LABEL_KEYS[op] as keyof typeof t | undefined;
    return key ? (t as unknown as Record<string, string>)[key] ?? op : op;
  };

  return (
    <Section
      title={t.rxVersions}
      hint={t.rxNoVersions}
      action={
        <SecondaryButton type="button" onClick={versions.refresh} className="text-xs">
          <RefreshCw aria-hidden className="h-3.5 w-3.5" />
          {t.rxRefresh}
        </SecondaryButton>
      }
    >
      {versions.loading && !versions.data ? (
        <Skeleton lines={3} />
      ) : versions.error && !versions.data ? (
        <ErrorBox error={versions.error} onRetry={versions.refresh} />
      ) : list.length === 0 ? (
        <Empty>{t.rxNoVersions}</Empty>
      ) : (
        <div className="flex min-w-0 flex-col gap-4">
          <ul className="grid min-w-0 gap-2">
            {list.map((version) => (
              <li key={version.versionId} className="flex min-w-0 flex-wrap items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                <div className="min-w-0 flex-1">
                  <div className="flex flex-wrap items-center gap-1.5">
                    <Pill tone={statusTone(version.status)}>{statusText(t, version.status)}</Pill>
                    <strong className="text-sm">{t.rxVersionN.replace('{n}', String(version.versionNumber))}</strong>
                    <span className="text-[0.6875rem] st-faint">{t.rxSectionCount.replace('{n}', String(version.sectionCount))} · {t.rxFieldCount.replace('{n}', String(version.fieldCount))}</span>
                  </div>
                  {version.versionNotes ? <p className="mt-1 break-words text-xs st-mute">{version.versionNotes}</p> : null}
                  <p className="mt-0.5 text-[0.6875rem] st-faint">
                    {version.publishedAtUtc ? formatDateTime(version.publishedAtUtc, lang) : '—'}
                    {' · '}
                    <span dir="ltr" className="break-all">{version.schemaHash.slice(0, 12)}…</span>
                  </p>
                </div>
                <SecondaryButton type="button" onClick={() => void viewVersion(version.versionId)} className="!min-h-[44px] px-3 text-xs">
                  {t.rxHistoricalVersion}
                </SecondaryButton>
              </li>
            ))}
          </ul>

          <div className="grid min-w-0 gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-[1fr_1fr_auto] sm:items-end">
            <label className="flex min-w-0 flex-col gap-1 text-[0.6875rem] font-semibold st-mute">
              {t.rxCompareFrom}
              <Select value={fromId} onChange={(e) => setFromId(e.target.value)}>
                {list.map((v) => (
                  <option key={v.versionId} value={v.versionId}>{t.rxVersionN.replace('{n}', String(v.versionNumber))} · {statusText(t, v.status)}</option>
                ))}
              </Select>
            </label>
            <label className="flex min-w-0 flex-col gap-1 text-[0.6875rem] font-semibold st-mute">
              {t.rxCompareTo}
              <Select value={toId} onChange={(e) => setToId(e.target.value)}>
                {list.map((v) => (
                  <option key={v.versionId} value={v.versionId}>{t.rxVersionN.replace('{n}', String(v.versionNumber))} · {statusText(t, v.status)}</option>
                ))}
              </Select>
            </label>
            <Button type="button" disabled={compareBusy || !fromId || !toId} onClick={() => void runCompare()}>
              {compareBusy ? t.rxLoading : t.rxCompare}
            </Button>
            {compareError ? <div className="sm:col-span-3"><ErrorBox error={compareError} /></div> : null}
          </div>

          {compare ? (
            <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--accent)]/40 bg-[var(--surface-tint)] p-3">
              <h3 className="text-sm font-bold">
                {t.rxCompareResult}: {t.rxVersionN.replace('{n}', String(compare.fromVersionNumber))} → {t.rxVersionN.replace('{n}', String(compare.toVersionNumber))}
              </h3>
              <div className="mt-2 grid min-w-0 gap-2 text-xs sm:grid-cols-3">
                <div>
                  <p className="font-semibold st-mute">{t.rxDiffAddedFields}</p>
                  <p className="mt-1 break-words">{compare.diff.addedFields.length > 0 ? compare.diff.addedFields.join(', ') : t.rxNoChanges}</p>
                </div>
                <div>
                  <p className="font-semibold st-mute">{t.rxDiffRemovedFields}</p>
                  <p className="mt-1 break-words">{compare.diff.removedFields.length > 0 ? compare.diff.removedFields.join(', ') : t.rxNoChanges}</p>
                </div>
                <div>
                  <p className="font-semibold st-mute">{t.rxDiffChangedFields}</p>
                  {compare.diff.changedFields.length > 0 ? (
                    <ul className="mt-1 flex flex-col gap-1">
                      {compare.diff.changedFields.map((c: PrescriptionSchemaFieldChange, idx) => (
                        <li key={`${c.fieldKey}-${idx}`} className="break-words">
                          <code>{c.fieldKey}</code>: {c.kind}{c.description || c.detail ? ` — ${c.description ?? c.detail}` : ''}
                        </li>
                      ))}
                    </ul>
                  ) : <p className="mt-1">{t.rxNoChanges}</p>}
                </div>
              </div>
              {compare.diff.addedSections.length > 0 || compare.diff.removedSections.length > 0 || compare.diff.addedRules.length > 0 || compare.diff.removedRules.length > 0 || compare.diff.changedRules.length > 0 ? (
                <p className="mt-2 break-words text-[0.6875rem] st-mute">
                  {[...compare.diff.addedSections.map((s) => `+ ${s}`), ...compare.diff.removedSections.map((s) => `- ${s}`), ...compare.diff.addedRules.map((r) => `+ ${r}`), ...compare.diff.removedRules.map((r) => `- ${r}`), ...compare.diff.changedRules.map((r) => `~ ${r}`)].join(' · ')}
                </p>
              ) : null}
              {compare.diff.compatibility.length > 0 ? (
                <div className="mt-2">
                  <p className="text-xs font-semibold st-mute">{t.rxDiffCompatibility}</p>
                  <ul className="mt-1 flex flex-col gap-1 text-xs">
                    {compare.diff.compatibility.map((note: PrescriptionSchemaCompatibilityNote, idx) => (
                      <li key={`${note.code}-${idx}`} className="break-words">
                        <Pill tone={note.code === 'historical_values_unmapped' || note.code === 'type_changed' ? 'warn' : 'info'}>{note.code}</Pill>{' '}
                        {note.fieldKey ? <code>{note.fieldKey}</code> : null} {note.message}
                      </li>
                    ))}
                  </ul>
                </div>
              ) : null}
            </div>
          ) : null}

          {viewError ? <ErrorBox error={viewError} /> : null}
          {viewedVersion ? (
            <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div>
                  <p className="text-xs font-bold">{t.rxHistoricalVersion} · {t.rxVersionN.replace('{n}', String(viewedVersion.versionNumber))}</p>
                  <p className="mt-0.5 text-xs st-mute">{localized(viewedVersion.schema.nameTranslations, lang, viewedVersion.schema.defaultLanguage, viewedVersion.schema.name)}</p>
                </div>
                <button
                  type="button"
                  aria-label={t.rxCancel}
                  onClick={() => setViewedVersion(null)}
                  className="grid h-11 w-11 place-items-center rounded-full border border-[var(--border)] hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                >
                  <X aria-hidden className="h-4 w-4" />
                </button>
              </div>
              <div className="mt-2 flex flex-col gap-2">
                {[...viewedVersion.schema.sections].sort((a, b) => a.order - b.order).map((sec) => (
                  <div key={sec.key} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2">
                    <p className="text-xs font-bold">{sectionLabel(sec, lang, viewedVersion.schema.defaultLanguage)}</p>
                    <ul className="mt-1 flex flex-col gap-1 text-[0.6875rem]">
                      {[...sec.fields].sort((a, b) => a.order - b.order).map((f) => (
                        <li key={f.key} className="flex flex-wrap items-center gap-1.5">
                          <span className="font-semibold">{fieldLabel(f, lang, viewedVersion.schema.defaultLanguage)}</span>
                          <code className="st-faint">{f.key}</code>
                          <FieldTypeBadge type={f.type} />
                          {f.required ? <Pill tone="warn">{t.rxRequired}</Pill> : null}
                          {f.visibility ? <span className="st-mute">visibility: {conditionSummary(f.visibility)}</span> : null}
                        </li>
                      ))}
                    </ul>
                  </div>
                ))}
                {(viewedVersion.schema.rules ?? []).length > 0 ? (
                  <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2 text-[0.6875rem]">
                    <p className="text-xs font-bold">{t.rxRules}</p>
                    <ul className="mt-1 flex flex-col gap-1">
                      {viewedVersion.schema.rules.map((rule) => (
                        <li key={rule.key}>
                          <code>{rule.key}</code>: {rule.when ? conditionSummary(rule.when) : 'always'} →{' '}
                          {(rule.requiredFields ?? []).map((k) => `+${k}`).join(' ') || '—'}{' '}
                          {(rule.forbiddenFields ?? []).map((k) => `-${k}`).join(' ')}
                          {' · '}{operatorLabel(rule.when?.operator ?? '')}
                        </li>
                      ))}
                    </ul>
                  </div>
                ) : null}
                <pre className="max-h-56 overflow-auto rounded-[var(--r-sm)] bg-[var(--bg-deep)] p-2 text-[0.625rem]" dir="ltr">
                  {JSON.stringify(viewedVersion.schema, null, 2)}
                </pre>
              </div>
            </div>
          ) : null}
        </div>
      )}
    </Section>
  );
}

export function PrescriptionTemplateBuilderPage() {
  const { orgId = '', templateId = '' } = useParams();
  const { t, lang } = useLang();
  const details = useApi<PrescriptionTemplateDetails>(
    orgId && templateId ? `/orgs/${orgId}/prescriptions/templates/${templateId}` : null,
  );
  const lookups = useApi<PrescriptionLookupCatalog>(orgId ? `/orgs/${orgId}/prescriptions/lookups` : null);
  const [schema, setSchema] = useState<PrescriptionTemplateSchema | null>(null);
  const [initializedKey, setInitializedKey] = useState<string>('');
  const [dirty, setDirty] = useState(false);
  const [editLang, setEditLang] = useState('fa');
  const [selectedFieldKey, setSelectedFieldKey] = useState<string | null>(null);
  const [busy, setBusy] = useState<string | null>(null);
  const [actionError, setActionError] = useState<unknown>(null);
  const [banner, setBanner] = useState('');
  const [validateResult, setValidateResult] = useState<PrescriptionTemplateValidateView | null>(null);
  const [publishNotes, setPublishNotes] = useState('');
  const [versionsToken, setVersionsToken] = useState(0);
  const [previewValues, setPreviewValues] = useState<PrescriptionValueMap>({});
  const [previewDevice, setPreviewDevice] = useState<'desktop' | 'mobile'>('desktop');
  const [previewResult, setPreviewResult] = useState<{
    valid: boolean;
    hiddenFieldCount: number;
    caseLineCount: number;
    displayValues: Record<string, string>;
  } | null>(null);
  const [previewErrors, setPreviewErrors] = useState<Array<{ path: string; code: string; message: string }>>([]);
  const [previewBusy, setPreviewBusy] = useState(false);

  const template = details.data?.template ?? null;
  const archived = template?.status === 'Archived';
  const initKey = `${templateId}:${details.data?.draft?.versionId ?? details.data?.published?.versionId ?? 'none'}`;

  useEffect(() => {
    if (!details.data) return;
    if (initializedKey === initKey) return;
    const source = details.data.draft?.schema ?? details.data.published?.schema ?? newPrescriptionSchema({
      name: details.data.template.name,
      description: details.data.template.description,
      productCategory: details.data.template.productCategory,
      defaultLanguage: details.data.template.defaultLanguage,
      supportedLanguages: details.data.template.supportedLanguages,
    });
    const copy = cloneSchema(source);
    setSchema(copy);
    setEditLang(copy.defaultLanguage || 'fa');
    setPreviewValues({});
    setValidateResult(null);
    setDirty(false);
    setPreviewErrors([]);
    setPreviewResult(null);
    const firstField = copy.sections.flatMap((s) => s.fields)[0];
    setSelectedFieldKey(firstField?.key ?? null);
    setInitializedKey(initKey);
  }, [details.data, initKey, initializedKey]);

  const allFields = useMemo(() => schema?.sections.flatMap((s) => s.fields) ?? [], [schema]);
  const selectedField = allFields.find((f) => f.key === selectedFieldKey) ?? null;
  const existingKeys = useMemo(() => new Set(allFields.map((f) => f.key)), [allFields]);

  function mutate(fn: (draft: PrescriptionTemplateSchema) => void) {
    setSchema((prev) => {
      if (!prev) return prev;
      const next = cloneSchema(prev);
      fn(next);
      return next;
    });
    setDirty(true);
    setBanner('');
    setValidateResult(null);
  }

  function selectField(key: string | null) {
    setSelectedFieldKey(key);
    if (key) {
      requestAnimationFrame(() => {
        document.getElementById('rx-inspector')?.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
      });
    }
  }

  function addSection() {
    let n = schema?.sections.length ? schema.sections.length + 1 : 1;
    const keys = new Set((schema?.sections ?? []).map((s) => s.key));
    while (keys.has(`section_${n}`)) n += 1;
    const supported = schema?.supportedLanguages ?? ['fa', 'en'];
    mutate((draft) => {
      draft.sections.push({
        key: uniqueKey(`section_${n}`, keys),
        labels: Object.fromEntries(supported.map((l) => [l, coreDict(l).rxSections])),
        helpTexts: {},
        order: draft.sections.length + 1,
        fields: [],
      });
    });
  }

  function addField(sectionIndex: number, type: string) {
    if (!schema) return;
    let targetSection = sectionIndex;
    if (!schema.sections[targetSection]) {
      addSection();
      targetSection = schema.sections.length;
    }
    const key = uniqueKey('field', existingKeys);
    const supported = schema.supportedLanguages;
    const label = `${type} field`;
    const field = newPrescriptionField({
      key,
      type,
      labels: Object.fromEntries(supported.map((l) => [l, label])),
      order: (schema.sections[targetSection]?.fields.length ?? 0) + 1,
      supportedLanguages: supported,
    });
    mutate((draft) => {
      const section = draft.sections[targetSection];
      if (!section) return;
      section.fields.push(field);
    });
    setSelectedFieldKey(key);
  }

  function addCoreField(kind: string) {
    if (!schema) return;
    const sectionIndex = Math.max(0, schema.sections.length - 1);
    const supported = schema.supportedLanguages;
    const labels = labelsForCore(kind, supported);
    const defaultOrder = (schema.sections[sectionIndex]?.fields.length ?? 0) + 1;
    const base = (key: string, type: string, extra: Partial<PrescriptionFieldSchema> = {}): PrescriptionFieldSchema => {
      const field = newPrescriptionField({
        key: uniqueKey(key, existingKeys),
        type,
        labels,
        order: defaultOrder,
        supportedLanguages: supported,
      });
      return { ...field, ...extra, labels: { ...labels, ...(extra.labels ?? {}) } };
    };
    let field: PrescriptionFieldSchema;
    switch (kind) {
      case 'patient':
        field = base('patient_ref', 'text', { binding: 'patientRef', required: true, validation: { maxLength: 100 } });
        break;
      case 'product':
        field = base('product', 'catalogItem', { binding: 'catalogItem', required: true, optionsSource: 'catalogItems' });
        break;
      case 'teeth':
        field = base('teeth', 'toothSelector', { binding: 'tooth', required: true, multiple: true, optionsSource: null, validation: { minItems: 1, maxItems: 52 } });
        break;
      case 'shadeSystem':
        field = base('shade_system', 'select', { binding: 'shadeSystem', required: true, optionsSource: 'shadeSystems', options: [] });
        break;
      case 'shade': {
        const hasSystemField = schema.sections.some((s) => s.fields.some((f) => f.key === 'shade_system'));
        field = base('shade', 'shadeSelector', {
          binding: 'shade', required: true, optionsSource: 'shadeValues',
          shadeSystemFieldKey: hasSystemField ? 'shade_system' : null,
        });
        break;
      }
      case 'material':
        field = base('material', 'materialSelector', { binding: 'material', optionsSource: 'materials' });
        break;
      case 'priority':
        field = base('priority', 'select', {
          binding: 'priority', required: true, optionsSource: 'static',
          options: [
            { value: 'Normal', labels: Object.fromEntries(supported.map((l) => [l, 'Normal'])), isActive: true },
            { value: 'Rush', labels: Object.fromEntries(supported.map((l) => [l, 'Rush'])), isActive: true },
          ],
        });
        break;
      case 'dueDate':
        field = base('due_date', 'date', { binding: 'dueDate', optionsSource: null });
        break;
      case 'notes':
        field = base('notes', 'textarea', { binding: 'notes', optionsSource: null });
        break;
      case 'scan':
        field = base('scan', 'attachment', {
          optionsSource: null,
          attachment: {
            category: 'Scan',
            allowedContentTypes: ['application/pdf', 'image/png', 'image/jpeg', 'model/stl'],
            maxFiles: 3,
            maxFileSizeBytes: 20 * 1024 * 1024,
          },
        });
        break;
      case 'quantity':
        field = base('quantity', 'integer', { binding: 'quantity', optionsSource: null, validation: { min: 1, max: 32 } });
        break;
      default:
        return;
    }
    mutate((draft) => {
      let section = draft.sections[sectionIndex];
      if (!section) {
        section = {
          key: 'general',
          labels: Object.fromEntries(supported.map((l) => [l, coreDict(l).rxOverview])),
          helpTexts: {}, order: 1, fields: [],
        };
        draft.sections.push(section);
      }
      section.fields.push(field);
      section.fields.forEach((f, i) => { f.order = i + 1; });
    });
    setSelectedFieldKey(field.key);
  }

  function updateSelectedField(patch: Partial<PrescriptionFieldSchema>) {
    if (!selectedFieldKey) return;
    mutate((draft) => {
      for (const sec of draft.sections) {
        const idx = sec.fields.findIndex((f) => f.key === selectedFieldKey);
        if (idx >= 0) {
          sec.fields[idx] = { ...sec.fields[idx], ...patch };
          return;
        }
      }
    });
  }

  function changeFieldKey(nextKeyRaw: string) {
    if (!selectedFieldKey || !schema) return;
    const nextKey = nextKeyRaw.toLowerCase().replace(/[^a-z0-9_]/g, '_').slice(0, 64);
    if (nextKey === selectedFieldKey) return;
    if (nextKey && existingKeys.has(nextKey)) return;
    const oldKey = selectedFieldKey;
    mutate((draft) => {
      for (const sec of draft.sections) {
        const field = sec.fields.find((f) => f.key === oldKey);
        if (field) {
          field.key = nextKey;
          // Keep references coherent while editing.
          for (const other of draft.sections.flatMap((s) => s.fields)) {
            if (other.shadeSystemFieldKey === oldKey) other.shadeSystemFieldKey = nextKey;
          }
          return;
        }
      }
    });
    setSelectedFieldKey(nextKey);
  }

  function removeSelectedField() {
    if (!selectedFieldKey) return;
    mutate((draft) => {
      for (const sec of draft.sections) {
        sec.fields = sec.fields.filter((f) => f.key !== selectedFieldKey);
      }
    });
    setSelectedFieldKey(null);
  }

  function duplicateSelectedField() {
    if (!selectedField || !schema) return;
    const copy = JSON.parse(JSON.stringify(selectedField)) as PrescriptionFieldSchema;
    copy.key = uniqueKey(`${selectedField.key}_copy`, existingKeys);
    copy.binding = null;
    copy.labels = { ...copy.labels, [copy.key]: fieldLabel(selectedField, editLang, schema.defaultLanguage) || copy.key };
    // Giving the cloned field a unique label avoids confusing duplicate labels.
    for (const l of schema.supportedLanguages) copy.labels[l] = `${localized(selectedField.labels, l, schema.defaultLanguage, copy.key)} (${t.rxDuplicateTemplate})`.slice(0, 120);
    copy.order = selectedField.order + 1;
    mutate((draft) => {
      for (const sec of draft.sections) {
        const idx = sec.fields.findIndex((f) => f.key === selectedFieldKey);
        if (idx >= 0) {
          sec.fields.splice(idx + 1, 0, copy);
          sec.fields.forEach((f, i) => { f.order = i + 1; });
          return;
        }
      }
    });
    setSelectedFieldKey(copy.key);
  }

  function moveField(sectionIndex: number, fieldIndex: number, direction: -1 | 1) {
    const target = fieldIndex + direction;
    if (!schema || target < 0 || target >= (schema.sections[sectionIndex]?.fields.length ?? 0)) return;
    mutate((draft) => {
      const fields = draft.sections[sectionIndex].fields;
      [fields[fieldIndex], fields[target]] = [fields[target], fields[fieldIndex]];
      fields.forEach((f, i) => { f.order = i + 1; });
    });
  }

  function moveSection(index: number, direction: -1 | 1) {
    const target = index + direction;
    if (!schema || target < 0 || target >= schema.sections.length) return;
    mutate((draft) => {
      [draft.sections[index], draft.sections[target]] = [draft.sections[target], draft.sections[index]];
      draft.sections.forEach((s, i) => { s.order = i + 1; });
    });
  }

  function removeSection(index: number) {
    if (!schema || schema.sections.length <= 1) return;
    const selectedInSection = schema.sections[index].fields.some((f) => f.key === selectedFieldKey);
    mutate((draft) => {
      draft.sections.splice(index, 1);
      draft.sections.forEach((s, i) => { s.order = i + 1; });
    });
    if (selectedInSection) setSelectedFieldKey(null);
  }

  function toggleSupported(langCode: string) {
    if (!schema) return;
    setSchema((prev) => {
      if (!prev) return prev;
      const supported = prev.supportedLanguages.includes(langCode)
        ? (prev.supportedLanguages.length > 1 ? prev.supportedLanguages.filter((c) => c !== langCode) : prev.supportedLanguages)
        : PRESCRIPTION_LANGUAGES.filter((c) => c === langCode || prev.supportedLanguages.includes(c));
      let next = cloneSchema(prev);
      next.supportedLanguages = supported;
      if (!supported.includes(next.defaultLanguage)) next.defaultLanguage = supported[0];
      if (!prev.supportedLanguages.includes(langCode) && supported.includes(langCode)) {
        next = backfillLanguage(next, langCode);
      }
      return next;
    });
    if (editLang === langCode && schema.supportedLanguages.length <= 1) setEditLang(schema.defaultLanguage === langCode ? 'en' : schema.defaultLanguage);
    setDirty(true);
    setValidateResult(null);
    setBanner('');
  }

  function updateMeta(kind: 'name' | 'description', value: string) {
    if (!schema) return;
    mutate((draft) => {
      const mapKey = kind === 'name' ? 'nameTranslations' : 'descriptionTranslations';
      (draft[mapKey] as Record<string, string>) = setLocalizedValue(draft[mapKey] ?? {}, editLang, value, draft.supportedLanguages);
      if (editLang === draft.defaultLanguage) {
        if (kind === 'name') draft.name = value;
        else draft.description = value;
      }
    });
  }

  function saveDraftNow(showBanner = true): Promise<boolean> {
    if (!schema || !templateId || archived) return Promise.resolve(false);
    if (busy) return Promise.resolve(false);
    setBusy('save');
    setActionError(null);
    try {
      const normalized = normalizeForSave(schema);
      return api<PrescriptionTemplateDetails>(
        `/orgs/${orgId}/prescriptions/templates/${templateId}/draft`,
        { method: 'PUT', body: JSON.stringify({ schema: normalized }) },
      ).then((saved) => {
        const stored = saved.draft?.schema ?? normalized;
        setSchema(cloneSchema(stored));
        setDirty(false);
        if (showBanner) setBanner(t.rxDraftSaved);
        return true;
      }).catch((err) => {
        setActionError(err);
        return false;
      }).finally(() => {
        setBusy(null);
      });
    } catch (err) {
      setActionError(err);
      setBusy(null);
      return Promise.resolve(false);
    }
  }

  async function validateNow(): Promise<PrescriptionTemplateValidateView | null> {
    if (!schema || !templateId || busy) return null;
    setBusy('validate');
    setActionError(null);
    setBanner('');
    try {
      const normalized = normalizeForSave(schema);
      const saved = await api<PrescriptionTemplateDetails>(
        `/orgs/${orgId}/prescriptions/templates/${templateId}/draft`,
        { method: 'PUT', body: JSON.stringify({ schema: normalized }) },
      );
      setSchema(cloneSchema(saved.draft?.schema ?? normalized));
      setDirty(false);
      const result = await api<PrescriptionTemplateValidateView>(
        `/orgs/${orgId}/prescriptions/templates/${templateId}/validate`,
        { method: 'POST' },
      );
      setValidateResult(result);
      return result;
    } catch (err) {
      setActionError(err);
      return null;
    } finally {
      setBusy(null);
    }
  }

  async function publishNow() {
    if (!schema || !templateId || busy || archived) return;
    setBusy('publish');
    setActionError(null);
    setBanner('');
    try {
      const normalized = normalizeForSave(schema);
      const saved = await api<PrescriptionTemplateDetails>(
        `/orgs/${orgId}/prescriptions/templates/${templateId}/draft`,
        { method: 'PUT', body: JSON.stringify({ schema: normalized }) },
      );
      setSchema(cloneSchema(saved.draft?.schema ?? normalized));
      setDirty(false);
      const validation = await api<PrescriptionTemplateValidateView>(
        `/orgs/${orgId}/prescriptions/templates/${templateId}/validate`,
        { method: 'POST' },
      );
      setValidateResult(validation);
      if (!validation.valid) {
        setBanner('');
        return;
      }
      await api<PrescriptionTemplateDetails>(
        `/orgs/${orgId}/prescriptions/templates/${templateId}/publish`,
        { method: 'POST', body: JSON.stringify({ versionNotes: publishNotes.trim() || null }) },
      );
      setPublishNotes('');
      setBanner(t.rxPublishSuccess);
      setVersionsToken((v) => v + 1);
      details.refresh();
      return;
    } catch (err) {
      setActionError(err);
    } finally {
      setBusy(null);
    }
  }

  async function runPreview() {
    if (!schema || !templateId || previewBusy) return;
    setPreviewBusy(true);
    setActionError(null);
    setPreviewErrors([]);
    try {
      if (!archived && dirty) {
        const normalized = normalizeForSave(schema);
        const saved = await api<PrescriptionTemplateDetails>(
          `/orgs/${orgId}/prescriptions/templates/${templateId}/draft`,
          { method: 'PUT', body: JSON.stringify({ schema: normalized }) },
        );
        setSchema(cloneSchema(saved.draft?.schema ?? normalized));
        setDirty(false);
      }
      const result = await api<{
        valid: boolean;
        errors: Array<{ path: string; code: string; message: string }>;
        warnings: Array<{ path: string; code: string; message: string }>;
        normalizedValues: Record<string, unknown>;
        displayValues: Record<string, string>;
        hiddenFieldCount: number;
        patientRef?: string | null;
        caseLineCount: number;
      }>(`/orgs/${orgId}/prescriptions/templates/${templateId}/preview`, {
        method: 'POST',
        body: JSON.stringify({ values: previewValues }),
      });
      setPreviewErrors(result.errors ?? []);
      setPreviewResult({
        valid: result.valid,
        hiddenFieldCount: result.hiddenFieldCount,
        caseLineCount: result.caseLineCount,
        displayValues: result.displayValues ?? {},
      });
    } catch (err) {
      setActionError(err);
    } finally {
      setPreviewBusy(false);
    }
  }

  if (details.loading && !details.data) {
    return (
      <Page title={t.rxBuilderTitle} eyebrow={t.rxNavTitle}>
        <Skeleton lines={6} />
      </Page>
    );
  }
  if (details.error && !details.data) {
    return (
      <Page title={t.rxBuilderTitle} eyebrow={t.rxNavTitle}>
        <ErrorBox error={details.error} onRetry={details.refresh} />
      </Page>
    );
  }
  if (!details.data || !schema) {
    return (
      <Page title={t.rxBuilderTitle} eyebrow={t.rxNavTitle}>
        <Empty>{t.errNotFound}</Empty>
      </Page>
    );
  }

  const sections = [...schema.sections].sort((a, b) => a.order - b.order);
  const selectedFieldSectionIndex = sections.findIndex((s) => s.fields.some((f) => f.key === selectedFieldKey));
  const previewBlock = (
    <div className="min-w-0">
      <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
        <span className="text-xs font-bold">{t.rxPreviewPane}</span>
        <SegmentedControl
          label={t.rxPreviewPane}
          value={previewDevice}
          onChange={setPreviewDevice}
          options={[
            { value: 'desktop', label: t.rxPreviewDesktop },
            { value: 'mobile', label: t.rxPreviewMobile },
          ]}
        />
      </div>
      <div className={`mx-auto min-w-0 max-w-full rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)] ${previewDevice === 'mobile' ? 'w-[390px] max-w-full' : 'w-full'}`}>
        <div className="mb-2 flex items-center gap-1.5 text-[0.6875rem] st-faint">
          {previewDevice === 'mobile' ? <Smartphone aria-hidden className="h-3.5 w-3.5" /> : <Monitor aria-hidden className="h-3.5 w-3.5" />}
          {previewDevice === 'mobile' ? t.rxPreviewMobile : t.rxPreviewDesktop}
        </div>
        <PrescriptionFormRenderer
          schema={schema}
          values={previewValues}
          onChange={setPreviewValues}
          lookups={lookups.data ?? emptyLookups()}
          idPrefix="rx-preview"
        />
        <div className="mt-3 flex flex-wrap gap-2">
          <SecondaryButton type="button" disabled={previewBusy} onClick={() => void runPreview()} className="text-xs">
            <Eye aria-hidden className="h-3.5 w-3.5" />
            {previewBusy ? t.rxLoading : t.rxPreviewRun}
          </SecondaryButton>
        </div>
        {previewErrors.length > 0 ? (
          <ul className="mt-2 flex flex-col gap-1 text-[0.6875rem] text-[var(--err)]" role="alert">
            {previewErrors.map((e, i) => <li key={i}><code>{e.path}</code> ({e.code}): {e.message}</li>)}
          </ul>
        ) : null}
        {previewResult ? (
          <div className="mt-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2 text-[0.6875rem]">
            <p className="font-semibold">
              {previewResult.valid ? t.rxValidationPassed : t.rxValidationFailed}
              {' · '}hidden: {previewResult.hiddenFieldCount}
              {' · '}case lines: {previewResult.caseLineCount}
            </p>
            {Object.keys(previewResult.displayValues).length > 0 ? (
              <dl className="mt-1 grid gap-1">
                {Object.entries(previewResult.displayValues).map(([k, val]) => (
                  <div key={k} className="flex flex-wrap gap-1">
                    <dt className="font-semibold st-mute">{k}:</dt>
                    <dd className="break-words">{val}</dd>
                  </div>
                ))}
              </dl>
            ) : null}
          </div>
        ) : null}
      </div>
    </div>
  );

  return (
    <Page
      title={template?.status === 'Draft' || template?.status === 'Published' ? localized(schema.nameTranslations, lang, schema.defaultLanguage, template?.name ?? t.rxBuilderTitle) : (template?.name ?? t.rxBuilderTitle)}
      eyebrow={t.rxBuilderTitle}
      description={
        <span className="flex flex-wrap items-center gap-2">
          <code className="break-all rounded-[var(--r-sm)] bg-[var(--bg-deep)] px-1.5 py-0.5 text-[0.6875rem] font-bold text-[var(--ink)]" dir="ltr">{details.data.template.code}</code>
          <Pill tone={statusTone(details.data.template.status)}>{statusText(t, details.data.template.status)}</Pill>
          {dirty ? <Pill tone="warn">{t.rxSaveDraft} *</Pill> : null}
          {details.data.draft ? <span className="text-xs">{t.rxCurrentDraft}: {t.rxVersionN.replace('{n}', String(details.data.draft.versionNumber))}</span> : null}
          {details.data.published ? <span className="text-xs">{t.rxCurrentPublished}: {t.rxVersionN.replace('{n}', String(details.data.published.versionNumber))}</span> : null}
        </span>
      }
      actions={
        <div className="flex flex-wrap gap-2">
          <Link
            to={`/org/${orgId}/prescriptions`}
            className="inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3.5 py-2 text-sm font-semibold shadow-[var(--shadow-1)] hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
          >
            <ArrowLeft aria-hidden className="h-4 w-4 rtl:rotate-180" />
            {t.rxBackToTemplates}
          </Link>
          <SecondaryButton type="button" disabled={!!busy || archived} onClick={() => void saveDraftNow()}>
            <Save aria-hidden className="h-4 w-4" />
            {busy === 'save' ? t.rxSaving : t.rxSaveDraft}
          </SecondaryButton>
          <SecondaryButton type="button" disabled={!!busy || archived} onClick={() => void validateNow()}>
            <CheckCircle2 aria-hidden className="h-4 w-4" />
            {busy === 'validate' ? t.rxValidating : t.rxValidate}
          </SecondaryButton>
          <Button type="button" disabled={!!busy || archived} onClick={() => void publishNow()}>
            <Send aria-hidden className="h-4 w-4" />
            {busy === 'publish' ? t.rxPublishing : t.rxPublish}
          </Button>
        </div>
      }
    >
      {archived ? (
        <div className="mb-4 flex items-center gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm st-mute" role="status">
          <AlertTriangle aria-hidden className="h-4 w-4 shrink-0" />
          {t.rxStatusArchived}
        </div>
      ) : null}
      {banner ? (
        <div className="mb-4 rounded-[var(--r-md)] border border-[var(--ok)] bg-[var(--ok-soft)] p-3 text-sm font-semibold text-[var(--ok)]" role="status">
          {banner}
        </div>
      ) : null}
      {actionError ? <div className="mb-4"><ErrorBox error={actionError} /></div> : null}

      <div className="grid min-w-0 items-start gap-4 xl:grid-cols-[minmax(0,1fr)_minmax(340px,420px)]">
        <div className="flex min-w-0 flex-col gap-4">
          <Section
            title={t.rxOverview}
            hint={t.rxSupportedLanguages}
            action={
              <label className="flex items-center gap-1.5 text-xs font-semibold st-mute">
                {t.rxSelectLanguage}
                <Select value={editLang} onChange={(e) => setEditLang(e.target.value)} className="!w-auto !min-h-[44px]">
                  {PRESCRIPTION_LANGUAGES.map((l) => (
                    <option key={l} value={l}>{langName(l)} ({l})</option>
                  ))}
                </Select>
              </label>
            }
          >
            <div className="grid min-w-0 gap-3 md:grid-cols-2">
              <label className="flex min-w-0 flex-col gap-1 text-xs font-semibold">
                {t.rxTemplateName} ({editLang.toUpperCase()})
                <TextInput
                  value={localized(schema.nameTranslations, editLang, schema.defaultLanguage, schema.name)}
                  disabled={archived}
                  maxLength={120}
                  onChange={(e) => updateMeta('name', e.target.value)}
                />
              </label>
              <label className="flex min-w-0 flex-col gap-1 text-xs font-semibold">
                {t.rxTemplateCategory}
                <Select
                  value={schema.productCategory}
                  disabled={archived}
                  onChange={(e) => mutate((draft) => { draft.productCategory = e.target.value; })}
                >
                  {(lookups.data?.productCategories ?? ['Crown', 'Bridge', 'Veneer', 'Implant', 'Denture', 'Orthodontic', 'Other']).map((cat) => (
                    <option key={cat} value={cat}>{cat}</option>
                  ))}
                </Select>
              </label>
              <label className="flex min-w-0 flex-col gap-1 text-xs font-semibold md:col-span-2">
                {t.rxTemplateDescription} ({editLang.toUpperCase()})
                <TextArea
                  value={localized(schema.descriptionTranslations, editLang, schema.defaultLanguage, schema.description)}
                  disabled={archived}
                  maxLength={500}
                  onChange={(e) => updateMeta('description', e.target.value)}
                />
              </label>
              <label className="flex min-w-0 flex-col gap-1 text-xs font-semibold">
                {t.rxDefaultLanguage}
                <Select
                  value={schema.defaultLanguage}
                  disabled={archived}
                  onChange={(e) => mutate((draft) => {
                    draft.defaultLanguage = e.target.value;
                    if (!draft.supportedLanguages.includes(e.target.value)) draft.supportedLanguages.push(e.target.value);
                    draft.name = localized(draft.nameTranslations, e.target.value, undefined, draft.name);
                    draft.description = localized(draft.descriptionTranslations, e.target.value, undefined, draft.description);
                  })}
                >
                  {schema.supportedLanguages.map((l) => (
                    <option key={l} value={l}>{langName(l)} ({l})</option>
                  ))}
                </Select>
              </label>
              <fieldset className="min-w-0">
                <legend className="mb-1.5 text-xs font-semibold">{t.rxSupportedLanguages}</legend>
                <div className="flex flex-wrap gap-1.5">
                  {PRESCRIPTION_LANGUAGES.map((l) => {
                    const checked = schema.supportedLanguages.includes(l);
                    return (
                      <label
                        key={l}
                        className={`inline-flex min-h-[44px] cursor-pointer items-center gap-1.5 rounded-[var(--r-pill)] border px-2.5 text-[0.6875rem] font-semibold ${
                          checked
                            ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                            : 'border-[var(--border)] bg-[var(--surface)] hover:border-[var(--accent)]'
                        }`}
                      >
                        <input
                          type="checkbox"
                          checked={checked}
                          disabled={archived || (checked && schema.supportedLanguages.length <= 1)}
                          onChange={() => toggleSupported(l)}
                          className="h-3.5 w-3.5 accent-[var(--accent)]"
                        />
                        {l.toUpperCase()}
                      </label>
                    );
                  })}
                </div>
              </fieldset>
            </div>
          </Section>

          <Section
            title={t.rxSections}
            hint={t.rxQuickAddHint}
            action={
              <SecondaryButton type="button" disabled={archived} onClick={addSection} className="text-xs">
                <Plus aria-hidden className="h-3.5 w-3.5" />
                {t.rxAddSection}
              </SecondaryButton>
            }
          >
            {sections.length === 0 ? (
              <Empty>{t.rxNoSections}</Empty>
            ) : (
              <div className="flex min-w-0 flex-col gap-4">
                <CoreQuickAdd schema={schema} disabled={archived} onAdd={addCoreField} />
                {sections.map((section, sIdx) => (
                  <div key={section.key} className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                    <div className="flex min-w-0 flex-wrap items-end gap-2">
                      <label className="flex min-w-[110px] flex-1 flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                        {t.rxSectionKey}
                        <TextInput
                          value={section.key}
                          dir="ltr"
                          disabled={archived}
                          maxLength={64}
                          onChange={(e) => {
                            const value = e.target.value.toLowerCase().replace(/[^a-z0-9_]/g, '_');
                            mutate((draft) => { draft.sections[sIdx].key = value; });
                          }}
                        />
                      </label>
                      <label className="flex min-w-[150px] flex-[2] flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                        {t.rxSectionLabel} ({editLang.toUpperCase()})
                        <TextInput
                          value={localized(section.labels, editLang, schema.defaultLanguage, section.key)}
                          disabled={archived}
                          maxLength={120}
                          onChange={(e) => mutate((draft) => {
                            draft.sections[sIdx].labels = setLocalizedValue(draft.sections[sIdx].labels ?? {}, editLang, e.target.value, draft.supportedLanguages);
                          })}
                        />
                      </label>
                      <label className="flex min-w-[150px] flex-[2] flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                        {t.rxSectionHelp} ({editLang.toUpperCase()})
                        <TextInput
                          value={localized(section.helpTexts, editLang, schema.defaultLanguage, '')}
                          disabled={archived}
                          maxLength={240}
                          onChange={(e) => mutate((draft) => {
                            draft.sections[sIdx].helpTexts = setLocalizedValue(draft.sections[sIdx].helpTexts ?? {}, editLang, e.target.value, draft.supportedLanguages);
                          })}
                        />
                      </label>
                      {!archived ? (
                        <div className="flex items-center gap-1">
                          <button
                            type="button"
                            aria-label={t.rxMoveUp}
                            title={t.rxMoveUp}
                            disabled={sIdx === 0}
                            onClick={() => moveSection(sIdx, -1)}
                            className="grid h-11 w-11 place-items-center rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] disabled:opacity-40"
                          >
                            <ChevronUp aria-hidden className="h-4 w-4" />
                          </button>
                          <button
                            type="button"
                            aria-label={t.rxMoveDown}
                            title={t.rxMoveDown}
                            disabled={sIdx === sections.length - 1}
                            onClick={() => moveSection(sIdx, 1)}
                            className="grid h-11 w-11 place-items-center rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] disabled:opacity-40"
                          >
                            <ChevronDown aria-hidden className="h-4 w-4" />
                          </button>
                          <button
                            type="button"
                            aria-label={t.rxRemove}
                            title={t.rxRemove}
                            disabled={sections.length <= 1}
                            onClick={() => removeSection(sIdx)}
                            className="grid h-11 w-11 place-items-center rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] text-[var(--err)] hover:bg-[var(--err-soft)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] disabled:opacity-40"
                          >
                            <Trash2 aria-hidden className="h-4 w-4" />
                          </button>
                        </div>
                      ) : null}
                    </div>

                    <div className="mt-3 flex min-w-0 flex-col gap-1.5">
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <span className="text-xs font-bold">{t.rxFields} ({section.fields.length})</span>
                        <Select
                          aria-label={`${t.rxAddField} — ${sectionLabel(section, lang, schema.defaultLanguage)}`}
                          value=""
                          disabled={archived}
                          className="!min-h-[44px] !w-auto min-w-[170px] text-xs"
                          onChange={(e) => {
                            if (!e.target.value) return;
                            addField(sIdx, e.target.value);
                            e.target.value = '';
                          }}
                        >
                          <option value="">+ {t.rxAddField}</option>
                          {PRESCRIPTION_FIELD_TYPES.map((type) => (
                            <option key={type} value={type}>{type}</option>
                          ))}
                        </Select>
                      </div>
                      {section.fields.length === 0 ? (
                        <p className="rounded-[var(--r-md)] border border-dashed border-[var(--border)] p-3 text-xs st-mute">{t.rxNoFields}</p>
                      ) : (
                        <ul className="flex min-w-0 flex-col gap-1">
                          {[...section.fields].sort((a, b) => a.order - b.order).map((field, fIdx) => {
                            const active = selectedFieldKey === field.key;
                            return (
                              <li
                                key={field.key}
                                className={`flex min-w-0 flex-wrap items-center gap-1.5 rounded-[var(--r-md)] border px-2 py-1 ${
                                  active ? 'border-[var(--accent)] bg-[var(--surface)] shadow-[var(--shadow-1)]' : 'border-[var(--border)] bg-[var(--surface)]'
                                }`}
                              >
                                <button
                                  type="button"
                                  onClick={() => selectField(field.key)}
                                  className="flex min-h-[44px] min-w-0 flex-1 items-center gap-2 rounded-[var(--r-sm)] px-1 text-start text-sm focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                                >
                                  <span className="min-w-0 flex-1">
                                    <span className="block truncate font-semibold">
                                      {fieldLabel(field, lang, schema.defaultLanguage)}
                                      {field.required ? <span className="ms-1 text-[var(--err)]" aria-label={t.rxRequired}>*</span> : null}
                                    </span>
                                    <span className="mt-0.5 flex flex-wrap items-center gap-1 text-[0.625rem] st-faint">
                                      <code className="break-all" dir="ltr">{field.key}</code>
                                      <FieldTypeBadge type={field.type} />
                                      {field.binding ? <span className="rounded-[var(--r-pill)] bg-[var(--accent-soft)] px-1.5 py-0.5 font-semibold text-[var(--accent-ink)]">{field.binding}</span> : null}
                                      {field.visibility ? <span className="rounded-[var(--r-pill)] border border-[var(--border)] px-1.5 py-0.5">{conditionSummary(field.visibility)}</span> : null}
                                    </span>
                                  </span>
                                </button>
                                {!archived ? (
                                  <div className="flex shrink-0 items-center gap-0.5">
                                    <button
                                      type="button"
                                      aria-label={`${t.rxMoveUp} ${field.key}`}
                                      disabled={fIdx === 0}
                                      onClick={() => moveField(sIdx, fIdx, -1)}
                                      className="grid h-11 w-11 place-items-center rounded-[var(--r-sm)] text-[var(--ink-2)] hover:bg-[var(--surface-tint)] hover:text-[var(--ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] disabled:opacity-30"
                                    >
                                      <ChevronUp aria-hidden className="h-4 w-4" />
                                    </button>
                                    <button
                                      type="button"
                                      aria-label={`${t.rxMoveDown} ${field.key}`}
                                      disabled={fIdx === section.fields.length - 1}
                                      onClick={() => moveField(sIdx, fIdx, 1)}
                                      className="grid h-11 w-11 place-items-center rounded-[var(--r-sm)] text-[var(--ink-2)] hover:bg-[var(--surface-tint)] hover:text-[var(--ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] disabled:opacity-30"
                                    >
                                      <ChevronDown aria-hidden className="h-4 w-4" />
                                    </button>
                                  </div>
                                ) : null}
                              </li>
                            );
                          })}
                        </ul>
                      )}
                    </div>
                  </div>
                ))}
              </div>
            )}
          </Section>

          <Section title={t.rxRules} hint={t.rxNoRulesHint}>
            <PrescriptionRulesEditor
              rules={schema.rules ?? []}
              onChange={(rules) => mutate((draft) => { draft.rules = rules; })}
              fields={allFields}
              editLang={editLang}
              supportedLanguages={schema.supportedLanguages}
              defaultLanguage={schema.defaultLanguage}
              disabled={archived}
            />
          </Section>

          {!archived ? (
            <Section title={t.rxPublish} hint={t.rxPublishNotes}>
              <div className="flex min-w-0 flex-col gap-2 sm:flex-row sm:items-end">
                <label className="flex min-w-0 flex-1 flex-col gap-1 text-xs font-semibold">
                  {t.rxPublishNotes}
                  <TextInput
                    value={publishNotes}
                    maxLength={500}
                    placeholder={t.rxPublishNotes}
                    onChange={(e) => setPublishNotes(e.target.value)}
                  />
                </label>
                <Button type="button" disabled={!!busy} onClick={() => void publishNow()}>
                  <Send aria-hidden className="h-4 w-4" />
                  {busy === 'publish' ? t.rxPublishing : t.rxPublish}
                </Button>
              </div>
            </Section>
          ) : null}

          <VersionHistoryPanel orgId={orgId} templateId={templateId} versionsToken={versionsToken} />
        </div>

        <div className="flex min-w-0 flex-col gap-4 xl:sticky xl:top-4 xl:self-start">
          <div id="rx-inspector" className="min-w-0">
            <Section title={t.rxInspector} hint={selectedField ? undefined : t.rxSelectFieldHint}>
              {selectedField ? (
                <FieldInspector
                  field={selectedField}
                  schema={schema}
                  editLang={editLang}
                  disabled={archived}
                  onChange={updateSelectedField}
                  onKeyChange={changeFieldKey}
                  onRemove={removeSelectedField}
                  onDuplicate={duplicateSelectedField}
                />
              ) : (
                <p className="text-sm st-mute">{t.rxSelectFieldHint}</p>
              )}
              {selectedField && selectedFieldSectionIndex >= 0 ? (
                <p className="mt-2 text-[0.625rem] st-faint">
                  {sectionLabel(sections[selectedFieldSectionIndex], lang, schema.defaultLanguage)} · {t.rxStepOf.replace('{current}', String(selectedFieldSectionIndex + 1)).replace('{total}', String(sections.length))}
                </p>
              ) : null}
            </Section>
          </div>

          <Section
            title={t.rxValidationReport}
            action={
              <SecondaryButton type="button" disabled={!!busy || archived} onClick={() => void validateNow()} className="text-xs">
                {busy === 'validate' ? t.rxValidating : t.rxValidate}
              </SecondaryButton>
            }
          >
            {validateResult ? (
              <div className="flex min-w-0 flex-col gap-2 text-xs">
                <p className={`flex items-center gap-1.5 font-semibold ${validateResult.valid ? 'text-[var(--ok)]' : 'text-[var(--err)]'}`} role="status">
                  {validateResult.valid ? <CheckCircle2 aria-hidden className="h-4 w-4" /> : <AlertTriangle aria-hidden className="h-4 w-4" />}
                  {validateResult.valid ? t.rxValidTemplate : t.rxInvalidTemplate}
                </p>
                <p className="st-mute">
                  {t.rxSectionCount.replace('{n}', String(validateResult.sectionCount))} · {t.rxFieldCount.replace('{n}', String(validateResult.fieldCount))}
                </p>
                <p className="break-words st-mute">
                  {t.rxFieldBinding}: {validateResult.bindings.length > 0 ? validateResult.bindings.join(', ') : '—'}
                </p>
                {validateResult.missingPublishBindings.length > 0 ? (
                  <p className="break-words text-[var(--warn)]">
                    {t.rxMissingBindings}: {validateResult.missingPublishBindings.join(', ')}
                  </p>
                ) : null}
                {validateResult.errors.length > 0 ? (
                  <div>
                    <p className="font-semibold text-[var(--err)]">{t.rxValidationErrors} ({validateResult.errors.length})</p>
                    <ul className="mt-1 flex max-h-56 flex-col gap-1 overflow-y-auto">
                      {validateResult.errors.map((err, i) => (
                        <li key={i} className="break-words rounded-[var(--r-sm)] bg-[var(--err-soft)] px-2 py-1">
                          <code className="text-[0.625rem]">{err.path}</code> · {err.code}: {err.message}
                        </li>
                      ))}
                    </ul>
                  </div>
                ) : null}
                {validateResult.warnings.length > 0 ? (
                  <div>
                    <p className="font-semibold text-[var(--warn)]">{t.rxValidationWarnings} ({validateResult.warnings.length})</p>
                    <ul className="mt-1 flex max-h-40 flex-col gap-1 overflow-y-auto">
                      {validateResult.warnings.map((warn, i) => (
                        <li key={i} className="break-words rounded-[var(--r-sm)] bg-[var(--warn-soft)] px-2 py-1">
                          <code className="text-[0.625rem]">{warn.path}</code> · {warn.code}: {warn.message}
                        </li>
                      ))}
                    </ul>
                  </div>
                ) : null}
              </div>
            ) : (
              <p className="text-sm st-mute">{t.rxSelectFieldHint}</p>
            )}
          </Section>

          <Section title={t.rxPreviewPane} hint={t.rxPreviewTestValues}>
            {previewBlock}
          </Section>
        </div>
      </div>
      <div className="sr-only" aria-live="polite">{t.rxNavTitle} — {template?.code}</div>
      <span className="sr-only">{formatDateTime(new Date().toISOString(), lang)}</span>
    </Page>
  );
}

function emptyLookups(): PrescriptionLookupCatalog {
  return {
    fieldTypes: [],
    bindings: [],
    productCategories: [],
    catalogItems: [],
    materials: [],
    shadeSystems: [],
    shadeValues: [],
    teeth: [],
    options: [],
  };
}
