// MP04: dashboard widget registry + layout persistence. Frontend-only personalization
// over the existing Home dashboard sections (no backend, no migration). Layouts are
// user-scoped device prefs (same mechanism as workbench hidden sections): only
// widget IDs + version are stored, never business data or permissions. Renderers
// filter against live availability (restricted flag + can(perm)), so revoked access
// degrades to hidden widgets instead of leaking data. Unknown/obsolete IDs are
// dropped, never repaired into a different widget.
import { readPref, writePref } from '../theme/prefs';

export type DashboardWidgetId =
  | 'setup'
  | 'shortcuts'
  | 'quickActions'
  | 'kpis'
  | 'workloadMix'
  | 'attention'
  | 'quality'
  | 'operations'
  | 'analytics'
  | 'teamWorkload'
  | 'deliveries'
  | 'blocked'
  | 'awaiting'
  | 'activity'
  | 'commercial';

export interface DashboardWidgetDef {
  id: DashboardWidgetId;
  /** Hide when the dashboard is in restricted (technician) mode. */
  hideWhenRestricted: boolean;
  /** Optional permission gate evaluated via Home's can(). */
  need?: string;
}

// Default order follows the dashboard reading hierarchy (mobile-first):
// onboarding first for new workspaces, then what needs attention now, then
// operational status and history, with secondary shortcuts/quick actions last.
// Users can still reorder or hide any widget through the MP04 customizer.
export const DASHBOARD_WIDGETS: DashboardWidgetDef[] = [
  { id: 'setup', hideWhenRestricted: false },
  { id: 'attention', hideWhenRestricted: false },
  { id: 'workloadMix', hideWhenRestricted: false },
  { id: 'blocked', hideWhenRestricted: false },
  { id: 'awaiting', hideWhenRestricted: false },
  { id: 'deliveries', hideWhenRestricted: false },
  { id: 'operations', hideWhenRestricted: false },
  { id: 'kpis', hideWhenRestricted: true },
  { id: 'quality', hideWhenRestricted: true },
  { id: 'analytics', hideWhenRestricted: false },
  { id: 'teamWorkload', hideWhenRestricted: true },
  { id: 'activity', hideWhenRestricted: true },
  { id: 'commercial', hideWhenRestricted: true },
  { id: 'shortcuts', hideWhenRestricted: false },
  { id: 'quickActions', hideWhenRestricted: false },
];

const KNOWN = new Set<string>(DASHBOARD_WIDGETS.map((w) => w.id));
export const DASHBOARD_LAYOUT_VERSION = 1;

/** Role-aware recommended order. Restricted (technician) keeps personal/operational
 * widgets; managers keep the full roster/commercial scope. */
export function defaultDashboardLayout(restricted: boolean): DashboardWidgetId[] {
  const all: DashboardWidgetId[] = DASHBOARD_WIDGETS.map((w) => w.id);
  if (!restricted) return all;
  return all.filter((id) => !DASHBOARD_WIDGETS.find((w) => w.id === id)?.hideWhenRestricted);
}

/** Validated stored layout (ordered IDs), or null when absent/invalid. Unknown IDs
 * are dropped; duplicates collapsed; empty result yields null (→ role default). */
export function readDashboardLayoutWithVersion(): { ids: DashboardWidgetId[]; v: number } | null {
  try {
    const raw = readPref('dashboard');
    if (!raw) return null;
    const parsed: unknown = JSON.parse(raw);
    if (!parsed || typeof parsed !== 'object') return null;
    const ids = (parsed as { ids?: unknown }).ids;
    if (!Array.isArray(ids)) return null;
    const vRaw = (parsed as { v?: unknown }).v;
    const v = typeof vRaw === 'number' ? vRaw : 0;
    const out: DashboardWidgetId[] = [];
    for (const id of ids) {
      if (typeof id === 'string' && KNOWN.has(id) && !out.includes(id as DashboardWidgetId)) {
        out.push(id as DashboardWidgetId);
        if (out.length >= DASHBOARD_WIDGETS.length) break;
      }
    }
    return out.length > 0 ? { ids: out, v } : null;
  } catch {
    return null;
  }
}

/** Validated stored layout IDs, or null when absent/invalid (→ role default). */
export function readDashboardLayout(): DashboardWidgetId[] | null {
  return readDashboardLayoutWithVersion()?.ids ?? null;
}

export function writeDashboardLayout(ids: DashboardWidgetId[]): void {
  try {
    writePref('dashboard', JSON.stringify({ v: DASHBOARD_LAYOUT_VERSION, ids }));
  } catch {
    /* private mode: layout simply doesn't persist */
  }
}

export function clearDashboardLayout(): void {
  try {
    writePref('dashboard', JSON.stringify({ v: DASHBOARD_LAYOUT_VERSION, ids: [] }));
  } catch {
    /* ignore */
  }
}
