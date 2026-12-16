// Batch94: analytics — governed numbers with definitions, units, sources and
// limitations. Every figure cites its metric; units never mixed; currencies
// never converted; exports carry headers, filters and an injection guard.

import { useEffect, useState } from 'react';
import type { FormEvent, ReactNode } from 'react';
import { useParams, useSearchParams, Link } from 'react-router';
import { api, apiDownload } from '../api/client';
import { tx, useLang, type Lang } from '../i18n/lang';
import { useAuth } from '../auth/session';
import { formatCount, formatDate, formatDateTime, formatMoney } from '../i18n/format';
import { serverText } from '../i18n/serverText';
import type { Dict } from '../i18n/strings';
import {
  Button, Empty, ErrorBox, Field, FwdArrow, Page, Pill, SecondaryButton, Section, SegmentedControl,
  Select, Skeleton, StatusText, TableCaption, TextInput, useMutation,
} from '../components/ui';
import { DateInput } from '../components/DateInput';
import { useApi } from '../components/useApi';
import { saveBlob } from '../utils/csv';

type Tab = 'executive' | 'production' | 'quality' | 'material' | 'finance' | 'customers' | 'supply' | 'branches' | 'reports' | 'data';

const ANALYTICS_TABS: Tab[] = ['executive', 'production', 'quality', 'material', 'finance', 'customers', 'supply', 'branches', 'reports', 'data'];

/** The analytics API carries stable English definitions/caveats alongside its
 *  figures. The UI maps those known sentences to the active dictionary so the
 *  Persian/Arabic screens stay fully localized; unknown future notes remain
 *  visible rather than disappearing. */
const ANALYTICS_NOTE_KEYS: Record<string, keyof Dict> = {
  'On-hand quantities are per item and never summed across units; counts only.': 'an_noteWarehouses',
  'Consume+Waste rows only, grouped by unit — never summed across units.': 'an_noteConsumption',
  'Share of receipt rows carrying a lot identity in the window (cap 5000, stated).': 'an_noteTraceability',
  'Issued invoice amounts are receivables, never revenue or profit; per-currency buckets, never converted.': 'an_noteFinance',
  'Repeat ordering = >1 case in window. Volume is not satisfaction; no churn inference; per-clinic data never crosses clinics.': 'an_noteCustomers',
  'Quantities only; no performance ratings; no on-time claims (no promised dates).': 'an_noteSupply',
  'Raw counts; not comparable across differently-sized branches — no rankings.': 'an_noteBranches',
};
const SUPPLY_BRANCH_SCOPED = 'Quantities only; no performance ratings; no on-time claims (no promised dates). Branch-scoped via request linkage.';

function noteLabel(t: Dict, note: string | null | undefined): string {
  if (!note) return '';
  const trimmed = note.trim();
  if (trimmed === SUPPLY_BRANCH_SCOPED) return `${t.an_noteSupply} ${t.an_noteSupplyBranchScoped}`;
  const key = ANALYTICS_NOTE_KEYS[trimmed];
  return key ? (t[key] as string) : note;
}

function fill(template: string, values: Record<string, string>): string {
  let text = template;
  for (const [name, value] of Object.entries(values)) text = text.replace(`{${name}}`, value);
  return text;
}

function execNoteLabel(t: Dict, note: string | null | undefined, lang: Lang): string {
  if (!note) return '';
  const n = note.trim();
  switch (n) {
    case 'Permission or scope gate.': return t.an_execPermissionNote;
    case 'Requires cases.read + tasks.read.': return t.an_execRequiresNote;
    case 'Denominators shown; capped scans disclosed.': return t.an_execQualityMetricsNote;
    case 'Deterministic projection from trailing consumption; estimate, never commitment.': return t.an_execMaterialNote;
    case 'Per-currency buckets; overdue vs undated vs in-window split; never a guaranteed balance.': return t.an_execCashNote;
    case 'Every figure traces to a metric definition; units never mixed; currencies never converted.': return t.an_execOverviewNote;
    default: break;
  }
  const cases = /^Branches tracked: (\d+); open tasks: (\d+) \(unit: tasks, snapshot\)\.$/.exec(n);
  if (cases) return fill(t.an_execCasesNote as string, {
    branches: formatCount(Number(cases[1]), lang),
    tasks: formatCount(Number(cases[2]), lang),
  });
  const quality = /^Inspections: (\d+); failed: (\d+); open NCRs: (\d+) \(unit: inspections\)\.$/.exec(n);
  if (quality) return fill(t.an_execQualityNote as string, {
    inspections: formatCount(Number(quality[1]), lang),
    failed: formatCount(Number(quality[2]), lang),
    open: formatCount(Number(quality[3]), lang),
  });
  const shipments = /^In transit: (\d+) \(unit: shipments, snapshot\)\.$/.exec(n);
  if (shipments) return fill(t.an_execShipmentsNote as string, { count: formatCount(Number(shipments[1]), lang) });
  const finance = /^Slices: (\d+) \(unit: currency amounts, never converted\)\.$/.exec(n);
  if (finance) return fill(t.an_execFinanceNote as string, { count: formatCount(Number(finance[1]), lang) });
  const network = /^Suppliers: (\d+); clinics: (\d+) \(recorded rows only\)\.$/.exec(n);
  if (network) return fill(t.an_execNetworkNote as string, {
    suppliers: formatCount(Number(network[1]), lang),
    clinics: formatCount(Number(network[2]), lang),
  });
  const executed = /^Executed from saved definition v(\d+); current catalog v(\d+)\.$/.exec(n);
  if (executed) return fill(t.an_executedFromSaved as string, {
    saved: formatCount(Number(executed[1]), lang),
    current: formatCount(Number(executed[2]), lang),
  });
  return note;
}

/** H3: report lifecycle actions require reports.manage; export and scheduling
 * keep their own grants. Read-only viewers keep the list/history. The server
 * enforces the same gates regardless of what this helper renders. */
function useReportPerms(orgId: string) {
  const { memberships } = useAuth();
  const membershipId = memberships.find((m) => m.orgId === orgId)?.membershipId ?? null;
  const perms = useApi<{ membershipId: string; isOwner: boolean; permissions: { permission: string }[] }>(
    membershipId ? `/memberships/${membershipId}/effective-permissions` : null,
  );
  const has = (permission: string) =>
    perms.data ? perms.data.isOwner || perms.data.permissions.some((p) => p.permission === permission) : false;
  return {
    ready: !!perms.data || !!perms.error,
    canManage: has('reports.manage'),
    canExport: has('reports.export'),
    canSchedule: has('reports.schedule'),
  };
}

type MetricTone = 'ok' | 'warn' | 'err' | 'info' | 'mute' | 'craft';

const METRIC_COLOR: Record<MetricTone, string> = {
  ok: 'var(--ok)',
  warn: 'var(--warn)',
  err: 'var(--err)',
  info: 'var(--accent)',
  mute: 'var(--ink-3)',
  craft: 'var(--craft)',
};

/** Accent-edged metric tile: the figure is the point, the label is the context.
 * All figures are server values rendered through locale helpers. */
function MetricTile({ label, value, unit, tone = 'info', note }: {
  label: ReactNode;
  value: ReactNode;
  unit?: string;
  tone?: MetricTone;
  note?: ReactNode;
}) {
  return (
    <div className="relative min-w-0 overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 ps-4 shadow-[var(--shadow-1)]">
      <span aria-hidden className="absolute inset-y-0 start-0 w-1" style={{ background: METRIC_COLOR[tone] }} />
      <p className="truncate text-[0.68rem] font-semibold st-faint">{label}</p>
      <p className="tnum mt-1 min-w-0 truncate text-2xl font-bold leading-none" dir="ltr">
        {value}
        {unit ? <span className="ms-1 text-xs font-medium st-mute">{unit}</span> : null}
      </p>
      {note ? <p className="mt-1 break-words text-[0.7rem] st-faint">{note}</p> : null}
    </div>
  );
}

function toneForCount(count: number): MetricTone {
  return count > 0 ? 'warn' : 'ok';
}

function financeTone(status: string): MetricTone {
  switch (status) {
    case 'Paid': return 'ok';
    case 'Issued': return 'info';
    case 'PartiallyPaid': return 'warn';
    case 'Draft': return 'craft';
    default: return 'mute';
  }
}

function severityTone(severity: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  const value = severity.toLowerCase();
  if (value.includes('critical') || value.includes('high') || value.includes('error')) return 'err';
  if (value.includes('medium') || value.includes('warn')) return 'warn';
  if (value.includes('low') || value.includes('info')) return 'info';
  return 'mute';
}

// QA-03/04/09: server catalog labels and enum states are machine codes with an
// English fallback. Map the known keys to dictionary labels; unknown keys keep
// the server text so a future section degrades readably instead of blank.
type DictLike = Record<string, string>;
const dictOf = (t: unknown) => t as DictLike;
const keyed = (t: unknown, key: string | undefined, fallback: string) =>
  (key ? dictOf(t)[key] : undefined) ?? fallback;

const EXEC_LABEL_KEYS: Record<string, string> = {
  cases: 'an_sec_cases',
  quality: 'an_sec_inspections',
  shipments: 'an_sec_shipments',
  finance: 'an_sec_financeBranches',
  network: 'an_sec_network',
  enterprise: 'an_sec_enterprise',
  'quality-metrics': 'an_sec_qualityMetrics',
  material: 'an_sec_materialOutlook',
  cash: 'an_sec_cash',
};

const EXEC_STATE_KEYS: Record<string, string> = {
  Available: 'an_state_available',
  NoData: 'an_state_nodata',
  Unavailable: 'an_state_unavailable',
};

const exLabel = (t: unknown, section: { key: string; label: string }) =>
  keyed(t, EXEC_LABEL_KEYS[section.key], section.label);
const exState = (t: unknown, state: string) => keyed(t, EXEC_STATE_KEYS[state], state);

/** Executive notes are stable server templates with embedded counts. Rebuild the
 * sentence from the same numbers when the template matches; anything free-form
 * (permission gates, future sections) keeps the server text unchanged. */
function exNote(t: unknown, lang: Lang, section: { key: string; note: string }): string {
  const d = dictOf(t);
  const note = section.note;
  const n = (value: string) => formatCount(Number(value), lang ?? 'fa');
  const gate = note.startsWith('Permission') ? d.an_note_gate : undefined;
  switch (section.key) {
    case 'cases': {
      const m = note.match(/Branches tracked:\s*(\d+);\s*open tasks:\s*(\d+)/);
      return m ? tx(d.an_note_cases, { branches: n(m[1]), tasks: n(m[2]) }) : note;
    }
    case 'quality': {
      const m = note.match(/Inspections:\s*(\d+);\s*failed:\s*(\d+);\s*open NCRs:\s*(\d+)/);
      return m ? tx(d.an_note_quality, { inspections: n(m[1]), failed: n(m[2]), open: n(m[3]) }) : note;
    }
    case 'shipments': {
      const m = note.match(/In transit:\s*(\d+)/);
      return m ? tx(d.an_note_shipments, { count: n(m[1]) }) : note;
    }
    case 'finance': {
      const m = note.match(/Slices:\s*(\d+)/);
      return m ? tx(d.an_note_finance, { count: n(m[1]) }) : note;
    }
    case 'network': {
      const m = note.match(/Suppliers:\s*(\d+);\s*clinics:\s*(\d+)/);
      return m ? tx(d.an_note_network, { suppliers: n(m[1]), clinics: n(m[2]) }) : note;
    }
    case 'enterprise':
      return note.startsWith('Requires') ? d.an_note_enterpriseGate : (gate ?? note);
    case 'quality-metrics':
      return gate ?? d.an_note_qualityMetrics;
    case 'material':
      return gate ?? d.an_note_material;
    case 'cash':
      return gate ?? d.an_note_cash;
    default:
      return note;
  }
}

function exOverviewNote(t: unknown, note: string): string {
  const d = dictOf(t);
  return note.startsWith('Every figure traces') ? d.an_note_overview : note;
}

/** `metric-catalog v2` is a product label plus a number, not a document title. */
function exMetricVersion(t: unknown, version: string): string {
  const d = dictOf(t);
  const m = version.match(/v(\d+)/);
  return m ? `${d.an_metricCatalog} v${m[1]}` : version;
}

const REPORT_TYPE_KEYS: Record<string, string> = {
  executive: 'an_executive',
  production: 'an_production',
  quality: 'an_quality',
  material: 'an_material',
  finance: 'an_finance',
  clinic: 'an_rt_clinic',
  supplier: 'an_rt_supplier',
  branch: 'an_rt_branch',
};
const reportTypeLabel = (t: unknown, type: string) => keyed(t, REPORT_TYPE_KEYS[type], type);

const DQ_RULE_KEYS: Record<string, string> = {
  'task.missing-completed-at': 'dq_rule_taskMissingCompletedAt',
  'inspection.missing-reason': 'dq_rule_inspectionMissingReason',
  'shipment.missing-proof-timestamp': 'dq_rule_shipmentMissingProof',
  'shipment.invalid-date-order': 'dq_rule_shipmentInvalidDate',
  'material.missing-lot': 'dq_rule_materialMissingLot',
  'case.missing-branch': 'dq_rule_caseMissingBranch',
  'case.invalid-date-order': 'dq_rule_caseInvalidDate',
};
const DQ_SOURCE_KEYS: Record<string, string> = {
  'cases.ProductionTasks': 'tasks',
  'cases.QualityInspections': 'inspections',
  'dispatch.Shipments': 'shipments',
  'inventory.StockMovements': 'movements',
  'cases.Cases': 'cases',
};
const DQ_SEVERITY_KEYS: Record<string, string> = {
  Low: 'dq_sev_low',
  Medium: 'dq_sev_medium',
  High: 'dq_sev_high',
};
const dqRuleLabel = (t: unknown, rule: string) => keyed(t, DQ_RULE_KEYS[rule], rule);
const dqSourceLabel = (t: unknown, source: string) => keyed(t, DQ_SOURCE_KEYS[source], source);
const dqSeverityLabel = (t: unknown, severity: string) =>
  keyed(t, DQ_SEVERITY_KEYS[severity], severity);

/** Record refs that are bare surrogate keys get a localized noun; human
 *  references (case/shipment/task numbers) are already readable and kept. */
function dqRefLabel(t: unknown, rule: string, ref: string): string {
  const d = dictOf(t);
  if (rule === 'inspection.missing-reason') return tx(d.dq_ref_inspection, { ref: ref.slice(0, 8) });
  if (rule === 'material.missing-lot') return tx(d.dq_ref_movement, { ref: ref.slice(0, 8) });
  return ref;
}

export function AnalyticsPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  const paramTab = params.get('tab') as Tab | null;
  const [tab, setTab] = useState<Tab>(paramTab && ANALYTICS_TABS.includes(paramTab) ? paramTab : 'executive');
  useEffect(() => {
    if (paramTab && ANALYTICS_TABS.includes(paramTab) && paramTab !== tab) setTab(paramTab);
  }, [paramTab, tab]);
  function selectTab(next: Tab) {
    setTab(next);
    setParams(next === 'executive' ? new URLSearchParams() : new URLSearchParams({ tab: next }), { replace: true });
  }
  return (
    <Page title={t.analytics} eyebrow={t.analyticsEyebrow} description={t.analyticsHint}>
      <div className="mb-4 overflow-x-auto rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-2 shadow-[var(--shadow-1)]">
        <SegmentedControl
          label={t.analytics}
          value={tab}
          onChange={selectTab}
          options={ANALYTICS_TABS.map((k) => ({ value: k, label: t[`an_${k}` as keyof typeof t] as string }))}
        />
      </div>
      {tab === 'executive' ? <ExecutiveTab orgId={orgId ?? ''} /> : null}
      {tab === 'production' ? <ProductionTab orgId={orgId ?? ''} /> : null}
      {tab === 'quality' ? <QualityTab orgId={orgId ?? ''} /> : null}
      {tab === 'material' ? <MaterialTab orgId={orgId ?? ''} /> : null}
      {tab === 'finance' ? <FinanceTab orgId={orgId ?? ''} /> : null}
      {tab === 'customers' ? <CustomersTab orgId={orgId ?? ''} /> : null}
      {tab === 'supply' ? <SupplyTab orgId={orgId ?? ''} /> : null}
      {tab === 'branches' ? <BranchesTab orgId={orgId ?? ''} /> : null}
      {tab === 'reports' ? <ReportsTab orgId={orgId ?? ''} /> : null}
      {tab === 'data' ? <DataTab orgId={orgId ?? ''} /> : null}
    </Page>
  );
}

function ExecutiveTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const data = useApi<{ sections: { key: string; label: string; state: string; note: string }[]; generatedAtUtc: string; metricVersion: string; note: string }>(`/orgs/${orgId}/analytics/executive`);
  return (
    <Section title={t.an_executive} hint={data.data ? (<span><span className="tnum" dir="ltr">{exMetricVersion(t, data.data.metricVersion)}</span> · <span className="tnum" dir="ltr">{formatDateTime(data.data.generatedAtUtc, lang)}</span></span>) : undefined}>
      {data.error && data.data ? <div className="mb-2"><ErrorBox error={data.error} onRetry={data.refresh} /></div> : null}
      {data.loading && !data.data ? <Skeleton lines={4} /> : data.error && !data.data ? <ErrorBox error={data.error} onRetry={data.refresh} /> : data.data ? (
        data.data.sections.length === 0 ? <Empty>{t.empty}</Empty> : (
        <>
          <ul className="mb-2 grid gap-1.5 sm:grid-cols-2 lg:grid-cols-3">
            {data.data.sections.map((s) => (
              <li key={s.key} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-xs shadow-[var(--shadow-1)]">
                <div className="flex items-start justify-between gap-2">
                  <span className="min-w-0 truncate font-semibold" title={exLabel(t, s)}>{exLabel(t, s)}</span>
                  <Pill tone={/partial|stale|unavailable|missing/i.test(s.state) ? 'warn' : 'ok'}>{exState(t, s.state)}</Pill>
                </div>
                <p className="mt-1 break-words st-faint">{exNote(t, lang, s)}</p>
              </li>
            ))}
          </ul>
          <p className="text-xs st-faint">{exOverviewNote(t, data.data.note)}</p>
        </>
        )
      ) : <Empty>{t.empty}</Empty>}
    </Section>
  );
}

function ProductionTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const tasks = useApi<{ state: string; count: number }[]>(`/orgs/${orgId}/analytics/production/tasks`);
  const tp = useApi<{ completedUnits: number; windowDays: number; casesCompleted: number; truncated: boolean; nullStampsExcluded: number }>(`/orgs/${orgId}/analytics/production/throughput?windowDays=30`);
  const cycles = useApi<{ from: string; to: string; medianDays: number; p90Days: number; samples: number; missingStampsExcluded: number; clock: string }[]>(`/orgs/${orgId}/analytics/production/cycles?windowDays=90`);
  return (
    <>
      <Section title={t.an_tasks} hint={t.an_tasksHint}>
        {tasks.error && tasks.data ? <div className="mb-2"><ErrorBox error={tasks.error} onRetry={tasks.refresh} /></div> : null}
        {tasks.loading && !tasks.data ? <Skeleton lines={2} /> : tasks.error && !tasks.data ? <ErrorBox error={tasks.error} onRetry={tasks.refresh} /> : (tasks.data ?? []).length === 0 ? <Empty>{t.empty}</Empty> : (
          <div className="grid gap-1.5 sm:grid-cols-2 lg:grid-cols-3">
            {(tasks.data ?? []).map((s) => (
              <MetricTile
                key={s.state}
                label={<StatusText code={s.state} />}
                value={formatCount(s.count, lang)}
                tone={s.count > 0 ? 'info' : 'mute'}
              />
            ))}
          </div>
        )}
      </Section>
      <Section title={t.an_throughput} hint={t.an_throughputHint}>
        {tp.error && tp.data ? <div className="mb-2"><ErrorBox error={tp.error} onRetry={tp.refresh} /></div> : null}
        {tp.loading && !tp.data ? <Skeleton lines={1} /> : tp.error && !tp.data ? <ErrorBox error={tp.error} onRetry={tp.refresh} /> : tp.data ? (
          <>
            <div className="grid gap-1.5 sm:grid-cols-3">
              <MetricTile label={t.an_units} value={formatCount(tp.data.completedUnits, lang)} tone="ok" />
              <MetricTile label={t.an_casesWord} value={formatCount(tp.data.casesCompleted, lang)} tone="info" />
              <MetricTile
                label={t.an_window}
                value={formatCount(tp.data.windowDays, lang)}
                unit="d"
                tone="mute"
                note={tp.data.truncated ? <span className="tnum" dir="ltr">{t.an_truncatedShort}</span> : null}
              />
            </div>
            <p className="tnum mt-1 text-xs st-faint">
              {t.qc_missing}: <span dir="ltr">{formatCount(tp.data.nullStampsExcluded, lang)}</span>
            </p>
          </>
        ) : <Empty>{t.empty}</Empty>}
        <p className="mt-1 text-xs st-faint">{t.an_unitsNote}</p>
      </Section>
      <Section title={t.an_cycles} hint={t.an_cyclesHint}>
        {cycles.error && cycles.data ? <div className="mb-2"><ErrorBox error={cycles.error} onRetry={cycles.refresh} /></div> : null}
        {cycles.loading && !cycles.data ? <Skeleton lines={1} /> : cycles.error && !cycles.data ? <ErrorBox error={cycles.error} onRetry={cycles.refresh} /> : (cycles.data ?? []).length === 0 ? <Empty>{t.empty}</Empty> : (
          <div className="grid gap-1.5 sm:grid-cols-2">
            {(cycles.data ?? []).map((c, i) => (
              <div key={i} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-xs shadow-[var(--shadow-1)]">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="tnum min-w-0 truncate font-semibold" dir="ltr">
                    {c.from === 'intake' ? t.an_intake : c.from === 'delivery' ? t.an_delivery : formatDate(c.from, lang)} → {c.to === 'intake' ? t.an_intake : c.to === 'delivery' ? t.an_delivery : formatDate(c.to, lang)}
                  </span>
                  <span className="tnum shrink-0 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-0.5 text-[0.68rem] font-bold" dir="ltr">
                    n={formatCount(c.samples, lang)}
                  </span>
                </div>
                <div className="mt-2 grid grid-cols-2 gap-2">
                  <div>
                    <p className="text-[0.68rem] font-semibold st-faint">{t.an_median}</p>
                    <p className="tnum mt-0.5 text-lg font-bold leading-none" dir="ltr">{c.medianDays.toFixed(1)}d</p>
                  </div>
                  <div>
                    <p className="text-[0.68rem] font-semibold st-faint">p90</p>
                    <p className="tnum mt-0.5 text-lg font-bold leading-none" dir="ltr">{c.p90Days.toFixed(1)}d</p>
                  </div>
                </div>
                <p className="mt-2 break-words st-faint">
                  {t.an_cyclesClock} · {t.qc_missing} <span className="tnum" dir="ltr">{formatCount(c.missingStampsExcluded, lang)}</span>
                </p>
              </div>
            ))}
          </div>
        )}
      </Section>
    </>
  );
}

function QualityTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const ncr = useApi<{ openTotal: number; byCategory: { category: string; count: number }[]; byEquipment: { category: string; count: number }[]; withRework: number; truncated: boolean }>(`/orgs/${orgId}/analytics/quality/ncrs`);
  const maxCategory = Math.max(1, ...(ncr.data?.byCategory.map((c) => c.count) ?? []));
  return (
    <Section title={t.an_quality} hint={t.an_qualityHint}>
      {ncr.error && ncr.data ? <div className="mb-2"><ErrorBox error={ncr.error} onRetry={ncr.refresh} /></div> : null}
      {ncr.loading && !ncr.data ? <Skeleton lines={2} /> : ncr.error && !ncr.data ? <ErrorBox error={ncr.error} onRetry={ncr.refresh} /> : ncr.data ? (
        <>
          <div className="mb-3 grid gap-1.5 sm:grid-cols-2">
            <MetricTile label={t.an_open} value={formatCount(ncr.data.openTotal, lang)} tone={toneForCount(ncr.data.openTotal)} />
            <MetricTile label={t.an_rework} value={formatCount(ncr.data.withRework, lang)} tone="craft" />
          </div>
          <ul className="flex flex-col gap-1.5">
            {ncr.data.byCategory.map((c) => (
              <li key={c.category} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-xs">
                <div className="flex items-center justify-between gap-2">
                  <span className="min-w-0 truncate">{c.category}</span>
                  <span className="tnum shrink-0 font-semibold" dir="ltr">{formatCount(c.count, lang)}</span>
                </div>
                <div aria-hidden className="mt-1.5 h-1.5 overflow-hidden rounded-[var(--r-pill)] bg-[var(--surface-2)]">
                  <span
                    className="block h-full rounded-[var(--r-pill)]"
                    style={{ inlineSize: `${Math.max(4, Math.round((c.count / maxCategory) * 100))}%`, background: 'var(--warn)' }}
                  />
                </div>
              </li>
            ))}
          </ul>
          {ncr.data.truncated ? <p role="note" className="tnum mt-1 text-xs st-faint">{t.an_truncated}</p> : null}
        </>
      ) : <Empty>{t.empty}</Empty>}
    </Section>
  );
}

function MaterialTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  // QA-01: the API returns `items`/`batches`; reading itemCount/batchCount
  // rendered NaN on every card.
  const wh = useApi<{ locationId: string; name: string; items: number; batches: number; expiringBatches: number; note: string; noteCode?: string | null }[]>(`/orgs/${orgId}/analytics/material/warehouses`);
  const cons = useApi<{ byUnit: { unit: string; consumed: number; wasted: number }[]; movementRows: number; truncated: boolean; note: string; noteCode?: string | null }>(`/orgs/${orgId}/analytics/material/consumption?windowDays=30`);
  return (
    <>
      <Section title={t.an_warehouses} hint={wh.data?.[0] ? serverText(t, wh.data[0].noteCode, wh.data[0].note) : undefined}>
        {wh.error && wh.data ? <div className="mb-2"><ErrorBox error={wh.error} onRetry={wh.refresh} /></div> : null}
        {wh.loading && !wh.data ? <Skeleton lines={2} /> : wh.error && !wh.data ? <ErrorBox error={wh.error} onRetry={wh.refresh} /> : (wh.data ?? []).length === 0 ? <Empty>{t.empty}</Empty> : (
          <div className="grid gap-1.5 sm:grid-cols-2">
            {(wh.data ?? []).map((w) => (
              <div key={w.locationId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-xs shadow-[var(--shadow-1)]">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="min-w-0 truncate text-sm font-semibold">{w.name}</span>
                  {w.expiringBatches > 0 ? (
                    <Pill tone="warn">{t.expiryExpiring}: <span className="tnum" dir="ltr">{formatCount(w.expiringBatches, lang)}</span></Pill>
                  ) : null}
                </div>
                <p className="tnum mt-1.5 flex flex-wrap gap-x-3 gap-y-0.5 st-mute" dir="ltr">
                  <span>{formatCount(w.items, lang)}</span>
                  <span aria-hidden>·</span>
                  <span>{formatCount(w.batches, lang)}</span>
                </p>
              </div>
            ))}
          </div>
        )}
      </Section>
      <Section title={t.an_consumption} hint={t.an_window30}>
        {cons.error && cons.data ? <div className="mb-2"><ErrorBox error={cons.error} onRetry={cons.refresh} /></div> : null}
        {cons.loading && !cons.data ? <Skeleton lines={1} /> : cons.error && !cons.data ? <ErrorBox error={cons.error} onRetry={cons.refresh} /> : cons.data ? (
          <>
            <div className="mb-2 grid gap-1.5 sm:grid-cols-2 lg:grid-cols-3">
              {cons.data.byUnit.map((u) => (
                <div key={u.unit} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-xs shadow-[var(--shadow-1)]">
                  <p className="tnum truncate font-semibold" dir="ltr">{u.unit}</p>
                  <div className="mt-1.5 flex items-baseline justify-between gap-2">
                    <span className="st-mute">{t.consume}</span>
                    <span className="tnum text-base font-bold" dir="ltr">{formatCount(u.consumed, lang)}</span>
                  </div>
                  <div className="mt-1 flex items-baseline justify-between gap-2">
                    <span className="st-mute">{t.waste}</span>
                    <span className="tnum text-base font-bold" dir="ltr" style={{ color: 'var(--warn)' }}>{formatCount(u.wasted, lang)}</span>
                  </div>
                </div>
              ))}
            </div>
            <p className="break-words text-xs st-faint" dir="auto">{serverText(t, cons.data.noteCode, cons.data.note)} <span className="tnum" dir="ltr">({formatCount(cons.data.movementRows, lang)}{cons.data.truncated ? ` · ${t.an_truncatedShort}` : ''})</span></p>
          </>
        ) : <Empty>{t.empty}</Empty>}
      </Section>
    </>
  );
}

function FinanceTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const fin = useApi<{ byStatus: { status: string; count: number }[]; outstanding: { currency: string; outstanding: number; overdue: number }[]; truncated: boolean; note: string; noteCode?: string | null }>(`/orgs/${orgId}/analytics/finance/summary`);
  return (
    <Section title={t.an_finance} hint={t.an_financeHint}>
      {fin.error && fin.data ? <div className="mb-2"><ErrorBox error={fin.error} onRetry={fin.refresh} /></div> : null}
      {fin.loading && !fin.data ? <Skeleton lines={2} /> : fin.error && !fin.data ? <ErrorBox error={fin.error} onRetry={fin.refresh} /> : fin.data ? (
        <>
          <div className="mb-3 grid gap-1.5 sm:grid-cols-3 lg:grid-cols-5">
            {fin.data.byStatus.map((b) => (
              <MetricTile
                key={b.status}
                label={<StatusText code={b.status} />}
                value={formatCount(b.count, lang)}
                tone={financeTone(b.status)}
              />
            ))}
          </div>
          <div className="mb-2 grid gap-1.5 sm:grid-cols-2 lg:grid-cols-3">
            {fin.data.outstanding.map((o) => (
              <div
                key={o.currency}
                className="relative min-w-0 overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 ps-4 shadow-[var(--shadow-1)]"
              >
                <span
                  aria-hidden
                  className="absolute inset-y-0 start-0 w-1"
                  style={{ background: o.overdue > 0 ? 'var(--warn)' : 'var(--ok)' }}
                />
                <div className="flex items-center justify-between gap-2">
                  <span className="tnum text-sm font-bold" dir="ltr">{o.currency}</span>
                  <span className="text-[0.68rem] font-semibold st-faint">{t.outstanding}</span>
                </div>
                <p className="tnum mt-1 truncate text-2xl font-bold leading-none" dir="ltr">{formatMoney(o.outstanding, o.currency, lang)}</p>
                <p className="tnum mt-1 truncate text-xs st-mute" dir="ltr">
                  {t.an_overdue}: {formatMoney(o.overdue, o.currency, lang)}
                </p>
              </div>
            ))}
          </div>
          <p className="break-words text-xs st-faint">
            {serverText(t, fin.data.noteCode, fin.data.note)}
            {fin.data.truncated ? <span> · {t.an_truncatedShort}</span> : null}
          </p>
        </>
      ) : <Empty>{t.empty}</Empty>}
    </Section>
  );
}

function CustomersTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const list = useApi<{ clinicId: string; name: string; activeCases: number; casesInWindow: number; repeatOrdering: boolean; openTickets: number; feedbackCount: number; note: string; noteCode?: string | null }[]>(`/orgs/${orgId}/analytics/clinics?windowDays=30`);
  return (
    <Section title={t.an_customers} hint={t.an_customersHint}>
      <div className="mb-3">
        <Link
          to={`/org/${orgId}/customer-success`}
          className="inline-flex min-h-[44px] items-center gap-1 text-sm font-semibold text-[var(--accent)] hover:underline"
        >
          {t.csTitle} <FwdArrow className="h-3.5 w-3.5 rtl:-scale-x-100" />
        </Link>
      </div>
      {list.error && list.data ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
      {list.loading && !list.data ? <Skeleton lines={2} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : (list.data ?? []).length === 0 ? <Empty>{t.empty}</Empty> : (
        <ul className="grid gap-1.5 sm:grid-cols-2">
          {(list.data ?? []).map((c) => (
            <li key={c.clinicId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-xs shadow-[var(--shadow-1)]">
              <div className="flex items-start justify-between gap-2">
                <span className="min-w-0 truncate text-sm font-semibold">{c.name}</span>
                {c.repeatOrdering ? <Pill tone="ok">{t.an_repeat}</Pill> : null}
              </div>
              <dl className="mt-2 grid grid-cols-2 gap-x-3 gap-y-1 sm:grid-cols-4">
                <div>
                  <dt className="truncate st-faint">{t.an_activeCases}</dt>
                  <dd className="tnum font-bold" dir="ltr">{formatCount(c.activeCases, lang)}</dd>
                </div>
                <div>
                  <dt className="truncate st-faint">{t.an_casesInWindow}</dt>
                  <dd className="tnum font-bold" dir="ltr">{formatCount(c.casesInWindow, lang)}</dd>
                </div>
                <div>
                  <dt className="truncate st-faint">{t.tickets}</dt>
                  <dd className="tnum font-bold" dir="ltr">{formatCount(c.openTickets, lang)}</dd>
                </div>
                <div>
                  <dt className="truncate st-faint">{t.feedback}</dt>
                  <dd className="tnum font-bold" dir="ltr">{formatCount(c.feedbackCount, lang)}</dd>
                </div>
              </dl>
            </li>
          ))}
        </ul>
      )}
      {list.data?.[0] ? <p className="mt-1 text-xs st-faint">{serverText(t, list.data[0].noteCode, list.data[0].note)}</p> : null}
    </Section>
  );
}

function SupplyTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const list = useApi<{ supplierId: string; name: string; ordered: number; received: number; discrepancies: number; partialOrders: number; note: string; noteCode?: string | null }[]>(`/orgs/${orgId}/analytics/suppliers`);
  return (
    <Section title={t.an_supply} hint={t.an_supplyHint}>
      {list.error && list.data ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
      {list.loading && !list.data ? <Skeleton lines={2} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : (list.data ?? []).length === 0 ? <Empty>{t.empty}</Empty> : (
        <ul className="grid gap-1.5 sm:grid-cols-2 lg:grid-cols-3">
          {(list.data ?? []).map((s) => (
            <li key={s.supplierId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-xs shadow-[var(--shadow-1)]">
              <span className="block truncate text-sm font-semibold">{s.name}</span>
              <div className="mt-2 flex flex-wrap items-baseline gap-x-3 gap-y-1">
                <span className="tnum text-base font-bold" dir="ltr">{formatCount(s.received, lang)}/{formatCount(s.ordered, lang)}</span>
                <span className="st-mute">
                  {t.su_discrepancies}{' '}
                  <span className="tnum font-semibold" dir="ltr">{formatCount(s.discrepancies, lang)}</span>
                </span>
                <span className="st-mute">
                  <span className="tnum" dir="ltr">{t.an_partialCount.replace('{count}', formatCount(s.partialOrders, lang))}</span>
                </span>
              </div>
            </li>
          ))}
        </ul>
      )}
      {list.data?.[0] ? <p className="mt-1 text-xs st-faint">{serverText(t, list.data[0].noteCode, list.data[0].note)}</p> : null}
    </Section>
  );
}

function BranchesTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const list = useApi<{ branchId: string; name: string; activeCases: number; openTasks: number; completedTasks30d: number; openNcr: number; movementRows: number; completeness: string }[]>(`/orgs/${orgId}/analytics/branches`);
  return (
    <Section title={t.an_branches} hint={t.an_branchesHint}>
      {list.error && list.data ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
      {list.loading && !list.data ? <Skeleton lines={2} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : (list.data ?? []).length === 0 ? <Empty>{t.empty}</Empty> : (
        <ul className="grid gap-1.5 sm:grid-cols-2 lg:grid-cols-3">
          {(list.data ?? []).map((b) => (
            <li key={b.branchId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-xs shadow-[var(--shadow-1)]">
              <span className="block truncate text-sm font-semibold">{b.name}</span>
              <dl className="mt-2 grid grid-cols-2 gap-x-3 gap-y-1 sm:grid-cols-4">
                <div>
                  <dt className="truncate st-faint">{t.an_activeCases}</dt>
                  <dd className="tnum font-bold" dir="ltr">{formatCount(b.activeCases, lang)}</dd>
                </div>
                <div>
                  <dt className="truncate st-faint">{t.tasks}</dt>
                  <dd className="tnum font-bold" dir="ltr">{formatCount(b.openTasks, lang)}</dd>
                </div>
                <div>
                  <dt className="truncate st-faint">{t.an_done30}</dt>
                  <dd className="tnum font-bold" dir="ltr">{formatCount(b.completedTasks30d, lang)}</dd>
                </div>
                <div>
                  <dt className="truncate st-faint">{t.an_ncrShort}</dt>
                  <dd className="tnum font-bold" dir="ltr">{formatCount(b.openNcr, lang)}</dd>
                </div>
              </dl>
              <p className="mt-2 break-words st-faint" dir="auto">{noteLabel(t, b.completeness)}</p>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

type SavedReportRow = {
  reportId: string;
  name: string;
  reportType: string;
  dimension?: string | null;
  filtersJson: string;
  metricVersion: number;
  updatedAtUtc: string;
  ownerMembershipId: string;
  isShared: boolean;
};

type RunRow = {
  runId: string;
  reportId: string;
  status: string;
  scheduledRun: boolean;
  hasResult: boolean;
  error?: string | null;
  createdAtUtc: string;
  completedAtUtc?: string | null;
};

type ScheduleRow = {
  scheduleId: string;
  reportId: string;
  frequency: string;
  enabled: boolean;
  nextRunAtUtc: string;
  createdAtUtc: string;
};

type ExecutedReport = {
  runId: string;
  report: {
    name: string;
    reportType: string;
    generatedAtUtc: string;
    metricVersion: number;
    note: string;
    filters: { branchId?: string | null; from?: string | null; to?: string | null };
    sections: { name: string; data: unknown }[];
  };
};

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function previewCell(value: unknown): string {
  if (value === null || value === undefined) return '—';
  if (typeof value === 'number') return String(value);
  if (typeof value === 'boolean') return value ? 'true' : 'false';
  if (typeof value === 'string') return value.length > 64 ? `${value.slice(0, 64)}…` : value;
  return Array.isArray(value) ? `[${value.length}]` : '{…}';
}

/** Read-only preview of one executed section: the first six rows and six
 * columns, or the scalar fields of an object section. Deep JSON is summarized,
 * never dumped into the page. Truncation, notes, completeness and unavailable
 * markers are surfaced explicitly (role="note") instead of staying silent in
 * the payload — every figure keeps its server caveat. */
function SectionResult({ name, data }: { name: string; data: unknown }) {
  const { t, lang } = useLang();
  const META_KEYS = new Set(['truncated', 'note', 'completeness', 'unavailable']);
  const rows = Array.isArray(data) ? data.filter(isRecord).slice(0, 6) : [];
  const keys = Array.from(new Set(rows.flatMap((r) => Object.keys(r)).filter((k) => !META_KEYS.has(k)))).slice(0, 6);
  const objectEntries = isRecord(data)
    ? Object.entries(data).filter(([k, v]) => !META_KEYS.has(k) && (v === null || typeof v !== 'object')).slice(0, 8)
    : [];

  // Object sections (throughput, NCR, consumption, finance summary) carry
  // { truncated, note }; array sections (branch comparison, cohorts) carry a
  // per-row completeness/note that is identical across rows.
  let truncated = false;
  let note: string | undefined;
  let completeness: string | undefined;
  let unavailable: string | undefined;
  if (isRecord(data)) {
    truncated = data.truncated === true;
    if (typeof data.note === 'string' && data.note.trim()) note = data.note;
    if (typeof data.completeness === 'string' && data.completeness.trim()) completeness = data.completeness;
    if (typeof data.unavailable === 'string' && data.unavailable.trim()) unavailable = data.unavailable;
  } else if (Array.isArray(data)) {
    const records = data.filter(isRecord);
    truncated = records.some((r) => r.truncated === true);
    const notes = new Set<string>();
    const completenessSet = new Set<string>();
    for (const r of records) {
      if (typeof r.note === 'string' && r.note.trim()) notes.add(r.note.trim());
      if (typeof r.completeness === 'string' && r.completeness.trim()) completenessSet.add(r.completeness.trim());
    }
    if (notes.size > 0) note = Array.from(notes).slice(0, 2).join(' — ');
    if (completenessSet.size > 0) completeness = Array.from(completenessSet).slice(0, 2).join(' — ');
  }

  return (
    <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2.5">
      <p className="mb-1.5 flex min-h-[1.625rem] flex-wrap items-center gap-1.5 truncate font-mono text-[0.7rem] font-semibold" dir="ltr">
        <span className="min-w-0 truncate">{name}</span>
        {truncated ? <Pill tone="warn">{t.an_truncatedShort}</Pill> : null}
      </p>
      {rows.length > 0 && keys.length > 0 ? (
        <div className="overflow-x-auto" role="region" tabIndex={0} aria-label={name}>
          <table className="w-full min-w-[26rem] text-start text-[0.7rem]">
            <TableCaption>{name}</TableCaption>
            <thead>
              <tr className="border-b border-[var(--border)]">
                {keys.map((k) => <th key={k} scope="col" className="px-1.5 py-1 text-start font-semibold st-faint">{k}</th>)}
              </tr>
            </thead>
            <tbody>
              {rows.map((row, i) => (
                <tr key={i} className="border-b border-[var(--border)] last:border-0">
                  {keys.map((k) => <td key={k} className="px-1.5 py-1 align-top" dir="auto">{previewCell(row[k])}</td>)}
                </tr>
              ))}
            </tbody>
          </table>
          <p className="tnum mt-1 text-[0.65rem] st-faint">{t.an_showFirst.replace('{count}', formatCount(rows.length, lang))}</p>
        </div>
      ) : objectEntries.length > 0 ? (
        <dl className="grid gap-x-3 gap-y-0.5 text-[0.7rem] sm:grid-cols-2">
          {objectEntries.map(([k, v]) => (
            <div key={k} className="flex min-w-0 items-baseline justify-between gap-2">
              <dt className="min-w-0 truncate st-faint" dir="ltr">{k}</dt>
              <dd className="tnum min-w-0 truncate font-semibold" dir="auto">{previewCell(v)}</dd>
            </div>
          ))}
        </dl>
      ) : (
        <p className="text-[0.7rem] st-faint" dir="auto">{previewCell(data)}</p>
      )}
      {unavailable ? (
        <p role="note" className="mt-1.5 break-words text-[0.7rem] st-faint" dir="auto">{t.an_unavailableSection} {unavailable}</p>
      ) : null}
      {truncated ? (
        <p role="note" className="mt-1.5 break-words text-[0.7rem] st-faint" dir="auto">
          {t.an_truncated}{note || completeness ? ` — ${note ?? completeness}` : ''}
        </p>
      ) : (note || completeness) ? (
        <p role="note" className="mt-1.5 break-words text-[0.7rem] st-faint" dir="auto">{note ?? completeness}</p>
      ) : null}
    </div>
  );
}

function runTone(status: string): MetricTone {
  switch (status) {
    case 'Succeeded': return 'ok';
    case 'Failed': return 'err';
    case 'Running': return 'info';
    default: return 'mute';
  }
}

function ReportCard({ orgId, report, onChanged }: { orgId: string; report: SavedReportRow; onChanged: () => void }) {
  const { t, lang } = useLang();
  const perms = useReportPerms(orgId);
  const [open, setOpen] = useState(false);
  const [executed, setExecuted] = useState<ExecutedReport | null>(null);
  const [frequency, setFrequency] = useState('Weekly');
  const [notice, setNotice] = useState('');
  const mutation = useMutation();
  const runs = useApi<RunRow[]>(open ? `/orgs/${orgId}/analytics/reports/${report.reportId}/runs` : null);
  const schedules = useApi<ScheduleRow[]>(open ? `/orgs/${orgId}/analytics/reports/${report.reportId}/schedules` : null);
  const base = `/orgs/${orgId}/analytics/reports/${report.reportId}`;
  const panelId = `report-panel-${report.reportId}`;
  const hasRunning = (runs.data ?? []).some((r) => r.status === 'Running');

  // Running rows are server-advanced (scheduled worker or a concurrent run):
  // poll the bounded history while one is in flight so progress surfaces
  // without a manual refresh. Polling stops as soon as no row is Running.
  useEffect(() => {
    if (!open || !hasRunning) return;
    const id = window.setInterval(() => runs.refresh(), 4000);
    return () => window.clearInterval(id);
  }, [open, hasRunning, runs.refresh]);

  async function execute() {
    setNotice('');
    let value: ExecutedReport | null = null;
    const ok = await mutation.run(async () => {
      value = await api<ExecutedReport>(`${base}/execute`, { method: 'POST', body: '{}' });
    }, () => { runs.refresh(); });
    if (ok && value) setExecuted(value);
  }

  async function exportServer() {
    setNotice('');
    let blob: Blob | null = null;
    const ok = await mutation.run(async () => {
      blob = await apiDownload(`${base}/export?format=csv`);
    });
    if (ok && blob) {
      saveBlob(`${report.name.replace(/[^\p{L}\p{N} _-]/gu, '').trim() || 'report'}.csv`, blob);
      setNotice(t.an_exportDone);
    }
  }

  async function share() {
    setNotice('');
    const ok = await mutation.run(() => api(`${base}/share`, {
      method: 'POST',
      body: JSON.stringify({ shared: !report.isShared }),
    }), onChanged);
    if (ok) setNotice(t.an_shareSaved);
  }

  async function schedule() {
    setNotice('');
    const ok = await mutation.run(() => api(`${base}/schedules`, {
      method: 'POST',
      body: JSON.stringify({ frequency }),
    }), schedules.refresh);
    if (ok) setNotice(t.an_scheduleSaved);
  }

  async function setEnabled(scheduleId: string, enabled: boolean) {
    setNotice('');
    await mutation.run(() => api(`/orgs/${orgId}/analytics/reports/schedules/${scheduleId}`, {
      method: 'PATCH',
      body: JSON.stringify({ enabled }),
    }), schedules.refresh);
  }

  async function removeSchedule(scheduleId: string) {
    setNotice('');
    await mutation.run(() => api(`/orgs/${orgId}/analytics/reports/schedules/${scheduleId}`, {
      method: 'DELETE',
    }), schedules.refresh);
  }

  async function remove() {
    setNotice('');
    await mutation.run(() => api(`/orgs/${orgId}/analytics/reports/${report.reportId}`, {
      method: 'DELETE',
    }), onChanged);
  }

  async function openRun(runId: string) {
    setNotice('');
    let raw: string | null = null;
    const ok = await mutation.run(async () => {
      const artifact = await api<{ resultJson?: string | null }>(`${base}/runs/${runId}`);
      raw = artifact.resultJson ?? null;
    });
    if (ok && raw) {
      try {
        setExecuted({ runId, report: JSON.parse(raw) as ExecutedReport['report'] });
      } catch {
        setNotice(t.an_noResult);
      }
    } else if (ok && !raw) {
      setNotice(t.an_noResult);
    }
  }

  return (
    <li aria-busy={mutation.busy} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-xs shadow-[var(--shadow-1)]">
      <div className="flex min-w-0 flex-col gap-2 sm:flex-row sm:items-start sm:justify-between">
        <button
          type="button"
          className="min-h-[44px] min-w-0 text-start sm:flex-1"
          aria-expanded={open}
          aria-controls={panelId}
          onClick={() => setOpen((v) => !v)}
        >
          <span className="block break-words text-sm font-semibold" title={report.name}>{report.name}</span>
          <span className="mt-0.5 flex flex-wrap items-center gap-1.5 st-mute">
            <span className="truncate" title={report.reportType}>{reportTypeLabel(t, report.reportType)}</span>
            <span className="tnum rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] px-1.5 py-0.5 text-[0.65rem] font-bold" dir="ltr">v{report.metricVersion}</span>
            {report.isShared ? <Pill tone="info">{t.an_shared}</Pill> : null}
            <span className="tnum" dir="ltr">{formatDateTime(report.updatedAtUtc, lang)}</span>
          </span>
        </button>
        <div className="flex shrink-0 flex-wrap items-center gap-1.5">
          {perms.canManage ? (
            <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void execute()}>
              {mutation.busy ? t.an_running : t.an_run}
            </SecondaryButton>
          ) : null}
          {perms.canExport ? (
            <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void exportServer()}>
              {t.an_exportServer}
            </SecondaryButton>
          ) : null}
        </div>
      </div>

      {mutation.error ? <div className="mt-2"><ErrorBox error={mutation.error} /></div> : null}
      {notice ? <p role="status" className="mt-2 text-xs font-semibold" style={{ color: 'var(--ok)' }}>{notice}</p> : null}

      {open ? (
        <div id={panelId} className="mt-3 grid gap-3">
          {perms.canManage ? (
            <div className="flex flex-wrap items-center gap-2">
              <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void share()}>
                {report.isShared ? t.an_unshare : t.an_share}
              </SecondaryButton>
              <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void remove()}>
                {t.delete}
              </SecondaryButton>
            </div>
          ) : null}

          <div>
            <p className="mb-1.5 text-[0.7rem] font-semibold st-faint">{t.an_result}</p>
            {executed ? (
              <div className="grid gap-2">
                <p className="tnum break-words text-[0.7rem] st-mute">
                  {t.an_generatedAt}: <span dir="ltr">{formatDateTime(executed.report.generatedAtUtc, lang)}</span>
                </p>
                <p className="break-words text-[0.7rem] st-mute" dir="auto">{t.an_resultNote}: {execNoteLabel(t, executed.report.note, lang)}</p>
                <div className="grid gap-2 sm:grid-cols-2">
                  {executed.report.sections.map((s) => <SectionResult key={s.name} name={s.name} data={s.data} />)}
                </div>
              </div>
            ) : <p className="text-[0.7rem] st-faint">{t.an_noResult}</p>}
          </div>

          <div>
            <p className="mb-1.5 text-[0.7rem] font-semibold st-faint">{t.an_schedule}</p>
            {perms.canSchedule ? (
              <>
                <div className="flex flex-wrap items-end gap-2">
                  <Field label={t.an_frequency}>
                    <Select value={frequency} onChange={(e) => setFrequency(e.target.value)} aria-label={t.an_frequency} disabled={mutation.busy}>
                      <option value="Daily">{t.an_daily}</option>
                      <option value="Weekly">{t.an_weekly}</option>
                    </Select>
                  </Field>
                  <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void schedule()}>{t.an_schedule}</SecondaryButton>
                </div>
                <p className="mt-1 text-[0.68rem] st-faint">{t.an_scheduleHint}</p>
              </>
            ) : null}
            {(schedules.data ?? []).length > 0 ? (
              <ul className="mt-2 grid gap-1.5">
                {(schedules.data ?? []).map((s) => (
                  <li key={s.scheduleId} className="flex min-w-0 flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-1.5">
                    <span className="min-w-0">
                      <span className="font-semibold">{s.frequency === 'Daily' ? t.an_daily : t.an_weekly}</span>
                      <span className="ms-2 st-faint">{t.an_nextRun}: <span className="tnum" dir="ltr">{formatDateTime(s.nextRunAtUtc, lang)}</span></span>
                    </span>
                    <span className="flex flex-wrap items-center gap-1.5">
                      <Pill tone={s.enabled ? 'ok' : 'mute'}>{s.enabled ? t.an_enabled : t.an_disabled}</Pill>
                      {perms.canSchedule ? (
                        <>
                          <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void setEnabled(s.scheduleId, !s.enabled)}>
                            {s.enabled ? t.an_disable : t.an_enable}
                          </SecondaryButton>
                          <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void removeSchedule(s.scheduleId)}>{t.delete}</SecondaryButton>
                        </>
                      ) : null}
                    </span>
                  </li>
                ))}
              </ul>
            ) : <p className="mt-2 text-[0.7rem] st-faint">{t.an_noRuns}</p>}
          </div>

          <div aria-busy={mutation.busy || hasRunning}>
            <div className="mb-1.5 flex flex-wrap items-center justify-between gap-2">
              <p className="text-[0.7rem] font-semibold st-faint">{t.an_history}</p>
              <SecondaryButton type="button" disabled={mutation.busy} onClick={() => runs.refresh()}>
                {t.an_refreshRuns}
              </SecondaryButton>
            </div>
            {hasRunning ? <p role="status" className="mb-1.5 text-[0.7rem] st-mute">{t.an_polling}</p> : null}
            {runs.error ? <ErrorBox error={runs.error} onRetry={runs.refresh} /> : runs.loading && !runs.data ? <Skeleton lines={1} /> : (runs.data ?? []).length === 0 ? (
              <p className="text-[0.7rem] st-faint">{t.an_noRuns}</p>
            ) : (
              <ul className="grid gap-1">
                {(runs.data ?? []).map((r) => (
                  <li key={r.runId} className="flex min-w-0 flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] px-1 py-0.5">
                    <span className="flex min-w-0 flex-wrap items-center gap-1.5">
                      <Pill tone={runTone(r.status)}>{r.status}</Pill>
                      <span className="st-mute">{r.scheduledRun ? t.an_scheduled : t.an_manual}</span>
                      <span className="tnum truncate st-faint" dir="ltr">{formatDateTime(r.createdAtUtc, lang)}</span>
                    </span>
                    <span className="flex flex-wrap items-center gap-1.5">
                      {r.hasResult ? (
                        <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void openRun(r.runId)}>
                          {t.an_viewResult}
                        </SecondaryButton>
                      ) : null}
                      {r.status === 'Failed' && perms.canManage ? (
                        <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void execute()}>
                          {t.an_retryRun}
                        </SecondaryButton>
                      ) : null}
                    </span>
                    {r.error ? <span className="min-w-full truncate text-[0.68rem]" style={{ color: 'var(--err)' }} dir="auto">{r.error}</span> : null}
                  </li>
                ))}
              </ul>
            )}
            <p className="mt-1 text-[0.65rem] st-faint">{t.an_historyLimit}</p>
          </div>
        </div>
      ) : null}
    </li>
  );
}

function ReportsTab({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const perms = useReportPerms(orgId);
  const list = useApi<SavedReportRow[]>(`/orgs/${orgId}/analytics/reports`);
  const mutation = useMutation();
  const [name, setName] = useState('');
  const [reportType, setReportType] = useState('executive');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');

  async function create(event: FormEvent) {
    event.preventDefault();
    const filters: Record<string, string> = {};
    if (from) filters.from = from;
    if (to) filters.to = to;
    await mutation.run(() =>
      api(`/orgs/${orgId}/analytics/reports`, {
        method: 'POST',
        body: JSON.stringify({ name, reportType, dimension: null, filtersJson: JSON.stringify(filters) }),
      }).then(() => { setName(''); setFrom(''); setTo(''); }), list.refresh);
  }

  return (
    <Section
      title={t.an_reports}
      hint={t.an_reportsHint}
    >
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {list.error && list.data ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
      {list.loading && !list.data ? <Skeleton lines={2} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : (list.data ?? []).length === 0 ? <Empty>{t.empty}</Empty> : (
        <ul className="mb-3 grid gap-2">
          {(list.data ?? []).map((r) => (
            <ReportCard key={r.reportId} orgId={orgId} report={r} onChanged={list.refresh} />
          ))}
        </ul>
      )}
      <form
        onSubmit={create}
        hidden={!perms.canManage}
        className="max-w-2xl rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3"
      >
        <div className="grid gap-2.5 sm:grid-cols-2">
          <Field label={t.an_reports}>
            <TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={200} required minLength={2} />
          </Field>
          <Field label={t.an_reportType}>
            <Select value={reportType} onChange={(e) => setReportType(e.target.value)} aria-label={t.an_reportType}>
              {['executive', 'production', 'quality', 'material', 'finance', 'clinic', 'supplier', 'branch'].map((k) => (
                <option key={k} value={k}>{reportTypeLabel(t, k)}</option>
              ))}
            </Select>
          </Field>
          <Field label={t.an_from}>
            <DateInput  value={from} onChange={(e) => setFrom(e.target.value)} />
          </Field>
          <Field label={t.an_to}>
            <DateInput  value={to} onChange={(e) => setTo(e.target.value)} />
          </Field>
        </div>
        <div className="mt-2.5 flex flex-wrap items-center gap-2">
          <Button type="submit" disabled={mutation.busy || name.trim().length < 2}>{t.create}</Button>
          <span className="text-[0.68rem] st-faint">{t.an_privateNote}</span>
        </div>
      </form>
      <p className="mt-1 text-xs st-faint">{t.an_serverExportHint}</p>
    </Section>
  );
}

function DataTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const list = useApi<{ ruleId: string; recordRef: string; source: string; severity: string; detectedAtUtc: string; explanation: string; status: string }[]>(`/orgs/${orgId}/analytics/data-quality`);
  return (
    <Section title={t.an_data} hint={t.an_dataHint}>
      {list.error && list.data ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
      {list.loading && !list.data ? <Skeleton lines={2} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty>{t.an_noFindings}</Empty> : (
        <ul className="grid gap-1.5 sm:grid-cols-2">
          {list.data.map((f, i) => (
            <li key={`${f.ruleId}-${i}`} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-xs shadow-[var(--shadow-1)]">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="min-w-0 break-words font-semibold" title={`${f.ruleId} — ${f.explanation}`}>{dqRuleLabel(t, f.ruleId)}</span>
                <Pill tone={severityTone(f.severity)}>{dqSeverityLabel(t, f.severity)}</Pill>
              </div>
              <p className="mt-1 break-words font-mono text-[0.7rem] st-mute" dir="auto" title={f.recordRef}>
                {dqRefLabel(t, f.ruleId, f.recordRef)}
              </p>
              <p className="mt-1 flex flex-wrap items-center gap-x-2 gap-y-0.5 st-faint">
                <span title={f.source}>{dqSourceLabel(t, f.source)}</span>
                <span aria-hidden>·</span>
                <span className="tnum" dir="ltr">{formatDateTime(f.detectedAtUtc, lang)}</span>
              </p>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}
