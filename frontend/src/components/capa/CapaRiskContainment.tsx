// Module 08: configurable risk assessments and containment actions.
// Quality-hold containment is executed by Module 07's hold workflow.
import { useEffect, useMemo, useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { formatDateOnly, formatDateTime } from '../../i18n/format';
import {
  Button, ErrorBox, Field, MutationStatus, Section, Select, Skeleton,
  TextArea, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import type {
  CapaContainmentView, CapaRiskAssessmentView, CapaRiskModel, MemberOption,
} from './types';
import {
  CONTAINMENT_INTEGRATIONS, PRIORITIES, RISK_CATEGORIES, RISK_KINDS,
  riskLabel, splitIds, splitLines, todayDate, humanize, toneFor,
} from './shared';

export function CapaRiskSection({
  orgId, capaId, can, open, onChanged,
}: {
  orgId: string; capaId: string; can: (p: string) => boolean; open: boolean; onChanged: () => void;
}) {
  const { t } = useLang();
  const rows = useApi<CapaRiskAssessmentView[]>(`/orgs/${orgId}/capa/${capaId}/risk-assessments`);
  const models = useApi<CapaRiskModel[]>(`/orgs/${orgId}/capa/risk-models`);
  const mutation = useMutation();
  const activeModels = useMemo(
    () => (models.data ?? []).filter((m) => m.isActive && m.approvedAtUtc),
    [models.data],
  );
  const [modelId, setModelId] = useState('');
  const [kind, setKind] = useState('Initial');
  const [rationale, setRationale] = useState('');
  const [evidenceIds, setEvidenceIds] = useState('');
  const [inputs, setInputs] = useState<Record<string, string>>({});
  const selectedModel = activeModels.find((m) => m.riskModelId === modelId) ?? activeModels[0] ?? null;

  useEffect(() => {
    if (!selectedModel) { setInputs({}); return; }
    const next: Record<string, string> = {};
    for (const dim of selectedModel.configuration.dimensions) {
      next[dim.code] = dim.scale[0]?.code ?? '';
    }
    setInputs(next);
  }, [selectedModel?.riskModelId]);

  async function create() {
    if (!selectedModel) return;
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capaId}/risk-assessments`, {
      method: 'POST',
      body: JSON.stringify({
        riskModelId: selectedModel.riskModelId,
        kind,
        inputs,
        rationale: rationale.trim(),
        evidenceIds: splitIds(evidenceIds),
      }),
    }), () => { rows.refresh(); onChanged(); setRationale(''); setEvidenceIds(''); });
  }
  async function submit(id: string, expectedRowVersion: string) {
    await mutation.run(() => api(`/orgs/${orgId}/capa/risk-assessments/${id}/submit`, {
      method: 'POST',
      body: JSON.stringify({ reason: null, note: null, expectedRowVersion }),
    }), () => { rows.refresh(); onChanged(); });
  }

  return (
    <Section title={t.capa_ws_risk} hint={`${t.capa_rk_model}: ${activeModels.map((m) => `${m.name} v${m.version}`).join(', ') || '—'}`}>
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {rows.error && !rows.data ? <ErrorBox error={rows.error} onRetry={rows.refresh} /> : null}
      {rows.loading && !rows.data ? <Skeleton lines={3} /> : null}
      {rows.data && rows.data.length === 0 ? <p className="text-sm st-mute">{t.capa_rk_none}</p> : null}
      <ul className="flex flex-col gap-2">
        {(rows.data ?? []).map((r) => (
          <RiskRow key={r.assessmentId} orgId={orgId} row={r} canReview={can('capa.review') && open}
            onSubmit={() => void submit(r.assessmentId, r.rowVersion)}
            onChanged={() => { rows.refresh(); onChanged(); }} mutationBusy={mutation.busy} />
        ))}
      </ul>
      {can('capa.manage') && open ? (
        <div className="mt-4 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
          <h3 className="text-sm font-semibold">{t.capa_rk_add}</h3>
          {activeModels.length === 0 ? <p className="text-sm st-mute">{t.capa_st_numeric_required}</p> : (
            <>
              <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
                <Field label={t.capa_rk_model}>
                  <Select value={selectedModel?.riskModelId ?? ''} onChange={(e) => setModelId(e.target.value)}>
                    {activeModels.map((m) => <option key={m.riskModelId} value={m.riskModelId}>{m.name} v{m.version} ({humanize(m.method)})</option>)}
                  </Select>
                </Field>
                <Field label={t.capa_rk_kind}>
                  <Select value={kind} onChange={(e) => setKind(e.target.value)}>
                    {RISK_KINDS.map((k) => <option key={k} value={k}>{dynKind(t, k)}</option>)}
                  </Select>
                </Field>
              </div>
              {selectedModel ? (
                <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
                  {selectedModel.configuration.dimensions.map((dim) => (
                    <Field key={dim.code} label={dim.label}>
                      <Select value={inputs[dim.code] ?? ''}
                        onChange={(e) => setInputs((prev) => ({ ...prev, [dim.code]: e.target.value }))}>
                        {dim.scale.map((opt) => <option key={opt.code} value={opt.code}>{opt.label} ({opt.ordinal})</option>)}
                      </Select>
                    </Field>
                  ))}
                </div>
              ) : null}
              <Field label={t.capa_rk_rationale}><TextArea value={rationale} onChange={(e) => setRationale(e.target.value)} rows={2} maxLength={2000} /></Field>
              <Field label={t.capa_rk_evidence}><TextInput value={evidenceIds} onChange={(e) => setEvidenceIds(e.target.value)} /></Field>
              <div><Button type="button" disabled={mutation.busy || !selectedModel || rationale.trim().length < 5} onClick={() => void create()}>{t.capa_rk_add}</Button></div>
            </>
          )}
        </div>
      ) : null}
    </Section>
  );
}

function dynKind(t: Parameters<typeof riskLabel>[0], kind: string): string {
  const key = `capa_rk_kind_${kind}`;
  const value = (t as unknown as Record<string, string>)[key];
  return value ?? humanize(kind);
}

function RiskRow({
  orgId, row, canReview, onSubmit, onChanged, mutationBusy,
}: {
  orgId: string; row: CapaRiskAssessmentView; canReview: boolean;
  onSubmit: () => void; onChanged: () => void; mutationBusy: boolean;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [note, setNote] = useState('');
  async function decide(decision: 'Approve' | 'Reject') {
    await mutation.run(() => api(`/orgs/${orgId}/capa/risk-assessments/${row.assessmentId}/${decision.toLowerCase()}`, {
      method: 'POST',
      body: JSON.stringify({ decision, note: note.trim() || null, expectedRowVersion: row.rowVersion }),
    }), () => { onChanged(); setNote(''); });
  }
  const inputEntries = Object.entries(row.inputs ?? {});
  return (
    <li className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0">
          <div className="break-words text-sm font-semibold">{dynKind(t, row.kind)} · {riskLabel(t, row.category)} · {row.score !== null && row.score !== undefined ? `${t.capa_rk_score}: ${row.score}` : t.capa_rk_no_score}</div>
          <div className="text-xs st-mute">v{row.modelVersion} · {row.assessorName ?? row.assessorMembershipId.slice(0, 8)} · {formatDateTime(row.assessedAtUtc, lang)}</div>
        </div>
        <span className={`text-xs font-semibold tone-${toneFor(row.status)}`}>{humanize(row.status)}</span>
      </div>
      <p className="mt-1 break-words text-xs st-mute">{row.rationale}</p>
      {inputEntries.length > 0 ? (
        <div className="mt-1 flex flex-wrap gap-2 text-xs st-mute">
          {inputEntries.map(([k, v]) => <span key={k}>{k}={v}</span>)}
        </div>
      ) : null}
      {row.reviewNote ? <p className="mt-1 break-words text-xs st-faint">{t.capa_rk_note}: {row.reviewNote}</p> : null}
      {row.status === 'Draft' ? (
        <div className="mt-2 flex flex-wrap gap-2">
          <Button type="button" disabled={mutationBusy || mutation.busy} onClick={onSubmit}>{t.capa_rk_submit}</Button>
        </div>
      ) : null}
      {canReview && row.status === 'Submitted' ? (
        <div className="mt-2 flex flex-col gap-2 border-t border-[var(--border)] pt-2">
          <MutationStatus status={mutation.status} message={t.capa_saved} />
          {mutation.error ? <ErrorBox error={mutation.error} /> : null}
          <Field label={t.capa_rk_note}><TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} /></Field>
          <div className="flex flex-wrap gap-2">
            <Button type="button" disabled={mutation.busy} onClick={() => void decide('Approve')}>{t.capa_rk_approve}</Button>
            <Button type="button" disabled={mutation.busy || note.trim().length < 3} onClick={() => void decide('Reject')}>{t.capa_rk_reject}</Button>
          </div>
        </div>
      ) : null}
    </li>
  );
}

export function CapaContainmentSection({
  orgId, capaId, can, open, members, onChanged,
}: {
  orgId: string; capaId: string; can: (p: string) => boolean; open: boolean;
  members: MemberOption[]; onChanged: () => void;
}) {
  const { t } = useLang();
  const rows = useApi<CapaContainmentView[]>(`/orgs/${orgId}/capa/${capaId}/containment-actions`);
  const mutation = useMutation();
  const [description, setDescription] = useState('');
  const [targetScope, setTargetScope] = useState('');
  const [affected, setAffected] = useState('');
  const [owner, setOwner] = useState('');
  const [priority, setPriority] = useState('High');
  const [integration, setIntegration] = useState('QualityHold');
  const [caseId, setCaseId] = useState('');
  const [targetDate, setTargetDate] = useState(todayDate(2));
  const [reviewDate, setReviewDate] = useState(todayDate(7));
  const [requiredApproval, setRequiredApproval] = useState(true);

  async function create() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capaId}/containment-actions`, {
      method: 'POST',
      body: JSON.stringify({
        description: description.trim(), targetScope: targetScope.trim(),
        affectedRecordIds: splitLines(affected), ownerMembershipId: owner, priority,
        requiredApproval, integrationType: integration,
        caseId: caseId.trim() || null, integrationTargetId: null,
        evidenceIds: [], targetCompletionDate: targetDate || null,
        reviewDate: reviewDate || null, expectedRowVersion: null,
      }),
    }), () => {
      rows.refresh(); onChanged();
      setDescription(''); setTargetScope(''); setAffected('');
    });
  }

  return (
    <Section title={t.capa_ws_containment} hint={t.capa_ct_quality_inspect_hint}>
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {rows.error && !rows.data ? <ErrorBox error={rows.error} onRetry={rows.refresh} /> : null}
      {rows.loading && !rows.data ? <Skeleton lines={3} /> : null}
      {rows.data && rows.data.length === 0 ? <p className="text-sm st-mute">{t.capa_ct_none}</p> : null}
      <ul className="flex flex-col gap-2">
        {(rows.data ?? []).map((c) => (
          <ContainmentRow key={c.containmentId} orgId={orgId} row={c} can={can} open={open}
            onChanged={() => { rows.refresh(); onChanged(); }} />
        ))}
      </ul>
      {can('capa.manage') && open ? (
        <div className="mt-4 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
          <h3 className="text-sm font-semibold">{t.capa_ct_add}</h3>
          <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
            <Field label={t.capa_ct_desc}><TextArea value={description} onChange={(e) => setDescription(e.target.value)} rows={2} maxLength={2000} /></Field>
            <Field label={t.capa_ct_scope}><TextInput value={targetScope} onChange={(e) => setTargetScope(e.target.value)} maxLength={500} /></Field>
            <Field label={t.capa_ct_affected}><TextArea value={affected} onChange={(e) => setAffected(e.target.value)} rows={2} /></Field>
            <Field label={t.capa_ct_owner}>
              <Select value={owner} onChange={(e) => setOwner(e.target.value)}>
                <option value="">—</option>
                {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
              </Select>
            </Field>
            <Field label={t.capa_ct_priority}>
              <Select value={priority} onChange={(e) => setPriority(e.target.value)}>
                {PRIORITIES.map((p) => <option key={p} value={p}>{p}</option>)}
              </Select>
            </Field>
            <Field label={t.capa_ct_integration}>
              <Select value={integration} onChange={(e) => setIntegration(e.target.value)}>
                {CONTAINMENT_INTEGRATIONS.map((i) => <option key={i} value={i}>{humanize(i)}</option>)}
              </Select>
            </Field>
            <Field label={t.capa_ct_case}><TextInput value={caseId} onChange={(e) => setCaseId(e.target.value)} placeholder="GUID" /></Field>
            <Field label={t.capa_ct_target_date}><TextInput type="date" value={targetDate} onChange={(e) => setTargetDate(e.target.value)} /></Field>
            <Field label={t.capa_ct_review_date}><TextInput type="date" value={reviewDate} onChange={(e) => setReviewDate(e.target.value)} /></Field>
            <label className="flex min-h-[44px] items-center gap-2 text-sm font-semibold">
              <input type="checkbox" className="h-5 w-5" checked={requiredApproval}
                onChange={(e) => setRequiredApproval(e.target.checked)} />
              {t.capa_ct_required_approval}
            </label>
          </div>
          <div><Button type="button" disabled={mutation.busy || !owner || description.trim().length < 5 || targetScope.trim().length < 3} onClick={() => void create()}>{t.capa_ct_add}</Button></div>
          <p className="text-xs st-mute">{t.capa_ct_quality_inspect_hint}</p>
        </div>
      ) : null}
    </Section>
  );
}

function ContainmentRow({
  orgId, row, can, open, onChanged,
}: {
  orgId: string; row: CapaContainmentView; can: (p: string) => boolean;
  open: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [note, setNote] = useState('');
  const [releaseReason, setReleaseReason] = useState('');
  const [nextReview, setNextReview] = useState(todayDate(14));
  async function act(action: string, body: unknown) {
    await mutation.run(() => api(`/orgs/${orgId}/capa/containment-actions/${row.containmentId}/${action}`, {
      method: 'POST', body: JSON.stringify(body),
    }), () => { onChanged(); setNote(''); setReleaseReason(''); });
  }
  const canApprove = can('capa.containment.approve') || (!row.requiredApproval && can('capa.manage'));
  const canManage = can('capa.manage') && open;
  const isOpenRow = !['Completed', 'Released', 'Rejected', 'Superseded'].includes(row.status);
  return (
    <li className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0">
          <div className="break-words text-sm font-semibold">{row.reference} · {humanize(row.integrationType)}</div>
          <div className="text-xs st-mute">{row.ownerName ?? row.ownerMembershipId.slice(0, 8)} · {t.capa_ct_target_date}: {row.targetCompletionDate ? formatDateOnly(row.targetCompletionDate, lang) : '—'} · {t.capa_ct_review_date}: {row.reviewDate ? formatDateOnly(row.reviewDate, lang) : '—'}</div>
        </div>
        <span className={`text-xs font-semibold tone-${toneFor(row.status)}`}>{humanize(row.status)}</span>
      </div>
      <p className="mt-1 break-words text-sm">{row.description}</p>
      <p className="mt-1 break-words text-xs st-mute">{t.capa_ct_scope}: {row.targetScope} · {row.affectedRecordIds.join(', ') || '—'}</p>
      {row.linkedQualityHoldId ? (
        <p className="mt-1 break-words text-xs st-mute">{t.capa_ct_hold}: {row.linkedQualityHoldId} · {t.capa_ct_hold_status}: {row.linkedQualityHoldStatus ?? '—'}</p>
      ) : null}
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mt-1"><ErrorBox error={mutation.error} /></div> : null}
      {isOpenRow && canManage ? (
        <div className="mt-2 flex flex-col gap-2 border-t border-[var(--border)] pt-2">
          <Field label={t.capa_ct_note}><TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} /></Field>
          <div className="flex flex-wrap gap-2">
            {row.status === 'Proposed' && canApprove ? (
              <>
                <Button type="button" disabled={mutation.busy} onClick={() => void act('approve', { note: note.trim() || null, expectedRowVersion: row.rowVersion })}>{t.capa_ct_approve}</Button>
                <Button type="button" disabled={mutation.busy || note.trim().length < 3} onClick={() => void act('reject', { note: note.trim() || null, expectedRowVersion: row.rowVersion })}>{t.capa_ct_reject}</Button>
              </>
            ) : null}
            {row.status === 'Approved' ? (
              <Button type="button" disabled={mutation.busy} onClick={() => void act('start', { note: note.trim() || null, expectedRowVersion: row.rowVersion })}>{t.capa_ct_start}</Button>
            ) : null}
            {['Approved', 'InProgress'].includes(row.status) ? (
              <Button type="button" disabled={mutation.busy || note.trim().length < 3} onClick={() => void act('complete', { note: note.trim(), expectedRowVersion: row.rowVersion })}>{t.capa_ct_complete}</Button>
            ) : null}
            {['Approved', 'InProgress', 'Completed'].includes(row.status) && can('capa.containment.approve') ? (
              <>
                <Field label={t.capa_ct_next_review}><TextInput type="date" value={nextReview} onChange={(e) => setNextReview(e.target.value)} /></Field>
                <Button type="button" disabled={mutation.busy} onClick={() => void act('review', { note: note.trim() || null, continue: true, nextReviewDate: nextReview || null, expectedRowVersion: row.rowVersion })}>{t.capa_ct_review}</Button>
              </>
            ) : null}
          </div>
        </div>
      ) : null}
      {isOpenRow && row.status === 'Completed' && can('capa.containment.approve') ? (
        <div className="mt-2 flex flex-col gap-2 border-t border-[var(--border)] pt-2">
          <Field label={t.capa_ct_release_reason}><TextInput value={releaseReason} onChange={(e) => setReleaseReason(e.target.value)} maxLength={1000} /></Field>
          <div><Button type="button" disabled={mutation.busy || releaseReason.trim().length < 3} onClick={() => void act('release', { reason: releaseReason.trim(), expectedRowVersion: row.rowVersion })}>{t.capa_ct_release}</Button></div>
        </div>
      ) : null}
    </li>
  );
}

export const riskCategoryOptions = RISK_CATEGORIES;
export const dateOnly = formatDateOnly;
