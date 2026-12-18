// G06 dentist portal: a dedicated clinic-facing shell. Clinic staff see only
// their own clinic's cases (server-forced scope) with clinic-safe fields —
// no prices, assignees, workflow internals, staff identities, or internal
// notes. Phases 28-34: distinct portal identity, dashboard, tracking.

import { useEffect, useState, type FormEvent } from 'react';
import { Link, Outlet, useLocation, useNavigate, useParams, useSearchParams } from 'react-router';
import { Building2, CalendarDays, Check, ChevronRight, Download, Eye, FileText, Layers, ListChecks, Plus, Receipt, Search, Upload, Users } from 'lucide-react';
import { ApiError, api, apiDownload, apiUpload } from '../api/client';
import { useAuth } from '../auth/session';
import { usePermissions } from '../auth/usePermissions';
import { useLang } from '../i18n/lang';
import { formatCount, formatDate, formatDateTime, formatMoney } from '../i18n/format';
import { Button, type PillTone, Empty, ErrorBox, Field, FilePreviewDialog, Page, Pill, SecondaryButton, Section, Select, Skeleton, StatusText, TextInput } from '../components/ui';
import { Button as PrimaryButton } from '@/components/ui/button';
import { useApi } from '../components/useApi';
import { useBranding } from '../branding/BrandingContext';
import { PortalCollaborationSection } from './PortalCollaboration';
import { CaseCollaborationCenter } from './CaseCollaborationCenter';
import { PortalPrescriptionSection } from './PortalPrescription';
import { PortalTrackingPanel } from './PortalTracking';
import { PortalUpdates } from './PortalUpdates';

interface PortalCase {
  caseId: string;
  caseNumber: string;
  status: string;
  clinicName: string;
  dentistName?: string | null;
  patientRef: string;
  priority: string;
  dueDate?: string | null;
  lineCount: number;
  createdAtUtc: string;
}

interface PortalLine {
  tooth: string;
  shade: string;
  shadeSystem?: string | null;
  material?: string | null;
  implantSystem?: string | null;
  implantComponentRef?: string | null;
  quantity: number;
  status: string;
}

interface PortalCaseDetail extends PortalCase {
  lines: PortalLine[];
}

interface PortalShipment {
  shipmentId: string;
  shipmentNumber: string;
  status: string;
  method?: string | null;
  trackingRef?: string | null;
  receiverName?: string | null;
  handedOverAtUtc?: string | null;
  deliveredAtUtc?: string | null;
}

interface PortalNote {
  noteId: string;
  body: string;
  createdAtUtc: string;
  isMine: boolean;
  replyToNoteId?: string | null;
}

interface PortalFile {
  assetId: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  version?: number;
  createdAtUtc: string;
}

interface PortalIntakeClarification {
  clarificationId: string;
  fieldKeys: string;
  question: string;
  status: string;
  response?: string | null;
  askedAtUtc: string;
  answeredAtUtc?: string | null;
  resolvedAtUtc?: string | null;
}

interface PortalIntakeView {
  caseId: string;
  caseNumber: string;
  caseStatus: string;
  reviewStatus: string;
  clarifications: PortalIntakeClarification[];
}

/** Clinic account context (GET /portal/account → GetMyAccountAsync): the
 *  AllowsPortalRead/Write gate behind the closed/read-only banners. Field
 *  casing is defensive (camelCase from the API, PascalCase fallback) so the
 *  banner keeps working across serializer settings. */
interface PortalAccount {
  clinicId: string;
  clinicName: string;
  accountStatus?: string | null;
  canRead?: boolean;
  canWrite?: boolean;
  CanRead?: boolean;
  CanWrite?: boolean;
}

const TERMINAL = ['Completed', 'Cancelled', 'Rejected'];
const isActive = (status: string) => !TERMINAL.includes(status);

/** Portal status → tone. Completed is success, terminal negatives are mute. */
function statusTone(status: string): PillTone {
  if (status === 'Completed') return 'ok';
  if (status === 'Cancelled' || status === 'Rejected') return 'mute';
  return 'info';
}

/** 4-step progress rail derived only from the case status the portal exposes
 * (shipment stages live on the detail timeline). Decorative: the status pill
 * next to it carries the real label. */
function progressOf(status: string): number {
  if (status === 'Draft') return 1;
  if (status === 'Submitted') return 2;
  if (status === 'Accepted') return 3;
  if (status === 'Completed') return 4;
  return 0;
}

function ProgressDots({ status }: { status: string }) {
  const done = progressOf(status);
  const stopped = status === 'Cancelled' || status === 'Rejected';
  return (
    <span aria-hidden className="flex items-center gap-1">
      {[0, 1, 2, 3].map((i) => (
        <span
          key={i}
          className={`h-1.5 rounded-full transition-colors duration-[var(--dur-std)] ${
            i < done
              ? `w-5 ${stopped ? 'bg-[var(--ink-3)]' : 'bg-[var(--ok)]'}`
              : 'w-1.5 bg-[var(--bg-deep)]'
          }`}
        />
      ))}
    </span>
  );
}

/** Compact tactile file-type chip; the full content type stays in the meta row. */
function fileExt(fileName: string): string {
  const ext = fileName.includes('.') ? fileName.split('.').pop() ?? '' : '';
  return ext.slice(0, 4).toUpperCase() || 'FILE';
}

function formatKB(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

/** Mobile tab bar for the top-level portal destinations. Hidden from `md` up
 * (the shell header carries navigation there) and on nested screens (order
 * wizard / case detail) so the sticky action bar owns the bottom edge. */
function PortalTabBar({ showInvoices, showTeam }: { showInvoices: boolean; showTeam: boolean }) {
  const { t } = useLang();
  const { pathname } = useLocation();
  const items = [
    { to: '/portal', label: t.pMyCases, icon: ListChecks },
    { to: '/portal/prescriptions', label: t.rxNavTitle, icon: FileText },
    { to: '/portal/order', label: t.pOrderNew, icon: Plus },
    ...(showInvoices ? [{ to: '/portal/invoices', label: t.pNavInvoices, icon: Receipt }] : []),
    ...(showTeam ? [{ to: '/portal/team', label: t.pNavTeam, icon: Users }] : []),
    { to: '/portal/profile', label: t.pNavProfile, icon: Building2 },
  ];
  return (
    <nav
      aria-label={t.portal}
      className="fixed inset-x-0 bottom-0 z-[var(--z-nav)] border-t border-[var(--border)] bg-[var(--surface)] shadow-[0_-8px_24px_-18px_rgb(0_0_0/0.45)] md:hidden"
      style={{ paddingBottom: 'env(safe-area-inset-bottom)' }}
    >
      <ul className="mx-auto flex max-w-md items-stretch gap-0.5 px-1.5 py-1">
        {items.map(({ to, label, icon: Icon }) => {
          const active = to === '/portal' ? pathname === '/portal' || pathname === '/portal/' : pathname === to || pathname.startsWith(`${to}/`);
          return (
            <li key={to} className="min-w-0 flex-1">
              <Link
                to={to}
                aria-current={active ? 'page' : undefined}
                className={`flex min-h-[52px] flex-col items-center justify-center gap-0.5 rounded-[var(--r-md)] px-0.5 text-center text-[0.625rem] font-semibold leading-tight transition-colors sm:text-[0.6875rem] ${
                  active ? 'text-[var(--accent-ink)] dark:text-[var(--accent)]' : 'st-mute hover:text-[var(--ink)]'
                }`}
              >
                <span className={`grid h-7 w-10 shrink-0 place-items-center rounded-full transition-colors ${active ? 'bg-[var(--accent-soft)]' : ''}`}>
                  <Icon aria-hidden className="h-4 w-4" />
                </span>
                <span className="line-clamp-2 break-words">{label}</span>
              </Link>
            </li>
          );
        })}
      </ul>
    </nav>
  );
}

export function PortalShell() {
  const { t } = useLang();
  const { logout, activeOrgId } = useAuth();
  const perms = usePermissions(activeOrgId ?? undefined);
  const canTeam = perms.ready && perms.can('portal.users.manage');
  const canInvoices = perms.ready && perms.can('portal.invoices.read');
  const navigate = useNavigate();
  const { pathname } = useLocation();
  const { branding, logoUrl } = useBranding();
  const brand = branding && !branding.isFallback ? branding : null;
  // Persistent clinic identity from the server-forced scope (one cheap call;
  // every row carries the same clinic). No switcher: switching is unsupported.
  const ctx = useApi<{ items: PortalCase[]; total: number }>('/portal/cases?page=1&pageSize=1');
  const me = useApi<{ userName: string; email: string }>('/me/overview');
  const clinicName = ctx.data?.items[0]?.clinicName;
  const displayName = brand?.displayName?.trim() || t.portal;
  const initial = (brand?.shortName?.trim() || displayName).trim().charAt(0).toUpperCase();
  const userLabel = me.data?.userName?.trim() || me.data?.email?.trim() || '';
  const userInitial = (userLabel || '?').trim().charAt(0).toUpperCase();
  const topLevel = pathname === '/portal' || pathname === '/portal/'
    || pathname === '/portal/invoices' || pathname === '/portal/team' || pathname === '/portal/profile'
    || pathname === '/portal/prescriptions';
  const showTabs = topLevel;
  const portalNav = [
    { to: '/portal', label: t.pMyCases, show: true },
    { to: '/portal/prescriptions', label: t.rxNavTitle, show: true },
    { to: '/portal/invoices', label: t.pNavInvoices, show: canInvoices },
    { to: '/portal/team', label: t.pNavTeam, show: canTeam },
    { to: '/portal/profile', label: t.pNavProfile, show: true },
  ].filter((item) => item.show);
  const crumbs: { to?: string; label: string }[] = [];
  if (pathname !== '/portal' && pathname !== '/portal/') {
    crumbs.push({ to: '/portal', label: t.portal });
    if (pathname.startsWith('/portal/order')) crumbs.push({ label: t.pOrderNew });
    else if (pathname.startsWith('/portal/team')) crumbs.push({ label: t.pNavTeam });
    else if (pathname.startsWith('/portal/profile')) crumbs.push({ label: t.pNavProfile });
    else if (pathname.startsWith('/portal/invoices')) crumbs.push({ label: t.pNavInvoices });
    else if (pathname.startsWith('/portal/approvals')) crumbs.push({ label: t.pDashPendingApprovals });
    else if (pathname.startsWith('/portal/shipments')) crumbs.push({ label: t.shipments });
    else if (pathname.startsWith('/portal/prescriptions')) crumbs.push({ to: '/portal/prescriptions', label: t.rxNavTitle });
    else if (pathname.startsWith('/portal/cases/')) {
      crumbs.push({ to: '/portal', label: t.pMyCases });
      crumbs.push({ label: t.pInvCase });
    }
  }
  return (
    <div className="mx-auto flex min-h-dvh w-full max-w-4xl flex-col gap-3 px-3 pb-[calc(1rem+env(safe-area-inset-bottom))] pt-[max(0.5rem,env(safe-area-inset-top))] sm:gap-4 sm:px-4 md:pb-4">
      <header className="sticky top-0 z-[var(--z-sticky)] -mx-3 flex min-h-[56px] items-center justify-between gap-2 border-b border-[var(--border)]/70 bg-[var(--bg)] px-3 py-2 sm:-mx-4 sm:px-4 md:static md:mx-0 md:rounded-[var(--r-lg)] md:border md:border-[var(--border)] md:bg-[var(--surface)] md:px-4 md:shadow-[var(--shadow-1)]">
        <Link to="/portal" className="flex min-h-[44px] min-w-0 items-center gap-2.5 rounded-[var(--r-md)] pe-1">
          {logoUrl ? (
            <img src={logoUrl} alt="" className="h-9 w-9 shrink-0 rounded-[var(--r-md)] object-contain" />
          ) : (
            <span
              aria-hidden
              className="grid h-9 w-9 shrink-0 place-items-center rounded-[var(--r-md)] bg-[var(--accent)] text-sm font-bold text-[var(--on-accent)] shadow-[var(--shadow-1)]"
            >
              {initial}
            </span>
          )}
          <span className="min-w-0">
            <span className="block truncate text-sm font-bold leading-tight">{displayName}</span>
            {clinicName ? (
              <span className="tnum block truncate text-xs st-mute">{clinicName}</span>
            ) : null}
          </span>
        </Link>
        <nav aria-label={t.portal} className="hidden min-w-0 flex-wrap items-center gap-0.5 md:flex">
          {portalNav.map((item) => {
            const active = item.to === '/portal' ? pathname === '/portal' || pathname === '/portal/' : pathname === item.to || pathname.startsWith(`${item.to}/`);
            return (
              <Link
                key={item.to}
                to={item.to}
                aria-current={active ? 'page' : undefined}
                className={`inline-flex min-h-[44px] items-center rounded-[var(--r-pill)] px-3 text-sm font-semibold transition-colors ${
                  active ? 'bg-[var(--accent-soft)] text-[var(--accent-ink)]' : 'st-mute hover:bg-[var(--surface-tint)] hover:text-[var(--ink)]'
                }`}
              >
                {item.label}
              </Link>
            );
          })}
        </nav>
        <span className="flex shrink-0 items-center gap-1.5">
          <Link
            to="/portal/profile"
            className="hidden min-h-[44px] max-w-[220px] items-center gap-2 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-2.5 text-xs font-semibold lg:inline-flex"
            title={userLabel || t.pNavProfile}
          >
            <span aria-hidden className="grid h-7 w-7 shrink-0 place-items-center rounded-full bg-[var(--accent-soft)] text-[var(--accent-ink)]">
              {userInitial}
            </span>
            <span className="min-w-0 truncate">{userLabel || t.pNavProfile}</span>
          </Link>
          <PortalUpdates />
          <SecondaryButton
            type="button"
            onClick={() => void logout().then(() => navigate('/login', { replace: true }))}
          >
            {t.logout}
          </SecondaryButton>
        </span>
      </header>
      <main className={`min-w-0 flex-1 ${showTabs ? 'pb-20 md:pb-0' : ''}`}>
        {crumbs.length > 0 ? (
          <nav aria-label={t.pBreadcrumb} className="mb-2">
            <ol className="flex flex-wrap items-center gap-1 text-xs st-mute">
              {crumbs.map((c, i) => (
                <li key={`${c.label}-${i}`} className="inline-flex items-center gap-1">
                  {i > 0 ? <ChevronRight aria-hidden className="h-3 w-3 rtl:rotate-180" /> : null}
                  {c.to ? (
                    <Link to={c.to} className="inline-flex min-h-[44px] min-w-[44px] items-center justify-center px-1 underline-offset-4 hover:underline">
                      {c.label}
                    </Link>
                  ) : (
                    <span aria-current="page" className="font-semibold text-[var(--ink)]">{c.label}</span>
                  )}
                </li>
              ))}
            </ol>
          </nav>
        ) : null}
        {brand?.welcomeText ? (
          <p className="mb-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm st-mute">
            {brand.welcomeText}
          </p>
        ) : null}
        <Outlet />
      </main>
      {showTabs ? <PortalTabBar showInvoices={canInvoices} showTeam={canTeam} /> : null}
    </div>
  );
}

function PortalCaseRow({ c }: { c: PortalCase }) {
  const { t, lang } = useLang();
  const terminal = TERMINAL.includes(c.status);
  return (
    <li>
      <Link
        to={`/portal/cases/${c.caseId}`}
        className="group flex flex-col gap-2.5 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 text-sm shadow-[var(--shadow-1)] transition-[border-color,background-color,box-shadow,transform] duration-[var(--dur-std)] ease-[var(--ease-out)] hover:-translate-y-px hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)] active:translate-y-0"
      >
        <span className="flex flex-wrap items-center gap-1.5">
          <Pill tone={statusTone(c.status)}>
            <StatusText code={c.status} />
          </Pill>
          {c.priority === 'Rush' ? <Pill tone="warn">{t.rush}</Pill> : null}
          {c.dueDate ? (
            <span className="tnum ms-auto inline-flex min-h-7 items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-2.5 text-[0.6875rem] font-semibold st-mute">
              <CalendarDays aria-hidden className="h-3.5 w-3.5" />
              {c.dueDate ? formatDate(c.dueDate, lang) : ''}
            </span>
          ) : null}
        </span>
        <span className="flex items-center justify-between gap-2">
          <span className="min-w-0 flex-1">
            <span className="flex items-center gap-2">
              <span className="tnum inline-flex max-w-[55%] shrink-0 items-center truncate rounded-[var(--r-sm)] bg-[var(--bg-deep)] px-1.5 py-0.5 text-[0.6875rem] font-bold text-[var(--ink)]">
                {c.caseNumber}
              </span>
              <span className="block truncate text-base font-semibold tracking-tight">{c.patientRef}</span>
            </span>
            <span className="mt-1 flex flex-wrap items-center gap-x-2 gap-y-0.5 text-xs st-mute">
              {c.dentistName ? <span className="max-w-[60%] truncate">{c.dentistName}</span> : null}
              <span className="tnum">{t.caseLines}: {c.lineCount}</span>
            </span>
          </span>
          <ChevronRight aria-hidden className="h-4 w-4 shrink-0 st-faint transition-transform duration-[var(--dur-std)] group-hover:translate-x-0.5 rtl:rotate-180 rtl:group-hover:-translate-x-0.5" />
        </span>
        {!terminal ? <ProgressDots status={c.status} /> : null}
      </Link>
    </li>
  );
}

function PortalAttentionRow({ c, rush }: { c: PortalCase; rush: boolean }) {
  const { t, lang } = useLang();
  return (
    <li>
      <Link
        to={`/portal/cases/${c.caseId}`}
        className="group flex min-h-[56px] items-center gap-3 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] px-3.5 py-2.5 text-sm shadow-[var(--shadow-1)] transition-colors duration-[var(--dur-std)] hover:border-[var(--accent)] hover:bg-[var(--surface-tint)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
      >
        <span
          aria-hidden
          className={`h-9 w-1 shrink-0 rounded-full ${rush ? 'bg-[var(--warn)]' : 'bg-[var(--info)]'}`}
        />
        <span className="min-w-0 flex-1">
          <span className="block truncate font-semibold">{c.patientRef}</span>
          <span className="tnum mt-0.5 block truncate text-xs st-mute">
            {c.caseNumber}{c.dueDate ? ` · ${t.dueDate}: ${formatDate(c.dueDate, lang)}` : ''}
          </span>
        </span>
        <Pill tone={rush ? 'warn' : 'info'}>{rush ? t.rush : <StatusText code={c.status} />}</Pill>
        <ChevronRight aria-hidden className="h-4 w-4 shrink-0 st-faint rtl:rotate-180" />
      </Link>
    </li>
  );
}

interface PortalOutstandingCurrency {
  currency: string;
  amount: number;
  invoiceCount: number;
}

interface PortalRecentMessage {
  caseId: string;
  caseNumber: string;
  preview: string;
  isMine: boolean;
  createdAtUtc: string;
}

interface PortalDashboard {
  activeCases: number;
  awaitingClinicAction: number;
  inProduction: number;
  completedCases: number;
  openShipments: number;
  outstandingInvoiceCount: number;
  pendingApprovals: number;
  outstandingByCurrency: PortalOutstandingCurrency[];
  recentMessages: PortalRecentMessage[];
}

interface PortalInvoiceSummary {
  invoiceId: string;
  invoiceNumber: string;
  caseId: string;
  caseNumber: string;
  currency: string;
  total: number;
  paidAmount: number;
  balance: number;
  status: string;
  issuedAtUtc?: string | null;
  dueDate?: string | null;
  createdAtUtc: string;
}

export function PortalCasesPage() {
  const { t, dir, lang } = useLang();
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const status = params.get('status') ?? '';
  const bucket = params.get('bucket') ?? '';
  const query = (params.get('q') ?? '').trim();
  const sort = params.get('sort') ?? 'due';
  const page = Math.max(1, Number(params.get('page') ?? '1') || 1);
  const [searchText, setSearchText] = useState(query);
  useEffect(() => { setSearchText(query); }, [query]);
  // Summary (unfiltered) drives attention; dashboard supplies real counts and
  // receivables; the list below is server-filtered and paged.
  const summary = useApi<{ items: PortalCase[]; total: number }>('/portal/cases?page=1&pageSize=200');
  const dash = useApi<PortalDashboard>('/portal/dashboard');
  const listQuery = new URLSearchParams({ page: String(page), pageSize: '25' });
  if (status) listQuery.set('status', status);
  if (bucket) listQuery.set('bucket', bucket);
  if (query) listQuery.set('q', query);
  if (sort) listQuery.set('sort', sort);
  const list = useApi<{ items: PortalCase[]; total: number }>(`/portal/cases?${listQuery.toString()}`);
  const account = useApi<PortalAccount>(`/portal/account`);
  const accountCanWrite = account.data ? (account.data.canWrite ?? account.data.CanWrite ?? true) : true;
  const accountClosed = account.data ? (account.data.accountStatus === 'Closed') : false;
  const gateUnknown = account.loading && !account.data;
  const writesBlocked = !accountCanWrite || accountClosed || gateUnknown;
  const items = summary.data?.items ?? [];
  const active = items.filter((c) => isActive(c.status));
  const rushActive = active.filter((c) => c.priority === 'Rush');
  const submitted = active.filter((c) => c.status === 'Submitted' && c.priority !== 'Rush');
  const done = items.filter((c) => c.status === 'Completed');
  const pages = Math.max(1, Math.ceil((list.data?.total ?? 0) / 25));

  function updateParams(next: { status?: string; q?: string; sort?: string; page?: number; bucket?: string }) {
    const p = new URLSearchParams();
    const nextStatus = next.status ?? status;
    const nextQuery = next.q ?? query;
    const nextSort = next.sort ?? params.get('sort') ?? '';
    const nextBucket = next.bucket ?? (next.status !== undefined ? '' : bucket);
    const nextPage = next.page ?? 1;
    if (nextStatus) p.set('status', nextStatus);
    if (nextBucket) p.set('bucket', nextBucket);
    if (nextQuery) p.set('q', nextQuery);
    if (nextSort && nextSort !== 'due') p.set('sort', nextSort);
    if (nextPage > 1) p.set('page', String(nextPage));
    setParams(p);
  }

  const dashData = dash.data;
  const stats: { label: string; value: string; to: string; tone: 'accent' | 'warn' | 'ok' | 'mute' }[] = [
    { label: t.pDashActive, value: dashData ? formatCount(dashData.activeCases, lang) : '—', to: '/portal?bucket=active', tone: 'accent' },
    { label: t.pDashAwaiting, value: dashData ? formatCount(dashData.awaitingClinicAction, lang) : '—', to: '/portal?status=Draft', tone: 'warn' },
    { label: t.pDashPendingApprovals, value: dashData ? formatCount(dashData.pendingApprovals, lang) : '—', to: '/portal/approvals', tone: 'warn' },
    { label: t.pDashProduction, value: dashData ? formatCount(dashData.inProduction, lang) : '—', to: '/portal?status=Accepted', tone: 'accent' },
    { label: t.pDashCompleted, value: dashData ? formatCount(dashData.completedCases, lang) : '—', to: '/portal?status=Completed', tone: 'ok' },
    { label: t.pDashOpenShipments, value: dashData ? formatCount(dashData.openShipments, lang) : '—', to: '/portal/shipments', tone: 'mute' },
  ];

  return (
    <Page
      title={t.portal}
      eyebrow={summary.data?.items[0]?.clinicName ?? t.portal}
      description={summary.data ? `${t.pMyCases} · ${summary.data.total}` : undefined}
      actions={
        <PrimaryButton type="button" disabled={writesBlocked} aria-disabled={writesBlocked || undefined} title={writesBlocked ? t.pAcct_readOnlyHint : undefined} onClick={() => navigate('/portal/order')} className="shadow-[var(--shadow-2)]">
          <Plus aria-hidden />
          {t.pOrderNew}
        </PrimaryButton>
      }
    >
      {writesBlocked ? (
        <div className="mb-3 rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] p-3" role="status">
          <p className="text-sm font-bold">{accountClosed ? t.pAcct_closedTitle : t.pAcct_readOnlyTitle}</p>
          <p className="mt-1 text-xs st-mute">{accountClosed ? t.pAcct_closedHint : t.pAcct_readOnlyHint}</p>
        </div>
      ) : null}
      {summary.loading ? (
        <Skeleton lines={3} />
      ) : summary.error ? (
        <ErrorBox error={summary.error} onRetry={summary.refresh} />
      ) : (
        <div className="flex flex-col gap-4">
          <Section title={t.pAttention} hint={t.portalAttentionHint}>
            {rushActive.length === 0 && submitted.length === 0 ? (
              <p className="text-sm st-mute">{t.pNoAttention}</p>
            ) : (
              <ul className="flex flex-col gap-2">
                {rushActive.map((c) => (
                  <PortalAttentionRow key={`rush-${c.caseId}`} c={c} rush />
                ))}
                {submitted.map((c) => (
                  <PortalAttentionRow key={`sub-${c.caseId}`} c={c} rush={false} />
                ))}
              </ul>
            )}
          </Section>

          <Section title={t.pDashTitle} hint={t.pDashHint}>
            {dash.loading && !dash.data ? (
              <Skeleton lines={2} />
            ) : dash.error && !dash.data ? (
              <ErrorBox error={dash.error} onRetry={dash.refresh} />
            ) : (
              <ul className="grid grid-cols-2 gap-2 text-sm sm:grid-cols-3 lg:grid-cols-4">
                {stats.map((s) => (
                  <li key={s.label} className="min-w-0">
                    <Link to={s.to} className="flex h-full min-w-0 flex-col rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)] transition-colors hover:border-[var(--border-strong)] hover:bg-[var(--surface-tint)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent-soft)]">
                      <span className="text-[0.6875rem] font-semibold leading-snug st-mute">{s.label}</span>
                      <span className="tnum mt-2 text-2xl font-bold leading-none tracking-tight">{s.value}</span>
                    </Link>
                  </li>
                ))}
                <li className="col-span-2 min-w-0 sm:col-span-1">
                  <Link to="/portal/invoices?status=outstanding" className="flex h-full min-w-0 flex-col rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)] transition-colors hover:border-[var(--border-strong)] hover:bg-[var(--surface-tint)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent-soft)]">
                    <span className="text-[0.6875rem] font-semibold leading-snug st-mute">{t.pDashOutstanding}</span>
                    <span className="mt-2 flex flex-col gap-0.5 text-sm font-bold leading-snug">
                      {!dashData ? '—' : dashData.outstandingByCurrency.length === 0 ? (
                        <span className="st-mute">{t.pDashNoOutstanding}</span>
                      ) : (
                        dashData.outstandingByCurrency.map((o) => (
                          <span key={o.currency} className="tnum">{formatMoney(o.amount, o.currency, lang)}</span>
                        ))
                      )}
                    </span>
                  </Link>
                </li>
              </ul>
            )}
          </Section>

          <Section title={t.pDashRecentMessages}>
            {dash.loading && !dash.data ? (
              <Skeleton lines={2} />
            ) : !dashData || dashData.recentMessages.length === 0 ? (
              <p className="text-sm st-mute">{t.pDashNoMessages}</p>
            ) : (
              <ul className="flex flex-col gap-2">
                {dashData.recentMessages.map((m) => (
                  <li key={`${m.caseId}-${m.createdAtUtc}`} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
                    <div className="flex flex-wrap items-center justify-between gap-2 text-xs st-mute">
                      <Link to={`/portal/cases/${m.caseId}`} className="tnum inline-flex min-h-[32px] items-center font-semibold text-[var(--accent-ink)] underline underline-offset-4">
                        {m.caseNumber}
                      </Link>
                      <span className="tnum">{formatDateTime(m.createdAtUtc, lang)}</span>
                    </div>
                    <p className="mt-0.5 break-words" dir="auto">{m.preview}</p>
                    <p className="mt-0.5 text-xs st-mute">{m.isMine ? t.pTeamActorYou : t.pTeamActorLaboratory}</p>
                  </li>
                ))}
              </ul>
            )}
          </Section>

          <Section
            title={t.pMyCases}
            hint={t.portalCasesHint}
          >
            {bucket === 'active' ? (
              <p className="mb-2">
                <Link
                  to="/portal"
                  className="inline-flex min-h-[36px] items-center gap-1.5 rounded-[var(--r-pill)] border border-[var(--accent)] bg-[var(--accent-soft)] px-3 text-xs font-semibold text-[var(--accent-ink)]"
                >
                  {t.pDashActive}
                  <span aria-hidden>×</span>
                </Link>
              </p>
            ) : null}
            <div className="mb-3 flex flex-col gap-2 sm:flex-row sm:flex-wrap sm:items-end">
              <form
                className="flex w-full min-w-0 items-end gap-2 sm:w-auto"
                onSubmit={(e) => { e.preventDefault(); updateParams({ q: searchText.trim() }); }}
              >
                <div className="min-w-0 flex-1 sm:w-60 sm:flex-none">
                  <Field label={t.pSearchLabel}>
                    <TextInput
                      value={searchText}
                      onChange={(e) => setSearchText(e.target.value)}
                      placeholder={t.pSearchPlaceholder}
                      aria-label={t.pSearchLabel}
                      maxLength={100}
                    />
                  </Field>
                </div>
                <button
                  type="submit"
                  className="inline-flex min-h-[44px] min-w-[44px] shrink-0 items-center justify-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm font-semibold"
                >
                  <Search aria-hidden className="h-4 w-4" />
                  {t.pSearchLabel}
                </button>
              </form>
              <div className="flex flex-wrap items-end gap-2">
                <Field label={t.pSortLabel}>
                  <Select
                    value={sort}
                    onChange={(e) => updateParams({ sort: e.target.value })}
                    aria-label={t.pSortLabel}
                    className="!min-h-[44px] !w-auto !rounded-[var(--r-pill)] !border-[var(--border)] !py-1 !shadow-none text-xs"
                  >
                    <option value="due">{t.pSortDue}</option>
                    <option value="newest">{t.pSortNewest}</option>
                    <option value="number">{t.pSortNumber}</option>
                  </Select>
                </Field>
                <Field label={t.status}>
                  <Select
                    value={status}
                    onChange={(e) => updateParams({ status: e.target.value })}
                    aria-label={t.status}
                    className="!min-h-[44px] !w-auto !rounded-[var(--r-pill)] !border-[var(--border)] !py-1 !shadow-none text-xs"
                  >
                    <option value="">{t.all}</option>
                    {['Draft', 'Submitted', 'Accepted', 'Rejected', 'Cancelled', 'Completed'].map((s) => (
                      <option key={s} value={s}><StatusText code={s} /></option>
                    ))}
                  </Select>
                </Field>
              </div>
            </div>
            {list.loading && !list.data ? (
              <Skeleton lines={3} />
            ) : list.error && !list.data ? (
              <ErrorBox error={list.error} onRetry={list.refresh} />
            ) : !list.data || list.data.items.length === 0 ? (
              <Empty>{status || query || bucket ? t.portalNoCases : t.pEmptyActive}</Empty>
            ) : (
              <>
                {list.error ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
                <ul className="flex flex-col gap-2">
                  {list.data.items.map((c) => <PortalCaseRow key={c.caseId} c={c} />)}
                </ul>
                {pages > 1 ? (
                  <div className="mt-3 flex items-center justify-between gap-2 text-sm">
                    <SecondaryButton
                      type="button"
                      aria-label={t.prevPage}
                      title={t.prevPage}
                      disabled={page <= 1}
                      onClick={() => {
                        const p = new URLSearchParams(params);
                        if (page - 1 <= 1) p.delete('page');
                        else p.set('page', String(page - 1));
                        setParams(p);
                      }}
                    >
                      {dir === 'rtl' ? '→' : '←'}
                    </SecondaryButton>
                    <span className="tnum text-xs st-mute">{page} / {pages}</span>
                    <SecondaryButton
                      type="button"
                      aria-label={t.nextPage}
                      title={t.nextPage}
                      disabled={page >= pages}
                      onClick={() => {
                        const p = new URLSearchParams(params);
                        p.set('page', String(page + 1));
                        setParams(p);
                      }}
                    >
                      {dir === 'rtl' ? '←' : '→'}
                    </SecondaryButton>
                  </div>
                ) : null}
              </>
            )}
          </Section>

          {done.length > 0 ? (
            <Section title={t.pRecentDone} hint={t.portalRecentHint}>
              <ul className="flex flex-col gap-2">
                {done.slice(0, 5).map((c) => <PortalCaseRow key={c.caseId} c={c} />)}
              </ul>
            </Section>
          ) : null}
          <PortalAgreementsSection />
        </div>
      )}
    </Page>
  );
}

function PortalAgreementsSection() {
  const { t, dir } = useLang();
  const agreements = useApi<{ reference: string; validFrom?: string | null; validTo?: string | null }[]>('/portal/commercial/agreements');
  if (agreements.loading || agreements.error || !agreements.data || agreements.data.length === 0) return null;
  const rangeSep = dir === 'rtl' ? ' ← ' : ' → ';
  return (
    <Section title={t.cx_portalAgreements} hint={t.portalAgreementsHint}>
      <ul className="flex flex-col gap-1.5">
        {agreements.data.map((a, i) => (
          <li key={i} className="tnum rounded-[var(--r-sm)] border border-[var(--border)] px-2 py-1 text-xs">
            <span className="font-semibold">{a.reference}</span>
            <span className="block st-faint">{a.validFrom ?? '—'}{rangeSep}{a.validTo ?? '—'}</span>
          </li>
        ))}
      </ul>
    </Section>
  );
}

function PortalStepper({ status, createdAtUtc, shipments }: {
  status: string;
  createdAtUtc: string;
  shipments: PortalShipment[];
}) {
  const { t, lang } = useLang();
  const handedOver = shipments.map((s) => s.handedOverAtUtc).find((x) => !!x);
  const deliveredAt = shipments.map((s) => s.deliveredAtUtc).find((x) => !!x);
  const shipped = shipments.length > 0;
  const delivered = shipments.some((s) => s.status === 'Delivered');
  const accepted = ['Accepted', 'Completed'].includes(status);
  const steps = [
    { label: t.pTrackSubmitted, done: true, time: createdAtUtc },
    { label: t.pTrackAccepted, done: accepted, time: null as string | null },
    { label: t.pTrackReady, done: status === 'Completed', time: null as string | null },
    { label: t.pTrackShipped, done: shipped, time: handedOver ?? null },
    { label: t.pTrackDelivered, done: delivered, time: deliveredAt ?? null },
  ];
  return (
    <ol className="flex flex-col" aria-label={t.pOverview}>
      {steps.map((s, i) => (
        <li key={s.label} className="relative flex items-start gap-3 pb-3 last:pb-0">
          {i < steps.length - 1 ? (
            <span
              aria-hidden
              className={`absolute bottom-0 start-[0.6875rem] top-6 w-px ${s.done ? 'bg-[var(--ok)]/35' : 'bg-[var(--border)]'}`}
            />
          ) : null}
          <span
            aria-hidden
            className={`relative z-[1] grid h-[1.375rem] w-[1.375rem] shrink-0 place-items-center rounded-full border-2 ${
              s.done
                ? 'border-[var(--ok)] bg-[var(--ok)] text-[var(--surface)]'
                : 'border-[var(--border-strong)] bg-[var(--surface)] st-faint'
            }`}
          >
            {s.done ? <Check className="h-3 w-3" strokeWidth={3} /> : <span className="h-1.5 w-1.5 rounded-full bg-current" />}
          </span>
          <span className="flex min-w-0 flex-1 flex-wrap items-baseline justify-between gap-x-2 gap-y-0.5">
            <span className={`text-sm ${s.done ? 'font-semibold' : 'st-mute'}`}>{s.label}</span>
            <span className="tnum text-xs st-faint">{s.time ? formatDateTime(s.time, lang) : ''}</span>
          </span>
        </li>
      ))}
    </ol>
  );
}

function PortalStatusLine({ status }: { status: string }) {
  const { t } = useLang();
  const copy =
    status === 'Draft' ? t.pStDraft
    : status === 'Submitted' ? t.pStSubmitted
    : status === 'Accepted' ? t.pStAccepted
    : status === 'Completed' ? t.pStCompleted
    : status === 'Cancelled' ? t.pStCancelled
    : status === 'Rejected' ? t.pStRejected
    : null;
  if (!copy) return null;
  return <p className="mt-2 text-sm st-mute">{copy}</p>;
}

export function PortalCasePage() {
  const { t, lang, dir } = useLang();
  const { caseId } = useParams();
  const { activeOrgId } = useAuth();
  const perms = usePermissions(activeOrgId ?? undefined);
  const canViewInvoices = perms.ready && perms.can('portal.invoices.read');
  const detail = useApi<PortalCaseDetail>(`/portal/cases/${caseId}`);
  const shipments = useApi<PortalShipment[]>(`/portal/cases/${caseId}/shipments`);
  const notes = useApi<PortalNote[]>(`/portal/cases/${caseId}/notes`);
  const files = useApi<PortalFile[]>(`/portal/cases/${caseId}/files`);
  const caseInvoices = useApi<{ items: PortalInvoiceSummary[]; total: number }>(
    canViewInvoices && caseId ? `/portal/invoices?caseId=${caseId}` : null,
  );
  // Account gate (GetMyAccount CanRead/CanWrite): closed/read-only banners and
  // the effective write flag for every panel below. A 404 means the endpoint
  // is not deployed yet — the page keeps its terminal-case behavior instead of
  // inventing a banner. While loading, writes stay enabled to avoid flicker.
  const account = useApi<PortalAccount>(`/portal/account`);
  const accountCanRead = account.data ? (account.data.canRead ?? account.data.CanRead ?? true) : true;
  const accountCanWrite = account.data ? (account.data.canWrite ?? account.data.CanWrite ?? true) : true;
  const detailForbidden = detail.error instanceof ApiError && detail.error.problem.status === 403;
  const accountClosed = (account.data && !accountCanRead) || detailForbidden;
  const accountReadOnly = !!account.data && accountCanRead && !accountCanWrite;
  const [reply, setReply] = useState('');
  const [busy, setBusy] = useState(false);
  // Cross-panel refresh token: prescription revisions bump it so the tracking
  // and collaboration panels (same authorized case) re-read from the server.
  // Neither panel's callback bumps it, so no refresh loop is possible.
  const [trackTick, setTrackTick] = useState(0);
  const [error, setError] = useState<unknown>(null);
  const [fileBusy, setFileBusy] = useState(false);
  const [pendingNames, setPendingNames] = useState<string[]>([]);
  const [previewFile, setPreviewFile] = useState<{ url: string; name: string; contentType: string } | null>(null);

  const PREVIEWABLE = (ct?: string | null) =>
    ct === 'image/png' || ct === 'image/jpeg' || ct === 'application/pdf';
  const [fileError, setFileError] = useState<unknown>(null);
  const [dragOver, setDragOver] = useState(false);
  const noteById = new Map((notes.data ?? []).map((n) => [n.noteId, n]));
  const locked = detail.data ? TERMINAL.includes(detail.data.status) : false;
  // Terminal status, closed account, and read-only account all disable writes;
  // every panel below receives this single flag.
  const effectiveCanWrite = !locked && accountCanWrite && !accountClosed;
  const filesLocked = !effectiveCanWrite;

  async function sendReply(event: FormEvent) {
    event.preventDefault();
    if (!reply.trim() || busy || !effectiveCanWrite) return;
    setBusy(true);
    setError(null);
    try {
      await api(`/portal/cases/${caseId}/notes`, {
        method: 'POST',
        body: JSON.stringify({ body: reply.trim(), replyToNoteId: null }),
      });
      setReply('');
      notes.refresh();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  // Same honest batch pattern as the lab files section: no progress events on
  // fetch, so a busy state instead of invented per-byte progress. The server
  // still enforces case-bound, terminal-case, and junk-byte rules.
  async function uploadFiles(picked: FileList | File[] | null) {
    const list = picked ? Array.from(picked) : [];
    if (list.length === 0 || fileBusy) return;
    setPendingNames(list.map((f) => f.name));
    setFileBusy(true);
    setFileError(null);
    let firstError: unknown = null;
    try {
      for (const file of list) {
        try {
          const form = new FormData();
          form.append('file', file);
          await apiUpload(`/portal/cases/${caseId}/files`, form);
        } catch (err) {
          if (!firstError) firstError = err;
        }
      }
    } finally {
      files.refresh();
      setFileBusy(false);
      setPendingNames([]);
    }
    if (firstError) setFileError(firstError);
  }

  async function openPreview(assetId: string, fileName: string, contentType: string) {
    try {
      const blob = await apiDownload(`/portal/cases/${caseId}/files/${assetId}/content`);
      const url = URL.createObjectURL(blob);
      setPreviewFile({ url, name: fileName, contentType });
    } catch (err) {
      setFileError(err);
    }
  }

  function closePreview() {
    if (previewFile) URL.revokeObjectURL(previewFile.url);
    setPreviewFile(null);
  }

  async function downloadFile(assetId: string, fileName: string) {
    try {
      const blob = await apiDownload(`/portal/cases/${caseId}/files/${assetId}/content`);
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = fileName;
      // Detached-anchor clicks are ignored by some browsers; attaching first
      // makes the download work everywhere (notably Firefox).
      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();
      // Revoking synchronously can abort the download in some browsers
      // before the transfer hands off; defer by a tick instead.
      window.setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch (err) {
      setFileError(err);
    }
  }

  return (
    <Page
      title={detail.data ? detail.data.caseNumber : t.portal}
      eyebrow={detail.data ? detail.data.clinicName : t.portal}
      description={
        detail.data ? (
          <span className="tnum">
            {detail.data.patientRef}{detail.data.dentistName ? ` · ${detail.data.dentistName}` : ''}
          </span>
        ) : undefined
      }
      actions={
        <span className="flex flex-wrap items-center gap-2">
          {detail.data ? (
            <PrimaryButton asChild variant="secondary">
              <Link to={`/portal/cases/${detail.data.caseId}/workspace`}>
                <Layers aria-hidden className="h-4 w-4" />
                {t.wsOpen360}
              </Link>
            </PrimaryButton>
          ) : null}
          {detail.data ? (
            <PrimaryButton asChild variant="secondary">
              <Link to={`/portal/cases/${detail.data.caseId}/presentation`}>{t.cpTitle}</Link>
            </PrimaryButton>
          ) : null}
          <PrimaryButton asChild variant="ghost">
            <Link to="/portal">{t.portalBack}</Link>
          </PrimaryButton>
        </span>
      }
    >
      {detail.loading && !detail.data ? (
        <Skeleton lines={4} />
      ) : !detail.data ? (
        accountClosed ? (
          <div role="alert" className="rounded-[var(--r-lg)] border border-[var(--err)] bg-[var(--err-soft)] px-4 py-3 text-sm">
            <p className="font-bold">{t.pAcct_closedTitle}</p>
            <p className="mt-1 text-xs st-mute">{t.pAcct_closedHint}</p>
          </div>
        ) : (
          <ErrorBox error={detail.error} onRetry={detail.refresh} />
        )
      ) : (
        <div className="flex flex-col gap-4">
          {detail.error && !accountClosed ? <div><ErrorBox error={detail.error} onRetry={detail.refresh} /></div> : null}
          {accountClosed ? (
            <div role="alert" className="rounded-[var(--r-lg)] border border-[var(--err)] bg-[var(--err-soft)] px-4 py-3 text-sm">
              <p className="font-bold">{t.pAcct_closedTitle}</p>
              <p className="mt-1 text-xs st-mute">{t.pAcct_closedHint}</p>
            </div>
          ) : null}
          {!accountClosed && accountReadOnly ? (
            <div role="status" className="rounded-[var(--r-lg)] border border-[var(--warn)] bg-[var(--warn-soft)] px-4 py-3 text-sm">
              <p className="font-bold">{t.pAcct_readOnlyTitle}</p>
              <p className="mt-1 text-xs st-mute">{t.pAcct_readOnlyHint}</p>
            </div>
          ) : null}
          <Section title={`${detail.data.caseNumber} · ${detail.data.patientRef}`} hint={t.portalDetailHint}>
            <div className="flex flex-wrap items-center gap-1.5">
              <Pill tone={statusTone(detail.data.status)}>
                <StatusText code={detail.data.status} />
              </Pill>
              {detail.data.priority === 'Rush' ? <Pill tone="warn">{t.rush}</Pill> : null}
              <span className="tnum ms-auto inline-flex min-h-7 items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-2.5 text-xs font-semibold st-mute">
                <CalendarDays aria-hidden className="h-3.5 w-3.5" />
                {t.dueDate}: {detail.data.dueDate ? formatDate(detail.data.dueDate, lang) : '—'}
              </span>
            </div>
            <div className="mt-2.5">
              <ProgressDots status={detail.data.status} />
            </div>
            <PortalStatusLine status={detail.data.status} />
            {detail.data.status === 'Draft' ? (
              <p className="mt-2">
                <Link
                  to={`/portal/order?draft=${detail.data.caseId}`}
                  className="inline-flex min-h-[44px] items-center rounded-[var(--r-pill)] bg-[var(--accent-soft)] px-3.5 text-sm font-semibold text-[var(--accent-ink)] transition-colors hover:bg-[var(--accent)]/20 dark:text-[var(--accent)]"
                >
                  {t.pOrderResume}
                </Link>
              </p>
            ) : null}
            <div className="mt-3">
              <PortalStepper status={detail.data.status} createdAtUtc={detail.data.createdAtUtc} shipments={shipments.data ?? []} />
            </div>
          </Section>
          {/* Feature 37 tracking workspace: milestones, estimate, delay and
              timeline render only from the authorized tracking projection. */}
          <PortalTrackingPanel
            caseId={caseId ?? ''}
            refreshKey={trackTick}
            canWrite={effectiveCanWrite}
            onLive={() => {
        // SSE is a hint; reconcile every panel fed by the same case record.
        detail.refresh();
        notes.refresh();
        files.refresh();
        shipments.refresh();
      }}
          />
          <Section title={`${t.caseLines} (${detail.data.lines.length})`} hint={t.portalLinesHint}>
            {detail.data.lines.length === 0 ? (
              <Empty>{t.empty}</Empty>
            ) : (
              <ul className="flex flex-col gap-2">
                {detail.data.lines.map((l, i) => (
                  <li key={`${l.tooth}-${i}`} className="flex items-center gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-sm">
                    <span aria-hidden className="tnum grid h-9 w-9 shrink-0 place-items-center rounded-[var(--r-md)] bg-[var(--surface)] text-sm font-bold shadow-[var(--shadow-1)]">
                      {l.tooth}
                    </span>
                    <span className="min-w-0 flex-1">
                      <span className="flex flex-wrap items-center gap-1.5">
                        <span className="tnum rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-2 py-0.5 text-xs font-semibold">
                          {l.shade?.trim() ? l.shade : '—'}{l.shadeSystem?.trim() ? ` · ${l.shadeSystem}` : ''}
                        </span>
                        {l.material?.trim() ? <span className="max-w-full truncate text-xs st-mute">{l.material}</span> : null}
                        {l.implantSystem?.trim() ? <span className="max-w-full truncate text-xs st-mute">{l.implantSystem}</span> : null}
                      </span>
                      {l.status && l.status !== 'Active' ? (
                        <span className="mt-1 block text-xs st-faint"><StatusText code={l.status} /></span>
                      ) : null}
                    </span>
                    <span className="tnum shrink-0 rounded-[var(--r-sm)] bg-[var(--bg-deep)] px-2 py-0.5 text-xs font-bold">×{l.quantity}</span>
                  </li>
                ))}
              </ul>
            )}
          </Section>
          <PortalPrescriptionSection
            caseId={caseId ?? ''}
            status={detail.data.status}
            canWrite={effectiveCanWrite}
            onRevised={() => { detail.refresh(); setTrackTick((k) => k + 1); }}
          />
          {canViewInvoices ? (
            <Section
              title={t.pCaseInvoices}
              hint={t.pCaseInvoicesHint}
              action={
                <Link to={`/portal/invoices?caseId=${caseId}`} className="inline-flex min-h-[44px] items-center text-sm font-semibold text-[var(--accent-ink)] underline underline-offset-4">
                  {t.pCaseInvoiceLink}
                </Link>
              }
            >
              {caseInvoices.loading && !caseInvoices.data ? (
                <Skeleton lines={2} />
              ) : caseInvoices.error && !caseInvoices.data ? (
                <ErrorBox error={caseInvoices.error} onRetry={caseInvoices.refresh} />
              ) : (caseInvoices.data?.items.length ?? 0) === 0 ? (
                <Empty>{t.pInvEmpty}</Empty>
              ) : (
                <ul className="flex flex-col gap-2">
                  {(caseInvoices.data?.items ?? []).map((inv) => (
                    <li key={inv.invoiceId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-sm">
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <span className="tnum font-semibold">{inv.invoiceNumber}</span>
                        <Pill tone={inv.status === 'Paid' ? 'ok' : inv.status === 'PartiallyPaid' ? 'info' : inv.status === 'Issued' ? 'warn' : 'mute'}>
                          <StatusText code={inv.status} />
                        </Pill>
                      </div>
                      <p className="tnum mt-1 flex flex-wrap gap-x-3 gap-y-0.5 text-xs st-mute">
                        <span>{t.pInvTotal}: {formatMoney(inv.total, inv.currency, lang)}</span>
                        <span>{t.pInvBalance}: {formatMoney(inv.balance, inv.currency, lang)}</span>
                        {inv.dueDate ? <span>{t.pInvDue}: {formatDate(inv.dueDate, lang)}</span> : null}
                      </p>
                    </li>
                  ))}
                </ul>
              )}
            </Section>
          ) : null}
          <Section title={t.shipments} hint={t.portalShipmentsHint}>
            {shipments.loading ? (
              <Skeleton lines={2} />
            ) : shipments.error ? (
              <ErrorBox error={shipments.error} onRetry={shipments.refresh} />
            ) : !shipments.data || shipments.data.length === 0 ? (
              <Empty>{t.noShipments}</Empty>
            ) : (
              <ul className="flex flex-col gap-2">
                {shipments.data.map((s) => (
                  <li key={s.shipmentId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-sm">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <span className="tnum font-semibold">{s.shipmentNumber}</span>
                      <Pill tone={s.status === 'Delivered' ? 'ok' : s.status === 'Failed' || s.status === 'Returned' ? 'err' : 'info'}>
                        <StatusText code={s.status} />
                      </Pill>
                    </div>
                    <p className="tnum mt-0.5 text-xs st-faint">
                      {[s.method, s.trackingRef].filter(Boolean).join(' · ') || '—'}
                    </p>
                    {s.handedOverAtUtc || s.deliveredAtUtc ? (
                      <p className="tnum mt-0.5 text-xs st-faint">
                        {[s.handedOverAtUtc ? formatDateTime(s.handedOverAtUtc, lang) : null, s.deliveredAtUtc ? formatDateTime(s.deliveredAtUtc, lang) : null].filter(Boolean).join(dir === 'rtl' ? ' ← ' : ' → ')}
                      </p>
                    ) : null}
                  </li>
                ))}
              </ul>
            )}
          </Section>
          <PortalIntakeSection caseId={caseId ?? ''} />
          <Section title={t.portalFiles} hint={t.portalFilesHint}>
            {fileError ? <div className="mb-2"><ErrorBox error={fileError} /></div> : null}
            {filesLocked ? (
              <p className="text-sm st-mute" role="status">{locked ? t.pFilesLocked : t.pAcct_readOnlyHint}</p>
            ) : (
              <div
                role="presentation"
                onDragOver={(e) => { e.preventDefault(); setDragOver(true); }}
                onDragLeave={() => setDragOver(false)}
                onDrop={(e) => {
                  e.preventDefault();
                  setDragOver(false);
                  void uploadFiles(Array.from(e.dataTransfer.files ?? []));
                }}
                className={`mb-2 rounded-[var(--r-lg)] border border-dashed transition-colors duration-[var(--dur-std)] ${
                  dragOver ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : 'border-[var(--border-strong)] bg-[var(--surface-tint)]'
                }`}
              >
                <label className="flex min-h-[84px] cursor-pointer flex-col items-center justify-center gap-1.5 rounded-[var(--r-lg)] px-3 py-3 text-center text-sm font-semibold hover:text-[var(--accent-ink)]">
                  <input
                    type="file"
                    multiple
                    className="sr-only"
                    disabled={fileBusy}
                    onChange={(e) => {
                      const picked = Array.from(e.target.files ?? []);
                      e.target.value = '';
                      if (picked.length > 0) void uploadFiles(picked);
                    }}
                  />
                  <span aria-hidden className="grid h-9 w-9 place-items-center rounded-full bg-[var(--surface)] text-[var(--accent-ink)] shadow-[var(--shadow-1)]">
                    <Upload className="h-4 w-4" />
                  </span>
                  <span className="underline decoration-dotted underline-offset-4">
                    {fileBusy ? t.portalUploading : t.portalAttach}
                  </span>
                </label>
                {fileBusy ? <p role="status" className="tnum px-3 pb-2 text-center text-xs st-mute">{t.portalUploading}: {pendingNames.join(', ')}</p> : null}
              </div>
            )}
            {files.loading ? (
              <Skeleton lines={2} />
            ) : files.error ? (
              <ErrorBox error={files.error} onRetry={files.refresh} />
            ) : !files.data || files.data.length === 0 ? (
              <Empty>{t.portalNoFiles}</Empty>
            ) : (
              <ul className="flex flex-col gap-2">
                {files.data.map((f) => (
                  <li key={f.assetId} className="flex items-center gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-sm">
                    <span aria-hidden className="grid h-10 w-10 shrink-0 place-items-center rounded-[var(--r-md)] bg-[var(--accent-soft)] text-[var(--accent-ink)]">
                      <FileText className="h-5 w-5" />
                    </span>
                    <span className="min-w-0 flex-1">
                      <span className="flex min-w-0 items-center gap-1.5">
                        <span className="block min-w-0 truncate font-medium">{f.fileName}</span>
                        <span className="tnum shrink-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-1.5 py-0.5 text-[0.625rem] font-bold st-mute">
                          {fileExt(f.fileName)}
                        </span>
                        {typeof f.version === 'number' ? (
                          <span className="tnum shrink-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg-deep)] px-1.5 py-0.5 text-[0.625rem] font-bold text-[var(--ink)]">
                            v{f.version}
                          </span>
                        ) : null}
                      </span>
                      <span className="tnum mt-0.5 block truncate text-xs st-faint">{formatKB(f.sizeBytes)} · {formatDateTime(f.createdAtUtc, lang)}</span>
                    </span>
                    <span className="flex shrink-0 items-center gap-1">
                      {PREVIEWABLE(f.contentType) ? (
                        <PrimaryButton
                          type="button"
                          variant="ghost"
                          size="icon"
                          aria-label={`${t.preview} ${f.fileName}`}
                          title={t.preview}
                          onClick={() => void openPreview(f.assetId, f.fileName, f.contentType)}
                        >
                          <Eye aria-hidden />
                        </PrimaryButton>
                      ) : null}
                      <PrimaryButton
                        type="button"
                        variant="secondary"
                        size="icon"
                        aria-label={`${t.portalDownload} ${f.fileName}`}
                        title={t.portalDownload}
                        onClick={() => void downloadFile(f.assetId, f.fileName)}
                      >
                        <Download aria-hidden />
                      </PrimaryButton>
                    </span>
                  </li>
                ))}
              </ul>
            )}
            {previewFile ? <FilePreviewDialog file={previewFile} onClose={closePreview} /> : null}
          </Section>
          <Section title={t.notes} hint={t.portalNotesHint}>
            {notes.loading ? (
              <Skeleton lines={2} />
            ) : notes.error ? (
              <ErrorBox error={notes.error} onRetry={notes.refresh} />
            ) : (
              <>
                {!notes.data || notes.data.length === 0 ? (
                  <Empty>{t.pNoMessages}</Empty>
                ) : (
                  <ul className="mb-3 flex flex-col gap-2">
                    {notes.data.map((n) => {
                      const parent = n.replyToNoteId ? noteById.get(n.replyToNoteId) : undefined;
                      return (
                        <li
                          key={n.noteId}
                          className={`max-w-[92%] rounded-[var(--r-lg)] px-3.5 py-2.5 text-sm ${
                            n.isMine
                              ? 'ms-auto rounded-ee-[var(--r-sm)] bg-[var(--accent-soft)]'
                              : 'me-auto rounded-es-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)]'
                          }`}
                        >
                          <p className="whitespace-pre-wrap break-words" dir="auto">{n.body}</p>
                          {parent ? (
                            <p className="tnum mt-1 truncate text-xs st-faint"><span aria-hidden className="inline-block rtl:rotate-180">↩</span> {parent.body.slice(0, 80)}</p>
                          ) : null}
                          <p className="tnum mt-1 text-xs st-faint">
                            <span className="font-semibold">{n.isMine ? t.portalYou : t.portalLab}</span>
                            {' · '}{formatDateTime(n.createdAtUtc, lang)}
                          </p>
                        </li>
                      );
                    })}
                  </ul>
                )}
                {error ? <div className="mb-2"><ErrorBox error={error} /></div> : null}
                {!effectiveCanWrite ? (
                  <p className="text-xs st-mute" role="status">{t.pAcct_readOnlyHint}</p>
                ) : null}
                <form onSubmit={sendReply} className="flex flex-col gap-2 sm:flex-row">
                  <TextInput
                    value={reply}
                    onChange={(e) => setReply(e.target.value)}
                    placeholder={t.portalReplyPh}
                    maxLength={2000}
                    aria-label={t.portalReplyPh}
                    disabled={!effectiveCanWrite}
                    className="flex-1 !rounded-[var(--r-pill)]"
                  />
                  <Button type="submit" disabled={busy || !reply.trim() || !effectiveCanWrite}>{t.send}</Button>
                </form>
              </>
            )}
          </Section>
          {/* Module 02: clinic-visible case conversations (internal threads are
              never exposed on portal routes). */}
          <CaseCollaborationCenter
            mode="portal"
            caseId={caseId ?? ''}
            canWrite={effectiveCanWrite && perms.ready && perms.can('portal.communicate')}
            canClinicVisible
            canUpload={effectiveCanWrite && perms.ready && perms.can('portal.orders.create')}
            onChanged={() => detail.refresh()}
            anchor="portal-case-collaboration"
          />
          {/* Feature 39 collaboration workspace: discussions, shared files,
              tickets, annotations, approvals and history — all server-authorized
              per case; SSE hints only trigger an authorized REST refresh. */}
          <PortalCollaborationSection
            caseId={caseId ?? ''}
            canWrite={effectiveCanWrite}
            refreshKey={trackTick}
            onChanged={() => detail.refresh()}
          />
        </div>
      )}
    </Page>
  );
}

function PortalIntakeSection({ caseId }: { caseId: string }) {
  const { t, lang } = useLang();
  const data = useApi<PortalIntakeView>(caseId ? `/portal/cases/${caseId}/intake` : null);
  const [drafts, setDrafts] = useState<Record<string, string>>({});
  const [busy, setBusy] = useState<string | null>(null);
  const [error, setError] = useState<unknown>(null);

  function fieldKeysLabel(keys: string): string {
    if (!keys || keys === 'general') return t.inGeneral;
    const known: Record<string, string> = {
      tooth: t.tooth, shade: t.shade, material: t.material, quantity: t.quantity,
      patientRef: t.patientRef, priority: t.priority, dueDate: t.dueDate, notes: t.note,
    };
    return keys.split(',').map((key) => known[key.trim()] ?? key.trim()).join(' · ');
  }

  if (data.loading && !data.data) {
    return (
      <Section title={t.inPortalClarifications}>
        <Skeleton lines={2} />
      </Section>
    );
  }
  if (data.error) {
    return (
      <Section title={t.inPortalClarifications}>
        <ErrorBox error={data.error} onRetry={data.refresh} />
      </Section>
    );
  }
  if (!data.data || data.data.clarifications.length === 0) return null;

  async function respond(id: string) {
    const body = (drafts[id] ?? '').trim();
    if (body.length < 3 || busy) return;
    setBusy(id);
    setError(null);
    try {
      await api(`/portal/cases/${caseId}/intake/clarifications/${id}/respond`, {
        method: 'POST', body: JSON.stringify({ response: body }),
      });
      setDrafts((prev) => ({ ...prev, [id]: '' }));
      data.refresh();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(null);
    }
  }

  return (
    <Section title={t.inPortalClarifications} hint={`${data.data.clarifications.length}`}>
      {error ? <div className="mb-2"><ErrorBox error={error} /></div> : null}
      <ul className="flex flex-col gap-2">
        {data.data.clarifications.map((c) => (
          <li key={c.clarificationId} className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
            <div className="flex flex-wrap items-center justify-between gap-1">
              <Pill tone={c.status === 'Resolved' ? 'ok' : c.status === 'Answered' ? 'info' : 'warn'}>
                {c.status === 'Resolved' ? t.inResolved : c.status === 'Answered' ? t.inAnswered : t.inClarificationOpen}
              </Pill>
              <span className="tnum text-xs st-faint">{formatDateTime(c.askedAtUtc, lang)}</span>
            </div>
            <p className="mt-1.5 whitespace-pre-wrap break-words font-semibold" dir="auto">{c.question}</p>
            {c.fieldKeys && c.fieldKeys !== 'general' ? (
              <p className="tnum mt-0.5 text-[0.625rem] st-faint">{fieldKeysLabel(c.fieldKeys)}</p>
            ) : null}
            {c.response ? (
              <p className="mt-2 rounded-[var(--r-md)] bg-[var(--surface)] px-2.5 py-1.5 whitespace-pre-wrap break-words" dir="auto">{c.response}</p>
            ) : null}
            {c.status === 'Open' ? (
              <div className="mt-2 flex flex-col gap-1.5 sm:flex-row">
                <TextInput
                  value={drafts[c.clarificationId] ?? ''}
                  onChange={(e) => setDrafts((prev) => ({ ...prev, [c.clarificationId]: e.target.value }))}
                  placeholder={t.inPortalResponsePlaceholder}
                  maxLength={4000}
                  aria-label={t.inPortalResponsePlaceholder}
                  className="flex-1"
                />
                <SecondaryButton type="button" disabled={busy === c.clarificationId || (drafts[c.clarificationId] ?? '').trim().length < 3} onClick={() => void respond(c.clarificationId)}>
                  {t.inPortalSendResponse}
                </SecondaryButton>
              </div>
            ) : null}
          </li>
        ))}
      </ul>
      <p className="mt-2 text-[11px] st-faint">{t.inPortalReviewNote}</p>
    </Section>
  );
}
