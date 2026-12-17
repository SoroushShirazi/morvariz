// Batch72 T6: device-local saved filter sets for Cases/Desk/Finance.
// Server-persisted views already exist for the task queue (M38); these are the
// lightweight counterpart for pages whose filters live only in the URL. Storage
// is per-device localStorage, namespaced per account exactly like display prefs
// (prefsUserSuffix — one account's views never leak into another's). Applying a
// view only rewrites local filter state + URL; listing endpoints re-run with
// the same permission gates as manual filtering.

import { useEffect, useRef, useState } from 'react';
import { prefsUserSuffix } from '../theme/prefs';
import { useLang } from '../i18n/lang';
import { Field, SecondaryButton, Select, TextInput } from './ui';

export type FilterSnapshot = Record<string, string>;

interface StoredView {
  name: string;
  params: FilterSnapshot;
}

const MAX_VIEWS = 20;
const MAX_NAME = 60;

/** Value equality for snapshots: a saved view from an older build may predate a
 * filter key, so a missing key compares as its empty value. */
function sameFilters(a: FilterSnapshot, b: FilterSnapshot): boolean {
  const keys = new Set([...Object.keys(a), ...Object.keys(b)]);
  for (const key of keys) {
    if ((a[key] ?? '') !== (b[key] ?? '')) return false;
  }
  return true;
}

/** URL keys owned by each FilterViews scope (used to detect a pristine URL
 * before applying a saved default view — never overwrites explicit filters). */
const SCOPE_KEYS: Record<string, string[]> = {
  cases: ['q', 'status', 'priority', 'clinicId', 'assignedTo', 'due', 'sort', 'includeClosed', 'page', 'size'],
  desk: ['q', 'status', 'category', 'priority', 'owner', 'overdueOnly'],
  finance: ['invClinic', 'invStatus', 'invPage', 'invSize'],
  equipment: ['eqq', 'eqstatus', 'eqloc'],
  notifications: ['read', 'category', 'from', 'to', 'size', 'page', 'open'],
};

function defaultKey(scope: string): string {
  const sub = prefsUserSuffix();
  return sub ? `dl.views:${sub}:${scope}:default` : `dl.views:${scope}:default`;
}

function readDefault(scope: string): string {
  try {
    return localStorage.getItem(defaultKey(scope)) ?? '';
  } catch {
    return '';
  }
}

function writeDefault(scope: string, name: string): void {
  try {
    if (name) localStorage.setItem(defaultKey(scope), name);
    else localStorage.removeItem(defaultKey(scope));
  } catch {
    /* ignore */
  }
}

function storageKey(scope: string): string {
  const sub = prefsUserSuffix();
  return sub ? `dl.views:${sub}:${scope}` : `dl.views:${scope}`;
}

function readViews(scope: string): StoredView[] {
  try {
    const raw = localStorage.getItem(storageKey(scope));
    if (!raw) return [];
    const parsed: unknown = JSON.parse(raw);
    if (!Array.isArray(parsed)) return [];
    return parsed
      .filter((v): v is StoredView =>
        typeof v === 'object' && v !== null &&
        typeof (v as StoredView).name === 'string' &&
        typeof (v as StoredView).params === 'object' &&
        (v as StoredView).params !== null)
      .slice(0, MAX_VIEWS);
  } catch {
    return [];
  }
}

function writeViews(scope: string, views: StoredView[]): void {
  try {
    localStorage.setItem(storageKey(scope), JSON.stringify(views.slice(0, MAX_VIEWS)));
  } catch {
    /* private-mode quota: views simply don't persist */
  }
}

export function FilterViews({ scope, current, onApply }: {
  scope: 'cases' | 'desk' | 'finance' | 'equipment' | 'notifications';
  current: () => FilterSnapshot;
  onApply: (params: FilterSnapshot) => void;
}) {
  const { t } = useLang();
  const [views, setViews] = useState<StoredView[]>(() => readViews(scope));
  const [active, setActive] = useState('');
  const [name, setName] = useState('');
  const [def, setDef] = useState(() => readDefault(scope));

  // The filters that belong to the currently selected view. Any later change to
  // the live filters means the view no longer describes the screen, so the
  // selection must not keep claiming it does.
  const appliedFilters = useRef<FilterSnapshot | null>(null);
  const snapshot = current();
  const seenFilters = useRef<FilterSnapshot>(snapshot);

  useEffect(() => {
    if (sameFilters(seenFilters.current, snapshot)) return;
    seenFilters.current = snapshot;
    // Applying a saved view rewrites exactly its params; that change is not an edit.
    if (appliedFilters.current && sameFilters(appliedFilters.current, snapshot)) return;
    if (active) {
      appliedFilters.current = null;
      setActive('');
    }
  }, [snapshot, active]);

  // Default view: applied once on mount when the URL carries no filter keys
  // for this scope, so an explicit shared/bookmarked URL always wins.
  useEffect(() => {
    const params = new URLSearchParams(window.location.search);
    const keys = SCOPE_KEYS[scope] ?? [];
    const pristine = keys.every((k) => !params.get(k));
    if (pristine) {
      const dflt = readDefault(scope);
      if (dflt) {
        const found = readViews(scope).find((v) => v.name === dflt);
        if (found) {
          appliedFilters.current = found.params;
          setActive(dflt);
          onApply(found.params);
        }
      }
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  function save() {
    const clean = name.trim().slice(0, MAX_NAME);
    if (!clean) return;
    const params = current();
    const next = [...readViews(scope).filter((v) => v.name !== clean), { name: clean, params }];
    writeViews(scope, next);
    setViews(next);
    appliedFilters.current = params;
    setActive(clean);
    setName('');
  }

  function remove() {
    if (!active) return;
    const next = readViews(scope).filter((v) => v.name !== active);
    writeViews(scope, next);
    if (def === active) {
      writeDefault(scope, '');
      setDef('');
    }
    setViews(next);
    appliedFilters.current = null;
    setActive('');
  }

  return (
    <div className="flex flex-wrap items-end gap-2">
      <div className="min-w-0 w-full sm:w-auto sm:flex-1">
        <Field label={t.localViews}>
          <Select
            value={active}
            aria-label={t.localViews}
            onChange={(e) => {
              const found = readViews(scope).find((v) => v.name === e.target.value);
              appliedFilters.current = e.target.value ? (found?.params ?? null) : null;
              setActive(e.target.value);
              if (found) onApply(found.params);
            }}
          >
            <option value="">{views.length === 0 ? t.noSavedViews : '—'}</option>
            {views.map((v) => (
              <option key={v.name} value={v.name}>{v.name}</option>
            ))}
          </Select>
        </Field>
      </div>
      <div className="min-w-0 w-full sm:w-auto sm:flex-1">
        <Field label={t.saveCurrentView}>
          <TextInput
            value={name}
            maxLength={MAX_NAME}
            onChange={(e) => setName(e.target.value)}
            aria-label={t.saveCurrentView}
          />
        </Field>
      </div>
      <SecondaryButton type="button" disabled={!name.trim()} onClick={save} className="w-full min-w-0 max-w-full sm:w-auto">
        {t.saveCurrentView}
      </SecondaryButton>
      {active ? (
        <>
          <SecondaryButton type="button" onClick={remove} className="w-full min-w-0 max-w-full sm:w-auto">
            {t.deleteView}
          </SecondaryButton>
          <SecondaryButton
            type="button"
            onClick={() => {
              const next = def === active ? '' : active;
              writeDefault(scope, next);
              setDef(next);
            }}
            aria-pressed={def === active}
            className="w-full min-w-0 max-w-full sm:w-auto"
          >
            {def === active ? t.wsIsDefault : t.wsSetDefault}
          </SecondaryButton>
        </>
      ) : null}
    </div>
  );
}
