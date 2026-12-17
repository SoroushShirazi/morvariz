// Language + direction + locale: fa/ar are RTL, en/de/ru are LTR. Locale (for Intl date/number
// formatting) and direction are derived from the language but kept as separate values so content
// direction is never confused with UI direction. dir/lang applied to <html>; persisted across
// reloads in localStorage; unknown stored values fall back to Persian (product default).

import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import type { ReactNode } from 'react';
import { strings, type Dict, type Lang } from './strings';

export type { Lang };
export const LANGS: readonly Lang[] = ['fa', 'en', 'ar', 'de', 'ru'];

/** Native names — identical in every language, never translated. */
export const LANG_NAMES: Record<Lang, string> = {
  fa: 'فارسی',
  en: 'English',
  ar: 'العربية',
  de: 'Deutsch',
  ru: 'Русский',
};

const RTL: ReadonlySet<Lang> = new Set(['fa', 'ar']);

/** BCP-47 locales for Intl formatting. Storage stays UTC/ISO; only display is localized. */
export const LOCALES: Record<Lang, string> = {
  fa: 'fa-IR',
  en: 'en-US',
  ar: 'ar-SA',
  de: 'de-DE',
  ru: 'ru-RU',
};

export function isLang(value: unknown): value is Lang {
  return value === 'fa' || value === 'en' || value === 'ar' || value === 'de' || value === 'ru';
}

export function dirOf(lang: Lang): 'rtl' | 'ltr' {
  return RTL.has(lang) ? 'rtl' : 'ltr';
}

export function localeOf(lang: Lang): string {
  return LOCALES[lang];
}

/** Minimal {name} template substitution — avoids word-order bugs from string concatenation. */
export function tx(template: string, vars: Record<string, string | number>): string {
  let out = template;
  for (const [key, value] of Object.entries(vars)) {
    out = out.split(`{${key}}`).join(String(value));
  }
  return out;
}

/**
 * Centralized locale registry (MP06 §2). One source of truth for direction,
 * Intl locale, business calendar policy, and digit policy. Business rule:
 * fa renders the Jalali calendar, ar renders Gregorian (business dates —
 * never Hijri unless a product requirement says so), en/de/ru Gregorian.
 * Stored values are never transformed; only display formatting uses this.
 */
export interface LocaleMeta {
  lang: Lang;
  /** BCP-47 base for Intl. */
  locale: string;
  dir: 'rtl' | 'ltr';
  /** BCP-47 calendar extension value applied for date display. */
  calendar: 'persian' | 'gregory';
  nativeName: string;
}

export const LOCALE_REGISTRY: Record<Lang, LocaleMeta> = {
  fa: { lang: 'fa', locale: 'fa-IR', dir: 'rtl', calendar: 'persian', nativeName: 'فارسی' },
  en: { lang: 'en', locale: 'en-US', dir: 'ltr', calendar: 'gregory', nativeName: 'English' },
  ar: { lang: 'ar', locale: 'ar-SA', dir: 'rtl', calendar: 'gregory', nativeName: 'العربية' },
  de: { lang: 'de', locale: 'de-DE', dir: 'ltr', calendar: 'gregory', nativeName: 'Deutsch' },
  ru: { lang: 'ru', locale: 'ru-RU', dir: 'ltr', calendar: 'gregory', nativeName: 'Русский' },
};

/** Locale tag for Intl date formatting, with the business calendar pinned. */
export function dateLocaleOf(lang: Lang): string {
  const meta = LOCALE_REGISTRY[lang];
  return `${meta.locale}-u-ca-${meta.calendar}`;
}

/**
 * Terminology lookup for stable backend enum values (MP06 §7). Display labels
 * are localized; stored codes are never translated. Falls back to the raw
 * code so unknown values render honestly instead of blank.
 */
export function tmLabel(t: Dict, value: string): string {
  return (t[`tm_${value}` as keyof Dict] as string | undefined) ?? value;
}

interface LangContextValue {
  lang: Lang;
  dir: 'rtl' | 'ltr';
  locale: string;
  t: Dict;
  setLang: (lang: Lang) => void;
}

import { readPref, usePrefsUser, writePref } from '../theme/prefs';

const LangContext = createContext<LangContextValue | null>(null);

function readLang(): Lang {
  const stored = readPref('lang');
  return isLang(stored) ? stored : 'fa';
}

export function LangProvider({ children }: { children: ReactNode }) {
  const [lang, setLangState] = useState<Lang>(readLang);

  const setLang = useCallback((value: Lang) => {
    writePref('lang', value);
    setLangState(value);
  }, []);

  // Phase 62: re-resolve when the account changes (login/logout/restore).
  usePrefsUser(useCallback(() => setLangState(readLang()), []));

  useEffect(() => {
    document.documentElement.lang = lang;
    document.documentElement.dir = dirOf(lang);
    writePref('lang', lang);
  }, [lang ]);

  const value = useMemo(
    () => ({ lang, dir: dirOf(lang), locale: localeOf(lang), t: strings[lang], setLang }),
    [lang, setLang],
  );
  return <LangContext.Provider value={value}>{children}</LangContext.Provider>;
}

export function useLang(): LangContextValue {
  const ctx = useContext(LangContext);
  if (!ctx) throw new Error('useLang must be used inside LangProvider');
  return ctx;
}
