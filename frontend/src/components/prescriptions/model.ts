// Module 03: declarative smart prescription template model + API contracts.
// Mirrors the backend schema/contracts 1:1; template schema is data only and
// never contains executable code.

export type PrescriptionValueMap = Record<string, unknown>;
export type PrescriptionLocalizedMap = Record<string, string>;

export interface PrescriptionCondition {
  field?: string | null;
  operator?: string | null;
  value?: string | null;
  values?: string[] | null;
  combinator?: string | null;
  children?: PrescriptionCondition[] | null;
}

export interface PrescriptionOptionSchema {
  value: string;
  labels: PrescriptionLocalizedMap;
  isActive: boolean;
}

export interface PrescriptionFieldValidationSchema {
  minLength?: number | null;
  maxLength?: number | null;
  min?: number | null;
  max?: number | null;
  decimalPlaces?: number | null;
  minItems?: number | null;
  maxItems?: number | null;
  minDate?: string | null;
  maxDate?: string | null;
}

export interface PrescriptionAttachmentConfigSchema {
  category?: string | null;
  allowedContentTypes: string[];
  maxFiles: number;
  maxFileSizeBytes: number;
}

export interface PrescriptionFieldSchema {
  key: string;
  type: string;
  labels: PrescriptionLocalizedMap;
  helpTexts: PrescriptionLocalizedMap;
  placeholders: PrescriptionLocalizedMap;
  required: boolean;
  order: number;
  multiple: boolean;
  defaultValue?: string | null;
  binding?: string | null;
  optionsSource?: string | null;
  optionsFilter?: string | null;
  shadeSystemFieldKey?: string | null;
  options: PrescriptionOptionSchema[];
  validation?: PrescriptionFieldValidationSchema | null;
  visibility?: PrescriptionCondition | null;
  requiredWhen?: PrescriptionCondition | null;
  attachment?: PrescriptionAttachmentConfigSchema | null;
}

export interface PrescriptionSectionSchema {
  key: string;
  labels: PrescriptionLocalizedMap;
  helpTexts: PrescriptionLocalizedMap;
  order: number;
  fields: PrescriptionFieldSchema[];
}

export interface PrescriptionFieldRuleSchema {
  key: string;
  when?: PrescriptionCondition | null;
  requiredFields: string[];
  forbiddenFields: string[];
  message: PrescriptionLocalizedMap;
}

export interface PrescriptionTemplateSchema {
  schemaVersion: number;
  name: string;
  description: string;
  nameTranslations: PrescriptionLocalizedMap;
  descriptionTranslations: PrescriptionLocalizedMap;
  defaultLanguage: string;
  supportedLanguages: string[];
  productCategory: string;
  sections: PrescriptionSectionSchema[];
  rules: PrescriptionFieldRuleSchema[];
}

export interface PrescriptionValidationIssue {
  path: string;
  code: string;
  message: string;
  fieldKey?: string | null;
}

export interface PrescriptionTemplateSummary {
  templateId: string;
  orgId: string;
  code: string;
  name: string;
  description: string;
  productCategory: string;
  defaultLanguage: string;
  supportedLanguages: string[];
  status: string;
  currentPublishedVersionId?: string | null;
  currentPublishedVersionNumber?: number | null;
  draftVersionId?: string | null;
  draftVersionNumber?: number | null;
  sectionCount: number;
  fieldCount: number;
  createdAtUtc: string;
  updatedAtUtc: string;
  archivedAtUtc?: string | null;
}

export interface PrescriptionTemplateVersionSummary {
  versionId: string;
  versionNumber: number;
  status: string;
  schemaHash: string;
  versionNotes?: string | null;
  publishedByMembershipId?: string | null;
  publishedAtUtc?: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
  sectionCount: number;
  fieldCount: number;
}

export interface PrescriptionTemplateVersionDetail {
  versionId: string;
  templateId: string;
  orgId: string;
  templateCode: string;
  versionNumber: number;
  status: string;
  schema: PrescriptionTemplateSchema;
  schemaHash: string;
  versionNotes?: string | null;
  publishedByMembershipId?: string | null;
  publishedAtUtc?: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface PrescriptionTemplateDetails {
  template: PrescriptionTemplateSummary;
  draft?: PrescriptionTemplateVersionDetail | null;
  published?: PrescriptionTemplateVersionDetail | null;
}

export interface PrescriptionTemplateValidateView {
  valid: boolean;
  errors: PrescriptionValidationIssue[];
  warnings: PrescriptionValidationIssue[];
  sectionCount: number;
  fieldCount: number;
  bindings: string[];
  missingPublishBindings: string[];
}

export interface PrescriptionTemplatePreviewView {
  valid: boolean;
  source: string;
  versionNumber: number;
  errors: PrescriptionValidationIssue[];
  warnings: PrescriptionValidationIssue[];
  normalizedValues: Record<string, unknown>;
  displayValues: Record<string, string>;
  hiddenFieldCount: number;
  patientRef?: string | null;
  caseLineCount: number;
}

export interface PrescriptionSchemaFieldChange {
  fieldKey: string;
  path?: string;
  kind: string;
  before?: string | null;
  after?: string | null;
  description?: string | null;
  detail?: string | null;
}

export interface PrescriptionSchemaCompatibilityNote {
  code: string;
  severity?: string;
  fieldKey?: string | null;
  message: string;
}

export interface PrescriptionSchemaDiffResult {
  fromVersionNumber: number;
  toVersionNumber: number;
  addedSections: string[];
  removedSections: string[];
  addedFields: string[];
  removedFields: string[];
  changedFields: PrescriptionSchemaFieldChange[];
  addedRules: string[];
  removedRules: string[];
  changedRules: string[];
  commonFieldsCount?: number;
  compatibility: PrescriptionSchemaCompatibilityNote[];
}

export interface PrescriptionVersionCompareView {
  fromVersionNumber: number;
  toVersionNumber: number;
  diff: PrescriptionSchemaDiffResult;
}

export interface PrescriptionFieldTypeDescriptor {
  type: string;
  category: string;
  multiple: boolean;
  requiresOptions: boolean;
  allowedBindings: string[];
}

export interface PrescriptionBindingDescriptor {
  binding: string;
  compatibleTypes: string[];
  requiredForPublish: boolean;
}

export interface PrescriptionLookupOptionView {
  optionId: string;
  kind: string;
  code: string;
  name: string;
  parentCode?: string | null;
  sortOrder: number;
  isActive: boolean;
}

export interface PrescriptionCatalogItemOption {
  itemId: string;
  code: string;
  name: string;
  category: string;
  unit: string;
  isActive: boolean;
}

export interface PrescriptionMaterialOption {
  itemId: string;
  sku: string;
  name: string;
  manufacturer?: string | null;
  category: string;
  unit: string;
  isActive: boolean;
}

export interface PrescriptionShadeSystemOption {
  code: string;
  name: string;
  sortOrder: number;
  isActive: boolean;
}

export interface PrescriptionShadeOption {
  code: string;
  name: string;
  systemCode: string;
  systemName: string;
  sortOrder: number;
  isActive: boolean;
}

export interface PrescriptionToothOption {
  code: string;
  universal: string;
  palmer: string;
  dentition: string;
  arch: string;
  kind: string;
  quadrant: number;
  position: number;
}

export interface PrescriptionLookupCatalog {
  fieldTypes: PrescriptionFieldTypeDescriptor[];
  bindings: PrescriptionBindingDescriptor[];
  productCategories: string[];
  catalogItems: PrescriptionCatalogItemOption[];
  materials: PrescriptionMaterialOption[];
  shadeSystems: PrescriptionShadeSystemOption[];
  shadeValues: PrescriptionShadeOption[];
  teeth: PrescriptionToothOption[];
  options: PrescriptionLookupOptionView[];
}

export interface PortalPrescriptionTemplateSummary {
  templateId: string;
  code: string;
  name: string;
  description: string;
  productCategory: string;
  versionId: string;
  versionNumber: number;
  defaultLanguage: string;
  supportedLanguages: string[];
  fieldCount: number;
  sectionCount: number;
  requiredAttachmentFieldCount: number;
  publishedAtUtc: string;
}

export interface PortalPrescriptionTemplateDetails {
  templateId: string;
  code: string;
  name: string;
  description: string;
  productCategory: string;
  versionId: string;
  versionNumber: number;
  defaultLanguage: string;
  supportedLanguages: string[];
  schema: PrescriptionTemplateSchema;
  lookups: PrescriptionLookupCatalog;
  publishedAtUtc: string;
}

export interface PrescriptionUploadView {
  assetId: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  version: number;
}

export interface PrescriptionDraftDetails {
  draftId: string;
  templateId: string;
  templateVersionId: string;
  templateVersionNumber: number;
  templateCode: string;
  templateName: string;
  productCategory: string;
  status: string;
  values: Record<string, unknown>;
  patientRef?: string | null;
  attachments: PrescriptionUploadView[];
  templateStale: boolean;
  currentPublishedVersionId?: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
  submittedAtUtc?: string | null;
  submissionId?: string | null;
  rowVersion: string;
}

export interface PrescriptionDraftSummary {
  draftId: string;
  templateId: string;
  templateVersionId: string;
  templateVersionNumber: number;
  templateCode: string;
  templateName: string;
  productCategory: string;
  status: string;
  patientRef?: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface PrescriptionDisplayField {
  sectionKey: string;
  sectionLabel: string;
  fieldKey: string;
  label: string;
  type: string;
  displayValue: string;
  valueJson?: string | null;
}

export interface PrescriptionAttachmentView {
  assetId: string;
  fieldKey: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  version: number;
}

export interface PrescriptionAmendmentView {
  amendmentRequestId: string;
  submissionId: string;
  caseId: string;
  templateId: string;
  templateVersionId: string;
  reason: string;
  status: string;
  requestedByMembershipId?: string | null;
  requestedAtUtc: string;
  resolvedAtUtc?: string | null;
  amendmentSubmissionId?: string | null;
}

export interface PrescriptionSubmissionDetails {
  submissionId: string;
  orgId: string;
  clinicId: string;
  caseId: string;
  caseNumber?: string | null;
  caseStatus?: string | null;
  templateId: string;
  templateCode: string;
  templateName: string;
  productCategory: string;
  templateVersionId: string;
  templateVersionNumber: number;
  templateVersionStatus: string;
  revisionNumber: number;
  parentSubmissionId?: string | null;
  isCurrent: boolean;
  status: string;
  patientRef: string;
  priority: string;
  dueDate?: string | null;
  submittedAtUtc: string;
  submittedByMembershipId?: string | null;
  values: Record<string, unknown>;
  displayValues: Record<string, string>;
  fields: PrescriptionDisplayField[];
  attachments: PrescriptionAttachmentView[];
  amendments: PrescriptionAmendmentView[];
  openAmendment?: PrescriptionAmendmentView | null;
  schema: PrescriptionTemplateSchema;
  supportedLanguages: string[];
  defaultLanguage: string;
}

export interface PrescriptionSubmissionSummary {
  submissionId: string;
  caseId: string;
  caseNumber?: string | null;
  templateId: string;
  templateCode: string;
  templateName: string;
  productCategory: string;
  templateVersionNumber: number;
  revisionNumber: number;
  status: string;
  patientRef: string;
  submittedAtUtc: string;
  isCurrent: boolean;
  hasOpenAmendment: boolean;
}

export interface PrescriptionCaseView {
  caseId: string;
  submissions: PrescriptionSubmissionDetails[];
  amendments: PrescriptionAmendmentView[];
}

export interface PagedResult<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

export interface PortalSubmissionListView {
  items: PrescriptionSubmissionSummary[];
  total: number;
  page: number;
  pageSize: number;
}

export interface PrescriptionDraftListView {
  items: PrescriptionDraftSummary[];
  total: number;
  page: number;
  pageSize: number;
}

export interface PrescriptionDraftValidationView {
  valid: boolean;
  templateStale: boolean;
  errors: PrescriptionValidationIssue[];
  warnings: PrescriptionValidationIssue[];
  displayValues: Record<string, string>;
}

export type PrescriptionTemplatePage = PagedResult<PrescriptionTemplateSummary>;

export const PRESCRIPTION_FIELD_TYPES = [
  'text', 'textarea', 'integer', 'decimal', 'number', 'date', 'datetime', 'boolean',
  'select', 'multiselect', 'radio', 'checkboxGroup', 'email', 'phone',
  'toothSelector', 'materialSelector', 'shadeSelector', 'catalogItem', 'attachment',
] as const;

export type PrescriptionFieldType = (typeof PRESCRIPTION_FIELD_TYPES)[number];

export const PRESCRIPTION_BINDINGS = [
  'patientRef', 'catalogItem', 'tooth', 'shade', 'shadeSystem', 'material',
  'quantity', 'priority', 'dueDate', 'notes', 'implantSystem', 'implantComponentRef',
] as const;

export const REQUIRED_PUBLISH_BINDINGS = ['patientRef', 'catalogItem', 'tooth', 'shade'] as const;

export const PRESCRIPTION_OPERATORS = [
  'equals', 'notEquals', 'in', 'notIn', 'exists', 'notExists', 'greaterThan', 'lessThan',
] as const;

export const PRESCRIPTION_LANGUAGES = ['fa', 'en', 'ar', 'de', 'ru'] as const;

export const ATTACHMENT_CONTENT_TYPES = [
  { type: 'application/pdf', label: 'PDF' },
  { type: 'image/png', label: 'PNG' },
  { type: 'image/jpeg', label: 'JPEG' },
  { type: 'model/stl', label: 'STL' },
  { type: 'model/obj', label: 'OBJ' },
  { type: 'model/ply', label: 'PLY' },
  { type: 'application/zip', label: 'ZIP' },
  { type: 'text/plain', label: 'TXT' },
  { type: 'model/gltf-binary', label: 'GLB' },
  { type: 'model/3mf', label: '3MF' },
] as const;

export const BINDING_TYPE_MAP: Record<string, readonly string[]> = {
  patientRef: ['text', 'textarea'],
  catalogItem: ['catalogItem'],
  tooth: ['toothSelector'],
  shade: ['shadeSelector'],
  shadeSystem: ['select'],
  material: ['materialSelector'],
  quantity: ['integer'],
  priority: ['select', 'radio'],
  dueDate: ['date'],
  notes: ['text', 'textarea'],
  implantSystem: ['text', 'textarea'],
  implantComponentRef: ['text', 'textarea'],
};

const CHOICE_TYPES = new Set(['select', 'radio', 'multiselect', 'checkboxGroup']);
const MULTI_TYPES = new Set(['multiselect', 'checkboxGroup', 'toothSelector', 'attachment']);
const NUMERIC_TYPES = new Set(['integer', 'decimal', 'number']);
const TEXT_TYPES = new Set(['text', 'textarea', 'email', 'phone']);

export function isChoiceField(type: string): boolean {
  return CHOICE_TYPES.has(type);
}

export function isMultiChoiceField(type: string): boolean {
  return type === 'multiselect' || type === 'checkboxGroup';
}

export function isMultiValueField(field: Pick<PrescriptionFieldSchema, 'type' | 'multiple'>): boolean {
  if (MULTI_TYPES.has(field.type)) {
    if (field.type === 'toothSelector' || field.type === 'attachment') return field.multiple !== false || field.type === 'attachment';
    return true;
  }
  return false;
}

export function isNumericField(type: string): boolean {
  return NUMERIC_TYPES.has(type);
}

export function isTextLikeField(type: string): boolean {
  return TEXT_TYPES.has(type);
}

export function compatibleBindingsForType(type: string): string[] {
  return PRESCRIPTION_BINDINGS.filter((binding) => (BINDING_TYPE_MAP[binding] ?? []).includes(type));
}

export function optionsSourceForType(type: string, binding?: string | null): string | null {
  if (type === 'catalogItem') return 'catalogItems';
  if (type === 'materialSelector') return 'materials';
  if (type === 'shadeSelector') return 'shadeValues';
  if (binding === 'shadeSystem') return 'shadeSystems';
  if (CHOICE_TYPES.has(type)) return 'static';
  return null;
}

export function localized(
  map: PrescriptionLocalizedMap | null | undefined,
  lang: string,
  defaultLanguage?: string,
  fallback = '',
): string {
  if (!map) return fallback;
  const order = [lang, defaultLanguage, 'en', 'fa', ...Object.keys(map)];
  const seen = new Set<string>();
  for (const code of order) {
    if (!code || seen.has(code)) continue;
    seen.add(code);
    const value = map[code];
    if (typeof value === 'string' && value.trim().length > 0) return value;
  }
  return fallback;
}

export function fieldLabel(
  field: Pick<PrescriptionFieldSchema, 'key' | 'labels'>,
  lang: string,
  defaultLanguage?: string,
): string {
  return localized(field.labels, lang, defaultLanguage, field.key);
}

export function sectionLabel(
  section: Pick<PrescriptionSectionSchema, 'key' | 'labels'>,
  lang: string,
  defaultLanguage?: string,
): string {
  return localized(section.labels, lang, defaultLanguage, section.key);
}

export function allFields(schema: PrescriptionTemplateSchema | null | undefined): PrescriptionFieldSchema[] {
  if (!schema) return [];
  return [...(schema.sections ?? [])]
    .sort((a, b) => a.order - b.order)
    .flatMap((section) => [...(section.fields ?? [])].sort((a, b) => a.order - b.order));
}

export function fieldByKey(schema: PrescriptionTemplateSchema | null | undefined, key: string): PrescriptionFieldSchema | null {
  return allFields(schema).find((field) => field.key === key) ?? null;
}

export interface NewSchemaOptions {
  name: string;
  description: string;
  productCategory: string;
  defaultLanguage: string;
  supportedLanguages: string[];
  nameTranslations?: PrescriptionLocalizedMap;
  descriptionTranslations?: PrescriptionLocalizedMap;
  sectionLabels?: PrescriptionLocalizedMap;
  sectionHelpTexts?: PrescriptionLocalizedMap;
}

function ensureLangMap(values: Partial<PrescriptionLocalizedMap>, langs: string[], fallback: string): PrescriptionLocalizedMap {
  const map: PrescriptionLocalizedMap = {};
  for (const lang of langs) {
    const value = values[lang]?.trim() || fallback;
    if (value) map[lang] = value;
  }
  return map;
}

export function newPrescriptionSchema(options: NewSchemaOptions): PrescriptionTemplateSchema {
  const langs = options.supportedLanguages.length > 0 ? options.supportedLanguages : [options.defaultLanguage];
  const nameMap = ensureLangMap(options.nameTranslations ?? {}, langs, options.name);
  const descMap = ensureLangMap(options.descriptionTranslations ?? {}, langs, options.description);
  const sectionLabels = ensureLangMap(options.sectionLabels ?? {}, langs, 'Order information');
  const sectionHelp = options.sectionHelpTexts ? { ...options.sectionHelpTexts } : {};
  return {
    schemaVersion: 1,
    name: options.name,
    description: options.description,
    nameTranslations: nameMap,
    descriptionTranslations: descMap,
    defaultLanguage: options.defaultLanguage,
    supportedLanguages: langs,
    productCategory: options.productCategory,
    sections: [
      {
        key: 'general',
        labels: sectionLabels,
        helpTexts: sectionHelp,
        order: 1,
        fields: [],
      },
    ],
    rules: [],
  };
}

export function newPrescriptionField(params: {
  key: string;
  type: string;
  labels: PrescriptionLocalizedMap;
  order: number;
  binding?: string | null;
  optionsSource?: string | null;
  required?: boolean;
  supportedLanguages?: string[];
}): PrescriptionFieldSchema {
  const type = params.type;
  const binding = params.binding ?? null;
  const source = params.optionsSource !== undefined
    ? params.optionsSource
    : optionsSourceForType(type, binding);
  const field: PrescriptionFieldSchema = {
    key: params.key,
    type,
    labels: { ...params.labels },
    helpTexts: {},
    placeholders: {},
    required: params.required ?? false,
    order: params.order,
    multiple: type === 'multiselect' || type === 'checkboxGroup' || type === 'toothSelector' || type === 'attachment',
    defaultValue: null,
    binding,
    optionsSource: source,
    optionsFilter: null,
    shadeSystemFieldKey: null,
    options: [],
    validation: null,
    visibility: null,
    requiredWhen: null,
    attachment: type === 'attachment'
      ? {
          category: 'Scan',
          allowedContentTypes: ['application/pdf', 'image/png', 'image/jpeg', 'model/stl'],
          maxFiles: 3,
          maxFileSizeBytes: 20 * 1024 * 1024,
        }
      : null,
  };
  if (type === 'select' || type === 'radio' || type === 'multiselect' || type === 'checkboxGroup') {
    if (source === 'static') {
      field.options = params.supportedLanguages
        ? makeOptionsFromLanguages(params.supportedLanguages)
        : [];
    }
  }
  if (type === 'toothSelector') {
    field.validation = { minItems: 1, maxItems: 52 };
  }
  return field;
}

export function makeOptionsFromLanguages(langs: string[]): PrescriptionOptionSchema[] {
  const labelsFor = (text: string): PrescriptionLocalizedMap => {
    const out: PrescriptionLocalizedMap = {};
    for (const lang of langs) out[lang] = text;
    return out;
  };
  // Minimal valid defaults; builder users edit labels per language.
  return [
    { value: 'option1', labels: labelsFor('Option 1'), isActive: true },
    { value: 'option2', labels: labelsFor('Option 2'), isActive: true },
  ];
}

export function conditionSummary(condition: PrescriptionCondition | null | undefined): string {
  if (!condition) return '';
  if (condition.combinator) {
    const joiner = condition.combinator === 'or' ? ' OR ' : ' AND ';
    return (condition.children ?? []).map(conditionSummary).filter(Boolean).join(joiner);
  }
  const field = condition.field ?? '?';
  const op = condition.operator ?? '?';
  if (op === 'exists' || op === 'notExists') return `${field} ${op}`;
  if (op === 'in' || op === 'notIn') return `${field} ${op} [${(condition.values ?? []).join(', ')}]`;
  return `${field} ${op} ${condition.value ?? ''}`.trim();
}

/** Deep clone helper for immutable builder edits (schema JSON is plain data). */
export function cloneSchema(schema: PrescriptionTemplateSchema): PrescriptionTemplateSchema {
  return JSON.parse(JSON.stringify(schema)) as PrescriptionTemplateSchema;
}
