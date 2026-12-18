// Case detail: persisted header, lines with accept-time snapshots, explicit transition
// controls (reason-gated), revision + event history. Everything from the real Cases API.

import { useEffect, useId, useRef, useState } from 'react';
import { Link, useLocation, useParams } from 'react-router';
import { CalendarDays, FileText, Image as ImageIcon, Layers, MessagesSquare, Presentation, UserRound } from 'lucide-react';
import { ApiError, api, apiDownload, apiUpload } from '../api/client';
import { useAuth } from '../auth/session';
import { tx, useLang } from '../i18n/lang';
import { auditActionLabel } from '../i18n/eventLabels';
import { interpretApiError } from '../i18n/errors';
import type { Dict } from '../i18n/strings';
import { formatCount, formatDateTime, formatDateOnly, formatMoney } from '../i18n/format';
import { BackArrow, Button, ConfirmDialog, Dialog, Empty, ErrorBox, Field, FilePreviewDialog, FwdArrow, Page, Pill, ReasonDialog, SecondaryButton, Section, Select, Skeleton, StatusText, TextInput, useMutation, type PillTone } from '../components/ui';
import { DateInput } from '../components/DateInput';
import { Button as ModernButton } from '@/components/ui/button';
import { Breadcrumb, BreadcrumbItem, BreadcrumbLink, BreadcrumbList, BreadcrumbPage, BreadcrumbSeparator } from '@/components/ui/breadcrumb';
import { useDisplayPrefs } from '../theme/display';
import { readPref, usePrefsUser, writePref } from '../theme/prefs';
import { useApi } from '../components/useApi';
import { usePermissions } from '../auth/usePermissions';
import { FavoriteButton } from '../components/FavoriteButton';
import { isFavorite, toggleFavorite } from '../components/navMeta';
import { ChartLegend, ChartToolbar, Odontogram, ToothTable, type CaseChart, type ChartTooth, type ChartView, type DentitionView, type Notation } from './Odontogram';
import { ToothDetailPanel } from './ToothDetail';
import { CaseMaterialsSection } from './Inventory';
import { CaseCollaborationCenter } from './CaseCollaborationCenter';
import { CasePrescriptionsPanel } from '../components/prescriptions/CasePrescriptionsPanel';
import { isParsableModel } from '../studio/formats';
import { DeliverDialog, FailReturnDialog, HandoverDialog, shipmentTone } from './Shipments';

interface CaseDetail {
  caseId: string;
  caseNumber: string;
  status: string;
  clinicId: string;
  clinicName: string;
  dentistName?: string | null;
  patientRef: string;
  priority: string;
  dueDate?: string | null;
  notes?: string | null;
  assignedMembershipId?: string | null;
  workflowVersion: number;
  hasSnapshot: boolean;
  lineCount: number;
  revisionCount: number;
  createdAtUtc: string;
  /* Base64 concurrency token read back on every load; echoed as
     expectedRowVersion so a stale editor is rejected instead of overwriting. */
  rowVersion?: string | null;
}

interface CaseLine {
  caseLineId: string;
  catalogItemId: string;
  tooth: string;
  shade: string;
  shadeSystem?: string | null;
  material?: string | null;
  implantSystem?: string | null;
  implantComponentRef?: string | null;
  prosthesisGroupId?: string | null;
  unitRole?: string | null;
  quantity: number;
  snapshotUnitPrice?: number | null;
  snapshotCurrency?: string | null;
  snapshotItemName?: string | null;
  status: string;
}

interface Revision {
  caseRevisionId: string;
  revisionNumber: number;
  changedByMembershipId: string;
  reason: string;
  diffJson: string;
  createdAtUtc: string;
}

interface CaseEvent {
  caseEventId: string;
  action: string;
  actorMembershipId?: string | null;
  reason?: string | null;
  detail?: string | null;
  createdAtUtc: string;
}

interface CaseAsset {
  assetId: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  createdAtUtc: string;
  version: number;
  supersedesAssetId?: string | null;
  role?: string | null;
}

interface CaseNote {
  caseNoteId: string;
  authorMembershipId: string;
  body: string;
  createdAtUtc: string;
  kind: string;
  replyToNoteId?: string | null;
  attachmentAssetId?: string | null;
}

type PreflightSeverity = 'Info' | 'Warning' | 'Blocker';

interface PreflightFinding {
  code: string;
  severity: PreflightSeverity;
  reference?: string | null;
  detail?: string | null;
}

interface Preflight {
  caseId: string;
  caseNumber: string;
  status: string;
  ready: boolean;
  blockers: number;
  warnings: number;
  evaluatedAtUtc: string;
  findings: PreflightFinding[];
}

// Case-linked inventory reservations (promised vs consumed state — the sibling
// CaseMaterialsSection shows movement history). Server-enforced inventory.read;
// a 403 surfaces through the shared error box like every other section.
function CaseReservationsSection({ caseId, orgId }: { caseId: string; orgId: string }) {
  const { t } = useLang();
  interface CaseReservation {
    reservationId: string;
    itemSku: string;
    quantity: number;
    remainingQty: number;
    status: string;
    locationName: string;
  }
  const list = useApi<{ items: CaseReservation[]; total: number }>(
    `/orgs/${orgId}/inventory/reservations?caseId=${caseId}&page=1&pageSize=50`,
  );
  return (
    <Section title={t.reservations} anchor="case-reservations" hint={list.data ? `${list.data.total}` : undefined}>
      {list.loading ? (
        <Skeleton lines={2} />
      ) : list.error ? (
        <ErrorBox error={list.error} onRetry={list.refresh} />
      ) : !list.data || list.data.items.length === 0 ? (
        <Empty>{t.noReservations}</Empty>
      ) : (
        <ul className="flex flex-col gap-1.5">
          {list.data.items.map((r) => (
            <li key={r.reservationId} className="tnum flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm transition-colors hover:border-[var(--border-strong)]">
              <span className="min-w-0 grow basis-48">
                <span className="block break-words font-semibold" dir="ltr">{r.itemSku}</span>
                <span className="block break-words text-xs st-faint">{r.locationName} · {r.remainingQty}/{r.quantity}</span>
              </span>
              <Pill tone={r.status === 'Active' ? 'info' : r.status === 'Consumed' ? 'ok' : 'mute'}><StatusText code={r.status} /></Pill>
            </li>
          ))}
        </ul>
      )}
      <p className="mt-2 text-xs st-faint">
        <Link to={`/org/${orgId}/inventory`} className="font-semibold underline decoration-dotted underline-offset-4">{t.inventory}</Link>
      </p>
    </Section>
  );
}

function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

/** Base64 RowVersion the record read carried, or null when the server did not
 * expose one. A null token is never replaced by a client-invented value: the
 * write then keeps its previous (last-write-wins) behaviour. */
function rowToken(record: { rowVersion?: string | null } | null | undefined): string | null {
  return typeof record?.rowVersion === 'string' && record.rowVersion.length > 0
    ? record.rowVersion
    : null;
}

function isConflictError(error: unknown): boolean {
  return error instanceof ApiError && error.problem.status === 409;
}

/** Calm 409 resolution. The form behind the dialog keeps every entry: reload
 * fetches the newest record and replaces the stored token, dismiss returns to
 * the same editor. Never retries on its own. */
function ConflictDialog({
  busy,
  onReload,
  onStay,
}: {
  busy: boolean;
  onReload: () => void;
  onStay: () => void;
}) {
  const { t } = useLang();
  const bodyId = useId();
  return (
    <Dialog title={t.rvNewerVersion} onClose={onStay} describedBy={bodyId}>
      <p id={bodyId} className="text-sm st-mute">{t.errConflict}</p>
      <div className="mt-4 flex flex-wrap justify-end gap-2">
        <SecondaryButton type="button" onClick={onStay} disabled={busy}>
          {t.dismiss}
        </SecondaryButton>
        <Button type="button" onClick={onReload} disabled={busy}>
          {t.refresh}
        </Button>
      </div>
    </Dialog>
  );
}

// Verdict-aware vertical timeline. Local to the case record so the rail, the
// ringed dots and the tone mapping can carry the clinical verdict colors
// (pass/warn/fail) instead of the legacy dot list — the shared Timeline keeps
// its contract for other pages.
const TIMELINE_DOT: Record<PillTone, string> = {
  ok: 'bg-[var(--ok)]',
  warn: 'bg-[var(--warn)]',
  err: 'bg-[var(--err)]',
  info: 'bg-[var(--info)]',
  mute: 'bg-[var(--ink-3)]',
  craft: 'bg-[var(--craft)]',
};

function CaseTimeline({
  items,
}: {
  items: { key: string; title: React.ReactNode; meta?: React.ReactNode; tone?: PillTone }[];
}) {
  if (items.length === 0) return null;
  return (
    <ol className="relative flex flex-col">
      {items.map((item, index) => (
        <li key={item.key} className="relative flex gap-3 pb-4 last:pb-0">
          {index < items.length - 1 ? (
            <span aria-hidden className="absolute start-[7px] bottom-0 top-4 w-px bg-[var(--border)]" />
          ) : null}
          <span
            aria-hidden
            className={`relative z-[1] mt-1.5 h-[15px] w-[15px] shrink-0 rounded-full border-2 border-[var(--surface)] shadow-[0_0_0_1px_var(--border)] ${
              item.tone ? TIMELINE_DOT[item.tone] : 'bg-[var(--accent)]'
            }`}
          />
          <div className="min-w-0 flex-1 pb-0.5">
            <div className="text-sm font-medium leading-relaxed">{item.title}</div>
            {item.meta ? <div className="mt-0.5 text-xs st-faint">{item.meta}</div> : null}
          </div>
        </li>
      ))}
    </ol>
  );
}

function FileGlyph({ contentType, fileName }: { contentType?: string | null; fileName: string }) {
  const model = isParsableModel(fileName);
  const image = (contentType ?? '').startsWith('image/');
  return (
    <span
      aria-hidden
      className="inline-flex h-9 w-9 shrink-0 items-center justify-center rounded-[var(--r-sm)] bg-[var(--surface-tint)] st-faint"
    >
      {model ? <Layers className="h-4 w-4" /> : image ? <ImageIcon className="h-4 w-4" /> : <FileText className="h-4 w-4" />}
    </span>
  );
}

// Operational conflicts (dispatch blocked, invoice limits) must state the real
// server blocker inline. The shared ErrorBox deliberately localizes by stable
// code and suppresses the authored detail, so these surfaces render the detail.
function ServerProblemNotice({ error, fallback }: { error: unknown; fallback?: string }) {
  const { t } = useLang();
  const interpreted = interpretApiError(error, t);
  const detail = error instanceof ApiError ? error.problem.detail?.trim() : undefined;
  const fieldMessages =
    error instanceof ApiError && error.problem.errors
      ? [...new Set(Object.values(error.problem.errors).flat().map((m) => m.trim()).filter(Boolean))]
      : [];
  const primary = fallback ?? interpreted.message;
  return (
    <div role="alert" className="rounded-[var(--r-md)] border border-[var(--err)] bg-[var(--err-soft)] p-3 text-sm st-err">
      <p>{primary}</p>
      {detail && detail !== primary ? <p className="mt-1 text-xs" dir="auto">{detail}</p> : null}
      {fieldMessages.length > 0 ? (
        <ul className="mt-1 list-disc ps-4 text-xs" dir="auto">
          {fieldMessages.map((message) => <li key={message}>{message}</li>)}
        </ul>
      ) : null}
      {interpreted.reference ? (
        <p className="tnum mt-1 break-all font-mono text-[0.68rem] st-faint" dir="ltr">{interpreted.reference}</p>
      ) : null}
    </div>
  );
}

// Lifecycle stepper: derived ONLY from the persisted CaseStatus enum order
// (Draft → Submitted → Accepted → Completed). Rejected is reachable only from
// Submitted (service guard), so its trail is shown through Submitted; Cancelled
// can originate anywhere, so no trail is implied — just the terminal badge.
function CaseStepper({ status }: { status: string | undefined }) {
  const { t, lang } = useLang();
  const steps = ['Draft', 'Submitted', 'Accepted', 'Completed'];
  const terminal = status === 'Rejected' || status === 'Cancelled' ? status : null;
  const current = terminal === 'Rejected' ? 1 : status ? steps.indexOf(status) : -1;
  return (
    <ol aria-label={t.status} className="flex flex-wrap items-center gap-1.5 text-xs">
      {steps.map((s, i) => {
        const done = current >= 0 && (i < current || status === 'Completed');
        const here = i === current && !terminal;
        return (
          <li key={s} className="flex items-center gap-1.5">
            {i > 0 ? (
              <span
                aria-hidden
                className={`h-px w-3 sm:w-4 ${done || here ? 'bg-[var(--accent)]' : 'bg-[var(--border-strong)]'}`}
              />
            ) : null}
            <span
              aria-current={here ? 'step' : undefined}
              className={`inline-flex min-h-[28px] items-center gap-1.5 rounded-[var(--r-pill)] border px-2.5 font-semibold ${
                here
                  ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)] shadow-[var(--shadow-1)]'
                  : done
                    ? 'border-[var(--ok)] bg-[var(--ok-soft)] st-ok'
                    : 'border-[var(--border)] text-[var(--ink-3)]'
              }`}
            >
              <span
                aria-hidden
                className={`flex h-4 w-4 items-center justify-center rounded-full text-[0.6rem] ${
                  here
                    ? 'bg-[var(--accent)] text-[var(--on-accent)]'
                    : done
                      ? 'bg-[var(--ok-soft)] st-ok'
                      : 'border border-[var(--border-strong)]'
                }`}
              >
                {done ? '✓' : formatCount(i + 1, lang)}
              </span>
              <StatusText code={s} />
            </span>
          </li>
        );
      })}
      {terminal ? (
        <li className="flex items-center gap-1.5">
          <span aria-hidden className="h-px w-3 bg-[var(--err)] sm:w-4" />
          <span className="inline-flex min-h-[28px] items-center rounded-[var(--r-pill)] border border-[var(--err)] bg-[var(--err-soft)] px-2.5 font-semibold st-err">
            <StatusText code={terminal} />
          </span>
        </li>
      ) : null}
    </ol>
  );
}

// Phase 20 workspace IA: one stacked workspace (sections stay interdependent —
// preflight findings and task deep-links jump across sections, so tabs would
// break navigation). The sticky nav below follows this DOM order: plan →
// execute → coordinate → deliver → govern, with production promoted ahead of
// billing/logistics and history included for traceability.
const CASE_NAV_IDS = [
  'case-operations',
  'case-details',
  'case-lines',
  'case-production',
  'case-desk',
  'case-invoices',
  'case-shipments',
  'case-feedback',
  'case-status',
  'case-files',
  'case-approvals',
  'case-reviews',
  'case-handoffs',
  'case-revisions',
  'case-history',
  'case-notes',
  'case-collaboration',
] as const;

export function CaseDetailBody() {
  const { t, lang } = useLang();
  // G49: re-render formatted dates when the display timezone changes.
  useDisplayPrefs();
  const { orgId, caseId } = useParams();
  const location = useLocation();
  const permissions = usePermissions(orgId);
  const can = permissions.can;

  // Effective permissions — the exact read the Cases list uses. Each mutating
  // control below is gated on the scope its endpoint declares, so a technician
  // never presses a button the server answers with a red 403. The API stays the
  // authority; this only removes dead controls and says who can act instead.
  const { memberships } = useAuth();
  const activeMembershipId = memberships.find((m) => m.orgId === orgId)?.membershipId ?? null;
  const effPerms = useApi<{ membershipId: string; isOwner: boolean; permissions: { permission: string }[] }>(
    activeMembershipId ? `/memberships/${activeMembershipId}/effective-permissions` : null,
  );
  // Fail closed: until the effective-permission read resolves, a mutating control
  // is not yet allowed. Failing open let a technician click into a 403.
  const hasPerm = (perm: string) => {
    if (effPerms.data) return effPerms.data.isOwner || effPerms.data.permissions.some((p) => p.permission === perm);
    return false;
  };
  // Permissions are the ones CaseEndpoints.cs / AssetEndpoints.cs declare:
  // submit, complete, revise, draft = cases.update; accept, reject =
  // orders.approve; case cancel and line cancel = cases.cancel;
  // upload = assets.upload; delete = assets.delete.
  const canUpdateCase = hasPerm('cases.update');
  const canApproveCase = hasPerm('orders.approve');
  const canCancelCase = hasPerm('cases.cancel');
  const canUploadAsset = hasPerm('assets.upload');
  const canDeleteAsset = hasPerm('assets.delete');

  // Deep links from the task queue (#task-<id>): the task list loads
  // asynchronously (own component/data), so poll briefly until the anchor
  // exists. Layout skips its own scroll-to-top whenever a hash is present.
  useEffect(() => {
    if (!location.hash.startsWith('#task-')) return;
    const id = location.hash.slice(1);
    let attempts = 0;
    const timer = window.setInterval(() => {
      const el = document.getElementById(id);
      if (el || ++attempts > 12) {
        window.clearInterval(timer);
        el?.scrollIntoView({ block: 'nearest' });
      }
    }, 150);
    return () => window.clearInterval(timer);
  }, [location.hash, location.key]);
  const [treatmentTab, setTreatmentTab] = useState<'planned' | 'completed' | 'all' | 'history'>('planned');
  // MP02 favorite record: controlled star reflecting persisted state.
  const [favActive, setFavActive] = useState(
    () => !!orgId && !!caseId && isFavorite(orgId, 'case', caseId),
  );
  // Phase 27 history filter: category only (status/production/files) — the
  // list itself stays a single chronological trail, never paged away.
  const [histFilter, setHistFilter] = useState<'all' | 'status' | 'production' | 'files'>('all');
  const [addOpen, setAddOpen] = useState(false);
  const [reason, setReason] = useState('');
  const [revNotes, setRevNotes] = useState('');
  const [revDue, setRevDue] = useState('');
  const [editing, setEditing] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);
  // File uploads/deletes run on their own mutation slot: an upload in flight
  // must not disable case transitions (and vice versa), and a failed upload
  // must surface next to the Files section, not the status section.
  const [fileBusy, setFileBusy] = useState(false);
  const [fileError, setFileError] = useState<unknown>(null);
  // Per-line cancel target: the row button only opens this dialog, so the
  // shared status-section reason box no longer doubles as the line-cancel
  // input (it was one input serving reject + revise + line-cancel + cancel).
  const [cancelLineTarget, setCancelLineTarget] = useState<CaseLine | null>(null);
  // Destructive status transitions (reject/cancel) confirm through a dialog;
  // the reason field stays the single input, the dialog is the confirmation.
  const [pendingStatus, setPendingStatus] = useState<{ path: string; label: string } | null>(null);
  const [cancelLineReason, setCancelLineReason] = useState('');
  const [preview, setPreview] = useState<{ amount: number; currency: string; note: string } | null>(null);
  // Phase 20 scroll-spy: the sticky anchor nav highlights the section in view.
  // Re-observed whenever the case loads or its status changes (the lines
  // section only exists for Accepted/Completed cases).
  const [activeSection, setActiveSection] = useState<string | null>(null);
  // Sticky anchor rail overflow state (which ends still have off-screen pills).
  const navRef = useRef<HTMLElement>(null);
  const [navEdges, setNavEdges] = useState({ atStart: true, atEnd: true });
  const [deleteAssetTarget, setDeleteAssetTarget] = useState<CaseAsset | null>(null);
  // G09-S1: optional predecessor for a versioned upload ('' = original upload).
  const [supersedesId, setSupersedesId] = useState('');
  // Phase 70: pending upload names (busy state names files, never bare …),
  // client-side filename filter, and safe in-app preview state.
  const [pendingNames, setPendingNames] = useState<string[]>([]);
  const [fileFilter, setFileFilter] = useState('');
  const [previewFile, setPreviewFile] = useState<{ url: string; name: string; contentType: string } | null>(null);

  const PREVIEWABLE = (ct?: string | null) =>
    ct === 'image/png' || ct === 'image/jpeg' || ct === 'application/pdf';

  const detail = useApi<CaseDetail>(`/cases/${caseId}`);
  // Case-specific tab title once the record resolves (WCAG 2.4.2): the shell sets
  // the section title ("Cases · Morvariz") on navigation; this replaces it with
  // the case number the user is actually reading.
  useEffect(() => {
    const number = detail.data?.caseNumber;
    if (number) document.title = `${number} · ${t.appName}`;
  }, [detail.data?.caseNumber, t.appName]);
  const lines = useApi<CaseLine[]>(`/cases/${caseId}/lines`);
  const events = useApi<CaseEvent[]>(`/cases/${caseId}/events`);
  const attachments = useApi<CaseAsset[]>(
    permissions.ready && can('assets.read') ? `/cases/${caseId}/attachments` : null,
  );
  const preflight = useApi<Preflight>(`/cases/${caseId}/preflight`);
  const chart = useApi<CaseChart>(`/cases/${caseId}/chart`);

  // Optimistic concurrency: hold the token the latest record read carried.
  // Every successful read (initial load, manual reload, post-write refresh)
  // replaces it; a failed read leaves the previous token in place. The draft
  // editor and revise path read it at save time through a getter, so a refresh
  // while the form stays open still ships the newest token.
  const caseToken = useRef<string | null>(null);
  useEffect(() => {
    if (detail.data) caseToken.current = rowToken(detail.data);
  }, [detail.data]);
  const [conflict, setConflict] = useState(false);
  const [reloading, setReloading] = useState(false);
  const [selectedTooth, setSelectedTooth] = useState<string | null>(null);
  // MP12: display-only notation persists per user via prefs; dentition/view stay local.
  const [dentition, setDentition] = useState<DentitionView>('permanent');
  const [notation, setNotationState] = useState<Notation>(() => {
    const saved = readPref('toothNumbering');
    return saved === 'Universal' || saved === 'Palmer' ? saved : 'FDI';
  });
  const [chartView, setChartView] = useState<ChartView>('chart');
  usePrefsUser(() => {
    const saved = readPref('toothNumbering');
    setNotationState(saved === 'Universal' || saved === 'Palmer' ? saved : 'FDI');
  });
  function setNotation(next: Notation) {
    setNotationState(next);
    writePref('toothNumbering', next);
  }

  // MP12 deep link: ?addLine=1&tooth=<FDI> from the full chart opens the inline
  // add dialog once, then strips the query so reload/save never reopens it.
  const deepLinkConsumed = useRef(false);
  useEffect(() => {
    if (deepLinkConsumed.current || !chart.data) return;
    const params = new URLSearchParams(location.search);
    if (params.get('addLine') !== '1') return;
    const tooth = (params.get('tooth') ?? '').trim();
    if (!tooth || !chart.data.teeth.some((entry) => entry.code === tooth)) return;
    if (!chart.data.canAddItems) return;
    deepLinkConsumed.current = true;
    setSelectedTooth(tooth);
    setAddOpen(true);
    try {
      const url = new URL(window.location.href);
      url.searchParams.delete('addLine');
      url.searchParams.delete('tooth');
      const query = url.searchParams.toString();
      window.history.replaceState(null, '', `${url.pathname}${query ? `?${query}` : ''}${url.hash}`);
    } catch {
      /* ignore */
    }
  }, [chart.data, location.search]);

  function refreshAll() {
    detail.refresh();
    lines.refresh();
    events.refresh();
    attachments.refresh();
    preflight.refresh();
    chart.refresh();
  }

  /** "Reload latest" from the conflict notice: read the record once so the
   * stored token is the newest one before the editor retries, then refresh the
   * page. Form entries are untouched. A failed read keeps the notice open and
   * the previous token — we never pretend to hold a state we did not read. */
  async function reloadLatest() {
    setReloading(true);
    try {
      const fresh = await api<CaseDetail>(`/cases/${caseId}`);
      caseToken.current = rowToken(fresh);
      setConflict(false);
    } catch {
      /* stay on the notice; the stale token is still honest */
    } finally {
      setReloading(false);
    }
    refreshAll();
  }

  // History actor names resolve through the roster (persisted
  // ActorMembershipId on every case/task/QC event); without users.read the
  // trail still renders with dates only — the server stays authoritative.
  const roster = useApi<RosterMember[]>(
    permissions.ready && can('users.read') ? `/orgs/${orgId}/members` : null,
  );
  const actorName = (id?: string | null) =>
    roster.data?.find((m) => m.membershipId === id)?.userName ?? null;
  const eventMeta = (e: CaseEvent) => {
    const who = actorName(e.actorMembershipId);
    const when = formatDateTime(e.createdAtUtc, lang);
    return who ? `${who} · ${when}` : when;
  };
  // Phase 25: batch upload (browse multi-select or drag-and-drop). The server
  // takes one file per POST, so the client uploads sequentially and refreshes
  // once: successes stay attached, the first failure surfaces in the section
  // error slot. fetch has no upload-progress events, so the section shows a
  // busy state instead of invented per-byte progress.
  async function uploadFiles(files: File[]) {
    if (!orgId || files.length === 0) return;
    setPendingNames(files.map((f) => f.name));
    setFileBusy(true);
    setFileError(null);
    let firstError: unknown = null;
    try {
      for (const file of files) {
        try {
          const form = new FormData();
          // Browsers often report an empty MIME type for .stl/.obj (registry-dependent). Declare the
          // mesh type explicitly so the server-side allowlist + sniffing can judge the real bytes.
          const ext = file.name.split('.').pop()?.toLowerCase();
          const declared = ext === 'stl' ? 'model/stl' : ext === 'obj' ? 'model/obj' : ext === 'ply' ? 'model/ply' : ext === 'glb' ? 'model/gltf-binary' : ext === '3mf' ? 'model/3mf' : file.type;
          const upload = declared && declared !== file.type ? new File([file], file.name, { type: declared }) : file;
          form.append('file', upload);
          const qs = supersedesId
            ? `/orgs/${orgId}/files?caseId=${caseId}&supersedesAssetId=${supersedesId}`
            : `/orgs/${orgId}/files?caseId=${caseId}`;
          await apiUpload(qs, form);
        } catch (err) {
          if (!firstError) firstError = err;
        }
      }
      setSupersedesId('');
    } finally {
      attachments.refresh();
      events.refresh();
      preflight.refresh();
      setFileBusy(false);
      setPendingNames([]);
    }
    if (firstError) setFileError(firstError);
  }

  const [dragOver, setDragOver] = useState(false);

  async function openPreview(asset: CaseAsset) {
    try {
      const blob = await apiDownload(`/files/${asset.assetId}/content`);
      const url = URL.createObjectURL(blob);
      setPreviewFile({ url, name: asset.fileName, contentType: asset.contentType });
    } catch (err) {
      setFileError(err);
    }
  }

  function closePreview() {
    if (previewFile) URL.revokeObjectURL(previewFile.url);
    setPreviewFile(null);
  }

  async function downloadAsset(asset: CaseAsset) {
    try {
      const blob = await apiDownload(`/files/${asset.assetId}/content`);
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = asset.fileName;
      anchor.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      setError(err);
    }
  }

  async function removeAsset(asset: CaseAsset) {
    setFileBusy(true);
    setFileError(null);
    try {
      await api(`/files/${asset.assetId}`, { method: 'DELETE' });
      attachments.refresh();
      events.refresh();
      preflight.refresh();
    } catch (err) {
      setFileError(err);
    } finally {
      setFileBusy(false);
    }
  }

  async function act(path: string, body?: unknown) {
    setBusy(true);
    setError(null);
    setPreview(null);
    try {
      const result = await api<{ amount: number; currency: string; note: string } | undefined>(
        `/cases/${caseId}${path}`,
        { method: 'POST', body: body === undefined ? undefined : JSON.stringify(body) },
      );
      if (result && typeof result.amount === 'number') setPreview(result as { amount: number; currency: string; note: string });
      setReason('');
      refreshAll();
      return true;
    } catch (err) {
      // A 409 means the record moved on elsewhere: explain it and let the user
      // reload or stay instead of dumping a generic error over the form.
      if (isConflictError(err)) setConflict(true);
      else setError(err);
      return false;
    } finally {
      setBusy(false);
    }
  }

  const status = detail.data?.status;

  // Scroll-spy observer for the sticky anchor nav (placed after detail/status
  // so the effect closure reads initialized bindings). The top margin clears
  // the sticky stack (desktop topbar ~65px + the anchor nav itself) so the
  // active item flips as a section clears the nav, not while under it.
  useEffect(() => {
    if (!detail.data) return;
    const visible = new Set<string>();
    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) visible.add(entry.target.id);
          else visible.delete(entry.target.id);
        }
        const first = CASE_NAV_IDS.find((id) => visible.has(id));
        setActiveSection(first ? `#${first}` : null);
      },
      { rootMargin: '-140px 0px -65% 0px' },
    );
    CASE_NAV_IDS.map((id) => document.getElementById(id)).forEach((el) => {
      if (el) observer.observe(el);
    });
    return () => observer.disconnect();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [detail.data?.caseId, status, permissions.ready]);

  // Keep the horizontal section rail honest: edge arrows and fades only show
  // when there is more to scroll in that direction. RTL scrollLeft runs from 0
  // at the inline start to -max at the inline end in current browsers.
  function syncNavOverflow() {
    const el = navRef.current;
    if (!el) return;
    const max = el.scrollWidth - el.clientWidth;
    if (max <= 1) {
      setNavEdges((prev) => (prev.atStart && prev.atEnd ? prev : { atStart: true, atEnd: true }));
      return;
    }
    const rtl = getComputedStyle(el).direction === 'rtl';
    const x = el.scrollLeft;
    const atStart = rtl ? x >= -1 : x <= 1;
    const atEnd = rtl ? x <= -max + 1 : x >= max - 1;
    setNavEdges((prev) => (prev.atStart === atStart && prev.atEnd === atEnd ? prev : { atStart, atEnd }));
  }

  function scrollSectionNav(direction: 'prev' | 'next') {
    const el = navRef.current;
    if (!el) return;
    const rtl = getComputedStyle(el).direction === 'rtl';
    const step = Math.max(180, Math.round(el.clientWidth * 0.65));
    const sign = (direction === 'next' ? 1 : -1) * (rtl ? -1 : 1);
    const reduce = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
    el.scrollBy({ left: sign * step, behavior: reduce ? 'auto' : 'smooth' });
  }

  useEffect(() => {
    const el = navRef.current;
    if (!el) return;
    syncNavOverflow();
    const ro = typeof ResizeObserver !== 'undefined' ? new ResizeObserver(() => syncNavOverflow()) : null;
    ro?.observe(el);
    if (el.firstElementChild) ro?.observe(el.firstElementChild);
    window.addEventListener('resize', syncNavOverflow);
    return () => {
      ro?.disconnect();
      window.removeEventListener('resize', syncNavOverflow);
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [detail.data?.caseId, status, permissions.ready]);

  // Smooth in-page jumps while the case record is mounted. Scoped restore keeps
  // the rest of the app on its native scroll behavior; reduced-motion users
  // keep instant jumps.
  useEffect(() => {
    const root = document.documentElement;
    const previous = root.style.scrollBehavior;
    if (!window.matchMedia?.('(prefers-reduced-motion: reduce)').matches) {
      root.style.scrollBehavior = 'smooth';
    }
    return () => {
      root.style.scrollBehavior = previous;
    };
  }, []);

  // Stable server codes -> translated copy (the API never returns UI strings).
  const findingText = (finding: PreflightFinding): string => {
    switch (finding.code) {
      case 'case.closed': return t.pfCaseClosed;
      case 'case.no-lines': return t.pfNoLines;
      case 'case.no-active-lines': return t.pfNoActiveLines;
      case 'line.invalid-tooth': return t.pfInvalidTooth;
      case 'line.missing-shade': return t.pfMissingShade;
      case 'line.invalid-quantity': return t.pfInvalidQuantity;
      case 'line.catalog-missing': return t.pfCatalogMissing;
      case 'line.catalog-retired': return t.pfCatalogRetired;
      case 'line.catalog-retired-snapshot': return t.pfCatalogRetiredSnapshot;
      case 'case.missing-accept-snapshot': return t.pfMissingSnapshot;
      case 'case.no-assets': return t.pfNoAssets;
      case 'case.no-model-asset': return t.pfNoModelAsset;
      case 'asset.empty': return t.pfEmptyAsset;
      case 'case.no-due-date': return t.pfNoDueDate;
      case 'case.due-date-passed': return tx(t.pfDuePassed, { days: finding.detail ?? '0' });
      case 'case.rush-without-due-date': return t.pfRushNoDue;
      case 'case.due-before-created': return t.pfDueBeforeCreated;
      case 'case.accepted-unassigned': return t.pfUnassigned;
      case 'case.possible-duplicate': return t.pfDuplicate;
      default: return finding.code;
    }
  };

  const severityTone = (severity: PreflightSeverity) =>
    severity === 'Blocker' ? 'err' : severity === 'Warning' ? 'warn' : 'info';
  const severityLabel = (severity: PreflightSeverity) =>
    severity === 'Blocker' ? t.pfSevBlocker : severity === 'Warning' ? t.pfSevWarning : t.pfSevInfo;

  // Stable finding code -> in-page fix location (all anchors live on this page;
  // unmapped codes render as plain text — never a dead link).
  const findingTarget = (code: string): string | null => {
    if (code.startsWith('line.') || code === 'case.no-lines' || code === 'case.no-active-lines') return 'case-lines';
    if (code.startsWith('asset.') || code === 'case.no-assets' || code === 'case.no-model-asset') return 'case-files';
    if (code === 'case.missing-accept-snapshot' || code === 'case.closed') return 'case-status';
    if (code === 'case.accepted-unassigned') return 'case-production';
    if (code === 'case.no-due-date' || code === 'case.due-date-passed' || code === 'case.rush-without-due-date' || code === 'case.due-before-created') return 'case-details';
    return null;
  };

  // Phase 27: case-lifecycle codes render as translated labels (the operational
  // journey); task/file/QC codes keep their server text with the detail
  // carrying the meaning (task title, file name). Unknown codes fall back to
  // raw text — never a dead label.
  const eventLabel = (action: string): string => {
    switch (action) {
      case 'case.created': return t.evCreated;
      case 'case.submitted': return t.evSubmitted;
      case 'case.accepted': return t.evAccepted;
      case 'case.rejected': return t.evRejected;
      case 'case.cancelled': return t.evCancelled;
      case 'case.completed': return t.evCompleted;
      case 'case.revised': return t.evRevised;
      case 'case.draft-updated': return t.evDraftUpdated;
      case 'case.assigned': return t.evAssigned;
      case 'case.line-added': return t.evLineAdded;
      case 'case.line-cancelled': return t.evLineCancelled;
      case 'case.handoff-created': return t.evHandoffCreated;
      case 'case.handoff-superseded': return t.evHandoffSuperseded;
      case 'case.handoff-cancelled': return t.evHandoffCancelled;
      // Everything else uses the shared 4-locale audit map, so a backend code
      // the switch does not know still renders as words instead of raw text.
      default: return auditActionLabel(action, lang);
    }
  };

  const eventCategory = (action: string): 'status' | 'production' | 'files' | 'other' => {
    if (action.startsWith('case.asset-')) return 'files';
    if (
      action.startsWith('case.task-') || action.startsWith('case.qc-') ||
      action.startsWith('case.handoff-') ||
      action === 'case.rework-created' || action.startsWith('case.measurement-')
    ) return 'production';
    if (action.startsWith('case.')) return 'status';
    return 'other';
  };

  // Verdict-aware history dots: terminal/attention states carry err/warn tones
  // in addition to text (never color-only — the label still names the event).
  const eventTone = (action: string): 'ok' | 'warn' | 'err' | undefined => {
    switch (action) {
      case 'case.rejected':
      case 'case.cancelled':
      case 'case.line-cancelled':
      case 'case.qc-failed':
      case 'case.task-blocked':
      case 'case.handoff-cancelled':
      case 'case.review-rejected':
        return 'err';
      case 'case.revised':
      case 'case.ticket-waiting':
      case 'case.rework-created':
      case 'case.handoff-superseded':
      case 'case.possible-duplicate':
        return 'warn';
      case 'case.accepted':
      case 'case.completed':
      case 'case.task-completed':
      case 'case.qc-passed':
      case 'case.design-approved':
      case 'case.handoff-created':
      case 'case.review-resolved':
      case 'case.ticket-resolved':
      case 'case.ticket-closed':
        return 'ok';
      default:
        return undefined;
    }
  };

  const selectedToothData: ChartTooth | undefined = chart.data?.teeth.find((tooth) => tooth.code === selectedTooth);

  // Treatment rows come from the server-derived chart, never from local state.
  const treatmentRows = chart.data
    ? [
        ...chart.data.teeth.flatMap((tooth) =>
          tooth.lines.map((line) => ({ ...line, tooth: tooth.code })),
        ),
        ...chart.data.unmappedLines.map((line) => ({ ...line, tooth: '—' })),
      ]
    : [];
  const toothFiltered = selectedTooth ? treatmentRows.filter((row) => row.tooth === selectedTooth) : treatmentRows;
  const completedCase = chart.data?.caseStatus === 'Completed';
  const visibleRows =
    treatmentTab === 'planned'
      ? toothFiltered.filter((row) => row.status === 'Active' && !completedCase)
      : treatmentTab === 'completed'
        ? toothFiltered.filter((row) => row.status === 'Active' && completedCase)
        : toothFiltered;
  const tabCounts = {
    planned: completedCase ? 0 : selectedTooth
      ? treatmentRows.filter((r) => r.tooth === selectedTooth && r.status === 'Active').length
      : chart.data?.activeLines ?? 0,
    completed: completedCase ? (selectedTooth
      ? treatmentRows.filter((r) => r.tooth === selectedTooth && r.status === 'Active').length
      : chart.data?.activeLines ?? 0) : 0,
    all: toothFiltered.length,
    // A failed events read is unknown, not zero: never badge it as an empty trail.
    history: events.data ? events.data.length : '—',
  };

  // Phase 21 executive summary: derived only from persisted state plus the
  // server-computed preflight. Overdue comes from the case.due-date-passed
  // finding (same server rule as the Cases list detector) — the client never
  // invents today/soon buckets from local date math. The next action is the
  // top blocker with its fix location, otherwise the status transition.
  const summaryBlockers = (preflight.data?.findings ?? []).filter((f) => f.severity === 'Blocker');
  const summaryTopBlocker = summaryBlockers[0];
  const summaryDuePassed = (preflight.data?.findings ?? []).some((f) => f.code === 'case.due-date-passed');
  const summaryLatest = events.data && events.data.length > 0 ? events.data[events.data.length - 1] : null;
  const summaryPrimary =
    status === 'Draft' ? { label: t.submitCase, path: '/submit', allowed: canUpdateCase }
    : status === 'Submitted' ? { label: t.acceptCase, path: '/accept', allowed: canApproveCase }
    : status === 'Accepted' ? { label: t.completeCase, path: '/complete', allowed: canUpdateCase }
    : null;
  // No dead primary button: when the role lacks the scope the server requires,
  // the header says so and names who performs the step.
  const summaryWaiting = summaryPrimary && !summaryPrimary.allowed
    ? tx(t.caseActNoPerm, { action: summaryPrimary.label })
    : null;
  const summaryNext = summaryTopBlocker ? findingText(summaryTopBlocker)
    : status === 'Draft' ? t.submitCase
    : status === 'Submitted' ? t.acceptCase
    : status === 'Accepted' ? (detail.data?.assignedMembershipId ? t.completeCase : t.pfUnassigned)
    : null;
  const summaryFixTarget = summaryTopBlocker ? findingTarget(summaryTopBlocker.code)
    : status === 'Accepted' && !detail.data?.assignedMembershipId ? 'case-production'
    : null;
  // A real blocker always outranks the permission note; otherwise a step the
  // role cannot perform is explained instead of being shown as a broken CTA.
  const summaryNextText = summaryWaiting && !summaryTopBlocker ? summaryWaiting : summaryNext;
  const summaryNextTarget = summaryWaiting && !summaryTopBlocker ? null : summaryFixTarget;
  // Status-section transitions, each gated on its own server scope. Actions the
  // role cannot perform are absent (not disabled): the reason fields below exist
  // only for the transitions this role can actually run.
  const statusCanReject = status === 'Submitted' && canApproveCase;
  const statusCanCancel = (status === 'Draft' || status === 'Submitted' || status === 'Accepted') && canCancelCase;
  const statusCanRevise = (status === 'Submitted' || status === 'Accepted') && canUpdateCase;
  const blockedStatusActions: string[] = [];
  if (status === 'Submitted' && !canApproveCase) blockedStatusActions.push(t.rejectCase);
  if ((status === 'Draft' || status === 'Submitted' || status === 'Accepted') && !canCancelCase) blockedStatusActions.push(t.cancelCase);

  const missingCase = detail.error instanceof ApiError && detail.error.problem.status === 404;

  return (
    <div className="mx-auto w-full max-w-6xl p-4 sm:p-6 lg:p-8">
      {detail.loading && !detail.data ? (
        <Skeleton lines={6} />
      ) : detail.error && !detail.data ? (
        <div className="max-w-xl">
          <p className="eyebrow mb-1.5">{t.navGroupCases}</p>
          <h1 className="font-display text-2xl font-bold tracking-tight sm:text-[1.7rem]">
            {missingCase ? t.notFoundTitle : t.cases}
          </h1>
          <div className="mt-4 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
            <ErrorBox error={detail.error} onRetry={refreshAll} />
            <Link
              to={`/org/${orgId}/cases`}
              className="mt-4 inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-md)] bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-[var(--on-accent)] hover:opacity-90"
            >
              <BackArrow />
              {t.cases}
            </Link>
          </div>
        </div>
      ) : detail.data ? (
        <>
          {detail.error ? <div className="mb-3"><ErrorBox error={detail.error} onRetry={refreshAll} /></div> : null}

          {/* Distinct name: the shell topbar already owns the "breadcrumb" nav
              landmark, and two identical navigation landmarks fail
              landmark-unique. */}
          <Breadcrumb aria-label={t.cases} className="mb-3">
            <BreadcrumbList>
              <BreadcrumbItem>
                <BreadcrumbLink asChild>
                  <Link to={`/org/${orgId}/cases`}>{t.cases}</Link>
                </BreadcrumbLink>
              </BreadcrumbItem>
              <BreadcrumbSeparator />
              <BreadcrumbItem>
                <BreadcrumbPage className="tnum" dir="ltr">{detail.data.caseNumber}</BreadcrumbPage>
              </BreadcrumbItem>
            </BreadcrumbList>
          </Breadcrumb>

          <header
            data-testid="case-summary"
            className="relative overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-2)]"
          >
            <span
              aria-hidden
              className="absolute inset-x-0 top-0 h-1 bg-[linear-gradient(90deg,var(--accent)_0%,var(--accent-2)_55%,var(--craft)_100%)] rtl:bg-[linear-gradient(270deg,var(--accent)_0%,var(--accent-2)_55%,var(--craft)_100%)]"
            />
            <div className="p-4 pt-5 sm:p-5">
              <div className="flex flex-wrap items-start justify-between gap-x-6 gap-y-4">
                <div className="min-w-0">
                  <div className="flex flex-wrap items-center gap-2">
                    <Pill tone={status === 'Accepted' || status === 'Completed' ? 'ok' : status === 'Rejected' || status === 'Cancelled' ? 'err' : 'mute'}>
                      <StatusText code={status ?? '—'} />
                    </Pill>
                    {detail.data.priority === 'Rush' ? <Pill tone="warn">{t.rush}</Pill> : null}
                    <span className="text-xs st-faint">
                      {t.createdOn}: <span className="tnum">{formatDateTime(detail.data.createdAtUtc, lang)}</span>
                    </span>
                  </div>
                  <h1 className="mt-2.5 flex flex-wrap items-center gap-2 font-display text-lg font-bold leading-tight tracking-tight">
                    <span
                      dir="ltr"
                      className="tnum inline-flex items-center rounded-[var(--r-sm)] bg-[var(--accent-soft)] px-2.5 py-1 text-[var(--accent-ink)] shadow-[inset_0_0_0_1px_var(--accent)]"
                    >
                      {detail.data.caseNumber}
                    </span>
                  </h1>
                  <p className="mt-1 break-words text-xl font-bold leading-snug sm:text-2xl">{detail.data.patientRef}</p>
                  <p className="mt-1 flex flex-wrap items-center gap-x-2 gap-y-1 text-sm st-mute">
                    <Link
                      to={`/org/${orgId}/clinics/${detail.data.clinicId}`}
                      className="break-words font-medium underline decoration-dotted underline-offset-4 hover:text-[var(--accent-ink)]"
                    >
                      {detail.data.clinicName}
                    </Link>
                    {detail.data.dentistName ? (
                      <>
                        <span aria-hidden className="st-faint">·</span>
                        <span className="inline-flex items-center gap-1">
                          <UserRound className="h-3.5 w-3.5" aria-hidden />
                          {detail.data.dentistName}
                        </span>
                      </>
                    ) : null}
                  </p>
                </div>
                <div className="flex w-full flex-wrap items-center gap-1.5 sm:w-auto sm:justify-end">
                  {summaryPrimary && summaryPrimary.allowed ? (
                    <ModernButton disabled={busy || !!summaryTopBlocker} title={summaryTopBlocker ? findingText(summaryTopBlocker) : undefined} onClick={() => void act(summaryPrimary.path)}>
                      {summaryPrimary.label}
                    </ModernButton>
                  ) : null}
                  <span aria-hidden className="mx-1 hidden h-7 w-px bg-[var(--border)] sm:block" />
                  <ModernButton asChild variant="secondary" size="sm">
                    <Link to={`/org/${orgId}/cases/${detail.data.caseId}/workspace`}>
                      <Layers className="h-4 w-4" aria-hidden />
                      {t.wsOpen360}
                    </Link>
                  </ModernButton>
                  <ModernButton asChild variant="ghost" size="sm">
                    <Link to={`/org/${orgId}/cases/${detail.data.caseId}/presentation`}>
                      <Presentation className="h-4 w-4" aria-hidden />
                      {t.cpTitle}
                    </Link>
                  </ModernButton>
                  <ModernButton asChild variant="ghost" size="sm">
                    <Link to={`/org/${orgId}/copilot?caseId=${detail.data.caseId}`}>
                      <MessagesSquare className="h-4 w-4" aria-hidden />
                      {t.copAskCopilot}
                    </Link>
                  </ModernButton>
                  <FavoriteButton
                    active={favActive}
                    onToggle={() => {
                      if (!orgId || !detail.data) return;
                      setFavActive(toggleFavorite(orgId, 'case', detail.data.caseId, `${detail.data.caseNumber} · ${detail.data.patientRef}`));
                    }}
                    addLabel={t.addFavorite}
                    removeLabel={t.removeFavorite}
                  />
                </div>
              </div>

              <dl className="mt-4 grid grid-cols-2 gap-2 text-sm lg:grid-cols-4">
                <div className="min-w-0 rounded-[var(--r-md)] bg-[var(--surface-tint)] px-3 py-2.5">
                  <dt className="flex items-center gap-1.5 text-[0.68rem] font-semibold st-faint">
                    <CalendarDays className="h-3.5 w-3.5" aria-hidden />
                    {t.dueDate}
                  </dt>
                  <dd className="mt-1 flex flex-wrap items-center gap-1.5 font-semibold">
                    <span className="tnum" dir="auto">{detail.data.dueDate ? formatDateOnly(detail.data.dueDate, lang, { dateStyle: 'medium' }) : '—'}</span>
                    {summaryDuePassed ? <Pill tone="err">{t.overdue}</Pill> : null}
                  </dd>
                </div>
                <div className="min-w-0 rounded-[var(--r-md)] bg-[var(--surface-tint)] px-3 py-2.5">
                  <dt className="text-[0.68rem] font-semibold st-faint">{t.priority}</dt>
                  <dd className={`mt-1 font-semibold ${detail.data.priority === 'Rush' ? 'st-warn' : ''}`}>
                    {detail.data.priority === 'Rush' ? t.rush : t.normal}
                  </dd>
                </div>
                <div className="min-w-0 rounded-[var(--r-md)] bg-[var(--surface-tint)] px-3 py-2.5">
                  <dt className="flex items-center gap-1.5 text-[0.68rem] font-semibold st-faint">
                    <UserRound className="h-3.5 w-3.5" aria-hidden />
                    {t.assignee}
                  </dt>
                  <dd className="mt-1 break-words font-semibold">
                    {actorName(detail.data.assignedMembershipId) ?? (detail.data.assignedMembershipId ? t.assigned : t.unassigned)}
                  </dd>
                  {!detail.data.assignedMembershipId && status === 'Accepted' ? (
                    <dd className="mt-0.5 text-xs">
                      <a href="#case-production" className="underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)]">
                        {t.production}
                      </a>
                    </dd>
                  ) : null}
                </div>
                <div className="min-w-0 rounded-[var(--r-md)] bg-[var(--surface-tint)] px-3 py-2.5">
                  <dt className="flex items-center gap-1.5 text-[0.68rem] font-semibold st-faint">
                    <Layers className="h-3.5 w-3.5" aria-hidden />
                    {t.snapshot}
                  </dt>
                  <dd className="tnum mt-1 font-semibold">
                    {detail.data.hasSnapshot ? `v${detail.data.workflowVersion}` : '—'}
                  </dd>
                  <dd className="tnum mt-0.5 text-xs st-mute">
                    {t.caseLines}: {formatCount(detail.data.lineCount, lang)} · {t.revisions}: {formatCount(detail.data.revisionCount, lang)}
                  </dd>
                </div>
              </dl>

              <div className="mt-3 flex flex-col gap-x-6 gap-y-2 border-t border-[var(--border)] pt-3 lg:flex-row lg:items-center lg:justify-between">
                <CaseStepper status={status} />
                {summaryNextText ? (
                  <p className="min-w-0 text-sm">
                    <span className="text-xs st-faint">{t.nextAction}: </span>
                    {summaryNextTarget ? (
                      <a href={`#${summaryNextTarget}`} className="font-semibold underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)] max-sm:inline-flex max-sm:min-h-[44px] max-sm:items-center">
                        {summaryNextText}
                      </a>
                    ) : (
                      <span className={summaryWaiting && !summaryTopBlocker ? 'st-mute' : 'font-semibold'}>{summaryNextText}</span>
                    )}
                  </p>
                ) : null}
              </div>

              <p className="tnum mt-2 break-words text-xs st-faint sm:truncate">
                {t.activity}: {summaryLatest
                  ? `${eventLabel(summaryLatest.action)}${summaryLatest.detail ? ` — ${summaryLatest.detail}` : ''} · ${formatDateTime(summaryLatest.createdAtUtc, lang)}`
                  : events.loading ? '…'
                  : events.error && !events.data ? t.unavailable
                  : t.noHistory}
              </p>
              {error ? <div className="mt-3"><ErrorBox error={error} /></div> : null}
            </div>
          </header>

          {conflict ? (
            <ConflictDialog
              busy={reloading}
              onReload={() => void reloadLatest()}
              onStay={() => setConflict(false)}
            />
          ) : null}

          {/* Sticky below the 56px mobile bar on phones and the desktop topbar
              from lg; horizontal rail with edge fades + 44px scroll buttons so
              the overflow is discoverable without hiding pills off-screen. */}
          <div className="sticky top-14 z-20 -mx-1 mt-4 lg:top-[65px]">
            <nav
              ref={navRef}
              aria-label={t.sectionNav}
              onScroll={syncNavOverflow}
              className="relative overflow-x-auto overscroll-x-contain rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] p-1 shadow-[var(--shadow-1)] [scrollbar-width:none] [&::-webkit-scrollbar]:hidden"
            >
              <ul className="flex min-w-max items-center gap-0.5 text-sm">
                {[
                  { href: '#case-operations', label: t.opsOverview },
                  { href: '#case-details', label: t.details },
                  { href: '#case-lines', label: t.caseLines },
                  { href: '#case-production', label: t.production },
                  { href: '#case-desk', label: t.desk },
                  { href: '#case-invoices', label: t.invoices },
                  { href: '#case-shipments', label: t.shipments },
                  { href: '#case-feedback', label: t.feedback },
                  { href: '#case-status', label: t.status },
                  { href: '#case-files', label: t.files },
                  { href: '#case-approvals', label: t.designApprovals },
                  { href: '#case-reviews', label: t.reviewRequests },
                  { href: '#case-handoffs', label: t.handoffPanel },
                  { href: '#case-revisions', label: t.revisions },
                  { href: '#case-history', label: t.history },
                  { href: '#case-prescriptions', label: t.rxNavTitle },
                  { href: '#case-notes', label: t.notes },
                  { href: '#case-collaboration', label: t.ccSectionTitle },
                ].filter((item) => {
                  if (item.href === '#case-collaboration' && !(can('messages.internal') || can('messages.customer'))) return false;
                  if (item.href === '#case-prescriptions' && !can('cases.read')) return false;
                  if (item.href === '#case-lines' && status !== 'Accepted' && status !== 'Completed') return false;
                  if (item.href === '#case-production' && !(can('tasks.read') || can('quality.read'))) return false;
                  if (item.href === '#case-desk' && !can('support.manage')) return false;
                  if (item.href === '#case-invoices' && !can('finance.read')) return false;
                  if (item.href === '#case-shipments' && !can('shipping.read')) return false;
                  if (item.href === '#case-handoffs' && !can('tasks.read')) return false;
                  return true;
                }).map((item) => {
                  const active = activeSection === item.href;
                  return (
                    <li key={item.href}>
                      <a
                        href={item.href}
                        aria-current={active ? 'true' : undefined}
                        onClick={() => setActiveSection(item.href)}
                        className={`flex min-h-[44px] items-center whitespace-nowrap rounded-[var(--r-pill)] px-3 transition-colors duration-[var(--dur-std)] ${
                          active
                            ? 'bg-[var(--accent-soft)] font-semibold text-[var(--accent-ink)] shadow-[inset_0_0_0_1px_var(--accent)]'
                            : 'text-[var(--ink-2)] hover:bg-[var(--surface-tint)] hover:text-[var(--ink)]'
                        }`}
                      >
                        {item.label}
                      </a>
                    </li>
                  );
                })}
              </ul>
            </nav>
            {!navEdges.atStart ? (
              <>
                <span
                  aria-hidden
                  className="pointer-events-none absolute inset-y-1 start-0 z-[5] w-14 rounded-s-[var(--r-pill)] bg-[linear-gradient(to_right,var(--surface)_35%,transparent)] rtl:bg-[linear-gradient(to_left,var(--surface)_35%,transparent)]"
                />
                <button
                  type="button"
                  onClick={() => scrollSectionNav('prev')}
                  aria-label={t.prevPage}
                  title={t.prevPage}
                  className="absolute inset-y-1 start-1 z-10 inline-flex min-h-[44px] min-w-[44px] items-center justify-center rounded-full border border-[var(--border-strong)] bg-[var(--surface)]/95 text-[var(--ink-2)] shadow-[var(--shadow-1)] backdrop-blur-sm transition-colors hover:text-[var(--ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                >
                  <BackArrow />
                </button>
              </>
            ) : null}
            {!navEdges.atEnd ? (
              <>
                <span
                  aria-hidden
                  className="pointer-events-none absolute inset-y-1 end-0 z-[5] w-14 rounded-e-[var(--r-pill)] bg-[linear-gradient(to_left,var(--surface)_35%,transparent)] rtl:bg-[linear-gradient(to_right,var(--surface)_35%,transparent)]"
                />
                <button
                  type="button"
                  onClick={() => scrollSectionNav('next')}
                  aria-label={t.nextPage}
                  title={t.nextPage}
                  className="absolute inset-y-1 end-1 z-10 inline-flex min-h-[44px] min-w-[44px] items-center justify-center rounded-full border border-[var(--border-strong)] bg-[var(--surface)]/95 text-[var(--ink-2)] shadow-[var(--shadow-1)] backdrop-blur-sm transition-colors hover:text-[var(--ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                >
                  <FwdArrow />
                </button>
              </>
            ) : null}
          </div>

          <div className="mt-4 flex flex-col gap-4 [&>section[id]]:scroll-mt-36 lg:[&>section[id]]:scroll-mt-40">
            <OperationsSection caseId={caseId ?? ''} orgId={orgId ?? ''} />
            <Section
              title={t.preflight}
              hint={
                preflight.data
                  ? `${formatCount(preflight.data.blockers, lang)} ${preflight.data.blockers === 1 ? t.preflightBlockerOne : t.preflightBlockers} · ${formatCount(preflight.data.warnings, lang)} ${preflight.data.warnings === 1 ? t.preflightWarningOne : t.preflightWarnings}`
                  : undefined
              }
              action={
                preflight.data ? (
                  <Pill tone={preflight.data.ready ? 'ok' : 'err'}>
                    {preflight.data.ready ? t.preflightReady : t.preflightBlocked}
                  </Pill>
                ) : undefined
              }
            >
              {preflight.loading ? (
                <Skeleton lines={2} />
              ) : preflight.error ? (
                <ErrorBox error={preflight.error} onRetry={preflight.refresh} />
              ) : preflight.data ? (
                preflight.data.findings.length === 0 ? (
                  <p className="text-sm st-mute">{t.preflightClean}</p>
                ) : (
                  <ul className="flex flex-col gap-2">
                    {preflight.data.findings.map((finding, index) => (
                      <li
                        key={`${finding.code}-${index}`}
                        className="flex items-start justify-between gap-3 rounded-[var(--r-sm)] border border-[var(--border)] px-3 py-2 text-sm"
                      >
                        <span className="min-w-0">
                          {findingTarget(finding.code) ? (
                            <a href={`#${findingTarget(finding.code)}`} className="block underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)]">
                              {findingText(finding)}
                            </a>
                          ) : (
                            <span className="block">{findingText(finding)}</span>
                          )}
                          {finding.reference ? (
                            <span className="tnum mt-0.5 block text-xs st-faint">{finding.reference}</span>
                          ) : null}
                        </span>
                        <span className="shrink-0">
                          <Pill tone={severityTone(finding.severity)}>{severityLabel(finding.severity)}</Pill>
                        </span>
                      </li>
                    ))}
                  </ul>
                )
              ) : null}
            </Section>

            <Section
              title={t.dentalChart}
              hint={t.chartHint}
              action={
                chart.data ? (
                  <span className="flex flex-wrap items-center gap-x-2 gap-y-1">
                    <Pill tone="mute">{chart.data.numberingSystem}</Pill>
                    <Link
                      to={`/org/${orgId}/design/${caseId}`}
                      className="inline-flex min-h-[44px] items-center text-xs underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)]"
                    >
                      {t.designWorkspace}
                    </Link>
                    <Link
                      to={`/org/${orgId}/cases/${caseId}/chart`}
                      className="inline-flex min-h-[44px] items-center text-xs underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)]"
                    >
                      {t.chartOpenFull}
                    </Link>
                  </span>
                ) : undefined
              }
            >
              {chart.loading ? (
                <Skeleton lines={3} />
              ) : chart.error ? (
                <ErrorBox error={chart.error} onRetry={chart.refresh} />
              ) : chart.data ? (
                <div className="flex flex-col gap-4">
                  <p className="tnum flex flex-wrap items-center gap-x-3 gap-y-1 text-xs st-mute">
                    <span>{chart.data.teethWithLines === 1 ? tx(t.chartWithItemsOne, { count: chart.data.teethWithLines }) : tx(t.chartWithItems, { count: chart.data.teethWithLines })}</span>
                    <span aria-hidden>·</span>
                    <span>{tx(t.chartActiveCount, { count: chart.data.activeLines })}</span>
                    <span aria-hidden>·</span>
                    <span>{tx(t.chartCancelledCount, { count: chart.data.cancelledLines })}</span>
                  </p>
                  <ChartToolbar
                    dentition={dentition}
                    onDentition={setDentition}
                    notation={notation}
                    onNotation={setNotation}
                    view={chartView}
                    onView={setChartView}
                  />
                  <div className="flex flex-col gap-4 lg:flex-row">
                    <div className="min-w-0 flex-1 overflow-x-auto">
                      {chartView === 'chart' ? (
                        <Odontogram
                          chart={chart.data}
                          selected={selectedTooth}
                          onSelect={setSelectedTooth}
                          dentition={dentition}
                          notation={notation}
                        />
                      ) : (
                        <ToothTable
                          chart={chart.data}
                          dentition={dentition}
                          notation={notation}
                          selected={selectedTooth}
                          onSelect={setSelectedTooth}
                        />
                      )}
                      {chart.data.unmappedLines.length > 0 ? (
                        <div className="mt-3 rounded-[var(--r-sm)] border border-[var(--warn)] bg-[var(--warn-soft)] p-2.5 text-xs">
                          <p className="font-semibold">{t.chartUnmapped}</p>
                          <ul className="mt-1 flex flex-col gap-1">
                            {chart.data.unmappedLines.map((line) => (
                              <li key={line.lineId} className="flex justify-between gap-2">
                                <span className="min-w-0 break-words" title={line.catalogName}>{line.catalogName}</span>
                                <span className="tnum st-mute shrink-0">{line.shade}</span>
                              </li>
                            ))}
                          </ul>
                        </div>
                      ) : null}
                      <div className="mt-3">
                        <ChartLegend />
                      </div>
                      <p className="mt-2 text-[0.68rem] st-faint">{t.chartAnatomyNote}</p>
                    </div>

                    <ToothDetailPanel
                      tooth={selectedToothData ?? null}
                      chart={chart.data}
                      notation={notation}
                      orgId={orgId}
                      caseId={caseId ?? ''}
                      onAddItem={(code) => {
                        setSelectedTooth(code);
                        setAddOpen(true);
                      }}
                    />
                  </div>
                </div>
              ) : null}
            </Section>

            <Section
              title={t.details}
              anchor="case-details"
              hint={detail.data.dueDate ? `${t.dueDate}: ${formatDateOnly(detail.data.dueDate, lang, { dateStyle: 'medium' })}` : undefined}
              action={
                status === 'Draft' && canUpdateCase ? (
                  <ModernButton
                    variant="outline"
                    size="sm"
                    onClick={() => {
                      const next = !editing;
                      setEditing(next);
                      if (next) requestAnimationFrame(() => document.getElementById('case-edit')?.scrollIntoView({ block: 'start' }));
                    }}
                  >
                    {t.edit}
                  </ModernButton>
                ) : undefined
              }
            >
              <dl className="grid gap-2 text-sm sm:grid-cols-2">
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                  <dt className="text-[0.68rem] font-semibold st-faint">{t.clinic}</dt>
                  <dd className="tnum mt-0.5 font-semibold">{detail.data.clinicName}</dd>
                </div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                  <dt className="text-[0.68rem] font-semibold st-faint">{t.dentist}</dt>
                  <dd className="tnum mt-0.5">{detail.data.dentistName ?? '—'}</dd>
                </div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                  <dt className="text-[0.68rem] font-semibold st-faint">{t.patientRef}</dt>
                  <dd className="tnum mt-0.5 font-semibold">{detail.data.patientRef}</dd>
                </div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                  <dt className="text-[0.68rem] font-semibold st-faint">{t.priority}</dt>
                  <dd className={`mt-0.5 ${detail.data.priority === 'Rush' ? 'st-warn font-semibold' : ''}`}>
                    {detail.data.priority === 'Rush' ? t.rush : t.normal}
                  </dd>
                </div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                  <dt className="text-[0.68rem] font-semibold st-faint">{t.dueDate}</dt>
                  <dd className="tnum mt-0.5" dir="auto">{detail.data.dueDate ? formatDateOnly(detail.data.dueDate, lang, { dateStyle: 'medium' }) : '—'}</dd>
                </div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                  <dt className="text-[0.68rem] font-semibold st-faint">{t.snapshot}</dt>
                  <dd className="tnum mt-0.5">{detail.data.hasSnapshot ? `v${detail.data.workflowVersion}` : '—'}</dd>
                </div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 sm:col-span-2">
                  <dt className="text-[0.68rem] font-semibold st-faint">{t.note}</dt>
                  <dd className="mt-1 whitespace-pre-wrap leading-relaxed">{detail.data.notes?.trim() ? detail.data.notes : '—'}</dd>
                </div>
              </dl>
            </Section>

            <Section
              title={t.treatmentPlan}
              hint={t.orderIsCase}
              action={
                chart.data?.canAddItems && can('cases.update') ? (
                  <ModernButton variant="secondary" size="sm" onClick={() => setAddOpen(true)}>{t.addTreatment}</ModernButton>
                ) : undefined
              }
            >
              <div className="mb-3 flex flex-wrap items-center gap-2">
                <div role="group" className="inline-flex flex-wrap items-center gap-0.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-1">
                  {(['planned', 'completed', 'all', 'history'] as const).map((tab) => (
                    <button
                      key={tab}
                      type="button"
                      aria-pressed={treatmentTab === tab}
                      onClick={() => setTreatmentTab(tab)}
                      className={`inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-pill)] px-3 text-xs font-semibold transition-colors duration-[var(--dur-std)] ${
                        treatmentTab === tab
                          ? 'bg-[var(--surface)] text-[var(--accent-ink)] shadow-[var(--shadow-1)]'
                          : 'text-[var(--ink-2)] hover:text-[var(--ink)]'
                      }`}
                    >
                      {tab === 'planned' ? t.tabPlanned : tab === 'completed' ? t.tabCompleted : tab === 'all' ? t.tabAll : t.tabHistory}
                      <span className="tnum text-[0.68rem] st-faint">({tabCounts[tab]})</span>
                    </button>
                  ))}
                </div>
                {selectedTooth ? (
                  <button
                    type="button"
                    onClick={() => setSelectedTooth(null)}
                    aria-label={`${t.clearFilter}: ${selectedTooth}`}
                    className="ms-auto inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-pill)] border border-[var(--accent)] bg-[var(--accent-soft)] px-3 text-xs font-semibold text-[var(--accent-ink)] transition-colors hover:border-[var(--accent-ink)]"
                  >
                    <span className="tnum">{selectedTooth}</span> · {t.clearFilter}
                  </button>
                ) : null}
              </div>

              {treatmentTab === 'history' ? (
                events.loading && !events.data ? (
                  <Skeleton lines={2} />
                ) : events.error && !events.data ? (
                  <ErrorBox error={events.error} onRetry={events.refresh} />
                ) : (
                  <>
                    {events.error ? (
                      <div className="mb-2"><ErrorBox error={events.error} onRetry={events.refresh} /></div>
                    ) : null}
                    {!events.data || events.data.length === 0 ? (
                      <Empty>{t.noHistory}</Empty>
                    ) : (
                      <CaseTimeline
                        items={events.data.map((event) => ({
                          key: event.caseEventId,
                          title: (
                            <span className="break-words">
                              {event.detail ? `${eventLabel(event.action)} — ${event.detail}` : eventLabel(event.action)}
                            </span>
                          ),
                          meta: eventMeta(event),
                          tone: eventTone(event.action),
                        }))}
                      />
                    )}
                  </>
                )
              ) : chart.loading ? (
                <Skeleton lines={2} />
              ) : chart.error ? (
                <ErrorBox error={chart.error} onRetry={chart.refresh} />
              ) : visibleRows.length === 0 ? (
                <Empty>{treatmentTab === 'planned' ? t.noPlanned : treatmentTab === 'completed' ? t.noCompleted : t.empty}</Empty>
              ) : (
                <ul className="flex flex-col gap-2">
                  {visibleRows.map((row) => (
                    <li
                      key={row.lineId}
                      className="flex min-h-[44px] flex-wrap items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm transition-colors hover:border-[var(--border-strong)]"
                    >
                      <span className="flex min-w-0 flex-1 items-start gap-2.5">
                        <span
                          dir="ltr"
                          className="tnum inline-flex h-8 min-w-8 shrink-0 items-center justify-center rounded-[var(--r-sm)] bg-[var(--accent-soft)] px-1.5 text-sm font-bold text-[var(--accent-ink)]"
                        >
                          {row.tooth}
                        </span>
                        <span className="min-w-0 flex-1">
                          <span className="block break-words font-semibold">{row.catalogName}</span>
                          <span className="tnum block break-words text-xs st-faint">
                            {row.shade?.trim() ? row.shade : '—'}
                            {row.shadeSystem?.trim() ? ` (${row.shadeSystem})` : ''}
                            {row.material?.trim() ? ` · ${row.material}` : ''}
                            {row.implantSystem?.trim() ? ` · ${row.implantSystem}` : ''}
                            {row.unitRole?.trim() ? ` · ${row.unitRole}` : ''} · ×{row.quantity}
                          </span>
                        </span>
                      </span>
                      <span className="shrink-0">
                        <Pill tone={row.status === 'Active' ? 'ok' : 'mute'}><StatusText code={row.status} /></Pill>
                      </span>
                    </li>
                  ))}
                </ul>
              )}
            </Section>

            {addOpen && chart.data && orgId ? (
              <AddTreatmentForm
                orgId={orgId}
                caseId={caseId ?? ''}
                defaultTooth={selectedTooth ?? ''}
                onClose={() => setAddOpen(false)}
                onSaved={() => {
                  setAddOpen(false);
                  refreshAll();
                }}
              />
            ) : null}

            {status === 'Accepted' || status === 'Completed' ? (
            <Section title={t.caseLines} anchor="case-lines" hint={`${detail.data.lineCount}`}>
              {lines.loading ? (
                <Skeleton lines={2} />
              ) : lines.error ? (
                <ErrorBox error={lines.error} onRetry={lines.refresh} />
              ) : !lines.data || lines.data.length === 0 ? (
                <Empty>{t.noCaseLines}</Empty>
              ) : (
                <ul className="flex flex-col gap-2">
                  {lines.data.map((l) => (
                    <li
                      key={l.caseLineId}
                      className="flex min-h-[44px] flex-wrap items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm transition-colors hover:border-[var(--border-strong)]"
                    >
                      <span className="flex min-w-0 grow basis-56 items-start gap-2.5">
                        <span
                          dir="ltr"
                          className="tnum inline-flex h-8 min-w-8 shrink-0 items-center justify-center rounded-[var(--r-sm)] bg-[var(--accent-soft)] px-1.5 text-sm font-bold text-[var(--accent-ink)]"
                        >
                          {l.tooth}
                        </span>
                        <span className="min-w-0 flex-1">
                          <span className="tnum block break-words">
                            {l.shade?.trim() ? l.shade : '—'}
                            {l.shadeSystem?.trim() ? ` (${l.shadeSystem})` : ''}
                            {l.material?.trim() ? ` · ${l.material}` : ''}
                            {l.implantSystem?.trim() ? ` · ${l.implantSystem}${l.implantComponentRef?.trim() ? ` ${l.implantComponentRef}` : ''}` : ''} · ×{l.quantity}
                          </span>
                          {l.unitRole?.trim() ? (
                            <span className="tnum block break-words text-xs st-faint">{l.unitRole}{l.prosthesisGroupId ? ` · ${l.prosthesisGroupId.slice(0, 8)}` : ''}</span>
                          ) : null}
                          {l.snapshotUnitPrice != null ? (
                            <span className="tnum block break-words text-xs st-faint">
                              {formatMoney(l.snapshotUnitPrice, l.snapshotCurrency, lang)} · {l.snapshotItemName}
                            </span>
                          ) : null}
                        </span>
                      </span>
                      <span className="flex flex-wrap items-center gap-1.5">
                        <Pill tone={l.status === 'Active' ? 'ok' : 'mute'}><StatusText code={l.status} /></Pill>
                        {status === 'Accepted' && l.status === 'Active' && canCancelCase ? (
                          <ModernButton
                            variant="outline"
                            size="sm"
                            disabled={busy}
                            onClick={() => {
                              setCancelLineTarget(l);
                              setCancelLineReason('');
                            }}
                          >
                            {t.cancelLine}
                          </ModernButton>
                        ) : null}
                      </span>
                    </li>
                  ))}
                </ul>
              )}
              {status === 'Accepted' && !canCancelCase && (lines.data ?? []).some((l) => l.status === 'Active') ? (
                <p className="mt-2 text-xs st-faint" dir="auto">{tx(t.caseActNoPerm, { action: t.cancelLine })}</p>
              ) : null}
              {preview ? (
                <p role="status" className="tnum mt-2 rounded-[var(--r-md)] bg-[var(--info-soft)] p-3 text-sm st-info">
                  {t.compensationPreview}: {formatMoney(preview.amount, preview.currency, lang)} — {preview.note}
                </p>
              ) : null}
              {cancelLineTarget ? (
                <ReasonDialog
                  title={t.cancelLine}
                  reasonLabel={t.reason}
                  tooShortLabel={t.reasonTooShort}
                  reason={cancelLineReason}
                  onReasonChange={setCancelLineReason}
                  confirmLabel={t.cancelLine}
                  cancelLabel={t.cancel}
                  busy={busy}
                  onConfirm={() => {
                    const target = cancelLineTarget;
                    const reasonText = cancelLineReason.trim();
                    if (reasonText.length < 3) return;
                    void act(`/lines/${target.caseLineId}/cancel`, { reason: reasonText }).then((ok) => {
                      if (ok) setCancelLineTarget(null);
                    });
                  }}
                  onCancel={() => setCancelLineTarget(null)}
                />
              ) : null}
            </Section>
            ) : null}

            {(can('tasks.read') || can('quality.read')) ? <ProductionSection caseId={caseId ?? ''} orgId={orgId ?? ''} caseStatus={status} onChanged={refreshAll} /> : null}

            {can('support.manage') ? <SupportSection caseId={caseId ?? ''} orgId={orgId ?? ''} onChanged={refreshAll} /> : null}

            {can('finance.read') ? <FinanceSection caseId={caseId ?? ''} orgId={orgId ?? ''} caseStatus={status} onChanged={refreshAll} /> : null}

            {can('shipping.read') ? <ShipmentSection caseId={caseId ?? ''} orgId={orgId ?? ''} caseStatus={status} onChanged={refreshAll} /> : null}

            <FeedbackSection caseId={caseId ?? ''} onChanged={refreshAll} />

            {can('inventory.read') ? <CaseMaterialsSection caseId={caseId ?? ''} /> : null}

            {can('inventory.read') ? <CaseReservationsSection caseId={caseId ?? ''} orgId={orgId ?? ''} /> : null}

            <Section title={t.status} anchor="case-status" hint={t.history}>
              {(() => {
                const reached = (action: string) => events.data?.find((e) => e.action === action);
                const stages = [
                  { code: 'Draft', event: 'case.created' },
                  { code: 'Submitted', event: 'case.submitted' },
                  { code: 'Accepted', event: 'case.accepted' },
                  { code: 'Completed', event: 'case.completed' },
                ];
                const terminal = status === 'Rejected' ? reached('case.rejected') : status === 'Cancelled' ? reached('case.cancelled') : null;
                return (
                  <ol className="mb-3 flex flex-col" aria-label={t.status}>
                    {stages.map((s, index) => {
                      const hit = reached(s.event);
                      const current = status === s.code;
                      return (
                        <li key={s.code} className="relative flex min-h-[34px] items-center gap-2.5 pb-1.5 text-sm last:pb-0">
                          {index < stages.length - 1 ? (
                            <span aria-hidden className="absolute start-[10px] bottom-0 top-5 w-px bg-[var(--border)]" />
                          ) : null}
                          <span
                            aria-hidden
                            className={`tnum relative z-[1] flex h-[21px] w-[21px] shrink-0 items-center justify-center rounded-full border text-[0.65rem] font-bold ${
                              hit ? 'border-[var(--ok)] bg-[var(--ok-soft)] st-ok'
                              : current ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                              : 'border-[var(--border-strong)] bg-[var(--surface)] st-faint'
                            }`}
                          >
                            {hit ? '✓' : current ? '•' : '·'}
                          </span>
                          <span className={hit || current ? 'font-semibold' : 'st-mute'}>
                            <StatusText code={s.code} />
                          </span>
                          <span className="tnum ms-auto text-xs st-faint">
                            {hit ? formatDateTime(hit.createdAtUtc, lang) : ''}
                          </span>
                        </li>
                      );
                    })}
                    {terminal ? (
                      <li className="relative flex min-h-[34px] items-center gap-2.5 text-sm">
                        <span aria-hidden className="tnum relative z-[1] flex h-[21px] w-[21px] shrink-0 items-center justify-center rounded-full border border-[var(--err)] bg-[var(--err-soft)] text-[0.65rem] font-bold st-err">!</span>
                        <span className="font-semibold"><StatusText code={status ?? '—'} /></span>
                        <span className="tnum ms-auto text-xs st-faint">
                          {formatDateTime(terminal.createdAtUtc, lang)}{terminal.detail ? ` — ${terminal.detail}` : terminal.reason ? ` — ${terminal.reason}` : ''}
                        </span>
                      </li>
                    ) : null}
                  </ol>
                );
              })()}
              {/* Reason-gated transitions live here next to the reason field; the
              reason-free primary (Submit/Accept/Complete) lives once in the
              summary band above — never duplicated. */}
              <div className="flex flex-wrap gap-2">
                {statusCanReject ? (
                  <SecondaryButton disabled={busy || !reason.trim()} onClick={() => setPendingStatus({ path: '/reject', label: t.rejectCase })}>{t.rejectCase}</SecondaryButton>
                ) : null}
                {statusCanCancel ? (
                  <SecondaryButton disabled={busy || !reason.trim()} onClick={() => setPendingStatus({ path: '/cancel', label: t.cancelCase })}>{t.cancelCase}</SecondaryButton>
                ) : null}
              </div>
              {blockedStatusActions.length > 0 ? (
                <ul className="mt-2 flex flex-col gap-1 text-xs st-faint">
                  {blockedStatusActions.map((label) => (
                    <li key={label} dir="auto">{tx(t.caseActNoPerm, { action: label })}</li>
                  ))}
                </ul>
              ) : null}
              {pendingStatus ? (
                <ConfirmDialog
                  title={pendingStatus.label}
                  body={<span>{reason.trim()}</span>}
                  confirmLabel={pendingStatus.label}
                  cancelLabel={t.cancel}
                  busy={busy}
                  onConfirm={() => {
                    const target = pendingStatus;
                    setPendingStatus(null);
                    void act(target.path, { reason });
                  }}
                  onCancel={() => setPendingStatus(null)}
                />
              ) : null}
              {statusCanReject || statusCanCancel || statusCanRevise ? (
              <div className="mt-3 grid max-w-2xl gap-3">
                <Field label={t.reason}>
                  <TextInput value={reason} onChange={(e) => setReason(e.target.value)} maxLength={1000} placeholder={[statusCanReject ? t.rejectCase : null, statusCanRevise ? t.reviseCase : null, statusCanCancel ? t.cancelCase : null].filter(Boolean).join(' / ')} />
                </Field>
                {statusCanRevise && (
                  <details className="rounded-[var(--r-md)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
                    <summary className="min-h-[44px] cursor-pointer font-medium">{t.reviseCase}</summary>
                    <div className="grid gap-2 py-2 md:grid-cols-2">
                      <Field label={t.note}>
                        <TextInput value={revNotes} onChange={(e) => setRevNotes(e.target.value)} maxLength={2000} />
                      </Field>
                      <Field label={t.dueDate}>
                        <DateInput  value={revDue} onChange={(e) => setRevDue(e.target.value)} />
                      </Field>
                    </div>
                    {/* The case read carries `rowVersion`; echo it so a stale
                        revision is rejected with 409 instead of overwriting a
                        concurrent edit. `act` turns that 409 into the notice. */}
                    <Button
                      disabled={busy || !reason.trim()}
                      onClick={() => void act('/revise', { reason, notes: revNotes || null, dueDate: revDue || null, priority: null, dentistId: null, expectedRowVersion: caseToken.current })}
                    >
                      {t.reviseCase}
                    </Button>
                  </details>
                )}
              </div>
              ) : null}
              {error ? <div className="mt-2"><ErrorBox error={error} /></div> : null}
            </Section>

            {status === 'Draft' && editing && detail.data && canUpdateCase ? (
              <EditDraftForm
                caseId={detail.data.caseId}
                orgId={orgId ?? ''}
                initial={detail.data}
                initialLines={lines.data ?? []}
                expectedRowVersion={() => caseToken.current}
                onConflict={() => setConflict(true)}
                onDone={() => {
                  setEditing(false);
                  refreshAll();
                }}
              />
            ) : null}

            <Section title={t.files} anchor="case-files" hint={attachments.data ? `${attachments.data.length}` : undefined}>
              <div className="flex flex-col gap-3">
                {canUploadAsset ? (
                <div
                  role="presentation"
                  onDragOver={(e) => { e.preventDefault(); setDragOver(true); }}
                  onDragLeave={() => setDragOver(false)}
                  onDrop={(e) => {
                    e.preventDefault();
                    setDragOver(false);
                    void uploadFiles(Array.from(e.dataTransfer.files ?? []));
                  }}
                  className={`rounded-[var(--r-md)] border border-dashed p-4 transition-colors ${
                    dragOver ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : 'border-[var(--border-strong)] bg-[var(--surface-tint)]/60'
                  }`}
                >
                  <label className="flex flex-col gap-2 text-sm">
                    <span className="flex items-center gap-2 font-semibold">
                      <Layers className="h-4 w-4 st-faint" aria-hidden />
                      {t.attachFile}
                    </span>
                    <input
                      type="file"
                      multiple
                      disabled={fileBusy}
                      className="min-h-[44px] w-full text-sm file:me-3 file:cursor-pointer file:rounded-[var(--r-sm)] file:border-0 file:bg-[var(--accent-soft)] file:px-3 file:py-2 file:text-sm file:font-semibold file:text-[var(--accent-ink)]"
                      accept="image/png,image/jpeg,application/pdf,application/zip,text/plain,.stl,.obj,.ply,.glb,.3mf,.docx,model/stl,model/obj,model/ply,model/gltf-binary,model/3mf,application/vnd.openxmlformats-officedocument.wordprocessingml.document"
                      onChange={(e) => {
                        const files = Array.from(e.target.files ?? []);
                        if (files.length > 0) void uploadFiles(files);
                        e.target.value = '';
                      }}
                    />
                  </label>
                  {fileBusy ? <p role="status" className="tnum mt-1 text-xs st-mute">{t.portalUploading}{pendingNames.length > 0 ? `: ${pendingNames.join(', ')}` : ''}</p> : null}
                </div>
                ) : (
                  <p className="rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)]/60 px-3 py-2 text-xs st-faint" dir="auto">
                    {tx(t.caseActNoPerm, { action: t.attachFile })}
                  </p>
                )}
                {fileError ? <div className="mt-1"><ErrorBox error={fileError} onRetry={() => setFileError(null)} /></div> : null}
                {(attachments.data ?? []).length > 1 ? (
                  <Field label={t.search}>
                    <TextInput
                      value={fileFilter}
                      onChange={(e) => setFileFilter(e.target.value)}
                      aria-label={t.search}
                      maxLength={200}
                    />
                  </Field>
                ) : null}
                {canUploadAsset && (attachments.data ?? []).length > 0 ? (
                  <Field label={t.newVersionOf}>
                    <Select
                      value={supersedesId}
                      onChange={(e) => setSupersedesId(e.target.value)}
                      aria-label={t.newVersionOf}
                      disabled={fileBusy}
                    >
                      <option value="">{t.firstVersion}</option>
                      {attachments.data!.map((a) => (
                        <option key={a.assetId} value={a.assetId}>
                          v{a.version ?? 1} — {a.fileName}
                        </option>
                      ))}
                    </Select>
                  </Field>
                ) : null}
                {attachments.loading ? (
                  <Skeleton lines={2} />
                ) : attachments.error ? (
                  <ErrorBox error={attachments.error} onRetry={attachments.refresh} />
                ) : !attachments.data || attachments.data.length === 0 ? (
                  <Empty>{t.noFiles}</Empty>
                ) : (
                  (() => {
                    const visible = (attachments.data ?? []).filter((a) =>
                      a.fileName.toLowerCase().includes(fileFilter.trim().toLowerCase()),
                    );
                    return visible.length === 0 ? (
                      <Empty>{t.noFiles}</Empty>
                    ) : (
                  <ul className="flex flex-col gap-2">
                    {visible
                      .map((a) => {
                        const predecessor = a.supersedesAssetId
                          ? attachments.data!.find((p) => p.assetId === a.supersedesAssetId) ?? null
                          : null;
                        return (
                      <li key={a.assetId} className="flex min-h-[44px] flex-wrap items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm transition-colors hover:border-[var(--border-strong)]">
                        <span className="flex min-w-0 grow basis-56 items-start gap-2.5">
                          <FileGlyph contentType={a.contentType} fileName={a.fileName} />
                          <span className="min-w-0 flex-1">
                            <span className="flex flex-wrap items-center gap-2">
                              <span className="block min-w-0 break-words font-semibold" dir="ltr">{a.fileName}</span>
                              {(a.version ?? 1) > 1 ? <Pill tone="info">v{a.version}</Pill> : null}
                            </span>
                            <span className="tnum block break-words text-xs st-faint">
                              {a.contentType} · {formatBytes(a.sizeBytes)}
                            </span>
                            {predecessor ? (
                              <span className="tnum block break-words text-xs st-faint">
                                {t.supersedes} v{predecessor.version ?? 1} · {predecessor.fileName}
                              </span>
                            ) : null}
                          </span>
                        </span>
                        <span className="flex flex-wrap items-center gap-1.5">
                          {isParsableModel(a.fileName) ? (
                            <ModernButton asChild variant="outline" size="sm">
                              <Link to={`/org/${orgId}/studio?caseId=${caseId}&assetId=${a.assetId}`}>
                                {t.studio}
                              </Link>
                            </ModernButton>
                          ) : null}
                          {PREVIEWABLE(a.contentType) ? (
                            <ModernButton variant="outline" size="sm" onClick={() => void openPreview(a)}>{t.preview}</ModernButton>
                          ) : null}
                          <ModernButton variant="outline" size="sm" onClick={() => void downloadAsset(a)}>{t.download}</ModernButton>
                          {canDeleteAsset ? (
                            <ModernButton variant="ghost" size="sm" disabled={fileBusy} onClick={() => setDeleteAssetTarget(a)}>{t.remove}</ModernButton>
                          ) : null}
                        </span>
                      </li>
                        );
                      })}
                  </ul>
                    );
                  })()
                )}
                {!canDeleteAsset && (attachments.data ?? []).length > 0 ? (
                  <p className="text-xs st-faint" dir="auto">{tx(t.caseActNoPerm, { action: t.remove })}</p>
                ) : null}
              </div>
              {previewFile ? <FilePreviewDialog file={previewFile} onClose={closePreview} /> : null}
            </Section>
            {deleteAssetTarget ? (
              <ConfirmDialog
                title={t.remove}
                body={<span className="tnum">{deleteAssetTarget.fileName}</span>}
                confirmLabel={t.remove}
                cancelLabel={t.cancel}
                busy={fileBusy}
                onConfirm={() => {
                  const target = deleteAssetTarget;
                  setDeleteAssetTarget(null);
                  void removeAsset(target);
                }}
                onCancel={() => setDeleteAssetTarget(null)}
              />
            ) : null}

            <ApprovalsSection caseId={caseId ?? ''} orgId={orgId ?? ''} files={attachments.data ?? []} onChanged={refreshAll} />

            <RevisionSection caseId={caseId ?? ''} files={attachments.data ?? []} onChanged={refreshAll} />

            {can('tasks.read') ? <HandoffsSection caseId={caseId ?? ''} orgId={orgId ?? ''} onChanged={refreshAll} /> : null}

            <RevisionsSection caseId={caseId ?? ''} orgId={orgId ?? ''} count={detail.data.revisionCount} />

            <Section
              title={t.history}
              anchor="case-history"
              hint={t.activity}
              action={
                <label className="flex min-h-[44px] items-center gap-2 text-xs st-mute">
                  {t.history}
                  <Select
                    value={histFilter}
                    onChange={(e) => setHistFilter(e.target.value as 'all' | 'status' | 'production' | 'files')}
                    aria-label={t.history}
                    className="!min-h-[44px] !w-auto !py-1 text-xs"
                  >
                    <option value="all">{t.all}</option>
                    <option value="status">{t.status}</option>
                    <option value="production">{t.production}</option>
                    <option value="files">{t.files}</option>
                  </Select>
                </label>
              }
            >
              {events.loading && !events.data ? (
                <Skeleton lines={3} />
              ) : events.error && !events.data ? (
                <ErrorBox error={events.error} onRetry={events.refresh} />
              ) : (
                <>
                  {events.error ? (
                    <div className="mb-2"><ErrorBox error={events.error} onRetry={events.refresh} /></div>
                  ) : null}
                  {!events.data || events.data.length === 0 ? (
                    <Empty>{t.noHistory}</Empty>
                  ) : (
                    <CaseTimeline
                      items={events.data
                        .filter((e) => histFilter === 'all' || eventCategory(e.action) === histFilter)
                        .map((e) => ({
                          key: e.caseEventId,
                          title: (
                            <span className="break-words">
                              {e.detail ? `${eventLabel(e.action)} — ${e.detail}` : eventLabel(e.action)}
                            </span>
                          ),
                          meta: eventMeta(e),
                          tone: eventTone(e.action),
                        }))}
                    />
                  )}
                  {events.data && events.data.length > 0 &&
                  events.data.filter((e) => histFilter === 'all' || eventCategory(e.action) === histFilter).length === 0 ? (
                    <p className="tnum mt-2 text-xs st-faint">{t.noHistory}</p>
                  ) : null}
                </>
              )}
            </Section>

            <CasePrescriptionsPanel caseId={caseId ?? ''} orgId={orgId ?? ''} />

            <NotesSection caseId={caseId ?? ''} orgId={orgId ?? ''} files={attachments} onChanged={refreshAll} />
            {(can('messages.internal') || can('messages.customer')) ? (
              <CaseCollaborationCenter
                mode="lab"
                caseId={caseId ?? ''}
                orgId={orgId ?? ''}
                canWrite
                canInternal={can('messages.internal')}
                canClinicVisible={can('messages.customer')}
                canUpload={can('assets.upload')}
                canShare={can('assets.share')}
                onChanged={refreshAll}
              />
            ) : null}
          </div>
          {summaryPrimary || summaryNext ? (
            <div className="sticky bottom-[calc(6rem+env(safe-area-inset-bottom,0px))] z-20 mt-4 flex flex-wrap items-center justify-between gap-2 border-t border-[var(--border)] bg-[var(--surface)] px-3 py-3 shadow-[var(--shadow-2)] md:bottom-0 md:pb-[max(0.75rem,env(safe-area-inset-bottom))]">
              <p className="min-w-0 flex-1 text-sm" role="status">
                {summaryFixTarget ? (
                  <a href={`#${summaryFixTarget}`} className="font-semibold underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)] max-sm:inline-flex max-sm:min-h-[44px] max-sm:items-center">
                    {summaryNext ?? summaryPrimary?.label}
                  </a>
                ) : (
                  <span className="font-semibold">{summaryNext ?? summaryPrimary?.label}</span>
                )}
              </p>
              {summaryPrimary && (summaryPrimary.path === '/accept' ? can('orders.approve') : can('cases.update')) ? (
                <ModernButton disabled={busy || !!summaryTopBlocker} title={summaryTopBlocker ? findingText(summaryTopBlocker) : undefined} onClick={() => void act(summaryPrimary.path)}>
                  {summaryPrimary.label}
                </ModernButton>
              ) : null}
            </div>
          ) : null}
        </>
      ) : (
        <Empty title={t.errNotFound} action={<Link to={orgId ? `/org/${orgId}/cases` : '/gate'} className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] px-4 py-2 text-sm font-semibold hover:border-[var(--accent)]">{t.cases}</Link>}>{t.errNotFound}</Empty>
      )}
    </div>
  );
}

interface DraftLineEdit {
  itemId: string;
  tooth: string;
  shade: string;
  material: string;
  quantity: number;
}

function EditDraftForm({
  caseId,
  orgId,
  initial,
  initialLines,
  expectedRowVersion,
  onConflict,
  onDone,
}: {
  caseId: string;
  orgId: string;
  initial: CaseDetail;
  initialLines: CaseLine[];
  /** Read at save time so a refresh that happened while this form stayed open
   * still ships the newest token. */
  expectedRowVersion: () => string | null;
  /** A 409 is resolved by the page-level notice; the form (and every entry in
   * it) stays exactly as the user left it. */
  onConflict: () => void;
  onDone: () => void;
}) {
  const { t } = useLang();
  const [patientRef, setPatientRef] = useState(initial.patientRef);
  const [prio, setPrio] = useState(initial.priority);
  const [dueDate, setDueDate] = useState(initial.dueDate ?? '');
  const [notes, setNotes] = useState(initial.notes ?? '');
  const [formLines, setFormLines] = useState<DraftLineEdit[]>(() =>
    initialLines.map((l) => ({
      itemId: l.catalogItemId,
      tooth: l.tooth,
      shade: l.shade,
      material: l.material ?? '',
      quantity: l.quantity,
    })),
  );
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);
  const catalog = useApi<{ items: { itemId: string; code: string; name: string }[] }>(
    `/orgs/${orgId}/catalog/items?includeInactive=false&page=1&pageSize=200`,
  );

  function setLine(index: number, patch: Partial<DraftLineEdit>) {
    setFormLines((prev) => prev.map((l, i) => (i === index ? { ...l, ...patch } : l)));
  }

  async function save() {
    setBusy(true);
    setError(null);
    try {
      await api(`/cases/${caseId}/draft`, {
        method: 'PUT',
        body: JSON.stringify({
          dentistId: null,
          patientRef,
          priority: prio,
          dueDate: dueDate || null,
          notes: notes || null,
          expectedRowVersion: expectedRowVersion(),
          lines: formLines.map((l) => ({
            catalogItemId: l.itemId,
            tooth: l.tooth,
            shade: l.shade,
            material: l.material || null,
            quantity: Number(l.quantity),
            notes: null,
          })),
        }),
      });
      onDone();
    } catch (err) {
      if (isConflictError(err)) onConflict();
      else setError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Section title={t.edit} hint={t.newCase} anchor="case-edit">
      <div className="grid max-w-2xl gap-3">
        <div className="grid gap-3 md:grid-cols-2">
          <Field label={t.patientRef}>
            <TextInput value={patientRef} onChange={(e) => setPatientRef(e.target.value)} required maxLength={100} />
          </Field>
          <Field label={t.priority}>
            <Select value={prio} onChange={(e) => setPrio(e.target.value)}>
              <option value="Normal">{t.normal}</option>
              <option value="Rush">{t.rush}</option>
            </Select>
          </Field>
          <Field label={t.dueDate}>
            <DateInput  value={dueDate} onChange={(e) => setDueDate(e.target.value)} />
          </Field>
        </div>
        <Field label={t.note}>
          <TextInput value={notes} onChange={(e) => setNotes(e.target.value)} maxLength={2000} />
        </Field>
        <div className="flex flex-col gap-2">
          <span className="text-[0.8125rem] font-semibold">{t.caseLines}</span>
          {formLines.map((l, i) => (
            <div key={i} className="grid grid-cols-2 gap-2 md:grid-cols-6">
              <Select aria-label={t.catalogItem} value={l.itemId} onChange={(e) => setLine(i, { itemId: e.target.value })} required className="col-span-2">
                <option value="">—</option>
                {(catalog.data?.items ?? []).map((c) => (
                  <option key={c.itemId} value={c.itemId}>{c.code} · {c.name}</option>
                ))}
              </Select>
              <TextInput aria-label={t.tooth} value={l.tooth} onChange={(e) => setLine(i, { tooth: e.target.value })} required maxLength={2} dir="ltr" inputMode="numeric" className="tnum" />
              <TextInput aria-label={t.shade} value={l.shade} onChange={(e) => setLine(i, { shade: e.target.value })} required maxLength={50} dir="ltr" className="tnum" />
              <TextInput aria-label={t.material} value={l.material} onChange={(e) => setLine(i, { material: e.target.value })} maxLength={100} />
              <TextInput aria-label={t.quantity} type="number" min={1} max={32} dir="ltr" inputMode="numeric" value={l.quantity} onChange={(e) => setLine(i, { quantity: Number(e.target.value) })} className="tnum" />
            </div>
          ))}
        </div>
        <div className="flex gap-2">
          <Button disabled={busy} onClick={() => void save()}>{t.save}</Button>
        </div>
        {error ? <ErrorBox error={error} /> : null}
      </div>
    </Section>
  );
}

function AddTreatmentForm({
  orgId,
  caseId,
  defaultTooth,
  onClose,
  onSaved,
}: {
  orgId: string;
  caseId: string;
  defaultTooth: string;
  onClose: () => void;
  onSaved: () => void;
}) {
  const { t } = useLang();
  const catalog = useApi<{ items: { itemId: string; code: string; name: string }[] }>(
    `/orgs/${orgId}/catalog/items?includeInactive=false&page=1&pageSize=200`,
  );
  const [tooth, setTooth] = useState(defaultTooth);
  const [itemId, setItemId] = useState('');
  const [shade, setShade] = useState('');
  const [material, setMaterial] = useState('');
  const [quantity, setQuantity] = useState('1');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);

  async function submit() {
    setBusy(true);
    setError(null);
    try {
      await api(`/cases/${caseId}/lines`, {
        method: 'POST',
        body: JSON.stringify({
          catalogItemId: itemId,
          tooth: tooth.trim(),
          shade: shade.trim(),
          material: material.trim() || null,
          quantity: Number(quantity),
          notes: null,
        }),
      });
      onSaved();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog title={t.addTreatmentTitle} onClose={onClose}>
      <form
        className="flex flex-col gap-2.5"
        onSubmit={(e) => {
          e.preventDefault();
          void submit();
        }}
      >
        <Field label={t.tooth}>
          <TextInput value={tooth} onChange={(e) => setTooth(e.target.value)} required maxLength={2} inputMode="numeric" />
        </Field>
        <Field label={t.catalogItem}>
          <Select value={itemId} onChange={(e) => setItemId(e.target.value)} required>
            <option value="">—</option>
            {(catalog.data?.items ?? []).map((item) => (
              <option key={item.itemId} value={item.itemId}>
                {item.code} · {item.name}
              </option>
            ))}
          </Select>
        </Field>
        <div className="grid grid-cols-2 gap-2.5">
          <Field label={t.shade}>
            <TextInput value={shade} onChange={(e) => setShade(e.target.value)} required maxLength={50} />
          </Field>
          <Field label={t.quantity}>
            <TextInput
              type="number"
              min={1}
              value={quantity}
              onChange={(e) => setQuantity(e.target.value)}
              required
            />
          </Field>
        </div>
        <Field label={t.material}>
          <TextInput value={material} onChange={(e) => setMaterial(e.target.value)} maxLength={80} />
        </Field>
        {catalog.error ? <ErrorBox error={catalog.error} onRetry={catalog.refresh} /> : null}
        {error ? <ErrorBox error={error} /> : null}
        <div className="mt-1 flex justify-end gap-2">
          <SecondaryButton type="button" onClick={onClose}>
            {t.cancel}
          </SecondaryButton>
          <Button type="submit" disabled={busy || !itemId}>
            {busy ? t.loading : t.save}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}

// G09-S2 design approvals (REQ-DSN-01/03): decisions bind exact file versions,
// history is immutable, and the pin is explicit (approving never pins).
interface DesignApproval {
  approvalId: string;
  caseId: string;
  assetId: string;
  assetVersion: number;
  decision: string;
  reason: string;
  createdByMembershipId: string;
  createdAtUtc: string;
}

interface CaseApprovals {
  items: DesignApproval[];
  pinnedApprovalId: string | null;
}

function ApprovalsSection({ caseId, orgId, files, onChanged }: {
  caseId: string; orgId: string; files: CaseAsset[]; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  // G49: re-render formatted dates when the display timezone changes.
  useDisplayPrefs();
  const list = useApi<CaseApprovals>(`/cases/${caseId}/approvals`);
  const roster = useApi<RosterMember[]>(`/orgs/${orgId}/members`);
  const [assetId, setAssetId] = useState('');
  const [decision, setDecision] = useState('Approved');
  const [reason, setReason] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);

  const fileById = new Map(files.map((a) => [a.assetId, a]));
  const actorName = (id: string) =>
    roster.data?.find((m) => m.membershipId === id)?.userName ?? id.slice(0, 8);
  const fileLabel = (a: DesignApproval) => {
    const f = fileById.get(a.assetId);
    return f ? `v${a.assetVersion} — ${f.fileName}` : `v${a.assetVersion} — ${a.assetId.slice(0, 8)}`;
  };

  async function run(path: string, body?: unknown) {
    setBusy(true);
    setError(null);
    try {
      await api(`/cases/${caseId}${path}`, {
        method: 'POST',
        body: body === undefined ? undefined : JSON.stringify(body),
      });
      list.refresh();
      onChanged();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function approve(event: React.FormEvent) {
    event.preventDefault();
    if (!assetId || busy) return;
    setBusy(true);
    setError(null);
    try {
      await api(`/cases/${caseId}/approvals`, {
        method: 'POST',
        body: JSON.stringify({ assetId, decision, reason }),
      });
      setReason('');
      list.refresh();
      onChanged();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  const pinned = (list.data?.items ?? []).find((a) => a.approvalId === list.data?.pinnedApprovalId);

  return (
    <Section title={t.designApprovals} anchor="case-approvals" hint={t.approveDesign}>
      {error ? <div className="mb-2"><ErrorBox error={error} /></div> : null}
      {pinned ? (
        <div className="mb-3 flex min-h-[44px] flex-wrap items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] border-s-[3px] border-s-[var(--accent)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
          <span className="min-w-0 grow basis-56">
            <span className="mb-1 block text-xs font-semibold st-faint">{t.pinnedApproval}</span>
            <span className="tnum block break-words">
              {pinned.decision === 'Approved' ? t.approved : t.rejected} · {fileLabel(pinned)}
            </span>
            <span className="block break-words text-xs st-faint">
              {actorName(pinned.createdByMembershipId)} · {formatDateTime(pinned.createdAtUtc, lang)}
            </span>
          </span>
          <SecondaryButton disabled={busy} onClick={() => void run('/approvals/unpin')}>
            {t.unpin}
          </SecondaryButton>
        </div>
      ) : null}
      <form onSubmit={(e) => void approve(e)} className="mb-3 grid gap-2 md:grid-cols-3">
        <Field label={t.files}>
          <Select value={assetId} onChange={(e) => setAssetId(e.target.value)} aria-label={t.files} disabled={busy}>
            <option value="">{t.attachFile}</option>
            {files.map((a) => {
              const approved = list.data?.items.some(
                (x) => x.decision === 'Approved' && x.assetId === a.assetId && x.assetVersion === (a.version ?? 1),
              ) ?? false;
              return (
                <option key={a.assetId} value={a.assetId}>
                  v{a.version ?? 1} — {a.fileName}{approved ? ` · ${t.approved}` : ''}
                </option>
              );
            })}
          </Select>
        </Field>
        <Field label={t.approvalDecision}>
          <Select value={decision} onChange={(e) => setDecision(e.target.value)} aria-label={t.approvalDecision} disabled={busy}>
            <option value="Approved">{t.approved}</option>
            <option value="Rejected">{t.rejected}</option>
          </Select>
        </Field>
        <Field label={t.approvalReason}>
          <TextInput
            value={reason}
            onChange={(e) => setReason(e.target.value)}
            aria-label={t.approvalReason}
            disabled={busy}
            placeholder={t.approvalReason}
          />
        </Field>
        <div className="md:col-span-3">
          <Button type="submit" disabled={busy || !assetId || reason.trim().length < 3}>{t.approveDesign}</Button>
          {assetId && reason.length > 0 && reason.trim().length < 3 ? (
            <p className="mt-1 text-xs st-faint">{t.reasonTooShort}</p>
          ) : null}
        </div>
      </form>
      {list.loading ? (
        <Skeleton lines={2} />
      ) : list.error ? (
        <ErrorBox error={list.error} onRetry={list.refresh} />
      ) : !list.data || list.data.items.length === 0 ? (
        <Empty>{t.noApprovals}</Empty>
      ) : (
        <ul className="flex flex-col gap-2">
          {list.data.items.map((a) => (
            <li key={a.approvalId} className="flex min-h-[44px] flex-wrap items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm transition-colors hover:border-[var(--border-strong)]">
              <span className="min-w-0 grow basis-56">
                <span className="flex flex-wrap items-center gap-2">
                  <Pill tone={a.decision === 'Approved' ? 'ok' : 'err'}>
                    {a.decision === 'Approved' ? t.approved : t.rejected}
                  </Pill>
                  {a.approvalId === list.data?.pinnedApprovalId ? <Pill tone="info">{t.pinnedApproval}</Pill> : null}
                </span>
                <span className="tnum mt-1 block break-words">{fileLabel(a)}</span>
                <span className="mt-0.5 block break-words text-xs st-faint">
                  {a.reason} · {actorName(a.createdByMembershipId)} · {formatDateTime(a.createdAtUtc, lang)}
                </span>
              </span>
              {a.approvalId === list.data?.pinnedApprovalId ? null : (
                <SecondaryButton disabled={busy} onClick={() => void run('/approvals/pin', { approvalId: a.approvalId })}>
                  {t.pin}
                </SecondaryButton>
              )}
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

// G09-S3 revision requests: version-anchored review text with an explicit
// lifecycle (Open → Resolved | Rejected, terminal, no reopen). Closing collects
// the rationale through the shared ReasonDialog (no window.prompt).
interface DesignRevisionRequest {
  requestId: string;
  caseId: string;
  assetId: string;
  assetVersion: number;
  body: string;
  status: string;
  resolutionNote?: string | null;
  createdByMembershipId: string;
  createdAtUtc: string;
}

function RevisionSection({ caseId, files, onChanged }: {
  caseId: string; files: CaseAsset[]; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  useDisplayPrefs();
  const list = useApi<DesignRevisionRequest[]>(`/cases/${caseId}/revision-requests`);
  const [assetId, setAssetId] = useState('');
  const [body, setBody] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [closing, setClosing] = useState<{ id: string; kind: 'resolve' | 'reject' } | null>(null);
  const [note, setNote] = useState('');

  const fileById = new Map(files.map((a) => [a.assetId, a]));
  const fileLabel = (r: DesignRevisionRequest) => {
    const f = fileById.get(r.assetId);
    return f ? `v${r.assetVersion} — ${f.fileName}` : `v${r.assetVersion} — ${r.assetId.slice(0, 8)}`;
  };
  // A resolve/reject acts on the request's bound version: warn when the file
  // has since moved on, so nobody closes review against stale geometry.
  const fileIsNewer = (assetId: string, boundVersion: number) => {
    const f = fileById.get(assetId);
    return !!f && (f.version ?? 1) > boundVersion;
  };
  const statusLabel = (s: string) =>
    s === 'Resolved' ? t.reqResolved : s === 'Rejected' ? t.reqRejected : t.reqOpen;

  async function create(event: React.FormEvent) {
    event.preventDefault();
    if (!assetId || busy) return;
    setBusy(true);
    setError(null);
    try {
      await api(`/cases/${caseId}/revision-requests`, {
        method: 'POST',
        body: JSON.stringify({ assetId, body }),
      });
      setBody('');
      list.refresh();
      onChanged();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function close() {
    if (!closing || busy) return;
    const target = closing;
    // Keep the dialog text on failure so the operator can retry without
    // retyping; close only after a confirmed save.
    const noteText = note.trim();
    setBusy(true);
    setError(null);
    try {
      await api(`/cases/${caseId}/revision-requests/${target.id}/${target.kind}`, {
        method: 'POST',
        body: JSON.stringify({ resolutionNote: noteText }),
      });
      setNote('');
      setClosing(null);
      list.refresh();
      onChanged();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Section title={t.reviewRequests} anchor="case-reviews" hint={t.requestRevision}>
      {error ? <div className="mb-2"><ErrorBox error={error} /></div> : null}
      <form onSubmit={(e) => void create(e)} className="mb-3 grid gap-2 md:grid-cols-2">
        <Field label={t.files}>
          <Select value={assetId} onChange={(e) => setAssetId(e.target.value)} aria-label={t.files} disabled={busy}>
            <option value="">{t.attachFile}</option>
            {files.map((a) => (
              <option key={a.assetId} value={a.assetId}>
                v{a.version ?? 1} — {a.fileName}
              </option>
            ))}
          </Select>
        </Field>
        <Field label={t.revisionText}>
          <TextInput
            value={body}
            onChange={(e) => setBody(e.target.value)}
            aria-label={t.revisionText}
            disabled={busy}
            placeholder={t.revisionText}
            maxLength={2000}
          />
        </Field>
        <div className="md:col-span-2">
          <Button type="submit" disabled={busy || !assetId}>{t.requestRevision}</Button>
        </div>
      </form>
      {list.loading ? (
        <Skeleton lines={2} />
      ) : list.error ? (
        <ErrorBox error={list.error} onRetry={list.refresh} />
      ) : !list.data || list.data.length === 0 ? (
        <Empty>{t.noRequests}</Empty>
      ) : (
        <ul className="flex flex-col gap-2">
          {list.data.map((r) => (
            <li key={r.requestId} className="flex min-h-[44px] flex-wrap items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm transition-colors hover:border-[var(--border-strong)]">
              <span className="min-w-0 grow basis-56">
                <span className="flex flex-wrap items-center gap-2">
                  <Pill tone={r.status === 'Open' ? 'warn' : r.status === 'Resolved' ? 'ok' : 'err'}>
                    {statusLabel(r.status)}
                  </Pill>
                </span>
                <span className="tnum mt-1 block break-words">{fileLabel(r)}</span>
                <span className="mt-0.5 block whitespace-pre-wrap break-words text-xs">{r.body}</span>
                {r.status === 'Open' && fileIsNewer(r.assetId, r.assetVersion) ? (
                  <span className="mt-0.5 block break-words text-xs st-warn">{t.newerVersionAvailable}</span>
                ) : null}
                <span className="mt-0.5 block break-words text-xs st-faint">
                  {r.status === 'Open' ? formatDateTime(r.createdAtUtc, lang)
                    : `${statusLabel(r.status)}: ${r.resolutionNote ?? ''} · ${formatDateTime(r.createdAtUtc, lang)}`}
                </span>
              </span>
              {r.status === 'Open' ? (
                <span className="flex flex-wrap items-center gap-2">
                  <SecondaryButton disabled={busy} onClick={() => { setNote(''); setClosing({ id: r.requestId, kind: 'resolve' }); }}>
                    {t.resolve}
                  </SecondaryButton>
                  <SecondaryButton disabled={busy} onClick={() => { setNote(''); setClosing({ id: r.requestId, kind: 'reject' }); }}>
                    {t.reject}
                  </SecondaryButton>
                </span>
              ) : null}
            </li>
          ))}
        </ul>
      )}
      {closing ? (
        <ReasonDialog
          title={closing.kind === 'resolve' ? t.resolve : t.reject}
          reasonLabel={t.resolutionNote}
          tooShortLabel={t.reasonTooShort}
          reason={note}
          onReasonChange={setNote}
          confirmLabel={closing.kind === 'resolve' ? t.resolve : t.reject}
          cancelLabel={t.cancel}
          busy={busy}
          onConfirm={() => void close()}
          onCancel={() => setClosing(null)}
        />
      ) : null}
    </Section>
  );
}

// G45: revision history renders who changed what and why (actor + reason +
// parsed field diffs from the server-shaped {field:{from,to}} JSON). Corrupt
// diff payloads render as title-only rather than breaking the section.
function RevisionsSection({ caseId, orgId, count }: { caseId: string; orgId: string; count: number }) {
  const { t, lang } = useLang();
  useDisplayPrefs();
  const revisions = useApi<Revision[]>(`/cases/${caseId}/revisions`);
  // Case-level Revise bumps `count` (revisionCount) without remounting this
  // section now that the detail gate is stale-while-revalidate: refetch the
  // list explicitly instead of relying on the old unmount/remount cycle.
  const firstLoad = useRef(true);
  useEffect(() => {
    if (firstLoad.current) { firstLoad.current = false; return; }
    revisions.refresh();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [count]);
  const roster = useApi<RosterMember[]>(`/orgs/${orgId}/members`);
  const [openId, setOpenId] = useState<string | null>(null);
  const [fromId, setFromId] = useState('');
  const [toId, setToId] = useState('');

  const actorName = (id: string) =>
    roster.data?.find((m) => m.membershipId === id)?.userName ?? id.slice(0, 8);

  const fieldLabel = (field: string) =>
    field === 'notes' ? t.note : field === 'dueDate' ? t.dueDate
      : field === 'priority' ? t.priority : field === 'dentistId' ? t.dentists
        : field === 'lines' ? t.caseLines : field === 'patientRef' ? t.patientRef : field;

  function diffValueText(value: unknown): string {
    if (value === null || value === undefined || value === '') return '—';
    if (Array.isArray(value)) {
      if (value.length === 0) return '—';
      return value.map((entry) => {
        if (entry && typeof entry === 'object') {
          const row = entry as Record<string, unknown>;
          const label = row.description ?? row.name ?? row.itemName ?? row.catalogName ?? row.tooth;
          const shade = row.shade ? ` ${String(row.shade)}` : '';
          const tooth = row.tooth && label !== row.tooth ? ` ${String(row.tooth)}` : '';
          const qty = row.quantity != null ? ` ×${String(row.quantity)}` : '';
          return `${label ?? t.caseLines}${tooth}${shade}${qty}`;
        }
        return String(entry);
      }).join('; ');
    }
    if (typeof value === 'object') {
      return Object.entries(value as Record<string, unknown>)
        .filter(([, v]) => v !== null && v !== undefined && v !== '')
        .map(([k, v]) => `${fieldLabel(k)}: ${diffValueText(v)}`)
        .join(', ') || '—';
    }
    return String(value);
  }

  function parseDiff(raw: string): [string, string, string][] {
    try {
      const parsed = JSON.parse(raw) as Record<string, { from?: unknown; to?: unknown }>;
      if (!parsed || typeof parsed !== 'object') return [];
      return Object.entries(parsed).map(([field, change]) => [
        field,
        diffValueText(change?.from),
        diffValueText(change?.to),
      ]);
    } catch {
      return [];
    }
  }

  // G45-F: version comparison across revisions. Each revision stores only its
  // own step diff, so comparing rA→rB chains the step diffs in range: the net
  // `from` is the first seen, the net `to` the last seen per field. Purely
  // client-side over the already-fetched list — no new endpoint.
  function compareRange(sorted: Revision[], from: string, to: string): [string, string, string][] | null {
    const fromIdx = sorted.findIndex((r) => r.caseRevisionId === from);
    const toIdx = sorted.findIndex((r) => r.caseRevisionId === to);
    if (fromIdx < 0 || toIdx < 0 || fromIdx >= toIdx) return null;
    const net = new Map<string, [string, string]>();
    for (let i = fromIdx; i <= toIdx; i++) {
      for (const [field, fromVal, toVal] of parseDiff(sorted[i].diffJson)) {
        const prev = net.get(field);
        net.set(field, [prev ? prev[0] : fromVal, toVal]);
      }
    }
    return [...net.entries()].map(([field, [fromVal, toVal]]) => [field, fromVal, toVal]);
  }

  return (
    <Section title={t.revisions} anchor="case-revisions" hint={`${count}`}>
      {revisions.loading ? (
        <Skeleton lines={2} />
      ) : revisions.error ? (
        <ErrorBox error={revisions.error} onRetry={revisions.refresh} />
      ) : !revisions.data || revisions.data.length === 0 ? (
        <Empty>{t.noRevisions}</Empty>
      ) : (
        <>
        <ul className="flex flex-col gap-1.5">
          {revisions.data.map((r) => {
            const diffs = parseDiff(r.diffJson);
            const open = openId === r.caseRevisionId;
            return (
              <li key={r.caseRevisionId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
                <button
                  type="button"
                  onClick={() => setOpenId(open ? null : r.caseRevisionId)}
                  aria-expanded={open}
                  className="tnum flex min-h-[44px] w-full items-center justify-between gap-2 text-start"
                >
                  <span className="min-w-0">
                    <span className="block break-words font-semibold">r{r.revisionNumber} — {r.reason}</span>
                    <span className="tnum block break-words text-xs st-faint">
                      {t.changedBy}: {actorName(r.changedByMembershipId)} · {formatDateTime(r.createdAtUtc, lang)}
                    </span>
                  </span>
                  <span aria-hidden className="shrink-0 st-faint">{open ? '▾' : '▸'}</span>
                </button>
                {open ? (
                  diffs.length === 0 ? (
                    <p className="tnum mt-1 text-xs st-faint">{t.revisionNoChanges}</p>
                  ) : (
                    <ul className="mt-1.5 flex flex-col gap-1 border-t border-[var(--border)] pt-1.5">
                      {diffs.map(([field, from, to]) => (
                        <li key={field} className="tnum flex flex-wrap items-center gap-x-2 gap-y-0.5 text-xs">
                          <span className="font-semibold">{fieldLabel(field)}:</span>
                          <span className="min-w-0 break-words st-faint">{from}</span>
                          <span className="shrink-0 st-faint"><FwdArrow /></span>
                          <span className="min-w-0 break-words">{to}</span>
                        </li>
                      ))}
                    </ul>
                  )
                ) : null}
              </li>
            );
          })}
        </ul>
        {(() => {
          if ((revisions.data ?? []).length < 2) return null;
          const sorted = [...(revisions.data ?? [])].sort((a, b) => a.revisionNumber - b.revisionNumber);
          const from = fromId || sorted[0].caseRevisionId;
          const to = toId || sorted[sorted.length - 1].caseRevisionId;
          const merged = compareRange(sorted, from, to);
          return (
            <div className="mt-3 border-t border-[var(--border)] pt-2.5">
              <p className="mb-2 text-[0.8125rem] font-semibold">{t.compareVersions}</p>
              <div className="mb-2 grid gap-2 sm:grid-cols-2">
                <Field label={t.compareFrom}>
                  <Select value={from} onChange={(e) => setFromId(e.target.value)} aria-label={t.compareFrom}>
                    {sorted.map((r) => (
                      <option key={r.caseRevisionId} value={r.caseRevisionId}>
                        r{r.revisionNumber} — {r.reason}
                      </option>
                    ))}
                  </Select>
                </Field>
                <Field label={t.compareTo}>
                  <Select value={to} onChange={(e) => setToId(e.target.value)} aria-label={t.compareTo}>
                    {sorted.map((r) => (
                      <option key={r.caseRevisionId} value={r.caseRevisionId}>
                        r{r.revisionNumber} — {r.reason}
                      </option>
                    ))}
                  </Select>
                </Field>
              </div>
              {merged === null ? (
                <p className="text-xs st-mute">{t.compareRangeHint}</p>
              ) : merged.length === 0 ? (
                <p className="tnum text-xs st-faint">{t.revisionNoChanges}</p>
              ) : (
                <ul className="flex flex-col gap-1">
                  {merged.map(([field, fromVal, toVal]) => (
                    <li key={field} className="tnum flex flex-wrap items-center gap-x-2 gap-y-0.5 rounded-[var(--r-sm)] bg-[var(--surface)] px-2 py-1.5 text-xs">
                      <span className="font-semibold">{fieldLabel(field)}:</span>
                      <span className="min-w-0 break-words st-faint">{fromVal}</span>
                      <span className="shrink-0 st-faint"><FwdArrow /></span>
                      <span className="min-w-0 break-words">{toVal}</span>
                    </li>
                  ))}
                </ul>
              )}
            </div>
          );
        })()}
        </>
      )}
    </Section>
  );
}

function NotesSection({ caseId, orgId, files, onChanged }: {
  caseId: string;
  orgId: string;
  files: ReturnType<typeof useApi<CaseAsset[]>>;
  onChanged: () => void;
}) {
  const { t, lang } = useLang();
  // G49: re-render formatted dates when the display timezone changes.
  useDisplayPrefs();
  const [body, setBody] = useState('');
  const [kind, setKind] = useState('Message');
  const [replyTo, setReplyTo] = useState<string | null>(null);
  const [attachmentId, setAttachmentId] = useState('');
  const [busy, setBusy] = useState(false);
  const [submitError, setSubmitError] = useState<unknown>(null);
  const notes = useApi<CaseNote[]>(`/cases/${caseId}/notes`);
  // Author names resolve through the roster; without users.read the section
  // still renders (server enforces) with a short-id fallback — same pattern
  // as production task rows. Staff identities never leave this surface: the
  // portal only ever sees Message-kind bodies as mine/laboratory.
  const roster = useApi<{ membershipId: string; userName: string }[]>(`/orgs/${orgId}/members`);
  const authorName = (id?: string | null) =>
    roster.data?.find((m) => m.membershipId === id)?.userName ?? (id ? id.slice(0, 8) : '—');

  const byId = new Map((notes.data ?? []).map((n) => [n.caseNoteId, n]));
  const fileById = new Map((files.data ?? []).map((a) => [a.assetId, a]));

  async function onSubmit(event: React.FormEvent) {
    event.preventDefault();
    const text = body.trim();
    if (!text || busy || text.length > 2000) return;
    if (kind !== 'Message' && kind !== 'Decision' && kind !== 'Approval') return;
    setBusy(true);
    setSubmitError(null);
    try {
      await api(`/cases/${caseId}/notes`, {
        method: 'POST',
        body: JSON.stringify({
          body: text,
          kind,
          replyToNoteId: replyTo,
          attachmentAssetId: attachmentId || null,
        }),
      });
      setBody('');
      setKind('Message');
      setReplyTo(null);
      setAttachmentId('');
      notes.refresh();
      onChanged();
    } catch (err) {
      setSubmitError(err);
    } finally {
      setBusy(false);
    }
  }

  const kindLabel = (k: string) =>
    k === 'Decision' ? t.kindDecision : k === 'Approval' ? t.kindApproval : t.kindMessage;

  return (
    <Section title={t.notes} anchor="case-notes" hint={notes.data ? `${notes.data.length}` : undefined}>
      <form onSubmit={(e) => void onSubmit(e)} className="mb-3 flex flex-col gap-2">
        <div className="flex flex-col gap-2 sm:flex-row">
          <label className="block sm:w-40">
            <span className="mb-1.5 block text-[0.8125rem] font-semibold">{t.noteKind}</span>
            <Select value={kind} onChange={(e) => setKind(e.target.value)}>
              <option value="Message">{t.kindMessage}</option>
              <option value="Decision">{t.kindDecision}</option>
              <option value="Approval">{t.kindApproval}</option>
            </Select>
          </label>
          <label className="block flex-1">
            <span className="mb-1.5 block text-[0.8125rem] font-semibold">{t.attachFile}</span>
            <Select value={attachmentId} onChange={(e) => setAttachmentId(e.target.value)}>
              <option value="">{t.noAttachment}</option>
              {(files.data ?? []).map((a) => (
                <option key={a.assetId} value={a.assetId}>{a.fileName}</option>
              ))}
            </Select>
          </label>
        </div>
        {replyTo && byId.get(replyTo) ? (
          <p className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1 text-xs st-mute">
            {t.replyTo}: {byId.get(replyTo)!.body.slice(0, 80)}
            <button type="button" onClick={() => setReplyTo(null)} className="ms-1 inline-flex min-h-[44px] items-center px-1 align-middle underline underline-offset-4">
              {t.cancel}
            </button>
          </p>
        ) : null}
        <div className="flex flex-col gap-2 sm:flex-row">
          <TextInput
            value={body}
            onChange={(e) => setBody(e.target.value)}
            placeholder={t.notePlaceholder}
            maxLength={2000}
            aria-label={t.addNote}
            className="flex-1"
          />
          <Button type="submit" disabled={busy || body.trim().length === 0}>
            {busy ? t.loading : t.addNote}
          </Button>
        </div>
      </form>
      {submitError ? <div className="mb-2"><ErrorBox error={submitError} /></div> : null}
      {notes.loading ? (
        <Skeleton lines={2} />
      ) : notes.error ? (
        <ErrorBox error={notes.error} onRetry={notes.refresh} />
      ) : !notes.data || notes.data.length === 0 ? (
        <Empty>{t.noNotes}</Empty>
      ) : (
        <ul className="flex flex-col gap-2">
          {notes.data.map((n) => {
            const parent = n.replyToNoteId ? byId.get(n.replyToNoteId) : undefined;
            const file = n.attachmentAssetId ? fileById.get(n.attachmentAssetId) : undefined;
            return (
              <li
                key={n.caseNoteId}
                className={`rounded-[var(--r-md)] border border-[var(--border)] border-s-[3px] bg-[var(--surface)] px-3 py-2 text-sm ${
                  n.kind === 'Approval' ? 'border-s-[var(--ok)]' : n.kind === 'Decision' ? 'border-s-[var(--craft)]' : 'border-s-[var(--info)]'
                } ${n.replyToNoteId ? 'ms-4' : ''}`}
              >
                <span className="mb-1 flex flex-wrap items-center gap-1.5">
                  <Pill tone={n.kind === 'Approval' ? 'ok' : n.kind === 'Decision' ? 'craft' : 'mute'}>
                    {kindLabel(n.kind ?? 'Message')}
                  </Pill>
                  <span className={`text-xs ${n.kind === 'Message' ? 'st-info' : 'st-faint'}`}>
                    {n.kind === 'Message' ? t.sharedWithClinic : t.internalOnly}
                  </span>
                  {parent ? (
                    <span className="tnum block w-full truncate text-xs st-faint">
                      {t.replyTo}: {parent.body.slice(0, 80)}
                    </span>
                  ) : null}
                </span>
                <p className="whitespace-pre-wrap break-words">{n.body}</p>
                {file ? (
                  <p className="tnum mt-1 break-all text-xs st-faint">📎 {file.fileName}</p>
                ) : n.attachmentAssetId ? (
                  <p className="tnum mt-1 break-all text-xs st-faint">📎 {n.attachmentAssetId.slice(0, 8)}</p>
                ) : null}
                <span className="tnum mt-1 flex flex-wrap items-center justify-between gap-2 text-xs st-faint">
                  <span className="min-w-0 break-words">{authorName(n.authorMembershipId)} · {formatDateTime(n.createdAtUtc, lang)}</span>
                  <button
                    type="button"
                    onClick={() => setReplyTo(n.caseNoteId)}
                    className="inline-flex min-h-[44px] min-w-[44px] items-center justify-center px-2 underline underline-offset-4"
                  >
                    {t.reply}
                  </button>
                </span>
              </li>
            );
          })}
        </ul>
      )}
    </Section>
  );
}

interface ProdTask {
  taskId: string;
  caseId: string;
  kind: string;
  sourceInspectionId?: string | null;
  title: string;
  notes?: string | null;
  status: string;
  priority: string;
  parentTaskId?: string | null;
  assignedMembershipId?: string | null;
  requiredSkillId?: string | null;
  dueDate?: string | null;
  statusNote?: string | null;
  createdAtUtc: string;
  startedAtUtc?: string | null;
  completedAtUtc?: string | null;
  /* Base64 concurrency token; present only when the read model exposes it. */
  rowVersion?: string | null;
}

interface Inspection {
  inspectionId: string;
  caseId: string;
  taskId?: string | null;
  verdict: string;
  reason?: string | null;
  inspectorMembershipId: string;
  createdAtUtc: string;
}

interface RosterMember {
  membershipId: string;
  userName: string;
}

interface FinanceInvoiceLine {
  invoiceLineId: string;
  caseLineId?: string | null;
  description: string;
  quantity: number;
  unitPrice: number;
  lineTotal: number;
}

interface FinancePayment {
  paymentId: string;
  amount: number;
  currency: string;
  method?: string | null;
  reference?: string | null;
  createdAtUtc: string;
}

interface FinanceInvoice {
  invoiceId: string;
  invoiceNumber: string;
  currency: string;
  subtotal: number;
  discountAmount: number;
  total: number;
  paidAmount: number;
  balance: number;
  status: string;
  issuedAtUtc?: string | null;
  dueDate?: string | null;
  cancelReason?: string | null;
  lines: FinanceInvoiceLine[];
  payments: FinancePayment[];
}

function ShipmentSection({ caseId, orgId, caseStatus, onChanged }: { caseId: string; orgId: string; caseStatus?: string; onChanged: () => void }) {
  const { t } = useLang();
  const permissions = usePermissions(orgId);
  const can = permissions.can;
  const canDispatch = can('shipping.dispatch');
  const canConfirm = can('shipping.confirm');
  const mutation = useMutation();
  const list = useApi<{ shipmentId: string; shipmentNumber: string; status: string; method?: string | null; trackingRef?: string | null; receiverName?: string | null }[]>(
    `/orgs/${orgId}/cases/${caseId}/shipments`,
  );
  const [action, setAction] = useState<{ kind: string; shipment: { shipmentId: string; shipmentNumber: string } } | null>(null);
  const canShip = caseStatus === 'Completed' && canDispatch;
  const [liveNotice, setLiveNotice] = useState<string | null>(null);
  const [createError, setCreateError] = useState<unknown>(null);
  const firstRowRef = useRef<HTMLLIElement | null>(null);

  function refresh() {
    list.refresh();
    onChanged();
  }

  // A duplicate create (a live shipment already exists) is not an error: refresh
  // into the live row and announce it. Any other 409 is a real blocker (for
  // example a missing approved quality release) and must state the server's
  // reason inline — never success styling.
  async function createShipment() {
    setLiveNotice(null);
    setCreateError(null);
    mutation.clearError();
    try {
      await api(`/orgs/${orgId}/shipments`, { method: 'POST', body: JSON.stringify({ caseId }) });
      refresh();
      setLiveNotice(t.shipmentRefreshed);
    } catch (err) {
      if (err instanceof ApiError && err.problem.code === 'conflict') {
        const detail = err.problem.detail ?? '';
        let live: { status: string }[] = [];
        try {
          live = await api(`/orgs/${orgId}/cases/${caseId}/shipments`);
        } catch {
          // Fall through to the authored conflict reason.
        }
        // The release gate is checked before the live-shipment gate: a live row
        // must not mask a blocked dispatch and re-create the false success.
        // Only an authored duplicate (or a detail-less response with a live row)
        // may use the duplicate copy; every other conflict is a real blocker.
        const duplicateByDetail = /live shipment/i.test(detail);
        const duplicateByList = detail.length === 0
          && live.some((s) => s.status === 'Draft' || s.status === 'Ready' || s.status === 'HandedOver');
        if (duplicateByDetail || duplicateByList) {
          refresh();
          setLiveNotice(t.shipmentLiveExists);
          return;
        }
        setCreateError(err);
        return;
      }
      await mutation.run(() => { throw err; });
    }
  }

  useEffect(() => {
    if (liveNotice) firstRowRef.current?.focus();
  }, [liveNotice]);

  // Another tab already delivered: pull the authoritative row so the panel stops
  // offering delivery and shows the recorded receiver/proof.
  useEffect(() => {
    if (mutation.error instanceof ApiError && /already delivered|delivered concurrently/i.test(mutation.error.problem.detail ?? '')) {
      list.refresh();
      onChanged();
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [mutation.error]);

  function runTransition(path: string, body?: unknown) {
    // A prior create/duplicate banner is history once the shipment moves on.
    setLiveNotice(null);
    setCreateError(null);
    const id = action!.shipment.shipmentId;
    return mutation
      .run(() => api(`/shipments/${id}${path}`, { method: 'POST', body: body ? JSON.stringify(body) : undefined }), refresh)
      .then((ok) => {
        if (ok) setAction(null);
      });
  }

  return (
    <Section title={t.shipments} anchor="case-shipments" hint={t.shipmentsHint}>
      {mutation.error ? (
        <div className="mb-2">
          <ServerProblemNotice
            error={mutation.error}
            fallback={
              mutation.error instanceof ApiError && /tracking reference/i.test(mutation.error.problem.detail ?? '')
                ? t.trackingRefInvalid
                : undefined
            }
          />
        </div>
      ) : null}
      {createError ? (
        <div className="mb-2">
          <ServerProblemNotice
            error={createError}
            fallback={
              createError instanceof ApiError && /quality release/i.test(createError.problem.detail ?? '')
                ? t.shipmentNeedsRelease
                : undefined
            }
          />
        </div>
      ) : null}
      {liveNotice ? <p role="status" className="mb-2 text-xs font-medium st-ok">{liveNotice}</p> : null}
      {list.loading ? (
        <Skeleton lines={2} />
      ) : list.error ? (
        <ErrorBox error={list.error} onRetry={list.refresh} />
      ) : (
        <>
          {!list.data || list.data.length === 0 ? (
            <Empty>{t.noShipments}</Empty>
          ) : (
            <ul className="flex flex-col gap-1.5">
              {list.data.map((s, i) => (
                <li
                  key={s.shipmentId}
                  ref={i === 0 ? firstRowRef : undefined}
                  tabIndex={-1}
                  className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm transition-colors outline-none hover:border-[var(--border-strong)] focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
                  <span className="min-w-0 grow basis-56">
                    <span className="tnum block break-words font-semibold" dir="ltr">
                      {s.shipmentNumber}
                    </span>
                    <Pill tone={shipmentTone(s.status)}><StatusText code={s.status} /></Pill>
                    {s.trackingRef ? <span className="tnum block text-xs st-faint" dir="ltr">{s.trackingRef}</span> : null}
                    {s.receiverName ? <span className="block text-xs st-faint">{s.receiverName}</span> : null}
                  </span>
                  <span className="flex flex-wrap gap-1.5">
                    {s.status === 'Draft' && canDispatch ? (
                      <SecondaryButton disabled={mutation.busy} onClick={() => setAction({ kind: 'ready', shipment: s })}>{t.markReady}</SecondaryButton>
                    ) : null}
                    {s.status === 'Ready' && canDispatch ? (
                      <SecondaryButton disabled={mutation.busy} onClick={() => setAction({ kind: 'handover', shipment: s })}>{t.handOver}</SecondaryButton>
                    ) : null}
                    {s.status === 'HandedOver' || s.status === 'Failed' ? (
                      <>
                        {s.status === 'HandedOver' && canConfirm ? (
                          <>
                            <SecondaryButton disabled={mutation.busy} onClick={() => setAction({ kind: 'deliver', shipment: s })}>{t.markDelivered}</SecondaryButton>
                            <SecondaryButton disabled={mutation.busy} onClick={() => setAction({ kind: 'fail', shipment: s })}>{t.markFailed}</SecondaryButton>
                          </>
                        ) : null}
                        {s.status === 'Failed' && canConfirm ? <SecondaryButton disabled={mutation.busy} onClick={() => setAction({ kind: 'return', shipment: s })}>{t.markReturned}</SecondaryButton> : null}
                      </>
                    ) : null}
                  </span>
                </li>
              ))}
            </ul>
          )}
          <div className="mt-2 flex flex-wrap items-center gap-2">
            {canShip ? (
              <Button
                disabled={mutation.busy}
                onClick={() => void createShipment()}
              >
                {t.newShipment}
              </Button>
            ) : (
              <p className="text-xs st-faint">{t.caseMustComplete}</p>
            )}
            <Link
              className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border)] px-2 text-xs font-semibold"
              to={`/org/${orgId}/shipments`}
            >
              {t.shipments}
            </Link>
          </div>
        </>
      )}
      {action?.kind === 'ready' ? (
        <ConfirmDialog
          title={t.markReady}
          body={<span className="tnum">{action.shipment.shipmentNumber}</span>}
          confirmLabel={t.markReady}
          cancelLabel={t.cancel}
          danger={false}
          busy={mutation.busy}
          onConfirm={() => void runTransition('/ready')}
          onCancel={() => setAction(null)}
        />
      ) : null}
      {action?.kind === 'handover' ? (
        <HandoverDialog
          shipmentNumber={action.shipment.shipmentNumber}
          busy={mutation.busy}
          onConfirm={(method, trackingRef) => void runTransition('/handover', { method, trackingRef: trackingRef || null })}
          onCancel={() => setAction(null)}
        />
      ) : null}
      {action?.kind === 'deliver' ? (
        <DeliverDialog
          shipmentNumber={action.shipment.shipmentNumber}
          busy={mutation.busy}
          onConfirm={(receiverName, proofNote) => void runTransition('/deliver', { receiverName, proofNote: proofNote || null })}
          onCancel={() => setAction(null)}
        />
      ) : null}
      {action?.kind === 'fail' ? (
        <FailReturnDialog
          title={t.markFailed}
          reasonLabel={t.failureReason}
          confirmLabel={t.markFailed}
          busy={mutation.busy}
          onConfirm={(reason) => void runTransition('/fail', { reason })}
          onCancel={() => setAction(null)}
        />
      ) : null}
      {action?.kind === 'return' ? (
        <FailReturnDialog
          title={t.markReturned}
          reasonLabel={t.returnReason}
          confirmLabel={t.markReturned}
          busy={mutation.busy}
          onConfirm={(reason) => void runTransition('/return', { reason })}
          onCancel={() => setAction(null)}
        />
      ) : null}
    </Section>
  );
}

function FeedbackSection({ caseId, onChanged }: { caseId: string; onChanged: () => void }) {
  const { t, lang } = useLang();
  // Re-render localized dates when the display timezone changes.
  useDisplayPrefs();
  const mutation = useMutation();
  const list = useApi<{ feedbackId: string; caseId: string; caseNumber: string; shipmentId?: string | null; score: number; comment?: string | null; createdAtUtc: string }[]>(
    `/cases/${caseId}/feedback`,
  );
  const [score, setScore] = useState('5');
  const [comment, setComment] = useState('');

  function refresh() {
    list.refresh();
    onChanged();
  }

  async function submit(event: React.FormEvent) {
    event.preventDefault();
    await mutation.run(
      () =>
        api(`/cases/${caseId}/feedback`, {
          method: 'POST',
          body: JSON.stringify({ shipmentId: null, score: Number(score), comment: comment.trim() || null }),
        }).then(() => setComment('')),
      refresh,
    );
  }

  return (
    <Section title={t.feedback} anchor="case-feedback" hint={t.feedbackHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} onRetry={mutation.clearError} /></div> : null}
      <form onSubmit={submit} className="mb-3 grid gap-2 sm:flex sm:max-w-lg sm:flex-wrap sm:items-end">
        <div className="sm:w-28">
          <Field label={t.score}>
            <Select value={score} onChange={(e) => setScore(e.target.value)}>
              {[5, 4, 3, 2, 1].map((s) => (
                <option key={s} value={s}>{s}</option>
              ))}
            </Select>
          </Field>
        </div>
        <div className="min-w-0 sm:flex-1">
          <Field label={t.proofNote}>
            <TextInput value={comment} onChange={(e) => setComment(e.target.value)} maxLength={1000} />
          </Field>
        </div>
        <Button type="submit" disabled={mutation.busy}>
          {t.send}
        </Button>
      </form>
      {list.loading ? (
        <Skeleton lines={2} />
      ) : list.error ? (
        <ErrorBox error={list.error} onRetry={list.refresh} />
      ) : !list.data || list.data.length === 0 ? (
        <Empty>{t.noFeedback}</Empty>
      ) : (
        <ul className="flex flex-col gap-1.5">
          {list.data.map((f) => (
            <li key={f.feedbackId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm transition-colors hover:border-[var(--border-strong)]">
              <span className="tnum min-w-0 grow basis-40">
                <span className="block truncate font-semibold" dir="ltr">★{f.score}</span>
                {f.comment ? <span className="block break-words text-xs st-faint">{f.comment}</span> : null}
              </span>
              <span className="tnum text-xs st-faint">{formatDateTime(f.createdAtUtc, lang)}</span>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

function FinanceSection({ caseId, orgId, caseStatus, onChanged }: { caseId: string; orgId: string; caseStatus?: string; onChanged: () => void }) {  const { t, lang } = useLang();
  const mutation = useMutation();
  // Summaries only (no lines/payments): each card below loads its authoritative details.
  const list = useApi<{ items: { invoiceId: string; status: string }[]; total: number }>(
    `/orgs/${orgId}/invoices?caseId=${caseId}&page=1&pageSize=50`,
  );
  const [discount, setDiscount] = useState('');
  const [dueDate, setDueDate] = useState('');

  const canBill = caseStatus === 'Accepted' || caseStatus === 'Completed';
  // One live invoice per case at a time (server returns invoice.exists otherwise).
  // Cancelled invoices stay in the ledger but no longer block re-issuing.
  const hasInvoice = (list.data?.items ?? []).some((item) => item.status !== 'Cancelled');
  const createProblem = mutation.error instanceof ApiError ? mutation.error.problem : null;
  const rawDiscountError = createProblem?.errors
    ? createProblem.errors.DiscountAmount?.[0] ?? createProblem.errors.discountAmount?.[0]
    : undefined;
  const detailLooksLikeDiscount =
    createProblem?.code === 'validation' && /discount/i.test(createProblem.detail ?? '');
  const discountError =
    rawDiscountError ??
    (detailLooksLikeDiscount
      ? /subtotal/i.test(createProblem?.detail ?? '')
        ? t.discountExceedsSubtotal
        : createProblem?.detail
      : undefined);

  function refresh() {
    list.refresh();
    onChanged();
  }

  async function create() {
    if (hasInvoice) return;
    await mutation.run(
      () =>
        api(`/orgs/${orgId}/invoices`, {
          method: 'POST',
          body: JSON.stringify({
            caseId,
            dueDate: dueDate || null,
            discountAmount: discount === '' ? 0 : Number(discount),
          }),
        }).then(() => {
          setDiscount('');
          setDueDate('');
        }),
      refresh,
    );
  }

  return (
    <Section title={t.invoices} anchor="case-invoices" hint={list.data ? formatCount(list.data.total, lang) : undefined}>
      {mutation.error && !discountError ? (
        <div className="mb-2">
          <ServerProblemNotice
            error={mutation.error}
            fallback={createProblem?.code === 'invoice.exists' ? t.newInvoiceBlocked : undefined}
          />
        </div>
      ) : null}

      {!canBill ? (
        <p className="mb-3 rounded-[var(--r-md)] bg-[var(--surface-tint)] px-3 py-2 text-xs st-mute">
          {t.cannotBill}
        </p>
      ) : null}
      {canBill ? (
        <form
          className="mb-3 grid gap-2 md:grid-cols-[1fr_180px_auto]"
          onSubmit={(e) => {
            e.preventDefault();
            if (mutation.busy) return;
            void create();
          }}
        >
          <Field label={t.discountAmount}>
            <TextInput
              type="number"
              min="0"
              step="0.01"
              value={discount}
              onChange={(e) => { setDiscount(e.target.value); mutation.clearError(); }}
              placeholder="0.00"
              aria-invalid={discountError ? true : undefined}
              aria-describedby={discountError ? 'invoice-discount-error' : undefined}
            />
            {discountError ? (
              <p id="invoice-discount-error" className="mt-1 text-xs st-err" role="alert">{discountError}</p>
            ) : null}
          </Field>
          <Field label={t.dueDate}>
            <DateInput  value={dueDate} onChange={(e) => setDueDate(e.target.value)} />
          </Field>
          <div className="flex flex-col items-start gap-1">
            <Button type="submit" disabled={mutation.busy || hasInvoice} aria-disabled={mutation.busy || hasInvoice}>{t.newInvoice}</Button>
            {hasInvoice ? <p className="max-w-[32ch] text-xs st-faint">{t.newInvoiceBlocked}</p> : null}
          </div>
        </form>
      ) : null}

      {list.loading ? (
        <Skeleton lines={2} />
      ) : list.error ? (
        <ErrorBox error={list.error} onRetry={list.refresh} />
      ) : !list.data || list.data.items.length === 0 ? (
        <Empty>{t.noInvoices}</Empty>
      ) : (
        <ul className="flex flex-col gap-3">
          {list.data.items.map((item) => (
            <InvoiceCard
              key={item.invoiceId}
              invoiceId={item.invoiceId}
              refresh={refresh}
            />
          ))}
        </ul>
      )}
    </Section>
  );
}

/** One invoice with authoritative lines/payments/balance from GET /invoices/{id}.
 *  Per-card state: opening pay/cancel on one card never touches its siblings
 *  (the parent only refreshes the summary list). */
function InvoiceCard(props: {
  invoiceId: string;
  refresh: () => void;
}) {
  const { t, lang } = useLang();
  useDisplayPrefs();
  const mutation = useMutation();
  const detail = useApi<FinanceInvoice>(`/invoices/${props.invoiceId}`);
  const [issueOpen, setIssueOpen] = useState(false);
  const [payOpen, setPayOpen] = useState(false);
  const [payAmount, setPayAmount] = useState('');
  const [payMethod, setPayMethod] = useState('');
  const [payReference, setPayReference] = useState('');
  const [payKey, setPayKey] = useState<string | null>(null);
  const [payClientError, setPayClientError] = useState<string | null>(null);
  const [cancelOpen, setCancelOpen] = useState(false);
  const [cancelReason, setCancelReason] = useState('');

  // Ledger-wide pill contract (matches Finance.tsx ledgerTone): Draft=craft,
  // Issued=info, PartiallyPaid=warn, Paid=ok, Cancelled=mute.
  const pillTone = (status: string) =>
    status === 'Paid' ? 'ok' as const : status === 'Cancelled' ? 'mute' as const
      : status === 'PartiallyPaid' ? 'warn' as const : status === 'Issued' ? 'info' as const
      : status === 'Draft' ? 'craft' as const : 'mute' as const;

  if (detail.loading) return <li><Skeleton lines={2} /></li>;
  if (detail.error || !detail.data)
    return (
      <li>
        <ErrorBox error={detail.error} onRetry={detail.refresh} />
      </li>
    );
  const invoice = detail.data;
  const refreshBoth = () => {
    detail.refresh();
    props.refresh();
  };
  const balanceMoney = formatMoney(invoice.balance, invoice.currency, lang);
  const totalMoney = formatMoney(invoice.total, invoice.currency, lang);
  const paidCount = invoice.payments?.length ?? 0;
  // Cancellation is a write-off: blocked while any payment exists so recorded
  // money can never be voided out from under a payment.
  const cancelBlocked = (invoice.paidAmount ?? 0) > 0 || paidCount > 0;

  function openPay() {
    setPayClientError(null);
    setPayKey(
      typeof crypto.randomUUID === 'function' ? crypto.randomUUID() : `${Date.now()}-${Math.random()}`,
    );
    setPayOpen(true);
  }

  function closePay() {
    setPayOpen(false);
    setPayAmount('');
    setPayMethod('');
    setPayReference('');
    setPayKey(null);
    setPayClientError(null);
  }

  async function submitPay(event: React.FormEvent) {
    event.preventDefault();
    const amount = Number(payAmount);
    if (!(amount > 0) || amount > invoice.balance) {
      // Client-side guard only: the server re-validates amount and balance.
      setPayClientError(
        amount > invoice.balance ? tx(t.finPayExceeds, { total: balanceMoney }) : t.finPayInvalid,
      );
      return;
    }
    setPayClientError(null);
    // The key is minted when the form opens and reused across retries: a
    // timeout-retry posts the SAME key, so the server dedupes instead of
    // recording a second payment.
    const key =
      payKey ??
      (typeof crypto.randomUUID === 'function' ? crypto.randomUUID() : `${Date.now()}-${Math.random()}`);
    setPayKey(key);
    const ok = await mutation.run(
      () =>
        api(`/invoices/${invoice.invoiceId}/payments`, {
          method: 'POST',
          body: JSON.stringify({
            amount,
            method: payMethod.trim() || null,
            reference: payReference.trim() || null,
            idempotencyKey: key,
          }),
        }),
      refreshBoth,
    );
    if (ok) closePay();
  }

  const cancelTrigger = cancelBlocked ? (
    <span className="flex flex-wrap items-center gap-1.5">
      <SecondaryButton disabled aria-disabled="true" title={t.finCancelBlockedPaid}>
        {t.cancelInvoice}
      </SecondaryButton>
      <span className="text-xs st-faint">{t.finCancelBlockedPaid}</span>
    </span>
  ) : (
    <SecondaryButton
      disabled={mutation.busy}
      onClick={() => {
        setCancelReason('');
        setCancelOpen(true);
      }}
    >
      {t.cancelInvoice}
    </SecondaryButton>
  );

  return (
            <li key={invoice.invoiceId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-sm">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="min-w-0 grow basis-52">
                  <span className="tnum font-semibold" dir="ltr">{t.invoice} {invoice.invoiceNumber}</span>
                  <span className="tnum block text-xs st-faint" dir="ltr">
                    {t.subtotal}: {formatMoney(invoice.subtotal, invoice.currency, lang)} · {t.discountAmount}: {formatMoney(invoice.discountAmount, invoice.currency, lang)} · {t.invoiceTotal}: {totalMoney}
                  </span>
                  <span className="tnum block text-xs st-faint" dir="ltr">
                    {t.paidAmount}: {formatMoney(invoice.paidAmount, invoice.currency, lang)} · {t.balanceDue}: {balanceMoney}
                  </span>
                </span>
                <Pill tone={pillTone(invoice.status)}><StatusText code={invoice.status} /></Pill>
              </div>

              <ul className="mt-2 flex flex-col gap-1 text-xs st-mute">
                {(invoice.lines ?? []).map((line) => (
                  <li key={line.invoiceLineId} className="tnum" dir="ltr">
                    {line.description} · ×{formatCount(line.quantity, lang)} · {formatMoney(line.unitPrice, invoice.currency, lang)} = {formatMoney(line.lineTotal, invoice.currency, lang)}
                  </li>
                ))}
              </ul>
              {(invoice.payments ?? []).length > 0 ? (
                <ul className="mt-2 flex flex-col gap-1 text-xs st-mute">
                  {(invoice.payments ?? []).map((payment) => (
                    <li key={payment.paymentId} className="tnum" dir="ltr">
                      {formatMoney(payment.amount, payment.currency, lang)}
                      {payment.method ? ` · ${payment.method}` : ''}
                      {payment.reference ? ` · ${payment.reference}` : ''}
                    </li>
                  ))}
                </ul>
              ) : null}
              {invoice.status === 'Cancelled' && invoice.cancelReason ? (
                <p className="mt-2 text-xs st-mute">{t.reason}: {invoice.cancelReason}</p>
              ) : null}

              <div className="mt-2 flex flex-wrap items-center gap-1.5">
                {invoice.status === 'Draft' ? (
                  <>
                    <Button
                      disabled={mutation.busy}
                      onClick={() => setIssueOpen(true)}
                    >
                      {t.issueInvoice}
                    </Button>
                    {issueOpen ? (
                      <ConfirmDialog
                        title={t.issueInvoice}
                        body={
                          <span className="tnum" dir="ltr">
                            {tx(t.finIssueConsequence, { number: invoice.invoiceNumber, total: totalMoney })}
                          </span>
                        }
                        confirmLabel={t.issueInvoice}
                        cancelLabel={t.cancel}
                        danger={false}
                        busy={mutation.busy}
                        onConfirm={() =>
                          void mutation.run(() => api(`/invoices/${invoice.invoiceId}/issue`, { method: 'POST' }), refreshBoth).then((ok) => {
                            if (ok) setIssueOpen(false);
                          })
                        }
                        onCancel={() => setIssueOpen(false)}
                      />
                    ) : null}
                    {cancelTrigger}
                  </>
                ) : null}
                {invoice.status === 'Issued' || invoice.status === 'PartiallyPaid' ? (
                  <>
                    {payOpen ? (
                      <form
                        noValidate
                        className="grid w-full gap-2 sm:flex sm:w-auto sm:flex-wrap sm:items-end sm:gap-1.5"
                        onSubmit={(e) => { void submitPay(e); }}
                      >
                        <Field label={t.paymentAmount}>
                          <TextInput
                            type="number"
                            min="0.01"
                            max={String(invoice.balance)}
                            step="0.01"
                            value={payAmount}
                            onChange={(e) => {
                              setPayAmount(e.target.value);
                              setPayClientError(null);
                            }}
                            placeholder="0.00"
                            aria-label={t.paymentAmount}
                            aria-describedby={`pay-hint-${invoice.invoiceId} pay-retry-${invoice.invoiceId}`}
                          />
                        </Field>
                        <Field label={t.paymentMethod}>
                          <TextInput value={payMethod} onChange={(e) => setPayMethod(e.target.value)} maxLength={50} aria-label={t.paymentMethod} />
                        </Field>
                        <Field label={t.paymentReference}>
                          <TextInput value={payReference} onChange={(e) => setPayReference(e.target.value)} maxLength={100} aria-label={t.paymentReference} />
                        </Field>
                        <Button type="submit" disabled={mutation.busy || !(Number(payAmount) > 0)}>{t.recordPayment}</Button>
                        <SecondaryButton type="button" onClick={closePay}>{t.cancel}</SecondaryButton>
                        <p id={`pay-hint-${invoice.invoiceId}`} className="tnum w-full text-xs st-faint" dir="ltr">
                          {tx(t.finPayUpTo, { total: balanceMoney })}
                        </p>
                        {payClientError ? (
                          <p role="alert" className="w-full text-xs st-err">{payClientError}</p>
                        ) : null}
                        <p id={`pay-retry-${invoice.invoiceId}`} className="w-full text-xs st-faint">{t.finPayRetrySafe}</p>
                      </form>
                    ) : (
                      <SecondaryButton disabled={mutation.busy || invoice.balance <= 0} onClick={openPay}>
                        {t.recordPayment}
                      </SecondaryButton>
                    )}
                    {cancelTrigger}
                  </>
                ) : null}
              </div>
              {!cancelBlocked && cancelOpen ? (
                <ReasonDialog
                  title={t.cancelInvoice}
                  reasonLabel={t.reason}
                  tooShortLabel={t.reasonTooShort}
                  reason={cancelReason}
                  onReasonChange={setCancelReason}
                  confirmLabel={t.confirm}
                  cancelLabel={t.cancel}
                  busy={mutation.busy}
                  consequence={
                    <>
                      {tx(t.finCancelConsequence, { number: invoice.invoiceNumber, total: totalMoney })}
                      {paidCount > 0 ? (
                        <> {tx(t.finCancelHasPayments, { count: formatCount(paidCount, lang), paid: formatMoney(invoice.paidAmount, invoice.currency, lang) })}</>
                      ) : null}
                    </>
                  }
                  onConfirm={() => {
                    // Keep the dialog text on failure so the operator can fix and
                    // retry instead of retyping; close only after a confirmed save.
                    void mutation.run(
                      () => api(`/invoices/${invoice.invoiceId}/cancel`, {
                        method: 'POST',
                        body: JSON.stringify({ reason: cancelReason.trim() }),
                      }),
                      refreshBoth,
                    ).then((ok) => {
                      if (!ok) return;
                      setCancelOpen(false);
                      setCancelReason('');
                    });
                  }}
                  onCancel={() => setCancelOpen(false)}
                />
              ) : null}
            </li>
  );
}

interface SupportTicket {
  ticketId: string;
  caseId: string;
  clinicId: string;
  category: string;
  priority: string;
  title: string;
  description?: string | null;
  status: string;
  ownerMembershipId?: string | null;
  shipmentId?: string | null;
  dueDate?: string | null;
  statusNote?: string | null;
  overdue: boolean;
  createdByMembershipId: string;
  createdAtUtc: string;
  firstResponseAtUtc?: string | null;
  resolvedAtUtc?: string | null;
  closedAtUtc?: string | null;
}

interface CaseShipment {
  shipmentId: string;
  shipmentNumber: string;
  status: string;
}

function ticketTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  switch (status) {
    case 'Closed':
    case 'Resolved': return 'ok';
    case 'WaitingOnClinic': return 'warn';
    case 'Cancelled': return 'mute';
    case 'InProgress': return 'info';
    default: return 'info';
  }
}

function SupportSection({ caseId, orgId, onChanged }: { caseId: string; orgId: string; onChanged: () => void }) {
  const { t, lang } = useLang();
  useDisplayPrefs();
  const [category, setCategory] = useState('Request');
  const [priority, setPriority] = useState('Normal');
  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [owner, setOwner] = useState('');
  const [shipment, setShipment] = useState('');
  const [due, setDue] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [reasonFor, setReasonFor] = useState<{ id: string; kind: 'wait' | 'cancel' } | null>(null);
  const [reasonText, setReasonText] = useState('');
  const [resolveFor, setResolveFor] = useState<string | null>(null);
  const [resolutionText, setResolutionText] = useState('');
  const [closeFor, setCloseFor] = useState<SupportTicket | null>(null);

  const list = useApi<{ items: SupportTicket[]; total: number }>(`/cases/${caseId}/tickets?page=1&pageSize=100`);
  const roster = useApi<RosterMember[]>(`/orgs/${orgId}/members`);
  const shipments = useApi<CaseShipment[]>(`/orgs/${orgId}/cases/${caseId}/shipments`);

  const memberName = (id?: string | null) =>
    roster.data?.find((m) => m.membershipId === id)?.userName ?? (id ? id.slice(0, 8) : t.unassigned);

  // Shipment link stored on DeliveryFollowUp tickets, shown with its human
  // number from the already-fetched case shipment list (no extra request).
  const shipmentNumber = (id?: string | null) =>
    (shipments.data ?? []).find((s) => s.shipmentId === id)?.shipmentNumber ?? (id ? id.slice(0, 8) : '');

  async function run(fn: () => Promise<unknown>): Promise<boolean> {
    setBusy(true);
    setError(null);
    try {
      await fn();
      list.refresh();
      onChanged();
      return true;
    } catch (err) {
      setError(err);
      return false;
    } finally {
      setBusy(false);
    }
  }

  function duration(from?: string | null, to?: string | null): string {
    if (!from || !to) return '—';
    const ms = new Date(to).getTime() - new Date(from).getTime();
    if (ms < 0) return '—';
    const h = Math.floor(ms / 3600000);
    if (h < 1) return `${formatCount(Math.max(1, Math.floor(ms / 60000)), lang)} ${t.durationMinute}`;
    if (h < 48) return `${formatCount(h, lang)} ${t.durationHour}`;
    return `${formatCount(Math.floor(h / 24), lang)} ${t.durationDay}`;
  }

  async function create(event: React.FormEvent) {
    event.preventDefault();
    if (!title.trim() || busy) return;
    const ok = await run(() => api(`/cases/${caseId}/tickets`, {
      method: 'POST',
      body: JSON.stringify({
        category, priority, title: title.trim(), description: description.trim() || null,
        ownerMembershipId: owner || null,
        shipmentId: category === 'DeliveryFollowUp' && shipment ? shipment : null,
        dueDate: due || null,
      }),
    }));
    if (ok) {
      setTitle(''); setDescription(''); setOwner(''); setShipment(''); setDue('');
      setCategory('Request'); setPriority('Normal');
    }
  }

  return (
    <Section title={t.desk} anchor="case-desk" hint={t.deskHint}>
      {error ? <div className="mb-2"><ErrorBox error={error} onRetry={() => { setError(null); list.refresh(); }} /></div> : null}
      <form onSubmit={(e) => void create(e)} className="mb-3 grid gap-2 md:grid-cols-2">
        <Field label={t.ticketCategory}>
          <Select value={category} onChange={(e) => setCategory(e.target.value)}>
            <option value="Request">{t.catRequest}</option>
            <option value="Complaint">{t.catComplaint}</option>
            <option value="Correction">{t.catCorrection}</option>
            <option value="DeliveryFollowUp">{t.catDeliveryFollowUp}</option>
          </Select>
        </Field>
        <Field label={t.ticketPriority}>
          <Select value={priority} onChange={(e) => setPriority(e.target.value)}>
            <option value="Normal">{t.normal}</option>
            <option value="Rush">{t.rush}</option>
          </Select>
        </Field>
        <div className="md:col-span-2">
          <Field label={t.ticketTitle}>
            <TextInput value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} />
          </Field>
        </div>
        <div className="md:col-span-2">
          <Field label={t.ticketDescription}>
            <TextInput value={description} onChange={(e) => setDescription(e.target.value)} maxLength={2000} />
          </Field>
        </div>
        <Field label={t.ticketOwner}>
          <Select value={owner} onChange={(e) => setOwner(e.target.value)} aria-label={t.ticketOwner}>
            <option value="">{t.unassigned}</option>
            {(roster.data ?? []).map((m) => (
              <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>
            ))}
          </Select>
        </Field>
        <Field label={t.ticketDue}>
          <DateInput  value={due} onChange={(e) => setDue(e.target.value)} />
        </Field>
        {category === 'DeliveryFollowUp' ? (
          <div className="md:col-span-2">
            <Field label={t.shipments}>
              <Select value={shipment} onChange={(e) => setShipment(e.target.value)}>
                <option value="">—</option>
                {(shipments.data ?? []).map((s) => (
                  <option key={s.shipmentId} value={s.shipmentId}>{s.shipmentNumber} · <StatusText code={s.status} /></option>
                ))}
              </Select>
            </Field>
          </div>
        ) : null}
        <div className="md:col-span-2">
          <Button type="submit" disabled={busy || !title.trim()}>{t.newTicket}</Button>
        </div>
      </form>

      {list.loading ? (
        <Skeleton lines={2} />
      ) : list.error ? (
        <ErrorBox error={list.error} onRetry={list.refresh} />
      ) : !list.data || list.data.items.length === 0 ? (
        <Empty>{t.noTickets}</Empty>
      ) : (
        <ul className="flex flex-col gap-2">
          {list.data.items.map((k) => (
            <li key={k.ticketId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="min-w-0">
                  <span className="break-words font-semibold">{k.title}</span>
                  <span className="tnum block break-words text-xs st-faint">
                    <StatusText code={k.category} /> · <StatusText code={k.priority} /> · {memberName(k.ownerMembershipId)}
                    {k.dueDate ? <span> · {t.ticketDue}: <span dir="auto">{formatDateOnly(k.dueDate, lang, { dateStyle: 'medium' })}</span></span> : null}
                    {k.shipmentId ? <span> · {t.shipments}: <span dir="ltr">{shipmentNumber(k.shipmentId)}</span></span> : null}
                  </span>
                  {k.statusNote ? <span className="mt-0.5 block text-xs">{k.statusNote}</span> : null}
                  <span className="tnum mt-0.5 block text-xs st-faint">
                    {t.responseTime}: {duration(k.createdAtUtc, k.firstResponseAtUtc)}
                    {' · '}{t.resolutionTime}: {duration(k.firstResponseAtUtc ?? k.createdAtUtc, k.resolvedAtUtc ?? k.closedAtUtc)}
                  </span>
                </span>
                <span className="flex flex-wrap items-center gap-1.5">
                  {k.overdue ? <Pill tone="err">{t.overdue}</Pill> : null}
                  <Pill tone={ticketTone(k.status)}><StatusText code={k.status} /></Pill>
                </span>
              </div>
              <div className="mt-2 flex flex-wrap items-center gap-1.5">
                <Select
                  value={k.ownerMembershipId ?? ''}
                  disabled={busy || k.status === 'Resolved' || k.status === 'Closed' || k.status === 'Cancelled'}
                  onChange={(e) => {
                    void run(() => api(`/tickets/${k.ticketId}/assign`, {
                      method: 'POST',
                      body: JSON.stringify({ ownerMembershipId: e.target.value || null }),
                    }));
                  }}
                  aria-label={`${t.ticketAssign}: ${k.title}`}
                  className="!min-h-[44px] !w-auto max-w-[180px] !py-1 text-xs"
                >
                  <option value="">{t.unassigned}</option>
                  {(roster.data ?? []).map((m) => (
                    <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>
                  ))}
                </Select>
                {k.status === 'Open' ? (
                  <>
                    <Button
                      disabled={busy || !k.ownerMembershipId}
                      onClick={() => void run(() => api(`/tickets/${k.ticketId}/start`, { method: 'POST' }))}
                    >
                      {t.ticketStart}
                    </Button>
                    {!k.ownerMembershipId ? (
                      <span className="text-xs st-faint">{t.assignFirst}</span>
                    ) : null}
                  </>
                ) : null}
                {k.status === 'InProgress' ? (
                  <>
                    <SecondaryButton disabled={busy} onClick={() => { setReasonFor({ id: k.ticketId, kind: 'wait' }); setReasonText(''); }}>
                      {t.ticketWait}
                    </SecondaryButton>
                    <Button disabled={busy} onClick={() => { setResolveFor(k.ticketId); setResolutionText(''); }}>
                      {t.ticketResolve}
                    </Button>
                  </>
                ) : null}
                {k.status === 'WaitingOnClinic' ? (
                  <>
                    <Button disabled={busy} onClick={() => void run(() => api(`/tickets/${k.ticketId}/resume`, { method: 'POST' }))}>
                      {t.ticketResume}
                    </Button>
                    <SecondaryButton disabled={busy} onClick={() => { setResolveFor(k.ticketId); setResolutionText(''); }}>
                      {t.ticketResolve}
                    </SecondaryButton>
                  </>
                ) : null}
                {k.status === 'Resolved' ? (
                  <Button disabled={busy} onClick={() => setCloseFor(k)}>
                    {t.ticketClose}
                  </Button>
                ) : null}
                {k.status === 'Open' || k.status === 'InProgress' || k.status === 'WaitingOnClinic' ? (
                  <SecondaryButton disabled={busy} onClick={() => { setReasonFor({ id: k.ticketId, kind: 'cancel' }); setReasonText(''); }}>
                    {t.ticketCancel}
                  </SecondaryButton>
                ) : null}
              </div>
            </li>
          ))}
        </ul>
      )}

      {reasonFor ? (
        <ReasonDialog
          title={reasonFor.kind === 'wait' ? t.ticketWait : t.ticketCancel}
          reasonLabel={t.reason}
          tooShortLabel={t.reasonTooShort}
          reason={reasonText}
          onReasonChange={setReasonText}
          confirmLabel={reasonFor.kind === 'wait' ? t.ticketWait : t.ticketCancel}
          cancelLabel={t.cancel}
          busy={busy}
          onConfirm={() => {
            const target = reasonFor;
            // Keep the dialog text on failure so the operator can fix and
            // retry instead of retyping; close only after a confirmed save.
            void run(() => api(`/tickets/${target.id}/${target.kind === 'wait' ? 'wait' : 'cancel'}`, {
              method: 'POST',
              body: JSON.stringify({ reason: reasonText.trim() }),
            })).then((ok) => {
              if (ok) {
                setReasonFor(null);
                setReasonText('');
              }
            });
          }}
          onCancel={() => setReasonFor(null)}
        />
      ) : null}
      {resolveFor ? (
        <ReasonDialog
          title={t.ticketResolve}
          reasonLabel={t.ticketResolution}
          tooShortLabel={t.reasonTooShort}
          reason={resolutionText}
          onReasonChange={setResolutionText}
          confirmLabel={t.ticketResolve}
          cancelLabel={t.cancel}
          busy={busy}
          onConfirm={() => {
            const id = resolveFor;
            // Same input-preservation as above: close only on success.
            void run(() => api(`/tickets/${id}/resolve`, {
              method: 'POST',
              body: JSON.stringify({ resolution: resolutionText.trim() }),
            })).then((ok) => {
              if (ok) {
                setResolveFor(null);
                setResolutionText('');
              }
            });
          }}
          onCancel={() => setResolveFor(null)}
        />
      ) : null}
      {closeFor ? (
        <ConfirmDialog
          title={t.ticketClose}
          body={<span>{t.ticketCloseConfirm}</span>}
          confirmLabel={t.ticketClose}
          cancelLabel={t.cancel}
          danger={false}
          busy={busy}
          onConfirm={() => {
            const id = closeFor.ticketId;
            void run(() => api(`/tickets/${id}/close`, { method: 'POST' })).then((ok) => {
              if (ok) setCloseFor(null);
            });
          }}
          onCancel={() => setCloseFor(null)}
        />
      ) : null}
    </Section>
  );
}

interface ChecklistItem {
  itemId: string;
  taskId: string;
  text: string;
  isDone: boolean;
  position: number;
  doneAtUtc: string | null;
}

interface TaskDependency {
  taskId: string;
  dependsOnTaskId: string;
  dependsOnTitle: string;
  dependsOnStatus: string;
  createdAtUtc: string;
}

interface TaskComment {
  commentId: string;
  taskId: string;
  authorMembershipId: string;
  body: string;
  attachmentAssetId?: string | null;
  createdAtUtc: string;
}

interface CaseFileRef {
  assetId: string;
  fileName: string;
  role?: string | null;
}

// G13: expandable per-task checklist (lazy load — no N+1 on the task list).
// Done-toggles and add/remove use a LOCAL mutator: the parent runner refreshes
// the whole case body (detail.loading gate unmounts everything, wiping the
// open panel), while checklist ops never change task rows — only the list
// refreshes. Completion itself stays server-guarded (open items → 409 with a
// localized message in the section error slot).
function TaskChecklist({ taskId, finished }: {
  taskId: string;
  finished: boolean;
}) {
  const { t } = useLang();
  const [open, setOpen] = useState(false);
  const [text, setText] = useState('');
  const list = useApi<ChecklistItem[]>(open ? `/tasks/${taskId}/checklist` : null);
  const mutation = useMutation();
  // Destructive row delete confirms first (dialog), never one-click removal.
  const [confirmRemove, setConfirmRemove] = useState<ChecklistItem | null>(null);

  const pending = (list.data ?? []).filter((i) => !i.isDone).length;

  function add(event: React.FormEvent) {
    event.preventDefault();
    if (!text.trim()) return;
    const value = text.trim();
    void mutation.run(
      () =>
        api(`/tasks/${taskId}/checklist`, {
          method: 'POST',
          body: JSON.stringify({ text: value }),
        }).then(() => setText('')),
      list.refresh,
    );
  }

  function toggle(item: ChecklistItem) {
    void mutation.run(
      () =>
        api(`/tasks/${taskId}/checklist/${item.itemId}`, {
          method: 'PATCH',
          body: JSON.stringify({ done: !item.isDone }),
        }),
      list.refresh,
    );
  }

  function remove(item: ChecklistItem) {
    void mutation.run(
      () =>
        api(`/tasks/${taskId}/checklist/${item.itemId}`, {
          method: 'DELETE',
        }),
      list.refresh,
    );
  }

  return (
    <div className="mt-2 border-t border-[var(--border)] pt-2">
      <button
        type="button"
        onClick={() => setOpen((v) => !v)}
        aria-expanded={open}
        className="tnum inline-flex min-h-[44px] items-center gap-1.5 text-xs font-semibold st-mute hover:text-[var(--ink)]"
      >
        {t.checklist}
        {open && list.data ? <span>· {tx(t.checklistOpen, { count: pending })}</span> : null}
      </button>
      {open ? (
        list.loading && !list.data ? (
          <Skeleton lines={2} />
        ) : list.error && !list.data ? (
          <ErrorBox error={list.error} onRetry={list.refresh} />
        ) : (
          <>
            {mutation.error ? <ErrorBox error={mutation.error} onRetry={mutation.clearError} /> : null}
            <ul className="mt-1 flex flex-col gap-1">
              {(list.data ?? []).map((item) => (
                <li key={item.itemId} className="flex items-center gap-2 rounded-[var(--r-sm)] bg-[var(--surface)] px-2 py-1.5 text-xs">
                  <input
                    type="checkbox"
                    checked={item.isDone}
                    disabled={finished || mutation.busy}
                    onChange={() => toggle(item)}
                    aria-label={item.text}
                    className="h-5 w-5 shrink-0 accent-[var(--accent)]"
                  />
                  <span className={`min-w-0 flex-1 break-words ${item.isDone ? 'line-through st-faint' : 'font-medium'}`}>
                    {item.text}
                  </span>
                  {!finished ? (
                    <button
                      type="button"
                      disabled={mutation.busy}
                      onClick={() => setConfirmRemove(item)}
                      aria-label={`${t.remove}: ${item.text}`}
                      title={`${t.remove}: ${item.text}`}
                      className="tnum inline-flex min-h-[44px] min-w-[44px] items-center justify-center px-1.5 text-xs st-faint hover:text-[var(--err)]"
                    >
                      ×
                    </button>
                  ) : null}
                </li>
              ))}
            </ul>
            {!finished ? (
              <form onSubmit={add} className="mt-1.5 flex gap-1.5">
                <TextInput
                  value={text}
                  onChange={(e) => setText(e.target.value)}
                  maxLength={200}
                  aria-label={t.checklistAdd}
                  placeholder={t.checklistAdd}
                  className="min-h-[44px] min-w-0 flex-1 !py-1 text-xs"
                />
                <SecondaryButton type="submit" disabled={mutation.busy || !text.trim()} className="shrink-0">{t.checklistAdd}</SecondaryButton>
              </form>
            ) : null}
            {confirmRemove ? (
              <ConfirmDialog
                title={t.remove}
                body={<span>{confirmRemove.text}</span>}
                confirmLabel={t.remove}
                cancelLabel={t.cancel}
                busy={mutation.busy}
                onConfirm={() => {
                  const target = confirmRemove;
                  setConfirmRemove(null);
                  remove(target);
                }}
                onCancel={() => setConfirmRemove(null)}
              />
            ) : null}
          </>
        )
      ) : null}
    </div>
  );
}

// REQ-TSK-01: expandable per-task dependencies (lazy load — no N+1 on the task
// list). Same local-mutator discipline as the checklist: only the edge list
// refreshes. Start/complete stay server-guarded (incomplete dep → 409 naming
// the blocking task, surfaced in the section error slot via the parent runner
// for row actions; local ErrorBox for edge add/remove).
function TaskDependencies({ taskId, finished, siblings }: {
  taskId: string;
  finished: boolean;
  siblings: { taskId: string; title: string; status: string }[];
}) {
  const { t } = useLang();
  const [open, setOpen] = useState(false);
  const [pick, setPick] = useState('');
  const list = useApi<TaskDependency[]>(open ? `/tasks/${taskId}/dependencies` : null);
  const mutation = useMutation();
  // Destructive edge removal confirms first (dialog), matching the checklist.
  const [confirmRemove, setConfirmRemove] = useState<TaskDependency | null>(null);

  const linked = new Set((list.data ?? []).map((d) => d.dependsOnTaskId));
  const candidates = siblings.filter((s) => s.taskId !== taskId && !linked.has(s.taskId));

  function add(event: React.FormEvent) {
    event.preventDefault();
    if (!pick) return;
    const id = pick;
    void mutation.run(
      () =>
        api(`/tasks/${taskId}/dependencies`, {
          method: 'POST',
          body: JSON.stringify({ dependsOnTaskId: id }),
        }).then(() => setPick('')),
      list.refresh,
    );
  }

  function remove(dep: TaskDependency) {
    void mutation.run(
      () =>
        api(`/tasks/${taskId}/dependencies/${dep.dependsOnTaskId}`, {
          method: 'DELETE',
        }),
      list.refresh,
    );
  }

  return (
    <div className="mt-2 border-t border-[var(--border)] pt-2">
      <button
        type="button"
        onClick={() => setOpen((v) => !v)}
        aria-expanded={open}
        className="tnum inline-flex min-h-[44px] items-center gap-1.5 text-xs font-semibold st-mute hover:text-[var(--ink)]"
      >
        {t.dependencies}
        {open && list.data ? <span>· {list.data.length}</span> : null}
      </button>
      {open ? (
        list.loading && !list.data ? (
          <Skeleton lines={2} />
        ) : list.error && !list.data ? (
          <ErrorBox error={list.error} onRetry={list.refresh} />
        ) : (
          <>
            {mutation.error ? <ErrorBox error={mutation.error} onRetry={mutation.clearError} /> : null}
            <ul className="mt-1 flex flex-col gap-1">
              {(list.data ?? []).map((dep) => (
                <li key={dep.dependsOnTaskId} className="flex items-center gap-2 rounded-[var(--r-sm)] bg-[var(--surface)] px-2 py-1.5 text-xs">
                  <span className="min-w-0 flex-1 break-words font-medium" title={dep.dependsOnTitle}>
                    {dep.dependsOnTitle}
                  </span>
                  <Pill tone={dep.dependsOnStatus === 'Completed' ? 'ok' : 'warn'}>
                    <StatusText code={dep.dependsOnStatus} />
                  </Pill>
                  {!finished ? (
                    <button
                      type="button"
                      disabled={mutation.busy}
                      onClick={() => setConfirmRemove(dep)}
                      aria-label={`${t.remove}: ${dep.dependsOnTitle}`}
                      title={`${t.remove}: ${dep.dependsOnTitle}`}
                      className="tnum inline-flex min-h-[44px] min-w-[44px] items-center justify-center px-1.5 text-xs st-faint hover:text-[var(--err)]"
                    >
                      ×
                    </button>
                  ) : null}
                </li>
              ))}
            </ul>
            {!finished ? (
              <form onSubmit={add} className="mt-1.5 flex gap-1.5">
                <Select
                  value={pick}
                  onChange={(e) => setPick(e.target.value)}
                  aria-label={t.dependencyAdd}
                  disabled={mutation.busy}
                  className="min-h-[44px] min-w-0 flex-1 !py-1 text-xs"
                >
                  <option value="">{t.dependencyAdd}</option>
                  {candidates.map((s) => (
                    <option key={s.taskId} value={s.taskId}>{s.title}</option>
                  ))}
                </Select>
                <SecondaryButton type="submit" disabled={mutation.busy || !pick} className="shrink-0">{t.dependencyAdd}</SecondaryButton>
              </form>
            ) : null}
            {confirmRemove ? (
              <ConfirmDialog
                title={t.remove}
                body={<span>{confirmRemove.dependsOnTitle}</span>}
                confirmLabel={t.remove}
                cancelLabel={t.cancel}
                busy={mutation.busy}
                onConfirm={() => {
                  const target = confirmRemove;
                  setConfirmRemove(null);
                  remove(target);
                }}
                onCancel={() => setConfirmRemove(null)}
              />
            ) : null}
          </>
        )
      ) : null}
    </div>
  );
}

// Task discussion: flat append-only thread per task (lazy load — no N+1 on
// the task list). Authors resolve through the parent roster; the server is
// the source of truth for membership and order.
function TaskComments({ taskId, caseId, finished, authorName }: {
  taskId: string;
  caseId: string;
  finished: boolean;
  authorName: (id?: string | null) => string;
}) {
  const { t } = useLang();
  const [open, setOpen] = useState(false);
  const [text, setText] = useState('');
  const [attachId, setAttachId] = useState('');
  const list = useApi<TaskComment[]>(open ? `/tasks/${taskId}/comments` : null);
  const files = useApi<CaseFileRef[]>(open ? `/cases/${caseId}/attachments` : null);
  const mutation = useMutation();

  const fileNameOf = (id?: string | null) =>
    (files.data ?? []).find((f) => f.assetId === id)?.fileName ?? (id ? id.slice(0, 8) : '');

  function add(event: React.FormEvent) {
    event.preventDefault();
    if (!text.trim()) return;
    const value = text.trim();
    const attachment = attachId || null;
    void mutation.run(
      () =>
        api(`/tasks/${taskId}/comments`, {
          method: 'POST',
          body: JSON.stringify({ body: value, attachmentAssetId: attachment }),
        }).then(() => { setText(''); setAttachId(''); }),
      list.refresh,
    );
  }

  async function download(assetId: string, fileName: string) {
    try {
      const blob = await apiDownload(`/files/${assetId}/content`);
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = fileName;
      anchor.click();
      URL.revokeObjectURL(url);
    } catch {
      // Download errors surface through the section error slot below.
    }
  }

  return (
    <div className="mt-2 border-t border-[var(--border)] pt-2">
      <button
        type="button"
        onClick={() => setOpen((v) => !v)}
        aria-expanded={open}
        className="tnum inline-flex min-h-[44px] items-center gap-1.5 text-xs font-semibold st-mute hover:text-[var(--ink)]"
      >
        {t.comments}
        {open && list.data ? <span>· {list.data.length}</span> : null}
      </button>
      {open ? (
        list.loading && !list.data ? (
          <Skeleton lines={2} />
        ) : list.error && !list.data ? (
          <ErrorBox error={list.error} onRetry={list.refresh} />
        ) : (
          <>
            {mutation.error ? <ErrorBox error={mutation.error} onRetry={mutation.clearError} /> : null}
            {(list.data ?? []).length === 0 ? (
              <p className="mt-1 text-xs st-mute">{t.commentsEmpty}</p>
            ) : (
              <ul className="mt-1 flex flex-col gap-1">
                {(list.data ?? []).map((c) => (
                  <li key={c.commentId} className="rounded-[var(--r-sm)] bg-[var(--surface)] px-2 py-1.5 text-xs">
                    <p className="break-words">{c.body}</p>
                    <p className="tnum mt-0.5 flex flex-wrap items-center gap-x-2 st-faint">
                      <span>{authorName(c.authorMembershipId)}</span>
                      {c.attachmentAssetId ? (
                        <button
                          type="button"
                          onClick={() => void download(c.attachmentAssetId!, fileNameOf(c.attachmentAssetId))}
                          className="inline-flex min-h-[44px] items-center underline decoration-dotted underline-offset-2 hover:text-[var(--ink)]"
                          aria-label={`${t.attachFile}: ${fileNameOf(c.attachmentAssetId)}`}
                        >
                          <span dir="ltr">{fileNameOf(c.attachmentAssetId)}</span>
                        </button>
                      ) : null}
                    </p>
                  </li>
                ))}
              </ul>
            )}
            {!finished ? (
              <form onSubmit={add} className="mt-1.5 grid gap-1.5 sm:grid-cols-[1fr_auto_auto]">
                <TextInput
                  value={text}
                  onChange={(e) => setText(e.target.value)}
                  maxLength={2000}
                  aria-label={t.commentAdd}
                  placeholder={t.commentAdd}
                  className="min-h-[44px] flex-1 !py-1 text-xs"
                />
                <Select
                  value={attachId}
                  onChange={(e) => setAttachId(e.target.value)}
                  aria-label={t.attachFile}
                  disabled={mutation.busy || !(files.data ?? []).length}
                  className="min-h-[44px] min-w-0 max-w-full !py-1 text-xs sm:!w-auto sm:max-w-[140px]"
                >
                  <option value="">{t.noAttachment}</option>
                  {(files.data ?? []).map((f) => (
                    <option key={f.assetId} value={f.assetId}>{f.fileName}</option>
                  ))}
                </Select>
                <SecondaryButton type="submit" disabled={mutation.busy || !text.trim()} className="shrink-0">{t.commentAdd}</SecondaryButton>
              </form>
            ) : null}
          </>
        )
      ) : null}
    </div>
  );
}

/** Batch83: operational overview — derived stage, blockers, and
 *  permission-aware next actions composed from existing records.
 *  Read-only: actions navigate to the owning section; execution stays there
 *  (no duplicate transition paths). */
function opsStageLabel(t: Dict, stage: string): string {
  switch (stage) {
    case 'Intake': return t.opsStageIntake;
    case 'Closed': return t.opsStageClosed;
    case 'Done': return t.opsStageDone;
    case 'Rework': return t.opsStageRework;
    case 'QualityAttention': return t.opsStageQualityAttention;
    case 'Production': return t.opsStageProduction;
    case 'ReadyForProduction': return t.opsStageReadyForProduction;
    case 'Logistics': return t.opsStageLogistics;
    case 'Design': return t.opsStageDesign;
    default: return stage;
  }
}

function opsTaskStatusLabel(t: Dict, status: string): string {
  switch (status) {
    case 'Open': return t.taskOpen;
    case 'InProgress': return t.taskInProgress;
    case 'Blocked': return t.taskBlocked;
    case 'Completed': return t.taskCompleted;
    case 'Cancelled': return t.taskCancelled;
    default: return status;
  }
}

function opsBlockerText(t: Dict, b: { code: string; message: string; subject?: string | null; detail?: string | null; count?: number | null }, lang: ReturnType<typeof useLang>['lang']): string {
  switch (b.code) {
    case 'task-blocked':
      return b.detail
        ? tx(t.opsBlockerTaskBlockedDetail, { subject: b.subject ?? '', detail: b.detail })
        : tx(t.opsBlockerTaskBlocked, { subject: b.subject ?? '' });
    case 'rework-missing':
      return b.detail
        ? tx(t.opsBlockerReworkMissingDetail, { detail: b.detail })
        : t.opsBlockerReworkMissing;
    case 'shipment-failed': return tx(t.opsBlockerShipmentFailed, { subject: b.subject ?? '' });
    case 'review-open': return tx(t.opsBlockerReviewOpen, { count: formatCount(b.count ?? 0, lang) });
    case 'no-source-asset': return t.opsBlockerNoSourceAsset;
    case 'production-without-handoff': return t.opsBlockerProductionWithoutHandoff;
    case 'newer-version': return tx(t.opsBlockerNewerVersion, { count: String(b.count ?? '') });
    case 'tickets-open': return tx(t.opsBlockerTicketsOpen, { count: formatCount(b.count ?? 0, lang) });
    default: return b.message;
  }
}

function opsActionLabel(t: Dict, a: { key: string; label: string; subject?: string | null }): string {
  if (a.key === 'submit') return t.opsActionSubmit;
  if (a.key === 'decide') return t.opsActionDecide;
  if (a.key === 'upload-asset') return t.opsActionUploadAsset;
  if (a.key === 'create-handoff') return t.opsActionCreateHandoff;
  if (a.key.startsWith('start-')) return tx(t.opsActionStart, { subject: a.subject ?? '' });
  if (a.key.startsWith('complete-')) return tx(t.opsActionComplete, { subject: a.subject ?? '' });
  if (a.key === 'record-inspection') return t.opsActionRecordInspection;
  if (a.key.startsWith('rework-')) return t.opsActionCreateRework;
  return a.label;
}

function opsActionReason(t: Dict, a: { key: string; reason: string | null; requiredPermission: string }): string | null {
  if (!a.reason) return null;
  if (a.reason.startsWith('Requires ') && a.reason.endsWith('.')) {
    const generic = a.reason === `Requires ${a.requiredPermission}.`;
    if (generic) return tx(t.opsReasonRequires, { permission: a.requiredPermission });
    if (a.reason === 'Requires an accepted case with at least one linked asset.') return t.opsReasonHandoffRequires;
    if (a.reason === 'Requires an assignee and satisfied dependencies.') return t.opsReasonStartRequires;
    if (a.reason === 'Requires an accepted case.') return t.opsReasonInspectionAccepted;
  }
  if (a.reason.includes('suspended')) return t.opsReasonOrgSuspended;
  if (a.reason === 'Only draft cases can be submitted.') return t.opsReasonSubmitDraft;
  if (a.reason === 'Only submitted cases await decision.') return t.opsReasonDecideSubmitted;
  if (a.reason === 'Case is terminal.') return t.opsReasonCaseTerminal;
  if (a.reason.startsWith('Task is ') && a.reason.endsWith('.')) {
    return tx(t.opsReasonTaskStatus, { status: opsTaskStatusLabel(t, a.reason.slice(8, -1)) });
  }
  return a.reason;
}

function opsSectionLabel(t: Dict, key: string): string {
  switch (key) {
    case 'assets': return t.files;
    case 'handoffs': return t.handoffPanel;
    case 'production': return t.production;
    case 'quality': return t.quality;
    case 'reviews': return t.reviewRequests;
    case 'tickets': return t.tickets;
    case 'shipments': return t.shipments;
    case 'finance': return t.invoices;
    case 'inventory': return t.inventory;
    default: return key;
  }
}

function OperationsSection({ caseId, orgId }: { caseId: string; orgId: string }) {
  const { t, lang } = useLang();
  const over = useApi<{
    status: string; stage: string; writesBlocked: boolean;
    assets: { total: number; latestVersion: number } | null;
    handoffs: { total: number; active: number } | null;
    production: { open: number } | null;
    quality: { latest: { verdict: string }[]; failsWithoutRework: { inspectionId: string }[] } | null;
    reviews: { open: number } | null;
    tickets: { open: number } | null;
    shipments: { total: number } | null;
    finance: { total: number } | null;
    inventory: { movements: number; activeReservations: number } | null;
    blockers: { code: string; severity: string; message: string; href: string; resolvableByMe: boolean; subject?: string | null; detail?: string | null; count?: number | null }[];
    nextActions: { key: string; label: string; allowed: boolean; reason: string | null; href: string; requiredPermission: string; subject?: string | null }[];
    unavailable: string[];
  }>(`/cases/${caseId}/operations/overview`);
  void orgId;
  const stage = over.data ? opsStageLabel(t, over.data.stage) : '';
  return (
    <Section
      title={t.opsOverview}
      anchor="case-operations"
      hint={over.data ? `${t.opsStage}: ${stage}` : undefined}
      action={over.data ? <Pill tone={over.data.writesBlocked ? 'warn' : 'ok'}>{stage}</Pill> : undefined}
    >
      {over.loading ? (
        <Skeleton lines={3} />
      ) : over.error ? (
        <ErrorBox error={over.error} onRetry={over.refresh} />
      ) : over.data ? (
        <>
          {over.data.writesBlocked ? (
            <p className="mb-3 rounded-[var(--r-sm)] border border-[var(--warn)] bg-[var(--warn-soft)] px-3 py-2 text-xs font-semibold st-warn">{t.opsWritesBlocked}</p>
          ) : null}
          <div className="grid gap-4 md:grid-cols-2">
            <div>
              <h3 className="mb-1.5 text-[0.68rem] font-semibold st-faint">{t.opsBlockers}</h3>
              {over.data.blockers.length === 0 ? (
                <p className="text-xs st-mute">{t.opsNoBlockers}</p>
              ) : (
                <ul className="flex flex-col gap-1.5">
                  {over.data.blockers.map((b) => (
                    <li key={b.code} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-xs">
                      <span className="flex items-start gap-2">
                        <span className="shrink-0">
                          <Pill tone={b.severity === 'blocking' ? 'err' : 'warn'}>
                            {b.severity === 'blocking' ? t.opsBlocking : t.opsAttention}
                          </Pill>
                        </span>
                        <span className="min-w-0 flex-1">
                          {opsBlockerText(t, b, lang)}{' '}
                          <a href={b.href} className="font-semibold underline decoration-dotted underline-offset-4 hover:text-[var(--accent-ink)]">
                            {t.openRecord}
                          </a>
                        </span>
                      </span>
                    </li>
                  ))}
                </ul>
              )}
            </div>
            <div>
              <h3 className="mb-1.5 text-[0.68rem] font-semibold st-faint">{t.opsNextActions}</h3>
              {over.data.nextActions.length === 0 ? (
                <p className="text-xs st-mute">{t.opsNoActions}</p>
              ) : (
                <ul className="flex flex-col gap-1">
                  {over.data.nextActions.map((a) => (
                    <li key={a.key} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs">
                      {a.allowed ? (
                        <a href={a.href} className="inline-flex min-h-[44px] items-center font-semibold underline decoration-dotted underline-offset-4 hover:text-[var(--accent-ink)]">
                          {opsActionLabel(t, a)}
                        </a>
                      ) : (
                        <span className="st-faint">{opsActionLabel(t, a)}{opsActionReason(t, a) ? ` — ${opsActionReason(t, a)}` : ''}</span>
                      )}
                    </li>
                  ))}
                </ul>
              )}
            </div>
          </div>
          {over.data.unavailable.length > 0 ? (
            <p className="mt-3 text-xs st-faint">
              {t.opsUnavailableSections}: {over.data.unavailable.map((k) => opsSectionLabel(t, k)).join(', ')}
            </p>
          ) : null}
        </>
      ) : null}
    </Section>
  );
}

/** Batch83: case-scoped design handoffs (exact versions, receiving tasks,
 *  cancel via the existing endpoint). Creation lives in Digital Studio. */
function HandoffsSection({ caseId, orgId, onChanged }: { caseId: string; orgId: string; onChanged: () => void }) {
  const { t, lang } = useLang();
  const list = useApi<{ handoffId: string; assetVersion: number; taskId: string | null; supersedesHandoffId: string | null; note: string | null; status: string; createdAtUtc: string; sourceRevisionNumber?: number | null }[]>(`/cases/${caseId}/handoffs`);
  const [busy, setBusy] = useState(false);
  const [submitError, setSubmitError] = useState<unknown>(null);
  void lang;

  async function cancel(handoffId: string) {
    if (busy) return;
    setBusy(true);
    setSubmitError(null);
    try {
      await api(`/cases/${caseId}/handoffs/${handoffId}/cancel`, { method: 'POST' });
      list.refresh();
      onChanged();
    } catch (err) {
      setSubmitError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Section
      title={t.handoffPanel}
      anchor="case-handoffs"
      hint={list.data ? `${list.data.length}` : undefined}
      action={
        <Link
          to={`/org/${orgId}/studio?caseId=${caseId}`}
          className="min-h-[44px] text-xs font-semibold underline decoration-dotted underline-offset-4 hover:text-[var(--accent-ink)]"
        >
          {t.opsViewStudio}
        </Link>
      }
    >
      {list.loading ? (
        <Skeleton lines={2} />
      ) : list.error ? (
        <ErrorBox error={list.error} onRetry={list.refresh} />
      ) : (list.data ?? []).length === 0 ? (
        <Empty>{t.opsEmptyHandoffs}</Empty>
      ) : (
        <>
          {submitError ? <ErrorBox error={submitError} /> : null}
          <ul className="flex flex-col gap-1.5">
            {(list.data ?? []).map((h) => (
              <li key={h.handoffId} className="tnum rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 text-xs transition-colors hover:border-[var(--border-strong)]">
                <p>
                  <span className="font-semibold">v{h.assetVersion}</span> · {h.status}{h.sourceRevisionNumber != null ? ` · r${h.sourceRevisionNumber}` : ''} · {formatDateTime(h.createdAtUtc, lang)}
                </p>
                {h.note ? <p className="mt-0.5 whitespace-pre-wrap break-words">{h.note}</p> : null}
                <div className="mt-1 flex flex-wrap items-center gap-1.5">
                  {h.taskId ? (
                    <a href={`#task-${h.taskId}`} className="inline-flex min-h-[44px] items-center text-xs font-semibold underline underline-offset-4">
                      {t.opsOpenTask}
                    </a>
                  ) : null}
                  {h.status === 'Active' ? (
                    <SecondaryButton type="button" className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs" disabled={busy} onClick={() => void cancel(h.handoffId)}>
                      {t.opsCancelHandoff}
                    </SecondaryButton>
                  ) : null}
                </div>
              </li>
            ))}
          </ul>
        </>
      )}
    </Section>
  );
}

interface ProdOperation {
  operationId: string;
  taskId: string;
  type: string;
  status: string;
  equipmentId?: string | null;
  operatorMembershipId?: string | null;
  startedAtUtc?: string | null;
  completedAtUtc?: string | null;
  outcome?: string | null;
  movementId?: string | null;
  createdAtUtc: string;
}

/** Batch84: manufacturing traveler rows for one task. Recorded steps only —
 *  start/complete/skip through the existing ManufacturingService; no planned
 *  durations, no mandatory workflow. */
function TaskOperations({ caseId, taskId, finished, onChanged }: {
  caseId: string; taskId: string; finished: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const [open, setOpen] = useState(false);
  const [type, setType] = useState('');
  const [outcome, setOutcome] = useState('');
  const [acting, setActing] = useState<string | null>(null);
  // Skipping a recorded step is destructive (terminal state): confirm first.
  const [confirmSkip, setConfirmSkip] = useState<ProdOperation | null>(null);
  const list = useApi<ProdOperation[]>(open ? `/cases/${caseId}/tasks/${taskId}/operations` : null);
  const mutation = useMutation();

  function refresh() {
    list.refresh();
    onChanged();
  }

  function add(event: React.FormEvent) {
    event.preventDefault();
    const value = type.trim();
    if (!value) return;
    void mutation.run(
      () =>
        api(`/cases/${caseId}/tasks/${taskId}/operations`, {
          method: 'POST',
          body: JSON.stringify({ type: value }),
        }).then(() => setType('')),
      refresh,
    );
  }

  function transition(op: ProdOperation, action: 'start' | 'complete' | 'skip') {
    const suffix = action === 'start' ? 'start' : action === 'complete' ? 'complete' : 'skip';
    const body = action === 'start'
      ? {}
      : action === 'complete'
        ? { outcome: outcome.trim() || null }
        : { reason: outcome.trim() || 'skipped' };
    setActing(op.operationId);
    void mutation.run(
      () =>
        api(`/cases/${caseId}/tasks/${taskId}/operations/${op.operationId}/${suffix}`, {
          method: 'POST',
          body: JSON.stringify(body),
        }).then(() => setOutcome('')),
      () => { setActing(null); refresh(); },
    );
  }

  const pending = (list.data ?? []).filter((o) => o.status === 'Pending' || o.status === 'InProgress').length;

  return (
    <div className="mt-2 border-t border-[var(--border)] pt-2">
      <button
        type="button"
        onClick={() => setOpen((v) => !v)}
        aria-expanded={open}
        className="tnum inline-flex min-h-[44px] items-center gap-1.5 text-xs font-semibold st-mute hover:text-[var(--ink)]"
      >
        {t.opsOperations}{pending > 0 ? ` (${pending})` : ''}
      </button>
      {open ? (
        list.loading && !list.data ? (
          <Skeleton lines={2} />
        ) : list.error && !list.data ? (
          <ErrorBox error={list.error} onRetry={list.refresh} />
        ) : (
          <>
            {(list.data ?? []).length > 0 ? (
              <ul className="mt-1.5 flex flex-col gap-1.5">
                {list.data!.map((o) => (
                  <li key={o.operationId} className="tnum rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-xs">
                    <p>
                      <span className="font-semibold">{o.type}</span> · {o.status}
                      {o.startedAtUtc ? ` · ${formatDateTime(o.startedAtUtc, lang)}` : ''}
                      {o.completedAtUtc ? ` → ${formatDateTime(o.completedAtUtc, lang)}` : ''}
                    </p>
                    {o.outcome ? <p className="mt-0.5 whitespace-pre-wrap break-words">{o.outcome}</p> : null}
                    {!finished && (o.status === 'Pending' || o.status === 'InProgress') ? (
                      <span className="mt-1 flex flex-wrap items-center gap-1.5">
                        {o.status === 'Pending' ? (
                          <SecondaryButton type="button" className="!min-h-[44px] !py-1 text-xs" disabled={acting === o.operationId} onClick={() => transition(o, 'start')}>
                            {t.opStart}
                          </SecondaryButton>
                        ) : null}
                        <SecondaryButton type="button" className="!min-h-[44px] !py-1 text-xs" disabled={acting === o.operationId} onClick={() => transition(o, 'complete')}>
                          {t.opFinish}
                        </SecondaryButton>
                        {o.status === 'Pending' ? (
                          <SecondaryButton type="button" className="!min-h-[44px] !py-1 text-xs" disabled={acting === o.operationId} onClick={() => setConfirmSkip(o)}>
                            {t.opSkip}
                          </SecondaryButton>
                        ) : null}
                      </span>
                    ) : null}
                  </li>
                ))}
              </ul>
            ) : (
              <p className="mt-1.5 text-xs st-mute">{t.opEmpty}</p>
            )}
            {!finished ? (
              <form onSubmit={add} className="mt-1.5 flex flex-col gap-1.5 sm:flex-row">
                <TextInput value={type} onChange={(e) => setType(e.target.value)} placeholder={t.opTypePh} maxLength={64} aria-label={t.opTypePh} className="flex-1" />
                <SecondaryButton type="submit" disabled={!type.trim()}>{t.opAdd}</SecondaryButton>
              </form>
            ) : null}
            <input
              className="mt-1.5 min-h-[44px] w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1 text-xs"
              placeholder={t.opOutcomePh}
              maxLength={1000}
              value={outcome}
              onChange={(e) => setOutcome(e.target.value)}
              aria-label={t.opOutcomePh}
            />
            {list.error ? <div className="mt-1.5"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
            {mutation.error ? <div className="mt-1.5"><ErrorBox error={mutation.error} onRetry={mutation.clearError} /></div> : null}
            {confirmSkip ? (
              <ConfirmDialog
                title={t.opSkip}
                body={<span>{confirmSkip.type}</span>}
                confirmLabel={t.opSkip}
                cancelLabel={t.cancel}
                busy={acting === confirmSkip.operationId}
                onConfirm={() => {
                  const target = confirmSkip;
                  setConfirmSkip(null);
                  transition(target, 'skip');
                }}
                onCancel={() => setConfirmSkip(null)}
              />
            ) : null}
          </>
        )
      ) : null}
    </div>
  );
}

interface InspectionObservation {
  observationId: string;
  item: string;
  observedValue: string;
  unit?: string | null;
  reference?: string | null;
  result?: string | null;
  evidenceAssetId?: string | null;
  inspectorMembershipId: string;
  createdAtUtc: string;
}

/** Batch84: per-item QC observations on an inspection. Append-only evidence;
 *  measured values stay separate from evaluation. No tolerances anywhere. */
function InspectionObservations({ caseId, inspectionId, canRecord }: {
  caseId: string; inspectionId: string; canRecord: boolean;
}) {
  const { t, lang } = useLang();
  const [open, setOpen] = useState(false);
  const [item, setItem] = useState('');
  const [value, setValue] = useState('');
  const list = useApi<InspectionObservation[]>(open ? `/cases/${caseId}/inspections/${inspectionId}/observations` : null);
  const mutation = useMutation();

  function add(event: React.FormEvent) {
    event.preventDefault();
    const itemText = item.trim();
    const valueText = value.trim();
    if (!itemText || !valueText) return;
    void mutation.run(
      () =>
        api(`/cases/${caseId}/inspections/${inspectionId}/observations`, {
          method: 'POST',
          body: JSON.stringify({ item: itemText.slice(0, 120), observedValue: valueText.slice(0, 200) }),
        }).then(() => { setItem(''); setValue(''); }),
      list.refresh,
    );
  }

  return (
    <div className="mt-2 border-t border-[var(--border)] pt-2">
      <button
        type="button"
        onClick={() => setOpen((v) => !v)}
        aria-expanded={open}
        className="tnum inline-flex min-h-[44px] items-center gap-1.5 text-xs font-semibold st-mute hover:text-[var(--ink)]"
      >
        {t.opsObservations}{(list.data ?? []).length > 0 ? ` (${(list.data ?? []).length})` : ''}
      </button>
      {open ? (
        list.loading && !list.data ? (
          <Skeleton lines={2} />
        ) : list.error && !list.data ? (
          <ErrorBox error={list.error} onRetry={list.refresh} />
        ) : (
          <>
            {(list.data ?? []).length > 0 ? (
              <ul className="mt-1.5 flex flex-col gap-1.5">
                {list.data!.map((o) => (
                  <li key={o.observationId} className="tnum rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-xs">
                    <p>
                      <span className="font-semibold">{o.item}</span>: {o.observedValue}
                      {o.unit ? ` ${o.unit}` : ''}
                      {o.result ? <span className="ms-1.5"><Pill tone={o.result === 'Pass' ? 'ok' : o.result === 'Fail' ? 'err' : 'mute'}>{o.result === 'Pass' ? t.verdictPass : o.result === 'Fail' ? t.verdictFail : o.result}</Pill></span> : null}
                    </p>
                    {o.reference ? <p className="mt-0.5 text-xs st-faint">{t.opsReference}: {o.reference}</p> : null}
                    <p className="mt-0.5 text-xs st-faint">{formatDateTime(o.createdAtUtc, lang)}</p>
                  </li>
                ))}
              </ul>
            ) : (
              <p className="mt-1.5 text-xs st-mute">{t.opsNoObservations}</p>
            )}
            {canRecord ? (
              <form onSubmit={add} className="mt-1.5 flex flex-col gap-1.5 sm:flex-row">
                <TextInput value={item} onChange={(e) => setItem(e.target.value)} placeholder={t.opsObservationItemPh} maxLength={120} aria-label={t.opsObservationItemPh} className="flex-1 !min-h-[44px] !py-1 text-xs" />
                <TextInput value={value} onChange={(e) => setValue(e.target.value)} placeholder={t.opsObservedValuePh} maxLength={200} aria-label={t.opsObservedValuePh} className="flex-1 !min-h-[44px] !py-1 text-xs" />
                <SecondaryButton type="submit" disabled={!item.trim() || !value.trim()}>{t.opAdd}</SecondaryButton>
              </form>
            ) : null}
            {list.error ? <div className="mt-1.5"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
            {mutation.error ? <div className="mt-1.5"><ErrorBox error={mutation.error} onRetry={mutation.clearError} /></div> : null}
          </>
        )
      ) : null}
    </div>
  );
}

function ProductionSection({ caseId, orgId, caseStatus, onChanged }: { caseId: string; orgId: string; caseStatus?: string; onChanged: () => void }) {
  const { t, lang } = useLang();
  const permissions = usePermissions(orgId);
  const can = permissions.can;
  const canManageTasks = can('tasks.update');
  const canCreateTasks = can('tasks.create');
  const canCancelTasks = can('tasks.cancel');
  const canInspect = can('quality.inspect');
  const canReadQuality = can('quality.read');
  // G49: re-render formatted dates when the display timezone changes.
  useDisplayPrefs();
  const [title, setTitle] = useState('');
  const [assignee, setAssignee] = useState('');
  const [requiredSkill, setRequiredSkill] = useState('');
  const [dueDate, setDueDate] = useState('');
  const [priority, setPriority] = useState('Normal');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [noteFor, setNoteFor] = useState<string | null>(null);
  const [noteText, setNoteText] = useState('');
  const [cancelTaskId, setCancelTaskId] = useState<string | null>(null);
  const [editor, setEditor] = useState<ProdTask | null>(null);
  const [editTitle, setEditTitle] = useState('');
  const [editNotes, setEditNotes] = useState('');
  const [editDue, setEditDue] = useState('');
  const [editClearDue, setEditClearDue] = useState(false);
  const [editPriority, setEditPriority] = useState('Normal');
  // Single-level subtasks: which parents are expanded + per-parent create drafts.
  // Tasks render from the already-loaded case list (no N+1); the toggle shows
  // the live done/total count. Deep links (#task-<id>) auto-expand the parent.
  const [openSubs, setOpenSubs] = useState<Record<string, boolean>>({});
  const [subDrafts, setSubDrafts] = useState<Record<string, { title: string; assignee: string; due: string; priority: string }>>({});
  const location = useLocation();

  function childrenOf(parentId: string): ProdTask[] {
    return (tasks.data?.items ?? []).filter((x) => x.parentTaskId === parentId);
  }

  function subDraft(parentId: string) {
    return subDrafts[parentId] ?? { title: '', assignee: '', due: '', priority: 'Normal' };
  }

  function setSubDraft(parentId: string, patch: Partial<{ title: string; assignee: string; due: string; priority: string }>) {
    setSubDrafts((prev) => ({ ...prev, [parentId]: { ...subDraft(parentId), ...patch } }));
  }

  async function createSubtask(parentId: string) {
    const draft = subDraft(parentId);
    if (!draft.title.trim() || busy) return;
    await run(() => api(`/tasks/${parentId}/subtasks`, {
      method: 'POST',
      body: JSON.stringify({
        title: draft.title.trim(),
        notes: null,
        assignedMembershipId: draft.assignee || null,
        dueDate: draft.due || null,
        requiredSkillId: null,
        priority: draft.priority,
      }),
    })).then((r) => {
      if (r !== undefined) {
        setSubDrafts((prev) => {
          const next = { ...prev };
          delete next[parentId];
          return next;
        });
      }
    });
  }

  // Deep-link target expansion runs from an effect placed after the task list
  // loads (see below): the deps reference tasks.data.
  function openEditor(task: ProdTask) {
    setEditor(task);
    setEditTitle(task.title);
    setEditNotes(task.notes ?? '');
    setEditDue(task.dueDate ?? '');
    setEditClearDue(false);
    setEditPriority(task.priority ?? 'Normal');
  }

  async function saveEdit() {
    if (!editor || busy || !editTitle.trim()) return;
    const ok = await saveTask(editor.taskId, {
      title: editTitle,
      notes: editNotes,
      dueDate: editDue || null,
      clearDueDate: editClearDue,
      priority: editPriority,
    });
    if (ok) setEditor(null);
  }

  function cancelTarget() {
    return tasks.data?.items.find((t) => t.taskId === cancelTaskId) ?? null;
  }
  // Unlinking a subtask severs its parent edge (destructive): confirm first.
  const [unlinkTarget, setUnlinkTarget] = useState<ProdTask | null>(null);
  const [verdict, setVerdict] = useState<'Pass' | 'Fail'>('Pass');
  const [reason, setReason] = useState('');

  const tasks = useApi<{ items: ProdTask[]; total: number }>(
    permissions.ready && can('tasks.read') ? `/cases/${caseId}/tasks?page=1&pageSize=100` : null,
  );
  const inspections = useApi<Inspection[]>(
    permissions.ready && canReadQuality ? `/cases/${caseId}/inspections` : null,
  );
  const roster = useApi<RosterMember[]>(
    permissions.ready && can('users.read') ? `/orgs/${orgId}/members` : null,
  );
  const skills = useApi<{ skillId: string; name: string }[]>(
    permissions.ready && can('users.read') ? `/orgs/${orgId}/skills` : null,
  );

  // Per-task optimistic concurrency: the task read carries each row's RowVersion;
  // field edits echo it back so a stale editor gets a 409 instead of overwriting
  // a colleague's change. Every successful list read replaces the map.
  const taskTokens = useRef(new Map<string, string | null>());
  useEffect(() => {
    if (!tasks.data) return;
    const next = new Map<string, string | null>();
    for (const row of tasks.data.items) next.set(row.taskId, rowToken(row));
    taskTokens.current = next;
  }, [tasks.data]);
  const [conflict, setConflict] = useState(false);
  const [reloading, setReloading] = useState(false);

  const skillName = (id?: string | null) =>
    skills.data?.find((s) => s.skillId === id)?.name ?? (id ? id.slice(0, 8) : '—');

  const memberName = (id?: string | null) =>
    roster.data?.find((m) => m.membershipId === id)?.userName ?? (id ? id.slice(0, 8) : t.unassigned);

  // Deep links into a subtask expand its parent so the anchor exists for the
  // case-level scroll poller to find.
  useEffect(() => {
    const match = /^#task-(.+)$/.exec(location.hash);
    if (!match || !tasks.data) return;
    const target = tasks.data.items.find((x) => x.taskId === match[1]);
    if (target?.parentTaskId) {
      const pid: string = target.parentTaskId;
      setOpenSubs((prev) => (prev[pid] ? prev : { ...prev, [pid]: true }));
    }
  }, [location.hash, tasks.data]);

  async function run<T>(fn: () => Promise<T>): Promise<T | undefined> {
    setBusy(true);
    setError(null);
    try {
      const result = await fn();
      tasks.refresh();
      inspections.refresh();
      onChanged();
      return result;
    } catch (err) {
      setError(err);
      return undefined;
    } finally {
      setBusy(false);
    }
  }

  /** Field edit / parent unlink PUT. Returns false on every failure so callers
   * only close their editor on success; a 409 opens the conflict notice with
   * the edits still in place. The token is read here, not captured at open. */
  async function saveTask(taskId: string, body: Record<string, unknown>): Promise<boolean> {
    setBusy(true);
    setError(null);
    try {
      await api(`/tasks/${taskId}`, {
        method: 'PUT',
        body: JSON.stringify({
          ...body,
          expectedRowVersion: taskTokens.current.get(taskId) ?? null,
        }),
      });
      tasks.refresh();
      inspections.refresh();
      onChanged();
      return true;
    } catch (err) {
      if (isConflictError(err)) setConflict(true);
      else setError(err);
      return false;
    } finally {
      setBusy(false);
    }
  }

  /** Reload the task list once so the stored tokens are current, then refresh
   * the view. Open editors keep their entries. */
  async function reloadTasks() {
    setReloading(true);
    try {
      const fresh = await api<{ items: ProdTask[]; total: number }>(
        `/cases/${caseId}/tasks?page=1&pageSize=100`,
      );
      const next = new Map<string, string | null>();
      for (const row of fresh.items) next.set(row.taskId, rowToken(row));
      taskTokens.current = next;
      setConflict(false);
    } catch {
      /* keep the previous tokens; the notice stays open */
    } finally {
      setReloading(false);
    }
    tasks.refresh();
  }

  const canProduce = caseStatus === 'Accepted' && can('tasks.read');

  const statusLabel = (s: string) =>
    s === 'Open' ? t.taskOpen : s === 'InProgress' ? t.taskInProgress : s === 'Blocked' ? t.taskBlocked
      : s === 'Completed' ? t.taskCompleted : s === 'Cancelled' ? t.taskCancelled : s;

  const priorityLabel = (p: string) =>
    p === 'Low' ? t.prioLow : p === 'High' ? t.prioHigh : p === 'Urgent' ? t.prioUrgent : t.prioNormal;

  const priorityTone = (p: string): 'err' | 'warn' | 'mute' =>
    p === 'Urgent' ? 'err' : p === 'High' ? 'warn' : 'mute';

  return (
    <Section
      title={t.production}
      anchor="case-production"
      hint={t.productionHint}
      action={
        <Link
          to="job-pack"
          className="min-h-[44px] text-xs font-semibold underline decoration-dotted underline-offset-4 hover:text-[var(--accent-ink)]"
        >
          {t.jobPack}
        </Link>
      }
    >
      {error ? <div className="mb-2"><ErrorBox error={error} /></div> : null}
      {cancelTarget() ? (
        <ConfirmDialog
          title={t.taskCancel}
          body={<span className="font-medium">{cancelTarget()!.title}</span>}
          confirmLabel={t.taskCancel}
          cancelLabel={t.cancel}
          busy={busy}
          onConfirm={() => {
            const id = cancelTarget()!.taskId;
            setCancelTaskId(null);
            void run(() => api(`/tasks/${id}/cancel`, { method: 'POST' }));
          }}
          onCancel={() => setCancelTaskId(null)}
        />
      ) : null}
      {unlinkTarget ? (
        <ConfirmDialog
          title={t.unlinkSubtask}
          body={<span className="font-medium">{unlinkTarget.title}</span>}
          confirmLabel={t.unlinkSubtask}
          cancelLabel={t.cancel}
          busy={busy}
          onConfirm={() => {
            const target = unlinkTarget;
            setUnlinkTarget(null);
            void saveTask(target.taskId, {
              title: null, notes: null, dueDate: null, clearDueDate: false,
              priority: null, parentTaskId: null, clearParent: true,
            });
          }}
          onCancel={() => setUnlinkTarget(null)}
        />
      ) : null}
      {editor ? (
        <Dialog title={t.editTask} onClose={() => setEditor(null)}>
          <div className="grid gap-2.5">
            <Field label={t.taskTitle}>
              <TextInput value={editTitle} onChange={(e) => setEditTitle(e.target.value)} maxLength={200} aria-label={t.taskTitle} />
            </Field>
            <Field label={t.notes}>
              <TextInput value={editNotes} onChange={(e) => setEditNotes(e.target.value)} maxLength={2000} aria-label={t.notes} />
            </Field>
            <div className="grid gap-2.5 sm:grid-cols-2">
              <Field label={t.dueDate}>
                <div className="flex items-center gap-1.5">
                  <DateInput
                    
                    value={editDue}
                    onChange={(e) => { setEditDue(e.target.value); setEditClearDue(e.target.value === ''); }}
                    aria-label={t.dueDate}
                    className="tnum flex-1"
                    dir="ltr"
                  />
                  {(editDue || editor.dueDate) && !editClearDue ? (
                    <SecondaryButton
                      type="button"
                      disabled={busy}
                      onClick={() => { setEditDue(''); setEditClearDue(true); }}
                    >
                      {t.clearDueDate}
                    </SecondaryButton>
                  ) : null}
                </div>
              </Field>
              <Field label={t.priority}>
                <Select value={editPriority} onChange={(e) => setEditPriority(e.target.value)} aria-label={t.priority}>
                  <option value="Low">{t.prioLow}</option>
                  <option value="Normal">{t.prioNormal}</option>
                  <option value="High">{t.prioHigh}</option>
                  <option value="Urgent">{t.prioUrgent}</option>
                </Select>
              </Field>
            </div>
          </div>
          <div className="mt-4 flex flex-wrap justify-end gap-2">
            <SecondaryButton type="button" disabled={busy} onClick={() => setEditor(null)}>
              {t.cancel}
            </SecondaryButton>
            <Button type="button" disabled={busy || !editTitle.trim()} onClick={saveEdit}>
              {t.saveChanges}
            </Button>
          </div>
        </Dialog>
      ) : null}
      {conflict ? (
        <ConflictDialog
          busy={reloading}
          onReload={() => void reloadTasks()}
          onStay={() => setConflict(false)}
        />
      ) : null}

      <h3 className="mb-2 flex items-center gap-2 text-sm font-semibold">
        {t.tasks}
        <span className="tnum rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2 py-0.5 text-xs font-semibold st-faint">
          {tasks.data?.total ?? '—'}
        </span>
      </h3>
      {canProduce && canCreateTasks ? (
        <form
          className="mb-3 grid gap-2 sm:grid-cols-2 lg:grid-cols-[1fr_170px_150px_150px_130px_auto]"
          onSubmit={(e) => {
            e.preventDefault();
            if (!title.trim() || busy) return;
            void run(() => api(`/cases/${caseId}/tasks`, {
              method: 'POST',
              body: JSON.stringify({
                title: title.trim(),
                notes: null,
                assignedMembershipId: assignee || null,
                dueDate: dueDate || null,
                requiredSkillId: requiredSkill || null,
                priority,
              }),
            })).then((r) => { if (r !== undefined) { setTitle(''); setAssignee(''); setRequiredSkill(''); setDueDate(''); setPriority('Normal'); } });
          }}
        >
          <TextInput value={title} onChange={(e) => setTitle(e.target.value)} placeholder={t.taskTitlePh} maxLength={200} aria-label={t.createTask} />
          <Select value={assignee} onChange={(e) => setAssignee(e.target.value)} aria-label={t.assigneeLabel}>
            <option value="">{t.unassigned}</option>
            {(roster.data ?? []).map((m) => (
              <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>
            ))}
          </Select>
          {skills.data ? (
            <Select value={requiredSkill} onChange={(e) => setRequiredSkill(e.target.value)} aria-label={t.requiredSkill}>
              <option value="">{t.noRequiredSkill}</option>
              {skills.data.map((s) => (
                <option key={s.skillId} value={s.skillId}>{s.name}</option>
              ))}
            </Select>
          ) : null}
          <DateInput  value={dueDate} onChange={(e) => setDueDate(e.target.value)} aria-label={t.dueDate} className="tnum" dir="ltr" />
          <Select value={priority} onChange={(e) => setPriority(e.target.value)} aria-label={t.priority}>
            <option value="Low">{t.prioLow}</option>
            <option value="Normal">{t.prioNormal}</option>
            <option value="High">{t.prioHigh}</option>
            <option value="Urgent">{t.prioUrgent}</option>
          </Select>
          <Button type="submit" disabled={busy || !title.trim()}>{t.createTask}</Button>
        </form>
      ) : null}

      {tasks.loading && !tasks.data ? (
        <Skeleton lines={2} />
      ) : tasks.error && !tasks.data ? (
        <ErrorBox error={tasks.error} onRetry={tasks.refresh} />
      ) : !tasks.data || tasks.data.items.length === 0 ? (
        <div className="mb-3"><Empty>{t.noTasks}</Empty></div>
      ) : (
        <>
        {tasks.error ? <div className="mb-2"><ErrorBox error={tasks.error} onRetry={tasks.refresh} /></div> : null}
        <ul className="mb-3 flex flex-col gap-2">
          {tasks.data.items.filter((t) => !t.parentTaskId).map((task) => {
            const kids = childrenOf(task.taskId);
            const kidsDone = kids.filter((k) => k.status === 'Completed').length;
            const subsOpen = !!openSubs[task.taskId];
            const canHaveSubs = task.status !== 'Completed' && task.status !== 'Cancelled';
            const draft = subDraft(task.taskId);
            return (
            <li
              key={task.taskId}
              id={`task-${task.taskId}`}
              className={`rounded-[var(--r-md)] border border-[var(--border)] border-s-[3px] bg-[var(--surface)] px-3 py-2.5 text-sm shadow-[var(--shadow-1)] transition-colors hover:border-[var(--border-strong)] ${
                task.status === 'Blocked' ? 'border-s-[var(--err)]'
                : task.status === 'Completed' ? 'border-s-[var(--ok)]'
                : task.status === 'InProgress' ? 'border-s-[var(--info)]'
                : task.status === 'Cancelled' ? 'border-s-[var(--ink-3)]'
                : 'border-s-[var(--accent)]'
              }`}
            >
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="min-w-0 grow basis-48">
                  <span className="break-words font-semibold">{task.title}</span>
                  <span className="tnum block break-words text-xs st-faint">
                    {memberName(task.assignedMembershipId)}
                    {task.kind === 'Rework' ? ` · ${t.kindRework}` : ''}
                    {task.requiredSkillId ? ` · ${t.requiredSkill}: ${skillName(task.requiredSkillId)}` : ''}
                    {task.dueDate ? ` · ${t.dueDate}: ${formatDateOnly(task.dueDate, lang, { dateStyle: 'medium' })}` : null}
                  </span>
                  {task.statusNote ? <span className="mt-0.5 block text-xs">{task.statusNote}</span> : null}
                  {task.kind === 'Rework' && task.sourceInspectionId ? (
                    <span className="mt-0.5 block text-xs">
                      <a href={`#inspection-${task.sourceInspectionId}`} className="underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)]">
                        {t.inspections}
                      </a>
                    </span>
                  ) : null}
                </span>
                <Pill tone={task.status === 'Completed' ? 'ok' : task.status === 'Blocked' ? 'err' : task.status === 'Cancelled' ? 'mute' : 'info'}>
                  {statusLabel(task.status)}
                </Pill>
                <Pill tone={priorityTone(task.priority ?? 'Normal')}>
                  {priorityLabel(task.priority ?? 'Normal')}
                </Pill>
              </div>
              <div className="mt-2 flex flex-wrap items-center gap-1.5">
                {canManageTasks && task.status === 'Open' ? (
                  <SecondaryButton disabled={busy} onClick={() => void run(() => api(`/tasks/${task.taskId}/start`, { method: 'POST' }))}>{t.taskStart}</SecondaryButton>
                ) : null}
                {canManageTasks && (task.status === 'Open' || task.status === 'InProgress') && noteFor !== task.taskId && noteFor !== task.taskId + ':done' ? (
                  <SecondaryButton disabled={busy} onClick={() => { setNoteFor(task.taskId); setNoteText(''); }}>{t.taskBlock}</SecondaryButton>
                ) : null}
                {canManageTasks && task.status === 'Blocked' ? (
                  <SecondaryButton disabled={busy} onClick={() => void run(() => api(`/tasks/${task.taskId}/unblock`, { method: 'POST' }))}>{t.taskUnblock}</SecondaryButton>
                ) : null}
                {canManageTasks && (task.status === 'Open' || task.status === 'InProgress' || task.status === 'Blocked') && noteFor !== task.taskId && noteFor !== task.taskId + ':done' ? (
                  <SecondaryButton disabled={busy} onClick={() => { setNoteFor(task.taskId + ':done'); setNoteText(''); }}>{t.taskComplete}</SecondaryButton>
                ) : null}
                {canManageTasks ? <SecondaryButton disabled={busy} onClick={() => openEditor(task)}>{t.editTask}</SecondaryButton> : null}
                <details className="inline-block rounded-[var(--r-sm)] border border-[var(--border)]">
                  <summary className="inline-flex min-h-[44px] cursor-pointer items-center px-2.5 text-xs font-semibold st-mute">
                    {t.manageTask}
                  </summary>
                  <div className="flex flex-wrap items-center gap-1.5 border-t border-[var(--border)] px-2 py-1.5">
                    <Select
                      value={task.assignedMembershipId ?? ''}
                      disabled={busy || task.status === 'Completed' || task.status === 'Cancelled'}
                      onChange={(e) => {
                        if (!e.target.value) return;
                        void run(() => api(`/tasks/${task.taskId}/assign`, {
                          method: 'POST',
                          body: JSON.stringify({ membershipId: e.target.value }),
                        }));
                      }}
                      aria-label={`${t.taskReassign}: ${task.title}`}
                      className="!min-h-[44px] !w-auto max-w-[180px] !py-1 text-xs"
                    >
                      <option value="">{t.unassigned}</option>
                      {(roster.data ?? []).map((m) => (
                        <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>
                      ))}
                    </Select>
                    {skills.data && task.status !== 'Completed' && task.status !== 'Cancelled' ? (
                      <Select
                        value={task.requiredSkillId ?? ''}
                        disabled={busy}
                        onChange={(e) => {
                          void run(() => api(`/tasks/${task.taskId}/required-skill`, {
                            method: 'POST',
                            body: JSON.stringify({ skillId: e.target.value || null }),
                          }));
                        }}
                        aria-label={`${t.requiredSkill}: ${task.title}`}
                        className="!min-h-[44px] !w-auto max-w-[180px] !py-1 text-xs"
                      >
                        <option value="">{t.noRequiredSkill}</option>
                        {skills.data.map((s) => (
                          <option key={s.skillId} value={s.skillId}>{s.name}</option>
                        ))}
                      </Select>
                    ) : null}
                    {(canManageTasks || canCancelTasks) && (task.status === 'Open' || task.status === 'Blocked') ? (
                      <SecondaryButton disabled={busy} onClick={() => setCancelTaskId(task.taskId)}>{t.taskCancel}</SecondaryButton>
                    ) : null}
                  </div>
                </details>
              </div>
              {noteFor === task.taskId || noteFor === task.taskId + ':done' ? (
                <form
                  className="mt-2 flex flex-col gap-2 sm:flex-row"
                  onSubmit={(e) => {
                    e.preventDefault();
                    const done = noteFor.endsWith(':done');
                    const path = done ? `/tasks/${task.taskId}/complete` : `/tasks/${task.taskId}/block`;
                    if (!noteText.trim() || busy) return;
                    void run(() => api(path, { method: 'POST', body: JSON.stringify({ reason: noteText.trim() }) }))
                      .then((r) => { if (r !== undefined) setNoteFor(null); });
                  }}
                >
                  <TextInput value={noteText} onChange={(e) => setNoteText(e.target.value)} placeholder={t.taskNotePh} maxLength={2000} aria-label={t.taskNotePh} className="flex-1" />
                  <Button type="submit" disabled={busy || !noteText.trim()}>{noteFor.endsWith(':done') ? t.taskComplete : t.taskBlock}</Button>
                  <SecondaryButton type="button" onClick={() => setNoteFor(null)}>{t.cancel}</SecondaryButton>
                </form>
              ) : null}
              <TaskChecklist
                taskId={task.taskId}
                finished={task.status === 'Completed' || task.status === 'Cancelled'}
              />
              <TaskDependencies
                taskId={task.taskId}
                finished={task.status === 'Completed' || task.status === 'Cancelled'}
                siblings={(tasks.data?.items ?? []).map((s) => ({ taskId: s.taskId, title: s.title, status: s.status }))}
              />
              <TaskComments
                taskId={task.taskId}
                caseId={caseId}
                finished={task.status === 'Completed' || task.status === 'Cancelled'}
                authorName={memberName}
              />
              <TaskOperations
                caseId={caseId ?? ''}
                taskId={task.taskId}
                finished={task.status === 'Completed' || task.status === 'Cancelled'}
                onChanged={onChanged}
              />
              {(kids.length > 0 || (canProduce && canHaveSubs)) ? (
                <div className="mt-2 border-t border-[var(--border)] pt-2">
                  <SecondaryButton
                    type="button"
                    disabled={busy}
                    aria-expanded={subsOpen}
                    onClick={() => setOpenSubs((prev) => ({ ...prev, [task.taskId]: !prev[task.taskId] }))}
                  >
                    {kids.length > 0
                      ? `${t.subtasks} · ${kidsDone}/${kids.length} ${t.subtasksDone}`
                      : t.addSubtask}
                  </SecondaryButton>
                  {subsOpen ? (
                    <div className="mt-2 flex flex-col gap-1.5">
                      {kids.length > 0 ? (
                        <ul className="flex flex-col gap-1.5">
                          {kids.map((k) => (
                            <li key={k.taskId} id={`task-${k.taskId}`} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5">
                              <div className="flex flex-wrap items-center justify-between gap-1.5">
                                <span className="min-w-0 grow basis-40 break-words">
                                  <span className="block break-words font-medium">{k.title}</span>
                                  <span className="tnum block break-words text-xs st-faint">
                                    {memberName(k.assignedMembershipId)}
                                    {k.dueDate ? ` · ${t.dueDate}: ${formatDateOnly(k.dueDate, lang, { dateStyle: 'medium' })}` : null}
                                  </span>
                                </span>
                                <span className="flex shrink-0 items-center gap-1.5">
                                  <Pill tone={k.status === 'Completed' ? 'ok' : k.status === 'Blocked' ? 'err' : k.status === 'Cancelled' ? 'mute' : 'info'}>
                                    {statusLabel(k.status)}
                                  </Pill>
                                  <Pill tone={priorityTone(k.priority ?? 'Normal')}>
                                    {priorityLabel(k.priority ?? 'Normal')}
                                  </Pill>
                                </span>
                              </div>
                              <div className="mt-1.5 flex flex-wrap items-center gap-1.5">
                                {k.status === 'Open' ? (
                                  <SecondaryButton disabled={busy} onClick={() => void run(() => api(`/tasks/${k.taskId}/start`, { method: 'POST' }))}>{t.taskStart}</SecondaryButton>
                                ) : null}
                                {k.status === 'Blocked' ? (
                                  <SecondaryButton disabled={busy} onClick={() => void run(() => api(`/tasks/${k.taskId}/unblock`, { method: 'POST' }))}>{t.taskUnblock}</SecondaryButton>
                                ) : null}
                                {(k.status === 'Open' || k.status === 'InProgress' || k.status === 'Blocked') && noteFor !== k.taskId && noteFor !== k.taskId + ':done' ? (
                                  <SecondaryButton disabled={busy} onClick={() => { setNoteFor(k.taskId); setNoteText(''); }}>{t.taskBlock}</SecondaryButton>
                                ) : null}
                                {(k.status === 'Open' || k.status === 'InProgress' || k.status === 'Blocked') && noteFor !== k.taskId && noteFor !== k.taskId + ':done' ? (
                                  <SecondaryButton disabled={busy} onClick={() => { setNoteFor(k.taskId + ':done'); setNoteText(''); }}>{t.taskComplete}</SecondaryButton>
                                ) : null}
                                <SecondaryButton disabled={busy} onClick={() => openEditor(k)}>{t.editTask}</SecondaryButton>
                                <SecondaryButton
                                  disabled={busy}
                                  onClick={() => setUnlinkTarget(k)}
                                >
                                  {t.unlinkSubtask}
                                </SecondaryButton>
                                {(k.status === 'Open' || k.status === 'Blocked') ? (
                                  <SecondaryButton disabled={busy} onClick={() => setCancelTaskId(k.taskId)}>{t.taskCancel}</SecondaryButton>
                                ) : null}
                              </div>
                              {noteFor === k.taskId || noteFor === k.taskId + ':done' ? (
                                <form
                                  className="mt-1.5 flex flex-col gap-1.5 sm:flex-row"
                                  onSubmit={(e) => {
                                    e.preventDefault();
                                    const done = noteFor.endsWith(':done');
                                    const path = done ? `/tasks/${k.taskId}/complete` : `/tasks/${k.taskId}/block`;
                                    if (!noteText.trim() || busy) return;
                                    void run(() => api(path, { method: 'POST', body: JSON.stringify({ reason: noteText.trim() }) }))
                                      .then((r) => { if (r !== undefined) setNoteFor(null); });
                                  }}
                                >
                                  <TextInput value={noteText} onChange={(e) => setNoteText(e.target.value)} placeholder={t.taskNotePh} maxLength={2000} aria-label={t.taskNotePh} className="flex-1 !min-h-[44px] !py-1 text-xs" />
                                  <Button type="submit" disabled={busy || !noteText.trim()}>{noteFor.endsWith(':done') ? t.taskComplete : t.taskBlock}</Button>
                                  <SecondaryButton type="button" onClick={() => setNoteFor(null)}>{t.cancel}</SecondaryButton>
                                </form>
                              ) : null}
                              <TaskComments
                                taskId={k.taskId}
                                caseId={caseId}
                                finished={k.status === 'Completed' || k.status === 'Cancelled'}
                                authorName={memberName}
                              />
                            </li>
                          ))}
                        </ul>
                      ) : null}
                      {canProduce && canHaveSubs ? (
                        <form
                          className="grid gap-1.5 sm:grid-cols-[1fr_auto_auto_auto]"
                          onSubmit={(e) => {
                            e.preventDefault();
                            void createSubtask(task.taskId);
                          }}
                        >
                          <TextInput value={draft.title} onChange={(e) => setSubDraft(task.taskId, { title: e.target.value })} placeholder={t.addSubtask} maxLength={200} aria-label={t.addSubtask} className="!min-h-[44px] !py-1 text-xs" />
                          <Select value={draft.assignee} onChange={(e) => setSubDraft(task.taskId, { assignee: e.target.value })} aria-label={t.assigneeLabel} className="!min-h-[44px] !w-auto max-w-[140px] !py-1 text-xs">
                            <option value="">{t.unassigned}</option>
                            {(roster.data ?? []).map((m) => (
                              <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>
                            ))}
                          </Select>
                          <DateInput  value={draft.due} onChange={(e) => setSubDraft(task.taskId, { due: e.target.value })} aria-label={t.dueDate} className="tnum !min-h-[44px] !py-1 text-xs" dir="ltr" />
                          <div className="flex flex-wrap gap-1.5">
                            <Select value={draft.priority} onChange={(e) => setSubDraft(task.taskId, { priority: e.target.value })} aria-label={t.priority} className="min-w-0 flex-1 !min-h-[44px] !py-1 text-xs sm:!w-auto sm:flex-none">
                              <option value="Low">{t.prioLow}</option>
                              <option value="Normal">{t.prioNormal}</option>
                              <option value="High">{t.prioHigh}</option>
                              <option value="Urgent">{t.prioUrgent}</option>
                            </Select>
                            <Button type="submit" disabled={busy || !draft.title.trim()}>{t.addSubtask}</Button>
                          </div>
                        </form>
                      ) : null}
                    </div>
                  ) : null}
                </div>
              ) : null}
            </li>
          );
          })}
        </ul>
        </>
      )}

      <h3 className="mb-2 mt-4 flex items-center gap-2 border-t border-[var(--border)] pt-3 text-sm font-semibold">
        {t.inspections}
        <span className="tnum rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2 py-0.5 text-xs font-semibold st-faint">
          {inspections.data?.length ?? '—'}
        </span>
      </h3>
      {inspections.loading ? (
        <Skeleton lines={1} />
      ) : inspections.error ? (
        <ErrorBox error={inspections.error} onRetry={inspections.refresh} />
      ) : (
        <>
          {!inspections.data || inspections.data.length === 0 ? (
            <div className="mb-3"><Empty>{t.noInspections}</Empty></div>
          ) : (
            <ul className="mb-3 flex flex-col gap-2">
              {inspections.data.map((inspection) => {
                const linkedRework = tasks.data?.items.find(
                  (x) => x.kind === 'Rework' && x.sourceInspectionId === inspection.inspectionId,
                ) ?? null;
                const inspectedTask = inspection.taskId
                  ? tasks.data?.items.find((x) => x.taskId === inspection.taskId) ?? null
                  : null;
                return (
                <li
                  key={inspection.inspectionId}
                  id={`inspection-${inspection.inspectionId}`}
                  className={`rounded-[var(--r-md)] border border-[var(--border)] border-s-[3px] bg-[var(--surface)] px-3 py-2.5 text-sm shadow-[var(--shadow-1)] ${
                    inspection.verdict === 'Pass' ? 'border-s-[var(--ok)]' : 'border-s-[var(--err)]'
                  }`}
                >
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span>
                      <Pill tone={inspection.verdict === 'Pass' ? 'ok' : 'err'}>
                        {inspection.verdict === 'Pass' ? t.verdictPass : t.verdictFail}
                      </Pill>
                      {inspection.reason ? <span className="ms-2">{inspection.reason}</span> : null}
                      {inspectedTask ? (
                        <a href={`#task-${inspectedTask.taskId}`} className="ms-2 text-xs font-semibold underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)]">
                          {inspectedTask.title}
                        </a>
                      ) : null}
                    </span>
                    <span className="tnum text-xs st-faint">{memberName(inspection.inspectorMembershipId)} · {formatDateTime(inspection.createdAtUtc, lang)}</span>
                  </div>
                  {linkedRework ? (
                    <p className="mt-2 text-xs">
                      <span className="st-faint">{t.kindRework}: </span>
                      <a href={`#task-${linkedRework.taskId}`} className="tnum font-semibold underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)]">
                        {linkedRework.title}
                      </a>{' '}
                      <Pill tone={linkedRework.status === 'Completed' ? 'ok' : linkedRework.status === 'Blocked' ? 'err' : 'info'}>
                        <StatusText code={linkedRework.status} />
                      </Pill>
                    </p>
                  ) : inspection.verdict === 'Fail' && canProduce ? (
                    <div className="mt-2">
                      <SecondaryButton
                        disabled={busy}
                        onClick={() => void run(() => api(`/cases/${caseId}/inspections/${inspection.inspectionId}/rework`, {
                          method: 'POST',
                          body: JSON.stringify({ title: `${t.kindRework}: ${inspection.reason ?? ''}`.slice(0, 200), notes: null, assignedMembershipId: null, dueDate: null }),
                        }))}
                      >
                        {t.createRework}
                      </SecondaryButton>
                    </div>
                  ) : null}
                  <InspectionObservations caseId={caseId ?? ''} inspectionId={inspection.inspectionId} canRecord={canProduce && canInspect} />
                </li>
                );
              })}
            </ul>
          )}
          {canProduce && canInspect ? (
            <form
              className="grid gap-2 md:grid-cols-[160px_1fr_auto]"
              onSubmit={(e) => {
                e.preventDefault();
                if (busy) return;
                void run(() => api(`/cases/${caseId}/inspections`, {
                  method: 'POST',
                  body: JSON.stringify({ taskId: null, verdict, reason: reason.trim() || null }),
                })).then((r) => { if (r !== undefined) setReason(''); });
              }}
            >
              <Select value={verdict} onChange={(e) => setVerdict(e.target.value as 'Pass' | 'Fail')} aria-label={t.recordInspection}>
                <option value="Pass">{t.verdictPass}</option>
                <option value="Fail">{t.verdictFail}</option>
              </Select>
              <div className="min-w-0">
                <TextInput
                  value={reason}
                  onChange={(e) => setReason(e.target.value)}
                  placeholder={t.inspectionReasonPh}
                  maxLength={1000}
                  aria-label={t.inspectionReasonPh}
                  aria-invalid={verdict === 'Fail' && reason.trim().length < 3 ? true : undefined}
                  aria-describedby={verdict === 'Fail' && reason.trim().length < 3 ? 'inspection-reason-error' : undefined}
                />
                {verdict === 'Fail' && reason.trim().length < 3 ? (
                  <p id="inspection-reason-error" className="mt-1 text-xs st-err" role="alert">
                    {t.inspectionFailReason}
                  </p>
                ) : null}
              </div>
              <Button type="submit" disabled={busy || (verdict === 'Fail' && reason.trim().length < 3)}>{t.recordInspection}</Button>
            </form>
          ) : null}
        </>
      )}
    </Section>
  );
}

// MP12 full-page dental chart. Same read-only chart endpoint as the embedded
// section, shareable per case; tooth selection stays local UI state. Notation
// preference is shared with the embedded chart via per-user prefs.

export function CaseChartPage() {
  const { t } = useLang();
  const { orgId, caseId } = useParams();
  const detail = useApi<CaseDetail>(`/cases/${caseId}`);
  const chart = useApi<CaseChart>(`/cases/${caseId}/chart`);
  const [selected, setSelected] = useState<string | null>(null);
  const [dentition, setDentition] = useState<DentitionView>('permanent');
  const [notation, setNotationState] = useState<Notation>(() => {
    const saved = readPref('toothNumbering');
    return saved === 'Universal' || saved === 'Palmer' ? saved : 'FDI';
  });
  const [view, setView] = useState<ChartView>('chart');
  usePrefsUser(() => {
    const saved = readPref('toothNumbering');
    setNotationState(saved === 'Universal' || saved === 'Palmer' ? saved : 'FDI');
  });
  function setNotation(next: Notation) {
    setNotationState(next);
    writePref('toothNumbering', next);
  }
  const selectedTooth = chart.data?.teeth.find((tooth) => tooth.code === selected) ?? null;
  return (
    <Page title={t.dentalChart} eyebrow={detail.data?.caseNumber ?? ''} description={t.chartHint}>
      <p className="mb-3">
        <Link to={`/org/${orgId}/cases/${caseId}`} className="inline-flex min-h-[44px] items-center gap-1.5 text-sm underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)]">
          <BackArrow /> {t.chartBackToCase}
        </Link>
      </p>
      {chart.loading ? (
        <Skeleton lines={4} />
      ) : chart.error ? (
        <ErrorBox error={chart.error} onRetry={chart.refresh} />
      ) : chart.data ? (
        <div className="flex flex-col gap-4">
          <Section
            title={t.dentalChart}
            hint={t.chartHint}
            action={<Pill tone="mute">{chart.data.numberingSystem}</Pill>}
          >
            <div className="flex flex-col gap-4">
              <dl className="grid grid-cols-2 gap-2 text-xs sm:grid-cols-4">
                <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 shadow-[var(--shadow-1)]">
                  <dt className="st-faint">{t.chartPermanent}</dt>
                  <dd className="tnum mt-0.5 text-base font-bold">{chart.data.permanentToothCount}</dd>
                </div>
                <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 shadow-[var(--shadow-1)]">
                  <dt className="st-faint">{t.chartDeciduous}</dt>
                  <dd className="tnum mt-0.5 text-base font-bold">{chart.data.deciduousToothCount}</dd>
                </div>
                <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 shadow-[var(--shadow-1)]">
                  <dt className="st-faint">{t.chartRecordedItems}</dt>
                  <dd className="tnum mt-0.5 break-words text-base font-bold">{chart.data.teethWithLines === 1 ? tx(t.chartWithItemsOne, { count: chart.data.teethWithLines }) : tx(t.chartWithItems, { count: chart.data.teethWithLines })}</dd>
                </div>
                <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 shadow-[var(--shadow-1)]">
                  <dt className="st-faint">{t.chartTableStatus}</dt>
                  <dd className="tnum mt-0.5 break-words text-base font-bold">{tx(t.chartActiveCount, { count: chart.data.activeLines })} · {tx(t.chartCancelledCount, { count: chart.data.cancelledLines })}</dd>
                </div>
              </dl>
              <ChartToolbar
                dentition={dentition}
                onDentition={setDentition}
                notation={notation}
                onNotation={setNotation}
                view={view}
                onView={setView}
              />
              <div className="flex flex-col gap-4 lg:flex-row">
                <div className="min-w-0 flex-1 overflow-x-auto">
                  {view === 'chart' ? (
                    <Odontogram
                      chart={chart.data}
                      selected={selected}
                      onSelect={setSelected}
                      dentition={dentition}
                      notation={notation}
                    />
                  ) : (
                    <ToothTable
                      chart={chart.data}
                      dentition={dentition}
                      notation={notation}
                      selected={selected}
                      onSelect={setSelected}
                    />
                  )}
                  {chart.data.unmappedLines.length > 0 ? (
                    <div className="mt-3 rounded-[var(--r-sm)] border border-[var(--warn)] bg-[var(--warn-soft)] p-2.5 text-xs">
                      <p className="font-semibold">{t.chartUnmapped}</p>
                      <ul className="mt-1 flex flex-col gap-1">
                        {chart.data.unmappedLines.map((line) => (
                          <li key={line.lineId} className="flex justify-between gap-2">
                            <span className="min-w-0 break-words" title={line.catalogName}>{line.catalogName}</span>
                            <span className="tnum st-mute shrink-0">{line.shade}</span>
                          </li>
                        ))}
                      </ul>
                    </div>
                  ) : null}
                  <div className="mt-3">
                    <ChartLegend />
                  </div>
                  <p className="mt-2 text-[0.68rem] st-faint">{t.chartAnatomyNote}</p>
                </div>
                <ToothDetailPanel
                  tooth={selectedTooth}
                  chart={chart.data}
                  notation={notation}
                  orgId={orgId}
                  caseId={caseId ?? ''}
                />
              </div>
            </div>
          </Section>
        </div>
      ) : (
        <Empty />
      )}
    </Page>
  );
}
