// B68: personal notification inbox. Every row is a persisted, recipient-scoped
// record (server pins RecipientUserId = caller); the list shows localized event
// templates + time, and the expanded view resolves the related case live through
// its existing authorized endpoint. A failed/stale case lookup renders an honest
// unavailable state with no action link — a notification is never a permission grant.

import { useEffect, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { api } from '../api/client';
import { useLang, localeOf } from '../i18n/lang';
import { formatCount, formatDateTime } from '../i18n/format';
import { Button, Empty, ErrorBox, Field, Page, Pager, Pill, SecondaryButton, Section, Select, Skeleton, FwdArrow, parsePageSize, useMutation } from '../components/ui';
import { DateInput } from '../components/DateInput';
import { useApi } from '../components/useApi';
import { categoryLabel, dayKeyLocal, eventCopy, isActionRequired, notifyNotificationsChanged, type Notif } from '../notifications';
import { FilterViews } from '../components/FilterViews';

interface RosterMember {
  membershipId: string;
  userName: string;
}

interface CaseRef {
  caseId: string;
  caseNumber: string;
  status: string;
}

const CATEGORIES = ['case', 'production', 'quality', 'design', 'support', 'workforce', 'workflow', 'analytics', 'billing'];

/** Module home for a known resource type (no record ids — the module page
 * enforces authorization and shows the honest empty/403 state). */
function resourceModulePath(resourceType: string | null | undefined): string | null {
  switch (resourceType) {
    case 'ticket': return 'desk';
    case 'equipment': return 'equipment';
    case 'course':
    case 'assessment': return 'academy';
    case 'document':
    case 'procedure': return 'knowledge';
    case 'task': return 'production';
    case 'review':
    case 'inspection': return 'quality-center';
    default: return null;
  }
}

function resourceModuleLabel(resourceType: string | null | undefined, t: Record<string, string>): string | null {
  switch (resourceType) {
    case 'ticket': return t.desk;
    case 'equipment': return t.equipment;
    case 'course':
    case 'assessment': return t.academy;
    case 'document':
    case 'procedure': return t.knowledge;
    case 'task': return t.production;
    case 'review':
    case 'inspection': return t.qualityCenter;
    default: return null;
  }
}

type ReadFilter = 'all' | 'unread' | 'read';

export function NotificationsPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  const [readFilter, setReadFilter] = useState<ReadFilter>(() => {
    const v = params.get('read');
    return v === 'unread' || v === 'read' ? v : 'all';
  });
  const [category, setCategory] = useState(() => params.get('category') ?? '');
  const [from, setFrom] = useState(() => params.get('from') ?? '');
  const [to, setTo] = useState(() => params.get('to') ?? '');
  const [size, setSize] = useState(() => parsePageSize(params.get('size')));
  const page = Math.max(1, Number(params.get('page') ?? 1) || 1);
  const openId = params.get('open');
  const [expandedId, setExpandedId] = useState<string | null>(openId);
  const [selected, setSelected] = useState<string[]>([]);
  const [bulkResult, setBulkResult] = useState<{ ok: number; failed: number } | null>(null);
  const [busyId, setBusyId] = useState<string | null>(null);
  const mutation = useMutation();

  // Back/forward navigation changes the URL without touching local state.
  // Re-sync draft filters + expanded row from the address bar so the visible
  // filters never disagree with the applied query.
  const urlKey = params.toString();
  useEffect(() => {
    const v = params.get('read');
    setReadFilter(v === 'unread' || v === 'read' ? v : 'all');
    setCategory(params.get('category') ?? '');
    setFrom(params.get('from') ?? '');
    setTo(params.get('to') ?? '');
    setSize(parsePageSize(params.get('size')));
    setExpandedId(params.get('open'));
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [urlKey]);

  function commit(nextPage = 1, nextSize?: number) {
    const s = nextSize ?? size;
    const next = new URLSearchParams();
    if (readFilter !== 'all') next.set('read', readFilter);
    if (category) next.set('category', category);
    if (from) next.set('from', from);
    if (to) next.set('to', to);
    if (s !== 25) next.set('size', String(s));
    if (nextPage > 1) next.set('page', String(nextPage));
    if (expandedId) next.set('open', expandedId);
    // Selection never survives a new query: silent bulk targets are worse
    // than re-selecting.
    setSelected([]);
    setBulkResult(null);
    setParams(next);
  }

  function clearAll() {
    setReadFilter('all'); setCategory(''); setFrom(''); setTo('');
    setExpandedId(null);
    setSelected([]);
    setBulkResult(null);
    setParams(new URLSearchParams());
  }

  const query =
    `/notifications?page=${page}&pageSize=${size}` +
    (readFilter === 'all' ? '' : `&unreadOnly=${readFilter === 'unread' ? 'true' : 'false'}`) +
    (params.get('category') ? `&category=${encodeURIComponent(params.get('category')!)}` : '') +
    (params.get('from') ? `&from=${encodeURIComponent(params.get('from')!)}T00:00:00Z` : '') +
    (params.get('to') ? `&to=${encodeURIComponent(params.get('to')!)}T23:59:59Z` : '');
  const list = useApi<{ items: Notif[]; total: number }>(query);

  const roster = useApi<RosterMember[]>(`/orgs/${orgId}/members`);
  const actorName = (id?: string | null) =>
    roster.data?.find((m) => m.membershipId === id)?.userName ?? (id ? t.unknownUser : '—');

  const pages = Math.max(1, Math.ceil((list.data?.total ?? 0) / size));

  const hasActiveFilters = readFilter !== 'all' || category !== '' || from !== '' || to !== '';

  // Time grouping is presentation-only over the loaded page (real dates,
  // user locale). Counts shown are server totals; group headers carry no
  // counts to avoid implying page groups are dataset groups.
  function groupLabelFor(iso: string): string {
    const key = dayKeyLocal(iso);
    if (!key) return t.notifEarlier;
    const now = new Date();
    const todayKey = `${now.getFullYear()}-${now.getMonth() + 1}-${now.getDate()}`;
    const yd = new Date(now);
    yd.setDate(now.getDate() - 1);
    const yKey = `${yd.getFullYear()}-${yd.getMonth() + 1}-${yd.getDate()}`;
    if (key === todayKey) return t.notifToday;
    if (key === yKey) return t.notifYesterday;
    const [y2, m2, d2] = key.split('-').map(Number);
    try {
      return new Date(y2, (m2 ?? 1) - 1, d2 ?? 1).toLocaleDateString(localeOf(lang), { day: 'numeric', month: 'long', year: 'numeric' });
    } catch {
      return t.notifEarlier;
    }
  }

  const grouped = (() => {
    const out: { key: string; label: string; items: Notif[] }[] = [];
    for (const n of list.data?.items ?? []) {
      const label = groupLabelFor(n.createdAtUtc);
      const last = out[out.length - 1];
      if (last && last.label === label) last.items.push(n);
      else out.push({ key: `${label}-${out.length}`, label, items: [n] });
    }
    return out;
  })();

  async function setRead(id: string, read: boolean) {
    if (busyId) return;
    setBusyId(id);
    try {
      await mutation.run(
        () => api<{ notificationId: string }>(`/notifications/${id}/read`, {
          method: 'PATCH',
          body: JSON.stringify({ read }),
        }),
        () => {
          list.refresh();
          notifyNotificationsChanged();
        },
      );
    } finally {
      setBusyId(null);
    }
  }

  async function markAll() {
    await mutation.run(
      () => api<{ marked: number }>(`/notifications/read-all`, { method: 'POST', body: '{}' }),
      () => {
        list.refresh();
        notifyNotificationsChanged();
      },
    );
  }

  // Bulk mark-selected-as-read: one PATCH per record through the existing
  // authorized endpoint (no bulk shortcut, no fake success — per-record
  // outcomes are counted honestly, failures keep the row unread).
  async function markSelectedRead() {
    if (selected.length === 0 || mutation.busy) return;
    setBulkResult(null);
    let ok = 0;
    let failed = 0;
    for (const id of selected) {
      try {
        await api(`/notifications/${id}/read`, { method: 'PATCH', body: JSON.stringify({ read: true }) });
        ok += 1;
      } catch {
        failed += 1;
      }
    }
    setBulkResult({ ok, failed });
    setSelected([]);
    list.refresh();
    notifyNotificationsChanged();
  }

  function toggleExpand(id: string) {
    const next = expandedId === id ? null : id;
    setExpandedId(next);
    const url = new URLSearchParams(params);
    if (next) url.set('open', next);
    else url.delete('open');
    setParams(url);
  }

  return (
    <Page title={t.notificationCenter} eyebrow={t.navGroupGovernance} description={t.notificationCenterHint}>
      <div className="flex flex-col gap-4">
        <Section title={t.filters} hint={t.filtersHint}>
          <div className="grid gap-3 lg:grid-cols-[minmax(0,1.7fr)_minmax(0,1fr)]">
            <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
              <form
                onSubmit={(e) => {
                  e.preventDefault();
                  setExpandedId(null);
                  commit(1);
                }}
                className="grid gap-2.5 sm:grid-cols-3"
              >
                <Field label={t.readState}>
                  <Select value={readFilter} onChange={(e) => setReadFilter(e.target.value as ReadFilter)} aria-label={t.readState}>
                    <option value="all">{t.notifFilterAll}</option>
                    <option value="unread">{t.notifFilterUnread}</option>
                    <option value="read">{t.notifFilterRead}</option>
                  </Select>
                </Field>
                <Field label={t.ticketCategory}>
                  <Select value={category} onChange={(e) => setCategory(e.target.value)} aria-label={t.ticketCategory}>
                    <option value="">{t.notifFilterAll}</option>
                    {CATEGORIES.map((c) => (
                      <option key={c} value={c}>{categoryLabel(c, t)}</option>
                    ))}
                  </Select>
                </Field>
                <Field label={t.fromDate}>
                  <DateInput  value={from} onChange={(e) => setFrom(e.target.value)} dir="ltr" className="tnum" aria-label={t.fromDate} />
                </Field>
                <Field label={t.toDate}>
                  <DateInput  value={to} onChange={(e) => setTo(e.target.value)} dir="ltr" className="tnum" aria-label={t.toDate} />
                </Field>
                <div className="flex items-end gap-2 sm:col-span-2">
                  <Button type="submit" disabled={list.loading}>{t.apply}</Button>
                  <SecondaryButton type="button" onClick={clearAll}>{t.clearFilters}</SecondaryButton>
                </div>
              </form>
              <div className="mt-3 border-t border-[var(--border)] pt-2.5">
                <FilterViews
                  scope="notifications"
                  current={() => ({
                    read: readFilter === 'all' ? '' : readFilter,
                    category, from, to,
                  })}
                  onApply={(p) => {
                    const rf = p.read === 'unread' || p.read === 'read' ? p.read : 'all';
                    setReadFilter(rf);
                    setCategory(p.category ?? '');
                    setFrom(p.from ?? '');
                    setTo(p.to ?? '');
                    const next = new URLSearchParams();
                    if (rf !== 'all') next.set('read', rf);
                    if (p.category) next.set('category', p.category);
                    if (p.from) next.set('from', p.from);
                    if (p.to) next.set('to', p.to);
                    setExpandedId(null);
                    setSelected([]);
                    setBulkResult(null);
                    setParams(next);
                  }}
                />
              </div>
            </div>
            <div className="flex flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
              <div>
                <p className="text-sm font-bold">{t.notifChannelTitle}</p>
                <p className="mt-0.5 text-xs st-mute">{t.notifChannelBody}</p>
              </div>
              <button
                type="button"
                disabled={mutation.busy}
                onClick={() => void markAll()}
                className="mt-auto inline-flex min-h-[44px] items-center justify-center gap-1.5 self-start rounded-[var(--r-sm)] px-2 text-xs font-semibold text-[var(--ink-2)] transition-colors hover:bg-[var(--accent-soft)] hover:text-[var(--accent-ink)] disabled:opacity-55"
              >
                {t.markAllRead}
              </button>
            </div>
          </div>
          {mutation.error ? <div className="mt-2 max-w-3xl"><ErrorBox error={mutation.error} /></div> : null}
        </Section>

        <Section title={t.notifications} hint={list.data ? formatCount(list.data.total, lang) : (list.loading ? t.loading : t.noNotifications)}>
          {bulkResult ? (
            <p role="status" className="tnum mb-2 inline-flex rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-2 py-1 text-xs st-mute">
              {formatCount(bulkResult.ok, lang)} {t.bulkSucceeded}
              {bulkResult.failed > 0 ? ` · ${formatCount(bulkResult.failed, lang)} ${t.bulkFailed}` : ''}
            </p>
          ) : null}
          <div className="mb-3 flex flex-wrap items-center gap-x-3 gap-y-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
            <label className="flex min-h-[44px] cursor-pointer items-center gap-2">
              <input
                type="checkbox"
                className="h-4 w-4 accent-[var(--accent)]"
                checked={(list.data?.items.length ?? 0) > 0 && (list.data?.items ?? []).every((row) => selected.includes(row.notificationId))}
                onChange={(e) => {
                  setBulkResult(null);
                  setSelected(e.target.checked ? (list.data?.items ?? []).map((row) => row.notificationId) : []);
                }}
                aria-label={t.selectAllPage}
              />
              <span className="font-medium">{t.selectAllPage}</span>
            </label>
            <span aria-hidden className="hidden h-4 w-px bg-[var(--border)] sm:block" />
            <span className="tnum st-faint" role="status">
              {formatCount(selected.length, lang)} · {t.selectedCount}
            </span>
            {selected.length > 0 ? (
              <button
                type="button"
                disabled={mutation.busy}
                onClick={() => void markSelectedRead()}
                className="ms-auto inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-sm)] px-2 text-xs font-semibold text-[var(--ink-2)] transition-colors hover:bg-[var(--accent-soft)] hover:text-[var(--accent-ink)] disabled:opacity-55"
              >
                {t.markAsRead} ({formatCount(selected.length, lang)})
              </button>
            ) : null}
          </div>
          {list.loading && !list.data ? (
            <Skeleton lines={4} />
          ) : list.error && !list.data ? (
            <ErrorBox error={list.error} onRetry={list.refresh} />
          ) : !list.data || list.data.items.length === 0 ? (
            <>
              {list.error ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
              <Empty>
                {readFilter === 'unread' && category === '' && from === '' && to === '' ? t.notifNoUnread
                  : hasActiveFilters ? t.notifNoMatch : t.noNotifications}
              </Empty>
              {hasActiveFilters ? (
                <div className="mt-2">
                  <SecondaryButton type="button" onClick={clearAll}>{t.resetFilters}</SecondaryButton>
                </div>
              ) : null}
            </>
          ) : (
            <>
              {list.error ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
              {grouped.map((g) => (
                <section key={g.key} aria-label={g.label} className="mb-4">
                  <div className="mb-1.5 flex items-center gap-2 px-1">
                    <p className="eyebrow">{g.label}</p>
                    <span aria-hidden className="h-px flex-1 bg-[var(--border)]" />
                  </div>
                  <ul className="flex flex-col gap-2">
                    {g.items.map((n) => (
                      <NotifRow
                        key={n.notificationId}
                        orgId={orgId ?? ''}
                        notif={n}
                        expanded={expandedId === n.notificationId}
                        actor={actorName(n.actorMembershipId)}
                        onToggle={() => toggleExpand(n.notificationId)}
                        onRead={(read) => void setRead(n.notificationId, read)}
                        busy={busyId === n.notificationId}
                        selected={selected.includes(n.notificationId)}
                        onSelect={(on) => {
                          setBulkResult(null);
                          setSelected((prev) => on ? [...prev, n.notificationId] : prev.filter((id) => id !== n.notificationId));
                        }}
                      />
                    ))}
                  </ul>
                </section>
              ))}
              <Pager
                page={page}
                pages={pages}
                size={size}
                prevLabel={t.prevPage}
                nextLabel={t.nextPage}
                sizeLabel={t.pageSize}
                onPrev={() => commit(page - 1)}
                onNext={() => commit(page + 1)}
                onSizeChange={(next) => {
                  setSize(next);
                  commit(1, next);
                }}
              />
            </>
          )}
        </Section>
      </div>
    </Page>
  );
}

function NotifRow({ orgId, notif: n, expanded, actor, onToggle, onRead, selected, onSelect, busy }: {
  orgId: string;
  notif: Notif;
  expanded: boolean;
  actor: string;
  onToggle: () => void;
  onRead: (read: boolean) => void;
  selected: boolean;
  onSelect: (on: boolean) => void;
  busy: boolean;
}) {
  const { t, lang } = useLang();
  const copy = eventCopy(n.eventType, t);
  const unread = !n.readAtUtc;
  // Action-required is a deterministic event-type property (request/assignment/
  // failure imply a next step), separate from priority and read state.
  const actionable = isActionRequired(n.eventType) && unread;
  return (
    <li className={`relative overflow-hidden rounded-[var(--r-md)] border bg-[var(--surface)] ps-3.5 pe-3 py-2.5 text-sm transition-colors ${unread ? 'border-[var(--border-strong)] shadow-[var(--shadow-1)]' : 'border-[var(--border)] hover:bg-[var(--surface-tint)]'}`}>
      {unread ? <span aria-hidden className="absolute inset-y-0 start-0 w-[3px] bg-[var(--accent)]" /> : null}
      <div className="flex items-start gap-2.5">
        <input
          type="checkbox"
          className="mt-1 h-4 w-4 shrink-0 accent-[var(--accent)]"
          aria-label={copy.title}
          checked={selected}
          onChange={(e) => onSelect(e.target.checked)}
        />
        <div className="min-w-0 flex-1">
          <button type="button" onClick={onToggle} aria-expanded={expanded} title={copy.title} className="flex min-h-[44px] w-full flex-col justify-center text-start">
            <span className={`block truncate ${unread ? 'font-semibold' : 'font-medium'}`}>{copy.title}</span>
            <span className="mt-0.5 block truncate text-xs st-faint">
              {categoryLabel(n.category, t)} · <bdi title={actor}>{actor}</bdi> · <span className="tnum" dir="ltr">{formatDateTime(n.createdAtUtc, lang)}</span>
            </span>
          </button>
          <span className="mt-1.5 flex flex-wrap items-center gap-1.5">
            {actionable ? <Pill tone="warn">{t.notifActionRequired}</Pill> : null}
            {!unread ? <Pill tone="mute">{t.notifFilterRead}</Pill> : null}
            <button
              type="button"
              disabled={busy}
              onClick={() => onRead(unread)}
              aria-disabled={busy}
              className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border)] px-2 text-[11px] font-semibold st-mute transition-colors hover:border-[var(--accent)] hover:text-[var(--accent-ink)] disabled:opacity-55 dark:hover:text-[var(--accent)]"
            >
              {unread ? t.markAsRead : t.markAsUnread}
            </button>
          </span>
          {expanded ? (
            <NotifDetail orgId={orgId} notif={n} actor={actor} />
          ) : null}
        </div>
      </div>
    </li>
  );
}

function NotifDetail({ orgId, notif: n, actor }: {
  orgId: string;
  notif: Notif;
  actor: string;
}) {
  const { t, lang } = useLang();
  const copy = eventCopy(n.eventType, t);
  const actorLabel = n.eventType.startsWith('review-') ? t.notifActor : t.uploader;
  // Lazy, authorized resolution of the related case. A failed lookup (removed
  // access, deleted record) renders an honest unavailable state — never a link.
  const caseRef = useApi<CaseRef>(n.caseId ? `/cases/${n.caseId}` : null);
  const reviewPath = n.resourceType === 'review-session' && n.resourceId
    ? `/org/${orgId}/reviews/${n.resourceId}`
    : null;
  // Non-case records have no per-record route in this workspace; link the
  // owning module instead (the module page enforces its own authorization).
  const modulePath = n.caseId ? null : resourceModulePath(n.resourceType);
  const moduleLabel = n.caseId ? null : resourceModuleLabel(n.resourceType, t);
  return (
    <div className="mt-2.5 border-t border-[var(--border)] pt-2.5">
      <p className="text-sm">{copy.hint}</p>
      <dl className="tnum mt-1.5 grid gap-1 text-xs st-mute sm:grid-cols-2">
        <div><dt className="st-faint">{actorLabel}</dt><dd><bdi title={actor}>{actor}</bdi></dd></div>
        <div><dt className="st-faint">{t.createdOn}</dt><dd><span dir="ltr">{formatDateTime(n.createdAtUtc, lang)}</span></dd></div>
      </dl>
      {reviewPath ? (
        <Link
          to={reviewPath}
          className="mt-2 inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] px-3 text-sm font-semibold transition-colors hover:border-[var(--accent)]"
        >
          {t.rvSession} <FwdArrow />
        </Link>
      ) : n.caseId ? (
        caseRef.loading && !caseRef.data ? (
          <Skeleton lines={2} />
        ) : caseRef.data ? (
          <Link
            to={`/org/${orgId}/cases/${caseRef.data.caseId}`}
            className="tnum mt-2 inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] px-3 text-sm font-semibold transition-colors hover:border-[var(--accent)]"
          >
            {t.openRecord}: {caseRef.data.caseNumber} · {caseRef.data.status}
          </Link>
        ) : (
          <p role="status" className="mt-2 text-xs st-mute">
            {t.recordUnavailable}{' '}
            <button type="button" className="inline-flex min-h-[44px] items-center underline" onClick={() => caseRef.refresh()}>{t.retry}</button>
          </p>
        )
      ) : modulePath && moduleLabel ? (
        <Link
          to={`/org/${orgId}/${modulePath}`}
          className="mt-2 inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] px-3 text-sm font-semibold transition-colors hover:border-[var(--accent)]"
        >
          {moduleLabel} <FwdArrow />
        </Link>
      ) : null}
    </div>
  );
}
