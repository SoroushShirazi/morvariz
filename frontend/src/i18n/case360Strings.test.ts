import { describe, expect, it } from 'vitest';
import { case360Strings } from './case360Strings';

const LOCALES = ['fa', 'en', 'ar', 'de', 'ru'] as const;

describe('case360Strings', () => {
  it('keeps identical keys and non-empty values across all five locales', () => {
    const base = Object.keys(case360Strings.en).sort();
    expect(base.length).toBeGreaterThan(200);
    for (const lang of LOCALES) {
      const dict = case360Strings[lang] as Record<string, string>;
      expect(Object.keys(dict).sort()).toEqual(base);
      for (const value of Object.values(dict)) {
        expect(value.trim().length).toBeGreaterThan(0);
      }
    }
  });

  it('localizes workspace chrome, attention reasons and event labels', () => {
    expect(case360Strings.fa.ws360Title).not.toBe(case360Strings.en.ws360Title);
    expect(case360Strings.ar.wsAttentionTitle).not.toBe(case360Strings.en.wsAttentionTitle);
    expect(case360Strings.de.wsFilesTitle).not.toBe(case360Strings.en.wsFilesTitle);
    expect(case360Strings.ru.wsFinanceTitle).not.toBe(case360Strings.en.wsFinanceTitle);
    expect(case360Strings.en.wsAtt_case_due_overdue).toContain('{days}');
    expect(case360Strings.en.wsAtt_case_due_overdue).toContain('{dueDate}');
  });

  it('keeps server placeholder names consistent for every translated template', () => {
    const placeholders = (value: string) =>
      [...value.matchAll(/\{([A-Za-z0-9_]+)\}/g)].map((m) => m[1]).sort().join(',');
    for (const key of Object.keys(case360Strings.en) as (keyof typeof case360Strings.en)[]) {
      const base = placeholders(case360Strings.en[key]);
      for (const lang of LOCALES) {
        expect(placeholders(case360Strings[lang][key] as string), `${lang}.${key}`).toBe(base);
      }
    }
  });
});
