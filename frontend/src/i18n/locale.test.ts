// MP06 unit tests: locale registry, calendar policy, formatting, terminology.
import { describe, expect, it } from 'vitest';
import { LANGS, LOCALES, dateLocaleOf, dirOf, isLang, tmLabel, tx } from './lang';
import { formatCount, formatDate, formatDateTime } from './format';
import { strings } from './strings';

const NOON = '2026-11-05T12:00:00.000Z';

describe('locale registry', () => {
  it('supports exactly fa/en/ar/de/ru with Persian default fallback', () => {
    expect(LANGS).toEqual(['fa', 'en', 'ar', 'de', 'ru']);
    expect(isLang('xx')).toBe(false);
    expect(isLang('fa')).toBe(true);
    expect(isLang('ru')).toBe(true);
  });

  it('resolves RTL for fa/ar and LTR for en/de/ru', () => {
    expect(dirOf('fa')).toBe('rtl');
    expect(dirOf('ar')).toBe('rtl');
    expect(dirOf('en')).toBe('ltr');
    expect(dirOf('de')).toBe('ltr');
    expect(dirOf('ru')).toBe('ltr');
  });

  it('keeps BCP-47 base locales stable', () => {
    expect(LOCALES).toEqual({ fa: 'fa-IR', en: 'en-US', ar: 'ar-SA', de: 'de-DE', ru: 'ru-RU' });
  });

  it('pins business calendars: Jalali for fa, Gregorian for ar/en/de/ru', () => {
    expect(dateLocaleOf('fa')).toBe('fa-IR-u-ca-persian');
    expect(dateLocaleOf('ar')).toBe('ar-SA-u-ca-gregory');
    expect(dateLocaleOf('en')).toBe('en-US-u-ca-gregory');
    expect(dateLocaleOf('de')).toBe('de-DE-u-ca-gregory');
    expect(dateLocaleOf('ru')).toBe('ru-RU-u-ca-gregory');
  });
});

describe('date formatting', () => {
  it('renders the Jalali year for fa (Persian digits)', () => {
    expect(formatDateTime(NOON, 'fa')).toContain('۱۴۰۵');
  });

  it('renders Gregorian years for ar/en/de/ru (never Hijri for business dates)', () => {
    expect(formatDateTime(NOON, 'ar')).toContain('٢٠٢٦');
    expect(formatDateTime(NOON, 'ar')).not.toContain('١٤٤٨');
    expect(formatDateTime(NOON, 'en')).toContain('2026');
    expect(formatDateTime(NOON, 'de')).toContain('2026');
    expect(formatDateTime(NOON, 'ru')).toContain('2026');
  });

  it('passes invalid input through unchanged', () => {
    expect(formatDateTime('not-a-date', 'fa')).toBe('not-a-date');
    expect(formatDate('nope', 'de')).toBe('nope');
  });
});

describe('numbers and terminology', () => {
  it('groups counts per locale without altering value', () => {
    expect(formatCount(1234567, 'de')).toBe('1.234.567');
    expect(formatCount(1234567, 'ru').replace(/\s/g, ' ')).toBe('1 234 567');
    expect(formatCount(0, 'fa')).toBeTruthy();
  });

  it('substitutes placeholders without word-order hacks', () => {
    expect(tx('Hello {name}!', { name: 'Sara' })).toBe('Hello Sara!');
  });

  it('localizes stable enum codes and falls back to the raw code', () => {
    expect(tmLabel(strings.en, 'DataSheet')).toBe('Datasheet');
    expect(tmLabel(strings.de, 'DataSheet')).toBe('Datenblatt');
    expect(tmLabel(strings.fa, 'NoSuchCode')).toBe('NoSuchCode');
  });
});
