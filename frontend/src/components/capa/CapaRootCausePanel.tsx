// Module 08: proposed causes, independent root-cause verification, supersession
// and separately tracked contributing factors.
import { useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { formatDateTime } from '../../i18n/format';
import {
  Button, ErrorBox, Field, MutationStatus, Section, Select, Skeleton,
  TextArea, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import type {
  CapaContributingFactorView, CapaInvestigationView, CapaRootCauseView,
} from './types';
import {
  ROOT_CAUSE_CATEGORIES, CheckField, humanize, joinIds, splitIds, toneFor,
} from './shared';

export function CapaRootCausePanel({
  orgId, capaId, capaStatus, can, open, onChanged,
}: {
  orgId: string; capaId: string; capaStatus: string; can: (p: string) => boolean;
  open: boolean; onChanged: () => void;
}) {
  const { t } = useLang();
  const investigations = useApi<CapaInvestigationView[]>(`/orgs/${orgId}/capa/${capaId}/investigations`);
  const latestInv = (investigations.data ?? []).slice().sort((a, b) =>
    (b.createdAtUtc ?? '').localeCompare(a.createdAtUtc ?? ''))[0] ?? null;
  const causes = useApi<CapaRootCauseView[]>(`/orgs/${orgId}/capa/${capaId}/root-causes`);
  const factors = useApi<CapaContributingFactorView[]>(`/orgs/${orgId}/capa/${capaId}/contributing-factors`);
  const mutation = useMutation();
  const [description, setDescription] = useState('');
  const [category, setCategory] = useState('Process');
  const [how, setHow] = useState('');
  const [alternatives, setAlternatives] = useState('');
  const [justification, setJustification] = useState('');
  const [supporting, setSupporting] = useState('');
  const [contradictory, setContradictory] = useState('');
  const [repro, setRepro] = useState('');
  const [necessaryFactors, setNecessaryFactors] = useState('');
  const [reference, setReference] = useState('');
  const [processRef, setProcessRef] = useState('');

  const canPropose = can('capa.manage') && open && Boolean(latestInv)
    && ['UnderInvestigation', 'RootCauseReview', 'Reopened'].includes(capaStatus)
    && !['Concluded', 'Inconclusive', 'Cancelled'].includes(latestInv?.status ?? '');

  async function createCause() {
    if (!latestInv) return;
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capaId}/root-causes`, {
      method: 'POST',
      body: JSON.stringify({
        investigationId: latestInv.investigationId,
        reference: reference.trim() || null,
        description: description.trim(), category,
        processReference: processRef.trim() || null,
        equipmentId: null, materialReference: null, productionOperation: null, competencyReference: null,
        howItExplains: how.trim(),
        supportingEvidenceIds: splitIds(supporting), contradictoryEvidenceIds: splitIds(contradictory),
        alternativeExplanations: alternatives.trim(),
        reproductionTestingNotes: repro.trim() || null,
        necessaryContributingFactors: necessaryFactors.trim() || null,
        sufficientJustification: justification.trim(), expectedRowVersion: null,
      }),
    }), () => {
      causes.refresh(); onChanged();
      setDescription(''); setHow(''); setAlternatives(''); setJustification('');
      setSupporting(''); setContradictory(''); setRepro(''); setNecessaryFactors('');
      setReference(''); setProcessRef('');
    });
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <Section title={t.capa_rc_add}>
        {causes.error && !causes.data ? <ErrorBox error={causes.error} onRetry={causes.refresh} /> : null}
        {causes.loading && !causes.data ? <Skeleton lines={3} /> : null}
        {causes.data && causes.data.length === 0 ? <p className="text-sm st-mute">{t.capa_rc_none}</p> : null}
        <ul className="flex flex-col gap-2">
          {(causes.data ?? []).map((r) => (
            <RootCauseRow key={r.rootCauseId} orgId={orgId} capaId={capaId} row={r}
              all={causes.data ?? []} canManage={can('capa.manage') && open}
              canReview={can('capa.rootcause.review') && open}
              onChanged={() => { causes.refresh(); onChanged(); }} />
          ))}
        </ul>
        {canPropose ? (
          <div className="mt-4 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
            <h3 className="text-sm font-semibold">{t.capa_rc_add}</h3>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.capa_fn_ref}><TextInput value={reference} onChange={(e) => setReference(e.target.value)} maxLength={80} /></Field>
              <Field label={t.capa_rc_category}>
                <Select value={category} onChange={(e) => setCategory(e.target.value)}>
                  {ROOT_CAUSE_CATEGORIES.map((c) => <option key={c} value={c}>{humanize(c)}</option>)}
                </Select>
              </Field>
              <Field label={t.capa_rc_process}><TextInput value={processRef} onChange={(e) => setProcessRef(e.target.value)} maxLength={300} /></Field>
            </div>
            <Field label={t.capa_rc_desc}><TextArea value={description} onChange={(e) => setDescription(e.target.value)} rows={2} maxLength={2000} /></Field>
            <Field label={t.capa_rc_how}><TextArea value={how} onChange={(e) => setHow(e.target.value)} rows={3} maxLength={3000} /></Field>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.capa_rc_alternatives}><TextArea value={alternatives} onChange={(e) => setAlternatives(e.target.value)} rows={2} maxLength={2000} /></Field>
              <Field label={t.capa_rc_justify}><TextArea value={justification} onChange={(e) => setJustification(e.target.value)} rows={2} maxLength={3000} /></Field>
              <Field label={t.capa_rc_supporting}><TextArea value={supporting} onChange={(e) => setSupporting(e.target.value)} rows={1} /></Field>
              <Field label={t.capa_rc_contradictory}><TextArea value={contradictory} onChange={(e) => setContradictory(e.target.value)} rows={1} /></Field>
              <Field label={t.capa_rc_repro}><TextInput value={repro} onChange={(e) => setRepro(e.target.value)} maxLength={2000} /></Field>
              <Field label={t.capa_rc_necessary}><TextInput value={necessaryFactors} onChange={(e) => setNecessaryFactors(e.target.value)} maxLength={2000} /></Field>
            </div>
            <div><Button type="button" disabled={mutation.busy || description.trim().length < 5 || how.trim().length < 10 || alternatives.trim().length < 3 || justification.trim().length < 10 || splitIds(supporting).length === 0} onClick={() => void createCause()}>{t.capa_rc_propose}</Button></div>
          </div>
        ) : null}
      </Section>
      <FactorsSection orgId={orgId} capaId={capaId} causes={causes.data ?? []} can={can} open={open}
        onChanged={() => { factors.refresh(); onChanged(); }} />
    </div>
  );
}

function RootCauseRow({
  orgId, capaId, row, all, canManage, canReview, onChanged,
}: {
  orgId: string; capaId: string; row: CapaRootCauseView; all: CapaRootCauseView[];
  canManage: boolean; canReview: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [note, setNote] = useState('');
  const [showSupersede, setShowSupersede] = useState(false);
  const [replacement, setReplacement] = useState('');
  const [supersedeNote, setSupersedeNote] = useState('');
  async function submit() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/root-causes/${row.rootCauseId}/submit?expectedRowVersion=${encodeURIComponent(row.rowVersion)}`, {
      method: 'POST', body: '{}',
    }), onChanged);
  }
  async function review(decision: 'approve' | 'reject') {
    await mutation.run(() => api(`/orgs/${orgId}/capa/root-causes/${row.rootCauseId}/${decision}`, {
      method: 'POST',
      body: JSON.stringify({ decision: decision === 'approve' ? 'Approve' : 'Reject', note: note.trim() || null, expectedRowVersion: row.rowVersion }),
    }), () => { onChanged(); setNote(''); });
  }
  async function supersede() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/root-causes/${row.rootCauseId}/supersede`, {
      method: 'POST',
      body: JSON.stringify({ supersededByRootCauseId: replacement, note: supersedeNote.trim(), expectedRowVersion: row.rowVersion }),
    }), () => { onChanged(); setShowSupersede(false); setReplacement(''); setSupersedeNote(''); });
  }
  const supersedable = canManage && !['Rejected', 'Superseded', 'Inconclusive'].includes(row.status)
    && all.some((c) => c.rootCauseId !== row.rootCauseId && c.status !== 'Superseded');
  void capaId;
  return (
    <li className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0">
          <div className="break-words text-sm font-semibold">{row.reference} · {humanize(row.category)} · {row.description}</div>
          <div className="text-xs st-mute">{row.proposedByName ?? row.proposedByMembershipId.slice(0, 8)} · {formatDateTime(row.proposedAtUtc, lang)}</div>
          <div className="font-mono text-[0.68rem] break-all st-faint" dir="ltr">{row.rootCauseId}</div>
        </div>
        <span className={`text-xs font-semibold tone-${toneFor(row.status)}`}>{humanize(row.status)}</span>
      </div>
      <p className="mt-1 break-words text-xs"><span className="st-mute">{t.capa_rc_how}:</span> {row.howItExplains}</p>
      <p className="mt-1 break-words text-xs"><span className="st-mute">{t.capa_rc_alternatives}:</span> {row.alternativeExplanations}</p>
      <p className="mt-1 break-words text-xs"><span className="st-mute">{t.capa_rc_justify}:</span> {row.sufficientJustification}</p>
      <p className="mt-1 break-words text-xs st-mute">{t.capa_rc_supporting}: {row.supportingEvidenceIds.join(', ') || '—'}</p>
      {row.contradictoryEvidenceIds.length > 0 ? <p className="mt-1 break-words text-xs st-mute">{t.capa_rc_contradictory}: {row.contradictoryEvidenceIds.join(', ')}</p> : null}
      {row.validationNote ? <p className="mt-1 break-words text-xs st-faint">{t.capa_rc_note}: {row.validationNote}</p> : null}
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mt-1"><ErrorBox error={mutation.error} /></div> : null}
      <div className="mt-2 flex flex-wrap gap-2">
        {row.status === 'Proposed' && canManage ? (
          <Button type="button" disabled={mutation.busy} onClick={() => void submit()}>{t.capa_rc_submit}</Button>
        ) : null}
        {row.status === 'UnderReview' && canReview ? (
          <>
            <Button type="button" disabled={mutation.busy} onClick={() => void review('approve')}>{t.capa_rc_approve}</Button>
            <Button type="button" disabled={mutation.busy || note.trim().length < 3} onClick={() => void review('reject')}>{t.capa_rc_reject}</Button>
          </>
        ) : null}
        {supersedable ? (
          <Button type="button" onClick={() => setShowSupersede((v) => !v)}>{t.capa_rc_supersede}</Button>
        ) : null}
      </div>
      {row.status === 'UnderReview' && canReview ? (
        <div className="mt-2"><Field label={t.capa_rc_note}><TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={2000} /></Field></div>
      ) : null}
      {showSupersede ? (
        <div className="mt-2 flex flex-col gap-2 border-t border-[var(--border)] pt-2">
          <Field label={t.capa_rc_superseded_by}>
            <Select value={replacement} onChange={(e) => setReplacement(e.target.value)}>
              <option value="">—</option>
              {all.filter((c) => c.rootCauseId !== row.rootCauseId && c.status !== 'Superseded').map((c) => (
                <option key={c.rootCauseId} value={c.rootCauseId}>{c.reference} — {c.description}</option>
              ))}
            </Select>
          </Field>
          <Field label={t.capa_rc_note}><TextInput value={supersedeNote} onChange={(e) => setSupersedeNote(e.target.value)} maxLength={2000} /></Field>
          <div><Button type="button" disabled={mutation.busy || !replacement || supersedeNote.trim().length < 3} onClick={() => void supersede()}>{t.capa_rc_supersede}</Button></div>
        </div>
      ) : null}
    </li>
  );
}

function FactorsSection({
  orgId, capaId, causes, can, open, onChanged,
}: {
  orgId: string; capaId: string; causes: CapaRootCauseView[]; can: (p: string) => boolean;
  open: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const factors = useApi<CapaContributingFactorView[]>(`/orgs/${orgId}/capa/${capaId}/contributing-factors`);
  const mutation = useMutation();
  const [category, setCategory] = useState('Process');
  const [description, setDescription] = useState('');
  const [evidence, setEvidence] = useState('');
  const [necessary, setNecessary] = useState(false);
  const [rootCauseId, setRootCauseId] = useState('');

  async function create() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capaId}/contributing-factors`, {
      method: 'POST',
      body: JSON.stringify({
        rootCauseId: rootCauseId || null, investigationId: null, category,
        description: description.trim(), evidenceIds: splitIds(evidence), necessary,
      }),
    }), () => { factors.refresh(); factors.refresh(); onChanged(); setDescription(''); setEvidence(''); });
  }
  async function review(id: string, decision: 'confirm' | 'reject', expectedRowVersion: string) {
    await mutation.run(() => api(`/orgs/${orgId}/capa/contributing-factors/${id}/${decision}`, {
      method: 'POST', body: JSON.stringify({ decision: decision === 'confirm' ? 'Confirm' : 'Reject', expectedRowVersion }),
    }), () => { factors.refresh(); onChanged(); });
  }
  return (
    <Section title={t.capa_fc_add}>
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {factors.data && factors.data.length === 0 ? <p className="text-sm st-mute">{t.capa_fc_none}</p> : null}
      <ul className="flex flex-col gap-2">
        {(factors.data ?? []).map((f) => (
          <li key={f.factorId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5 text-sm">
            <div className="flex flex-wrap items-start justify-between gap-2">
              <div className="min-w-0">
                <div className="break-words font-semibold">{humanize(f.category)} · {f.description}</div>
                <div className="text-xs st-mute">{t.capa_fc_necessary}: {f.necessary ? t.capa_yes : t.capa_no} · {formatDateTime(f.createdAtUtc, lang)}</div>
                {f.evidenceIds.length > 0 ? <div className="text-xs st-mute">{t.capa_fc_evidence}: {f.evidenceIds.join(', ')}</div> : null}
              </div>
              <span className={`text-xs font-semibold tone-${toneFor(f.status)}`}>{humanize(f.status)}</span>
            </div>
            {f.status === 'Proposed' && can('capa.rootcause.review') && open ? (
              <div className="mt-2 flex flex-wrap gap-2">
                <Button type="button" disabled={mutation.busy} onClick={() => void review(f.factorId, 'confirm', f.rowVersion)}>{t.capa_fc_confirm}</Button>
                <Button type="button" disabled={mutation.busy} onClick={() => void review(f.factorId, 'reject', f.rowVersion)}>{t.capa_fc_reject}</Button>
              </div>
            ) : null}
          </li>
        ))}
      </ul>
      {can('capa.manage') && open ? (
        <div className="mt-4 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
          <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
            <Field label={t.capa_fc_category}>
              <Select value={category} onChange={(e) => setCategory(e.target.value)}>
                {ROOT_CAUSE_CATEGORIES.map((c) => <option key={c} value={c}>{humanize(c)}</option>)}
              </Select>
            </Field>
            <Field label={t.capa_at_root_cause}>
              <Select value={rootCauseId} onChange={(e) => setRootCauseId(e.target.value)}>
                <option value="">{t.capa_optional}</option>
                {causes.map((c) => <option key={c.rootCauseId} value={c.rootCauseId}>{c.reference} — {c.description}</option>)}
              </Select>
            </Field>
            <Field label={t.capa_fc_desc}><TextInput value={description} onChange={(e) => setDescription(e.target.value)} maxLength={1000} /></Field>
            <Field label={t.capa_fc_evidence}><TextInput value={evidence} onChange={(e) => setEvidence(e.target.value)} /></Field>
          </div>
          <CheckField label={t.capa_fc_necessary} checked={necessary} onChange={setNecessary} />
          <div><Button type="button" disabled={mutation.busy || description.trim().length < 5} onClick={() => void create()}>{t.capa_fc_add}</Button></div>
        </div>
      ) : null}
    </Section>
  );
}

export const factorHelpers = { joinIds };
