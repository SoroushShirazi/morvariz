// Module 03: shared accessible dynamic prescription form renderer.
// Used by the admin preview and clinic fill/amendment screens. Values are
// plain JSON; tooth selection stores canonical FDI codes while rendering
// FDI/Universal/Palmer notation, and hidden fields are pruned locally while
// the server remains the validation authority.

import { useEffect, useId, useMemo, useRef, useState } from 'react';
import { FileText, Trash2, Upload, X } from 'lucide-react';
import { useLang } from '../../i18n/lang';
import { SecondaryButton, Select, TextArea, TextInput } from '../ui';
import { DateInput } from '../DateInput';
import { ToothArchMap } from '../studio/ToothSelection/ToothArchMap';
import { describeFdi, toothNotation, type Dentition, type ToothNotation } from '../studio/ToothSelection/fdi';
import type { ToothSelectionStrings } from '../studio/ToothSelection/labels';
import { computeVisibility, effectiveValues, fieldMap, isRequiredNow } from './condition';
import {
  fieldHelp,
  fieldPlaceholder,
  formatBytes,
  formatContentTypes,
  groupIssues,
  normalizedFieldDisplay,
  resolveFieldOptions,
  validateUploadCandidate,
  type PrescriptionFieldErrors,
} from './helpers';
import {
  ATTACHMENT_CONTENT_TYPES,
  fieldLabel,
  isMultiChoiceField,
  localized,
  sectionLabel,
  type PrescriptionFieldSchema,
  type PrescriptionLookupCatalog,
  type PrescriptionTemplateSchema,
  type PrescriptionUploadView,
  type PrescriptionValueMap,
} from './model';

export interface PrescriptionFormRendererProps {
  schema: PrescriptionTemplateSchema;
  values: PrescriptionValueMap;
  onChange: (values: PrescriptionValueMap) => void;
  lookups?: PrescriptionLookupCatalog | null;
  errors?: PrescriptionFieldErrors | null;
  disabled?: boolean;
  uploads?: Record<string, PrescriptionUploadView>;
  onUpload?: (field: PrescriptionFieldSchema, file: File) => Promise<PrescriptionUploadView>;
  onDownload?: (upload: PrescriptionUploadView) => void;
  sectionKey?: string | null;
  showSectionHeaders?: boolean;
  idPrefix?: string;
  focusFieldKey?: string | null;
  className?: string;
}

function omitEmpty(value: unknown): unknown {
  if (value === undefined || value === null || value === '') return undefined;
  if (value === false) return undefined;
  if (Array.isArray(value) && value.length === 0) return undefined;
  return value;
}

function displayTooth(code: string, notation: ToothNotation): string {
  const desc = describeFdi(code);
  if (!desc) return code;
  const shown = toothNotation(desc, notation);
  return notation === 'fdi' ? shown : `${shown} (FDI ${code})`;
}

function toLocalDateTimeInput(value: unknown): string {
  if (typeof value !== 'string' || !value.trim()) return '';
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return value.slice(0, 16);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

function fromLocalDateTimeInput(value: string): string | null {
  if (!value) return null;
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return value;
  return date.toISOString();
}

export function PrescriptionFormRenderer({
  schema,
  values,
  onChange,
  lookups,
  errors,
  disabled = false,
  uploads,
  onUpload,
  onDownload,
  sectionKey = null,
  showSectionHeaders = true,
  idPrefix,
  focusFieldKey = null,
  className = '',
}: PrescriptionFormRendererProps) {
  const { t, lang } = useLang();
  const reactId = useId();
  const uid = idPrefix ?? `rx-${reactId.replace(/[^a-zA-Z0-9_-]/g, '')}`;
  const fields = useMemo(() => fieldMap(schema), [schema]);
  const effective = useMemo(() => effectiveValues(schema, values), [schema, values]);
  const visibility = useMemo(() => computeVisibility(schema, values), [schema, values]);
  const errorsByField = useMemo<Record<string, string[]>>(
    () => errors?.byField ?? groupIssues([]).byField,
    [errors],
  );
  const defaultLanguage = schema.defaultLanguage || 'fa';
  const toothStrings = useMemo<ToothSelectionStrings>(() => ({
    anatomical: t.rxToothAnatomical,
    restoration: t.rxToothRestoration,
    pendingDesign: t.rxToothPendingDesign,
    blocked: t.rxToothBlocked,
    syncModelOnly: '',
    noTreatment: '',
    provenance: '',
    selectHint: t.rxToothSelectHint,
    clearSelection: t.rxToothClearSelection,
    selectedCount: t.rxSelectedTeeth,
  }), [t]);
  const [toothNotation, setToothNotation] = useState<ToothNotation>('fdi');
  const [dentitionByField, setDentitionByField] = useState<Record<string, Dentition>>({});
  const [uploadingField, setUploadingField] = useState<string | null>(null);
  const [uploadErrors, setUploadErrors] = useState<Record<string, string>>({});
  const [expandedToothFields, setExpandedToothFields] = useState<Record<string, boolean>>({});
  const onChangeRef = useRef(onChange);
  onChangeRef.current = onChange;

  // Drop hidden field values (server repeats this authoritatively) so stale
  // data can never survive a conditional branch switch.
  useEffect(() => {
    const pruned = {};
    let kept = 0;
    for (const [key, value] of Object.entries(values)) {
      if (visibility[key] === false) continue;
      (pruned as PrescriptionValueMap)[key] = value;
      kept += 1;
    }
    if (kept !== Object.keys(values).length) onChangeRef.current(pruned as PrescriptionValueMap);
  }, [schema, values, visibility]);

  useEffect(() => {
    if (!focusFieldKey) return;
    const el = document.querySelector<HTMLElement>(`[data-rx-field="${focusFieldKey}"]`);
    el?.scrollIntoView({ block: 'center', behavior: 'smooth' });
    const focusable = el?.querySelector<HTMLElement>('input:not([type="hidden"]), select, textarea, button');
    focusable?.focus({ preventScroll: true });
  }, [focusFieldKey]);

  function setField(key: string, value: unknown) {
    const cleaned = omitEmpty(value);
    const next: PrescriptionValueMap = { ...values };
    if (cleaned === undefined) delete next[key];
    else next[key] = cleaned;
    onChange(next);
  }

  function updateLocalizedField(field: PrescriptionFieldSchema) {
    setUploadErrors((prev) => {
      if (!prev[field.key]) return prev;
      const copy = { ...prev };
      delete copy[field.key];
      return copy;
    });
  }

  async function handleUpload(field: PrescriptionFieldSchema, files: File[] | null) {
    if (!files || files.length === 0 || !onUpload || disabled) return;
    const current = Array.isArray(values[field.key]) ? (values[field.key] as string[]) : [];
    const cfg = field.attachment;
    const maxFiles = cfg?.maxFiles ?? 1;
    const accepted: string[] = [];
    let clientError: string | null = null;
    setUploadErrors((prev) => {
      const copy = { ...prev };
      delete copy[field.key];
      return copy;
    });
    for (const file of files) {
      const count = current.length + accepted.length;
      const problem = validateUploadCandidate(file, field, count);
      if (problem) {
        const msg =
          problem === 'rxUploadFormatNotAllowed' ? t.rxUploadFormatNotAllowed
            : problem === 'rxUploadTooLarge' ? t.rxUploadTooLarge
              : problem === 'rxUploadMaxFiles' ? t.rxUploadMaxFiles.replace('{n}', String(maxFiles))
                : problem === 'rxUploadEmpty' ? t.rxUploadEmpty
                  : t.rxUploadConfigMissing;
        clientError = msg;
        break;
      }
      setUploadingField(field.key);
      try {
        const uploaded = await onUpload(field, file);
        accepted.push(uploaded.assetId);
      } catch {
        clientError = t.rxUploadFailed;
        break;
      } finally {
        setUploadingField(null);
      }
    }
    if (accepted.length > 0) setField(field.key, [...current, ...accepted]);
    if (clientError) setUploadErrors((prev) => ({ ...prev, [field.key]: clientError! }));
  }

  function renderToothSelector(field: PrescriptionFieldSchema, id: string, describedBy: string | undefined) {
    const raw = values[field.key];
    const selected = Array.isArray(raw) ? raw.map(String) : typeof raw === 'string' && raw ? [raw] : [];
    const dentition = dentitionByField[field.key] ?? 'permanent';
    const open = expandedToothFields[field.key] ?? true;
    const multi = field.multiple !== false;
    const lookupTeeth = lookups?.teeth ?? [];
    const toothLabel = (code: string) => {
      const lookup = lookupTeeth.find((entry) => entry.code === code);
      const desc = describeFdi(code);
      if (lookup) {
        const shown = toothNotation === 'universal' ? lookup.universal : toothNotation === 'palmer' ? lookup.palmer : lookup.code;
        return toothNotation === 'fdi' ? shown : `${shown} (FDI ${code})`;
      }
      return desc ? displayTooth(code, toothNotation) : code;
    };
    return (
      <div className="flex min-w-0 flex-col gap-2.5" id={`${id}-wrap`}>
        <div className="flex flex-wrap items-center justify-between gap-2">
          <span className="text-xs font-semibold st-mute">{t.rxToothNumbering}</span>
          <div role="group" aria-label={t.rxToothNumbering} className="flex flex-wrap gap-1">
            {([
              ['fdi', t.rxFdi],
              ['universal', t.rxUniversal],
              ['palmer', t.rxPalmer],
            ] as [ToothNotation, string][]).map(([value, label]) => (
              <button
                key={value}
                type="button"
                aria-pressed={toothNotation === value}
                disabled={disabled}
                onClick={() => setToothNotation(value)}
                className={`inline-flex min-h-[44px] items-center rounded-[var(--r-pill)] border px-3 text-xs font-semibold transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] ${
                  toothNotation === value
                    ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                    : 'border-[var(--border)] bg-[var(--surface)] text-[var(--ink-2)] hover:border-[var(--accent)]'
                }`}
              >
                {label}
              </button>
            ))}
          </div>
        </div>
        <div className="flex flex-wrap items-center gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2">
          <span className="text-xs font-semibold st-mute">{t.rxSelectedTeeth}:</span>
          {selected.length === 0 ? (
            <span className="text-xs st-faint">{t.rxNoTeethSelected}</span>
          ) : (
            selected.map((code) => (
              <span
                key={code}
                className="inline-flex items-center gap-1 rounded-[var(--r-pill)] border border-[var(--accent)] bg-[var(--accent-soft)] ps-2.5 pe-0.5 text-xs font-bold text-[var(--accent-ink)]"
              >
                <bdi dir="ltr" className="tnum">{toothLabel(code)}</bdi>
                <button
                  type="button"
                  disabled={disabled}
                  aria-label={t.rxRemoveTooth.replace('{code}', code)}
                  onClick={() => {
                    const next = selected.filter((c) => c !== code);
                    setField(field.key, multi ? next : []);
                  }}
                  className="grid h-11 w-11 place-items-center rounded-full text-[var(--ink-2)] hover:bg-[var(--surface)] hover:text-[var(--err)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] disabled:opacity-50"
                >
                  <X aria-hidden className="h-3.5 w-3.5" />
                </button>
              </span>
            ))
          )}
        </div>
        <button
          type="button"
          aria-expanded={open}
          aria-controls={`${id}-chart`}
          onClick={() => setExpandedToothFields((prev) => ({ ...prev, [field.key]: !open }))}
          className="inline-flex min-h-[44px] items-center justify-center gap-2 self-start rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3.5 py-2 text-sm font-semibold shadow-[var(--shadow-1)] hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
        >
          {open ? t.pRxHidePicker : t.pRxShowPicker}
        </button>
        {open ? (
          <div
            id={`${id}-chart`}
            dir="ltr"
            className="w-full min-w-0 max-w-full overflow-x-auto overscroll-x-contain pb-1"
          >
            <ToothArchMap
              dentition={dentition}
              onDentitionChange={(next) => setDentitionByField((prev) => ({ ...prev, [field.key]: next }))}
              selected={selected}
              focused={null}
              notation={toothNotation}
              onSelect={(code) => {
                if (disabled) return;
                if (!multi) {
                  setField(field.key, selected[0] === code ? [] : [code]);
                  return;
                }
                const exists = selected.includes(code);
                const next = exists ? selected.filter((c) => c !== code) : [...selected, code];
                setField(field.key, next);
              }}
              onFocusCode={() => undefined}
              onHoverCode={() => undefined}
              strings={toothStrings}
            />
          </div>
        ) : null}
        <input type="hidden" id={id} aria-describedby={describedBy} aria-invalid={errorsByField[field.key]?.length ? true : undefined} value={selected.join(',')} readOnly />
      </div>
    );
  }

  function renderField(field: PrescriptionFieldSchema) {
    if (visibility[field.key] === false) return null;
    const id = `${uid}-${field.key}`;
    const help = fieldHelp(field, lang, defaultLanguage);
    const helpId = help ? `${id}-help` : undefined;
    const errorId = errorsByField[field.key]?.length || uploadErrors[field.key] ? `${id}-error` : undefined;
    const describedBy = [helpId, errorId].filter(Boolean).join(' ') || undefined;
    const label = fieldLabel(field, lang, defaultLanguage);
    const placeholder = fieldPlaceholder(field, lang, defaultLanguage);
    const required = isRequiredNow(field, effective, fields);
    const fieldErrors = [...(errorsByField[field.key] ?? []), ...(uploadErrors[field.key] ? [uploadErrors[field.key]] : [])];
    const value = values[field.key];
    const commonInput = {
      id,
      disabled,
      'aria-invalid': fieldErrors.length > 0 ? true : undefined,
      'aria-describedby': describedBy,
      'aria-required': required || undefined,
    };
    const setAndClear = (next: unknown) => {
      updateLocalizedField(field);
      setField(field.key, next);
    };

    let control: React.ReactNode;
    if (field.type === 'textarea') {
      control = (
        <TextArea
          {...commonInput}
          value={typeof value === 'string' ? value : ''}
          placeholder={placeholder}
          maxLength={field.validation?.maxLength ?? 4000}
          onChange={(e) => setAndClear(e.target.value)}
        />
      );
    } else if (field.type === 'text' || field.type === 'email' || field.type === 'phone') {
      control = (
        <TextInput
          {...commonInput}
          type={field.type === 'email' ? 'email' : field.type === 'phone' ? 'tel' : 'text'}
          inputMode={field.type === 'phone' ? 'tel' : field.type === 'email' ? 'email' : undefined}
          dir={field.type === 'email' || field.type === 'phone' ? 'ltr' : undefined}
          value={typeof value === 'string' ? value : ''}
          placeholder={placeholder}
          maxLength={field.validation?.maxLength ?? (field.type === 'email' ? 320 : field.type === 'phone' ? 50 : 1000)}
          onChange={(e) => setAndClear(e.target.value)}
        />
      );
    } else if (field.type === 'integer' || field.type === 'decimal' || field.type === 'number') {
      control = (
        <TextInput
          {...commonInput}
          type="number"
          dir="ltr"
          inputMode={field.type === 'integer' ? 'numeric' : 'decimal'}
          step={field.type === 'integer' ? 1 : field.validation?.decimalPlaces ? 1 / 10 ** field.validation.decimalPlaces : 'any'}
          min={field.validation?.min ?? undefined}
          max={field.validation?.max ?? undefined}
          value={value === undefined || value === null ? '' : String(value)}
          placeholder={placeholder}
          onChange={(e) => setAndClear(e.target.value)}
        />
      );
    } else if (field.type === 'date') {
      control = (
        <DateInput
          id={id}
          value={typeof value === 'string' ? value : ''}
          min={field.validation?.minDate ?? undefined}
          max={field.validation?.maxDate ?? undefined}
          disabled={disabled}
          required={required}
          aria-describedby={describedBy}
          aria-invalid={fieldErrors.length > 0 ? true : undefined}
          onChange={(e) => setAndClear(e.target.value)}
          className="w-full"
        />
      );
    } else if (field.type === 'datetime') {
      control = (
        <TextInput
          {...commonInput}
          type="datetime-local"
          dir="ltr"
          value={toLocalDateTimeInput(value)}
          onChange={(e) => setAndClear(fromLocalDateTimeInput(e.target.value))}
        />
      );
    } else if (field.type === 'boolean') {
      control = (
        <label className="inline-flex min-h-[44px] cursor-pointer items-center gap-2.5 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm">
          <input
            id={id}
            type="checkbox"
            checked={value === true || value === 'true'}
            disabled={disabled}
            aria-describedby={describedBy}
            aria-invalid={fieldErrors.length > 0 ? true : undefined}
            onChange={(e) => setAndClear(e.target.checked)}
            className="h-4 w-4 accent-[var(--accent)]"
          />
          <span>{placeholder || label}</span>
        </label>
      );
    } else if (field.type === 'toothSelector') {
      control = renderToothSelector(field, id, describedBy);
    } else if (field.type === 'attachment') {
      const assetIds = Array.isArray(value) ? value.map(String) : typeof value === 'string' && value ? [value] : [];
      const cfg = field.attachment;
      const maxFiles = cfg?.maxFiles ?? 1;
      const accept = (cfg?.allowedContentTypes ?? []).join(',');
      const uploading = uploadingField === field.key;
      control = (
        <div className="flex min-w-0 flex-col gap-2">
          <input
            id={id}
            type="file"
            multiple={maxFiles > 1}
            accept={accept}
            disabled={disabled || uploading || !onUpload}
            aria-describedby={describedBy}
            aria-invalid={fieldErrors.length > 0 ? true : undefined}
            onChange={(e) => {
              // Snapshot the selected files and keep the input value intact until
              // the async upload has finished reading the File blobs; clearing it
              // immediately can release Chromium's backing file and abort the
              // multipart request. Reset for repeat selection only after settle.
              const input = e.currentTarget;
              const files = input.files ? Array.from(input.files) : [];
              void handleUpload(field, files).finally(() => {
                input.value = '';
              });
            }}
            className="block min-h-[44px] w-full min-w-0 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 py-2 text-sm file:me-3 file:min-h-[32px] file:cursor-pointer file:rounded-[var(--r-s)] file:border-0 file:bg-[var(--accent-soft)] file:px-3 file:text-sm file:font-semibold file:text-[var(--accent-ink)] disabled:opacity-60"
          />
          <div className="flex flex-wrap gap-x-3 gap-y-1 text-[0.6875rem] st-faint">
            <span>{t.rxUploadMaxFiles.replace('{n}', String(maxFiles))}</span>
            <span>{t.rxUploadFormats.replace('{formats}', formatContentTypes(cfg?.allowedContentTypes))}</span>
            <span>{t.rxUploadMaxSize.replace('{size}', formatBytes(cfg?.maxFileSizeBytes ?? 0))}</span>
          </div>
          {uploading ? (
            <p className="inline-flex items-center gap-1.5 text-xs font-semibold text-[var(--accent-ink)]" role="status">
              <Upload aria-hidden className="h-3.5 w-3.5" /> {t.rxUploadingFile}
            </p>
          ) : null}
          {assetIds.length > 0 ? (
            <ul className="flex flex-col gap-1.5">
              {assetIds.map((assetId) => {
                const meta = uploads?.[assetId];
                return (
                  <li
                    key={assetId}
                    className="flex min-w-0 flex-wrap items-center gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-sm"
                  >
                    <FileText aria-hidden className="h-4 w-4 shrink-0 text-[var(--accent-ink)]" />
                    <span className="min-w-0 flex-1 break-all">
                      <span className="block text-xs font-semibold">{meta?.fileName ?? `${assetId.slice(0, 8)}…`}</span>
                      {meta ? (
                        <span className="tnum block text-[0.6875rem] st-faint">
                          {ATTACHMENT_CONTENT_TYPES.find((x) => x.type === meta.contentType)?.label ?? meta.contentType} · {formatBytes(meta.sizeBytes)}
                        </span>
                      ) : null}
                    </span>
                    {meta && onDownload ? (
                      <SecondaryButton type="button" onClick={() => onDownload(meta)} className="!min-h-[44px] px-2.5 text-xs">
                        {t.rxDownload}
                      </SecondaryButton>
                    ) : null}
                    {!disabled ? (
                      <button
                        type="button"
                        aria-label={t.rxUploadRemove}
                        title={t.rxUploadRemove}
                        onClick={() => setAndClear(assetIds.filter((id) => id !== assetId))}
                        className="grid h-11 w-11 shrink-0 place-items-center rounded-[var(--r-sm)] text-[var(--ink-2)] hover:bg-[var(--err-soft)] hover:text-[var(--err)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                      >
                        <Trash2 aria-hidden className="h-4 w-4" />
                      </button>
                    ) : null}
                  </li>
                );
              })}
            </ul>
          ) : null}
        </div>
      );
    } else if (field.type === 'radio') {
      const options = resolveFieldOptions(field, lang, defaultLanguage, lookups, effective);
      const current = typeof value === 'string' ? value : '';
      control = (
        <div role="radiogroup" aria-labelledby={`${id}-label`} aria-describedby={describedBy} className="grid gap-1.5 sm:grid-cols-2">
          {options.map((opt) => {
            const optId = `${id}-${opt.value.replace(/[^a-zA-Z0-9_-]/g, '_')}`;
            return (
              <label
                key={opt.value}
                htmlFor={optId}
                className={`flex min-h-[44px] cursor-pointer items-center gap-2 rounded-[var(--r-sm)] border px-3 py-2 text-sm transition-colors ${
                  current === opt.value
                    ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                    : 'border-[var(--border)] bg-[var(--surface)] hover:border-[var(--accent)]'
                }`}
              >
                <input
                  id={optId}
                  type="radio"
                  name={id}
                  value={opt.value}
                  checked={current === opt.value}
                  disabled={disabled}
                  onChange={() => setAndClear(opt.value)}
                  className="h-4 w-4 accent-[var(--accent)]"
                />
                <span className="min-w-0 break-words">{opt.label}</span>
                {opt.hint ? <span className="ms-auto text-[0.6875rem] st-faint">{opt.hint}</span> : null}
              </label>
            );
          })}
          {options.length === 0 ? <p className="text-xs st-mute">{t.rxSelectOption}</p> : null}
        </div>
      );
    } else if (field.type === 'multiselect' || field.type === 'checkboxGroup') {
      const options = resolveFieldOptions(field, lang, defaultLanguage, lookups, effective);
      const current = Array.isArray(value) ? value.map(String) : [];
      control = (
        <div role="group" aria-labelledby={`${id}-label`} aria-describedby={describedBy} className="grid gap-1.5 sm:grid-cols-2">
          {options.map((opt) => {
            const optId = `${id}-${opt.value.replace(/[^a-zA-Z0-9_-]/g, '_')}`;
            const checked = current.includes(opt.value);
            return (
              <label
                key={opt.value}
                htmlFor={optId}
                className={`flex min-h-[44px] cursor-pointer items-center gap-2 rounded-[var(--r-sm)] border px-3 py-2 text-sm transition-colors ${
                  checked
                    ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                    : 'border-[var(--border)] bg-[var(--surface)] hover:border-[var(--accent)]'
                }`}
              >
                <input
                  id={optId}
                  type="checkbox"
                  value={opt.value}
                  checked={checked}
                  disabled={disabled}
                  onChange={(e) => {
                    const next = e.target.checked
                      ? [...current, opt.value]
                      : current.filter((v) => v !== opt.value);
                    setAndClear([...new Set(next)]);
                  }}
                  className="h-4 w-4 accent-[var(--accent)]"
                />
                <span className="min-w-0 break-words">{opt.label}</span>
                {opt.hint ? <span className="ms-auto text-[0.6875rem] st-faint">{opt.hint}</span> : null}
              </label>
            );
          })}
          {options.length === 0 ? <p className="text-xs st-mute">{t.rxSelectOption}</p> : null}
        </div>
      );
    } else if (
      field.type === 'select' || field.type === 'catalogItem' || field.type === 'materialSelector'
      || field.type === 'shadeSelector' || isMultiChoiceField(field.type)
    ) {
      const options = resolveFieldOptions(field, lang, defaultLanguage, lookups, effective);
      const current = typeof value === 'string' ? value : typeof value === 'number' ? String(value) : '';
      const placeholderText =
        field.type === 'catalogItem' ? t.rxSelectProduct
          : field.type === 'materialSelector' ? t.rxSelectMaterial
            : field.type === 'shadeSelector' ? t.rxSelectShade
              : field.binding === 'shadeSystem' ? t.rxSelectShadeSystem
                : t.rxSelectPlaceholder;
      control = (
        <>
          <Select
            {...commonInput}
            value={current}
            onChange={(e) => setAndClear(e.target.value)}
          >
            <option value="">{placeholderText}</option>
            {options.map((opt) => (
              <option key={opt.value} value={opt.value}>{opt.hint ? `${opt.label} — ${opt.hint}` : opt.label}</option>
            ))}
          </Select>
          {field.type === 'shadeSelector' && options.length === 0 ? (
            <p className="mt-1 text-xs st-mute">{t.rxSelectShadeSystem}</p>
          ) : null}
        </>
      );
    } else {
      control = (
        <TextInput
          {...commonInput}
          value={typeof value === 'string' ? value : ''}
          placeholder={placeholder}
          onChange={(e) => setAndClear(e.target.value)}
        />
      );
    }

    const isGroupLike = field.type === 'radio' || field.type === 'multiselect' || field.type === 'checkboxGroup' || field.type === 'boolean';
    return (
      <div
        key={field.key}
        data-rx-field={field.key}
        className={`min-w-0 rounded-[var(--r-md)] p-1 transition-shadow ${fieldErrors.length > 0 ? 'ring-1 ring-[var(--err)]/40' : ''}`}
      >
        {isGroupLike ? (
          <div className="mb-1.5 flex flex-wrap items-center gap-2">
            <span id={`${id}-label`} className="text-[0.8125rem] font-semibold">{label}</span>
            {required ? (
              <span className="rounded-[var(--r-pill)] bg-[var(--accent-soft)] px-2 py-0.5 text-[0.625rem] font-bold text-[var(--accent-ink)]">{t.rxRequired}</span>
            ) : (
              <span className="rounded-[var(--r-pill)] border border-[var(--border)] px-2 py-0.5 text-[0.625rem] st-faint">{t.rxOptional}</span>
            )}
          </div>
        ) : (
          <label htmlFor={id} className="mb-1.5 flex flex-wrap items-center gap-2 text-[0.8125rem] font-semibold">
            <span>{label}</span>
            {required ? (
              <span className="rounded-[var(--r-pill)] bg-[var(--accent-soft)] px-2 py-0.5 text-[0.625rem] font-bold text-[var(--accent-ink)]">{t.rxRequired}</span>
            ) : (
              <span className="rounded-[var(--r-pill)] border border-[var(--border)] px-2 py-0.5 text-[0.625rem] st-faint">{t.rxOptional}</span>
            )}
          </label>
        )}
        {help ? <p id={helpId} className="mb-1.5 text-xs st-mute">{help}</p> : null}
        {control}
        {fieldErrors.length > 0 ? (
          <p id={errorId} role="alert" className="mt-1.5 text-xs font-semibold text-[var(--err)]">
            {fieldErrors.join(' · ')}
          </p>
        ) : null}
      </div>
    );
  }

  const sections = [...(schema.sections ?? [])]
    .sort((a, b) => a.order - b.order)
    .filter((section) => !sectionKey || section.key === sectionKey);

  return (
    <div className={`flex min-w-0 flex-col gap-4 ${className}`}>
      {sections.map((section) => {
        const sectionFields = [...(section.fields ?? [])]
          .sort((a, b) => a.order - b.order)
          .filter((field) => visibility[field.key] !== false);
        if (sectionKey && sectionFields.length === 0) {
          return (
            <p key={section.key} className="rounded-[var(--r-md)] border border-dashed border-[var(--border)] p-4 text-sm st-mute">
              {t.rxNoFields}
            </p>
          );
        }
        if (sectionFields.length === 0 && (schema.sections ?? []).length > 1) return null;
        return (
          <section key={section.key} aria-labelledby={`${uid}-sec-${section.key}`} className="min-w-0">
            {showSectionHeaders ? (
              <div className="mb-3 border-b border-[var(--border)] pb-2">
                <h3 id={`${uid}-sec-${section.key}`} className="text-sm font-bold">
                  {sectionLabel(section, lang, defaultLanguage)}
                </h3>
                {localized(section.helpTexts, lang, defaultLanguage, '') ? (
                  <p className="mt-0.5 text-xs st-mute">{localized(section.helpTexts, lang, defaultLanguage, '')}</p>
                ) : null}
              </div>
            ) : null}
            <div className="grid min-w-0 gap-3.5">
              {sectionFields.map((field) => renderField(field))}
            </div>
          </section>
        );
      })}
    </div>
  );
}

/** Display-only snapshot list used by historical submission detail screens. */
export function PrescriptionSnapshotFields({
  fields,
  attachments,
  onDownload,
}: {
  fields: { fieldKey: string; label: string; sectionLabel: string; displayValue: string; type: string }[];
  attachments?: { assetId: string; fieldKey: string; fileName: string; contentType: string; sizeBytes: number }[];
  onDownload?: (assetId: string, fileName: string) => void;
}) {
  const { t } = useLang();
  const grouped = new Map<string, typeof fields>();
  for (const field of fields) {
    const list = grouped.get(field.sectionLabel) ?? [];
    list.push(field);
    grouped.set(field.sectionLabel, list);
  }
  if (fields.length === 0) {
    return <p className="text-sm st-mute">{t.rxNoValues}</p>;
  }
  return (
    <div className="flex min-w-0 flex-col gap-4">
      {[...grouped.entries()].map(([sectionTitle, list]) => (
        <div key={sectionTitle} className="min-w-0">
          <h3 className="mb-2 border-b border-[var(--border)] pb-1 text-xs font-bold uppercase tracking-wide st-mute">{sectionTitle}</h3>
          <dl className="grid min-w-0 gap-2 sm:grid-cols-2">
            {list.map((field) => (
              <div key={field.fieldKey} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                <dt className="text-[0.6875rem] font-semibold st-mute">{field.label}</dt>
                <dd className="mt-0.5 break-words text-sm font-semibold" dir="auto">
                  {field.displayValue || '—'}
                  {field.type === 'attachment' && attachments ? (
                    <span className="mt-1 flex flex-col gap-1">
                      {attachments.filter((att) => att.fieldKey === field.fieldKey).map((att) => (
                        <button
                          key={att.assetId}
                          type="button"
                          onClick={() => onDownload?.(att.assetId, att.fileName)}
                          className="inline-flex min-h-[44px] items-center gap-1.5 self-start rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 text-xs font-semibold text-[var(--accent-ink)] underline underline-offset-4 hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                        >
                          <FileText aria-hidden className="h-3.5 w-3.5" />
                          <span className="break-all">{att.fileName}</span>
                        </button>
                      ))}
                    </span>
                  ) : null}
                </dd>
              </div>
            ))}
          </dl>
        </div>
      ))}
    </div>
  );
}

// Re-export small helper for pages that need localized option labels.
export function fieldOptionDisplay(
  field: PrescriptionFieldSchema,
  value: unknown,
  lang: string,
  defaultLanguage: string,
  lookups?: PrescriptionLookupCatalog | null,
  values?: PrescriptionValueMap,
): string {
  return normalizedFieldDisplay(field, value, lang, defaultLanguage, lookups, values);
}

export const RX_OPERATOR_LABEL_KEYS: Record<string, string> = {
  equals: 'rxOpEquals',
  notEquals: 'rxOpNotEquals',
  in: 'rxOpIn',
  notIn: 'rxOpNotIn',
  exists: 'rxOpExists',
  notExists: 'rxOpNotExists',
  greaterThan: 'rxOpGreaterThan',
  lessThan: 'rxOpLessThan',
};
