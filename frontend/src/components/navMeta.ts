// MP02: shared navigation metadata for personalization surfaces (landing
// preference, recent destinations). The authoritative route registry remains
// NAV_GROUPS in layout.tsx; this module holds only the small,
// preference-shaped projections (landing candidates, recent validation) so
// Account, Gate and Home share one typed source instead of triplicating it.

import { readPref, writePref } from '../theme/prefs';

export type NavLabelKey =
  | 'home' | 'work' | 'overview' | 'members' | 'roles' | 'invitations' | 'branches'
  | 'audit' | 'records' | 'ops' | 'release' | 'studio' | 'studioHome' | 'clinics' | 'customers' | 'catalog'
  | 'priceLists' | 'commercial' | 'cases' | 'queue' | 'production' | 'execution' | 'controlTower' | 'scheduling' | 'productionPlanning' | 'cadcam' | 'quality' | 'qualityCenter' | 'qualityPlans' | 'qualityIntelligence' | 'capa'
  | 'desk' | 'notifications' | 'shipments' | 'inventory' | 'procurement' | 'finance'
  | 'reports' | 'exceptions' | 'imports' | 'assets' | 'equipment' | 'knowledge'
  | 'knowledgeAssistant' | 'automations' | 'integrations' | 'partners' | 'subscription' | 'analytics' | 'enterprise'
  | 'academy' | 'account' | 'copilot' | 'intake' | 'workflow' | 'workflows' | 'tasks' | 'documents' | 'forecasting' | 'branding'
  | 'orgStructure' | 'prescriptions' | 'workforce' | 'costing';

export interface LandingOption {
  key: NavLabelKey;
  /** Path segment appended to `/org/${orgId}` ('' = workspace home). */
  path: string;
  /** Permission required beyond membership; absent = visible to all members. */
  need?: string;
}

// Landing-eligible modules: top-level destinations only (never detail routes,
// never auth pages). `need` mirrors the layout.tsx visibleDests switch.
export const LANDING_OPTIONS: LandingOption[] = [
  { key: 'home', path: '' },
  { key: 'work', path: '/work' },
  { key: 'cases', path: '/cases' },
  { key: 'customers', path: '/customer-accounts', need: 'crm.read' },
  { key: 'queue', path: '/queue' },
  { key: 'production', path: '/production' },
  { key: 'execution', path: '/execution-center', need: 'tasks.read' },
  { key: 'controlTower', path: '/control-tower', need: 'tasks.read' },
  { key: 'scheduling', path: '/scheduling', need: 'scheduling.read' },
{ key: 'productionPlanning', path: '/production-planning', need: 'scheduling.read' },
  { key: 'workforce', path: '/workforce', need: 'workforce.read' },
  { key: 'cadcam', path: '/cadcam' },
  { key: 'workflow', path: '/workflow', need: 'tasks.read' },
  { key: 'workflows', path: '/workflows', need: 'workflow.read' },
  { key: 'tasks', path: '/tasks', need: 'tasks.read' },
  { key: 'orgStructure', path: '/org-structure', need: 'org.structure.read' },
  { key: 'copilot', path: '/copilot', need: 'ai.read' },
  { key: 'intake', path: '/intake', need: 'cases.read' },
  { key: 'prescriptions', path: '/prescriptions', need: 'catalog.manage' },
  { key: 'studio', path: '/studio' },
  { key: 'documents', path: '/documents', need: 'assets.read' },
  { key: 'forecasting', path: '/forecasting', need: 'tasks.read' },
  { key: 'finance', path: '/finance' },
  { key: 'costing', path: '/costing', need: 'costing.read' },
  { key: 'commercial', path: '/commercial', need: 'pricing.read' },
  { key: 'inventory', path: '/inventory-center' },
  { key: 'quality', path: '/quality' },
  { key: 'qualityPlans', path: '/quality-plans', need: 'quality.read' },
  { key: 'qualityIntelligence', path: '/quality-intelligence', need: 'quality.read' },
  { key: 'capa', path: '/capa', need: 'capa.read' },
  { key: 'knowledgeAssistant', path: '/knowledge-assistant', need: 'knowledge.read' },
  { key: 'automations', path: '/automations', need: 'automation.read' },
  { key: 'members', path: '/members', need: 'users.read' },
];

const LANDING_BY_KEY = new Map(LANDING_OPTIONS.map((o) => [o.key, o]));

/** Detail path for a favorite record (mirrors the palette's per-entity links). */
export function recordPath(orgId: string, type: FavoriteRecordType, id: string): string {
  return type === 'case' ? `/org/${orgId}/cases/${id}` : `/org/${orgId}/clinics/${id}`;
}

/** Pinned module keys (max 6). Unknown keys are NOT filtered here — renderers
 * resolve against live `dests` and drop stale entries, so removed modules
 * vanish instead of breaking. Malformed storage yields []. */
export function readPinnedKeys(): NavLabelKey[] {
  try {
    const raw = readPref('navPins');
    if (!raw) return [];
    const parsed: unknown = JSON.parse(raw);
    if (!Array.isArray(parsed)) return [];
    return parsed.filter((k): k is NavLabelKey => typeof k === 'string' && k.length > 0).slice(0, 6);
  } catch {
    return [];
  }
}

/** Validated landing path suffix for a stored key, or null (→ workspace home). */
export function landingPath(key: string | null): string | null {
  if (!key) return null;
  const found = LANDING_BY_KEY.get(key as NavLabelKey);
  return found ? found.path : null;
}

/** In-org relative path for any nav key. Mirrors the `dests` table in
 * layout.tsx (`base` + suffix); the two camelCase keys map to kebab slugs.
 * Unknown keys return null — callers must fall back, never guess a route. */
export function destPath(key: string | null): string | null {
  if (key === 'home') return '';
  if (key === 'priceLists') return '/price-lists';
  if (key === 'qualityCenter') return '/quality-center';
  if (key === 'qualityPlans') return '/quality-plans';
  if (key === 'qualityIntelligence') return '/quality-intelligence';
  if (key === 'capa') return '/capa';
  if (key === 'costing') return '/costing';
  if (key === 'knowledgeAssistant') return '/knowledge-assistant';
  if (key === 'equipment') return '/equipment-center';
  if (key === 'inventory') return '/inventory-center';
  if (key === 'execution') return '/execution-center';
  if (key === 'customers') return '/customer-accounts';
  if (key === 'controlTower') return '/control-tower';
  if (key === 'orgStructure') return '/org-structure';
  const known: NavLabelKey[] = [
    'work', 'overview', 'members', 'roles', 'invitations', 'branches',
    'audit', 'records', 'ops', 'release', 'studio', 'clinics', 'catalog',
    'cases', 'queue', 'production', 'execution', 'controlTower', 'scheduling', 'cadcam', 'copilot', 'intake', 'workflow', 'workflows', 'tasks', 'documents', 'forecasting', 'quality', 'qualityPlans', 'qualityIntelligence', 'capa', 'desk', 'notifications',
    'shipments', 'inventory', 'procurement', 'finance', 'reports', 'commercial', 'priceLists', 'branding',
    'exceptions', 'imports', 'assets', 'equipment', 'knowledge', 'automations',
    'integrations', 'partners', 'subscription', 'analytics', 'enterprise',
    'academy', 'account', 'orgStructure', 'prescriptions', 'workforce', 'costing',
  ];
  return (known as string[]).includes(key ?? '') ? `/${key}` : null;
}

export function readLanding(): NavLabelKey | null {
  try {
    const raw = readPref('navLanding');
    return raw && LANDING_BY_KEY.has(raw as NavLabelKey) ? (raw as NavLabelKey) : null;
  } catch {
    return null;
  }
}

/** Persisted sidebar group expansion (device/account-scoped pref, module ids
 * only). Returns null when absent/invalid → caller treats as all-open so the
 * active route can never hide. Unknown ids are dropped, never repaired. */
export function readNavGroups(validIds: string[]): string[] | null {
  try {
    const raw = readPref('navGroups');
    if (!raw) return null;
    const parsed: unknown = JSON.parse(raw);
    if (!Array.isArray(parsed)) return null;
    return parsed.filter((g): g is string => typeof g === 'string' && validIds.includes(g));
  } catch {
    return null;
  }
}

/** Persist sidebar group expansion. Failures (private mode) are ignored —
 * the in-memory state still works for the session. */
export function writeNavGroups(ids: string[]): void {
  try {
    writePref('navGroups', JSON.stringify(ids));
  } catch {
    /* ignore */
  }
}

export interface RecentEntry {
  org: string;
  key: NavLabelKey;
  at: number;
}

const RECENT_CAP = 8;

const ALL_NAV_KEYS: NavLabelKey[] = [
  'home', 'work', 'overview', 'members', 'roles', 'invitations', 'branches',
  'audit', 'records', 'ops', 'release', 'studio', 'clinics', 'customers', 'catalog',
  'priceLists', 'commercial', 'cases', 'queue', 'production', 'execution', 'controlTower', 'scheduling', 'cadcam', 'quality', 'qualityCenter', 'qualityPlans', 'qualityIntelligence', 'capa',
  'desk', 'notifications', 'shipments', 'inventory', 'procurement', 'finance',
  'reports', 'exceptions', 'imports', 'assets', 'equipment', 'knowledge',
  'knowledgeAssistant', 'automations', 'integrations', 'partners', 'subscription', 'analytics', 'enterprise',
  'academy', 'account', 'copilot', 'intake', 'workflow', 'workflows', 'tasks', 'documents', 'forecasting', 'branding',
  'orgStructure', 'workforce',
];

function knownKeys(): Set<string> {
  return new Set<string>(ALL_NAV_KEYS);
}

export function readRecents(orgId: string | null | undefined): RecentEntry[] {
  try {
    const raw = readPref('navRecent');
    if (!raw) return [];
    const parsed: unknown = JSON.parse(raw);
    if (!Array.isArray(parsed)) return [];
    const known = knownKeys();
    const out: RecentEntry[] = [];
    for (const e of parsed) {
      if (
        typeof e === 'object' && e !== null &&
        typeof (e as RecentEntry).org === 'string' &&
        typeof (e as RecentEntry).key === 'string' &&
        known.has((e as RecentEntry).key) &&
        typeof (e as RecentEntry).at === 'number' &&
        (orgId == null || (e as RecentEntry).org === orgId) &&
        !out.some((o) => o.key === (e as RecentEntry).key)
      ) {
        out.push(e as RecentEntry);
        if (out.length >= RECENT_CAP) break;
      }
    }
    return out.sort((a, b) => b.at - a.at);
  } catch {
    return [];
  }
}

/** Record a module visit. Route keys only (never record ids); org-scoped so a
 * context switch never leaks the previous organization's trail. Malformed
 * stored data is dropped, never repaired into a different destination. */
export function recordRecent(orgId: string, key: string): void {
  try {
    if (!knownKeys().has(key)) return;
    const raw = readPref('navRecent');
    let all: RecentEntry[] = [];
    if (raw) {
      try {
        const parsed: unknown = JSON.parse(raw);
        if (Array.isArray(parsed)) {
          all = (parsed as RecentEntry[]).filter(
            (e) => typeof e?.org === 'string' && typeof e?.key === 'string' && typeof e?.at === 'number',
          );
        }
      } catch {
        all = [];
      }
    }
    const now = Date.now();
    all = [{ org: orgId, key: key as NavLabelKey, at: now }, ...all.filter((e) => !(e.org === orgId && e.key === key))];
    // Bound total storage across orgs: keep newest 24 rows; per-org reads cap at 8.
    all.sort((a, b) => b.at - a.at);
    writePref('navRecent', JSON.stringify(all.slice(0, 24)));
  } catch {
    /* private mode: recents simply don't persist */
  }
}

/** Favorite records (Wave E). User-saved shortcuts to business records:
 * org-scoped, type allowlist, user-authored titles only (never server data),
 * so a stale label can never leak anything the viewer couldn't already see —
 * opening always goes through the page, which enforces auth (honest 404/403).
 * Type-level visibility is enforced by renderers via effective permissions. */
export type FavoriteRecordType = 'case' | 'clinic';

export interface FavoriteRecord {
  org: string;
  type: FavoriteRecordType;
  id: string;
  title: string;
  at: number;
}

const FAV_CAP = 12;

function readFavRaw(): unknown[] {
  try {
    const raw = readPref('navFavorites');
    if (!raw) return [];
    const parsed: unknown = JSON.parse(raw);
    return Array.isArray(parsed) ? parsed : [];
  } catch {
    return [];
  }
}

function asFav(e: unknown): FavoriteRecord | null {
  if (typeof e !== 'object' || e === null) return null;
  const r = e as Record<string, unknown>;
  if (typeof r.org !== 'string' || typeof r.id !== 'string' || typeof r.at !== 'number') return null;
  if (r.type !== 'case' && r.type !== 'clinic') return null;
  if (typeof r.title !== 'string' || r.title.length === 0) return null;
  return { org: r.org, type: r.type, id: r.id, title: r.title.slice(0, 120), at: r.at };
}

export function readFavorites(orgId: string | null | undefined): FavoriteRecord[] {
  const out: FavoriteRecord[] = [];
  for (const e of readFavRaw()) {
    const f = asFav(e);
    if (!f) continue;
    if (orgId != null && f.org !== orgId) continue;
    if (out.some((o) => o.type === f.type && o.id === f.id)) continue;
    out.push(f);
    if (out.length >= FAV_CAP) break;
  }
  return out.sort((a, b) => b.at - a.at);
}

export function isFavorite(orgId: string, type: FavoriteRecordType, id: string): boolean {
  return readFavorites(orgId).some((f) => f.type === type && f.id === id);
}

/** Toggle-and-report: returns true when the record is now a favorite. */
export function toggleFavorite(orgId: string, type: FavoriteRecordType, id: string, title: string): boolean {
  try {
    if (type !== 'case' && type !== 'clinic') return false;
    if (typeof id !== 'string' || id.length === 0 || typeof title !== 'string' || title.length === 0) return false;
    const all = readFavRaw().map(asFav).filter((f): f is FavoriteRecord => f !== null);
    const ix = all.findIndex((f) => f.org === orgId && f.type === type && f.id === id);
    let added: boolean;
    if (ix >= 0) {
      all.splice(ix, 1);
      added = false;
    } else {
      all.unshift({ org: orgId, type, id, title: title.slice(0, 120), at: Date.now() });
      added = true;
    }
    writePref('navFavorites', JSON.stringify(all.slice(0, 48)));
    return added;
  } catch {
    return false;
  }
}

export function removeFavorite(orgId: string, type: FavoriteRecordType, id: string): void {
  try {
    const all = readFavRaw().map(asFav).filter((f): f is FavoriteRecord => f !== null);
    writePref(
      'navFavorites',
      JSON.stringify(all.filter((f) => !(f.org === orgId && f.type === type && f.id === id))),
    );
  } catch {
    /* ignore */
  }
}

export function clearRecents(orgId?: string | null): void {
  try {
    if (orgId == null) {
      writePref('navRecent', '[]');
      return;
    }
    const raw = readPref('navRecent');
    if (!raw) return;
    const parsed: unknown = JSON.parse(raw);
    if (!Array.isArray(parsed)) {
      writePref('navRecent', '[]');
      return;
    }
    writePref('navRecent', JSON.stringify((parsed as RecentEntry[]).filter((e) => e?.org !== orgId)));
  } catch {
    /* ignore */
  }
}
