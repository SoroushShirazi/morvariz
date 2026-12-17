// Module 03: guided mobile-first clinic prescription fill + amendment flow.
// The dynamic form renders the published schema snapshot, stores canonical FDI
// tooth codes, handles private uploads, draft save/resume, review checklist,
// server validation and structured 422 field errors.

import { useEffect, useMemo, useRef, useState } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router';
import {
  ArrowLeft, CheckCircle2, ChevronLeft, ChevronRight, FileText, Save, Send, SkipForward,
} from 'lucide-react';
import { api, apiDownload, apiUpload, ApiError } from '../api/client';
import { useLang } from '../i18n/lang';
import { formatDateTime } from '../i18n/format';
import {
  Button, Empty, ErrorBox, Page, Pill, SecondaryButton, Section, Skeleton, StatusText,
} from '../components/ui';
import { useApi } from '../components/useApi';
import { PrescriptionFormRenderer } from '../components/prescriptions/PrescriptionFormRenderer';
import { computeVisibility, effectiveValues, fieldMap } from '../components/prescriptions/condition';
import {
  downloadBlob, ensureFieldDefaults, groupDraftIssues, issuesFromProblem,
  localizeIssue, normalizedFieldDisplay, reviewChecklist, type PrescriptionFieldErrors,
} from '../components/prescriptions/helpers';
import {
  fieldLabel, localized, sectionLabel, type PortalPrescriptionTemplateDetails,
  type PrescriptionDraftDetails, type PrescriptionDraftValidationView,
  type PrescriptionFieldSchema, type PrescriptionLookupCatalog, type PrescriptionSubmissionDetails,
  type PrescriptionTemplateSchema, type PrescriptionUploadView, type PrescriptionValueMap,
  type PrescriptionValidationIssue,
} from '../components/prescriptions/model';

interface GuidedProps {
  mode: 'draft' | 'amendment';
  schema: PrescriptionTemplateSchema;
  lookups: PrescriptionLookupCatalog;
  initialValues: PrescriptionValueMap;
  initialUploads?: Record<string, PrescriptionUploadView>;
  amendmentReason?: string | null;
  stale?: boolean;
  savedAt?: string | null;
  saving?: boolean;
  submitting?: boolean;
  externalError?: unknown;
  onSaveDraft?: (values: PrescriptionValueMap) => Promise<boolean>;
  onValidate?: (values: PrescriptionValueMap) => Promise<PrescriptionDraftValidationView | null>;
  onSubmit: (values: PrescriptionValueMap) => Promise<PrescriptionFieldErrors | null>;
}

function GuidedPrescriptionForm({
  mode,
  schema,
  lookups,
  initialValues,
  initialUploads,
  amendmentReason,
  stale = false,
  savedAt,
  saving = false,
  submitting = false,
  externalError,
  onSaveDraft,
  onValidate,
  onSubmit,
}: GuidedProps) {
  const { t, lang } = useLang();
  const defaultLanguage = schema.defaultLanguage || 'fa';
  const [values, setValues] = useState<PrescriptionValueMap>(() =>
    ensureFieldDefaults(schema, JSON.parse(JSON.stringify(initialValues ?? {})) as PrescriptionValueMap),
  );
  const [uploadsMap, setUploadsMap] = useState<Record<string, PrescriptionUploadView>>(() => ({ ...(initialUploads ?? {}) }));
  const [step, setStep] = useState(0);
  const [localErrors, setLocalErrors] = useState<PrescriptionFieldErrors | null>(null);
  const [validation, setValidation] = useState<PrescriptionDraftValidationView | null>(null);
  const [validationIssues, setValidationIssues] = useState<PrescriptionValidationIssue[]>([]);
  const [focusFieldKey, setFocusFieldKey] = useState<string | null>(null);
  const [savingLocal, setSavingLocal] = useState(false);
  const [validating, setValidating] = useState(false);
  const [submittingLocal, setSubmittingLocal] = useState(false);
  const [lastSavedAt, setLastSavedAt] = useState<string | null>(savedAt ?? null);
  const [downloadError, setDownloadError] = useState<unknown>(null);
  const [unexpectedError, setUnexpectedError] = useState<unknown>(null);

  const visibility = useMemo(() => computeVisibility(schema, values), [schema, values]);
  const effective = useMemo(() => effectiveValues(schema, values), [schema, values]);
  const fieldsByKey = useMemo(() => fieldMap(schema), [schema]);

  const orderedSections = useMemo(
    () => [...(schema.sections ?? [])].sort((a, b) => a.order - b.order),
    [schema],
  );
  const stepSections = useMemo(
    () => orderedSections.filter((sec) => [...sec.fields].some((f) => visibility[f.key] !== false)),
    [orderedSections, visibility],
  );
  const steps = useMemo(
    () => [
      ...stepSections.map((sec) => ({
        key: sec.key,
        label: sectionLabel(sec, lang, defaultLanguage),
        section: sec,
      })),
      { key: '__review__', label: t.rxReview, section: null as typeof orderedSections[number] | null },
    ],
    [stepSections, lang, defaultLanguage, t.rxReview],
  );

  useEffect(() => {
    if (step >= steps.length) setStep(Math.max(0, steps.length - 1));
  }, [step, steps.length]);

  useEffect(() => {
    if (savedAt) setLastSavedAt(savedAt);
  }, [savedAt]);

  const activeIndex = Math.min(step, steps.length - 1);
  const current = steps[activeIndex] ?? steps[steps.length - 1];
  const isReview = current?.key === '__review__';
  const checklist = useMemo(
    () => reviewChecklist(schema, values, lang, defaultLanguage),
    [schema, values, lang, defaultLanguage],
  );

  function goStep(nextIndex: number) {
    setStep(Math.max(0, Math.min(steps.length - 1, nextIndex)));
    setFocusFieldKey(null);
    requestAnimationFrame(() => {
      document.getElementById('rx-guided-top')?.scrollIntoView({ block: 'start', behavior: 'smooth' });
    });
  }

  function jumpToField(fieldKey: string) {
    const sectionIndex = stepSections.findIndex((sec) => [...sec.fields].some((f) => f.key === fieldKey));
    if (sectionIndex < 0) return;
    setStep(sectionIndex);
    setFocusFieldKey(fieldKey);
  }

  function handleChange(next: PrescriptionValueMap) {
    setValues(next);
    if (localErrors) setLocalErrors(null);
    if (validation) {
      setValidation(null);
      setValidationIssues([]);
    }
  }

  async function handleUpload(_field: PrescriptionFieldSchema, file: File): Promise<PrescriptionUploadView> {
    const form = new FormData();
    form.append('file', file, file.name);
    const uploaded = await apiUpload<PrescriptionUploadView>('/portal/prescriptions/uploads', form);
    setUploadsMap((prev) => ({ ...prev, [uploaded.assetId]: uploaded }));
    return uploaded;
  }

  async function handleDownload(upload: PrescriptionUploadView) {
    setDownloadError(null);
    try {
      const blob = await apiDownload(`/portal/prescriptions/uploads/${upload.assetId}/content`);
      downloadBlob(blob, upload.fileName);
    } catch (err) {
      setDownloadError(err);
    }
  }

  async function handleSaveDraft() {
    if (!onSaveDraft || savingLocal || saving) return;
    setSavingLocal(true);
    setUnexpectedError(null);
    try {
      const ok = await onSaveDraft(effective);
      if (ok) setLastSavedAt(new Date().toISOString());
    } catch (err) {
      setUnexpectedError(err);
    } finally {
      setSavingLocal(false);
    }
  }

  async function handleValidate() {
    if (!onValidate || validating) return;
    setValidating(true);
    setUnexpectedError(null);
    setLocalErrors(null);
    try {
      const result = await onValidate(values);
      if (result) {
        setValidation(result);
        setValidationIssues(result.errors ?? []);
        if (!result.valid) setLocalErrors(groupDraftIssues(result.errors ?? []));
      }
    } catch (err) {
      setUnexpectedError(err);
    } finally {
      setValidating(false);
    }
  }

  async function handleSubmit() {
    if (submittingLocal || submitting) return;
    setSubmittingLocal(true);
    setUnexpectedError(null);
    setLocalErrors(null);
    try {
      const errors = await onSubmit(effective);
      if (errors) {
        setLocalErrors(errors);
        setStep(steps.length - 1);
      }
    } catch (err) {
      setUnexpectedError(err);
    } finally {
      setSubmittingLocal(false);
    }
  }

  const errorCount = localErrors
    ? Object.values(localErrors.byField).reduce((sum, list) => sum + list.length, 0) + localErrors.general.length
    : 0;
  const busySave = savingLocal || saving;
  const busySubmit = submittingLocal || submitting;
  const reviewFields = stepSections.flatMap((sec) => {
    const visibleFields = [...sec.fields]
      .sort((a, b) => a.order - b.order)
      .filter((field) => visibility[field.key] !== false);
    return visibleFields.length > 0 ? [{ section: sec, fields: visibleFields }] : [];
  });

  return (
    <div className="flex min-w-0 flex-col gap-4" id="rx-guided-top">
      {stale ? (
        <div className="flex min-w-0 flex-col gap-2 rounded-[var(--r-lg)] border border-[var(--warn)] bg-[var(--warn-soft)] p-3.5 text-sm" role="alert">
          <p className="font-bold">{t.rxDraftStale}</p>
          <p className="text-xs">{t.rxDraftStaleHint}</p>
          <Link
            to="/portal/prescriptions"
            className="inline-flex min-h-[44px] items-center justify-center self-start rounded-[var(--r-sm)] bg-[var(--accent)] px-4 text-sm font-semibold text-[var(--on-accent)]"
          >
            {t.rxBackToPortal}
          </Link>
        </div>
      ) : null}
      {amendmentReason ? (
        <div className="flex min-w-0 flex-col gap-1 rounded-[var(--r-lg)] border border-[var(--warn)] bg-[var(--warn-soft)] p-3.5 text-sm" role="note">
          <p className="flex items-center gap-1.5 text-xs font-bold">
            <FileText aria-hidden className="h-3.5 w-3.5" />
            {t.rxAmendmentBanner}
          </p>
          <p className="break-words font-semibold" dir="auto">{amendmentReason}</p>
          <p className="text-[0.6875rem] st-mute">{t.rxSnapshotSchemaNote.replace('{version}', String(schema.schemaVersion))}</p>
        </div>
      ) : null}
      {externalError ? <ErrorBox error={externalError} /> : null}
      {unexpectedError ? <ErrorBox error={unexpectedError} /> : null}
      {downloadError ? <ErrorBox error={downloadError} /> : null}
      {stale ? null : (
        <>
          <div className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <p className="text-xs font-bold st-mute">
                {t.rxStepOf.replace('{current}', String(activeIndex + 1)).replace('{total}', String(steps.length))}
              </p>
              {mode === 'draft' ? (
                <p className="tnum text-[0.6875rem] st-faint" role="status">
                  {lastSavedAt ? t.rxDraftSavedAt.replace('{time}', formatDateTime(lastSavedAt, lang)) : t.rxDraftSaved}
                </p>
              ) : null}
            </div>
            <div className="mt-2 h-1.5 w-full overflow-hidden rounded-full bg-[var(--bg-deep)]" aria-hidden>
              <div
                className="h-full rounded-full bg-[var(--accent)] transition-[width]"
                style={{ width: `${Math.round(((activeIndex + 1) / Math.max(1, steps.length)) * 100)}%` }}
              />
            </div>
            <div className="mt-2 sm:hidden">
              <label className="flex flex-col gap-1 text-[0.625rem] font-semibold st-mute">
                {t.rxSections}
                <select
                  aria-label={t.rxSections}
                  value={activeIndex}
                  onChange={(e) => goStep(Number(e.target.value))}
                  className="min-h-[44px] w-full rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm font-semibold"
                >
                  {steps.map((s, i) => (
                    <option key={s.key} value={i}>{i + 1}. {s.label}</option>
                  ))}
                </select>
              </label>
            </div>
            <div className="mt-2 hidden flex-wrap gap-1.5 sm:flex">
              {steps.map((s, i) => {
                const active = i === activeIndex;
                return (
                  <button
                    key={s.key}
                    type="button"
                    aria-current={active ? 'step' : undefined}
                    onClick={() => goStep(i)}
                    className={`inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-pill)] border px-3 text-xs font-semibold transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] ${
                      active
                        ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                        : i < activeIndex
                          ? 'border-[var(--border)] bg-[var(--surface-tint)] text-[var(--ink-2)]'
                          : 'border-[var(--border)] bg-[var(--surface)] st-mute hover:border-[var(--accent)]'
                    }`}
                  >
                    {i < activeIndex ? <CheckCircle2 aria-hidden className="h-3.5 w-3.5 text-[var(--ok)]" /> : <span className="tnum">{i + 1}</span>}
                    <span className="max-w-[180px] truncate">{s.label}</span>
                  </button>
                );
              })}
            </div>
          </div>

          {!isReview && current?.section ? (
            <Section
              title={sectionLabel(current.section, lang, defaultLanguage)}
              hint={localized(current.section.helpTexts, lang, defaultLanguage, '') || undefined}
            >
              <PrescriptionFormRenderer
                schema={schema}
                values={values}
                onChange={handleChange}
                lookups={lookups}
                errors={localErrors}
                uploads={uploadsMap}
                onUpload={handleUpload}
                onDownload={(upload) => void handleDownload(upload)}
                sectionKey={current.section.key}
                showSectionHeaders={false}
                focusFieldKey={focusFieldKey}
                idPrefix="rx-fill"
              />
              {errorCount > 0 && localErrors ? (
                <div className="mt-3 rounded-[var(--r-md)] border border-[var(--err)] bg-[var(--err-soft)] p-2.5 text-xs" role="alert">
                  <p className="font-semibold text-[var(--err)]">{t.rxValidationFailed}</p>
                  <ul className="mt-1 flex flex-col gap-1">
                    {Object.entries(localErrors.byField).map(([key, msgs]) => (
                      <li key={key}>
                        <button
                          type="button"
                          onClick={() => jumpToField(key)}
                          className="inline-flex min-h-[44px] items-center gap-1 font-semibold underline underline-offset-4"
                        >
                          {fieldLabel(fieldsByKey.get(key) ?? { key, labels: { [defaultLanguage]: key } }, lang, defaultLanguage)}: {msgs.join(' · ')}
                        </button>
                      </li>
                    ))}
                    {localErrors.general.map((msg, i) => <li key={i}>{msg}</li>)}
                  </ul>
                </div>
              ) : null}
              {validation && validation.valid ? (
                <p className="mt-3 flex items-center gap-1.5 text-xs font-semibold text-[var(--ok)]" role="status">
                  <CheckCircle2 aria-hidden className="h-4 w-4" />
                  {t.rxValidationPassed}
                </p>
              ) : null}
            </Section>
          ) : (
            <Section
              title={t.rxReviewTitle}
              hint={t.rxReviewHint}
            >
              {errorCount > 0 && localErrors ? (
                <div className="mb-3 rounded-[var(--r-md)] border border-[var(--err)] bg-[var(--err-soft)] p-3 text-xs" role="alert">
                  <p className="font-bold text-[var(--err)]">{t.rxValidationFailed} ({errorCount})</p>
                  <ul className="mt-1.5 flex flex-col gap-1.5">
                    {Object.entries(localErrors.byField).map(([key, msgs]) => (
                      <li key={key} className="break-words">
                        <button
                          type="button"
                          onClick={() => jumpToField(key)}
                          className="inline-flex min-h-[44px] items-center gap-1 text-start font-semibold underline underline-offset-4"
                        >
                          {fieldLabel(fieldsByKey.get(key) ?? { key, labels: { [defaultLanguage]: key } }, lang, defaultLanguage)}: {msgs.join(' · ')}
                        </button>
                      </li>
                    ))}
                    {localErrors.general.map((msg, i) => <li key={i} className="break-words">{msg}</li>)}
                  </ul>
                </div>
              ) : null}

              {validation && !validation.valid && validationIssues.length > 0 ? (
                <div className="mb-3 rounded-[var(--r-md)] border border-[var(--err)] bg-[var(--err-soft)] p-3 text-xs" role="alert">
                  <p className="font-bold text-[var(--err)]">{t.rxValidationFailed} ({validationIssues.length})</p>
                  <ul className="mt-1.5 flex flex-col gap-1.5">
                    {validationIssues.map((issue, i) => (
                      <li key={i} className="break-words">
                        {issue.fieldKey ? (
                          <button
                            type="button"
                            onClick={() => jumpToField(issue.fieldKey!)}
                            className="inline-flex min-h-[44px] items-center text-start font-semibold underline underline-offset-4"
                          >
                            {localizeIssue(issue, lang, t as unknown as Record<string, string>)}
                          </button>
                        ) : localizeIssue(issue, lang, t as unknown as Record<string, string>)}
                      </li>
                    ))}
                  </ul>
                </div>
              ) : null}
              {validation && validation.valid ? (
                <p className="mb-3 flex items-center gap-1.5 rounded-[var(--r-md)] border border-[var(--ok)] bg-[var(--ok-soft)] p-2.5 text-xs font-semibold text-[var(--ok)]" role="status">
                  <CheckCircle2 aria-hidden className="h-4 w-4" />
                  {t.rxValidationPassed}
                </p>
              ) : null}

              {checklist.missing.length > 0 || checklist.rules.length > 0 ? (
                <div className="mb-3 rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] p-3 text-xs" role="note">
                  <p className="font-bold">{t.rxReviewMissing}</p>
                  {checklist.missing.length > 0 ? (
                    <ul className="mt-1.5 flex flex-col gap-1">
                      {checklist.missing.map((item) => (
                        <li key={item.fieldKey}>
                          <button
                            type="button"
                            onClick={() => jumpToField(item.fieldKey)}
                            className="inline-flex min-h-[44px] items-center gap-1 font-semibold text-start underline underline-offset-4"
                          >
                            <SkipForward aria-hidden className="h-3.5 w-3.5" />
                            {item.label}
                          </button>
                        </li>
                      ))}
                    </ul>
                  ) : null}
                  {checklist.rules.length > 0 ? (
                    <ul className="mt-1.5 flex flex-col gap-1.5">
                      {checklist.rules.map((rule) => (
                        <li key={rule.key} className="break-words">
                          <span className="font-semibold">{rule.message}</span>
                          {rule.fieldKeys.length > 0 ? (
                            <span className="ms-1">
                              {rule.fieldKeys.map((fk) => (
                                <button
                                  key={fk}
                                  type="button"
                                  onClick={() => jumpToField(fk)}
                                  className="me-1 inline-flex min-h-[44px] items-center underline underline-offset-4"
                                >
                                  {fieldLabel(fieldsByKey.get(fk) ?? { key: fk, labels: { [defaultLanguage]: fk } }, lang, defaultLanguage)}
                                </button>
                              ))}
                            </span>
                          ) : null}
                        </li>
                      ))}
                    </ul>
                  ) : null}
                </div>
              ) : null}

              <div className="flex min-w-0 flex-col gap-4">
                {reviewFields.map(({ section, fields }) => (
                  <div key={section.key} className="min-w-0">
                    <h3 className="mb-2 border-b border-[var(--border)] pb-1 text-xs font-bold uppercase tracking-wide st-mute">
                      {sectionLabel(section, lang, defaultLanguage)}
                    </h3>
                    <dl className="grid min-w-0 gap-2 sm:grid-cols-2">
                      {fields.map((field) => {
                        const display = normalizedFieldDisplay(
                          field, effective[field.key], lang, defaultLanguage, lookups, effective, uploadsMap,
                        );
                        return (
                          <div
                            key={field.key}
                            className={`min-w-0 rounded-[var(--r-md)] border p-2.5 ${
                              localErrors?.byField[field.key]
                                ? 'border-[var(--err)] bg-[var(--err-soft)]'
                                : 'border-[var(--border)] bg-[var(--surface-tint)]'
                            }`}
                          >
                            <dt className="text-[0.6875rem] font-semibold st-mute">
                              {fieldLabel(field, lang, defaultLanguage)}
                              {field.required ? <span className="ms-1 text-[var(--err)]">*</span> : null}
                            </dt>
                            <dd className="mt-0.5 break-words text-sm font-semibold" dir="auto">
                              {display || '—'}
                            </dd>
                          </div>
                        );
                      })}
                    </dl>
                  </div>
                ))}
                {reviewFields.length === 0 ? <Empty>{t.rxNoValues}</Empty> : null}
              </div>
            </Section>
          )}

          <div className="sticky bottom-0 z-10 -mx-1 flex flex-wrap items-center gap-2 rounded-t-[var(--r-lg)] border border-b-0 border-[var(--border)] bg-[var(--surface)] p-2.5 pb-[max(0.625rem,env(safe-area-inset-bottom))] shadow-[0_-12px_28px_-22px_rgb(0_0_0/0.5)] sm:rounded-[var(--r-lg)] sm:border-b sm:pb-2.5">
            <SecondaryButton
              type="button"
              disabled={activeIndex === 0}
              onClick={() => goStep(activeIndex - 1)}
              className="flex-1 sm:flex-none"
            >
              <ChevronLeft aria-hidden className="h-4 w-4 rtl:rotate-180" />
              {t.rxPrevious}
            </SecondaryButton>
            {mode === 'draft' ? (
              <SecondaryButton
                type="button"
                disabled={busySave || !onSaveDraft}
                onClick={() => void handleSaveDraft()}
                className="flex-1 sm:flex-none"
              >
                <Save aria-hidden className="h-4 w-4" />
                {busySave ? t.rxSaving : t.rxSaveDraft}
              </SecondaryButton>
            ) : null}
            <span className="hidden flex-1 sm:block" />
            {!isReview ? (
              <Button type="button" onClick={() => goStep(activeIndex + 1)} className="flex-1 sm:flex-none">
                {activeIndex === steps.length - 2 ? t.rxReview : t.rxNext}
                <ChevronRight aria-hidden className="h-4 w-4 rtl:rotate-180" />
              </Button>
            ) : (
              <>
                {onValidate ? (
                  <SecondaryButton
                    type="button"
                    disabled={validating || busySubmit}
                    onClick={() => void handleValidate()}
                    className="flex-1 sm:flex-none"
                  >
                    {validating ? t.rxValidating : t.rxValidate}
                  </SecondaryButton>
                ) : null}
                <Button
                  type="button"
                  disabled={busySubmit || validating}
                  onClick={() => void handleSubmit()}
                  className="flex-1 sm:flex-none"
                >
                  <Send aria-hidden className="h-4 w-4" />
                  {busySubmit
                    ? (mode === 'amendment' ? t.rxSubmittingAmendment : t.rxSubmitting)
                    : (mode === 'amendment' ? t.rxSubmitAmendment : t.rxSubmitPrescription)}
                </Button>
              </>
            )}
          </div>
        </>
      )}
    </div>
  );
}

function uploadsFromDraft(draft: PrescriptionDraftDetails): Record<string, PrescriptionUploadView> {
  const out: Record<string, PrescriptionUploadView> = {};
  for (const att of draft.attachments ?? []) {
    out[att.assetId] = {
      assetId: att.assetId, fileName: att.fileName, contentType: att.contentType,
      sizeBytes: att.sizeBytes, version: att.version,
    };
  }
  return out;
}

export function PortalPrescriptionFillPage() {
  const { draftId = '' } = useParams();
  const { t, lang } = useLang();
  const navigate = useNavigate();
  const draft = useApi<PrescriptionDraftDetails>(draftId ? `/portal/prescriptions/drafts/${draftId}` : null);
  const template = useApi<PortalPrescriptionTemplateDetails>(
    draft.data ? `/portal/prescriptions/templates/${draft.data.templateId}?lang=${lang}` : null,
  );
  const [rowVersion, setRowVersion] = useState<string>('');
  const [saving, setSaving] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [externalError, setExternalError] = useState<unknown>(null);
  const [savedAt, setSavedAt] = useState<string | null>(null);
  const idemKey = useRef<string>(`rx-submit-${draftId}-${Date.now()}`);

  useEffect(() => {
    if (draft.data) {
      setRowVersion(draft.data.rowVersion);
      setSavedAt(draft.data.updatedAtUtc);
    }
  }, [draft.data?.draftId, draft.data?.rowVersion]);

  async function persist(values: PrescriptionValueMap): Promise<PrescriptionDraftDetails> {
    const saved = await api<PrescriptionDraftDetails>(`/portal/prescriptions/drafts/${draftId}`, {
      method: 'PUT',
      body: JSON.stringify({ values, expectedRowVersion: rowVersion || null }),
    });
    setRowVersion(saved.rowVersion);
    setSavedAt(saved.updatedAtUtc);
    return saved;
  }

  async function handleSaveDraft(values: PrescriptionValueMap): Promise<boolean> {
    if (saving) return false;
    setSaving(true);
    setExternalError(null);
    try {
      await persist(values);
      return true;
    } catch (err) {
      setExternalError(err);
      return false;
    } finally {
      setSaving(false);
    }
  }

  async function handleValidate(values: PrescriptionValueMap): Promise<PrescriptionDraftValidationView | null> {
    setExternalError(null);
    try {
      return await api<PrescriptionDraftValidationView>(`/portal/prescriptions/drafts/${draftId}/validate`, {
        method: 'POST',
        body: JSON.stringify({ values }),
      });
    } catch (err) {
      setExternalError(err);
      return null;
    }
  }

  async function handleSubmit(values: PrescriptionValueMap): Promise<PrescriptionFieldErrors | null> {
    if (submitting) return { byField: {}, general: [] };
    setSubmitting(true);
    setExternalError(null);
    try {
      await persist(values);
      const submission = await api<PrescriptionSubmissionDetails>(`/portal/prescriptions/drafts/${draftId}/submit`, {
        method: 'POST',
        headers: { 'Idempotency-Key': idemKey.current },
        body: JSON.stringify({}),
      });
      navigate(`/portal/prescriptions/submissions/${submission.submissionId}?created=1`);
      return null;
    } catch (err) {
      if (err instanceof ApiError && (err.problem.status === 422 || err.problem.status === 400) && err.problem.errors) {
        const issues = issuesFromProblem(err);
        if (Object.keys(issues.byField).length > 0 || issues.general.length > 0) return issues;
      }
      setExternalError(err);
      return { byField: {}, general: [] };
    } finally {
      setSubmitting(false);
    }
  }

  if (draft.loading && !draft.data) {
    return (
      <Page title={t.rxPortalTitle} eyebrow={t.portal}>
        <Skeleton lines={6} />
      </Page>
    );
  }
  if (draft.error && !draft.data) {
    return (
      <Page
        title={t.rxPortalTitle}
        eyebrow={<Link to="/portal/prescriptions" className="underline underline-offset-4">{t.rxBackToPortal}</Link>}
      >
        <ErrorBox error={draft.error} onRetry={draft.refresh} />
      </Page>
    );
  }
  if (!draft.data) {
    return (
      <Page title={t.rxPortalTitle} eyebrow={t.portal}>
        <Empty>{t.errNotFound}</Empty>
      </Page>
    );
  }

  const stale = draft.data.templateStale;
  const templateData = template.data;

  return (
    <Page
      title={draft.data.templateName}
      eyebrow={
        <Link to="/portal/prescriptions" className="inline-flex min-h-[44px] items-center gap-1 underline-offset-4 hover:underline">
          <ArrowLeft aria-hidden className="h-3.5 w-3.5 rtl:rotate-180" />
          {t.rxBackToPortal}
        </Link>
      }
      description={
        <span className="flex flex-wrap items-center gap-1.5">
          <code className="rounded-[var(--r-sm)] bg-[var(--bg-deep)] px-1.5 py-0.5 text-[0.6875rem] font-bold text-[var(--ink)]" dir="ltr">{draft.data.templateCode}</code>
          <Pill tone="warn">{t.rxStatusDraft}</Pill>
          <span>{t.rxVersionN.replace('{n}', String(draft.data.templateVersionNumber))}</span>
          <span>·</span>
          <span>{draft.data.productCategory}</span>
        </span>
      }
    >
      {stale ? (
        <div className="flex min-w-0 flex-col gap-2 rounded-[var(--r-lg)] border border-[var(--warn)] bg-[var(--warn-soft)] p-3.5 text-sm" role="alert">
          <p className="font-bold">{t.rxDraftStale}</p>
          <p className="text-xs">{t.rxDraftStaleHint}</p>
          <Link
            to="/portal/prescriptions"
            className="inline-flex min-h-[44px] items-center justify-center self-start rounded-[var(--r-sm)] bg-[var(--accent)] px-4 text-sm font-semibold text-[var(--on-accent)]"
          >
            {t.rxBackToPortal}
          </Link>
        </div>
      ) : template.loading && !template.data ? (
        <Skeleton lines={6} />
      ) : template.error && !template.data ? (
        <ErrorBox error={template.error} onRetry={template.refresh} />
      ) : templateData ? (
        <GuidedPrescriptionForm
          key={`${draft.data.draftId}-${templateData.versionId}`}
          mode="draft"
          schema={templateData.schema}
          lookups={templateData.lookups}
          initialValues={draft.data.values ?? {}}
          initialUploads={uploadsFromDraft(draft.data)}
          savedAt={savedAt}
          saving={saving}
          submitting={submitting}
          externalError={externalError}
          onSaveDraft={handleSaveDraft}
          onValidate={handleValidate}
          onSubmit={handleSubmit}
        />
      ) : (
        <Empty>{t.errNotFound}</Empty>
      )}
    </Page>
  );
}

export function PortalPrescriptionAmendPage() {
  const { submissionId = '' } = useParams();
  const [params] = useSearchParams();
  const requestedAmendmentId = params.get('amendmentId');
  const { t, lang } = useLang();
  const navigate = useNavigate();
  const detail = useApi<PrescriptionSubmissionDetails>(
    submissionId ? `/portal/prescriptions/submissions/${submissionId}?lang=${lang}` : null,
  );
  const lookups = useApi<PrescriptionLookupCatalog>(submissionId ? '/portal/prescriptions/lookups' : null);
  const [submitting, setSubmitting] = useState(false);
  const [externalError, setExternalError] = useState<unknown>(null);
  const [idemKey] = useState(() => `rx-amend-${submissionId}-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`);

  async function handleSubmit(values: PrescriptionValueMap): Promise<PrescriptionFieldErrors | null> {
    if (!openAmendment || submitting) return { byField: {}, general: [] };
    setSubmitting(true);
    setExternalError(null);
    try {
      const result = await api<PrescriptionSubmissionDetails>(
        `/portal/prescriptions/amendments/${openAmendment.amendmentRequestId}/submit`,
        {
          method: 'POST',
          headers: { 'Idempotency-Key': idemKey },
          body: JSON.stringify({ values }),
        },
      );
      navigate(`/portal/prescriptions/submissions/${result.submissionId}?amended=1`);
      return null;
    } catch (err) {
      if (err instanceof ApiError && (err.problem.status === 422 || err.problem.status === 400) && err.problem.errors) {
        const issues = issuesFromProblem(err);
        if (Object.keys(issues.byField).length > 0 || issues.general.length > 0) return issues;
      }
      setExternalError(err);
      return { byField: {}, general: [] };
    } finally {
      setSubmitting(false);
    }
  }

  if (detail.loading && !detail.data) {
    return (
      <Page title={t.rxAmendPrescription} eyebrow={t.portal}>
        <Skeleton lines={6} />
      </Page>
    );
  }
  if (detail.error && !detail.data) {
    return (
      <Page title={t.rxAmendPrescription} eyebrow={t.portal}>
        <ErrorBox error={detail.error} onRetry={detail.refresh} />
      </Page>
    );
  }
  if (!detail.data) {
    return (
      <Page title={t.rxAmendPrescription} eyebrow={t.portal}>
        <Empty>{t.errNotFound}</Empty>
      </Page>
    );
  }

  const d = detail.data;
  const openAmendment = d.openAmendment
    ? d.openAmendment
    : (requestedAmendmentId
      ? d.amendments.find((a) => a.amendmentRequestId === requestedAmendmentId && a.status === 'Open') ?? null
      : null);
  const backLink = (
    <Link
      to={`/portal/prescriptions/submissions/${d.submissionId}`}
      className="inline-flex min-h-[44px] items-center gap-1 underline-offset-4 hover:underline"
    >
      <ArrowLeft aria-hidden className="h-3.5 w-3.5 rtl:rotate-180" />
      {t.rxOpenSubmission}
    </Link>
  );

  if (!openAmendment) {
    return (
      <Page title={`${t.rxAmendPrescription} · ${d.templateName}`} eyebrow={backLink}>
        <Empty title={t.rxAmendments}>{t.rxOpenAmendment}</Empty>
      </Page>
    );
  }
  if (lookups.loading && !lookups.data) {
    return (
      <Page title={`${t.rxAmendPrescription} · ${d.templateName}`} eyebrow={backLink}>
        <Skeleton lines={6} />
      </Page>
    );
  }
  if (lookups.error && !lookups.data) {
    return (
      <Page title={`${t.rxAmendPrescription} · ${d.templateName}`} eyebrow={backLink}>
        <ErrorBox error={lookups.error} onRetry={lookups.refresh} />
      </Page>
    );
  }

  const initialUploads: Record<string, PrescriptionUploadView> = {};
  for (const att of d.attachments ?? []) {
    initialUploads[att.assetId] = {
      assetId: att.assetId, fileName: att.fileName, contentType: att.contentType,
      sizeBytes: att.sizeBytes, version: att.version,
    };
  }

  return (
    <Page
      title={`${t.rxAmendPrescription} · ${d.templateName}`}
      eyebrow={backLink}
      description={
        <span className="flex flex-wrap items-center gap-1.5">
          <code className="rounded-[var(--r-sm)] bg-[var(--bg-deep)] px-1.5 py-0.5 text-[0.6875rem] font-bold text-[var(--ink)]" dir="ltr">{d.templateCode}</code>
          <Pill tone="warn">{t.rxOpenAmendment}</Pill>
          <span>{t.rxVersionN.replace('{n}', String(d.templateVersionNumber))}</span>
          <span>·</span>
          <span>{t.pRxRevisionRow.replace('{n}', String(d.revisionNumber))}</span>
          {d.caseNumber ? <span className="tnum rounded-[var(--r-sm)] bg-[var(--bg-deep)] px-1.5 py-0.5 font-bold text-[var(--ink)]">{d.caseNumber}</span> : null}
          <Pill tone={submissionToneLabel(d.status)}><StatusText code={d.status} /></Pill>
        </span>
      }
    >
      <GuidedPrescriptionForm
        key={`${d.submissionId}-${openAmendment.amendmentRequestId}`}
        mode="amendment"
        schema={d.schema}
        lookups={lookups.data ?? {
          fieldTypes: [], bindings: [], productCategories: [], catalogItems: [], materials: [],
          shadeSystems: [], shadeValues: [], teeth: [], options: [],
        }}
        initialValues={d.values ?? {}}
        initialUploads={initialUploads}
        amendmentReason={openAmendment.reason}
        submitting={submitting}
        externalError={externalError}
        onSubmit={handleSubmit}
      />
      <span className="sr-only">{lang}</span>
    </Page>
  );
}

function submissionToneLabel(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (status === 'Submitted') return 'info';
  if (status === 'Accepted' || status === 'Completed') return 'ok';
  if (status === 'Rejected' || status === 'Cancelled') return 'err';
  return 'mute';
}
