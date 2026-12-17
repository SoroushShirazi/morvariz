// B69: personal workbench. Bounded server-side aggregation (one overview call +
// one paged bucket call at a time); every count/item derives from real authorized
// records via the recipient-pinned workbench contract. No invented states, no fake
// urgency, no cross-user data. Module visibility is a per-user device preference
// (local-only, documented); permissions remain server-side.

import { useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { api } from '../api/client';
import { useLang } from '../i18n/lang';
import { formatDate, formatDateTime } from '../i18n/format';
import type { Dict } from '../i18n/strings';
import { Empty, ErrorBox, Page, Pill, SecondaryButton, Section, Select, Skeleton, StatusText, BackArrow, FwdArrow, PAGE_SIZES, parsePageSize, useMutation } from '../components/ui';
import { useApi } from '../components/useApi';
import { readPref, usePrefsUser, writePref } from '../theme/prefs';
import { notifyNotificationsChanged } from '../notifications';

interface Overview {
  tasksOpen: number | null;
  tasksInProgress: number | null;
  tasksBlocked: number | null;
  ticketsOpen: number | null;
  ticketsInProgress: number | null;
  ticketsWaiting: number | null;
  casesMine: number | null;
  reviewsMine: number | null;
  reworkMine: number | null;
  notificationsUnread: number | null;
  tasksUnassigned: number | null;
  ticketsUnassigned: number | null;
  handoffsIncoming?: number | null;
  reworkTeam?: number | null;
}

interface WorkItem {
  kind: string;
  id: string;
  title: string;
  status: string;
  caseId?: string | null;
  caseNumber?: string | null;
  createdAtUtc: string;
  dueDate?: string | null;
  reason: string;
}

const BUCKETS = [
  'task-open', 'task-progress', 'task-blocked',
  'ticket-open', 'ticket-progress', 'ticket-waiting',
  'cases-mine', 'reviews-mine', 'rework-mine',
  'task-unassigned', 'ticket-unassigned',
  'handoff-incoming', 'rework-team',
] as const;

type Bucket = typeof BUCKETS[number];

const SECTIONS = ['tasks', 'tickets', 'cases', 'reviews', 'rework', 'team', 'notifications'] as const;
type Section = typeof SECTIONS[number];

const SECTION_BUCKETS: Record<Exclude<Section, 'notifications'>, Bucket[]> = {
  tasks: ['task-open', 'task-progress', 'task-blocked'],
  tickets: ['ticket-open', 'ticket-progress', 'ticket-waiting'],
  cases: ['cases-mine'],
  reviews: ['reviews-mine'],
  rework: ['rework-mine'],
  team: ['task-unassigned', 'ticket-unassigned', 'handoff-incoming', 'rework-team'],
};

/** Card accent only — presentation, never a claim about urgency. */
const SECTION_TONE: Record<Section, string> = {
  tasks: 'var(--info)',
  tickets: 'var(--craft)',
  cases: 'var(--ok)',
  reviews: 'var(--accent)',
  rework: 'var(--warn)',
  team: 'var(--ink-3)',
  notifications: 'var(--accent)',
};

function reasonTone(reason: string): string {
  if (reason === 'action-required' || reason === 'blocked') return 'var(--warn)';
  if (reason === 'in-progress') return 'var(--info)';
  if (reason === 'review-open') return 'var(--accent)';
  return 'var(--border-strong)';
}

function readHidden(): string[] {
  try {
    const raw = readPref('workbench');
    if (!raw) return [];
    const parsed: unknown = JSON.parse(raw);
    if (Array.isArray(parsed) && parsed.every((s) => typeof s === 'string'))
      return (parsed as string[]).filter((s) => (SECTIONS as readonly string[]).includes(s));
    return [];
  } catch {
    return [];
  }
}

export function WorkbenchPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  const view = params.get('view');
  const bucket = BUCKETS.includes(view as Bucket) ? (view as Bucket) : null;
  const page = Math.max(1, Number(params.get('page') ?? 1) || 1);
  const [size, setSize] = useState(() => parsePageSize(params.get('size')));
  const [hidden, setHidden] = useState<string[]>(readHidden);
  usePrefsUser(() => setHidden(readHidden()));

  function toggleSection(section: Section) {
    setHidden((prev) => {
      const next = prev.includes(section) ? prev.filter((s) => s !== section) : [...prev, section];
      writePref('workbench', JSON.stringify(next));
      return next;
    });
  }

  function openBucket(next: Bucket, nextPage = 1) {
    const url = new URLSearchParams();
    url.set('view', next);
    if (nextPage > 1) url.set('page', String(nextPage));
    if (size !== 25) url.set('size', String(size));
    setParams(url);
  }

  function backToOverview() {
    setParams(new URLSearchParams());
  }

  return (
    <Page title={t.workbench} eyebrow={t.navGroupWorkspace} description={t.workbenchHint}>
      {bucket ? (
        <BucketView
          orgId={orgId ?? ''}
          bucket={bucket}
          page={page}
          size={size}
          onSize={(next) => {
            setSize(next);
            openBucket(bucket, 1);
          }}
          onPage={(nextPage) => openBucket(bucket, nextPage)}
          onBack={backToOverview}
        />
      ) : (
        <OverviewView orgId={orgId ?? ''} hidden={hidden} onToggle={toggleSection} onOpen={openBucket} />
      )}
    </Page>
  );
}

function sectionTitle(section: Section, t: Dict): string {
  switch (section) {
    case 'tasks': return t.myTasks;
    case 'tickets': return t.myTickets;
    case 'cases': return t.myCases;
    case 'reviews': return t.myReviews;
    case 'rework': return t.myRework;
    case 'team': return t.teamQueue;
    case 'notifications': return t.notifications;
  }
}

function OverviewView({ orgId, hidden, onToggle, onOpen }: {
  orgId: string;
  hidden: string[];
  onToggle: (section: Section) => void;
  onOpen: (bucket: Bucket) => void;
}) {
  const { t } = useLang();
  const overview = useApi<Overview>('/workbench/overview');

  if (overview.loading && !overview.data) return <Skeleton lines={4} />;
  if (overview.error && !overview.data) return <ErrorBox error={overview.error} onRetry={overview.refresh} />;
  if (!overview.data) return <Empty>{t.noWorkItems}</Empty>;

  const data = overview.data;
  const bucketCount = (b: Bucket): number | null => {
    switch (b) {
      case 'task-open': return data.tasksOpen;
      case 'task-progress': return data.tasksInProgress;
      case 'task-blocked': return data.tasksBlocked;
      case 'ticket-open': return data.ticketsOpen;
      case 'ticket-progress': return data.ticketsInProgress;
      case 'ticket-waiting': return data.ticketsWaiting;
      case 'cases-mine': return data.casesMine;
      case 'reviews-mine': return data.reviewsMine;
      case 'rework-mine': return data.reworkMine;
      case 'task-unassigned': return data.tasksUnassigned;
      case 'ticket-unassigned': return data.ticketsUnassigned;
      case 'handoff-incoming': return data.handoffsIncoming ?? null;
      case 'rework-team': return data.reworkTeam ?? null;
    }
  };
  const visible: Section[] = SECTIONS.filter((s) => !hidden.includes(s));
  const everythingEmpty = visible.every((s) =>
    s === 'notifications' ? (data.notificationsUnread ?? 0) === 0
    : SECTION_BUCKETS[s].every((b) => (bucketCount(b) ?? 0) === 0),
  );

  return (
    <div className="flex flex-col gap-4">
      <Section
        title={t.myTasks}
        hint={t.customizeView}
        action={
          <div className="flex flex-wrap items-center gap-1.5">
            {SECTIONS.map((s) => {
              const on = !hidden.includes(s);
              return (
                <label
                  key={s}
                  className={`flex min-h-[36px] cursor-pointer items-center gap-1.5 rounded-[var(--r-pill)] border px-2.5 text-xs font-semibold transition-colors ${
                    on
                      ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                      : 'border-[var(--border)] text-[var(--ink-3)] hover:border-[var(--border-strong)]'
                  }`}
                >
                  <input
                    type="checkbox"
                    className="h-3.5 w-3.5 accent-[var(--accent)]"
                    checked={on}
                    onChange={() => onToggle(s)}
                    aria-label={`${t.customizeView}: ${s === 'notifications' ? t.notifications : sectionTitle(s, t)}`}
                  />
                  {s === 'notifications' ? t.notifications : sectionTitle(s, t)}
                </label>
              );
            })}
          </div>
        }
      >
        {overview.error ? <div className="mb-2"><ErrorBox error={overview.error} onRetry={overview.refresh} /></div> : null}
        {everythingEmpty ? <Empty>{t.workbenchEmpty}</Empty> : (
          <dl className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
            {visible.map((s) => s === 'notifications' ? (
              <div
                key="notifications"
                className="group relative overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-[var(--dur-std)] hover:border-[var(--border-strong)] hover:shadow-[var(--shadow-2)]"
              >
                <span aria-hidden className="absolute inset-y-0 start-0 w-[3px]" style={{ background: SECTION_TONE.notifications }} />
                <dt className="text-xs font-semibold st-faint">{t.notifications}</dt>
                <dd className="tnum mt-1.5 text-3xl font-bold leading-none">{data.notificationsUnread ?? '—'}</dd>
                <dd className="mt-2">
                  <Link
                    to={`/org/${orgId}/notifications`}
                    className="inline-flex min-h-[32px] items-center gap-1 text-xs font-semibold text-[var(--accent-ink)] hover:underline hover:decoration-dotted hover:underline-offset-4 dark:text-[var(--accent)]"
                  >
                    {t.viewAll} <FwdArrow />
                  </Link>
                </dd>
              </div>
            ) : SECTION_BUCKETS[s].every((b) => bucketCount(b) === null) ? null : (
              <div
                key={s}
                className="group relative overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-[var(--dur-std)] hover:border-[var(--border-strong)] hover:shadow-[var(--shadow-2)]"
              >
                <span aria-hidden className="absolute inset-y-0 start-0 w-[3px]" style={{ background: SECTION_TONE[s] }} />
                <dt className="text-xs font-semibold st-faint">{sectionTitle(s, t)}</dt>
                <dd className="mt-2 flex flex-wrap items-start gap-x-5 gap-y-2">
                  {SECTION_BUCKETS[s].map((b) => bucketCount(b) === null ? null : (
                    <button
                      key={b}
                      type="button"
                      onClick={() => onOpen(b)}
                      className="group/bucket min-h-[44px] text-start"
                    >
                      <span className="tnum block text-2xl font-bold leading-none transition-colors group-hover/bucket:text-[var(--accent-ink)]">
                        {bucketCount(b)}
                      </span>
                      <span className="mt-1 block text-[11px] font-medium st-mute transition-colors group-hover/bucket:text-[var(--accent-ink)]">
                        {bucketLabel(b, t)}
                      </span>
                    </button>
                  ))}
                </dd>
              </div>
            ))}
          </dl>
        )}
      </Section>
    </div>
  );
}

function bucketLabel(bucket: Bucket, t: Dict): string {
  switch (bucket) {
    case 'task-open': return t.wbReasonActionRequired;
    case 'task-progress': return t.wbReasonInProgress;
    case 'task-blocked': return t.wbReasonBlocked;
    case 'ticket-open': return t.wbReasonActionRequired;
    case 'ticket-progress': return t.wbReasonInProgress;
    case 'ticket-waiting': return t.wbReasonWaiting;
    case 'cases-mine': return t.wbReasonAssigned;
    case 'reviews-mine': return t.wbReasonReviewOpen;
    case 'rework-mine': return t.wbReasonActionRequired;
    case 'task-unassigned': return t.unassigned;
    case 'ticket-unassigned': return t.unassigned;
    case 'handoff-incoming': return t.wbBucketHandoffIncoming;
    case 'rework-team': return t.wbBucketReworkTeam;
  }
}

function kindLabel(kind: string, t: Dict): string {
  switch (kind) {
    case 'task': return t.wbKindTask;
    case 'ticket': return t.wbKindTicket;
    case 'case': return t.wbKindCase;
    case 'review': return t.wbKindReview;
    case 'rework': return t.wbKindRework;
    case 'handoff': return t.wbKindHandoff;
    default: return kind;
  }
}

function reasonLabel(reason: string, t: Dict): string {
  switch (reason) {
    case 'assigned': return t.wbReasonAssigned;
    case 'action-required': return t.wbReasonActionRequired;
    case 'in-progress': return t.wbReasonInProgress;
    case 'blocked': return t.wbReasonBlocked;
    case 'waiting': return t.wbReasonWaiting;
    case 'review-open': return t.wbReasonReviewOpen;
    default: return reason;
  }
}

function BucketView({ orgId, bucket, page, size, onSize, onPage, onBack }: {
  orgId: string;
  bucket: Bucket;
  page: number;
  size: number;
  onSize: (next: number) => void;
  onPage: (nextPage: number) => void;
  onBack: () => void;
}) {
  const { t, lang } = useLang();
  const list = useApi<{ items: WorkItem[]; total: number }>(
    `/workbench/items?bucket=${bucket}&page=${page}&pageSize=${size}`,
  );
  const mutation = useMutation();
  const [expandedId, setExpandedId] = useState<string | null>(null);

  async function start(item: WorkItem) {
    const path = item.kind === 'ticket' ? `/tickets/${item.id}/start` : `/tasks/${item.id}/start`;
    const ok = await mutation.run(() => api(path, { method: 'POST' }), () => {
      list.refresh();
      notifyNotificationsChanged();
    });
    if (ok) setExpandedId(null);
  }

  const pages = Math.max(1, Math.ceil((list.data?.total ?? 0) / size));
  const startable = bucket === 'task-open' || bucket === 'ticket-open';
  // These buckets are the team queue: nothing in them belongs to the viewer, so
  // the item pill must say "Unassigned" instead of reusing the assignment reason.
  const unassignedBucket = bucket === 'task-unassigned' || bucket === 'ticket-unassigned';

  return (
    <div className="flex flex-col gap-4">
      <Section
        title={bucketLabel(bucket, t)}
        hint={`${list.data?.total ?? '—'}`}
        action={<SecondaryButton type="button" onClick={onBack}>{t.backToWorkbench}</SecondaryButton>}
      >
        {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
        {list.loading && !list.data ? (
          <Skeleton lines={4} />
        ) : list.error && !list.data ? (
          <ErrorBox error={list.error} onRetry={list.refresh} />
        ) : !list.data || list.data.items.length === 0 ? (
          <>
            {list.error ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
            <Empty>{t.noWorkItems}</Empty>
          </>
        ) : (
          <>
            {list.error ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
            <ul className="flex flex-col gap-2">
              {list.data.items.map((item) => (
                <li
                  key={`${item.kind}:${item.id}`}
                  className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] ps-3.5 pe-3 py-2.5 text-sm transition-colors hover:border-[var(--border-strong)] hover:bg-[var(--surface-tint)]"
                >
                  <span aria-hidden className="absolute inset-y-0 start-0 w-[3px]" style={{ background: reasonTone(item.reason) }} />
                  <div className="flex items-center gap-2">
                    <button
                      type="button"
                      onClick={() => setExpandedId(expandedId === item.id ? null : item.id)}
                      aria-expanded={expandedId === item.id}
                      className="min-w-0 flex-1 text-start"
                    >
                      <span className="block truncate font-semibold">{item.title}</span>
                      <span className="tnum mt-0.5 block truncate text-xs st-faint">
                        {kindLabel(item.kind, t)} · <StatusText code={item.status} /> · {formatDateTime(item.createdAtUtc, lang)}
                        {item.dueDate ? ` · ${formatDate(item.dueDate, lang)}` : ''}
                      </span>
                    </button>
                    <span className="flex shrink-0 items-center gap-1.5">
                      <Pill tone={unassignedBucket ? 'mute' : item.reason === 'action-required' || item.reason === 'blocked' ? 'warn' : item.reason === 'in-progress' ? 'info' : 'mute'}>
                        {unassignedBucket ? t.unassigned : reasonLabel(item.reason, t)}
                      </Pill>
                      {startable ? (
                        <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void start(item)} className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs">
                          {t.startNow}
                        </SecondaryButton>
                      ) : null}
                    </span>
                  </div>
                  {expandedId === item.id ? (
                    <WorkItemDetail orgId={orgId} item={item} />
                  ) : null}
                </li>
              ))}
            </ul>
            <div className="mt-3 flex items-center justify-between gap-2">
              <SecondaryButton
                type="button"
                disabled={page <= 1}
                onClick={() => onPage(page - 1)}
                aria-label={t.prevPage}
                className="!min-h-[40px] !px-2.5"
              >
                <BackArrow />
              </SecondaryButton>
              <span className="tnum flex items-center gap-2 text-xs st-mute">
                <span>{page} / {pages}</span>
                <label className="flex items-center gap-1">
                  <span className="sr-only">{t.pageSize}</span>
                  <Select
                    value={String(size)}
                    onChange={(e) => onSize(Number(e.target.value))}
                    aria-label={t.pageSize}
                    className="!min-h-[36px] max-[1279px]:!min-h-[44px] !w-auto !py-1 text-xs"
                  >
                    {PAGE_SIZES.map((s) => (
                      <option key={s} value={s}>{s}</option>
                    ))}
                  </Select>
                </label>
              </span>
              <SecondaryButton
                type="button"
                disabled={page >= pages}
                onClick={() => onPage(page + 1)}
                aria-label={t.nextPage}
                className="!min-h-[40px] !px-2.5"
              >
                <FwdArrow />
              </SecondaryButton>
            </div>
          </>
        )}
      </Section>
    </div>
  );
}

function WorkItemDetail({ orgId, item }: { orgId: string; item: WorkItem }) {
  const { t, lang } = useLang();
  const caseRef = useApi<{ caseId: string; caseNumber: string; status: string }>(
    item.caseId ? `/cases/${item.caseId}` : null,
  );
  return (
    <div className="mt-2 border-t border-[var(--border)] pt-2 text-sm">
      <p className="tnum text-xs st-mute">
        {kindLabel(item.kind, t)} · <StatusText code={item.status} /> · {formatDateTime(item.createdAtUtc, lang)}
      </p>
      {item.caseId ? (
        caseRef.loading && !caseRef.data ? (
          <Skeleton lines={2} />
        ) : caseRef.data ? (
          <Link
            // Batch78: task/rework items deep-link to the task anchor on the
            // case workspace (production context), not just the case header.
            to={(item.kind === 'task' || item.kind === 'rework')
              ? `/org/${orgId}/cases/${caseRef.data.caseId}#task-${item.id}`
              : item.kind === 'handoff'
                ? `/org/${orgId}/cases/${caseRef.data.caseId}#case-handoffs`
                : `/org/${orgId}/cases/${caseRef.data.caseId}`}
            className="tnum mt-2 inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] px-3 text-sm font-semibold transition-colors hover:border-[var(--accent)]"
          >
            {t.openRecord}: {caseRef.data.caseNumber} · <StatusText code={caseRef.data.status} />
          </Link>
        ) : (
          <p role="status" className="mt-2 text-xs st-mute">{t.recordUnavailable}</p>
        )
      ) : null}
    </div>
  );
}
