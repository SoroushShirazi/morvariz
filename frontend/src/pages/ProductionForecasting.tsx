// MP25: Production Forecasting Center. Every value comes from the forecasting
// API; the page never computes a forecast, a risk probability, capacity or an
// SLA. Historical actuals and future estimates use different visual treatments.

import { useEffect, useLayoutEffect, useRef, useState, type FormEvent, type ReactNode } from 'react';
import { useParams, useSearchParams } from 'react-router';
import { api } from '../api/client';
import { formatCount, formatDate, formatDateTime } from '../i18n/format';
import { useLang } from '../i18n/lang';
import type { Dict } from '../i18n/strings';
import {
  Button, Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Section,
  Select, Skeleton, TextInput, useMutation, type PillTone,
} from '../components/ui';
import { useApi } from '../components/useApi';

interface ReadinessRow {
  targetKey: string; unit: string; state: string; explanationKey?: string | null;
  observationDays: number; sampleSize: number; missingTimestamps: number;
  invalidOrder: number; historyStartUtc?: string | null; historyEndUtc?: string | null;
  requiredPermission: string;
}
interface Permissions { canViewProduction: boolean; canViewDemand: boolean; canViewDelayRisk: boolean }
interface ModelInfo {
  modelKey: string; modelVersion: string; algorithm: string; status: string;
  targetKeys: string[]; limitations: string[]; isTrainedModel: boolean;
}
interface Metrics {
  mae?: number | null; wape?: number | null; intervalCoverage?: number | null;
  baselineMae?: number | null; candidateMae?: number | null;
  testDays: number; testSamples: number; noteKey: string;
}
interface ActualPoint { periodDate: string; value: number; unit: string }
interface ForecastPoint {
  periodDate: string; point: number; lower?: number | null; upper?: number | null; unit: string;
}
interface AggregateForecast {
  runId: string; targetKey: string; scopeKind: string; scopeId?: string | null;
  horizonDays: number; asOfUtc: string; generatedAtUtc: string; readiness: string;
  unit: string; modelKey: string; modelVersion: string; method: string;
  observationDays: number; sampleSize: number; historyStartUtc?: string | null;
  historyEndUtc?: string | null; history: ActualPoint[]; forecast: ForecastPoint[];
  metrics?: Metrics | null; limitations: string[];
}
interface Candidate {
  taskId: string; caseId: string; caseNumber?: string | null; title: string;
  status: string; priority: string; kind: string; dueDate?: string | null;
  createdAtUtc: string; startedAtUtc?: string | null; blockedReason?: string | null;
  workcells: string[]; canEstimate: boolean;
}
interface IndividualForecast {
  taskId: string; caseId: string; caseNumber?: string | null; title: string;
  status: string; priority: string; kind: string; asOfUtc: string;
  generatedAtUtc?: string | null; runId?: string | null; readiness: string;
  method: string; cohortKey: string; sampleSize: number; elapsedHours: number;
  remainingPointHours?: number | null; remainingLowerHours?: number | null;
  remainingUpperHours?: number | null; estimatedCompletionLower?: string | null;
  estimatedCompletionUpper?: string | null; dueDate?: string | null;
  projectedBeyondDueDate?: boolean | null; blockedReason?: string | null;
  workcells: string[]; limitations: string[];
}
interface IndividualHistory {
  runId: string; asOfUtc: string; generatedAtUtc: string; readiness: string;
  pointHours: number; lowerHours?: number | null; upperHours?: number | null;
  taskCompletedAtUtc?: string | null; actualRemainingHours?: number | null;
  absoluteErrorHours?: number | null; sourceChangedSinceRun: boolean;
  sourceChangedAtUtc?: string | null; currentStatus?: string | null;
  limitations: string[];
}
interface WorkcellForecast {
  workcellId: string; name: string; category?: string | null; activeOperations: number;
  activeTasks: number; completedLast28Days: number; readiness: string;
  forecast: ForecastPoint[]; capacityAvailable: boolean; capacityReason: string;
  limitations: string[];
}
interface DelayRow {
  taskId: string; caseId: string; caseNumber?: string | null; title: string;
  status: string; priority: string; dueDate: string; overdueNow: boolean;
  readiness: string; remainingPointHours?: number | null;
  projectedCompletionDate?: string | null; projectedBeyondDueDate?: boolean | null;
  comparableCompletedSamples: number; comparableMisses: number;
  historicalMissRate?: number | null; limitations: string[];
}
interface DelaySummary {
  asOfUtc: string; tasksWithDueDate: number; evaluated: number; overdueNow: number;
  projectedBeyondDueDate: number; comparableCompletedSamples: number;
  comparableMisses: number; historicalMissRate?: number | null;
  limitations: string[]; rows: DelayRow[];
}
interface ScenarioInputs {
  additionalDailyOperations: number; durationMultiplier: number;
  horizonDays: number; reduceBacklogPercent: number;
}
interface ScenarioPoint {
  dayIndex: number; periodDate: string; baselineCompletions: number;
  scenarioCompletions: number; baselineBacklog: number; scenarioBacklog: number;
  scenarioCompletionsLower?: number | null; scenarioCompletionsUpper?: number | null;
}
interface ScenarioResult {
  scenarioId?: string | null; baselineAsOfUtc: string; modelVersion: string;
  inputs: ScenarioInputs; points: ScenarioPoint[]; baselineTotalCompletions: number;
  scenarioTotalCompletions: number; deltaCompletions: number;
  baselineEndingBacklog: number; scenarioEndingBacklog: number;
  scenarioCompletionsLower?: number | null; scenarioCompletionsUpper?: number | null;
  readiness: string; capacitySamples: number; observationDays: number;
  limitations: string[];
}
interface ScenarioRow {
  scenarioId: string; name: string; baselineAsOfUtc: string; createdAtUtc: string;
  modelVersion: string; inputs: ScenarioInputs; result: ScenarioResult;
}
interface RunRow {
  runId: string; targetKey: string; scopeKind: string; scopeId?: string | null;
  horizonDays: number; asOfUtc: string; generatedAtUtc: string; readiness: string;
  modelVersion: string; sampleSize: number; limitations: string[];
}
interface CoverageRow {
  targetKey: string; eligibleRecords: number; usableRecords: number;
  missingTimestamps: number; invalidOrder: number; state: string;
}
interface MonitoringSignal {
  key: string; recent?: number | null; prior?: number | null;
  changeRatio?: number | null; unit: string; noteKey: string;
}
interface Monitoring {
  asOfUtc: string; state: string; modelKey: string; modelVersion: string;
  storedRuns: number; individualRuns: number; reconciledPredictions: number;
  individualMaeHours?: number | null; individualMedianErrorHours?: number | null;
  latestCoverage?: number | null; latestMae?: number | null;
  latestBaselineMae?: number | null; latestCandidateMae?: number | null;
  latestTestDays?: number | null; signals: MonitoringSignal[];
  limitations: string[];
}
interface ApiState<T> {
  data: T | null; error: unknown; loading: boolean; refresh: () => void;
}

type Tab = 'overview' | 'volume' | 'demand' | 'individual' | 'workcells'
  | 'delay' | 'scenarios' | 'model';

const TABS: Tab[] = ['overview', 'volume', 'demand', 'individual', 'workcells', 'delay', 'scenarios', 'model'];
const TARGETS = ['completed_operations', 'submitted_cases', 'completed_cases'];
const READINESS_KEYS: Record<string, string> = {
  READY_FOR_EVALUATION: 'forecastReadyForEvaluation',
  READY_WITH_LIMITATIONS: 'forecastReadyWithLimitations',
  INSUFFICIENT_HISTORY: 'forecastInsufficientHistory',
  INCOMPLETE_EVENT_DATA: 'forecastIncompleteEventData',
  NOT_INSTRUMENTED: 'forecastNotInstrumented',
  NOT_SUPPORTED: 'forecastNotSupported',
  MODEL_UNAVAILABLE: 'forecastModelUnavailable',
};
const TARGET_KEYS: Record<string, string> = {
  completed_operations: 'forecastTargetCompletedOps',
  submitted_cases: 'forecastTargetSubmittedCases',
  completed_cases: 'forecastTargetCompletedCases',
  individual_remaining: 'forecastTargetIndividual',
  workcell_completions: 'forecastTargetWorkcell',
  delay_risk: 'forecastTargetDelay',
  capacity: 'forecastTargetCapacity',
};

function dictOf(t: Dict): Record<string, string> { return t as unknown as Record<string, string>; }
function label(t: Dict, key: string): string { return dictOf(t)[key] ?? key; }
function readinessLabel(t: Dict, state: string): string {
  return label(t, READINESS_KEYS[state] ?? 'forecastInsufficientHistory');
}
function targetLabel(t: Dict, key: string): string {
  return label(t, TARGET_KEYS[key] ?? key);
}
function toneFor(state: string): PillTone {
  if (state === 'READY_FOR_EVALUATION') return 'ok';
  if (state === 'READY_WITH_LIMITATIONS' || state === 'INSUFFICIENT_HISTORY'
    || state === 'INCOMPLETE_EVENT_DATA') return 'warn';
  if (state === 'NOT_SUPPORTED' || state === 'MODEL_UNAVAILABLE') return 'err';
  return 'mute';
}
function fmt(value?: number | null, digits = 1): string {
  return value == null ? '—' : value.toFixed(digits).replace(/\.0$/, '');
}
function pct(value?: number | null): string {
  return value == null ? '—' : `${(value * 100).toFixed(1)}%`;
}

export function ProductionForecastingPage() {
  const { orgId } = useParams();
  const { t } = useLang();
  const [params, setParams] = useSearchParams();
  const initial = (params.get('tab') as Tab | null) ?? 'overview';
  const [tab, setTab] = useState<Tab>(TABS.includes(initial) ? initial : 'overview');
  useEffect(() => {
    const next = params.get('tab') as Tab | null;
    if (next && TABS.includes(next) && next !== tab) setTab(next);
  }, [params, tab]);
  const readiness = useApi<ReadinessRow[]>(`/orgs/${orgId}/forecasting/readiness`);
  const permissions = useApi<Permissions>(`/orgs/${orgId}/forecasting/permissions`);
  const models = useApi<ModelInfo[]>(`/orgs/${orgId}/forecasting/models`);
  const coverage = useApi<CoverageRow[]>(`/orgs/${orgId}/forecasting/coverage`);
  const runs = useApi<RunRow[]>(`/orgs/${orgId}/forecasting/runs?take=8`);
  const [forecast, setForecast] = useState<AggregateForecast | null>(null);
  const [target, setTarget] = useState('completed_operations');
  const [horizon, setHorizon] = useState(7);
  const mutation = useMutation();
  const [pageError, setPageError] = useState<unknown>(null);

  function selectTab(next: Tab) {
    setTab(next);
    const p = new URLSearchParams(params);
    p.set('tab', next);
    setParams(p, { replace: true });
  }

  async function generate(targetKey: string, days: number) {
    setPageError(null);
    await mutation.run(async () => {
      const result = await api<AggregateForecast>(`/orgs/${orgId}/forecasting/runs`, {
        method: 'POST',
        body: JSON.stringify({ targetKey, horizonDays: days }),
      });
      setForecast(result);
    }, () => {
      // QA-10: the run list backs "Latest run" on Overview; refresh it (and the
      // observation window) so a new run is visible without a remount.
      runs.refresh();
      readiness.refresh();
    });
  }

  const canProd = permissions.data?.canViewProduction ?? true;
  const canDemand = permissions.data?.canViewDemand ?? true;
  const tabs: { id: Tab; label: string }[] = [
    { id: 'overview', label: t.forecastTabOverview },
    { id: 'volume', label: t.forecastTabVolume },
    { id: 'demand', label: t.forecastTabDemand },
    { id: 'individual', label: t.forecastTabIndividual },
    { id: 'workcells', label: t.forecastTabWorkcells },
    { id: 'delay', label: t.forecastTabDelay },
    { id: 'scenarios', label: t.forecastTabScenarios },
    { id: 'model', label: t.forecastTabModel },
  ];

  return (
    <Page
      title={t.forecasting}
      eyebrow={t.forecastEyebrow}
      description={t.forecastDesc}
      actions={
        <Button onClick={() => void generate('completed_operations', 7)} disabled={mutation.busy || !canProd}>
          {t.forecastGenerate}
        </Button>
      }
    >
      <div className="mb-4 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-xs st-mute">
        <strong>{t.forecastBaselineNotice}</strong> {t.forecastBaselineDetail}
      </div>
      {pageError ? <div className="mb-3"><ErrorBox error={pageError} /></div> : null}
      {mutation.error ? <div className="mb-3"><ErrorBox error={mutation.error} /></div> : null}

      <SegmentedTabs
        ariaLabel={t.forecasting}
        value={tab}
        onChange={selectTab}
        items={tabs.filter((item) => {
          const hidden = (item.id === 'volume' || item.id === 'individual' || item.id === 'workcells') && !canProd
            || item.id === 'demand' && !canDemand
            || item.id === 'delay' && !(canProd && canDemand);
          return !hidden;
        })}
      />

      {tab === 'overview' ? (
        <Overview readiness={readiness} runs={runs} models={models} onOpen={selectTab} />
      ) : null}
      {tab === 'volume' || tab === 'demand' ? (
        <VolumePanel
          mode={tab} target={tab === 'demand' ? 'submitted_cases' : target}
          setTarget={setTarget} horizon={horizon} setHorizon={setHorizon}
          forecast={forecast} generate={generate} busy={mutation.busy}
          readiness={readiness.data ?? []} />
      ) : null}
      {tab === 'individual' ? <IndividualPanel orgId={orgId ?? ''} /> : null}
      {tab === 'workcells' ? <WorkcellsPanel orgId={orgId ?? ''} /> : null}
      {tab === 'delay' ? <DelayPanel orgId={orgId ?? ''} /> : null}
      {tab === 'scenarios' ? <ScenarioPanel orgId={orgId ?? ''} /> : null}
      {tab === 'model' ? (
        <ModelPanel orgId={orgId ?? ''} models={models} coverage={coverage} runs={runs} />
      ) : null}
    </Page>
  );
}

function Overview({ readiness, runs, models, onOpen }: {
  readiness: ApiState<ReadinessRow[]>;
  runs: ApiState<RunRow[]>;
  models: ApiState<ModelInfo[]>;
  onOpen: (tab: Tab) => void;
}) {
  const { t, lang } = useLang();
  const rows = readiness.data ?? [];
  const ready = rows.filter((r) => r.state === 'READY_WITH_LIMITATIONS').length;
  const latest = runs.data?.[0];
  return (
    <div className="flex flex-col gap-4">
      <div className="grid grid-cols-2 gap-2 lg:grid-cols-4">
        <Stat label={t.forecastTargetsAvailable} value={`${ready}/${rows.length}`} tone={ready > 0 ? 'ok' : 'warn'} />
        <Stat label={t.forecastObservationWindow} value={`${Math.max(0, ...rows.map((r) => r.observationDays))} ${t.forecastDays}`} tone="mute" />
        <Stat label={t.forecastModelStatus} value={models.data?.[0]?.isTrainedModel ? t.forecastTrainedModel : t.forecastDeterministicBaseline} tone={models.data?.[0]?.isTrainedModel ? 'ok' : 'warn'} />
        <Stat label={t.forecastLatestRun} value={latest ? formatDateTime(latest.generatedAtUtc, lang) : t.forecastNoRuns} tone="mute" />
      </div>

      <Section title={t.forecastReadinessTitle} hint={t.forecastReadinessHint}>
        {readiness.loading && !readiness.data ? <Skeleton lines={3} /> : readiness.error ? (
          <ErrorBox error={readiness.error} onRetry={readiness.refresh} />
        ) : rows.length === 0 ? <Empty>{t.forecastNoAccess}</Empty> : (
          <div tabIndex={0} className={tableWrap}>
            <table className="w-full min-w-[720px] text-sm">
              <thead><tr className={tableHeadRow}>
                <th className={tableHeadCell}>{t.forecastTarget}</th>
                <th className={tableHeadCell}>{t.forecastReadiness}</th>
                <th className={tableHeadCell}>{t.forecastSamples}</th>
                <th className={tableHeadCell}>{t.forecastObservation}</th>
                <th className={tableHeadCell}>{t.forecastMissing}</th>
                <th className={tableHeadCell}>{t.forecastInvalidOrder}</th>
              </tr></thead>
              <tbody>{rows.map((row) => (
                <tr key={row.targetKey} className="border-b border-[var(--border)] transition-colors hover:bg-[var(--surface-tint)]">
                  <td className="p-2 font-semibold">{targetLabel(t, row.targetKey)}</td>
                  <td className="p-2"><Pill tone={toneFor(row.state)}>{readinessLabel(t, row.state)}</Pill></td>
                  <td className="p-2 tnum">{formatCount(row.sampleSize, lang)}</td>
                  <td className="p-2 tnum">{row.observationDays} {t.forecastDays}</td>
                  <td className="p-2 tnum">{row.missingTimestamps}</td>
                  <td className="p-2 tnum">{row.invalidOrder}</td>
                </tr>
              ))}</tbody>
            </table>
          </div>
        )}
        <p className="mt-2 text-xs st-mute">{t.forecastReadinessNote}</p>
      </Section>

      <div className="grid gap-3 md:grid-cols-2">
        <Section title={t.forecastNextSteps} hint={t.forecastNextStepsHint}>
          <ul className="flex flex-col gap-2 text-sm">
            <li><button type="button" className="inline-flex min-h-[44px] items-center underline" onClick={() => onOpen('volume')}>{t.forecastTabVolume}</button> · {t.forecastNextVolume}</li>
            <li><button type="button" className="inline-flex min-h-[44px] items-center underline" onClick={() => onOpen('individual')}>{t.forecastTabIndividual}</button> · {t.forecastNextIndividual}</li>
            <li><button type="button" className="inline-flex min-h-[44px] items-center underline" onClick={() => onOpen('delay')}>{t.forecastTabDelay}</button> · {t.forecastNextDelay}</li>
            <li><button type="button" className="inline-flex min-h-[44px] items-center underline" onClick={() => onOpen('model')}>{t.forecastTabModel}</button> · {t.forecastNextModel}</li>
          </ul>
        </Section>
        <Section title={t.forecastLimitations} hint={t.forecastLimitationsHint}>
          <ul className="list-disc ps-4 text-xs st-mute">
            {[t.forecastLimitNoMl, t.forecastLimitNoCapacity, t.forecastLimitNoCalendar,
              t.forecastLimitEmpirical, t.forecastLimitNoSla].map((x) => <li key={x}>{x}</li>)}
          </ul>
        </Section>
      </div>
    </div>
  );
}

function VolumePanel({ mode, target, setTarget, horizon, setHorizon, forecast, generate, busy, readiness }: {
  mode: 'volume' | 'demand'; target: string; setTarget: (v: string) => void;
  horizon: number; setHorizon: (v: number) => void;
  forecast: AggregateForecast | null; generate: (target: string, days: number) => Promise<void>;
  busy: boolean; readiness: ReadinessRow[];
}) {
  const { t } = useLang();
  const activeTarget = mode === 'demand' ? 'submitted_cases' : target;
  const readinessRow = readiness.find((r) => r.targetKey === activeTarget);
  return (
    <div className="flex flex-col gap-4">
      <Section title={mode === 'demand' ? t.forecastDemandTitle : t.forecastVolumeTitle}
        hint={mode === 'demand' ? t.forecastDemandDesc : t.forecastVolumeDesc}
        action={<div className="flex flex-wrap items-center gap-2">
          <div className="flex flex-wrap items-center gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1.5 shadow-[var(--shadow-1)]">
            {mode === 'volume' ? (
              <label className="inline-flex items-center gap-2 rounded-[var(--r-sm)] px-1.5 py-0.5">
                <span className="shrink-0 text-xs font-semibold st-mute">{t.forecastTarget}</span>
                <Select value={target} onChange={(e) => { setTarget(e.target.value); }}
                  className="!min-h-[36px] max-[1279px]:!min-h-[44px] !w-auto !border-0 !bg-transparent !px-1 !py-0 !shadow-none text-sm font-semibold">
                  {TARGETS.map((x) => <option key={x} value={x}>{targetLabel(t, x)}</option>)}
                </Select>
              </label>
            ) : null}
            <label className="inline-flex items-center gap-2 rounded-[var(--r-sm)] px-1.5 py-0.5">
              <span className="shrink-0 text-xs font-semibold st-mute">{t.forecastHorizon}</span>
              <Select value={String(horizon)} onChange={(e) => setHorizon(Number(e.target.value))}
                className="!min-h-[36px] max-[1279px]:!min-h-[44px] !w-auto !border-0 !bg-transparent !px-1 !py-0 !shadow-none text-sm font-semibold">
                {[7, 14, 30].map((d) => <option key={d} value={d}>{d} {t.forecastDays}</option>)}
              </Select>
            </label>
          </div>
          <Button onClick={() => void generate(activeTarget, horizon)} disabled={busy}>{t.forecastGenerate}</Button>
        </div>}>
        {readinessRow ? <p className="mb-2 text-xs st-mute">{t.forecastReadiness}: <Pill tone={toneFor(readinessRow.state)}>{readinessLabel(t, readinessRow.state)}</Pill></p> : null}
        {!forecast || forecast.targetKey !== activeTarget || forecast.horizonDays !== horizon ? (
          <Empty>{t.forecastGenerateHint}</Empty>
        ) : (
          <ForecastResult forecast={forecast} />
        )}
      </Section>
      {mode === 'demand' ? (
        <Section title={t.forecastDemandBoundary} hint={t.forecastDemandBoundaryHint}>
          <ul className="list-disc ps-4 text-xs st-mute">
            <li>{t.forecastDemandBoundary1}</li>
            <li>{t.forecastDemandBoundary2}</li>
            <li>{t.forecastDemandBoundary3}</li>
          </ul>
        </Section>
      ) : null}
    </div>
  );
}

function ForecastResult({ forecast }: { forecast: AggregateForecast }) {
  const { t, lang } = useLang();
  if (forecast.forecast.length === 0) {
    return (
      <div className="flex flex-col gap-2">
        <div className="flex flex-wrap gap-1.5">
          <Pill tone={toneFor(forecast.readiness)}>{readinessLabel(t, forecast.readiness)}</Pill>
          <Pill tone="mute">{forecast.modelVersion}</Pill>
        </div>
        <Empty>{t.forecastNoReliableForecast}</Empty>
        <ul className="list-disc ps-4 text-xs st-mute">
          {forecast.limitations.map((x) => <li key={x}>{limitation(t, x)}</li>)}
        </ul>
      </div>
    );
  }
  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-wrap gap-1.5">
        <Pill tone={toneFor(forecast.readiness)}>{readinessLabel(t, forecast.readiness)}</Pill>
        <Pill tone="mute">{forecast.modelVersion}</Pill>
        <Pill tone="info">{forecast.horizonDays} {t.forecastDays}</Pill>
        <Pill tone="mute">{forecast.unit}</Pill>
      </div>
      <ForecastChart forecast={forecast} />
      {forecast.forecast.every((p) => (p.lower ?? p.point) === (p.upper ?? p.point)) ? (
        <p className="text-xs st-mute">{t.forecastNoObservedVariation}</p>
      ) : null}
      <div className="grid grid-cols-2 gap-2 md:grid-cols-4">
        <Stat label={t.forecastForecastTotal} value={fmt(forecast.forecast.reduce((a, p) => a + p.point, 0))} />
        <Stat label={t.forecastRange} value={`${fmt(forecast.forecast.reduce((a, p) => a + (p.lower ?? p.point), 0))}–${fmt(forecast.forecast.reduce((a, p) => a + (p.upper ?? p.point), 0))}`} />
        <Stat label={t.forecastMae} value={fmt(forecast.metrics?.mae)} />
        <Stat label={t.forecastCoverage} value={pct(forecast.metrics?.intervalCoverage)} />
      </div>
      {forecast.metrics ? (
        <div className="grid gap-2 text-xs md:grid-cols-3">
          <Fact label={t.forecastWape} value={pct(forecast.metrics.wape)} />
          <Fact label={t.forecastBaselineMae} value={fmt(forecast.metrics.baselineMae)} />
          <Fact label={t.forecastCandidateMae} value={fmt(forecast.metrics.candidateMae)} />
          <Fact label={t.forecastTestDays} value={String(forecast.metrics.testDays)} />
        </div>
      ) : null}
      <div tabIndex={0} className={tableWrap}>
        <table className="w-full min-w-[520px] text-sm">
          <thead><tr className={tableHeadRow}>
            <th className={tableHeadCell}>{t.forecastPeriod}</th>
            <th className={tableHeadCell}>{t.forecastPoint}</th>
            <th className={tableHeadCell}>{t.forecastLower}</th>
            <th className={tableHeadCell}>{t.forecastUpper}</th>
          </tr></thead>
          <tbody>{forecast.forecast.map((p) => (
            <tr key={p.periodDate} className="border-b border-[var(--border)] transition-colors hover:bg-[var(--surface-tint)]">
              <td className="p-1.5">{formatDate(`${p.periodDate}T12:00:00Z`, lang)}</td>
              <td className="p-1.5 tnum">{fmt(p.point)}</td>
              <td className="p-1.5 tnum">{fmt(p.lower)}</td>
              <td className="p-1.5 tnum">{fmt(p.upper)}</td>
            </tr>
          ))}</tbody>
        </table>
      </div>
      <p className="text-xs st-mute">{t.forecastMethod}: <span className="tnum">{forecast.method}</span> · {t.forecastGeneratedAt}: <span className="tnum">{formatDateTime(forecast.generatedAtUtc, lang)}</span> · {t.forecastSamples}: {forecast.sampleSize} · {t.forecastObservation}: {forecast.observationDays} {t.forecastDays}</p>
      <ul className="list-disc ps-4 text-xs st-mute">
        {forecast.limitations.map((x) => <li key={x}>{limitation(t, x)}</li>)}
      </ul>
    </div>
  );
}

function Chart({ forecast }: { forecast: AggregateForecast }) {
  const { t, lang } = useLang();
  const width = 760, height = 270;
  const pad = { top: 18, right: 18, bottom: 34, left: 46 };
  const history = forecast.history;
  const future = forecast.forecast;
  const all = [...history.map((h) => h.value), ...future.map((f) => f.upper ?? f.point)];
  const max = Math.max(1, ...all) * 1.08;
  const total = history.length + future.length;
  const plotWidth = width - pad.left - pad.right;
  const x = (i: number) => pad.left + (i / Math.max(1, total - 1)) * plotWidth;
  const y = (v: number) => height - pad.bottom - (v / max) * (height - pad.top - pad.bottom);
  const barWidth = Math.max(4, Math.min(18, (plotWidth / Math.max(1, total)) * 0.55));
  const band = future.map((p, i) => `${x(history.length + i)},${y(p.upper ?? p.point)}`)
    .concat([...future].reverse().map((p, i) =>
      `${x(history.length + future.length - 1 - i)},${y(p.lower ?? p.point)}`)).join(' ');
  const ticks = [0, 0.25, 0.5, 0.75, 1];
  const splitX = history.length > 0 ? x(history.length - 0.5) : pad.left;
  return (
    <div dir="ltr" className="w-full overflow-x-auto">
      <svg
        viewBox={`0 0 ${width} ${height}`}
        role="img"
        aria-label={`${t.forecastChartLabel} · ${t.forecastLegendActual}: ${history.length} · ${t.forecastLegendForecast}: ${future.length}`}
        className="h-auto w-full min-w-[560px]"
      >
        <defs>
          <linearGradient id="forecast-actual" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor="var(--accent)" stopOpacity="0.95" />
            <stop offset="100%" stopColor="var(--accent)" stopOpacity="0.45" />
          </linearGradient>
        </defs>
        {ticks.map((f) => (
          <g key={f}>
            <line
              x1={pad.left} x2={width - pad.right} y1={y(max * f)} y2={y(max * f)}
              stroke="var(--border)" strokeWidth={1} opacity={f === 0 ? 0.9 : 0.55}
            />
            <text x={pad.left - 8} y={y(max * f) + 3.5} textAnchor="end" fontSize="10" fill="var(--ink-3)" className="tnum">{fmt(max * f)}</text>
          </g>
        ))}
        {history.length > 0 && future.length > 0 ? (
          <g>
            <line x1={splitX} x2={splitX} y1={pad.top} y2={height - pad.bottom}
              stroke="var(--border-strong)" strokeWidth={1} strokeDasharray="4 4" opacity="0.8" />
            <text x={splitX} y={pad.top - 4} textAnchor="middle" fontSize="10" fill="var(--ink-3)">{t.forecastToday}</text>
          </g>
        ) : null}
        {history.map((p, i) => {
          const top = y(p.value);
          const barHeight = Math.max(0, height - pad.bottom - top);
          return (
            <rect
              key={p.periodDate}
              x={x(i) - barWidth / 2} width={barWidth} y={top} height={barHeight}
              rx={Math.min(4, barWidth / 2)} ry={Math.min(4, barWidth / 2)}
              fill="url(#forecast-actual)"
            >
              <title>{`${formatDate(`${p.periodDate}T12:00:00Z`, lang)} · ${fmt(p.value)} ${p.unit}`}</title>
            </rect>
          );
        })}
        {future.length > 0 ? (
          <>
            <polygon points={band} fill="var(--warn)" opacity="0.14" />
            <polyline fill="none" stroke="var(--warn)" strokeWidth={2.5} strokeLinecap="round" strokeLinejoin="round"
              points={future.map((p, i) => `${x(history.length + i)},${y(p.point)}`).join(' ')} />
            {future.map((p, i) => (
              <g key={p.periodDate}>
                <circle cx={x(history.length + i)} cy={y(p.point)} r={6.5} fill="var(--warn)" opacity="0.14" />
                <circle cx={x(history.length + i)} cy={y(p.point)} r={3.2}
                  fill="var(--surface)" stroke="var(--warn)" strokeWidth={2}>
                  <title>{`${formatDate(`${p.periodDate}T12:00:00Z`, lang)} · ${fmt(p.point)} ${p.unit}${p.lower != null && p.upper != null ? ` (${fmt(p.lower)}–${fmt(p.upper)})` : ''}`}</title>
                </circle>
              </g>
            ))}
          </>
        ) : null}
        <text x={pad.left} y={height - 10} fontSize="10" fill="var(--ink-3)">{history[0]?.periodDate ? formatDate(`${history[0].periodDate}T12:00:00Z`, lang) : ''}</text>
        <text x={width - pad.right} y={height - 10} fontSize="10" fill="var(--ink-3)" textAnchor="end">{future.at(-1)?.periodDate ? formatDate(`${future.at(-1)!.periodDate}T12:00:00Z`, lang) : ''}</text>
      </svg>
      <div className="mt-2 flex flex-wrap items-center gap-1.5">
        <LegendChip swatch={<span className="inline-block h-2.5 w-2.5 rounded-[2px] bg-[var(--accent)]" />}>{t.forecastLegendActual}</LegendChip>
        <LegendChip swatch={<span className="inline-block h-2.5 w-2.5 rounded-[2px] border border-[var(--warn)] bg-[var(--warn)]/25" />}>{t.forecastLegendForecast}</LegendChip>
        <LegendChip swatch={<span className="inline-block h-2.5 w-2.5 rounded-[2px] bg-[var(--warn)]/20" />}>{t.forecastLegendRange}</LegendChip>
      </div>
    </div>
  );
}

function LegendChip({ swatch, children }: { swatch: ReactNode; children: ReactNode }) {
  return (
    <span className="inline-flex items-center gap-1.5 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1 text-xs st-mute">
      <span aria-hidden className="flex w-4 items-center justify-center">{swatch}</span>
      {children}
    </span>
  );
}

function ForecastChart({ forecast }: { forecast: AggregateForecast }) {
  return <Chart forecast={forecast} />;
}

function IndividualPanel({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const candidates = useApi<Candidate[]>(`/orgs/${orgId}/forecasting/candidates`);
  const [selected, setSelected] = useState<string>('');
  const [estimate, setEstimate] = useState<IndividualForecast | null>(null);
  const [history, setHistory] = useState<IndividualHistory[] | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const rows = candidates.data ?? [];

  async function run(taskId: string) {
    setBusy(true); setError(null); setEstimate(null); setHistory(null);
    try {
      const result = await api<IndividualForecast>(
        `/orgs/${orgId}/forecasting/individual/${taskId}`, { method: 'POST', body: '{}' });
      setEstimate(result);
      setHistory(await api<IndividualHistory[]>(
        `/orgs/${orgId}/forecasting/individual/${taskId}/history`));
    } catch (err) { setError(err); }
    finally { setBusy(false); }
  }

  return (
    <Section title={t.forecastIndividualTitle} hint={t.forecastIndividualDesc}>
      {candidates.loading && !candidates.data ? <Skeleton lines={3} /> : candidates.error ? (
        <ErrorBox error={candidates.error} onRetry={candidates.refresh} />
      ) : rows.length === 0 ? <Empty>{t.forecastNoCandidates}</Empty> : (
        <div className="grid gap-3 lg:grid-cols-2">
          <div className="flex max-h-[560px] flex-col gap-2 overflow-y-auto pe-1">
            {rows.map((row) => (
              <div key={row.taskId} data-testid={`candidate-${row.taskId}`}
                className={`rounded-[var(--r-md)] border p-2.5 ${selected === row.taskId
                  ? 'border-[var(--accent)] bg-[var(--surface-tint)]' : 'border-[var(--border)]'}`}>
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0">
                    <p className="font-semibold">{row.title}</p>
                    <p className="text-xs st-faint">{row.caseNumber ?? '—'} · {row.kind} · {row.workcells.join(' · ') || '—'}</p>
                  </div>
                  <Pill tone={row.status === 'Blocked' ? 'err' : row.status === 'InProgress' ? 'info' : 'mute'}>{row.status}</Pill>
                </div>
                <div className="mt-1.5 flex flex-wrap items-center justify-between gap-2 text-xs">
                  <span>{row.priority} · {t.forecastDueDate}: <span className="tnum">{row.dueDate ?? '—'}</span></span>
                  <SecondaryButton onClick={() => { setSelected(row.taskId); void run(row.taskId); }} disabled={busy}>
                    {t.forecastEstimate}
                  </SecondaryButton>
                </div>
              </div>
            ))}
          </div>
          <div>
            {error ? <ErrorBox error={error} onRetry={selected ? () => void run(selected) : undefined} /> : null}
            {estimate ? <IndividualResult value={estimate} history={history ?? []} /> : (
              <Empty>{t.forecastSelectTask}</Empty>
            )}
          </div>
        </div>
      )}
    </Section>
  );
}

function IndividualResult({ value, history }: { value: IndividualForecast; history: IndividualHistory[] }) {
  const { t, lang } = useLang();
  const known = value.remainingPointHours != null;
  const at = (hours?: number | null): string | null => hours == null ? null
    : new Date(new Date(value.asOfUtc).getTime() + hours * 3_600_000).toISOString();
  const lowerAt = at(value.remainingLowerHours);
  const upperAt = at(value.remainingUpperHours);
  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-wrap gap-1.5">
        <Pill tone={toneFor(value.readiness)}>{readinessLabel(t, value.readiness)}</Pill>
        <Pill tone="mute">{value.status}</Pill>
        <Pill tone="info">{value.sampleSize} {t.forecastComparable}</Pill>
      </div>
      <h3 className="font-display text-lg font-bold">{value.title}</h3>
      <p className="text-xs st-mute">{value.caseNumber ?? '—'} · {value.priority} · {value.kind}</p>
      {known ? (
        <div className="grid grid-cols-2 gap-2">
          <Stat label={t.forecastRemaining} value={`${fmt(value.remainingPointHours)} ${t.forecastHours}`} />
          <Stat label={t.forecastRange} value={`${fmt(value.remainingLowerHours)}–${fmt(value.remainingUpperHours)} ${t.forecastHours}`} />
          <Stat label={t.forecastElapsed} value={`${fmt(value.elapsedHours)} ${t.forecastHours}`} />
          <Stat label={t.forecastCompletionWindow} value={lowerAt && upperAt
            ? `${formatDateTime(lowerAt, lang)} → ${formatDateTime(upperAt, lang)}` : '—'} />
        </div>
      ) : (
        <div className="rounded-[var(--r-md)] border border-[var(--warn)] p-3 text-sm">
          {t.forecastNoEstimate} {value.blockedReason ? `· ${value.blockedReason}` : ''}
        </div>
      )}
      {known && value.remainingLowerHours === value.remainingUpperHours ? (
        <p className="text-xs st-mute">{t.forecastNoObservedVariation}</p>
      ) : null}
      <div className="grid gap-2 text-xs sm:grid-cols-2">
        <Fact label={t.forecastCohort} value={value.cohortKey} />
        <Fact label={t.forecastMethod} value={value.method} />
        <Fact label={t.forecastDueDate} value={value.dueDate ?? t.forecastNoDueDate} />
        <Fact label={t.forecastProjectedDue} value={value.projectedBeyondDueDate == null ? '—'
          : value.projectedBeyondDueDate ? t.forecastBeyondDue : t.forecastWithinDue} />
      </div>
      <Timeline value={value} />
      <div>
        <h4 className="mb-1 text-sm font-semibold">{t.forecastHistory}</h4>
        {history.length === 0 ? <Empty>{t.forecastHistoryEmpty}</Empty> : (
          <ul className="flex flex-col gap-1 text-xs">
            {history.map((h) => (
              <li key={h.runId} className="rounded-[var(--r-sm)] border border-[var(--border)] p-2">
                <strong>{h.sourceChangedSinceRun ? t.forecastSourceChanged : t.forecastPreviousSnapshot}</strong>
                {' · '}<span className="tnum">{formatDateTime(h.generatedAtUtc, lang)}</span> · {fmt(h.pointHours)} {t.forecastHours}
                {h.sourceChangedSinceRun
                  ? <> · {t.forecastCurrentStatus}: {h.currentStatus ?? '—'}{h.sourceChangedAtUtc
                    ? ` · ${formatDateTime(h.sourceChangedAtUtc, lang)}` : ''}</>
                  : null}
                {h.actualRemainingHours != null ? <> · {t.forecastActualRemaining}: {fmt(h.actualRemainingHours)} {t.forecastHours} · {t.forecastError}: {fmt(h.absoluteErrorHours)} h</> : null}
              </li>
            ))}
          </ul>
        )}
      </div>
      <ul className="list-disc ps-4 text-xs st-mute">
        {value.limitations.map((x) => <li key={x}>{limitation(t, x)}</li>)}
      </ul>
    </div>
  );
}

function Timeline({ value }: { value: IndividualForecast }) {
  const { t, lang } = useLang();
  const at = (hours?: number | null): string | null => hours == null ? null
    : new Date(new Date(value.asOfUtc).getTime() + hours * 3_600_000).toISOString();
  const lowerAt = at(value.remainingLowerHours);
  const upperAt = at(value.remainingUpperHours);
  const points = [
    { label: t.forecastCreated, at: value.asOfUtc },
    ...(lowerAt ? [{ label: t.forecastLower, at: lowerAt }] : []),
    ...(upperAt ? [{ label: t.forecastUpper, at: upperAt }] : []),
  ];
  return (
    <div className="rounded-[var(--r-md)] border border-[var(--border)] p-2">
      <div className="flex flex-wrap items-center gap-2 text-xs">
        {points.map((p) => (
          <span key={`${p.label}-${p.at}`} className="rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-2 py-1">
            <strong>{p.label}</strong> · {formatDateTime(p.at, lang)}
          </span>
        ))}
      </div>
      {value.dueDate ? <p className="mt-1 text-xs st-mute">{t.forecastDueDate}: <span className="tnum">{value.dueDate}</span></p> : null}
    </div>
  );
}

function WorkcellsPanel({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const rows = useApi<WorkcellForecast[]>(`/orgs/${orgId}/forecasting/workcells`);
  return (
    <Section title={t.forecastWorkcellTitle} hint={t.forecastWorkcellDesc}>
      {rows.loading && !rows.data ? <Skeleton lines={3} /> : rows.error ? (
        <ErrorBox error={rows.error} onRetry={rows.refresh} />
      ) : !rows.data || rows.data.length === 0 ? <Empty>{t.forecastWorkcellNone}</Empty> : (
        <div className="grid gap-3 md:grid-cols-2">
          {rows.data.map((row) => (
            <div key={row.workcellId} className="rounded-[var(--r-md)] border border-[var(--border)] p-3">
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div><h3 className="font-semibold">{row.name}</h3><p className="text-xs st-faint">{row.category ?? '—'}</p></div>
                <Pill tone={toneFor(row.readiness)}>{readinessLabel(t, row.readiness)}</Pill>
              </div>
              <div className="mt-2 grid grid-cols-3 gap-1 text-xs">
                <Fact label={t.forecastActiveOps} value={String(row.activeOperations)} />
                <Fact label={t.forecastActiveTasks} value={String(row.activeTasks)} />
                <Fact label={t.forecastCompleted28} value={String(row.completedLast28Days)} />
              </div>
              {row.forecast.length > 0 ? (
                <div className="mt-2 flex items-end gap-1" dir="ltr">
                  {row.forecast.map((p) => {
                    const max = Math.max(1, ...row.forecast.map((x) => x.upper ?? x.point));
                    return <div key={p.periodDate} className="flex-1" role="img" aria-label={`${p.periodDate}: ${fmt(p.point)}`}>
                      <div className="rounded-t-[3px] bg-[var(--accent)] transition-opacity hover:opacity-80" title={`${p.periodDate}: ${fmt(p.point)}`} style={{ height: `${Math.max(3, (p.point / max) * 60)}px` }} />
                      <span className="block text-center text-[0.6rem] st-faint">{p.periodDate.slice(5)}</span>
                    </div>;
                  })}
                </div>
              ) : <p className="mt-2 text-xs st-mute">{t.forecastUseUnavailable}</p>}
              <p className="mt-2 text-xs st-mute">{t.forecastCapacityUnavailable}: {limitation(t, row.capacityReason)}</p>
            </div>
          ))}
        </div>
      )}
      <p className="mt-2 text-xs st-mute">{t.forecastWorkcellBoundary}</p>
    </Section>
  );
}

function DelayPanel({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const data = useApi<DelaySummary>(`/orgs/${orgId}/forecasting/delay-risk`);
  const summary = data.data;
  return (
    <div className="flex flex-col gap-4">
      <Section title={t.forecastDelayTitle} hint={t.forecastDelayDesc}>
        {data.loading && !summary ? <Skeleton lines={3} /> : data.error ? (
          <ErrorBox error={data.error} onRetry={data.refresh} />
        ) : !summary ? <Empty>{t.forecastUseUnavailable}</Empty> : (
          <>
            <div className="mb-3 grid grid-cols-2 gap-2 md:grid-cols-4">
              <Stat label={t.forecastDueTasks} value={String(summary.tasksWithDueDate)} />
              <Stat label={t.forecastEvaluated} value={String(summary.evaluated)} />
              <Stat label={t.forecastOverdueNow} value={String(summary.overdueNow)} tone={summary.overdueNow > 0 ? 'warn' : undefined} />
              <Stat label={t.forecastProjectedBeyond} value={String(summary.projectedBeyondDueDate)} tone={summary.projectedBeyondDueDate > 0 ? 'warn' : undefined} />
            </div>
            <p className="mb-2 text-xs st-mute">
              {t.forecastHistoricalMissRate}: <span className="tnum">{pct(summary.historicalMissRate)}</span>
              {' '}({summary.comparableMisses}/{summary.comparableCompletedSamples}) · {t.forecastNoCalibrated}
            </p>
            {summary.rows.length === 0 ? <Empty>{t.forecastNoDueRisk}</Empty> : (
              <div tabIndex={0} className={tableWrap}>
                <table className="w-full min-w-[760px] text-sm">
                  <thead><tr className={tableHeadRow}>
                    <th className={tableHeadCell}>{t.forecastTask}</th>
                    <th className={tableHeadCell}>{t.forecastStatus}</th>
                    <th className={tableHeadCell}>{t.forecastDueDate}</th>
                    <th className={tableHeadCell}>{t.forecastProjectedCompletion}</th>
                    <th className={tableHeadCell}>{t.forecastReadiness}</th>
                    <th className={tableHeadCell}>{t.forecastHistoricalRate}</th>
                  </tr></thead>
                  <tbody>{summary.rows.map((row) => (
                    <tr key={row.taskId} className="border-b border-[var(--border)] transition-colors hover:bg-[var(--surface-tint)]">
                      <td className="p-1.5"><span className="font-semibold">{row.title}</span><span className="block text-xs st-faint">{row.caseNumber ?? '—'}</span></td>
                      <td className="p-1.5"><Pill tone={row.status === 'Blocked' ? 'err' : 'mute'}>{row.status}</Pill></td>
                      <td className="p-1.5 tnum">{row.dueDate}{row.overdueNow ? ` · ${t.forecastOverdueNow}` : ''}</td>
                      <td className="p-1.5 tnum">{row.projectedCompletionDate ?? '—'}</td>
                      <td className="p-1.5"><Pill tone={toneFor(row.readiness)}>{readinessLabel(t, row.readiness)}</Pill></td>
                      <td className="p-1.5 tnum">{pct(row.historicalMissRate)} ({row.comparableMisses}/{row.comparableCompletedSamples})</td>
                    </tr>
                  ))}</tbody>
                </table>
              </div>
            )}
            <ul className="mt-2 list-disc ps-4 text-xs st-mute">
              {summary.limitations.map((x) => <li key={x}>{limitation(t, x)}</li>)}
            </ul>
          </>
        )}
      </Section>
    </div>
  );
}

function ScenarioPanel({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const saved = useApi<ScenarioRow[]>(`/orgs/${orgId}/forecasting/scenarios`);
  const [added, setAdded] = useState(0);
  const [multiplier, setMultiplier] = useState(1);
  const [horizon, setHorizon] = useState(14);
  const [reduce, setReduce] = useState(0);
  const [name, setName] = useState('');
  const [result, setResult] = useState<ScenarioResult | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [savedMessage, setSavedMessage] = useState('');
  const inputs: ScenarioInputs = {
    additionalDailyOperations: added, durationMultiplier: multiplier,
    horizonDays: horizon, reduceBacklogPercent: reduce,
  };

  async function run(event?: FormEvent) {
    event?.preventDefault();
    setBusy(true); setError(null); setSavedMessage('');
    try {
      setResult(await api<ScenarioResult>(`/orgs/${orgId}/forecasting/scenarios/run`, {
        method: 'POST', body: JSON.stringify(inputs),
      }));
    } catch (err) { setError(err); }
    finally { setBusy(false); }
  }

  async function save() {
    setBusy(true); setError(null);
    try {
      await api(`/orgs/${orgId}/forecasting/scenarios`, {
        method: 'POST', body: JSON.stringify({ name, inputs }),
      });
      setSavedMessage(t.forecastScenarioSaved);
      setName('');
      saved.refresh();
    } catch (err) { setError(err); }
    finally { setBusy(false); }
  }

  return (
    <div className="flex flex-col gap-4">
      <Section title={t.forecastScenarioTitle} hint={t.forecastScenarioDesc}>
        <form onSubmit={(e) => void run(e)} className="grid gap-3 md:grid-cols-2 xl:grid-cols-5">
          <Field label={t.forecastScenarioAdded}>
            <TextInput type="number" min={0} max={100} step={1} value={added}
              onChange={(e) => setAdded(Number(e.target.value))} />
          </Field>
          <Field label={t.forecastScenarioMultiplier}>
            <TextInput type="number" min={0.5} max={2} step={0.05} value={multiplier}
              onChange={(e) => setMultiplier(Number(e.target.value))} />
          </Field>
          <Field label={t.forecastScenarioReduceBacklog}>
            <TextInput type="number" min={0} max={100} step={1} value={reduce}
              onChange={(e) => setReduce(Number(e.target.value))} />
          </Field>
          <Field label={t.forecastHorizon}>
            <Select value={String(horizon)} onChange={(e) => setHorizon(Number(e.target.value))}>
              {[7, 14, 30].map((d) => <option key={d} value={d}>{d} {t.forecastDays}</option>)}
            </Select>
          </Field>
          <div className="flex items-end"><Button type="submit" disabled={busy}>{t.forecastScenarioRun}</Button></div>
        </form>
        {error ? <div className="mt-2"><ErrorBox error={error} /></div> : null}
        {result ? <ScenarioResultView result={result} /> : null}
        {result && result.points.length > 0 ? (
          <div className="mt-3 flex flex-wrap items-end gap-2">
            <Field label={t.forecastScenarioName}>
              <TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={120} />
            </Field>
            <SecondaryButton onClick={() => void save()} disabled={busy || name.trim().length < 2}>
              {t.forecastScenarioSave}
            </SecondaryButton>
            {savedMessage ? <span className="text-xs st-mute">{savedMessage}</span> : null}
          </div>
        ) : null}
        <p className="mt-2 text-xs st-mute">{t.forecastScenarioIsolation}</p>
      </Section>

      <Section title={t.forecastScenarioSavedTitle} hint={t.forecastSavedScenariosHint}>
        {saved.loading && !saved.data ? <Skeleton lines={2} /> : saved.error ? (
          <ErrorBox error={saved.error} onRetry={saved.refresh} />
        ) : !saved.data || saved.data.length === 0 ? <Empty>{t.forecastScenarioNone}</Empty> : (
          <ul className="flex flex-col gap-2">
            {saved.data.map((row) => (
              <li key={row.scenarioId} className="rounded-[var(--r-md)] border border-[var(--border)] p-2 text-sm">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <strong>{row.name}</strong>
                  <span className="text-xs st-faint">{formatDateTime(row.createdAtUtc, lang)} · {row.modelVersion}</span>
                </div>
                <p className="mt-1 text-xs st-mute">
                  {t.forecastScenarioAdded}: {fmt(row.inputs.additionalDailyOperations)} · {t.forecastScenarioMultiplier}: {fmt(row.inputs.durationMultiplier, 2)} · {t.forecastHorizon}: {row.inputs.horizonDays}
                </p>
              </li>
            ))}
          </ul>
        )}
      </Section>
    </div>
  );
}

function ScenarioResultView({ result }: { result: ScenarioResult }) {
  const { t } = useLang();
  const max = Math.max(1, ...result.points.flatMap((p) => [p.baselineBacklog, p.scenarioBacklog]));
  return (
    <div className="mt-3 flex flex-col gap-2">
      <div className="grid grid-cols-2 gap-2 md:grid-cols-4">
        <Stat label={t.forecastScenarioBaselineCompletions} value={fmt(result.baselineTotalCompletions)} />
        <Stat label={t.forecastScenarioScenarioCompletions} value={fmt(result.scenarioTotalCompletions)} />
        <Stat label={t.forecastScenarioDelta} value={fmt(result.deltaCompletions)} />
        <Stat label={t.forecastScenarioEndingBacklog} value={fmt(result.scenarioEndingBacklog)} />
      </div>
      <div dir="ltr" className="rounded-[var(--r-md)] border border-[var(--border)] p-2">
        {result.points.map((p) => (
          <div key={p.dayIndex} className="mb-1 grid grid-cols-[44px_1fr_1fr] items-center gap-2 text-xs">
            <span className="tnum st-faint">{p.periodDate.slice(5)}</span>
            <span className="flex items-center gap-1">
              <span className="h-2 rounded-full bg-[var(--accent)]" title={`${fmt(p.baselineBacklog)}`} style={{ width: `${Math.max(2, (p.baselineBacklog / max) * 100)}%` }} />
              <span className="tnum">{fmt(p.baselineBacklog)}</span>
            </span>
            <span className="flex items-center gap-1">
              <span className="h-2 rounded-full bg-[var(--warn)]" title={`${fmt(p.scenarioBacklog)}`} style={{ width: `${Math.max(2, (p.scenarioBacklog / max) * 100)}%` }} />
              <span className="tnum">{fmt(p.scenarioBacklog)}</span>
            </span>
          </div>
        ))}
      </div>
      <p className="text-xs st-mute">{t.forecastScenarioLegend}</p>
      <ul className="list-disc ps-4 text-xs st-mute">
        {result.limitations.map((x) => <li key={x}>{limitation(t, x)}</li>)}
      </ul>
    </div>
  );
}

function ModelPanel({ orgId, models, coverage, runs }: {
  orgId: string;
  models: ApiState<ModelInfo[]>;
  coverage: ApiState<CoverageRow[]>;
  runs: ApiState<RunRow[]>;
}) {
  const { t, lang } = useLang();
  const monitoring = useApi<Monitoring>(`/orgs/${orgId}/forecasting/monitoring`);
  const monitorLabel = (key: string): string => {
    if (key === 'completed_operations') return t.forecastTargetCompletedOps;
    if (key === 'submitted_cases') return t.forecastTargetSubmittedCases;
    if (key === 'completed_cases') return t.forecastTargetCompletedCases;
    if (key === 'rework_share') return t.forecastMonitorReworkShare;
    if (key === 'equipment_linked_operations') return t.forecastMonitorEquipmentShare;
    return key;
  };
  const monitorValue = (signal: MonitoringSignal, value?: number | null): string =>
    value == null ? '—' : signal.unit === 'share' ? pct(value) : fmt(value);
  return (
    <div className="flex flex-col gap-4">
      <Section title={t.forecastModelTitle} hint={t.forecastModelDesc}>
        {models.loading && !models.data ? <Skeleton lines={3} /> : models.error ? (
          <ErrorBox error={models.error} onRetry={models.refresh} />
        ) : (
          <div className="grid gap-3 md:grid-cols-2">
            {(models.data ?? []).map((model) => (
              <div key={model.modelKey} className="rounded-[var(--r-md)] border border-[var(--border)] p-3">
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <div><h3 className="font-semibold">{model.modelKey}</h3><p className="text-xs st-faint">{model.modelVersion}</p></div>
                  <Pill tone={model.isTrainedModel ? 'ok' : 'warn'}>
                    {model.isTrainedModel ? t.forecastTrainedModel : t.forecastDeterministicBaseline}
                  </Pill>
                </div>
                <p className="mt-1 text-sm">{model.algorithm}</p>
                <p className="mt-1 text-xs st-faint">{model.targetKeys.map((x) => targetLabel(t, x)).join(' · ')}</p>
              </div>
            ))}
          </div>
        )}
        <p className="mt-2 text-xs st-mute">{t.forecastModelTruth}</p>
      </Section>

      <Section title={t.forecastMonitorTitle} hint={t.forecastMonitorHint}>
        {monitoring.loading && !monitoring.data ? <Skeleton lines={3} /> : monitoring.error ? (
          <ErrorBox error={monitoring.error} onRetry={monitoring.refresh} />
        ) : !monitoring.data ? <Empty>{t.forecastMonitorEmpty}</Empty> : (
          <>
            <div className="mb-3 grid grid-cols-2 gap-2 md:grid-cols-4">
              <Stat label={t.forecastMonitorState} value={monitoring.data.state === 'NO_PREDICTIONS_YET'
                ? t.forecastMonitorNoPredictions : t.forecastMonitorActive} />
              <Stat label={t.forecastMonitorRuns} value={String(monitoring.data.storedRuns)} />
              <Stat label={t.forecastMonitorReconciled} value={String(monitoring.data.reconciledPredictions)} />
              <Stat label={t.forecastMonitorIndividualMae} value={fmt(monitoring.data.individualMaeHours)} />
            </div>
            <div className="mb-3 grid grid-cols-2 gap-2 md:grid-cols-4">
              <Stat label={t.forecastMae} value={fmt(monitoring.data.latestMae)} />
              <Stat label={t.forecastBaselineMae} value={fmt(monitoring.data.latestBaselineMae)} />
              <Stat label={t.forecastCandidateMae} value={fmt(monitoring.data.latestCandidateMae)} />
              <Stat label={t.forecastCoverage} value={pct(monitoring.data.latestCoverage)} />
            </div>
            <div tabIndex={0} className={tableWrap}>
              <table className="w-full min-w-[560px] text-sm">
                <thead><tr className={tableHeadRow}>
                  <th className={tableHeadCell}>{t.forecastMonitorSignal}</th>
                  <th className={tableHeadCell}>{t.forecastMonitorRecent}</th>
                  <th className={tableHeadCell}>{t.forecastMonitorPrior}</th>
                  <th className={tableHeadCell}>{t.forecastMonitorChange}</th>
                </tr></thead>
                <tbody>{monitoring.data.signals.map((signal) => (
                  <tr key={signal.key} className="border-b border-[var(--border)] transition-colors hover:bg-[var(--surface-tint)]">
                    <td className="p-2 font-semibold">{monitorLabel(signal.key)}</td>
                    <td className="p-2 tnum">{monitorValue(signal, signal.recent)}</td>
                    <td className="p-2 tnum">{monitorValue(signal, signal.prior)}</td>
                    <td className="p-2 tnum">{signal.changeRatio == null ? '—' : pct(signal.changeRatio)}</td>
                  </tr>
                ))}</tbody>
              </table>
            </div>
            <p className="mt-2 text-xs st-mute">{t.forecastMonitorNoThreshold}</p>
            <ul className="mt-1 list-disc ps-4 text-xs st-mute">
              {monitoring.data.limitations.map((x) => <li key={x}>{limitation(t, x)}</li>)}
            </ul>
          </>
        )}
      </Section>

      <Section title={t.forecastCoverageTitle} hint={t.forecastCoverageHint}>
        {coverage.loading && !coverage.data ? <Skeleton lines={2} /> : coverage.error ? (
          <ErrorBox error={coverage.error} onRetry={coverage.refresh} />
        ) : (
          <div tabIndex={0} className={tableWrap}>
            <table className="w-full min-w-[640px] text-sm">
              <thead><tr className={tableHeadRow}>
                <th className={tableHeadCell}>{t.forecastTarget}</th>
                <th className={tableHeadCell}>{t.forecastEligible}</th>
                <th className={tableHeadCell}>{t.forecastUsable}</th>
                <th className={tableHeadCell}>{t.forecastMissing}</th>
                <th className={tableHeadCell}>{t.forecastReadiness}</th>
              </tr></thead>
              <tbody>{(coverage.data ?? []).map((row) => (
                <tr key={row.targetKey} className="border-b border-[var(--border)] transition-colors hover:bg-[var(--surface-tint)]">
                  <td className="p-2 font-semibold">{targetLabel(t, row.targetKey)}</td>
                  <td className="p-2 tnum">{row.eligibleRecords}</td>
                  <td className="p-2 tnum">{row.usableRecords}</td>
                  <td className="p-2 tnum">{row.missingTimestamps}</td>
                  <td className="p-2"><Pill tone={toneFor(row.state)}>{readinessLabel(t, row.state)}</Pill></td>
                </tr>
              ))}</tbody>
            </table>
          </div>
        )}
      </Section>

      <Section title={t.forecastLatestRuns} hint={t.forecastLatestRunsHint}>
        {runs.loading && !runs.data ? <Skeleton lines={2} /> : runs.error ? (
          <ErrorBox error={runs.error} onRetry={runs.refresh} />
        ) : !runs.data || runs.data.length === 0 ? <Empty>{t.forecastNoRuns}</Empty> : (
          <ul className="flex flex-col gap-1.5 text-xs">
            {runs.data.map((run) => (
              <li key={run.runId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] p-2">
                <span className="font-semibold">{targetLabel(t, run.targetKey)}</span>
                <span><Pill tone={toneFor(run.readiness)}>{readinessLabel(t, run.readiness)}</Pill></span>
                <span className="tnum st-faint">{formatDateTime(run.generatedAtUtc, lang)}</span>
                <span className="tnum st-faint">{run.modelVersion} · {run.sampleSize}</span>
              </li>
            ))}
          </ul>
        )}
      </Section>
    </div>
  );
}

function Stat({ label: text, value, tone = 'info' }: { label: string; value: string; tone?: PillTone }) {
  return (
    <div className="relative h-full overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
      <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${statAccent[tone]}`} />
      <p className="ps-2 text-[11px] font-semibold st-mute">{text}</p>
      <p className={`tnum ps-2 mt-1 text-xl font-bold break-words leading-tight ${tone === 'warn' ? 'text-[var(--warn)]' : tone === 'err' ? 'text-[var(--err)]' : ''}`}>{value}</p>
    </div>
  );
}

function Fact({ label: text, value }: { label: string; value: string }) {
  return <div className="min-w-0"><dt className="text-xs st-faint">{text}</dt><dd className="break-words text-sm">{value}</dd></div>;
}

function limitation(t: Dict, key: string): string {
  return dictOf(t)[`forecastLim_${key.replaceAll('-', '_')}`] ?? key;
}

/* ---------------------------------------------------------------------------
 * Analytics-surface presentation helpers (local to this page).
 * ------------------------------------------------------------------------- */

const tableWrap = 'max-h-[68vh] overflow-auto rounded-[var(--r-md)] border border-[var(--border)]';
const tableHeadRow = 'text-[11px] font-semibold uppercase tracking-wide st-mute';
const tableHeadCell = 'sticky top-0 z-[1] whitespace-nowrap bg-[var(--surface-tint)] p-2 text-start';

const statAccent: Record<PillTone, string> = {
  ok: 'bg-[var(--ok)]',
  warn: 'bg-[var(--warn)]',
  err: 'bg-[var(--err)]',
  info: 'bg-[var(--info)]',
  craft: 'bg-[var(--craft)]',
  mute: 'bg-[var(--accent)]',
};

/** Pill segmented control with a sliding active indicator (RTL-safe). */
function SegmentedTabs<T extends string>({ ariaLabel, value, items, onChange }: {
  ariaLabel: string;
  value: T;
  items: { id: T; label: string }[];
  onChange: (next: T) => void;
}) {
  const trackRef = useRef<HTMLDivElement | null>(null);
  const activeRef = useRef<HTMLButtonElement | null>(null);
  const [box, setBox] = useState({ start: 0, size: 0 });

  // Measured after every render so label/font-width changes keep the pill
  // aligned; state is guarded so re-measuring cannot loop.
  useLayoutEffect(() => {
    const measure = () => {
      const el = activeRef.current;
      if (!el) return;
      const start = el.offsetLeft;
      const size = el.offsetWidth;
      setBox((prev) => (prev.start === start && prev.size === size ? prev : { start, size }));
    };
    measure();
    window.addEventListener('resize', measure);
    return () => window.removeEventListener('resize', measure);
  });

  return (
    <div
      ref={trackRef}
      role="tablist"
      aria-label={ariaLabel}
      className="relative mb-4 flex gap-1 overflow-x-auto rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] p-1 [scrollbar-width:none] [&::-webkit-scrollbar]:hidden"
      onKeyDown={(e) => {
        const index = items.findIndex((x) => x.id === value);
        if (index < 0) return;
        const rtl = document.dir === 'rtl';
        let next = -1;
        if (e.key === 'ArrowRight') next = (index + (rtl ? -1 : 1) + items.length) % items.length;
        else if (e.key === 'ArrowLeft') next = (index + (rtl ? 1 : -1) + items.length) % items.length;
        else if (e.key === 'Home') next = 0;
        else if (e.key === 'End') next = items.length - 1;
        if (next < 0) return;
        e.preventDefault();
        onChange(items[next].id);
        requestAnimationFrame(() => {
          trackRef.current?.querySelectorAll<HTMLButtonElement>('[role="tab"]')[next]?.focus();
        });
      }}
    >
      {box.size > 0 ? (
        <span
          aria-hidden
          className="pointer-events-none absolute top-1 bottom-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)] transition-[left,width] duration-200 ease-[var(--ease-out)]"
          style={{ left: box.start, width: box.size }}
        />
      ) : null}
      {items.map((item) => {
        const active = item.id === value;
        return (
          <button
            key={item.id}
            ref={active ? activeRef : undefined}
            type="button"
            role="tab"
            aria-selected={active}
            tabIndex={active ? 0 : -1}
            onClick={() => onChange(item.id)}
            className={`relative z-10 min-h-[44px] shrink-0 whitespace-nowrap rounded-[var(--r-pill)] px-3.5 text-sm font-semibold transition-colors ${
              active ? 'text-[var(--accent-ink)] dark:text-[var(--accent)]' : 'st-mute hover:text-[var(--ink)]'
            }`}
          >
            {item.label}
          </button>
        );
      })}
    </div>
  );
}
