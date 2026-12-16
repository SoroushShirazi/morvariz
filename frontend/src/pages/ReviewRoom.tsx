// MP17: Collaborative 3D Review room.
// Durable, version-pinned sessions with real surface anchors, threaded discussion,
// assignments, lifecycle, evidence links, and authenticated polling presence.
// No WebSocket transport is claimed; no formal approval is performed here.

import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router';
import * as THREE from 'three';
import { api, apiDownload } from '../api/client';
import { useApi } from '../components/useApi';
import {
  BackArrow, Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Section, Select,
  Skeleton, TextArea, TextInput, Timeline,
} from '../components/ui';
import type { PillTone } from '../components/ui';
import { Button } from '@/components/ui/button';
import { useLang } from '../i18n/lang';
import { auditActionLabel } from '../i18n/eventLabels';
import { formatDateTime } from '../i18n/format';
import { ModelViewport, ViewerFallback, webglAvailable } from '../studio/ModelViewport';
import type { ViewportHandle, ViewportModel } from '../studio/ModelViewport';
import { parseModelGeometry } from '../studio/modelParser';
import { isParsableModel } from '../studio/formats';

interface Member { membershipId: string; userName: string; email?: string; status?: string }
interface DesignAsset {
  assetId: string; fileName: string; version: number; sha256: string; sizeBytes: number;
}
interface DesignWorkspace { assets: DesignAsset[]; caseNumber?: string; revisions?: { revisionId: string; revisionNumber: number; changeSummary: string }[] }
interface Anchor {
  assetId: string; assetVersion: number; sha256: string;
  x: number; y: number; z: number; objectName?: string | null; faceIndex?: number | null;
  coordinateSpace: string; surfaceDistance: number; tolerance: number;
}
interface Participant {
  membershipId: string; role: string; status: string; invitedByMembershipId: string;
  invitedAtUtc: string; joinedAtUtc?: string | null; removedAtUtc?: string | null;
}
interface ItemSummary {
  itemId: string; category: string; title: string; body: string; status: string; tooth?: string | null;
  anchor?: Anchor | null; assigneeMembershipId?: string | null; commentCount: number;
  createdByMembershipId: string; createdAtUtc: string; updatedAtUtc: string;
  resolvedAtUtc?: string | null; resolvedByMembershipId?: string | null; resolutionNote?: string | null;
  measurementId?: string | null; meshAnalysisId?: string | null; meshFindingId?: string | null;
  comparisonId?: string | null;
}
interface Comment {
  commentId: string; itemId: string; authorMembershipId: string; body: string;
  parentCommentId?: string | null; createdAtUtc: string; editedAtUtc?: string | null;
}
interface Assignment {
  assignmentId: string; assignedToMembershipId: string; assignedByMembershipId: string;
  assignedAtUtc: string; endedAtUtc?: string | null; endedByMembershipId?: string | null; note?: string | null;
}
interface Evidence {
  kind: string; id: string; title: string; detail: string; unit?: string | null; atUtc?: string | null;
}
interface ItemDetails { item: ItemSummary; comments: Comment[]; assignments: Assignment[]; evidence: Evidence[] }
interface Activity {
  activityId: string; itemId?: string | null; actorMembershipId: string;
  action: string; detail: string; createdAtUtc: string;
}
interface VersionRef { assetId: string; version: number; fileName: string; createdAtUtc: string }
interface SessionDetails {
  sessionId: string; caseId: string; caseNumber: string;
  designId?: string | null; designRevisionId?: string | null; designRevisionNumber?: number | null;
  assetId: string; assetVersion: number; assetSha256: string; assetFileName: string;
  title: string; scope: string; status: string; createdByMembershipId: string; createdAtUtc: string;
  closedAtUtc?: string | null; closedByMembershipId?: string | null; reopenedAtUtc?: string | null;
  participants: Participant[]; items: ItemSummary[]; activity: Activity[];
  newerVersion?: VersionRef | null; rowVersion: string;
}
interface PresenceMember { membershipId: string; connectionCount: number; lastSeenUtc: string; online: boolean }
interface PresenceResult { participants: PresenceMember[]; serverNowUtc: string; onlineWindowSeconds: number }
interface MeasurementSummary {
  measurementId: string; name: string; type: string; unitLabel: string;
  assetVersion?: number | null; stale?: boolean;
}
interface AnalysisSummary { analysisId: string; status: string; stale: boolean }
interface AnalysisList { items: AnalysisSummary[]; canRun: boolean }
interface AnalysisDetails { analysisId: string; findings: { findingId: string; title: string; severity: string; disposition: string }[] }
interface ComparisonSummary {
  comparisonId: string; status: string; referenceVersion: number; targetVersion: number; symmetricMax?: number | null;
}
interface ComparisonWorkspace { history: ComparisonSummary[] }
interface AnchorDraft { x: number; y: number; z: number; faceIndex?: number | null }

function fmt(n: number | null | undefined, digits = 3): string {
  return n === null || n === undefined || !Number.isFinite(n) ? '—' : n.toFixed(digits);
}

/** Two-letter monogram for presence/comment avatars. Works for any script:
 * Latin names take first+last initial, single-token names take two letters. */
function monogram(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  if (parts.length === 0) return '·';
  if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
  return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase();
}

/** Status tone → static accent classes (Tailwind must see full class names). */
const TONE_DOT: Record<PillTone, string> = {
  ok: 'bg-[var(--ok)]',
  warn: 'bg-[var(--warn)]',
  err: 'bg-[var(--err)]',
  info: 'bg-[var(--info)]',
  mute: 'bg-[var(--ink-3)]',
  craft: 'bg-[var(--craft)]',
};

const TONE_EDGE: Record<PillTone, string> = {
  ok: 'border-s-[var(--ok)]',
  warn: 'border-s-[var(--warn)]',
  err: 'border-s-[var(--err)]',
  info: 'border-s-[var(--info)]',
  mute: 'border-s-[var(--ink-3)]',
  craft: 'border-s-[var(--craft)]',
};

const TONE_SURFACE: Record<PillTone, string> = {
  ok: 'bg-[var(--ok-soft)] text-[var(--ok)]',
  warn: 'bg-[var(--warn-soft)] text-[var(--warn)]',
  err: 'bg-[var(--err-soft)] text-[var(--err)]',
  info: 'bg-[var(--info-soft)] text-[var(--info)]',
  mute: 'bg-[var(--surface-tint)] text-[var(--ink-2)]',
  craft: 'bg-[var(--craft-soft)] text-[var(--craft)]',
};

/** Viewer chrome controls sit on the dark 3D stage, so they get their own
 * dark-surface treatment instead of the light secondary button. */
const DARK_BTN =
  'inline-flex min-h-[44px] items-center justify-center gap-1.5 rounded-[var(--r-sm)] border border-white/15 bg-white/5 px-3 text-xs font-semibold text-white/80 transition-colors hover:border-white/35 hover:bg-white/10 hover:text-white focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-white/50 disabled:opacity-50';

function useAssetGeometry(assetId: string | null, fileName: string | null, enabled: boolean) {
  const [geometry, setGeometry] = useState<THREE.BufferGeometry | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [loading, setLoading] = useState(false);
  const ref = useRef<THREE.BufferGeometry | null>(null);
  const parsable = fileName ? isParsableModel(fileName) : false;
  useEffect(() => {
    setGeometry(null);
    setError(null);
    if (!enabled || !assetId || !fileName || !parsable) return;
    let cancelled = false;
    setLoading(true);
    apiDownload(`/files/${assetId}/content`)
      .then((blob) => blob.arrayBuffer())
      .then((buffer) => parseModelGeometry(fileName, buffer))
      .then((next) => {
        if (cancelled) { next.dispose(); return; }
        ref.current?.dispose();
        ref.current = next;
        setGeometry(next);
      })
      .catch((err: unknown) => { if (!cancelled) setError(err); })
      .finally(() => { if (!cancelled) setLoading(false); });
    return () => { cancelled = true; };
  }, [assetId, fileName, enabled, parsable]);
  useEffect(() => () => { ref.current?.dispose(); ref.current = null; }, []);
  return { geometry, error, loading, parsable };
}

export function ReviewRoomPage() {
  const { t } = useLang();
  const navigate = useNavigate();
  const { orgId, sessionId } = useParams();
  const [params] = useSearchParams();
  const newMode = !sessionId;
  const caseId = params.get('caseId') ?? '';
  const assetId = params.get('assetId') ?? '';
  const members = useApi<Member[]>(orgId ? `/orgs/${orgId}/members` : null);
  const design = useApi<DesignWorkspace>(newMode && caseId ? `/cases/${caseId}/design-workspace` : null);
  const session = useApi<SessionDetails>(sessionId ? `/review-sessions/${sessionId}` : null);

  const [title, setTitle] = useState('');
  const [scope, setScope] = useState('');
  const [revisionId, setRevisionId] = useState('');
  const [invited, setInvited] = useState<string[]>([]);
  const [createError, setCreateError] = useState<unknown>(null);
  const [creating, setCreating] = useState(false);

  const selectedAsset = design.data?.assets.find((a) => a.assetId === assetId) ?? null;
  const memberName = useCallback((id: string) => {
    return (members.data ?? []).find((m) => m.membershipId === id)?.userName ?? id.slice(0, 8);
  }, [members.data]);

  useEffect(() => {
    if (!newMode || !selectedAsset || title) return;
    setTitle(selectedAsset.fileName);
  }, [newMode, selectedAsset, title]);

  async function createSession() {
    // The session must pin a real, resolved asset version — never a bare id.
    if (!caseId || !assetId || !orgId || !selectedAsset) return;
    setCreating(true);
    setCreateError(null);
    try {
      const created = await api<{ sessionId: string }>(`/cases/${caseId}/review-sessions`, {
        method: 'POST',
        body: JSON.stringify({
          assetId, title: title.trim(), scope: scope.trim() || null,
          designRevisionId: revisionId || null, invitedMembershipIds: invited,
        }),
      });
      navigate(`/org/${orgId}/reviews/${created.sessionId}`);
    } catch (err) {
      setCreateError(err);
    } finally {
      setCreating(false);
    }
  }

  if (newMode) {
    if (!caseId || !assetId) {
      return (
        <Page title={t.rvNewTitle} eyebrow={<Link to={`/org/${orgId}/studio`} className="inline-flex items-center gap-1 hover:underline"><BackArrow /> {t.rvBackToStudio}</Link>}>
          <Empty>{t.rvNoCaseAsset}</Empty>
          <div className="mt-3 flex justify-center">
            <SecondaryButton onClick={() => navigate(`/org/${orgId}/studio`)}>{t.rvOpenStudio}</SecondaryButton>
          </div>
        </Page>
      );
    }
    return (
      <Page
        title={t.rvNewTitle}
        eyebrow={<Link to={`/org/${orgId}/studio?caseId=${caseId}&assetId=${assetId}`} className="inline-flex items-center gap-1 hover:underline"><BackArrow /> {t.rvBackToStudio}</Link>}
        description={t.rvNewSessionHint}
        actions={<Button disabled={creating || !selectedAsset || title.trim().length < 3} onClick={() => void createSession()}>{creating ? t.saving : t.rvCreateAndOpen}</Button>}
      >
        <div className="grid gap-3 lg:grid-cols-[minmax(0,1fr)_22rem]">
          <Section title={t.rvCreateSession} hint={t.rvCreateSessionHint}>
            <div className="grid gap-3">
              <Field label={t.rvTitleLabel}><TextInput value={title} onChange={(e) => setTitle(e.target.value)} placeholder={t.rvTitlePlaceholder} /></Field>
              <Field label={t.rvScope}><TextArea value={scope} onChange={(e) => setScope(e.target.value)} placeholder={t.rvScopePlaceholder} /></Field>
              {(design.data?.revisions?.length ?? 0) > 0 ? (
                <Field label={t.rvDesignRevision}>
                  <Select value={revisionId} onChange={(e) => setRevisionId(e.target.value)}>
                    <option value="">{t.rvNone}</option>
                    {(design.data?.revisions ?? []).map((r) => (
                      <option key={r.revisionId} value={r.revisionId}>r{r.revisionNumber} · {r.changeSummary.slice(0, 60)}</option>
                    ))}
                  </Select>
                </Field>
              ) : null}
              <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 text-xs">
                <p className="font-semibold">{t.rvPinnedVersion}</p>
                {design.loading && !design.data ? (
                  <div className="mt-1"><Skeleton lines={1} /></div>
                ) : design.error && !design.data ? (
                  <div className="mt-1"><ErrorBox error={design.error} onRetry={design.refresh} /></div>
                ) : (
                  <>
                    {design.error ? (
                      <div className="mb-1"><ErrorBox error={design.error} onRetry={design.refresh} /></div>
                    ) : null}
                    <p className="tnum mt-1" dir="ltr">v{selectedAsset?.version ?? '—'} · {selectedAsset?.fileName ?? assetId}</p>
                    <p className="tnum mt-0.5 break-all st-faint" dir="ltr">{assetId}</p>
                    {!selectedAsset ? <p className="mt-1 st-mute">{t.unavailable}</p> : null}
                  </>
                )}
                <p className="mt-1 st-mute">{t.rvPinnedNotice}</p>
              </div>
              {createError ? <ErrorBox error={createError} /> : null}
            </div>
          </Section>
          <Section title={t.rvSelectParticipants} hint={`${invited.length} ${t.rvSelected}`}>
            {members.loading && !members.data ? <Skeleton lines={4} /> : members.error && !members.data ? (
              <ErrorBox error={members.error} onRetry={members.refresh} />
            ) : (
              <>
                {/* Refresh failure with a roster on screen: keep the known people
                    and flag the list as possibly stale. */}
                {members.error ? <div className="mb-2"><ErrorBox error={members.error} onRetry={members.refresh} /></div> : null}
                {(members.data ?? []).filter((m) => m.status !== 'Removed').length === 0 ? (
                  <p className="text-xs st-mute">{t.rvNoParticipants}</p>
                ) : (
                  <ul className="flex max-h-[26rem] flex-col gap-1.5 overflow-auto">
                    {(members.data ?? []).filter((m) => m.status !== 'Removed').map((m) => (
                      <li key={m.membershipId}>
                        <label className="flex items-center gap-2 rounded-[var(--r-sm)] border border-[var(--border)] p-2 text-xs">
                          <input type="checkbox" checked={invited.includes(m.membershipId)}
                            onChange={(e) => setInvited((prev) => e.target.checked
                              ? [...prev, m.membershipId]
                              : prev.filter((id) => id !== m.membershipId))} />
                          <span className="min-w-0 truncate font-medium">{m.userName}</span>
                        </label>
                      </li>
                    ))}
                  </ul>
                )}
              </>
            )}
          </Section>
        </div>
      </Page>
    );
  }

  if (session.loading && !session.data) return <Page title={t.rvTitle}><Skeleton lines={8} /></Page>;
  if (session.error && !session.data) return <Page title={t.rvTitle}><ErrorBox error={session.error} onRetry={session.refresh} /></Page>;
  if (!session.data) return <Page title={t.rvTitle}><Empty /></Page>;

  return (
    <ReviewSessionWorkspace
      orgId={orgId ?? ''}
      session={session.data}
      refreshSession={session.refresh}
      memberName={memberName}
      members={members.data ?? []}
    />
  );
}

function ReviewSessionWorkspace({
  orgId, session, refreshSession, memberName, members,
}: {
  orgId: string;
  session: SessionDetails;
  refreshSession: () => void;
  memberName: (id: string) => string;
  members: Member[];
}) {
  const { t, lang } = useLang();
  const [selectedItemId, setSelectedItemId] = useState<string | null>(session.items[0]?.itemId ?? null);
  const [adding, setAdding] = useState(false);
  const [anchorMode, setAnchorMode] = useState(false);
  const [activePreset, setActivePreset] = useState<string | null>(null);
  const [pendingAnchor, setPendingAnchor] = useState<AnchorDraft | null>(null);
  const [filter, setFilter] = useState<'all' | 'open' | 'closed'>('all');
  const [search, setSearch] = useState('');
  const [actionError, setActionError] = useState<unknown>(null);
  const [statusMessage, setStatusMessage] = useState('');
  const [presence, setPresence] = useState<PresenceResult | null>(null);
  const [modelStats, setModelStats] = useState<{ triangles: number; vertices: number } | null>(null);
  const [inviteId, setInviteId] = useState('');
  const [joined, setJoined] = useState(false);
  const handleRef = useRef<ViewportHandle | null>(null);
  const [connectionId] = useState(() => {
    const key = `dl.review.connection.${session.sessionId}`;
    try {
      const existing = sessionStorage.getItem(key);
      if (existing) return existing;
      const next = crypto.randomUUID();
      sessionStorage.setItem(key, next);
      return next;
    } catch {
      return crypto.randomUUID();
    }
  });
  const joinRequested = useRef(false);

  const itemDetail = useApi<ItemDetails>(
    selectedItemId ? `/review-sessions/${session.sessionId}/items/${selectedItemId}` : null,
  );
  const measurements = useApi<{ measurements: MeasurementSummary[] }>(
    adding ? `/cases/${session.caseId}/precision-measurements?assetId=${session.assetId}` : null,
  );
  const analyses = useApi<AnalysisList>(adding ? `/assets/${session.assetId}/mesh-analysis` : null);
  const comparisons = useApi<ComparisonWorkspace>(adding ? `/assets/${session.assetId}/mesh-comparisons` : null);

  const [form, setForm] = useState({
    category: 'Observation', title: '', body: '', tooth: '',
    measurementId: '', analysisId: '', findingId: '', comparisonId: '', assigneeMembershipId: '',
  });
  const [findingAnalysisId, setFindingAnalysisId] = useState('');
  const findings = useApi<AnalysisDetails>(findingAnalysisId ? `/assets/${session.assetId}/mesh-analysis/${findingAnalysisId}` : null);
  const [commentBody, setCommentBody] = useState('');
  const [replyTo, setReplyTo] = useState<string | null>(null);
  const [assignId, setAssignId] = useState('');
  const [resolutionNote, setResolutionNote] = useState('');
  const [busy, setBusy] = useState(false);

  const geometry = useAssetGeometry(session.assetId, session.assetFileName, true);
  const webgl = useMemo(() => webglAvailable(), []);
  const participants = session.participants.filter((p) => p.status !== 'Removed');
  const sessionOpen = session.status === 'Open';

  useEffect(() => {
    // Closed sessions are read-only; drop write-mode UI state on transition.
    if (!sessionOpen) {
      setAnchorMode(false);
      setAdding(false);
      setPendingAnchor(null);
    }
  }, [sessionOpen]);

  useEffect(() => {
    // Assignment select reflects the item's current active assignment so
    // pressing Assign without changing it is a no-op rather than an unassign.
    const active = itemDetail.data?.assignments.filter((a) => !a.endedAtUtc).at(-1) ?? null;
    setAssignId(active?.assignedToMembershipId ?? '');
  }, [selectedItemId, itemDetail.data]);

  useEffect(() => {
    if (!geometry.geometry) return;
    const timer = window.setTimeout(() => handleRef.current?.fit(), 120);
    return () => window.clearTimeout(timer);
  }, [geometry.geometry]);

  useEffect(() => {
    if (joinRequested.current) return;
    joinRequested.current = true;
    api<SessionDetails>(`/review-sessions/${session.sessionId}/join`, { method: 'POST', body: '{}' })
      .then(() => { setJoined(true); refreshSession(); })
      .catch((err: unknown) => { setJoined(true); setActionError(err); });
  }, [session.sessionId, refreshSession]);

  useEffect(() => {
    if (!joined) return;
    let cancelled = false;
    const beat = () => {
      api<PresenceResult>(`/review-sessions/${session.sessionId}/presence/heartbeat`, {
        method: 'POST', body: JSON.stringify({ connectionId }),
      }).then((next) => { if (!cancelled) setPresence(next); }).catch(() => { /* transient */ });
    };
    beat();
    const timer = window.setInterval(beat, 10_000);
    return () => {
      cancelled = true;
      window.clearInterval(timer);
      void api(`/review-sessions/${session.sessionId}/presence/leave`, {
        method: 'POST', body: JSON.stringify({ connectionId }),
      }).catch(() => { /* leaving is best-effort */ });
    };
  }, [joined, session.sessionId, connectionId]);

  const anchoredItems = useMemo(() => session.items.filter((i) => i.anchor), [session.items]);
  const markers = useMemo(() => anchoredItems.map((i) => ({
    x: i.anchor!.x, y: i.anchor!.y, z: i.anchor!.z,
  })), [anchoredItems]);
  const markerStates = useMemo(() => anchoredItems.map((i) =>
    i.status === 'Open' || i.status === 'InDiscussion'), [anchoredItems]);

  const visibleItems = useMemo(() => {
    const q = search.trim().toLowerCase();
    return session.items.filter((item) => {
      if (filter === 'open' && item.status !== 'Open' && item.status !== 'InDiscussion') return false;
      if (filter === 'closed' && item.status !== 'Resolved' && item.status !== 'Dismissed') return false;
      if (!q) return true;
      return item.title.toLowerCase().includes(q) || item.category.toLowerCase().includes(q)
        || item.body.toLowerCase().includes(q) || (item.tooth ?? '').toLowerCase().includes(q);
    });
  }, [session.items, filter, search]);

  const selectedItem = session.items.find((i) => i.itemId === selectedItemId) ?? null;
  const activeAssigneeId = itemDetail.data?.assignments.filter((a) => !a.endedAtUtc).at(-1)?.assignedToMembershipId ?? '';
  const itemComments = itemDetail.data?.comments ?? [];
  const presenceById = new Map((presence?.participants ?? []).map((p) => [p.membershipId, p]));
  const onlineCount = participants.filter((p) => presenceById.get(p.membershipId)?.online).length;

  useEffect(() => {
    if (!selectedItem?.anchor) return;
    handleRef.current?.focusPoint({ x: selectedItem.anchor.x, y: selectedItem.anchor.y, z: selectedItem.anchor.z });
  }, [selectedItem?.itemId, selectedItem?.anchor]);

  const categoryLabel = (value: string) => {
    switch (value) {
      case 'Question': return t.rvCategoryQuestion;
      case 'Concern': return t.rvCategoryConcern;
      case 'Measurement': return t.rvCategoryMeasurement;
      case 'Finding': return t.rvCategoryFinding;
      case 'Comparison': return t.rvCategoryComparison;
      default: return t.rvCategoryObservation;
    }
  };
  const statusLabel = (value: string) => {
    switch (value) {
      case 'InDiscussion': return t.rvInDiscussion;
      case 'Resolved': return t.rvResolved;
      case 'Dismissed': return t.rvDismissed;
      default: return t.rvOpenItem;
    }
  };
  const statusTone = (value: string): 'ok' | 'warn' | 'info' | 'mute' =>
    value === 'Resolved' ? 'ok' : value === 'Dismissed' ? 'mute' : value === 'InDiscussion' ? 'info' : 'warn';
  const sessionStatusLabel = (value: string) =>
    value === 'Open' ? t.rvOpenOnly : value === 'Closed' ? t.rvResolvedOnly : value;
  const actionLabel = (action: string) => {
    switch (action) {
      case 'session-created': return t.rvActCreated;
      case 'participant-invited': return t.rvActInvited;
      case 'participant-joined': return t.rvActJoined;
      case 'participant-left': return t.rvActLeft;
      case 'item-created': return t.rvActItem;
      case 'comment-added': return t.rvActComment;
      case 'assigned': return t.rvActAssigned;
      case 'status-changed': return t.rvActStatus;
      case 'session-closed': return t.rvActClosed;
      case 'session-reopened': return t.rvActReopened;
      default: return auditActionLabel(action, lang);
    }
  };

  async function saveItem() {
    if (!sessionOpen || form.title.trim().length < 3) return;
    setBusy(true);
    setActionError(null);
    try {
      const anchor = pendingAnchor ? {
        assetId: session.assetId, assetVersion: session.assetVersion, sha256: session.assetSha256,
        x: pendingAnchor.x, y: pendingAnchor.y, z: pendingAnchor.z, faceIndex: pendingAnchor.faceIndex,
      } : null;
      const created = await api<ItemDetails>(`/review-sessions/${session.sessionId}/items`, {
        method: 'POST',
        body: JSON.stringify({
          category: form.category, title: form.title.trim(), body: form.body.trim() || null,
          tooth: form.tooth.trim() || null, anchor,
          measurementId: form.measurementId || null,
          meshAnalysisId: form.analysisId || null,
          meshFindingId: form.findingId || null,
          comparisonId: form.comparisonId || null,
          assigneeMembershipId: form.assigneeMembershipId || null,
        }),
      });
      setSelectedItemId(created.item.itemId);
      setAdding(false);
      setAnchorMode(false);
      setPendingAnchor(null);
      setForm({
        category: 'Observation', title: '', body: '', tooth: '',
        measurementId: '', analysisId: '', findingId: '', comparisonId: '', assigneeMembershipId: '',
      });
      setFindingAnalysisId('');
      setStatusMessage(t.rvItemSaved);
      refreshSession();
    } catch (err) {
      setActionError(err);
    } finally {
      setBusy(false);
    }
  }

  async function addComment() {
    if (!selectedItemId || !sessionOpen || commentBody.trim().length === 0) return;
    setBusy(true);
    setActionError(null);
    try {
      await api(`/review-sessions/${session.sessionId}/items/${selectedItemId}/comments`, {
        method: 'POST', body: JSON.stringify({ body: commentBody.trim(), parentCommentId: replyTo }),
      });
      setCommentBody('');
      setReplyTo(null);
      setStatusMessage(t.rvCommentAdded);
      itemDetail.refresh();
      refreshSession();
    } catch (err) {
      setActionError(err);
    } finally {
      setBusy(false);
    }
  }

  async function assignItem() {
    if (!selectedItemId || !sessionOpen || assignId === activeAssigneeId) return;
    setBusy(true);
    setActionError(null);
    try {
      await api(`/review-sessions/${session.sessionId}/items/${selectedItemId}/assign`, {
        method: 'POST', body: JSON.stringify({ assigneeMembershipId: assignId || null, note: null }),
      });
      setStatusMessage(assignId ? t.rvAssignedTo.replace('{name}', memberName(assignId)) : t.rvUnassignedNotice);
      itemDetail.refresh();
      refreshSession();
    } catch (err) {
      setActionError(err);
    } finally {
      setBusy(false);
    }
  }

  async function changeStatus(status: 'Resolved' | 'Dismissed' | 'Open') {
    if (!selectedItemId || !sessionOpen) return;
    if (status !== 'Open' && resolutionNote.trim().length < 3) return;
    setBusy(true);
    setActionError(null);
    try {
      await api(`/review-sessions/${session.sessionId}/items/${selectedItemId}/status`, {
        method: 'POST',
        body: JSON.stringify({ status, note: resolutionNote.trim() || null }),
      });
      setResolutionNote('');
      setStatusMessage(status === 'Resolved' ? t.rvItemResolved : status === 'Open' ? t.rvItemReopened : t.rvDismissed);
      itemDetail.refresh();
      refreshSession();
    } catch (err) {
      setActionError(err);
    } finally {
      setBusy(false);
    }
  }

  async function closeSession() {
    setBusy(true);
    setActionError(null);
    try {
      await api(`/review-sessions/${session.sessionId}/close`, { method: 'POST', body: '{}' });
      setStatusMessage(t.rvSessionClosed);
      refreshSession();
    } catch (err) {
      setActionError(err);
    } finally {
      setBusy(false);
    }
  }

  async function reopenSession() {
    setBusy(true);
    setActionError(null);
    try {
      await api(`/review-sessions/${session.sessionId}/reopen`, { method: 'POST', body: '{}' });
      setStatusMessage(t.rvSessionReopened);
      refreshSession();
    } catch (err) {
      setActionError(err);
    } finally {
      setBusy(false);
    }
  }

  async function inviteParticipant() {
    if (!inviteId) return;
    setBusy(true);
    setActionError(null);
    try {
      await api(`/review-sessions/${session.sessionId}/participants`, {
        method: 'POST', body: JSON.stringify({ membershipId: inviteId }),
      });
      setInviteId('');
      refreshSession();
    } catch (err) {
      setActionError(err);
    } finally {
      setBusy(false);
    }
  }

  const inviteCandidates = members.filter((m) =>
    m.status !== 'Removed' && !participants.some((p) => p.membershipId === m.membershipId));

  const models = useMemo<ViewportModel[] | null>(() => {
    if (!geometry.geometry) return null;
    return [{
      id: 'review-mesh', geometry: geometry.geometry, visible: true, color: 0xd8dee6, opacity: 1,
      renderMode: 'solid', position: { x: 0, y: 0, z: 0 }, rotationY: 0, rotationX: 0,
    }];
  }, [geometry.geometry]);

  return (
    <Page
      title={session.title}
      eyebrow={(
        <Link to={`/org/${orgId}/studio?caseId=${session.caseId}&assetId=${session.assetId}`} className="inline-flex items-center gap-1 hover:underline">
          <BackArrow /> {t.rvBackToStudio}
        </Link>
      )}
      description={session.scope || t.rvSubtitle}
      actions={(
        <div className="flex flex-wrap items-center gap-2">
          <Pill tone={session.status === 'Open' ? 'ok' : 'mute'}>{sessionStatusLabel(session.status)}</Pill>
          {session.status === 'Open' ? (
            <SecondaryButton disabled={busy} onClick={() => void closeSession()}>{t.rvCloseSession}</SecondaryButton>
          ) : (
            <SecondaryButton disabled={busy} onClick={() => void reopenSession()}>{t.rvReopenSession}</SecondaryButton>
          )}
        </div>
      )}
    >
      <div className="mb-3 flex flex-wrap items-center gap-x-3 gap-y-2 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5 shadow-[var(--shadow-1)]">
        <span className="tnum inline-flex items-center rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2 py-0.5 text-[0.68rem] font-semibold" dir="ltr">
          v{session.assetVersion}
        </span>
        <span className="tnum text-[0.7rem] st-faint">{session.caseNumber}</span>
        <span className="text-[0.7rem] st-faint">
          {t.rvDesignRevision}: {session.designRevisionNumber ? `r${session.designRevisionNumber}` : t.rvNone}
        </span>
        <span className="text-[0.7rem] st-faint">{t.rvOpenItems}: <span className="tnum font-semibold">{session.items.filter((i) => i.status === 'Open' || i.status === 'InDiscussion').length}</span></span>
        <span className="text-[0.7rem] st-faint">{t.rvResolvedItems}: <span className="tnum font-semibold">{session.items.filter((i) => i.status === 'Resolved').length}</span></span>
        <div className="ms-auto flex min-w-0 flex-wrap items-center gap-1.5">
          <span className="text-[0.65rem] font-semibold st-faint">
            {t.rvActiveParticipants} <span className="tnum">{onlineCount}/{participants.length}</span>
          </span>
          <ul className="flex flex-wrap items-center gap-1">
            {participants.map((p) => {
              const online = !!presenceById.get(p.membershipId)?.online;
              return (
                <li
                  key={p.membershipId}
                  title={`${memberName(p.membershipId)} · ${!presence ? t.loading : online ? t.rvOnline : t.rvOffline}`}
                  className={`flex items-center gap-1.5 rounded-[var(--r-pill)] border py-0.5 pe-2 ps-0.5 ${online ? 'border-[var(--ok)]/40 bg-[var(--ok-soft)]' : 'border-[var(--border)] bg-[var(--bg)]'}`}
                >
                  <span aria-hidden className="relative grid h-6 w-6 shrink-0 place-items-center rounded-full bg-[var(--surface)] text-[0.58rem] font-bold st-mute">
                    {monogram(memberName(p.membershipId))}
                    <span className={`absolute -bottom-0.5 -end-0.5 h-1.5 w-1.5 rounded-full ring-2 ring-[var(--surface)] ${online ? 'bg-[var(--ok)]' : 'bg-[var(--border-strong)]'}`} />
                  </span>
                  <span className="max-w-[7rem] truncate text-[0.68rem] font-medium">{memberName(p.membershipId)}</span>
                </li>
              );
            })}
          </ul>
        </div>
      </div>

      <div className="grid items-start gap-3 xl:grid-cols-[19rem_minmax(0,1fr)] 2xl:grid-cols-[19rem_minmax(0,1fr)_23rem]">
        <div className="order-2 flex min-w-0 flex-col gap-3 xl:order-1">
          <section aria-label={t.rvItems} className="min-w-0 overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
            <div className="border-b border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5">
              <div className="flex items-center justify-between gap-2">
                <h2 className="font-display text-sm font-bold tracking-tight">{t.rvItems}</h2>
                <span className="tnum rounded-[var(--r-pill)] bg-[var(--surface)] px-2 py-0.5 text-[0.66rem] font-semibold st-mute">
                  {visibleItems.length}/{session.items.length}
                </span>
              </div>
              <TextInput
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                placeholder={t.rvSearchPlaceholder}
                aria-label={t.rvSearch}
                className="mt-2 text-sm"
              />
              <div role="group" aria-label={t.rvFilters} className="mt-1.5 grid grid-cols-3 gap-0.5 rounded-[var(--r-sm)] bg-[var(--bg-deep)] p-0.5">
                {([
                  ['all', t.rvAll],
                  ['open', t.rvOpenOnly],
                  ['closed', t.rvResolvedOnly],
                ] as const).map(([key, label]) => (
                  <button
                    key={key}
                    type="button"
                    aria-pressed={filter === key}
                    onClick={() => setFilter(key)}
                    className={`min-h-[44px] truncate rounded-[var(--r-sm)] px-1 text-[0.68rem] font-semibold transition-colors ${filter === key
                      ? 'bg-[var(--surface)] text-[var(--accent-ink)] shadow-[var(--shadow-1)]'
                      : 'text-[var(--ink-2)] hover:text-[var(--ink)]'}`}
                  >
                    {label}
                  </button>
                ))}
              </div>
            </div>

            {visibleItems.length === 0 ? (
              <p className="px-3 py-6 text-center text-xs st-mute">{t.rvNoItems}</p>
            ) : (
              <ul className="flex max-h-[52dvh] flex-col gap-1.5 overflow-auto p-2">
                {visibleItems.map((item) => {
                  const tone = statusTone(item.status);
                  const active = selectedItemId === item.itemId;
                  return (
                    <li key={item.itemId}>
                      <button
                        type="button"
                        onClick={() => { setSelectedItemId(item.itemId); setAdding(false); }}
                        aria-pressed={active}
                        className={`group w-full min-h-[44px] rounded-[var(--r-md)] border p-2.5 text-start transition-[background-color,border-color,box-shadow] duration-[var(--dur-std)] ${active
                          ? 'border-[var(--accent)] bg-[var(--accent-soft)] shadow-[0_0_0_2px_var(--accent-soft)]'
                          : 'border-[var(--border)] bg-[var(--surface)] hover:border-[var(--border-strong)] hover:bg-[var(--surface-tint)]'}`}
                      >
                        <div className="flex items-start justify-between gap-2">
                          <span className="line-clamp-2 min-w-0 text-[0.8rem] font-semibold leading-snug">{item.title}</span>
                          <span aria-hidden className={`mt-1 h-2 w-2 shrink-0 rounded-full ${TONE_DOT[tone]}`} />
                        </div>
                        <div className="mt-1.5 flex flex-wrap items-center gap-1">
                          <span className="rounded-[var(--r-pill)] bg-[var(--bg)] px-1.5 py-0.5 text-[0.6rem] font-semibold st-mute">{categoryLabel(item.category)}</span>
                          {item.tooth ? <span className="tnum rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-1.5 py-0.5 text-[0.6rem] font-semibold st-faint">{item.tooth}</span> : null}
                          {item.anchor ? <span className="rounded-[var(--r-pill)] bg-[var(--info-soft)] px-1.5 py-0.5 text-[0.6rem] font-semibold text-[var(--info)]">3D</span> : null}
                          {item.status !== 'Open' ? <span className={`rounded-[var(--r-pill)] px-1.5 py-0.5 text-[0.6rem] font-semibold ${TONE_SURFACE[tone]}`}>{statusLabel(item.status)}</span> : null}
                        </div>
                        <div className="mt-1.5 flex items-center justify-between gap-2 text-[0.62rem] st-faint">
                          <span className="truncate">{item.assigneeMembershipId ? memberName(item.assigneeMembershipId) : t.rvUnassigned}</span>
                          <span className="tnum shrink-0">{item.commentCount} {t.rvReplies}</span>
                        </div>
                      </button>
                    </li>
                  );
                })}
              </ul>
            )}

            <div className="border-t border-[var(--border)] p-2">
              <Button
                className="w-full"
                disabled={session.status !== 'Open'}
                onClick={() => { setAdding(true); setAnchorMode(true); }}
              >
                <span aria-hidden>+</span> {t.rvAddItem}
              </Button>
              {session.status !== 'Open' ? <p className="mt-1 text-center text-[0.62rem] st-faint">{t.rvSessionClosed}</p> : null}
            </div>
          </section>

          <Section title={t.rvSession} hint={t.rvSessionHint}>
            <dl className="grid grid-cols-2 gap-x-3 gap-y-2 text-xs">
              <div className="min-w-0"><dt className="text-[0.62rem] st-faint">{t.rvCase}</dt><dd className="tnum truncate font-semibold">{session.caseNumber}</dd></div>
              <div className="min-w-0"><dt className="text-[0.62rem] st-faint">{t.rvVersion}</dt><dd className="tnum font-semibold" dir="ltr">v{session.assetVersion}</dd></div>
              <div className="col-span-2 min-w-0"><dt className="text-[0.62rem] st-faint">{t.rvAsset}</dt><dd className="truncate font-medium">{session.assetFileName}</dd></div>
              <div className="min-w-0"><dt className="text-[0.62rem] st-faint">{t.rvDesignRevision}</dt><dd className="font-medium">{session.designRevisionNumber ? `r${session.designRevisionNumber}` : t.rvNone}</dd></div>
              <div className="min-w-0"><dt className="text-[0.62rem] st-faint">{t.rvCreatedBy}</dt><dd className="truncate font-medium">{memberName(session.createdByMembershipId)}</dd></div>
              <div className="col-span-2 min-w-0"><dt className="text-[0.62rem] st-faint">{t.rvCreatedAt}</dt><dd className="tnum font-medium">{formatDateTime(session.createdAtUtc, lang)}</dd></div>
            </dl>
            <div className="mt-3 rounded-[var(--r-sm)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] p-2">
              <p className="text-[0.62rem] font-semibold st-mute">{t.rvPinnedNotice}</p>
              <p className="tnum mt-1 break-all text-[0.58rem] st-faint" dir="ltr">{session.assetSha256}</p>
              <p className="mt-1 text-[0.6rem] st-faint">{t.rvSecurityNote}</p>
            </div>
          </Section>

          {session.newerVersion ? (
            <div className="rounded-[var(--r-md)] border border-[var(--warn)]/45 border-s-[3px] border-s-[var(--warn)] bg-[var(--warn-soft)] p-3 text-xs">
              <p className="font-semibold text-[var(--warn)]">{t.rvNewerVersion}</p>
              <p className="mt-1 st-mute">{t.rvNewerVersionBody.replace('{version}', String(session.assetVersion))}</p>
              <p className="tnum mt-1 text-[0.65rem]" dir="ltr">v{session.newerVersion.version} · {session.newerVersion.fileName}</p>
              <Link className="mt-2 inline-flex min-h-[44px] items-center font-semibold underline underline-offset-2"
                to={`/org/${orgId}/assets/${session.newerVersion.assetId}/compare`}>
                {t.rvOpenComparison}
              </Link>
            </div>
          ) : null}

          <Section title={t.rvParticipants} hint={`${participants.length}`}>
            <ul className="flex flex-col gap-1.5 text-xs">
              {participants.map((p) => {
                const live = presenceById.get(p.membershipId);
                const online = !!live?.online;
                return (
                  <li key={p.membershipId} className="flex items-start gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2">
                    <span aria-hidden className="relative grid h-8 w-8 shrink-0 place-items-center rounded-full bg-[var(--surface-tint)] text-[0.62rem] font-bold st-mute">
                      {monogram(memberName(p.membershipId))}
                      <span className={`absolute -bottom-0.5 -end-0.5 h-2 w-2 rounded-full ring-2 ring-[var(--surface)] ${online ? 'bg-[var(--ok)]' : 'bg-[var(--border-strong)]'}`} />
                    </span>
                    <div className="min-w-0 flex-1">
                      <div className="flex items-center justify-between gap-1">
                        <strong className="truncate font-semibold">{memberName(p.membershipId)}</strong>
                        <span className={`shrink-0 text-[0.6rem] font-semibold ${online ? 'text-[var(--ok)]' : 'st-faint'}`}>
                          {!presence ? t.loading : online ? t.rvOnline : t.rvOffline}
                        </span>
                      </div>
                      <p className="mt-0.5 truncate st-faint">
                        {p.role === 'Initiator' ? t.rvInitiator : p.role === 'Observer' ? t.rvObserver : t.rvReviewer}
                        {' · '}
                        {p.status === 'Joined' ? t.rvJoined : p.status === 'Invited' ? t.rvInvited : t.rvRemoved}
                        {live ? ` · ${live.connectionCount} ${t.rvConnections}` : ''}
                      </p>
                    </div>
                  </li>
                );
              })}
            </ul>
            {inviteCandidates.length > 0 ? (
              <div className="mt-2 flex gap-1.5">
                <Select value={inviteId} onChange={(e) => setInviteId(e.target.value)} aria-label={t.rvInvite}>
                  <option value="">{t.rvInvite}</option>
                  {inviteCandidates.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                </Select>
                <SecondaryButton disabled={!inviteId || busy} onClick={() => void inviteParticipant()}>{t.rvInvite}</SecondaryButton>
              </div>
            ) : null}
            <p className="mt-2 text-[0.65rem] st-faint">{t.rvPresencePolling}</p>
          </Section>

          <Section title={t.rvActivity} hint={`${session.activity.length}`}>
            {session.activity.length === 0 ? <p className="text-xs st-mute">{t.rvNoActivity}</p> : (
              <div className="max-h-56 overflow-auto pe-1">
                <Timeline items={session.activity.map((a) => ({
                  key: a.activityId,
                  title: <span className="text-xs font-semibold">{actionLabel(a.action)}</span>,
                  meta: <span className="tnum">{memberName(a.actorMembershipId)} · {formatDateTime(a.createdAtUtc, lang)}</span>,
                  tone: 'mute' as const,
                }))} />
              </div>
            )}
          </Section>
        </div>

        <div className="order-1 flex min-w-0 flex-col gap-3 xl:order-2">
          {actionError ? <ErrorBox error={actionError} /> : null}
          {statusMessage ? (
            <p role="status" className="flex items-center gap-2 rounded-[var(--r-sm)] border border-[var(--ok)]/40 bg-[var(--ok-soft)] px-3 py-2 text-xs font-semibold text-[var(--ok)]">
              <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-current" />
              {statusMessage}
            </p>
          ) : null}
          <div className="overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[#101722] shadow-[var(--shadow-2)]">
            <div className="flex flex-wrap items-center justify-between gap-2 border-b border-white/10 px-3 py-2">
              <div className="min-w-0">
                <p className="truncate text-xs font-semibold text-white/90" dir="ltr">{session.assetFileName}</p>
                <p className="tnum mt-0.5 text-[0.62rem] text-white/50" dir="ltr">
                  {session.caseNumber} · v{session.assetVersion}{anchoredItems.length > 0 ? ` · ${anchoredItems.length} 3D` : ''}
                </p>
              </div>
              <span className={`shrink-0 rounded-[var(--r-pill)] px-2 py-0.5 text-[0.6rem] font-semibold ${anchorMode ? 'bg-[var(--warn)] text-[#20160a]' : 'bg-white/10 text-white/60'}`}>
                {t.rvAnchorMode}
              </span>
            </div>
            <div className="h-[38dvh] min-h-[300px] xl:h-[52dvh]">
              {!webgl ? <ViewerFallback title={t.dwViewerUnavailable} body={t.dwViewerIndependent} reason="WebGL" /> :
                !geometry.parsable ? <ViewerFallback title={t.dwUnsupportedAsset} body={t.dwSelectAsset} reason={session.assetFileName} /> :
                geometry.error ? <ViewerFallback title={t.dwLoadFailed} body={t.dwSelectAsset} reason={session.assetFileName} /> :
                geometry.loading || !models ? <div className="flex h-full items-center justify-center text-sm text-white/70">{t.loading}</div> :
                <ModelViewport
                  geometry={null}
                  models={models}
                  statsModelId="review-mesh"
                  overlayModelId="review-mesh"
                  viewportLabel={session.assetFileName}
                  onHandle={(handle) => { handleRef.current = handle; }}
                  markers={markers}
                  markerStates={markerStates}
                  selectedMarker={selectedItem?.anchor ? {
                    x: selectedItem.anchor.x, y: selectedItem.anchor.y, z: selectedItem.anchor.z,
                  } : null}
                  faceSelectMode={anchorMode}
                  onFaceSelect={(_modelId, faceIndex, point) => {
                    setPendingAnchor({ x: point.x, y: point.y, z: point.z, faceIndex });
                    setAnchorMode(false);
                    setAdding(true);
                  }}
                  onStats={(stats) => setModelStats((current) =>
                    current?.triangles === stats.triangles && current?.vertices === stats.vertices
                      ? current
                      : { triangles: stats.triangles, vertices: stats.vertices })}
                  gridVisible
                  lighting="neutral"
                />}
            </div>
            <div className="flex flex-wrap items-center justify-between gap-2 border-t border-white/10 px-3 py-2">
              <div className="min-w-0 text-[0.62rem] text-white/55">
                <p aria-live="polite" className="tnum truncate">
                  {modelStats && modelStats.triangles > 0
                    ? `${t.rvModelLoaded} · ${modelStats.triangles} ${t.mcMetricTriangles} · ${modelStats.vertices} ${t.mcMetricVertices}`
                    : t.loading}
                </p>
                <p className="mt-0.5 truncate text-white/40">{t.rvViewerHint}</p>
              </div>
              <span className="flex shrink-0 flex-wrap gap-1.5" role="toolbar" aria-label={t.toolbarCamera}>
                <button type="button" className={DARK_BTN} onClick={() => { handleRef.current?.fit(); setActivePreset(null); }}>{t.rvFit}</button>
                {(['front', 'top', 'side', 'iso'] as const).map((p) => (
                  <button
                    key={p}
                    type="button"
                    aria-pressed={activePreset === p}
                    className={`${DARK_BTN} ${activePreset === p ? '!border-white/50 !bg-white/15 !text-white' : ''}`}
                    onClick={() => { handleRef.current?.setPreset(p); setActivePreset(p); }}
                  >
                    {p === 'front' ? t.dwFront : p === 'top' ? t.dwTop : p === 'side' ? t.dwSide : t.dwIso}
                  </button>
                ))}
                <button
                  type="button"
                  aria-pressed={anchorMode}
                  disabled={!sessionOpen}
                  className={`${DARK_BTN} ${anchorMode ? '!border-[var(--warn)]/70 !bg-[var(--warn)]/20 !text-white' : ''} disabled:cursor-not-allowed disabled:opacity-40`}
                  onClick={() => { setAnchorMode((v) => !v); setAdding(true); }}
                >
                  {t.rvAnchorMode}
                </button>
              </span>
            </div>
          </div>
        </div>

        <aside className="order-3 flex min-w-0 flex-col gap-3 xl:col-span-2 2xl:col-span-1">
          {!sessionOpen ? (
            <p role="status" className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-xs st-mute">
              {t.rvSessionClosed}
            </p>
          ) : null}
          {adding && sessionOpen ? (
            <Section title={t.rvAddItem} hint={t.rvAddItemHint}>
              <div className="grid gap-2">
                <Field label={t.rvCategory}>
                  <Select value={form.category} onChange={(e) => setForm((f) => ({ ...f, category: e.target.value }))}>
                    {['Observation', 'Question', 'Concern', 'Measurement', 'Finding', 'Comparison'].map((c) => (
                      <option key={c} value={c}>{categoryLabel(c)}</option>
                    ))}
                  </Select>
                </Field>
                <Field label={t.rvItemTitle}><TextInput value={form.title} onChange={(e) => setForm((f) => ({ ...f, title: e.target.value }))} /></Field>
                <Field label={t.rvItemBody}><TextArea value={form.body} onChange={(e) => setForm((f) => ({ ...f, body: e.target.value }))} /></Field>
                <Field label={t.rvTooth}><TextInput value={form.tooth} onChange={(e) => setForm((f) => ({ ...f, tooth: e.target.value }))} inputMode="numeric" /></Field>
                <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2 text-xs">
                  <p className="font-semibold">{t.rvAnchorSelected}</p>
                  {pendingAnchor ? (
                    <p className="tnum mt-1" dir="ltr">
                      {fmt(pendingAnchor.x)} · {fmt(pendingAnchor.y)} · {fmt(pendingAnchor.z)}
                      {pendingAnchor.faceIndex !== undefined && pendingAnchor.faceIndex !== null ? ` · face ${pendingAnchor.faceIndex}` : ''}
                    </p>
                  ) : <p className="mt-1 st-mute">{t.rvAnchorNotSet} — {t.rvAnchorHint}</p>}
                  <SecondaryButton className="mt-2 text-xs" disabled={!sessionOpen} onClick={() => setAnchorMode((v) => !v)}>{t.rvAnchorMode}</SecondaryButton>
                </div>
                <Field label={t.rvMeasurementOption}>
                  <Select value={form.measurementId} onChange={(e) => setForm((f) => ({ ...f, measurementId: e.target.value }))}>
                    <option value="">{t.rvNone}</option>
                    {(measurements.data?.measurements ?? []).filter((m) => !m.stale).map((m) => (
                      <option key={m.measurementId} value={m.measurementId}>{m.name} · {m.type} · {m.unitLabel}</option>
                    ))}
                  </Select>
                </Field>
                <Field label={t.rvFindingOption}>
                  <Select value={form.analysisId} onChange={(e) => {
                    setForm((f) => ({ ...f, analysisId: e.target.value, findingId: '' }));
                    setFindingAnalysisId(e.target.value);
                  }}>
                    <option value="">{t.rvNone}</option>
                    {(analyses.data?.items ?? []).filter((a) => !a.stale && a.status === 'Completed').map((a) => (
                      <option key={a.analysisId} value={a.analysisId}>{a.analysisId.slice(0, 8)} · {a.status}</option>
                    ))}
                  </Select>
                </Field>
                {findingAnalysisId ? (
                  <Field label={t.rvFinding}>
                    <Select value={form.findingId} onChange={(e) => setForm((f) => ({ ...f, findingId: e.target.value }))}>
                      <option value="">{t.rvNone}</option>
                      {(findings.data?.findings ?? []).map((f) => (
                        <option key={f.findingId} value={f.findingId}>{f.title} · {f.severity}</option>
                      ))}
                    </Select>
                  </Field>
                ) : null}
                <Field label={t.rvComparisonOption}>
                  <Select value={form.comparisonId} onChange={(e) => setForm((f) => ({ ...f, comparisonId: e.target.value }))}>
                    <option value="">{t.rvNone}</option>
                    {(comparisons.data?.history ?? []).map((c) => (
                      <option key={c.comparisonId} value={c.comparisonId}>
                        v{c.referenceVersion} → v{c.targetVersion} · {c.status}{c.symmetricMax != null ? ` · ${fmt(c.symmetricMax)}` : ''}
                      </option>
                    ))}
                  </Select>
                </Field>
                <Field label={t.rvAssignee}>
                  <Select value={form.assigneeMembershipId} onChange={(e) => setForm((f) => ({ ...f, assigneeMembershipId: e.target.value }))}>
                    <option value="">{t.rvUnassigned}</option>
                    {participants.map((p) => <option key={p.membershipId} value={p.membershipId}>{memberName(p.membershipId)}</option>)}
                  </Select>
                </Field>
                <div className="flex gap-2">
                  <Button disabled={busy || form.title.trim().length < 3} onClick={() => void saveItem()}>{t.rvSaveItem}</Button>
                  <SecondaryButton onClick={() => { setAdding(false); setAnchorMode(false); setPendingAnchor(null); }}>{t.cancel}</SecondaryButton>
                </div>
                {form.title.trim().length < 3 ? <p className="text-[0.65rem] st-faint">{t.errCheckFields}</p> : null}
              </div>
            </Section>
          ) : selectedItem && itemDetail.loading && !itemDetail.data ? (
            <Section title={selectedItem.title} hint={categoryLabel(selectedItem.category)}>
              <Skeleton lines={4} />
            </Section>
          ) : selectedItem && itemDetail.error && !itemDetail.data ? (
            <Section title={selectedItem.title} hint={categoryLabel(selectedItem.category)}>
              <ErrorBox error={itemDetail.error} onRetry={itemDetail.refresh} />
            </Section>
          ) : selectedItem && itemDetail.data ? (
            <section className={`min-w-0 overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] border-s-[3px] ${TONE_EDGE[statusTone(selectedItem.status)]} bg-[var(--surface)] shadow-[var(--shadow-1)]`}>
              <div className="border-b border-[var(--border)] bg-[var(--surface-tint)] px-4 py-3">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="text-[0.62rem] font-semibold uppercase tracking-wide st-faint">{categoryLabel(selectedItem.category)}</span>
                  <Pill tone={statusTone(selectedItem.status)}>{statusLabel(selectedItem.status)}</Pill>
                </div>
                <h2 className="font-display mt-1 text-[1rem] font-bold leading-snug">{selectedItem.title}</h2>
                <div className="mt-1.5 flex flex-wrap items-center gap-1.5">
                  {selectedItem.tooth ? <span className="tnum rounded-[var(--r-pill)] bg-[var(--surface)] px-2 py-0.5 text-[0.62rem] font-semibold st-mute">{selectedItem.tooth}</span> : null}
                  {selectedItem.anchor ? <span className="rounded-[var(--r-pill)] bg-[var(--info-soft)] px-2 py-0.5 text-[0.62rem] font-semibold text-[var(--info)]">3D</span> : null}
                  <span className="text-[0.62rem] st-faint">{itemComments.length} {t.rvReplies}</span>
                </div>
              </div>
              <div className="p-4">
                <p className="whitespace-pre-wrap text-sm leading-relaxed">{itemDetail.data.item.body || selectedItem.title}</p>
                {itemDetail.data.item.anchor ? (
                  <p className="tnum mt-2 w-fit rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-2 py-1 text-[0.65rem] st-mute" dir="ltr">
                    {fmt(itemDetail.data.item.anchor.x)} · {fmt(itemDetail.data.item.anchor.y)} · {fmt(itemDetail.data.item.anchor.z)}
                  </p>
                ) : <p className="mt-2 text-[0.65rem] st-faint">{t.rvAnchorNotSet}</p>}
                {itemDetail.data.item.resolutionNote ? (
                  <p className="mt-2 rounded-[var(--r-sm)] border border-[var(--ok)]/35 bg-[var(--ok-soft)] p-2 text-xs">
                    <strong>{t.rvResolutionNote}:</strong> {itemDetail.data.item.resolutionNote}
                  </p>
                ) : null}
              <div className="mt-4">
                <p className="text-[0.62rem] font-semibold uppercase tracking-wide st-faint">{t.rvEvidence}</p>
                {itemDetail.data.evidence.length === 0 ? <p className="mt-1 text-xs st-mute">{t.rvNoEvidence}</p> : (
                  <ul className="mt-1.5 flex flex-col gap-1.5">
                    {itemDetail.data.evidence.map((e) => (
                      <li key={`${e.kind}-${e.id}`} className="rounded-[var(--r-sm)] border border-[var(--border)] border-s-[2px] border-s-[var(--info)]/60 bg-[var(--surface)] p-2 text-xs">
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <strong className="min-w-0 truncate">{e.title}</strong>
                          <Pill tone="info">{e.kind}</Pill>
                        </div>
                        <p className="mt-0.5 st-mute">{e.detail}{e.unit ? ` · ${e.unit}` : ''}</p>
                        {e.kind === 'measurement' ? (
                          <Link className="mt-1 inline-flex min-h-[44px] items-center font-semibold text-[var(--accent-ink)] underline underline-offset-2"
                            to={`/org/${orgId}/cases/${session.caseId}/measure/${session.assetId}`}>{t.rvOpenEvidence}</Link>
                        ) : e.kind === 'finding' || e.kind === 'analysis' ? (
                          <Link className="mt-1 inline-flex min-h-[44px] items-center font-semibold text-[var(--accent-ink)] underline underline-offset-2"
                            to={`/org/${orgId}/assets/${session.assetId}/intelligence`}>{t.rvOpenEvidence}</Link>
                        ) : e.kind === 'comparison' ? (
                          <Link className="mt-1 inline-flex min-h-[44px] items-center font-semibold text-[var(--accent-ink)] underline underline-offset-2"
                            to={`/org/${orgId}/assets/${session.assetId}/compare`}>{t.rvOpenEvidence}</Link>
                        ) : null}
                      </li>
                    ))}
                  </ul>
                )}
              </div>
              <div className="mt-4">
                <p className="text-[0.62rem] font-semibold uppercase tracking-wide st-faint">{t.rvComments} <span className="tnum">({itemComments.length})</span></p>
                {itemComments.length === 0 ? <p className="mt-1 text-xs st-mute">{t.rvNoComments}</p> : (
                  <ol className="mt-1.5 flex max-h-72 flex-col gap-2 overflow-auto pe-1">
                    {itemComments.map((c) => {
                      const parent = c.parentCommentId
                        ? itemComments.find((x) => x.commentId === c.parentCommentId)
                        : null;
                      return (
                        <li key={c.commentId} className={c.parentCommentId ? 'ms-4 border-s-2 border-[var(--border)] ps-2.5' : ''}>
                          <div className="flex gap-2">
                            <span aria-hidden className="grid h-7 w-7 shrink-0 place-items-center rounded-full bg-[var(--surface-tint)] text-[0.58rem] font-bold st-mute">
                              {monogram(memberName(c.authorMembershipId))}
                            </span>
                            <div className="min-w-0 flex-1">
                              <div className="flex flex-wrap items-center justify-between gap-1">
                                <strong className="truncate text-xs font-semibold">{memberName(c.authorMembershipId)}</strong>
                                <span className="tnum shrink-0 text-[0.6rem] st-faint">{formatDateTime(c.createdAtUtc, lang)}</span>
                              </div>
                              {parent ? (
                                <p className="mt-0.5 truncate text-[0.6rem] st-faint">
                                  {t.rvReply}: {memberName(parent.authorMembershipId)}
                                </p>
                              ) : null}
                              <p className="mt-0.5 whitespace-pre-wrap text-xs leading-relaxed">{c.body}</p>
                              <button type="button" className="mt-0.5 inline-flex min-h-[44px] items-center text-[0.62rem] font-semibold text-[var(--accent-ink)] hover:underline" onClick={() => setReplyTo(c.commentId)}>{t.rvReply}</button>
                            </div>
                          </div>
                        </li>
                      );
                    })}
                  </ol>
                )}
                {replyTo ? <p className="mt-1 text-[0.62rem] st-faint">{t.rvReply}: {memberName(itemComments.find((c) => c.commentId === replyTo)?.authorMembershipId ?? '')}</p> : null}
                <TextArea className="mt-1.5 !min-h-[70px] text-sm" value={commentBody} onChange={(e) => setCommentBody(e.target.value)} placeholder={t.rvCommentPlaceholder} disabled={!sessionOpen || selectedItem.status === 'Resolved' || selectedItem.status === 'Dismissed'} />
                <div className="mt-1.5 flex flex-wrap gap-1.5">
                  <Button className="!min-h-[44px] !px-3 !text-xs" disabled={busy || !sessionOpen || !commentBody.trim() || selectedItem.status === 'Resolved' || selectedItem.status === 'Dismissed'} onClick={() => void addComment()}>{t.rvAddComment}</Button>
                  {replyTo ? <SecondaryButton className="!min-h-[44px] !text-xs" onClick={() => setReplyTo(null)}>{t.cancel}</SecondaryButton> : null}
                </div>
                {(selectedItem.status === 'Resolved' || selectedItem.status === 'Dismissed') ? <p className="mt-1 text-[0.62rem] st-faint">{statusLabel(selectedItem.status)}</p> : null}
              </div>

              <div className="mt-4 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
                <p className="text-[0.62rem] font-semibold uppercase tracking-wide st-faint">{t.rvAssign}</p>
                <div className="mt-1.5 flex flex-wrap gap-1.5">
                  <Select className="min-w-[8rem] flex-1" value={assignId} onChange={(e) => setAssignId(e.target.value)} aria-label={t.rvAssignee} disabled={!sessionOpen}>
                    <option value="">{t.rvUnassigned}</option>
                    {participants.map((p) => <option key={p.membershipId} value={p.membershipId}>{memberName(p.membershipId)}</option>)}
                  </Select>
                  <SecondaryButton className="!min-h-[44px] !text-xs" disabled={busy || !sessionOpen || assignId === activeAssigneeId} onClick={() => void assignItem()}>{t.rvAssign}</SecondaryButton>
                </div>
                {itemDetail.data.assignments.length > 0 ? (
                  <p className="mt-1.5 text-[0.62rem] st-faint">
                    {t.rvAssignmentHistory}: <span className="tnum">{itemDetail.data.assignments.map((a) => memberName(a.assignedToMembershipId)).join(' → ')}</span>
                  </p>
                ) : <p className="mt-1.5 text-[0.62rem] st-faint">{t.rvNoAssignments}</p>}
              </div>

              {sessionOpen ? (selectedItem.status === 'Open' || selectedItem.status === 'InDiscussion' ? (
                <div className="mt-3">
                  <p className="text-[0.62rem] font-semibold uppercase tracking-wide st-faint">{t.rvResolve}</p>
                  <TextInput className="mt-1.5 text-sm" value={resolutionNote} onChange={(e) => setResolutionNote(e.target.value)} placeholder={t.rvResolutionPlaceholder} aria-label={t.rvResolutionNote} />
                  <div className="mt-1.5 flex flex-wrap gap-1.5">
                    <Button className="!min-h-[44px] !bg-[var(--ok)] !px-3 !text-xs hover:!brightness-110" disabled={busy || resolutionNote.trim().length < 3} onClick={() => void changeStatus('Resolved')}>{t.rvResolve}</Button>
                    <SecondaryButton className="!min-h-[44px] !text-xs" disabled={busy || resolutionNote.trim().length < 3} onClick={() => void changeStatus('Dismissed')}>{t.rvDismiss}</SecondaryButton>
                  </div>
                  <p className="mt-1 text-[0.62rem] st-faint">{t.rvResolveHint}</p>
                </div>
              ) : (
                <div className="mt-3">
                  <p className="text-[0.62rem] font-semibold uppercase tracking-wide st-faint">{t.rvReopen}</p>
                  <TextInput className="mt-1.5 text-sm" value={resolutionNote} onChange={(e) => setResolutionNote(e.target.value)} placeholder={t.rvResolutionPlaceholder} aria-label={t.rvResolutionNote} />
                  <SecondaryButton className="mt-1.5 !min-h-[44px] !text-xs" disabled={busy} onClick={() => void changeStatus('Open')}>{t.rvReopen}</SecondaryButton>
                </div>
              )) : null}
              </div>
            </section>
          ) : (
            <Section title={t.rvSelectItem}>
              <p className="text-xs st-mute">{t.rvSelectItemHint}</p>
            </Section>
          )}
        </aside>
      </div>
    </Page>
  );
}
