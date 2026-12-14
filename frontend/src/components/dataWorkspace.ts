// MP07 shared data-workspace foundation: stable column registry + per-workspace
// user-scoped persistence. Columns are identified by STABLE ids (never localized
// labels), so a language switch can never corrupt a saved layout. Unknown ids are
// dropped, mandatory columns can never be hidden, and brand-new registry columns
// are appended (version-gated) rather than silently dropped or duplicated.
// Business rules stay in the domain; this module owns only presentation config.
import { readPref, writePref } from '../theme/prefs';

export const WORKSPACE_LAYOUT_VERSION = 1;

export interface WorkspaceColumnDef {
  /** Stable identity across versions, locales, sessions. */
  id: string;
  /** i18n key for the localized header. */
  labelKey: string;
  /** Always rendered; cannot be hidden. */
  mandatory?: boolean;
  /** Default visibility when the user has no saved layout. */
  defaultVisible?: boolean;
}

export interface WorkspaceLayout {
  v: number;
  /** Ordered visible column ids. */
  columns: string[];
}

/** Resolve the effective ordered visible columns for a workspace. */
export function resolveColumns(
  defs: WorkspaceColumnDef[],
  stored: WorkspaceLayout | null,
): WorkspaceColumnDef[] {
  const mandatory = defs.filter((d) => d.mandatory);
  if (!stored || !Array.isArray(stored.columns)) {
    return defs.filter((d) => d.mandatory || d.defaultVisible !== false);
  }
  const ordered: WorkspaceColumnDef[] = [];
  for (const id of stored.columns) {
    const def = defs.find((d) => d.id === id);
    if (def && !ordered.some((o) => o.id === id)) ordered.push(def);
  }
  // Mandatory columns are always present even if an old layout hid them.
  for (const m of mandatory) {
    if (!ordered.some((o) => o.id === m.id)) ordered.push(m);
  }
  // Registry additions since the layout was saved are appended when the
  // stored version predates the current one — never for current layouts,
  // so an explicit user hide is never undone.
  if (stored.v < WORKSPACE_LAYOUT_VERSION) {
    for (const d of defs) {
      if (!ordered.some((o) => o.id === d.id) && (d.mandatory || d.defaultVisible !== false)) ordered.push(d);
    }
  }
  return ordered;
}

/** Validated stored layout or null (→ registry defaults). */
export function readWorkspaceLayout(workspaceId: string, defs: WorkspaceColumnDef[]): WorkspaceLayout | null {
  try {
    const raw = readPref('workspace');
    if (!raw) return null;
    const parsed: unknown = JSON.parse(raw);
    if (!parsed || typeof parsed !== 'object') return null;
    const entry = (parsed as Record<string, unknown>)[workspaceId];
    if (!entry || typeof entry !== 'object') return null;
    const e = entry as { v?: unknown; columns?: unknown };
    if (!Array.isArray(e.columns)) return null;
    const known = new Set(defs.map((d) => d.id));
    const columns = e.columns.filter((c): c is string => typeof c === 'string' && known.has(c));
    if (columns.length === 0) return null;
    return { v: typeof e.v === 'number' ? e.v : 0, columns };
  } catch {
    return null;
  }
}

export function writeWorkspaceLayout(workspaceId: string, layout: WorkspaceLayout): void {
  try {
    const raw = readPref('workspace');
    let all: Record<string, unknown> = {};
    if (raw) {
      try {
        const parsed: unknown = JSON.parse(raw);
        if (parsed && typeof parsed === 'object') all = parsed as Record<string, unknown>;
      } catch {
        all = {};
      }
    }
    // One map keyed by plain workspaceId; user scoping comes from the prefs
    // layer (per-account suffix), so workspaces never leak across accounts.
    all[workspaceId] = layout;
    writePref('workspace', JSON.stringify(all));
  } catch {
    /* private mode: layout simply doesn't persist */
  }
}

export function resetWorkspaceLayout(workspaceId: string): void {
  try {
    const raw = readPref('workspace');
    if (!raw) return;
    const parsed: unknown = JSON.parse(raw);
    if (!parsed || typeof parsed !== 'object') return;
    const all = parsed as Record<string, unknown>;
    delete all[workspaceId];
    writePref('workspace', JSON.stringify(all));
  } catch {
    /* ignore */
  }
}
