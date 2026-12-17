// Persian (Jalali) calendar support for the shared date picker. Values in the
// app stay ISO Gregorian; this module only answers "which Jalali day is this"
// and "which Gregorian day is this Jalali date".
//
// The arithmetic comes from ICU (Intl with the persian calendar), so leap years
// and month lengths are the platform's, not a hand-rolled approximation: one
// Persian new-year anchor per year is located with Intl and cached, and every
// other conversion is plain day arithmetic on top of that anchor.
import type { Lang } from '../i18n/lang';

export interface Ymd { y: number; m: number; d: number }

const DAY_MS = 86_400_000;
const PERSIAN = new Intl.DateTimeFormat('en-US-u-ca-persian', {
  year: 'numeric', month: 'numeric', day: 'numeric', timeZone: 'UTC',
});

function epochDay(v: Ymd): number {
  return Math.round(Date.UTC(v.y, v.m - 1, v.d) / DAY_MS);
}

function fromEpochDay(day: number): Ymd {
  const d = new Date(day * DAY_MS);
  return { y: d.getUTCFullYear(), m: d.getUTCMonth() + 1, d: d.getUTCDate() };
}

function persianParts(day: number): Ymd {
  const parts = PERSIAN.formatToParts(new Date(day * DAY_MS));
  const get = (type: string) => Number(parts.find((p) => p.type === type)?.value ?? 0);
  return { y: get('year'), m: get('month'), d: get('day') };
}

/** Epoch day of 1 Farvardin of a Jalali year (cached; ICU-anchored). */
const yearStartCache = new Map<number, number>();

function jalaliYearStart(jy: number): number {
  const cached = yearStartCache.get(jy);
  if (cached !== undefined) return cached;
  // Nowruz falls on 19-22 March; scanning a small window is deterministic.
  const guess = epochDay({ y: jy + 621, m: 3, d: 20 });
  for (let delta = -6; delta <= 6; delta += 1) {
    const day = guess + delta;
    const parts = persianParts(day);
    if (parts.y === jy && parts.m === 1 && parts.d === 1) {
      yearStartCache.set(jy, day);
      return day;
    }
  }
  // Fallback: clamp to the guess so a bad ICU value cannot break the grid.
  yearStartCache.set(jy, guess);
  return guess;
}

const MONTH_OFFSETS = [0, 31, 62, 93, 124, 155, 186, 216, 246, 276, 306, 336];

export function isoToYmd(iso: string): Ymd | null {
  const m = /^(\d{4})-(\d{2})-(\d{2})/.exec(iso);
  if (!m) return null;
  return { y: Number(m[1]), m: Number(m[2]), d: Number(m[3]) };
}

export function ymdToIso(v: Ymd): string {
  return `${String(v.y).padStart(4, '0')}-${String(v.m).padStart(2, '0')}-${String(v.d).padStart(2, '0')}`;
}

export function toJalali(v: Ymd): Ymd {
  const day = epochDay(v);
  const approx = persianParts(day);
  const start = jalaliYearStart(approx.y);
  const offset = day - start;
  if (offset < 0) {
    const prevStart = jalaliYearStart(approx.y - 1);
    return fromMonthDay(approx.y - 1, day - prevStart);
  }
  return fromMonthDay(approx.y, offset);
}

export function fromJalali(v: Ymd): Ymd {
  const start = jalaliYearStart(v.y);
  return fromEpochDay(start + MONTH_OFFSETS[v.m - 1] + (v.d - 1));
}

function fromMonthDay(jy: number, offset: number): Ymd {
  let month = 12;
  for (let i = 0; i < 12; i += 1) {
    const next = i === 11 ? Number.POSITIVE_INFINITY : MONTH_OFFSETS[i + 1];
    if (offset < next) { month = i + 1; break; }
  }
  return { y: jy, m: month, d: offset - MONTH_OFFSETS[month - 1] + 1 };
}

/** 31 for months 1-6, 30 for 7-11, 29/30 for Esfand (ICU leap rule). */
export function jalaliMonthLength(jy: number, jm: number): number {
  if (jm <= 6) return 31;
  if (jm <= 11) return 30;
  return jalaliYearStart(jy + 1) - jalaliYearStart(jy) - 336;
}

export const JALALI_MONTHS: Record<Lang, string[]> = {
  fa: ['فروردین', 'اردیبهشت', 'خرداد', 'تیر', 'مرداد', 'شهریور', 'مهر', 'آبان', 'آذر', 'دی', 'بهمن', 'اسفند'],
  en: ['Farvardin', 'Ordibehesht', 'Khordad', 'Tir', 'Mordad', 'Shahrivar', 'Mehr', 'Aban', 'Azar', 'Dey', 'Bahman', 'Esfand'],
  ar: ['فروردین', 'اردیبهشت', 'خرداد', 'تیر', 'مرداد', 'شهریور', 'مهر', 'آبان', 'آذر', 'دی', 'بهمن', 'اسفند'],
  de: ['Farvardin', 'Ordibehesht', 'Khordad', 'Tir', 'Mordad', 'Shahrivar', 'Mehr', 'Aban', 'Azar', 'Dey', 'Bahman', 'Esfand'],
  ru: ['Farvardin', 'Ordibehesht', 'Khordad', 'Tir', 'Mordad', 'Shahrivar', 'Mehr', 'Aban', 'Azar', 'Dey', 'Bahman', 'Esfand'],
};

/** First weekday per locale: 0 = Sunday … 6 = Saturday. */
export function weekStart(lang: Lang): number {
  if (lang === 'fa' || lang === 'ar') return 6; // Saturday
  if (lang === 'de' || lang === 'ru') return 1; // Monday
  return 0; // Sunday
}
