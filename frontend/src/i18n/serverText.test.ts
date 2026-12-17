// Server payloads that used to carry finished English sentences now carry a
// stable code. This locks the contract: every code resolves to dictionary copy in
// all four languages, and an unknown code (or an older API response without one)
// falls back to the server text instead of rendering a raw key.
import { describe, expect, it } from 'vitest';
import { strings, type Lang } from './strings';
import { serverText, serverTextKey, serverTextList } from './serverText';

const LANGS: Lang[] = ['fa', 'en', 'ar', 'de', 'ru'];

const CODES = [
  'inventory.note.derivedQuantities',
  'inventory.note.legacyLotProvenance',
  'inventory.note.forwardTraceScope',
  'inventory.note.reservationNotIssue',
  'inventory.note.missingLinkUnknown',
  'inventory.note.onHandRemains',
  'inventory.note.activeQualityHold',
  'inventory.note.backwardTraceScope',
  'inventory.note.lotFieldsSupplied',
  'inventory.note.supplierLotMissing',
  'inventory.note.manufacturerLotMissing',
  'inventory.note.noReceiptMovement',
  'inventory.note.impactScope',
  'inventory.note.dispositionOutsideInventory',
  'equipment.note.availabilityDerived',
  'equipment.note.usageNotRecorded',
  'equipment.note.workcellAllocation',
  'equipment.note.noCapacity',
  'equipment.note.noIntervals',
  'ops.note.databaseApplied',
  'ops.note.databaseUnreachable',
  'ops.note.queues',
  'ops.note.storage',
  'ops.note.backupVerification',
  'onboarding.item.organization-profile',
  'onboarding.item.organization-profile.description',
  'onboarding.item.users',
  'onboarding.item.first-order.description',
  'automation.template.case-created-notify.name',
  'automation.template.case-created-notify.description',
  'automation.template.case-created-notify.safety',
  'automation.template.case-created-notify.category',
  'automation.template.daily-reminder.name',
] as const;

describe('server text codes', () => {
  it('normalizes dotted and kebab codes into flat dictionary keys', () => {
    expect(serverTextKey('inventory.note.onHandRemains')).toBe('srv_inventory_note_onHandRemains');
    expect(serverTextKey('automation.template.case-created-notify.name'))
      .toBe('srv_automation_template_case_created_notify_name');
  });

  it('resolves every code in all four languages instead of the server fallback', () => {
    for (const code of CODES) {
      for (const lang of LANGS) {
        const value = serverText(strings[lang], code, 'SERVER FALLBACK');
        expect(value, `${code} (${lang})`).not.toBe('SERVER FALLBACK');
        expect(value.length, `${code} (${lang})`).toBeGreaterThan(0);
      }
    }
  });

  it('renders localized copy, not English, for Persian, Arabic, German and Russian', () => {
    for (const code of CODES) {
      const english = serverText(strings.en, code, '');
      for (const lang of ['fa', 'ar', 'de', 'ru'] as Lang[]) {
        expect(serverText(strings[lang], code, ''), `${code} (${lang})`).not.toBe(english);
      }
    }
  });

  it('keeps the server sentence only as a fallback', () => {
    expect(serverText(strings.fa, null, 'Server sentence.')).toBe('Server sentence.');
    expect(serverText(strings.fa, 'inventory.note.doesNotExist', 'Server sentence.'))
      .toBe('Server sentence.');
  });

  it('fills placeholders from payload values', () => {
    const rendered = serverText(strings.en, 'ops.note.databaseApplied', 'fallback', {
      applied: 7, pending: 2,
    });
    expect(rendered).toContain('7');
    expect(rendered).toContain('2');
    expect(rendered).not.toContain('{');
  });

  it('localizes code lists index by index', () => {
    const list = serverTextList(
      strings.de,
      ['inventory.note.onHandRemains', 'equipment.note.noCapacity'],
      ['a', 'b'],
    );
    expect(list).toHaveLength(2);
    expect(list[0]).not.toBe('a');
    expect(list[1]).not.toBe('b');
    expect(serverTextList(strings.de, undefined, ['a'])).toEqual(['a']);
  });
});
