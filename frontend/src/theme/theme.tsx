// Theme: light Workspace (default) · dark Precision Studio · sepia Paper
// Archive · system (OS preference). Persisted in localStorage; applied as
// [data-theme] on <html> before paint where possible.

import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState } from 'react';
import type { ReactNode } from 'react';

import { readPref, usePrefsUser, writePref } from './prefs';

export type Theme = 'light' | 'dark' | 'sepia' | 'system';

export type Accent = 'blue' | 'teal' | 'violet' | 'graphite' | 'rose';
export const ACCENTS: readonly Accent[] = ['blue', 'teal', 'violet', 'graphite', 'rose'];

interface ThemeContextValue {
  theme: Theme;
  resolved: 'light' | 'dark' | 'sepia';
  setTheme: (theme: Theme) => void;
  accent: Accent;
  setAccent: (accent: Accent) => void;
  resetAppearance: () => void;
}

const ThemeContext = createContext<ThemeContextValue | null>(null);

function resolve(theme: Theme): 'light' | 'dark' | 'sepia' {
  if (theme !== 'system') return theme;
  return window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
}

function readTheme(): Theme {
  const saved = readPref('theme');
  return saved === 'dark' || saved === 'light' || saved === 'sepia' || saved === 'system' ? saved : 'light';
}

function readAccent(): Accent {
  const saved = readPref('accent');
  return (ACCENTS as readonly string[]).includes(saved ?? '') ? (saved as Accent) : 'blue';
}

/** Day/night crossfade: wrap explicit user switches in a view transition
 *  when the engine offers one; boot, OS-driven and reduced-motion changes
 *  swap instantly (no half-faded first paint, no vestibular surprise).
 *  A superseded transition rejects its promises with AbortError — benign
 *  (the newer frame won), so observe and swallow them instead of leaking
 *  unhandled rejections into the console. */
function withThemeTransition(apply: () => void): void {
  if (
    typeof window !== 'undefined' &&
    !window.matchMedia('(prefers-reduced-motion: reduce)').matches &&
    typeof document !== 'undefined' &&
    typeof (document as Document & { startViewTransition?: (fn: () => void) => unknown }).startViewTransition === 'function'
  ) {
    try {
      const vt = (document as Document & { startViewTransition: (fn: () => void) => { finished?: Promise<unknown>; ready?: Promise<unknown>; updateCallbackDone?: Promise<unknown> } }).startViewTransition(apply) as { finished?: Promise<unknown>; ready?: Promise<unknown>; updateCallbackDone?: Promise<unknown> };
      vt.updateCallbackDone?.catch(() => {});
      vt.ready?.catch(() => {});
      vt.finished?.catch(() => {});
      return;
    } catch {
      /* fall through to the instant swap */
    }
  }
  apply();
}

export function ThemeProvider({ children }: { children: ReactNode }) {
  const [theme, setThemeState] = useState<Theme>(readTheme);
  const [resolved, setResolved] = useState<'light' | 'dark' | 'sepia'>(() => resolve(theme));
  const [accent, setAccentState] = useState<Accent>(readAccent);

  // Phase 62: re-resolve when the account changes (login/logout/restore).
  usePrefsUser(useCallback(() => {
    setThemeState(readTheme());
    setAccentState(readAccent());
  }, []));

  // Mount transitions are skipped: the pre-paint script already set the
  // persisted theme, so the first effect run must apply directly instead of
  // crossfading from an identical snapshot (and StrictMode's double-invoke
  // must never start two competing transitions).
  const transitionArmed = useRef(false);
  useEffect(() => {
    transitionArmed.current = true;
  }, []);

  useEffect(() => {
    const next = resolve(theme);
    setResolved(next);
    // The visible swap is the dataset write (CSS vars flip instantly);
    // wrapping it crossfades old→new snapshots instead of flashing.
    if (transitionArmed.current) {
      withThemeTransition(() => {
        document.documentElement.dataset.theme = next;
      });
    } else {
      document.documentElement.dataset.theme = next;
    }
    writePref('theme', theme);
  }, [theme]);

  useEffect(() => {
    const next = accent;
    if (transitionArmed.current) {
      withThemeTransition(() => {
        document.documentElement.dataset.accent = next;
      });
    } else {
      document.documentElement.dataset.accent = next;
    }
    writePref('accent', accent);
  }, [accent ]);

  useEffect(() => {
    if (theme !== 'system') return;
    const query = window.matchMedia('(prefers-color-scheme: dark)');
    const onChange = () => {
      const next = query.matches ? 'dark' : 'light';
      setResolved(next);
      document.documentElement.dataset.theme = next;
    };
    query.addEventListener('change', onChange);
    return () => query.removeEventListener('change', onChange);
  }, [theme]);

  const setTheme = useCallback((value: Theme) => {
    writePref('theme', value);
    setThemeState(value);
  }, []);
  const setAccent = useCallback((value: Accent) => {
    writePref('accent', value);
    setAccentState(value);
  }, []);
  const resetAppearance = useCallback(() => {
    setThemeState('light');
    writePref('theme', 'light');
    setAccentState('blue');
    writePref('accent', 'blue');
  }, []);
  const value = useMemo(() => ({ theme, resolved, setTheme, accent, setAccent, resetAppearance }),
    [theme, resolved, setTheme, accent, setAccent, resetAppearance]);
  return <ThemeContext.Provider value={value}>{children}</ThemeContext.Provider>;
}

export function useTheme(): ThemeContextValue {
  const ctx = useContext(ThemeContext);
  if (!ctx) throw new Error('useTheme must be used inside ThemeProvider');
  return ctx;
}
