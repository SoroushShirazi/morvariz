import { describe, expect, it } from 'vitest';
import { workforceStrings } from './workforceStrings';
import { workforceFeatureStrings } from './workforceFeatureStrings';
import { strings } from './strings';
import { eventCopy } from '../notifications';

const LANGS = ['fa', 'en', 'ar', 'de', 'ru'] as const;

function placeholders(value: string): string {
  return [...value.matchAll(/\{([A-Za-z0-9_]+)\}/g)].map((m) => m[1]).sort().join(',');
}

describe('workforceStrings', () => {
  it('keeps identical, non-empty keys across all five locales with matching placeholders', () => {
    for (const dictionary of [workforceStrings, workforceFeatureStrings]) {
      const base = Object.keys(dictionary.en).sort();
      expect(base.length).toBeGreaterThan(150);
      for (const lang of LANGS) {
        const dict = dictionary[lang] as Record<string, string>;
        expect(Object.keys(dict).sort()).toEqual(base);
        for (const key of base) {
          expect(dict[key].trim().length, `${lang}.${key}`).toBeGreaterThan(0);
          expect(placeholders(dict[key]), `${lang}.${key}`).toBe(placeholders((dictionary.en as Record<string, string>)[key]));
        }
      }
    }
  });

  it('merges every workforce key and the nine permission labels into the shared dictionaries', () => {
    const en = strings.en as unknown as Record<string, string>;
    for (const key of Object.keys(workforceStrings.en)) expect(en[key], key).toBeTruthy();
    for (const key of Object.keys(workforceFeatureStrings.en)) expect(en[key], key).toBeTruthy();
    for (const scope of [
      'read', 'manage', 'skills_manage', 'assess', 'verify',
      'availability_manage', 'development_manage', 'documents_read', 'export',
    ]) {
      expect(en[`perm_workforce_${scope}`], scope).toBeTruthy();
    }
    // No raw-key fallback inside the workforce namespace.
    for (const lang of LANGS) {
      const dict = strings[lang] as unknown as Record<string, string>;
      for (const key of Object.keys(workforceStrings.en)) {
        expect(dict[key], `${lang}.${key}`).toBeTruthy();
      }
    }
  });

  it('localizes notification copy for workforce events', () => {
    for (const lang of LANGS) {
      const dict = strings[lang] as unknown as Record<string, string>;
      const block = workforceFeatureStrings[lang] as Record<string, string>;
      for (const event of [
        'workforce-competency-submitted', 'workforce-assessment-scheduled',
        'workforce-certification-expiring', 'workforce-availability-decided',
        'workforce-development-milestone-due', 'workforce-schedule-revalidation-required',
      ]) {
        const copy = eventCopy(event, strings[lang]);
        expect(copy.title).not.toBe(dict.notifTitleUnknown);
        expect(copy.hint).not.toContain('workforce-');
      }
      expect(block.wf_st_Eligible).not.toBe('');
    }
  });
});
