// Module 08: controlled CAPA workspace shell with lifecycle actions and tabs
// for each distinct fact domain (problem/scope, sources, risk, containment,
// investigation, evidence, RCA, causes, actions, effectiveness, closure).
import { useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { formatDateOnly, formatDateTime } from '../../i18n/format';
import {
  Button, ErrorBox, Field, MutationStatus, Page, Section, Select,
  Skeleton, TextArea, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import type {
  CapaCollaborationLinkView, CapaDetail, CapaStatusHistoryView, MemberOption,
} from './types';
import {
  PRIORITIES, actionStatusLabel, capaStatusLabel, humanize, riskLabel, toneFor,
} from './shared';
import { CapaProblemSection, CapaScopeImpactSection } from './CapaScopeSections';
import { CapaSourcesSection } from './CapaSourcesSection';
import { CapaContainmentSection, CapaRiskSection } from './CapaRiskContainment';
import { CapaInvestigationPanel } from './CapaInvestigationPanel';
import { CapaEvidencePanel } from './CapaEvidencePanel';
import { CapaRcaPanel } from './CapaRcaPanel';
import { CapaRootCausePanel } from './CapaRootCausePanel';
import { CapaActionPanel } from './CapaActionPanel';
import { CapaClosurePanel, CapaEffectivenessPanel } from './CapaEffectivenessClosure';

type TabKey = 'summary' | 'scope' | 'sources' | 'risk' | 'containment' | 'investigation' | 'evidence'
  | 'rca' | 'causes' | 'actions' | 'effectiveness' | 'closure' | 'history' | 'collab';

const TABS: { key: TabKey; keyName: string }[] = [
  { key: 'summary', keyName: 'capa_ws_summary' },
  { key: 'scope', keyName: 'capa_ws_scope' },
  { key: 'sources', keyName: 'capa_ws_sources' },
  { key: 'risk', keyName: 'capa_ws_risk' },
  { key: 'containment', keyName: 'capa_ws_containment' },
  { key: 'investigation', keyName: 'capa_ws_investigation' },
  { key: 'evidence', keyName: 'capa_ws_evidence' },
  { key: 'rca', keyName: 'capa_ws_rca' },
  { key: 'causes', keyName: 'capa_an_causes' },
  { key: 'actions', keyName: 'capa_ws_actions' },
  { key: 'effectiveness', keyName: 'capa_ws_effectiveness' },
  { key: 'closure', keyName: 'capa_ws_closure' },
  { key: 'history', keyName: 'capa_ws_history' },
  { key: 'collab', keyName: 'capa_ws_collab' },
];

export function CapaWorkspace({
  orgId, capaId, can, members, onBack, onMutated,
}: {
  orgId: string; capaId: string; can: (p: string) => boolean; members: MemberOption[];
  onBack: () => void; onMutated: () => void;
}) {
  const { t, lang } = useLang();
  const [tab, setTab] = useState<TabKey>('summary');
  const detail = useApi<CapaDetail>(`/orgs/${orgId}/capa/${capaId}`);
  const data = detail.data;
  const open = Boolean(data && !['Closed', 'Rejected', 'Cancelled'].includes(data.status));
  function refreshDetail() {
    detail.refresh();
    onMutated();
  }
  const label = (keyName: string) => (t as unknown as Record<string, string>)[keyName] ?? humanize(keyName);
  return (
    <Page title={data ? `${data.reference} — ${data.title}` : t.capa_ws_summary}
      eyebrow={t.capa_eyebrow}
      description={data ? `${data.classificationName} · ${capaStatusLabel(t, data.status)} · ${data.ownerName ?? '—'}` : undefined}
      actions={(
        <div className="flex flex-wrap gap-2">
          <Button type="button" onClick={onBack}>{t.capa_ws_back}</Button>
          <Button type="button" onClick={() => { detail.refresh(); }}>{t.capa_refresh}</Button>
        </div>
      )}>
      {detail.error && !data ? <ErrorBox error={detail.error} onRetry={detail.refresh} /> : null}
      {detail.loading && !data ? <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4"><Skeleton lines={6} /></div> : null}
      {data ? (
        <>
          <div className="mb-4 min-w-0 overflow-x-auto">
            <div role="tablist" aria-label={t.capa_title}
              className="inline-flex min-w-full gap-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1">
              {TABS.map((item) => {
                const selected = tab === item.key;
                return (
                  <button key={item.key} type="button" role="tab" id={`capa-tab-${item.key}`}
                    aria-selected={selected} aria-controls={`capa-panel-${item.key}`}
                    onClick={() => setTab(item.key)}
                    className={`inline-flex min-h-[44px] items-center justify-center whitespace-nowrap rounded-[var(--r-sm)] px-3 py-2 text-sm font-semibold focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] ${selected ? 'bg-[var(--accent)] text-[var(--on-accent)]' : 'text-[var(--ink)] hover:bg-[var(--bg)]'}`}>
                    {label(item.keyName)}
                  </button>
                );
              })}
            </div>
          </div>
          <div id={`capa-panel-${tab}`} role="tabpanel" aria-labelledby={`capa-tab-${tab}`} className="min-w-0">
            {tab === 'summary' ? <SummaryTab key={`${data.capaId}:${data.updatedAtUtc}`} orgId={orgId} data={data} can={can} open={open} members={members} onChanged={refreshDetail} /> : null}
            {tab === 'scope' ? <CapaProblemSection orgId={orgId} capa={data} can={can} open={open} onChanged={refreshDetail} /> : null}
            {tab === 'scope' ? <CapaScopeImpactSection orgId={orgId} capa={data} can={can} open={open} onChanged={refreshDetail} /> : null}
            {tab === 'sources' ? <CapaSourcesSection orgId={orgId} capaId={capaId} can={can} open={open} onChanged={refreshDetail} /> : null}
            {tab === 'risk' ? <CapaRiskSection orgId={orgId} capaId={capaId} can={can} open={open} onChanged={refreshDetail} /> : null}
            {tab === 'containment' ? <CapaContainmentSection orgId={orgId} capaId={capaId} can={can} open={open} members={members} onChanged={refreshDetail} /> : null}
            {tab === 'investigation' ? <CapaInvestigationPanel orgId={orgId} capaId={capaId} can={can} open={open} members={members} onChanged={refreshDetail} /> : null}
            {tab === 'evidence' ? <CapaEvidencePanel orgId={orgId} capaId={capaId} can={can} open={open} onChanged={refreshDetail} /> : null}
            {tab === 'rca' ? <CapaRcaPanel orgId={orgId} capaId={capaId} can={can} open={open} onChanged={refreshDetail} /> : null}
            {tab === 'causes' ? <CapaRootCausePanel orgId={orgId} capaId={capaId} capaStatus={data.status} can={can} open={open} onChanged={refreshDetail} /> : null}
            {tab === 'actions' ? <CapaActionPanel orgId={orgId} capaId={capaId} can={can} open={open} members={members} onChanged={refreshDetail} /> : null}
            {tab === 'effectiveness' ? <CapaEffectivenessPanel orgId={orgId} capaId={capaId} can={can} open={open} members={members} onChanged={refreshDetail} /> : null}
            {tab === 'closure' ? <CapaClosurePanel orgId={orgId} capaId={capaId} capaStatus={data.status} can={can} open={open} members={members} onChanged={refreshDetail} /> : null}
            {tab === 'history' ? <HistoryTab orgId={orgId} capaId={capaId} /> : null}
            {tab === 'collab' ? <CollaborationTab orgId={orgId} capaId={capaId} data={data} can={can} members={members} onChanged={refreshDetail} /> : null}
          </div>
          <p className="mt-4 text-xs st-faint">{t.capa_ws_summary}: {formatDateTime(data.updatedAtUtc, lang)}</p>
        </>
      ) : null}
    </Page>
  );
}

function SummaryTab({
  orgId, data, can, open, members, onChanged,
}: {
  orgId: string; data: CapaDetail; can: (p: string) => boolean; open: boolean;
  members: MemberOption[]; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [reason, setReason] = useState('');
  const [assignOwner, setAssignOwner] = useState(data.ownerMembershipId ?? '');
  const [assignManager, setAssignManager] = useState(data.responsibleManagerMembershipId ?? '');
  const [assignPriority, setAssignPriority] = useState(data.priority);
  const [assignReason, setAssignReason] = useState('');
  const cards: [string, string][] = [
    [t.capa_ws_status, capaStatusLabel(t, data.status)],
    [t.capa_ws_class, data.classificationName],
    [t.capa_ws_owner, data.ownerName ?? '—'],
    [t.capa_ws_manager, data.responsibleManagerName ?? '—'],
    [t.capa_ws_priority, data.priority],
    [t.capa_ws_risk_now, data.currentRiskCategory ? riskLabel(t, data.currentRiskCategory) : '—'],
    [t.capa_ws_target, data.targetCompletionDate ? formatDateOnly(data.targetCompletionDate, lang) : '—'],
    [t.capa_ws_case, data.caseNumber ?? data.caseId ?? '—'],
    [t.capa_p_what, data.problemStatementApproved ? t.capa_yes : t.capa_no],
    [t.capa_ws_sources, String(data.sourceCount)],
    [t.capa_ws_containment, String(data.containmentCount)],
    [t.capa_ws_evidence, String(data.evidenceCount)],
    [t.capa_ws_findings, String(data.findingCount)],
    [t.capa_rc_propose, String(data.rootCauseCount)],
    [t.capa_ws_actions, `${data.actionCount} (${data.openActionCount})`],
    [t.capa_ws_effectiveness, `${data.effectivenessPlanCount} / ${data.effectivenessCheckCount}`],
    [t.capa_src_related, String(data.relatedIncidentCount)],
    [t.capa_ws_history, String(data.statusHistoryCount)],
  ];
  async function run(path: string, body: unknown) {
    await mutation.run(() => api(`/orgs/${orgId}/capa/${data.capaId}/${path}`, {
      method: 'POST', body: JSON.stringify(body),
    }), () => { onChanged(); setReason(''); setAssignReason(''); });
  }
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <Section title={t.capa_ws_summary}>
        <div className="grid min-w-0 grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-4">
          {cards.map(([k, v], i) => (
            <div key={`${i}-${k}`} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3">
              <div className="text-xs break-words st-mute">{k}</div>
              <div className="mt-1 break-words text-sm font-semibold">{v}</div>
            </div>
          ))}
        </div>
        <p className="mt-3 text-xs break-words st-mute">{t.capa_cm_priority_reason}: {data.priorityReason || '—'}</p>
        {data.closedAtUtc ? <p className="mt-1 text-xs st-mute">{t.capa_status_Closed}: {formatDateTime(data.closedAtUtc, lang)} · {t.capa_ov_reopened}: {data.reopenedCount}</p> : null}
      </Section>

      <Section title={t.capa_ws_lifecycle}>
        <div className="flex flex-col gap-3">
          <Field label={t.capa_ws_reason}><TextArea value={reason} onChange={(e) => setReason(e.target.value)} rows={2} maxLength={2000} /></Field>
          <div className="flex flex-wrap gap-2">
            {can('capa.manage') && data.status === 'Draft' ? (
              <Button type="button" disabled={mutation.busy}
                onClick={() => void run(`submit?expectedRowVersion=${encodeURIComponent(data.rowVersion)}`, {})}>{t.capa_ws_submit}</Button>
            ) : null}
            {can('capa.review') && data.status === 'Submitted' ? (
              <Button type="button" disabled={mutation.busy}
                onClick={() => void run('start-review', { reason: reason.trim() || null, note: null, expectedRowVersion: data.rowVersion })}>{t.capa_ws_start_review}</Button>
            ) : null}
            {can('capa.review') && ['Submitted', 'UnderInitialReview'].includes(data.status) ? (
              <Button type="button" disabled={mutation.busy || reason.trim().length < 3}
                onClick={() => void run('reject', { reason: reason.trim(), note: null, expectedRowVersion: data.rowVersion })}>{t.capa_ws_reject}</Button>
            ) : null}
            {can('capa.manage') && open ? (
              <Button type="button" disabled={mutation.busy || reason.trim().length < 3}
                onClick={() => void run('cancel', { reason: reason.trim(), note: null, expectedRowVersion: data.rowVersion })}>{t.capa_ws_cancel}</Button>
            ) : null}
          </div>
          {can('capa.manage') && open ? (
            <div className="mt-2 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
              <h3 className="text-sm font-semibold">{t.capa_ws_assign}</h3>
              <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
                <Field label={t.capa_ws_owner}>
                  <Select value={assignOwner} onChange={(e) => setAssignOwner(e.target.value)}>
                    <option value="">—</option>
                    {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                  </Select>
                </Field>
                <Field label={t.capa_ws_manager}>
                  <Select value={assignManager} onChange={(e) => setAssignManager(e.target.value)}>
                    <option value="">—</option>
                    {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                  </Select>
                </Field>
                <Field label={t.capa_ws_priority}>
                  <Select value={assignPriority} onChange={(e) => setAssignPriority(e.target.value)}>
                    {PRIORITIES.map((p) => <option key={p} value={p}>{p}</option>)}
                  </Select>
                </Field>
                <Field label={t.capa_ws_reason}><TextInput value={assignReason} onChange={(e) => setAssignReason(e.target.value)} maxLength={1000} /></Field>
              </div>
              <div><Button type="button" disabled={mutation.busy || assignReason.trim().length < 3}
                onClick={() => void run('assign', {
                  ownerMembershipId: assignOwner || null, responsibleManagerMembershipId: assignManager || null,
                  priority: assignPriority, reason: assignReason.trim(), expectedRowVersion: data.rowVersion,
                })}>{t.capa_ws_assign}</Button></div>
            </div>
          ) : null}
        </div>
      </Section>
    </div>
  );
}

function HistoryTab({ orgId, capaId }: { orgId: string; capaId: string }) {
  const { t, lang } = useLang();
  const rows = useApi<CapaStatusHistoryView[]>(`/orgs/${orgId}/capa/${capaId}/history`);
  if (rows.error && !rows.data) return <ErrorBox error={rows.error} onRetry={rows.refresh} />;
  if (rows.loading && !rows.data) return <Skeleton lines={4} />;
  return (
    <Section title={t.capa_hi_title}>
      {rows.data && rows.data.length === 0 ? <p className="text-sm st-mute">{t.capa_hi_none}</p> : null}
      <ul className="flex flex-col gap-2">
        {(rows.data ?? []).map((h) => (
          <li key={h.historyId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5 text-sm">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="font-semibold">{h.fromStatus ? capaStatusLabel(t, h.fromStatus) : '—'} → {capaStatusLabel(t, h.toStatus)}</span>
              <span className="text-xs st-mute">{h.actorName ?? h.actorMembershipId.slice(0, 8)} · {formatDateTime(h.occurredAtUtc, lang)}</span>
            </div>
            <p className="mt-1 break-words text-xs st-mute">{h.reason}</p>
          </li>
        ))}
      </ul>
    </Section>
  );
}

function CollaborationTab({
  orgId, capaId, data, can, members, onChanged,
}: {
  orgId: string; capaId: string; data: CapaDetail; can: (p: string) => boolean;
  members: MemberOption[]; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const links = useApi<CapaCollaborationLinkView[]>(`/orgs/${orgId}/capa/${capaId}/collaboration`);
  const mutation = useMutation();
  const [title, setTitle] = useState('');
  const [participantIds, setParticipantIds] = useState<string[]>([]);
  const [activeLink, setActiveLink] = useState<CapaCollaborationLinkView | null>(null);
  const [message, setMessage] = useState('');
  const conversation = useApi<{
    conversationId: string; caseId: string; title: string; status: string; canWrite: boolean;
  }>(activeLink ? `/orgs/${orgId}/capa/${capaId}/collaboration/${activeLink.linkId}` : null);
  const messages = useApi<{ items: { messageId: string; body: string; authorDisplayName?: string | null; authorSide: string; sequence: number; createdAtUtc: string }[] }>(
    conversation.data ? `/orgs/${orgId}/cases/${conversation.data.caseId}/collaboration/conversations/${conversation.data.conversationId}/messages` : null);
  async function createConversation() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capaId}/collaboration`, {
      method: 'POST', body: JSON.stringify({ title: title.trim(), participantMembershipIds: participantIds }),
    }), () => { links.refresh(); onChanged(); setTitle(''); setParticipantIds([]); });
  }
  async function send() {
    if (!activeLink) return;
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capaId}/collaboration/${activeLink.linkId}/messages`, {
      method: 'POST', body: JSON.stringify({ body: message.trim(), parentMessageId: null, clientMessageId: null }),
    }), () => { messages.refresh(); setMessage(''); });
  }
  function toggleParticipant(id: string) {
    setParticipantIds((prev) => prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]);
  }
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <Section title={t.capa_ws_collab} hint={t.capa_co_note}>
        {links.data && links.data.length === 0 ? <p className="text-sm st-mute">{t.capa_co_none}</p> : null}
        <ul className="flex flex-col gap-2">
          {(links.data ?? []).map((l) => (
            <li key={l.linkId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5 text-sm">
              <div className="min-w-0">
                <div className="break-words font-semibold">{t.capa_co_title} · {l.conversationId.slice(0, 8)}</div>
                <div className="text-xs st-mute">{l.createdAtUtc ? formatDateTime(l.createdAtUtc, lang) : ''}</div>
              </div>
              <Button type="button" onClick={() => setActiveLink(l)}>{t.capa_co_open}</Button>
            </li>
          ))}
        </ul>
        {can('capa.manage') && data.status !== 'Closed' && data.status !== 'Cancelled' && data.status !== 'Rejected' ? (
          data.caseId ? (
            <div className="mt-3 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
              <h3 className="text-sm font-semibold">{t.capa_co_add}</h3>
              <Field label={t.capa_co_title}><TextInput value={title} onChange={(e) => setTitle(e.target.value)} maxLength={120} /></Field>
              <div>
                <div className="mb-1 text-xs font-semibold">{t.capa_co_participants}</div>
                <div className="grid max-h-44 grid-cols-1 gap-1 overflow-y-auto rounded border border-[var(--border)] p-2 sm:grid-cols-2">
                  {members.map((m) => (
                    <label key={m.membershipId} className="flex min-h-[44px] items-center gap-2 text-sm">
                      <input type="checkbox" className="h-5 w-5" checked={participantIds.includes(m.membershipId)}
                        onChange={() => toggleParticipant(m.membershipId)} />
                      <span className="break-words">{m.userName}</span>
                    </label>
                  ))}
                </div>
              </div>
              <div><Button type="button" disabled={mutation.busy || title.trim().length < 3} onClick={() => void createConversation()}>{t.capa_co_create}</Button></div>
            </div>
          ) : <p className="mt-2 text-xs st-mute">{t.capa_co_note}</p>
        ) : null}
      </Section>
      {activeLink ? (
        <Section title={t.capa_co_messages}>
          {conversation.error ? <ErrorBox error={conversation.error} onRetry={conversation.refresh} /> : null}
          {conversation.loading ? <Skeleton lines={3} /> : null}
          {conversation.data ? <p className="text-xs st-mute">{conversation.data.title} · {conversation.data.status}</p> : null}
          {messages.error ? <ErrorBox error={messages.error} onRetry={messages.refresh} /> : null}
          <ul className="mt-2 flex flex-col gap-2">
            {(messages.data?.items ?? []).map((m) => (
              <li key={m.messageId} className="min-w-0 rounded border border-[var(--border)] bg-[var(--bg)] p-2 text-sm">
                <div className="text-xs st-mute">{m.authorDisplayName ?? m.authorSide} · {formatDateTime(m.createdAtUtc, lang)}</div>
                <div className="mt-1 break-words">{m.body}</div>
              </li>
            ))}
          </ul>
          {conversation.data?.canWrite ? (
            <div className="mt-3 flex flex-col gap-2 border-t border-[var(--border)] pt-3">
              <Field label={t.capa_co_message}><TextArea value={message} onChange={(e) => setMessage(e.target.value)} rows={2} maxLength={4000} /></Field>
              <div><Button type="button" disabled={mutation.busy || message.trim().length === 0} onClick={() => void send()}>{t.capa_co_send}</Button></div>
            </div>
          ) : null}
        </Section>
      ) : null}
    </div>
  );
}

export { actionStatusLabel, toneFor };
