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

/**
 * Calendar date (stored as `YYYY-MM-DD`, no time part) for display.
 *
 * A business date is not an instant: lot expiry, due dates and forecast
 * buckets must read the same in every display timezone. Parsing `2026-03-04`
 * with `new Date()` treats it as UTC midnight, so a viewer behind UTC saw
 * March 3. Here the Y-M-D parts are rebuilt as a UTC calendar day and formatted
 * with `timeZone: 'UTC'` — no conversion, no day shift, Jalali/Gregorian per
 * `lang` as usual.
 *
 * Never pass a real timestamp: use `formatDateTime` (instant → viewer's zone).
 * `options` overrides the default full date for compact labels (e.g. month/day).
 * An unparseable value is returned unchanged rather than blanked.
 */
export function formatDateOnly(
  iso: string,
  lang: Lang,
  options?: Intl.DateTimeFormatOptions,
): string {
  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(iso.trim());
  if (!match) return iso;
  const year = Number(match[1]);
  const month = Number(match[2]);
  const day = Number(match[3]);
  const date = new Date(Date.UTC(year, month - 1, day));
  // Reject roll-over (e.g. 2026-02-31 → March 3): the stored value is not a day.
  if (date.getUTCFullYear() !== year || date.getUTCMonth() !== month - 1 || date.getUTCDate() !== day) {
    return iso;
  }
  return new Intl.DateTimeFormat(dateLocaleOf(lang), {
    ...(options ?? { dateStyle: 'full' }),
    timeZone: 'UTC',
  }).format(date);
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
