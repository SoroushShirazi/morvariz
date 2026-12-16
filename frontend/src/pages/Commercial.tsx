// Feature 42: Advanced Commercial Intelligence workspace. One page, all twelve
// canonical components as focused tabs; every number and calculation comes from
// the authorized API (the backend pricing engine is the single calculation
// authority — no amount is computed in the browser).

import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useParams } from 'react-router';
import { api, ApiError } from '../api/client';
import { useAuth } from '../auth/session';
import { useLang, tx } from '../i18n/lang';
import type { Lang } from '../i18n/lang';
import type { Dict } from '../i18n/strings';
import { formatCount, formatDate, formatDateTime, formatMoney } from '../i18n/format';
import {
  Button, ConfirmDialog, Dialog, Empty, ErrorBox, Field, Page, Pill, ReasonDialog, Section,
  SecondaryButton, SegmentedControl, Select, Skeleton, StatusText, TextArea, TextInput, useMutation,
} from '../components/ui';
import { DateInput } from '../components/DateInput';
import { useApi } from '../components/useApi';

interface PriceRule {
  ruleId: string; name: string; type: string; value: number; scope: string;
  targetJson: string; clinicScopeJson: string; priority: number;
  validFrom: string; validTo: string; status: string; createdAtUtc: string;
}
interface ContractLine {
  contractLineId: string; itemId: string; itemCode?: string | null; itemName?: string | null;
  unitPrice?: number | null; discountPercent?: number | null;
}
interface ContractVersion { version: number; reason: string; createdAtUtc: string }
interface ContractSummary {
  contractId: string; number: string; title: string; clinicId: string; clinicName?: string | null;
  currency: string; startDate: string; endDate: string; status: string;
  priceListId?: string | null; version: number; createdAtUtc: string;
}
interface ContractDetails extends ContractSummary {
  lines: ContractLine[]; versions: ContractVersion[];
}
interface Discount {
  discountId: string; name: string; type: string; value: number;
  minAmount: number; minQuantity: number; stacking: string;
  validFrom: string; validTo: string; status: string; createdAtUtc: string;
}
interface Negotiation {
  negotiationId: string; clinicId: string; clinicName?: string | null;
  itemId: string; itemCode?: string | null; itemName?: string | null;
  unitPrice: number; currency: string; validFrom: string; validTo: string;
  contractId?: string | null; reason: string; status: string; version: number;
  currentEffectivePrice?: number | null; percentageDifference?: number | null;
  createdAtUtc: string;
}
interface ChangeLine {
  itemId: string; itemCode?: string | null; itemName?: string | null;
  oldPrice: number; newPrice: number;
}
interface ChangeRequest {
  changeId: string; listId?: string | null; listName?: string | null;
  effectiveDate: string; reason: string; status: string; createdAtUtc: string;
  appliedAtUtc?: string | null; lines: ChangeLine[];
  requiresApproval: boolean; maxIncreasePercent: number;
}
interface Approval {
  approvalId: string; targetKind: string; targetId: string; status: string;
  requestedByMembershipId: string; decidedByMembershipId?: string | null;
  decisionReason?: string | null; createdAtUtc: string; decidedAtUtc?: string | null;
}
interface Policy {
  policyId: string; dimension: string; threshold: number; enabled: boolean; createdAtUtc: string;
}
interface Assignment {
  assignmentId: string; clinicId: string; clinicName?: string | null;
  listId: string; listName?: string | null; validFrom: string; validTo?: string | null;
  status: string; createdAtUtc: string;
}
interface HistoryRow {
  historyId: string; itemId: string; itemCode?: string | null; clinicId?: string | null;
  listId?: string | null; contractId?: string | null; negotiationId?: string | null;
  unitPrice: number; currency: string; source: string; validFrom: string; validTo?: string | null;
  version?: number | null; changedByMembershipId?: string | null;
  reason: string; createdAtUtc: string;
}
interface PricingStep {
  kind: string; label: string; before?: number | null; after?: number | null;
  sourceId?: string | null; detail: string; excluded?: boolean;
}
interface Quote {
  itemId: string; itemCode: string; currency: string; quantity: number;
  unitPrice: number; listAmount: number; discountTotal: number; lineTotal: number;
  source: string; sourceId?: string | null; effectiveDate: string;
  calculatedAtUtc: string; breakdown: PricingStep[];
}
interface CasePreviewLine {
  caseLineId: string; itemId: string; itemCode?: string | null; description: string;
  quantity: number; unitPrice: number; source: string; sourceId?: string | null; lineTotal: number;
}
interface CasePreview {
  caseId: string; caseNumber: string; clinicId: string; clinicName?: string | null;
  currency: string; subtotal: number; estimatedDiscountTotal: number;
  calculatedAtUtc: string; isEstimate: boolean; lines: CasePreviewLine[]; note: string;
}
interface Clinic { clinicId: string; name: string }
interface CatalogItem { itemId: string; code: string; name: string; currency?: string | null; basePrice?: number | null }
interface PriceList { listId: string; name: string; currency: string; isActive: boolean }
interface MemberRow { membershipId: string; userName: string }

/** Parse decimal text strictly: empty or non-finite → null (never NaN). */
function toFiniteNumber(raw: string): number | null {
  const trimmed = raw.trim();
  if (trimmed === '') return null;
  const n = Number(trimmed);
  return Number.isFinite(n) ? n : null;
}

/** Adjacent-row delta with Number.isFinite guards; null when not computable. */
function diffVsPrevious(current: number, previous: number | null | undefined): { diff: number; pct: number | null } | null {
  if (!Number.isFinite(current) || previous === null || previous === undefined || !Number.isFinite(previous)) return null;
  const prev = previous as number;
  const diff = current - prev;
  if (!Number.isFinite(diff)) return null;
  if (prev === 0) return { diff, pct: null };
  const pct = (diff / prev) * 100;
  return Number.isFinite(pct) ? { diff, pct } : { diff, pct: null };
}

function approvalTargetTab(kind: string): Tab {
  if (kind === 'negotiated-price') return 'negotiations';
  if (kind === 'price-change') return 'changes';
  if (kind === 'contract') return 'contracts';
  if (kind === 'price-list') return 'assignments';
  return 'approvals';
}

function approvalDimensionFor(kind: string): string | null {
  if (kind === 'negotiated-price') return 'negotiated-deviation-percent';
  if (kind === 'price-change') return 'price-change-percent';
  return null;
}

function scopeLabel(scope: string, targetJson: string | null | undefined, t: Dict): string {
  // The pricing engine treats an empty target list as "all" (see
  // CommercialPricingEngine.cs: empty array = all). A rule saved with
  // Service/Category scope but no targets is therefore org-wide, and the UI
  // must not call it a service/category rule.
  const targets = (targetJson ?? '').trim();
  const hasTargets = targets !== '' && targets !== '[]' && targets !== 'null';
  if (scope === 'All' || !hasTargets) return t.coScopeAll;
  if (scope === 'Service') return t.coScopeService;
  if (scope === 'Category') return t.coScopeCategory;
  return scope;
}

function stackingLabel(stacking: string, t: Dict): string {
  if (stacking === 'None') return t.coStackingNone;
  if (stacking === 'BestOnly') return t.coStackingBestOnly;
  if (stacking === 'All') return t.coStackingAll;
  return stacking;
}

/** Currency already attached to the clinic: an active contract wins, then its
 *  assigned price list. Falls back to the active list currency, never a
 *  hardcoded code. Empty means "let the operator choose". */
function clinicCurrency(
  clinicId: string,
  contracts: ContractSummary[],
  assignments: Assignment[],
  lists: PriceList[],
): string {
  if (clinicId) {
    const forClinic = contracts.filter((c) => c.clinicId === clinicId && c.currency);
    const contract = forClinic.find((c) => c.status === 'Active')
      ?? forClinic.find((c) => c.status !== 'Terminated' && c.status !== 'Expired');
    if (contract) return contract.currency.trim().toUpperCase();
    const assignment = assignments.find((a) => a.clinicId === clinicId && a.status === 'Active')
      ?? assignments.find((a) => a.clinicId === clinicId);
    const assigned = lists.find((l) => l.listId === assignment?.listId);
    if (assigned) return assigned.currency.trim().toUpperCase();
  }
  return (lists.find((l) => l.isActive)?.currency ?? lists[0]?.currency ?? '').trim().toUpperCase();
}

type Tab =
  | 'overview' | 'rules' | 'contracts' | 'discounts' | 'negotiations' | 'changes'
  | 'approvals' | 'policies' | 'assignments' | 'history' | 'evaluate';

function toneFor(status: string): 'ok' | 'warn' | 'err' | 'mute' {
  switch (status) {
    case 'Active': case 'Approved': case 'Applied': case 'Auto': return 'ok';
    case 'Draft': case 'Proposed': case 'Submitted': case 'Pending': case 'PendingApproval': case 'Scheduled': return 'warn';
    case 'Rejected': case 'Terminated': case 'Cancelled': case 'Expired': return 'err';
    default: return 'mute';
  }
}

export function CommercialPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [tab, setTab] = useState<Tab>('overview');

  const rules = useApi<PriceRule[]>(`/orgs/${orgId}/commercial/rules`);
  const contracts = useApi<ContractSummary[]>(`/orgs/${orgId}/commercial/contracts`);
  const discounts = useApi<Discount[]>(`/orgs/${orgId}/commercial/discounts`);
  const negotiations = useApi<Negotiation[]>(`/orgs/${orgId}/commercial/negotiations`);
  const changes = useApi<ChangeRequest[]>(`/orgs/${orgId}/commercial/price-changes`);
  const approvals = useApi<Approval[]>(`/orgs/${orgId}/commercial/approvals`);
  const policies = useApi<Policy[]>(`/orgs/${orgId}/commercial/approval-policies`);
  const assignments = useApi<Assignment[]>(`/orgs/${orgId}/commercial/assignments`);

  const refreshAll = () => {
    rules.refresh(); contracts.refresh(); discounts.refresh(); negotiations.refresh();
    changes.refresh(); approvals.refresh(); policies.refresh(); assignments.refresh();
  };

  const tabs: { id: Tab; label: string }[] = [
    { id: 'overview', label: t.coTabOverview },
    { id: 'rules', label: t.coTabRules },
    { id: 'contracts', label: t.coTabContracts },
    { id: 'discounts', label: t.coTabDiscounts },
    { id: 'negotiations', label: t.coTabNegotiations },
    { id: 'changes', label: t.coTabChanges },
    { id: 'approvals', label: t.coTabApprovals },
    { id: 'policies', label: t.coTabPolicies },
    { id: 'assignments', label: t.coTabAssignments },
    { id: 'history', label: t.coTabHistory },
    { id: 'evaluate', label: t.coTabEvaluate },
  ];

  return (
    <Page title={t.coTitle} eyebrow={t.coEyebrow} description={t.coHint}>
      <div className="mb-4">
        <SegmentedControl
          label={t.coTitle}
          value={tab}
          onChange={(v) => setTab(v as Tab)}
          options={tabs.map((x) => ({ value: x.id, label: x.label }))}
        />
      </div>
      <div className="flex flex-col gap-4">
        {tab === 'overview' ? <OverviewTab t={t} data={{ rules, contracts, discounts, negotiations, changes, approvals, assignments }} /> : null}
        {tab === 'rules' ? <RulesTab t={t} orgId={orgId!} rules={rules} onChanged={refreshAll} /> : null}
        {tab === 'contracts' ? <ContractsTab t={t} orgId={orgId!} contracts={contracts} onChanged={refreshAll} /> : null}
        {tab === 'discounts' ? <DiscountsTab t={t} orgId={orgId!} discounts={discounts} onChanged={refreshAll} /> : null}
        {tab === 'negotiations' ? <NegotiationsTab t={t} orgId={orgId!} negotiations={negotiations} contracts={contracts.data ?? []} assignments={assignments.data ?? []} onChanged={refreshAll} /> : null}
        {tab === 'changes' ? <ChangesTab t={t} orgId={orgId!} changes={changes} onChanged={refreshAll} /> : null}
        {tab === 'approvals' ? <ApprovalsTab t={t} orgId={orgId!} approvals={approvals} policies={policies.data ?? []} onChanged={refreshAll} lang={lang} /> : null}
        {tab === 'policies' ? <PoliciesTab t={t} orgId={orgId!} policies={policies} onChanged={refreshAll} /> : null}
        {tab === 'assignments' ? <AssignmentsTab t={t} orgId={orgId!} assignments={assignments} onChanged={refreshAll} /> : null}
        {tab === 'history' ? <HistoryTab t={t} orgId={orgId!} lang={lang} /> : null}
        {tab === 'evaluate' ? <EvaluateTab t={t} orgId={orgId!} lang={lang} /> : null}
      </div>
    </Page>
  );
}

// ── Overview ────────────────────────────────────────────────────────────────

function OverviewTab({ t, data }: {
  t: Dict; data: {
    rules: { data?: PriceRule[] | null; loading: boolean; error: unknown };
    contracts: { data?: ContractSummary[] | null; loading: boolean; error: unknown };
    discounts: { data?: Discount[] | null; loading: boolean; error: unknown };
    negotiations: { data?: Negotiation[] | null; loading: boolean; error: unknown };
    changes: { data?: ChangeRequest[] | null; loading: boolean; error: unknown };
    approvals: { data?: Approval[] | null; loading: boolean; error: unknown };
    assignments: { data?: Assignment[] | null; loading: boolean; error: unknown };
  };
}) {
  const { lang } = useLang();
  const cards = [
    { label: t.coActiveRules, value: (data.rules.data ?? []).filter((r) => r.status === 'Active').length },
    { label: t.coActiveContracts, value: (data.contracts.data ?? []).filter((c) => c.status === 'Active').length },
    { label: t.coActiveDiscounts, value: (data.discounts.data ?? []).filter((d) => d.status === 'Active').length },
    { label: t.coApprovedNegotiations, value: (data.negotiations.data ?? []).filter((n) => n.status === 'Approved').length },
    { label: t.coPendingApprovals, value: (data.approvals.data ?? []).filter((a) => a.status === 'Pending').length },
    { label: t.coPendingChanges, value: (data.changes.data ?? []).filter((c) => c.status === 'Submitted' || c.status === 'Scheduled' || c.status === 'Approved').length },
    { label: t.coActiveAssignments, value: (data.assignments.data ?? []).filter((a) => a.status === 'Active').length },
  ];
  return (
    <>
      <Section title={t.coTabOverview} hint={t.coOverviewHint}>
        <div className="grid grid-cols-2 gap-3 md:grid-cols-4">
          {cards.map((c) => (
            <div key={c.label} className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4">
              <div className="tnum text-2xl font-bold">{formatCount(c.value, lang)}</div>
              <div className="mt-1 text-xs st-faint">{c.label}</div>
            </div>
          ))}
        </div>
      </Section>
      <p className="text-xs st-faint">{t.coAuditNote}</p>
    </>
  );
}

// ── Rules ───────────────────────────────────────────────────────────────────

function RulesTab({ t, orgId, rules, onChanged }: {
  t: Dict; orgId: string; rules: ReturnType<typeof useApi<PriceRule[]>>; onChanged: () => void;
}) {
  const [name, setName] = useState('');
  const [type, setType] = useState('Percentage');
  const [value, setValue] = useState('');
  const [scope, setScope] = useState('All');
  const { lang } = useLang();
  const [priority, setPriority] = useState('10');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [error, setError] = useState<unknown>(null);
  const create = useMutation();
  const valueNum = toFiniteNumber(value);
  const valueValid = valueNum !== null && Number.isFinite(valueNum)
    && (type === 'Percentage' ? valueNum > 0 && valueNum <= 100 : valueNum > 0);
  const priorityNum = toFiniteNumber(priority);
  const priorityValid = priority.trim() === '' || (priorityNum !== null && Number.isFinite(priorityNum));
  const formValid = name.trim().length >= 2 && valueValid && priorityValid;

  async function submit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    if (!formValid) {
      setError(new Error(t.errValidation));
      return;
    }
    await create.run(async () => {
      const today = new Date();
      await api(`/orgs/${orgId}/commercial/rules`, {
        method: 'POST',
        body: JSON.stringify({
          name: name.trim(), type, value: valueNum, scope,
          targetJson: '[]', clinicScopeJson: '[]',
          priority: priorityNum ?? 10,
          validFrom: from || today.toISOString().slice(0, 10),
          validTo: to || '2099-12-31',
        }),
      });
    }, () => { setName(''); setValue(''); onChanged(); rules.refresh(); });
    if (create.error) setError(create.error);
  }

  const archive = useMutation();
  return (
    <Section title={t.coTabRules} hint={t.coRuleHint}>
      <form onSubmit={submit} className="mb-4 flex max-w-3xl flex-wrap items-end gap-2">
        <div className="min-w-0 flex-1">
          <Field label={t.coName}>
            <TextInput value={name} onChange={(e) => setName(e.target.value)} required minLength={2} />
          </Field>
        </div>
        <div className="w-32">
          <Field label={t.coType}>
            <Select value={type} onChange={(e) => setType(e.target.value)}>
              <option value="Percentage">{t.coTypePercentage}</option>
              <option value="FixedAmount">{t.coTypeFixed}</option>
            </Select>
          </Field>
        </div>
        <div className="w-28">
          <Field label={t.coValue}>
            <TextInput
              value={value}
              onChange={(e) => setValue(e.target.value)}
              inputMode="decimal"
              dir="ltr"
              aria-invalid={(value !== '' && !valueValid) || undefined}
              className={`tnum ${(value !== '' && !valueValid) ? 'border-[var(--err)]! focus:border-[var(--err)]!' : ''}`}
              required
            />
          </Field>
        </div>
        <div className="w-36">
          <Field label={t.coScope}>
            <Select value={scope} onChange={(e) => setScope(e.target.value)}>
              <option value="All">{t.coScopeAll}</option>
            </Select>
          </Field>
        </div>
        <div className="w-24">
          <Field label={t.coPriority}>
            <TextInput
              value={priority}
              onChange={(e) => setPriority(e.target.value)}
              inputMode="numeric"
              dir="ltr"
              aria-invalid={(priority !== '' && !priorityValid) || undefined}
              className={`tnum ${(priority !== '' && !priorityValid) ? 'border-[var(--err)]! focus:border-[var(--err)]!' : ''}`}
            />
          </Field>
        </div>
        <div className="w-36">
          <Field label={t.coValidFrom}>
            <DateInput  value={from} onChange={(e) => setFrom(e.target.value)} className="tnum" dir="ltr" />
          </Field>
        </div>
        <div className="w-36">
          <Field label={t.coValidTo}>
            <DateInput  value={to} onChange={(e) => setTo(e.target.value)} className="tnum" dir="ltr" />
          </Field>
        </div>
        <Button type="submit" disabled={create.busy || !formValid}>{t.coCreateRule}</Button>
      </form>
      {!valueValid && value !== '' ? (
        <p role="alert" className="mb-2 text-xs st-err">{t.errValidation}</p>
      ) : null}
      {error ? <div className="mb-3"><ErrorBox error={error} /></div> : null}
      {rules.loading ? <Skeleton lines={3} /> : rules.error ? <ErrorBox error={rules.error} onRetry={rules.refresh} />
        : !rules.data || rules.data.length === 0 ? <Empty>{t.coNoRules}</Empty>
          : (
            <ul className="flex flex-col gap-2">
              {rules.data.map((r) => (
                <li key={r.ruleId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2">
                  <span className="min-w-0 flex-1">
                    <span className="block truncate text-sm font-semibold">{r.name}</span>
                    <span className="tnum block text-xs st-faint">
                      <span dir="ltr">{r.type === 'Percentage' ? `${formatCount(r.value, lang)}%` : formatCount(r.value, lang)}</span> · {scopeLabel(r.scope, r.targetJson, t)} · {t.coPriority} {formatCount(r.priority, lang)} · <span dir="ltr">{formatDate(r.validFrom, lang)} → {formatDate(r.validTo, lang)}</span>
                    </span>
                  </span>
                  <span className="flex items-center gap-2">
                    <Pill tone={toneFor(r.status)}><StatusText code={r.status} /></Pill>
                    <SecondaryButton
                      disabled={archive.busy}
                      onClick={() => void archive.run(
                        () => api(`/commercial/rules/${r.ruleId}/status`, {
                          method: 'POST',
                          body: JSON.stringify({ status: r.status === 'Active' ? 'Archived' : 'Active' }),
                        }),
                        () => { onChanged(); rules.refresh(); },
                      )}
                    >
                      {r.status === 'Active' ? t.coArchive : t.coActivate}
                    </SecondaryButton>
                  </span>
                </li>
              ))}
            </ul>
          )}
    </Section>
  );
}

// ── Contracts ───────────────────────────────────────────────────────────────

function ContractsTab({ t, orgId, contracts, onChanged }: {
  t: Dict; orgId: string; contracts: ReturnType<typeof useApi<ContractSummary[]>>; onChanged: () => void;
}) {
  const { lang } = useLang();
  const clinics = useApi<{ items: Clinic[]; total: number }>(`/orgs/${orgId}/clinics?page=1&pageSize=200`);
  const [number, setNumber] = useState('');
  const [title, setTitle] = useState('');
  const [clinicId, setClinicId] = useState('');
  const [currency, setCurrency] = useState('USD');
  const [start, setStart] = useState('');
  const [end, setEnd] = useState('');
  const [error, setError] = useState<unknown>(null);
  const [openId, setOpenId] = useState<string | null>(null);
  const create = useMutation();
  const currencyCode = currency.trim().toUpperCase();
  const currencyValid = /^[A-Z]{3}$/.test(currencyCode);
  const contractFormValid = clinicId !== '' && number.trim().length >= 2 && title.trim().length >= 2 && currencyValid;

  async function submit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    if (!contractFormValid) {
      setError(new Error(t.errValidation));
      return;
    }
    const today = new Date();
    await create.run(async () => {
      await api(`/orgs/${orgId}/commercial/contracts`, {
        method: 'POST',
        body: JSON.stringify({
          clinicId, number: number.trim(), title: title.trim(), currency: currencyCode || 'USD',
          startDate: start || today.toISOString().slice(0, 10),
          endDate: end || '2099-12-31',
        }),
      });
    }, () => { setNumber(''); setTitle(''); onChanged(); contracts.refresh(); });
    if (create.error) setError(create.error);
  }

  return (
    <Section title={t.coTabContracts} hint={t.coContractsHint}>
      <form onSubmit={submit} className="mb-4 flex max-w-4xl flex-wrap items-end gap-2">
        <div className="w-40">
          <Field label={t.coClinic}>
            <Select value={clinicId} onChange={(e) => setClinicId(e.target.value)} required>
              <option value="">…</option>
              {(clinics.data?.items ?? []).map((c) => (
                <option key={c.clinicId} value={c.clinicId}>{c.name}</option>
              ))}
            </Select>
          </Field>
        </div>
        <div className="w-36">
          <Field label={t.coNumber}>
            <TextInput value={number} onChange={(e) => setNumber(e.target.value)} required minLength={2} dir="ltr" />
          </Field>
        </div>
        <div className="min-w-0 flex-1">
          <Field label={t.coContractTitle}>
            <TextInput value={title} onChange={(e) => setTitle(e.target.value)} required minLength={2} />
          </Field>
        </div>
        <div className="w-24">
          <Field label={t.coCurrency}>
            <TextInput
              value={currency}
              onChange={(e) => setCurrency(e.target.value.toUpperCase())}
              maxLength={3}
              dir="ltr"
              aria-invalid={!currencyValid || undefined}
              className={`tnum ${!currencyValid ? 'border-[var(--err)]! focus:border-[var(--err)]!' : ''}`}
            />
          </Field>
        </div>
        <div className="w-36">
          <Field label={t.coStartDate}>
            <DateInput  value={start} onChange={(e) => setStart(e.target.value)} className="tnum" dir="ltr" />
          </Field>
        </div>
        <div className="w-36">
          <Field label={t.coEndDate}>
            <DateInput  value={end} onChange={(e) => setEnd(e.target.value)} className="tnum" dir="ltr" />
          </Field>
        </div>
        <Button type="submit" disabled={create.busy || !contractFormValid}>{t.coCreateContract}</Button>
      </form>
      {error ? <div className="mb-3"><ErrorBox error={error} /></div> : null}
      {contracts.loading ? <Skeleton lines={3} /> : contracts.error ? <ErrorBox error={contracts.error} onRetry={contracts.refresh} />
        : !contracts.data || contracts.data.length === 0 ? <Empty>{t.coNoContracts}</Empty>
          : (
            <ul className="flex flex-col gap-2">
              {contracts.data.map((c) => (
                <li key={c.contractId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <button
                      className="min-h-[44px] min-w-0 flex-1 text-start"
                      onClick={() => setOpenId(openId === c.contractId ? null : c.contractId)}
                      aria-expanded={openId === c.contractId}
                    >
                      <span className="tnum block truncate text-sm font-semibold" dir="ltr">{c.number} · {c.title}</span>
                      <span className="tnum block text-xs st-faint" title={c.clinicId}>
                        {c.clinicName ?? <span dir="ltr">{c.clinicId.slice(0, 8)}</span>} · <span dir="ltr">{c.currency}</span> · <span dir="ltr">{formatDate(c.startDate, lang)} → {formatDate(c.endDate, lang)}</span> · {t.coVersion} {formatCount(c.version, lang)}
                      </span>
                    </button>
                    <span className="flex items-center gap-2">
                      <Pill tone={toneFor(c.status)}><StatusText code={c.status} /></Pill>
                    </span>
                  </div>
                  {openId === c.contractId ? (
                    <ContractActions t={t} orgId={orgId} contractId={c.contractId} onChanged={onChanged} />
                  ) : null}
                </li>
              ))}
            </ul>
          )}
    </Section>
  );
}

function ContractActions({ t, orgId, contractId, onChanged }: {
  t: Dict; orgId: string; contractId: string; onChanged: () => void;
}) {
  const detail = useApi<ContractDetails>(`/commercial/contracts/${contractId}`);
  const { lang } = useLang();
  const items = useApi<{ items: CatalogItem[]; total: number }>(`/orgs/${orgId}/catalog/items?includeInactive=false&page=1&pageSize=200`);
  const [itemId, setItemId] = useState('');
  const [unitPrice, setUnitPrice] = useState('');
  const [discountPercent, setDiscountPercent] = useState('');
  const [amendReason, setAmendReason] = useState('');
  const [amendOpen, setAmendOpen] = useState(false);
  const [terminateOpen, setTerminateOpen] = useState(false);
  const lineMutation = useMutation();
  const statusMutation = useMutation();
  const amendMutation = useMutation();
  const contractCurrency = (detail.data?.currency ?? '').trim().toUpperCase();
  const selectedItem = (items.data?.items ?? []).find((i) => i.itemId === itemId) ?? null;
  const selectedItemCurrency = (selectedItem?.currency ?? '').trim().toUpperCase();
  const currencyMismatch = !!itemId && !!selectedItemCurrency && !!contractCurrency
    && selectedItemCurrency !== contractCurrency;
  const unitNum = toFiniteNumber(unitPrice);
  const unitValid = unitPrice.trim() === '' || (unitNum !== null && unitNum >= 0 && unitNum <= 999_999_999);
  const discountNum = toFiniteNumber(discountPercent);
  const discountValid = discountPercent.trim() === ''
    || (discountNum !== null && discountNum > 0 && discountNum <= 100);
  const lineFormValid = !!itemId && (unitPrice !== '' || discountPercent !== '')
    && unitValid && discountValid && !currencyMismatch;
  const lineIsFieldError = lineMutation.error instanceof ApiError && lineMutation.error.problem.status === 400;

  return (
    <div className="mt-3 border-t border-[var(--border)] pt-3">
      {detail.loading ? <Skeleton lines={2} /> : detail.error ? <ErrorBox error={detail.error} onRetry={detail.refresh} /> : detail.data ? (
        <div className="flex flex-col gap-3">
          <div className="text-xs st-faint">{t.coVersions}: {detail.data.versions.map((v) => `${formatCount(v.version, lang)} (${v.reason})`).join(' · ')}</div>
          <p className="tnum text-xs st-faint" dir="ltr">{t.coContractCurrency}: {detail.data.currency}</p>
          <div className="flex flex-wrap items-end gap-2">
            <div className="w-48">
              <Field label={t.coItem}>
                <Select
                  value={itemId}
                  onChange={(e) => setItemId(e.target.value)}
                  aria-invalid={currencyMismatch || undefined}
                >
                  <option value="">…</option>
                  {(items.data?.items ?? []).map((i) => (
                    <option key={i.itemId} value={i.itemId}>{i.code} · {i.name}</option>
                  ))}
                </Select>
              </Field>
            </div>
            <div className="w-32">
              <Field label={t.coUnitPrice}>
                <TextInput
                  value={unitPrice}
                  onChange={(e) => setUnitPrice(e.target.value)}
                  inputMode="decimal"
                  dir="ltr"
                  aria-invalid={(!unitValid || lineIsFieldError) || undefined}
                  className={`tnum ${(!unitValid || lineIsFieldError) ? 'border-[var(--err)]! focus:border-[var(--err)]!' : ''}`}
                />
              </Field>
            </div>
            <div className="w-32">
              <Field label={t.coDiscountPercent}>
                <TextInput
                  value={discountPercent}
                  onChange={(e) => setDiscountPercent(e.target.value)}
                  inputMode="decimal"
                  dir="ltr"
                  aria-invalid={(!discountValid || lineIsFieldError) || undefined}
                  className={`tnum ${(!discountValid || lineIsFieldError) ? 'border-[var(--err)]! focus:border-[var(--err)]!' : ''}`}
                />
              </Field>
            </div>
            <Button
              disabled={lineMutation.busy || !lineFormValid}
              onClick={() => {
                if (!lineFormValid) return;
                return void lineMutation.run(
                () => api(`/commercial/contracts/${contractId}/lines`, {
                  method: 'POST',
                  body: JSON.stringify({
                    itemId,
                    unitPrice: unitPrice === '' ? null : unitNum,
                    discountPercent: discountPercent === '' ? null : discountNum,
                  }),
                }),
                () => { setItemId(''); setUnitPrice(''); setDiscountPercent(''); detail.refresh(); },
                )}
              }
            >
              {t.coAddLine}
            </Button>
          </div>
          {selectedItem && selectedItemCurrency ? (
            <p className="tnum text-xs st-faint" dir="ltr">
              {t.coItemCurrency}: {selectedItemCurrency} · {t.coContractCurrency}: {contractCurrency}
            </p>
          ) : null}
          {currencyMismatch ? (
            <p role="alert" className="text-xs st-err">
              {tx(t.coCurrencyMismatch, { item: selectedItemCurrency, contract: contractCurrency })}
            </p>
          ) : null}
          {unitPrice !== '' && !unitValid ? (
            <p role="alert" className="text-xs st-err">{t.errValidation}</p>
          ) : null}
          {discountPercent !== '' && !discountValid ? (
            <p role="alert" className="text-xs st-err">{t.errValidation}</p>
          ) : null}
          {lineIsFieldError ? (
            <p role="alert" className="text-xs st-err">
              {currencyMismatch
                ? tx(t.coCurrencyMismatch, { item: selectedItemCurrency, contract: contractCurrency })
                : t.errValidation}
            </p>
          ) : null}
          {lineMutation.error && !lineIsFieldError ? <ErrorBox error={lineMutation.error} /> : null}
          {detail.data.lines.length === 0 ? <Empty>{t.coNoData}</Empty> : (
            <ul className="flex flex-col gap-1.5">
              {detail.data.lines.map((l) => (
                <li key={l.contractLineId} className="tnum flex items-center justify-between gap-2 rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
                  <span className="truncate">{l.itemCode} · {l.itemName}</span>
                  <span>{formatMoney(l.unitPrice, detail.data!.currency, lang)}{l.discountPercent ? (<> · <span dir="ltr">−{formatCount(l.discountPercent, lang)}%</span></>) : ''}</span>
                </li>
              ))}
            </ul>
          )}
          <div className="flex flex-wrap items-center gap-2">
            {detail.data.status === 'Draft' ? (
              <SecondaryButton
                disabled={statusMutation.busy}
                onClick={() => void statusMutation.run(
                  () => api(`/commercial/contracts/${contractId}/status`, { method: 'POST', body: JSON.stringify({ status: 'Active' }) }),
                  () => { detail.refresh(); onChanged(); },
                )}
              >
                {t.coActivateContract}
              </SecondaryButton>
            ) : null}
            {detail.data.status === 'Active' ? (
              <SecondaryButton
                disabled={statusMutation.busy}
                onClick={() => void statusMutation.run(
                  () => api(`/commercial/contracts/${contractId}/status`, { method: 'POST', body: JSON.stringify({ status: 'Suspended' }) }),
                  () => { detail.refresh(); onChanged(); },
                )}
              >
                {t.coSuspend}
              </SecondaryButton>
            ) : null}
            {detail.data.status === 'Active' || detail.data.status === 'Suspended' ? (
              <SecondaryButton
                disabled={statusMutation.busy}
                onClick={() => setTerminateOpen(true)}
              >
                {t.coTerminate}
              </SecondaryButton>
            ) : null}
            <SecondaryButton disabled={amendMutation.busy} onClick={() => setAmendOpen(true)}>{t.coAmend}</SecondaryButton>
          </div>
          {statusMutation.error ? <ErrorBox error={statusMutation.error} /> : null}
          {amendOpen ? (
            <Dialog title={t.coAmend} onClose={() => setAmendOpen(false)}>
              <Field label={t.coAmendReason}>
                <TextArea value={amendReason} onChange={(e) => setAmendReason(e.target.value)} rows={2} />
              </Field>
              {amendReason.trim().length < 3 ? (
                <p className="mt-1 text-xs st-faint" role="alert">{t.reasonTooShort}</p>
              ) : null}
              <div className="mt-3 flex justify-end gap-2">
                <SecondaryButton onClick={() => setAmendOpen(false)}>{t.cancel}</SecondaryButton>
                <Button
                  disabled={amendMutation.busy || amendReason.trim().length < 3}
                  onClick={() => void amendMutation.run(
                    () => api(`/commercial/contracts/${contractId}/amend`, {
                      method: 'POST', body: JSON.stringify({ reason: amendReason.trim() }),
                    }),
                    () => { setAmendOpen(false); setAmendReason(''); detail.refresh(); onChanged(); },
                  )}
                >
                  {t.coAmend}
                </Button>
              </div>
              {amendMutation.error ? <ErrorBox error={amendMutation.error} /> : null}
            </Dialog>
          ) : null}
          {terminateOpen ? (
            <ConfirmDialog
              title={t.coTerminate}
              body={
                <div className="flex flex-col gap-1">
                  <span>{t.coClinic}: <span className="font-semibold">{detail.data.clinicName ?? detail.data.clinicId}</span></span>
                  <span className="tnum" dir="ltr">{detail.data.number} · {detail.data.title}</span>
                  <span>{t.coEndDate}: <span className="tnum" dir="ltr">{formatDate(detail.data.endDate, lang)}</span></span>
                </div>
              }
              confirmLabel={t.coTerminate}
              cancelLabel={t.cancel}
              busy={statusMutation.busy}
              onConfirm={() => void statusMutation.run(
                () => api(`/commercial/contracts/${contractId}/status`, { method: 'POST', body: JSON.stringify({ status: 'Terminated' }) }),
                () => { setTerminateOpen(false); detail.refresh(); onChanged(); },
              )}
              onCancel={() => setTerminateOpen(false)}
            />
          ) : null}
        </div>
      ) : null}
    </div>
  );
}

// ── Discounts ───────────────────────────────────────────────────────────────

function DiscountsTab({ t, orgId, discounts, onChanged }: {
  t: Dict; orgId: string; discounts: ReturnType<typeof useApi<Discount[]>>; onChanged: () => void;
}) {
  const [name, setName] = useState('');
  const [type, setType] = useState('Percentage');
  const [value, setValue] = useState('');
  const { lang } = useLang();
  const [stacking, setStacking] = useState('None');
  const [minAmount, setMinAmount] = useState('0');
  const [minQuantity, setMinQuantity] = useState('0');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [error, setError] = useState<unknown>(null);
  const create = useMutation();
  const valueNum = toFiniteNumber(value);
  const valueValid = valueNum !== null
    && (type === 'Percentage' ? valueNum > 0 && valueNum <= 100 : valueNum > 0);
  const minAmountNum = toFiniteNumber(minAmount);
  const minAmountValid = minAmount.trim() === '' || (minAmountNum !== null && minAmountNum >= 0);
  const minQtyNum = toFiniteNumber(minQuantity);
  const minQtyValid = minQuantity.trim() === '' || (minQtyNum !== null && Number.isInteger(minQtyNum) && minQtyNum >= 0);
  const formValid = name.trim().length >= 2 && valueValid && minAmountValid && minQtyValid;

  async function submit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    if (!formValid) {
      setError(new Error(t.errValidation));
      return;
    }
    const today = new Date();
    await create.run(async () => {
      await api(`/orgs/${orgId}/commercial/discounts`, {
        method: 'POST',
        body: JSON.stringify({
          name: name.trim(), type, value: valueNum, minAmount: minAmountNum ?? 0,
          minQuantity: minQtyNum ?? 0, itemScopeJson: '[]', categoryScopeJson: '[]',
          clinicScopeJson: '[]', stacking,
          validFrom: from || today.toISOString().slice(0, 10), validTo: to || '2099-12-31',
        }),
      });
    }, () => { setName(''); setValue(''); onChanged(); discounts.refresh(); });
    if (create.error) setError(create.error);
  }

  const archive = useMutation();
  return (
    <Section title={t.coTabDiscounts} hint={t.coDiscountsHint}>
      <form onSubmit={submit} className="mb-4 flex max-w-3xl flex-wrap items-end gap-2">
        <div className="min-w-0 flex-1">
          <Field label={t.coName}>
            <TextInput value={name} onChange={(e) => setName(e.target.value)} required minLength={2} />
          </Field>
        </div>
        <div className="w-32">
          <Field label={t.coType}>
            <Select value={type} onChange={(e) => setType(e.target.value)}>
              <option value="Percentage">{t.coTypePercentage}</option>
              <option value="FixedAmount">{t.coTypeFixed}</option>
            </Select>
          </Field>
        </div>
        <div className="w-28">
          <Field label={t.coValue}>
            <TextInput
              value={value}
              onChange={(e) => setValue(e.target.value)}
              inputMode="decimal"
              dir="ltr"
              aria-invalid={(value !== '' && !valueValid) || undefined}
              className={`tnum ${(value !== '' && !valueValid) ? 'border-[var(--err)]! focus:border-[var(--err)]!' : ''}`}
              required
            />
          </Field>
        </div>
        <div className="w-40">
          <Field label={t.coStacking}>
            <Select value={stacking} onChange={(e) => setStacking(e.target.value)}>
              <option value="None">{t.coStackingNone}</option>
              <option value="BestOnly">{t.coStackingBestOnly}</option>
              <option value="All">{t.coStackingAll}</option>
            </Select>
          </Field>
        </div>
        <div className="w-28">
          <Field label={t.coMinAmount}>
            <TextInput
              value={minAmount}
              onChange={(e) => setMinAmount(e.target.value)}
              inputMode="decimal"
              dir="ltr"
              aria-invalid={!minAmountValid || undefined}
              className={`tnum ${!minAmountValid ? 'border-[var(--err)]! focus:border-[var(--err)]!' : ''}`}
            />
          </Field>
        </div>
        <div className="w-28">
          <Field label={t.coMinQuantity}>
            <TextInput
              value={minQuantity}
              onChange={(e) => setMinQuantity(e.target.value)}
              inputMode="numeric"
              dir="ltr"
              aria-invalid={!minQtyValid || undefined}
              className={`tnum ${!minQtyValid ? 'border-[var(--err)]! focus:border-[var(--err)]!' : ''}`}
            />
          </Field>
        </div>
        <div className="w-36">
          <Field label={t.coValidFrom}>
            <DateInput  value={from} onChange={(e) => setFrom(e.target.value)} className="tnum" dir="ltr" />
          </Field>
        </div>
        <div className="w-36">
          <Field label={t.coValidTo}>
            <DateInput  value={to} onChange={(e) => setTo(e.target.value)} className="tnum" dir="ltr" />
          </Field>
        </div>
        <Button type="submit" disabled={create.busy || !formValid}>{t.coCreateDiscount}</Button>
      </form>
      {!formValid && (value !== '' || minAmount !== '0' || minQuantity !== '0') ? (
        <p role="alert" className="mb-2 text-xs st-err">{t.errValidation}</p>
      ) : null}
      {error ? <div className="mb-3"><ErrorBox error={error} /></div> : null}
      {discounts.loading ? <Skeleton lines={3} /> : discounts.error ? <ErrorBox error={discounts.error} onRetry={discounts.refresh} />
        : !discounts.data || discounts.data.length === 0 ? <Empty>{t.coNoDiscounts}</Empty>
          : (
            <ul className="flex flex-col gap-2">
              {discounts.data.map((d) => (
                <li key={d.discountId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2">
                  <span className="min-w-0 flex-1">
                    <span className="block truncate text-sm font-semibold">{d.name}</span>
                    <span className="tnum block text-xs st-faint">
                      <span dir="ltr">{d.type === 'Percentage' ? `${formatCount(d.value, lang)}%` : formatMoney(d.value, null, lang)}</span> · {t.coStacking}: {stackingLabel(d.stacking, t)} · {t.coMinQuantity} ≥ {formatCount(d.minQuantity, lang)} · <span dir="ltr">{formatDate(d.validFrom, lang)} → {formatDate(d.validTo, lang)}</span>
                    </span>
                  </span>
                  <span className="flex items-center gap-2">
                    <Pill tone={toneFor(d.status)}><StatusText code={d.status} /></Pill>
                    <SecondaryButton
                      disabled={archive.busy}
                      onClick={() => void archive.run(
                        () => api(`/commercial/discounts/${d.discountId}/status`, {
                          method: 'POST',
                          body: JSON.stringify({ status: d.status === 'Active' ? 'Archived' : 'Active' }),
                        }),
                        () => { onChanged(); discounts.refresh(); },
                      )}
                    >
                      {d.status === 'Active' ? t.coArchive : t.coActivate}
                    </SecondaryButton>
                  </span>
                </li>
              ))}
            </ul>
          )}
    </Section>
  );
}

// ── Negotiated pricing ──────────────────────────────────────────────────────

function NegotiationsTab({ t, orgId, negotiations, contracts, assignments, onChanged }: {
  t: Dict; orgId: string; negotiations: ReturnType<typeof useApi<Negotiation[]>>;
  contracts: ContractSummary[]; assignments: Assignment[]; onChanged: () => void;
}) {
  const clinics = useApi<{ items: Clinic[]; total: number }>(`/orgs/${orgId}/clinics?page=1&pageSize=200`);
  const items = useApi<{ items: CatalogItem[]; total: number }>(`/orgs/${orgId}/catalog/items?includeInactive=false&page=1&pageSize=200`);
  const lists = useApi<PriceList[]>(`/orgs/${orgId}/price-lists`);
  const { lang } = useLang();
  const [clinicId, setClinicId] = useState('');
  const [itemId, setItemId] = useState('');
  const [currency, setCurrency] = useState('');
  const [unitPrice, setUnitPrice] = useState('');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [reason, setReason] = useState('');
  const [error, setError] = useState<unknown>(null);
  const [rejectId, setRejectId] = useState<string | null>(null);
  const [rejectReason, setRejectReason] = useState('');
  const [revokeId, setRevokeId] = useState<string | null>(null);
  const [revokeReason, setRevokeReason] = useState('');
  const propose = useMutation();
  const action = useMutation();
  const rejectMutation = useMutation();
  const listData = lists.data ?? [];
  const defaultCurrency = clinicCurrency(clinicId, contracts, assignments, listData);
  const selectedItemCurrency = ((items.data?.items ?? []).find((i) => i.itemId === itemId)?.currency ?? '').trim().toUpperCase();
  const proposedCurrency = currency.trim().toUpperCase();
  const negotiationCurrencyMismatch = !!itemId && !!selectedItemCurrency && !!proposedCurrency
    && selectedItemCurrency !== proposedCurrency;
  const unitNum = toFiniteNumber(unitPrice);
  const unitValid = unitPrice.trim() !== '' && unitNum !== null && unitNum >= 0 && unitNum <= 999_999_999;
  const reasonValid = reason.trim().length >= 3;
  const currencyOptions = Array.from(new Set([
    defaultCurrency,
    selectedItemCurrency,
    ...contracts.map((c) => c.currency),
    ...listData.map((l) => l.currency),
    ...(negotiations.data ?? []).map((n) => n.currency),
  ].map((code) => (code ?? '').trim().toUpperCase()).filter(Boolean))).sort();

  useEffect(() => {
    if (!currency && defaultCurrency) setCurrency(defaultCurrency);
  }, [currency, defaultCurrency]);

  async function submit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    if (!unitValid || !reasonValid || !clinicId || !itemId || !proposedCurrency || negotiationCurrencyMismatch) {
      setError(new Error(t.errValidation));
      return;
    }
    const today = new Date();
    await propose.run(async () => {
      await api(`/orgs/${orgId}/commercial/negotiations`, {
        method: 'POST',
        body: JSON.stringify({
          clinicId, itemId, unitPrice: unitNum, currency: proposedCurrency,
          validFrom: from || today.toISOString().slice(0, 10),
          validTo: to || '2099-12-31', reason: reason.trim(),
        }),
      });
    }, () => { setReason(''); setUnitPrice(''); onChanged(); negotiations.refresh(); });
    if (propose.error) setError(propose.error);
  }

  return (
    <Section title={t.coTabNegotiations} hint={t.coNegotiationsHint}>
      <form onSubmit={submit} className="mb-4 flex max-w-4xl flex-wrap items-end gap-2">
        <div className="w-44">
          <Field label={t.coClinic}>
            <Select value={clinicId} onChange={(e) => {
              const next = e.target.value;
              setClinicId(next);
              setCurrency(clinicCurrency(next, contracts, assignments, listData));
            }} required>
              <option value="">…</option>
              {(clinics.data?.items ?? []).map((c) => (
                <option key={c.clinicId} value={c.clinicId}>{c.name}</option>
              ))}
            </Select>
          </Field>
        </div>
        <div className="w-56">
          <Field label={t.coItem}>
            <Select value={itemId} onChange={(e) => setItemId(e.target.value)} required>
              <option value="">…</option>
              {(items.data?.items ?? []).map((i) => (
                <option key={i.itemId} value={i.itemId}>{i.code} · {i.name}</option>
              ))}
            </Select>
          </Field>
        </div>
        <div className="w-28">
          <Field label={t.coCurrency}>
            <Select
              value={currency}
              onChange={(e) => setCurrency(e.target.value)}
              required
              aria-invalid={negotiationCurrencyMismatch || undefined}
            >
              <option value="">…</option>
              {currencyOptions.map((code) => (
                <option key={code} value={code}>{code}</option>
              ))}
            </Select>
          </Field>
        </div>
        <div className="w-32">
          <Field label={t.coUnitPrice}>
            <TextInput
              value={unitPrice}
              onChange={(e) => setUnitPrice(e.target.value)}
              inputMode="decimal"
              dir="ltr"
              aria-invalid={(unitPrice !== '' && !unitValid) || undefined}
              className={`tnum ${(unitPrice !== '' && !unitValid) ? 'border-[var(--err)]! focus:border-[var(--err)]!' : ''}`}
              required
            />
          </Field>
        </div>
        <div className="w-36">
          <Field label={t.coValidFrom}>
            <DateInput  value={from} onChange={(e) => setFrom(e.target.value)} className="tnum" dir="ltr" />
          </Field>
        </div>
        <div className="w-36">
          <Field label={t.coValidTo}>
            <DateInput  value={to} onChange={(e) => setTo(e.target.value)} className="tnum" dir="ltr" />
          </Field>
        </div>
        <div className="min-w-0 flex-1">
          <Field label={t.coProposalReason}>
            <TextInput
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              required
              minLength={3}
              aria-invalid={(reason !== '' && !reasonValid) || undefined}
            />
          </Field>
        </div>
        <Button type="submit" disabled={propose.busy || !currency || !unitValid || !reasonValid || negotiationCurrencyMismatch}>{t.coPropose}</Button>
      </form>
      {selectedItemCurrency ? (
        <p className="tnum mb-2 text-xs st-faint" dir="ltr">{t.coItemCurrency}: {selectedItemCurrency}</p>
      ) : null}
      {negotiationCurrencyMismatch ? (
        <p role="alert" className="mb-2 text-xs st-err">
          {tx(t.coCurrencyMismatch, { item: selectedItemCurrency, contract: proposedCurrency })}
        </p>
      ) : null}
      {reason !== '' && !reasonValid ? (
        <p role="alert" className="mb-2 text-xs st-faint">{t.reasonTooShort}</p>
      ) : null}
      {unitPrice !== '' && !unitValid ? (
        <p role="alert" className="mb-2 text-xs st-err">{t.errValidation}</p>
      ) : null}
      {error ? <div className="mb-3"><ErrorBox error={error} /></div> : null}
      {negotiations.loading ? <Skeleton lines={3} /> : negotiations.error ? <ErrorBox error={negotiations.error} onRetry={negotiations.refresh} />
        : !negotiations.data || negotiations.data.length === 0 ? <Empty>{t.coNoNegotiations}</Empty>
          : (
            <ul className="flex flex-col gap-2">
              {negotiations.data.map((n) => (
                <li key={n.negotiationId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2">
                  <span className="min-w-0 flex-1">
                    <span className="tnum block truncate text-sm font-semibold" title={n.clinicId}>
                      <span dir="ltr">{n.itemCode}</span> · {n.clinicName ?? <span dir="ltr">{n.clinicId.slice(0, 8)}</span>} → <span dir="ltr">{formatMoney(n.unitPrice, n.currency, lang)}</span>
                    </span>
                    <span className="tnum block text-xs st-faint">
                      <span dir="ltr">{formatDate(n.validFrom, lang)} → {formatDate(n.validTo, lang)}</span> · {n.reason}
                    </span>
                    {n.currentEffectivePrice !== null && n.currentEffectivePrice !== undefined ? (
                      <span className="tnum block text-xs st-faint">
                        {t.coCurrentPrice}: <span dir="ltr">{formatMoney(n.currentEffectivePrice, n.currency, lang)}</span>
                        {n.percentageDifference !== null && n.percentageDifference !== undefined
                          ? (<> · {t.coDeviation}: <span dir="ltr">{formatCount(n.percentageDifference, lang)}%</span></>) : ''}
                      </span>
                    ) : null}
                  </span>
                  <span className="flex items-center gap-2">
                    <Pill tone={toneFor(n.status)}><StatusText code={n.status} /></Pill>
                    {n.status === 'Proposed' ? (
                      <SecondaryButton
                        disabled={action.busy}
                        onClick={() => void action.run(
                          () => api(`/commercial/negotiations/${n.negotiationId}/submit`, { method: 'POST' }),
                          () => { onChanged(); negotiations.refresh(); },
                        )}
                      >
                        {t.coSubmit}
                      </SecondaryButton>
                    ) : null}
                    {n.status === 'PendingApproval' ? (
                      <>
                        <SecondaryButton
                          disabled={action.busy}
                          onClick={() => void action.run(
                            () => api(`/commercial/negotiations/${n.negotiationId}/approve`, { method: 'POST' }),
                            () => { onChanged(); negotiations.refresh(); },
                          )}
                        >
                          {t.coApprove}
                        </SecondaryButton>
                        <SecondaryButton disabled={action.busy} onClick={() => { setRejectId(n.negotiationId); setRejectReason(''); }}>
                          {t.coReject}
                        </SecondaryButton>
                      </>
                    ) : null}
                    {n.status === 'Approved' ? (
                      <SecondaryButton
                        disabled={action.busy}
                        onClick={() => { setRevokeId(n.negotiationId); setRevokeReason(''); }}
                      >
                        {t.coRevoke}
                      </SecondaryButton>
                    ) : null}
                  </span>
                </li>
              ))}
            </ul>
          )}
      {action.error ? <ErrorBox error={action.error} /> : null}
      {rejectId ? (
        <ReasonDialog
          title={t.coReject}
          reasonLabel={t.coRejectReason}
          tooShortLabel={t.reasonTooShort}
          reason={rejectReason}
          onReasonChange={setRejectReason}
          confirmLabel={t.coReject}
          cancelLabel={t.cancel}
          busy={rejectMutation.busy}
          onConfirm={() => void rejectMutation.run(
            () => api(`/commercial/negotiations/${rejectId}/reject`, {
              method: 'POST', body: JSON.stringify({ reason: rejectReason.trim() }),
            }),
            () => { setRejectId(null); onChanged(); negotiations.refresh(); },
          )}
          onCancel={() => setRejectId(null)}
        />
      ) : null}
      {revokeId ? (
        <ReasonDialog
          title={t.coRevoke}
          reasonLabel={t.reason}
          tooShortLabel={t.reasonTooShort}
          reason={revokeReason}
          onReasonChange={setRevokeReason}
          confirmLabel={t.coRevoke}
          cancelLabel={t.cancel}
          busy={action.busy}
          onConfirm={() => void action.run(
            () => api(`/commercial/negotiations/${revokeId}/revoke`, {
              method: 'POST', body: JSON.stringify({ reason: revokeReason.trim() }),
            }),
            () => { setRevokeId(null); onChanged(); negotiations.refresh(); },
          )}
          onCancel={() => setRevokeId(null)}
        />
      ) : null}
    </Section>
  );
}

// ── Price changes ───────────────────────────────────────────────────────────

function ChangesTab({ t, orgId, changes, onChanged }: {
  t: Dict; orgId: string; changes: ReturnType<typeof useApi<ChangeRequest[]>>; onChanged: () => void;
}) {
  const lists = useApi<PriceList[]>(`/orgs/${orgId}/price-lists`);
  const items = useApi<{ items: CatalogItem[]; total: number }>(`/orgs/${orgId}/catalog/items?includeInactive=false&page=1&pageSize=200`);
  const { lang } = useLang();
  const [listId, setListId] = useState('');
  const [effectiveDate, setEffectiveDate] = useState('');
  const [reason, setReason] = useState('');
  const [itemId, setItemId] = useState('');
  const [newPrice, setNewPrice] = useState('');
  const [lines, setLines] = useState<{ itemId: string; newPrice: number }[]>([]);
  const [error, setError] = useState<unknown>(null);
  const [rejectId, setRejectId] = useState<string | null>(null);
  const [rejectReason, setRejectReason] = useState('');
  const [applyId, setApplyId] = useState<string | null>(null);
  const create = useMutation();
  const action = useMutation();
  const rejectMutation = useMutation();
  const applyTarget = (changes.data ?? []).find((c) => c.changeId === applyId) ?? null;
  const applyCurrency = applyTarget
    ? (lists.data ?? []).find((l) => l.listId === applyTarget.listId)?.currency ?? ''
    : '';
  const draftCurrency = (lists.data ?? []).find((l) => l.listId === listId)?.currency ?? '';
  const newPriceNum = toFiniteNumber(newPrice);
  const newPriceValid = newPriceNum !== null && newPriceNum >= 0 && newPriceNum <= 999_999_999;
  const reasonValid = reason.trim().length >= 3;

  function addLine() {
    if (!itemId || !newPriceValid || newPriceNum === null) return;
    const price = newPriceNum;
    setLines((prev) => [...prev.filter((l) => l.itemId !== itemId), { itemId, newPrice: price }]);
    setItemId('');
    setNewPrice('');
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    if (!listId || !reasonValid || lines.length === 0) {
      setError(new Error(t.errValidation));
      return;
    }
    const today = new Date();
    await create.run(async () => {
      await api(`/orgs/${orgId}/commercial/price-changes`, {
        method: 'POST',
        body: JSON.stringify({
          listId, effectiveDate: effectiveDate || today.toISOString().slice(0, 10),
          reason: reason.trim(), lines,
        }),
      });
    }, () => { setReason(''); setLines([]); onChanged(); changes.refresh(); });
    if (create.error) setError(create.error);
  }

  return (
    <Section title={t.coTabChanges} hint={t.coChangesHint}>
      <form onSubmit={submit} className="mb-4 flex max-w-4xl flex-wrap items-end gap-2">
        <div className="w-52">
          <Field label={t.coChangeList}>
            <Select value={listId} onChange={(e) => setListId(e.target.value)} required>
              <option value="">…</option>
              {(lists.data ?? []).filter((l) => l.isActive).map((l) => (
                <option key={l.listId} value={l.listId}>{l.name}</option>
              ))}
            </Select>
          </Field>
        </div>
        <div className="w-40">
          <Field label={t.coEffectiveDate}>
            <DateInput  value={effectiveDate} onChange={(e) => setEffectiveDate(e.target.value)} className="tnum" dir="ltr" />
          </Field>
        </div>
        <div className="min-w-0 flex-1">
          <Field label={t.coChangeReason}>
            <TextInput
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              required
              minLength={3}
              aria-invalid={(reason !== '' && !reasonValid) || undefined}
            />
          </Field>
        </div>
        <div className="w-48">
          <Field label={t.coItem}>
            <Select value={itemId} onChange={(e) => setItemId(e.target.value)}>
              <option value="">…</option>
              {(items.data?.items ?? []).map((i) => (
                <option key={i.itemId} value={i.itemId}>{i.code} · {i.name}</option>
              ))}
            </Select>
          </Field>
        </div>
        <div className="w-28">
          <Field label={t.coNewPrice}>
            <TextInput
              value={newPrice}
              onChange={(e) => setNewPrice(e.target.value)}
              inputMode="decimal"
              dir="ltr"
              aria-invalid={(newPrice !== '' && !newPriceValid) || undefined}
              className={`tnum ${(newPrice !== '' && !newPriceValid) ? 'border-[var(--err)]! focus:border-[var(--err)]!' : ''}`}
            />
          </Field>
        </div>
        <SecondaryButton type="button" onClick={addLine} disabled={!itemId || !newPriceValid}>{t.coAddLine}</SecondaryButton>
        <Button type="submit" disabled={create.busy || lines.length === 0 || !reasonValid || !listId}>{t.coCreateChange}</Button>
      </form>
      {reason !== '' && !reasonValid ? (
        <p role="alert" className="mb-2 text-xs st-faint">{t.reasonTooShort}</p>
      ) : null}
      {newPrice !== '' && !newPriceValid ? (
        <p role="alert" className="mb-2 text-xs st-err">{t.errValidation}</p>
      ) : null}
      {lines.length > 0 ? (
        <div className="mb-3 flex flex-wrap gap-2">
          {lines.map((l) => (
            <Pill key={l.itemId} tone="mute"><span dir="ltr" title={l.itemId}>{items.data?.items.find((i) => i.itemId === l.itemId)?.code ?? l.itemId.slice(0, 8)}</span> → <span dir="ltr">{formatMoney(l.newPrice, draftCurrency, lang)}</span></Pill>
          ))}
        </div>
      ) : null}
      {error ? <div className="mb-3"><ErrorBox error={error} /></div> : null}
      {changes.loading ? <Skeleton lines={3} /> : changes.error ? <ErrorBox error={changes.error} onRetry={changes.refresh} />
        : !changes.data || changes.data.length === 0 ? <Empty>{t.coNoChanges}</Empty>
          : (
            <ul className="flex flex-col gap-2">
              {changes.data.map((c) => {
                const currency = (lists.data ?? []).find((l) => l.listId === c.listId)?.currency ?? '';
                return (
                <li key={c.changeId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="min-w-0 flex-1">
                      <span className="tnum block truncate text-sm font-semibold">
                        {c.listName ?? <span dir="ltr" title={c.listId ?? ''}>{c.listId?.slice(0, 8) ?? '—'}</span>} · <span dir="ltr">{formatDate(c.effectiveDate, lang)}</span> · {c.reason}
                      </span>
                      <span className="tnum block text-xs st-faint" title={c.changeId}>
                        {c.lines.map((l, i) => (
                          <span key={l.itemId} title={l.itemId}>{l.itemCode ?? l.itemId.slice(0, 8)}: <span dir="ltr">{formatMoney(l.oldPrice, currency, lang)} → {formatMoney(l.newPrice, currency, lang)}</span>{i < c.lines.length - 1 ? ' · ' : ''}</span>
                        ))}
                      </span>
                      {c.requiresApproval ? (
                        <span className="tnum block text-xs st-faint">{t.coRequiresApproval} · {t.coMaxIncrease}: <span dir="ltr">{formatCount(c.maxIncreasePercent, lang)}%</span></span>
                      ) : null}
                    </span>
                    <span className="flex items-center gap-2">
                      <Pill tone={toneFor(c.status)}><StatusText code={c.status} /></Pill>
                      {c.status === 'Draft' ? (
                        <SecondaryButton disabled={action.busy} onClick={() => void action.run(
                          () => api(`/commercial/price-changes/${c.changeId}/submit`, { method: 'POST' }),
                          () => { onChanged(); changes.refresh(); },
                        )}>{t.coSubmit}</SecondaryButton>
                      ) : null}
                      {c.status === 'Submitted' ? (
                        <>
                          <SecondaryButton disabled={action.busy} onClick={() => void action.run(
                            () => api(`/commercial/price-changes/${c.changeId}/approve`, { method: 'POST' }),
                            () => { onChanged(); changes.refresh(); },
                          )}>{t.coApprove}</SecondaryButton>
                          <SecondaryButton disabled={action.busy} onClick={() => { setRejectId(c.changeId); setRejectReason(''); }}>{t.coReject}</SecondaryButton>
                        </>
                      ) : null}
                      {c.status === 'Approved' || c.status === 'Scheduled' ? (
                        <SecondaryButton disabled={action.busy} onClick={() => setApplyId(c.changeId)}>{t.coApply}</SecondaryButton>
                      ) : null}
                      {c.status === 'Draft' || c.status === 'Submitted' ? (
                        <SecondaryButton disabled={action.busy} onClick={() => void action.run(
                          () => api(`/commercial/price-changes/${c.changeId}/cancel`, { method: 'POST' }),
                          () => { onChanged(); changes.refresh(); },
                        )}>{t.coCancel}</SecondaryButton>
                      ) : null}
                    </span>
                  </div>
                </li>
                );
              })}
            </ul>
          )}
      {action.error ? <ErrorBox error={action.error} /> : null}
      {rejectId ? (
        <ReasonDialog
          title={t.coReject}
          reasonLabel={t.coRejectReason}
          tooShortLabel={t.reasonTooShort}
          reason={rejectReason}
          onReasonChange={setRejectReason}
          confirmLabel={t.coReject}
          cancelLabel={t.cancel}
          busy={rejectMutation.busy}
          onConfirm={() => void rejectMutation.run(
            () => api(`/commercial/price-changes/${rejectId}/reject`, {
              method: 'POST', body: JSON.stringify({ reason: rejectReason.trim() }),
            }),
            () => { setRejectId(null); onChanged(); changes.refresh(); },
          )}
          onCancel={() => setRejectId(null)}
        />
      ) : null}
      {applyTarget ? (
        <ConfirmDialog
          title={t.coApply}
          body={
            <div className="flex flex-col gap-1">
              <span>{t.coChangeList}: <span className="font-semibold">{applyTarget.listName ?? applyTarget.listId ?? '—'}</span></span>
              <span>{t.coEffectiveDate}: <span className="tnum" dir="ltr">{formatDate(applyTarget.effectiveDate, lang)}</span></span>
              <span>{t.coLines}: <span className="tnum" dir="ltr">{formatCount(applyTarget.lines.length, lang)}</span></span>
              <ul className="flex flex-col gap-1">
                {applyTarget.lines.map((l) => (
                  <li key={l.itemId} className="tnum truncate" dir="ltr">
                    {l.itemCode ?? l.itemId.slice(0, 8)}: {formatMoney(l.oldPrice, applyCurrency, lang)} → {formatMoney(l.newPrice, applyCurrency, lang)}
                  </li>
                ))}
              </ul>
            </div>
          }
          confirmLabel={t.coApply}
          cancelLabel={t.cancel}
          danger={false}
          busy={action.busy}
          onConfirm={() => void action.run(
            () => api(`/commercial/price-changes/${applyTarget.changeId}/apply`, { method: 'POST' }),
            () => { setApplyId(null); onChanged(); changes.refresh(); },
          )}
          onCancel={() => setApplyId(null)}
        />
      ) : null}
    </Section>
  );
}

// ── Approvals ───────────────────────────────────────────────────────────────

function ApprovalsTab({ t, orgId, approvals, policies, onChanged, lang }: {
  t: Dict; orgId: string; approvals: ReturnType<typeof useApi<Approval[]>>;
  policies: Policy[]; onChanged: () => void; lang: Lang;
}) {
  const { memberships } = useAuth();
  const me = memberships.find((m) => m.orgId === orgId) ?? null;
  const roster = useApi<MemberRow[]>(`/orgs/${orgId}/members`);
  const action = useMutation();
  const rejectMutation = useMutation();
  const [rejectTarget, setRejectTarget] = useState<Approval | null>(null);
  const [rejectReason, setRejectReason] = useState('');
  const [copiedId, setCopiedId] = useState<string | null>(null);
  const actorName = (id?: string | null) =>
    roster.data?.find((m) => m.membershipId === id)?.userName ?? (id ? id.slice(0, 8) : '—');

  function targetPath(a: Approval): string {
    if (a.targetKind === 'negotiated-price') return `/commercial/negotiations/${a.targetId}`;
    return `/commercial/price-changes/${a.targetId}`;
  }

  function deepLink(a: Approval): string {
    return `/org/${orgId}/commercial?tab=${approvalTargetTab(a.targetKind)}&focus=${encodeURIComponent(a.targetId)}`;
  }

  function policyFor(a: Approval): Policy | null {
    const dim = approvalDimensionFor(a.targetKind);
    if (!dim) return null;
    const matches = policies.filter((q) => q.enabled && q.dimension === dim);
    if (matches.length === 0) return null;
    return matches.slice().sort((x, y) => x.threshold - y.threshold)[0];
  }

  async function approve(a: Approval) {
    await action.run(
      () => api(targetPath(a) + '/approve', { method: 'POST' }),
      () => { approvals.refresh(); onChanged(); },
    );
  }

  function isSelfApprove403(a: Approval): boolean {
    return action.error instanceof ApiError
      && action.error.problem.status === 403
      && !!me?.membershipId
      && a.requestedByMembershipId === me.membershipId;
  }

  if (approvals.loading) return <Skeleton lines={3} />;
  if (approvals.error) return <ErrorBox error={approvals.error} onRetry={approvals.refresh} />;
  const pending = (approvals.data ?? []).filter((a) => a.status === 'Pending');
  const history = (approvals.data ?? []).filter((a) => a.status !== 'Pending');
  return (
    <Section title={t.coTabApprovals} hint={t.coApprovalsHint}>
      <p className="mb-3 text-xs st-faint">{t.coDeepLinkHint}</p>
      {pending.length === 0 ? <Empty>{t.coNoApprovals}</Empty> : (
        <ul className="mb-4 flex flex-col gap-2">
          {pending.map((a) => {
            const policy = policyFor(a);
            const selfBlocked = isSelfApprove403(a);
            return (
            <li key={a.approvalId} id={'approval-' + a.approvalId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2">
              <span className="min-w-0 flex-1 text-sm">
                <span className="block truncate font-semibold"><StatusText code={a.targetKind} /></span>
                <span className="tnum block text-xs st-faint" dir="ltr">{a.targetId}</span>
                <span className="block text-xs st-faint">
                  {t.coRequestedBy}: {actorName(a.requestedByMembershipId)} · <span className="tnum" dir="ltr">{formatDateTime(a.createdAtUtc, lang)}</span>
                </span>
                {policy && Number.isFinite(policy.threshold) ? (
                  <span className="tnum block text-xs st-faint" dir="ltr">
                    {tx(t.coPolicyContext, {
                      dimension: policy.dimension,
                      threshold: formatCount(policy.threshold, lang),
                    })}
                  </span>
                ) : null}
                <span className="mt-1 flex min-h-[44px] flex-wrap items-center gap-x-3 gap-y-1">
                  <Link
                    to={deepLink(a)}
                    title={a.targetKind + ':' + a.targetId}
                    className="inline-flex min-h-[44px] items-center text-xs font-semibold text-[var(--accent-ink)] underline-offset-4 hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] dark:text-[var(--accent)]"
                  >
                    {t.coViewTarget} · <span className="tnum" dir="ltr">{a.targetId.slice(0, 8)}</span>
                  </Link>
                  <button
                    type="button"
                    onClick={() => {
                      void navigator.clipboard?.writeText(window.location.origin + deepLink(a)).then(
                        () => setCopiedId(a.approvalId),
                        () => setCopiedId(null),
                      );
                      window.setTimeout(() => setCopiedId((v) => (v === a.approvalId ? null : v)), 2000);
                    }}
                    aria-label={t.coCopyLink}
                    className="inline-flex min-h-[44px] items-center text-xs font-medium underline-offset-4 hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                  >
                    {t.coCopyLink}
                  </button>
                  {copiedId === a.approvalId ? (
                    <span role="status" className="text-xs st-faint">{t.coCopied}</span>
                  ) : null}
                </span>
              </span>
              <span className="flex flex-wrap items-center gap-2">
                <Pill tone="warn">{t.coPending}</Pill>
                <SecondaryButton disabled={action.busy} onClick={() => void approve(a)}>
                  {t.coApprove}
                </SecondaryButton>
                <SecondaryButton disabled={rejectMutation.busy} onClick={() => { setRejectTarget(a); setRejectReason(''); }}>
                  {t.coReject}
                </SecondaryButton>
              </span>
              {selfBlocked ? (
                <p role="alert" className="w-full text-xs st-err">{t.coSelfApproveBlocked}</p>
              ) : null}
            </li>
            );
          })}
        </ul>
      )}
      {action.error && !(action.error instanceof ApiError && action.error.problem.status === 403) ? <ErrorBox error={action.error} /> : null}
      {action.error instanceof ApiError && action.error.problem.status === 403 && !pending.some((a) => isSelfApprove403(a)) ? (
        <div className="mb-3"><ErrorBox error={action.error} /></div>
      ) : null}
      <h3 className="mb-2 text-sm font-semibold">{t.coTabApprovals}</h3>
      {history.length === 0 ? <Empty>{t.coNoData}</Empty> : (
        <ul className="flex flex-col gap-2">
          {history.map((a) => (
            <li key={a.approvalId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm">
              <span className="min-w-0 flex-1" title={a.targetId}>
                <span className="font-semibold"><StatusText code={a.targetKind} /></span>
                <span className="tnum st-faint"> · <span dir="ltr">{a.targetId.slice(0, 8)}</span></span>
                <span className="block text-xs st-faint">
                  {t.coRequestedBy}: {actorName(a.requestedByMembershipId)}
                  {a.decidedByMembershipId ? <> · {actorName(a.decidedByMembershipId)}</> : null}
                  {a.decidedAtUtc ? <> · <span className="tnum" dir="ltr">{formatDateTime(a.decidedAtUtc, lang)}</span></> : null}
                </span>
                {a.decisionReason ? <span className="block text-xs st-faint">{t.coDecisionReason}: {a.decisionReason}</span> : null}
                <Link
                  to={deepLink(a)}
                  title={a.targetKind + ':' + a.targetId}
                  className="mt-1 inline-flex min-h-[44px] items-center text-xs font-medium text-[var(--accent-ink)] underline-offset-4 hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] dark:text-[var(--accent)]"
                >
                  {t.coViewTarget} · <span className="tnum" dir="ltr">{a.targetId.slice(0, 8)}</span>
                </Link>
              </span>
              <Pill tone={toneFor(a.status)}><StatusText code={a.status} /></Pill>
            </li>
          ))}
        </ul>
      )}
      {rejectTarget ? (
        <ReasonDialog
          title={t.coReject}
          reasonLabel={t.coRejectReason}
          tooShortLabel={t.reasonTooShort}
          reason={rejectReason}
          onReasonChange={setRejectReason}
          confirmLabel={t.coReject}
          cancelLabel={t.cancel}
          busy={rejectMutation.busy}
          onConfirm={() => void rejectMutation.run(
            () => api(targetPath(rejectTarget) + '/reject', {
              method: 'POST', body: JSON.stringify({ reason: rejectReason.trim() }),
            }),
            () => { setRejectTarget(null); setRejectReason(''); approvals.refresh(); onChanged(); },
          )}
          onCancel={() => setRejectTarget(null)}
        />
      ) : null}
      {rejectMutation.error ? <ErrorBox error={rejectMutation.error} /> : null}
    </Section>
  );
}

// ── Approval policies ───────────────────────────────────────────────────────

function dimensionLabel(t: Dict, dimension: string): string {
  switch (dimension) {
    case 'price-change-percent': return t.coDimPriceChangePercent;
    case 'price-change-absolute': return t.coDimPriceChangeAbsolute;
    case 'negotiated-deviation-percent': return t.coDimNegotiatedDeviationPercent;
    case 'discount-percent': return t.coDimDiscountPercent;
    default: return dimension.replaceAll('-', ' ');
  }
}

function PoliciesTab({ t, orgId, policies, onChanged }: {
  t: Dict; orgId: string; policies: ReturnType<typeof useApi<Policy[]>>; onChanged: () => void;
}) {
  const { lang } = useLang();
  const [dimension, setDimension] = useState('price-change-percent');
  const [threshold, setThreshold] = useState('10');
  const [error, setError] = useState<unknown>(null);
  const create = useMutation();
  const toggle = useMutation();
  const thresholdNum = toFiniteNumber(threshold);
  const thresholdValid = thresholdNum !== null && thresholdNum >= 0 && thresholdNum <= 999_999_999;

  async function submit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    if (!thresholdValid) {
      setError(new Error(t.errValidation));
      return;
    }
    await create.run(async () => {
      await api(`/orgs/${orgId}/commercial/approval-policies`, {
        method: 'POST', body: JSON.stringify({ dimension, threshold: thresholdNum }),
      });
    }, () => { onChanged(); policies.refresh(); });
    if (create.error) setError(create.error);
  }

  return (
    <Section title={t.coTabPolicies} hint={t.coNoPolicies}>
      <form onSubmit={submit} className="mb-4 flex max-w-xl flex-wrap items-end gap-2">
        <div className="min-w-0 flex-1">
          <Field label={t.coDimension}>
            <Select value={dimension} onChange={(e) => setDimension(e.target.value)}>
              <option value="price-change-percent">{t.coDimPriceChangePercent}</option>
              <option value="price-change-absolute">{t.coDimPriceChangeAbsolute}</option>
              <option value="negotiated-deviation-percent">{t.coDimNegotiatedDeviationPercent}</option>
              <option value="discount-percent">{t.coDimDiscountPercent}</option>
            </Select>
          </Field>
        </div>
        <div className="w-32">
          <Field label={t.coThreshold}>
            <TextInput
              value={threshold}
              onChange={(e) => setThreshold(e.target.value)}
              inputMode="decimal"
              dir="ltr"
              aria-invalid={!thresholdValid || undefined}
              className={`tnum ${!thresholdValid ? 'border-[var(--err)]! focus:border-[var(--err)]!' : ''}`}
              required
            />
          </Field>
        </div>
        <Button type="submit" disabled={create.busy || !thresholdValid}>{t.coCreatePolicy}</Button>
      </form>
      {!thresholdValid ? (
        <p role="alert" className="mb-2 text-xs st-err">{t.errValidation}</p>
      ) : null}
      {error ? <div className="mb-3"><ErrorBox error={error} /></div> : null}
      {policies.loading ? <Skeleton lines={2} /> : policies.error ? <ErrorBox error={policies.error} onRetry={policies.refresh} />
        : !policies.data || policies.data.length === 0 ? <Empty>{t.coNoPolicies}</Empty>
          : (
            <ul className="flex flex-col gap-2">
              {policies.data.map((p) => (
                <li key={p.policyId} className="tnum flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm">
                  <span className="min-w-0 flex-1">
                    {dimensionLabel(t, p.dimension)} &gt; {formatMoney(p.threshold, null, lang)}
                  </span>
                  <span className="flex items-center gap-2">
                    <Pill tone={p.enabled ? 'ok' : 'mute'}>{p.enabled ? t.coEnabled : t.coArchive}</Pill>
                    <SecondaryButton disabled={toggle.busy} onClick={() => void toggle.run(
                      () => api(`/commercial/approval-policies/${p.policyId}`, {
                        method: 'PUT',
                        body: JSON.stringify({ dimension: p.dimension, threshold: p.threshold, enabled: !p.enabled }),
                      }),
                      () => { onChanged(); policies.refresh(); },
                    )}>
                      {p.enabled ? t.coArchive : t.coActivate}
                    </SecondaryButton>
                  </span>
                </li>
              ))}
            </ul>
          )}
      {toggle.error ? <ErrorBox error={toggle.error} /> : null}
    </Section>
  );
}

// ── Assignments ─────────────────────────────────────────────────────────────

function AssignmentsTab({ t, orgId, assignments, onChanged }: {
  t: Dict; orgId: string; assignments: ReturnType<typeof useApi<Assignment[]>>; onChanged: () => void;
}) {
  const clinics = useApi<{ items: Clinic[]; total: number }>(`/orgs/${orgId}/clinics?page=1&pageSize=200`);
  const lists = useApi<PriceList[]>(`/orgs/${orgId}/price-lists`);
  const { lang } = useLang();
  const [clinicId, setClinicId] = useState('');
  const [listId, setListId] = useState('');
  const [from, setFrom] = useState('');
  const [error, setError] = useState<unknown>(null);
  const create = useMutation();
  const end = useMutation();

  async function submit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    const today = new Date();
    await create.run(async () => {
      await api(`/orgs/${orgId}/commercial/assignments`, {
        method: 'POST',
        body: JSON.stringify({
          clinicId, listId,
          validFrom: from || today.toISOString().slice(0, 10),
          validTo: null,
        }),
      });
    }, () => { onChanged(); assignments.refresh(); });
    if (create.error) setError(create.error);
  }

  return (
    <Section title={t.coTabAssignments} hint={t.coAssignmentsHint}>
      <form onSubmit={submit} className="mb-4 flex max-w-2xl flex-wrap items-end gap-2">
        <div className="min-w-0 flex-1">
          <Field label={t.coClinic}>
            <Select value={clinicId} onChange={(e) => setClinicId(e.target.value)} required>
              <option value="">…</option>
              {(clinics.data?.items ?? []).map((c) => (
                <option key={c.clinicId} value={c.clinicId}>{c.name}</option>
              ))}
            </Select>
          </Field>
        </div>
        <div className="min-w-0 flex-1">
          <Field label={t.coChangeList}>
            <Select value={listId} onChange={(e) => setListId(e.target.value)} required>
              <option value="">…</option>
              {(lists.data ?? []).map((l) => (
                <option key={l.listId} value={l.listId}>{l.name}</option>
              ))}
            </Select>
          </Field>
        </div>
        <div className="w-40">
          <Field label={t.coValidFrom}>
            <DateInput  value={from} onChange={(e) => setFrom(e.target.value)} className="tnum" />
          </Field>
        </div>
        <Button type="submit" disabled={create.busy}>{t.coAssign}</Button>
      </form>
      {error ? <div className="mb-3"><ErrorBox error={error} /></div> : null}
      {assignments.loading ? <Skeleton lines={3} /> : assignments.error ? <ErrorBox error={assignments.error} onRetry={assignments.refresh} />
        : !assignments.data || assignments.data.length === 0 ? <Empty>{t.coNoAssignments}</Empty>
          : (
            <ul className="flex flex-col gap-2">
              {assignments.data.map((a) => (
                <li key={a.assignmentId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2">
                  <span className="min-w-0 flex-1">
                    <span className="tnum block truncate text-sm font-semibold" title={`${a.clinicId} → ${a.listId ?? ''}`}>{a.clinicName ?? <span dir="ltr">{a.clinicId.slice(0, 8)}</span>} → {a.listName ?? <span dir="ltr">{a.listId?.slice(0, 8) ?? '—'}</span>}</span>
                    <span className="tnum block text-xs st-faint" dir="ltr">{formatDate(a.validFrom, lang)} → {a.validTo ? formatDate(a.validTo, lang) : '—'}</span>
                  </span>
                  <span className="flex items-center gap-2">
                    <Pill tone={a.status === 'Active' ? 'ok' : 'mute'}><StatusText code={a.status} /></Pill>
                    {a.status === 'Active' ? (
                      <SecondaryButton disabled={end.busy} onClick={() => void end.run(
                        () => api(`/commercial/assignments/${a.assignmentId}/end`, { method: 'POST' }),
                        () => { onChanged(); assignments.refresh(); },
                      )}>
                        {t.coEndAssignment}
                      </SecondaryButton>
                    ) : null}
                  </span>
                </li>
              ))}
            </ul>
          )}
      {end.error ? <ErrorBox error={end.error} /> : null}
    </Section>
  );
}

// ── History ─────────────────────────────────────────────────────────────────

function HistoryTab({ t, orgId, lang }: { t: Dict; orgId: string; lang: Lang }) {
  const items = useApi<{ items: CatalogItem[]; total: number }>(`/orgs/${orgId}/catalog/items?includeInactive=true&page=1&pageSize=200`);
  const clinics = useApi<{ items: Clinic[]; total: number }>(`/orgs/${orgId}/clinics?page=1&pageSize=200`);
  const roster = useApi<MemberRow[]>(`/orgs/${orgId}/members`);
  const [itemId, setItemId] = useState('');
  const [clinicId, setClinicId] = useState('');
  const [sourceFilter, setSourceFilter] = useState('');
  const history = useApi<HistoryRow[]>(
    itemId ? `/orgs/${orgId}/commercial/history?itemId=${encodeURIComponent(itemId)}${clinicId ? `&clinicId=${encodeURIComponent(clinicId)}` : ''}` : null,
  );
  const actorName = (id?: string | null) =>
    roster.data?.find((m) => m.membershipId === id)?.userName ?? (id ? id.slice(0, 8) : '—');
  const rows = (history.data ?? []).slice().sort((a, b) => {
    if (a.validFrom !== b.validFrom) return a.validFrom < b.validFrom ? 1 : -1;
    return a.createdAtUtc < b.createdAtUtc ? 1 : -1;
  });
  const sources = Array.from(new Set(rows.map((r) => r.source).filter(Boolean))).sort();
  const filtered = sourceFilter ? rows.filter((r) => r.source === sourceFilter) : rows;
  return (
    <Section title={t.coTabHistory} hint={t.coHistoryHint}>
      <div className="mb-4 flex max-w-3xl flex-wrap items-end gap-2">
        <div className="min-w-0 flex-1">
          <Field label={t.coItem}>
            <Select value={itemId} onChange={(e) => { setItemId(e.target.value); setSourceFilter(''); }}>
              <option value="">…</option>
              {(items.data?.items ?? []).map((i) => (
                <option key={i.itemId} value={i.itemId}>{i.code} · {i.name}</option>
              ))}
            </Select>
          </Field>
        </div>
        <div className="min-w-0 flex-1">
          <Field label={`${t.coClinic} (${t.coScopeAll})`}>
            <Select value={clinicId} onChange={(e) => setClinicId(e.target.value)}>
              <option value="">{t.coScopeAll}</option>
              {(clinics.data?.items ?? []).map((c) => (
                <option key={c.clinicId} value={c.clinicId}>{c.name}</option>
              ))}
            </Select>
          </Field>
        </div>
        <div className="w-48">
          <Field label={t.coHistorySourceFilter}>
            <Select
              value={sourceFilter}
              onChange={(e) => setSourceFilter(e.target.value)}
              disabled={rows.length === 0}
            >
              <option value="">{t.coHistoryAllSources}</option>
              {sources.map((x) => (
                <option key={x} value={x}>{x}</option>
              ))}
            </Select>
          </Field>
        </div>
      </div>
      {!itemId ? <Empty>{t.coHistoryEmpty}</Empty>
        : history.loading ? <Skeleton lines={3} /> : history.error ? <ErrorBox error={history.error} onRetry={history.refresh} />
          : !filtered || filtered.length === 0 ? <Empty>{t.coHistoryEmpty}</Empty>
            : (
              <ul className="flex flex-col gap-2">
                {filtered.map((h, idx) => {
                  const older = filtered[idx + 1] ?? null;
                  const sameCurrency = !older || older.currency === h.currency;
                  const delta = older && sameCurrency && Number.isFinite(h.unitPrice) && Number.isFinite(older.unitPrice)
                    ? diffVsPrevious(h.unitPrice, older.unitPrice)
                    : null;
                  return (
                  <li key={h.historyId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm">
                    <span className="min-w-0 flex-1">
                      <span className="tnum block truncate font-semibold" dir="ltr">{formatMoney(h.unitPrice, h.currency, lang)}</span>
                      {delta ? (
                        <span className="tnum block text-xs st-mute" dir="ltr" aria-label={t.coHistoryChange}>
                          {delta.diff > 0 ? '+' : ''}{formatCount(Math.round(delta.diff * 100) / 100, lang)}
                          {delta.pct !== null && Number.isFinite(delta.pct)
                            ? ' (' + (delta.pct > 0 ? '+' : '') + formatCount(Math.round(delta.pct * 10) / 10, lang) + '%)'
                            : ''}
                        </span>
                      ) : null}
                      <span className="block text-xs st-faint">
                        <StatusText code={h.source} /> · <span className="tnum" dir="ltr">{formatDate(h.validFrom, lang)} → {h.validTo ? formatDate(h.validTo, lang) : '—'}</span>
                      </span>
                      <span className="block text-xs st-faint">
                        {t.coHistoryActor}: {actorName(h.changedByMembershipId)}
                      </span>
                      {h.reason ? <span className="block text-xs st-faint">{h.reason}</span> : null}
                    </span>
                    <span className="tnum text-xs st-faint" dir="ltr">{formatDateTime(h.createdAtUtc, lang)}</span>
                  </li>
                  );
                })}
              </ul>
            )}
    </Section>
  );
}

// ── Evaluate & simulate ─────────────────────────────────────────────────────

function EvaluateTab({ t, orgId, lang }: { t: Dict; orgId: string; lang: Lang }) {
  const items = useApi<{ items: CatalogItem[]; total: number }>(`/orgs/${orgId}/catalog/items?includeInactive=false&page=1&pageSize=200`);
  const clinics = useApi<{ items: Clinic[]; total: number }>(`/orgs/${orgId}/clinics?page=1&pageSize=200`);
  const [itemId, setItemId] = useState('');
  const [clinicId, setClinicId] = useState('');
  const [quantity, setQuantity] = useState('1');
  const [simUnit, setSimUnit] = useState('');
  const [simDiscount, setSimDiscount] = useState('');
  const [simRule, setSimRule] = useState('');
  const [caseId, setCaseId] = useState('');
  const [error, setError] = useState<unknown>(null);
  const [quote, setQuote] = useState<(Quote & { isSimulation?: boolean }) | null>(null);
  const [preview, setPreview] = useState<CasePreview | null>(null);
  const [busy, setBusy] = useState(false);
  const qtyNum = toFiniteNumber(quantity);
  const qtyValid = qtyNum !== null && Number.isInteger(qtyNum) && qtyNum >= 1;
  const simUnitNum = toFiniteNumber(simUnit);
  const simDiscountNum = toFiniteNumber(simDiscount);
  const simRuleNum = toFiniteNumber(simRule);
  const simValid = (simUnit === '' || (simUnitNum !== null && simUnitNum >= 0))
    && (simDiscount === '' || (simDiscountNum !== null && simDiscountNum >= 0 && simDiscountNum <= 100))
    && (simRule === '' || (simRuleNum !== null && Number.isFinite(simRuleNum)));

  async function evaluate(simulate: boolean) {
    if (!itemId) return;
    const qty = qtyValid && qtyNum !== null ? qtyNum : NaN;
    if (!Number.isFinite(qty)) {
      setError(new Error(t.errValidation));
      return;
    }
    if (simulate && !simValid) {
      setError(new Error(t.errValidation));
      return;
    }
    setBusy(true);
    setError(null);
    try {
      const body: Record<string, unknown> = {
        itemId,
        clinicId: clinicId || null,
        quantity: qty,
      };
      if (simulate) {
        body.simulatedUnitPrice = simUnit === '' ? null : simUnitNum;
        body.simulatedDiscountPercent = simDiscount === '' ? null : simDiscountNum;
        body.simulatedRuleAdjustment = simRule === '' ? null : simRuleNum;
      }
      const path = simulate ? '/commercial/simulate' : '/commercial/evaluate';
      const result = simulate
        ? await api<{ isSimulation: boolean; quote: Quote }>(`/orgs/${orgId}${path}`, { method: 'POST', body: JSON.stringify(body) })
        : await api<Quote>(`/orgs/${orgId}${path}`, { method: 'POST', body: JSON.stringify(body) });
      if (simulate) {
        const sim = result as { isSimulation: boolean; quote: Quote };
        setQuote({ ...sim.quote, isSimulation: true });
      } else {
        setQuote(result as Quote);
      }
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function previewCase() {
    if (!caseId) return;
    setBusy(true);
    setError(null);
    try {
      const result = await api<CasePreview>(`/orgs/${orgId}/cases/${caseId}/commercial-preview`);
      setPreview(result);
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <Section title={t.coEvaluate} hint={t.coEvaluateHint}>
        <div className="mb-4 flex max-w-3xl flex-wrap items-end gap-2">
          <div className="min-w-0 flex-1">
            <Field label={t.coItem}>
              <Select value={itemId} onChange={(e) => setItemId(e.target.value)}>
                <option value="">…</option>
                {(items.data?.items ?? []).map((i) => (
                  <option key={i.itemId} value={i.itemId}>{i.code} · {i.name}</option>
                ))}
              </Select>
            </Field>
          </div>
          <div className="min-w-0 flex-1">
            <Field label={t.coClinic}>
              <Select value={clinicId} onChange={(e) => setClinicId(e.target.value)}>
                <option value="">—</option>
                {(clinics.data?.items ?? []).map((c) => (
                  <option key={c.clinicId} value={c.clinicId}>{c.name}</option>
                ))}
              </Select>
            </Field>
          </div>
          <div className="w-28">
            <Field label={t.coQuantity}>
              <TextInput
                value={quantity}
                onChange={(e) => setQuantity(e.target.value)}
                inputMode="numeric"
                dir="ltr"
                aria-invalid={!qtyValid || undefined}
                className={`tnum ${!qtyValid ? 'border-[var(--err)]! focus:border-[var(--err)]!' : ''}`}
              />
            </Field>
          </div>
          <Button disabled={busy || !itemId || !qtyValid} onClick={() => void evaluate(false)}>{t.coEvaluate}</Button>
        </div>
        <div className="mb-4 flex max-w-3xl flex-wrap items-end gap-2 border-t border-[var(--border)] pt-3">
          <div className="w-44">
            <Field label={t.coSimulatedUnitPrice}>
              <TextInput
                value={simUnit}
                onChange={(e) => setSimUnit(e.target.value)}
                inputMode="decimal"
                dir="ltr"
                aria-invalid={(simUnit !== '' && (simUnitNum === null || simUnitNum < 0)) || undefined}
                className="tnum"
              />
            </Field>
          </div>
          <div className="w-40">
            <Field label={t.coSimulatedDiscount}>
              <TextInput
                value={simDiscount}
                onChange={(e) => setSimDiscount(e.target.value)}
                inputMode="decimal"
                dir="ltr"
                aria-invalid={(simDiscount !== '' && (simDiscountNum === null || simDiscountNum < 0 || simDiscountNum > 100)) || undefined}
                className="tnum"
              />
            </Field>
          </div>
          <div className="w-40">
            <Field label={t.coSimulatedRule}>
              <TextInput
                value={simRule}
                onChange={(e) => setSimRule(e.target.value)}
                inputMode="decimal"
                dir="ltr"
                aria-invalid={(simRule !== '' && simRuleNum === null) || undefined}
                className="tnum"
              />
            </Field>
          </div>
          <Button disabled={busy || !itemId || !qtyValid || !simValid} onClick={() => void evaluate(true)}>{t.coSimulate}</Button>
        </div>
        {!qtyValid || !simValid ? (
          <p role="alert" className="mb-2 text-xs st-err">{t.errValidation}</p>
        ) : null}
        {error ? <div className="mb-3"><ErrorBox error={error} /></div> : null}
        {quote ? (
          <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4">
            {quote.isSimulation ? <Pill tone="warn">{t.coSimulationNote}</Pill> : null}
            <div className="mt-2 grid grid-cols-2 gap-3 md:grid-cols-4">
              <Metric label={`${t.coUnitPrice} (${t.coSource}: ${quote.source})`} value={formatMoney(quote.unitPrice, quote.currency, lang)} />
              <Metric label={t.coListAmount} value={formatMoney(quote.listAmount, quote.currency, lang)} />
              <Metric label={t.coDiscountTotal} value={formatMoney(quote.discountTotal, quote.currency, lang)} />
              <Metric label={t.coLineTotal} value={formatMoney(quote.lineTotal, quote.currency, lang)} />
            </div>
            <h3 className="mt-4 text-sm font-semibold">{t.coBreakdown}</h3>
            <ul className="mt-2 flex flex-col gap-1.5">
              {quote.breakdown.map((s, i) => (
                <li key={i} className={`tnum flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] px-3 py-1.5 text-xs ${s.excluded ? 'bg-[var(--surface-tint)] text-[var(--text-faint)]' : 'bg-[var(--surface-tint)]'}`}>
                  <span className="min-w-0 flex-1">
                    <span className="font-semibold">{s.label}</span>
                    <span className="st-faint"> · {s.detail}</span>
                  </span>
                  {s.before !== null && s.before !== undefined && s.after !== null && s.after !== undefined ? (
                    <span>{formatMoney(s.before, quote.currency, lang)} → {formatMoney(s.after, quote.currency, lang)}</span>
                  ) : null}
                </li>
              ))}
            </ul>
          </div>
        ) : null}
      </Section>
      <Section title={t.coCasePreview} hint={t.coPreviewHint}>
        <div className="mb-4 flex max-w-xl flex-wrap items-end gap-2">
          <div className="min-w-0 flex-1">
            <Field label={t.coCaseId}>
              <TextInput value={caseId} onChange={(e) => setCaseId(e.target.value)} dir="ltr" className="tnum" />
            </Field>
          </div>
          <Button disabled={busy || !caseId} onClick={() => void previewCase()}>{t.coCasePreview}</Button>
        </div>
        {preview ? (
          <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4">
            <div className="flex flex-wrap items-center gap-2">
              <Pill tone="warn">{t.coPreviewEstimate}</Pill>
              <span className="tnum text-sm">{preview.caseNumber} · {preview.clinicName}</span>
            </div>
            <ul className="mt-3 flex flex-col gap-1.5">
              {preview.lines.map((l) => (
                <li key={l.caseLineId} className="tnum flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
                  <span className="min-w-0 flex-1 truncate">{l.description}</span>
                  <span className="st-faint"><span dir="ltr">{formatCount(l.quantity, lang)} × {formatMoney(l.unitPrice, preview.currency, lang)}</span> ({l.source})</span>
                  <span className="font-semibold">{formatMoney(l.lineTotal, preview.currency, lang)}</span>
                </li>
              ))}
            </ul>
            <div className="tnum mt-3 border-t border-[var(--border)] pt-2 text-sm font-bold">
              {t.coListAmount}: {formatMoney(preview.subtotal, preview.currency, lang)}
            </div>
            {preview.estimatedDiscountTotal > 0 ? (
              <div className="tnum mt-1 text-sm st-mute">
                {t.coDiscountTotal}: {formatMoney(preview.estimatedDiscountTotal, preview.currency, lang)}
              </div>
            ) : null}
            <p className="mt-2 text-xs st-faint">{t.coPreviewNote}</p>
          </div>
        ) : null}
        {preview === null ? <Empty>{t.coNoCases}</Empty> : null}
      </Section>
    </>
  );
}

function Metric({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-3 py-2">
      <div className="tnum text-lg font-bold">{value}</div>
      <div className="mt-0.5 text-xs st-faint">{label}</div>
    </div>
  );
}
