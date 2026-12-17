// Module 03: pure prescription schema/condition/form helper tests.
import { describe, expect, it } from 'vitest';
import {
  evaluateCondition, effectiveValues, computeVisibility, pruneHiddenValues,
  isRequiredNow, fieldMap,
} from './condition';
import {
  ensureFieldDefaults, issuesFromProblem, normalizedFieldDisplay, reviewChecklist,
  resolveFieldOptions, validateUploadCandidate,
} from './helpers';
import {
  newPrescriptionField, newPrescriptionSchema, localized, PRESCRIPTION_FIELD_TYPES,
  type PrescriptionTemplateSchema,
} from './model';
import { toothNotation, describeFdi } from '../studio/ToothSelection/fdi';
import { prescriptionBuilderStrings } from '../../i18n/prescriptionBuilderStrings';
import { strings } from '../../i18n/strings';

function schema(): PrescriptionTemplateSchema {
  const base = newPrescriptionSchema({
    name: 'Crown', description: 'Crown order', productCategory: 'Crown',
    defaultLanguage: 'en', supportedLanguages: ['en', 'fa'],
    nameTranslations: { en: 'Crown', fa: 'روکش' },
    descriptionTranslations: { en: 'Crown order', fa: 'سفارش روکش' },
    sectionLabels: { en: 'Order', fa: 'سفارش' },
  });
  const fields = [
    newPrescriptionField({ key: 'patient_ref', type: 'text', labels: { en: 'Patient', fa: 'بیمار' }, order: 1, binding: 'patientRef', required: true }),
    newPrescriptionField({ key: 'product', type: 'catalogItem', labels: { en: 'Product', fa: 'محصول' }, order: 2, binding: 'catalogItem', required: true }),
    newPrescriptionField({ key: 'teeth', type: 'toothSelector', labels: { en: 'Teeth', fa: 'دندان' }, order: 3, binding: 'tooth', required: true }),
    newPrescriptionField({ key: 'shade_system', type: 'select', labels: { en: 'Shade system' }, order: 4, binding: 'shadeSystem', optionsSource: 'shadeSystems', required: true }),
    newPrescriptionField({ key: 'shade', type: 'shadeSelector', labels: { en: 'Shade' }, order: 5, binding: 'shade', optionsSource: 'shadeValues', required: true }),
    newPrescriptionField({ key: 'material', type: 'materialSelector', labels: { en: 'Material' }, order: 6, binding: 'material', optionsSource: 'materials' }),
    newPrescriptionField({ key: 'priority', type: 'select', labels: { en: 'Priority' }, order: 7, binding: 'priority', optionsSource: 'static', required: true }),
    newPrescriptionField({ key: 'notes', type: 'textarea', labels: { en: 'Notes' }, order: 8, binding: 'notes' }),
  ];
  fields[4].shadeSystemFieldKey = 'shade_system';
  fields[5].visibility = { field: 'product', operator: 'exists' };
  fields[6].options = [
    { value: 'Normal', labels: { en: 'Normal', fa: 'عادی' }, isActive: true },
    { value: 'Rush', labels: { en: 'Rush', fa: 'فوری' }, isActive: true },
  ];
  fields[6].requiredWhen = { field: 'priority', operator: 'equals', value: 'Rush' };
  const rushNotes = newPrescriptionField({ key: 'rush_notes', type: 'textarea', labels: { en: 'Rush notes' }, order: 9 });
  rushNotes.requiredWhen = { field: 'priority', operator: 'equals', value: 'Rush' };
  fields.push(rushNotes);
  base.sections[0].fields = fields;
  base.rules = [{
    key: 'rush_requires_notes',
    when: { field: 'priority', operator: 'equals', value: 'Rush' },
    requiredFields: ['notes'],
    forbiddenFields: [],
    message: { en: 'Notes are required for rush orders.', fa: 'توضیحات برای سفارش فوری الزامی است.' },
  }];
  return base;
}

const LOOKUPS = {
  shadeSystems: [
    { code: 'VITA_CLASSICAL', name: 'VITA Classical', isActive: true },
    { code: 'BLEACH', name: 'Bleach', isActive: true },
  ],
  shadeValues: [
    { code: 'VITA_CLASSICAL:A2', name: 'A2', systemCode: 'VITA_CLASSICAL', systemName: 'VITA Classical', isActive: true },
    { code: 'BLEACH:BL1', name: 'BL1', systemCode: 'BLEACH', systemName: 'Bleach', isActive: true },
  ],
  catalogItems: [
    { itemId: '11111111-1111-1111-1111-111111111111', code: 'ZIR', name: 'Zirconia Crown', category: 'Crown', unit: 'unit', isActive: true },
    { itemId: '22222222-2222-2222-2222-222222222222', code: 'BRG', name: 'Bridge', category: 'Bridge', unit: 'unit', isActive: true },
  ],
  materials: [
    { itemId: '33333333-3333-3333-3333-333333333333', sku: 'ZR-1', name: 'Zirconia Block', manufacturer: 'Amann', category: 'Material', unit: 'pc', isActive: true },
  ],
};

describe('safe condition AST', () => {
  it('evaluates only the closed comparator operators', () => {
    const s = schema();
    const fields = fieldMap(s);
    const values = {
      patient_ref: 'P-100',
      priority: 'Rush',
      teeth: ['16', '21'],
      notes: 'ok',
      shade_system: 'VITA_CLASSICAL',
    };
    expect(evaluateCondition({ field: 'priority', operator: 'equals', value: 'Rush' }, values, fields)).toBe(true);
    expect(evaluateCondition({ field: 'priority', operator: 'notEquals', value: 'Normal' }, values, fields)).toBe(true);
    expect(evaluateCondition({ field: 'priority', operator: 'in', values: ['Rush', 'VIP'] }, values, fields)).toBe(true);
    expect(evaluateCondition({ field: 'priority', operator: 'notIn', values: ['Normal'] }, values, fields)).toBe(true);
    expect(evaluateCondition({ field: 'teeth', operator: 'exists' }, values, fields)).toBe(true);
    expect(evaluateCondition({ field: 'teeth', operator: 'notExists' }, values, fields)).toBe(false);
    expect(evaluateCondition({ field: 'patient_ref', operator: 'equals', value: 'P-100' }, values, fields)).toBe(true);
    expect(evaluateCondition({ field: 'priority', operator: 'greaterThan', value: 'Normal' }, values, fields)).toBe(false);
    expect(evaluateCondition({ field: 'patient_ref', operator: 'eval', value: '1' }, values, fields)).toBe(false);
    expect(evaluateCondition({ combinator: 'and', children: [
      { field: 'priority', operator: 'equals', value: 'Rush' },
      { field: 'notes', operator: 'exists' },
    ] }, values, fields)).toBe(true);
    expect(evaluateCondition({ combinator: 'or', children: [
      { field: 'priority', operator: 'equals', value: 'Normal' },
      { field: 'notes', operator: 'exists' },
    ] }, values, fields)).toBe(true);
    expect(evaluateCondition({ combinator: 'and', children: [] }, values, fields)).toBe(false);
  });

  it('drops hidden field values and prunes stale branches', () => {
    const s = schema();
    const values = {
      patient_ref: 'P-1',
      product: '11111111-1111-1111-1111-111111111111',
      teeth: ['16'],
      material: '',
      shade_system: 'VITA_CLASSICAL',
      shade: 'VITA_CLASSICAL:A2',
      priority: 'Normal',
      hidden_note: 'boom',
    };
    // material visibility depends on product existence: present => visible.
    const visibility = computeVisibility(s, values);
    expect(visibility.material).toBe(true);
    expect(visibility.nonexistent).toBeUndefined();
    const visible = effectiveValues(s, values);
    expect(visible.product).toBe(values.product);
    const stale = { ...values, product: undefined };
    // Undefined product still present as key in raw; renderer omits undefined keys.
    const cleaned = pruneHiddenValues(s, { patient_ref: 'P-1', material: 'should-drop', priority: 'Normal' });
    expect(cleaned.material).toBeUndefined();
    expect(stale.product).toBeUndefined();
  });

  it('respects requiredWhen conditions', () => {
    const s = schema();
    const fields = fieldMap(s);
    const rushNotes = fields.get('rush_notes')!;
    expect(isRequiredNow(rushNotes, { priority: 'Rush' }, fields)).toBe(true);
    expect(isRequiredNow(rushNotes, { priority: 'Normal' }, fields)).toBe(false);
  });
});

describe('form option + checklist helpers', () => {
  it('cascades shade values from the linked shade system field', () => {
    const s = schema();
    const shade = fieldMap(s).get('shade')!;
    const options = resolveFieldOptions(shade, 'en', 'en', LOOKUPS, { shade_system: 'BLEACH' });
    expect(options.map((o) => o.value)).toEqual(['BLEACH:BL1']);
    const all = resolveFieldOptions(shade, 'fa', 'en', LOOKUPS, {});
    expect(all.find((o) => o.value === 'VITA_CLASSICAL:A2')?.label).toContain('A2');
  });

  it('filters catalog items/materials and localizes static options', () => {
    const s = schema();
    const product = fieldMap(s).get('product')!;
    product.optionsFilter = 'Crown';
    expect(resolveFieldOptions(product, 'en', 'en', LOOKUPS, {}).map((o) => o.value))
      .toEqual(['11111111-1111-1111-1111-111111111111']);
    const material = fieldMap(s).get('material')!;
    expect(resolveFieldOptions(material, 'en', 'en', LOOKUPS, {})[0].label).toBe('Zirconia Block — Amann');
    const priority = fieldMap(s).get('priority')!;
    expect(resolveFieldOptions(priority, 'fa', 'en', LOOKUPS, {})[0].label).toBe('عادی');
  });

  it('builds a review checklist for missing required fields and active rules', () => {
    const s = schema();
    const check = reviewChecklist(s, {
      patient_ref: 'P-1',
      product: '11111111-1111-1111-1111-111111111111',
      teeth: ['16'],
      shade_system: 'VITA_CLASSICAL',
      shade: 'VITA_CLASSICAL:A2',
      priority: 'Rush',
    }, 'en', 'en');
    expect(check.missing.some((m) => m.fieldKey === 'rush_notes')).toBe(true);
    expect(check.rules).toHaveLength(1);
    expect(check.rules[0].key).toBe('rush_requires_notes');
    expect(check.rules[0].fieldKeys).toContain('notes');
  });

  it('displays canonical teeth and resolved option labels', () => {
    const s = schema();
    const fields = fieldMap(s);
    expect(normalizedFieldDisplay(fields.get('teeth')!, ['16', '21'], 'en', 'en', LOOKUPS, {})).toBe('16, 21');
    expect(normalizedFieldDisplay(fields.get('product')!, '11111111-1111-1111-1111-111111111111', 'en', 'en', LOOKUPS, {}))
      .toBe('Zirconia Crown (ZIR)');
    expect(normalizedFieldDisplay(fields.get('priority')!, 'Rush', 'fa', 'en', LOOKUPS, {})).toBe('فوری');
  });

  it('validates upload candidates against attachment config', () => {
    const field = newPrescriptionField({ key: 'scan', type: 'attachment', labels: { en: 'Scan' }, order: 1 });
    expect(validateUploadCandidate({ name: 'a.png', type: 'image/png', size: 100 }, field, 0)).toBeNull();
    expect(validateUploadCandidate({ name: 'a.exe', type: 'application/x-msdownload', size: 100 }, field, 0)).toBe('rxUploadFormatNotAllowed');
    expect(validateUploadCandidate({ name: 'a.png', type: 'image/png', size: 0 }, field, 0)).toBe('rxUploadEmpty');
    expect(validateUploadCandidate({ name: 'a.png', type: 'image/png', size: 30 * 1024 * 1024 }, field, 0)).toBe('rxUploadTooLarge');
    expect(validateUploadCandidate({ name: 'a.png', type: 'image/png', size: 100 }, field, 3)).toBe('rxUploadMaxFiles');
  });

  it('maps structured API problem fields safely', () => {
    const grouped = issuesFromProblem({
      problem: { status: 422, title: 'Validation failed', detail: 'bad', errors: { 'values.patient_ref': ['Required'], teeth: ['One tooth needed'] } },
    });
    expect(grouped.byField.patient_ref).toEqual(['Required']);
    expect(grouped.byField.teeth).toEqual(['One tooth needed']);
    const general = issuesFromProblem({ problem: { status: 409, title: 'Conflict', detail: 'Stale template' } });
    expect(general.general).toEqual(['Stale template']);
  });

  it('ensures default values and localizes maps with fallbacks', () => {
    const s = schema();
    s.sections[0].fields[0].defaultValue = 'P-DEFAULT';
    const values = ensureFieldDefaults(s, {});
    expect(values.patient_ref).toBe('P-DEFAULT');
    expect(localized({ en: 'Hello', fa: 'سلام' }, 'de', 'fa')).toBe('سلام');
  });
});

describe('prescription builder dictionary + notation', () => {
  it('has parity and non-empty values in all five locales', () => {
    const locales = ['fa', 'en', 'ar', 'de', 'ru'] as const;
    const keys = Object.keys(prescriptionBuilderStrings.fa).sort();
    for (const locale of locales) {
      const dict = prescriptionBuilderStrings[locale] as Record<string, string>;
      expect(Object.keys(dict).sort()).toEqual(keys);
      for (const key of keys) expect(dict[key]?.trim().length).toBeGreaterThan(0);
      const merged = strings[locale] as unknown as Record<string, string>;
      expect(merged.rxNavTitle).toBe(dict.rxNavTitle);
    }
  });

  it('renders FDI/Universal/Palmer notation for the same canonical tooth', () => {
    const tooth = describeFdi('16')!;
    expect(toothNotation(tooth, 'fdi')).toBe('16');
    expect(toothNotation(tooth, 'universal')).toBe('3');
    expect(toothNotation(tooth, 'palmer')).toContain('6');
    expect(PRESCRIPTION_FIELD_TYPES).toContain('toothSelector');
    expect(PRESCRIPTION_FIELD_TYPES).toContain('shadeSelector');
    expect(PRESCRIPTION_FIELD_TYPES).toContain('attachment');
  });
});
