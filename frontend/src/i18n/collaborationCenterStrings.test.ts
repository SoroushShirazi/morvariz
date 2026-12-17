import { describe, expect, it } from 'vitest';
import { collaborationCenterStrings } from './collaborationCenterStrings';

const LOCALES = ['fa', 'en', 'ar', 'de', 'ru'] as const;

describe('collaborationCenterStrings', () => {
  it('keeps identical keys and non-empty values across all five locales', () => {
    const base = Object.keys(collaborationCenterStrings.en).sort();
    for (const lang of LOCALES) {
      const dict = collaborationCenterStrings[lang] as Record<string, string>;
      expect(Object.keys(dict).sort()).toEqual(base);
      for (const value of Object.values(dict)) {
        expect(value.trim().length).toBeGreaterThan(0);
      }
    }
  });

  it('keeps placeholders aligned with the English base', () => {
    const placeholders = (value: string) => [...value.matchAll(/\{([a-zA-Z0-9_]+)\}/g)].map((m) => m[1]).sort();
    for (const key of Object.keys(collaborationCenterStrings.en) as (keyof typeof collaborationCenterStrings.en)[]) {
      const expected = placeholders(collaborationCenterStrings.en[key]);
      for (const lang of LOCALES) {
        expect(placeholders(collaborationCenterStrings[lang][key])).toEqual(expected);
      }
    }
  });

  it('localizes collaboration terms distinctly', () => {
    expect(collaborationCenterStrings.fa.ccSectionTitle).not.toBe(collaborationCenterStrings.en.ccSectionTitle);
    expect(collaborationCenterStrings.ar.ccVisInternal).not.toBe(collaborationCenterStrings.en.ccVisInternal);
    expect(collaborationCenterStrings.de.ccWithdrawConfirm).not.toBe(collaborationCenterStrings.en.ccWithdrawConfirm);
    expect(collaborationCenterStrings.ru.ccMentionCandidatesLabel).not.toBe(collaborationCenterStrings.en.ccMentionCandidatesLabel);
  });
});
