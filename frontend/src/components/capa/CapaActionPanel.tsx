// Module 08: corrective and preventive actions with approval, dependencies,
// evidence-gated completion, owning-module change verification, coverage
// targets, deadline extensions and audited history.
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
  CapaActionView, CapaDeadlineExtensionView, CapaActionHistoryView, CapaRootCauseView, MemberOption,
} from './types';
import {
  ACTION_CATEGORIES, CHANGE_TYPES, PRIORITIES, actionStatusLabel, humanize,
  splitLines, todayDate, toneFor,
} from './shared';

export function CapaActionPanel({
  orgId, capaId, can, open, members, onChanged,
}: {
  orgId: string; capaId: string; can: (p: string) => boolean; open: boolean;
  members: MemberOption[]; onChanged: () => void;
}) {
  const { t } = useLang();
  const actions = useApi<CapaActionView[]>(`/orgs/${orgId}/capa/${capaId}/actions`);
  const causes = useApi<CapaRootCauseView[]>(`/orgs/${orgId}/capa/${capaId}/root-causes`);
  const mutation = useMutation();
  const [type, setType] = useState('Corrective');
  const [rootCauseId, setRootCauseId] = useState('');
  const [category, setCategory] = useState('ProcessModification');
  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [expectedOutcome, setExpectedOutcome] = useState('');
  const [rationale, setRationale] = useState('');
  const [owner, setOwner] = useState('');
  const [targetScope, setTargetScope] = useState('');
  const [affected, setAffected] = useState('');
  const [priority, setPriority] = useState('High');
  const [startDate, setStartDate] = useState(todayDate());
  const [dueDate, setDueDate] = useState(todayDate(10));
  const [requiresEvidence, setRequiresEvidence] = useState(true);
  const [changeType, setChangeType] = useState('None');
  const [changeTargetId, setChangeTargetId] = useState('');
  const [changeTargetReference, setChangeTargetReference] = useState('');
  const [proposedChange, setProposedChange] = useState('');
  const [verificationRequirements, setVerificationRequirements] = useState('');

  const verifiedCauses = (causes.data ?? []).filter((c) => c.status === 'Verified');

  async function create() {
    const needsChangePlan = changeType !== 'None';
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capaId}/actions`, {
      method: 'POST',
      body: JSON.stringify({
        rootCauseId: rootCauseId || null, type, category,
        title: title.trim(), description: description.trim(), expectedOutcome: expectedOutcome.trim(),
        rationale: rationale.trim(), ownerMembershipId: owner,
        departmentOrgUnitId: null, workcellId: null, targetScope: targetScope.trim(),
        affectedRecordIds: splitLines(affected), priority,
        targetStartDate: startDate || null, dueDate: dueDate || null,
        requiresEvidence, changeType,
        changeTargetId: changeTargetId.trim() || null,
        changeTargetReference: changeTargetReference.trim() || null,
        changePlan: needsChangePlan ? {
          proposedChange: proposedChange.trim(),
          verificationRequirements: verificationRequirements.trim(),
        } : null,
        preventiveCoverage: null, expectedRowVersion: null,
      }),
    }), () => {
      actions.refresh(); onChanged();
      setTitle(''); setDescription(''); setExpectedOutcome(''); setRationale('');
      setTargetScope(''); setAffected(''); setProposedChange(''); setVerificationRequirements('');
    });
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <Section title={t.capa_ws_actions}>
        {actions.error && !actions.data ? <ErrorBox error={actions.error} onRetry={actions.refresh} /> : null}
        {actions.loading && !actions.data ? <Skeleton lines={3} /> : null}
        {actions.data && actions.data.length === 0 ? <p className="text-sm st-mute">{t.capa_at_none}</p> : null}
        <ul className="flex flex-col gap-2">
          {(actions.data ?? []).map((a) => (
            <ActionRow key={`${a.actionId}:${a.rowVersion}`} orgId={orgId} capaId={capaId} row={a}
              all={actions.data ?? []} rootCauses={causes.data ?? []} can={can} open={open} members={members}
              onChanged={() => { actions.refresh(); onChanged(); }} mutationBusy={mutation.busy} />
          ))}
        </ul>
        {can('capa.manage') && open ? (
          <div className="mt-4 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
            <h3 className="text-sm font-semibold">{t.capa_at_add}</h3>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.capa_at_type}>
                <Select value={type} onChange={(e) => { setType(e.target.value); if (e.target.value === 'Preventive') setRootCauseId(''); }}>
                  <option value="Corrective">{t.capa_at_corrective}</option>
                  <option value="Preventive">{t.capa_at_preventive}</option>
                </Select>
              </Field>
              <Field label={t.capa_at_root_cause}>
                <Select value={rootCauseId} onChange={(e) => setRootCauseId(e.target.value)} disabled={type === 'Corrective' && verifiedCauses.length === 0}>
                  <option value="">{type === 'Preventive' ? t.capa_optional : '—'}</option>
                  {verifiedCauses.map((c) => <option key={c.rootCauseId} value={c.rootCauseId}>{c.reference} — {c.description}</option>)}
                </Select>
              </Field>
              <Field label={t.capa_at_category}>
                <Select value={category} onChange={(e) => setCategory(e.target.value)}>
                  {ACTION_CATEGORIES.map((c) => <option key={c} value={c}>{humanize(c)}</option>)}
                </Select>
              </Field>
              <Field label={t.capa_at_title}><TextInput value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} /></Field>
              <Field label={t.capa_at_owner}>
                <Select value={owner} onChange={(e) => setOwner(e.target.value)}>
                  <option value="">—</option>
                  {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                </Select>
              </Field>
              <Field label={t.capa_at_scope}><TextInput value={targetScope} onChange={(e) => setTargetScope(e.target.value)} maxLength={300} /></Field>
              <Field label={t.capa_at_start}><TextInput type="date" value={startDate} onChange={(e) => setStartDate(e.target.value)} /></Field>
              <Field label={t.capa_at_due}><TextInput type="date" value={dueDate} onChange={(e) => setDueDate(e.target.value)} /></Field>
              <Field label={t.capa_at_priority}>
                <Select value={priority} onChange={(e) => setPriority(e.target.value)}>
                  {PRIORITIES.map((p) => <option key={p} value={p}>{p}</option>)}
                </Select>
              </Field>
              <label className="flex min-h-[44px] items-center gap-2 text-sm font-semibold">
                <input type="checkbox" className="h-5 w-5" checked={requiresEvidence}
                  onChange={(e) => setRequiresEvidence(e.target.checked)} />
                {t.capa_at_requires_evidence}
              </label>
            </div>
            <Field label={t.capa_at_desc}><TextArea value={description} onChange={(e) => setDescription(e.target.value)} rows={2} maxLength={2000} /></Field>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.capa_at_expected}><TextArea value={expectedOutcome} onChange={(e) => setExpectedOutcome(e.target.value)} rows={2} maxLength={1000} /></Field>
              <Field label={t.capa_at_rationale}><TextArea value={rationale} onChange={(e) => setRationale(e.target.value)} rows={2} maxLength={1500} /></Field>
            </div>
            <Field label={t.capa_ct_affected}><TextInput value={affected} onChange={(e) => setAffected(e.target.value)} placeholder="Affected record references (one per line)" /></Field>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.capa_at_change_type}>
                <Select value={changeType} onChange={(e) => setChangeType(e.target.value)}>
                  {CHANGE_TYPES.map((c) => <option key={c} value={c}>{humanize(c)}</option>)}
                </Select>
              </Field>
              <Field label={t.capa_at_change_ref}><TextInput value={changeTargetReference} onChange={(e) => setChangeTargetReference(e.target.value)} maxLength={200} /></Field>
              {changeType !== 'None' ? (
                <>
                  <Field label={t.capa_at_change_target}><TextInput value={changeTargetId} onChange={(e) => setChangeTargetId(e.target.value)} placeholder="GUID" /></Field>
                  <Field label={t.capa_at_plan_proposed}><TextInput value={proposedChange} onChange={(e) => setProposedChange(e.target.value)} maxLength={2000} /></Field>
                  <Field label={t.capa_at_plan_verify}><TextInput value={verificationRequirements} onChange={(e) => setVerificationRequirements(e.target.value)} maxLength={2000} /></Field>
                </>
              ) : null}
            </div>
            <p className="text-xs st-mute">{t.capa_at_plan_current}: {t.capa_yes} · {t.capa_at_coverage} {t.capa_optional}</p>
            <div><Button type="button" disabled={mutation.busy || title.trim().length < 5 || description.trim().length < 10 || expectedOutcome.trim().length < 5 || rationale.trim().length < 8 || !owner || targetScope.trim().length < 3 || (type === 'Corrective' && !rootCauseId) || (changeType !== 'None' && (!proposedChange.trim() || !verificationRequirements.trim() || (!changeTargetId.trim() && !changeTargetReference.trim())))} onClick={() => void create()}>{t.capa_at_add}</Button></div>
          </div>
        ) : null}
      </Section>
    </div>
  );
}

function ActionRow({
  orgId, capaId, row, all, rootCauses, can, open, members, onChanged, mutationBusy,
}: {
  orgId: string; capaId: string; row: CapaActionView; all: CapaActionView[];
  rootCauses: CapaRootCauseView[]; can: (p: string) => boolean; open: boolean;
  members: MemberOption[]; onChanged: () => void; mutationBusy: boolean;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [note, setNote] = useState('');
  const [expanded, setExpanded] = useState(false);
  void capaId;
  const final = ['Completed', 'Cancelled', 'Rejected'].includes(row.status);
  const canManage = can('capa.manage') && open && !final;
  const canApprove = can('capa.actions.approve') && !final;
  const cause = rootCauses.find((c) => c.rootCauseId === row.rootCauseId);
  async function post(path: string, body: unknown) {
    await mutation.run(() => api(`/orgs/${orgId}/capa/actions/${row.actionId}/${path}`, {
      method: 'POST', body: JSON.stringify(body),
    }), () => { onChanged(); setNote(''); });
  }
  return (
    <li className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0">
          <div className="break-words text-sm font-semibold">{row.title} <span className="text-xs st-mute">({humanize(row.type)} · {humanize(row.category)})</span></div>
          <div className="text-xs st-mute">{t.capa_at_owner_label}: {row.ownerName ?? row.ownerMembershipId.slice(0, 8)} · {t.capa_at_due_label}: {row.dueDate ? formatDateOnly(row.dueDate, lang) : '—'} · {row.priority}</div>
          {cause ? <div className="text-xs break-words st-mute">{t.capa_at_root_cause}: {cause.reference} — {cause.description}</div> : null}
        </div>
        <span className={`text-xs font-semibold tone-${toneFor(row.status)}`}>{actionStatusLabel(t, row.status)}</span>
      </div>
      <p className="mt-1 break-words text-sm">{row.description}</p>
      <p className="mt-1 break-words text-xs st-mute">{t.capa_at_expected}: {row.expectedOutcome}</p>
      <div className="mt-1 flex flex-wrap gap-2 text-xs st-mute">
        <span>{t.capa_at_change_status}: {humanize(row.changeStatus)}</span>
        {row.requiresEvidence ? <span>{t.capa_at_requires_evidence}: {t.capa_yes}</span> : null}
        {row.isOverdue ? <span className="tone-err">{t.capa_an_overdue}</span> : null}
        {row.isBlockedByDependency ? <span className="tone-warn">{t.capa_at_dependencies}</span> : null}
        {row.isBlockedByChange ? <span className="tone-warn">{t.capa_at_verify_change}</span> : null}
      </div>
      <div className="mt-0.5 font-mono text-[0.68rem] break-all st-faint" dir="ltr">{row.actionId}</div>
      {row.changeFailureReason ? <p className="mt-1 break-words text-xs tone-err">{row.changeFailureReason}</p> : null}
      {row.blockedReason ? <p className="mt-1 break-words text-xs tone-warn">{t.capa_at_block_reason}: {row.blockedReason}</p> : null}
      {row.completionNote ? <p className="mt-1 break-words text-xs st-faint">{t.capa_at_complete_note}: {row.completionNote}</p> : null}

      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mt-1"><ErrorBox error={mutation.error} /></div> : null}
      {row.status === 'Draft' && canManage ? (
        <div className="mt-2 flex flex-wrap gap-2">
          <Button type="button" disabled={mutationBusy || mutation.busy}
            onClick={() => void post(`submit?expectedRowVersion=${encodeURIComponent(row.rowVersion)}`, {})}>{t.capa_at_submit}</Button>
        </div>
      ) : null}
      {['Submitted', 'UnderReview'].includes(row.status) && canApprove ? (
        <div className="mt-2 flex flex-col gap-2 border-t border-[var(--border)] pt-2">
          <Field label={t.capa_at_approve_note}><TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} /></Field>
          <div className="flex flex-wrap gap-2">
            <Button type="button" disabled={mutation.busy}
              onClick={() => void post('approve', { reason: 'Approve', note: note.trim() || null, expectedRowVersion: row.rowVersion })}>{t.capa_at_approve}</Button>
            <Button type="button" disabled={mutation.busy || note.trim().length < 3}
              onClick={() => void post('reject', { reason: 'Reject', note: note.trim(), expectedRowVersion: row.rowVersion })}>{t.capa_at_reject}</Button>
          </div>
        </div>
      ) : null}
      {canManage && row.status === 'Approved' ? (
        <div className="mt-2 flex flex-wrap gap-2">
          <Button type="button" disabled={mutation.busy}
            onClick={() => void post('start', { reason: null, note: note.trim() || null, expectedRowVersion: row.rowVersion })}>{t.capa_at_start_btn}</Button>
        </div>
      ) : null}
      {canManage && ['InProgress', 'Overdue'].includes(row.status) ? (
        <div className="mt-2 flex flex-col gap-2 border-t border-[var(--border)] pt-2">
          <Field label={t.capa_at_approve_note}><TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} /></Field>
          <div className="flex flex-wrap gap-2">
            <Button type="button" disabled={mutation.busy}
              onClick={() => void post('block', { reason: 'Blocked', note: note.trim() || null, expectedRowVersion: row.rowVersion })}>{t.capa_at_block}</Button>
            <Button type="button" disabled={mutation.busy || note.trim().length < 3}
              onClick={() => void post('complete', { reason: null, note: note.trim(), expectedRowVersion: row.rowVersion })}>{t.capa_at_complete}</Button>
          </div>
        </div>
      ) : null}
      {canManage && row.status === 'Blocked' ? (
        <div className="mt-2 flex flex-col gap-2 border-t border-[var(--border)] pt-2">
          <Field label={t.capa_at_approve_note}><TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} /></Field>
          <div><Button type="button" disabled={mutation.busy || note.trim().length < 3}
            onClick={() => void post('unblock', { reason: null, note: note.trim(), expectedRowVersion: row.rowVersion })}>{t.capa_at_unblock}</Button></div>
        </div>
      ) : null}
      {row.changeType !== 'None' && row.changeStatus !== 'AppliedVerified' && (canManage || canApprove) ? (
        <div className="mt-2 flex flex-col gap-2 border-t border-[var(--border)] pt-2">
          <Field label={t.capa_at_verify_note}><TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} /></Field>
          <div><Button type="button" disabled={mutation.busy}
            onClick={() => void post('verify-change', { note: note.trim() || null, expectedRowVersion: row.rowVersion })}>{t.capa_at_verify_change}</Button></div>
        </div>
      ) : null}
      <div className="mt-2 flex flex-wrap gap-2">
        <Button type="button" onClick={() => setExpanded((v) => !v)}>{expanded ? t.capa_close : t.capa_at_history}</Button>
      </div>
      {expanded ? (
        <ActionDetails orgId={orgId} row={row} all={all} can={can} open={open} members={members}
          onChanged={onChanged} />
      ) : null}
    </li>
  );
}

function ActionDetails({
  orgId, row, all, can, open, members, onChanged,
}: {
  orgId: string; row: CapaActionView; all: CapaActionView[];
  can: (p: string) => boolean; open: boolean; members: MemberOption[];
  onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const history = useApi<CapaActionHistoryView[]>(`/orgs/${orgId}/capa/actions/${row.actionId}/history`);
  const extensions = useApi<CapaDeadlineExtensionView[]>(`/orgs/${orgId}/capa/actions/${row.actionId}/extensions`);
  const mutation = useMutation();
  const final = ['Completed', 'Cancelled', 'Rejected'].includes(row.status);
  const canManage = can('capa.manage') && open && !final;
  const canApprove = can('capa.actions.approve') && open && !final;
  const [depTarget, setDepTarget] = useState('');
  const [depNote, setDepNote] = useState('');
  const [evidenceId, setEvidenceId] = useState('');
  const [evidenceNote, setEvidenceNote] = useState('');
  const [extDate, setExtDate] = useState(todayDate(14));
  const [extReason, setExtReason] = useState('');
  const [owner, setOwner] = useState(row.ownerMembershipId);
  const [assignReason, setAssignReason] = useState('');
  const [coverageText, setCoverageText] = useState(() =>
    (row.preventiveCoverage ?? []).map((x) => `${x.targetKey}|${x.targetLabel}|${x.status}|${x.note ?? ''}`).join('\n'));
  const [extNote, setExtNote] = useState('');
  async function addDep() {
    if (!depTarget) return;
    await mutation.run(() => api(`/orgs/${orgId}/capa/actions/${row.actionId}/dependencies`, {
      method: 'POST', body: JSON.stringify({ dependsOnActionId: depTarget, note: depNote.trim() || null }),
    }), () => { onChanged(); setDepTarget(''); setDepNote(''); });
  }
  async function removeDep(dependencyId: string) {
    await mutation.run(() => api(`/orgs/${orgId}/capa/actions/${row.actionId}/dependencies/${dependencyId}`, { method: 'DELETE' }), onChanged);
  }
  async function linkEvidence() {
    if (!evidenceId.trim()) return;
    await mutation.run(() => api(`/orgs/${orgId}/capa/actions/${row.actionId}/evidence`, {
      method: 'POST', body: JSON.stringify({ evidenceId: evidenceId.trim(), note: evidenceNote.trim() || null, expectedRowVersion: row.rowVersion }),
    }), () => { onChanged(); setEvidenceId(''); setEvidenceNote(''); });
  }
  async function saveCoverage() {
    const targets = splitLines(coverageText).map((line) => {
      const parts = line.split('|').map((p) => p.trim());
      return { targetKey: parts[0] ?? '', targetLabel: parts[1] ?? '', status: parts[2] || 'Pending', note: parts[3] || null };
    });
    await mutation.run(() => api(`/orgs/${orgId}/capa/actions/${row.actionId}/coverage`, {
      method: 'PUT', body: JSON.stringify({ targets, expectedRowVersion: row.rowVersion }),
    }), onChanged);
  }
  async function requestExtension() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/actions/${row.actionId}/extend-deadline`, {
      method: 'POST', body: JSON.stringify({ requestedDueDate: extDate, reason: extReason.trim(), expectedRowVersion: row.rowVersion }),
    }), () => { extensions.refresh(); onChanged(); setExtReason(''); });
  }
  async function decideExtension(id: string, decision: 'approve' | 'reject', rv: string) {
    await mutation.run(() => api(`/orgs/${orgId}/capa/deadline-extensions/${id}/${decision}`, {
      method: 'POST', body: JSON.stringify({ decision: decision === 'approve' ? 'Approve' : 'Reject', note: extNote.trim() || null, expectedRowVersion: rv }),
    }), () => { extensions.refresh(); onChanged(); setExtNote(''); });
  }
  async function assign() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/actions/${row.actionId}/assign`, {
      method: 'POST', body: JSON.stringify({ ownerMembershipId: owner, reason: assignReason.trim(), expectedRowVersion: row.rowVersion }),
    }), () => { onChanged(); setAssignReason(''); });
  }
  const others = all.filter((a) => a.actionId !== row.actionId && !['Cancelled', 'Rejected'].includes(a.status));
  return (
    <div className="mt-2 flex flex-col gap-3 border-t border-[var(--border)] pt-2">
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <div>
        <h4 className="text-xs font-semibold st-mute">{t.capa_at_dependencies}</h4>
        {row.dependsOn.length === 0 ? <p className="text-xs st-mute">{t.capa_at_none_dep}</p> : (
          <ul className="mt-1 flex flex-col gap-1">
            {row.dependsOn.map((d) => (
              <li key={d.dependencyId} className="flex flex-wrap items-center justify-between gap-2 rounded border border-[var(--border)] p-1.5 text-xs">
                <span>{d.dependsOnTitle ?? d.dependsOnActionId.slice(0, 8)} · {actionStatusLabel(t, d.dependsOnStatus ?? '')}</span>
                {canManage ? <Button type="button" onClick={() => void removeDep(d.dependencyId)}>{t.capa_src_remove}</Button> : null}
              </li>
            ))}
          </ul>
        )}
        {canManage && others.length > 0 ? (
          <div className="mt-2 grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-3">
            <Field label={t.capa_at_dependency_target}>
              <Select value={depTarget} onChange={(e) => setDepTarget(e.target.value)}>
                <option value="">—</option>
                {others.map((a) => <option key={a.actionId} value={a.actionId}>{a.title} ({actionStatusLabel(t, a.status)})</option>)}
              </Select>
            </Field>
            <Field label={t.capa_rca_notes}><TextInput value={depNote} onChange={(e) => setDepNote(e.target.value)} maxLength={500} /></Field>
            <div className="flex items-end"><Button type="button" disabled={mutation.busy || !depTarget} onClick={() => void addDep()}>{t.capa_at_dependency_add}</Button></div>
          </div>
        ) : null}
      </div>

      {row.preventiveCoverage !== undefined && row.preventiveCoverage !== null && (row.type === 'Preventive' || (row.preventiveCoverage?.length ?? 0) > 0) ? (
        <div>
          <h4 className="text-xs font-semibold st-mute">{t.capa_at_coverage}</h4>
          <p className="mt-1 text-xs st-mute">{row.preventiveCoverage?.map((x) => `${x.targetLabel}: ${x.status}`).join(' · ') || '—'}</p>
          {canManage ? (
            <div className="mt-2 flex flex-col gap-2">
              <Field label={`${t.capa_at_coverage} (key|label|Pending/Verified|note)`}>
                <TextArea value={coverageText} onChange={(e) => setCoverageText(e.target.value)} rows={2} />
              </Field>
              <div><Button type="button" disabled={mutation.busy} onClick={() => void saveCoverage()}>{t.capa_at_add_coverage}</Button></div>
            </div>
          ) : null}
        </div>
      ) : canManage && row.type === 'Preventive' ? (
        <div>
          <h4 className="text-xs font-semibold st-mute">{t.capa_at_coverage}</h4>
          <p className="text-xs st-mute">{t.capa_at_none}</p>
          <div className="mt-2 flex flex-col gap-2">
            <Field label={`${t.capa_at_coverage} (key|label|Pending/Verified|note)`}>
              <TextArea value={coverageText} onChange={(e) => setCoverageText(e.target.value)} rows={2} />
            </Field>
            <div><Button type="button" disabled={mutation.busy || splitLines(coverageText).length === 0} onClick={() => void saveCoverage()}>{t.capa_at_add_coverage}</Button></div>
          </div>
        </div>
      ) : null}

      {!final ? (
        <div>
          <h4 className="text-xs font-semibold st-mute">{t.capa_at_evidence_link}</h4>
          <div className="mt-1 flex flex-wrap gap-2 text-xs st-mute">
            <span>{t.capa_at_evidence_upload}: {row.implementationEvidenceIds.length}</span>
            {row.implementationEvidenceIds.map((id) => <span key={id} className="font-mono">{id.slice(0, 8)}</span>)}
          </div>
          {canManage ? (
            <div className="mt-2 grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-3">
              <Field label={t.capa_ev_title}><TextInput value={evidenceId} onChange={(e) => setEvidenceId(e.target.value)} placeholder="Evidence GUID" /></Field>
              <Field label={t.capa_rca_notes}><TextInput value={evidenceNote} onChange={(e) => setEvidenceNote(e.target.value)} maxLength={500} /></Field>
              <div className="flex items-end"><Button type="button" disabled={mutation.busy || !evidenceId.trim()} onClick={() => void linkEvidence()}>{t.capa_at_evidence_link}</Button></div>
            </div>
          ) : null}
        </div>
      ) : null}

      {canManage ? (
        <div>
          <h4 className="text-xs font-semibold st-mute">{t.capa_at_assign}</h4>
          <div className="mt-2 grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-3">
            <Field label={t.capa_at_owner}>
              <Select value={owner} onChange={(e) => setOwner(e.target.value)}>
                {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
              </Select>
            </Field>
            <Field label={t.capa_ws_reason}><TextInput value={assignReason} onChange={(e) => setAssignReason(e.target.value)} maxLength={1000} /></Field>
            <div className="flex items-end"><Button type="button" disabled={mutation.busy || assignReason.trim().length < 3} onClick={() => void assign()}>{t.capa_at_assign}</Button></div>
          </div>
        </div>
      ) : null}

      {!final ? (
        <div>
          <h4 className="text-xs font-semibold st-mute">{t.capa_at_extensions}</h4>
          {extensions.data && extensions.data.length === 0 ? <p className="text-xs st-mute">{t.capa_at_none_ext}</p> : (
            <ul className="mt-1 flex flex-col gap-1">
              {(extensions.data ?? []).map((e) => (
                <li key={e.extensionId} className="rounded border border-[var(--border)] p-1.5 text-xs">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span>{formatDateOnly(e.previousDueDate, lang)} → {formatDateOnly(e.requestedDueDate, lang)} · {e.status}</span>
                    {e.status === 'Pending' && canApprove ? (
                      <span className="flex flex-wrap gap-1">
                        <Button type="button" disabled={mutation.busy} onClick={() => void decideExtension(e.extensionId, 'approve', e.rowVersion)}>{t.capa_at_extension_approve}</Button>
                        <Button type="button" disabled={mutation.busy || extNote.trim().length < 3} onClick={() => void decideExtension(e.extensionId, 'reject', e.rowVersion)}>{t.capa_at_extension_reject}</Button>
                      </span>
                    ) : null}
                  </div>
                  <div className="mt-1 break-words st-mute">{e.reason}</div>
                </li>
              ))}
            </ul>
          )}
          {isPendingDecision(extensions.data) && canApprove ? (
            <Field label={t.capa_ws_reason}><TextInput value={extNote} onChange={(e) => setExtNote(e.target.value)} maxLength={1000} /></Field>
          ) : null}
          {canManage ? (
            <div className="mt-2 grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-3">
              <Field label={t.capa_at_extension_date}><TextInput type="date" value={extDate} onChange={(e) => setExtDate(e.target.value)} /></Field>
              <Field label={t.capa_at_extension_reason}><TextInput value={extReason} onChange={(e) => setExtReason(e.target.value)} maxLength={1000} /></Field>
              <div className="flex items-end"><Button type="button" disabled={mutation.busy || extReason.trim().length < 5} onClick={() => void requestExtension()}>{t.capa_at_extension}</Button></div>
            </div>
          ) : null}
        </div>
      ) : null}

      <div>
        <h4 className="text-xs font-semibold st-mute">{t.capa_at_history}</h4>
        {history.error && !history.data ? <ErrorBox error={history.error} onRetry={history.refresh} /> : null}
        <ul className="mt-1 flex flex-col gap-1 text-xs">
          {(history.data ?? []).map((h) => (
            <li key={h.historyId} className="break-words rounded border border-[var(--border)] p-1.5">
              <span className="font-semibold">{humanize(h.action)}</span> · {h.actorName ?? h.actorMembershipId.slice(0, 8)} · {formatDateTime(h.occurredAtUtc, lang)}
              {h.reason ? <div className="st-mute">{h.reason}</div> : null}
            </li>
          ))}
        </ul>
      </div>
    </div>
  );
}

function isPendingDecision(rows: CapaDeadlineExtensionView[] | null): boolean {
  return (rows ?? []).some((r) => r.status === 'Pending');
}
