// Locale display formatting: storage is always UTC/ISO; only presentation is localized.
// Identifiers, codes, measured values and byte sizes deliberately stay Latin digits in LTR
// .tnum islands (parseable, bidi-safe) — only human dates/times and UI counts localize.
// G49: these read the stored display timezone directly. Components that render them
// must also subscribe to useDisplayPrefs() or they will not re-render on change.
// MP06: calendars are pinned by business policy (fa → Jalali, ar/en/de → Gregorian);
// time zone is separate from language and never alters stored instants.

import { dateLocaleOf, type Lang } from '../i18n/lang';
import { storedTimeZoneName } from '../theme/display';

function opts(extra?: Intl.DateTimeFormatOptions): Intl.DateTimeFormatOptions {
  return { timeZone: storedTimeZoneName(), ...extra };
}

export function formatDateTime(iso: string, lang: Lang): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  return new Intl.DateTimeFormat(dateLocaleOf(lang), opts({
    dateStyle: 'medium', timeStyle: 'short',
  })).format(date);
}

const DATE_ONLY_RE = /^\d{4}-\d{2}-\d{2}$/;

export function formatDate(iso: string, lang: Lang): string {
  // Date-only values are calendar facts (due dates, validity windows), not
  // instants: interpret them as UTC midnight and format in UTC so a western
  // display timezone never shifts them to the previous day.
  const dateOnly = DATE_ONLY_RE.test(iso);
  const date = new Date(dateOnly ? `${iso}T00:00:00Z` : iso);
  if (Number.isNaN(date.getTime())) return iso;
  return new Intl.DateTimeFormat(
    dateLocaleOf(lang),
    opts(dateOnly ? { dateStyle: 'full', timeZone: 'UTC' } : { dateStyle: 'full' }),
  ).format(date);
}

export function formatTime(iso: string, lang: Lang): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  return new Intl.DateTimeFormat(dateLocaleOf(lang), opts({ timeStyle: 'medium' })).format(date);
}

/** Locale-aware human count (grouping per locale). Canonical values untouched. */
export function formatCount(n: number, lang: Lang): string {
  return new Intl.NumberFormat(dateLocaleOf(lang)).format(n);
}

/**
 * Money for display. Storage stays a decimal amount plus an ISO-4217 code.
 *
 * - `style: 'currency'` uses the currency's own minor units (2 for EUR/USD,
 *   0 for JPY, 3 for KWD) instead of a hardcoded fraction count, so a stored
 *   12.3456 is never rounded to 12.346 or shown as 1234.5.
 * - The locale drives grouping and digit script; the currency drives the
 *   symbol and its placement, which Intl already mirrors for RTL.
 * - An unknown/invalid code falls back to "<code> <amount>" rather than
 *   throwing, so a bad server value degrades instead of blanking the cell.
 */
export function formatMoney(amount: number | null | undefined, currency: string | null | undefined, lang: Lang): string {
  if (amount === null || amount === undefined || !Number.isFinite(amount)) return '—';
  const code = (currency ?? '').trim().toUpperCase();
  const locale = dateLocaleOf(lang);
  if (!/^[A-Z]{3}$/.test(code)) return `${formatCount(amount, lang)} ${code}`.trim();
  try {
    return new Intl.NumberFormat(locale, { style: 'currency', currency: code }).format(amount);
  } catch {
    return `${formatCount(amount, lang)} ${code}`.trim();
  }
}
