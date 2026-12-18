import { describe, expect, it } from 'vitest';
import { costingStrings } from './costingStrings';
import { strings } from './strings';
import { eventCopy, isActionRequired } from '../notifications';

const LANGS = ['fa', 'en', 'ar', 'de', 'ru'] as const;

const notifications = [
  'costing-estimate-created', 'costing-estimate-submitted', 'costing-estimate-revised',
  'costing-estimate-approved', 'costing-variance-detected', 'costing-source-received',
  'costing-entry-created', 'costing-entry-adjusted', 'costing-entry-reversed',
  'costing-material-updated', 'costing-labor-recorded', 'costing-equipment-recorded',
  'costing-overhead-allocated', 'costing-finalization-ready', 'costing-finalized',
  'costing-reopened', 'costing-reconciliation-failed', 'costing-low-margin',
  'costing-negative-margin', 'costing-missing-data', 'costing-policy-approved',
  'costing-rate-approved',
];

const permissions = [
  'read', 'settings_manage', 'policies_manage', 'policies_approve', 'rates_manage',
  'rates_approve', 'estimates_manage', 'estimates_approve', 'entries_manual',
  'entries_approve', 'entries_adjust', 'labor_record', 'labor_approve', 'equipment_record',
  'equipment_approve', 'overhead_manage', 'overhead_approve', 'overhead_run',
  'adjustments_approve', 'finalize', 'reopen', 'profitability_read', 'analytics', 'export',
];

describe('costingStrings', () => {
  it('keeps identical non-empty keys across five locales', () => {
    const base = Object.keys(costingStrings.en).sort();
    expect(base.length).toBeGreaterThan(400);
    for (const lang of LANGS) {
      const dict = costingStrings[lang] as Record<string, string>;
      expect(Object.keys(dict).sort()).toEqual(base);
      for (const key of base) {
        expect(dict[key].trim().length, `${lang}.${key}`).toBeGreaterThan(0);
      }
    }
  });

  it('merges costing keys and all 24 permission labels into all dictionaries', () => {
    for (const lang of LANGS) {
      const dict = strings[lang] as unknown as Record<string, string>;
      expect(dict.costing_title).toBeTruthy();
      expect(dict.costing_nav).toBeTruthy();
      for (const key of Object.keys(costingStrings.en)) expect(dict[key], `${lang}.${key}`).toBeTruthy();
      for (const perm of permissions) {
        expect(dict[`perm_costing_${perm}`], `${lang}.perm_costing_${perm}`).toBeTruthy();
      }
    }
  });

  it('localizes all 22 costing notification events and flags actionable ones', () => {
    for (const lang of LANGS) {
      const t = strings[lang];
      for (const event of notifications) {
        const copy = eventCopy(event, t);
        expect(copy.title, `${lang}.${event}`).not.toBe(t.notifTitleUnknown);
        expect(copy.hint, `${lang}.${event}`).not.toContain(event);
      }
    }
    for (const event of [
      'costing-estimate-submitted', 'costing-entry-created', 'costing-entry-adjusted',
      'costing-labor-recorded', 'costing-equipment-recorded', 'costing-overhead-allocated',
      'costing-finalization-ready', 'costing-finalized', 'costing-reopened',
      'costing-reconciliation-failed', 'costing-low-margin', 'costing-negative-margin',
      'costing-missing-data', 'costing-policy-approved', 'costing-rate-approved',
    ]) {
      expect(isActionRequired(event), event).toBe(true);
    }
    expect(isActionRequired('costing-estimate-created')).toBe(false);
    expect(isActionRequired('costing-estimate-approved')).toBe(false);
  });
});
