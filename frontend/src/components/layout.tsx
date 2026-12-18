// AppShell: Digital Craft navigation. Mobile = topbar + icon bottom nav + motion drawer.
// Desktop = brand sidebar with section groups + command palette (real destinations only).
// Only REAL routes are listed (no fake modules). Server remains the authorization authority.

import { AnimatePresence, motion } from 'motion/react';
import { Fragment, Suspense, useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link, NavLink, useLocation, useNavigate, useOutlet, useParams } from 'react-router';
import { useAuth } from '../auth/session';
import { useApi } from './useApi';
import { LicenseBanner } from './LicenseBanner';
import { useLang } from '../i18n/lang';
import { ACCENTS, useTheme, type Accent } from '../theme/theme';
import { TIME_ZONES, TIME_ZONE_LABELS, useDisplayPrefs, type Density, type TimeZonePref } from '../theme/display';
import { RequireSession } from '../auth/gate';
import { ApiError, api } from '../api/client';
import { formatDateTime } from '../i18n/format';
import { NOTIF_CHANGED_EVENT, categoryLabel, eventCopy, unreadLabel, type Notif } from '../notifications';
import { interpretApiError } from '../i18n/errors';
import { Dialog, FwdArrow, Popover, PopoverItem, SegmentedControl, TextInput } from './ui';
import { Avatar, avatarInitials } from './ui/avatar';
import { Star as StarLucide, Type as TypeLucide } from 'lucide-react';
import { LoadingScreen } from './ui/loading-screen';
import { RouteErrorBoundary } from './RouteErrorBoundary';
import {
  Breadcrumb,
  BreadcrumbEllipsis,
  BreadcrumbItem,
  BreadcrumbLink,
  BreadcrumbList,
  BreadcrumbPage,
  BreadcrumbSeparator,
} from '@/components/ui/breadcrumb';
import { LANGS, LANG_NAMES } from '../i18n/lang';
import { readPref, usePrefsUser, writePref } from '../theme/prefs';
import { clearRecents, readFavorites, readNavGroups, readPinnedKeys, readRecents, recordPath, recordRecent, writeNavGroups, type NavLabelKey } from './navMeta';
import { recordLearnRouteVisit } from './academyLearn';
import { TourPanel } from './academyTour';
// NavLabelKey lives in navMeta (single source shared with Account/Gate/Home).

function Icon({ d }: { d: string }) {
  return (
    <svg aria-hidden viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth={1.7} className="h-5 w-5">
      <path d={d} strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}

const icons: Record<NavLabelKey, string> = {
  home: 'M3 10.5 10 3.5l7 7M5 9.5V16.5h10V9.5',
  overview: 'M10 2.8 3.5 6.2v3.6c0 4 2.8 6.6 6.5 7.4 3.7-.8 6.5-3.4 6.5-7.4V6.2L10 2.8Zm0 4v3.5m0 3.5v.01',
  work: 'M4 4.5h12v11H4zM7 8.5h6M7 11h6M7 14l2.5 2.5L13 13',
  members: 'M7 8a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5Zm7 1a2 2 0 1 0 0-4M3.5 16.5c.6-3 2.7-4.5 5-4.5s4.4 1.5 5 4.5M13 12.3c2 .3 3.2 1.6 3.6 4',
  roles: 'M10 2.8 3.5 6.2v3.6c0 4 2.8 6.6 6.5 7.4 3.7-.8 6.5-3.4 6.5-7.4V6.2L10 2.8Zm3 5.2-3.4 3.4-1.6-1.6',
  invitations: 'M3.5 5.5h13v9h-13zM3.5 6.5 10 11l6.5-4.5',
  branches: 'M6 3.5v12M6 6.5c0-1 1-2 3-2h4M6 12.5c0-1 1-2 3-2h5.5M15 3.5h1.5M15 16.5h1.5',
  audit: 'M5 3.5h7l3 3v10H5zM12 3.5V7h3M8 11h4M8 13.8h4',
  ops: 'M10 3.5a6.5 6.5 0 1 0 3.8 11.8M10 7.5V10l2.5 2.5',
  release: 'M10 3.5 4 6v5c0 4 2.5 6.3 6 7 3.5-.7 6-3 6-7V6l-6-2.5ZM8.5 10.5l1.8 1.8 3.2-3.6',
  studio: 'M10 2.8 17 6.5v7L10 17.2 3 13.5v-7L10 2.8ZM3 6.5l7 3.7 7-3.7M10 10.2v7',
  studioHome: 'M3 3.5h6v5H3v-5Zm8 0h6v3h-6v-3ZM3 10.5h6v6H3v-6Zm8-2h6v8h-6v-8Z',
  clinics: 'M4 16.5V8l6-4.5L16 8v8.5M4 16.5h12M8 16.5v-5h4v5',
  customers: 'M7 8a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5Zm6.5 8.5c-.4-2.6-2-4.2-4.6-4.8M4 16.5c.4-2.2 1.8-3.8 3.9-4.3M14.5 7.5h3M16 6v3',
  cases: 'M4 4.5h12v11H4zM7 8.5h6M7 11.5h6M7 14.5h3.5',
  queue: 'M4 5.5h12M4 10h12M4 14.5h12M7 3.5v13',
  production: 'M3.5 3.5h5v13h-5zM8.5 3.5h5v9h-5zM13.5 3.5h3v6h-3z',
  cadcam: 'M10 2.8c2.2-1.4 4.8-1.1 6.1.6 1.2 1.5.8 3.3.1 4.6-.6 1.1-.9 1.8-1.1 3.1-.2 1.3-.9 1.9-1.5 1.3-.6-.6-.7-1.8-1-3.2-.2-.8-.7-1.3-1.4-1.3s-1.2.5-1.4 1.3c-.3 1.4-.4 2.6-1 3.2-.6.6-1.3 0-1.5-1.3-.2-1.3-.5-2-1.1-3.1-.7-1.3-1.1-3.1.1-4.6C5.2 1.7 7.8 1.4 10 2.8Z',
  quality: 'M10 2.8 3.5 6.2v3.6c0 4 2.8 6.6 6.5 7.4 3.7-.8 6.5-3.4 6.5-7.4V6.2L10 2.8Zm-3.5 6.5 2.5 2.5 4-4.5',
  qualityCenter: 'M5 3.5h10v13H5zM8 7l1.5 1.5L12 5.5M8 12h4M8 14.5h4',
  qualityPlans: 'M5 3.5h10v13H5zM8 7h4M8 10h4M8 13h2.5M15.5 8.5a2.5 2.5 0 1 1-3.5 2.2',
  capa: 'M5 3.5h10v13H5zM8 7h4M8 10h4M8 13h2.5M13 3.5l2 2v8.5',
  costing: 'M4 16.5V9l3-2v9M10 16.5V4l3 2.5v10M16 16.5v-6M2.5 16.5h15',
  qualityIntelligence: 'M3 16.5h14M4.5 16.5V10l3-2v8.5M9.5 16.5V6l3 2.5v8M14.5 16.5V9l2-1.5v9M4 5.5c2.5 2 4.5 2.5 7 1.5',
  desk: 'M4 4.5h12v11H4zM7 12.5l1.5 1.5 3-3.5M7 8.5h6',
  shipments: 'M2.5 6.5h11v9h-11zM13.5 9.5h3l2 2.5v3.5h-5M5.5 15.5a1.5 1.5 0 1 0 0 .01M14.5 15.5a1.5 1.5 0 1 0 0 .01',
  catalog: 'M4 4.5h12v11H4zM4 8h12M7 4.5v11',
  priceLists: 'M5 3.5h10v13H5zM8 7h4M8 10h4M8 13h2.5',
  commercial: 'M4 4.5h12v11H4zM7 8.5h6M7 11.5h6M10 12.5l2 2 3.5-4M7 14.5h3',
  inventory: 'M4 7.5 10 3.5l6 4v9l-6 4-6-4v-9ZM4 7.5l6 4 6-4M10 11.5v5.5',
  equipment: 'M10 3.5v3M10 13.5v3M3.5 10h3M13.5 10h3M5.6 5.6l2.1 2.1M12.3 12.3l2.1 2.1M14.4 5.6l-2.1 2.1M7.7 12.3l-2.1 2.1',
  execution: 'M3.5 4.5h13v11h-13zM6 8h4M6 11h7M6 14h3M13.5 7.5l1.5 1.5-1.5 1.5',
  knowledge: 'M5 3.5h10v13H5zM8 7h4M8 10h4M8 13h2.5',
  knowledgeAssistant: 'M5 3.5h7l3 3v10H5zM12 3.5V7h3M7.5 10.5h3M7 13h2M11.5 11.5a2 2 0 1 0 0 4 2 2 0 0 0 0-4Zm3 3 1.5 1.5',
  automations: 'M4 5.5h6v4H4zM14 5.5h2v9h-2zM4 12h6v3H4zM7 9.5v2.5M10 14h4',
  controlTower: 'M3 19.5h18M5 19.5V9l7-4.5L19 9v10.5M9 19.5v-5h6v5M8.5 11h1M14.5 11h1',
  scheduling: 'M4 5.5h16v13H4zM4 10h16M8 3.5v4M16 3.5v4M7 13h4M7 16h6',
  productionPlanning: 'M4 5.5h12v9H4zM4 9.5h12M7 4v3M13 4v3M6.8 12h2.4M10.8 12h2.4',
  workforce: 'M7 8a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5Zm7 1a2 2 0 1 0 0-4M3.5 16.5c.6-3 2.7-4.5 5-4.5s4.4 1.5 5 4.5M13 12.3c2 .3 3.2 1.6 3.6 4M10 2.8 3.5 6.2v3.6c0 4 2.8 6.6 6.5 7.4 3.7-.8 6.5-3.4 6.5-7.4V6.2L10 2.8Z',
  integrations: 'M4 7.5 10 3.5l6 4v9l-6 4-6-4v-9ZM4 7.5l6 4 6-4M10 11.5v5.5M7 8.5h6',
  partners: 'M10 3.5v3M10 13.5v3M3.5 10h3M13.5 10h3M10 7.5a2.5 2.5 0 1 0 0 5 2.5 2.5 0 0 0 0-5Z',
  subscription: 'M5 3.5h10v13H5zM8 7h4M8 10h4M8 13h2.5',
  analytics: 'M4 16.5V12l3-2v6.5M10 16.5V7l3 2v7.5M16 16.5V10l2 1.5v5M2.5 16.5h15',
  enterprise: 'M3.5 16.5h13M5 16.5V9.5h4v7M11 16.5V5.5h4v11',
  academy: 'M10 3.5 3.5 7.5 10 11.5l6.5-4L10 3.5ZM5 9.5V14l5 2.5 5-2.5V9.5M8 12.5h4',
  records: 'M5 3.5h10v13H5zM8 7h4M8 10.5h4M8 14h2.5',
  procurement: 'M4 4.5h12v11H4zM7 8.5h6M7 11.5h4M7 14.5h6',
  finance: 'M4 16.5V9l3-2v9M10 16.5V4l3 2.5v10M16 16.5v-6M2.5 16.5h15',
  reports: 'M4 16.5V12l3-2v6.5M10 16.5V7l3 2v7.5M16 16.5V10l2 1.5v5M2.5 16.5h15',
  exceptions: 'M10 3.5 2.5 16.5h15L10 3.5ZM10 8v4m0 2.5v.01',
  imports: 'M10 3.5v9M7 9.5l3 3 3-3M4.5 13.5v3h11v-3',
  assets: 'M4 5.5h5.5l1.5 2h5v7H4zM4 5.5v9M7.5 12.5h5',
  documents: 'M5 3.5h7l3 3v10H5zM12 3.5V7h3M7.8 11.2a2 2 0 1 0 0 4 2 2 0 0 0 0-4Zm3 3 1.7 1.7',
  notifications: 'M10 2.8a4.2 4.2 0 0 0-4.2 4.2c0 3.5-1.4 4.6-1.4 4.6h11.2s-1.4-1.1-1.4-4.6A4.2 4.2 0 0 0 10 2.8ZM8.2 14.5a1.9 1.9 0 0 0 3.6 0',
  account: 'M10 10.5a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7Zm-6.5 7c.8-3.2 3-4.8 6.5-4.8s5.7 1.6 6.5 4.8',
  copilot: 'M10 2.4 11.8 6.7 16.1 8.5 11.8 10.3 10 14.6 8.2 10.3 3.9 8.5 8.2 6.7ZM15.2 14.2l.7 1.6 1.6.7-1.6.7-.7 1.6-.7-1.6-1.6-.7 1.6-.7Z',
  intake: 'M5 3.5h7l3 3v10H5zM12 3.5V7h3M8 8.5h4M8 11.5h4M8 14.5h2.5',
  workflow: 'M3 3h5v4H3zM12 13h5v4h-5zM8 5h2.5a1.5 1.5 0 0 1 1.5 1.5V13M12 15H6.5A1.5 1.5 0 0 1 5 13.5V7',
  workflows: 'M4 4.5h12v11H4zM7 8.5h6M7 11h6M7 13.5l1.8 1.8L12 12M13.5 15.5l1 1 2-2.5',
  tasks: 'M4 5.5l8 0M4 10l8 0M4 14.5l8 0M15.5 4.5l1.2 1.2 2.3-2.7M15.5 9.5l1.2 1.2 2.3-2.7M15.5 14.5l1.2 1.2 2.3-2.7',
  orgStructure: 'M3 13h2V8H3v5zM9 13h2V4H9v9zM15 13h2V5h-2v8zM3 18h18v-2H3v2z',
  forecasting: 'M3 16.5h14M4 16.5V11l3-2v7.5M9.5 16.5V7l3 2v7.5M15 16.5V9l2 1.5v6M4 5.5c2.5 2 4.5 2.5 7 1.5',
  branding: 'M4 5.5h12v4H4zM4 12h12M4 16.5h7M16.5 13.5l1.5 1.5 3-3',
  prescriptions: 'M6 3.5h8l2.5 2.5v10.5H6zM9 3.5V7h4M9 10h4M9 13h2.5',
};

function BrandMark() {
  return (
    <svg aria-hidden viewBox="0 0 32 32" className="h-8 w-8 shrink-0">
      <rect x="1.5" y="1.5" width="29" height="29" rx="9" fill="var(--ink)" />
      <path
        d="M10 9.5c0-1 1-1.8 2.2-1.5C13.7 8.3 14 9.5 15 9.5h2c1 0 1.3-1.2 2.8-1.5 1.2-.3 2.2.5 2.2 1.5 0 2.5-1 3.5-1.3 6-.2 1.6-.5 5-1.7 5-1.4 0-1-3.5-2-3.5s-.6 3.5-2 3.5c-1.2 0-1.5-3.4-1.7-5-.3-2.5-1.3-3.5-1.3-6Z"
        fill="none"
        stroke="var(--bg)"
        strokeWidth="1.8"
        strokeLinejoin="round"
      />
      <circle cx="22.5" cy="22.5" r="3.2" fill="var(--craft)" />
    </svg>
  );
}

interface Dest {
  key: NavLabelKey;
  to: string;
  end?: boolean;
}

interface NavGroup {
  id: string;
  titleKey:
    | 'navGroupWorkspace'
    | 'navGroupCases'
    | 'navGroupProduction'
    | 'navGroupCommercial'
    | 'navGroupDigital'
    | 'navGroupKnowledge'
    | 'navGroupOrganization'
    | 'navGroupGovernance';
  keys: NavLabelKey[];
}

// Batch107: single navigation registry. The SAME groups drive the desktop
// sidebar, the collapsed rail, the mobile drawer and the nav search — no
// duplicated module lists. Every dest appears in exactly one group.
const NAV_GROUPS: NavGroup[] = [
  { id: 'workspace', titleKey: 'navGroupWorkspace', keys: ['home', 'work', 'overview', 'copilot', 'automations'] },
  { id: 'cases', titleKey: 'navGroupCases', keys: ['cases', 'intake', 'prescriptions', 'clinics', 'customers', 'queue', 'desk', 'catalog'] },
  { id: 'production', titleKey: 'navGroupProduction', keys: ['production', 'execution', 'controlTower', 'scheduling', 'productionPlanning', 'workflows', 'tasks', 'workflow', 'forecasting', 'cadcam', 'equipment', 'shipments', 'inventory', 'procurement'] },
  { id: 'commercial', titleKey: 'navGroupCommercial', keys: ['commercial', 'priceLists', 'finance', 'costing', 'subscription', 'reports'] },
  { id: 'digital', titleKey: 'navGroupDigital', keys: ['studioHome', 'studio', 'assets', 'documents', 'quality', 'qualityCenter', 'qualityPlans', 'qualityIntelligence', 'capa'] },
  { id: 'knowledge', titleKey: 'navGroupKnowledge', keys: ['knowledge', 'knowledgeAssistant', 'integrations', 'partners', 'analytics'] },
  { id: 'organization', titleKey: 'navGroupOrganization', keys: ['members', 'roles', 'invitations', 'branches', 'orgStructure', 'workforce', 'branding', 'enterprise', 'academy'] },
  { id: 'governance', titleKey: 'navGroupGovernance', keys: ['audit', 'records', 'ops', 'release', 'exceptions', 'imports', 'notifications', 'account'] },
];

const NAV_GROUP_IDS = NAV_GROUPS.map((g) => g.id);

/** Dictionary key for every navigation entry. One map drives the sidebar,
 *  drawer, palette, breadcrumbs, tab title and the Account landing selector,
 *  so an internal route key (`controlTower`) is never rendered as UI copy. */
const NAV_LABEL_KEYS: Record<NavLabelKey, string> = {
  home: 'home',
  overview: 'governance',
  work: 'workbench',
  members: 'members',
  roles: 'roles',
  invitations: 'invitations',
  branches: 'branches',
  audit: 'audit',
  ops: 'ops',
  release: 'release',
  studio: 'studio',
  studioHome: 'studioHome',
  clinics: 'clinics',
  customers: 'cust_accounts',
  catalog: 'catalog',
  priceLists: 'priceLists',
  commercial: 'coTitle',
  cases: 'cases',
  queue: 'queue',
  production: 'production',
  cadcam: 'pvTitle',
  quality: 'dataQuality',
  desk: 'desk',
  shipments: 'shipments',
  inventory: 'inventory',
  execution: 'executionCenter',
  equipment: 'equipment',
  knowledge: 'knowledge',
  knowledgeAssistant: 'knowledgeAssistant',
  automations: 'autoTitle',
  controlTower: 'ctTitle',
  scheduling: 'schedTitle',
  productionPlanning: 'po_nav',
  workforce: 'wf_nav',
  integrations: 'integrations',
  partners: 'partners',
  subscription: 'subscription',
  analytics: 'analytics',
  enterprise: 'enterprise',
  academy: 'academy',
  records: 'gov_records',
  qualityCenter: 'qualityCenter',
  qualityPlans: 'qualityPlans',
  qualityIntelligence: 'qualityIntelligence',
  capa: 'capa_nav',
  costing: 'costing_nav',
  procurement: 'procurement',
  finance: 'finance',
  reports: 'reports',
  exceptions: 'exceptions',
  imports: 'imports',
  assets: 'assets',
  notifications: 'notifications',
  account: 'account',
  copilot: 'copShort',
  intake: 'inShort',
  workflow: 'wfShort',
  workflows: 'wfeTitle',
  tasks: 'tasks',
  orgStructure: 'ouTitle',
  documents: 'documents',
  forecasting: 'forecastShort',
  branding: 'branding',
  prescriptions: 'rxNavTitle',
};

/** Localized label for one nav key (fallback: the key, never a raw crash). */
export function navLabel(t: Record<string, string>, key: NavLabelKey): string {
  return t[NAV_LABEL_KEYS[key]] ?? key;
}

function navLabels(t: Record<string, string>): Record<NavLabelKey, string> {
  const out = {} as Record<NavLabelKey, string>;
  (Object.keys(NAV_LABEL_KEYS) as NavLabelKey[]).forEach((key) => {
    out[key] = navLabel(t, key);
  });
  return out;
}

function routeKeyOf(pathname: string): string {
  const segments = pathname.split('?')[0].replace(/\/$/, '').split('/').filter(Boolean);
  const slug = segments[2] ?? '';
  if (slug === '') return 'home';
  if (slug === 'price-lists') return 'priceLists';
  if (slug === 'quality-center') return 'qualityCenter';
  if (slug === 'quality-plans') return 'qualityPlans';
  if (slug === 'quality-intelligence') return 'qualityIntelligence';
  if (slug === 'capa') return 'capa';
  if (slug === 'costing') return 'costing';
  if (slug === 'knowledge-assistant') return 'knowledgeAssistant';
  if (slug === 'equipment-center') return 'equipment';
  if (slug === 'inventory-center') return 'inventory';
  if (slug === 'execution-center') return 'execution';
  if (slug === 'control-tower') return 'controlTower';
  if (slug === 'customer-accounts') return 'customers';
  if (slug === 'org-structure') return 'orgStructure';
  if (slug === 'studio-home') return 'studioHome';
  if (slug === 'workflow-instances') return 'workflows';
  return slug;
}

function useWideScreen(): boolean {
  const [wide, setWide] = useState(
    () => typeof window !== 'undefined' && window.matchMedia('(min-width: 1280px)').matches,
  );
  useEffect(() => {
    const mq = window.matchMedia('(min-width: 1280px)');
    const onChange = () => setWide(mq.matches);
    mq.addEventListener?.('change', onChange);
    return () => mq.removeEventListener?.('change', onChange);
  }, []);
  return wide;
}

function readPins(): NavLabelKey[] {
  try {
    const raw = readPref('navPins');
    if (!raw) return [];
    const parsed: unknown = JSON.parse(raw);
    if (!Array.isArray(parsed)) return [];
    const known = new Set<string>(NAV_GROUPS.flatMap((g) => g.keys));
    return parsed.filter((k): k is NavLabelKey => typeof k === 'string' && known.has(k)).slice(0, 6);
  } catch {
    return [];
  }
}

export function AppShell() {
  const { t, dir } = useLang();
  const { logout, memberships, ready, tokens } = useAuth();
  const { orgId } = useParams();
  const [drawer, setDrawer] = useState(false);
  const [palette, setPalette] = useState(false);
  const base = `/org/${orgId}`;
  // Phase 70 P1: keyboard focus must return to the drawer trigger when the
  // mobile drawer closes (Escape, backdrop, or destination pick). Without
  // this, focus drops to <body> and keyboard users lose their place.
  const moreRef = useRef<HTMLButtonElement | null>(null);
  const menuRef = useRef<HTMLButtonElement | null>(null);
  const drawerOpener = useRef<'more' | 'menu' | null>(null);
  const drawerPanelRef = useRef<HTMLDivElement | null>(null);
  // Drawer focus trap-lite: Tab cycles inside the panel. The inert siblings
  // already remove the background from the tab order; this guards the edges
  // so Tab/Shift+Tab wrap instead of leaking focus out of the modal drawer.
  function onDrawerKeyDown(e: React.KeyboardEvent) {
    if (e.key !== 'Tab') return;
    const root = drawerPanelRef.current;
    if (!root) return;
    const items = Array.from(
      root.querySelectorAll<HTMLElement>(
        'a[href], button:not(:disabled), input:not(:disabled), select:not(:disabled), textarea:not(:disabled), [tabindex]:not([tabindex="-1"])',
      ),
    ).filter((el) => el.getClientRects().length > 0);
    if (items.length === 0) {
      e.preventDefault();
      return;
    }
    const first = items[0];
    const last = items[items.length - 1];
    const active = document.activeElement as HTMLElement | null;
    if (e.shiftKey && (active === first || !root.contains(active))) {
      e.preventDefault();
      last.focus();
    } else if (!e.shiftKey && active === last) {
      e.preventDefault();
      first.focus();
    }
  }
  const wasDrawerOpen = useRef(false);
  useEffect(() => {
    if (wasDrawerOpen.current && !drawer) {
      const target = drawerOpener.current === 'menu' ? menuRef.current : moreRef.current;
      target?.focus({ preventScroll: true });
      drawerOpener.current = null;
      // Fresh menu on every open: a stale drawer search would reopen into a
      // filtered flat list instead of the focused group view.
      setDrawerQuery('');
    }
    wasDrawerOpen.current = drawer;
  }, [drawer]);

  useEffect(() => {
    if (!drawer) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setDrawer(false);
    };
    document.addEventListener('keydown', onKey);
    // Scroll lock: the page behind the drawer must not scroll (touch + wheel
    // + keyboard). Restored exactly on close; never left stuck on unmount.
    const root = document.documentElement;
    const prev = root.style.overflow;
    root.style.overflow = 'hidden';
    return () => {
      document.removeEventListener('keydown', onKey);
      root.style.overflow = prev;
    };
  }, [drawer]);

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
        event.preventDefault();
        setPalette((v) => !v);
      }
    };
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, []);

  // Stable identity: the per-route title effect below depends on this map, and a
  // fresh object every render let the shell title overwrite page-specific titles
  // (e.g. the case number) as soon as the page data arrived.
  const labels = useMemo(() => navLabels(t), [t]);

  const dests: Dest[] = useMemo(
    () => [
      { key: 'home', to: base, end: true },
      { key: 'overview', to: `${base}/overview` },
      { key: 'work', to: `${base}/work` },
      { key: 'members', to: `${base}/members` },
      { key: 'roles', to: `${base}/roles` },
      { key: 'invitations', to: `${base}/invitations` },
      { key: 'branches', to: `${base}/branches` },
      { key: 'audit', to: `${base}/audit` },
      { key: 'records', to: `${base}/records` },
      { key: 'ops', to: `${base}/ops` },
      { key: 'release', to: `${base}/release` },
      { key: 'clinics', to: `${base}/clinics` },
      { key: 'customers', to: `${base}/customer-accounts` },
      { key: 'cases', to: `${base}/cases` },
      { key: 'intake', to: `${base}/intake` },
      { key: 'prescriptions', to: `${base}/prescriptions` },
      { key: 'workflow', to: `${base}/workflow` },
      { key: 'workflows', to: `${base}/workflows` },
      { key: 'tasks', to: `${base}/tasks` },
      { key: 'orgStructure', to: `${base}/org-structure` },
      { key: 'forecasting', to: `${base}/forecasting` },
      { key: 'queue', to: `${base}/queue` },
      { key: 'production', to: `${base}/production` },
      { key: 'cadcam', to: `${base}/cadcam` },
      { key: 'copilot', to: `${base}/copilot` },
      { key: 'quality', to: `${base}/quality` },
      { key: 'qualityCenter', to: `${base}/quality-center` },
      { key: 'qualityPlans', to: `${base}/quality-plans` },
      { key: 'qualityIntelligence', to: `${base}/quality-intelligence` },
      { key: 'capa', to: `${base}/capa` },
      { key: 'costing', to: `${base}/costing` },
      { key: 'desk', to: `${base}/desk` },
      { key: 'notifications', to: `${base}/notifications` },
      { key: 'shipments', to: `${base}/shipments` },
      { key: 'catalog', to: `${base}/catalog` },
      { key: 'priceLists', to: `${base}/price-lists` },
      { key: 'commercial', to: `${base}/commercial` },
      { key: 'inventory', to: `${base}/inventory-center` },
      { key: 'execution', to: `${base}/execution-center` },
      { key: 'equipment', to: `${base}/equipment-center` },
      { key: 'knowledge', to: `${base}/knowledge` },
      { key: 'knowledgeAssistant', to: `${base}/knowledge-assistant` },
      { key: 'automations', to: `${base}/automations` },
      { key: 'controlTower', to: `${base}/control-tower` },
      { key: 'scheduling', to: `${base}/scheduling` },
    { key: 'productionPlanning', to: `${base}/production-planning` },
    { key: 'workforce', to: `${base}/workforce` },
      { key: 'integrations', to: `${base}/integrations` },
      { key: 'partners', to: `${base}/partners` },
      { key: 'subscription', to: `${base}/subscription` },
      { key: 'analytics', to: `${base}/analytics` },
      { key: 'enterprise', to: `${base}/enterprise` },
      { key: 'academy', to: `${base}/academy` },
      { key: 'procurement', to: `${base}/procurement` },
      { key: 'finance', to: `${base}/finance` },
      { key: 'reports', to: `${base}/reports` },
      { key: 'exceptions', to: `${base}/exceptions` },
      { key: 'imports', to: `${base}/imports` },
      { key: 'assets', to: `${base}/assets` },
      { key: 'documents', to: `${base}/documents` },
      { key: 'studio', to: `${base}/studio` },
      { key: 'studioHome', to: `${base}/studio-home` },
      { key: 'branding', to: `${base}/branding` },
      { key: 'account', to: `${base}/account` },
    ],
    [base],
  );

  const shared = { base, labels, dests, logout: () => void logout(), t };
  const groupTitles = useMemo(
    () =>
      NAV_GROUPS.map((g) => ({
        id: g.id,
        title: (t as Record<string, string>)[g.titleKey],
        keys: g.keys,
      })),
    [t],
  );
  const location = useLocation();
  const outlet = useOutlet();

  // Phase 05: role-appropriate navigation. The server remains the authorization
  // authority; the shell hides administrative destinations the current membership
  // cannot use (owner bypasses). The scope read itself requires users.read, so a
  // 403 means a non-roster principal: hide the admin surface but keep operational
  // destinations (the server still guards every route). Until the read lands — or
  // on any other error — everything stays visible so navigation can never lock out.
  const activeMembershipId = memberships.find((m) => m.orgId === orgId)?.membershipId ?? null;
  // Gate the permission read on a real access token. Memberships are restored
  // from session metadata before the silent refresh resolves, so reading here
  // without a token fired an anonymous request and logged a 401 on every reload.
  const accessToken = tokens?.accessToken ?? null;
  const effPerms = useApi<{ membershipId: string; isOwner: boolean; permissions: { permission: string }[] }>(
    activeMembershipId && accessToken
      ? `/memberships/${activeMembershipId}/effective-permissions`
      : null,
  );
  const scopeDenied = effPerms.error instanceof ApiError && effPerms.error.problem.status === 403;
  const ADMIN_NAV_PERMS = useMemo(
    () => new Set(['users.read', 'roles.manage', 'users.invite', 'branches.manage', 'audit.read', 'pricing.read']),
    [],
  );
  const hasPerm = (perm: string) => {
    if (effPerms.data)
      return effPerms.data.isOwner || effPerms.data.permissions.some((p) => p.permission === perm);
    if (scopeDenied) return !ADMIN_NAV_PERMS.has(perm);
    return true;
  };
  const visibleDests = useMemo(
    () => dests.filter((d) => {
      switch (d.key) {
        case 'members': return hasPerm('users.read');
        case 'overview': return hasPerm('users.read') || hasPerm('users.invite') || hasPerm('roles.manage') || hasPerm('audit.read');
        case 'roles': return hasPerm('roles.manage');
        case 'invitations': return hasPerm('users.invite');
        case 'branches': return hasPerm('branches.manage');
        case 'audit': return hasPerm('audit.read');
        case 'records': return hasPerm('users.read');
        case 'priceLists': return hasPerm('pricing.read');
        case 'commercial': return hasPerm('pricing.read');
        case 'assets': return hasPerm('assets.read');
        case 'documents': return hasPerm('assets.read');
        case 'knowledgeAssistant': return hasPerm('knowledge.read');
        case 'automations': return hasPerm('automation.read');
        case 'equipment': return hasPerm('equipment.read');
        case 'execution': return hasPerm('tasks.read');
        case 'controlTower': return hasPerm('tasks.read');
        case 'scheduling': return hasPerm('scheduling.read');
        case 'productionPlanning': return hasPerm('scheduling.read');
        case 'workforce': return hasPerm('workforce.read');
        case 'copilot': return hasPerm('ai.read');
        case 'intake': return hasPerm('cases.read');
        case 'prescriptions': return hasPerm('catalog.manage');
        case 'workflow': return hasPerm('tasks.read');
        case 'workflows': return hasPerm('workflow.read');
        case 'tasks': return hasPerm('tasks.read');
        case 'orgStructure': return hasPerm('org.structure.read');
        case 'forecasting': return hasPerm('tasks.read');
        case 'qualityIntelligence': return hasPerm('quality.read');
       case 'qualityPlans': return hasPerm('quality.read');
        case 'capa': return hasPerm('capa.read');
        case 'costing': return hasPerm('costing.read');
        case 'notifications': return hasPerm('notifications.read');
        case 'partners': return hasPerm('partners.read');
        case 'subscription': return hasPerm('saas.read');
        case 'analytics': return hasPerm('reports.view');
        default: return true;
      }
    }),
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [base, effPerms.data, effPerms.error],
  );
  const bottomSecond = hasPerm('users.read')
    ? { to: `${base}/members`, label: labels.members, icon: icons.members }
    : hasPerm('tasks.read')
      ? { to: `${base}/queue`, label: labels.queue, icon: icons.queue }
      : { to: `${base}/cases`, label: labels.cases, icon: icons.cases };
  // Phase 62: slim footer identity. Server memberships carry orgName + role
  // names (never personal data); the owner bypass shows the admin role.
  const myMembership = memberships.find((m) => m.orgId === orgId) ?? null;
  const shellOrgName = myMembership?.orgName ?? '';
  const shellRole = effPerms.data?.isOwner
    ? (myMembership?.roles.find((r) => r.toLowerCase() === 'administrator') ?? myMembership?.roles[0] ?? '')
    : (myMembership?.roles[0] ?? '');
  const shellAccountTo = `${base}/account`;

  // Batch107 navigation state. Collapse + pins persist per account (device
  // fallback) via the user-scoped prefs store — never personal data, only
  // module keys and a boolean. Group expansion defaults to everything open
  // (the active route must never hide); the user may collapse groups, and the
  // active group re-opens automatically on navigation.
  const [navCollapsed, setNavCollapsed] = useState(() => {
    try {
      return readPref('navCollapsed') === '1';
    } catch {
      return false;
    }
  });
  const [pins, setPins] = useState<NavLabelKey[]>(() => readPins());
  // Prefs are user-scoped via the in-memory access token (restored async via
  // silent refresh). The first render is anonymous, so re-resolve once the
  // account is known and whenever it changes — otherwise pins/collapse set
  // before reload would never reappear after boot.
  const syncNavPrefs = useCallback(() => {
    setPins(readPins());
    try {
      setNavCollapsed(readPref('navCollapsed') === '1');
    } catch {
      /* ignore */
    }
  }, []);
  usePrefsUser(syncNavPrefs);
  useEffect(() => {
    syncNavPrefs();
  }, [ready, syncNavPrefs]);
  const [navQuery, setNavQuery] = useState('');
  const [drawerQuery, setDrawerQuery] = useState('');
  const [openGroups, setOpenGroups] = useState<string[] | null>(() =>
    // Persisted expansion: collapsing a group survives reloads (module ids
    // only). Absent/invalid pref = all open so the active route never hides.
    readNavGroups(NAV_GROUP_IDS));
  const wideScreen = useWideScreen();
  const rail = !wideScreen || navCollapsed;

  const toggleCollapsed = useCallback(() => {
    setNavCollapsed((prev) => {
      const next = !prev;
      try {
        writePref('navCollapsed', next ? '1' : '');
      } catch {
        /* private mode: preference simply does not persist */
      }
      return next;
    });
  }, []);

  const togglePin = useCallback((key: NavLabelKey) => {
    setPins((prev) => {
      const next = prev.includes(key) ? prev.filter((k) => k !== key) : [...prev, key].slice(-6);
      try {
        writePref('navPins', JSON.stringify(next));
      } catch {
        /* ignore */
      }
      return next;
    });
  }, []);

  // Resolve the active nav key from the URL (detail routes keep their parent
  // section, mirroring the breadcrumb logic) so its group can stay open.
  const activeRouteKey = routeKeyOf(location.pathname);
  const activeGroupId =
    NAV_GROUPS.find((g) => g.keys.includes(activeRouteKey as NavLabelKey))?.id ?? null;

  const toggleGroup = useCallback((id: string) => {
    setOpenGroups((prev) => {
      const base = prev ?? NAV_GROUP_IDS;
      const next = base.includes(id) ? base.filter((g) => g !== id) : [...base, id];
      writeNavGroups(next);
      return next;
    });
  }, []);

  useEffect(() => {
    if (activeGroupId === null) return;
    setOpenGroups((prev) => {
      if (prev === null) return prev;
      return prev.includes(activeGroupId) ? prev : [...prev, activeGroupId];
    });
  }, [location.pathname, activeGroupId]);

  // MP02 recent destinations: module-level route keys only (never record ids
  // or query strings), recorded only for currently permitted destinations,
  // scoped per organization inside navMeta. Renderers (drawer/search/Home)
  // read with the same org scope, so a context switch never leaks the trail.
  // The tick forces one post-record render: the write lands after paint and
  // nothing else re-renders the shell on a settled route.
  const [, setRecentTick] = useState(0);
  const visibleKeys = useMemo(() => new Set(visibleDests.map((d) => d.key)), [visibleDests]);
  useEffect(() => {
    if (!orgId) return;
    if (!NAV_GROUPS.some((g) => g.keys.includes(activeRouteKey as NavLabelKey))) return;
    if (!visibleKeys.has(activeRouteKey as NavLabelKey)) return;
    recordRecent(orgId, activeRouteKey);
    // MP05 academy visit journal (module segment only, org-scoped): powers
    // exercise visit verification with real shell navigation evidence.
    recordLearnRouteVisit(orgId, location.pathname);
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setRecentTick((n) => n + 1);
  }, [location.pathname, orgId, activeRouteKey, visibleKeys]);

  // MP03 quick commands: real navigational shortcuts gated by the same
  // hasPerm rules as the sidebar (no fake actions; every command opens a
  // real destination the user may already visit). MP05 adds the academy
  // learn entry (always visible — the academy route is ungated, server
  // enforces each destination inside).
  const quickCommands = useMemo(() => {
    const all = [
      { id: 'cmd-new-case', label: t.newCase, to: `${base}/cases#case-new`, perm: 'cases.create' },
      { id: 'cmd-new-clinic', label: t.newClinic, to: `${base}/clinics`, perm: 'crm.write' },
      { id: 'cmd-invite', label: t.sendInvite, to: `${base}/members`, perm: 'users.invite' },
      { id: 'cmd-studio', label: t.studio, to: `${base}/studio`, perm: null as string | null },
      { id: 'cmd-home', label: t.home, to: base, perm: null as string | null },
      { id: 'cmd-learn', label: t.learn, to: `${base}/academy?tab=learn`, perm: null as string | null },
    ];
    return all
      .filter((c) => c.perm === null || hasPerm(c.perm))
      .map(({ id, label, to }) => ({ id, label, to }));
  },
  // eslint-disable-next-line react-hooks/exhaustive-deps
  [base, t, effPerms.data, effPerms.error]);

  const navShared = {
    openGroups,
    onToggleGroup: toggleGroup,
    activeGroupId,
    activeKey: activeRouteKey,
    groups: groupTitles,
    canExpand: wideScreen,
  };

  // Route motion is intentionally limited to the page surface. Shared shell, focusable
  // controls and persistent navigation stay mounted so transitions never animate the app chrome.
  const [reduceMotion, setReduceMotion] = useState(
    () => typeof window !== 'undefined' && window.matchMedia('(prefers-reduced-motion: reduce)').matches,
  );

  useEffect(() => {
    if (typeof window === 'undefined') return;
    const media = window.matchMedia('(prefers-reduced-motion: reduce)');
    const update = () => setReduceMotion(media.matches);
    update();
    media.addEventListener?.('change', update);
    return () => media.removeEventListener?.('change', update);
  }, []);

  useEffect(() => {
    // Route changes should begin at the top, but hash links retain native anchor behavior.
    // Skip smooth scrolling for reduced-motion users and preserve browser history restoration.
    if (location.hash || reduceMotion) return;
    window.scrollTo({ top: 0, left: 0, behavior: 'auto' as ScrollBehavior });
  }, [location.pathname, location.hash, reduceMotion]);

  // Client-side navigation must move focus into the new page, otherwise the
  // next Tab restarts at the sidebar and screen readers announce nothing.
  // Skipped on the first mount so a page's own autofocus still wins.
  const firstRoute = useRef(true);
  useEffect(() => {
    if (firstRoute.current) {
      firstRoute.current = false;
      return;
    }
    if (location.hash) return;
    const main = document.getElementById('main-content');
    main?.focus({ preventScroll: true });
  }, [location.pathname, location.hash]);

  // While the mobile drawer is open everything behind it must be inert, so a
  // keyboard user cannot tab into chrome or a page that is visually covered.
  // Previously only #main-content was inert: the sidebar, top bars and bottom
  // nav stayed tabbable behind the modal drawer.
  useEffect(() => {
    if (typeof document === 'undefined') return;
    const selectors = [
      '#main-content', '#app-sidebar', '#app-topbar', '#app-topbar-mobile', '#app-bottomnav',
      '[data-shell-topbar]', '[data-shell-mobile-header]', '[data-shell-bottom-nav]',
    ];
    const targets = [...new Set(selectors.map((s) => document.querySelector(s)))]
      .filter((el): el is HTMLElement => el !== null);
    if (targets.length === 0) return;
    if (drawer) targets.forEach((el) => el.setAttribute('inert', ''));
    else targets.forEach((el) => el.removeAttribute('inert'));
    return () => targets.forEach((el) => el.removeAttribute('inert'));
  }, [drawer]);

  // Per-route document title: 102 routes otherwise share one tab title, which
  // breaks history readability and WCAG 2.4.2.
  useEffect(() => {
    const label = labels[activeRouteKey as NavLabelKey];
    document.title = label ? `${label} · ${t.appName}` : t.appName;
  }, [activeRouteKey, labels, t.appName]);

  return (
    <RequireSession>
      {ready && orgId && !memberships.some((m) => m.orgId === orgId) ? (
        // QA49 BUG-001: an org id outside the session's memberships used to
        // render the full workspace (nav + forms) with only per-query 403s at
        // the bottom. Show an explicit wall with a way back instead. The
        // server remains the authority; this is navigation honesty, not a
        // security boundary.
        <main className="mx-auto flex min-h-dvh w-full max-w-xl flex-col items-center justify-center gap-3 p-6 text-center">
          <BrandMark />
          <h1 className="font-display text-xl font-bold">{t.errForbidden}</h1>
          <p className="text-sm st-mute">
            <span className="tnum" dir="ltr">{orgId}</span>
          </p>
          <Link
            to="/gate"
            className="min-h-[44px] rounded-[var(--r-md)] bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-[var(--on-accent)] hover:opacity-90"
          >
            {t.selectOrganization}
          </Link>
        </main>
      ) : (
      <div className="min-h-dvh text-[var(--ink)]">
        {/* Keyboard entry contract: 56 sidebar links precede content on every
            route, so the shell must offer a skip link like the landing does. */}
        <a
          href="#main-content"
          onClick={(e) => {
            // Hash navigation alone does not move keyboard focus (and the
            // route effect deliberately ignores hash changes), so drive focus
            // explicitly — otherwise the skip link strands users on <body>.
            e.preventDefault();
            document.getElementById('main-content')?.focus({ preventScroll: false });
          }}
          className="sr-only focus:not-sr-only focus:absolute focus:start-4 focus:top-4 focus:z-[var(--z-critical)] focus:rounded-[var(--r-md)] focus:bg-[var(--accent)] focus:px-4 focus:py-2 focus:text-sm focus:font-semibold focus:text-[var(--on-accent)]"
        >
          {t.skipToContent}
        </a>
        {/* Mobile + tablet top bar: one compact row. Brand + page context on the
            inline-start side, quick actions on the end side. No second row for a
            lone control — settings live in the drawer, search opens the palette. */}
        <header id="app-topbar-mobile" data-shell-mobile-header className="app-mobile-bar sticky top-0 z-30 flex h-14 items-center gap-1 border-b border-[var(--border)] px-2 lg:hidden">
          {/* Tablet (md..lg): expand-on-demand drawer trigger. Phones use the
              bottom-nav More button; desktop needs no trigger. */}
          <button
            ref={menuRef}
            type="button"
            aria-label={t.more}
            title={t.more}
            aria-expanded={drawer}
            aria-controls="app-drawer"
            onClick={() => {
              drawerOpener.current = 'menu';
              setDrawer(true);
            }}
            className="hidden min-h-[44px] min-w-[44px] shrink-0 items-center justify-center rounded-[var(--r-sm)] text-[var(--ink-2)] transition-colors hover:bg-[var(--bg)] hover:text-[var(--ink)] md:flex"
          >
            <Icon d="M4 6.5h12M4 10h12M4 13.5h12" />
          </button>
          <Link
            to={base}
            aria-label={t.appName}
            className="flex min-h-[44px] min-w-0 shrink-0 items-center gap-2 rounded-[var(--r-sm)] px-1"
          >
            <BrandMark />
            <span className="font-display truncate text-[0.95rem] font-bold">{t.appName}</span>
          </Link>
          <span className="hidden min-w-0 flex-1 items-center gap-2 md:flex">
            <span aria-hidden className="h-5 w-px shrink-0 bg-[var(--border)]" />
            <span className="truncate text-sm font-semibold st-mute">{labels[activeRouteKey as NavLabelKey] ?? t.appName}</span>
          </span>
          <span className="min-w-0 flex-1 md:hidden" />
          <div className="flex shrink-0 items-center gap-0.5">
            <button
              type="button"
              onClick={() => setPalette(true)}
              data-palette-trigger
              aria-label={t.searchPlaceholder}
              aria-keyshortcuts="Control+k Meta+k"
              title={t.searchPlaceholder}
              className="flex min-h-[44px] min-w-[44px] items-center justify-center rounded-[var(--r-sm)] text-[var(--ink-2)] transition-colors hover:bg-[var(--bg)] hover:text-[var(--ink)]"
            >
              <Icon d="M9 4a5 5 0 1 0 3.4 8.7L16 16.3" />
            </button>
            {orgId ? (
              <Link
                to={`${base}/copilot`}
                aria-label={t.copTitle}
                title={t.copTitle}
                className="hidden min-h-[44px] min-w-[44px] items-center justify-center rounded-[var(--r-sm)] text-[var(--ink-2)] transition-colors hover:bg-[var(--bg)] hover:text-[var(--ink)] sm:flex md:flex"
              >
                <Icon d={icons.copilot} />
              </Link>
            ) : null}
            <NotificationBell />
          </div>
        </header>

        <div className="md:flex">
          {/* Desktop sidebar: expanded on wide screens, icon rail below lg or
              when the user collapses it. Logical properties keep LTR/RTL mirroring. */}
          <nav id="app-sidebar" aria-label={t.navPrimary} className={`shell-side sticky top-0 hidden h-dvh shrink-0 flex-col overflow-x-hidden overflow-y-auto border-e border-[var(--side-line)] md:flex ${rail ? 'w-[76px]' : 'w-[272px]'}`}>
            <SidebarBody {...shared} dests={visibleDests} orgId={orgId ?? ''} membershipId={myMembership?.membershipId ?? null} orgName={shellOrgName} role={shellRole} onCommand={() => setPalette(true)}
              nav={{
                rail,
                collapsed: navCollapsed,
                onToggleCollapsed: toggleCollapsed,
                query: navQuery,
                onQueryChange: setNavQuery,
                pins,
                onTogglePin: togglePin,
                ...navShared,
              }}
            />
          </nav>

          {/* Content column with contextual topbar */}
          <div className="min-w-0 flex-1">
            {/* License state strip: in-flow, above the topbar. Renders nothing
                while healthy or loading, so it never reserves empty space. */}
            <LicenseBanner />
            <TopBar
              onCommand={() => setPalette(true)}
              section={location.pathname}
              t={t}
              labels={labels}
              base={base}
              orgName={shellOrgName}
              role={shellRole}
              accountTo={shellAccountTo}
              onLogout={() => void logout()}
              membershipId={myMembership?.membershipId ?? null}
            />
            <main id="main-content" tabIndex={-1} className="route-surface pb-28 md:pb-10">
              <AnimatePresence mode="wait" initial={false}>
                <motion.div
                  key={location.pathname}
                  initial={reduceMotion ? false : { opacity: 0 }}
                  animate={{ opacity: 1 }}
                  exit={reduceMotion ? undefined : { opacity: 0 }}
                  transition={reduceMotion ? { duration: 0 } : { duration: 0.15, ease: [0.2, 0.7, 0.3, 1] }}
                  className="min-w-0"
                >
                  {/* Route-level Suspense + boundary: pages are lazy (App.tsx),
                      so the shell keeps its sidebar/topbar while a page chunk
                      loads or a page crashes, instead of flashing a full-window
                      spinner or unmounting navigation. */}
                  <RouteErrorBoundary>
                    <Suspense fallback={<LoadingScreen variant="route" />}>{outlet}</Suspense>
                  </RouteErrorBoundary>
                </motion.div>
              </AnimatePresence>
            </main>
          </div>
        </div>

        {/* Mobile bottom nav: Home · Members · Studio · More — a floating glass
            dock inset from the screen edges (modern phone feel, safe-area aware). */}
        <nav
          id="app-bottomnav"
          data-shell-bottom-nav
          aria-label={t.navMobile}
          className="nav-dock fixed inset-x-2 bottom-[max(0.75rem,env(safe-area-inset-bottom))] z-[var(--z-nav)] flex items-stretch gap-0.5 rounded-[1.75rem] border border-[var(--border)] px-1.5 py-1.5 md:hidden"
        >
          <BottomLink to={base} label={labels.home} icon={icons.home} end />
          <BottomLink to={bottomSecond.to} label={bottomSecond.label} icon={bottomSecond.icon} />
          <BottomLink to={`${base}/studio`} label={labels.studio} icon={icons.studio} />
          <button
            ref={moreRef}
            aria-label={t.more}
            aria-expanded={drawer}
            onClick={() => {
              drawerOpener.current = 'more';
              setDrawer(true);
            }}
            className={`group relative flex min-h-[56px] min-w-0 flex-1 flex-col items-center justify-center gap-1 rounded-[1.35rem] text-[0.625rem] transition-colors ${drawer ? 'is-active font-bold text-[var(--accent-ink)]' : 'st-mute'}`}
          >
            <span aria-hidden className={`flex h-7 w-12 items-center justify-center rounded-full transition-colors ${drawer ? 'bg-[var(--accent-soft)] text-[var(--accent)]' : 'group-hover:bg-[var(--bg)]'}`}>
              <Icon d="M4 6.5h12M4 10h12M4 13.5h12" />
            </span>
            <span className="max-w-full truncate px-0.5">{t.more}</span>
          </button>
        </nav>

        {/* Mobile + tablet drawer: full module hierarchy (bottom-nav More on
            mobile, topbar menu trigger on tablet md..lg). */}
        <AnimatePresence>
          {drawer ? (
            <motion.div
              initial={{ opacity: 0 }}
              animate={{ opacity: 1 }}
              exit={{ opacity: 0 }}
              transition={reduceMotion ? { duration: 0 } : { duration: 0.2 }}
              className="fixed inset-0 z-[var(--z-modal)] bg-black/50 lg:hidden"
              onClick={() => setDrawer(false)}
            >
              <motion.div
                id="app-drawer"
                // Direction-aware entry: the drawer docks at the inline-START edge
                // (start-0 below), so it slides in from that side: from the left
                // in LTR, from the right in RTL. A critically-damped spring gives
                // the sheet weight without wobble; reduced-motion users get a fade.
                initial={reduceMotion ? { opacity: 0 } : { x: dir === 'rtl' ? '100%' : '-100%' }}
                animate={reduceMotion ? { opacity: 1 } : { x: 0 }}
                exit={reduceMotion ? { opacity: 0 } : { x: dir === 'rtl' ? '100%' : '-100%' }}
                transition={reduceMotion ? { duration: 0 } : { type: 'spring', stiffness: 420, damping: 40, mass: 0.85 }}
                className="shell-side absolute inset-y-0 start-0 flex w-80 max-w-[88vw] flex-col overflow-hidden rounded-e-[1.25rem] border-e border-[var(--side-line)] bg-[var(--side-bg)] shadow-[0_18px_50px_rgba(4,10,26,0.45)]"
                role="dialog"
                aria-modal="true"
                aria-label={t.navMobile}
                ref={drawerPanelRef}
                onKeyDown={onDrawerKeyDown}
                onClick={(e) => e.stopPropagation()}
              >
                {/* Sticky header: the close button never scrolls out of reach. */}
                <div className="flex shrink-0 items-center justify-between gap-2 border-b border-[var(--side-line)] px-4 py-3">
                  <span className="flex min-w-0 items-center gap-2">
                    <span className="brand-badge"><BrandMark /></span>
                    <strong className="font-display truncate">{t.appName}</strong>
                  </span>
                  <button
                    autoFocus
                    aria-label={t.close}
                    title={t.close}
                    onClick={() => setDrawer(false)}
                    className="flex min-h-[44px] min-w-[44px] shrink-0 items-center justify-center rounded-[var(--r-sm)] border border-[var(--side-line)] transition-colors hover:bg-[var(--side-hover)]"
                  >
                    <Icon d="M5 5l10 10M15 5 5 15" />
                  </button>
                </div>
                {/* Scrolling body: one filter row, one controls row, recents and
                    the grouped module tree. Settings (language/theme/font/account)
                    live in the controls row above — no duplicated footer panel. */}
                <div className="drawer-body flex min-h-0 flex-1 flex-col gap-1 overflow-y-auto overflow-x-hidden px-4 pb-4 pt-3">
                  <SidebarBody {...shared} dests={visibleDests} orgId={orgId ?? ''} membershipId={myMembership?.membershipId ?? null} orgName={shellOrgName} role={shellRole} onCommand={() => { setDrawer(false); setPalette(true); }} onPick={() => setDrawer(false)} compact
                    nav={{
                      rail: false,
                      collapsed: false,
                      onToggleCollapsed: toggleCollapsed,
                      query: drawerQuery,
                      onQueryChange: setDrawerQuery,
                      pins,
                      onTogglePin: togglePin,
                      ...navShared,
                      // Drawer-first disclosure: on a phone screen an 8-group
                      // wall of ~60 links is unusable. Until the user saves an
                      // explicit expansion pref (shared toggle below), the
                      // drawer opens focused on the active section only.
                      // Desktop sidebar keeps its all-open default; e2e safe.
                      openGroups: openGroups ?? (activeGroupId ? [activeGroupId] : ['workspace']),
                    }}
                  />
                </div>
              </motion.div>
            </motion.div>
          ) : null}
        </AnimatePresence>

        {palette ? <CommandPalette dests={visibleDests} labels={labels} orgId={orgId} onClose={() => setPalette(false)} commands={quickCommands} activeKey={activeRouteKey} /> : null}
        {orgId ? <TourPanel orgId={orgId} /> : null}
      </div>
      )}
    </RequireSession>
  );
}

const GLOBE_PATH = 'M10 3a7 7 0 1 0 .01 0M3 10h14M10 3c-2.6 2-4 4.4-4 7s1.4 5 4 7c2.6-2 4-4.4 4-7s-1.4-5-4-7Z';
const PALETTE_PATH = 'M10 13.2a1.8 1.8 0 1 0 .01 0M10 3.5a6.5 6.5 0 1 0 3.7 11.8c.7-.6 1.7-.5 2.3.1l.5.5';

/** B68: notification bell. Self-gating: without notifications.read the server 403s
 * and no bell renders (the server stays the authority). Count + recent derive from
 * persisted rows only. Refreshes on inbox mutations (event) and on return-to-app
 * (visibility) — no polling, no fake realtime. */
function NotificationBell({ onAction }: { onAction?: () => void }) {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const unread = useApi<{ unread: number }>(orgId ? '/notifications/unread-count' : null);
  const recent = useApi<{ items: Notif[]; total: number }>(
    orgId && !unread.error ? '/notifications?page=1&pageSize=5' : null,
  );
  useEffect(() => {
    const refresh = () => {
      unread.refresh();
      recent.refresh();
    };
    const onVisible = () => {
      if (document.visibilityState === 'visible') refresh();
    };
    window.addEventListener(NOTIF_CHANGED_EVENT, refresh);
    document.addEventListener('visibilitychange', onVisible);
    return () => {
      window.removeEventListener(NOTIF_CHANGED_EVENT, refresh);
      document.removeEventListener('visibilitychange', onVisible);
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [orgId]);
  // Hide only when the server says the principal may not read notifications
  // (403 = no permission → self-gating). Other failures keep a visible bell
  // whose dropdown honestly reports the cause with a retry.
  const denied = unread.error instanceof ApiError && unread.error.problem.status === 403;
  if (denied || !orgId) return null;
  const count = unread.data?.unread ?? 0;
  const label = count > 0 ? unreadLabel(count, t) : t.notifications;
  // Either leg can fail (non-403): surface the first cause instead of silently
  // falling back to "no notifications".
  const loadError = unread.error ?? recent.error;
  const cause = loadError ? interpretApiError(loadError, t).message : null;
  return (
    <Popover
      label={label}
      icon={
        <span className="relative" aria-hidden>
          <svg viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth={1.7} className="h-5 w-5">
            <path d="M10 2.8a4.2 4.2 0 0 0-4.2 4.2c0 3.5-1.4 4.6-1.4 4.6h11.2s-1.4-1.1-1.4-4.6A4.2 4.2 0 0 0 10 2.8ZM8.2 14.5a1.9 1.9 0 0 0 3.6 0" strokeLinecap="round" strokeLinejoin="round" />
          </svg>
          {count > 0 ? (
            <span className="tnum absolute -end-1.5 -top-1.5 flex h-4 min-w-4 items-center justify-center rounded-full bg-[var(--err)] px-1 text-[0.625rem] font-bold text-[var(--on-err)]">
              {count > 99 ? '99+' : count}
            </span>
          ) : null}
        </span>
      }
    >
      <p className="eyebrow px-3 pb-1 pt-2">{t.recentNotifications}</p>
      {recent.loading && !recent.data ? (
        <p className="px-3 py-2 text-sm st-mute">{t.loading}</p>
      ) : loadError && !recent.data ? (
        <p className="max-w-[19rem] px-3 py-2 text-sm st-err" role="alert">
          <span className="block">{cause}</span>
          <button type="button" className="mt-1 inline-flex min-h-[44px] items-center underline" onClick={() => { unread.refresh(); recent.refresh(); }}>{t.retry}</button>
        </p>
      ) : !recent.data || recent.data.items.length === 0 ? (
        <p className="px-3 py-2 text-sm st-mute">{t.noNotifications}</p>
      ) : (
        <ul className="flex max-w-[19rem] flex-col">
          {recent.data.items.map((n) => (
            <li key={n.notificationId}>
              <Link
                to={`/org/${orgId}/notifications?open=${n.notificationId}`}
                onClick={() => onAction?.()}
                className="block min-w-0 rounded-[var(--r-sm)] px-3 py-2 text-sm transition-colors hover:bg-[var(--bg)]"
              >
                <span className={`block truncate ${n.readAtUtc ? '' : 'font-semibold'}`}>
                  {eventCopy(n.eventType, t).title}
                </span>
                <span className="block truncate text-xs st-faint">
                  {categoryLabel(n.category, t)} · <span className="tnum" dir="ltr">{formatDateTime(n.createdAtUtc, lang)}</span>
                </span>
              </Link>
            </li>
          ))}
        </ul>
      )}
      <Link
        to={`/org/${orgId}/notifications`}
        onClick={() => onAction?.()}
        className="mx-1 mb-1 flex min-h-[44px] items-center rounded-[var(--r-sm)] px-3 py-2 text-sm font-semibold transition-colors hover:bg-[var(--bg)]"
      >
        {t.viewAll}
      </Link>
    </Popover>
  );
}


/** Phase 62: compact topbar/shell controls. Globe = language + region (incl.
 * timezone, no separate control); palette = theme; Aa = type scale; avatar =
 * identity + account + sign-out. Every option performs a real preference. */
function ShellControls({ orgName, role, accountTo, onLogout, onAction, membershipId }: {
  orgName: string;
  role: string;
  accountTo: string;
  onLogout: () => void;
  onAction?: () => void;
  membershipId?: string | null;
}) {
  const { t, lang, setLang, dir } = useLang();
  const { theme, setTheme, accent, setAccent, resetAppearance } = useTheme();
  const { font, setFont, timeZone, setTimeZone, density, setDensity, resetDensity } = useDisplayPrefs();
  const { orgId } = useParams<{ orgId: string }>();
  const pick = (fn: () => void) => () => {
    fn();
    onAction?.();
  };
  const [activeRoleId, setActiveRoleIdState] = useState<string | null>(null);
  // Real role identities (id + localized name) for this membership.
  // Self-service: the endpoint allows own membership or users.manage.
  const memberRoles = useApi<{ roleId: string; name: string }[]>(
    orgId && membershipId ? `/orgs/${orgId}/members/${membershipId}/roles` : null,
  );
  const roleCtx = useApi<{ activeRoleId: string | null }>(
    orgId && membershipId ? `/orgs/${orgId}/members/${membershipId}/role-context` : null,
  );
  useEffect(() => {
    if (roleCtx.data?.activeRoleId !== undefined) setActiveRoleIdState(roleCtx.data.activeRoleId);
  }, [roleCtx.data?.activeRoleId]);

  const setActiveRole = async (nextRoleId: string | null) => {
    if (!orgId || !membershipId) return;
    try {
      const updated = await api<{ activeRoleId: string | null }>(
        `/orgs/${orgId}/members/${membershipId}/role-context`,
        {
          method: 'PUT',
          body: JSON.stringify({ roleId: nextRoleId }),
        },
      );
      // Trust the server-normalized value, then refresh the cached context.
      setActiveRoleIdState(updated.activeRoleId ?? null);
      roleCtx.refresh();
      onAction?.();
    } catch {
      // A 403/422 leaves the previous context untouched; the shell stays
      // honest by showing the last server-confirmed value only.
      roleCtx.refresh();
    }
  };

  const accentName: Record<Accent, string> = { blue: t.accentBlue, teal: t.accentTeal, violet: t.accentViolet, graphite: t.accentGraphite, rose: t.accentRose };
  const accentDot: Record<Accent, string> = { blue: '#1d52de', teal: '#0b6e64', violet: '#5a3ec9', graphite: '#59616e', rose: '#b3126f' };
  const densityName: Record<Density, string> = { comfortable: t.densityComfortable, standard: t.densityStandard, compact: t.densityCompact };
  // WCAG 2.5.3: the avatar initials are visible text, so they lead the accessible name.
  const initials = avatarInitials(orgName);
  const profileLabel = initials ? `${initials} — ${t.profile}` : t.profile;
  return (
    <div className="flex items-center gap-0.5">
      <NotificationBell onAction={onAction} />
      {membershipId && (memberRoles.data ?? []).length > 0 && (
        <Popover
          label={t.rcTitle}
          icon={<Icon d={icons.roles} />}
          menu
        >
          <p className="eyebrow px-3 pb-1 pt-2">{t.rcTitle}</p>
          <p className="px-3 pb-2 text-xs st-faint">{t.rcDisplayOnly}</p>
          {(memberRoles.data ?? []).map((r) => {
            const active = activeRoleId === r.roleId;
            return (
              <PopoverItem
                key={r.roleId}
                selected={active}
                onSelect={() => setActiveRole(active ? null : r.roleId)}
              >
                <span className="min-w-0 truncate">{r.name}</span>
              </PopoverItem>
            );
          })}
          <p className="px-3 pt-1 pb-2 text-xs st-faint">{t.rcSwitch}</p>
        </Popover>
      )}
      <Popover
        // WCAG 2.5.3: the visible "EN"/"fa" text must lead the accessible name.
        label={`${lang} — ${t.language}`}
        icon={
          <span className="flex items-center gap-1">
            <Icon d={GLOBE_PATH} />
            <span className="tnum text-[0.6875rem] font-bold uppercase">{lang}</span>
          </span>
        }
        menu
      >
        <p className="eyebrow px-3 pb-1 pt-2">{t.language}</p>
        {LANGS.map((code) => (
          <PopoverItem key={code} selected={lang === code} onSelect={pick(() => setLang(code))}>
            {LANG_NAMES[code]}
          </PopoverItem>
        ))}
        <p className="eyebrow px-3 pb-1 pt-2">{t.region}</p>
        <label className="flex items-center justify-between gap-2 px-3 py-1.5 text-sm">
          <span className="text-xs st-mute">{t.timeZone}</span>
          <select
            aria-label={t.timeZone}
            value={timeZone}
            onChange={(e) => { setTimeZone(e.target.value as TimeZonePref); onAction?.(); }}
            className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-2 text-[var(--ink)]"
          >
            {TIME_ZONES.map((z) => (
              <option key={z} value={z}>{z === 'system' ? t.tzSystem : TIME_ZONE_LABELS[z]}</option>
            ))}
          </select>
        </label>
      </Popover>
      <Popover
        label={t.appearance}
        icon={<Icon d={PALETTE_PATH} />}
        wide
        closeOnSelect
      >
        <p className="eyebrow px-3 pb-2 pt-2">{t.theme}</p>
        <div className="px-1 pb-1">
          <SegmentedControl
            label={t.theme}
            value={theme}
            onChange={(v) => pick(() => setTheme(v))()}
            options={[
              { value: 'light', label: t.themeLight },
              { value: 'dark', label: t.themeDark },
              { value: 'sepia', label: t.themeSepia },
              { value: 'system', label: t.themeSystem },
            ]}
          />
        </div>
        <p className="eyebrow px-3 pb-2 pt-2">{t.accent}</p>
        <div
          role="radiogroup"
          aria-label={t.accent}
          className="grid grid-cols-3 gap-1.5 px-3 pb-1"
          onKeyDown={(e) => {
            const order = [...ACCENTS];
            const i = order.indexOf(accent);
            // Horizontal arrows mirror in RTL so motion follows visual order.
            const fwd = e.key === 'ArrowDown' || e.key === (dir === 'rtl' ? 'ArrowLeft' : 'ArrowRight');
            const back = e.key === 'ArrowUp' || e.key === (dir === 'rtl' ? 'ArrowRight' : 'ArrowLeft');
            const radios = () => (e.target as HTMLElement).parentElement?.querySelectorAll<HTMLElement>('[role="radio"]');
            if (fwd) {
              e.preventDefault();
              const next = order[(i + 1) % order.length];
              setAccent(next);
              onAction?.();
              radios()?.[(i + 1) % order.length]?.focus();
            } else if (back) {
              e.preventDefault();
              const next = order[(i - 1 + order.length) % order.length];
              setAccent(next);
              onAction?.();
              radios()?.[(i - 1 + order.length) % order.length]?.focus();
            } else if (e.key === 'Home') {
              e.preventDefault();
              setAccent(order[0]);
              onAction?.();
              radios()?.[0]?.focus();
            } else if (e.key === 'End') {
              e.preventDefault();
              setAccent(order[order.length - 1]);
              onAction?.();
              radios()?.[order.length - 1]?.focus();
            }
          }}
        >
          {ACCENTS.map((a) => (
            <button
              key={a}
              type="button"
              role="radio"
              aria-checked={accent === a}
              aria-label={accentName[a]}
              title={accentName[a]}
              onClick={() => { setAccent(a); onAction?.(); }}
              className={`flex min-h-[44px] min-w-0 flex-col items-center justify-center gap-1 rounded-[var(--r-sm)] border px-1.5 py-1.5 text-center text-[0.6875rem] font-semibold leading-tight transition-colors hover:border-[var(--accent)] ${accent === a ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]' : 'border-[var(--border)]'}`}
            >
              <span aria-hidden className="h-4 w-4 rounded-full border border-black/10" style={{ background: accentDot[a] }} />
              {accentName[a]}
            </button>
          ))}
        </div>
        <button
          type="button"
          onClick={() => { resetAppearance(); onAction?.(); }}
          className="mx-3 mb-2 mt-1 flex min-h-[44px] items-center text-xs font-medium underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)]"
        >
          {t.reset}
        </button>
      </Popover>
      <Popover
        label={t.fontSize}
        icon={<span aria-hidden className="flex items-center px-0.5 leading-none"><TypeLucide className="h-4 w-4" /></span>}
        closeOnSelect
      >
        <p className="eyebrow px-3 pb-2 pt-2">{t.fontSize}</p>
        <div className="px-1 pb-1">
          <SegmentedControl
            label={t.fontSize}
            value={font}
            onChange={(v) => pick(() => setFont(v))()}
            options={[
              { value: 'standard', label: t.fontStandard },
              { value: 'large', label: t.fontLarge },
              { value: 'xl', label: t.fontXL },
            ]}
          />
        </div>
        <p className="eyebrow px-3 pb-2 pt-2">{t.density}</p>
        <div className="px-1 pb-1">
          <SegmentedControl
            label={t.density}
            value={density}
            onChange={(v) => pick(() => setDensity(v))()}
            options={[
              { value: 'comfortable', label: densityName.comfortable },
              { value: 'standard', label: densityName.standard },
              { value: 'compact', label: densityName.compact },
            ]}
          />
        </div>
        <button
          type="button"
          onClick={() => { setFont('standard'); resetDensity(); onAction?.(); }}
          className="mx-3 mb-2 mt-1 flex min-h-[44px] items-center text-xs font-medium underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)]"
        >
          {t.reset}
        </button>
      </Popover>
      <Popover
        label={profileLabel}
        icon={<Avatar name={orgName} size="sm" tone="accent" />}
      >
        <p className="truncate px-3 pb-0.5 pt-2 text-sm font-bold" title={orgName}>{orgName}</p>
        {role ? <p className="px-3 pb-2 text-xs st-mute">{role}</p> : null}
        <Link
          to={accountTo}
          onClick={() => onAction?.()}
          className="flex min-h-[44px] items-center rounded-[var(--r-sm)] px-3 py-2 text-sm font-medium transition-colors hover:bg-[var(--bg)]"
        >
          {t.account}
        </Link>
        <button
          type="button"
          onClick={() => { onLogout(); onAction?.(); }}
          className="flex min-h-[44px] w-full items-center rounded-[var(--r-sm)] px-3 py-2 text-sm font-medium transition-colors hover:bg-[var(--bg)]"
        >
          {t.logout}
        </button>
      </Popover>
    </div>
  );
}

function TopBar({ onCommand, section, t, labels, base, orgName, role, accountTo, onLogout, membershipId }: {
  onCommand: () => void;
  section: string;
  t: Record<string, string>;
  /** Nav label dictionary — single source shared with the sidebar, drawer and palette. */
  labels: Record<string, string>;
  /** Organization root; the first breadcrumb destination. */
  base: string;
  orgName: string;
  role: string;
  accountTo: string;
  onLogout: () => void;
  membershipId: string | null;
}) {
  // Resolve the organization-level route segment to translated copy. Nested detail
  // routes (for example /clinics/:id or /cases/:caseId/chart) retain their parent
  // section label; opaque IDs and raw slugs are never rendered as breadcrumb text.
  const path = section.split('?')[0].replace(/\/$/, '');
  const routeSegments = path.split('/').filter(Boolean);
  const routeSlug = routeSegments[2] ?? '';
  const routeKey = routeKeyOf(path);
  const sectionLabel = routeSlug ? (labels[routeKey] ?? t[routeKey] ?? '') : '';
  // Deeper routes (record id + action segment) stay unnamed: the trail ends with
  // an ellipsis instead of printing an opaque identifier. Unlabelled modules keep
  // the same honesty — the raw slug never becomes breadcrumb copy.
  const hasDeeper = routeSegments.length > 3;
  const unlabelled = !!routeSlug && !sectionLabel;
  const trailDeeper = hasDeeper || unlabelled;

  type Crumb = { id: string; label: string; to: string | null };
  const crumbs: Crumb[] = [
    { id: 'home', label: t.home, to: routeSegments.length > 2 ? base : null },
  ];
  if (sectionLabel) {
    // Only link when the slug resolves to a real sidebar destination;
    // otherwise the crumb would point at a route that does not exist
    // (e.g. base/workflow-instances, base/design, base/reviews).
    const hasDest = labels[routeKey] !== undefined;
    crumbs.push({
      id: routeKey,
      label: sectionLabel,
      to: hasDeeper && hasDest ? `${base}/${routeSlug}` : null,
    });
  }
  // Collapse long trails defensively so the bar always stays on one line; the
  // ellipsis hides the middle levels and keeps the first + current context.
  const MAX_CRUMBS = 4;
  const collapsed = crumbs.length > MAX_CRUMBS;
  const visible = collapsed ? [crumbs[0], ...crumbs.slice(-2)] : crumbs;
  return (
    <div id="app-topbar" data-shell-topbar className="sticky top-0 z-30 hidden border-b border-[var(--border)] bg-[var(--surface)] lg:block">
      <div className="mx-auto flex w-full max-w-6xl items-center justify-between gap-3 px-4 py-2.5 sm:px-6 lg:px-8">
        <Breadcrumb aria-live="off" className="min-w-0 flex-1">
          <BreadcrumbList className="flex-nowrap gap-1 overflow-hidden text-xs">
            {visible.map((crumb, index) => (
              <Fragment key={crumb.id}>
                {index > 0 ? <BreadcrumbSeparator /> : null}
                {collapsed && index === 1 ? (
                  <BreadcrumbItem>
                    <BreadcrumbEllipsis />
                  </BreadcrumbItem>
                ) : null}
                <BreadcrumbItem className="min-w-0">
                  {crumb.to ? (
                    <BreadcrumbLink asChild>
                      <Link
                        to={crumb.to}
                        className="max-w-[14rem] truncate rounded-[var(--r-sm)] motion-safe:transition-transform hover:-translate-y-px focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)] motion-reduce:transform-none motion-reduce:transition-none"
                      >
                        {crumb.label}
                      </Link>
                    </BreadcrumbLink>
                  ) : (
                    <BreadcrumbPage className="max-w-[18rem]">{crumb.label}</BreadcrumbPage>
                  )}
                </BreadcrumbItem>
              </Fragment>
            ))}
            {trailDeeper ? (
              <>
                <BreadcrumbSeparator />
                <BreadcrumbItem>
                  <BreadcrumbEllipsis className="h-6 w-6" />
                </BreadcrumbItem>
              </>
            ) : null}
          </BreadcrumbList>
        </Breadcrumb>
        <div className="flex shrink-0 items-center gap-1">
          <button
            type="button"
            onClick={onCommand}
            data-palette-trigger
            aria-keyshortcuts="Control+k Meta+k"
            className="flex min-h-[44px] items-center gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 text-xs st-mute shadow-[var(--shadow-1)] transition-transform hover:-translate-y-px hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)] motion-reduce:transform-none motion-reduce:transition-none"
          >
            <Icon d="M9 4a5 5 0 1 0 3.4 8.7L16 16.3" />
            {t.searchPlaceholder}
            <kbd className="tnum rounded border border-[var(--border)] bg-[var(--bg)] px-1.5 text-[0.6875rem]">{typeof navigator !== 'undefined' && /mac/i.test(navigator.platform ?? '') ? '⌘K' : 'Ctrl+K'}</kbd>
          </button>
          <ShellControls orgName={orgName} role={role} accountTo={accountTo} onLogout={onLogout} membershipId={membershipId} />
        </div>
      </div>
    </div>
  );
}

function CommandPalette({ dests, labels, orgId, onClose, commands, activeKey }: {
  dests: Dest[];
  labels: Record<string, string>;
  orgId: string | undefined;
  onClose: () => void;
  /** Real, permission-gated quick commands (built by the shell via hasPerm). */
  commands: { id: string; label: string; to: string }[];
  /** Active module key — excluded from recents so the palette never suggests the current route. */
  activeKey?: string | null;
}) {
  const { t, dir } = useLang();
  const navigate = useNavigate();
  const paletteRootRef = useRef<HTMLDivElement | null>(null);
  const scopeRefs = useRef<(HTMLButtonElement | null)[]>([]);
  const [query, setQuery] = useState('');
  const [searching, setSearching] = useState(false);
  const [cases, setCases] = useState<{ caseId: string; patientRef: string }[]>([]);
  const [clinics, setClinics] = useState<{ clinicId: string; name: string }[]>([]);
  const [items, setItems] = useState<{ itemId: string; code: string; name: string }[]>([]);
  const [tickets, setTickets] = useState<{ ticketId: string; caseId: string; title: string; status: string }[]>([]);
  const [invoices, setInvoices] = useState<{ invoiceId: string; invoiceNumber: string; caseId: string; total: number; currency: string }[]>([]);
  const [assets, setAssets] = useState<{ assetId: string; fileName: string }[]>([]);
  const [machines, setMachines] = useState<{ equipmentId: string; name: string; serial: string }[]>([]);
  const [stock, setStock] = useState<{ itemId: string; sku: string; name: string }[]>([]);
  const [suppliers, setSuppliers] = useState<{ supplierId: string; name: string }[]>([]);
  const [partners, setPartners] = useState<{ partnerId: string; name: string; applicationName: string }[]>([]);
  const [docs, setDocs] = useState<{ docId: string; title: string; type: string }[]>([]);
  const [courses, setCourses] = useState<{ courseId: string; title: string; status: string }[]>([]);
  const q = query.trim();
  const hits = dests.filter((d) => labels[d.key].toLowerCase().includes(q.toLowerCase()));
  // MP03 command center: scope filter, exact-identifier boost, partial-source
  // honesty. Suggestions (recents/pins/favorites) appear only for empty query.
  const [scope, setScope] = useState<'all' | 'modules' | 'records'>('all');
  const [partial, setPartial] = useState(false);
  const needle = q.toLowerCase();
  const isModuleScope = scope !== 'records';
  const isRecordScope = scope !== 'modules';
  const matchingCommands = isModuleScope && q.length > 0
    ? commands.filter((c) => c.label.toLowerCase().includes(needle))
    : [];
  const recentSugs = q.length === 0 && orgId && scope !== 'records'
    ? readRecents(orgId).filter((e) => e.key !== activeKey && dests.some((d) => d.key === e.key))
    : [];
  const pinnedSugs = q.length === 0 && scope !== 'records'
    ? readPinnedKeys().map((k) => dests.find((d) => d.key === k)).filter((d): d is Dest => !!d)
    : [];
  const favSugs = q.length === 0 && orgId && scope !== 'modules' ? readFavorites(orgId) : [];
  // MP03 exact-identifier match: an exact identifier always outranks partial
  // text hits. Priority is deterministic: case ref → item code → invoice
  // number → equipment serial → stock SKU → nav destination → command →
  // exact names. Unknown/empty queries yield no exact match. The matched
  // record is ALSO hidden from its regular section (single identity rule).
  type ExactHit = { kind: string; id: string; label: string; sub: string; to: string };
  const exact: ExactHit | null = (() => {
    if (q.length === 0) return null;
    const eq = (s: string | undefined | null) => (s ?? '').trim().toLowerCase() === needle;
    const hitCase = cases.find((c) => eq(c.patientRef));
    if (hitCase) return { kind: 'case', id: hitCase.caseId, label: hitCase.patientRef, sub: t.cases, to: `/org/${orgId}/cases/${hitCase.caseId}` };
    const hitItem = items.find((i) => eq(i.code));
    if (hitItem) return { kind: 'item', id: hitItem.itemId, label: hitItem.code, sub: hitItem.name, to: `/org/${orgId}/catalog/${hitItem.itemId}` };
    const hitInv = invoices.find((v) => eq(v.invoiceNumber));
    if (hitInv) return { kind: 'invoice', id: hitInv.invoiceId, label: hitInv.invoiceNumber, sub: t.finance, to: `/org/${orgId}/cases/${hitInv.caseId}` };
    const hitMach = machines.find((m) => eq(m.serial));
    if (hitMach) return { kind: 'machine', id: hitMach.equipmentId, label: hitMach.serial, sub: hitMach.name, to: `/org/${orgId}/equipment-center/${hitMach.equipmentId}` };
    const hitStock = stock.find((s) => eq(s.sku));
    if (hitStock) return { kind: 'stock', id: hitStock.itemId, label: hitStock.sku, sub: hitStock.name, to: `/org/${orgId}/inventory?q=${encodeURIComponent(hitStock.sku)}` };
    const hitNav = dests.find((d) => labels[d.key]?.toLowerCase() === needle);
    if (hitNav) return { kind: 'nav', id: hitNav.key, label: labels[hitNav.key], sub: t.navModule, to: hitNav.to };
    const hitCmd = commands.find((c) => c.label.toLowerCase() === needle);
    if (hitCmd) return { kind: 'command', id: hitCmd.id, label: hitCmd.label, sub: t.cmdCommands, to: hitCmd.to };
    const hitClinic = clinics.find((c) => eq(c.name));
    if (hitClinic) return { kind: 'clinic', id: hitClinic.clinicId, label: hitClinic.name, sub: t.clinics, to: `/org/${orgId}/clinics/${hitClinic.clinicId}` };
    return null;
  })();
  const notExact = (kind: string, id: string) => !(exact && exact.kind === kind && exact.id === id);
  const visibleHits = isModuleScope ? hits.filter((d) => notExact('nav', d.key)) : [];
  const visibleCommands = matchingCommands.filter((c) => notExact('command', c.id));
  // Contextual related destinations for an exact record hit. Every link uses
  // a verified route with the same authorized identifiers — no inferred
  // relationships, no extra data fetching.
  const exactRelated: { label: string; to: string }[] =
    exact && orgId && exact.kind === 'case'
      ? [
          { label: t.dentalChart, to: `/org/${orgId}/cases/${exact.id}/chart` },
          { label: t.studio, to: `/org/${orgId}/studio?caseId=${exact.id}` },
        ]
      : [];

  // Quick record search across the modules the user may already list.
  // Same permission-guarded list endpoints as the pages (403/401/offline
  // hides the group — navigation must never break). Failures are counted so
  // the UI can honestly flag partial results instead of pretending every
  // source was searched.
  useEffect(() => {
    setCases([]);
    setClinics([]);
    setItems([]);
    setTickets([]);
    setInvoices([]);
    setAssets([]);
    setMachines([]);
    setStock([]);
    setSuppliers([]);
    setPartners([]);
    setDocs([]);
    setCourses([]);
    if (q.length < 2 || !orgId) {
      setSearching(false);
      setPartial(false);
      return;
    }
    let cancelled = false;
    const ctrl = new AbortController();
    setSearching(true);
    setPartial(false);
    const timer = setTimeout(async () => {
      const enc = encodeURIComponent(q);
      let failed = false;
      async function get<T>(path: string, key = 'q'): Promise<T[]> {
        try {
          const res = await api<{ items: T[] }>(`/orgs/${orgId}${path}?${key}=${enc}&page=1&pageSize=5`, { signal: ctrl.signal });
          // Most list endpoints return { items, total }; a few legacy registry
          // lists (equipment, members) return a bare array — accept both.
          if (Array.isArray(res)) return res as unknown as T[];
          return Array.isArray(res?.items) ? res.items : [];
        } catch {
          failed = true;
          return [];
        }
      }
      const [foundCases, foundClinics, foundItems, foundTickets, foundInvoices, foundAssets, foundMachines, foundStock, foundSuppliers, foundPartners, foundDocs] = await Promise.all([
        get<{ caseId: string; patientRef: string }>('/cases'),
        get<{ clinicId: string; name: string }>('/clinics'),
        get<{ itemId: string; code: string; name: string }>('/catalog/items'),
        get<{ ticketId: string; caseId: string; title: string; status: string }>('/tickets'),
        get<{ invoiceId: string; invoiceNumber: string; caseId: string; total: number; currency: string }>('/invoices', 'number'),
        get<{ assetId: string; fileName: string }>('/assets'),
        get<{ equipmentId: string; name: string; serial: string }>('/equipment'),
        // Batch77: stock items (inventory domain, not catalog) + suppliers reuse
        // the same permission-guarded list endpoints as their pages.
        get<{ itemId: string; sku: string; name: string }>('/inventory/items'),
        get<{ supplierId: string; name: string }>('/suppliers'),
        // Batches 85/93: partners, knowledge documents and academy courses reuse
        // the same permission-guarded list endpoints as their pages (403 hides
        // the group). Partner listing has no server query, so filter client-side.
        get<{ partnerId: string; name: string; applicationName: string }>('/partners'),
        get<{ docId: string; title: string; type: string }>('/knowledge/documents'),
      ]);
      // Academy courses live outside the org-scoped route family (ctx-derived),
      // so they are fetched directly; failures hide the group like everywhere else.
      let foundCourses: { courseId: string; title: string; status: string }[] = [];
      try {
        const res = await api<{ items: { courseId: string; title: string; status: string }[] } | { courseId: string; title: string; status: string }[]>(
          `/workforce/courses?q=${enc}&page=1&pageSize=5`, { signal: ctrl.signal });
        foundCourses = Array.isArray(res) ? res : Array.isArray(res?.items) ? res.items : [];
      } catch {
        failed = true;
        foundCourses = [];
      }
      if (!cancelled) {
        const needle = q.toLowerCase();
        setCases(foundCases);
        setClinics(foundClinics);
        setItems(foundItems);
        setTickets(foundTickets);
        setInvoices(foundInvoices);
        setAssets(foundAssets);
        setMachines(foundMachines.slice(0, 5));
        setStock(foundStock);
        setSuppliers(foundSuppliers);
        setPartners(foundPartners.filter((p) => `${p.name} ${p.applicationName}`.toLowerCase().includes(needle)).slice(0, 5));
        setDocs(foundDocs.slice(0, 5));
        setCourses(foundCourses.slice(0, 5));
        setPartial(failed);
        setSearching(false);
      }
    }, 250);
    return () => {
      cancelled = true;
      clearTimeout(timer);
      ctrl.abort();
    };
  }, [q, orgId]);

  const recordCount = cases.length + clinics.length + items.length + tickets.length + invoices.length + assets.length + machines.length + stock.length + suppliers.length + partners.length + docs.length + courses.length;
  const canActivate = exact !== null
    || (isModuleScope && (visibleHits.length > 0 || visibleCommands.length > 0))
    || (isRecordScope && recordCount > 0);
  const listRef = useRef<HTMLDivElement | null>(null);

  // Phase 65: full keyboard operation. Arrow keys move real DOM focus across
  // every result (nav destinations + record groups); Enter activates natively.
  // Escape closes via the Dialog, except when the query is non-empty — then
  // the first Escape clears the query (stays open), the second closes.
  // Home/End in the input keep native caret behavior; in the result list they
  // jump to first/last option. Scope chips mirror SegmentedControl arrows
  // (RTL-aware) so scope switching stays keyboard-instant.
  function optionItems(): HTMLElement[] {
    return Array.from(
      listRef.current?.querySelectorAll<HTMLElement>('[data-palette-option]') ?? [],
    );
  }
  function moveOption(delta: number) {
    const items = optionItems();
    if (items.length === 0) return;
    const cur = items.indexOf(document.activeElement as HTMLElement);
    const next = cur < 0 ? (delta > 0 ? 0 : items.length - 1) : (cur + delta + items.length) % items.length;
    items[next].focus();
  }
  function onListKeyDown(e: React.KeyboardEvent) {
    if (e.key === 'ArrowDown') { e.preventDefault(); moveOption(1); }
    else if (e.key === 'ArrowUp') { e.preventDefault(); moveOption(-1); }
    else if (e.key === 'Home') { e.preventDefault(); optionItems()[0]?.focus(); }
    else if (e.key === 'End') {
      e.preventDefault();
      const items = optionItems();
      items[items.length - 1]?.focus();
    }
  }
  function focusables(): HTMLElement[] {
    const root = paletteRootRef.current;
    if (!root) return [];
    return Array.from(
      root.querySelectorAll<HTMLElement>(
        'input:not(:disabled), button:not(:disabled), [tabindex]:not([tabindex="-1"])',
      ),
    ).filter((el) => el.getClientRects().length > 0);
  }
  function onPaletteKeyDown(e: React.KeyboardEvent) {
    // Focus trap-lite: Tab cycles inside the palette (Dialog itself is
    // read-only and has no trap). Shift+Tab wraps backwards. Escape here
    // lets the Dialog close (bubbles to its document listener).
    if (e.key !== 'Tab') return;
    const items = focusables();
    if (items.length === 0) return;
    const first = items[0];
    const last = items[items.length - 1];
    const active = document.activeElement as HTMLElement | null;
    if (e.shiftKey) {
      if (active === first || !rootContains(active)) { e.preventDefault(); last.focus(); }
    } else if (active === last) { e.preventDefault(); first.focus(); }
  }
  function rootContains(el: HTMLElement | null): boolean {
    return !!el && !!paletteRootRef.current?.contains(el);
  }
  const SCOPE_ORDER = ['all', 'modules', 'records'] as const;
  function onScopeKeyDown(e: React.KeyboardEvent) {
    const cur = SCOPE_ORDER.indexOf(scope);
    const rtl = dir === 'rtl';
    const fwd = e.key === (rtl ? 'ArrowLeft' : 'ArrowRight');
    const back = e.key === (rtl ? 'ArrowRight' : 'ArrowLeft');
    if (fwd || back) {
      e.preventDefault();
      const next = SCOPE_ORDER[(cur + (fwd ? 1 : SCOPE_ORDER.length - 1)) % SCOPE_ORDER.length];
      setScope(next);
      scopeRefs.current[SCOPE_ORDER.indexOf(next)]?.focus();
    } else if (e.key === 'Home') {
      e.preventDefault();
      setScope(SCOPE_ORDER[0]);
      scopeRefs.current[0]?.focus();
    } else if (e.key === 'End') {
      e.preventDefault();
      setScope(SCOPE_ORDER[SCOPE_ORDER.length - 1]);
      scopeRefs.current[SCOPE_ORDER.length - 1]?.focus();
    }
  }
  function goFirst() {
    // Exact identifier match wins over everything (explicit user intent —
    // valid in any scope). Then scope-gated legacy chains.
    if (exact) {
      navigate(exact.to);
    } else if (scope !== 'records') {
      const firstCommand = visibleCommands[0];
      if (firstCommand) {
        navigate(firstCommand.to);
      } else if (visibleHits[0]) {
        navigate(visibleHits[0].to);
      } else if (isRecordScope && cases[0]) {
        navigate(`/org/${orgId}/cases/${cases[0].caseId}`);
      } else {
        return;
      }
    } else if (cases[0]) {
      navigate(`/org/${orgId}/cases/${cases[0].caseId}`);
    } else if (clinics[0]) {
      navigate(`/org/${orgId}/clinics/${clinics[0].clinicId}`);
    } else if (items[0]) {
      navigate(`/org/${orgId}/catalog/${items[0].itemId}`);
    } else if (tickets[0]) {
      navigate(`/org/${orgId}/desk?q=${encodeURIComponent(tickets[0].title)}`);
    } else if (invoices[0]) {
      navigate(`/org/${orgId}/cases/${invoices[0].caseId}`);
    } else if (assets[0]) {
      navigate(`/org/${orgId}/assets?q=${encodeURIComponent(q)}`);
    } else if (machines[0]) {
      navigate(`/org/${orgId}/equipment-center?tab=registry&ecq=${encodeURIComponent(q)}`);
    } else if (stock[0]) {
      navigate(`/org/${orgId}/inventory?q=${encodeURIComponent(stock[0].sku)}`);
    } else if (suppliers[0]) {
      navigate(`/org/${orgId}/procurement?supQ=${encodeURIComponent(suppliers[0].name)}`);
    } else if (partners[0]) {
      navigate(`/org/${orgId}/partners`);
    } else if (docs[0]) {
      navigate(`/org/${orgId}/documents`);
    } else if (courses[0]) {
      navigate(`/org/${orgId}/academy?tab=courses`);
    } else {
      return;
    }
    onClose();
  }
  return (
    <Dialog title={t.searchPlaceholder} onClose={onClose} wide fill>
      <div ref={paletteRootRef} onKeyDown={onPaletteKeyDown} className="flex min-h-0 flex-1 flex-col">
      <TextInput
        autoFocus
        data-autofocus
        value={query}
        onChange={(e) => setQuery(e.target.value)}
        placeholder={t.searchPlaceholder}
        aria-label={t.searchPlaceholder}
        role="combobox"
        aria-expanded
        aria-controls="palette-results"
        aria-autocomplete="list"
        onKeyDown={(e) => {
          if (e.key === 'Escape' && query.length > 0) {
            e.preventDefault();
            e.stopPropagation();
            setQuery('');
            return;
          }
          if (e.key === 'ArrowDown') { e.preventDefault(); moveOption(1); }
          else if (e.key === 'ArrowUp') { e.preventDefault(); moveOption(-1); }
          // Enter on a focused result activates it natively; Enter in the
          // input itself jumps to the first match (exact match first).
          else if (e.key === 'Enter'
            && !(document.activeElement instanceof HTMLElement
              && document.activeElement.hasAttribute('data-palette-option'))
            && canActivate) {
            goFirst();
          }
        }}
      />
      <div className="mt-2 flex flex-wrap gap-1.5" role="group" aria-label={t.searchPlaceholder} onKeyDown={onScopeKeyDown}>
        {([
          ['all', t.cmdScopeAll],
          ['modules', t.cmdScopeModules],
          ['records', t.cmdScopeRecords],
        ] as const).map(([value, label], i) => (
          <button
            key={value}
            ref={(el) => { scopeRefs.current[i] = el; }}
            type="button"
            aria-pressed={scope === value}
            onClick={() => setScope(value)}
            className={`min-h-[44px] rounded-[var(--r-pill)] border px-3 text-xs font-semibold transition-colors motion-reduce:transition-none ${scope === value ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]' : 'border-[var(--border)] text-[var(--ink-2)] hover:border-[var(--accent)]'}`}
          >
            {label}
          </button>
        ))}
      </div>
      {searching ? (
        <p className="mt-2 text-xs st-mute" role="status">
          {t.loading}
        </p>
      ) : null}
      {partial && !searching ? (
        <p className="mt-2 text-xs st-warn" role="status">
          {t.cmdPartial}
        </p>
      ) : null}
      <div ref={listRef} id="palette-results" onKeyDown={onListKeyDown} className="mt-2 flex min-h-0 flex-1 flex-col gap-0.5 overflow-y-auto overscroll-contain pe-1 -me-1">
      {exact !== null ? (
        <section aria-label={t.cmdExactMatch}>
          <p className="eyebrow px-2 pb-1 pt-2">{t.cmdExactMatch}</p>
          <ul className="flex flex-col gap-1">
            <li>
              <button
                data-palette-option
                onClick={() => {
                  navigate(exact.to);
                  onClose();
                }}
                className="flex min-h-[44px] w-full flex-col items-start gap-0 rounded-[var(--r-sm)] border border-[var(--accent)] bg-[var(--accent-soft)] px-3 py-2 text-start text-sm font-semibold text-[var(--accent-ink)] dark:text-[var(--accent)]"
              >
                <span className="truncate">{exact.label}</span>
                <span className="tnum truncate text-xs st-faint">{exact.sub}</span>
              </button>
            </li>
            {exactRelated.map((r) => (
              <li key={r.to}>
                <button
                  data-palette-option
                  onClick={() => {
                    navigate(r.to);
                    onClose();
                  }}
                  className="flex min-h-[44px] w-full items-center gap-2 rounded-[var(--r-sm)] px-3 py-2 text-start text-sm hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
                >
                  <span className="truncate">{r.label}</span>
                  <span className="st-faint"><FwdArrow /></span>
                </button>
              </li>
            ))}
          </ul>
        </section>
      ) : null}
      {q.length === 0 ? (
        <>
          {recentSugs.length > 0 ? (
            <section aria-label={t.recentTitle}>
              <p className="eyebrow px-2 pb-1 pt-2">{t.recentTitle}</p>
              <ul className="flex flex-col gap-1">
                {recentSugs.map((entry) => {
                  const dest = dests.find((d) => d.key === entry.key);
                  if (!dest) return null;
                  return (
                    <li key={`${entry.org}:${entry.key}`}>
                      <button
                        data-palette-option
                        onClick={() => {
                          navigate(dest.to);
                          onClose();
                        }}
                        className="flex min-h-[44px] w-full items-center gap-2.5 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
                      >
                        <span className="st-faint"><Icon d={icons[dest.key]} /></span>
                        {labels[dest.key]}
                      </button>
                    </li>
                  );
                })}
              </ul>
            </section>
          ) : null}
          {pinnedSugs.length > 0 ? (
            <section aria-label={t.navPinned}>
              <p className="eyebrow px-2 pb-1 pt-2">{t.navPinned}</p>
              <ul className="flex flex-col gap-1">
                {pinnedSugs.map((dest) => (
                  <li key={dest.key}>
                    <button
                      data-palette-option
                      onClick={() => {
                        navigate(dest.to);
                        onClose();
                      }}
                      className="flex min-h-[44px] w-full items-center gap-2.5 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
                    >
                      <span className="st-faint"><Icon d={icons[dest.key]} /></span>
                      {labels[dest.key]}
                    </button>
                  </li>
                ))}
              </ul>
            </section>
          ) : null}
          {favSugs.length > 0 ? (
            <section aria-label={t.favoriteRecords}>
              <p className="eyebrow px-2 pb-1 pt-2">{t.favoriteRecords}</p>
              <ul className="flex flex-col gap-1">
                {favSugs.map((f) => (
                  <li key={`${f.type}:${f.id}`}>
                    <button
                      data-palette-option
                      onClick={() => {
                        navigate(recordPath(orgId ?? '', f.type, f.id));
                        onClose();
                      }}
                      className="flex min-h-[44px] w-full flex-col items-start gap-0 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
                    >
                      <span className="truncate font-semibold">{f.title}</span>
                      <span className="tnum truncate text-xs st-faint">{f.type === 'case' ? t.cases : t.clinics}</span>
                    </button>
                  </li>
                ))}
              </ul>
            </section>
          ) : null}
        </>
      ) : null}
      {visibleCommands.length > 0 ? (
        <section aria-label={t.cmdCommands}>
          <p className="eyebrow px-2 pb-1 pt-2">{t.cmdCommands}</p>
          <ul className="flex flex-col gap-1">
            {visibleCommands.map((c) => (
              <li key={c.id}>
                <button
                  data-palette-option
                  onClick={() => {
                    navigate(c.to);
                    onClose();
                  }}
                  className="flex min-h-[44px] w-full items-center gap-2.5 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm font-medium hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
                >
                  <span className="st-faint"><FwdArrow /></span>
                  {c.label}
                </button>
              </li>
            ))}
          </ul>
        </section>
      ) : null}
      {visibleHits.length > 0 || (!searching && visibleCommands.length === 0 && exact === null && recentSugs.length === 0 && pinnedSugs.length === 0 && favSugs.length === 0 && (recordCount === 0 || !isRecordScope)) ? (
      <ul aria-label={t.navMatches} className="flex flex-col gap-1">
        {visibleHits.length === 0 ? (
          <li className="px-2 py-4 text-center text-sm st-mute" role="status">{searching ? t.loading : t.noResults}</li>
        ) : (
          visibleHits.map((d) => (
            <li key={d.key}>
              <button
                data-palette-option
                onClick={() => {
                  navigate(d.to);
                  onClose();
                }}
                className="flex min-h-[44px] w-full items-center gap-2.5 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
              >
                <span className="st-faint"><Icon d={icons[d.key]} /></span>
                {labels[d.key]}
              </button>
            </li>
          ))
        )}
      </ul>
      ) : null}
      {isRecordScope && recordCount > 0 ? (
        <div className="flex flex-col gap-3 border-t border-[var(--border)] pt-2">
          {cases.length > 0 ? (
            <section aria-label={t.cases}>
              <p className="eyebrow px-2 pb-1">{t.cases}</p>
              <ul className="flex flex-col gap-1">
                {cases.filter((c) => notExact('case', c.caseId)).map((c) => (
                  <li key={c.caseId}>
                    <button
                      data-palette-option
                      onClick={() => {
                        navigate(`/org/${orgId}/cases/${c.caseId}`);
                        onClose();
                      }}
                      className="flex min-h-[44px] w-full items-center gap-2 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
                    >
                      <span className="truncate font-semibold">{c.patientRef}</span>
                      <span className="tnum truncate text-xs st-faint">{c.caseId.slice(0, 8)}</span>
                    </button>
                  </li>
                ))}
              </ul>
            </section>
          ) : null}
          {clinics.length > 0 ? (
            <section aria-label={t.clinics}>
              <p className="eyebrow px-2 pb-1">{t.clinics}</p>
              <ul className="flex flex-col gap-1">
                {clinics.filter((c) => notExact('clinic', c.clinicId)).map((c) => (
                  <li key={c.clinicId}>
                    <button
                      data-palette-option
                      onClick={() => {
                        navigate(`/org/${orgId}/clinics/${c.clinicId}`);
                        onClose();
                      }}
                      className="flex min-h-[44px] w-full items-center gap-2 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
                    >
                      <span className="truncate font-semibold">{c.name}</span>
                    </button>
                  </li>
                ))}
              </ul>
            </section>
          ) : null}
          {items.length > 0 ? (
            <section aria-label={t.catalog}>
              <p className="eyebrow px-2 pb-1">{t.catalog}</p>
              <ul className="flex flex-col gap-1">
                {items.filter((i) => notExact('item', i.itemId)).map((i) => (
                  <li key={i.itemId}>
                    <button
                      data-palette-option
                      onClick={() => {
                        navigate(`/org/${orgId}/catalog/${i.itemId}`);
                        onClose();
                      }}
                      className="flex min-h-[44px] w-full flex-col items-start gap-0.5 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
                    >
                      <span className="truncate font-semibold">{i.name}</span>
                      <span className="tnum truncate text-xs st-faint">{i.code}</span>
                    </button>
                  </li>
                ))}
              </ul>
            </section>
          ) : null}
          {tickets.length > 0 ? (
            <section aria-label={t.desk}>
              <p className="eyebrow px-2 pb-1">{t.desk}</p>
              <ul className="flex flex-col gap-1">
                {tickets.map((k) => (
                  <li key={k.ticketId}>
                    <button
                      data-palette-option
                      onClick={() => {
                        navigate(`/org/${orgId}/desk?q=${encodeURIComponent(k.title)}`);
                        onClose();
                      }}
                      className="flex min-h-[44px] w-full flex-col items-start gap-0.5 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
                    >
                      <span className="truncate font-semibold">{k.title}</span>
                      <span className="tnum truncate text-xs st-faint">{k.status}</span>
                    </button>
                  </li>
                ))}
              </ul>
            </section>
          ) : null}
          {invoices.length > 0 ? (
            <section aria-label={t.finance}>
              <p className="eyebrow px-2 pb-1">{t.finance}</p>
              <ul className="flex flex-col gap-1">
                {invoices.filter((v) => notExact('invoice', v.invoiceId)).map((v) => (
                  <li key={v.invoiceId}>
                    <button
                      data-palette-option
                      onClick={() => {
                        navigate(`/org/${orgId}/cases/${v.caseId}`);
                        onClose();
                      }}
                      className="flex min-h-[44px] w-full flex-col items-start gap-0.5 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
                    >
                      <span className="truncate font-semibold">{v.invoiceNumber}</span>
                      <span className="tnum truncate text-xs st-faint">{v.total} {v.currency}</span>
                    </button>
                  </li>
                ))}
              </ul>
            </section>
          ) : null}
          {assets.length > 0 ? (
            <section aria-label={t.assets}>
              <p className="eyebrow px-2 pb-1">{t.assets}</p>
              <ul className="flex flex-col gap-1">
                {assets.map((a) => (
                  <li key={a.assetId}>
                    <button
                      data-palette-option
                      onClick={() => {
                        navigate(`/org/${orgId}/assets?q=${encodeURIComponent(q)}`);
                        onClose();
                      }}
                      className="flex min-h-[44px] w-full flex-col items-start gap-0.5 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
                    >
                      <span className="truncate font-semibold">{a.fileName}</span>
                    </button>
                  </li>
                ))}
              </ul>
            </section>
          ) : null}
          {machines.length > 0 ? (
            <section aria-label={t.equipment}>
              <p className="eyebrow px-2 pb-1">{t.equipment}</p>
              <ul className="flex flex-col gap-1">
                {machines.filter((m) => notExact('machine', m.equipmentId)).map((m) => (
                  <li key={m.equipmentId}>
                    <button
                      data-palette-option
                      onClick={() => {
                        navigate(`/org/${orgId}/equipment-center/${m.equipmentId}`);
                        onClose();
                      }}
                      className="flex min-h-[44px] w-full flex-col items-start gap-0.5 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
                    >
                      <span className="truncate font-semibold">{m.name}</span>
                      <span className="tnum truncate text-xs st-faint">{m.serial}</span>
                    </button>
                  </li>
                ))}
              </ul>
            </section>
          ) : null}
          {stock.length > 0 ? (
            <section aria-label={t.stockItems}>
              <p className="eyebrow px-2 pb-1">{t.stockItems}</p>
              <ul className="flex flex-col gap-1">
                {stock.filter((s) => notExact('stock', s.itemId)).map((s) => (
                  <li key={s.itemId}>
                    <button
                      data-palette-option
                      onClick={() => {
                        navigate(`/org/${orgId}/inventory?q=${encodeURIComponent(s.sku)}`);
                        onClose();
                      }}
                      className="flex min-h-[44px] w-full flex-col items-start gap-0.5 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
                    >
                      <span className="truncate font-semibold">{s.name}</span>
                      <span className="tnum truncate text-xs st-faint" dir="ltr">{s.sku}</span>
                    </button>
                  </li>
                ))}
              </ul>
            </section>
          ) : null}
          {suppliers.length > 0 ? (
            <section aria-label={t.suppliers}>
              <p className="eyebrow px-2 pb-1">{t.suppliers}</p>
              <ul className="flex flex-col gap-1">
                {suppliers.map((s) => (
                  <li key={s.supplierId}>
                    <button
                      data-palette-option
                      onClick={() => {
                        navigate(`/org/${orgId}/procurement?supQ=${encodeURIComponent(s.name)}`);
                        onClose();
                      }}
                      className="flex min-h-[44px] w-full flex-col items-start gap-0.5 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
                    >
                      <span className="truncate font-semibold">{s.name}</span>
                    </button>
                  </li>
                ))}
              </ul>
            </section>
          ) : null}
          {partners.length > 0 ? (
            <section aria-label={t.partners}>
              <p className="eyebrow px-2 pb-1">{t.partners}</p>
              <ul className="flex flex-col gap-1">
                {partners.map((p) => (
                  <li key={p.partnerId}>
                    <button
                      data-palette-option
                      onClick={() => {
                        navigate(`/org/${orgId}/partners`);
                        onClose();
                      }}
                      className="flex min-h-[44px] w-full flex-col items-start gap-0.5 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
                    >
                      <span className="truncate font-semibold">{p.name}</span>
                      <span className="tnum truncate text-xs st-faint">{p.applicationName}</span>
                    </button>
                  </li>
                ))}
              </ul>
            </section>
          ) : null}
          {docs.length > 0 ? (
            <section aria-label={t.knowledge}>
              <p className="eyebrow px-2 pb-1">{t.knowledge}</p>
              <ul className="flex flex-col gap-1">
                {docs.map((d) => (
                  <li key={d.docId}>
                    <button
                      data-palette-option
                      onClick={() => {
                        navigate(`/org/${orgId}/knowledge`);
                        onClose();
                      }}
                      className="flex min-h-[44px] w-full flex-col items-start gap-0.5 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
                    >
                      <span className="truncate font-semibold">{d.title}</span>
                      <span className="tnum truncate text-xs st-faint">{d.type}</span>
                    </button>
                  </li>
                ))}
              </ul>
            </section>
          ) : null}
          {courses.length > 0 ? (
            <section aria-label={t.academy}>
              <p className="eyebrow px-2 pb-1">{t.academy}</p>
              <ul className="flex flex-col gap-1">
                {courses.map((c) => (
                  <li key={c.courseId}>
                    <button
                      data-palette-option
                      onClick={() => {
                        navigate(`/org/${orgId}/academy?tab=courses`);
                        onClose();
                      }}
                      className="flex min-h-[44px] w-full flex-col items-start gap-0.5 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm hover:bg-[var(--bg)] focus-visible:bg-[var(--accent-soft)]"
                    >
                      <span className="truncate font-semibold">{c.title}</span>
                      <span className="tnum truncate text-xs st-faint">{c.status}</span>
                    </button>
                  </li>
                ))}
              </ul>
            </section>
          ) : null}
        </div>
      ) : null}
      </div>
      </div>
    </Dialog>
  );
}

function BottomLink({ to, label, icon, end }: { to: string; label: string; icon: string; end?: boolean }) {
  return (
    <NavLink
      to={to}
      end={end}
      title={label}
      aria-label={label}
      className={({ isActive }) =>
        `bottom-nav-link group relative flex min-h-[56px] min-w-0 flex-1 flex-col items-center justify-center gap-1 rounded-[1.35rem] text-[0.625rem] transition-colors ${isActive ? 'is-active font-bold text-[var(--accent-ink)]' : 'st-mute'}`
      }
    >
      {({ isActive }) => (
        <>
          <span
            aria-hidden
            className={`flex h-7 w-12 items-center justify-center rounded-full transition-colors ${isActive ? 'bg-[var(--accent-soft)] text-[var(--accent)]' : 'group-hover:bg-[var(--bg)]'}`}
          >
            <Icon d={icon} />
          </span>
          <span className="max-w-full truncate px-0.5">{label}</span>
        </>
      )}
    </NavLink>
  );
}

interface SidebarProps {
  base: string;
  labels: Record<string, string>;
  dests: Dest[];
  orgName: string;
  role: string;
  logout: () => void;
  t: Record<string, string>;
  onCommand: () => void;
  onPick?: () => void;
  compact?: boolean;
}

interface SidebarNav {
  rail: boolean;
  collapsed: boolean;
  onToggleCollapsed: () => void;
  query: string;
  onQueryChange: (q: string) => void;
  pins: NavLabelKey[];
  onTogglePin: (key: NavLabelKey) => void;
  openGroups: string[] | null;
  onToggleGroup: (id: string) => void;
  activeGroupId: string | null;
  /** Active module key (routeKeyOf the current path), or null. Drives the
      current-route exclusion in Recent so shortcuts never duplicate the
      active .sidebar-link — one active marker, stable link counts. */
  activeKey: string | null;
  groups: { id: string; title: string; keys: NavLabelKey[] }[];
  /** False when the rail is forced by viewport (tablet md..lg): expand/search
      controls would be dead ends there (rail is breakpoint-pinned), so the
      rail hides them and the topbar menu trigger opens the drawer instead. */
  canExpand: boolean;
}

interface SidebarProps {
  base: string;
  orgId: string;
  membershipId: string | null;
  labels: Record<string, string>;
  dests: Dest[];
  orgName: string;
  role: string;
  logout: () => void;
  t: Record<string, string>;
  onCommand: () => void;
  onPick?: () => void;
  compact?: boolean;
  nav: SidebarNav;
}

function StarIcon({ filled }: { filled: boolean }) {
  return (
    <StarLucide aria-hidden fill={filled ? 'currentColor' : 'none'} strokeWidth={1.7} className="h-4 w-4" />
  );
}

function SidebarBody({ orgId, membershipId, labels, dests, orgName, role, logout, t, onCommand, onPick, compact, nav }: SidebarProps) {
  const accountTo = dests.find((d) => d.key === 'account')?.to ?? '/gate';
  const pinnedDests = nav.pins.map((k) => dests.find((d) => d.key === k)).filter((d): d is Dest => !!d);
  // MP02 recents: read fresh every render (tiny sync parse; the shell never
  // remounts on navigation so memoization would go stale). Org-scoped inside
  // navMeta; filtered to currently permitted dests so revoked modules vanish.
  const [, setRecentTick] = useState(0);
  const allRecents = !nav.rail
    ? readRecents(orgId).filter((e) => dests.some((d) => d.key === e.key))
    : [];
  // The compact drawer keeps shortcuts fresh without pushing the module tree
  // out of reach: three most-recent modules only.
  const recentEntries = compact ? allRecents.slice(0, 3) : allRecents;

  const q = nav.query.trim().toLowerCase();
  const matches = (key: NavLabelKey) =>
    q.length === 0 ||
    labels[key]?.toLowerCase().includes(q) ||
    key.toLowerCase().includes(q);
  const searchHits =
    q.length === 0
      ? null
      : nav.groups.flatMap((g) =>
          g.keys
            .filter((key) => dests.some((d) => d.key === key) && matches(key))
            .map((key) => ({ key, dest: dests.find((d) => d.key === key)!, groupTitle: g.title })),
        );

  // Collapse/expand focus return: after the rail settles, focus lands on the
  // opposite toggle so keyboard users never lose their place. rAF waits out
  // the width transition; the direct call covers reduced-motion / no-rAF.
  const prevRail = useRef(nav.rail);
  const searchResultsRef = useRef<HTMLUListElement | null>(null);
  useEffect(() => {
    if (prevRail.current === nav.rail) return;
    prevRail.current = nav.rail;
    const id = nav.rail ? 'side-expand' : 'side-collapse';
    const focusTarget = () => document.getElementById(id)?.focus({ preventScroll: true });
    if (typeof requestAnimationFrame === 'function') requestAnimationFrame(focusTarget);
    else focusTarget();
  }, [nav.rail]);

  return (
    <>
      {!compact ? (
        <div className="flex items-center gap-2.5 px-2 pb-4 pt-3">
          <span className="brand-badge"><BrandMark /></span>
          {!nav.rail ? (
            <>
              <div className="min-w-0 flex-1">
                <p className="font-display truncate text-[0.95rem] font-bold leading-tight">{t.appName}</p>
                <p className="text-[0.6875rem] st-faint">{t.workspace}</p>
              </div>
              <button
                type="button"
                id="side-collapse"
                onClick={() => {
                  nav.onToggleCollapsed();
                  requestAnimationFrame(() => document.getElementById('side-expand')?.focus());
                }}
                aria-label={t.navCollapse}
                aria-expanded={!nav.rail}
                aria-controls="app-sidebar"
                title={t.navCollapse}
                className="flex min-h-[44px] min-w-[44px] shrink-0 items-center justify-center rounded-[var(--r-sm)] hover:bg-[var(--bg)]"
              >
                <span className="rtl:rotate-180"><Icon d="M12 5l-7 7 7 7" /></span>
              </button>
            </>
          ) : nav.canExpand ? (
            <button
              type="button"
              id="side-expand"
              onClick={() => {
                nav.onToggleCollapsed();
                requestAnimationFrame(() => document.getElementById('side-collapse')?.focus());
              }}
              aria-label={t.navExpand}
              aria-expanded={false}
              aria-controls="app-sidebar"
              title={t.navExpand}
              className="mx-auto flex min-h-[44px] min-w-[44px] shrink-0 items-center justify-center rounded-[var(--r-sm)] hover:bg-[var(--bg)]"
            >
              <span className="rtl:rotate-180"><Icon d="M12 5l7 7-7 7" /></span>
            </button>
          ) : null}
        </div>
      ) : null}
      {!nav.rail ? (
        <div className="mb-3 flex items-center gap-1.5">
          <div className="relative min-w-0 flex-1">
            <input
              id="side-search"
              value={nav.query}
              onChange={(e) => nav.onQueryChange(e.target.value)}
              onKeyDown={(e) => {
                if (e.key === 'Escape') {
                  nav.onQueryChange('');
                } else if (e.key === 'ArrowDown' && nav.query.trim().length > 0) {
                  e.preventDefault();
                  searchResultsRef.current?.querySelector<HTMLElement>('a, button')?.focus();
                }
              }}
              type="search"
              role="searchbox"
              aria-label={t.navSearch}
              placeholder={t.navSearch}
              className="side-search min-h-[44px] w-full rounded-[var(--r-sm)] border bg-[var(--side-bg-deep)] py-2 pe-3 ps-10 text-xs outline-none placeholder:text-[var(--side-faint)] focus:border-[var(--accent)]"
            />
            <span aria-hidden className="pointer-events-none absolute start-3 top-1/2 -translate-y-1/2 st-faint">
              <Icon d="M9 4a5 5 0 1 0 3.4 8.7L16 16.3" />
            </span>
          </div>
          {compact ? (
            <button
              type="button"
              onClick={onCommand}
              data-palette-trigger
              aria-label={t.searchPlaceholder}
              title={t.searchPlaceholder}
              className="side-search flex min-h-[44px] min-w-[44px] shrink-0 items-center justify-center rounded-[var(--r-sm)] border hover:border-[var(--accent)]"
            >
              <Icon d={icons.copilot} />
            </button>
          ) : null}
        </div>
      ) : nav.canExpand ? (
        <button
          type="button"
          onClick={() => {
            nav.onToggleCollapsed();
            requestAnimationFrame(() => document.getElementById('side-search')?.focus());
          }}
          aria-label={t.navExpand}
          aria-expanded={false}
          aria-controls="app-sidebar"
          title={t.navExpand}
          className="side-search mx-auto mb-3 flex min-h-[44px] min-w-[44px] items-center justify-center rounded-[var(--r-sm)] border bg-[var(--side-bg-deep)] hover:border-[var(--accent)]"
        >
          <Icon d="M9 4a5 5 0 1 0 3.4 8.7L16 16.3" />
        </button>
      ) : null}
      {/* Global search shortcut: icon rail only. The expanded sidebar has the
          filter field above (plus the topbar palette button) and the drawer
          pairs its filter with one compact palette icon — never a second
          stacked search field. */}
      {nav.rail && !compact ? (
        <button
          type="button"
          onClick={onCommand}
          data-palette-trigger
          aria-label={t.searchPlaceholder}
          title={t.searchPlaceholder}
          className="side-search mb-3 flex min-h-[44px] w-full items-center gap-2 rounded-[var(--r-sm)] border bg-[var(--side-bg-deep)] px-3 text-xs hover:border-[var(--accent)]"
        >
          <Icon d="M9 4a5 5 0 1 0 3.4 8.7L16 16.3" />
        </button>
      ) : null}
      {compact ? (
        <div className="side-controls mb-3 flex flex-wrap items-center gap-0.5 rounded-[var(--r-md)] border px-1">
          <ShellControls orgName={orgName} role={role} accountTo={accountTo} onLogout={logout} onAction={onPick} membershipId={membershipId} />
        </div>
      ) : null}
      {searchHits !== null ? (
        searchHits.length === 0 ? (
          <p className="px-3 py-2 text-xs st-faint" role="status">{t.navNoResults}</p>
        ) : (
          <ul ref={searchResultsRef} id="side-search-results" className="flex min-w-0 flex-col gap-0.5" aria-label={t.navMatches}>
            {searchHits.map(({ key, dest, groupTitle }) => (
              <li key={key} className="min-w-0">
                <NavLink
                  to={dest.to}
                  end={dest.end}
                  title={labels[key]}
                  className={({ isActive }) =>
                    `sidebar-link relative flex min-w-0 !min-h-[44px] flex-col items-start justify-center gap-0 rounded-[var(--r-sm)] px-3 py-2 text-start text-sm ${isActive ? 'is-active bg-[var(--accent-soft)] font-bold text-[var(--accent-ink)] dark:text-[var(--accent)]' : 'hover:bg-[var(--bg)]'}`
                  }
                >
                  <span className="block w-full truncate font-medium">{labels[key]}</span>
                  <span className="tnum block w-full truncate text-[0.6875rem] st-faint">{groupTitle}</span>
                </NavLink>
              </li>
            ))}
          </ul>
        )
      ) : (
        <>
          {!nav.rail && recentEntries.some((e) => e.key !== nav.activeKey && dests.some((d) => d.key === e.key)) ? (
            <div className="mb-1 min-w-0">
              <div className="flex min-w-0 items-center justify-between gap-2 px-3 pb-1.5">
                <p className="eyebrow min-w-0 flex-1 truncate !pb-0">{t.recentTitle}</p>
                <button
                  type="button"
                  onClick={() => {
                    clearRecents(orgId);
                    setRecentTick((n) => n + 1);
                  }}
                  aria-label={t.clearHistory}
                  title={t.clearHistory}
                  className="flex min-h-[44px] min-w-[44px] shrink-0 items-center justify-center rounded-[var(--r-sm)] px-2 text-xs st-faint underline hover:text-[var(--side-ink)]"
                >
                  {t.clearHistory}
                </button>
              </div>
              <ul className="flex flex-col gap-0.5" aria-label={t.recentTitle}>
                {recentEntries.map((entry) => {
                  const dest = dests.find((d) => d.key === entry.key);
                  // The current route is never a "recent" shortcut to itself:
                  // recents are for returning, and this keeps exactly one
                  // active marker plus a stable .sidebar-link count.
                  if (!dest || entry.key === nav.activeKey) return null;
                  return (
                    <li key={`${entry.org}:${entry.key}`}>
                      <NavLink
                        to={dest.to}
                        end={dest.end}
                        title={labels[dest.key]}
                        onClick={onPick}
                        className="recent-link flex min-h-[44px] min-w-0 flex-1 items-center gap-2.5 rounded-[var(--r-sm)] px-3 py-2 text-sm hover:bg-[var(--bg)]"
                      >
                        <span className="st-faint"><Icon d={icons[dest.key]} /></span>
                        <span className="truncate">{labels[dest.key]}</span>
                      </NavLink>
                    </li>
                  );
                })}
              </ul>
            </div>
          ) : null}
          {!nav.rail && pinnedDests.length > 0 ? (
            <div className="mb-1 min-w-0">
              <p className="eyebrow min-w-0 truncate px-3 pb-1.5">{t.navPinned}</p>
              <ul className="flex min-w-0 flex-col gap-0.5">
                {pinnedDests.map((dest) => (
                  <li key={dest.key} className="flex min-w-0 items-center gap-0.5">
                    <NavLink
                      to={dest.to}
                      end={dest.end}
                      title={labels[dest.key]}
                      onClick={onPick}
                      className={({ isActive }) =>
                        `sidebar-link relative flex min-w-0 !min-h-[44px] flex-1 items-center gap-2.5 rounded-[var(--r-sm)] px-3 py-2 text-start text-sm ${isActive ? 'is-active bg-[var(--accent-soft)] font-bold text-[var(--accent-ink)] dark:text-[var(--accent)]' : 'hover:bg-[var(--bg)]'}`
                      }
                    >
                      {({ isActive }) => (
                        <>
                          {isActive ? (
                            <span aria-hidden className="absolute inset-y-1.5 start-0 w-1 rounded-full bg-[var(--rail)]" />
                          ) : null}
                          <span className={isActive ? '' : 'st-faint'}><Icon d={icons[dest.key]} /></span>
                          <span className="truncate">{labels[dest.key]}</span>
                        </>
                      )}
                    </NavLink>
                    <button
                      type="button"
                      onClick={() => nav.onTogglePin(dest.key)}
                      aria-label={`${t.unpinModule}: ${labels[dest.key]}`}
                      aria-pressed
                      title={t.unpinModule}
                      className="flex min-h-[44px] min-w-[44px] shrink-0 items-center justify-center rounded-[var(--r-sm)] text-[var(--side-ink)] hover:bg-[var(--bg)]"
                    >
                      <StarIcon filled />
                    </button>
                  </li>
                ))}
              </ul>
            </div>
          ) : null}
          {nav.groups.map((group) => {
            const members = group.keys.map((key) => dests.find((d) => d.key === key)).filter((d): d is Dest => !!d);
            if (members.length === 0) return null;
            const open = nav.openGroups === null || nav.openGroups.includes(group.id);
            if (nav.rail) {
              return (
                <ul key={group.id} className="flex min-w-0 flex-col gap-0.5" aria-label={group.title}>
                  {members.map((dest) => (
                    <li key={dest.key} className="min-w-0">
                      <NavLink
                        to={dest.to}
                        end={dest.end}
                        title={labels[dest.key]}
                        aria-label={labels[dest.key]}
                        className={({ isActive }) =>
                          `sidebar-link relative flex min-h-[44px] min-w-0 items-center justify-center rounded-[var(--r-sm)] px-0 py-2 ${isActive ? 'is-active bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]' : 'hover:bg-[var(--bg)]'}`
                        }
                      >
                        {({ isActive }) => (
                          <>
                            {isActive ? (
                              <span aria-hidden className="absolute inset-y-1.5 start-0 w-1 rounded-full bg-[var(--rail)]" />
                            ) : null}
                            <span className={isActive ? '' : 'st-faint'}><Icon d={icons[dest.key]} /></span>
                          </>
                        )}
                      </NavLink>
                    </li>
                  ))}
                </ul>
              );
            }
            return (
              <div key={group.id} className="mb-1 min-w-0">
                <button
                  type="button"
                  onClick={() => nav.onToggleGroup(group.id)}
                  aria-expanded={open}
                  aria-controls={open ? `nav-group-panel-${group.id}` : undefined}
                  aria-label={`${open ? t.navCollapseGroup : t.navExpandGroup}: ${group.title}`}
                  className="flex !min-h-[44px] w-full min-w-0 items-center gap-1.5 rounded-[var(--r-sm)] px-3 py-1 text-start hover:bg-[var(--bg)]"
                >
                  <span className={`st-faint shrink-0 transition-transform motion-reduce:transition-none ${open ? '' : '-rotate-90 rtl:rotate-90'}`} aria-hidden>
                    <Icon d="M5 8.5l5 5 5-5" />
                  </span>
                  <span className="eyebrow min-w-0 flex-1 truncate !pb-0">{group.title}</span>
                </button>
                {open ? (
                  <ul id={`nav-group-panel-${group.id}`} className="flex min-w-0 flex-col gap-0.5">
                    {members.map((dest) => (
                      <li key={dest.key} className="flex min-w-0 items-center gap-0.5">
                        <NavLink
                          to={dest.to}
                          end={dest.end}
                          title={labels[dest.key]}
                          onClick={onPick}
                          className={({ isActive }) =>
                            `sidebar-link relative flex min-h-[44px] min-w-0 flex-1 items-center gap-2.5 rounded-[var(--r-sm)] px-3 py-2 text-start text-sm ${isActive ? 'is-active bg-[var(--accent-soft)] font-bold text-[var(--accent-ink)] dark:text-[var(--accent)]' : 'hover:bg-[var(--bg)]'}`
                          }
                        >
                          {({ isActive }) => (
                            <>
                              {isActive ? (
                                <span aria-hidden className="absolute inset-y-1.5 start-0 w-1 rounded-full bg-[var(--rail)]" />
                              ) : null}
                              <span className={isActive ? '' : 'st-faint'}><Icon d={icons[dest.key]} /></span>
                              <span className="truncate">{labels[dest.key]}</span>
                            </>
                          )}
                        </NavLink>
                        <button
                          type="button"
                          onClick={() => nav.onTogglePin(dest.key)}
                          aria-label={`${nav.pins.includes(dest.key) ? t.unpinModule : t.pinModule}: ${labels[dest.key]}`}
                          aria-pressed={nav.pins.includes(dest.key)}
                          title={nav.pins.includes(dest.key) ? t.unpinModule : t.pinModule}
                          className="flex min-h-[44px] min-w-[44px] shrink-0 items-center justify-center rounded-[var(--r-sm)] text-[var(--side-faint)] opacity-60 hover:bg-[var(--bg)] hover:text-[var(--side-ink)] hover:opacity-100 focus-visible:opacity-100"
                        >
                          <StarIcon filled={nav.pins.includes(dest.key)} />
                        </button>
                      </li>
                    ))}
                  </ul>
                ) : null}
              </div>
            );
          })}
        </>
      )}
      {/* Phase 62: slim pinned footer — identity + role + sign-out only. Theme,
      font, timezone and language moved to the compact topbar/drawer popovers,
      so the footer never crowds the nav on short viewports. */}
      <div className={`side-foot mt-auto shrink-0 border-t bg-[var(--side-bg-deep)] pb-2 pt-3 ${nav.rail ? 'px-1.5' : 'px-3'}`}>
        {nav.rail ? (
          // Icon rail (76px): stack the avatar over the sign-out icon — side by
          // side they exceeded the rail width and forced a horizontal scrollbar
          // onto the whole sidebar.
          <div className="flex min-h-[44px] flex-col items-center gap-1">
            <Avatar name={orgName} size="md" tone="accent" />
            <button
              type="button"
              className="flex min-h-[44px] min-w-[44px] items-center justify-center rounded-[var(--r-sm)] p-1 text-xs font-medium underline hover:bg-[var(--side-hover)]"
              onClick={logout}
              aria-label={t.logout}
              title={t.logout}
            >
              <Icon d="M13.5 3.5H6.5v13h7M4 10h9.5M11 6.5 14.5 10 11 13.5" />
            </button>
          </div>
        ) : (
          <div className="flex min-h-[44px] items-center gap-2.5">
            <Avatar name={orgName} size="md" tone="accent" />
            <span className="min-w-0 flex-1">
              <span className="block truncate text-sm font-semibold" title={orgName}>{orgName || '—'}</span>
              {role ? <span className="block truncate text-xs st-faint">{role}</span> : null}
            </span>
            <button type="button" className="flex min-h-[44px] min-w-[44px] shrink-0 items-center justify-center px-2 text-xs font-medium underline" onClick={logout}>
              {t.logout}
            </button>
          </div>
        )}
      </div>
    </>
  );
}
