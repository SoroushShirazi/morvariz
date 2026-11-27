// G49 display prefs: per-device font scale + display timezone. Persisted in
// localStorage (dl.font / dl.tz, same convention as dl.theme / dl.lang);
// font scale is applied as [data-font] on <html>, timezone re-renders through
// context so every formatted date follows it. Notification prefs are NOT here:
// no notification system exists, and a toggle for one would be fake.

import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import { readPref, usePrefsUser, writePref } from './prefs';
import type { ReactNode } from 'react';

export type FontScale = 'standard' | 'large' | 'xl';

export const TIME_ZONES = ['system', 'UTC', 'Asia/Tehran', 'Asia/Dubai', 'Europe/Berlin', 'America/New_York'] as const;
export type TimeZonePref = (typeof TIME_ZONES)[number];

export type Density = 'comfortable' | 'standard' | 'compact';
export const DENSITIES: readonly Density[] = ['comfortable', 'standard', 'compact'];

/** Short sidebar labels (IANA names stay the values). Short on purpose: the
 * sidebar select is narrow, and full zone names collide with substring
 * matchers elsewhere (e.g. 'Europe/Berlin' contains 'EUR'). */
export const TIME_ZONE_LABELS: Record<TimeZonePref, string> = {
  system: '',
  UTC: 'UTC',
  'Asia/Tehran': 'Tehran',
  'Asia/Dubai': 'Dubai',
  'Europe/Berlin': 'Berlin',
  'America/New_York': 'New York',
};

interface DisplayPrefsValue {
  font: FontScale;
  timeZone: TimeZonePref;
  setFont: (font: FontScale) => void;
  setTimeZone: (tz: TimeZonePref) => void;
  density: Density;
  setDensity: (density: Density) => void;
  resetDensity: () => void;
}

const DisplayPrefsContext = createContext<DisplayPrefsValue | null>(null);

function readFont(): FontScale {
  const saved = readPref('font');
  return saved === 'large' || saved === 'xl' ? saved : 'standard';
}

function isValidZone(zone: string): boolean {
  try {
    new Intl.DateTimeFormat('en', { timeZone: zone });
    return true;
  } catch {
    return false;
  }
}

function readTimeZone(): TimeZonePref {
  const saved = readPref('tz');
  return saved !== null && (TIME_ZONES as readonly string[]).includes(saved) && isValidZone(saved)
    ? (saved as TimeZonePref)
    : 'system';
}

/** IANA name for formatting, or undefined for the device zone. */
export function displayTimeZoneName(pref: TimeZonePref): string | undefined {
  return pref === 'system' ? undefined : pref;
}

/** Stored preference read without context (for pure format helpers). */
export function storedTimeZoneName(): string | undefined {
  try {
    const saved = readPref('tz');
    if (saved === null || saved === 'system') return undefined;
    new Intl.DateTimeFormat('en', { timeZone: saved });
    return saved;
  } catch {
    return undefined;
  }
}

function readDensity(): Density {
  const saved = readPref('density');
  return (DENSITIES as readonly string[]).includes(saved ?? '') ? (saved as Density) : 'standard';
}

export function DisplayPrefsProvider({ children }: { children: ReactNode }) {
  const [font, setFontState] = useState<FontScale>(readFont);
  const [timeZone, setTimeZoneState] = useState<TimeZonePref>(readTimeZone);
  const [density, setDensityState] = useState<Density>(readDensity);

  // Phase 62: re-resolve when the account changes (login/logout/restore).
  usePrefsUser(useCallback(() => {
    setFontState(readFont());
    setTimeZoneState(readTimeZone());
    setDensityState(readDensity());
  }, []));

  useEffect(() => {
    if (font === 'standard') document.documentElement.removeAttribute('data-font');
    else document.documentElement.dataset.font = font;
    writePref('font', font);
  }, [font]);

  useEffect(() => {
    writePref('tz', timeZone);
  }, [timeZone]);

  useEffect(() => {
    document.documentElement.dataset.density = density;
    writePref('density', density);
  }, [density ]);

  const setFont = useCallback((value: FontScale) => {
    // Persist synchronously: renders triggered by the state update below read
    // the stored value (format helpers), and effects run only after render.
    writePref('font', value);
    setFontState(value);
  }, []);
  const setTimeZone = useCallback((value: TimeZonePref) => {
    writePref('tz', value);
    setTimeZoneState(value);
  }, []);
  const setDensity = useCallback((value: Density) => {
    writePref('density', value);
    setDensityState(value);
  }, []);
  const resetDensity = useCallback(() => {
    setDensityState('standard');
    writePref('density', 'standard');
  }, []);
  const value = useMemo(() => ({ font, timeZone, setFont, setTimeZone, density, setDensity, resetDensity }),
    [font, timeZone, setFont, setTimeZone, density, setDensity, resetDensity]);
  return <DisplayPrefsContext.Provider value={value}>{children}</DisplayPrefsContext.Provider>;
}

export function useDisplayPrefs(): DisplayPrefsValue {
  const ctx = useContext(DisplayPrefsContext);
  if (!ctx) throw new Error('useDisplayPrefs must be used inside DisplayPrefsProvider');
  return ctx;
}
