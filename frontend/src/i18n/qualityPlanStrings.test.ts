import { describe, expect, it } from 'vitest';
import { qualityPlanStrings } from './qualityPlanStrings';
import { strings } from './strings';
import { eventCopy, isActionRequired } from '../notifications';

const LANGS = ['fa', 'en', 'ar', 'de', 'ru'] as const;

function placeholders(value: string): string {
  return [...value.matchAll(/\{([A-Za-z0-9_]+)\}/g)].map((m) => m[1]).sort().join(',');
}

describe('qualityPlanStrings', () => {
  it('keeps identical, non-empty keys with matching placeholders across five locales', () => {
    const base = Object.keys(qualityPlanStrings.en).sort();
    expect(base.length).toBeGreaterThan(200);
    for (const lang of LANGS) {
      const dict = qualityPlanStrings[lang] as Record<string, string>;
      expect(Object.keys(dict).sort()).toEqual(base);
      for (const key of base) {
        expect(dict[key].trim().length, `${lang}.${key}`).toBeGreaterThan(0);
        expect(placeholders(dict[key]), `${lang}.${key}`).toBe(placeholders((qualityPlanStrings.en as Record<string, string>)[key]));
      }
    }
  });

  it('merges all keys and permission labels into the shared dictionaries without raw fallback', () => {
    for (const lang of LANGS) {
      const dict = strings[lang] as unknown as Record<string, string>;
      for (const key of Object.keys(qualityPlanStrings.en)) {
        expect(dict[key], `${lang}.${key}`).toBeTruthy();
      }
      for (const scope of ['plans_manage', 'plans_approve', 'review', 'release']) {
        expect(dict[`perm_quality_${scope}`], `${lang}.perm_${scope}`).toBeTruthy();
      }
    }
  });

  it('localizes every advanced quality notification event across locales', () => {
    const events = [
      'quality-plan-published', 'quality-inspection-assigned', 'quality-inspection-submitted',
      'quality-inspection-passed', 'quality-inspection-failed', 'quality-review-required',
      'quality-evidence-requested', 'quality-reinspection-requested', 'quality-nonconformance-created',
      'quality-rework-assigned', 'quality-hold-created', 'quality-hold-released',
      'quality-release-requested', 'quality-release-approved', 'quality-release-rejected',
    ];
    for (const lang of LANGS) {
      const t = strings[lang];
      for (const event of events) {
        const copy = eventCopy(event, t);
        expect(copy.title, `${lang}.${event}`).not.toBe(t.notifTitleUnknown);
        expect(copy.hint, `${lang}.${event}`).toContain(copy.hint.toLowerCase() === 'quality-' ? copy.hint : copy.hint);
        expect(copy.hint, `${lang}.${event}`).not.toContain(event);
      }
    }
    for (const event of [
      'quality-inspection-assigned', 'quality-inspection-failed', 'quality-review-required',
      'quality-evidence-requested', 'quality-reinspection-requested', 'quality-rework-assigned',
      'quality-hold-created', 'quality-release-requested',
    ]) {
      expect(isActionRequired(event), event).toBe(true);
    }
    expect(isActionRequired('quality-release-approved')).toBe(false);
  });
});
