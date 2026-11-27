// Phase 62: user-scoped device preferences. Display prefs live in localStorage
// (no backend), but the keys must not leak across accounts on a shared browser.
// The access token is a JWT whose `sub` is the stable user id (opaque GUID, not
// personal data); its payload is decoded locally ONLY to suffix storage keys —
// never for authorization. Anonymous sessions (no token) use the unscoped keys.
//
// Semantics: scoped value wins; unscoped is the live fallback (legacy keys and
// anonymous defaults keep working with no copy step). Writes go scoped whenever
// a token is present, so one account's choices can never leak into another's.
// Login/logout/restore/boot dispatch `dl:prefs-user`; providers re-resolve.

import { useEffect } from 'react';
import { getAccessToken } from '../api/client';

const BASES = ['theme', 'font', 'tz', 'lang', 'accent', 'density', 'workbench', 'navCollapsed', 'navPins', 'navGroups', 'navLanding', 'navRecent', 'navFavorites', 'dashboard', 'academy', 'workspace', 'toothNumbering'] as const;

function readToken(): string | null {
  try {
    return getAccessToken();
  } catch {
    return null;
  }
}

/** Opaque per-user suffix, or null when anonymous. Kept out of React state on
 * purpose: keys are resolved at each read/write so rotation never strands values. */
export function prefsUserSuffix(): string | null {
  const token = readToken();
  if (!token) return null;
  const parts = token.split('.');
  if (parts.length !== 3) return null;
  try {
    const payload = JSON.parse(atob(parts[1].replace(/-/g, '+').replace(/_/g, '/'))) as { sub?: unknown };
    return typeof payload.sub === 'string' && payload.sub.length > 0 ? payload.sub : null;
  } catch {
    return null;
  }
}

export function prefKey(base: (typeof BASES)[number]): string {
  const sub = prefsUserSuffix();
  return sub ? `dl.${base}:${sub}` : `dl.${base}`;
}

function readRaw(key: string): string | null {
  try {
    return localStorage.getItem(key);
  } catch {
    return null;
  }
}

export function notifyPrefsUserChanged(): void {
  try {
    window.dispatchEvent(new CustomEvent('dl:prefs-user'));
  } catch {
    /* ignore */
  }
}

/** Re-read the (possibly user-scoped) value whenever the account changes. */
export function usePrefsUser(apply: () => void): void {
  useEffect(() => {
    const onChange = () => apply();
    window.addEventListener('dl:prefs-user', onChange);
    return () => window.removeEventListener('dl:prefs-user', onChange);
  }, [apply]);
}

export function readPref(base: (typeof BASES)[number]): string | null {
  // Scoped (per-account) value wins; fall back to the unscoped device value so
  // legacy keys (and anonymous defaults) keep working until the account writes
  // its own. Writes always go scoped when a token is present, so accounts can
  // never leak into each other through the fallback.
  return readRaw(prefKey(base)) ?? readRaw(`dl.${base}`);
}

export function writePref(base: (typeof BASES)[number], value: string): void {
  try {
    localStorage.setItem(prefKey(base), value);
  } catch {
    /* ignore */
  }
}
