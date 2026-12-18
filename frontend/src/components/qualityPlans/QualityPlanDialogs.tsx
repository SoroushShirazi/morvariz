// Module 07: template builder, plan definition and stage dialogs.
import { useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import {
  Button, Dialog, ErrorBox, Field, SecondaryButton, SegmentedControl, Select, TextArea, TextInput,
} from '../ui';
import {
  CRITICALITIES, EVIDENCE_RULES, FAILURE_CATEGORIES, FIELD_TYPES, GATE_BEHAVIORS,
  MEASUREMENT_UNITS, QUALITY_PERMISSIONS, RULE_KINDS,
} from './shared';
import type {
  InspectionTemplateView, QualityPlanView, QualityStage, QualityTemplateField,
  QualityTemplateSchema, QualityTemplateSection,
} from './types';

export interface TemplateSavePayload {
  name: string;
  code: string;
  description: string;
  category: string;
  changeReason: string;
  schema: QualityTemplateSchema;
}

export interface PlanSavePayload {
  code: string;
  name: string;
  description: string;
  priority: number;
  isMandatory: boolean;
  allowConditionalAcceptance: boolean;
  changeReason: string;
  effectiveFromUtc: string | null;
  effectiveToUtc: string | null;
  stages: { stageCode: string; templateVersionId: string; mandatory: boolean; requiresReview: boolean; gateBehavior: string }[];
  rules: { ruleKind: string; matchValue: string | null; matchId: string | null }[];
}

interface FieldDraft {
  id: string;
  code: string;
  label: string;
  type: string;
  required: boolean;
  description: string;
  unit: string;
  min: string;
  max: string;
  target: string;
  tolerance: string;
  precision: string;
  minInclusive: boolean;
  maxInclusive: boolean;
  criticality: string;
  failureCategory: string;
  evidenceRule: string;
  allowNa: boolean;
  allowConditional: boolean;
  optionsText: string;
  conditionField: string;
  conditionValue: string;
}

interface SectionDraft {
  id: string;
  title: string;
  description: string;
  order: string;
  fields: FieldDraft[];
}

const emptyField = (index: number): FieldDraft => ({
  id: `field-${index}`, code: `field${index}`, label: '', type: 'ShortText', required: true,
  description: '', unit: 'mm', min: '', max: '', target: '', tolerance: '', precision: '',
  minInclusive: true, maxInclusive: true, criticality: 'Major', failureCategory: 'Other',
  evidenceRule: 'Never', allowNa: false, allowConditional: false, optionsText: '',
  conditionField: '', conditionValue: '',
});

function fromSchema(schema?: QualityTemplateSchema | null): { sections: SectionDraft[]; reviewRequired: boolean; instructions: string } {
  if (!schema || schema.sections.length === 0) {
    return {
      sections: [{ id: 'section-1', title: '', description: '', order: '0', fields: [emptyField(1)] }],
      reviewRequired: false, instructions: '',
    };
  }
  return {
    reviewRequired: Boolean(schema.reviewRequired),
    instructions: schema.instructions ?? '',
    sections: schema.sections.map((s) => ({
      id: s.id, title: s.title, description: s.description ?? '', order: String(s.order),
      fields: (s.fields ?? []).map((f, i) => ({
        id: f.id, code: f.code, label: f.label, type: f.type, required: f.required,
        description: f.description ?? '', unit: f.unit ?? 'mm',
        min: f.min !== null && f.min !== undefined ? String(f.min) : '',
        max: f.max !== null && f.max !== undefined ? String(f.max) : '',
        target: f.target !== null && f.target !== undefined ? String(f.target) : '',
        tolerance: f.tolerance !== null && f.tolerance !== undefined ? String(f.tolerance) : '',
        precision: f.precision !== null && f.precision !== undefined ? String(f.precision) : '',
        minInclusive: f.minInclusive !== false, maxInclusive: f.maxInclusive !== false,
        criticality: f.criticality ?? 'Major', failureCategory: f.failureCategory ?? 'Other',
        evidenceRule: f.evidenceRule ?? 'Never', allowNa: Boolean(f.allowNa),
        allowConditional: Boolean(f.allowConditional),
        optionsText: (f.options ?? []).join(', '),
        conditionField: f.condition?.rules?.[0]?.field ?? '',
        conditionValue: f.condition?.rules?.[0]?.value ?? '',
        order: String(f.order ?? i),
      })),
    })),
  };
}

function numOrNull(value: string): number | null {
  if (!value.trim()) return null;
  const n = Number(value);
  return Number.isFinite(n) ? n : null;
}

function draftToSchema(sections: SectionDraft[], reviewRequired: boolean, instructions: string): QualityTemplateSchema {
  const allCodes = sections.flatMap((s) => s.fields.map((f) => f.code.trim())).filter(Boolean);
  const schemaSections: QualityTemplateSection[] = sections.map((s, si) => ({
    id: s.id.trim(), title: s.title.trim(), description: s.description.trim() || null,
    order: Number(s.order) || si,
    fields: s.fields.map((f, fi): QualityTemplateField => {
      const isSelect = ['SingleSelect', 'MultiSelect', 'Radio'].includes(f.type);
      const isNumeric = ['NumericMeasurement', 'Integer', 'Decimal', 'Rating'].includes(f.type);
      const isMeasurement = f.type === 'NumericMeasurement';
      const field: QualityTemplateField = {
        id: f.id.trim(), code: f.code.trim(), label: f.label.trim(), type: f.type,
        required: f.required, description: f.description.trim() || null,
        options: isSelect ? f.optionsText.split(',').map((o) => o.trim()).filter(Boolean) : null,
        unit: isMeasurement ? f.unit : null,
        min: isNumeric && f.min.trim() ? numOrNull(f.min) : null,
        max: isNumeric && f.max.trim() ? numOrNull(f.max) : null,
        minInclusive: isMeasurement ? f.minInclusive : null,
        maxInclusive: isMeasurement ? f.maxInclusive : null,
        precision: isNumeric && f.precision.trim() ? numOrNull(f.precision) : null,
        criticality: f.criticality, failureCategory: f.failureCategory,
        evidenceRule: f.evidenceRule, allowNa: f.type === 'PassFailNA' && f.allowNa,
        allowConditional: f.allowConditional,
        order: fi,
      };
      if (isMeasurement) {
        if (f.target.trim()) field.target = numOrNull(f.target);
        if (f.tolerance.trim()) field.tolerance = numOrNull(f.tolerance);
      }
      if (f.conditionField && f.conditionField !== f.code && allCodes.includes(f.conditionField)) {
        field.condition = {
          mode: 'All',
          rules: [{ field: f.conditionField, operator: 'Equals', value: f.conditionValue }],
        };
      }
      return field;
    }),
  }));
  return { sections: schemaSections, reviewRequired, instructions: instructions.trim() || null };
}

export function TemplateBuilderDialog({
  orgId, mode, template, busy, error, onClose, onSubmit,
}: {
  orgId: string;
  mode: 'create' | 'edit' | 'version';
  template?: InspectionTemplateView | null;
  busy: boolean;
  error: unknown;
  onClose: () => void;
  onSubmit: (payload: TemplateSavePayload) => Promise<boolean>;
}) {
  const { t } = useLang();
  const initial = fromSchema(template?.currentVersion?.schema);
  const [name, setName] = useState(template?.name ?? '');
  const [code, setCode] = useState(template?.code ?? '');
  const [description, setDescription] = useState(template?.description ?? '');
  const [category, setCategory] = useState(template?.category ?? '');
  const [changeReason, setChangeReason] = useState('');
  const [reviewRequired, setReviewRequired] = useState(initial.reviewRequired);
  const [instructions, setInstructions] = useState(initial.instructions);
  const [sections, setSections] = useState<SectionDraft[]>(initial.sections);
  const [previewMobile, setPreviewMobile] = useState<'desktop' | 'mobile'>('desktop');
  const [showPreview, setShowPreview] = useState(false);
  const [validation, setValidation] = useState<{ valid: boolean; errors: string[] } | null>(null);
  const [validating, setValidating] = useState(false);
  const [validationError, setValidationError] = useState<unknown>(null);
  const [touched, setTouched] = useState(false);

  const schema = draftToSchema(sections, reviewRequired, instructions);
  const nameValid = name.trim().length >= 2;
  const codeValid = /^[A-Za-z0-9_.-]{2,64}$/.test(code.trim());
  const canSave = !busy && nameValid && (mode !== 'create' || codeValid) && sections.length > 0;

  function updateField(si: number, fi: number, patch: Partial<FieldDraft>) {
    setSections((rows) => rows.map((s, i) => i !== si ? s : {
      ...s, fields: s.fields.map((f, j) => j !== fi ? f : { ...f, ...patch }),
    }));
    setValidation(null);
  }

  function updateSection(si: number, patch: Partial<SectionDraft>) {
    setSections((rows) => rows.map((s, i) => i === si ? { ...s, ...patch } : s));
    setValidation(null);
  }

  function addSection() {
    setSections((rows) => [...rows, {
      id: `section-${rows.length + 1}`, title: '', description: '', order: String(rows.length),
      fields: [emptyField(rows.reduce((n, s) => n + s.fields.length, 0) + 1)],
    }]);
  }

  function addField(si: number) {
    setSections((rows) => rows.map((s, i) => i !== si ? s : {
      ...s, fields: [...s.fields, emptyField(rows.reduce((n, x) => n + x.fields.length, 0) + 1)],
    }));
  }

  function removeField(si: number, fi: number) {
    setSections((rows) => rows.map((s, i) => i !== si ? s : { ...s, fields: s.fields.filter((_, j) => j !== fi) }));
  }

  function removeSection(si: number) {
    setSections((rows) => rows.filter((_, i) => i !== si));
  }

  async function validate() {
    setValidating(true); setValidationError(null); setValidation(null);
    try {
      const result = await api<{ valid: boolean; errors: string[] }>(
        `/orgs/${orgId}/quality/plan-templates/validate`,
        { method: 'POST', body: JSON.stringify({ schema }) },
      );
      setValidation({ valid: result.valid, errors: result.errors ?? [] });
    } catch (err) {
      setValidationError(err);
    } finally {
      setValidating(false);
    }
  }

  const allFieldCodes = sections.flatMap((s) => s.fields.map((f) => f.code.trim())).filter(Boolean);
  const previewFields = sections.flatMap((s) => s.fields.map((f) => ({ section: s, field: f })));

  return (
    <Dialog title={mode === 'create' ? t.qp_newTemplate : mode === 'edit' ? `${t.wf_edit} ${template?.name ?? ''}` : `${t.qp_newVersion} ${template?.name ?? ''}`} onClose={onClose} wide>
      <div className="flex max-h-[75dvh] min-w-0 flex-col gap-4 overflow-y-auto pe-1">
        {error ? <ErrorBox error={error} /> : null}
        <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
          {mode === 'create' ? (
            <Field label={t.wf_code}>
              <TextInput value={code} onChange={(e) => setCode(e.target.value)} maxLength={64} required />
            </Field>
          ) : null}
          <Field label={t.wf_name}>
            <TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={200} required />
          </Field>
          <Field label={t.qp_category}>
            <TextInput value={category} onChange={(e) => setCategory(e.target.value)} maxLength={100} />
          </Field>
          <Field label={t.wf_description}>
            <TextInput value={description} onChange={(e) => setDescription(e.target.value)} maxLength={1000} />
          </Field>
          <Field label={t.qp_changeReason}>
            <TextInput value={changeReason} onChange={(e) => setChangeReason(e.target.value)} maxLength={1000} />
          </Field>
          <label className="flex min-h-[44px] items-center gap-2 text-sm font-semibold">
            <input type="checkbox" className="h-5 w-5" checked={reviewRequired}
              onChange={(e) => setReviewRequired(e.target.checked)} />
            {t.qp_reviewRequired}
          </label>
        </div>
        <Field label={t.qp_definition}>
          <TextArea value={instructions} onChange={(e) => setInstructions(e.target.value)} maxLength={4000} rows={2} />
        </Field>

        <div className="flex flex-wrap items-center gap-2">
          <SecondaryButton type="button" onClick={addSection}>{t.qp_addSection}</SecondaryButton>
          <SecondaryButton type="button" onClick={() => setShowPreview((v) => !v)}>
            {t.qp_preview}
          </SecondaryButton>
          {showPreview ? (
            <SegmentedControl label={t.qp_preview} value={previewMobile}
              onChange={setPreviewMobile}
              options={[
                { value: 'desktop', label: t.qp_previewDesktop },
                { value: 'mobile', label: t.qp_previewMobile },
              ]} />
          ) : null}
        </div>

        {sections.map((section, si) => (
          <div key={si} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3">
            <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-[1fr_2fr_5rem_auto] sm:items-end">
              <Field label={t.wf_code}>
                <TextInput value={section.id} onChange={(e) => updateSection(si, { id: e.target.value })} maxLength={64} />
              </Field>
              <Field label={t.qp_sectionTitle}>
                <TextInput value={section.title} onChange={(e) => updateSection(si, { title: e.target.value })} maxLength={200} />
              </Field>
              <Field label={t.qp_sequence}>
                <TextInput value={section.order} onChange={(e) => updateSection(si, { order: e.target.value })} inputMode="numeric" />
              </Field>
              <SecondaryButton type="button" onClick={() => removeSection(si)} disabled={sections.length <= 1}>
                {t.qp_archive}
              </SecondaryButton>
            </div>
            <div className="mt-2 min-w-0">
              <Field label={t.wf_description}>
                <TextInput value={section.description} onChange={(e) => updateSection(si, { description: e.target.value })} maxLength={1000} />
              </Field>
            </div>
            <div className="mt-3 flex flex-col gap-3">
              {section.fields.map((field, fi) => {
                const isSelect = ['SingleSelect', 'MultiSelect', 'Radio'].includes(field.type);
                const isNumeric = ['NumericMeasurement', 'Integer', 'Decimal', 'Rating'].includes(field.type);
                const isMeasurement = field.type === 'NumericMeasurement';
                return (
                  <div key={fi} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-3">
                    <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2">
                      <Field label={t.qp_fieldCode}>
                        <TextInput value={field.code} onChange={(e) => updateField(si, fi, { code: e.target.value.trim() })} maxLength={64} />
                      </Field>
                      <Field label={t.qp_fieldLabel}>
                        <TextInput value={field.label} onChange={(e) => updateField(si, fi, { label: e.target.value })} maxLength={200} />
                      </Field>
                      <Field label={t.qp_fieldType}>
                        <Select value={field.type} onChange={(e) => updateField(si, fi, { type: e.target.value })}>
                          {FIELD_TYPES.map((type) => <option key={type} value={type}>{type}</option>)}
                        </Select>
                      </Field>
                      <Field label={t.qp_criticality}>
                        <Select value={field.criticality} onChange={(e) => updateField(si, fi, { criticality: e.target.value })}>
                          {CRITICALITIES.map((c) => <option key={c} value={c}>{c}</option>)}
                        </Select>
                      </Field>
                      <Field label={t.qp_failureCategory}>
                        <Select value={field.failureCategory} onChange={(e) => updateField(si, fi, { failureCategory: e.target.value })}>
                          {FAILURE_CATEGORIES.map((c) => <option key={c} value={c}>{c}</option>)}
                        </Select>
                      </Field>
                      <Field label={t.qp_evidenceRule}>
                        <Select value={field.evidenceRule} onChange={(e) => updateField(si, fi, { evidenceRule: e.target.value })}>
                          {EVIDENCE_RULES.map((r) => <option key={r} value={r}>{r}</option>)}
                        </Select>
                      </Field>
                      {isSelect ? (
                        <div className="sm:col-span-2">
                          <Field label={t.qp_options}>
                            <TextInput value={field.optionsText} onChange={(e) => updateField(si, fi, { optionsText: e.target.value })} />
                          </Field>
                        </div>
                      ) : null}
                      {isMeasurement ? (
                        <>
                          <Field label={t.qp_unit}>
                            <Select value={field.unit} onChange={(e) => updateField(si, fi, { unit: e.target.value })}>
                              {MEASUREMENT_UNITS.map((u) => <option key={u} value={u}>{u}</option>)}
                            </Select>
                          </Field>
                          <Field label={t.qp_precision}>
                            <TextInput value={field.precision} inputMode="numeric" onChange={(e) => updateField(si, fi, { precision: e.target.value })} />
                          </Field>
                          <Field label={t.qp_target}>
                            <TextInput value={field.target} inputMode="decimal" onChange={(e) => updateField(si, fi, { target: e.target.value })} />
                          </Field>
                          <Field label={t.qp_tolerance}>
                            <TextInput value={field.tolerance} inputMode="decimal" onChange={(e) => updateField(si, fi, { tolerance: e.target.value })} />
                          </Field>
                        </>
                      ) : null}
                      {isNumeric ? (
                        <>
                          <Field label={t.qp_min}>
                            <TextInput value={field.min} inputMode="decimal" onChange={(e) => updateField(si, fi, { min: e.target.value })} />
                          </Field>
                          <Field label={t.qp_max}>
                            <TextInput value={field.max} inputMode="decimal" onChange={(e) => updateField(si, fi, { max: e.target.value })} />
                          </Field>
                        </>
                      ) : null}
                      <Field label={t.qp_conditionField}>
                        <Select value={field.conditionField} onChange={(e) => updateField(si, fi, { conditionField: e.target.value })}>
                          <option value="">—</option>
                          {allFieldCodes.filter((c) => c && c !== field.code).map((c) => <option key={c} value={c}>{c}</option>)}
                        </Select>
                      </Field>
                      <Field label={t.qp_conditionValue}>
                        <TextInput value={field.conditionValue} disabled={!field.conditionField}
                          onChange={(e) => updateField(si, fi, { conditionValue: e.target.value })} />
                      </Field>
                    </div>
                    <div className="mt-2 flex flex-wrap items-center gap-x-4 gap-y-1">
                      <label className="flex min-h-[44px] items-center gap-2 text-sm">
                        <input type="checkbox" className="h-5 w-5" checked={field.required}
                          onChange={(e) => updateField(si, fi, { required: e.target.checked })} />
                        {t.qp_required}
                      </label>
                      {isMeasurement ? (
                        <>
                          <label className="flex min-h-[44px] items-center gap-2 text-sm">
                            <input type="checkbox" className="h-5 w-5" checked={field.minInclusive}
                              onChange={(e) => updateField(si, fi, { minInclusive: e.target.checked })} />
                            {t.qp_minInclusive}
                          </label>
                          <label className="flex min-h-[44px] items-center gap-2 text-sm">
                            <input type="checkbox" className="h-5 w-5" checked={field.maxInclusive}
                              onChange={(e) => updateField(si, fi, { maxInclusive: e.target.checked })} />
                            {t.qp_maxInclusive}
                          </label>
                        </>
                      ) : null}
                      {field.type === 'PassFailNA' ? (
                        <label className="flex min-h-[44px] items-center gap-2 text-sm">
                          <input type="checkbox" className="h-5 w-5" checked={field.allowNa}
                            onChange={(e) => updateField(si, fi, { allowNa: e.target.checked })} />
                          {t.qp_allowNa}
                        </label>
                      ) : null}
                      <label className="flex min-h-[44px] items-center gap-2 text-sm">
                        <input type="checkbox" className="h-5 w-5" checked={field.allowConditional}
                          onChange={(e) => updateField(si, fi, { allowConditional: e.target.checked })} />
                        {t.qp_allowConditional}
                      </label>
                      <SecondaryButton type="button" onClick={() => removeField(si, fi)}
                        disabled={section.fields.length <= 1}>
                        {t.wf_cancel}
                      </SecondaryButton>
                    </div>
                  </div>
                );
              })}
              <div>
                <SecondaryButton type="button" onClick={() => addField(si)}>{t.qp_addField}</SecondaryButton>
              </div>
            </div>
          </div>
        ))}

        {showPreview ? (
          <div className={`min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 ${previewMobile === 'mobile' ? 'mx-auto w-full max-w-[380px]' : ''}`}>
            <h3 className="mb-2 font-display text-sm font-bold">{t.qp_preview}</h3>
            {previewFields.length === 0 ? <p className="text-sm st-mute">{t.qp_none}</p> : (
              <div className="flex flex-col gap-3">
                {previewFields.map(({ field }, idx) => (
                  <div key={`${field.code}-${idx}`} className="min-w-0">
                    <div className="mb-1 text-sm font-semibold">
                      {field.label || field.code || t.qp_field}
                      {field.required ? <span aria-hidden className="ms-1 st-err">*</span> : null}
                    </div>
                    {field.type === 'LongText' ? (
                      <TextArea disabled rows={2} aria-label={field.label || field.code} />
                    ) : ['SingleSelect', 'Radio'].includes(field.type) ? (
                      <Select disabled aria-label={field.label || field.code}>
                        <option value="">—</option>
                        {field.optionsText.split(',').map((o) => o.trim()).filter(Boolean).map((o) => <option key={o} value={o}>{o}</option>)}
                      </Select>
                    ) : field.type === 'NumericMeasurement' ? (
                      <div className="flex min-w-0 gap-2">
                        <TextInput disabled inputMode="decimal" aria-label={field.label || field.code} />
                        <Select disabled aria-label={t.qp_unit} value={field.unit} className="w-24">
                          <option value={field.unit}>{field.unit}</option>
                        </Select>
                      </div>
                    ) : ['Boolean', 'Checkbox'].includes(field.type) ? (
                      <label className="flex min-h-[44px] items-center gap-2 text-sm">
                        <input type="checkbox" disabled className="h-5 w-5" /> {t.wf_yes}
                      </label>
                    ) : (
                      <TextInput disabled aria-label={field.label || field.code} />
                    )}
                    {field.type === 'NumericMeasurement' ? (
                      <p className="mt-1 text-xs st-mute">
                        {t.qp_target}: {field.target || '—'} {field.unit} · {t.qp_tolerance}: {field.tolerance || '—'} {field.unit}
                      </p>
                    ) : null}
                  </div>
                ))}
              </div>
            )}
          </div>
        ) : null}

        {validation ? (
          <div role="status" className={`rounded-[var(--r-sm)] border p-3 text-sm ${validation.valid ? 'border-[var(--ok)] text-[var(--ok)]' : 'border-[var(--err)] text-[var(--err)]'}`}>
            {validation.valid ? t.qp_schemaValid : (
              <ul className="list-disc space-y-1 ps-5">{validation.errors.map((e, i) => <li key={i}>{e}</li>)}</ul>
            )}
          </div>
        ) : null}
        {validationError ? <ErrorBox error={validationError} /> : null}
        {touched && !nameValid ? <p role="alert" className="text-xs st-err">{t.wf_invalidForm}</p> : null}
        <div className="flex flex-wrap justify-end gap-2 border-t border-[var(--border)] pt-3">
          <SecondaryButton type="button" onClick={() => void validate()} disabled={validating}>
            {validating ? t.loading : t.qp_validate}
          </SecondaryButton>
          <SecondaryButton type="button" onClick={onClose}>{t.wf_cancel}</SecondaryButton>
          <Button type="button" disabled={!canSave}
            onClick={() => {
              setTouched(true);
              if (!canSave) return;
              void onSubmit({ name: name.trim(), code: code.trim().toUpperCase(), description, category, changeReason, schema });
            }}>
            {busy ? t.loading : t.wf_save}
          </Button>
        </div>
      </div>
    </Dialog>
  );
}

export function PlanDialog({
  mode, plan, stages, templates, busy, error, onClose, onSubmit,
}: {
  mode: 'create' | 'edit';
  plan?: QualityPlanView | null;
  stages: QualityStage[];
  templates: InspectionTemplateView[];
  busy: boolean;
  error: unknown;
  onClose: () => void;
  onSubmit: (payload: PlanSavePayload) => Promise<boolean>;
}) {
  const { t } = useLang();
  const version = plan?.currentVersion;
  const publishedTemplates = templates
    .filter((tpl) => tpl.currentVersion?.status === 'Published')
    .map((tpl) => ({
      templateId: tpl.templateId, label: `${tpl.name} v${tpl.currentVersion!.versionNumber}`,
      templateVersionId: tpl.currentVersion!.templateVersionId,
    }));
  const [code, setCode] = useState(plan?.code ?? '');
  const [name, setName] = useState(plan?.name ?? '');
  const [description, setDescription] = useState(plan?.description ?? '');
  const [priority, setPriority] = useState(String(version?.priority ?? 10));
  const [isMandatory, setIsMandatory] = useState(version?.isMandatory ?? true);
  const [allowConditional, setAllowConditional] = useState(version?.allowConditionalAcceptance ?? false);
  const [changeReason, setChangeReason] = useState(version?.changeReason ?? '');
  const [bindings, setBindings] = useState<PlanSavePayload['stages']>(() => {
    if (version?.stages?.length) {
      return version.stages.map((s) => ({
        stageCode: s.stageCode, templateVersionId: s.templateVersionId, mandatory: s.mandatory,
        requiresReview: s.requiresReview, gateBehavior: s.gateBehavior,
      }));
    }
    const firstStage = stages.find((s) => s.isActive)?.code ?? stages[0]?.code ?? '';
    return firstStage && publishedTemplates[0] ? [{
      stageCode: firstStage, templateVersionId: publishedTemplates[0].templateVersionId,
      mandatory: true, requiresReview: false, gateBehavior: 'BeforeRelease',
    }] : [];
  });
  const [rules, setRules] = useState<{ ruleKind: string; matchValue: string }[]>(() =>
    (version?.rules ?? []).map((r) => ({ ruleKind: r.ruleKind, matchValue: r.matchValue ?? '' })));
  const [touched, setTouched] = useState(false);
  const codeValid = /^[A-Za-z0-9_.-]{2,64}$/.test(code.trim());
  const nameValid = name.trim().length >= 2;
  const bindingsValid = bindings.length > 0 && bindings.every((b) => b.stageCode && b.templateVersionId);
  const canSave = !busy && bindingsValid && (mode !== 'create' || (codeValid && nameValid));

  function addBinding() {
    const firstStage = stages.find((s) => s.isActive)?.code ?? stages[0]?.code ?? '';
    if (!firstStage || !publishedTemplates[0]) return;
    setBindings((rows) => [...rows, {
      stageCode: firstStage, templateVersionId: publishedTemplates[0].templateVersionId,
      mandatory: true, requiresReview: false, gateBehavior: 'BeforeRelease',
    }]);
  }

  function submit() {
    setTouched(true);
    if (!canSave) return;
    const definitionRules = rules.map((r) => {
      const value = r.ruleKind === 'Default' ? null : r.matchValue.trim() || null;
      const isIdKind = r.ruleKind === 'WorkCenter' || r.ruleKind === 'CaseOverride';
      const matchId = isIdKind && value && /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(value)
        ? value : null;
      return { ruleKind: r.ruleKind, matchValue: value, matchId };
    });
    void onSubmit({
      code: code.trim().toUpperCase(), name: name.trim(), description, priority: Number(priority) || 0,
      isMandatory, allowConditionalAcceptance: allowConditional, changeReason,
      effectiveFromUtc: version?.effectiveFromUtc ?? null, effectiveToUtc: version?.effectiveToUtc ?? null,
      stages: bindings, rules: definitionRules,
    });
  }

  return (
    <Dialog title={mode === 'create' ? t.qp_newPlan : `${t.wf_edit} ${plan?.name ?? ''}`} onClose={onClose} wide>
      <div className="flex max-h-[75dvh] min-w-0 flex-col gap-4 overflow-y-auto pe-1">
        {error ? <ErrorBox error={error} /> : null}
        <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
          {mode === 'create' ? (
            <>
              <Field label={t.wf_code}>
                <TextInput value={code} onChange={(e) => setCode(e.target.value)} maxLength={64} required />
              </Field>
              <Field label={t.wf_name}>
                <TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={200} required />
              </Field>
              <div className="sm:col-span-2">
                <Field label={t.wf_description}>
                  <TextInput value={description} onChange={(e) => setDescription(e.target.value)} maxLength={2000} />
                </Field>
              </div>
            </>
          ) : null}
          <Field label={t.qp_priority}>
            <TextInput value={priority} onChange={(e) => setPriority(e.target.value)} inputMode="numeric" />
          </Field>
          <Field label={t.qp_changeReason}>
            <TextInput value={changeReason} onChange={(e) => setChangeReason(e.target.value)} maxLength={1000} />
          </Field>
          <label className="flex min-h-[44px] items-center gap-2 text-sm font-semibold">
            <input type="checkbox" className="h-5 w-5" checked={isMandatory}
              onChange={(e) => setIsMandatory(e.target.checked)} />
            {t.qp_mandatory}
          </label>
          <label className="flex min-h-[44px] items-center gap-2 text-sm font-semibold">
            <input type="checkbox" className="h-5 w-5" checked={allowConditional}
              onChange={(e) => setAllowConditional(e.target.checked)} />
            {t.qp_conditionalAllowed}
          </label>
        </div>

        <div>
          <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
            <h3 className="font-display text-sm font-bold">{t.qp_stageBindings}</h3>
            <SecondaryButton type="button" onClick={addBinding}
              disabled={stages.length === 0 || publishedTemplates.length === 0}>
              {t.qp_addStageBinding}
            </SecondaryButton>
          </div>
          {stages.length === 0 || publishedTemplates.length === 0 ? (
            <p className="text-xs st-warn">{t.wf_invalidForm}</p>
          ) : null}
          <div className="flex flex-col gap-2">
            {bindings.map((binding, i) => (
              <div key={i} className="grid min-w-0 grid-cols-1 gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2 sm:grid-cols-2">
                <Field label={t.qp_selectStage}>
                  <Select value={binding.stageCode} onChange={(e) => setBindings((rows) => rows.map((x, j) => j === i ? { ...x, stageCode: e.target.value } : x))}>
                    {stages.map((s) => <option key={s.stageId} value={s.code}>{s.code} — {s.name}</option>)}
                  </Select>
                </Field>
                <Field label={t.qp_selectTemplate}>
                  <Select value={binding.templateVersionId} onChange={(e) => setBindings((rows) => rows.map((x, j) => j === i ? { ...x, templateVersionId: e.target.value } : x))}>
                    {publishedTemplates.map((tpl) => <option key={tpl.templateVersionId} value={tpl.templateVersionId}>{tpl.label}</option>)}
                  </Select>
                </Field>
                <Field label={t.qp_gateBehavior}>
                  <Select value={binding.gateBehavior} onChange={(e) => setBindings((rows) => rows.map((x, j) => j === i ? { ...x, gateBehavior: e.target.value } : x))}>
                    {GATE_BEHAVIORS.map((g) => <option key={g} value={g}>{g}</option>)}
                  </Select>
                </Field>
                <div className="flex flex-wrap items-center gap-3">
                  <label className="flex min-h-[44px] items-center gap-2 text-sm">
                    <input type="checkbox" className="h-5 w-5" checked={binding.mandatory}
                      onChange={(e) => setBindings((rows) => rows.map((x, j) => j === i ? { ...x, mandatory: e.target.checked } : x))} />
                    {t.qp_mandatory}
                  </label>
                  <label className="flex min-h-[44px] items-center gap-2 text-sm">
                    <input type="checkbox" className="h-5 w-5" checked={binding.requiresReview}
                      onChange={(e) => setBindings((rows) => rows.map((x, j) => j === i ? { ...x, requiresReview: e.target.checked } : x))} />
                    {t.qp_reviewRequired}
                  </label>
                  <SecondaryButton type="button" onClick={() => setBindings((rows) => rows.filter((_, j) => j !== i))}>
                    {t.wf_cancel}
                  </SecondaryButton>
                </div>
              </div>
            ))}
          </div>
        </div>

        <div>
          <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
            <h3 className="font-display text-sm font-bold">{t.qp_rules}</h3>
            <SecondaryButton type="button" onClick={() => setRules((rows) => [...rows, { ruleKind: 'ProductCategory', matchValue: '' }])}>
              {t.qp_addRule}
            </SecondaryButton>
          </div>
          <div className="flex flex-col gap-2">
            {rules.map((rule, i) => (
              <div key={i} className="grid min-w-0 grid-cols-1 gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2 sm:grid-cols-[1fr_1fr_auto] sm:items-end">
                <Field label={t.qp_ruleKind}>
                  <Select value={rule.ruleKind} onChange={(e) => setRules((rows) => rows.map((x, j) => j === i ? { ...x, ruleKind: e.target.value } : x))}>
                    {RULE_KINDS.map((k) => <option key={k} value={k}>{k}</option>)}
                  </Select>
                </Field>
                <Field label={t.qp_matchValue}>
                  <TextInput value={rule.matchValue} disabled={rule.ruleKind === 'Default'}
                    onChange={(e) => setRules((rows) => rows.map((x, j) => j === i ? { ...x, matchValue: e.target.value } : x))} maxLength={200} />
                </Field>
                <SecondaryButton type="button" onClick={() => setRules((rows) => rows.filter((_, j) => j !== i))}>
                  {t.wf_cancel}
                </SecondaryButton>
              </div>
            ))}
          </div>
        </div>

        {touched && !bindingsValid ? <p role="alert" className="text-xs st-err">{t.wf_invalidForm}</p> : null}
        <div className="flex flex-wrap justify-end gap-2 border-t border-[var(--border)] pt-3">
          <SecondaryButton type="button" onClick={onClose}>{t.wf_cancel}</SecondaryButton>
          <Button type="button" disabled={!canSave} onClick={submit}>{busy ? t.loading : t.wf_save}</Button>
        </div>
      </div>
    </Dialog>
  );
}

export function StageDialog({
  stage, busy, error, onClose, onSubmit,
}: {
  stage?: QualityStage | null;
  busy: boolean;
  error: unknown;
  onClose: () => void;
  onSubmit: (payload: Record<string, unknown>) => Promise<boolean>;
}) {
  const { t } = useLang();
  const [code, setCode] = useState(stage?.code ?? '');
  const [name, setName] = useState(stage?.name ?? '');
  const [description, setDescription] = useState(stage?.description ?? '');
  const [sequence, setSequence] = useState(String(stage?.sequence ?? 0));
  const [gateBehavior, setGateBehavior] = useState(stage?.gateBehavior ?? 'BeforeRelease');
  const [isMandatory, setIsMandatory] = useState(stage?.isMandatory ?? true);
  const [requiresApproval, setRequiresApproval] = useState(stage?.requiresApproval ?? false);
  const [isActive, setIsActive] = useState(stage?.isActive ?? true);
  const [requiredPermission, setRequiredPermission] = useState(stage?.requiredPermission ?? '');
  const [touched, setTouched] = useState(false);
  const codeValid = /^[A-Za-z0-9_.-]{2,64}$/.test(code.trim());
  const nameValid = name.trim().length >= 2;
  const canSave = !busy && codeValid && nameValid;

  return (
    <Dialog title={stage ? `${t.wf_edit} ${stage.name}` : t.qp_newStage} onClose={onClose} wide>
      <div className="flex max-h-[75dvh] flex-col gap-3 overflow-y-auto pe-1">
        {error ? <ErrorBox error={error} /> : null}
        <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
          <Field label={t.qp_stageCode}>
            <TextInput value={code} onChange={(e) => setCode(e.target.value)} maxLength={64} required />
          </Field>
          <Field label={t.wf_name}>
            <TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={150} required />
          </Field>
          <div className="sm:col-span-2">
            <Field label={t.wf_description}>
              <TextArea value={description} onChange={(e) => setDescription(e.target.value)} rows={2} maxLength={1000} />
            </Field>
          </div>
          <Field label={t.qp_sequence}>
            <TextInput value={sequence} onChange={(e) => setSequence(e.target.value)} inputMode="numeric" />
          </Field>
          <Field label={t.qp_gateBehavior}>
            <Select value={gateBehavior} onChange={(e) => setGateBehavior(e.target.value)}>
              {GATE_BEHAVIORS.map((g) => <option key={g} value={g}>{g}</option>)}
            </Select>
          </Field>
          <Field label={t.qp_requiredPermission}>
            <Select value={requiredPermission} onChange={(e) => setRequiredPermission(e.target.value)}>
              <option value="">—</option>
              {QUALITY_PERMISSIONS.map((p) => <option key={p} value={p}>{p}</option>)}
            </Select>
          </Field>
          <div className="flex flex-col gap-1">
            <label className="flex min-h-[44px] items-center gap-2 text-sm">
              <input type="checkbox" className="h-5 w-5" checked={isMandatory}
                onChange={(e) => setIsMandatory(e.target.checked)} />{t.qp_mandatory}
            </label>
            <label className="flex min-h-[44px] items-center gap-2 text-sm">
              <input type="checkbox" className="h-5 w-5" checked={requiresApproval}
                onChange={(e) => setRequiresApproval(e.target.checked)} />{t.qp_requiresApproval}
            </label>
            <label className="flex min-h-[44px] items-center gap-2 text-sm">
              <input type="checkbox" className="h-5 w-5" checked={isActive}
                onChange={(e) => setIsActive(e.target.checked)} />{t.qp_isActive}
            </label>
          </div>
        </div>
        {touched && !canSave ? <p role="alert" className="text-xs st-err">{t.wf_invalidForm}</p> : null}
        <div className="flex flex-wrap justify-end gap-2 border-t border-[var(--border)] pt-3">
          <SecondaryButton type="button" onClick={onClose}>{t.wf_cancel}</SecondaryButton>
          <Button type="button" disabled={!canSave} onClick={() => {
            setTouched(true);
            if (!canSave) return;
            void onSubmit({
              code: code.trim().toUpperCase(), name: name.trim(), description,
              sequence: Number(sequence) || 0, productCategory: null, processKey: null,
              isMandatory, requiresApproval, gateBehavior,
              requiredSkillId: stage?.requiredSkillId ?? null,
              minProficiencyOrdinal: stage?.minProficiencyOrdinal ?? null,
              requiredCertificationTypeId: stage?.requiredCertificationTypeId ?? null,
              requiredPermission: requiredPermission || null, isActive,
              prerequisiteStageIds: stage?.prerequisiteStageIds ?? [],
              expectedRowVersion: stage?.rowVersion ?? null,
            });
          }}>{busy ? t.loading : t.wf_save}</Button>
        </div>
      </div>
    </Dialog>
  );
}
