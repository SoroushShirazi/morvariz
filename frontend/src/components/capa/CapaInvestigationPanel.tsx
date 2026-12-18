// Module 08: independent investigation workspace — plan, participants and
// recorded activities. Conclusions are submitted for independent review.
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
  CapaInvestigationView, CapaParticipantView, CapaActivityView, MemberOption,
} from './types';
import {
  ACTIVITY_KINDS, PARTICIPANT_ROLES, humanize, joinIds, joinLines, splitIds,
  splitLines, toneFor, todayDate,
} from './shared';

function useLatestInvestigation(orgId: string, capaId: string) {
  const list = useApi<CapaInvestigationView[]>(`/orgs/${orgId}/capa/${capaId}/investigations`);
  const latest = (list.data ?? []).slice().sort((a, b) =>
    (b.createdAtUtc ?? '').localeCompare(a.createdAtUtc ?? ''))[0] ?? null;
  return { list, latest };
}

export function CapaInvestigationPanel({
  orgId, capaId, can, open, members, onChanged,
}: {
  orgId: string; capaId: string; can: (p: string) => boolean; open: boolean;
  members: MemberOption[]; onChanged: () => void;
}) {
  const { t } = useLang();
  const { list, latest } = useLatestInvestigation(orgId, capaId);
  const mutation = useMutation();
  const [objective, setObjective] = useState('');
  const [questions, setQuestions] = useState('');
  const [scope, setScope] = useState('');
  const [requiredEvidence, setRequiredEvidence] = useState('');
  const [startDate, setStartDate] = useState(todayDate());
  const [targetDate, setTargetDate] = useState(todayDate(14));
  const [lead, setLead] = useState('');
  const [reviewer, setReviewer] = useState('');

  async function create() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capaId}/investigation`, {
      method: 'POST',
      body: JSON.stringify({
        objective: objective.trim(), mainQuestions: splitLines(questions),
        scopeSummary: scope.trim(), requiredEvidence: requiredEvidence.trim(),
        startDate: startDate || null, targetCompletionDate: targetDate || null,
        leadInvestigatorMembershipId: lead || null, reviewerMembershipId: reviewer || null,
      }),
    }), () => { list.refresh(); onChanged(); });
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : null}
      {list.loading && !list.data ? <Skeleton lines={4} /> : null}
      {!latest ? (
        <Section title={t.capa_ws_investigation}>
          <p className="text-sm st-mute">{t.capa_iv_none}</p>
          {can('capa.manage') && open ? (
            <div className="mt-3 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
              <h3 className="text-sm font-semibold">{t.capa_iv_open}</h3>
              <Field label={t.capa_iv_objective}><TextArea value={objective} onChange={(e) => setObjective(e.target.value)} rows={2} maxLength={2000} /></Field>
              <Field label={t.capa_iv_questions}><TextArea value={questions} onChange={(e) => setQuestions(e.target.value)} rows={3} /></Field>
              <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
                <Field label={t.capa_iv_scope}><TextInput value={scope} onChange={(e) => setScope(e.target.value)} maxLength={2000} /></Field>
                <Field label={t.capa_iv_required_evidence}><TextInput value={requiredEvidence} onChange={(e) => setRequiredEvidence(e.target.value)} maxLength={2000} /></Field>
                <Field label={t.capa_iv_start}><TextInput type="date" value={startDate} onChange={(e) => setStartDate(e.target.value)} /></Field>
                <Field label={t.capa_iv_target}><TextInput type="date" value={targetDate} onChange={(e) => setTargetDate(e.target.value)} /></Field>
                <Field label={t.capa_iv_lead}>
                  <Select value={lead} onChange={(e) => setLead(e.target.value)}>
                    <option value="">—</option>
                    {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                  </Select>
                </Field>
                <Field label={t.capa_iv_reviewer}>
                  <Select value={reviewer} onChange={(e) => setReviewer(e.target.value)}>
                    <option value="">{t.capa_optional}</option>
                    {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                  </Select>
                </Field>
              </div>
              <div><Button type="button" disabled={mutation.busy || objective.trim().length < 10 || !lead || splitLines(questions).length === 0} onClick={() => void create()}>{t.capa_iv_open}</Button></div>
            </div>
          ) : null}
        </Section>
      ) : (
        <InvestigationActive orgId={orgId} capaId={capaId} inv={latest} can={can} open={open}
          members={members} onChanged={() => { list.refresh(); onChanged(); }} />
      )}
    </div>
  );
}

function InvestigationActive({
  orgId, capaId, inv, can, open, members, onChanged,
}: {
  orgId: string; capaId: string; inv: CapaInvestigationView; can: (p: string) => boolean;
  open: boolean; members: MemberOption[]; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  void capaId;
  const [showPlan, setShowPlan] = useState(false);
  const [showSubmit, setShowSubmit] = useState(false);
  const mutation = useMutation();
  const [decisionNote, setDecisionNote] = useState('');
  async function review(decision: 'approve' | 'reject') {
    await mutation.run(() => api(`/orgs/${orgId}/capa/investigations/${inv.investigationId}/review`, {
      method: 'POST',
      body: JSON.stringify({ decision: decision === 'approve' ? 'Approve' : 'Reject', note: decisionNote.trim() || null, expectedRowVersion: inv.rowVersion }),
    }), () => { onChanged(); setDecisionNote(''); });
  }
  const editable = can('capa.manage') && open && ['Planned', 'Active'].includes(inv.status);
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <Section title={t.capa_ws_investigation}
        action={editable ? (
          <div className="flex flex-wrap gap-2">
            <Button type="button" onClick={() => setShowPlan((v) => !v)}>{t.capa_iv_save}</Button>
            <Button type="button" onClick={() => setShowSubmit((v) => !v)}>{t.capa_iv_submit}</Button>
          </div>
        ) : null}>
        <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="text-sm font-semibold">{inv.objective}</div>
            <span className={`text-xs font-semibold tone-${toneFor(inv.status)}`}>{humanize(inv.status)}</span>
          </div>
          <div className="mt-1 text-xs st-mute">{t.capa_iv_lead}: {inv.leadInvestigatorName ?? inv.leadInvestigatorMembershipId.slice(0, 8)} · {t.capa_iv_reviewer}: {inv.reviewerName ?? '—'}</div>
          <div className="mt-1 text-xs st-mute">{t.capa_iv_start}: {inv.startDate ? formatDateOnly(inv.startDate, lang) : '—'} · {t.capa_iv_target}: {inv.targetCompletionDate ? formatDateOnly(inv.targetCompletionDate, lang) : '—'}</div>
          <p className="mt-2 break-words text-sm"><span className="font-semibold">{t.capa_iv_scope}:</span> {inv.scopeSummary}</p>
          <p className="mt-1 break-words text-sm"><span className="font-semibold">{t.capa_iv_required_evidence}:</span> {inv.requiredEvidence}</p>
          <div className="mt-2 text-xs st-mute">{t.capa_iv_questions}</div>
          <ul className="mt-1 list-disc space-y-1 ps-5 text-xs">
            {inv.mainQuestions.map((q, i) => <li key={i} className="break-words">{q}</li>)}
          </ul>
          {inv.conclusionOutcome ? (
            <div className="mt-3 border-t border-[var(--border)] pt-2 text-sm">
              <div className="font-semibold">{t.capa_iv_outcome}: {humanize(inv.conclusionOutcome)}</div>
              <div className="mt-1 break-words text-xs"><span className="st-mute">{t.capa_iv_confirmed}:</span> {inv.confirmedProblem}</div>
              <div className="mt-1 break-words text-xs"><span className="st-mute">{t.capa_iv_scope_conc}:</span> {inv.scopeConclusion}</div>
              <div className="mt-1 break-words text-xs"><span className="st-mute">{t.capa_iv_impact_conc}:</span> {inv.impactConclusion}</div>
              {inv.verifiedRootCauseSummary ? <div className="mt-1 break-words text-xs"><span className="st-mute">{t.capa_iv_cause_summary}:</span> {inv.verifiedRootCauseSummary}</div> : null}
              {inv.contributingFactorsSummary ? <div className="mt-1 break-words text-xs"><span className="st-mute">{t.capa_iv_factor_summary}:</span> {inv.contributingFactorsSummary}</div> : null}
              {inv.unresolvedUncertainties ? <div className="mt-1 break-words text-xs"><span className="st-mute">{t.capa_iv_uncertainties}:</span> {inv.unresolvedUncertainties}</div> : null}
              {inv.recommendedActionAreas ? <div className="mt-1 break-words text-xs"><span className="st-mute">{t.capa_iv_recommendations}:</span> {inv.recommendedActionAreas}</div> : null}
              {inv.reviewNote ? <div className="mt-1 break-words text-xs"><span className="st-mute">{t.capa_iv_note}:</span> {inv.reviewNote}</div> : null}
            </div>
          ) : null}
        </div>
        {showPlan && editable ? (
          <PlanForm key={`${inv.investigationId}:${inv.updatedAtUtc}`} orgId={orgId} inv={inv} members={members}
            onSaved={() => { setShowPlan(false); onChanged(); }} />
        ) : null}
        {showSubmit && editable ? (
          <SubmitForm key={`${inv.investigationId}:${inv.updatedAtUtc}`} orgId={orgId} inv={inv}
            onSaved={() => { setShowSubmit(false); onChanged(); }} />
        ) : null}
      </Section>

      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      {can('capa.rootcause.review') && inv.status === 'Submitted' ? (
        <Section title={t.capa_iv_review_approve}>
          <div className="flex flex-col gap-2">
            <Field label={t.capa_iv_note}><TextArea value={decisionNote} onChange={(e) => setDecisionNote(e.target.value)} rows={2} maxLength={2000} /></Field>
            <div className="flex flex-wrap gap-2">
              <Button type="button" disabled={mutation.busy} onClick={() => void review('approve')}>{t.capa_iv_review_approve}</Button>
              <Button type="button" disabled={mutation.busy || decisionNote.trim().length < 3} onClick={() => void review('reject')}>{t.capa_iv_review_reject}</Button>
            </div>
          </div>
        </Section>
      ) : null}

      <ParticipantsSection orgId={orgId} inv={inv} can={can} open={open} members={members} />
      <ActivitiesSection orgId={orgId} inv={inv} can={can} open={open} onChanged={onChanged} />
    </div>
  );
}

function PlanForm({
  orgId, inv, members, onSaved,
}: { orgId: string; inv: CapaInvestigationView; members: MemberOption[]; onSaved: () => void }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [objective, setObjective] = useState(inv.objective);
  const [questions, setQuestions] = useState(inv.mainQuestions.join('\n'));
  const [scope, setScope] = useState(inv.scopeSummary);
  const [requiredEvidence, setRequiredEvidence] = useState(inv.requiredEvidence);
  const [startDate, setStartDate] = useState(inv.startDate ?? '');
  const [targetDate, setTargetDate] = useState(inv.targetCompletionDate ?? '');
  const [lead, setLead] = useState(inv.leadInvestigatorMembershipId);
  const [reviewer, setReviewer] = useState(inv.reviewerMembershipId ?? '');
  async function save() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/investigations/${inv.investigationId}`, {
      method: 'PUT',
      body: JSON.stringify({
        objective: objective.trim(), mainQuestions: splitLines(questions),
        scopeSummary: scope.trim(), requiredEvidence: requiredEvidence.trim(),
        startDate: startDate || null, targetCompletionDate: targetDate || null,
        leadInvestigatorMembershipId: lead, reviewerMembershipId: reviewer || null,
        expectedRowVersion: inv.rowVersion,
      }),
    }), onSaved);
  }
  return (
    <div className="mt-3 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <Field label={t.capa_iv_objective}><TextArea value={objective} onChange={(e) => setObjective(e.target.value)} rows={2} maxLength={2000} /></Field>
      <Field label={t.capa_iv_questions}><TextArea value={questions} onChange={(e) => setQuestions(e.target.value)} rows={3} /></Field>
      <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
        <Field label={t.capa_iv_scope}><TextInput value={scope} onChange={(e) => setScope(e.target.value)} maxLength={2000} /></Field>
        <Field label={t.capa_iv_required_evidence}><TextInput value={requiredEvidence} onChange={(e) => setRequiredEvidence(e.target.value)} maxLength={2000} /></Field>
        <Field label={t.capa_iv_start}><TextInput type="date" value={startDate} onChange={(e) => setStartDate(e.target.value)} /></Field>
        <Field label={t.capa_iv_target}><TextInput type="date" value={targetDate} onChange={(e) => setTargetDate(e.target.value)} /></Field>
        <Field label={t.capa_iv_lead}>
          <Select value={lead} onChange={(e) => setLead(e.target.value)}>
            {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
          </Select>
        </Field>
        <Field label={t.capa_iv_reviewer}>
          <Select value={reviewer} onChange={(e) => setReviewer(e.target.value)}>
            <option value="">{t.capa_optional}</option>
            {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
          </Select>
        </Field>
      </div>
      <div><Button type="button" disabled={mutation.busy} onClick={() => void save()}>{t.capa_iv_save}</Button></div>
    </div>
  );
}

function SubmitForm({
  orgId, inv, onSaved,
}: { orgId: string; inv: CapaInvestigationView; onSaved: () => void }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [outcome, setOutcome] = useState('Inconclusive');
  const [confirmed, setConfirmed] = useState(inv.confirmedProblem ?? '');
  const [scope, setScope] = useState(inv.scopeConclusion ?? '');
  const [impact, setImpact] = useState(inv.impactConclusion ?? '');
  const [causeSummary, setCauseSummary] = useState(inv.verifiedRootCauseSummary ?? '');
  const [factorSummary, setFactorSummary] = useState(inv.contributingFactorsSummary ?? '');
  const [uncertainties, setUncertainties] = useState(inv.unresolvedUncertainties ?? '');
  const [supporting, setSupporting] = useState(joinIds(inv.supportingEvidenceIds));
  const [contradictory, setContradictory] = useState(joinIds(inv.contradictoryEvidenceIds));
  const [recommendations, setRecommendations] = useState(inv.recommendedActionAreas ?? '');
  async function submit() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/investigations/${inv.investigationId}/submit`, {
      method: 'POST',
      body: JSON.stringify({
        conclusionOutcome: outcome, confirmedProblem: confirmed.trim(),
        scopeConclusion: scope.trim(), impactConclusion: impact.trim(),
        verifiedRootCauseSummary: causeSummary.trim() || null,
        contributingFactorsSummary: factorSummary.trim() || null,
        unresolvedUncertainties: uncertainties.trim() || null,
        supportingEvidenceIds: splitIds(supporting), contradictoryEvidenceIds: splitIds(contradictory),
        recommendedActionAreas: recommendations.trim() || null,
        expectedRowVersion: inv.rowVersion,
      }),
    }), onSaved);
  }
  return (
    <div className="mt-3 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <Field label={t.capa_iv_outcome}>
        <Select value={outcome} onChange={(e) => setOutcome(e.target.value)}>
          <option value="Inconclusive">{t.capa_iv_inconclusive}</option>
          <option value="Concluded">{t.capa_iv_concluded}</option>
        </Select>
      </Field>
      <Field label={t.capa_iv_confirmed}><TextArea value={confirmed} onChange={(e) => setConfirmed(e.target.value)} rows={2} /></Field>
      <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
        <Field label={t.capa_iv_scope_conc}><TextArea value={scope} onChange={(e) => setScope(e.target.value)} rows={2} /></Field>
        <Field label={t.capa_iv_impact_conc}><TextArea value={impact} onChange={(e) => setImpact(e.target.value)} rows={2} /></Field>
        <Field label={t.capa_iv_cause_summary}><TextArea value={causeSummary} onChange={(e) => setCauseSummary(e.target.value)} rows={2} /></Field>
        <Field label={t.capa_iv_factor_summary}><TextArea value={factorSummary} onChange={(e) => setFactorSummary(e.target.value)} rows={2} /></Field>
        <Field label={t.capa_iv_uncertainties}><TextArea value={uncertainties} onChange={(e) => setUncertainties(e.target.value)} rows={2} /></Field>
        <Field label={t.capa_iv_recommendations}><TextArea value={recommendations} onChange={(e) => setRecommendations(e.target.value)} rows={2} /></Field>
        <Field label={t.capa_iv_supporting}><TextInput value={supporting} onChange={(e) => setSupporting(e.target.value)} /></Field>
        <Field label={t.capa_iv_contradictory}><TextInput value={contradictory} onChange={(e) => setContradictory(e.target.value)} /></Field>
      </div>
      <div><Button type="button" disabled={mutation.busy || confirmed.trim().length < 3 || scope.trim().length < 3 || impact.trim().length < 3} onClick={() => void submit()}>{t.capa_iv_submit}</Button></div>
    </div>
  );
}

function ParticipantsSection({
  orgId, inv, can, open, members,
}: { orgId: string; inv: CapaInvestigationView; can: (p: string) => boolean; open: boolean; members: MemberOption[] }) {
  const { t } = useLang();
  const rows = useApi<CapaParticipantView[]>(`/orgs/${orgId}/capa/investigations/${inv.investigationId}/participants`);
  const mutation = useMutation();
  const [member, setMember] = useState('');
  const [role, setRole] = useState('QualityManager');
  const [responsibility, setResponsibility] = useState('');
  async function add() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/investigations/${inv.investigationId}/participants`, {
      method: 'POST', body: JSON.stringify({ membershipId: member, role, responsibility: responsibility.trim() }),
    }), () => { rows.refresh(); setMember(''); setResponsibility(''); });
  }
  async function remove(participantId: string) {
    await mutation.run(() => api(`/orgs/${orgId}/capa/investigations/${inv.investigationId}/participants/${participantId}`, { method: 'DELETE' }), rows.refresh);
  }
  const editable = can('capa.manage') && open && !['Concluded', 'Inconclusive', 'Cancelled'].includes(inv.status);
  return (
    <Section title={`${t.capa_ws_investigation} — ${t.capa_pt_add}`}>
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {rows.data && rows.data.length === 0 ? <p className="text-sm st-mute">{t.capa_pt_none}</p> : null}
      <ul className="flex flex-col gap-2">
        {(rows.data ?? []).map((p) => (
          <li key={p.participantId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2 text-sm">
            <div className="min-w-0">
              <span className="font-semibold">{p.memberName ?? p.membershipId.slice(0, 8)}</span> · {humanize(p.role)}
              <div className="text-xs break-words st-mute">{p.responsibility}</div>
            </div>
            {editable ? <Button type="button" disabled={mutation.busy} onClick={() => void remove(p.participantId)}>{t.capa_pt_remove}</Button> : null}
          </li>
        ))}
      </ul>
      {editable ? (
        <div className="mt-3 grid min-w-0 grid-cols-1 gap-3 border-t border-[var(--border)] pt-3 sm:grid-cols-3">
          <Field label={t.capa_pt_member}>
            <Select value={member} onChange={(e) => setMember(e.target.value)}>
              <option value="">—</option>
              {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_pt_role}>
            <Select value={role} onChange={(e) => setRole(e.target.value)}>
              {PARTICIPANT_ROLES.map((r) => <option key={r} value={r}>{humanize(r)}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_pt_responsibility}><TextInput value={responsibility} onChange={(e) => setResponsibility(e.target.value)} maxLength={500} /></Field>
          <div className="sm:col-span-3"><Button type="button" disabled={mutation.busy || !member || responsibility.trim().length < 3} onClick={() => void add()}>{t.capa_pt_add}</Button></div>
        </div>
      ) : null}
    </Section>
  );
}

function ActivitiesSection({
  orgId, inv, can, open, onChanged,
}: { orgId: string; inv: CapaInvestigationView; can: (p: string) => boolean; open: boolean; onChanged: () => void }) {
  const { t, lang } = useLang();
  const rows = useApi<CapaActivityView[]>(`/orgs/${orgId}/capa/investigations/${inv.investigationId}/activities`);
  const mutation = useMutation();
  const [kind, setKind] = useState('RecordReview');
  const [description, setDescription] = useState('');
  const [records, setRecords] = useState('');
  const [outcome, setOutcome] = useState('');
  async function add() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/investigations/${inv.investigationId}/activities`, {
      method: 'POST',
      body: JSON.stringify({ kind, description: description.trim(), records: splitLines(records), outcome: outcome.trim() || null }),
    }), () => { rows.refresh(); onChanged(); setDescription(''); setRecords(''); setOutcome(''); });
  }
  const editable = can('capa.manage') && open && !['Concluded', 'Inconclusive', 'Cancelled'].includes(inv.status);
  return (
    <Section title={t.capa_ac_add}>
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {rows.error && !rows.data ? <ErrorBox error={rows.error} onRetry={rows.refresh} /> : null}
      {rows.data && rows.data.length === 0 ? <p className="text-sm st-mute">{t.capa_ac_none}</p> : null}
      <ul className="flex flex-col gap-2">
        {(rows.data ?? []).map((a) => (
          <li key={a.activityId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5 text-sm">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="font-semibold">{humanize(a.kind)}</span>
              <span className="text-xs st-mute">{a.performedByName ?? a.performedByMembershipId.slice(0, 8)} · {formatDateTime(a.performedAtUtc, lang)}</span>
            </div>
            <p className="mt-1 break-words">{a.description}</p>
            {a.records.length > 0 ? <p className="mt-1 break-words text-xs st-mute">{a.records.join(', ')}</p> : null}
            {a.outcome ? <p className="mt-1 break-words text-xs st-mute">{a.outcome}</p> : null}
          </li>
        ))}
      </ul>
      {editable ? (
        <div className="mt-3 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
          <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
            <Field label={t.capa_ac_kind}>
              <Select value={kind} onChange={(e) => setKind(e.target.value)}>
                {ACTIVITY_KINDS.map((k) => <option key={k} value={k}>{humanize(k)}</option>)}
              </Select>
            </Field>
            <Field label={t.capa_ac_records}><TextArea value={records} onChange={(e) => setRecords(e.target.value)} rows={2} /></Field>
            <Field label={t.capa_ac_desc}><TextArea value={description} onChange={(e) => setDescription(e.target.value)} rows={2} maxLength={2000} /></Field>
            <Field label={t.capa_ac_outcome}><TextArea value={outcome} onChange={(e) => setOutcome(e.target.value)} rows={2} maxLength={2000} /></Field>
          </div>
          <div><Button type="button" disabled={mutation.busy || description.trim().length < 5} onClick={() => void add()}>{t.capa_ac_add}</Button></div>
        </div>
      ) : null}
    </Section>
  );
}

export const investigationHelpers = { joinLines };
