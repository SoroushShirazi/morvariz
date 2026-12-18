// Module 08: versioned problem statement, scope assessment and impact
// assessment. Problem, scope and impact are stored as separate facts.
import { useEffect, useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { formatDateOnly, formatDateTime } from '../../i18n/format';
import {
  Button, ErrorBox, Field, MutationStatus, Section, Select, Skeleton,
  TextArea, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import type {
  CapaDetail, CapaImpactAssessment, CapaProblemStatement, CapaScopeAssessment,
} from './types';
import {
  CheckField, SCOPE_TYPES, joinLines, splitLines, todayDate,
} from './shared';

export function CapaProblemSection({
  orgId, capa, can, open, onChanged,
}: {
  orgId: string; capa: CapaDetail; can: (p: string) => boolean; open: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const history = useApi<CapaProblemStatement[]>(`/orgs/${orgId}/capa/${capa.capaId}/problem-statement/history`);
  const mutation = useMutation();
  const rows = (history.data ?? []).slice().sort((a, b) => b.version - a.version);
  const latest = rows[0] ?? null;
  const [what, setWhat] = useState('');
  const [expected, setExpected] = useState('');
  const [actual, setActual] = useState('');
  const [where, setWhere] = useState('');
  const [method, setMethod] = useState('');
  const [product, setProduct] = useState('');
  const [records, setRecords] = useState('');
  const [impact, setImpact] = useState('');
  const [confirmed, setConfirmed] = useState(false);
  const [confirmNote, setConfirmNote] = useState('');
  const [loadedFor, setLoadedFor] = useState<string>('');
  const latestKey = latest ? `${latest.statementId}:${latest.version}` : 'none';
  useEffect(() => {
    if (!history.data || loadedFor === latestKey) return;
    setLoadedFor(latestKey);
    setWhat(latest?.whatHappened ?? '');
    setExpected(latest?.expectedOutcome ?? '');
    setActual(latest?.actualOutcome ?? '');
    setWhere(latest?.detectedWhere ?? '');
    setMethod(latest?.detectionMethod ?? '');
    setProduct(latest?.productProcessInvolved ?? '');
    setRecords(latest?.supportingRecords ?? '');
    setImpact(latest?.immediateImpact ?? '');
    setConfirmed(latest?.isConfirmed ?? false);
    setConfirmNote(latest?.confirmationNotes ?? '');
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [history.data, latestKey, loadedFor]);

  async function save() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capa.capaId}/problem-statement`, {
      method: 'POST',
      body: JSON.stringify({
        whatHappened: what.trim(),
        expectedOutcome: expected.trim(),
        actualOutcome: actual.trim(),
        detectedWhere: where.trim(),
        detectedAtUtc: null,
        detectionMethod: method.trim(),
        productProcessInvolved: product.trim(),
        supportingRecords: records.trim(),
        isConfirmed: confirmed,
        confirmationNotes: confirmNote.trim() || null,
        immediateImpact: impact.trim(),
      }),
    }), () => { history.refresh(); onChanged(); });
  }
  async function approve() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capa.capaId}/approve-problem-statement`, {
      method: 'POST',
      body: JSON.stringify({ reason: null, note: null, expectedRowVersion: capa.rowVersion }),
    }), () => { history.refresh(); onChanged(); });
  }

  return (
    <Section title={t.capa_ws_problem} hint={`${t.capa_ws_scope} · ${capa.problemStatementApproved ? t.capa_yes : t.capa_no}`}>
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {history.error && !history.data ? <ErrorBox error={history.error} onRetry={history.refresh} /> : null}
      {history.loading && !history.data ? <Skeleton lines={4} /> : null}
      {history.data && !latest ? <p className="text-sm st-mute">{t.capa_p_none}</p> : null}
      {latest ? (
        <div className="mb-3 flex flex-col gap-2">
          <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3 text-sm">
            <div className="flex flex-wrap items-center justify-between gap-2 text-xs st-mute">
              <span>{t.capa_p_version} {latest.version} · {latest.recordedByName ?? latest.recordedByMembershipId.slice(0, 8)} · {formatDateTime(latest.recordedAtUtc, lang)}</span>
              <span>{latest.isConfirmed ? t.capa_yes : t.capa_no}</span>
            </div>
            <p className="mt-2 break-words font-semibold">{latest.whatHappened}</p>
            <p className="mt-1 break-words text-xs st-mute">{t.capa_p_expected}: {latest.expectedOutcome}</p>
            <p className="mt-1 break-words text-xs st-mute">{t.capa_p_actual}: {latest.actualOutcome}</p>
            <p className="mt-1 break-words text-xs st-mute">{t.capa_p_where}: {latest.detectedWhere} · {latest.detectionMethod}</p>
            <p className="mt-1 break-words text-xs st-mute">{t.capa_p_product}: {latest.productProcessInvolved}</p>
            <p className="mt-1 break-words text-xs st-mute">{t.capa_p_impact}: {latest.immediateImpact}</p>
          </div>
          {rows.length > 1 ? (
            <details className="rounded-[var(--r-sm)] border border-[var(--border)] p-2 text-xs">
              <summary className="flex min-h-[44px] cursor-pointer items-center font-semibold">{t.capa_p_history} ({rows.length})</summary>
              <ul className="mt-2 flex flex-col gap-2">
                {rows.map((r) => (
                  <li key={r.statementId} className="break-words border-t border-[var(--border)] pt-2">
                    <span className="font-semibold">{t.capa_p_version} {r.version}</span> · {r.recordedByName ?? r.recordedByMembershipId.slice(0, 8)} · {formatDateTime(r.recordedAtUtc, lang)}
                    <div>{r.whatHappened}</div>
                  </li>
                ))}
              </ul>
            </details>
          ) : null}
        </div>
      ) : null}
      {can('capa.review') && capa.problemStatementSubmitted && !capa.problemStatementApproved ? (
        <div className="mb-3">
          <Button type="button" disabled={mutation.busy} onClick={() => void approve()}>{t.capa_ws_approve_problem}</Button>
        </div>
      ) : null}
      {can('capa.manage') && open ? (
        <div className="flex flex-col gap-3 border-t border-[var(--border)] pt-3">
          <Field label={t.capa_p_what}><TextArea value={what} onChange={(e) => setWhat(e.target.value)} rows={2} maxLength={2000} /></Field>
          <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
            <Field label={t.capa_p_expected}><TextInput value={expected} onChange={(e) => setExpected(e.target.value)} maxLength={1000} /></Field>
            <Field label={t.capa_p_actual}><TextInput value={actual} onChange={(e) => setActual(e.target.value)} maxLength={1000} /></Field>
            <Field label={t.capa_p_where}><TextInput value={where} onChange={(e) => setWhere(e.target.value)} maxLength={300} /></Field>
            <Field label={t.capa_p_method}><TextInput value={method} onChange={(e) => setMethod(e.target.value)} maxLength={200} /></Field>
            <Field label={t.capa_p_product}><TextInput value={product} onChange={(e) => setProduct(e.target.value)} maxLength={300} /></Field>
            <Field label={t.capa_p_records}><TextInput value={records} onChange={(e) => setRecords(e.target.value)} maxLength={1000} /></Field>
          </div>
          <Field label={t.capa_p_impact}><TextArea value={impact} onChange={(e) => setImpact(e.target.value)} rows={2} maxLength={1000} /></Field>
          <CheckField label={t.capa_p_confirmed} checked={confirmed} onChange={setConfirmed} />
          <Field label={t.capa_p_confirm_note}><TextInput value={confirmNote} onChange={(e) => setConfirmNote(e.target.value)} maxLength={1000} /></Field>
          <div><Button type="button" disabled={mutation.busy} onClick={() => void save()}>{t.capa_p_save}</Button></div>
        </div>
      ) : null}
    </Section>
  );
}

export function CapaScopeImpactSection({
  orgId, capa, can, open, onChanged,
}: {
  orgId: string; capa: CapaDetail; can: (p: string) => boolean; open: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const scopes = useApi<CapaScopeAssessment[]>(`/orgs/${orgId}/capa/${capa.capaId}/scope/history`);
  const impacts = useApi<CapaImpactAssessment[]>(`/orgs/${orgId}/capa/${capa.capaId}/impact-assessments`);
  const mutation = useMutation();
  const latest = (scopes.data ?? []).slice().sort((a, b) => b.version - a.version)[0] ?? null;
  const [scopeType, setScopeType] = useState('SingleProduct');
  const [description, setDescription] = useState('');
  const [known, setKnown] = useState('');
  const [potential, setPotential] = useState('');
  const [inspected, setInspected] = useState('');
  const [excluded, setExcluded] = useState('');
  const [exclReason, setExclReason] = useState('');
  const [uncertain, setUncertain] = useState('');
  const [complete, setComplete] = useState(false);
  const scopeKey = latest ? `${latest.scopeId}:${latest.version}` : 'none';
  const [loadedScope, setLoadedScope] = useState('');
  useEffect(() => {
    if (!scopes.data || loadedScope === scopeKey) return;
    setLoadedScope(scopeKey);
    setScopeType(latest?.scopeType ?? 'SingleProduct');
    setDescription(latest?.scopeDescription ?? '');
    setKnown(joinLines(latest?.knownAffected));
    setPotential(joinLines(latest?.potentiallyAffected));
    setInspected(joinLines(latest?.inspected));
    setExcluded(joinLines(latest?.excluded));
    setExclReason(latest?.exclusionReasons ?? '');
    setUncertain(latest?.remainingUncertainties ?? '');
    setComplete(latest?.status === 'Completed');
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [scopes.data, scopeKey, loadedScope]);

  const [products, setProducts] = useState('');
  const [delays, setDelays] = useState('');
  const [rework, setRework] = useState('');
  const [scrap, setScrap] = useState('');
  const [inspection, setInspection] = useState('');
  const [delivery, setDelivery] = useState('');
  const [material, setMaterial] = useState('');
  const [downtime, setDowntime] = useState('');
  const [customer, setCustomer] = useState('');
  const [disruption, setDisruption] = useState('');
  const [cost, setCost] = useState('');
  const [currency, setCurrency] = useState('');
  const [other, setOther] = useState('');
  const [notes, setNotes] = useState('');

  async function saveScope() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capa.capaId}/scope`, {
      method: 'POST',
      body: JSON.stringify({
        scopeType, scopeDescription: description.trim(),
        knownAffected: splitLines(known), potentiallyAffected: splitLines(potential),
        inspected: splitLines(inspected), excluded: splitLines(excluded),
        exclusionReasons: exclReason.trim() || null,
        remainingUncertainties: uncertain.trim() || null,
        complete,
      }),
    }), () => { scopes.refresh(); onChanged(); });
  }
  async function addImpact() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capa.capaId}/impact-assessments`, {
      method: 'POST',
      body: JSON.stringify({
        affectedProducts: products.trim(), productionDelays: delays.trim(), rework: rework.trim(),
        scrap: scrap.trim(), additionalInspection: inspection.trim(), deliveryDelays: delivery.trim(),
        materialWaste: material.trim(), equipmentDowntime: downtime.trim(),
        customerDissatisfaction: customer.trim(), operationalDisruption: disruption.trim(),
        additionalCostAmount: cost.trim() ? Number(cost) : null,
        additionalCostCurrency: currency.trim().toUpperCase() || null,
        otherImpacts: other.trim(), notes: notes.trim(),
      }),
    }), () => { impacts.refresh(); onChanged(); });
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <Section title={t.capa_ws_scope}>
        {scopes.error && !scopes.data ? <ErrorBox error={scopes.error} onRetry={scopes.refresh} /> : null}
        {scopes.loading && !scopes.data ? <Skeleton lines={3} /> : null}
        {scopes.data && !latest ? <p className="text-sm st-mute">{t.capa_sc_none}</p> : null}
        {latest ? (
          <div className="mb-3 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3 text-sm">
            <div className="flex flex-wrap items-center justify-between gap-2 text-xs st-mute">
              <span>{t.capa_p_version} {latest.version} · {humanizeCode(latest.scopeType)}</span>
              <span className={`font-semibold ${latest.status === 'Completed' ? 'tone-ok' : 'tone-warn'}`}>{latest.status === 'Completed' ? t.taskCompleted : t.capa_status_Draft}</span>
            </div>
            <p className="mt-1 break-words">{latest.scopeDescription}</p>
            <p className="mt-1 break-words text-xs st-mute">{t.capa_sc_known}: {latest.knownAffected.join(', ') || '—'}</p>
            <p className="mt-1 break-words text-xs st-mute">{t.capa_sc_potential}: {latest.potentiallyAffected.join(', ') || '—'}</p>
            <p className="mt-1 break-words text-xs st-mute">{t.capa_sc_inspected}: {latest.inspected.join(', ') || '—'}</p>
            <p className="mt-1 break-words text-xs st-mute">{t.capa_sc_excluded}: {latest.excluded.join(', ') || '—'}</p>
            <p className="mt-1 break-words text-xs st-mute">{t.capa_sc_excl_reason}: {latest.exclusionReasons || '—'}</p>
            <p className="mt-1 break-words text-xs st-mute">{t.capa_sc_uncertain}: {latest.remainingUncertainties || '—'}</p>
          </div>
        ) : null}
        {can('capa.manage') && open ? (
          <div className="flex flex-col gap-3 border-t border-[var(--border)] pt-3">
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.capa_sc_type}>
                <Select value={scopeType} onChange={(e) => setScopeType(e.target.value)}>
                  {SCOPE_TYPES.map((s) => <option key={s} value={s}>{humanizeCode(s)}</option>)}
                </Select>
              </Field>
              <Field label={t.capa_sc_desc}><TextInput value={description} onChange={(e) => setDescription(e.target.value)} maxLength={2000} /></Field>
            </div>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.capa_sc_known}><TextArea value={known} onChange={(e) => setKnown(e.target.value)} rows={2} /></Field>
              <Field label={t.capa_sc_potential}><TextArea value={potential} onChange={(e) => setPotential(e.target.value)} rows={2} /></Field>
              <Field label={t.capa_sc_inspected}><TextArea value={inspected} onChange={(e) => setInspected(e.target.value)} rows={2} /></Field>
              <Field label={t.capa_sc_excluded}><TextArea value={excluded} onChange={(e) => setExcluded(e.target.value)} rows={2} /></Field>
            </div>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.capa_sc_excl_reason}><TextInput value={exclReason} onChange={(e) => setExclReason(e.target.value)} maxLength={2000} /></Field>
              <Field label={t.capa_sc_uncertain}><TextInput value={uncertain} onChange={(e) => setUncertain(e.target.value)} maxLength={2000} /></Field>
            </div>
            <CheckField label={t.capa_sc_complete} checked={complete} onChange={setComplete} />
            <div><Button type="button" disabled={mutation.busy} onClick={() => void saveScope()}>{t.capa_sc_save}</Button></div>
          </div>
        ) : null}
      </Section>

      <Section title={t.capa_im_add}>
        {impacts.error && !impacts.data ? <ErrorBox error={impacts.error} onRetry={impacts.refresh} /> : null}
        {impacts.loading && !impacts.data ? <Skeleton lines={3} /> : null}
        {impacts.data && impacts.data.length === 0 ? <p className="text-sm st-mute">{t.capa_im_none}</p> : null}
        {(impacts.data ?? []).map((im) => (
          <div key={im.impactId} className="mb-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3 text-xs">
            <div className="font-semibold">{t.capa_p_version} {im.version} · {im.recordedByName ?? im.recordedByMembershipId.slice(0, 8)} · {formatDateTime(im.recordedAtUtc, lang)}</div>
            <div className="mt-1 grid min-w-0 grid-cols-1 gap-1 sm:grid-cols-2">
              {[[t.capa_im_products, im.affectedProducts], [t.capa_im_delays, im.productionDelays],
                [t.capa_im_rework, im.rework], [t.capa_im_scrap, im.scrap],
                [t.capa_im_inspection, im.additionalInspection], [t.capa_im_delivery, im.deliveryDelays],
                [t.capa_im_material, im.materialWaste], [t.capa_im_equipment, im.equipmentDowntime],
                [t.capa_im_customer, im.customerDissatisfaction], [t.capa_im_disruption, im.operationalDisruption],
                [t.capa_im_other, im.otherImpacts], [t.capa_im_notes, im.notes]]
                .filter(([, v]) => Boolean(v)).map(([k, v], i) => (
                <div key={`${i}-${k}`} className="break-words"><span className="st-mute">{k}:</span> {v}</div>
              ))}
              {im.additionalCostAmount !== null && im.additionalCostAmount !== undefined ? (
                <div className="break-words"><span className="st-mute">{t.capa_im_cost}:</span> {im.additionalCostAmount} {im.additionalCostCurrency ?? ''}</div>
              ) : null}
            </div>
          </div>
        ))}
        {can('capa.manage') && open ? (
          <div className="mt-3 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.capa_im_products}><TextInput value={products} onChange={(e) => setProducts(e.target.value)} maxLength={2000} /></Field>
              <Field label={t.capa_im_delays}><TextInput value={delays} onChange={(e) => setDelays(e.target.value)} maxLength={2000} /></Field>
              <Field label={t.capa_im_rework}><TextInput value={rework} onChange={(e) => setRework(e.target.value)} maxLength={2000} /></Field>
              <Field label={t.capa_im_scrap}><TextInput value={scrap} onChange={(e) => setScrap(e.target.value)} maxLength={2000} /></Field>
              <Field label={t.capa_im_inspection}><TextInput value={inspection} onChange={(e) => setInspection(e.target.value)} maxLength={2000} /></Field>
              <Field label={t.capa_im_delivery}><TextInput value={delivery} onChange={(e) => setDelivery(e.target.value)} maxLength={2000} /></Field>
              <Field label={t.capa_im_material}><TextInput value={material} onChange={(e) => setMaterial(e.target.value)} maxLength={2000} /></Field>
              <Field label={t.capa_im_equipment}><TextInput value={downtime} onChange={(e) => setDowntime(e.target.value)} maxLength={2000} /></Field>
              <Field label={t.capa_im_customer}><TextInput value={customer} onChange={(e) => setCustomer(e.target.value)} maxLength={2000} /></Field>
              <Field label={t.capa_im_disruption}><TextInput value={disruption} onChange={(e) => setDisruption(e.target.value)} maxLength={2000} /></Field>
              <Field label={t.capa_im_cost}><TextInput inputMode="decimal" value={cost} onChange={(e) => setCost(e.target.value)} /></Field>
              <Field label={t.capa_im_currency}><TextInput value={currency} onChange={(e) => setCurrency(e.target.value.toUpperCase())} maxLength={3} /></Field>
            </div>
            <Field label={t.capa_im_other}><TextInput value={other} onChange={(e) => setOther(e.target.value)} maxLength={2000} /></Field>
            <Field label={t.capa_im_notes}><TextInput value={notes} onChange={(e) => setNotes(e.target.value)} maxLength={2000} /></Field>
            <div><Button type="button" disabled={mutation.busy} onClick={() => void addImpact()}>{t.capa_im_add}</Button></div>
          </div>
        ) : null}
      </Section>
    </div>
  );
}

function humanizeCode(code: string): string {
  return code.replace(/([a-z0-9])([A-Z])/g, '$1 $2');
}

// Local helper so this module has no unused-import coupling.
export const scopeDefaultDate = todayDate;
export const formatScopeDate = formatDateOnly;
