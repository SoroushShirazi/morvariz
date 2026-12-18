import { useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { Button, Dialog, ErrorBox, Field, MutationStatus, Section, Select, Skeleton, TextArea, TextInput, useMutation } from '../ui';
import { useApi } from '../useApi';
import type { CostCategory, CostPolicy, CostRate, CostingSettings, ExchangeRate } from './types';
import { Badge, CheckField, dateText, label, money, num, toneFor } from './shared';

const CLASSES = ['Direct', 'Indirect'];
const KINDS = ['Material', 'Consumables', 'DirectLabor', 'EquipmentUsage', 'ExternalServices', 'Rework', 'Scrap', 'PackagingDelivery', 'Overhead'];
const BEHAVIORS = ['Variable', 'Fixed', 'SemiVariable'];
const RATE_TYPES = ['Labor', 'Equipment'];
const RATE_SCOPES = ['Organization', 'Technician', 'Equipment', 'Workcenter'];
const RATE_UNITS = ['hour', 'minute'];

export function CostingSetupPanel({ orgId, can }: { orgId: string; can: (p: string) => boolean }) {
  const { t, lang } = useLang();
  const settings = useApi<CostingSettings>(`/orgs/${orgId}/costing/settings`);
  const categories = useApi<CostCategory[]>(`/orgs/${orgId}/costing/categories`);
  const policies = useApi<CostPolicy[]>(`/orgs/${orgId}/costing/policies`);
  const rates = useApi<CostRate[]>(`/orgs/${orgId}/costing/rates`);
  const fx = useApi<ExchangeRate[]>(`/orgs/${orgId}/costing/exchange-rates`);
  const [catDialog, setCatDialog] = useState(false);
  const [policyDialog, setPolicyDialog] = useState(false);
  const [rateDialog, setRateDialog] = useState(false);
  const [fxDialog, setFxDialog] = useState(false);
  const settingsPerm = can('costing.settings.manage');
  const policyManage = can('costing.policies.manage');
  const policyApprove = can('costing.policies.approve');
  const rateManage = can('costing.rates.manage');
  const rateApprove = can('costing.rates.approve');

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <Section title={t.costing_setup_settings} hint={t.costing_setting_note}>
        {settings.error && !settings.data ? <ErrorBox error={settings.error} onRetry={settings.refresh} /> : null}
        {settings.loading && !settings.data ? <Skeleton lines={4} /> : null}
        {settings.data ? <SettingsForm key={settings.data.rowVersion ?? 'settings'} orgId={orgId} row={settings.data} canEdit={settingsPerm} onSaved={() => settings.refresh()} /> : null}
      </Section>

      <Section title={t.costing_setup_categories} action={settingsPerm ? <Button type="button" onClick={() => setCatDialog(true)}>{t.costing_cat_add}</Button> : null}>
        {categories.error && !categories.data ? <ErrorBox error={categories.error} onRetry={categories.refresh} /> : null}
        {categories.loading && !categories.data ? <Skeleton lines={3} /> : null}
        {categories.data && categories.data.length === 0 ? <p className="text-sm st-mute">{t.costing_cat_empty}</p> : null}
        <ul className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2 lg:grid-cols-3">
          {(categories.data ?? []).map((c) => (
            <li key={c.categoryId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5 text-xs">
              <div className="flex flex-wrap items-center justify-between gap-1">
                <span className="break-words font-semibold">{c.name} <span className="font-mono st-mute">{c.code}</span></span>
                <Badge tone={c.isActive ? 'ok' : 'mute'}>{label(t, 'class', c.classification)}</Badge>
              </div>
              <div className="mt-1 st-mute">{label(t, 'kind', c.kind)} · {label(t, 'class', c.classification)} · {c.costBehavior}</div>
            </li>
          ))}
        </ul>
      </Section>

      <Section title={t.costing_setup_policies} action={policyManage ? <Button type="button" onClick={() => setPolicyDialog(true)}>{t.costing_policy_add}</Button> : null}>
        {policies.error && !policies.data ? <ErrorBox error={policies.error} onRetry={policies.refresh} /> : null}
        {policies.loading && !policies.data ? <Skeleton lines={3} /> : null}
        {policies.data && policies.data.length === 0 ? <p className="text-sm st-mute">{t.costing_policy_empty}</p> : null}
        <ul className="flex flex-col gap-2">
          {(policies.data ?? []).map((p) => <PolicyRow key={`${p.policyId}:${p.rowVersion ?? ''}`} orgId={orgId} row={p} canManage={policyManage} canApprove={policyApprove} onChanged={() => policies.refresh()} />)}
        </ul>
      </Section>

      <Section title={t.costing_setup_rates} action={rateManage ? <Button type="button" onClick={() => setRateDialog(true)}>{t.costing_rate_add}</Button> : null}>
        {rates.error && !rates.data ? <ErrorBox error={rates.error} onRetry={rates.refresh} /> : null}
        {rates.loading && !rates.data ? <Skeleton lines={3} /> : null}
        {rates.data && rates.data.length === 0 ? <p className="text-sm st-mute">{t.costing_rate_empty}</p> : null}
        <ul className="flex flex-col gap-2">
          {(rates.data ?? []).map((r) => <RateRow key={`${r.rateId}:${r.rowVersion ?? ''}`} orgId={orgId} row={r} canManage={rateManage} canApprove={rateApprove} onChanged={() => rates.refresh()} />)}
        </ul>
      </Section>

      <Section title={t.costing_setup_fx} action={rateManage ? <Button type="button" onClick={() => setFxDialog(true)}>{t.costing_fx_add}</Button> : null}>
        {fx.error && !fx.data ? <ErrorBox error={fx.error} onRetry={fx.refresh} /> : null}
        {fx.loading && !fx.data ? <Skeleton lines={2} /> : null}
        {fx.data && fx.data.length === 0 ? <p className="text-sm st-mute">{t.costing_fx_empty}</p> : null}
        <ul className="flex flex-col gap-2">
          {(fx.data ?? []).map((r) => (
            <li key={`${r.exchangeRateId}:${r.rowVersion ?? ''}`} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5 text-xs">
              <div className="min-w-0">
                <div className="font-semibold">1 {r.fromCurrency} = <span className="tnum">{num(r.rate, lang, 10)}</span> {r.toCurrency}</div>
                <div className="st-mute">{dateText(r.effectiveDate, lang)} · {r.source} · v{r.version} · {r.createdByName ?? '—'}</div>
              </div>
              <Badge tone={toneFor(r.status)}>{label(t, 'state', r.status)}</Badge>
            </li>
          ))}
        </ul>
      </Section>

      {catDialog ? <CategoryDialog orgId={orgId} onClose={() => setCatDialog(false)} onSaved={() => { categories.refresh(); settings.refresh(); }} /> : null}
      {policyDialog ? <PolicyDialog orgId={orgId} onClose={() => setPolicyDialog(false)} onSaved={() => policies.refresh()} /> : null}
      {rateDialog ? <RateDialog orgId={orgId} defaultCurrency={settings.data?.reportingCurrency ?? 'USD'} onClose={() => setRateDialog(false)} onSaved={() => rates.refresh()} /> : null}
      {fxDialog ? <FxDialog orgId={orgId} onClose={() => setFxDialog(false)} onSaved={() => fx.refresh()} /> : null}
      <span className="sr-only">{money(0, settings.data?.reportingCurrency, lang)}</span>
    </div>
  );
}

function SettingsForm({ orgId, row, canEdit, onSaved }: { orgId: string; row: CostingSettings; canEdit: boolean; onSaved: () => void }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [currency, setCurrency] = useState(row.reportingCurrency);
  const [basis, setBasis] = useState(row.revenueBasis);
  const [target, setTarget] = useState(String(row.targetGrossMarginPercent));
  const [low, setLow] = useState(String(row.lowMarginThresholdPercent));
  const [tolerance, setTolerance] = useState(String(row.varianceTolerancePercent));
  const [reqFinal, setReqFinal] = useState(row.requireFinalizationApproval);
  const [reqEst, setReqEst] = useState(row.requireApprovedEstimateForFinalization);
  const [reqProd, setReqProd] = useState(row.requireProductionCompletionForFinalization);
  const [reqOverhead, setReqOverhead] = useState(row.requireOverheadAllocationForFinalization);
  const [requiredCats, setRequiredCats] = useState((row.requiredCostCategories ?? []).join(', '));
  const [costingEnabled, setCostingEnabled] = useState(row.costingEnabled);
  const [wipEnabled, setWipEnabled] = useState(row.wipEnabled);

  async function save() {
    const body = {
      reportingCurrency: currency.trim().toUpperCase(), revenueBasis: basis,
      targetGrossMarginPercent: Number(target), lowMarginThresholdPercent: Number(low),
      varianceTolerancePercent: Number(tolerance), costingEnabled, estimatesEnabled: row.estimatesEnabled,
      laborCostingEnabled: row.laborCostingEnabled, equipmentCostingEnabled: row.equipmentCostingEnabled,
      overheadEnabled: row.overheadEnabled, analyticsEnabled: row.analyticsEnabled, wipEnabled,
      requireApprovedEstimateForFinalization: reqEst, requireProductionCompletionForFinalization: reqProd,
      requireFinalizationApproval: reqFinal, requireOverheadAllocationForFinalization: reqOverhead,
      requiredCostCategories: requiredCats.split(',').map((x) => x.trim()).filter(Boolean),
      materialCategoryRules: row.materialCategoryRules ?? {}, expectedRowVersion: row.rowVersion,
    };
    await mutation.run(() => api(`/orgs/${orgId}/costing/settings`, { method: 'PUT', body: JSON.stringify(body) }), () => { onSaved(); });
  }
  return (
    <div className="flex flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.costing_saved} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
        <Field label={t.costing_setting_currency}><TextInput value={currency} onChange={(e) => setCurrency(e.target.value.toUpperCase())} maxLength={3} disabled={!canEdit} /></Field>
        <Field label={t.costing_setting_revenueBasis}>
          <Select value={basis} onChange={(e) => setBasis(e.target.value)} disabled={!canEdit}>
            {['ApprovedSellingPrice', 'IssuedInvoiceNet'].map((b) => <option key={b} value={b}>{label(t, 'basis', b)}</option>)}
          </Select>
        </Field>
        <Field label={t.costing_setting_targetMargin}><TextInput type="number" step="0.01" value={target} onChange={(e) => setTarget(e.target.value)} disabled={!canEdit} /></Field>
        <Field label={t.costing_setting_lowMargin}><TextInput type="number" step="0.01" value={low} onChange={(e) => setLow(e.target.value)} disabled={!canEdit} /></Field>
        <Field label={t.costing_setting_tolerance}><TextInput type="number" step="0.01" value={tolerance} onChange={(e) => setTolerance(e.target.value)} disabled={!canEdit} /></Field>
        <Field label={t.costing_setting_requiredCategories}><TextInput value={requiredCats} onChange={(e) => setRequiredCats(e.target.value)} disabled={!canEdit} /></Field>
      </div>
      <div className="grid grid-cols-1 gap-1 sm:grid-cols-2">
        <CheckField label={t.costing_setting_enabled} checked={costingEnabled} onChange={setCostingEnabled} disabled={!canEdit} />
        <CheckField label={t.costing_setting_wipEnabled} checked={wipEnabled} onChange={setWipEnabled} disabled={!canEdit} />
        <CheckField label={t.costing_setting_requireFinalApproval} checked={reqFinal} onChange={setReqFinal} disabled={!canEdit} />
        <CheckField label={t.costing_setting_requireEstimate} checked={reqEst} onChange={setReqEst} disabled={!canEdit} />
        <CheckField label={t.costing_setting_requireProd} checked={reqProd} onChange={setReqProd} disabled={!canEdit} />
        <CheckField label={t.costing_setting_requireOverhead} checked={reqOverhead} onChange={setReqOverhead} disabled={!canEdit} />
      </div>
      {canEdit ? <div><Button type="button" onClick={() => void save()} disabled={mutation.busy}>{t.costing_setting_save}</Button></div> : null}
    </div>
  );
}

function CategoryDialog({ orgId, onClose, onSaved }: { orgId: string; onClose: () => void; onSaved: () => void }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [form, setForm] = useState({ code: '', name: '', classification: 'Direct', kind: 'Material', behavior: 'Variable', description: '' });
  async function save() {
    const body = {
      code: form.code.trim().toUpperCase(), name: form.name.trim(), description: form.description.trim() || null,
      classification: form.classification, kind: form.kind, costBehavior: form.behavior,
      defaultAllocationMethod: 'Direct', isActive: true, effectiveFrom: new Date().toISOString().slice(0, 10),
      effectiveTo: null, sortOrder: 100, expectedRowVersion: null,
    };
    await mutation.run(() => api(`/orgs/${orgId}/costing/categories`, { method: 'POST', body: JSON.stringify(body) }), () => { onSaved(); onClose(); });
  }
  return (
    <Dialog title={t.costing_cat_add} onClose={onClose}>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <Field label={t.costing_cat_code}><TextInput value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value })} maxLength={40} /></Field>
        <Field label={t.costing_cat_name}><TextInput value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} maxLength={120} /></Field>
        <Field label={t.costing_cat_class}><Select value={form.classification} onChange={(e) => setForm({ ...form, classification: e.target.value })}>{CLASSES.map((c) => <option key={c} value={c}>{label(t, 'class', c)}</option>)}</Select></Field>
        <Field label={t.costing_cat_kind}><Select value={form.kind} onChange={(e) => setForm({ ...form, kind: e.target.value })}>{KINDS.map((k) => <option key={k} value={k}>{label(t, 'kind', k)}</option>)}</Select></Field>
        <Field label={t.costing_cat_behavior}><Select value={form.behavior} onChange={(e) => setForm({ ...form, behavior: e.target.value })}>{BEHAVIORS.map((b) => <option key={b} value={b}>{b}</option>)}</Select></Field>
        <div className="sm:col-span-2"><Field label={t.costing_est_desc}><TextArea rows={2} value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} maxLength={1000} /></Field></div>
        {mutation.error ? <div className="sm:col-span-2"><ErrorBox error={mutation.error} /></div> : null}
        <div className="flex justify-end gap-2 sm:col-span-2">
          <Button type="button" onClick={onClose}>{t.costing_cancel}</Button>
          <Button type="button" onClick={() => void save()} disabled={mutation.busy || form.code.trim().length < 2 || form.name.trim().length < 2}>{t.costing_cat_create}</Button>
        </div>
      </div>
    </Dialog>
  );
}

function PolicyDialog({ orgId, onClose, onSaved }: { orgId: string; onClose: () => void; onSaved: () => void }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [form, setForm] = useState({ code: '', name: '', variance: '5', effectiveFrom: new Date().toISOString().slice(0, 10), changeReason: '' });
  async function save() {
    const body = {
      code: form.code.trim().toUpperCase(), name: form.name.trim(), description: null,
      varianceThresholdPercent: Number(form.variance), requiredSourceData: [], changeReason: form.changeReason.trim() || null,
      effectiveFrom: form.effectiveFrom || null, effectiveTo: null, expectedRowVersion: null,
    };
    await mutation.run(() => api(`/orgs/${orgId}/costing/policies`, { method: 'POST', body: JSON.stringify(body) }), () => { onSaved(); onClose(); });
  }
  return (
    <Dialog title={t.costing_policy_add} onClose={onClose}>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <Field label={t.costing_policy_code}><TextInput value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value })} maxLength={40} /></Field>
        <Field label={t.costing_policy_name}><TextInput value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} maxLength={160} /></Field>
        <Field label={t.costing_setting_tolerance}><TextInput type="number" step="0.01" value={form.variance} onChange={(e) => setForm({ ...form, variance: e.target.value })} /></Field>
        <Field label={t.costing_policy_effective}><TextInput type="date" value={form.effectiveFrom} onChange={(e) => setForm({ ...form, effectiveFrom: e.target.value })} /></Field>
        <div className="sm:col-span-2"><Field label={t.costing_policy_changeReason}><TextInput value={form.changeReason} onChange={(e) => setForm({ ...form, changeReason: e.target.value })} maxLength={1000} /></Field></div>
        {mutation.error ? <div className="sm:col-span-2"><ErrorBox error={mutation.error} /></div> : null}
        <div className="flex justify-end gap-2 sm:col-span-2">
          <Button type="button" onClick={onClose}>{t.costing_cancel}</Button>
          <Button type="button" onClick={() => void save()} disabled={mutation.busy || form.code.trim().length < 2 || form.name.trim().length < 2}>{t.costing_create}</Button>
        </div>
      </div>
    </Dialog>
  );
}

function PolicyRow({ orgId, row, canManage, canApprove, onChanged }: {
  orgId: string; row: CostPolicy; canManage: boolean; canApprove: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [note, setNote] = useState('');
  async function act(action: string) {
    const path = `/orgs/${orgId}/costing/policies/${row.policyId}/${action}`;
    if (action === 'submit' || action === 'publish') {
      await mutation.run(() => api(`${path}?expectedRowVersion=${encodeURIComponent(row.rowVersion ?? '')}`, { method: 'POST' }), () => onChanged());
    } else {
      await mutation.run(() => api(path, { method: 'POST', body: JSON.stringify({ note: note.trim() || null, expectedRowVersion: row.rowVersion }) }), () => onChanged());
    }
  }
  return (
    <li className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0">
          <div className="break-words text-sm font-semibold">{row.name} <span className="font-mono text-xs st-mute">{row.code} v{row.version}</span></div>
          <div className="text-xs st-mute">{dateText(row.effectiveFrom, lang)} · {t.costing_setting_tolerance} {num(row.varianceThresholdPercent, lang)}% · {row.createdByName ?? '—'}</div>
          {row.changeReason ? <p className="text-xs st-mute">{row.changeReason}</p> : null}
        </div>
        <Badge tone={toneFor(row.status)}>{label(t, 'state', row.status)}</Badge>
      </div>
      {(canManage || canApprove) ? (
        <div className="mt-2 flex flex-wrap items-end gap-2">
          {mutation.error ? <div className="w-full"><ErrorBox error={mutation.error} /></div> : null}
          {row.status === 'Submitted' && canApprove ? (
            <>
              <div className="min-w-[12rem] flex-1"><Field label={t.costing_note}><TextInput value={note} onChange={(e) => setNote(e.target.value)} /></Field></div>
              <Button type="button" onClick={() => void act('approve')} disabled={mutation.busy}>{t.costing_policy_approve}</Button>
              <Button type="button" onClick={() => void act('reject')} disabled={mutation.busy}>{t.costing_policy_reject}</Button>
            </>
          ) : null}
          {row.status === 'Draft' && canManage ? <Button type="button" onClick={() => void act('submit')} disabled={mutation.busy}>{t.costing_policy_submit}</Button> : null}
          {row.status === 'Approved' && canManage ? <Button type="button" onClick={() => void act('publish')} disabled={mutation.busy}>{t.costing_policy_publish}</Button> : null}
        </div>
      ) : null}
    </li>
  );
}

function RateDialog({ orgId, defaultCurrency, onClose, onSaved }: { orgId: string; defaultCurrency: string; onClose: () => void; onSaved: () => void }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [form, setForm] = useState({
    name: '', rateType: 'Labor', scopeType: 'Organization', resourceId: '', amount: '',
    currency: defaultCurrency, rateUnit: 'hour', effectiveFrom: new Date().toISOString().slice(0, 10), sourceDocument: '',
  });
  async function save() {
    const body = {
      name: form.name.trim(), description: null, rateType: form.rateType, scopeType: form.scopeType,
      resourceId: form.scopeType === 'Organization' ? null : form.resourceId.trim() || null, workcellId: null,
      costCategoryCode: null, amount: Number(form.amount), currency: form.currency.trim().toUpperCase(),
      rateUnit: form.rateUnit, effectiveFrom: form.effectiveFrom, effectiveTo: null,
      sourceDocument: form.sourceDocument.trim(), notes: null, expectedRowVersion: null,
    };
    await mutation.run(() => api(`/orgs/${orgId}/costing/rates`, { method: 'POST', body: JSON.stringify(body) }), () => { onSaved(); onClose(); });
  }
  return (
    <Dialog title={t.costing_rate_add} onClose={onClose} wide>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <Field label={t.costing_rate_name}><TextInput value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} maxLength={160} /></Field>
        <Field label={t.costing_rate_type}><Select value={form.rateType} onChange={(e) => setForm({ ...form, rateType: e.target.value })}>{RATE_TYPES.map((x) => <option key={x} value={x}>{label(t, 'type', x)}</option>)}</Select></Field>
        <Field label={t.costing_rate_scope}><Select value={form.scopeType} onChange={(e) => setForm({ ...form, scopeType: e.target.value })}>{RATE_SCOPES.map((x) => <option key={x} value={x}>{label(t, 'scope', x)}</option>)}</Select></Field>
        <Field label={t.costing_rate_resource}><TextInput value={form.resourceId} onChange={(e) => setForm({ ...form, resourceId: e.target.value })} disabled={form.scopeType === 'Organization'} maxLength={36} /></Field>
        <Field label={t.costing_rate_amount}><TextInput type="number" step="0.000001" min="0" value={form.amount} onChange={(e) => setForm({ ...form, amount: e.target.value })} /></Field>
        <Field label={t.costing_currency}><TextInput value={form.currency} onChange={(e) => setForm({ ...form, currency: e.target.value.toUpperCase() })} maxLength={3} /></Field>
        <Field label={t.costing_rate_unit}><Select value={form.rateUnit} onChange={(e) => setForm({ ...form, rateUnit: e.target.value })}>{RATE_UNITS.map((x) => <option key={x} value={x}>{label(t, 'unit', x)}</option>)}</Select></Field>
        <Field label={t.costing_rate_effective}><TextInput type="date" value={form.effectiveFrom} onChange={(e) => setForm({ ...form, effectiveFrom: e.target.value })} /></Field>
        <div className="sm:col-span-2"><Field label={t.costing_rate_source}><TextInput value={form.sourceDocument} onChange={(e) => setForm({ ...form, sourceDocument: e.target.value })} maxLength={500} /></Field></div>
        {mutation.error ? <div className="sm:col-span-2"><ErrorBox error={mutation.error} /></div> : null}
        <div className="flex justify-end gap-2 sm:col-span-2">
          <Button type="button" onClick={onClose}>{t.costing_cancel}</Button>
          <Button type="button" onClick={() => void save()} disabled={mutation.busy || form.name.trim().length < 2 || Number(form.amount) <= 0 || form.sourceDocument.trim().length < 3 || (form.scopeType !== 'Organization' && !form.resourceId.trim())}>{t.costing_create}</Button>
        </div>
      </div>
    </Dialog>
  );
}

function RateRow({ orgId, row, canManage, canApprove, onChanged }: {
  orgId: string; row: CostRate; canManage: boolean; canApprove: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [note, setNote] = useState('');
  async function act(action: string) {
    const path = `/orgs/${orgId}/costing/rates/${row.rateId}/${action}`;
    if (action === 'submit' || action === 'publish') {
      await mutation.run(() => api(`${path}?expectedRowVersion=${encodeURIComponent(row.rowVersion ?? '')}`, { method: 'POST' }), () => onChanged());
    } else {
      await mutation.run(() => api(path, { method: 'POST', body: JSON.stringify({ note: note.trim() || null, expectedRowVersion: row.rowVersion }) }), () => onChanged());
    }
  }
  return (
    <li className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0">
          <div className="break-words text-sm font-semibold">{row.name} <span className="font-mono text-xs st-mute">v{row.version}</span></div>
          <div className="text-xs st-mute">{label(t, 'type', row.rateType)} · {label(t, 'scope', row.scopeType)} · {row.resourceName ?? row.resourceId ?? '—'} · <span className="tnum font-semibold">{money(row.amount, row.currency, lang)}</span> / {label(t, 'unit', row.rateUnit)}</div>
          <div className="text-xs st-mute">{dateText(row.effectiveFrom, lang)} · {row.sourceDocument} · {row.createdByName ?? '—'}</div>
        </div>
        <Badge tone={toneFor(row.status)}>{label(t, 'state', row.status)}</Badge>
      </div>
      {(canManage || canApprove) ? (
        <div className="mt-2 flex flex-wrap items-end gap-2">
          {mutation.error ? <div className="w-full"><ErrorBox error={mutation.error} /></div> : null}
          {row.status === 'Submitted' && canApprove ? (
            <>
              <div className="min-w-[12rem] flex-1"><Field label={t.costing_note}><TextInput value={note} onChange={(e) => setNote(e.target.value)} /></Field></div>
              <Button type="button" onClick={() => void act('approve')} disabled={mutation.busy}>{t.costing_rate_approve}</Button>
              <Button type="button" onClick={() => void act('reject')} disabled={mutation.busy}>{t.costing_rate_reject}</Button>
            </>
          ) : null}
          {row.status === 'Draft' && canManage ? <Button type="button" onClick={() => void act('submit')} disabled={mutation.busy}>{t.costing_rate_submit}</Button> : null}
          {row.status === 'Approved' && canManage ? <Button type="button" onClick={() => void act('publish')} disabled={mutation.busy}>{t.costing_rate_publish}</Button> : null}
        </div>
      ) : null}
    </li>
  );
}

function FxDialog({ orgId, onClose, onSaved }: { orgId: string; onClose: () => void; onSaved: () => void }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [form, setForm] = useState({ from: 'EUR', to: 'USD', rate: '', date: new Date().toISOString().slice(0, 10), source: '' });
  async function save() {
    const body = {
      fromCurrency: form.from.trim().toUpperCase(), toCurrency: form.to.trim().toUpperCase(),
      rate: Number(form.rate), effectiveDate: form.date, source: form.source.trim(), notes: null,
    };
    await mutation.run(() => api(`/orgs/${orgId}/costing/exchange-rates`, { method: 'POST', body: JSON.stringify(body) }), () => { onSaved(); onClose(); });
  }
  return (
    <Dialog title={t.costing_fx_add} onClose={onClose}>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <Field label={t.costing_fx_from}><TextInput value={form.from} onChange={(e) => setForm({ ...form, from: e.target.value.toUpperCase() })} maxLength={3} /></Field>
        <Field label={t.costing_fx_to}><TextInput value={form.to} onChange={(e) => setForm({ ...form, to: e.target.value.toUpperCase() })} maxLength={3} /></Field>
        <Field label={t.costing_fx_rate}><TextInput type="number" step="0.0000000001" min="0" value={form.rate} onChange={(e) => setForm({ ...form, rate: e.target.value })} /></Field>
        <Field label={t.costing_fx_date}><TextInput type="date" value={form.date} onChange={(e) => setForm({ ...form, date: e.target.value })} /></Field>
        <div className="sm:col-span-2"><Field label={t.costing_fx_source}><TextInput value={form.source} onChange={(e) => setForm({ ...form, source: e.target.value })} maxLength={200} /></Field></div>
        {mutation.error ? <div className="sm:col-span-2"><ErrorBox error={mutation.error} /></div> : null}
        <div className="flex justify-end gap-2 sm:col-span-2">
          <Button type="button" onClick={onClose}>{t.costing_cancel}</Button>
          <Button type="button" onClick={() => void save()} disabled={mutation.busy || form.from.length !== 3 || form.to.length !== 3 || form.from === form.to || Number(form.rate) <= 0 || form.source.trim().length < 2}>{t.costing_create}</Button>
        </div>
      </div>
    </Dialog>
  );
}
