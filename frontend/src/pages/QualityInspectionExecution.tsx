// Phase 35: inspection execution workspace. Criteria are shown exactly as
// pinned in the released template revision; values are recorded as observations
// and reviewed separately.

import { useState } from 'react';
import { useParams } from 'react-router';
import { api } from '../api/client';
import { formatDateTime } from '../i18n/format';
import { useLang } from '../i18n/lang';
import type { Dict } from '../i18n/strings';
import {
  ErrorBox, Field, Pill, SecondaryButton, Section, Select, Skeleton,
  TextInput, useMutation,
} from '../components/ui';
import { Button } from '@/components/ui/button';
import { useApi } from '../components/useApi';

interface CaseInspection {
  inspectionId: string; caseId: string; taskId?: string | null; verdict: string;
  reason?: string | null; inspectorMembershipId: string; createdAtUtc: string;
  templateId?: string | null; templateRevisionNumber?: number | null;
  reviewStatus: string; reviewNote?: string | null;
}
interface TemplateRow {
  templateId: string; title: string; category: string; status: string;
  currentRevisionNumber?: number | null;
}
interface Criterion {
  code?: string | null; text: string; resultType: string; unit?: string | null;
  min?: number | null; max?: number | null; allowedValues: string[];
  method?: string | null; source?: string | null; required: boolean; requiresEvidence: boolean;
}
interface CriterionEvaluation {
  code: string; text: string; status: string; message?: string | null;
  observedValue?: string | null; unit?: string | null; recordedResult?: string | null;
}
interface ObservationView {
  observationId: string; item: string; observedValue: string; unit?: string | null;
  reference?: string | null; result?: string | null; evidenceAssetId?: string | null;
  inspectorMembershipId: string; createdAtUtc: string;
}
interface InspectionWorkspace {
  inspectionId: string; caseId: string; caseNumber: string; taskId?: string | null;
  verdict: string; reason?: string | null; reviewStatus: string;
  templateId?: string | null; templateRevisionNumber?: number | null;
  criteria: Criterion[]; observations: ObservationView[]; evaluations: CriterionEvaluation[];
  hasBlockingProblem: boolean; hasFailure: boolean;
}
interface InspectionReviewItem {
  inspectionId: string; reviewStatus: string; reviewNote?: string | null;
}

function reviewTone(status: string): 'ok' | 'err' | 'warn' | 'mute' {
  if (status === 'Approved') return 'ok';
  if (status === 'Rejected') return 'err';
  if (status === 'ChangesRequested') return 'warn';
  return 'mute';
}

function reviewLabel(t: Dict, status: string): string {
  if (status === 'Approved') return t.qr_approved;
  if (status === 'Rejected') return t.qr_rejected;
  if (status === 'ChangesRequested') return t.qr_changes;
  return t.qr_pending;
}

function criterionTone(status: string): 'ok' | 'err' | 'warn' | 'mute' {
  if (status === 'Pass') return 'ok';
  if (status === 'Fail' || status === 'Invalid') return 'err';
  if (status === 'Missing') return 'warn';
  return 'mute';
}

function criterionLabel(t: Dict, status: string): string {
  if (status === 'Pass') return t.qi_pass;
  if (status === 'Fail') return t.qi_fail;
  if (status === 'Invalid') return t.qi_invalid;
  if (status === 'Missing') return t.qi_missing;
  if (status === 'Info') return (t as unknown as Record<string, string>).qi_info ?? status;
  return t.qi_skipped;
}

/** Localized inspection verdict: a Pass/Fail judgment is displayed in the
 *  interface language, never as the raw server enum. */
function verdictLabel(t: Dict, verdict: string): string {
  if (verdict === 'Pass') return t.verdictPass;
  if (verdict === 'Fail') return t.verdictFail;
  return verdict;
}

function resultLabel(t: Dict, result: string): string {
  if (result === 'Pass') return t.qi_pass;
  if (result === 'Fail') return t.qi_fail;
  if (result === 'Info') return t.qi_info;
  return result;
}

/** Criterion result types are stable template codes (`numeric`, `check`, …). */
function resultTypeLabel(t: Dict, resultType: string): string {
  const dict = t as unknown as Record<string, string>;
  return dict[`qi_type_${resultType.toLowerCase()}`] ?? resultType;
}

function worstCriterionStatus(values: string[]): string {
  const order = ['Invalid', 'Missing', 'Fail', 'Pass', 'Skipped'];
  for (const status of order) if (values.includes(status)) return status;
  return 'Missing';
}

export function InspectionExecutionSection() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const templates = useApi<TemplateRow[]>(`/orgs/${orgId}/quality/templates`);
  const [caseId, setCaseId] = useState('');
  const [submitted, setSubmitted] = useState<string | null>(null);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const inspections = useApi<CaseInspection[]>(submitted
    ? `/cases/${encodeURIComponent(submitted)}/inspections` : null);
  const workspace = useApi<InspectionWorkspace>(submitted && selectedId
    ? `/cases/${encodeURIComponent(submitted)}/inspections/${selectedId}/workspace` : null);
  const mutation = useMutation();

  const [templateId, setTemplateId] = useState('');
  // No verdict is preselected: a Pass is a governed decision, not a default.
  const [verdict, setVerdict] = useState('');
  const [reason, setReason] = useState('');
  const [criterionCode, setCriterionCode] = useState('');
  const [observedValue, setObservedValue] = useState('');
  const [unit, setUnit] = useState('');
  const [reference, setReference] = useState('');
  const [evidenceId, setEvidenceId] = useState('');
  const [result, setResult] = useState('');

  const releasedTemplates = (templates.data ?? []).filter((x) => x.status === 'Released');
  const selectedTemplate = releasedTemplates.find((x) => x.templateId === templateId) ?? null;
  const verdictMissing = verdict !== 'Pass' && verdict !== 'Fail';
  // Observations can only be recorded once the inspection exists, so at
  // creation time the pinned released plan is the only evidence a Pass can
  // rest on. A Pass is therefore not submittable with no plan selected and no
  // recorded observation; a Fail remains recordable without a plan.
  const passNeedsPlan = verdict === 'Pass' && !selectedTemplate;
  const canCreate = !mutation.busy && !verdictMissing && !passNeedsPlan;
  const selectedCriterion = workspace.data?.criteria.find(
    (c) => (c.code ?? c.text) === criterionCode);

  function load(next: string) {
    if (!next) return;
    if (next === submitted) { inspections.refresh(); workspace.refresh(); }
    else { setSubmitted(next); setSelectedId(null); }
  }

  async function createInspection() {
    if (!submitted || !canCreate) return;
    const template = selectedTemplate;
    const ok = await mutation.run(
      () => api<InspectionReviewItem>(`/cases/${encodeURIComponent(submitted)}/inspections`, {
        method: 'POST',
        body: JSON.stringify({
          taskId: null, verdict, reason: reason.trim() || null,
          templateId: template?.templateId ?? null,
          templateRevisionNumber: template?.currentRevisionNumber ?? null,
        }),
      }),
      () => { setReason(''); setVerdict(''); inspections.refresh(); },
    );
    if (!ok) return;
    try {
      const rows = await api<CaseInspection[]>(
        `/cases/${encodeURIComponent(submitted)}/inspections`);
      const latest = rows[rows.length - 1];
      if (latest) setSelectedId(latest.inspectionId);
    } catch {
      // The refresh below already re-reads the list; a failed
      // latest-row lookup must not surface an unhandled rejection.
    }
    inspections.refresh();
  }

  async function addObservation() {
    if (!submitted || !selectedId || !selectedCriterion) return;
    await mutation.run(
      () => api(`/cases/${encodeURIComponent(submitted)}/inspections/${selectedId}/observations`, {
        method: 'POST',
        body: JSON.stringify({
          item: selectedCriterion.code ?? selectedCriterion.text,
          observedValue: observedValue.trim(),
          unit: unit.trim() || null,
          reference: reference.trim() || null,
          result: result || null,
          evidenceAssetId: evidenceId.trim() || null,
        }),
      }),
      () => {
        setObservedValue(''); setReference(''); setEvidenceId(''); setResult('');
        workspace.refresh(); inspections.refresh();
      },
    );
  }

  function statusFor(code: string): string {
    const rows = (workspace.data?.evaluations ?? []).filter((e) => e.code === code);
    return worstCriterionStatus(rows.map((e) => e.status));
  }

  const criterionTotal = workspace.data?.criteria.length ?? 0;
  const criterionDone = (workspace.data?.criteria ?? [])
    .filter((c) => statusFor(c.code ?? c.text) !== 'Missing').length;
  const criterionPct = criterionTotal > 0 ? Math.round((criterionDone / criterionTotal) * 100) : 0;

  return (
    <Section title={t.qi_title} hint={t.qi_hint}>
      <form className="mb-3 flex flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 sm:flex-row"
        onSubmit={(e) => { e.preventDefault(); load(caseId.trim()); }}>
        <TextInput value={caseId} onChange={(e) => setCaseId(e.target.value)}
          placeholder={t.qi_caseId} aria-label={t.qi_caseId} dir="ltr"
          className="tnum flex-1" maxLength={64} />
        <SecondaryButton type="submit">{t.qi_load}</SecondaryButton>
      </form>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {mutation.busy ? <p role="status" className="mb-2 text-xs st-mute">{t.loading}…</p> : null}

      {submitted ? (
        <div className="grid items-start gap-3 xl:grid-cols-[19rem_minmax(0,1fr)]">
          <div className="order-2 flex min-w-0 flex-col gap-3 xl:order-1">

      {submitted ? (
        <div className="grid gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)] md:grid-cols-2">
          <div className="md:col-span-2"><h3 className="text-[0.62rem] font-semibold uppercase tracking-wide st-faint">{t.qi_create}</h3></div>
          {templates.loading && !templates.data ? (
            <div className="md:col-span-2"><Skeleton lines={1} /></div>
          ) : templates.error && !templates.data ? (
            <div className="md:col-span-2"><ErrorBox error={templates.error} onRetry={templates.refresh} /></div>
          ) : (
          <Field label={t.qi_template}>
            <Select value={templateId} onChange={(e) => setTemplateId(e.target.value)}>
              <option value="">{t.qi_noTemplate}</option>
              {releasedTemplates.map((x) => (
                <option key={x.templateId} value={x.templateId}>{x.title} (r{x.currentRevisionNumber})</option>
              ))}
            </Select>
          </Field>
          )}
          <div className="md:col-span-2">
            <span className="mb-1.5 block text-[0.8125rem] font-semibold">{t.qi_verdict}</span>
            <div role="group" aria-label={t.qi_verdict} className="grid grid-cols-2 gap-1.5">
              {(['Pass', 'Fail'] as const).map((v) => (
                <button
                  key={v}
                  type="button"
                  aria-pressed={verdict === v}
                  onClick={() => setVerdict(v)}
                  className={`inline-flex min-h-[44px] items-center justify-center gap-1.5 rounded-[var(--r-sm)] border text-sm font-semibold transition-colors ${verdict === v
                    ? v === 'Pass'
                      ? 'border-[var(--ok)] bg-[var(--ok-soft)] text-[var(--ok)]'
                      : 'border-[var(--err)] bg-[var(--err-soft)] text-[var(--err)]'
                    : 'border-[var(--border)] text-[var(--ink-2)] hover:border-[var(--border-strong)] hover:text-[var(--ink)]'}`}
                >
                  <span aria-hidden className={`h-2 w-2 rounded-full ${v === 'Pass' ? 'bg-[var(--ok)]' : 'bg-[var(--err)]'}`} />
                  {verdictLabel(t, v)}
                </button>
              ))}
            </div>
          </div>
          <Field label={t.qi_reason}><TextInput value={reason} onChange={(e) => setReason(e.target.value)} maxLength={1000} /></Field>
          <div className="flex flex-wrap items-center gap-x-2 gap-y-1 md:col-span-2">
            <Button
              type="button"
              aria-describedby={verdictMissing || passNeedsPlan ? 'qi-create-gate' : undefined}
              className="!min-h-[44px] !px-3 !text-xs"
              disabled={!canCreate}
              onClick={() => void createInspection()}
            >
              {t.qi_create}
            </Button>
            {!mutation.busy && (verdictMissing || passNeedsPlan) ? (
              <p id="qi-create-gate" role="status" className="text-[0.68rem] st-warn">
                {verdictMissing ? `${t.qi_verdict}: ${t.qi_required}` : t.qi_noCriteria}
              </p>
            ) : null}
            {!mutation.busy && !verdictMissing && !passNeedsPlan && verdict === 'Pass' && selectedTemplate ? (
              <p role="status" className="text-[0.68rem] st-warn">{t.qi_planIncomplete}</p>
            ) : null}
          </div>
        </div>
      ) : null}

      {submitted ? (
        <section className="overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
          <div className="flex items-center justify-between gap-2 border-b border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
            <h3 className="text-sm font-bold">{t.qi_inspections}</h3>
            <span className="tnum rounded-[var(--r-pill)] bg-[var(--surface)] px-2 py-0.5 text-[0.66rem] font-semibold st-mute">
              {inspections.data?.length ?? 0}
            </span>
          </div>
          <div className="p-2">
          {inspections.error && inspections.data ? <div className="mb-2"><ErrorBox error={inspections.error} onRetry={inspections.refresh} /></div> : null}
          {inspections.loading && inspections.data ? <p role="status" className="mb-1 text-xs st-mute">{t.loading}…</p> : null}
          {inspections.loading && !inspections.data ? <Skeleton lines={2} /> : inspections.error && !inspections.data ? <ErrorBox error={inspections.error} onRetry={inspections.refresh} /> : !inspections.data || inspections.data.length === 0 ? <p className="px-1 py-3 text-xs st-mute">{t.qi_noInspections}</p> : (
            <ul className="flex flex-col gap-1.5">
              {inspections.data.map((i) => {
                const active = selectedId === i.inspectionId;
                return (
                  <li key={i.inspectionId} className="relative overflow-hidden rounded-[var(--r-sm)] border border-[var(--border)]">
                    <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${i.verdict === 'Pass' ? 'bg-[var(--ok)]' : 'bg-[var(--err)]'}`} />
                    <button
                      type="button"
                      aria-pressed={active}
                      onClick={() => setSelectedId(i.inspectionId)}
                      className={`w-full min-h-[44px] px-2.5 py-2 text-start text-sm ps-3.5 transition-colors ${active
                        ? 'border-transparent bg-[var(--accent-soft)]'
                        : 'border-transparent bg-[var(--surface)] hover:bg-[var(--surface-tint)]'}`}
                    >
                      <span className="flex flex-wrap items-center justify-between gap-2">
                        <span className="tnum font-semibold">{verdictLabel(t, i.verdict)}{i.templateId ? ` · r${i.templateRevisionNumber}` : ''}</span>
                        <span className="flex gap-1.5">
                          <Pill tone={i.verdict === 'Pass' ? 'ok' : 'err'}>{verdictLabel(t, i.verdict)}</Pill>
                          <Pill tone={reviewTone(i.reviewStatus)}>{reviewLabel(t, i.reviewStatus)}</Pill>
                        </span>
                      </span>
                      <span className="mt-1 block truncate text-xs st-mute">{i.reason ?? '—'}</span>
                      <span className="tnum mt-0.5 block truncate text-[0.62rem] st-faint">{formatDateTime(i.createdAtUtc, lang)}</span>
                    </button>
                  </li>
                );
              })}
            </ul>
          )}
          </div>
        </section>
      ) : null}
          </div>

          <div className="order-1 min-w-0 xl:order-2">
      {submitted ? (
        selectedId ? (
          <section className="overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
            {workspace.error && workspace.data ? <div className="p-3 pb-0"><ErrorBox error={workspace.error} onRetry={workspace.refresh} /></div> : null}
            {workspace.loading && workspace.data ? <p role="status" className="px-3 pt-3 text-xs st-mute">{t.loading}…</p> : null}
            {workspace.loading && !workspace.data ? <div className="p-3"><Skeleton lines={5} /></div> : workspace.error && !workspace.data ? <div className="p-3"><ErrorBox error={workspace.error} onRetry={workspace.refresh} /></div> : workspace.data ? (
              <div>
                <div className={`border-b border-[var(--border)] border-t-[3px] p-3 ${workspace.data.verdict === 'Pass' ? 'border-t-[var(--ok)] bg-[var(--ok-soft)]/40' : 'border-t-[var(--err)] bg-[var(--err-soft)]/40'}`}>
                  <div className="flex flex-wrap items-start justify-between gap-2">
                    <div className="min-w-0">
                      <p className="text-[0.6rem] font-semibold uppercase tracking-wide st-faint">{t.qi_workspace}</p>
                      <p className="tnum font-display text-base font-bold">{workspace.data.caseNumber}</p>
                      <p className="text-[0.68rem] st-faint">{t.qi_reviewHint}</p>
                    </div>
                    <div className="flex flex-wrap items-center gap-1.5">
                      <Pill tone={workspace.data.verdict === 'Pass' ? 'ok' : 'err'}>{verdictLabel(t, workspace.data.verdict)}</Pill>
                      <Pill tone={reviewTone(workspace.data.reviewStatus)}>{reviewLabel(t, workspace.data.reviewStatus)}</Pill>
                      {workspace.data.templateId ? <span className="tnum rounded-[var(--r-pill)] bg-[var(--surface)] px-2 py-0.5 text-[0.62rem] font-semibold st-mute">{t.qc_templateShort}: r{workspace.data.templateRevisionNumber}</span> : null}
                    </div>
                  </div>
                  <div className="mt-2">
                    <div className="flex items-center justify-between text-[0.62rem] st-faint">
                      <span>{t.qi_criteria} <span className="tnum font-semibold">{criterionDone}/{criterionTotal}</span></span>
                      <span className="tnum font-semibold">{criterionPct}%</span>
                    </div>
                    <div className="mt-1 h-1.5 overflow-hidden rounded-[var(--r-pill)] bg-[var(--bg-deep)]" role="img" aria-label={`${t.qi_criteria}: ${criterionDone}/${criterionTotal}`}>
                      <div className="h-full rounded-[var(--r-pill)] bg-[var(--accent)] transition-[width] duration-[var(--dur-panel)] ease-[var(--ease-out)]" style={{ width: `${criterionPct}%` }} />
                    </div>
                  </div>
                </div>

                <div className="flex flex-col gap-3 p-3">
                  {workspace.data.verdict === 'Pass' && workspace.data.hasBlockingProblem
                    && workspace.data.reviewStatus === 'PendingReview' ? (
                    <p role="status" className="rounded-[var(--r-sm)] border border-[var(--warn)]/40 bg-[var(--warn-soft)] px-2.5 py-2 text-xs text-[var(--warn)]">
                      {t.qi_planIncomplete}
                    </p>
                  ) : null}
                  <div>
                    <h4 className="mb-1.5 text-[0.62rem] font-semibold uppercase tracking-wide st-faint">{t.qi_criteria}</h4>
                    {workspace.data.criteria.length === 0 ? <p className="text-xs st-mute">{t.qi_noCriteria}</p> : (
                      <ol className="flex flex-col gap-1.5">
                        {workspace.data.criteria.map((c) => {
                          const code = c.code ?? c.text;
                          const status = statusFor(code);
                          const limits = c.resultType === 'numeric'
                            ? `${c.min ?? '—'} .. ${c.max ?? '—'} ${c.unit ?? ''}`
                            : c.resultType === 'categorical' ? c.allowedValues.join(', ') : '—';
                          const edge = status === 'Pass'
                            ? 'border-s-[var(--ok)]'
                            : status === 'Fail' || status === 'Invalid'
                              ? 'border-s-[var(--err)]'
                              : status === 'Missing' ? 'border-s-[var(--warn)]' : 'border-s-[var(--ink-3)]';
                          return (
                            <li key={code}>
                              <button
                                type="button"
                                onClick={() => { setCriterionCode(code); setUnit(c.unit ?? ''); setResult(''); document.getElementById('qi-observed-value')?.focus(); }}
                                className={`w-full min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border)] border-s-[3px] ${edge} bg-[var(--surface)] p-2.5 text-start transition-colors hover:bg-[var(--surface-tint)]`}
                              >
                                <span className="flex items-start justify-between gap-2">
                                  <span className="min-w-0 text-xs font-semibold leading-snug">{c.text}{c.required ? <span aria-hidden className="text-[var(--err)]"> *</span> : null}</span>
                                  <Pill tone={criterionTone(status)}>{criterionLabel(t, status)}</Pill>
                                </span>
                                <span className="mt-1.5 flex flex-wrap items-center gap-1">
                                  <span className="rounded-[var(--r-pill)] bg-[var(--bg)] px-1.5 py-0.5 text-[0.6rem] font-semibold st-mute">{resultTypeLabel(t, c.resultType)}</span>
                                  <span className="tnum rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-1.5 py-0.5 text-[0.6rem] st-faint">{limits}</span>
                                  {c.source ? <span className="max-w-full truncate rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-1.5 py-0.5 text-[0.6rem] st-faint">{c.source}</span> : null}
                                </span>
                              </button>
                            </li>
                          );
                        })}
                      </ol>
                    )}
                  </div>
                  {workspace.data.reviewStatus === 'Approved' || workspace.data.reviewStatus === 'Rejected' ? (
                    <p role="status" className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-xs st-mute">
                      {t.qi_evidenceLocked}
                    </p>
                  ) : workspace.data.criteria.length > 0 ? (
                    <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                      <h4 className="mb-2 text-[0.62rem] font-semibold uppercase tracking-wide st-faint">{t.qi_addObservation}</h4>
                      <div className="grid gap-2 md:grid-cols-2">
                        <Field label={t.qi_characteristic}>
                          <Select value={criterionCode} onChange={(e) => {
                            const next = e.target.value;
                            setCriterionCode(next);
                            const criterion = workspace.data?.criteria.find((c) => (c.code ?? c.text) === next);
                            setUnit(criterion?.unit ?? '');
                            setResult('');
                          }}>
                            <option value="">—</option>
                            {workspace.data.criteria.map((c) => <option key={c.code ?? c.text} value={c.code ?? c.text}>{c.text}</option>)}
                          </Select>
                        </Field>
                        <Field label={t.qi_observedValue}><TextInput id="qi-observed-value" value={observedValue} onChange={(e) => setObservedValue(e.target.value)} maxLength={200} /></Field>
                        <Field label={t.qi_unit}><TextInput value={unit} onChange={(e) => setUnit(e.target.value)} maxLength={16} /></Field>
                        <Field label={t.qi_result}>
                          <Select value={result} onChange={(e) => setResult(e.target.value)}>
                            <option value="">—</option><option value="Pass">{resultLabel(t, 'Pass')}</option>
                            <option value="Fail">{resultLabel(t, 'Fail')}</option><option value="Info">{resultLabel(t, 'Info')}</option>
                          </Select>
                        </Field>
                        <Field label={t.qi_reference}><TextInput value={reference} onChange={(e) => setReference(e.target.value)} maxLength={200} /></Field>
                        <Field label={t.qi_evidenceId}><TextInput value={evidenceId} onChange={(e) => setEvidenceId(e.target.value)} dir="ltr" className="tnum" maxLength={64} /></Field>
                        <div className="md:col-span-2">
                          <Button type="button" className="!min-h-[44px] !px-3.5 !text-xs" disabled={mutation.busy || !criterionCode || !observedValue.trim()} onClick={() => void addObservation()}>{t.qi_addObservation}</Button>
                        </div>
                      </div>
                    </div>
                  ) : null}
                  <div>
                    <div className="mb-1.5 flex items-center justify-between gap-2">
                      <h4 className="text-[0.62rem] font-semibold uppercase tracking-wide st-faint">{t.qi_observations}</h4>
                      <span className="tnum rounded-[var(--r-pill)] bg-[var(--bg)] px-2 py-0.5 text-[0.62rem] font-semibold st-mute">{workspace.data.observations.length}</span>
                    </div>
                    {workspace.data.observations.length === 0 ? <p className="text-xs st-mute">{t.qi_noObservations}</p> : (
                      <ul className="flex flex-col gap-1.5">
                        {workspace.data.observations.map((o) => (
                          <li key={o.observationId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2.5 text-xs shadow-[var(--shadow-1)]">
                            <div className="flex flex-wrap items-center justify-between gap-2">
                              <span className="tnum min-w-0 truncate font-semibold">{o.item}</span>
                              {o.result ? <Pill tone={o.result === 'Pass' ? 'ok' : o.result === 'Fail' ? 'err' : 'mute'}>{resultLabel(t, o.result)}</Pill> : null}
                            </div>
                            <p className="tnum mt-1 text-sm font-medium">{o.observedValue}{o.unit ? ` ${o.unit}` : ''}</p>
                            {o.reference ? <p className="mt-0.5 text-[0.62rem] st-faint">{o.reference}</p> : null}
                            {o.evidenceAssetId ? <p className="tnum mt-0.5 break-all text-[0.6rem] st-faint" dir="ltr">{t.qi_evidence}: {o.evidenceAssetId}</p> : null}
                            <p className="tnum mt-0.5 text-[0.6rem] st-faint">{formatDateTime(o.createdAtUtc, lang)}</p>
                          </li>
                        ))}
                      </ul>
                    )}
                  </div>
                </div>
              </div>
            ) : <div className="p-3"><p className="text-xs st-mute">{t.empty}</p></div>}
          </section>
        ) : (
          <div className="grid min-h-[16rem] place-items-center rounded-[var(--r-lg)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] px-4 py-10 text-center">
            <div>
              <p className="text-sm font-semibold st-mute">{t.qi_workspace}</p>
              <p className="mt-1 text-xs st-faint">{t.qi_reviewHint}</p>
            </div>
          </div>
        )
      ) : null}
          </div>
        </div>
      ) : null}
    </Section>
  );
}
