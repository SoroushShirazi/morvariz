// Executive dashboard: live workspace intelligence from REAL authorized endpoints only.
// Focal readiness band, animated KPIs with drill-downs, 14-day activity bars + top actions
// from the audit trail, commercial snapshot from CRM/catalog, honest planned-domains strip.
// Every figure carries its definition + source. No invented cases, revenue, or trends.

import { Link, useLocation, useParams } from 'react-router';
import { useEffect, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import { motion, useReducedMotion } from 'motion/react';
import { dateLocaleOf, useLang } from '../i18n/lang';
import type { Lang } from '../i18n/lang';
import { auditActionLabel } from '../i18n/eventLabels';
import { formatCount, formatDate, formatDateOnly, formatTime } from '../i18n/format';
import type { Dict } from '../i18n/strings';
import { localizeExceptionDetail } from './Exceptions';
import type { CaseSummary } from './Cases';
import { useAuth } from '../auth/session';
import { api, ApiError } from '../api/client';
import { BadgeCheck } from 'lucide-react';
import {
  Button,
  Empty,
  ErrorBox,
  FwdArrow,
  Page,
  Reveal,
  SecondaryButton,
  Section,
  SegmentedControl,
  Skeleton,
  StatusText,
  useCountUp,
  useMutation,
} from '../components/ui';
import { useApi } from '../components/useApi';
import { destPath, readRecents, type RecentEntry } from '../components/navMeta';
import {
  DASHBOARD_LAYOUT_VERSION,
  DASHBOARD_WIDGETS,
  defaultDashboardLayout,
  readDashboardLayoutWithVersion,
  writeDashboardLayout,
  type DashboardWidgetId,
} from '../components/dashboardWidgets';
import { dismissJourney, readLearnProgress } from '../components/academyLearn';
import { usePrefsUser } from '../theme/prefs';

interface Member {
  membershipId: string;
  status: string;
  userName?: string | null;
}
interface RosterName {
  membershipId: string;
  userName: string;
}
interface Invitation {
  invitationId: string;
  email: string;
}
interface Branch {
  branchId: string;
  isActive: boolean;
}
interface AuditEntry {
  id: string;
  actorKind: string;
  actorId: string;
  action: string;
  outcome: string;
  occurredAtUtc: string;
}
interface Clinic {
  clinicId: string;
  name: string;
  isActive: boolean;
}
interface CatalogItem {
  itemId: string;
  code: string;
  name: string;
  category: string;
  isActive: boolean;
}
interface PriceList {
  listId: string;
  name: string;
  currency: string;
  validFrom: string;
  validTo: string;
  isActive: boolean;
}

function dayKey(date: Date): string {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
}

/* ---------------------------------------------------------------------------
   Modern dashboard chrome (presentation only).
   One surface recipe for the cards Home renders, one hover row recipe for its
   lists, plus shared chips/meters. Nothing here invents data: the KPI rhythm
   is a magnitude read of the real value against its section maximum, painted
   in CSS. Numbers always render in the tabular `.tnum` style. */

const CARD_CHROME =
  'rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]';

/** Hoverable list row: soft lift, tinted surface, quiet border shift. Slightly
 *  tighter inline padding on phones keeps content readable at 320–390px. */
const ROW_CHROME =
  'group relative flex min-h-[44px] min-w-0 items-center gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 text-sm sm:px-3 ' +
  'transition-[background-color,border-color,box-shadow,transform] duration-200 ' +
  'hover:-translate-y-px hover:border-[var(--border-strong)] hover:bg-[var(--surface-tint)] hover:shadow-[var(--shadow-1)]';

/** Pill links for shortcuts, recents and quick actions: one shared geometry and
 *  44px touch target, two tones (neutral navigation vs accent creation). */
const PILL_LINK =
  'inline-flex min-h-[44px] max-w-full min-w-0 items-center gap-1.5 break-words rounded-[var(--r-pill)] border px-4 py-2 text-start text-sm font-semibold transition-colors ';
const PILL_LINK_NEUTRAL =
  `${PILL_LINK}border-[var(--border)] bg-[var(--surface)] text-[var(--ink)] hover:border-[var(--accent)] hover:bg-[var(--surface-tint)]`;
const PILL_LINK_ACCENT =
  `${PILL_LINK}border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)] hover:bg-[var(--accent)] hover:text-[var(--on-accent)] dark:text-[var(--accent)] dark:hover:text-[var(--on-accent)]`;

type Tone = 'accent' | 'ok' | 'warn' | 'err' | 'info' | 'craft' | 'mute';

const CHIP_TONE: Record<Tone, string> = {
  accent: 'bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]',
  ok: 'bg-[var(--ok-soft)] text-[var(--ok)]',
  warn: 'bg-[var(--warn-soft)] text-[var(--warn)]',
  err: 'bg-[var(--err-soft)] text-[var(--err)]',
  info: 'bg-[var(--info-soft)] text-[var(--info)]',
  craft: 'bg-[var(--craft-soft)] text-[var(--craft)]',
  mute: 'bg-[var(--bg)] text-[var(--ink-2)]',
};

const METER_TONE: Record<Tone, string> = {
  accent: 'bg-[var(--accent)]',
  ok: 'bg-[var(--ok)]',
  warn: 'bg-[var(--warn)]',
  err: 'bg-[var(--err)]',
  info: 'bg-[var(--info)]',
  craft: 'bg-[var(--craft)]',
  mute: 'bg-[var(--ink-3)]',
};

/** Compact status chip: soft semantic tint, inset hairline, tight type. */
function Chip({ tone = 'mute', children }: { tone?: Tone; children: ReactNode }) {
  return (
    <span
      className={`inline-flex min-h-[1.5rem] shrink-0 items-center gap-1.5 rounded-[var(--r-pill)] px-2.5 text-[0.6875rem] font-bold tabular-nums shadow-[inset_0_0_0_1px_rgb(0_0_0/0.05)] ${CHIP_TONE[tone]}`}
    >
      <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-current" />
      {children}
    </span>
  );
}

/**
 * 12-tick magnitude rhythm for KPI cards. The filled tick count reads the real
 * value against the largest card in the same group on a compressive log scale
 * (so a real but small figure stays visible next to a much larger one). Tick
 * heights are a fixed visual ramp, never a time series. aria-hidden: the
 * printed number is the authoritative reading.
 */
function KpiMeter({ value, max, tone = 'accent' }: { value: number; max: number; tone?: Tone }) {
  const ticks = 12;
  const ratio =
    value > 0 && max > 1 ? Math.log10(Math.max(1, value)) / Math.log10(max) : 0;
  const filled = value > 0 ? Math.min(ticks, Math.max(1, Math.round(ratio * ticks))) : 0;
  return (
    <span aria-hidden className="mt-2.5 flex h-5 items-end gap-[2px] sm:mt-3 sm:gap-[3px]">
      {Array.from({ length: ticks }, (_, i) => (
        <span
          key={i}
          className={`min-w-0 flex-1 rounded-[1px] transition-colors duration-300 ${
            i < filled ? METER_TONE[tone] : 'bg-[var(--bg-deep)]'
          }`}
          style={{ height: `${34 + ((i * 37) % 66)}%`, opacity: i < filled ? 1 - i * 0.045 : 1 }}
        />
      ))}
    </span>
  );
}

/** Large KPI figure: tabular, tight leading, slightly negative tracking.
 *  Scales with the card's inline size (KpiCard is a size container) so a
 *  2-column grid at 320px keeps numbers whole instead of clipping them. */
const KPI_NUMBER = 'font-display tnum mt-1.5 block whitespace-nowrap text-[clamp(1.375rem,20cqw,2.125rem)] font-bold leading-none tracking-[-0.015em] sm:mt-2';

interface HomeLayout {
  membershipId: string;
  shortcutIds: string[];
  isCustomized: boolean;
  updatedAtUtc: string | null;
}

const ADMIN_SHORTCUTS = ['queue', 'shipments', 'finance', 'inventory', 'procurement', 'members'];
const MEMBER_SHORTCUTS = ['queue', 'cases', 'inventory', 'desk', 'shipments', 'catalog'];

// G41: per-member Home shortcuts. Role defaults until the member customizes;
// the selection persists per membership (display preference only — data authZ
// is untouched). Unknown ids from the server are ignored, never rendered.
function ShortcutsSection({ orgId, can }: { orgId: string; can?: (perm: string) => boolean }) {
  const { t } = useLang();
  const { memberships } = useAuth();
  const me = memberships.find((m) => m.orgId === orgId) ?? null;
  const layout = useApi<HomeLayout>(me ? `/memberships/${me.membershipId}/home` : null);
  const mutation = useMutation();
  const [customizing, setCustomizing] = useState(false);
  const [draft, setDraft] = useState<string[] | null>(null);
  // Customize focus contract: entering moves focus into the panel (the trigger
  // unmounts), leaving returns it to the trigger. Without this both
  // transitions drop focus to <body> for keyboard + screen-reader users.
  // (ui.tsx primitives are shared, so the trigger is targeted by id.)
  const panelRef = useRef<HTMLDivElement>(null);
  const wasCustomizing = useRef(false);
  useEffect(() => {
    if (customizing && !wasCustomizing.current) panelRef.current?.focus();
    else if (!customizing && wasCustomizing.current) document.getElementById('shortcuts-customize')?.focus();
    wasCustomizing.current = customizing;
  }, [customizing]);

  function cancelCustomizing() {
    if (mutation.busy) return;
    setCustomizing(false);
    setDraft(null);
    mutation.clearError();
  }

  const catalog: { id: string; to: string; label: string; need?: string }[] = [
    { id: 'cases', to: `/org/${orgId}/cases`, label: t.cases, need: 'cases.read' },
    { id: 'queue', to: `/org/${orgId}/queue`, label: t.queue, need: 'tasks.read' },
    { id: 'shipments', to: `/org/${orgId}/shipments`, label: t.shipments, need: 'shipping.read' },
    { id: 'finance', to: `/org/${orgId}/finance`, label: t.finance, need: 'finance.read' },
    { id: 'inventory', to: `/org/${orgId}/inventory`, label: t.inventory, need: 'inventory.read' },
    { id: 'procurement', to: `/org/${orgId}/procurement`, label: t.procurement },
    { id: 'members', to: `/org/${orgId}/members`, label: t.members, need: 'users.read' },
    { id: 'audit', to: `/org/${orgId}/audit`, label: t.audit, need: 'audit.read' },
    { id: 'catalog', to: `/org/${orgId}/catalog`, label: t.catalog, need: 'catalog.read' },
    { id: 'desk', to: `/org/${orgId}/desk`, label: t.desk },
  ];
  const known = (ids: string[]) => ids.filter((id) => catalog.some((c) => c.id === id));
  const isAdmin = (me?.roles ?? []).includes('Administrator');
  const roleDefault = isAdmin ? ADMIN_SHORTCUTS : MEMBER_SHORTCUTS;
  // Discoverability fix: a non-admin who is explicitly granted a module keeps
  // the role default AND gains the permitted shortcut — permission can only
  // add destinations here, never hide the role default. Unknown mappings and
  // pending permission reads fail open; target pages enforce authorization.
  const permitted = can
    ? catalog.filter((c) => c.need && !roleDefault.includes(c.id) && can(c.need)).map((c) => c.id)
    : [];
  const effective = layout.data?.isCustomized
    ? known(layout.data.shortcutIds)
    : [...roleDefault, ...permitted.filter((id) => !roleDefault.includes(id))];
  const shown = customizing ? (draft ?? effective) : effective;

  function toggle(id: string) {
    setDraft((d) => {
      const base = d ?? effective;
      return base.includes(id) ? base.filter((x) => x !== id) : [...base, id];
    });
  }

  function save() {
    if (!me) return;
    const ids = draft ?? effective;
    void mutation.run(
      () => api(`/memberships/${me.membershipId}/home`, {
        method: 'PUT',
        body: JSON.stringify({ shortcutIds: ids }),
      }),
      layout.refresh,
    ).then((ok) => {
      if (!ok) return;
      setCustomizing(false);
      setDraft(null);
    });
  }

  if (!me) return null;
  return (
    <Section title={t.myShortcuts} hint={t.myShortcutsHint}>
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      {layout.error && layout.data ? <ErrorBox error={layout.error} onRetry={layout.refresh} /> : null}
      {layout.loading && !layout.data ? (
        <Skeleton lines={1} />
      ) : layout.error && !layout.data ? (
        <ErrorBox error={layout.error} onRetry={layout.refresh} />
      ) : customizing ? (
        <div
          ref={panelRef}
          tabIndex={-1}
          role="group"
          aria-label={t.customizeShortcuts}
          onKeyDown={(e) => {
            if (e.key === 'Escape') cancelCustomizing();
          }}
          className="focus:outline-none"
        >
          {mutation.busy ? <span role="status" className="sr-only">{t.saving}</span> : null}
          <ul aria-label={t.myShortcuts} className="grid gap-1.5 sm:grid-cols-2">
            {catalog.map((c) => (
              <li key={c.id} className="min-w-0">
                <label className="flex min-h-[44px] cursor-pointer items-center gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
                  <input
                    type="checkbox"
                    checked={shown.includes(c.id)}
                    onChange={() => toggle(c.id)}
                    disabled={mutation.busy}
                    className="h-4 w-4 shrink-0 accent-[var(--accent)] disabled:opacity-50"
                  />
                  <span className="min-w-0 flex-1 break-words text-start font-medium leading-snug">{c.label}</span>
                </label>
              </li>
            ))}
          </ul>
          <div className="mt-2.5 flex flex-wrap gap-2">
            <Button disabled={mutation.busy} onClick={save}>{t.save}</Button>
            <SecondaryButton
              disabled={mutation.busy}
              onClick={cancelCustomizing}
            >
              {t.cancel}
            </SecondaryButton>
          </div>
        </div>
      ) : effective.length === 0 ? (
        <>
          <Empty>{t.myShortcutsHint}</Empty>
          <div className="mt-2">
            <SecondaryButton id="shortcuts-customize" onClick={() => { setDraft(effective); setCustomizing(true); }}>
              {t.customizeShortcuts}
            </SecondaryButton>
          </div>
        </>
      ) : (
        <>
          <ul className="flex flex-wrap gap-2">
            {catalog.filter((c) => effective.includes(c.id)).map((c) => (
              <li key={c.id} className="min-w-0 max-w-full">
                <Link
                  to={c.to}
                  className={PILL_LINK_NEUTRAL}
                >
                  <span className="min-w-0 break-words">{c.label}</span> <FwdArrow />
                </Link>
              </li>
            ))}
          </ul>
          <div className="mt-2">
            <SecondaryButton id="shortcuts-customize" onClick={() => { setDraft(effective); setCustomizing(true); }}>
              {t.customizeShortcuts}
            </SecondaryButton>
          </div>
        </>
      )}
      {(() => {
        // MP02 continue-working: module-level recent destinations for this
        // org (labels only — the destination page enforces authorization on
        // open, so a revoked permission degrades to its honest 403/empty
        // state instead of leaking anything here).
        const items = readRecents(orgId)
          .map((e) => ({ entry: e as RecentEntry, to: destPath(e.key) }))
          .filter((x): x is { entry: RecentEntry; to: string } => x.to !== null && x.entry.key !== 'home')
          .slice(0, 4);
        // NavLabelKey and Dict keys diverge for the workflow engine entry
        // ('workflows' → wfeTitle); everything else resolves 1:1.
        const labelFor = (key: string) =>
          key === 'workflows' ? t.wfeTitle : ((t as Record<string, string>)[key] ?? t.unknownWidget);
        if (items.length === 0) return null;
        return (
          <div className="mt-4">
            <p className="mb-1.5 text-xs font-semibold st-mute">{t.continueWorking}</p>
            <ul className="flex flex-wrap gap-2">
              {items.map(({ entry, to }) => (
                <li key={`${entry.org}:${entry.key}`} className="min-w-0 max-w-full">
                  <Link
                    to={`/org/${orgId}${to}`}
                    className={PILL_LINK_NEUTRAL}
                  >
                    <span className="min-w-0 break-words">{labelFor(entry.key)}</span> <FwdArrow />
                  </Link>
                </li>
              ))}
            </ul>
          </div>
        );
      })()}
    </Section>
  );
}

function QuickActionsSection({ orgId, can }: { orgId: string; can: (perm: string) => boolean }) {
  const { t } = useLang();
  const actions = [
    { to: `/org/${orgId}/cases#case-new`, label: t.newCase, perm: 'cases.create' },
    { to: `/org/${orgId}/clinics`, label: t.newClinic, perm: 'crm.write' },
    { to: `/org/${orgId}/members`, label: t.sendInvite, perm: 'users.invite' },
  ].filter((a) => can(a.perm));
  if (actions.length === 0) return null;
  return (
    <Section title={t.quickActions} hint={t.quickActionsHint}>
      <ul className="flex flex-wrap gap-2">
        {actions.map((a) => (
          <li key={a.to} className="min-w-0 max-w-full">
            <Link
              to={a.to}
              className={PILL_LINK_ACCENT}
            >
              <span className="min-w-0 break-words">{a.label}</span> <FwdArrow />
            </Link>
          </li>
        ))}
      </ul>
    </Section>
  );
}

export function HomePage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const location = useLocation();
  const { memberships } = useAuth();
  // Phase 16: restricted dashboard. The governance reads below require
  // users.read; a 403 on the scope read marks a non-roster principal (same
  // signal as the nav shell). Skipped queries never fire; readiness and error
  // aggregation ignore them, so technicians get an operational dashboard
  // instead of a permission ErrorBox. The server still enforces every route.
  const activeMembershipId = memberships.find((m) => m.orgId === orgId)?.membershipId ?? null;
  const effPerms = useApi<{ membershipId: string; isOwner: boolean; permissions: { permission: string }[] }>(
    activeMembershipId ? `/memberships/${activeMembershipId}/effective-permissions` : null,
  );
  const restricted = effPerms.error instanceof ApiError && effPerms.error.problem.status === 403;
  const govUrl = (path: string) => (restricted ? null : path);
  const members = useApi<Member[]>(govUrl(`/orgs/${orgId}/members`));
  const invites = useApi<Invitation[]>(govUrl(`/orgs/${orgId}/invitations`));
  const branches = useApi<Branch[]>(govUrl(`/orgs/${orgId}/branches`));
  const audit = useApi<{ items: AuditEntry[]; total: number }>(
    govUrl(`/orgs/${orgId}/audit?page=1&pageSize=100`),
  );
  const clinics = useApi<{ items: Clinic[]; total: number }>(
    govUrl(`/orgs/${orgId}/clinics?includeInactive=true&page=1&pageSize=50`),
  );
  const catalog = useApi<{ items: CatalogItem[]; total: number }>(
    govUrl(`/orgs/${orgId}/catalog/items?includeInactive=true&page=1&pageSize=200`),
  );
  const priceLists = useApi<PriceList[]>(govUrl(`/orgs/${orgId}/price-lists`));
  // Operations load: server-side totals only (pageSize=1 keeps payloads tiny).
  const openCases = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/cases?includeClosed=false&sort=due&page=1&pageSize=1`,
  );
  const overdueCases = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/cases?includeClosed=false&sort=due&page=1&pageSize=1&due=overdue`,
  );
  const weekCases = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/cases?includeClosed=false&sort=due&page=1&pageSize=1&due=week`,
  );
  const allCases = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/cases?includeClosed=true&page=1&pageSize=1`,
  );
  const myTasks = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/tasks?assignedTo=me&page=1&pageSize=1`,
  );
  const unassignedTasks = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/tasks?assignedTo=unassigned&status=Open&page=1&pageSize=1`,
  );
  // Phase 67 KPI row: intake + completion + status split, same cheap pattern.
  const submittedCases = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/cases?includeClosed=false&status=Submitted&page=1&pageSize=1`,
  );
  const completedCases = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/cases?includeClosed=true&status=Completed&page=1&pageSize=1`,
  );
  const openTasks = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/tasks?status=Open&page=1&pageSize=1`,
  );
  const progTasks = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/tasks?status=InProgress&page=1&pageSize=1`,
  );
  // Phase 67: QC total for the KPI (the detailed block stays authoritative).
  // Fires only after permissions resolve: firing while the scope read is still
  // pending 403s for non-roster roles, and the error would stick in the ops
  // aggregation and break the restricted dashboard's zero-alert contract.
  const qualityAllowed = effPerms.data != null && !restricted;
  const pendingQc = useApi<{ items: unknown[]; total: number }>(
    qualityAllowed ? `/orgs/${orgId}/quality/pending-inspections?page=1&pageSize=1` : null,
  );
  // Upcoming deliveries: due-sorted open cases with real rows (not just totals).
  const upcomingDue = useApi<{ items: CaseSummary[]; total: number }>(
    `/orgs/${orgId}/cases?includeClosed=false&sort=due&page=1&pageSize=7`,
  );
  // Blocked work rows: same tasks endpoint with a status filter (pageSize=10 —
  // titles, reasons and owners render inline; the queue holds the full list).
  interface BlockedTask {
    taskId: string;
    caseId: string;
    title: string;
    statusNote: string | null;
    assignedMembershipId: string | null;
    dueDate: string | null;
  }
  const blockedTasks = useApi<{ items: BlockedTask[]; total: number }>(
    `/orgs/${orgId}/tasks?status=Blocked&page=1&pageSize=10`,
  );
  // Pending approvals for the daily workspace: leave requests the viewer can
  // decide right now (server-computed canReview). Independent like ops — the
  // strip simply hides until the read lands, never blocks the dashboard.
  const leaves = useApi<LeaveRequest[]>(`/orgs/${orgId}/leave-requests`);
  const exceptions = useApi<ExceptionGroup[]>(`/orgs/${orgId}/exceptions`);
  const quality = useApi<QualitySummary>(
    restricted ? null : `/orgs/${orgId}/quality/summary`,
  );

  const all = [members, invites, branches, audit, clinics, catalog, priceLists];
  const ops = [openCases, overdueCases, weekCases, myTasks, unassignedTasks, allCases, blockedTasks,
    submittedCases, completedCases, openTasks, progTasks, pendingQc, upcomingDue];
  const failed = restricted ? undefined : all.map((a) => a.error).find(Boolean);
  const ready = restricted || all.every((a) => a.data !== null);
  // Operations load independently: never render their KPIs as silent zeros, and
  // never swallow their failures (UX-05). Pending cards show an em-dash placeholder;
  // a failed ops query surfaces an inline error with retry instead of blocking the
  // whole dashboard.
  const opsError = ops.map((a) => a.error).find(Boolean) ?? null;
  const opsPending = ops.some((a) => a.data === null && !a.error);
  // Panels that render their own slice report that slice: an unrelated slow or
  // failed ops query stays on the section banner instead of replacing healthy
  // panel content with a skeleton or an error.
  const mixPending = [openCases, overdueCases, weekCases].some((q) => q.data === null && !q.error);
  const mixError = [openCases, overdueCases, weekCases].map((q) => q.error).find(Boolean) ?? null;
  const stagePending = [openTasks, progTasks, blockedTasks].some((q) => q.data === null && !q.error);
  const stageError = [openTasks, progTasks, blockedTasks].map((q) => q.error).find(Boolean) ?? null;
  const upcomingError = upcomingDue.error;
  const exceptionsPending = exceptions.data === null && !exceptions.error;
  const qualityPending = quality.data === null && !quality.error;

  function refreshAll() {
    for (const a of [...all, ...ops]) a.refresh();
    exceptions.refresh();
    quality.refresh();
    setRefreshedAt(new Date());
  }
  const [refreshedAt, setRefreshedAt] = useState<Date | null>(null);
  useEffect(() => {
    if (ready && !refreshedAt) setRefreshedAt(new Date());
  }, [ready, refreshedAt]);
  // In-page anchor links (e.g. the QC KPI pointing at #quality) only change the
  // hash on client-side navigation — nothing scrolls to the target. The quality
  // section already carries id="quality" with a scroll margin, so finish the job
  // here once the dashboard body has rendered.
  useEffect(() => {
    if (!location.hash || !ready) return;
    document.getElementById(location.hash.slice(1))?.scrollIntoView({ block: 'start' });
  }, [location.hash, ready]);
  const today = formatDate(new Date().toISOString(), lang);
  const refreshedLabel = refreshedAt
    ? `${t.asOf} ${formatTime(refreshedAt.toISOString(), lang)}`
    : null;

  return (
    <Page
      title={t.home}
      eyebrow={t.workspace}
      description={<span className="tnum">{refreshedLabel ? `${today} · ${refreshedLabel}` : today}</span>}
      actions={
        <>
          <motion.button
            whileTap={{ scale: 0.96 }}
            onClick={refreshAll}
            className="inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 py-2 text-sm font-semibold shadow-[var(--shadow-1)] hover:border-[var(--accent)] sm:px-4"
          >
            <svg aria-hidden viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth={1.8} className="h-4 w-4">
              <path d="M4 10a6 6 0 1 1 1.8 4.3M4 10V6.5M4 10h3.5" strokeLinecap="round" strokeLinejoin="round" />
            </svg>
            {t.refresh}
          </motion.button>
          <Link
            to={`/org/${orgId}/studio`}
            className="inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-sm)] bg-[var(--ink)] px-3 py-2 text-sm font-semibold text-[var(--bg)] sm:px-4"
          >
            {t.studio} <FwdArrow />
          </Link>
        </>
      }
    >
      {failed && !ready ? (
        <ErrorBox
          error={failed}
          onRetry={refreshAll}
        />
      ) : !ready ? (
        <DashboardSkeleton />
      ) : (
        <DashboardBody
          activeMembers={members.data?.filter((m) => m.status === 'Active').length ?? 0}
          pendingInvites={invites.data ?? []}
          activeBranches={branches.data?.filter((b) => b.isActive).length ?? 0}
          auditTotal={audit.data?.total ?? 0}
          auditItems={audit.data?.items ?? []}
          clinicTotal={clinics.data?.total ?? 0}
          catalogItems={catalog.data?.items ?? []}
          catalogTotal={catalog.data?.total ?? 0}
          priceLists={priceLists.data ?? []}
          openCases={openCases.data?.total ?? 0}
          casesTotal={allCases.data?.total}
          casesReady={allCases.data !== null}
          overdueCases={overdueCases.data?.total ?? 0}
          weekCases={weekCases.data?.total ?? 0}
          myTasks={myTasks.data?.total ?? 0}
          unassignedTasks={unassignedTasks.data?.total ?? 0}
          submittedCases={submittedCases.data?.total ?? 0}
          completedCases={completedCases.data?.total ?? 0}
          openReady={openCases.data !== null}
          overdueReady={overdueCases.data !== null}
          weekReady={weekCases.data !== null}
          myTasksReady={myTasks.data !== null}
          unassignedReady={unassignedTasks.data !== null}
          submittedReady={submittedCases.data !== null}
          completedReady={completedCases.data !== null}
          taskOpen={openTasks.data?.total ?? 0}
          taskProg={progTasks.data?.total ?? 0}
          pendingQcTotal={pendingQc.data?.total}
          pendingQcReady={pendingQc.data !== null}
          upcoming={upcomingDue.data?.items ?? []}
          upcomingTotal={upcomingDue.data?.total ?? 0}
          upcomingReady={upcomingDue.data !== null}
          memberRoster={(members.data ?? []).map((m) => ({ membershipId: m.membershipId, userName: m.userName ?? t.unknownUser }))}
          blockedItems={blockedTasks.data?.items ?? []}
          blockedTotal={blockedTasks.data?.total ?? 0}
          blockedReady={blockedTasks.data !== null}
          blockedError={blockedTasks.error}
          onBlockedRetry={blockedTasks.refresh}
          memberNames={Object.fromEntries(
            (members.data ?? []).flatMap((m) => (m.userName ? [[m.membershipId, m.userName]] : [])),
          )}
          opsPending={opsPending}
          opsError={opsError}
          onOpsRetry={refreshAll}
          mixPending={mixPending}
          mixError={mixError}
          stagePending={stagePending}
          stageError={stageError}
          upcomingError={upcomingError}
          exceptionsPending={exceptionsPending}
          exceptions={exceptions.data ?? []}
          exceptionsError={exceptions.error}
          onExceptionsRetry={refreshAll}
          awaiting={(leaves.data ?? []).filter((l) => l.canReview)}
          awaitingReady={leaves.data !== null}
          quality={quality.data ?? null}
          qualityPending={qualityPending}
          qualityError={quality.error}
          onQualityRetry={refreshAll}
          restricted={restricted}
          can={(perm: string) => {
            if (effPerms.data) {
              return effPerms.data.isOwner || effPerms.data.permissions.some((p: { permission: string }) => p.permission === perm);
            }
            // Non-roster principal (403 scope read): no creation affordances.
            // Anything else (still loading, other errors): fail open; the
            // target pages enforce authorization honestly.
            if (restricted) return false;
            return true;
          }}
        />
      )}
    </Page>
  );
}

function DashboardSkeleton() {
  return (
    <div className="flex flex-col gap-4" aria-hidden>
      <Skeleton lines={2} />
      <div className="grid grid-cols-2 gap-2.5 sm:gap-3 xl:grid-cols-3">
        <Skeleton lines={1} />
        <Skeleton lines={1} />
        <Skeleton lines={1} />
      </div>
      <Skeleton lines={3} />
    </div>
  );
}

function WorkloadMix(props: {
  open: number;
  overdue: number;
  week: number;
  pending: boolean;
  error: unknown;
  onRetry: () => void;
}) {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  if (props.error) {
    return (
      <Section title={t.workloadMix}>
        <ErrorBox error={props.error} onRetry={props.onRetry} />
      </Section>
    );
  }
  if (props.pending) {
    return (
      <Section title={t.workloadMix}>
        <Skeleton lines={2} />
      </Section>
    );
  }
  if (props.open === 0) {
    return (
      <Section title={t.workloadMix}>
        <p className="text-sm st-mute">{t.queueEmpty}</p>
      </Section>
    );
  }
  const dueSoon = Math.max(0, props.week - props.overdue);
  const later = Math.max(0, props.open - props.week);
  const segments = [
    { key: 'overdue', count: props.overdue, to: `/org/${orgId}/queue?due=overdue`, label: t.overdue, color: 'var(--err)' },
    { key: 'soon', count: dueSoon, to: `/org/${orgId}/queue?due=week`, label: t.dueSoon, color: 'var(--warn)' },
    { key: 'later', count: later, to: `/org/${orgId}/queue`, label: t.openLater, color: 'var(--accent)' },
  ];
  return (
    <Section title={t.workloadMix} hint={`${t.openCases}: ${formatCount(props.open, lang)}`}>
      <div
        aria-hidden
        className="flex h-3.5 overflow-hidden rounded-[var(--r-pill)] bg-[var(--bg-deep)] shadow-[inset_0_1px_2px_rgb(0_0_0/0.06)]"
      >
        {segments.map((s) => (
          <div
            key={s.key}
            style={{ flexGrow: s.count, flexBasis: 0, minWidth: s.count > 0 ? 10 : 0, background: s.color }}
          />
        ))}
      </div>
      <ul className="mt-3 flex flex-col gap-1.5">
        {segments.map((s) => (
          <li key={s.key}>
            <Link
              to={s.to}
              title={s.label}
              className={ROW_CHROME}
            >
              <span aria-hidden className="h-2 w-2 shrink-0 rounded-full" style={{ background: s.color }} />
              <span className="tnum shrink-0 font-bold">{formatCount(s.count, lang)}</span>
              <span className="min-w-0 flex-1 truncate st-mute">{s.label}</span>
              <span aria-hidden className="shrink-0 text-[var(--ink-3)] opacity-0 transition-opacity duration-200 group-hover:opacity-100">
                <FwdArrow />
              </span>
            </Link>
          </li>
        ))}
      </ul>
      <p className="tnum mt-2 text-xs st-faint">{t.workloadNetNote}</p>
    </Section>
  );
}

interface ExceptionItem {
  title: string;
  detail: string;
  caseId?: string | null;
  shipmentId?: string | null;
  detailCode?: string | null;
  detailValues?: Record<string, string> | null;
}

interface ExceptionGroup {
  kind: string;
  total: number;
  items: ExceptionItem[];
}

interface LeaveRequest {
  requestId: string;
  membershipId: string;
  memberName: string;
  kind: string;
  fromDate: string;
  toDate: string;
  days: number;
  reason: string | null;
  status: string;
  reviewedByMembershipId: string | null;
  reviewNote: string | null;
  canReview: boolean;
  createdAtUtc: string;
}

interface QualitySummary {
  inspected: number;
  passed: number;
  failed: number;
  failRate: number;
  reworkTasks: number;
  topDefects: { reason: string; count: number }[];
  recentFailures: { inspectionId: string; caseId: string; caseNumber: string; reason?: string | null; createdAtUtc: string }[];
}

interface PendingInspection {
  caseId: string;
  caseNumber: string;
  patientRef: string;
  priority: string;
  dueDate?: string | null;
}

function DashboardBody(props: {
  activeMembers: number;
  pendingInvites: Invitation[];
  activeBranches: number;
  auditTotal: number;
  auditItems: AuditEntry[];
  clinicTotal: number;
  catalogItems: CatalogItem[];
  catalogTotal: number;
  priceLists: PriceList[];
  openCases: number;
  casesTotal: number | undefined;
  casesReady: boolean;
  overdueCases: number;
  weekCases: number;
  myTasks: number;
  unassignedTasks: number;
  submittedCases: number;
  completedCases: number;
  openReady: boolean;
  overdueReady: boolean;
  weekReady: boolean;
  myTasksReady: boolean;
  unassignedReady: boolean;
  submittedReady: boolean;
  completedReady: boolean;
  taskOpen: number;
  taskProg: number;
  pendingQcTotal: number | undefined;
  pendingQcReady: boolean;
  upcoming: CaseSummary[];
  upcomingTotal: number;
  upcomingReady: boolean;
  memberRoster: RosterName[];
  blockedItems: { taskId: string; caseId: string; title: string; statusNote: string | null; assignedMembershipId: string | null; dueDate: string | null }[];
  blockedTotal: number;
  blockedReady: boolean;
  blockedError: unknown;
  onBlockedRetry: () => void;
  memberNames: Record<string, string>;
  opsPending: boolean;
  opsError: unknown;
  onOpsRetry: () => void;
  mixPending: boolean;
  mixError: unknown;
  stagePending: boolean;
  stageError: unknown;
  upcomingError: unknown;
  exceptionsPending: boolean;
  exceptions: ExceptionGroup[];
  exceptionsError: unknown;
  onExceptionsRetry: () => void;
  awaiting: LeaveRequest[];
  awaitingReady: boolean;
  quality: QualitySummary | null;
  qualityPending: boolean;
  qualityError: unknown;
  onQualityRetry: () => void;
  restricted: boolean;
  can: (perm: string) => boolean;
}) {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const failedCount = props.auditItems.filter((a) => a.outcome !== 'success').length;
  // Operational attention: real work signals, not just invites and sampled audit
  // noise. overdueCases/unassignedTasks/blockedTotal are server totals; the
  // invite list stays visible below as its own drill-down.
  const opsAttention = props.overdueCases + props.unassignedTasks + props.blockedTotal;
  const attention = opsAttention + props.pendingInvites.length;
  const calm = attention === 0;

  // Top actionable signals with deep links into the filtered queue.
  const signals: { key: string; count: number; to: string; label: string }[] = [];
  if (props.overdueCases > 0)
    signals.push({ key: 'overdue', count: props.overdueCases, to: `/org/${orgId}/queue?due=overdue`, label: t.overdue });
  if (props.blockedTotal > 0)
    signals.push({ key: 'blocked', count: props.blockedTotal, to: `/org/${orgId}/queue?view=tasks&taskStatus=Blocked`, label: t.blockedWork });
  if (props.unassignedTasks > 0)
    signals.push({ key: 'unassigned', count: props.unassignedTasks, to: `/org/${orgId}/queue?assignedTo=unassigned`, label: t.unassigned });

  // Activity window (Phase 15): the buckets and top actions re-derive from the
  // same sampled trail for 7/14/30 days. Real filtering of real displayed data;
  // the sample limit is still disclosed, never exceeded.
  const [activitySpan, setActivitySpan] = useState<'7' | '14' | '30'>('14');
  const spanDays = Number(activitySpan);
  const windowedItems = props.auditItems.filter((a) => {
    const ageMs = Date.now() - new Date(a.occurredAtUtc).getTime();
    return ageMs >= 0 && ageMs < spanDays * 86400000;
  });

  // 14-day activity buckets from the sampled audit page (labeled as sampled, never total).
  const days: { key: string; label: string; count: number }[] = [];
  for (let back = spanDays - 1; back >= 0; back--) {
    const d = new Date();
    d.setDate(d.getDate() - back);
    days.push({
      key: dayKey(d),
      label: d.toLocaleDateString(dateLocaleOf(lang), { day: 'numeric', month: 'numeric' }),
      count: 0,
    });
  }
  const byDay = new Map(days.map((d) => [d.key, d]));
  for (const a of windowedItems) {
    const slot = byDay.get(dayKey(new Date(a.occurredAtUtc)));
    if (slot) slot.count += 1;
  }
  const peak = Math.max(1, ...days.map((d) => d.count));

  const topActions = Object.entries(
    windowedItems.reduce<Record<string, number>>((acc, a) => {
      acc[a.action] = (acc[a.action] ?? 0) + 1;
      return acc;
    }, {}),
  )
    .sort((a, b) => b[1] - a[1])
    .slice(0, 5);
  const topPeak = Math.max(1, ...topActions.map(([, n]) => n));

  // Case-lifecycle audit codes render as translated labels via the shared
  // auditActionLabel map (same labels as /audit, /overview, /account); unknown
  // codes fall back to the raw code in an LTR island — never blank.
  const actionLabel = (action: string): string => auditActionLabel(action, lang);

  const categories = Object.entries(
    props.catalogItems.reduce<Record<string, number>>((acc, i) => {
      acc[i.category] = (acc[i.category] ?? 0) + 1;
      return acc;
    }, {}),
  )
    .sort((a, b) => b[1] - a[1])
    .slice(0, 6);
  const catPeak = Math.max(1, ...categories.map(([, n]) => n));

  // MP04 personalized layout: user-scoped widget order over the existing
  // sections. Only IDs are stored; availability is re-evaluated live from
  // `restricted` + `can()`, so revoked access hides widgets instead of leaking.
  const [customizing, setCustomizing] = useState(false);
  const [draft, setDraft] = useState<DashboardWidgetId[] | null>(null);
  const [layoutTick, setLayoutTick] = useState(0);
  const [savedFlash, setSavedFlash] = useState(false);
  // Same focus contract as ShortcutsSection: the Customize trigger unmounts
  // on entry and Save/Cancel unmount on exit — both must land focus
  // deliberately. Widget remove/add also unmounts the focused control, so a
  // safety net re-seats focus in the library instead of dropping to <body>.
  // (ui.tsx primitives are shared, so the trigger is targeted by id.)
  const libraryRef = useRef<HTMLDivElement>(null);
  const wasCustomizing = useRef(false);
  useEffect(() => {
    if (customizing && !wasCustomizing.current) libraryRef.current?.focus();
    else if (!customizing && wasCustomizing.current) document.getElementById('dashboard-customize')?.focus();
    wasCustomizing.current = customizing;
  }, [customizing]);
  useEffect(() => {
    if (!customizing) return;
    const active = document.activeElement;
    if (!active || active === document.body) libraryRef.current?.focus();
  });
  usePrefsUser(() => setLayoutTick((n) => n + 1));
  // MP05 first-run guidance: shown only when the learner has no completions,
  // no active journey, and never dismissed the hint. Dismissal persists in the
  // user-scoped academy pref; starting any journey hides it automatically.
  const [hintGone, setHintGone] = useState(false);
  const [setupHidden, setSetupHidden] = useState(false);
  const learnProgress = readLearnProgress();
  const reduceMotion = useReducedMotion();
  const showLearnHint = !hintGone
    && Object.keys(learnProgress.completed).length === 0
    && !learnProgress.activeJourney
    && !learnProgress.dismissed.includes('home-hint');
  // Dismissing unmounts the hint section: land focus on the next stable
  // control instead of dropping it to <body>.
  const prevHint = useRef(showLearnHint);
  useEffect(() => {
    if (prevHint.current && !showLearnHint && hintGone) {
      (customizing ? libraryRef.current : document.getElementById('dashboard-customize'))?.focus();
    }
    prevHint.current = showLearnHint;
  });
  // Re-resolve after mount: a boot silent-refresh may restore the access token
  // (which scopes the prefs key) before or after this component mounts. The
  // prefs-user event covers the former; this covers the latter.
  useEffect(() => {
    setLayoutTick((n) => n + 1);
  }, []);
  void layoutTick;
  const storedWithVersion = readDashboardLayoutWithVersion();
  const stored = storedWithVersion?.ids ?? null;
  const baseOrder = stored ?? defaultDashboardLayout(props.restricted);
  const passes = (id: DashboardWidgetId) => {
    const def = DASHBOARD_WIDGETS.find((w) => w.id === id);
    if (!def) return false;
    if (def.hideWhenRestricted && props.restricted) return false;
    if (def.need && !props.can(def.need)) return false;
    return true;
  };
  const available = baseOrder.filter(passes);
  // Forward compat: only merge registry additions when the stored layout
  // predates the current version. Never re-add widgets the user hid from a
  // current-version layout — that would undo their explicit choice.
  if (stored && (storedWithVersion?.v ?? 0) < DASHBOARD_LAYOUT_VERSION) {
    for (const w of DASHBOARD_WIDGETS) {
      if (!baseOrder.includes(w.id) && passes(w.id)) available.push(w.id);
    }
  }
  const order = customizing ? (draft ?? available) : available;

  function moveWidget(id: DashboardWidgetId, dir: -1 | 1) {
    setDraft((d) => {
      const base = d ?? available;
      const ix = base.indexOf(id);
      const jx = ix + dir;
      if (ix < 0 || jx < 0 || jx >= base.length) return base;
      const next = [...base];
      [next[ix], next[jx]] = [next[jx], next[ix]];
      return next;
    });
  }

  function toggleWidget(id: DashboardWidgetId) {
    setDraft((d) => {
      const base = d ?? available;
      if (base.includes(id)) return base.filter((x) => x !== id);
      const full = defaultDashboardLayout(props.restricted);
      const next = [...base, id];
      next.sort((a, b) => full.indexOf(a) - full.indexOf(b));
      return next;
    });
  }

  function saveLayout() {
    writeDashboardLayout(draft ?? available);
    setCustomizing(false);
    setDraft(null);
    setSavedFlash(true);
  }

  function widgetLabel(id: DashboardWidgetId): string {
    switch (id) {
      case 'setup': return t.setupTitle;
      case 'shortcuts': return t.myShortcuts;
      case 'quickActions': return t.quickActions;
      case 'kpis': return t.overview;
      case 'workloadMix': return t.workloadMix;
      case 'attention': return t.attention;
      case 'quality': return t.quality;
      case 'operations': return t.operations;
      case 'analytics': return t.caseFlow;
      case 'teamWorkload': return t.teamWorkload;
      case 'deliveries': return t.upcomingDeliveries;
      case 'blocked': return t.blockedWork;
      case 'awaiting': return t.awaitingReview;
      case 'activity': return t.activityDays;
      case 'commercial': return t.commercialSnap;
      default: return t.unknownWidget;
    }
  }

  // MP04 widget renderers: the pre-existing dashboard sections, unchanged in
  // content and data wiring, extracted as plain render functions so the
  // personalized `order` drives DOM order (reading order = visual order).
  function renderSetup(): ReactNode {
    if (props.restricted || !props.casesReady || setupHidden) return null;
    const steps = [      { to: `/org/${orgId}/clinics`, label: t.newClinic, body: t.setupClinicsBody, done: props.clinicTotal > 0 },
      { to: `/org/${orgId}/catalog`, label: t.catalog, body: t.setupCatalogBody, done: props.catalogTotal > 0 },
      { to: `/org/${orgId}/invitations`, label: t.invitations, body: t.setupTeamBody, done: props.activeMembers > 1 || props.pendingInvites.length > 0 },
      { to: `/org/${orgId}/cases#case-new`, label: t.newCase, body: t.setupCasesBody, done: (props.casesTotal ?? 0) > 0 },
    ];
    if (steps.every((s) => s.done)) {
      return (
        <Section
          title={t.setupTitle}
          hint={t.setupHint}
          action={
            <SecondaryButton onClick={() => setSetupHidden(true)}>{t.hsHide}</SecondaryButton>
          }
        >
          <div className="flex items-center gap-2.5 rounded-[var(--r-md)] border border-[var(--ok)] bg-[var(--ok-soft)] p-3.5">
            <BadgeCheck aria-hidden className="h-5 w-5 shrink-0 text-[var(--ok)]" />
            <div className="min-w-0">
              <p className="text-sm font-bold st-ok">{t.hsDone}</p>
              <p className="mt-0.5 text-xs st-mute">{t.hsDoneHint}</p>
            </div>
          </div>
        </Section>
      );
    }
    const doneCount = steps.filter((s) => s.done).length;
    const nextIx = steps.findIndex((s) => !s.done);
    const pct = Math.round((doneCount / steps.length) * 100);
    return (
      <Section
        title={t.setupTitle}
        hint={t.setupHint}
        action={
          <div className="flex items-center gap-2">
            <span aria-hidden className="h-1.5 w-16 overflow-hidden rounded-full bg-[var(--bg-deep)] sm:w-24">
              <span className="block h-full rounded-full bg-[var(--ok)] transition-[width] duration-500" style={{ width: `${pct}%` }} />
            </span>
            <span className="tnum text-xs font-bold st-mute">
              {formatCount(doneCount, lang)}/{formatCount(steps.length, lang)}
            </span>
          </div>
        }
      >
        <ol className="grid gap-2 sm:grid-cols-2">
          {steps.map((s, i) => {
            const isNext = i === nextIx;
            return (
              <li key={s.to}>
                <Link
                  to={s.to}
                  className={`group flex h-full min-h-[44px] items-start gap-3 p-3 transition-[border-color,box-shadow,transform] duration-200 hover:-translate-y-0.5 hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)] sm:p-3.5 ${CARD_CHROME} ${
                    isNext ? 'ring-2 ring-[var(--accent-soft)]' : ''
                  } ${s.done ? 'bg-[var(--surface)]' : ''}`}
                >
                  <span
                    aria-hidden
                    className={`flex h-8 w-8 shrink-0 items-center justify-center rounded-full text-xs font-bold tabular-nums ${
                      s.done
                        ? 'bg-[var(--ok-soft)] text-[var(--ok)]'
                        : isNext
                          ? 'bg-[var(--accent)] text-[var(--on-accent)] shadow-[0_2px_8px_-2px_var(--accent)]'
                          : 'bg-[var(--bg)] text-[var(--ink-2)]'
                    }`}
                  >
                    {s.done ? <BadgeCheck aria-hidden className="h-4 w-4" /> : formatCount(i + 1, lang)}
                  </span>
                  <span className="min-w-0 flex-1">
                    <span className={`block break-words text-sm font-semibold leading-snug ${s.done ? 'st-mute' : ''}`}>{s.label}</span>
                    <span className="mt-0.5 block text-xs leading-snug st-faint" title={s.body}>{s.body}</span>
                  </span>
                  <span className="ms-auto shrink-0 pt-1 text-[var(--ink-3)]">
                    {s.done ? <Chip tone="ok">{t.setupDone}</Chip> : <FwdArrow />}
                  </span>
                </Link>
              </li>
            );
          })}
        </ol>
      </Section>
    );
  }

  function renderKpis(): ReactNode {
    if (props.restricted) return null;
    const kpiMax = Math.max(
      1,
      props.activeMembers,
      props.pendingInvites.length,
      props.clinicTotal,
      props.catalogTotal,
      props.activeBranches,
      props.auditTotal,
    );
    return (
      <section aria-label={t.overviewFigures} className="grid grid-cols-2 gap-2.5 sm:gap-3 lg:grid-cols-3">
        <KpiCard
          delay={0}
          label={t.membersActive}
          value={props.activeMembers}
          hint={`${t.kpiMembersDef}`}
          to={`/org/${orgId}/members`}
          meterMax={kpiMax}
          tone="ok"
        />
        <KpiCard
          delay={0.06}
          label={t.pendingInvites}
          value={props.pendingInvites.length}
          hint={`${t.kpiInvitesDef}`}
          to={`/org/${orgId}/invitations`}
          alert={props.pendingInvites.length > 0}
          meterMax={kpiMax}
          tone="info"
        />
        <KpiCard
          delay={0.12}
          label={t.clinics}
          value={props.clinicTotal}
          hint={`${t.clinic}`}
          to={`/org/${orgId}/clinics`}
          meterMax={kpiMax}
          tone="accent"
        />
        <KpiCard
          delay={0.18}
          label={t.catalog}
          value={props.catalogTotal}
          hint={`${t.catalogItem}`}
          to={`/org/${orgId}/catalog`}
          meterMax={kpiMax}
          tone="craft"
        />
        <KpiCard
          delay={0.24}
          label={t.branchesActive}
          value={props.activeBranches}
          hint={`${t.kpiBranchesDef}`}
          to={`/org/${orgId}/branches`}
          meterMax={kpiMax}
          tone="info"
        />
        <KpiCard
          delay={0.3}
          label={t.auditEvents}
          value={props.auditTotal}
          hint={`${t.kpiAuditDef}`}
          to={`/org/${orgId}/audit`}
          meterMax={kpiMax}
          tone="mute"
        />
      </section>
    );
  }

  function renderOperations(): ReactNode {
    const opsMax = Math.max(
      1,
      props.openCases,
      props.overdueCases,
      props.weekCases,
      props.myTasks,
      props.unassignedTasks,
      props.blockedTotal,
      props.submittedCases,
      props.completedCases,
      props.pendingQcTotal ?? 0,
    );
    return (
      <div>
        <Section title={t.operations} hint={t.operationsHint}>
          {props.opsError ? <div className="mb-3"><ErrorBox error={props.opsError} onRetry={props.onOpsRetry} /></div> : null}
          <div className="grid grid-cols-2 gap-2.5 sm:gap-3 lg:grid-cols-3 xl:grid-cols-5">
            <KpiCard
              delay={0}
              label={t.openCases}
              value={props.openCases}
              pending={!props.openReady}
              hint={`${t.kpiOpenCasesDef}`}
              to={`/org/${orgId}/queue`}
              meterMax={opsMax}
              tone="accent"
            />
            <KpiCard
              delay={0.06}
              label={t.overdueCases}
              value={props.overdueCases}
              pending={!props.overdueReady}
              hint={`${t.kpiOverdueDef}`}
              to={`/org/${orgId}/queue?due=overdue`}
              alert={props.overdueReady && props.overdueCases > 0}
              meterMax={opsMax}
              tone="err"
            />
            <KpiCard
              delay={0.12}
              label={t.dueWeekCases}
              value={props.weekCases}
              pending={!props.weekReady}
              hint={`${t.kpiWeekDef}`}
              to={`/org/${orgId}/queue?due=week`}
              meterMax={opsMax}
              tone="warn"
            />
            <KpiCard
              delay={0.18}
              label={t.myOpenTasks}
              value={props.myTasks}
              pending={!props.myTasksReady}
              hint={`${t.kpiMyTasksDef}`}
              to={`/org/${orgId}/queue?view=tasks&assignedTo=me`}
              meterMax={opsMax}
              tone="info"
            />
            <KpiCard
              delay={0.24}
              label={t.unassignedTasks}
              value={props.unassignedTasks}
              pending={!props.unassignedReady}
              hint={`${t.kpiUnassignedTasksDef}`}
              to={`/org/${orgId}/queue?view=tasks&assignedTo=unassigned`}
              alert={props.unassignedReady && props.unassignedTasks > 0}
              meterMax={opsMax}
              tone="warn"
            />
            <KpiCard
              delay={0.3}
              label={t.blockedWork}
              value={props.blockedTotal}
              pending={!props.blockedReady}
              hint={`${t.blockedWorkHint}`}
              to={`/org/${orgId}/queue?view=tasks&taskStatus=Blocked`}
              alert={props.blockedReady && props.blockedTotal > 0}
              meterMax={opsMax}
              tone="err"
            />
            <KpiCard
              delay={0.36}
              label={t.submitted}
              value={props.submittedCases}
              pending={!props.submittedReady}
              hint={`${t.kpiSubmittedDef}`}
              to={`/org/${orgId}/cases?status=Submitted`}
              meterMax={opsMax}
              tone="accent"
            />
            <KpiCard
              delay={0.42}
              label={t.completed}
              value={props.completedCases}
              pending={!props.completedReady}
              hint={`${t.kpiCompletedDef}`}
              to={`/org/${orgId}/cases?status=Completed&includeClosed=1`}
              meterMax={opsMax}
              tone="ok"
            />
            {!props.restricted && props.pendingQcTotal !== undefined ? (
              <KpiCard
                delay={0.48}
                label={t.awaitingInspection}
                value={props.pendingQcTotal}
                pending={!props.pendingQcReady}
                hint={`${t.kpiPendingQcDef}`}
                to="#quality"
                alert={props.pendingQcReady && props.pendingQcTotal > 0}
                meterMax={opsMax}
                tone="craft"
              />
            ) : null}
          </div>
        </Section>
      </div>
    );
  }

  function renderAnalytics(): ReactNode {
    return (
      <div className="grid gap-4 lg:grid-cols-5">
        <div className="lg:col-span-3">
          <CaseFlowPanel orgId={orgId ?? ''} disabled={props.restricted} />
        </div>
        <div className="lg:col-span-2">
          <StagePanel
            open={props.taskOpen}
            prog={props.taskProg}
            blocked={props.blockedTotal}
            pending={props.stagePending}
            error={props.stageError}
            onRetry={props.onOpsRetry}
          />
        </div>
      </div>
    );
  }

  function renderBlocked(): ReactNode {
    return (
      <Section
        title={t.blockedWork}
        hint={t.blockedWorkHint}
        action={
          <Link to={`/org/${orgId}/queue?view=tasks&taskStatus=Blocked`} className="inline-flex min-h-[44px] items-center gap-1.5 text-xs font-semibold underline">
            {t.viewAll} <FwdArrow />
          </Link>
        }
      >
        {props.blockedError ? (
          <ErrorBox error={props.blockedError} onRetry={props.onBlockedRetry} />
        ) : !props.blockedReady ? (
          <Skeleton lines={2} />
        ) : props.blockedItems.length === 0 ? (
          <Empty>{t.noBlockedWork}</Empty>
        ) : (
          <>
            <ul className="flex flex-col gap-2">
              {props.blockedItems.map((task) => (
                <li key={task.taskId}>
                  <Link
                    to={`/org/${orgId}/cases/${task.caseId}`}
                    title={task.title}
                    className={`${ROW_CHROME} items-center`}
                  >
                    <span aria-hidden className="h-8 w-[3px] shrink-0 rounded-full bg-[var(--err)]" />
                    <span className="min-w-0 flex-1">
                      <span className="line-clamp-2 break-words font-semibold leading-snug">{task.title}</span>
                      <span className="tnum mt-0.5 block truncate text-xs st-faint">
                        {task.statusNote ?? '—'}
                        {task.assignedMembershipId && props.memberNames[task.assignedMembershipId]
                          ? ` · ${props.memberNames[task.assignedMembershipId]}`
                          : ''}
                        {task.dueDate ? ` · ${formatDateOnly(task.dueDate, lang)}` : ''}
                      </span>
                    </span>
                    <span className="flex shrink-0 items-center gap-1.5">
                      <Chip tone="err">{t.taskBlocked}</Chip>
                      <span aria-hidden className="text-[var(--ink-3)] opacity-0 transition-opacity duration-200 group-hover:opacity-100 rtl:rotate-180">
                        <FwdArrow />
                      </span>
                    </span>
                  </Link>
                </li>
              ))}
            </ul>
          </>
        )}
      </Section>
    );
  }

  function renderAwaiting(): ReactNode {
    if (!props.awaitingReady || props.awaiting.length === 0) return null;
    return (
      <Section
        title={t.awaitingReview}
        hint={t.awaitingReviewHint}
        action={
          <Link to={`/org/${orgId}/members`} className="inline-flex min-h-[44px] items-center gap-1.5 text-xs font-semibold underline">
            {t.viewAll} <FwdArrow />
          </Link>
        }
      >
        <ul className="flex flex-col gap-2">
          {props.awaiting.slice(0, 5).map((r) => (
            <li key={r.requestId}>
              <Link
                to={`/org/${orgId}/members`}
                title={r.memberName}
                className={`${ROW_CHROME} items-center`}
              >
                <span className="tnum min-w-0 flex-1">
                  <span className="block truncate font-semibold">{r.memberName}</span>
                  <span className="mt-0.5 block truncate text-xs st-faint">
                    {r.kind === 'Sick' ? t.kindSick : t.kindLeave} · {formatDateOnly(r.fromDate, lang)} <span aria-hidden className="inline-block rtl:rotate-180">→</span> {formatDateOnly(r.toDate, lang)} ({formatCount(r.days, lang)} ${t.forecastDays})
                  </span>
                </span>
                <Chip tone="info"><StatusText code={r.status} /></Chip>
              </Link>
            </li>
          ))}
        </ul>
      </Section>
    );
  }

  function renderActivity(): ReactNode {
    if (props.restricted) return null;
    return (
      <div className="grid gap-4 lg:grid-cols-5">
        <Reveal className="lg:col-span-3" delay={0.05}>
          <Section
            title={t.activityDays}
            hint={t.sampledHint}
            action={
              <div className="flex flex-wrap items-center gap-2">
                <SegmentedControl
                  label={t.activityDays}
                  value={activitySpan}
                  onChange={setActivitySpan}
                  options={[
                    { value: '7', label: `${formatCount(7, lang)} ${t.forecastDays}` },
                    { value: '14', label: `${formatCount(14, lang)} ${t.forecastDays}` },
                    { value: '30', label: `${formatCount(30, lang)} ${t.forecastDays}` },
                  ]}
                />
                <Link to={`/org/${orgId}/audit`} className="inline-flex min-h-[44px] items-center text-xs font-semibold underline">
                  {t.viewAll} <FwdArrow />
                </Link>
              </div>
            }
          >
            {windowedItems.length === 0 ? (
              <Empty>{t.noActivityYet}</Empty>
            ) : (
              <figure>
                <div className="flex gap-2">
                  <div
                    aria-hidden
                    className="tnum flex h-28 w-9 shrink-0 flex-col justify-between pb-0.5 text-[0.625rem] st-faint sm:h-32"
                  >
                    <span>{formatCount(peak, lang)}</span>
                    <span>{formatCount(0, lang)}</span>
                  </div>
                  <div className="relative min-w-0 flex-1">
                    {/* Quiet gridlines + baseline: honest scale for the bars. */}
                    <div aria-hidden className="pointer-events-none absolute inset-x-0 top-0 h-28 sm:h-32">
                      {[0, 1, 2].map((i) => (
                        <span
                          key={i}
                          className="absolute inset-x-0 border-t border-dashed border-[var(--border)]"
                          style={{ top: `${(i / 3) * 100}%` }}
                        />
                      ))}
                      <span className="absolute inset-x-0 bottom-0 border-t border-[var(--border-strong)]" />
                    </div>
                    <div
                      role="img"
                      aria-label={`${t.activityDays}: ${formatCount(windowedItems.length, lang)}`}
                      className="relative flex h-28 items-end gap-1 sm:gap-1.5 sm:h-32"
                    >
                      {days.map((d, i) => (
                        <motion.div
                          key={d.key}
                          initial={reduceMotion ? { scaleY: 1 } : { scaleY: 0 }}
                          whileInView={reduceMotion ? undefined : { scaleY: 1 }}
                          viewport={{ once: true }}
                          transition={reduceMotion ? { duration: 0 } : { duration: 0.4, delay: i * 0.03, ease: [0.2, 0.7, 0.3, 1] }}
                          style={{
                            height: `${Math.max(4, (d.count / peak) * 100)}%`,
                            backgroundImage: d.count > 0
                              ? 'linear-gradient(180deg, var(--accent) 0%, var(--accent-ink) 100%)'
                              : undefined,
                          }}
                          title={`${d.label}: ${formatCount(d.count, lang)}`}
                          className={`min-w-0 flex-1 origin-bottom rounded-t-[0.25rem] transition-colors duration-150 ${
                            d.count > 0 ? 'hover:brightness-110' : 'bg-[var(--bg-deep)]'
                          }`}
                        />
                      ))}
                    </div>
                  </div>
                </div>
                <figcaption className="tnum mt-2 flex justify-between text-[0.6875rem] st-faint">
                  <span className="ps-11">{days[0].label}</span>
                  <span>{days[Math.floor((days.length - 1) / 2)].label}</span>
                  <span>{days[days.length - 1].label}</span>
                </figcaption>
                <ul className="sr-only">
                  {days.map((d) => (
                    <li key={d.key}>
                      {d.label}: {formatCount(d.count, lang)}
                    </li>
                  ))}
                </ul>
              </figure>
            )}
          </Section>
        </Reveal>
        <Reveal className="lg:col-span-2" delay={0.12}>
          <Section title={t.topActions} hint={t.audit}>
            {topActions.length === 0 ? (
              <Empty>{t.noTopActionsYet}</Empty>
            ) : (
              <ul className="flex flex-col gap-3">
                {topActions.map(([action, n], i) => (
                  <li key={action}>
                    <div className="mb-1.5 flex items-center justify-between gap-2 text-xs">
                      <span className="tnum min-w-0 truncate font-semibold" title={action} dir="auto">{actionLabel(action)}</span>
                      <span className="tnum shrink-0 rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2 py-0.5 text-[0.6875rem] font-bold st-mute">
                        {formatCount(n, lang)}
                      </span>
                    </div>
                    <div className="h-1.5 overflow-hidden rounded-full bg-[var(--bg-deep)] shadow-[inset_0_1px_1px_rgb(0_0_0/0.05)]">
                      <motion.div
                        initial={reduceMotion ? { width: `${(n / topPeak) * 100}%` } : { width: 0 }}
                        whileInView={reduceMotion ? undefined : { width: `${(n / topPeak) * 100}%` }}
                        viewport={{ once: true }}
                        transition={reduceMotion ? { duration: 0 } : { duration: 0.5, delay: i * 0.06, ease: [0.2, 0.7, 0.3, 1] }}
                        className="h-full rounded-full bg-[var(--accent-2)]"
                      />
                    </div>
                  </li>
                ))}
              </ul>
            )}
          </Section>
        </Reveal>
      </div>
    );
  }

  function renderCommercial(): ReactNode {
    if (props.restricted) return null;
    return (
      <div className="grid gap-4 lg:grid-cols-5">
        <Reveal className="lg:col-span-3" delay={0.05}>
          <Section
            title={t.commercialSnap}
            hint={t.catalog}
            action={
              <Link to={`/org/${orgId}/catalog`} className="inline-flex min-h-[44px] items-center text-xs font-semibold underline">
                {t.viewAll} <FwdArrow />
              </Link>
            }
          >
            {categories.length === 0 ? (
              <Empty>{t.noCatalogMix}</Empty>
            ) : (
              <ul className="flex flex-col gap-1">
                {categories.map(([cat, n], i) => (
                  <li key={cat} className="flex items-center gap-3 rounded-[var(--r-sm)] px-2 py-1.5 text-sm transition-colors hover:bg-[var(--surface-tint)]">
                    <span className="w-24 shrink-0 truncate text-xs font-semibold st-mute sm:w-28" title={cat}>{cat}</span>
                    <div className="h-1.5 min-w-0 flex-1 overflow-hidden rounded-full bg-[var(--bg-deep)] shadow-[inset_0_1px_1px_rgb(0_0_0/0.05)]">
                      <motion.div
                        initial={reduceMotion ? { width: `${(n / catPeak) * 100}%` } : { width: 0 }}
                        whileInView={reduceMotion ? undefined : { width: `${(n / catPeak) * 100}%` }}
                        viewport={{ once: true }}
                        transition={reduceMotion ? { duration: 0 } : { duration: 0.5, delay: i * 0.06, ease: [0.2, 0.7, 0.3, 1] }}
                        className="h-full rounded-full bg-[var(--craft)]"
                      />
                    </div>
                    <span className="tnum w-9 shrink-0 text-end text-xs font-bold">{formatCount(n, lang)}</span>
                  </li>
                ))}
              </ul>
            )}
          </Section>
        </Reveal>
        <Reveal className="lg:col-span-2" delay={0.12}>
          <Section
            title={t.priceLists}
            hint={t.priceList}
            action={
              <Link to={`/org/${orgId}/price-lists`} className="inline-flex min-h-[44px] items-center text-xs font-semibold underline">
                {t.viewAll} <FwdArrow />
              </Link>
            }
          >
            {props.priceLists.length === 0 ? (
              <Empty>{t.noPriceLists}</Empty>
            ) : (
              <ul className="flex flex-col gap-2">
                {props.priceLists.slice(0, 4).map((l) => (
                  <li
                    key={l.listId}
                    className="flex items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5 text-sm shadow-[var(--shadow-1)] transition-colors hover:border-[var(--border-strong)] hover:bg-[var(--surface-tint)]"
                  >
                    <span className="min-w-0">
                      <span className="block truncate font-semibold">{l.name}</span>
                      <span className="tnum mt-0.5 block text-xs st-faint">
                        {formatDateOnly(l.validFrom, lang)} <span aria-hidden className="inline-block rtl:rotate-180">→</span> {formatDateOnly(l.validTo, lang)}
                      </span>
                    </span>
                    <Chip tone={l.isActive ? 'ok' : 'mute'}>
                      {l.isActive ? t.connected : t.retired}
                    </Chip>
                  </li>
                ))}
              </ul>
            )}
          </Section>
        </Reveal>
      </div>
    );
  }

  // MP04 widget dispatcher: personalized DOM order (reading order = visual
  // order). Component widgets reuse the existing sections verbatim; inline
  // widgets use the render functions above. Availability was already filtered
  // into `order`, so this never renders a restricted widget.
  function renderWidget(id: DashboardWidgetId): ReactNode {
    switch (id) {
      case 'setup': return renderSetup();
      case 'shortcuts': return <ShortcutsSection orgId={orgId ?? ''} can={props.can} />;
      case 'quickActions': return <QuickActionsSection orgId={orgId ?? ''} can={props.can} />;
      case 'kpis': return renderKpis();
      case 'workloadMix': return (
        <WorkloadMix
          open={props.openCases}
          overdue={props.overdueCases}
          week={props.weekCases}
          pending={props.mixPending}
          error={props.mixError}
          onRetry={props.onOpsRetry}
        />
      );
      case 'attention': return (
        <AttentionSection
          groups={props.exceptions}
          pending={props.exceptionsPending}
          error={props.exceptionsError}
          onRetry={props.onExceptionsRetry}
        />
      );
      case 'quality': return props.restricted ? null : (
        <QualitySection
          quality={props.quality}
          pending={props.qualityPending}
          error={props.qualityError}
          onRetry={props.onQualityRetry}
        />
      );
      case 'operations': return renderOperations();
      case 'analytics': return renderAnalytics();
      case 'teamWorkload': return props.restricted ? null : (
        <TeamWorkloadPanel orgId={orgId ?? ''} roster={props.memberRoster} />
      );
      case 'deliveries': return (
        <DeliveriesPanel
          items={props.upcoming}
          total={props.upcomingTotal}
          pending={!props.upcomingReady}
          error={props.upcomingError}
          onRetry={props.onOpsRetry}
        />
      );
      case 'blocked': return renderBlocked();
      case 'awaiting': return renderAwaiting();
      case 'activity': return renderActivity();
      case 'commercial': return renderCommercial();
      default: return null;
    }
  }

  return (
    <div className="flex flex-col gap-4 sm:gap-5">
      {/* Focal readiness band: the one place that answers "what needs me?".
          Calm light surface; urgency is carried by a semantic rail + dots, never
          by a louder background. */}
      <motion.section
        initial={reduceMotion ? { opacity: 1, y: 0 } : { opacity: 0, y: 18 }}
        animate={{ opacity: 1, y: 0 }}
        transition={reduceMotion ? { duration: 0 } : { duration: 0.5, ease: [0.2, 0.7, 0.3, 1] }}
        aria-label={calm ? t.overview : t.attention}
        className={`relative overflow-hidden ps-1.5 ${CARD_CHROME} shadow-[0_1px_2px_rgb(29_33_38/0.06),0_18px_40px_-28px_rgb(29_33_38/0.35)]`}
      >
        <span
          aria-hidden
          className="pointer-events-none absolute inset-0 bg-[linear-gradient(120deg,var(--surface)_0%,var(--surface)_58%,var(--surface-tint)_100%)]"
        />
        <span
          aria-hidden
          className="absolute inset-y-4 start-0 w-1 rounded-e-full"
          style={{ background: `var(--${calm ? 'ok' : props.overdueCases > 0 ? 'err' : 'warn'})` }}
        />
        <div className="relative flex flex-wrap items-center justify-between gap-4 p-4 sm:gap-5 sm:p-6">
          <div className="min-w-0">
            <p className="eyebrow">{calm ? t.overview : t.attention}</p>
            <p className="font-display tnum mt-1.5 flex flex-wrap items-baseline gap-x-2.5 text-[2.25rem] font-bold leading-none tracking-[-0.02em] sm:text-[2.875rem]">
              <AnimatedNumber value={attention} />
              <span className="text-base font-semibold tracking-normal st-mute">
                {calm ? t.readinessOk : t.attentionItems}
              </span>
            </p>
            {!calm && failedCount > 0 ? (
              <p className="tnum mt-2 text-xs st-faint">
                {formatCount(failedCount, lang)} {t.failedEvents} · {t.sampledHint}
              </p>
            ) : null}
          </div>
          {signals.length > 0 || props.pendingInvites.length > 0 ? (
            <div className="flex w-full min-w-0 flex-col gap-1.5 sm:w-auto sm:min-w-[17rem]">
              {signals.map((s) => (
                <Link
                  key={s.key}
                  to={s.to}
                  className="tnum flex max-w-full min-h-[44px] items-center gap-2.5 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-start text-sm font-semibold shadow-[var(--shadow-1)] transition-[border-color,background-color,transform] duration-200 hover:-translate-y-px hover:border-[var(--accent)] hover:bg-[var(--surface-tint)]"
                >
                  <span
                    aria-hidden
                    className="h-2 w-2 shrink-0 rounded-full"
                    style={{ background: `var(--${s.key === 'overdue' ? 'err' : 'warn'})` }}
                  />
                  <span className="line-clamp-2 min-w-0 flex-1 break-words leading-snug">{formatCount(s.count, lang)} · {s.label}</span>
                  <span aria-hidden className="ms-auto shrink-0 text-[var(--ink-3)]"><FwdArrow /></span>
                </Link>
              ))}
              {props.pendingInvites.slice(0, Math.max(0, 3 - signals.length)).map((inv) => (
                <Link
                  key={inv.invitationId}
                  to={`/org/${orgId}/invitations`}
                  className="tnum flex max-w-full min-h-[44px] items-center gap-2.5 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 text-sm font-medium shadow-[var(--shadow-1)] transition-[border-color,background-color,transform] duration-200 hover:-translate-y-px hover:border-[var(--accent)] hover:bg-[var(--surface-tint)]"
                >
                  <span aria-hidden className="h-2 w-2 shrink-0 rounded-full" style={{ background: 'var(--info)' }} />
                  <span className="min-w-0 flex-1 truncate" dir="ltr" title={inv.email}>{inv.email}</span>
                </Link>
              ))}
              {props.pendingInvites.length > 0 ? (
                <Link
                  to={`/org/${orgId}/invitations`}
                  className="inline-flex min-h-[44px] items-center gap-1.5 text-sm font-semibold text-[var(--accent-ink)] underline-offset-4 hover:underline dark:text-[var(--accent)]"
                >
                  {t.viewAll} <FwdArrow />
                </Link>
              ) : null}
            </div>
          ) : props.restricted ? (
            <Link
              to={`/org/${orgId}/queue`}
              className="inline-flex min-h-[44px] w-full items-center justify-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-5 py-2 text-sm font-semibold transition-colors hover:border-[var(--accent)] hover:text-[var(--accent-ink)] sm:w-auto dark:hover:text-[var(--accent)]"
            >
              {t.queue} <FwdArrow />
            </Link>
          ) : (
            <Link
              to={`/org/${orgId}/members`}
              className="inline-flex min-h-[44px] w-full items-center justify-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-5 py-2 text-sm font-semibold transition-colors hover:border-[var(--accent)] hover:text-[var(--accent-ink)] sm:w-auto dark:hover:text-[var(--accent)]"
            >
              {t.members} <FwdArrow />
            </Link>
          )}
        </div>
      </motion.section>

      {/* MP05 first-run guidance: one dismissible hint for learners with no
          progress. Never blocks work; dismissal persists per account. */}
      {showLearnHint ? (
        <Section title={t.learnWelcome} hint={t.learnHint}>
          <div className="flex flex-wrap items-center gap-2">
            <Link
              to={`/org/${orgId}/academy?tab=learn`}
              className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-[var(--on-accent)]"
            >
              {t.learnStart}
            </Link>
            <SecondaryButton
              type="button"
              onClick={() => {
                dismissJourney('home-hint');
                setHintGone(true);
              }}
            >
              {t.learnDismiss}
            </SecondaryButton>
          </div>
        </Section>
      ) : null}

      {/* MP04 dashboard personalization: customize mode with widget library.
          Visibility + up/down reorder (keyboard-accessible, no drag-only),
          Save/Cancel/Reset with user-scoped persistence. Availability is
          derived from `order` (already permission-filtered), so the library
          never offers a widget the viewer may not see. The trigger lives after
          the widgets so personalized content owns the first screen; the
          action bar + library surface above them while editing. */}
      {customizing ? (
        <div className="flex flex-wrap items-center gap-2">
          <Button
            type="button"
            onClick={saveLayout}
          >
            {t.save}
          </Button>
          <SecondaryButton
            type="button"
            onClick={() => {
              setCustomizing(false);
              setDraft(null);
            }}
          >
            {t.cancel}
          </SecondaryButton>
          <SecondaryButton
            type="button"
            onClick={() => setDraft(defaultDashboardLayout(props.restricted))}
          >
            {t.dashboardReset}
          </SecondaryButton>
        </div>
      ) : null}

      {customizing ? (
        <Section title={t.dashboardLibrary} hint={t.dashboardLibraryHint}>
          <div
            ref={libraryRef}
            tabIndex={-1}
            role="group"
            aria-label={t.dashboardLibrary}
            onKeyDown={(e) => {
              if (e.key === 'Escape') {
                setCustomizing(false);
                setDraft(null);
              }
            }}
            className="focus:outline-none"
          >
          <ul className="flex flex-col gap-1.5">
            {(draft ?? available).map((id, ix, arr) => (
              <li
                key={id}
                className="flex min-h-[44px] items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-1.5 text-sm"
              >
                <span className="min-w-0 flex-1 break-words font-semibold leading-snug">{widgetLabel(id)}</span>
                <span className="flex shrink-0 items-center gap-1">
                  <SecondaryButton
                    type="button"
                    className="min-w-[44px] px-2"
                    aria-label={`${t.dashboardMoveUp}: ${widgetLabel(id)}`}
                    disabled={ix === 0}
                    onClick={() => moveWidget(id, -1)}
                  >
                    ↑
                  </SecondaryButton>
                  <SecondaryButton
                    type="button"
                    className="min-w-[44px] px-2"
                    aria-label={`${t.dashboardMoveDown}: ${widgetLabel(id)}`}
                    disabled={ix === arr.length - 1}
                    onClick={() => moveWidget(id, 1)}
                  >
                    ↓
                  </SecondaryButton>
                  <SecondaryButton
                    type="button"
                    className="min-w-[44px] px-2"
                    aria-label={`${t.remove}: ${widgetLabel(id)}`}
                    onClick={() => toggleWidget(id)}
                  >
                    ×
                  </SecondaryButton>
                </span>
              </li>
            ))}
          </ul>
          {defaultDashboardLayout(props.restricted).filter((id) => !(draft ?? available).includes(id)).length > 0 ? (
            <div className="mt-2">
              <p className="mb-1.5 text-xs font-semibold st-mute">{t.dashboardHidden}</p>
              <ul className="flex flex-wrap gap-2">
                {defaultDashboardLayout(props.restricted).filter((id) => !(draft ?? available).includes(id)).map((id) => (
                  <li key={id} className="min-w-0 max-w-full">
                    <SecondaryButton type="button" onClick={() => toggleWidget(id)}>
                      + {widgetLabel(id)}
                    </SecondaryButton>
                  </li>
                ))}
              </ul>
            </div>
          ) : null}
          </div>
        </Section>
      ) : null}

      
      {order.map((id) => {
        const node = renderWidget(id);
        if (!node) return null;
        return <div key={id} data-widget={id} className="min-w-0">{node}</div>;
      })}

      {!customizing ? (
        <div className="flex flex-wrap items-center gap-2">
          <SecondaryButton
            id="dashboard-customize"
            type="button"
            onClick={() => {
              setDraft(available);
              setCustomizing(true);
              setSavedFlash(false);
            }}
          >
            {t.customizeDashboard}
          </SecondaryButton>
          {savedFlash ? (
            <span role="status" className="text-xs font-medium st-faint">{t.dashboardSaved}</span>
          ) : null}
        </div>
      ) : null}

      {/* (MP04: sections render via order.map above; originals removed) */}

      {/* Operations: live case/task load with deep links into the filtered queues. */}
      {/* (MP04: moved into renderOperations; see order.map above) */}

      {/* Phase 67: operational analytics — inflow/completion from immutable
          history (UTC-day buckets, disclosed) plus open-task stage split.
          Drill-downs preserve filter context; empty means empty, never zero-fill. */}
      {/* (MP04: moved into renderAnalytics; see order.map above) */}

      {/* Phase 67: team workload from the same 200-task window as Production.
          Admin-only (needs the member roster); technicians keep My Work. */}
      {/* (MP04: moved into renderWidget teamWorkload; see order.map above) */}

      {/* Phase 67: upcoming deliveries — due-sorted open cases with real rows.
          Case deadlines are deadlines, never presented as confirmed delivery dates. */}
      {/* (MP04: moved into renderWidget deliveries; see order.map above) */}

      {/* Blocked work: live rows with reasons, owners and case links. Replaces the
          removed "Future domains" strip, which wrongly claimed these modules
          had no backend. */}
      {/* (MP04: moved into renderBlocked; see order.map above) */}

      {/* Pending approvals: leave requests awaiting MY decision. Only renders
          when the read landed with at least one actionable row — otherwise the
          Members page remains the source of truth, and the dashboard stays quiet. */}
      {/* (MP04: moved into renderAwaiting; see order.map above) */}

      {/* Activity: distribution bars + top actions from the real sampled trail.
          Hidden on the restricted dashboard (audit.read is not granted there;
          showing an empty chart would misreport "no activity"). */}
      {/* (MP04: moved into renderActivity; see order.map above) */}

      {/* Commercial snapshot: real category mix + price-list windows.
          Hidden on the restricted dashboard (catalog/pricing reads live here). */}
      {/* (MP04: moved into renderCommercial; see order.map above) */}
    </div>

  );
}
function AnimatedNumber({ value }: { value: number }) {
  const { lang } = useLang();
  const display = useCountUp(value, 700);
  return (
    <span className="tnum">
      {formatCount(display, lang)}
    </span>
  );
}

/** Exception details are stable server codes; the shared helper renders them in
 *  the selected language and keeps the server text only as a fallback. */
function exceptionDetail(
  item: ExceptionItem,
  t: Dict,
  lang: Lang,
): string {
  return localizeExceptionDetail(item, t, lang);
}

function AttentionSection({ groups, pending, error, onRetry }: {
  groups: ExceptionGroup[];
  pending: boolean;
  error: unknown;
  onRetry: () => void;
}) {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  if (error) {
    return (
      <Section title={t.attention} hint={t.attentionHint}>
        <ErrorBox error={error} onRetry={onRetry} />
      </Section>
    );
  }
  if (pending) {
    return (
      <Section title={t.attention} hint={t.attentionHint}>
        <Skeleton lines={2} />
      </Section>
    );
  }
  if (groups.length === 0) {
    return (
      <Section title={t.attention} hint={t.attentionHint}>
        <Empty>{t.noAttention}</Empty>
      </Section>
    );
  }
  const active = groups.filter((g) => g.total > 0);
  if (active.length === 0) {
    return (
      <Section title={t.attention} hint={t.attentionHint}>
        <p className="text-sm st-mute">{t.noAttention}</p>
      </Section>
    );
  }

  const titleOf = (kind: string) =>
    kind === 'overdue-cases' ? t.excOverdueCases
      : kind === 'awaiting-acceptance' ? t.excAwaitingAcceptance
        : kind === 'stalled-production' ? t.excStalledProduction
          : kind === 'failed-qc' ? t.excFailedQc
            : kind === 'low-stock' ? t.excLowStock
              : kind === 'unpaid-overdue' ? t.excUnpaidOverdue
                : kind === 'delivery-failed' ? t.excDeliveryFailed
                  : kind === 'out-for-delivery' ? t.excOutForDelivery
                  : kind === 'unusual-consumption' ? t.excUnusualConsumption
                  : kind === 'rework-spike' ? t.excReworkSpike
                  : kind === 'odd-durations' ? t.excOddDurations
                  : kind === 'open-revision-requests' ? t.excOpenRevisionRequests
                  : kind === 'unhappy-customers' ? t.unhappyCustomers : kind;

  // Every group resolves to a real list page (same mapping as the Exceptions
  // page, whose totals share this source), so a large total is never a dead
  // end: the fallback goes to the full exceptions list.
  const groupLink = (kind: string) => {
    switch (kind) {
      case 'overdue-cases': return `/org/${orgId}/queue?due=overdue`;
      case 'awaiting-acceptance': return `/org/${orgId}/queue?status=Submitted`;
      case 'stalled-production': return `/org/${orgId}/exceptions`;
      case 'failed-qc': return `/org/${orgId}/production`;
      case 'low-stock': return `/org/${orgId}/inventory`;
      case 'unusual-consumption': return `/org/${orgId}/inventory`;
      case 'unpaid-overdue': return `/org/${orgId}/finance`;
      case 'delivery-failed': return `/org/${orgId}/shipments?status=Failed`;
      case 'out-for-delivery': return `/org/${orgId}/shipments?status=HandedOver`;
      case 'unhappy-customers': return `/org/${orgId}/cases`;
      case 'open-revision-requests': return `/org/${orgId}/studio`;
      case 'rework-spike': return `/org/${orgId}/production`;
      case 'odd-durations': return `/org/${orgId}/production`;
      default: return `/org/${orgId}/exceptions`;
    }
  };

  const itemLink = (kind: string, item: ExceptionItem) => {
    if (item.caseId) return `/org/${orgId}/cases/${item.caseId}`;
    return groupLink(kind);
  };

  return (
    <Section title={t.attention} hint={t.attentionHint}>
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        {active.map((g) => {
          const to = groupLink(g.kind);
          const visible = g.items.slice(0, 4);
          const urgent =
            g.kind === 'overdue-cases' ||
            g.kind === 'failed-qc' ||
            g.kind === 'delivery-failed' ||
            g.kind === 'rework-spike' ||
            g.kind === 'unhappy-customers';
          const toneClass: string = urgent ? 'var(--err)' : 'var(--warn)';
          const renderItem = (item: ExceptionItem, i: number) => {
            const link = itemLink(g.kind, item);
            const body = (
              <>
                <span className="line-clamp-2 block break-words text-xs font-semibold leading-snug">{item.title}</span>
                <span className="mt-0.5 block truncate text-[0.6875rem] st-faint" title={exceptionDetail(item, t, lang)}>
                  {exceptionDetail(item, t, lang)}
                </span>
              </>
            );
            const rowCls =
              'block min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5 transition-[background-color,border-color,transform] duration-200';
            return (
              <li key={`${item.title}-${i}`}>
                {link ? (
                  <Link
                    to={link}
                    className={`${rowCls} hover:-translate-y-px hover:border-[var(--border-strong)] hover:bg-[var(--surface-tint)]`}
                  >
                    {body}
                  </Link>
                ) : (
                  <div className={rowCls}>{body}</div>
                )}
              </li>
            );
          };
          return (
            <div
              key={g.kind}
              className={`${CARD_CHROME} min-w-0 p-3.5 transition-[border-color,box-shadow,transform] duration-200 hover:-translate-y-0.5 hover:border-[var(--border-strong)] hover:shadow-[var(--shadow-2)]`}
            >
              <div className="mb-2 flex items-start justify-between gap-2">
                <span className="flex min-w-0 items-center gap-2">
                  <span aria-hidden className="mt-1 h-2 w-2 shrink-0 rounded-full" style={{ background: toneClass }} />
                  <strong className="min-w-0 break-words text-sm leading-snug">{titleOf(g.kind)}</strong>
                </span>
                <Chip tone={urgent ? 'err' : 'warn'}>{formatCount(g.total, lang)}</Chip>
              </div>
              <ul className="flex flex-col gap-1.5">
                {visible.map(renderItem)}
              </ul>
              {/* Every group links to a real list page, so a total larger than
                  the four preview rows is never a dead end. */}
              {g.total > visible.length ? (
                <Link
                  to={to}
                  className="mt-1 inline-flex min-h-[44px] items-center text-xs font-bold text-[var(--accent-ink)] underline-offset-4 hover:underline dark:text-[var(--accent)]"
                >
                  {t.viewAll} <FwdArrow />
                </Link>
              ) : null}
            </div>
          );
        })}
      </div>
    </Section>
  );
}

function QualitySection({ quality, pending, error, onRetry }: {
  quality: QualitySummary | null;
  pending: boolean;
  error: unknown;
  onRetry: () => void;
}) {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  // Phase 41 QC queue: accepted cases with zero recorded inspections. Same
  // quality.read gate as the summary, so both succeed or fail together; a
  // pending-fetch failure renders nothing extra rather than a second error.
  const pendingQc = useApi<{ items: PendingInspection[]; total: number }>(
    quality ? `/orgs/${orgId}/quality/pending-inspections?page=1&pageSize=8` : null,
  );
  if (error) {
    return (
      <Section title={t.quality} hint={t.qualityHint} anchor="quality">
        <ErrorBox error={error} onRetry={onRetry} />
      </Section>
    );
  }
  if (pending) {
    return (
      <Section title={t.quality} hint={t.qualityHint} anchor="quality">
        <Skeleton lines={2} />
      </Section>
    );
  }
  if (!quality) return null;
  const pendingBlock = pendingQc.data && pendingQc.data.total > 0 ? (
    <div className="mt-3">
      <p className="mb-1.5 text-[0.8125rem] font-semibold">
        {t.awaitingInspection} <span className="tnum st-faint">({formatCount(pendingQc.data.total, lang)})</span>
      </p>
      <ul className="flex flex-col gap-1.5">
        {pendingQc.data.items.map((p) => (
          <li key={p.caseId}>
            <Link
              to={`/org/${orgId}/cases/${p.caseId}`}
              title={`${p.caseNumber} · ${p.patientRef}`}
              className={`${ROW_CHROME} text-xs`}
            >
              <span className="block min-w-0 flex-1 truncate font-semibold">
                <span dir="ltr">{p.caseNumber}</span> · {p.patientRef}
              </span>
              {p.dueDate ? (
                <span className="tnum shrink-0 text-[0.6875rem] st-faint">
                  {formatDateOnly(p.dueDate, lang)}
                </span>
              ) : null}
              <Chip tone={p.priority === 'Rush' ? 'warn' : 'mute'}>
                {p.priority === 'Rush' ? t.rush : t.normal}
              </Chip>
            </Link>
          </li>
        ))}
      </ul>
    </div>
  ) : null;
  if (quality.inspected === 0 && !pendingBlock) {
    return (
      <Section title={t.quality} hint={t.qualityHint} anchor="quality">
        <p className="text-sm st-mute">{t.noInspections}</p>
      </Section>
    );
  }
  if (quality.inspected === 0) {
    return (
      <Section title={t.quality} hint={t.qualityHint} anchor="quality">
        {pendingBlock}
      </Section>
    );
  }
  const defectPeak = Math.max(1, ...quality.topDefects.map((d) => d.count));
  const failPct = Math.max(0, Math.min(100, Math.round(quality.failRate * 100)));
  return (
    <Section title={t.quality} hint={t.qualityHint} anchor="quality">
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        <div className={`${CARD_CHROME} min-w-0 p-3.5`}>
          <p className="flex items-center justify-between gap-2 text-[0.6875rem] font-semibold st-mute">
            {t.failRate}
            <Chip tone={failPct > 0 ? 'err' : 'ok'}>{formatCount(failPct, lang)}%</Chip>
          </p>
          <p className="font-display tnum mt-2 text-[2rem] font-bold leading-none tracking-[-0.015em]">
            {formatCount(Math.round(quality.failRate * 100), lang)}%
          </p>
          <div aria-hidden className="mt-3 h-1.5 overflow-hidden rounded-full bg-[var(--bg-deep)] shadow-[inset_0_1px_1px_rgb(0_0_0/0.05)]">
            <div className="h-full rounded-full bg-[var(--err)] transition-[width] duration-500" style={{ width: `${failPct}%` }} />
          </div>
          <p className="tnum mt-2 text-[0.6875rem] st-faint">
            <span>{formatCount(quality.failed, lang)}/{formatCount(quality.inspected, lang)}</span> · {t.reworkTasks}: <span>{formatCount(quality.reworkTasks, lang)}</span>
          </p>
        </div>
        <div className={`${CARD_CHROME} min-w-0 p-3.5`}>
          <p className="mb-2 text-[0.8125rem] font-semibold">{t.topDefects}</p>
          <ul className="flex flex-col gap-1.5 text-xs">
            {quality.topDefects.map((d) => (
              <li key={d.reason} className="min-w-0">
                <div className="mb-1 flex items-center justify-between gap-2">
                  <span className="min-w-0 truncate" title={d.reason}>{d.reason}</span>
                  <span className="tnum shrink-0 font-bold st-faint">{formatCount(d.count, lang)}</span>
                </div>
                <span aria-hidden className="block h-1 overflow-hidden rounded-full bg-[var(--bg-deep)]">
                  <span className="block h-full rounded-full bg-[var(--craft)]" style={{ width: `${(d.count / defectPeak) * 100}%` }} />
                </span>
              </li>
            ))}
          </ul>
        </div>
        <div className={`${CARD_CHROME} min-w-0 p-3.5 sm:col-span-2`}>
          <p className="mb-2 text-[0.8125rem] font-semibold">{t.recentFailures}</p>
          <ul className="flex flex-col gap-1.5">
            {quality.recentFailures.slice(0, 4).map((f) => (
              <li key={f.inspectionId}>
                <Link
                  to={`/org/${orgId}/cases/${f.caseId}`}
                  title={`${f.caseNumber} · ${f.reason ?? ''}`}
                  className={`${ROW_CHROME} text-xs`}
                >
                  <span aria-hidden className="h-6 w-[3px] shrink-0 rounded-full bg-[var(--err)]" />
                  <span className="min-w-0 flex-1">
                    <span className="block truncate font-semibold" dir="ltr">{f.caseNumber}</span>
                    <span className="block truncate st-faint" title={f.reason ?? ''}>{f.reason ?? ''}</span>
                  </span>
                  <span aria-hidden className="shrink-0 text-[var(--ink-3)] opacity-0 transition-opacity duration-200 group-hover:opacity-100 rtl:rotate-180">
                    <FwdArrow />
                  </span>
                </Link>
              </li>
            ))}
          </ul>
        </div>
      </div>
      {pendingBlock}
    </Section>
  );
}

/* Phase 67: case inflow/completion from the dashboard/case-flow endpoint.
   Immutable history events in UTC-day buckets (basis disclosed, never sampled
   audit reads). Hand-rolled SVG (no chart lib); sr-only table = accessible data. */
function CaseFlowPanel({ orgId, disabled }: { orgId: string; disabled: boolean }) {
  const { t, lang } = useLang();
  const [span, setSpan] = useState<'7' | '14' | '30'>('30');
  const flow = useApi<{
    days: { date: string; submitted: number; completed: number }[];
    windowDays: number;
    basis: string;
  }>(disabled || !orgId ? null : `/orgs/${orgId}/dashboard/case-flow?days=${span}`);
  // Restricted dashboard: this panel has no data source (audit/flow reads are
  // not granted there). Render nothing instead of an endless skeleton.
  if (disabled) return null;
  const days = flow.data?.days ?? [];
  const maxV = Math.max(0, ...days.flatMap((d) => [d.submitted, d.completed]));
  const W = 560;
  const H = 190;
  const padL = 34;
  const padR = 10;
  const padB = 26;
  const padT = 14;
  const x = (i: number) => (days.length <= 1 ? W / 2 : padL + (i * (W - padL - padR)) / (days.length - 1));
  const y = (v: number) => H - padB - (maxV > 0 ? (v / maxV) * (H - padT - padB) : 0);
  const line = (pick: (d: { submitted: number; completed: number }) => number) =>
    days.map((d, i) => `${i === 0 ? 'M' : 'L'}${x(i).toFixed(1)},${y(pick(d)).toFixed(1)}`).join(' ');
  const area =
    days.length > 0
      ? `${line((d) => d.submitted)}L${x(days.length - 1).toFixed(1)},${(H - padB).toFixed(1)}L${x(0).toFixed(1)},${(H - padB).toFixed(1)}Z`
      : '';
  const gridLevels = [1 / 3, 2 / 3];
  const totalSub = days.reduce((n, d) => n + d.submitted, 0);
  const totalComp = days.reduce((n, d) => n + d.completed, 0);
  const tick = (i: number) => {
    if (!days[i]) return '';
    // Bucket keys are calendar days, not instants: formatDateOnly keeps the
    // stored day in every display timezone.
    return formatDateOnly(days[i].date, lang, { month: 'numeric', day: 'numeric' });
  };
  return (
    <Section
      title={t.caseFlow}
      hint={t.caseFlowSrc}
      action={
        <SegmentedControl
          label={t.caseFlow}
          value={span}
          onChange={setSpan}
          options={[
            { value: '7', label: `${formatCount(7, lang)} ${t.forecastDays}` },
            { value: '14', label: `${formatCount(14, lang)} ${t.forecastDays}` },
            { value: '30', label: `${formatCount(30, lang)} ${t.forecastDays}` },
          ]}
        />
      }
    >
      {flow.error ? (
        <ErrorBox error={flow.error} onRetry={flow.refresh} />
      ) : !flow.data ? (
        <Skeleton lines={3} />
      ) : maxV === 0 ? (
        <Empty>{t.noActivityYet}</Empty>
      ) : (
        <figure aria-busy={flow.loading}>
          <svg
            viewBox={`0 0 ${W} ${H}`}
            role="img"
            aria-label={`${t.caseFlow}: ${formatCount(totalSub, lang)} ${t.submitted}, ${formatCount(totalComp, lang)} ${t.completed}`}
            className="h-44 w-full overflow-visible sm:h-48"
          >
            <defs>
              <linearGradient id="case-flow-fill" x1="0" y1="0" x2="0" y2="1">
                <stop offset="0%" stopColor="var(--accent)" stopOpacity="0.22" />
                <stop offset="100%" stopColor="var(--accent)" stopOpacity="0.02" />
              </linearGradient>
            </defs>
            {/* quiet scale: dashed thirds + solid baseline, labeled at the edge */}
            {gridLevels.map((g) => (
              <line
                key={g}
                x1={padL}
                x2={W - padR}
                y1={(H - padB - g * (H - padT - padB)).toFixed(1)}
                y2={(H - padB - g * (H - padT - padB)).toFixed(1)}
                stroke="var(--border)"
                strokeWidth={1}
                strokeDasharray="3 4"
              />
            ))}
            <line x1={padL} x2={W - padR} y1={H - padB} y2={H - padB} stroke="var(--border-strong)" strokeWidth={1} />
            <text x={4} y={padT + 4} fontSize={10} fill="var(--ink-3)" className="tnum">
              {formatCount(maxV, lang)}
            </text>
            <text x={4} y={H - padB - 2} fontSize={10} fill="var(--ink-3)" className="tnum">
              {formatCount(0, lang)}
            </text>
            <path d={area} fill="url(#case-flow-fill)" />
            <path
              d={line((d) => d.submitted)}
              fill="none"
              stroke="var(--accent)"
              strokeWidth={2.5}
              strokeLinejoin="round"
              strokeLinecap="round"
            />
            <path
              d={line((d) => d.completed)}
              fill="none"
              stroke="var(--ok)"
              strokeWidth={2.5}
              strokeLinejoin="round"
              strokeLinecap="round"
            />
            {days.length > 0 ? (
              <>
                <circle cx={x(days.length - 1)} cy={y(days[days.length - 1].submitted)} r={3} fill="var(--surface)" stroke="var(--accent)" strokeWidth={2} />
                <circle cx={x(days.length - 1)} cy={y(days[days.length - 1].completed)} r={3} fill="var(--surface)" stroke="var(--ok)" strokeWidth={2} />
              </>
            ) : null}
            {[0, Math.floor((days.length - 1) / 2), days.length - 1].map(
              (i) =>
                days[i] && (
                  <text
                    key={days[i].date}
                    x={x(i)}
                    y={H - 7}
                    textAnchor={i === 0 ? 'start' : i === days.length - 1 ? 'end' : 'middle'}
                    fontSize={11}
                    fill="var(--ink-3)"
                    className="tnum"
                  >
                    {tick(i)}
                  </text>
                ),
            )}
          </svg>
          <figcaption className="tnum mt-2 flex flex-wrap items-center gap-x-4 gap-y-1 text-xs st-mute">
            <span className="inline-flex items-center gap-1.5">
              <span aria-hidden className="inline-block h-2 w-2 rounded-full" style={{ background: 'var(--accent)' }} />
              {t.submitted}: <span className="font-bold">{formatCount(totalSub, lang)}</span>
            </span>
            <span className="inline-flex items-center gap-1.5">
              <span aria-hidden className="inline-block h-2 w-2 rounded-full" style={{ background: 'var(--ok)' }} />
              {t.completed}: <span className="font-bold">{formatCount(totalComp, lang)}</span>
            </span>
          </figcaption>
          <ul className="sr-only">
            {days.map((d) => (
              <li key={d.date}>
                {formatDateOnly(d.date, lang)}: {formatCount(d.submitted, lang)} {t.submitted}, {formatCount(d.completed, lang)} {t.completed}
              </li>
            ))}
          </ul>
        </figure>
      )}
    </Section>
  );
}

/* Phase 67: open-task status split as a doughnut. Counts are server totals
   (pageSize=1); the denominator is the open-task total, disclosed in the hint. */
function StagePanel({
  open,
  prog,
  blocked,
  pending,
  error,
  onRetry,
}: {
  open: number;
  prog: number;
  blocked: number;
  pending: boolean;
  error: unknown;
  onRetry: () => void;
}) {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  if (error) {
    return (
      <Section title={t.stageDist} hint={t.stageDistHint}>
        <ErrorBox error={error} onRetry={onRetry} />
      </Section>
    );
  }
  if (pending) {
    return (
      <Section title={t.stageDist} hint={t.stageDistHint}>
        <Skeleton lines={3} />
      </Section>
    );
  }
  const total = open + prog + blocked;
  if (total === 0) {
    return (
      <Section title={t.stageDist} hint={t.stageDistHint}>
        <p className="text-sm st-mute">{t.noTasks}</p>
      </Section>
    );
  }
  const segs = [
    { key: 'open', count: open, to: `/org/${orgId}/queue?view=tasks&taskStatus=Open`, label: t.taskOpen, color: 'var(--accent)' },
    { key: 'prog', count: prog, to: `/org/${orgId}/queue?view=tasks&taskStatus=InProgress`, label: t.taskInProgress, color: 'var(--craft)' },
    { key: 'blocked', count: blocked, to: `/org/${orgId}/queue?view=tasks&taskStatus=Blocked`, label: t.taskBlocked, color: 'var(--err)' },
  ];
  const R = 52;
  const C = 2 * Math.PI * R;
  let acc = 0;
  const arcs = segs.map((s) => {
    const frac = s.count / total;
    const a = { ...s, dash: Math.max(0, frac * C - 2), off: -acc * C };
    acc += frac;
    return a;
  });
  return (
    <Section title={t.stageDist} hint={`${t.stageDistHint} · ${formatCount(total, lang)}`}>
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center">
        <svg viewBox="0 0 140 140" role="img" aria-label={`${t.stageDist}: ${formatCount(total, lang)}`} className="mx-auto h-32 w-32 shrink-0 sm:mx-0">
          <circle cx={70} cy={70} r={R} fill="none" stroke="var(--bg-deep)" strokeWidth={16} />
          {arcs
            .filter((a) => a.count > 0)
            .map((a) => (
              <circle
                key={a.key}
                cx={70}
                cy={70}
                r={R}
                fill="none"
                stroke={a.color}
                strokeWidth={16}
                strokeDasharray={`${a.dash.toFixed(1)} ${C.toFixed(1)}`}
                strokeDashoffset={a.off.toFixed(1)}
                transform="rotate(-90 70 70)"
              />
            ))}
          <text x={70} y={66} textAnchor="middle" fontSize={22} fontWeight={700} fill="var(--ink)" className="tnum">
            {formatCount(total, lang)}
          </text>
          <text x={70} y={84} textAnchor="middle" fontSize={10} fill="var(--ink-3)" className="tnum">
            {t.taskOpen}
          </text>
        </svg>
        <ul className="flex min-w-0 flex-1 flex-col gap-1.5">
          {segs.map((s) => (
            <li key={s.key}>
              <Link
                to={s.to}
                title={s.label}
                className={`${ROW_CHROME} text-sm`}
              >
                <span aria-hidden className="h-2.5 w-2.5 shrink-0 rounded-full" style={{ background: s.color }} />
                <span className="min-w-0 flex-1 truncate">{s.label}</span>
                <span className="tnum shrink-0 text-sm font-bold">
                  {formatCount(s.count, lang)}
                </span>
                <span className="tnum shrink-0 rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-1.5 py-0.5 text-[0.6875rem] font-semibold st-mute">
                  {formatCount(Math.round((s.count / total) * 100), lang)}%
                </span>
              </Link>
            </li>
          ))}
        </ul>
      </div>
    </Section>
  );
}

interface WorkTask {
  status: string;
  assignedMembershipId?: string | null;
}

/* Phase 67: per-technician workload from the same disclosed 200-task window
   the Production workspace uses (counts, never capacity percentages).
   Admin-only: it needs the member roster. */
function TeamWorkloadPanel({ orgId, roster }: { orgId: string; roster: RosterName[] }) {
  const { t, lang } = useLang();
  const all = useApi<{ items: WorkTask[]; total: number }>(`/orgs/${orgId}/tasks?page=1&pageSize=200`);
  if (all.error) {
    return (
      <Section title={t.teamWorkload} hint={t.workloadNote}>
        <ErrorBox error={all.error} onRetry={all.refresh} />
      </Section>
    );
  }
  if (all.loading || !all.data) {
    return (
      <Section title={t.teamWorkload} hint={t.workloadNote}>
        <Skeleton lines={3} />
      </Section>
    );
  }
  const open = all.data.items.filter((x) => x.status === 'Open' || x.status === 'InProgress' || x.status === 'Blocked');
  const rows = roster
    .map((m) => {
      const mine = open.filter((x) => x.assignedMembershipId === m.membershipId);
      return {
        m,
        open: mine.filter((x) => x.status === 'Open').length,
        prog: mine.filter((x) => x.status === 'InProgress').length,
        blocked: mine.filter((x) => x.status === 'Blocked').length,
        total: mine.length,
      };
    })
    .filter((r) => r.total > 0)
    .sort((a, b) => b.total - a.total)
    .slice(0, 8);
  if (rows.length === 0) {
    return (
      <Section title={t.teamWorkload} hint={t.workloadNote}>
        <p className="text-sm st-mute">{t.queueEmpty}</p>
      </Section>
    );
  }
  return (
    <Section
      title={t.teamWorkload}
      hint={t.workloadNote}
      action={
        <Link to={`/org/${orgId}/production?tab=workload`} className="inline-flex min-h-[44px] items-center gap-1.5 text-xs font-semibold underline">
          {t.viewAll} <FwdArrow />
        </Link>
      }
    >
      <ul className="flex flex-col gap-2">
        {rows.map((r) => (
          <li key={r.m.membershipId}>
            <Link
              to={`/org/${orgId}/queue?view=tasks&assignedTo=${r.m.membershipId}`}
              title={r.m.userName}
              className={`${ROW_CHROME} flex-wrap`}
            >
              <span className="flex min-w-0 flex-1 items-center gap-2">
                <span aria-hidden className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-[var(--surface-tint)] text-[0.625rem] font-bold text-[var(--ink-2)]">
                  {r.m.userName.trim().charAt(0)}
                </span>
                <span className="tnum min-w-0 truncate font-semibold">{r.m.userName}</span>
              </span>
              <span className="tnum flex w-full flex-wrap items-center gap-x-2.5 gap-y-0.5 text-[0.6875rem] st-mute sm:w-auto sm:shrink-0">
                <span className="inline-flex items-center gap-1">
                  <span aria-hidden className="h-1.5 w-1.5 rounded-full bg-[var(--accent)]" />
                  {t.taskOpen}: <span className="font-bold text-[var(--ink)]">{formatCount(r.open, lang)}</span>
                </span>
                <span className="inline-flex items-center gap-1">
                  <span aria-hidden className="h-1.5 w-1.5 rounded-full bg-[var(--craft)]" />
                  {t.taskInProgress}: <span className="font-bold text-[var(--ink)]">{formatCount(r.prog, lang)}</span>
                </span>
                <span className="inline-flex items-center gap-1">
                  <span aria-hidden className="h-1.5 w-1.5 rounded-full bg-[var(--err)]" />
                  {t.taskBlocked}: <span className="font-bold text-[var(--ink)]">{formatCount(r.blocked, lang)}</span>
                </span>
              </span>
            </Link>
          </li>
        ))}
      </ul>
    </Section>
  );
}

/* Phase 67: upcoming deliveries — due-sorted open cases with real rows.
   Case deadlines stay deadlines; nothing here claims a confirmed shipment date. */
function DeliveriesPanel({
  items,
  total,
  pending,
  error,
  onRetry,
}: {
  items: CaseSummary[];
  total: number;
  pending: boolean;
  error: unknown;
  onRetry: () => void;
}) {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const fmt = (iso?: string | null) => {
    if (!iso) return '—';
    // Compact deadline label on the business calendar (fa → Jalali). The stored
    // value is a date, not an instant, so formatDateOnly keeps the same day in
    // every display timezone.
    return formatDateOnly(iso, lang, { month: 'short', day: 'numeric' });
  };
  if (error) {
    return (
      <Section title={t.upcomingDeliveries} hint={t.upcoming}>
        <ErrorBox error={error} onRetry={onRetry} />
      </Section>
    );
  }
  if (pending) {
    return (
      <Section title={t.upcomingDeliveries} hint={t.upcoming}>
        <Skeleton lines={2} />
      </Section>
    );
  }
  if (items.length === 0) {
    return (
      <Section title={t.upcomingDeliveries} hint={t.upcoming}>
        <Empty>{t.noUpcomingDeliveries}</Empty>
      </Section>
    );
  }
  return (
    <Section
      title={t.upcomingDeliveries}
      hint={`${t.upcoming} · ${formatCount(total, lang)}`}
      action={
        <Link to={`/org/${orgId}/cases?sort=due`} className="inline-flex min-h-[44px] items-center text-xs font-semibold underline">
          {t.viewAll} <FwdArrow />
        </Link>
      }
    >
      <ul className="flex flex-col gap-2">
        {items.map((c) => {
          const left = c.dueDate ? Math.ceil((new Date(c.dueDate).getTime() - Date.now()) / 86400000) : null;
          const urgent = left !== null && left <= 2;
          return (
            <li key={c.caseId}>
              <Link
                to={`/org/${orgId}/cases/${c.caseId}`}
                title={`${c.caseNumber} · ${c.clinicName} · ${c.patientRef}`}
                className={`${ROW_CHROME} items-center`}
              >
                <span
                  className={`tnum inline-flex shrink-0 items-center justify-center rounded-[var(--r-sm)] px-2 py-1 text-[0.6875rem] font-bold ${
                    urgent ? 'bg-[var(--err-soft)] text-[var(--err)]' : 'bg-[var(--surface-tint)] text-[var(--ink-2)]'
                  }`}
                  title={fmt(c.dueDate)}
                >
                  {fmt(c.dueDate)}
                </span>
                <span className="min-w-0 flex-1">
                  <span className="block truncate font-semibold" dir="ltr">{c.caseNumber}</span>
                  <span className="mt-0.5 block truncate text-xs st-faint">{c.clinicName} · {c.patientRef}</span>
                </span>
                <Chip tone={c.priority === 'Rush' ? 'warn' : 'mute'}>
                  {c.priority === 'Rush' ? t.rush : t.normal}
                </Chip>
              </Link>
            </li>
          );
        })}
      </ul>
    </Section>
  );
}

function KpiCard({
  delay,
  label,
  value,
  pending = false,
  hint,
  to,
  alert = false,
  meterMax,
  tone = 'accent',
}: {
  delay: number;
  label: string;
  value: number;
  pending?: boolean;
  hint: string;
  to: string;
  alert?: boolean;
  meterMax: number;
  tone?: Tone;
}) {
  const shown = useCountUp(pending ? 0 : value, 800);
  const { lang } = useLang();
  return (
    <Reveal delay={delay} className="h-full min-w-0">
      <Link
        to={to}
        className={`group relative flex h-full min-w-0 flex-col overflow-hidden p-3 transition-[transform,border-color,box-shadow] duration-200 [container-type:inline-size] hover:-translate-y-0.5 hover:border-[var(--border-strong)] hover:shadow-[var(--shadow-2)] sm:p-4 ${CARD_CHROME}`}
        style={
          alert
            ? { backgroundImage: 'linear-gradient(155deg, var(--warn-soft), var(--surface) 58%)' }
            : undefined
        }
      >
        {/* top hairline + hover glow: layered depth without a heavy card */}
        <span
          aria-hidden
          className="pointer-events-none absolute inset-x-0 top-0 h-px"
          style={{ background: 'linear-gradient(90deg, transparent, var(--border-strong), transparent)' }}
        />
        <span
          aria-hidden
          className="pointer-events-none absolute -end-8 -top-10 h-24 w-24 rounded-full bg-[var(--accent-soft)] opacity-0 blur-2xl transition-opacity duration-300 group-hover:opacity-80"
        />
        {alert ? (
          <span aria-hidden className="absolute inset-y-3 start-0 w-[3px] rounded-e-full bg-[var(--warn)]" />
        ) : null}
        <span className="relative flex items-start justify-between gap-1.5 text-xs font-medium st-mute">
          <span className="line-clamp-2 min-h-[2rem] min-w-0 break-words leading-snug" title={label}>{label}</span>
          <span
            aria-hidden
            className="mt-0.5 shrink-0 text-[var(--ink-3)] opacity-0 transition-opacity duration-200 group-hover:opacity-100 rtl:rotate-180"
          >
            →
          </span>
        </span>
        {pending ? (
          <span className={`${KPI_NUMBER} st-faint`} aria-busy="true" aria-label={`${label}: …`}>
            —
          </span>
        ) : (
          <span className={KPI_NUMBER}>{formatCount(shown, lang)}</span>
        )}
        <KpiMeter value={pending ? 0 : value} max={meterMax} tone={tone} />
        <span className="mt-1.5 line-clamp-2 text-[0.6875rem] leading-snug st-faint sm:mt-2">{hint}</span>
      </Link>
    </Reveal>
  );
}

