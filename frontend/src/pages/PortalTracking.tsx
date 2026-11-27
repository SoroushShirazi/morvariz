// Feature 37: customer tracking workspace. Every value is rendered from the
// authorized /portal/cases/{id}/tracking projection. No progress percentage,
// milestone completion, ETA or delay is computed in the browser.

import { useCallback, useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router';
import { api } from '../api/client';
import { useCaseTrackingStream } from '../components/useCaseTrackingStream';
import { Button, Empty, ErrorBox, Pill, Section, Skeleton } from '../components/ui';
import { useApi } from '../components/useApi';
import { formatCount, formatDate, formatDateOnly, formatDateTime } from '../i18n/format';
import { tx, useLang, type Lang } from '../i18n/lang';
import type { Dict } from '../i18n/strings';

interface TrackingAction {
  code: string;
  href: string;
  method: string;
  enabled: boolean;
}

interface TrackingMilestone {
  code: string;
  state: string;
  reopened: boolean;
  completedAtUtc?: string | null;
  source?: string | null;
  sequence: number;
}

interface TrackingTimelineItem {
  id: string;
  kind: string;
  category: string;
  titleKey: string;
  occurredAtUtc: string;
  recordedAtUtc: string;
  detail?: string | null;
}

interface TrackingTimelinePage {
  items: TrackingTimelineItem[];
  nextCursor?: string | null;
  hasMore: boolean;
  pageSize: number;
  order: string;
}

interface TrackingStatusTransition {
  id: string;
  fromCode?: string | null;
  toCode: string;
  source: string;
  occurredAtUtc: string;
  recordedAtUtc: string;
}

interface TrackingEstimate {
  kind: string;
  plannedCompletionUtc?: string | null;
  source?: string | null;
  sourceVersion?: string | null;
  sourceUpdatedAtUtc?: string | null;
  unavailableReason?: string | null;
  coveredTaskCount: number;
  activeTaskCount: number;
}

interface TrackingEstimateVersion {
  versionId: string;
  versionNumber: number;
  planName?: string | null;
  publishedAtUtc?: string | null;
  plannedEndUtc?: string | null;
  coveredTaskCount: number;
  activeTaskCount: number;
  isCurrent: boolean;
  coversActiveTasks: boolean;
}

interface TrackingDelay {
  category: string;
  source: string;
  active: boolean;
  targetDate?: string | null;
  plannedCompletionUtc?: string | null;
  detectedAtUtc: string;
  safeDetail?: string | null;
}

interface TrackingSummary {
  caseId: string;
  caseNumber: string;
  patientRef: string;
  sourceStatus: string;
  customerStatus: string;
  statusDescriptionKey: string;
  currentMilestoneCode?: string | null;
  createdAtUtc: string;
  submittedAtUtc?: string | null;
  dueDate?: string | null;
  priority: string;
  lastVerifiedAtUtc?: string | null;
  actionRequired: boolean;
  availableActions: TrackingAction[];
  completedMilestones: number;
  applicableMilestones: number;
  productionTaskCount: number;
  completedProductionTaskCount: number;
  hasQualityHold: boolean;
  hasOpenRework: boolean;
  estimate: TrackingEstimate;
  delay?: TrackingDelay | null;
}

interface TrackingItem {
  caseLineId: string;
  tooth: string;
  shade: string;
  shadeSystem?: string | null;
  material?: string | null;
  quantity: number;
  status: string;
  productionTracked: boolean;
}

interface TrackingClarification {
  clarificationId: string;
  question: string;
  status: string;
  askedAtUtc: string;
  answeredAtUtc?: string | null;
}

interface TrackingSourceHealth {
  production: string;
  schedule: string;
  quality: string;
  shipment: string;
  lastVerifiedAtUtc?: string | null;
}

interface TrackingView {
  summary: TrackingSummary;
  milestones: TrackingMilestone[];
  items: TrackingItem[];
  timeline: TrackingTimelinePage;
  statusHistory: TrackingStatusTransition[];
  estimateHistory: TrackingEstimateVersion[];
  clarifications: TrackingClarification[];
  sourceHealth: TrackingSourceHealth;
}

const CATEGORY_TABS = [
  { code: '', label: 'trkTimelineAll' },
  { code: 'status', label: 'trkTimelineStatus' },
  { code: 'production', label: 'trkTimelineProduction' },
  { code: 'quality', label: 'trkTimelineQuality' },
  { code: 'delivery', label: 'trkTimelineDelivery' },
  { code: 'documents', label: 'trkTimelineDocuments' },
  { code: 'messages', label: 'trkTimelineMessages' },
  { code: 'customer-action', label: 'trkTimelineCustomerAction' },
] as const;

const DELAY_LABELS: Record<string, string> = {
  'target-date-exceeded': 'trkDelayTargetMissed',
  'schedule-later-than-target': 'trkDelayScheduleLater',
  'delivery-issue': 'trkDelayDeliveryIssue',
};

function label(t: Dict, key: string): string {
  return (t as unknown as Record<string, string>)[key] ?? key;
}

function statusTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (status === 'Delivered' || status === 'ReadyForDispatch') return 'ok';
  if (status === 'Cancelled' || status === 'Rejected') return 'mute';
  if (status === 'Paused' || status === 'OnHold' || status === 'Rework' || status === 'Unknown') return 'warn';
  return 'info';
}

function milestoneClass(state: string): string {
  if (state === 'Completed') return 'border-[var(--ok)] bg-[var(--ok-soft)]';
  if (state === 'Current') return 'border-[var(--accent)] bg-[var(--accent-soft)]';
  if (state === 'Blocked') return 'border-[var(--warn)] bg-[var(--warn-soft)]';
  if (state === 'Unknown') return 'border-[var(--warn)] bg-[var(--surface-tint)]';
  if (state === 'NotApplicable') return 'border-[var(--border)] bg-[var(--surface)] opacity-70';
  return 'border-[var(--border)] bg-[var(--surface-tint)]';
}

/** Filled timeline node tones: completed = solid success, current = accent
 * ring, blocked/unknown = amber, not-applicable = quiet hollow. */
function milestoneDotClass(state: string): string {
  if (state === 'Completed') return 'border-[var(--ok)] bg-[var(--ok)] text-[var(--on-accent)]';
  if (state === 'Current') return 'border-[var(--accent)] bg-[var(--surface)] text-[var(--accent)]';
  if (state === 'Blocked' || state === 'Unknown') return 'border-[var(--warn)] bg-[var(--warn-soft)] text-[var(--warn)]';
  if (state === 'NotApplicable') return 'border-[var(--border)] bg-[var(--surface)] text-[var(--ink-3)] opacity-60';
  return 'border-[var(--border-strong)] bg-[var(--surface)] text-[var(--ink-3)]';
}

function milestoneTextClass(state: string): string {
  if (state === 'Completed') return 'st-ok';
  if (state === 'Current') return 'text-[var(--accent-ink)] dark:text-[var(--accent)]';
  if (state === 'Blocked' || state === 'Unknown') return 'st-warn';
  return 'st-faint';
}

function toneDot(tone: 'ok' | 'warn' | 'err' | 'info' | 'mute'): string {
  if (tone === 'ok') return 'bg-[var(--ok)]';
  if (tone === 'warn') return 'bg-[var(--warn)]';
  if (tone === 'err') return 'bg-[var(--err)]';
  if (tone === 'info') return 'bg-[var(--info)]';
  return 'bg-[var(--ink-3)]';
}

/** Event dots keep the timeline scannable without introducing new meaning:
 * category is already shown as text, the tint is decorative. */
function eventDot(category: string): string {
  if (category === 'quality') return 'bg-[var(--warn)]';
  if (category === 'delivery') return 'bg-[var(--ok)]';
  if (category === 'documents') return 'bg-[var(--craft)]';
  if (category === 'customer-action') return 'bg-[var(--accent)]';
  return 'bg-[var(--info)]';
}

function sourceKey(state: string): string {
  if (state === 'Available') return 'trkSourceAvailable';
  if (state === 'Stale') return 'trkSourceStale';
  return 'trkSourceUnavailable';
}

function sourceTone(state: string): 'ok' | 'warn' | 'mute' {
  if (state === 'Available') return 'ok';
  if (state === 'Stale') return 'warn';
  return 'mute';
}

function dayLabel(iso: string, lang: Lang): string {
  try {
    return formatDate(iso, lang);
  } catch {
    return '';
  }
}

export function PortalTrackingPanel({
  caseId,
  refreshKey,
  canWrite,
  onLive,
}: {
  caseId: string;
  refreshKey: number;
  canWrite: boolean;
  onLive?: () => void;
}) {
  const { t, lang, dir } = useLang();
  const [category, setCategory] = useState('');
  const [older, setOlder] = useState<TrackingTimelineItem[]>([]);
  const [olderCursor, setOlderCursor] = useState<string | null>(null);
  const [loadingMore, setLoadingMore] = useState(false);
  const [moreError, setMoreError] = useState<unknown>(null);
  const [submitting, setSubmitting] = useState(false);
  const [submitMessage, setSubmitMessage] = useState<string | null>(null);
  const [submitError, setSubmitError] = useState<unknown>(null);
  const [pulse, setPulse] = useState(false);
  const [streamRetry, setStreamRetry] = useState(0);
  const arrow = dir === 'rtl' ? '←' : '→';

  const query = `/portal/cases/${caseId}/tracking?pageSize=50${
    category ? `&category=${encodeURIComponent(category)}` : ''
  }`;
  const detail = useApi<TrackingView>(caseId ? query : null);

  useEffect(() => {
    setOlder([]);
    setOlderCursor(null);
    setMoreError(null);
  }, [caseId, category]);

  useEffect(() => {
    if (refreshKey > 0) detail.refresh();
    // detail.refresh is stable; refreshKey is the owner-screen change token.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [refreshKey]);

  const onSignal = useCallback(() => {
    detail.refresh();
    onLive?.();
    setPulse(true);
    window.setTimeout(() => setPulse(false), 1200);
  }, [detail.refresh, onLive]);
  const streamState = useCaseTrackingStream(caseId || null, onSignal, streamRetry);

  function retryStream() {
    setStreamRetry((n) => n + 1);
    detail.refresh();
  }

  const firstPage = detail.data?.timeline.items ?? [];
  const seen = new Set(firstPage.map((item) => item.id));
  const timeline = [...firstPage, ...older.filter((item) => !seen.has(item.id))];
  const nextCursor = older.length > 0 ? olderCursor : detail.data?.timeline.nextCursor ?? null;

  const grouped = useMemo(() => {
    const groups: { label: string; items: TrackingTimelineItem[] }[] = [];
    for (const item of timeline) {
      const groupLabel = dayLabel(item.occurredAtUtc, lang);
      const last = groups[groups.length - 1];
      if (last && last.label === groupLabel) last.items.push(item);
      else groups.push({ label: groupLabel, items: [item] });
    }
    return groups;
  }, [timeline, lang]);

  async function loadMore() {
    if (!nextCursor || loadingMore) return;
    setLoadingMore(true);
    setMoreError(null);
    try {
      const page = await api<TrackingTimelinePage>(
        `/portal/cases/${caseId}/tracking?pageSize=50&cursor=${encodeURIComponent(nextCursor)}${
          category ? `&category=${encodeURIComponent(category)}` : ''
        }`,
      );
      setOlder((prev) => {
        const ids = new Set([...firstPage.map((i) => i.id), ...prev.map((i) => i.id)]);
        return [...prev, ...page.items.filter((i) => !ids.has(i.id))];
      });
      setOlderCursor(page.nextCursor ?? null);
    } catch (err) {
      setMoreError(err);
    } finally {
      setLoadingMore(false);
    }
  }

  async function submitOrder() {
    if (submitting) return;
    setSubmitting(true);
    setSubmitError(null);
    setSubmitMessage(null);
    try {
      await api(`/portal/orders/${caseId}/submit`, { method: 'POST' });
      setSubmitMessage(t.trkSubmitSuccess);
      detail.refresh();
    } catch (err) {
      setSubmitError(err);
    } finally {
      setSubmitting(false);
    }
  }

  if (detail.loading && !detail.data) return <Skeleton lines={5} />;
  if (detail.error && !detail.data) return <ErrorBox error={detail.error} onRetry={detail.refresh} />;
  if (!detail.data) return null;

  const view = detail.data;
  const s = view.summary;
  const milestones = [...view.milestones].sort((a, b) => a.sequence - b.sequence);
  const delay = s.delay;
  const openClarification = view.clarifications.find((c) => c.status === 'Open');
  const submitAction = s.availableActions.find((a) => a.code === 'submit-order');
  const liveKey = streamState === 'live' ? 'trkLive' : streamState === 'connecting' ? 'trkLiveConnecting' : 'trkLiveOffline';

  return (
    <div className="flex min-w-0 flex-col gap-4 pb-[max(0px,env(safe-area-inset-bottom))]">
      <Section
        title={t.trkTitle}
        hint={t.trkEyebrow}
        action={
          <div className="flex flex-wrap items-center gap-2">
            <span
              aria-live="polite"
              title={streamState === 'offline' ? t.trkLiveOfflineHint : t.trkLiveHint}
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
              {label(t, liveKey)}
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
              onClick={detail.refresh}
              className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm font-medium shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] hover:text-[var(--accent-ink)]"
            >
              {t.trkRefresh}
            </button>
          </div>
        }
      >
        {detail.error ? <div className="mb-3"><ErrorBox error={detail.error} onRetry={detail.refresh} /></div> : null}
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
        <div className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:p-4">
          <div aria-hidden className={`absolute inset-y-0 start-0 w-1 ${toneDot(statusTone(s.customerStatus))}`} />
          <div className="flex flex-wrap items-start justify-between gap-x-4 gap-y-3">
            <div className="min-w-0 flex-1">
              <div className="flex flex-wrap items-center gap-1.5">
                <span aria-hidden className={`h-2 w-2 shrink-0 rounded-full ${toneDot(statusTone(s.customerStatus))}`} />
                <h3 className="font-display text-lg font-bold leading-tight tracking-tight">
                  {label(t, `trkSt${s.customerStatus}`)}
                </h3>
                {pulse ? <Pill tone="info">{t.trkUpdatesNew}</Pill> : null}
              </div>
              <div className="mt-1.5 flex flex-wrap items-center gap-1.5">
                {s.priority === 'Rush' ? <Pill tone="warn">{t.rush}</Pill> : null}
                {s.hasQualityHold ? <Pill tone="warn">{t.trkQualityHoldBadge}</Pill> : null}
                {s.hasOpenRework ? <Pill tone="warn">{t.trkReworkBadge}</Pill> : null}
              </div>
              <p className="mt-1.5 max-w-prose text-sm st-mute">{label(t, s.statusDescriptionKey)}</p>
              {s.customerStatus === 'Draft' ? (
                <p className="mt-1.5">
                  <Link
                    to={`/portal/order?draft=${caseId}`}
                    className="inline-flex min-h-[44px] items-center text-sm font-semibold underline decoration-dotted underline-offset-4 hover:text-[var(--accent-ink)]"
                  >
                    {t.pOrderResume}
                  </Link>
                </p>
              ) : null}
            </div>
            <div className="min-w-0 max-w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 sm:max-w-[14rem]">
              <p className="text-[10px] font-semibold uppercase tracking-wide st-faint">{t.trkCurrentMilestone}</p>
              <p className="mt-0.5 break-words text-sm font-bold">
                {s.currentMilestoneCode ? label(t, `trkMs${cap(s.currentMilestoneCode)}`) : t.trkNotAvailable}
              </p>
            </div>
          </div>
          <dl className="mt-3 grid grid-cols-2 gap-x-3 gap-y-2 border-t border-[var(--border)] pt-3 sm:grid-cols-3">
            <div className="min-w-0">
              <dt className="text-[10px] font-semibold uppercase tracking-wide st-faint">{t.trkDueDate}</dt>
              <dd className="tnum mt-0.5 text-xs font-semibold">
                {s.dueDate ? formatDateOnly(s.dueDate, lang) : t.trkNotAvailable}
              </dd>
            </div>
            <div className="min-w-0">
              <dt className="text-[10px] font-semibold uppercase tracking-wide st-faint">{t.trkLastVerified}</dt>
              <dd className="tnum mt-0.5 text-xs font-semibold">
                {s.lastVerifiedAtUtc ? formatDateTime(s.lastVerifiedAtUtc, lang) : t.trkNotAvailable}
              </dd>
            </div>
            <div className="min-w-0">
              <dt className="text-[10px] font-semibold uppercase tracking-wide st-faint">{t.trkProductionSteps}</dt>
              <dd className="tnum mt-0.5 text-xs font-semibold">
                {tx(t.trkTaskProgress, {
                  completed: formatCount(s.completedProductionTaskCount, lang),
                  total: formatCount(s.productionTaskCount, lang),
                })}
              </dd>
            </div>
          </dl>
        </div>
        {s.actionRequired ? (
          <div className="mt-3 rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] px-3 py-2.5 text-sm" role="status">
            <strong>{t.trkActionTitle}</strong>
            {submitAction ? (
              <>
                <p className="mt-0.5 text-xs">{t.trkActionSubmit}</p>
                {submitError ? <div className="mt-2"><ErrorBox error={submitError} /></div> : null}
                {submitMessage ? <p className="mt-1 text-xs st-ok">{submitMessage}</p> : null}
                <div className="mt-2">
                  <Button type="button" disabled={submitting || !canWrite} onClick={() => void submitOrder()}>
                    {submitting ? t.trkSubmitting : t.trkSubmitOrder}
                  </Button>
                </div>
              </>
            ) : openClarification ? (
              <p className="mt-0.5 text-xs">{t.trkActionClarification} {t.trkActionGoToIntake}</p>
            ) : (
              <p className="mt-0.5 text-xs">{!canWrite ? t.pAcct_readOnlyHint : t.trkActionNone}</p>
            )}
          </div>
        ) : (
          <p className="mt-3 text-xs st-faint">{t.trkActionNone}</p>
        )}
      </Section>

      <Section title={t.trkMilestonesTitle} hint={tx(t.trkProgressCount, { completed: formatCount(s.completedMilestones, lang), applicable: formatCount(s.applicableMilestones, lang) })}>
        {milestones.length === 0 ? (
          <Empty>{t.trkNotAvailable}</Empty>
        ) : (
          <ol className="flex flex-col">
            {milestones.map((m, index) => {
              const current = m.state === 'Current' || m.code === s.currentMilestoneCode;
              return (
                <li key={m.code} className="relative ps-9 pb-3 last:pb-0">
                  {index < milestones.length - 1 ? (
                    <span aria-hidden className="absolute start-[9px] top-5 bottom-0 w-px bg-[var(--border)]" />
                  ) : null}
                  <span
                    aria-hidden
                    className={`absolute start-0 top-0 flex h-5 w-5 items-center justify-center rounded-full border-2 ${milestoneDotClass(m.state)}`}
                  >
                    {current ? (
                      <span className="absolute inset-0 rounded-full bg-[var(--accent)] opacity-30 motion-safe:animate-ping" />
                    ) : null}
                    {m.state === 'Completed' ? (
                      <svg viewBox="0 0 16 16" className="h-3 w-3" fill="none" stroke="currentColor" strokeWidth={2.5} strokeLinecap="round" strokeLinejoin="round">
                        <path d="m3.5 8.5 3 3 6-7" />
                      </svg>
                    ) : (
                      <span className={`h-1.5 w-1.5 rounded-full ${current ? 'bg-[var(--accent)]' : 'bg-current'}`} />
                    )}
                  </span>
                  <div className={`rounded-[var(--r-sm)] border px-3 py-2 ${milestoneClass(m.state)}`}>
                    <div className="flex flex-wrap items-center justify-between gap-x-2 gap-y-0.5">
                      <span className="text-sm font-semibold">{label(t, `trkMs${cap(m.code)}`)}</span>
                      <span className={`text-[10px] font-semibold ${milestoneTextClass(m.state)}`}>
                        {label(t, `trkMsState${m.state}`)}
                      </span>
                    </div>
                    {m.reopened ? <p className="mt-1 text-[10px] font-semibold st-warn">{t.trkMsReopened}</p> : null}
                    {m.completedAtUtc ? (
                      <p className="tnum mt-1 text-[10px] st-faint">{formatDateTime(m.completedAtUtc, lang)}</p>
                    ) : null}
                  </div>
                </li>
              );
            })}
          </ol>
        )}
      </Section>

      <div className="grid gap-4 lg:grid-cols-[minmax(0,1.35fr)_minmax(0,1fr)]">
        <Section title={t.trkTimelineTitle} hint={t.trkTimelineOrderNote}>
          <div className="-mx-1 mb-3 flex gap-1.5 overflow-x-auto px-1 pb-1 sm:flex-wrap sm:overflow-visible" role="group" aria-label={t.trkTimelineTitle}>
            {CATEGORY_TABS.map((tab) => (
              <button
                key={tab.code || 'all'}
                type="button"
                aria-pressed={category === tab.code}
                aria-busy={detail.loading}
                disabled={detail.loading}
                onClick={() => setCategory(tab.code)}
                className={`min-h-[44px] shrink-0 rounded-full border px-3 text-xs font-semibold transition-colors disabled:cursor-wait disabled:opacity-60 ${
                  category === tab.code
                    ? 'border-[var(--accent)] bg-[var(--accent-soft)] st-ink'
                    : 'border-[var(--border)] bg-[var(--surface)] st-mute hover:border-[var(--accent)]'
                }`}
              >
                {label(t, tab.label)}
              </button>
            ))}
          </div>
          {timeline.length === 0 ? (
            <Empty>{t.trkTimelineEmpty}</Empty>
          ) : (
            <div className="flex flex-col gap-4">
              {grouped.map((group) => (
                <div key={group.label}>
                  <p className="mb-1.5 text-[10px] font-semibold uppercase tracking-wide st-faint">{group.label}</p>
                  <ol className="border-s border-[var(--border)]">
                    {group.items.map((item) => (
                      <li key={item.id} className="relative ps-4 pb-3 last:pb-0">
                        <span
                          aria-hidden
                          className={`absolute -start-[4px] top-1.5 h-2 w-2 rounded-full ring-2 ring-[var(--surface)] ${eventDot(item.category)}`}
                        />
                        <p className="break-words text-sm font-medium leading-snug">{label(t, item.titleKey)}</p>
                        <p className="tnum mt-0.5 text-[11px] st-faint">
                          {formatDateTime(item.occurredAtUtc, lang)}
                          {' · '}
                          {label(t, `trkTimeline${cap(item.category.replace('-action', 'Action'))}`)}
                        </p>
                      </li>
                    ))}
                  </ol>
                </div>
              ))}
              {moreError ? <ErrorBox error={moreError} onRetry={() => void loadMore()} /> : null}
              {nextCursor ? (
                <button
                  type="button"
                  disabled={loadingMore}
                  onClick={() => void loadMore()}
                  className="inline-flex min-h-[44px] w-full items-center justify-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm font-medium shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] hover:text-[var(--accent-ink)] disabled:opacity-50"
                >
                  {loadingMore ? t.loading : t.trkTimelineLoadMore}
                </button>
              ) : (
                <p className="text-[11px] st-faint">{t.trkTimelineLimit}</p>
              )}
            </div>
          )}
        </Section>

        <div className="flex flex-col gap-4">
          <Section title={t.trkPlannedCompletion} hint={t.trkPlannedSource}>
            {s.estimate.kind === 'planned' && s.estimate.plannedCompletionUtc ? (
              <>
                <p className="tnum font-display text-xl font-bold tracking-tight">{formatDateTime(s.estimate.plannedCompletionUtc, lang)}</p>
                <p className="mt-1 text-xs st-mute">{t.trkEtaPlannedLabel}</p>
                <p className="mt-1 text-[11px] st-faint">
                  {t.trkScheduleVersion}: {s.estimate.sourceVersion ?? t.trkNotAvailable}
                  {s.estimate.coveredTaskCount > 0 ? ` · ${tx(t.trkEstimateCoverage, { covered: s.estimate.coveredTaskCount, total: s.estimate.activeTaskCount })}` : ''}
                </p>
              </>
            ) : s.estimate.kind === 'completed' ? (
              <p className="text-sm st-ok">{t.trkEtaCompleted}</p>
            ) : (
              <p className="text-sm st-mute">
                {s.estimate.unavailableReason === 'schedule-incomplete'
                  ? t.trkEtaUnavailableIncomplete
                  : s.estimate.unavailableReason === 'no-active-work'
                    ? t.trkEtaUnavailableNoWork
                    : t.trkEtaUnavailableUnknown}
              </p>
            )}
            {delay?.active ? (
              <div className="mt-3 rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] px-3 py-2 text-sm">
                <strong>{t.trkDelayTitle}</strong>
                <p className="mt-0.5 text-xs">{label(t, DELAY_LABELS[delay.category] ?? 'trkDelayActive')}</p>
                <p className="tnum mt-1 text-[10px] st-faint">
                  {t.trkDelayDetected}: {formatDateTime(delay.detectedAtUtc, lang)}
                  {delay.targetDate ? ` · ${t.trkCompareTarget}: ${formatDateOnly(delay.targetDate, lang)}` : ''}
                </p>
              </div>
            ) : (
              <p className="mt-2 text-[11px] st-faint">{t.trkDelayNone}</p>
            )}
            {view.estimateHistory.length > 0 ? (
              <div className="mt-3">
                <p className="text-xs font-semibold">{t.trkEstimateHistory}</p>
                <ul className="mt-1 flex flex-col gap-1.5">
                  {view.estimateHistory.slice(0, 5).map((v) => (
                    <li key={v.versionId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-1.5 text-[11px]">
                      <span className="font-semibold">{t.trkEstimateVersion} {v.versionNumber}</span>
                      <span className="ms-1 st-faint">{v.isCurrent ? t.trkEstimateCurrent : t.trkEstimateHistorical}</span>
                      <span className="tnum block st-mute">
                        {v.plannedEndUtc ? formatDateTime(v.plannedEndUtc, lang) : t.trkNotAvailable}
                        {' · '}
                        {v.coversActiveTasks ? t.trkEstimateCovers : t.trkEstimatePartial}
                      </span>
                    </li>
                  ))}
                </ul>
              </div>
            ) : null}
          </Section>

          <Section title={t.trkStatusHistoryTitle} hint={t.trkStatusHistoryHint}>
            {view.statusHistory.length === 0 ? (
              <Empty>{t.trkStatusHistoryEmpty}</Empty>
            ) : (
              <ol className="border-s border-[var(--border)]">
                {view.statusHistory.map((h) => (
                  <li key={h.id} className="relative ps-4 pb-3 text-xs last:pb-0">
                    <span
                      aria-hidden
                      className={`absolute -start-[4px] top-1.5 h-2 w-2 rounded-full ring-2 ring-[var(--surface)] ${toneDot(statusTone(h.toCode))}`}
                    />
                    <p className="font-semibold leading-snug">
                      {h.fromCode ? label(t, `trkSt${h.fromCode}`) : '—'} <span aria-hidden>{arrow}</span> {label(t, `trkSt${h.toCode}`)}
                    </p>
                    <p className="tnum mt-0.5 text-[10px] st-faint">
                      {formatDateTime(h.occurredAtUtc, lang)} · {label(t, `trkStatusSource${cap(h.source)}`)}
                    </p>
                  </li>
                ))}
              </ol>
            )}
          </Section>

          <Section title={t.trkSourceHealthTitle} hint={t.trkSourceHealthHint}>
            <ul className="flex flex-col gap-1.5 text-xs">
              {([
                ['trkSourceProduction', view.sourceHealth.production],
                ['trkSourceSchedule', view.sourceHealth.schedule],
                ['trkSourceQuality', view.sourceHealth.quality],
                ['trkSourceShipment', view.sourceHealth.shipment],
              ] as const).map(([key, state]) => (
                <li key={key} className="flex items-center justify-between gap-2">
                  <span className="st-mute">{label(t, key)}</span>
                  <Pill tone={sourceTone(state)}>{label(t, sourceKey(state))}</Pill>
                </li>
              ))}
            </ul>
          </Section>

          {view.clarifications.some((c) => c.status === 'Open') ? (
            <Section title={t.trkClarificationsTitle} hint={t.trkClarificationsHint}>
              <ul className="flex flex-col gap-2">
                {view.clarifications.filter((c) => c.status === 'Open').map((c) => (
                  <li key={c.clarificationId} className="rounded-[var(--r-sm)] border border-[var(--warn)] bg-[var(--warn-soft)] px-2.5 py-2 text-xs">
                    <p className="whitespace-pre-wrap break-words font-semibold" dir="auto">{c.question}</p>
                    <p className="tnum mt-1 text-[10px] st-faint">{formatDateTime(c.askedAtUtc, lang)}</p>
                  </li>
                ))}
              </ul>
            </Section>
          ) : null}
        </div>
      </div>

      <Section title={t.trkItemsTitle} hint={t.trkItemsHint}>
        {view.items.length === 0 ? (
          <Empty>{t.portalNoCases}</Empty>
        ) : (
          <ul className="flex flex-col gap-2">
            {view.items.map((item) => (
              <li key={item.caseLineId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="tnum font-semibold" dir="ltr">{item.tooth}</span>
                  <span className="flex items-center gap-1.5">
                    {item.material ? <span className="text-xs st-mute">{item.material}</span> : null}
                    <span className="tnum text-xs st-mute">×{formatCount(item.quantity, lang)}</span>
                    {item.status === 'Cancelled' ? <Pill tone="mute">{t.trkItemCancelled}</Pill> : null}
                  </span>
                </div>
                <p className="mt-0.5 text-xs st-mute">
                  {item.shade?.trim() ? item.shade : '—'}{item.shadeSystem?.trim() ? ` (${item.shadeSystem})` : ''}
                </p>
                {item.productionTracked ? (
                  <p className="mt-1 text-[10px] st-faint">{t.trkItemTrackedAtCase}</p>
                ) : null}
              </li>
            ))}
          </ul>
        )}
      </Section>
    </div>
  );
}

function cap(value: string): string {
  return value.length === 0 ? value : value[0].toUpperCase() + value.slice(1);
}
