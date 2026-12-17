import { describe, expect, it } from 'vitest';
import { portalAccountStrings } from './portalAccountStrings';

const LOCALES = ['fa', 'en', 'ar', 'de', 'ru'] as const;

describe('portalAccountStrings', () => {
  it('keeps identical keys and non-empty values across all five locales', () => {
    const base = Object.keys(portalAccountStrings.en).sort();
    for (const lang of LOCALES) {
      const dict = portalAccountStrings[lang] as Record<string, string>;
      expect(Object.keys(dict).sort()).toEqual(base);
      for (const value of Object.values(dict)) {
        expect(value.trim().length).toBeGreaterThan(0);
      }
    }
  });

  it('localizes the clinic portal account, team and billing copy', () => {
    expect(portalAccountStrings.ru.pNavTeam).not.toBe(portalAccountStrings.en.pNavTeam);
    expect(portalAccountStrings.fa.pInvTitle).not.toBe(portalAccountStrings.en.pInvTitle);
    expect(portalAccountStrings.ar.pTeamInviteSubmit.length).toBeGreaterThan(0);
    expect(portalAccountStrings.de.pProfileSave).not.toBe(portalAccountStrings.en.pProfileSave);
  });
});
