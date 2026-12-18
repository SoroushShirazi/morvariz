// Module 08: measurable effectiveness verification and controlled closure,
// reopening and post-closure recurrence monitoring.
import { useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { formatDateOnly, formatDateTime } from '../../i18n/format';
import {
  Button, ErrorBox, Field, MutationStatus, Section, Select, Skeleton,
  TextArea, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import type {
  CapaClosureDecisionView, CapaClosureReadinessView, CapaEffectivenessCheckView,
  CapaEffectivenessPlanView, CapaRecurrenceMonitorView, CapaReopeningRecordView, MemberOption,
} from './types';
import {
  CheckField, EFFECTIVENESS_COMPARISONS, EFFECTIVENESS_RESULTS, REVIEW_FREQUENCIES,
  humanize, splitIds, splitLines, toneFor, todayDate,
} from './shared';

type CriterionDraft = {
  code: string; metric: string; baselineValue: string; targetValue: string;
  comparison: string; unit: string; dataSource: string; minimumSampleSize: string;
};

function newCriterion(index: number): CriterionDraft {
  return {
    code: `criterion-${index}`, metric: '', baselineValue: '', targetValue: '',
    comparison: 'GreaterThanOrEqual', unit: '', dataSource: '', minimumSampleSize: '',
  };
}

export function CapaEffectivenessPanel({
  orgId, capaId, can, open, members, onChanged,
}: {
  orgId: string; capaId: string; can: (p: string) => boolean; open: boolean;
  members: MemberOption[]; onChanged: () => void;
}) {
  const { t } = useLang();
  const workspace = useApi<{ plans: CapaEffectivenessPlanView[]; checks: CapaEffectivenessCheckView[] }>(
    `/orgs/${orgId}/capa/${capaId}/effectiveness`);
  const mutation = useMutation();
  const [expectedOutcome, setExpectedOutcome] = useState('');
  const [criteria, setCriteria] = useState<CriterionDraft[]>([newCriterion(1)]);
  const [baselineNotes, setBaselineNotes] = useState('');
  const [obsStart, setObsStart] = useState(todayDate());
  const [obsEnd, setObsEnd] = useState(todayDate(30));
  const [frequency, setFrequency] = useState('Monthly');
  const [requiredEvidence, setRequiredEvidence] = useState(true);
  const [verifier, setVerifier] = useState('');
  const [checkingPlanId, setCheckingPlanId] = useState<string | null>(null);

  const plans = workspace.data?.plans ?? [];
  const checks = workspace.data?.checks ?? [];
  const approvedPlan = plans.find((p) => p.status === 'Approved' || p.status === 'Active') ?? null;
  const canManage = can('capa.manage') && open;
  const canVerify = can('capa.effectiveness.verify');

  function patchCriterion(index: number, patch: Partial<CriterionDraft>) {
    setCriteria((prev) => prev.map((c, i) => i === index ? { ...c, ...patch } : c));
  }
  async function createPlan() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capaId}/effectiveness-plans`, {
      method: 'POST',
      body: JSON.stringify({
        expectedOutcome: expectedOutcome.trim(),
        criteria: criteria.map((c) => ({
          code: c.code.trim(), metric: c.metric.trim(),
          baselineValue: c.baselineValue.trim() ? Number(c.baselineValue) : null,
          targetValue: Number(c.targetValue),
          comparison: c.comparison, unit: c.unit.trim() || null,
          dataSource: c.dataSource.trim(),
          minimumSampleSize: c.minimumSampleSize.trim() ? Number(c.minimumSampleSize) : null,
        })),
        baselineNotes: baselineNotes.trim() || null,
        observationStartDate: obsStart, observationEndDate: obsEnd,
        reviewFrequency: frequency, requiredEvidence,
        verifierMembershipId: verifier || null,
      }),
    }), () => { workspace.refresh(); onChanged(); setExpectedOutcome(''); setCriteria([newCriterion(1)]); setBaselineNotes(''); });
  }
  async function planAction(plan: CapaEffectivenessPlanView, action: 'submit' | 'approve' | 'reject', note?: string) {
    const path = action === 'submit'
      ? `/capa/effectiveness-plans/${plan.planId}/submit?expectedRowVersion=${encodeURIComponent(plan.rowVersion)}`
      : `/capa/effectiveness-plans/${plan.planId}/${action}`;
    const body = action === 'submit' ? {} : {
      decision: action === 'approve' ? 'Approve' : 'Reject',
      note: note?.trim() || null, expectedRowVersion: plan.rowVersion,
    };
    await mutation.run(() => api(`/orgs/${orgId}${path}`, { method: 'POST', body: JSON.stringify(body) }),
      () => { workspace.refresh(); onChanged(); });
  }
  async function checkAction(check: CapaEffectivenessCheckView) {
    await mutation.run(() => api(`/orgs/${orgId}/capa/effectiveness-checks/${check.checkId}/submit?expectedRowVersion=${encodeURIComponent(check.rowVersion)}`, {
      method: 'POST', body: '{}',
    }), () => { workspace.refresh(); onChanged(); });
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {workspace.error && !workspace.data ? <ErrorBox error={workspace.error} onRetry={workspace.refresh} /> : null}
      {workspace.loading && !workspace.data ? <Skeleton lines={4} /> : null}

      <Section title={t.capa_ws_effectiveness}>
        {plans.length === 0 ? <p className="text-sm st-mute">{t.capa_ef_none_plan}</p> : null}
        <ul className="flex flex-col gap-2">
          {plans.map((plan) => (
            <PlanRow key={`${plan.planId}:${plan.rowVersion}`} orgId={orgId} plan={plan} checks={checks}
              canVerify={canVerify} canManage={canManage} mutationBusy={mutation.busy}
              onPlanAction={(action, note) => void planAction(plan, action, note)}
              onStartCheck={() => setCheckingPlanId(plan.planId)}
              onCheckAction={(check) => void checkAction(check)}
              onChanged={() => { workspace.refresh(); onChanged(); }} />
          ))}
        </ul>
        {canManage && plans.length === 0 ? (
          <div className="mt-3 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
            <h3 className="text-sm font-semibold">{t.capa_ef_plan_add}</h3>
            <Field label={t.capa_ef_expected}><TextArea value={expectedOutcome} onChange={(e) => setExpectedOutcome(e.target.value)} rows={2} maxLength={2000} /></Field>
            <div className="flex flex-col gap-2">
              {criteria.map((c, i) => (
                <div key={i} className="grid min-w-0 grid-cols-1 gap-2 rounded-[var(--r-sm)] border border-[var(--border)] p-2 sm:grid-cols-2 lg:grid-cols-4">
                  <Field label={t.capa_ef_code}><TextInput value={c.code} onChange={(e) => patchCriterion(i, { code: e.target.value })} maxLength={60} /></Field>
                  <Field label={t.capa_ef_metric}><TextInput value={c.metric} onChange={(e) => patchCriterion(i, { metric: e.target.value })} maxLength={120} /></Field>
                  <Field label={t.capa_ef_baseline}><TextInput inputMode="decimal" value={c.baselineValue} onChange={(e) => patchCriterion(i, { baselineValue: e.target.value })} /></Field>
                  <Field label={t.capa_ef_target}><TextInput inputMode="decimal" value={c.targetValue} onChange={(e) => patchCriterion(i, { targetValue: e.target.value })} /></Field>
                  <Field label={t.capa_ef_comparison}>
                    <Select value={c.comparison} onChange={(e) => patchCriterion(i, { comparison: e.target.value })}>
                      {EFFECTIVENESS_COMPARISONS.map((x) => <option key={x} value={x}>{humanize(x)}</option>)}
                    </Select>
                  </Field>
                  <Field label={t.capa_ef_unit}><TextInput value={c.unit} onChange={(e) => patchCriterion(i, { unit: e.target.value })} maxLength={40} /></Field>
                  <Field label={t.capa_ef_datasource}><TextInput value={c.dataSource} onChange={(e) => patchCriterion(i, { dataSource: e.target.value })} maxLength={200} /></Field>
                  <Field label={t.capa_ef_minsample}><TextInput inputMode="numeric" value={c.minimumSampleSize} onChange={(e) => patchCriterion(i, { minimumSampleSize: e.target.value })} /></Field>
                  {criteria.length > 1 ? <div className="sm:col-span-2 lg:col-span-4"><Button type="button" onClick={() => setCriteria((prev) => prev.filter((_, j) => j !== i))}>{t.capa_src_remove}</Button></div> : null}
                </div>
              ))}
              <div><Button type="button" onClick={() => setCriteria((prev) => [...prev, newCriterion(prev.length + 1)])}>{t.capa_ef_add_criterion}</Button></div>
            </div>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.capa_ef_observe_start}><TextInput type="date" value={obsStart} onChange={(e) => setObsStart(e.target.value)} /></Field>
              <Field label={t.capa_ef_observe_end}><TextInput type="date" value={obsEnd} onChange={(e) => setObsEnd(e.target.value)} /></Field>
              <Field label={t.capa_ef_frequency}>
                <Select value={frequency} onChange={(e) => setFrequency(e.target.value)}>
                  {REVIEW_FREQUENCIES.map((f) => <option key={f} value={f}>{humanize(f)}</option>)}
                </Select>
              </Field>
              <Field label={t.capa_ef_verifier}>
                <Select value={verifier} onChange={(e) => setVerifier(e.target.value)}>
                  <option value="">{t.capa_optional}</option>
                  {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                </Select>
              </Field>
            </div>
            <Field label={t.capa_ef_baseline_notes}><TextArea value={baselineNotes} onChange={(e) => setBaselineNotes(e.target.value)} rows={2} maxLength={2000} /></Field>
            <CheckField label={t.capa_ef_required_evidence} checked={requiredEvidence} onChange={setRequiredEvidence} />
            <div><Button type="button" disabled={mutation.busy || expectedOutcome.trim().length < 5 || criteria.some((c) => !c.code.trim() || !c.metric.trim() || !c.targetValue.trim() || !c.dataSource.trim())} onClick={() => void createPlan()}>{t.capa_ef_save}</Button></div>
          </div>
        ) : null}
      </Section>

      {checkingPlanId && approvedPlan ? (
        <CreateCheckForm key={`${checkingPlanId}:${approvedPlan.rowVersion}`} orgId={orgId} planId={checkingPlanId}
          plan={approvedPlan} onCancel={() => setCheckingPlanId(null)}
          onCreated={() => { setCheckingPlanId(null); workspace.refresh(); onChanged(); }} />
      ) : null}
    </div>
  );
}

function PlanRow({
  orgId, plan, checks, canVerify, canManage, mutationBusy, onPlanAction, onStartCheck, onCheckAction, onChanged,
}: {
  orgId: string; plan: CapaEffectivenessPlanView; checks: CapaEffectivenessCheckView[];
  canVerify: boolean; canManage: boolean; mutationBusy: boolean;
  onPlanAction: (action: 'submit' | 'approve' | 'reject', note?: string) => void;
  onStartCheck: () => void; onCheckAction: (check: CapaEffectivenessCheckView) => void;
  onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const [note, setNote] = useState('');
  const planChecks = checks.filter((c) => c.planId === plan.planId);
  return (
    <li className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0">
          <div className="break-words text-sm font-semibold">{plan.expectedOutcome}</div>
          <div className="text-xs st-mute">{t.capa_ef_observe_start}: {formatDateOnly(plan.observationStartDate, lang)} · {t.capa_ef_observe_end}: {formatDateOnly(plan.observationEndDate, lang)} · {humanize(plan.reviewFrequency)}</div>
          <div className="text-xs st-mute">{t.capa_ef_verifier}: {plan.verifierName ?? '—'} · {t.capa_ef_required_evidence}: {plan.requiredEvidence ? t.capa_yes : t.capa_no}</div>
        </div>
        <span className={`text-xs font-semibold tone-${toneFor(plan.status)}`}>{humanize(plan.status)}</span>
      </div>
      <ul className="mt-2 flex flex-col gap-1 text-xs">
        {plan.criteria.map((c) => (
          <li key={c.code} className="break-words rounded border border-[var(--border)] p-1.5">
            <span className="font-semibold">{c.code}</span> · {c.metric}: {c.comparison} {c.targetValue}{c.unit ? ` ${c.unit}` : ''}
            {c.baselineValue !== null && c.baselineValue !== undefined ? ` (${t.capa_ef_baseline}: ${c.baselineValue})` : ''}
            {` · ${t.capa_ef_datasource}: ${c.dataSource}`}
            {c.minimumSampleSize ? ` · min n=${c.minimumSampleSize}` : ''}
          </li>
        ))}
      </ul>
      {plan.approvalNote ? <p className="mt-1 break-words text-xs st-faint">{plan.approvalNote}</p> : null}
      {plan.status === 'Draft' && canManage ? (
        <div className="mt-2"><Button type="button" disabled={mutationBusy} onClick={() => onPlanAction('submit')}>{t.capa_ef_submit}</Button></div>
      ) : null}
      {plan.status === 'Submitted' && canVerify ? (
        <div className="mt-2 flex flex-col gap-2 border-t border-[var(--border)] pt-2">
          <Field label={t.capa_ef_review_note}><TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} /></Field>
          <div className="flex flex-wrap gap-2">
            <Button type="button" disabled={mutationBusy} onClick={() => onPlanAction('approve', note)}>{t.capa_ef_approve}</Button>
            <Button type="button" disabled={mutationBusy || note.trim().length < 3} onClick={() => onPlanAction('reject', note)}>{t.capa_ef_reject}</Button>
          </div>
        </div>
      ) : null}
      {(plan.status === 'Approved' || plan.status === 'Active') && canVerify ? (
        <div className="mt-2"><Button type="button" onClick={onStartCheck}>{t.capa_ef_check_add}</Button></div>
      ) : null}
      {planChecks.length > 0 ? (
        <div className="mt-3 border-t border-[var(--border)] pt-2">
          <h4 className="text-xs font-semibold st-mute">{t.capa_ef_rows}</h4>
          <ul className="mt-1 flex flex-col gap-2">
            {planChecks.map((chk) => (
              <CheckRow key={`${chk.checkId}:${chk.rowVersion}`} orgId={orgId} check={chk} canVerify={canVerify}
                mutationBusy={mutationBusy} onSubmit={() => onCheckAction(chk)} onChanged={onChanged} />
            ))}
          </ul>
        </div>
      ) : null}
    </li>
  );
}

function CheckRow({
  orgId, check, canVerify, mutationBusy, onSubmit, onChanged,
}: {
  orgId: string; check: CapaEffectivenessCheckView; canVerify: boolean; mutationBusy: boolean;
  onSubmit: () => void; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [decision, setDecision] = useState('Confirm');
  const [overrideResult, setOverrideResult] = useState('RequiresAdditionalReview');
  const [note, setNote] = useState('');
  async function review() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/effectiveness-checks/${check.checkId}/review`, {
      method: 'POST',
      body: JSON.stringify({
        decision, overrideResult: decision === 'Override' ? overrideResult : null,
        note: note.trim() || null, expectedRowVersion: check.rowVersion,
      }),
    }), () => { onChanged(); setNote(''); });
  }
  const evaluation = parseEvaluation(check.evaluationJson);
  return (
    <li className="min-w-0 rounded border border-[var(--border)] bg-[var(--surface)] p-2 text-xs">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0">
          <div className="font-semibold">{t.capa_ef_period_start}: {formatDateOnly(check.periodStart, lang)} → {formatDateOnly(check.periodEnd, lang)}</div>
          <div className="st-mute">{t.capa_ef_computed}: {humanize(check.computedResult)} · {t.capa_ef_result}: {humanize(check.result)} · {t.capa_ef_sample}: {check.sampleSize ?? '—'}</div>
          <div className="break-words st-mute">{t.capa_ef_datasources}: {check.dataSources}</div>
        </div>
        <span className={`font-semibold tone-${toneFor(check.status)}`}>{humanize(check.status)}</span>
      </div>
      {evaluation.explanation ? <p className="mt-1 break-words st-mute">{evaluation.explanation}</p> : null}
      {evaluation.rows.length > 0 ? (
        <ul className="mt-1 flex flex-col gap-1">
          {evaluation.rows.map((r, i) => (
            <li key={i} className="break-words">
              <span className="font-semibold">{r.criterionCode}</span>: {r.met === true ? t.capa_ef_met : r.met === false ? t.capa_ef_not_met : t.capa_ef_missing}
              {r.actualValue !== null && r.actualValue !== undefined ? ` · ${t.capa_ef_actual}: ${r.actualValue}` : ''} · {r.explanation}
            </li>
          ))}
        </ul>
      ) : null}
      {check.reviewNote ? <p className="mt-1 break-words st-faint">{t.capa_ef_review_note}: {check.reviewNote}</p> : null}
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mt-1"><ErrorBox error={mutation.error} /></div> : null}
      {check.status === 'Draft' && canVerify ? (
        <div className="mt-2"><Button type="button" disabled={mutationBusy || mutation.busy} onClick={onSubmit}>{t.capa_ef_submit_check}</Button></div>
      ) : null}
      {check.status === 'Submitted' && canVerify ? (
        <div className="mt-2 flex flex-col gap-2 border-t border-[var(--border)] pt-2">
          <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2">
            <Field label={t.capa_ef_result}>
              <Select value={decision} onChange={(e) => setDecision(e.target.value)}>
                <option value="Confirm">{t.capa_ef_review_confirm}</option>
                <option value="Override">{t.capa_ef_review_override}</option>
              </Select>
            </Field>
            {decision === 'Override' ? (
              <Field label={t.capa_ef_override_result}>
                <Select value={overrideResult} onChange={(e) => setOverrideResult(e.target.value)}>
                  {EFFECTIVENESS_RESULTS.filter((r) => r !== 'Effective').map((r) => <option key={r} value={r}>{humanize(r)}</option>)}
                </Select>
              </Field>
            ) : null}
          </div>
          <Field label={t.capa_ef_review_note}><TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={2000} /></Field>
          <div><Button type="button" disabled={mutation.busy || (decision === 'Override' && note.trim().length < 3)} onClick={() => void review()}>{decision === 'Confirm' ? t.capa_ef_review_confirm : t.capa_ef_review_override}</Button></div>
        </div>
      ) : null}
    </li>
  );
}

function parseEvaluation(json: string): { explanation: string; rows: { criterionCode: string; explanation: string; met?: boolean | null; actualValue?: number | null }[] } {
  try {
    const obj = JSON.parse(json) as { explanation?: string; rows?: { criterionCode?: string; explanation?: string; met?: boolean | null; actualValue?: number | null }[] };
    return {
      explanation: obj.explanation ?? '',
      rows: (obj.rows ?? []).map((r) => ({
        criterionCode: r.criterionCode ?? '', explanation: r.explanation ?? '',
        met: r.met ?? null, actualValue: r.actualValue ?? null,
      })),
    };
  } catch { return { explanation: '', rows: [] }; }
}

function CreateCheckForm({
  orgId, planId, plan, onCancel, onCreated,
}: {
  orgId: string; planId: string; plan: CapaEffectivenessPlanView;
  onCancel: () => void; onCreated: () => void;
}) {
  const { t } = useLang();
  const mutation = useMutation();
  const [periodStart, setPeriodStart] = useState(plan.observationStartDate);
  const [periodEnd, setPeriodEnd] = useState(todayDate());
  const [dataSources, setDataSources] = useState(plan.criteria[0]?.dataSource ?? '');
  const [sampleSize, setSampleSize] = useState('');
  const [evidenceIds, setEvidenceIds] = useState('');
  const [measures, setMeasures] = useState<Record<string, { actual: string; sample: string; dataSource: string; note: string }>>(() => {
    const out: Record<string, { actual: string; sample: string; dataSource: string; note: string }> = {};
    for (const c of plan.criteria) out[c.code] = { actual: '', sample: '', dataSource: c.dataSource, note: '' };
    return out;
  });
  async function create() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/effectiveness-plans/${planId}/checks`, {
      method: 'POST',
      body: JSON.stringify({
        periodStart, periodEnd,
        measurements: plan.criteria.map((c) => ({
          criterionCode: c.code,
          actualValue: measures[c.code]?.actual.trim() ? Number(measures[c.code].actual) : null,
          sampleSize: measures[c.code]?.sample.trim() ? Number(measures[c.code].sample) : null,
          dataSource: measures[c.code]?.dataSource.trim() || null,
          note: measures[c.code]?.note.trim() || null,
        })),
        dataSources: dataSources.trim(), sampleSize: sampleSize.trim() ? Number(sampleSize) : null,
        evidenceIds: splitIds(evidenceIds), expectedRowVersion: null,
      }),
    }), onCreated);
  }
  return (
    <Section title={t.capa_ef_check_add}>
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <div className="flex flex-col gap-3">
        <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
          <Field label={t.capa_ef_period_start}><TextInput type="date" value={periodStart} onChange={(e) => setPeriodStart(e.target.value)} /></Field>
          <Field label={t.capa_ef_period_end}><TextInput type="date" value={periodEnd} onChange={(e) => setPeriodEnd(e.target.value)} /></Field>
          <Field label={t.capa_ef_datasources}><TextInput value={dataSources} onChange={(e) => setDataSources(e.target.value)} maxLength={1000} /></Field>
          <Field label={t.capa_ef_sample}><TextInput inputMode="numeric" value={sampleSize} onChange={(e) => setSampleSize(e.target.value)} /></Field>
        </div>
        {plan.criteria.map((c) => (
          <div key={c.code} className="grid min-w-0 grid-cols-1 gap-2 rounded border border-[var(--border)] p-2 sm:grid-cols-2 lg:grid-cols-4">
            <div className="text-xs sm:col-span-2 lg:col-span-4"><span className="font-semibold">{c.code}</span> · {c.metric} · target {c.comparison} {c.targetValue} {c.unit ?? ''}</div>
            <Field label={t.capa_ef_actual}><TextInput inputMode="decimal" value={measures[c.code]?.actual ?? ''} onChange={(e) => setMeasures((p) => ({ ...p, [c.code]: { ...p[c.code], actual: e.target.value } }))} /></Field>
            <Field label={t.capa_ef_measure_sample}><TextInput inputMode="numeric" value={measures[c.code]?.sample ?? ''} onChange={(e) => setMeasures((p) => ({ ...p, [c.code]: { ...p[c.code], sample: e.target.value } }))} /></Field>
            <Field label={t.capa_ef_datasource}><TextInput value={measures[c.code]?.dataSource ?? ''} onChange={(e) => setMeasures((p) => ({ ...p, [c.code]: { ...p[c.code], dataSource: e.target.value } }))} /></Field>
            <Field label={t.capa_rca_notes}><TextInput value={measures[c.code]?.note ?? ''} onChange={(e) => setMeasures((p) => ({ ...p, [c.code]: { ...p[c.code], note: e.target.value } }))} /></Field>
          </div>
        ))}
        <Field label={t.capa_ef_evidence}><TextInput value={evidenceIds} onChange={(e) => setEvidenceIds(e.target.value)} /></Field>
        <div className="flex flex-wrap justify-end gap-2">
          <Button type="button" onClick={onCancel}>{t.capa_cancel}</Button>
          <Button type="button" disabled={mutation.busy || !dataSources.trim()} onClick={() => void create()}>{t.capa_ef_save_check}</Button>
        </div>
      </div>
    </Section>
  );
}

export function CapaClosurePanel({
  orgId, capaId, capaStatus, can, open, members, onChanged,
}: {
  orgId: string; capaId: string; capaStatus: string; can: (p: string) => boolean;
  open: boolean; members: MemberOption[]; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const readiness = useApi<CapaClosureReadinessView>(`/orgs/${orgId}/capa/${capaId}/closure-readiness`);
  const decisions = useApi<CapaClosureDecisionView[]>(`/orgs/${orgId}/capa/${capaId}/closure-decisions`);
  const reopenings = useApi<CapaReopeningRecordView[]>(`/orgs/${orgId}/capa/${capaId}/reopenings`);
  const monitors = useApi<CapaRecurrenceMonitorView[]>(`/orgs/${orgId}/capa/${capaId}/recurrence-monitors`);
  const mutation = useMutation();
  const [summary, setSummary] = useState('');
  const [effSummary, setEffSummary] = useState('');
  const [limitations, setLimitations] = useState('');
  const [postMonitoring, setPostMonitoring] = useState('');
  const [reviewNote, setReviewNote] = useState('');
  const [reopenReason, setReopenReason] = useState('');
  const [newScope, setNewScope] = useState('');
  const [updatedActions, setUpdatedActions] = useState('');
  const [monitorScope, setMonitorScope] = useState('');
  const [indicators, setIndicators] = useState('');
  const [periodDays, setPeriodDays] = useState('30');
  const [monStart, setMonStart] = useState(todayDate());
  const [monEnd, setMonEnd] = useState(todayDate(30));
  const [monOwner, setMonOwner] = useState('');

  const pending = (decisions.data ?? []).find((d) => d.decision === 'Requested') ?? null;
  const canRequest = can('capa.manage') && open && readiness.data?.eligible;
  const canApprove = can('capa.close') && pending;
  const canReopen = can('capa.reopen') && ['Closed', 'Rejected', 'Cancelled'].includes(capaStatus);

  async function requestClosure() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capaId}/request-closure`, {
      method: 'POST',
      body: JSON.stringify({
        summary: summary.trim(), finalRiskAssessmentId: null,
        effectivenessSummary: effSummary.trim(),
        unresolvedLimitations: limitations.trim() || null,
        postClosureMonitoring: postMonitoring.trim() || null,
      }),
    }), () => { readiness.refresh(); decisions.refresh(); onChanged(); setSummary(''); setEffSummary(''); });
  }
  async function decideClosure(approve: boolean) {
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capaId}/${approve ? 'approve-closure' : 'reject-closure'}`, {
      method: 'POST',
      body: JSON.stringify({ decision: approve ? 'Approve' : 'Reject', note: reviewNote.trim() || null, expectedRowVersion: pending?.rowVersion }),
    }), () => { readiness.refresh(); decisions.refresh(); onChanged(); setReviewNote(''); });
  }
  async function reopen() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capaId}/reopen`, {
      method: 'POST',
      body: JSON.stringify({ reason: reopenReason.trim(), newScope: newScope.trim() || null, updatedActionRequirements: updatedActions.trim() || null }),
    }), () => { reopenings.refresh(); onChanged(); setReopenReason(''); setNewScope(''); setUpdatedActions(''); });
  }
  async function createMonitor() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capaId}/recurrence-monitors`, {
      method: 'POST',
      body: JSON.stringify({
        scope: monitorScope.trim(), indicators: splitLines(indicators),
        observationPeriodDays: Number(periodDays), startDate: monStart, endDate: monEnd,
        ownerMembershipId: monOwner,
      }),
    }), () => { monitors.refresh(); onChanged(); setMonitorScope(''); setIndicators(''); });
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <Section title={t.capa_ws_closure} hint={readiness.data?.summary}>
        {readiness.error && !readiness.data ? <ErrorBox error={readiness.error} onRetry={readiness.refresh} /> : null}
        {readiness.data ? (
          <>
            <div className={`rounded-[var(--r-sm)] border p-2 text-sm font-semibold ${readiness.data.eligible ? 'tone-ok' : 'tone-warn'}`}>
              {readiness.data.eligible ? t.capa_cl_eligible : t.capa_cl_blocked}
            </div>
            <ul className="mt-2 flex flex-col gap-1">
              {readiness.data.requirements.map((r) => (
                <li key={r.code} className="rounded border border-[var(--border)] bg-[var(--bg)] p-2 text-xs">
                  <div className="flex flex-wrap justify-between gap-2">
                    <span className="break-words font-semibold">{humanize(r.code)}</span>
                    <span className={r.satisfied ? 'tone-ok' : 'tone-err'}>{r.satisfied ? t.capa_cl_req_ok : t.capa_cl_req_missing}</span>
                  </div>
                  <div className="mt-0.5 break-words st-mute">{r.summary}</div>
                </li>
              ))}
            </ul>
          </>
        ) : null}
        {canRequest ? (
          <div className="mt-3 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
            <h3 className="text-sm font-semibold">{t.capa_cl_request}</h3>
            <Field label={t.capa_cl_summary}><TextArea value={summary} onChange={(e) => setSummary(e.target.value)} rows={2} maxLength={2000} /></Field>
            <Field label={t.capa_cl_eff_summary}><TextArea value={effSummary} onChange={(e) => setEffSummary(e.target.value)} rows={2} maxLength={2000} /></Field>
            <Field label={t.capa_cl_limitations}><TextArea value={limitations} onChange={(e) => setLimitations(e.target.value)} rows={2} maxLength={2000} /></Field>
            <Field label={t.capa_cl_monitoring}><TextArea value={postMonitoring} onChange={(e) => setPostMonitoring(e.target.value)} rows={2} maxLength={2000} /></Field>
            <div><Button type="button" disabled={mutation.busy || summary.trim().length < 5 || effSummary.trim().length < 5} onClick={() => void requestClosure()}>{t.capa_cl_request}</Button></div>
          </div>
        ) : null}
        {pending && canApprove ? (
          <div className="mt-3 flex flex-col gap-2 border-t border-[var(--border)] pt-3">
            <h3 className="text-sm font-semibold">{t.capa_cl_approve}</h3>
            <p className="break-words text-xs st-mute">{t.capa_cl_requested_by}: {pending.requestedByName ?? '—'} · {formatDateTime(pending.requestedAtUtc, lang)}</p>
            <Field label={t.capa_cl_note}><TextArea value={reviewNote} onChange={(e) => setReviewNote(e.target.value)} rows={2} maxLength={2000} /></Field>
            <div className="flex flex-wrap gap-2">
              <Button type="button" disabled={mutation.busy} onClick={() => void decideClosure(true)}>{t.capa_cl_approve}</Button>
              <Button type="button" disabled={mutation.busy || reviewNote.trim().length < 3} onClick={() => void decideClosure(false)}>{t.capa_cl_reject}</Button>
            </div>
          </div>
        ) : null}
        {pending && !canApprove ? <p className="mt-2 text-xs st-mute">{t.capa_cl_pending}: {pending.requestedByName ?? '—'}</p> : null}
        {canReopen ? (
          <div className="mt-3 flex flex-col gap-2 border-t border-[var(--border)] pt-3">
            <h3 className="text-sm font-semibold">{t.capa_cl_reopen}</h3>
            <Field label={t.capa_cl_reopen_reason}><TextArea value={reopenReason} onChange={(e) => setReopenReason(e.target.value)} rows={2} maxLength={2000} /></Field>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.capa_cl_new_scope}><TextArea value={newScope} onChange={(e) => setNewScope(e.target.value)} rows={2} maxLength={2000} /></Field>
              <Field label={t.capa_cl_updated_actions}><TextArea value={updatedActions} onChange={(e) => setUpdatedActions(e.target.value)} rows={2} maxLength={2000} /></Field>
            </div>
            <div><Button type="button" disabled={mutation.busy || reopenReason.trim().length < 5} onClick={() => void reopen()}>{t.capa_cl_reopen}</Button></div>
          </div>
        ) : null}
      </Section>

      <Section title={t.capa_cl_decisions}>
        {decisions.data && decisions.data.length === 0 ? <p className="text-sm st-mute">{t.capa_cl_none}</p> : null}
        <ul className="flex flex-col gap-2">
          {(decisions.data ?? []).map((d) => (
            <li key={d.decisionId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5 text-sm">
              <div className="flex flex-wrap justify-between gap-2">
                <span className="font-semibold">{humanize(d.decision)} · {humanize(d.previousStatus)}</span>
                <span className={`text-xs font-semibold tone-${toneFor(d.decision === 'Approved' ? 'Approved' : d.decision === 'Rejected' ? 'Rejected' : 'Submitted')}`}>{humanize(d.decision)}</span>
              </div>
              <p className="mt-1 break-words text-xs st-mute">{d.requestSummary}</p>
              <p className="mt-1 break-words text-xs st-mute">{d.effectivenessSummary}</p>
              {d.unresolvedLimitations ? <p className="mt-1 break-words text-xs st-mute">{t.capa_cl_limitations}: {d.unresolvedLimitations}</p> : null}
              {d.postClosureMonitoring ? <p className="mt-1 break-words text-xs st-mute">{t.capa_cl_monitoring}: {d.postClosureMonitoring}</p> : null}
              {d.reviewNote ? <p className="mt-1 break-words text-xs st-faint">{t.capa_cl_note}: {d.reviewNote}</p> : null}
              <div className="mt-1 text-xs st-faint">{t.capa_cl_requested_by}: {d.requestedByName ?? '—'} · {formatDateTime(d.requestedAtUtc, lang)}{d.reviewedAtUtc ? ` · ${t.capa_cl_reviewed_by}: ${d.reviewerName ?? '—'} (${formatDateTime(d.reviewedAtUtc, lang)})` : ''}</div>
            </li>
          ))}
        </ul>
      </Section>

      <Section title={t.capa_cl_monitors}>
        {monitors.data && monitors.data.length === 0 ? <p className="text-sm st-mute">{t.capa_cl_monitor_none}</p> : null}
        <ul className="flex flex-col gap-2">
          {(monitors.data ?? []).map((m) => (
            <li key={m.monitorId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5 text-sm">
              <div className="flex flex-wrap justify-between gap-2">
                <span className="break-words font-semibold">{m.scope}</span>
                <span className={`text-xs font-semibold tone-${toneFor(m.status)}`}>{humanize(m.status)}</span>
              </div>
              <div className="mt-1 text-xs st-mute">{formatDateOnly(m.startDate, lang)} → {formatDateOnly(m.endDate, lang)} · {m.observationPeriodDays} · {m.ownerName ?? m.ownerMembershipId.slice(0, 8)}</div>
              <div className="mt-1 break-words text-xs st-mute">{m.indicators.join(', ')}</div>
              {m.lastCheckSummary ? <p className="mt-1 break-words text-xs st-faint">{m.lastCheckSummary}</p> : null}
            </li>
          ))}
        </ul>
        {can('capa.manage') && (open || ['Closed'].includes(capaStatus)) ? (
          <div className="mt-3 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
            <h3 className="text-sm font-semibold">{t.capa_cl_monitor_add}</h3>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.capa_cl_monitor_scope}><TextInput value={monitorScope} onChange={(e) => setMonitorScope(e.target.value)} maxLength={1000} /></Field>
              <Field label={t.capa_cl_monitor_days}><TextInput inputMode="numeric" value={periodDays} onChange={(e) => setPeriodDays(e.target.value)} /></Field>
              <Field label={t.capa_cl_monitor_start}><TextInput type="date" value={monStart} onChange={(e) => setMonStart(e.target.value)} /></Field>
              <Field label={t.capa_cl_monitor_end}><TextInput type="date" value={monEnd} onChange={(e) => setMonEnd(e.target.value)} /></Field>
              <Field label={t.capa_cl_monitor_owner}>
                <Select value={monOwner} onChange={(e) => setMonOwner(e.target.value)}>
                  <option value="">—</option>
                  {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                </Select>
              </Field>
            </div>
            <Field label={t.capa_cl_monitor_indicators}><TextArea value={indicators} onChange={(e) => setIndicators(e.target.value)} rows={2} /></Field>
            <div><Button type="button" disabled={mutation.busy || monitorScope.trim().length < 5 || splitLines(indicators).length === 0 || !monOwner} onClick={() => void createMonitor()}>{t.capa_cl_monitor_add}</Button></div>
          </div>
        ) : null}
      </Section>

      <Section title={t.capa_cl_reopenings}>
        {reopenings.data && reopenings.data.length === 0 ? <p className="text-sm st-mute">{t.capa_cl_none}</p> : null}
        <ul className="flex flex-col gap-2">
          {(reopenings.data ?? []).map((r) => (
            <li key={r.reopenId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5 text-sm">
              <div className="break-words font-semibold">{r.reason}</div>
              <div className="text-xs st-mute">{r.actorName ?? r.actorMembershipId.slice(0, 8)} · {formatDateTime(r.reopenedAtUtc, lang)}</div>
              {r.newScope ? <p className="mt-1 break-words text-xs st-mute">{t.capa_cl_new_scope}: {r.newScope}</p> : null}
              {r.updatedActionRequirements ? <p className="mt-1 break-words text-xs st-mute">{t.capa_cl_updated_actions}: {r.updatedActionRequirements}</p> : null}
            </li>
          ))}
        </ul>
      </Section>
    </div>
  );
}
