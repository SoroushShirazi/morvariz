// Module 08: CAPA program settings, classifications and versioned configurable
// risk models with explicit scoring scales and non-overlapping thresholds.
import { useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import {
  Button, Dialog, ErrorBox, Field, MutationStatus, Section,
  Select, Skeleton, TextArea, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import type {
  CapaClassification, CapaRiskModel, CapaSettings, RiskModelConfiguration, RiskThreshold,
} from './types';
import { PRIORITIES, RISK_CATEGORIES, RISK_METHODS, CheckField, humanize } from './shared';

export function CapaSetupPanel({
  orgId, can,
}: { orgId: string; can: (p: string) => boolean }) {
  const { t } = useLang();
  const settings = useApi<CapaSettings>(`/orgs/${orgId}/capa/settings`);
  const classifications = useApi<CapaClassification[]>(`/orgs/${orgId}/capa/classifications`);
  const models = useApi<CapaRiskModel[]>(`/orgs/${orgId}/capa/risk-models`);
  const [classDialog, setClassDialog] = useState<CapaClassification | 'new' | null>(null);
  const [modelDialog, setModelDialog] = useState<CapaRiskModel | 'new' | null>(null);
  const manage = can('capa.settings.manage');

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <Section title={t.capa_st_settings}>
        <LoadState loading={settings.loading} error={settings.error} retry={settings.refresh} hasData={Boolean(settings.data)} />
        {settings.data ? (
          <SettingsForm key={settings.data.rowVersion} orgId={orgId} settings={settings.data} canEdit={manage}
            onSaved={() => settings.refresh()} />
        ) : null}
      </Section>

      <Section title={t.capa_st_classifications}
        action={manage ? <Button type="button" onClick={() => setClassDialog('new')}>{t.capa_st_add_class}</Button> : null}>
        <LoadState loading={classifications.loading} error={classifications.error} retry={classifications.refresh} hasData={Boolean(classifications.data)} />
        {classifications.data && classifications.data.length === 0 ? <p className="text-sm st-mute">{t.capa_none}</p> : null}
        <ul className="flex flex-col gap-2">
          {(classifications.data ?? []).map((c) => (
            <li key={c.classificationId} className="flex flex-wrap items-start justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5">
              <div className="min-w-0">
                <div className="break-words text-sm font-semibold">{c.name} <span className="font-mono text-xs st-mute">{c.code}</span></div>
                <div className="text-xs st-mute">{t.capa_st_default_priority}: {c.defaultPriority ?? '—'} · {t.capa_st_sort}: {c.sortOrder}</div>
                {c.description ? <p className="mt-1 break-words text-xs st-mute">{c.description}</p> : null}
              </div>
              <div className="flex flex-wrap items-center gap-2">
                <span className={`text-xs font-semibold tone-${c.isActive ? 'ok' : 'mute'}`}>{c.isActive ? t.capa_st_active : humanize('Inactive')}</span>
                {manage ? <Button type="button" onClick={() => setClassDialog(c)}>{t.capa_st_edit_class}</Button> : null}
              </div>
            </li>
          ))}
        </ul>
      </Section>

      <Section title={t.capa_st_risk_models}
        action={manage ? <Button type="button" onClick={() => setModelDialog('new')}>{t.capa_st_add_model}</Button> : null}>
        <LoadState loading={models.loading} error={models.error} retry={models.refresh} hasData={Boolean(models.data)} />
        {models.data && models.data.length === 0 ? <p className="text-sm st-mute">{t.capa_none}</p> : null}
        <ul className="flex flex-col gap-2">
          {(models.data ?? []).map((m) => (
            <li key={m.riskModelId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <div className="break-words text-sm font-semibold">{m.name} <span className="font-mono text-xs st-mute">{m.code} v{m.version}</span></div>
                  <div className="text-xs st-mute">{humanize(m.method)} · {t.capa_st_version}: {m.version} · {m.isActive ? t.capa_st_model_active : t.capa_st_model_inactive}</div>
                  {m.description ? <p className="mt-1 break-words text-xs st-mute">{m.description}</p> : null}
                  {m.limitations ? <p className="mt-1 break-words text-xs st-faint">{t.capa_st_limitations}: {m.limitations}</p> : null}
                </div>
                <div className="flex flex-wrap items-center gap-2">
                  {m.approvedAtUtc ? <span className="text-xs font-semibold tone-ok">{m.approvedByName ?? t.capa_rk_approve}</span> : <span className="text-xs font-semibold tone-warn">{humanize('Draft')}</span>}
                  {manage && !m.approvedAtUtc ? (
                    <ApproveModelButton orgId={orgId} id={m.riskModelId} onApproved={() => models.refresh()} />
                  ) : null}
                  {manage ? <Button type="button" onClick={() => setModelDialog(m)}>{t.capa_st_edit_model}</Button> : null}
                </div>
              </div>
              <div className="mt-2 flex flex-wrap gap-2 text-xs st-mute">
                {m.configuration.dimensions.map((d) => (
                  <span key={d.code} className="rounded border border-[var(--border)] px-2 py-1">
                    {d.label}: {d.scale.map((o) => `${o.label}=${o.ordinal}`).join(', ')}
                  </span>
                ))}
                {m.configuration.thresholds.length > 0 ? (
                  <span className="rounded border border-[var(--border)] px-2 py-1">
                    {m.configuration.thresholds.map((th) => `${th.category} ${th.minScore}-${th.maxScore}`).join(' · ')}
                  </span>
                ) : null}
              </div>
            </li>
          ))}
        </ul>
      </Section>

      {classDialog ? (
        <ClassificationDialog key={classDialog === 'new' ? 'new' : `${classDialog.classificationId}:${classDialog.rowVersion}`}
          orgId={orgId} row={classDialog === 'new' ? null : classDialog}
          onClose={() => setClassDialog(null)} onSaved={() => { setClassDialog(null); classifications.refresh(); }} />
      ) : null}
      {modelDialog ? (
        <RiskModelDialog key={modelDialog === 'new' ? 'new' : `${modelDialog.riskModelId}:${modelDialog.rowVersion}`}
          orgId={orgId} row={modelDialog === 'new' ? null : modelDialog}
          onClose={() => setModelDialog(null)} onSaved={() => { setModelDialog(null); models.refresh(); }} />
      ) : null}
    </div>
  );
}

function LoadState({ loading, error, retry, hasData }: { loading: boolean; error: unknown; retry: () => void; hasData: boolean }) {
  if (error && !hasData) return <ErrorBox error={error} onRetry={retry} />;
  if (loading && !hasData) return <Skeleton lines={4} />;
  return null;
}

function ApproveModelButton({ orgId, id, onApproved }: { orgId: string; id: string; onApproved: () => void }) {
  const { t } = useLang();
  const mutation = useMutation();
  return (
    <span>
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <Button type="button" disabled={mutation.busy} onClick={() => void mutation.run(
        () => api(`/orgs/${orgId}/capa/risk-models/${id}/approve`, { method: 'POST', body: '{}' }), onApproved)}>
        {t.capa_st_approve_model}
      </Button>
    </span>
  );
}

function SettingsForm({
  orgId, settings, canEdit, onSaved,
}: { orgId: string; settings: CapaSettings; canEdit: boolean; onSaved: () => void }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [enabled, setEnabled] = useState(settings.enabled);
  const [advanced, setAdvanced] = useState(settings.advancedRcaEnabled);
  const [mandatoryRc, setMandatoryRc] = useState(settings.mandatoryRootCauseReview);
  const [actionApproval, setActionApproval] = useState(settings.requireActionApproval);
  const [effectiveness, setEffectiveness] = useState(settings.requireEffectivenessVerification);
  const [recurrence, setRecurrence] = useState(settings.recurrenceMonitoringEnabled);
  const [analytics, setAnalytics] = useState(settings.analyticsEnabled);
  const [indRc, setIndRc] = useState(settings.requireIndependentRootCauseReview);
  const [indEff, setIndEff] = useState(settings.requireIndependentEffectivenessVerification);
  const [interval, setIntervalDays] = useState(String(settings.containmentReviewIntervalDays));
  async function save() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/settings`, {
      method: 'PUT',
      body: JSON.stringify({
        enabled, advancedRcaEnabled: advanced, mandatoryRootCauseReview: mandatoryRc,
        requireActionApproval: actionApproval, requireEffectivenessVerification: effectiveness,
        recurrenceMonitoringEnabled: recurrence, analyticsEnabled: analytics,
        requireIndependentRootCauseReview: indRc, requireIndependentEffectivenessVerification: indEff,
        containmentReviewIntervalDays: Number(interval), expectedRowVersion: settings.rowVersion,
      }),
    }), onSaved);
  }
  return (
    <div className="flex flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.capa_st_setting_saved} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <div className="grid min-w-0 grid-cols-1 gap-1 sm:grid-cols-2">
        <CheckField label={t.capa_st_enabled} checked={enabled} onChange={setEnabled} disabled={!canEdit} />
        <CheckField label={t.capa_st_advanced_rca} checked={advanced} onChange={setAdvanced} disabled={!canEdit} />
        <CheckField label={t.capa_st_mandatory_rc} checked={mandatoryRc} onChange={setMandatoryRc} disabled={!canEdit} />
        <CheckField label={t.capa_st_action_approval} checked={actionApproval} onChange={setActionApproval} disabled={!canEdit} />
        <CheckField label={t.capa_st_effectiveness} checked={effectiveness} onChange={setEffectiveness} disabled={!canEdit} />
        <CheckField label={t.capa_st_recurrence} checked={recurrence} onChange={setRecurrence} disabled={!canEdit} />
        <CheckField label={t.capa_st_analytics} checked={analytics} onChange={setAnalytics} disabled={!canEdit} />
        <CheckField label={t.capa_st_ind_rca} checked={indRc} onChange={setIndRc} disabled={!canEdit} />
        <CheckField label={t.capa_st_ind_eff} checked={indEff} onChange={setIndEff} disabled={!canEdit} />
      </div>
      <div className="max-w-xs">
        <Field label={t.capa_st_review_interval}>
          <TextInput inputMode="numeric" value={interval} onChange={(e) => setIntervalDays(e.target.value)} disabled={!canEdit} />
        </Field>
      </div>
      {canEdit ? <div><Button type="button" disabled={mutation.busy} onClick={() => void save()}>{t.capa_st_save}</Button></div> : null}
    </div>
  );
}

function ClassificationDialog({
  orgId, row, onClose, onSaved,
}: { orgId: string; row: CapaClassification | null; onClose: () => void; onSaved: () => void }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [code, setCode] = useState(row?.code ?? '');
  const [name, setName] = useState(row?.name ?? '');
  const [description, setDescription] = useState(row?.description ?? '');
  const [defaultPriority, setDefaultPriority] = useState(row?.defaultPriority ?? '');
  const [sortOrder, setSortOrder] = useState(String(row?.sortOrder ?? 100));
  const [isActive, setIsActive] = useState(row?.isActive ?? true);
  async function save() {
    await mutation.run(() => api(
      row ? `/orgs/${orgId}/capa/classifications/${row.classificationId}` : `/orgs/${orgId}/capa/classifications`, {
        method: row ? 'PUT' : 'POST',
        body: JSON.stringify({
          code: code.trim(), name: name.trim(), description: description.trim() || null,
          defaultPriority: defaultPriority || null, isActive, sortOrder: Number(sortOrder),
          expectedRowVersion: row?.rowVersion ?? null,
        }),
      }), onSaved);
  }
  return (
    <Dialog title={row ? t.capa_st_edit_class : t.capa_st_add_class} onClose={onClose}>
      <div className="flex flex-col gap-3">
        <MutationStatus status={mutation.status} message={t.capa_saved} />
        {mutation.error ? <ErrorBox error={mutation.error} /> : null}
        <Field label={t.capa_st_code}><TextInput value={code} onChange={(e) => setCode(e.target.value)} maxLength={64} /></Field>
        <Field label={t.capa_st_name}><TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={120} /></Field>
        <Field label={t.capa_st_desc}><TextArea value={description} onChange={(e) => setDescription(e.target.value)} rows={2} maxLength={1000} /></Field>
        <div className="grid grid-cols-2 gap-2">
          <Field label={t.capa_st_default_priority}>
            <Select value={defaultPriority} onChange={(e) => setDefaultPriority(e.target.value)}>
              <option value="">—</option>
              {PRIORITIES.map((p) => <option key={p} value={p}>{p}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_st_sort}><TextInput inputMode="numeric" value={sortOrder} onChange={(e) => setSortOrder(e.target.value)} /></Field>
        </div>
        <CheckField label={t.capa_st_active} checked={isActive} onChange={setIsActive} />
        <div className="flex flex-wrap justify-end gap-2">
          <Button type="button" onClick={onClose}>{t.capa_cancel}</Button>
          <Button type="button" disabled={mutation.busy || code.trim().length < 2 || name.trim().length < 2} onClick={() => void save()}>{t.capa_save}</Button>
        </div>
      </div>
    </Dialog>
  );
}

type DimDraft = { code: string; label: string; scale: { code: string; label: string; ordinal: string }[] };

function defaultDimensions(): DimDraft[] {
  return [
    { code: 'severity', label: 'Severity', scale: [{ code: 'Low', label: 'Low', ordinal: '1' }, { code: 'Moderate', label: 'Moderate', ordinal: '2' }, { code: 'High', label: 'High', ordinal: '3' }] },
    { code: 'likelihood', label: 'Likelihood', scale: [{ code: 'Low', label: 'Low', ordinal: '1' }, { code: 'Moderate', label: 'Moderate', ordinal: '2' }, { code: 'High', label: 'High', ordinal: '3' }] },
  ];
}
function defaultThresholds(): RiskThreshold[] {
  return [
    { category: 'Low', minScore: 1, maxScore: 1 },
    { category: 'Moderate', minScore: 2, maxScore: 2 },
    { category: 'High', minScore: 3, maxScore: 4 },
    { category: 'Critical', minScore: 6, maxScore: 9 },
  ];
}

function RiskModelDialog({
  orgId, row, onClose, onSaved,
}: { orgId: string; row: CapaRiskModel | null; onClose: () => void; onSaved: () => void }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [code, setCode] = useState(row?.code ?? '');
  const [name, setName] = useState(row?.name ?? '');
  const [description, setDescription] = useState(row?.description ?? '');
  const [method, setMethod] = useState(row?.method ?? 'RiskMatrix');
  const [limitations, setLimitations] = useState(row?.limitations ?? '');
  const [dimensions, setDimensions] = useState<DimDraft[]>(() =>
    row?.configuration.dimensions.map((d) => ({
      code: d.code, label: d.label,
      scale: d.scale.map((o) => ({ code: o.code, label: o.label, ordinal: String(o.ordinal) })),
    })) ?? defaultDimensions());
  const [thresholds, setThresholds] = useState<RiskThreshold[]>(() =>
    row?.configuration.thresholds.map((th) => ({ category: th.category, minScore: th.minScore, maxScore: th.maxScore })) ?? defaultThresholds());

  function patchDim(i: number, patch: Partial<DimDraft>) {
    setDimensions((prev) => prev.map((d, j) => j === i ? { ...d, ...patch } : d));
  }
  function patchScale(di: number, si: number, patch: Partial<{ code: string; label: string; ordinal: string }>) {
    setDimensions((prev) => prev.map((d, i) => i !== di ? d : {
      ...d, scale: d.scale.map((o, j) => j === si ? { ...o, ...patch } : o),
    }));
  }
  async function save() {
    const configuration: RiskModelConfiguration = {
      dimensions: dimensions.map((d) => ({
        code: d.code.trim(), label: d.label.trim(),
        scale: d.scale.map((o) => ({ code: o.code.trim(), label: o.label.trim(), ordinal: Number(o.ordinal) })),
      })),
      thresholds: thresholds.map((th) => ({
        category: th.category, minScore: Number(th.minScore), maxScore: Number(th.maxScore),
      })),
    };
    await mutation.run(() => api(
      row ? `/orgs/${orgId}/capa/risk-models/${row.riskModelId}` : `/orgs/${orgId}/capa/risk-models`, {
        method: row ? 'PUT' : 'POST',
        body: JSON.stringify({
          code: code.trim(), name: name.trim(), description: description.trim() || null,
          method, configuration, limitations: limitations.trim() || null,
        }),
      }), onSaved);
  }
  return (
    <Dialog title={row ? t.capa_st_edit_model : t.capa_st_add_model} onClose={onClose} wide>
      <div className="flex flex-col gap-3">
        <MutationStatus status={mutation.status} message={t.capa_saved} />
        {mutation.error ? <ErrorBox error={mutation.error} /> : null}
        <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
          <Field label={t.capa_st_code}><TextInput value={code} onChange={(e) => setCode(e.target.value)} maxLength={64} disabled={Boolean(row)} /></Field>
          <Field label={t.capa_st_name}><TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={120} /></Field>
          <Field label={t.capa_st_method}>
            <Select value={method} onChange={(e) => setMethod(e.target.value)}>
              {RISK_METHODS.map((m) => <option key={m} value={m}>{humanize(m)}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_st_desc}><TextInput value={description} onChange={(e) => setDescription(e.target.value)} maxLength={1000} /></Field>
        </div>
        <Field label={t.capa_st_limitations}><TextArea value={limitations} onChange={(e) => setLimitations(e.target.value)} rows={2} maxLength={2000} /></Field>
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h3 className="text-sm font-semibold">{t.capa_st_dimensions}</h3>
          <Button type="button" onClick={() => setDimensions((prev) => [...prev, {
            code: '', label: '', scale: [{ code: '', label: '', ordinal: '1' }, { code: '', label: '', ordinal: '2' }],
          }])}>{t.capa_st_add_dim}</Button>
        </div>
        {dimensions.map((d, di) => (
          <div key={di} className="flex flex-col gap-2 rounded-[var(--r-sm)] border border-[var(--border)] p-2">
            <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2">
              <Field label={t.capa_st_dim_code}><TextInput value={d.code} onChange={(e) => patchDim(di, { code: e.target.value })} maxLength={40} /></Field>
              <Field label={t.capa_st_dim_label}><TextInput value={d.label} onChange={(e) => patchDim(di, { label: e.target.value })} maxLength={120} /></Field>
            </div>
            <div className="flex flex-wrap gap-2">
              {d.scale.map((o, si) => (
                <div key={si} className="grid min-w-[200px] flex-1 grid-cols-3 gap-1 rounded border border-[var(--border)] p-1.5">
                  <Field label={t.capa_st_option_code}><TextInput value={o.code} onChange={(e) => patchScale(di, si, { code: e.target.value })} maxLength={40} /></Field>
                  <Field label={t.capa_st_option_label}><TextInput value={o.label} onChange={(e) => patchScale(di, si, { label: e.target.value })} maxLength={120} /></Field>
                  <Field label={t.capa_st_option_ordinal}><TextInput inputMode="numeric" value={o.ordinal} onChange={(e) => patchScale(di, si, { ordinal: e.target.value })} /></Field>
                  {d.scale.length > 2 ? <div className="col-span-3"><Button type="button" onClick={() => setDimensions((prev) => prev.map((x, i) => i !== di ? x : { ...x, scale: x.scale.filter((_, j) => j !== si) }))}>{t.capa_src_remove}</Button></div> : null}
                </div>
              ))}
            </div>
            <div className="flex flex-wrap gap-2">
              <Button type="button" onClick={() => setDimensions((prev) => prev.map((x, i) => i !== di ? x : { ...x, scale: [...x.scale, { code: '', label: '', ordinal: String(x.scale.length + 1) }] }))}>{t.capa_st_add_option}</Button>
              {dimensions.length > 1 ? <Button type="button" onClick={() => setDimensions((prev) => prev.filter((_, i) => i !== di))}>{t.capa_src_remove}</Button> : null}
            </div>
          </div>
        ))}
        {method !== 'Qualitative' ? (
          <>
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h3 className="text-sm font-semibold">{t.capa_st_thresholds}</h3>
              <Button type="button" onClick={() => setThresholds((prev) => [...prev, { category: 'Low', minScore: 1, maxScore: 1 }])}>{t.capa_st_add_threshold}</Button>
            </div>
            {thresholds.map((th, i) => (
              <div key={i} className="grid min-w-0 grid-cols-1 gap-2 rounded border border-[var(--border)] p-2 sm:grid-cols-4">
                <Field label={t.capa_st_threshold_cat}>
                  <Select value={th.category} onChange={(e) => setThresholds((prev) => prev.map((x, j) => j === i ? { ...x, category: e.target.value } : x))}>
                    {RISK_CATEGORIES.map((c) => <option key={c} value={c}>{humanize(c)}</option>)}
                  </Select>
                </Field>
                <Field label={t.capa_st_min}><TextInput inputMode="decimal" value={String(th.minScore)} onChange={(e) => setThresholds((prev) => prev.map((x, j) => j === i ? { ...x, minScore: Number(e.target.value) || 0 } : x))} /></Field>
                <Field label={t.capa_st_max}><TextInput inputMode="decimal" value={String(th.maxScore)} onChange={(e) => setThresholds((prev) => prev.map((x, j) => j === i ? { ...x, maxScore: Number(e.target.value) || 0 } : x))} /></Field>
                {thresholds.length > 1 ? <div className="flex items-end"><Button type="button" onClick={() => setThresholds((prev) => prev.filter((_, j) => j !== i))}>{t.capa_src_remove}</Button></div> : null}
              </div>
            ))}
          </>
        ) : <p className="text-xs st-mute">{t.capa_st_numeric_required}</p>}
        <div className="flex flex-wrap justify-end gap-2">
          <Button type="button" onClick={onClose}>{t.capa_cancel}</Button>
          <Button type="button" disabled={mutation.busy || code.trim().length < 2 || name.trim().length < 2} onClick={() => void save()}>{row ? t.capa_update : t.capa_create}</Button>
        </div>
      </div>
    </Dialog>
  );
}
