// Feature 39: clinic collaboration workspace. Case-centered discussions,
// file exchange, revision requests, image annotations, approvals, history and
// participants over the existing review/ticket/approval/asset engines. Every
// value renders from an authorized portal endpoint; live SSE hints only
// trigger an authorized REST refresh. No production/prescription state is
// written here.

import { useCallback, useEffect, useMemo, useRef, useState, type FormEvent, type MouseEvent } from 'react';
import { useSearchParams } from 'react-router';
import { api, ApiError, apiDownload } from '../api/client';
import { useCaseTrackingStream } from '../components/useCaseTrackingStream';
import { resolvePortalCanApprove } from './portalApprovalAccess';
import { Button, Empty, ErrorBox, Field, Pill, SecondaryButton, Section, Select, Skeleton, StatusText, TextInput } from '../components/ui';
import { useApi } from '../components/useApi';
import { formatCount, formatDateTime } from '../i18n/format';
import { tmLabel, tx, useLang } from '../i18n/lang';
import type { Dict } from '../i18n/strings';

type Tab = 'discussions' | 'files' | 'requests' | 'annotations' | 'approvals' | 'history';

interface CollabSessionSummary {
  sessionId: string; caseId: string; caseNumber: string; assetId: string; assetVersion: number;
  assetFileName: string; title: string; status: string; openItemCount: number; resolvedItemCount: number;
  participantCount: number; myRole: string; myStatus: string; lastActivityAtUtc?: string | null;
  createdByMembershipId: string; createdAtUtc: string; closedAtUtc?: string | null;
}

interface CollabParticipant { isMine: boolean; side: string; role: string; status: string; joinedAtUtc?: string | null }

interface CollabComment {
  commentId: string; itemId: string; isMine: boolean; side: string; body: string;
  parentCommentId?: string | null; createdAtUtc: string; editedAtUtc?: string | null;
}

interface CollabItemSummary {
  itemId: string; category: string; title: string; body: string; status: string; tooth?: string | null;
  anchor?: unknown | null; hasAssignee: boolean; isAssignedToMe: boolean; assigneeSide?: string | null;
  commentCount: number; isMine: boolean; createdAtUtc: string; updatedAtUtc: string;
  resolvedAtUtc?: string | null; resolutionNote?: string | null;
}

interface CollabItemDetails {
  item: CollabItemSummary; comments: CollabComment[];
  assignments: { assignmentId: string; isMine: boolean; side: string; assignedAtUtc: string; endedAtUtc?: string | null; note?: string | null }[];
  evidence: unknown[];
}

interface CollabSessionDetails {
  sessionId: string; caseId: string; caseNumber: string; assetId: string; assetVersion: number;
  assetFileName: string; title: string; scope: string; status: string; myRole: string; myStatus: string;
  createdAtUtc: string; closedAtUtc?: string | null;
  participants: CollabParticipant[]; items: CollabItemSummary[];
  activity: { activityId: string; itemId?: string | null; isMine: boolean; side: string; action: string; createdAtUtc: string }[];
  newerVersion?: { assetId: string; version: number; fileName: string; createdAtUtc: string } | null;
}

interface CollabTicket {
  ticketId: string; caseId: string; caseNumber: string; category: string; priority: string;
  title: string; description?: string | null; status: string; statusNote?: string | null;
  shipmentId?: string | null; dueDate?: string | null; overdue: boolean; isMine: boolean;
  ownerSide: string; createdAtUtc: string; firstResponseAtUtc?: string | null;
  resolvedAtUtc?: string | null; closedAtUtc?: string | null; canRespond: boolean;
}

interface CollabAnnotation {
  annotationId: string; sessionId: string; caseId: string; assetId: string; assetVersion: number;
  x: number; y: number; body: string; status: string; isMine: boolean; side: string;
  createdAtUtc: string; updatedAtUtc: string; resolvedAtUtc?: string | null;
  resolutionNote?: string | null; canResolve: boolean;
}

interface CollabApproval {
  approvalId: string; caseId: string; assetId: string; assetVersion: number; fileName: string;
  decision: string; reason: string; isMine: boolean; side: string; createdAtUtc: string;
}

interface CollabFile {
  assetId: string; fileName: string; contentType: string; sizeBytes: number; createdAtUtc: string; origin: string;
}

interface CollabHistoryItem {
  id: string; kind: string; titleKey: string; occurredAtUtc: string;
  isMine: boolean; side: string; detail?: string | null; relatedId?: string | null;
}

interface PortalFile { assetId: string; fileName: string; contentType: string; sizeBytes: number; createdAtUtc: string }

function label(t: Dict, key: string): string {
  return (t as unknown as Record<string, string>)[key] ?? key;
}

function sideLabel(t: Dict, side: string, isMine: boolean): string {
  if (isMine) return t.collabYou;
  return side === 'Clinic' ? t.collabClinic : t.collabLab;
}

function statusTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (status === 'Resolved' || status === 'Approved' || status === 'Closed' || status === 'Joined') return 'ok';
  if (status === 'Rejected' || status === 'Dismissed' || status === 'Cancelled') return 'err';
  if (status === 'WaitingOnClinic' || status === 'InDiscussion' || status === 'Open') return 'warn';
  return 'info';
}

/** A 403 from a portal collaboration endpoint is a permission denial (closed
 *  account, missing portal.approve), never a generic fetch failure. Callers
 *  render the denied copy (role=status) instead of an ErrorBox. */
function isForbidden(error: unknown): boolean {
  return error instanceof ApiError && error.problem.status === 403;
}

export function PortalCollaborationSection({
  caseId, canWrite, refreshKey, onChanged,
}: {
  caseId: string; canWrite: boolean; refreshKey: number; onChanged?: () => void;
}) {
  const { t } = useLang();
  const [searchParams] = useSearchParams();
  const initialTab = searchParams.get('tab');
  const [tab, setTab] = useState<Tab>(
    initialTab === 'files' || initialTab === 'requests' || initialTab === 'annotations'
      || initialTab === 'approvals' || initialTab === 'history'
      ? initialTab
      : 'discussions',
  );
  const [pulse, setPulse] = useState(false);
  const [globalError, setGlobalError] = useState<unknown>(null);

  const sessions = useApi<CollabSessionSummary[]>(caseId ? `/portal/cases/${caseId}/collaboration/sessions` : null);
  const tickets = useApi<{ items: CollabTicket[]; total: number }>(caseId ? `/portal/cases/${caseId}/collaboration/tickets?page=1&pageSize=50` : null);
  const approvals = useApi<{ items: CollabApproval[]; pinnedApprovalId?: string | null; canApprove?: boolean; permissions?: string[] }>(caseId ? `/portal/cases/${caseId}/collaboration/approvals` : null);
  const sharedFiles = useApi<CollabFile[]>(caseId ? `/portal/cases/${caseId}/collaboration/files` : null);
  const history = useApi<CollabHistoryItem[]>(caseId ? `/portal/cases/${caseId}/collaboration/history?take=50` : null);
  const participants = useApi<CollabParticipant[]>(caseId ? `/portal/cases/${caseId}/collaboration/participants` : null);
  const portalFiles = useApi<PortalFile[]>(caseId ? `/portal/cases/${caseId}/files` : null);

  const refreshAll = useCallback(() => {
    sessions.refresh(); tickets.refresh(); approvals.refresh();
    sharedFiles.refresh(); history.refresh(); participants.refresh(); portalFiles.refresh();
    onChanged?.();
    setPulse(true);
    window.setTimeout(() => setPulse(false), 1200);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [caseId]);

  const [streamRetry, setStreamRetry] = useState(0);

  function retryStream() {
    setStreamRetry((n) => n + 1);
    refreshAll();
  }

  useEffect(() => {
    if (refreshKey > 0) refreshAll();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [refreshKey]);

  const onSignal = useCallback(() => refreshAll(), [refreshAll]);
  const streamState = useCaseTrackingStream(caseId || null, onSignal, streamRetry);
  const liveKey = streamState === 'live' ? t.collabConnectionLive : streamState === 'connecting' ? t.collabConnectionConnecting : t.collabConnectionOffline;

  const openSessionCount = (sessions.data ?? []).filter((s) => s.status === 'Open').length;
  const waitingCount = (tickets.data?.items ?? []).filter((x) => x.status === 'WaitingOnClinic').length;
  // Server canApprove (permissions array) ANDs the case-level write gate; while
  // the projection is loading the form stays hidden.
  const canApprove = resolvePortalCanApprove(approvals.data, canWrite);

  const tabs: { code: Tab; label: string }[] = [
    { code: 'discussions', label: t.collabTabDiscussions },
    { code: 'files', label: t.collabTabFiles },
    { code: 'requests', label: t.collabTabRequests },
    { code: 'annotations', label: t.collabTabAnnotations },
    { code: 'approvals', label: t.collabTabApprovals },
    { code: 'history', label: t.collabTabHistory },
  ];

  return (
    <div className="min-w-0 pb-[max(0px,env(safe-area-inset-bottom))]">
    <Section
      title={t.collabTitle}
      hint={t.collabEyebrow}
      action={
        <div className="flex flex-wrap items-center gap-2">
          {pulse ? <Pill tone="info">{t.trkUpdatesNew}</Pill> : null}
          <span
            aria-live="polite"
            className={`inline-flex min-h-[32px] items-center gap-1.5 rounded-[var(--r-pill)] px-2.5 text-xs font-semibold ${
              streamState === 'live'
                ? 'bg-[var(--ok-soft)] text-[var(--ok)]'
                : streamState === 'connecting'
                  ? 'bg-[var(--info-soft)] text-[var(--info)]'
                  : 'bg-[var(--bg)] text-[var(--ink-2)]'
            }`}
          >
            <span
              aria-hidden
              className={`inline-block h-1.5 w-1.5 rounded-full bg-current ${
                streamState === 'live' ? 'motion-safe:animate-pulse' : ''
              }`}
            />
            {liveKey}
          </span>
          {streamState === 'offline' ? (
            <button
              type="button"
              onClick={retryStream}
              className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--warn)] bg-[var(--warn-soft)] px-3 text-xs font-semibold text-[var(--warn)] transition-colors hover:brightness-95"
            >
              {t.retry}
            </button>
          ) : null}
          <button
            type="button"
            onClick={refreshAll}
            className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm font-medium shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] hover:text-[var(--accent-ink)]"
          >
            {t.collabRefresh}
          </button>
        </div>
      }
    >
      <p className="mb-3 text-xs st-mute">{t.collabHint} {t.collabInternalNote}</p>
      {streamState === 'offline' ? (
        <div
          role="status"
          className="mb-3 flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--warn)] bg-[var(--warn-soft)] px-3 py-2"
        >
          <p className="min-w-0 flex-1 text-xs text-[var(--warn)]">{t.trkLiveOfflineHint}</p>
          <button
            type="button"
            onClick={retryStream}
            className="inline-flex min-h-[44px] shrink-0 items-center rounded-[var(--r-sm)] border border-[var(--warn)] bg-[var(--surface)] px-3 text-xs font-semibold text-[var(--warn)] transition-colors hover:brightness-95"
          >
            {t.retry}
          </button>
        </div>
      ) : null}
      <div className="mb-3 flex flex-wrap items-center gap-2" role="status" aria-label={t.collabPending}>
        <Pill tone={openSessionCount > 0 ? 'warn' : 'mute'}>{tx(t.collabPendingOpen, { n: openSessionCount })}</Pill>
        <Pill tone={waitingCount > 0 ? 'warn' : 'mute'}>{tx(t.collabPendingWaiting, { n: waitingCount })}</Pill>
      </div>
      {globalError ? <div className="mb-2"><ErrorBox error={globalError} /></div> : null}
      <div className="-mx-1 mb-3 flex gap-1.5 overflow-x-auto px-1 pb-1" role="tablist" aria-label={t.collabTitle}>
        {tabs.map((x) => (
          <button
            key={x.code}
            type="button"
            role="tab"
            aria-selected={tab === x.code}
            onClick={() => setTab(x.code)}
            className={`min-h-[44px] shrink-0 rounded-full border px-3 text-xs font-semibold transition-colors ${
              tab === x.code
                ? 'border-[var(--accent)] bg-[var(--accent-soft)] st-ink'
                : 'border-[var(--border)] bg-[var(--surface)] st-mute hover:border-[var(--accent)]'
            }`}
          >
            {x.label}
          </button>
        ))}
      </div>
      {tab === 'discussions' ? (
        <DiscussionsTab
          caseId={caseId} canWrite={canWrite} sessions={sessions.data ?? []}
          sessionsLoading={sessions.loading} sessionsError={sessions.error}
          portalFiles={portalFiles.data ?? []} onRefresh={refreshAll} onError={setGlobalError}
        />
      ) : null}
      {tab === 'files' ? (
        <FilesTab
          files={sharedFiles.data ?? []} loading={sharedFiles.loading} error={sharedFiles.error}
          onRetry={sharedFiles.refresh} caseId={caseId}
        />
      ) : null}
      {tab === 'requests' ? (
        <RequestsTab
          tickets={tickets.data?.items ?? []} loading={tickets.loading} error={tickets.error}
          onRetry={tickets.refresh} caseId={caseId} canWrite={canWrite} onRefresh={refreshAll}
        />
      ) : null}
      {tab === 'annotations' ? (
        <AnnotationsTab
          caseId={caseId} canWrite={canWrite} sessions={sessions.data ?? []} onRefresh={refreshAll}
        />
      ) : null}
      {tab === 'approvals' ? (
        <ApprovalsTab
          approvals={approvals.data?.items ?? []} pinnedId={approvals.data?.pinnedApprovalId ?? null}
          loading={approvals.loading} error={approvals.error} onRetry={approvals.refresh}
          caseId={caseId} canWrite={canWrite} canApprove={canApprove} portalFiles={portalFiles.data ?? []} onRefresh={refreshAll}
        />
      ) : null}
      {tab === 'history' ? (
        <HistoryTab items={history.data ?? []} loading={history.loading} error={history.error} onRetry={history.refresh} />
      ) : null}
      <ParticipantsRow participants={participants.data ?? []} />
    </Section>
    </div>
  );
}

function ParticipantsRow({ participants }: { participants: CollabParticipant[] }) {
  const { t } = useLang();
  if (participants.length === 0) return null;
  return (
    <div className="mt-4 border-t border-[var(--border)] pt-3">
      <p className="mb-2 text-xs font-bold">{t.collabParticipants} ({participants.length})</p>
      <ul className="flex flex-wrap gap-1.5">
        {participants.map((p, i) => (
          <li key={`${p.side}-${p.role}-${p.status}-${i}`}>
            <Pill tone={p.isMine ? 'info' : 'mute'}>
              {sideLabel(t, p.side, p.isMine)} · <StatusText code={p.status} />
            </Pill>
          </li>
        ))}
      </ul>
    </div>
  );
}

// ---------------- Discussions ----------------

function DiscussionsTab({
  caseId, canWrite, sessions, sessionsLoading, sessionsError, portalFiles, onRefresh, onError,
}: {
  caseId: string; canWrite: boolean; sessions: CollabSessionSummary[];
  sessionsLoading: boolean; sessionsError: unknown; portalFiles: PortalFile[];
  onRefresh: () => void; onError: (e: unknown) => void;
}) {
  const { t, lang } = useLang();
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [showNew, setShowNew] = useState(false);
  const selected = sessions.find((s) => s.sessionId === selectedId) ?? sessions[0] ?? null;
  const effectiveId = selected?.sessionId ?? null;

  useEffect(() => {
    if (!selectedId && sessions.length > 0) setSelectedId(sessions[0].sessionId);
    if (selectedId && !sessions.some((s) => s.sessionId === selectedId)) {
      setSelectedId(sessions.length > 0 ? sessions[0].sessionId : null);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [sessions]);

  return (
    <div className="grid gap-3 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.6fr)]">
      <div>
        <div className="mb-2 flex items-center justify-between gap-2">
          <p className="text-xs font-bold">{t.collabTabDiscussions} ({sessions.length})</p>
          {canWrite && portalFiles.length > 0 ? (
            <SecondaryButton type="button" onClick={() => setShowNew((v) => !v)}>{t.collabNewDiscussion}</SecondaryButton>
          ) : null}
        </div>
        {showNew ? (
          <NewSessionForm caseId={caseId} portalFiles={portalFiles} onDone={() => { setShowNew(false); onRefresh(); }} onError={onError} />
        ) : null}
        {sessionsLoading && sessions.length === 0 ? <Skeleton lines={3} /> : null}
        {sessionsError && sessions.length === 0 ? (
          isForbidden(sessionsError) ? (
            <p role="status" className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-xs st-mute">{t.collabNoApprovePermission}</p>
          ) : (
            <ErrorBox error={sessionsError} onRetry={onRefresh} />
          )
        ) : null}
        {sessions.length === 0 && !sessionsLoading && !sessionsError ? <Empty>{t.collabNoSessions}</Empty> : null}
        <ul className="flex flex-col gap-2" role="listbox" aria-label={t.collabTabDiscussions}>
          {sessions.map((s) => (
            <li key={s.sessionId}>
              <button
                type="button"
                role="option"
                aria-selected={effectiveId === s.sessionId}
                onClick={() => setSelectedId(s.sessionId)}
                className={`relative block min-h-[44px] w-full overflow-hidden rounded-[var(--r-md)] border px-3 py-2.5 text-start text-sm transition-colors ${
                  effectiveId === s.sessionId
                    ? 'border-[var(--accent)] bg-[var(--accent-soft)] shadow-[var(--shadow-1)]'
                    : 'border-[var(--border)] bg-[var(--surface)] hover:border-[var(--accent)] hover:bg-[var(--surface-tint)]'
                }`}
              >
                <span
                  aria-hidden
                  className={`absolute inset-y-0 start-0 w-1 ${
                    effectiveId === s.sessionId ? 'bg-[var(--accent)]' : 'bg-transparent'
                  }`}
                />
                <span className="flex items-start justify-between gap-2">
                  <span className="min-w-0 flex-1 truncate font-semibold" dir="auto">{s.title}</span>
                  <Pill tone={s.status === 'Open' ? 'warn' : 'mute'}><StatusText code={s.status} /></Pill>
                </span>
                <span className="tnum mt-0.5 block truncate text-[11px] st-faint">
                  {s.assetFileName} · {t.collabVersion.replace('{v}', String(s.assetVersion))} · {s.myStatus}
                </span>
                <span className="mt-1.5 flex flex-wrap items-center gap-1.5">
                  <Pill tone="info">{tx(t.collabOpenItems, { n: formatCount(s.openItemCount, lang) })}</Pill>
                  {s.lastActivityAtUtc ? (
                    <span className="tnum text-[10px] st-faint">{formatDateTime(s.lastActivityAtUtc, lang)}</span>
                  ) : null}
                </span>
              </button>
            </li>
          ))}
        </ul>
      </div>
      <div>
        {!effectiveId ? (
          <Empty>{t.collabSelectSession}</Empty>
        ) : (
          <SessionDetail key={effectiveId} sessionId={effectiveId} canWrite={canWrite} onRefresh={onRefresh} />
        )}
      </div>
    </div>
  );
}

function NewSessionForm({ caseId, portalFiles, onDone, onError }: {
  caseId: string; portalFiles: PortalFile[]; onDone: () => void; onError: (e: unknown) => void;
}) {
  const { t } = useLang();
  const [assetId, setAssetId] = useState(portalFiles[0]?.assetId ?? '');
  const [title, setTitle] = useState('');
  const [scope, setScope] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (busy || !assetId || title.trim().length < 3) return;
    setBusy(true);
    setError(null);
    try {
      await api(`/portal/cases/${caseId}/collaboration/sessions`, {
        method: 'POST',
        body: JSON.stringify({ assetId, title: title.trim(), scope: scope.trim() || null, invitedMembershipIds: [] }),
      });
      setTitle('');
      setScope('');
      onDone();
    } catch (err) {
      setError(err);
      onError(err);
    } finally {
      setBusy(false);
    }
  }

  const titleTooShort = title.length > 0 && title.trim().length < 3;

  return (
    <form onSubmit={submit} className="mb-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
      <div className="mb-2 flex items-center justify-between gap-2">
        <p className="text-xs font-bold">{t.collabNewDiscussion}</p>
        <button
          type="button"
          onClick={onDone}
          className="inline-flex min-h-[44px] items-center px-1 text-xs font-semibold st-mute underline decoration-dotted underline-offset-2"
        >
          {t.cancel}
        </button>
      </div>
      {error ? <div className="mb-2"><ErrorBox error={error} /></div> : null}
      <Field label={t.portalFiles}>
        <Select value={assetId} onChange={(e) => setAssetId(e.target.value)} aria-label={t.portalFiles}>
          {portalFiles.map((f) => <option key={f.assetId} value={f.assetId}>{f.fileName}</option>)}
        </Select>
      </Field>
      <div className="mt-2">
        <Field label={t.collabDiscussionTitle}>
          <TextInput
            value={title}
            onChange={(e) => setTitle(e.target.value)}
            placeholder={t.collabDiscussionTitlePh}
            maxLength={200}
            aria-label={t.collabDiscussionTitle}
            aria-invalid={titleTooShort}
            aria-describedby={titleTooShort ? 'collab-session-title-error' : undefined}
          />
        </Field>
        {titleTooShort ? (
          <p id="collab-session-title-error" role="alert" className="mt-1 text-xs st-warn">{t.reasonTooShort}</p>
        ) : null}
      </div>
      <div className="mt-2">
        <Field label={t.collabDiscussionScope}>
          <TextInput value={scope} onChange={(e) => setScope(e.target.value)} maxLength={2000} aria-label={t.collabDiscussionScope} />
        </Field>
      </div>
      <div className="mt-3">
        <Button type="submit" disabled={busy || title.trim().length < 3 || !assetId}>{busy ? t.collabCreating : t.collabCreate}</Button>
      </div>
    </form>
  );
}

function SessionDetail({ sessionId, canWrite, onRefresh }: { sessionId: string; canWrite: boolean; onRefresh: () => void }) {
  const { t, lang } = useLang();
  const detail = useApi<CollabSessionDetails>(`/portal/collaboration/sessions/${sessionId}`);
  const [itemId, setItemId] = useState<string | null>(null);
  const connectionId = useRef<string>(typeof crypto !== 'undefined' && 'randomUUID' in crypto ? crypto.randomUUID() : `${Date.now()}-${Math.random()}`);

  useEffect(() => {
    if (!detail.data) return;
    if (!itemId || !detail.data.items.some((i) => i.itemId === itemId)) {
      setItemId(detail.data.items[0]?.itemId ?? null);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [detail.data?.sessionId, (detail.data?.items ?? []).length]);

  useEffect(() => {
    if (detail.data?.myStatus !== 'Joined') return;
    let stopped = false;
    async function beat() {
      try {
        await api(`/portal/collaboration/sessions/${sessionId}/presence/heartbeat`, {
          method: 'POST', body: JSON.stringify({ connectionId: connectionId.current }),
        });
      } catch { /* presence is best-effort; REST stays authoritative */ }
    }
    void beat();
    const timer = window.setInterval(() => { if (!stopped) void beat(); }, 30000);
    return () => {
      stopped = true;
      window.clearInterval(timer);
      void api(`/portal/collaboration/sessions/${sessionId}/presence/leave`, {
        method: 'POST', body: JSON.stringify({ connectionId: connectionId.current }),
      }).catch(() => undefined);
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [sessionId, detail.data?.myStatus]);

  async function join() {
    try {
      await api(`/portal/collaboration/sessions/${sessionId}/join`, { method: 'POST' });
      detail.refresh();
      onRefresh();
    } catch (err) {
      detail.refresh();
    }
  }

  if (detail.loading && !detail.data) return <Skeleton lines={5} />;
  if (detail.error && !detail.data) return <ErrorBox error={detail.error} onRetry={detail.refresh} />;
  if (!detail.data) return null;
  const d = detail.data;
  const activeItem = d.items.find((i) => i.itemId === itemId) ?? null;

  return (
    <div className="overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
      <div className="border-b border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:p-4">
        <div className="flex flex-wrap items-start justify-between gap-2">
          <div className="min-w-0 flex-1">
            <p className="break-words text-sm font-bold" dir="auto">{d.title}</p>
            <p className="tnum mt-0.5 truncate text-[11px] st-faint">
              {d.assetFileName} · {t.collabVersion.replace('{v}', String(d.assetVersion))}
              {d.newerVersion ? ` · ${t.collabVersion.replace('{v}', String(d.newerVersion.version))}` : ''}
            </p>
          </div>
          <span className="flex flex-wrap items-center gap-1.5">
            <Pill tone={d.status === 'Open' ? 'warn' : 'mute'}><StatusText code={d.status} /></Pill>
            {d.myStatus === 'Invited' ? (
              <Button type="button" onClick={() => void join()}>{t.collabJoin}</Button>
            ) : (
              <Pill tone="ok">{t.collabJoined}</Pill>
            )}
          </span>
        </div>
        {d.myStatus === 'Invited' ? <p className="mt-1 text-xs st-mute">{t.collabInvited}</p> : null}
        {d.scope ? <p className="mt-2 whitespace-pre-wrap break-words text-xs st-mute" dir="auto">{d.scope}</p> : null}
      </div>

      <div className="grid gap-3 p-3 sm:p-4">
        <div className="min-w-0">
          <p className="mb-1.5 text-xs font-bold">{t.collabAskQuestion}</p>
          {d.myStatus === 'Joined' && d.status === 'Open' && canWrite ? (
            <NewItemForm sessionId={sessionId} onDone={() => { detail.refresh(); onRefresh(); }} />
          ) : (
            <p className="text-xs st-faint">{d.status !== 'Open' ? <StatusText code={d.status} /> : t.collabInvited}</p>
          )}
          <ul className="mt-2 flex flex-col gap-2">
            {d.items.map((i) => (
              <li key={i.itemId}>
                <button
                  type="button"
                  onClick={() => setItemId(i.itemId)}
                  aria-pressed={activeItem?.itemId === i.itemId}
                  className={`relative block min-h-[44px] w-full overflow-hidden rounded-[var(--r-sm)] border px-3 py-2 text-start text-xs transition-colors ${
                    activeItem?.itemId === i.itemId
                      ? 'border-[var(--accent)] bg-[var(--accent-soft)]'
                      : 'border-[var(--border)] bg-[var(--surface)] hover:border-[var(--accent)] hover:bg-[var(--surface-tint)]'
                  }`}
                >
                  <span
                    aria-hidden
                    className={`absolute inset-y-0 start-0 w-0.5 ${
                      activeItem?.itemId === i.itemId ? 'bg-[var(--accent)]' : 'bg-transparent'
                    }`}
                  />
                  <span className="flex items-start justify-between gap-2">
                    <span className="min-w-0 flex-1 break-words font-semibold leading-snug" dir="auto">{i.title}</span>
                    <Pill tone={statusTone(i.status)}><StatusText code={i.status} /></Pill>
                  </span>
                  <span className="tnum mt-1 flex flex-wrap items-center gap-x-1.5 text-[10px] st-faint">
                    <span>{i.category}</span>
                    {i.tooth ? (<><span aria-hidden>·</span><span dir="ltr">{i.tooth}</span></>) : null}
                    <span aria-hidden>·</span>
                    <span>{formatCount(i.commentCount, lang)}</span>
                    <span aria-hidden>·</span>
                    <span>{formatDateTime(i.createdAtUtc, lang)}</span>
                  </span>
                  {i.isAssignedToMe ? (
                    <span className="mt-1 flex flex-wrap gap-1"><Pill tone="info">{t.collabYou}</Pill></span>
                  ) : null}
                </button>
              </li>
            ))}
          </ul>
          {d.items.length === 0 ? <p className="mt-2 text-xs st-faint">{t.collabEmpty}</p> : null}
        </div>
        <div>
          {!activeItem ? (
            <Empty>{t.collabSelectSession}</Empty>
          ) : (
            <ItemDetail key={activeItem.itemId} sessionId={sessionId} itemSummary={activeItem} canWrite={canWrite && d.myStatus === 'Joined' && d.status === 'Open'} onRefresh={() => { detail.refresh(); onRefresh(); }} />
          )}
        </div>
      </div>
    </div>
  );
}

const ITEM_CATEGORIES = ['Observation', 'Question', 'Concern', 'Measurement', 'Finding', 'Comparison'];

function NewItemForm({ sessionId, onDone }: { sessionId: string; onDone: () => void }) {
  const { t } = useLang();
  const [category, setCategory] = useState('Question');
  const [title, setTitle] = useState('');
  const [body, setBody] = useState('');
  const [tooth, setTooth] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (busy || title.trim().length < 3) return;
    setBusy(true);
    setError(null);
    try {
      await api(`/portal/collaboration/sessions/${sessionId}/items`, {
        method: 'POST',
        body: JSON.stringify({
          category, title: title.trim(), body: body.trim() || null,
          tooth: tooth.trim() || null, anchor: null, measurementId: null,
          meshAnalysisId: null, meshFindingId: null, comparisonId: null, assigneeMembershipId: null,
        }),
      });
      setTitle(''); setBody(''); setTooth('');
      onDone();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  const titleTooShort = title.length > 0 && title.trim().length < 3;

  return (
    <form onSubmit={submit} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
      {error ? <div className="mb-2"><ErrorBox error={error} /></div> : null}
      <div className="grid gap-2 sm:grid-cols-2">
        <Field label={t.collabCategory}>
          <Select value={category} onChange={(e) => setCategory(e.target.value)} aria-label={t.collabCategory}>
            {ITEM_CATEGORIES.map((c) => <option key={c} value={c}>{tmLabel(t, c)}</option>)}
          </Select>
        </Field>
        <Field label={t.collabTooth}>
          <TextInput value={tooth} onChange={(e) => setTooth(e.target.value)} maxLength={10} aria-label={t.collabTooth} />
        </Field>
      </div>
      <div className="mt-2">
        <TextInput
          value={title}
          onChange={(e) => setTitle(e.target.value)}
          placeholder={t.collabItemTitlePh}
          maxLength={300}
          aria-label={t.collabItemTitlePh}
          aria-invalid={titleTooShort}
          aria-describedby={titleTooShort ? 'collab-item-title-error' : undefined}
        />
        {titleTooShort ? (
          <p id="collab-item-title-error" role="alert" className="mt-1 text-xs st-warn">{t.reasonTooShort}</p>
        ) : null}
      </div>
      <div className="mt-2">
        <TextInput value={body} onChange={(e) => setBody(e.target.value)} placeholder={t.collabItemBodyPh} maxLength={4000} aria-label={t.collabItemBodyPh} />
      </div>
      <div className="mt-2">
        <Button type="submit" disabled={busy || title.trim().length < 3}>{t.collabPost}</Button>
      </div>
    </form>
  );
}

function ItemDetail({ sessionId, itemSummary, canWrite, onRefresh }: {
  sessionId: string; itemSummary: CollabItemSummary; canWrite: boolean; onRefresh: () => void;
}) {
  const { t, lang } = useLang();
  const full = useApi<CollabItemDetails>(`/portal/collaboration/sessions/${sessionId}/items/${itemSummary.itemId}`);
  const [body, setBody] = useState('');
  const [replyTo, setReplyTo] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [note, setNote] = useState('');
  const comments = full.data?.comments ?? [];

  async function postComment(e: FormEvent) {
    e.preventDefault();
    if (busy || body.trim().length < 1) return;
    setBusy(true);
    setError(null);
    try {
      await api(`/portal/collaboration/sessions/${sessionId}/items/${itemSummary.itemId}/comments`, {
        method: 'POST', body: JSON.stringify({ body: body.trim(), parentCommentId: replyTo }),
      });
      setBody(''); setReplyTo(null);
      full.refresh(); onRefresh();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function changeStatus(next: string) {
    if (next === 'Resolved' || next === 'Dismissed') {
      if (note.trim().length < 3) return;
    }
    setBusy(true);
    setError(null);
    try {
      await api(`/portal/collaboration/sessions/${sessionId}/items/${itemSummary.itemId}/status`, {
        method: 'POST', body: JSON.stringify({ status: next, note: note.trim() || null }),
      });
      setNote('');
      full.refresh(); onRefresh();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0 flex-1">
          <p className="break-words text-sm font-bold leading-snug" dir="auto">{itemSummary.title}</p>
          <div className="mt-1 flex flex-wrap items-center gap-1.5">
            <span className="rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2 py-0.5 text-[10px] font-semibold st-mute">
              {itemSummary.category}
            </span>
            {itemSummary.tooth ? (
              <span className="tnum rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2 py-0.5 text-[10px] font-semibold st-mute" dir="ltr">{itemSummary.tooth}</span>
            ) : null}
          </div>
        </div>
        <Pill tone={statusTone(itemSummary.status)}><StatusText code={itemSummary.status} /></Pill>
      </div>
      {itemSummary.body ? <p className="mt-2 whitespace-pre-wrap break-words text-sm" dir="auto">{itemSummary.body}</p> : null}
      {itemSummary.resolutionNote ? (
        <p className="mt-2 rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-[11px] st-mute">
          <strong>{t.collabResolveNote}:</strong> <span dir="auto">{itemSummary.resolutionNote}</span>
        </p>
      ) : null}
      {full.loading && comments.length === 0 ? <div className="mt-2"><Skeleton lines={2} /></div> : null}
      {full.error ? <div className="mt-2"><ErrorBox error={full.error} onRetry={full.refresh} /></div> : null}
      {comments.length === 0 && !full.loading ? <p className="mt-2 text-xs st-faint">{t.collabNoComments}</p> : null}
      <ul className="mt-3 flex flex-col gap-2">
        {comments.map((c) => (
          <li key={c.commentId} className={`flex ${c.isMine ? 'justify-end' : 'justify-start'}`}>
            <div
              className={`min-w-0 max-w-[88%] rounded-[var(--r-md)] border px-3 py-2 text-xs ${
                c.isMine
                  ? 'border-[var(--accent)] bg-[var(--accent-soft)]'
                  : 'border-[var(--border)] bg-[var(--surface-tint)]'
              }`}
            >
              <p className="whitespace-pre-wrap break-words leading-relaxed" dir="auto">{c.body}</p>
              <div className="mt-1 flex flex-wrap items-center justify-between gap-x-2">
                <p className="tnum text-[10px] st-faint">
                  <span className="font-semibold">{sideLabel(t, c.side, c.isMine)}</span>
                  {c.parentCommentId ? ` · ${t.collabReply}` : ''} · {formatDateTime(c.createdAtUtc, lang)}
                </p>
                {canWrite ? (
                  <button
                    type="button"
                    onClick={() => setReplyTo(c.commentId)}
                    className="inline-flex min-h-[44px] items-center px-1 text-[11px] font-semibold underline decoration-dotted underline-offset-2"
                  >
                    {t.collabReply}
                  </button>
                ) : null}
              </div>
            </div>
          </li>
        ))}
      </ul>
      {error ? <div className="mt-2"><ErrorBox error={error} /></div> : null}
      {canWrite ? (
        <form onSubmit={postComment} className="mt-2 flex flex-col gap-1.5 border-t border-[var(--border)] pt-2">
          {replyTo ? (
            <p className="flex items-center gap-2 text-[11px] st-mute">
              <span>{t.collabReply}</span>
              <button
                type="button"
                onClick={() => setReplyTo(null)}
                className="inline-flex min-h-[44px] items-center px-1 underline"
              >
                {t.cancel}
              </button>
            </p>
          ) : null}
          <TextInput value={body} onChange={(e) => setBody(e.target.value)} placeholder={t.collabCommentPh} maxLength={4000} aria-label={t.collabCommentPh} />
          <span><Button type="submit" disabled={busy || body.trim().length < 1}>{t.collabPost}</Button></span>
        </form>
      ) : null}
      {canWrite ? (
        <div className="mt-2 flex flex-wrap items-center gap-1.5 border-t border-[var(--border)] pt-2">
          <TextInput value={note} onChange={(e) => setNote(e.target.value)} placeholder={t.collabResolutionNotePh} maxLength={1000} aria-label={t.collabResolutionNotePh} className="min-w-[200px] flex-1" />
          {itemSummary.status === 'Resolved' || itemSummary.status === 'Dismissed' ? (
            <SecondaryButton type="button" disabled={busy} onClick={() => void changeStatus('Open')}>{t.collabReopen}</SecondaryButton>
          ) : (
            <>
              <SecondaryButton type="button" disabled={busy || note.trim().length < 3} onClick={() => void changeStatus('Resolved')}>{t.collabResolve}</SecondaryButton>
              <SecondaryButton type="button" disabled={busy || note.trim().length < 3} onClick={() => void changeStatus('Dismissed')}>{t.collabReject}</SecondaryButton>
            </>
          )}
        </div>
      ) : null}
    </div>
  );
}

// ---------------- Files ----------------

function FilesTab({ files, loading, error, onRetry, caseId }: {
  files: CollabFile[]; loading: boolean; error: unknown; onRetry: () => void; caseId: string;
}) {
  const { t, lang } = useLang();
  const [dlError, setDlError] = useState<unknown>(null);

  async function download(assetId: string, fileName: string) {
    setDlError(null);
    try {
      const blob = await apiDownload(`/portal/cases/${caseId}/files/${assetId}/content`);
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url; a.download = fileName;
      // Detached-anchor clicks are ignored by some browsers; attaching first
      // makes the download work everywhere (notably Firefox). Revoke deferred
      // so Firefox finishes before the URL dies (cf. Portal.tsx pattern).
      document.body.appendChild(a);
      a.click();
      a.remove();
      window.setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch (err) {
      setDlError(err);
    }
  }

  if (loading && files.length === 0) return <Skeleton lines={3} />;
  if (error && files.length === 0) return <ErrorBox error={error} onRetry={onRetry} />;

  return (
    <div>
      <p className="mb-2 text-xs st-mute">{t.collabFilesHint}</p>
      {dlError ? <div className="mb-2"><ErrorBox error={dlError} /></div> : null}
      {error && files.length === 0 ? (
        isForbidden(error) ? (
          <p role="status" className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-xs st-mute">{t.collabNoApprovePermission}</p>
        ) : (
          <div className="mb-2"><ErrorBox error={error} onRetry={onRetry} /></div>
        )
      ) : null}
      {files.length === 0 ? <Empty>{t.collabEmpty}</Empty> : null}
      <ul className="flex flex-col gap-2">
        {files.map((f) => (
          <li key={f.assetId} className="flex min-h-[44px] flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
            <span className="min-w-0 flex-1">
              <span className="block truncate font-medium">{f.fileName}</span>
              <span className="tnum block text-[11px] st-faint">
                {f.contentType} · {formatDateTime(f.createdAtUtc, lang)} · {f.origin === 'review-session' ? t.collabSharedBySession : t.collabCaseFile}
              </span>
            </span>
            <SecondaryButton type="button" onClick={() => void download(f.assetId, f.fileName)}>{t.portalDownload}</SecondaryButton>
          </li>
        ))}
      </ul>
    </div>
  );
}

// ---------------- Revision requests ----------------

function RequestsTab({ tickets, loading, error, onRetry, caseId, canWrite, onRefresh }: {
  tickets: CollabTicket[]; loading: boolean; error: unknown; onRetry: () => void;
  caseId: string; canWrite: boolean; onRefresh: () => void;
}) {
  const { t, lang } = useLang();
  const [showNew, setShowNew] = useState(false);
  const [selectedId, setSelectedId] = useState<string | null>(tickets[0]?.ticketId ?? null);
  const selected = tickets.find((x) => x.ticketId === selectedId) ?? tickets[0] ?? null;

  useEffect(() => {
    if (!selectedId && tickets.length > 0) setSelectedId(tickets[0].ticketId);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [tickets.length]);

  if (loading && tickets.length === 0) return <Skeleton lines={3} />;
  if (error && tickets.length === 0) {
    if (isForbidden(error)) {
      return <p role="status" className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-xs st-mute">{t.collabNoApprovePermission}</p>;
    }
    return <ErrorBox error={error} onRetry={onRetry} />;
  }

  return (
    <div className="grid gap-3 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.4fr)]">
      <div>
        <div className="mb-2 flex items-center justify-between gap-2">
          <p className="text-xs font-bold">{t.collabTabRequests} ({tickets.length})</p>
          {canWrite ? <SecondaryButton type="button" onClick={() => setShowNew((v) => !v)}>{t.collabTicketNew}</SecondaryButton> : null}
        </div>
        {showNew ? <NewTicketForm caseId={caseId} onDone={() => { setShowNew(false); onRefresh(); }} /> : null}
        {tickets.length === 0 ? <Empty>{t.collabNoTickets}</Empty> : null}
        <ul className="flex flex-col gap-1.5">
          {tickets.map((x) => (
            <li key={x.ticketId}>
              <button
                type="button"
                onClick={() => setSelectedId(x.ticketId)}
                aria-pressed={selected?.ticketId === x.ticketId}
                className={`relative block min-h-[44px] w-full overflow-hidden rounded-[var(--r-sm)] border px-3 py-2 text-start text-xs transition-colors ${
                  selected?.ticketId === x.ticketId
                    ? 'border-[var(--accent)] bg-[var(--accent-soft)]'
                    : 'border-[var(--border)] bg-[var(--surface)] hover:border-[var(--accent)] hover:bg-[var(--surface-tint)]'
                }`}
              >
                <span
                  aria-hidden
                  className={`absolute inset-y-0 start-0 w-0.5 ${
                    selected?.ticketId === x.ticketId ? 'bg-[var(--accent)]' : 'bg-transparent'
                  }`}
                />
                <span className="block break-words font-semibold leading-snug" dir="auto">{x.title}</span>
                <span className="mt-1 flex flex-wrap gap-1">
                  <Pill tone={statusTone(x.status)}><StatusText code={x.status} /></Pill>
                  {x.status === 'WaitingOnClinic' ? <Pill tone="warn">{t.collabWaitingOnClinic}</Pill> : null}
                </span>
                <span className="tnum mt-1 block text-[10px] st-faint">{x.category} · {formatDateTime(x.createdAtUtc, lang)}</span>
              </button>
            </li>
          ))}
        </ul>
      </div>
      <div>
        {!selected ? <Empty>{t.collabEmpty}</Empty> : (
          <TicketDetail key={selected.ticketId} ticket={selected} canWrite={canWrite} onRefresh={onRefresh} />
        )}
      </div>
    </div>
  );
}

function NewTicketForm({ caseId, onDone }: { caseId: string; onDone: () => void }) {
  const { t } = useLang();
  const [category, setCategory] = useState('Correction');
  const [priority, setPriority] = useState('Normal');
  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (busy || title.trim().length < 1) return;
    setBusy(true); setError(null);
    try {
      await api(`/portal/cases/${caseId}/collaboration/tickets`, {
        method: 'POST',
        body: JSON.stringify({ category, priority, title: title.trim(), description: description.trim() || null, shipmentId: null, dueDate: null }),
      });
      onDone();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <form onSubmit={submit} className="mb-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2.5">
      {error ? <div className="mb-2"><ErrorBox error={error} /></div> : null}
      <div className="grid gap-2 sm:grid-cols-2">
        <Field label={t.collabTicketCategory}>
          <Select value={category} onChange={(e) => setCategory(e.target.value)} aria-label={t.collabTicketCategory}>
            {['Request', 'Complaint', 'Correction', 'DeliveryFollowUp'].map((c) => <option key={c} value={c}>{(t as unknown as Record<string, string>)[`cat${c}`] ?? c}</option>)}
          </Select>
        </Field>
        <Field label={t.collabTicketPriority}>
          <Select value={priority} onChange={(e) => setPriority(e.target.value)} aria-label={t.collabTicketPriority}>
            {(['Normal', 'Rush'] as const).map((c) => <option key={c} value={c}>{c === 'Normal' ? t.normal : t.rush}</option>)}
          </Select>
        </Field>
      </div>
      <div className="mt-2">
        <TextInput value={title} onChange={(e) => setTitle(e.target.value)} placeholder={t.collabTicketTitlePh} maxLength={200} aria-label={t.collabTicketTitlePh} />
      </div>
      <div className="mt-2">
        <TextInput value={description} onChange={(e) => setDescription(e.target.value)} placeholder={t.collabTicketBodyPh} maxLength={2000} aria-label={t.collabTicketBodyPh} />
      </div>
      <div className="mt-2"><Button type="submit" disabled={busy || title.trim().length < 1}>{t.collabCreate}</Button></div>
    </form>
  );
}

function TicketDetail({ ticket, canWrite, onRefresh }: { ticket: CollabTicket; canWrite: boolean; onRefresh: () => void }) {
  const { t, lang } = useLang();
  const [body, setBody] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);

  async function respond(e: FormEvent) {
    e.preventDefault();
    if (busy || body.trim().length < 1) return;
    setBusy(true); setError(null);
    try {
      await api(`/portal/collaboration/tickets/${ticket.ticketId}/respond`, {
        method: 'POST', body: JSON.stringify({ body: body.trim() }),
      });
      setBody('');
      onRefresh();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-sm shadow-[var(--shadow-1)]">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <p className="min-w-0 flex-1 break-words font-bold leading-snug" dir="auto">{ticket.title}</p>
        <Pill tone={statusTone(ticket.status)}><StatusText code={ticket.status} /></Pill>
      </div>
      {ticket.description ? <p className="mt-1.5 whitespace-pre-wrap break-words text-xs" dir="auto">{ticket.description}</p> : null}
      {ticket.statusNote ? <p className="mt-1.5 whitespace-pre-wrap break-words rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-2 py-1 text-xs st-mute" dir="auto">{ticket.statusNote}</p> : null}
      <p className="tnum mt-1.5 text-[11px] st-faint">
        {ticket.category} · {ticket.priority} · {formatDateTime(ticket.createdAtUtc, lang)}
      </p>
      {error ? <div className="mt-2"><ErrorBox error={error} /></div> : null}
      {ticket.canRespond && canWrite ? (
        <form onSubmit={respond} className="mt-2 flex flex-col gap-1.5">
          <TextInput value={body} onChange={(e) => setBody(e.target.value)} placeholder={t.collabRespondPh} maxLength={2000} aria-label={t.collabRespondPh} />
          <span><Button type="submit" disabled={busy || body.trim().length < 1}>{t.collabRespond}</Button></span>
        </form>
      ) : ticket.status === 'WaitingOnClinic' ? (
        <p className="mt-2 text-xs st-mute">{t.collabWaitingOnClinic}</p>
      ) : null}
    </div>
  );
}

// ---------------- Annotations ----------------

function AnnotationsTab({ caseId, canWrite, sessions, onRefresh }: {
  caseId: string; canWrite: boolean; sessions: CollabSessionSummary[]; onRefresh: () => void;
}) {
  const { t, lang } = useLang();
  const [sessionId, setSessionId] = useState(sessions[0]?.sessionId ?? '');
  const effective = sessionId || sessions[0]?.sessionId || '';
  const list = useApi<CollabAnnotation[]>(effective ? `/portal/collaboration/sessions/${effective}/annotations` : null);
  const files = useApi<CollabFile[]>(caseId ? `/portal/cases/${caseId}/collaboration/files` : null);
  const [assetId, setAssetId] = useState('');
  const [point, setPoint] = useState<{ x: number; y: number } | null>(null);
  const [body, setBody] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [imgUrl, setImgUrl] = useState<string | null>(null);
  const [selectedAnnotationId, setSelectedAnnotationId] = useState<string | null>(null);
  const imgWrap = useRef<HTMLDivElement | null>(null);

  const annotations = list.data ?? [];
  const openAnnotationCount = annotations.filter((a) => a.status === 'Open').length;

  const imageFiles = useMemo(
    () => (files.data ?? []).filter((f) => f.contentType === 'image/png' || f.contentType === 'image/jpeg' || f.origin === 'review-session'),
    [files.data],
  );

  useEffect(() => {
    if (!assetId && imageFiles.length > 0) setAssetId(imageFiles[0].assetId);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [imageFiles.length]);

  useEffect(() => {
    setImgUrl(null);
    if (!assetId) return;
    let cancelled = false;
    void apiDownload(`/portal/cases/${caseId}/files/${assetId}/content`)
      .then((b) => { if (!cancelled) setImgUrl(URL.createObjectURL(b)); })
      .catch(() => undefined);
    return () => { cancelled = true; };
  }, [assetId, caseId]);

  useEffect(() => () => { if (imgUrl) URL.revokeObjectURL(imgUrl); }, [imgUrl]);

  function pickPoint(e: MouseEvent<HTMLDivElement>) {
    const el = imgWrap.current;
    if (!el) return;
    const r = el.getBoundingClientRect();
    const x = Math.min(1, Math.max(0, (e.clientX - r.left) / r.width));
    const y = Math.min(1, Math.max(0, (e.clientY - r.top) / r.height));
    setPoint({ x: Math.round(x * 1000) / 1000, y: Math.round(y * 1000) / 1000 });
  }

  // Keyboard parity for the tap-to-place marker: Enter/Space drops the marker
  // at the image center, arrows nudge it. Mouse/touch users are unaffected.
  function onImageKeyDown(e: React.KeyboardEvent<HTMLDivElement>) {
    if (!canWrite) return;
    if (e.key === 'Enter' || e.key === ' ') {
      e.preventDefault();
      setPoint((prev) => prev ?? { x: 0.5, y: 0.5 });
    } else if (point && (e.key.startsWith('Arrow') || e.key === 'Home')) {
      e.preventDefault();
      const step = 0.02;
      let { x, y } = point;
      if (e.key === 'ArrowLeft') x -= step;
      else if (e.key === 'ArrowRight') x += step;
      else if (e.key === 'ArrowUp') y -= step;
      else if (e.key === 'ArrowDown') y += step;
      else if (e.key === 'Home') { x = 0.5; y = 0.5; }
      setPoint({
        x: Math.round(Math.min(1, Math.max(0, x)) * 1000) / 1000,
        y: Math.round(Math.min(1, Math.max(0, y)) * 1000) / 1000,
      });
    }
  }

  async function create(e: FormEvent) {
    e.preventDefault();
    if (busy || !effective || !assetId || !point || body.trim().length < 1) return;
    setBusy(true); setError(null);
    try {
      await api(`/portal/collaboration/sessions/${effective}/annotations`, {
        method: 'POST',
        body: JSON.stringify({ assetId, x: point.x, y: point.y, body: body.trim() }),
      });
      setBody(''); setPoint(null);
      list.refresh(); onRefresh();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function resolve(id: string, reopen: boolean) {
    setBusy(true); setError(null);
    try {
      await api(`/portal/collaboration/annotations/${id}/${reopen ? 'reopen' : 'resolve'}`, {
        method: 'POST', body: JSON.stringify({ note: null }),
      });
      list.refresh(); onRefresh();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="grid gap-3 lg:grid-cols-[minmax(0,1.3fr)_minmax(0,1fr)]">
      <div>
        <div className="mb-2 grid gap-2 sm:grid-cols-2">
          <Field label={t.collabTabDiscussions}>
            <Select value={effective} onChange={(e) => setSessionId(e.target.value)} aria-label={t.collabTabDiscussions}>
              {sessions.map((s) => <option key={s.sessionId} value={s.sessionId}>{s.title}</option>)}
            </Select>
          </Field>
          <Field label={t.portalFiles}>
            <Select value={assetId} onChange={(e) => setAssetId(e.target.value)} aria-label={t.portalFiles}>
              {imageFiles.map((f) => <option key={f.assetId} value={f.assetId}>{f.fileName}</option>)}
            </Select>
          </Field>
        </div>
        <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
          <span className="inline-flex min-h-[28px] items-center gap-1.5 rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2.5 text-[11px] font-semibold st-mute">
            <span aria-hidden className="h-1.5 w-1.5 rounded-full bg-[var(--warn)]" />
            {tx(t.collabPendingAnnotations, { n: openAnnotationCount })}
          </span>
          {canWrite && point ? (
            <button
              type="button"
              onClick={() => setPoint(null)}
              className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 text-[11px] font-semibold st-mute transition-colors hover:border-[var(--accent)] hover:text-[var(--accent-ink)]"
            >
              {t.cancel}
            </button>
          ) : null}
        </div>
        {imgUrl ? (
          <div
            ref={imgWrap}
            role={canWrite ? 'button' : 'img'}
            tabIndex={canWrite ? 0 : undefined}
            aria-label={t.collabAnnotationHint}
            onClick={canWrite ? pickPoint : undefined}
            onKeyDown={canWrite ? onImageKeyDown : undefined}
            className={`relative touch-manipulation select-none overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] ${canWrite ? 'cursor-crosshair focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--accent)]' : ''}`}
          >
            {/* eslint-disable-next-line jsx-a11y/alt-text */}
            <img src={imgUrl} alt="" className="block max-h-[420px] w-full object-contain" draggable={false} />
            {annotations.map((a, i) => {
              const selected = selectedAnnotationId === a.annotationId;
              return (
                <span
                  key={a.annotationId}
                  title={`#${i + 1} · ${a.body}`}
                  aria-hidden
                  className={`absolute flex h-7 w-7 -translate-x-1/2 -translate-y-1/2 items-center justify-center rounded-full border-2 text-[11px] font-bold shadow-[var(--shadow-1)] transition-transform ${
                    selected ? 'z-[1] scale-125 ring-2 ring-[var(--accent)] ring-offset-1 ring-offset-[var(--surface)]' : ''
                  } ${
                    a.status === 'Open'
                      ? 'border-[var(--warn)] bg-[var(--warn-soft)] text-[var(--warn)]'
                      : 'border-[var(--ok)] bg-[var(--ok-soft)] text-[var(--ok)]'
                  }`}
                  style={{ left: `${a.x * 100}%`, top: `${a.y * 100}%` }}
                >
                  {i + 1}
                </span>
              );
            })}
            {point ? (
              <span
                aria-hidden
                className="absolute flex h-7 w-7 -translate-x-1/2 -translate-y-1/2 items-center justify-center rounded-full border-2 border-[var(--accent)] bg-[var(--accent-soft)] text-[11px] font-bold text-[var(--accent-ink)] shadow-[var(--shadow-1)] motion-safe:animate-pulse"
                style={{ left: `${point.x * 100}%`, top: `${point.y * 100}%` }}
              >
                +
              </span>
            ) : null}
          </div>
        ) : (
          <Empty>{t.collabEmpty}</Empty>
        )}
        <p className="mt-1.5 flex items-start gap-1.5 rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-[11px] st-faint">
          <span aria-hidden className="shrink-0 font-mono">⌨</span>
          <span className="min-w-0">{t.collabAnnotationHint}</span>
        </p>
        {canWrite && effective ? (
          <form onSubmit={create} className="mt-2 flex flex-col gap-1.5">
            {error ? <ErrorBox error={error} /> : null}
            <TextInput value={body} onChange={(e) => setBody(e.target.value)} placeholder={t.collabAnnotationBodyPh} maxLength={2000} aria-label={t.collabAnnotationBodyPh} />
            <span className="tnum text-[11px] st-faint">
              {point ? `x=${point.x.toFixed(3)} y=${point.y.toFixed(3)}` : t.collabAnnotationHint}
            </span>
            <span><Button type="submit" disabled={busy || !point || body.trim().length < 1}>{t.collabPost}</Button></span>
          </form>
        ) : null}
      </div>
      <div className="min-w-0">
        {list.loading && !list.data ? <Skeleton lines={3} /> : null}
        {list.error && !list.data ? (
          isForbidden(list.error) ? (
            <p role="status" className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-xs st-mute">{t.collabNoApprovePermission}</p>
          ) : (
            <ErrorBox error={list.error} onRetry={list.refresh} />
          )
        ) : null}
        {annotations.length === 0 && !list.loading ? <Empty>{t.collabNoAnnotations}</Empty> : null}
        <ol className="flex flex-col gap-2">
          {annotations.map((a, i) => {
            const selected = selectedAnnotationId === a.annotationId;
            return (
              <li
                key={a.annotationId}
                className={`rounded-[var(--r-sm)] border px-2.5 py-2 text-xs transition-colors ${
                  selected ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : 'border-[var(--border)] bg-[var(--surface-tint)]'
                }`}
              >
                <button
                  type="button"
                  onClick={() => setSelectedAnnotationId(selected ? null : a.annotationId)}
                  aria-pressed={selected}
                  className="flex min-h-[44px] w-full items-start gap-2 text-start"
                >
                  <span
                    aria-hidden
                    className={`mt-0.5 flex h-6 w-6 shrink-0 items-center justify-center rounded-full border-2 text-[10px] font-bold ${
                      a.status === 'Open'
                        ? 'border-[var(--warn)] bg-[var(--warn-soft)] text-[var(--warn)]'
                        : 'border-[var(--ok)] bg-[var(--ok-soft)] text-[var(--ok)]'
                    }`}
                  >
                    {i + 1}
                  </span>
                  <span className="min-w-0 flex-1">
                    <span className="flex flex-wrap items-center gap-1.5 font-semibold">
                      <StatusText code={a.status} />
                    </span>
                    <span className="mt-0.5 block whitespace-pre-wrap break-words font-normal leading-relaxed" dir="auto">{a.body}</span>
                    <span className="tnum mt-1 flex flex-wrap gap-x-1.5 text-[10px] st-faint">
                      <span>{sideLabel(t, a.side, a.isMine)}</span>
                      <span aria-hidden>·</span>
                      <span dir="ltr">x={a.x.toFixed(3)} y={a.y.toFixed(3)}</span>
                      <span aria-hidden>·</span>
                      <span>{t.collabVersion.replace('{v}', String(a.assetVersion))}</span>
                      <span aria-hidden>·</span>
                      <span>{formatDateTime(a.createdAtUtc, lang)}</span>
                    </span>
                  </span>
                </button>
                {canWrite && a.status === 'Open' ? (
                  <span className="mt-1 flex gap-1.5">
                    <SecondaryButton type="button" disabled={busy} onClick={() => void resolve(a.annotationId, false)}>{t.collabAnnotationResolve}</SecondaryButton>
                  </span>
                ) : null}
                {canWrite && a.status !== 'Open' ? (
                  <span className="mt-1 flex gap-1.5">
                    <SecondaryButton type="button" disabled={busy} onClick={() => void resolve(a.annotationId, true)}>{t.collabAnnotationReopen}</SecondaryButton>
                  </span>
                ) : null}
              </li>
            );
          })}
        </ol>
      </div>
    </div>
  );
}

// ---------------- Approvals ----------------

function ApprovalsTab({ approvals, pinnedId, loading, error, onRetry, caseId, canWrite, canApprove, portalFiles, onRefresh }: {
  approvals: CollabApproval[]; pinnedId?: string | null; loading: boolean; error: unknown;
  onRetry: () => void; caseId: string; canWrite: boolean; canApprove: boolean; portalFiles: PortalFile[]; onRefresh: () => void;
}) {
  const { t, lang } = useLang();
  const [assetId, setAssetId] = useState(portalFiles[0]?.assetId ?? '');
  const [decision, setDecision] = useState('Approved');
  const [reason, setReason] = useState('');
  const [busy, setBusy] = useState(false);
  const [formError, setFormError] = useState<unknown>(null);
  // A 403 on submit is a permission denial, not a generic failure: hide the
  // form and keep the denied copy instead of an error box.
  const [denied, setDenied] = useState(false);

  useEffect(() => {
    if (!assetId && portalFiles.length > 0) setAssetId(portalFiles[0].assetId);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [portalFiles.length]);

  useEffect(() => {
    if (canApprove) setDenied(false);
  }, [canApprove]);

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (busy || !assetId || reason.trim().length < 3) return;
    setBusy(true); setFormError(null);
    try {
      await api(`/portal/cases/${caseId}/collaboration/approvals`, {
        method: 'POST', body: JSON.stringify({ assetId, decision, reason: reason.trim() }),
      });
      setReason('');
      onRefresh();
    } catch (err) {
      if (isForbidden(err)) setDenied(true);
      setFormError(err);
    } finally {
      setBusy(false);
    }
  }

  if (loading && approvals.length === 0) return <Skeleton lines={3} />;
  // A 403 on the list is a permission denial (closed account or missing
  // portal.approve): denied copy, never a generic ErrorBox.
  if (error && approvals.length === 0) {
    if (isForbidden(error)) {
      return (
        <div>
          <p role="status" className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-xs st-mute">{t.collabNoApprovePermission}</p>
          <div className="mt-2"><Empty>{t.collabNoApprovals}</Empty></div>
        </div>
      );
    }
    return <ErrorBox error={error} onRetry={onRetry} />;
  }

  const showForm = canApprove && canWrite && !denied && portalFiles.length > 0;
  // Permission denial (server flag, missing portal.approve, or a 403 on
  // submit). Empty file state is separate: the list column already renders the
  // honest Empty, so no denied copy is invented for "nothing to approve on".
  const showDenied = !loading && (!canApprove || denied);

  return (
    <div className="grid gap-3 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.3fr)]">
      <div>
        {showForm ? (
          <form onSubmit={submit} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
            <p className="mb-2 text-xs font-bold">{t.collabApprovalNew}</p>
            {formError && !isForbidden(formError) ? <div className="mb-2"><ErrorBox error={formError} /></div> : null}
            <Field label={t.portalFiles}>
              <Select value={assetId} onChange={(e) => setAssetId(e.target.value)} aria-label={t.portalFiles}>
                {portalFiles.map((f) => <option key={f.assetId} value={f.assetId}>{f.fileName}</option>)}
              </Select>
            </Field>
            <div className="mt-2">
              <Field label={t.collabApprovalDecision}>
                <Select value={decision} onChange={(e) => setDecision(e.target.value)} aria-label={t.collabApprovalDecision}>
                  <option value="Approved">{t.collabApprove}</option>
                  <option value="Rejected">{t.collabReject}</option>
                </Select>
              </Field>
            </div>
            <div className="mt-2">
              <TextInput value={reason} onChange={(e) => setReason(e.target.value)} placeholder={t.collabApprovalReasonPh} maxLength={1000} aria-label={t.collabApprovalReasonPh} />
            </div>
            <div className="mt-2"><Button type="submit" disabled={busy || reason.trim().length < 3}>{t.collabCreate}</Button></div>
          </form>
        ) : null}
        {showDenied ? (
          <p role="status" className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-xs st-mute">{t.collabNoApprovePermission}</p>
        ) : null}
      </div>
      <div>
        {approvals.length === 0 ? <Empty>{t.collabNoApprovals}</Empty> : null}
        <ul className="flex flex-col gap-1.5">
          {approvals.map((a) => (
            <li
              key={a.approvalId}
              className={`rounded-[var(--r-sm)] border px-3 py-2 text-xs ${
                a.decision === 'Rejected'
                  ? 'border-[var(--err)] bg-[var(--err-soft)]'
                  : 'border-[var(--border)] bg-[var(--surface)]'
              }`}
            >
              <p className="flex flex-wrap items-center gap-1.5 font-semibold">
                <StatusText code={a.decision} />
                {pinnedId === a.approvalId ? <Pill tone="info">{t.collabPinned}</Pill> : null}
              </p>
              <p className="mt-1 whitespace-pre-wrap break-words leading-relaxed" dir="auto">{a.reason}</p>
              <p className="tnum mt-1 text-[10px] st-faint">
                {a.fileName} · {t.collabVersion.replace('{v}', String(a.assetVersion))} · {sideLabel(t, a.side, a.isMine)} · {formatDateTime(a.createdAtUtc, lang)}
              </p>
            </li>
          ))}
        </ul>
      </div>
    </div>
  );
}

// ---------------- History ----------------

function HistoryTab({ items, loading, error, onRetry }: {
  items: CollabHistoryItem[]; loading: boolean; error: unknown; onRetry: () => void;
}) {
  const { t, lang } = useLang();
  if (loading && items.length === 0) return <Skeleton lines={4} />;
  if (error && items.length === 0) {
    if (isForbidden(error)) {
      return <p role="status" className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-xs st-mute">{t.collabNoApprovePermission}</p>;
    }
    return <ErrorBox error={error} onRetry={onRetry} />;
  }

  return (
    <div>
      <p className="mb-2 text-xs st-mute">{t.collabHistoryHint}</p>
      {items.length === 0 ? <Empty>{t.collabEmpty}</Empty> : null}
      <ol className="border-s border-[var(--border)]">
        {items.map((h) => (
          <li key={h.id} className="relative ps-4 pb-3 last:pb-0">
            <span
              aria-hidden
              className="absolute -start-[4px] top-1.5 h-2 w-2 rounded-full bg-[var(--accent)] ring-2 ring-[var(--surface)]"
            />
            <div className="flex flex-wrap items-start justify-between gap-1.5">
              <p className="min-w-0 break-words text-xs font-medium leading-snug">{label(t, h.titleKey)}</p>
              {h.isMine ? <span className="rounded-[var(--r-pill)] bg-[var(--accent-soft)] px-1.5 py-0.5 text-[10px] font-semibold st-mute">{t.collabYou}</span> : null}
            </div>
            <p className="tnum mt-0.5 text-[10px] st-faint">
              {formatDateTime(h.occurredAtUtc, lang)} · {sideLabel(t, h.side, h.isMine)} · {h.kind}
            </p>
            {h.detail ? <p className="mt-0.5 break-words text-[11px] st-faint" dir="auto">{h.detail}</p> : null}
          </li>
        ))}
      </ol>
    </div>
  );
}
