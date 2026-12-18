import { describe, expect, it } from 'vitest';
import { capaStrings } from './capaStrings';
import { strings } from './strings';
import { eventCopy, isActionRequired } from '../notifications';

const LANGS = ['fa', 'en', 'ar', 'de', 'ru'] as const;

const notifications = [
  'capa-created', 'capa-submitted', 'capa-assigned', 'capa-risk-escalated',
  'capa-containment-created', 'capa-containment-overdue', 'capa-containment-completed',
  'capa-investigation-started', 'capa-finding-submitted', 'capa-rootcause-proposed',
  'capa-rootcause-approved', 'capa-rootcause-rejected', 'capa-action-created',
  'capa-action-assigned', 'capa-action-overdue', 'capa-action-blocked',
  'capa-action-completed', 'capa-preventive-action-approved', 'capa-effectiveness-due',
  'capa-effectiveness-failed', 'capa-effectiveness-approved', 'capa-closure-requested',
  'capa-closed', 'capa-reopened', 'capa-related-incident-detected', 'capa-recurrence-review-due',
];

describe('capaStrings', () => {
  it('keeps identical non-empty keys across five locales', () => {
    const base = Object.keys(capaStrings.en).sort();
    expect(base.length).toBeGreaterThan(250);
    for (const lang of LANGS) {
      const dict = capaStrings[lang] as Record<string, string>;
      expect(Object.keys(dict).sort()).toEqual(base);
      for (const key of base) {
        expect(dict[key].trim().length, `${lang}.${key}`).toBeGreaterThan(0);
      }
    }
  });

  it('merges CAPA keys, permissions and navigation label into all dictionaries', () => {
    for (const lang of LANGS) {
      const dict = strings[lang] as unknown as Record<string, string>;
      expect(dict.capa_title).toBeTruthy();
      expect(dict.capa_nav).toBeTruthy();
      for (const key of Object.keys(capaStrings.en)) expect(dict[key], `${lang}.${key}`).toBeTruthy();
      for (const perm of [
        'read', 'review', 'rootcause_review', 'actions_approve', 'effectiveness_verify', 'close',
        'reopen', 'analytics', 'export', 'settings_manage', 'containment_approve',
      ]) {
        expect(dict[`perm_capa_${perm}`], `${lang}.perm_capa_${perm}`).toBeTruthy();
      }
    }
  });

  it('localizes all 26 CAPA notification events and flags actionable ones', () => {
    for (const lang of LANGS) {
      const t = strings[lang];
      for (const event of notifications) {
        const copy = eventCopy(event, t);
        expect(copy.title, `${lang}.${event}`).not.toBe(t.notifTitleUnknown);
        expect(copy.hint, `${lang}.${event}`).not.toContain(event);
      }
    }
    for (const event of [
      'capa-assigned', 'capa-containment-overdue', 'capa-finding-submitted',
      'capa-rootcause-proposed', 'capa-action-created', 'capa-action-assigned',
      'capa-action-overdue', 'capa-action-blocked', 'capa-effectiveness-due',
      'capa-effectiveness-failed', 'capa-closure-requested', 'capa-reopened',
      'capa-related-incident-detected', 'capa-recurrence-review-due',
    ]) {
      expect(isActionRequired(event), event).toBe(true);
    }
    expect(isActionRequired('capa-action-completed')).toBe(false);
    expect(isActionRequired('capa-closed')).toBe(false);
  });
});
