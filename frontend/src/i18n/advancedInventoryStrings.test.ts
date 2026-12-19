import { describe, expect, it } from 'vitest';
import { advancedInventoryStrings } from './advancedInventoryStrings';
import { strings } from './strings';
import { eventCopy, isActionRequired } from '../notifications';

const LANGS = ['fa', 'en', 'ar', 'de', 'ru'] as const;

const notifications = [
  'inventory-receipt-created', 'inventory-receipt-awaiting-inspection',
  'inventory-receipt-accepted', 'inventory-receipt-rejected',
  'inventory-batch-created', 'inventory-batch-opened', 'inventory-batch-expiring',
  'inventory-batch-expired', 'inventory-batch-quarantined', 'inventory-batch-released',
  'inventory-batch-recalled', 'inventory-reservation-created',
  'inventory-reservation-allocated', 'inventory-reservation-released',
  'inventory-shortage-detected', 'inventory-material-issued',
  'inventory-material-consumed', 'inventory-material-returned',
  'inventory-waste-recorded', 'inventory-transfer-dispatched',
  'inventory-transfer-received', 'inventory-transfer-discrepancy',
  'inventory-adjustment-requested', 'inventory-adjustment-approved',
  'inventory-count-completed', 'inventory-reconciliation-failed',
  'inventory-replenishment-alert', 'inventory-storage-deviation',
  'inventory-recall-impact-updated',
];

const permissions = [
  'valuation_read', 'warehouse_manage', 'receipt_approve', 'batch_manage',
  'quarantine_manage', 'quarantine_release', 'recall_manage', 'recall_close',
  'traceability_read', 'replenishment_manage', 'storage_record', 'storage_manage',
  'adjust_approve',
];

describe('advancedInventoryStrings', () => {
  it('keeps identical non-empty keys across five locales', () => {
    const base = Object.keys(advancedInventoryStrings.en).sort();
    expect(base.length).toBeGreaterThan(250);
    for (const lang of LANGS) {
      const dict = advancedInventoryStrings[lang] as unknown as Record<string, string>;
      expect(Object.keys(dict).sort()).toEqual(base);
      for (const key of base) {
        expect(dict[key].trim().length, `${lang}.${key}`).toBeGreaterThan(0);
      }
    }
  });

  it('merges advanced inventory keys and all 13 new permission labels into every dictionary', () => {
    for (const lang of LANGS) {
      const dict = strings[lang] as unknown as Record<string, string>;
      for (const key of Object.keys(advancedInventoryStrings.en)) {
        expect(dict[key], `${lang}.${key}`).toBeTruthy();
      }
      for (const perm of permissions) {
        expect(dict[`perm_inventory_${perm}`], `${lang}.perm_inventory_${perm}`).toBeTruthy();
      }
    }
  });

  it('localizes all 29 inventory notification events', () => {
    for (const lang of LANGS) {
      const t = strings[lang];
      for (const event of notifications) {
        const copy = eventCopy(event, t);
        expect(copy.title, `${lang}.${event}.title`).not.toBe(t.notifTitleUnknown);
        expect(copy.hint, `${lang}.${event}.hint`).not.toContain(event);
        expect(copy.title.trim().length, `${lang}.${event}.title`).toBeGreaterThan(0);
        expect(copy.hint.trim().length, `${lang}.${event}.hint`).toBeGreaterThan(0);
      }
    }
    for (const event of [
      'inventory-receipt-awaiting-inspection', 'inventory-batch-expiring',
      'inventory-batch-expired', 'inventory-batch-quarantined', 'inventory-batch-recalled',
      'inventory-shortage-detected', 'inventory-transfer-discrepancy',
      'inventory-adjustment-requested', 'inventory-reconciliation-failed',
      'inventory-replenishment-alert', 'inventory-storage-deviation',
      'inventory-recall-impact-updated',
    ]) {
      expect(isActionRequired(event), event).toBe(true);
    }
    expect(isActionRequired('inventory-receipt-created')).toBe(false);
    expect(isActionRequired('inventory-batch-created')).toBe(false);
    expect(isActionRequired('inventory-receipt-accepted')).toBe(false);
    expect(isActionRequired('inventory-reservation-allocated')).toBe(false);
  });
});
