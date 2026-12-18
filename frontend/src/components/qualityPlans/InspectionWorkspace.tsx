// Module 07: inspection execution workspace with typed field rendering,
// controlled measurement units, private evidence upload/download and server
// decision/review/conditional acceptance workflows.
import { useEffect, useRef, useState } from 'react';
import { api, apiDownload, apiUpload } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { formatDateTime } from '../../i18n/format';
import {
  Button, Dialog, ErrorBox, Field, MutationStatus, Pill, SecondaryButton, Section,
  Select, Skeleton, TableCaption, TextArea, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import {
  defaultDateTimeLocal, formatBytes, qualityStatusLabel, saveBlob, splitMulti,
  statusPillTone, toIsoOrNull,
} from './shared';
import type {
  PlanInspectionDetailView, QualityInspectionEvidenceView, QualityTemplateField,
} from './types';

export interface MemberOption {
  membershipId: string;
  userName: string;
}

interface FormValue {
  text: string;
  unit: string;
  checked: boolean;
  multi: string[];
}

const EDITABLE = new Set(['Draft', 'Assigned', 'InProgress']);
const UNIT_OPTIONS = ['mm', 'um', 'cm', 'm', 'deg', 'g', 'mg', 'kg', 'c', 'f', 'min', 's', 'pct', 'ph', 'hz', 'mpa', 'other'];

function initFormValue(field: QualityTemplateField, raw: unknown): FormValue {
  const value: FormValue = {
    text: '', unit: field.unit ?? 'mm', checked: false, multi: splitMulti(raw),
  };
  if (raw && typeof raw === 'object' && !Array.isArray(raw)) {
    const obj = raw as { value?: unknown; unit?: unknown };
    value.text = obj.value === undefined || obj.value === null ? '' : String(obj.value);
    if (typeof obj.unit === 'string' && obj.unit) value.unit = obj.unit;
    return value;
  }
  if (Array.isArray(raw)) return value;
  if (typeof raw === 'boolean') { value.checked = raw; value.text = raw ? 'true' : 'false'; return value; }
  if (raw === undefined || raw === null) return value;
  const text = String(raw);
  if (field.type === 'Boolean' || field.type === 'Checkbox') value.checked = text.toLowerCase() === 'true';
  value.text = text;
  return value;
}

function buildPayload(detail: PlanInspectionDetailView, values: Record<string, FormValue>): Record<string, unknown> {
  const payload: Record<string, unknown> = {};
  for (const section of detail.snapshotSchema.sections) {
    for (const field of section.fields) {
      const value = values[field.code];
      if (!value) continue;
      switch (field.type) {
        case 'Boolean':
        case 'Checkbox':
          payload[field.code] = value.checked;
          break;
        case 'MultiSelect':
          payload[field.code] = value.multi;
          break;
        case 'NumericMeasurement':
          if (value.text.trim()) payload[field.code] = { value: value.text.trim(), unit: value.unit || field.unit || 'mm' };
          break;
        case 'File':
        case 'Image':
          break;
        default:
          if (value.text.trim()) payload[field.code] = value.text.trim();
          else if (!field.required) payload[field.code] = '';
          break;
      }
    }
  }
  return payload;
}

function fieldHint(field: QualityTemplateField, t: ReturnType<typeof useLang>['t']): string {
  const parts: string[] = [];
  if (field.required) parts.push(t.qp_required);
  if (field.instructions) parts.push(field.instructions);
  if (field.unit) parts.push(`${t.qp_unit}: ${field.unit}`);
  if (field.type === 'NumericMeasurement') {
    if (field.target !== null && field.target !== undefined && field.tolerance !== null && field.tolerance !== undefined) {
      parts.push(`${t.qp_target}: ${field.target}, ${t.qp_tolerance}: ${field.tolerance}`);
    } else {
      if (field.min !== null && field.min !== undefined) parts.push(`${t.qp_min}: ${field.min}${field.minInclusive === false ? ' (exclusive)' : ''}`);
      if (field.max !== null && field.max !== undefined) parts.push(`${t.qp_max}: ${field.max}${field.maxInclusive === false ? ' (exclusive)' : ''}`);
    }
  }
  if (field.evidenceRule && field.evidenceRule !== 'Never') parts.push(`${t.qp_evidenceRule}: ${field.evidenceRule}`);
  return parts.join(' · ');
}

export function InspectionWorkspace({
  orgId, inspectionId, members, can, onBack, onOpenInspection,
}: {
  orgId: string;
  inspectionId: string;
  members: MemberOption[];
  can: (permission: string) => boolean;
  onBack: () => void;
  onOpenInspection: (inspectionId: string) => void;
}) {
  const { t, lang } = useLang();
  const detail = useApi<PlanInspectionDetailView>(`/orgs/${orgId}/quality/plan-inspections/${inspectionId}`);
  const mutation = useMutation();
  const [values, setValues] = useState<Record<string, FormValue>>({});
  const [note, setNote] = useState('');
  const [assignee, setAssignee] = useState('');
  const [dueLocal, setDueLocal] = useState('');
  const [evField, setEvField] = useState('');
  const [evDescription, setEvDescription] = useState('');
  const [evFile, setEvFile] = useState<File | null>(null);
  const [reviewDecision, setReviewDecision] = useState('Approve');
  const [reviewNote, setReviewNote] = useState('');
  const [conditionalReason, setConditionalReason] = useState('');
  const [conditionalRestrictions, setConditionalRestrictions] = useState('');
  const [validUntil, setValidUntil] = useState(defaultDateTimeLocal());
  const [cancelOpen, setCancelOpen] = useState(false);
  const [cancelReason, setCancelReason] = useState('');
  const [downloadError, setDownloadError] = useState<unknown>(null);
  const initializedId = useRef<string | null>(null);

  const data = detail.data;
  useEffect(() => {
    if (!data || initializedId.current === data.summary.inspectionId) return;
    initializedId.current = data.summary.inspectionId;
    const initialized: Record<string, FormValue> = {};
    for (const section of data.snapshotSchema.sections) {
      for (const field of section.fields) initialized[field.code] = initFormValue(field, data.draftValues?.[field.code]);
    }
    setValues(initialized);
    setNote(data.evidenceNote ?? '');
    setAssignee(data.summary.assignedInspectorMembershipId ?? '');
    setReviewDecision('Approve');
    setReviewNote('');
    setConditionalReason('');
    setConditionalRestrictions('');
    setValidUntil(defaultDateTimeLocal());
    setEvField('');
    setEvDescription('');
    setEvFile(null);
    mutation.clearError();
    setDownloadError(null);
  }, [data, mutation]);

  function updateValue(code: string, patch: Partial<FormValue>) {
    setValues((current) => ({ ...current, [code]: { ...(current[code] ?? { text: '', unit: 'mm', checked: false, multi: [] }), ...patch } }));
  }

  async function refreshDetail() {
    detail.refresh();
  }

  async function runAction(action: () => Promise<unknown>, after?: (result?: unknown) => void) {
    const ok = await mutation.run(action, refreshDetail);
    if (ok) after?.();
    return ok;
  }

  async function startInspection() {
    await runAction(() => api(`/orgs/${orgId}/quality/plan-inspections/${inspectionId}/start`, { method: 'POST', body: '{}' }));
  }

  async function assignInspector() {
    if (!assignee || !data) return;
    await runAction(() => api(`/orgs/${orgId}/quality/plan-inspections/${inspectionId}/assign`, {
      method: 'POST',
      body: JSON.stringify({
        membershipId: assignee, reason: null, dueDateUtc: toIsoOrNull(dueLocal),
        expectedRowVersion: data.summary.rowVersion,
      }),
    }));
  }

  async function saveDraft() {
    if (!data) return;
    await runAction(() => api(`/orgs/${orgId}/quality/plan-inspections/${inspectionId}/draft`, {
      method: 'PUT',
      body: JSON.stringify({ values: buildPayload(data, values), note: note.trim() || null, expectedRowVersion: data.summary.rowVersion }),
    }));
  }

  async function submitInspection() {
    if (!data) return;
    await runAction(() => api(`/orgs/${orgId}/quality/plan-inspections/${inspectionId}/submit`, {
      method: 'POST',
      body: JSON.stringify({
        values: buildPayload(data, values), note: note.trim() || null,
        expectedRowVersion: data.summary.rowVersion, opKey: null,
      }),
    }));
  }

  async function uploadEvidence() {
    if (!data || !evFile) return;
    const form = new FormData();
    form.append('file', evFile);
    if (evField) form.append('fieldCode', evField);
    if (evDescription.trim()) form.append('description', evDescription.trim());
    const ok = await mutation.run(
      () => apiUpload(`/orgs/${orgId}/quality/plan-inspections/${inspectionId}/evidence`, form),
      refreshDetail,
    );
    if (ok) { setEvFile(null); setEvDescription(''); }
  }

  async function downloadEvidence(evidence: QualityInspectionEvidenceView) {
    setDownloadError(null);
    try {
      const blob = await apiDownload(`/orgs/${orgId}/quality/evidence/${evidence.evidenceId}/download`);
      saveBlob(blob, evidence.fileName);
    } catch (err) {
      setDownloadError(err);
    }
  }

  async function reviewInspection() {
    if (!data) return;
    await runAction(() => api(`/orgs/${orgId}/quality/plan-inspections/${inspectionId}/review`, {
      method: 'POST',
      body: JSON.stringify({ decision: reviewDecision, note: reviewNote.trim() || null, expectedRowVersion: data.summary.rowVersion }),
    }), () => { setReviewNote(''); });
  }

  async function conditionalAccept() {
    if (!data) return;
    await runAction(() => api(`/orgs/${orgId}/quality/plan-inspections/${inspectionId}/conditional-accept`, {
      method: 'POST',
      body: JSON.stringify({
        reason: conditionalReason.trim(), restrictions: conditionalRestrictions.trim(),
        validUntilUtc: toIsoOrNull(validUntil), expectedRowVersion: data.summary.rowVersion,
      }),
    }));
  }

  async function cancelInspection() {
    if (!data) return;
    const ok = await runAction(() => api(`/orgs/${orgId}/quality/plan-inspections/${inspectionId}/cancel`, {
      method: 'POST',
      body: JSON.stringify({ reason: cancelReason.trim(), expectedRowVersion: data.summary.rowVersion }),
    }));
    if (ok) { setCancelOpen(false); setCancelReason(''); }
  }

  async function reinspect() {
    if (!data) return;
    let createdId: string | null = null;
    const ok = await mutation.run(async () => {
      const created = await api<PlanInspectionDetailView>(
        `/orgs/${orgId}/quality/plan-inspections/${inspectionId}/reinspect`,
        {
          method: 'POST',
          body: JSON.stringify({
            assignedInspectorMembershipId: assignee || null, priority: null, dueDateUtc: null, opKey: null,
            expectedRowVersion: data.summary.rowVersion,
          }),
        },
      );
      createdId = created.summary.inspectionId;
    }, refreshDetail);
    if (ok && createdId) onOpenInspection(createdId);
  }

  if (detail.error && !data) return <ErrorBox error={detail.error} onRetry={detail.refresh} />;
  if (detail.loading && !data) return <Skeleton lines={8} />;
  if (!data) return null;

  const summary = data.summary;
  const editable = EDITABLE.has(summary.status);
  const canInspect = can('quality.inspect');
  const canReview = can('quality.review');
  const canRelease = can('quality.release') || can('quality.override');
  const evidenceFields = data.snapshotSchema.sections.flatMap((s) => s.fields).map((f) => f.code);

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <SecondaryButton type="button" onClick={onBack}>{t.qp_backToList}</SecondaryButton>
        <div className="flex flex-wrap items-center gap-2">
          <Pill tone={statusPillTone(summary.status)}>{qualityStatusLabel(t, summary.status)}</Pill>
          {summary.decisionOutcome ? <Pill tone={statusPillTone(summary.decisionOutcome)}>{qualityStatusLabel(t, summary.decisionOutcome)}</Pill> : null}
        </div>
      </div>

      <Section title={`${t.qp_workspace}: ${summary.stageName}`} hint={`${summary.caseNumber ?? summary.caseId} · ${summary.planCode ?? ''} v${summary.planVersionNumber} · ${summary.templateName ?? ''} v${summary.templateVersionNumber}`}>
        <MutationStatus status={mutation.status} />
        {mutation.error ? <div className="mb-3"><ErrorBox error={mutation.error} /></div> : null}
        <div className="grid min-w-0 grid-cols-1 gap-3 text-sm sm:grid-cols-2 lg:grid-cols-3">
          <div><span className="st-mute">{t.qp_assignedInspector}: </span>{summary.assignedInspectorName || summary.assignedInspectorMembershipId || '—'}</div>
          <div><span className="st-mute">{t.qp_dueDate}: </span>{summary.dueDateUtc ? formatDateTime(summary.dueDateUtc, lang) : '—'}</div>
          <div><span className="st-mute">{t.qp_priority}: </span>{summary.priority || '—'}</div>
          {summary.conditionalValidUntilUtc ? (
            <div className="sm:col-span-2 lg:col-span-3">
              <span className="st-mute">{t.qp_validUntil}: </span>{formatDateTime(summary.conditionalValidUntilUtc, lang)}
              {summary.conditionalRestrictions ? ` · ${summary.conditionalRestrictions}` : ''}
            </div>
          ) : null}
          {summary.decisionSummary ? <div className="break-words sm:col-span-2 lg:col-span-3"><span className="st-mute">{t.qp_decisionSummary}: </span>{summary.decisionSummary}</div> : null}
          {summary.decisionOutcome === 'ConditionallyAccepted' ? <div className="sm:col-span-2 lg:col-span-3"><Pill tone="warn">{t.qp_st_ConditionallyAccepted}</Pill></div> : null}
        </div>

        <div className="mt-3 flex flex-wrap items-end gap-2">
          {canReview && ['Draft', 'Assigned', 'InProgress'].includes(summary.status) ? (
            <div className="flex min-w-0 flex-wrap items-end gap-2">
              <div className="min-w-[180px]">
                <Field label={t.qp_assignedInspector}>
                  <Select value={assignee} onChange={(e) => setAssignee(e.target.value)}>
                    <option value="">—</option>
                    {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                  </Select>
                </Field>
              </div>
              <div className="min-w-[180px]">
                <Field label={t.qp_dueDate}>
                  <TextInput type="datetime-local" value={dueLocal} onChange={(e) => setDueLocal(e.target.value)} />
                </Field>
              </div>
              <SecondaryButton type="button" disabled={mutation.busy || !assignee} onClick={() => void assignInspector()}>
                {t.wf_apply}
              </SecondaryButton>
            </div>
          ) : null}
          {canInspect && ['Draft', 'Assigned'].includes(summary.status) ? (
            <Button type="button" disabled={mutation.busy} onClick={() => void startInspection()}>
              {t.qp_startInspection}
            </Button>
          ) : null}
        </div>
      </Section>

      <Section title={t.qp_values} hint={editable ? t.qp_definition : t.qp_afterSubmit}>
        <div className="flex flex-col gap-5">
          {data.snapshotSchema.sections.map((section) => (
            <div key={section.id} className="min-w-0">
              <h3 className="mb-2 font-display text-sm font-bold">{section.title}</h3>
              {section.description ? <p className="mb-2 text-xs st-mute">{section.description}</p> : null}
              <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
                {section.fields.map((field) => {
                  const val = values[field.code] ?? initFormValue(field, data.draftValues?.[field.code]);
                  const hint = fieldHint(field, t);
                  const disabled = !editable || !canInspect;
                  if (field.type === 'File' || field.type === 'Image') {
                    return (
                      <div key={field.code} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-3">
                        <div className="text-sm font-semibold">{field.label}{field.required ? <span aria-hidden className="ms-1 st-err">*</span> : null}</div>
                        {hint ? <div className="mt-1 text-xs st-mute">{hint}</div> : null}
                        <p className="mt-1 text-xs st-mute">{t.qp_addEvidence}</p>
                      </div>
                    );
                  }
                  return (
                    <div key={field.code} className="min-w-0">
                      <Field label={`${field.label}${field.required ? ' *' : ''}`}>
                        {field.type === 'LongText' ? (
                          <TextArea value={val.text} disabled={disabled} rows={2}
                            onChange={(e) => updateValue(field.code, { text: e.target.value })} />
                        ) : field.type === 'Boolean' || field.type === 'Checkbox' ? (
                          <input type="checkbox" className="h-6 w-6" checked={val.checked} disabled={disabled}
                            onChange={(e) => updateValue(field.code, { checked: e.target.checked })} />
                        ) : field.type === 'SingleSelect' || field.type === 'Radio' || field.type === 'PassFail' || field.type === 'PassFailNA' ? (
                          <Select value={val.text} disabled={disabled}
                            onChange={(e) => updateValue(field.code, { text: e.target.value })}>
                            <option value="">—</option>
                            {field.type === 'PassFail' || field.type === 'PassFailNA' ? (
                              <>
                                <option value="Pass">{t.qp_st_Pass}</option>
                                <option value="Fail">{t.qp_st_Fail}</option>
                                {field.type === 'PassFailNA' && field.allowNa ? <option value="NA">NA</option> : null}
                              </>
                            ) : (field.options ?? []).map((option) => <option key={option} value={option}>{option}</option>)}
                          </Select>
                        ) : field.type === 'MultiSelect' ? (
                          <div className="flex flex-wrap gap-2">
                            {(field.options ?? []).map((option) => {
                              const selected = val.multi.includes(option);
                              return (
                                <label key={option} className="flex min-h-[44px] items-center gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-2 text-sm">
                                  <input type="checkbox" className="h-5 w-5" checked={selected} disabled={disabled}
                                    onChange={(e) => {
                                      const next = e.target.checked ? [...val.multi, option] : val.multi.filter((x) => x !== option);
                                      updateValue(field.code, { multi: next });
                                    }} />
                                  {option}
                                </label>
                              );
                            })}
                          </div>
                        ) : field.type === 'NumericMeasurement' ? (
                          <div className="flex min-w-0 gap-2">
                            <TextInput value={val.text} disabled={disabled} inputMode="decimal"
                              onChange={(e) => updateValue(field.code, { text: e.target.value })} />
                            <Select value={val.unit} disabled={disabled} className="w-24"
                              onChange={(e) => updateValue(field.code, { unit: e.target.value })}>
                              {Array.from(new Set([field.unit ?? 'mm', ...UNIT_OPTIONS])).map((u) => (
                                <option key={u} value={u}>{u}</option>
                              ))}
                            </Select>
                          </div>
                        ) : (
                          <TextInput value={val.text} disabled={disabled}
                            inputMode={['Integer', 'Decimal', 'Rating'].includes(field.type) ? 'decimal' : undefined}
                            onChange={(e) => updateValue(field.code, { text: e.target.value })} />
                        )}
                      </Field>
                      {hint ? <p className="mt-1 text-xs st-mute">{hint}</p> : null}
                    </div>
                  );
                })}
              </div>
            </div>
          ))}
        </div>
        {editable && canInspect ? (
          <div className="mt-4 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
            <Field label={t.qp_optionalNote}>
              <TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={2000} />
            </Field>
            <div className="flex flex-wrap gap-2">
              <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void saveDraft()}>
                {t.wf_save}
              </SecondaryButton>
              <Button type="button" disabled={mutation.busy} onClick={() => void submitInspection()}>
                {t.qp_submit}
              </Button>
            </div>
          </div>
        ) : null}
      </Section>

      {data.decision ? (
        <Section title={t.qp_decision} hint={data.decision.summary}>
          <div className="flex flex-wrap gap-2">
            <Pill tone={statusPillTone(data.decision.outcome)}>{qualityStatusLabel(t, data.decision.outcome)}</Pill>
            {data.decision.reviewRequired ? <Pill tone="warn">{t.qp_reviewRequired}</Pill> : null}
          </div>
          {data.decision.failedFields.length > 0 ? (
            <p className="mt-2 text-sm"><span className="st-mute">{t.qp_failedCriteria}: </span>{data.decision.failedFields.join(', ')}</p>
          ) : null}
          {data.decision.warnings.length > 0 ? (
            <ul className="mt-2 list-disc space-y-1 ps-5 text-xs st-warn">
              {data.decision.warnings.map((w, i) => <li key={i}>{w}</li>)}
            </ul>
          ) : null}
          <div className="mt-3 min-w-0 overflow-x-auto" tabIndex={0} role="region" aria-label={t.qp_results}>
            <table className="w-full min-w-[680px] border-collapse text-sm">
              <TableCaption>{t.qp_results}</TableCaption>
              <thead>
                <tr className="border-b border-[var(--border)] text-start">
                  <th scope="col" className="p-2 text-start">{t.qp_field}</th>
                  <th scope="col" className="p-2 text-start">{t.wf_status}</th>
                  <th scope="col" className="p-2 text-start">{t.qp_normalized}</th>
                  <th scope="col" className="p-2 text-start">{t.qp_fieldMessage}</th>
                </tr>
              </thead>
              <tbody>
                {data.decision.fields.map((f) => (
                  <tr key={f.fieldCode} className="border-b border-[var(--border)] align-top">
                    <td className="p-2"><div className="font-semibold">{f.fieldLabel}</div><div className="text-xs st-mute">{f.fieldCode}</div></td>
                    <td className="p-2"><Pill tone={statusPillTone(f.status)}>{qualityStatusLabel(t, f.status)}</Pill></td>
                    <td className="p-2 tnum">
                      {f.rawValue ?? '—'}
                      {f.normalizedValue !== null && f.normalizedValue !== undefined
                        ? ` → ${f.normalizedValue} ${f.normalizedUnit ?? ''}` : ''}
                    </td>
                    <td className="p-2 break-words">{f.message ?? '—'}{f.evidenceRule && f.evidenceRule !== 'Never' ? ` · ${t.qp_evidence}: ${f.evidenceCount}` : ''}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Section>
      ) : null}

      <Section title={t.qp_evidence}>
        {downloadError ? <div className="mb-2"><ErrorBox error={downloadError} /></div> : null}
        {data.evidence.length === 0 ? <p className="text-sm st-mute">{t.qp_noEvidence}</p> : (
          <ul className="flex flex-col gap-2">
            {data.evidence.map((ev) => (
              <li key={ev.evidenceId} className="flex min-w-0 flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] p-2">
                <div className="min-w-0">
                  <div className="break-words text-sm font-semibold">{ev.fileName}</div>
                  <div className="text-xs st-mute">
                    {ev.fieldCode ? `${t.qp_evidenceField}: ${ev.fieldCode} · ` : ''}{formatBytes(ev.sizeBytes)} · {formatDateTime(ev.createdAtUtc, lang)}
                    {ev.description ? ` · ${ev.description}` : ''}
                  </div>
                </div>
                <SecondaryButton type="button" onClick={() => void downloadEvidence(ev)}>{t.qp_download}</SecondaryButton>
              </li>
            ))}
          </ul>
        )}
        {editable && canInspect ? (
          <div className="mt-3 flex flex-col gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
            <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2">
              <Field label={t.qp_evidenceField}>
                <Select value={evField} onChange={(e) => setEvField(e.target.value)}>
                  <option value="">—</option>
                  {evidenceFields.map((code) => <option key={code} value={code}>{code}</option>)}
                </Select>
              </Field>
              <Field label={t.qp_evidenceDescription}>
                <TextInput value={evDescription} onChange={(e) => setEvDescription(e.target.value)} maxLength={1000} />
              </Field>
            </div>
            <Field label={t.qp_evidenceFile}>
              <input type="file" accept="application/pdf,image/png,image/jpeg" className="block min-h-[44px] w-full min-w-0 text-sm"
                onChange={(e) => setEvFile(e.target.files?.[0] ?? null)} />
            </Field>
            <div>
              <SecondaryButton type="button" disabled={mutation.busy || !evFile} onClick={() => void uploadEvidence()}>
                {t.qp_uploadEvidence}
              </SecondaryButton>
            </div>
          </div>
        ) : null}
      </Section>

      {summary.status === 'UnderReview' && canReview ? (
        <Section title={t.qp_reviewAction}>
          <div className="flex flex-col gap-2">
            <Field label={t.qp_reviewAction}>
              <Select value={reviewDecision} onChange={(e) => setReviewDecision(e.target.value)}>
                <option value="Approve">{t.qp_approveReview}</option>
                <option value="Reject">{t.qp_rejectReview}</option>
                <option value="RequestEvidence">{t.qp_requestEvidence}</option>
                <option value="RequestReinspection">{t.qp_requestReinspection}</option>
              </Select>
            </Field>
            <Field label={t.qp_reviewNote}>
              <TextArea value={reviewNote} onChange={(e) => setReviewNote(e.target.value)} rows={2} maxLength={2000} />
            </Field>
            <div>
              <Button type="button" disabled={mutation.busy} onClick={() => void reviewInspection()}>
                {t.qp_approveReview}
              </Button>
            </div>
          </div>
        </Section>
      ) : null}

      {['UnderReview', 'Failed'].includes(summary.status) && canRelease ? (
        <Section title={t.qp_conditionalAccept}>
          <div className="flex flex-col gap-2">
            <Field label={t.qp_conditionalReason}>
              <TextArea value={conditionalReason} onChange={(e) => setConditionalReason(e.target.value)} rows={2} maxLength={1000} />
            </Field>
            <Field label={t.qp_restrictions}>
              <TextInput value={conditionalRestrictions} onChange={(e) => setConditionalRestrictions(e.target.value)} maxLength={1000} />
            </Field>
            <Field label={t.qp_validUntil}>
              <TextInput type="datetime-local" value={validUntil} onChange={(e) => setValidUntil(e.target.value)} />
            </Field>
            <div>
              <Button type="button" disabled={mutation.busy} onClick={() => void conditionalAccept()}>
                {t.qp_conditionalAccept}
              </Button>
            </div>
          </div>
        </Section>
      ) : null}

      <Section title={t.qp_workflow}>
        <div className="flex flex-wrap gap-2">
          {['Failed', 'ConditionallyAccepted'].includes(summary.status) && canInspect ? (
            <Button type="button" disabled={mutation.busy} onClick={() => void reinspect()}>{t.qp_reinspect}</Button>
          ) : null}
          {['Draft', 'Assigned', 'InProgress', 'UnderReview'].includes(summary.status) && (canReview || can('quality.plans.manage')) ? (
            <SecondaryButton type="button" disabled={mutation.busy} onClick={() => setCancelOpen(true)}>
              {t.qp_cancelInspection}
            </SecondaryButton>
          ) : null}
        </div>
        {data.nonconformances.length > 0 ? (
          <div className="mt-3">
            <h3 className="mb-1 text-sm font-semibold">{t.qp_tab_ncrs}</h3>
            <ul className="space-y-1 text-sm">
              {data.nonconformances.map((n) => (
                <li key={n.ncrId} className="break-words">
                  {n.title} · <Pill tone={statusPillTone(n.status)}>{qualityStatusLabel(t, n.status)}</Pill>
                </li>
              ))}
            </ul>
          </div>
        ) : null}
        {data.activeHold ? (
          <p className="mt-3 text-sm"><span className="st-mute">{t.qp_activePlanHolds}: </span>{data.activeHold.reason} · {qualityStatusLabel(t, data.activeHold.status)}</p>
        ) : null}
        {data.assignments.length > 0 ? (
          <div className="mt-3">
            <h3 className="mb-1 text-sm font-semibold">{t.qp_assignments}</h3>
            <ul className="space-y-1 text-xs st-mute">
              {data.assignments.map((a) => (
                <li key={a.assignmentId}>{a.memberName ?? a.membershipId} · {a.action} · {formatDateTime(a.occurredAtUtc, lang)}{a.reason ? ` · ${a.reason}` : ''}</li>
              ))}
            </ul>
          </div>
        ) : null}
      </Section>

      {cancelOpen ? (
        <Dialog title={t.qp_cancelInspection} onClose={() => setCancelOpen(false)}>
          <div className="flex flex-col gap-3">
            <Field label={t.qp_cancelReason}>
              <TextArea value={cancelReason} onChange={(e) => setCancelReason(e.target.value)} rows={2} maxLength={1000} />
            </Field>
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setCancelOpen(false)}>{t.wf_close}</SecondaryButton>
              <Button type="button" disabled={mutation.busy || cancelReason.trim().length < 3} onClick={() => void cancelInspection()}>
                {t.qp_cancelInspection}
              </Button>
            </div>
          </div>
        </Dialog>
      ) : null}

      {errorsBlock(detail.error, detail.refresh, t)}
    </div>
  );
}

function errorsBlock(error: unknown, retry: () => void, _t: unknown) {
  if (!error) return null;
  return <div className="mt-2"><ErrorBox error={error} onRetry={retry} /></div>;
}
