// MP26: Quality Intelligence Center. All values come from the deterministic
// quality-pattern API; the page never computes a quality rate, threshold or
// root cause. Review actions only change insight review state.

import { useEffect, useLayoutEffect, useRef, useState, type FormEvent, type ReactNode } from 'react';
import { Info } from 'lucide-react';
import { Link, useParams, useSearchParams } from 'react-router';
import { api } from '../api/client';
import { formatCount, formatDate, formatDateTime } from '../i18n/format';
import { useLang } from '../i18n/lang';
import type { Lang } from '../i18n/lang';
import type { Dict } from '../i18n/strings';
import {
  Button, Empty, ErrorBox, Field, Page, Pill, Section,
  Select, Skeleton, TextInput, type PillTone,
} from '../components/ui';
import { useApi } from '../components/useApi';

interface Rate { numerator: number; denominator: number; value?: number | null; lower?: number | null; upper?: number | null; unit: string }
interface Evidence { type: string; id: string; caseId?: string | null; caseNumber?: string | null; label: string; occurredAtUtc?: string | null }
interface MetricDef { key: string; name: string; formula: string; unit: string; numerator: string; denominator: string; population: string; exclusions: string; limitations: string }
interface Window { days: number; fromUtc: string; toUtc: string }
interface Overview {
  inspections: number; passed: number; failed: number; failedRate: Rate;
  ncrTotal: number; ncrOpen: number; ncrClosed: number; reworkTasks: number; reworkCases: number;
  activeHolds: number; observations: number; observationsWithResult: number;
  observationsMissingResult: number; observationsMissingEvidence: number;
  distinctCriterionItems: number; templatedInspections: number;
  missingTemplateInspections: number; inspectionsWithoutObservations: number;
  observationsWithoutInspectionLink: number;
}
interface Coverage {
  state: string; eligibleInspections: number; usableInspections: number;
  missingTemplateRevision: number; missingTaskLink: number; missingObservationResult: number;
  missingEvidence: number; ncrMissingCategory: number; ncrMissingProcessLink: number;
  ncrMissingEquipmentLink: number; ncrMissingMaterialLink: number;
  reworkWithoutNcr: number; historicalDays: number; observationRangeNote: string;
}
interface Criterion {
  item: string; templateId?: string | null; templateRevision?: number | null;
  applicable: number; passed: number; failed: number; failedRate: Rate;
  distinctInspections: number; distinctCases: number; lastOccurredUtc?: string | null;
  evidence: Evidence[]; limitations: string[];
}
interface NcrPattern {
  category: string; count: number; distinctCases: number; distinctOperations: number;
  open: number; reworkLinked: number; equipmentLinked: number; materialLinked: number;
  lastOccurredUtc?: string | null; evidence: Evidence[]; limitations: string[];
}
interface ReworkPattern {
  group: string; count: number; distinctCases: number; ncrLinked: number; unlinked: number;
  lastOccurredUtc?: string | null; evidence: Evidence[]; limitations: string[];
}
interface WorkcellPattern {
  workcellId: string; name: string; associatedInspections: number; failed: number;
  distinctCases: number; failedRate: Rate; evidence: Evidence[]; limitations: string[];
}
interface EquipmentPattern {
  equipmentId: string; name: string; model?: string | null; ncrCount: number;
  distinctCases: number; operationsUsingEquipment: number; ncrPerOperation?: number | null;
  lastOccurredUtc?: string | null; evidence: Evidence[]; limitations: string[];
}
interface MaterialPattern {
  lot: string; itemSku?: string | null; ncrCount: number; distinctCases: number;
  recordedMovements: number; lastOccurredUtc?: string | null;
  evidence: Evidence[]; limitations: string[];
}
interface RevisionPattern {
  templateId: string; templateTitle: string; revision: number; inspections: number;
  failed: number; failedRate: Rate; evidence: Evidence[]; limitations: string[];
}
interface TrendPoint {
  weekStart: string; inspections: number; failed: number; failedRate: Rate;
  ncrCount: number; reworkCount: number;
}
interface PChartPoint {
  weekStart: string; n: number; failed: number; rate?: number | null;
  centerLine?: number | null; upperLimit?: number | null; lowerLimit?: number | null; signal: boolean;
}
interface PChart { eligible: boolean; reasons: string[]; centerLine?: number | null; points: PChartPoint[]; signalCount: number; methodVersion: string }
interface Comparison {
  comparable: boolean; current: Rate; prior: Rate; rateRatio?: number | null;
  ratioLower?: number | null; ratioUpper?: number | null; limitations: string[];
}
interface Insight {
  insightKey: string; kind: string; scopeLabel: string; occurrenceCount: number;
  affectedCases: number; denominator: number; rate?: number | null; methodVersion: string;
  evidence: Evidence[]; limitations: string[];
  reviewState?: string | null; note?: string | null;
  linkedNcrId?: string | null; linkedActionId?: string | null;
  lastDetectedAtUtc?: string | null; evidenceTruncated: boolean;
}
interface LinkOption { id: string; label: string; state: string }
interface ReviewDraft { state: string; note: string; linkedNcr: string; linkedAction: string }
interface Report {
  window: Window; generatedAtUtc: string; methodVersion: string; rowCap: number;
  storedInsightCount: number; overview: Overview; coverage: Coverage;
  criterionPatterns: Criterion[]; ncrPatterns: NcrPattern[]; reworkPatterns: ReworkPattern[];
  workcells: WorkcellPattern[]; equipment: EquipmentPattern[];
  materials: MaterialPattern[]; revisions: RevisionPattern[];
  trend: TrendPoint[]; pChart: PChart; periodComparison: Comparison;
  insights: Insight[]; ncrOptions: LinkOption[]; actionOptions: LinkOption[];
  limitations: string[];
}

type Tab = 'overview' | 'patterns' | 'inspections' | 'ncrs' | 'rework'
  | 'relationships' | 'trends' | 'insights' | 'dataquality';
const TABS: Tab[] = ['overview', 'patterns', 'inspections', 'ncrs', 'rework', 'relationships', 'trends', 'insights', 'dataquality'];
const TARGET_DAYS = [30, 90, 180, 365];

function dictOf(t: Dict): Record<string, string> { return t as unknown as Record<string, string>; }
function label(t: Dict, key: string): string { return dictOf(t)[key] ?? key; }
function pct(value?: number | null): string {
  return value == null ? '—' : `${(value * 100).toFixed(1)}%`;
}
function rateRange(rate: Rate): string {
  return rate.value == null ? '—' : `${pct(rate.lower)}–${pct(rate.upper)}`;
}
function stateTone(state?: string | null): PillTone {
  if (state === 'Reviewed') return 'ok';
  if (state === 'Investigating') return 'warn';
  if (state === 'Dismissed') return 'mute';
  return 'info';
}
function reviewStateLabel(t: Dict, state?: string | null): string {
  if (state === 'Reviewed') return t.qiStateReviewed;
  if (state === 'Investigating') return t.qiStateInvestigating;
  if (state === 'Dismissed') return t.qiStateDismissed;
  return t.qiNew;
}
function kindLabel(t: Dict, kind: string): string {
  const map: Record<string, string> = {
    criterion_recurrence: 'qiKindCriterion', ncr_recurrence: 'qiKindNcr',
    rework_recurrence: 'qiKindRework', workcell_failure: 'qiKindWorkcell',
    equipment_ncr: 'qiKindEquipment', material_lot_ncr: 'qiKindMaterial',
    revision_difference: 'qiKindRevision',
  };
  return label(t, map[kind] ?? 'qiPattern');
}
function limitationLabel(t: Dict, code: string): string {
  return dictOf(t)[`qiLim_${code}`] ?? code;
}
function coverageLabel(t: Dict, state: string): string {
  const map: Record<string, string> = {
    MEASURABLE: 'qiCoverageMeasurable',
    MEASURABLE_WITH_LIMITATIONS: 'qiCoverageWithLimitations',
    INSUFFICIENT_SAMPLE: 'qiCoverageInsufficient',
    NOT_INSTRUMENTED: 'qiCoverageNotInstrumented',
    NOT_COMPARABLE: 'qiCoverageNotComparable',
  };
  return label(t, map[state] ?? state);
}

export function QualityIntelligencePage() {
  const { orgId } = useParams();
  const { t, lang } = useLang();
  const [params, setParams] = useSearchParams();
  const initial = params.get('tab') as Tab | null;
  const [tab, setTab] = useState<Tab>(initial && TABS.includes(initial) ? initial : 'overview');
  const [days, setDays] = useState(Number(params.get('days')) || 90);
  const report = useApi<Report>(`/orgs/${orgId}/quality-intelligence/report?days=${days}`);
  const metrics = useApi<MetricDef[]>(`/orgs/${orgId}/quality-intelligence/metrics`);
  const [selectedKey, setSelectedKey] = useState<string | null>(null);
  const [reviewError, setReviewError] = useState<unknown>(null);
  const [saved, setSaved] = useState(false);
  const [busy, setBusy] = useState(false);
  useEffect(() => {
    const nextTab = params.get('tab') as Tab | null;
    if (nextTab && TABS.includes(nextTab) && nextTab !== tab) setTab(nextTab);
    const nextDays = Number(params.get('days'));
    if (nextDays && TARGET_DAYS.includes(nextDays) && nextDays !== days) setDays(nextDays);
  }, [params, tab, days]);

  function chooseTab(next: Tab) {
    setTab(next);
    const p = new URLSearchParams(params);
    p.set('tab', next);
    setParams(p, { replace: true });
  }
  function chooseDays(next: number) {
    setDays(next);
    const p = new URLSearchParams(params);
    p.set('days', String(next));
    setParams(p, { replace: true });
  }
  function inspect(key: string) {
    setSelectedKey(key);
    setSaved(false);
    setReviewError(null);
    chooseTab('insights');
  }

  async function review(event: FormEvent, key: string, draft: ReviewDraft) {
    event.preventDefault();
    setBusy(true); setReviewError(null); setSaved(false);
    try {
      await api(`/orgs/${orgId}/quality-intelligence/insights/review`, {
        method: 'POST',
        body: JSON.stringify({
          insightKey: key, state: draft.state, note: draft.note.trim() || null,
          linkedNcrId: draft.linkedNcr || null, linkedActionId: draft.linkedAction || null,
        }),
      });
      setSaved(true);
      report.refresh();
    } catch (err) { setReviewError(err); }
    finally { setBusy(false); }
  }

  const data = report.data;
  const selected = data?.insights.find((x) => x.insightKey === selectedKey)
    ?? data?.insights[0] ?? null;
  const resolvedKey = selected?.insightKey ?? null;
  // The draft lives in a form keyed by insightKey, but the banner state lives
  // here: a refresh or window change can make the old key disappear and show a
  // fallback pattern, so clear any previous save/error message with the key.
  useEffect(() => {
    setSaved(false);
    setReviewError(null);
  }, [resolvedKey]);
  const tabs: { id: Tab; label: string }[] = [
    { id: 'overview', label: t.qiTabOverview },
    { id: 'patterns', label: t.qiTabPatterns },
    { id: 'inspections', label: t.qiTabInspections },
    { id: 'ncrs', label: t.qiTabNcrs },
    { id: 'rework', label: t.qiTabRework },
    { id: 'relationships', label: t.qiTabRelationships },
    { id: 'trends', label: t.qiTabTrends },
    { id: 'insights', label: t.qiTabInsights },
    { id: 'dataquality', label: t.qiTabDataQuality },
  ];

  return (
    <Page
      title={t.qualityIntelligence}
      eyebrow={t.qiEyebrow}
      description={t.qiDescription}
      actions={
        <div className="flex flex-wrap items-center gap-2">
          <label className="inline-flex max-w-full items-center gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1 shadow-[var(--shadow-1)]">
            <span className="shrink-0 text-xs font-semibold st-mute">{t.qiObservationWindow}</span>
            <Select
              value={String(days)}
              onChange={(e) => chooseDays(Number(e.target.value))}
              className="!min-h-[36px] max-[1279px]:!min-h-[44px] !w-auto !border-0 !bg-transparent !px-1 !py-0 !shadow-none text-sm font-semibold"
            >
              {TARGET_DAYS.map((d) => <option key={d} value={d}>{d} {t.forecastDays}</option>)}
            </Select>
          </label>
          <Link className="text-sm font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-2 max-[1279px]:inline-flex max-[1279px]:min-h-[44px] max-[1279px]:items-center dark:text-[var(--accent)]" to={`/org/${orgId}/quality-center`}>
            {t.qiOpenQualityCenter}
          </Link>
        </div>
      }
    >
      <div className="mb-4 flex items-start gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] border-s-[3px] border-s-[var(--info)] bg-[var(--surface-tint)] p-3 text-xs st-mute">
        <Info aria-hidden className="mt-0.5 h-4 w-4 shrink-0 text-[var(--info)]" />
        <p><strong className="text-[var(--ink)]">{t.qiEvidenceNotice}</strong> {t.qiNoCausation}</p>
      </div>
      {report.error ? <div className="mb-3"><ErrorBox error={report.error} onRetry={report.refresh} /></div> : null}

      <SegmentedTabs ariaLabel={t.qualityIntelligence} value={tab} onChange={chooseTab} items={tabs} />

      {report.loading && !data ? <Skeleton lines={6} /> : !data ? (
        <Empty>{t.qiNoData}</Empty>
      ) : (
        <>
          {tab === 'overview' ? <OverviewPanel data={data} inspect={inspect} lang={lang} /> : null}
          {tab === 'patterns' ? <PatternsPanel data={data} inspect={inspect} /> : null}
          {tab === 'inspections' ? <InspectionsPanel data={data} orgId={orgId ?? ''} lang={lang} /> : null}
          {tab === 'ncrs' ? <NcrsPanel data={data} orgId={orgId ?? ''} lang={lang} /> : null}
          {tab === 'rework' ? <ReworkPanel data={data} orgId={orgId ?? ''} lang={lang} /> : null}
          {tab === 'relationships' ? <RelationshipsPanel data={data} orgId={orgId ?? ''} /> : null}
          {tab === 'trends' ? <TrendsPanel data={data} lang={lang} /> : null}
          {tab === 'insights' ? (
            <InsightsPanel data={data} selected={selected} inspect={inspect} busy={busy}
              review={review} reviewError={reviewError} saved={saved}
              orgId={orgId ?? ''} lang={lang} />
          ) : null}
          {tab === 'dataquality' ? <DataQualityPanel data={data} metrics={metrics} /> : null}
        </>
      )}
    </Page>
  );
}

function Stat({ label: text, value, hint, tone = 'info' }: { label: string; value: string; hint?: string; tone?: PillTone }) {
  // Long localized readings (coverage states, method versions) use a smaller
  // weight-of-text size so a 320px two-column tile never clips or dominates.
  const long = value.length > 18;
  return (
    <div className="relative h-full overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
      <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${statAccent[tone]}`} />
      <p className="ps-2 text-[11px] font-semibold break-words st-mute">{text}</p>
      <p className={`tnum ps-2 mt-1 break-words font-bold ${long ? 'text-sm leading-snug' : 'text-xl leading-tight'}`}>{value}</p>
      {hint ? <p className="ps-2 mt-0.5 break-words text-[10px] st-faint">{hint}</p> : null}
    </div>
  );
}

function OverviewPanel({ data, inspect, lang }: { data: Report; inspect: (key: string) => void; lang: Lang }) {
  const { t } = useLang();
  const o = data.overview;
  const c = data.periodComparison;
  return (
    <div className="flex flex-col gap-4">
      <div className="grid grid-cols-2 gap-2 md:grid-cols-4 xl:grid-cols-7">
        <Stat label={t.qiInspections} value={formatCount(o.inspections, lang)} tone="ok" />
        <Stat label={t.qiFailed} value={formatCount(o.failed, lang)} hint={`${t.qiFailedRate}: ${pct(o.failedRate.value)}`} tone={o.failed > 0 ? 'err' : 'ok'} />
        <Stat label={t.qiNcrs} value={formatCount(o.ncrTotal, lang)} hint={`${t.qiOpenNcrs}: ${o.ncrOpen}`} tone={o.ncrOpen > 0 ? 'warn' : 'info'} />
        <Stat label={t.qiRework} value={formatCount(o.reworkTasks, lang)} hint={`${o.reworkCases} ${t.qiCases}`} tone={o.reworkTasks > 0 ? 'warn' : 'info'} />
        <Stat label={t.qiActiveHolds} value={formatCount(o.activeHolds, lang)} tone={o.activeHolds > 0 ? 'warn' : 'ok'} />
        <Stat label={t.qiPatterns} value={String(data.insights.length)} hint={`${data.storedInsightCount} ${t.qiReviewedSaved}`} />
        <Stat label={t.qiCriterionItems} value={String(o.distinctCriterionItems)} />
      </div>

      {o.inspections === 0 ? (
        <div className="rounded-[var(--r-md)] border border-[var(--warn)] p-3 text-sm">
          {t.qiNotInstrumented}
        </div>
      ) : null}

      <Section title={t.qiPeriodComparison} hint={t.qiPeriodComparisonHint}>
        {!c.comparable ? <Empty>{t.qiNoComparison}</Empty> : (
          <div className="grid gap-2 md:grid-cols-4">
            <Stat label={t.qiCurrent} value={pct(c.current.value)} hint={`${c.current.numerator}/${c.current.denominator}`} tone="info" />
            <Stat label={t.qiPrior} value={pct(c.prior.value)} hint={`${c.prior.numerator}/${c.prior.denominator}`} tone="mute" />
            <Stat label={t.qiRateRatio} value={c.rateRatio == null ? '—' : c.rateRatio.toFixed(2)}
              hint={c.ratioLower == null ? undefined : `${c.ratioLower.toFixed(2)}–${c.ratioUpper?.toFixed(2)}`} tone="info" />
            <Stat label={t.qiWindow} value={`${data.window.days} ${t.forecastDays}`} hint={formatDateTime(data.generatedAtUtc, lang)} tone="mute" />
          </div>
        )}
      </Section>

      <div className="grid gap-3 lg:grid-cols-2">
        <Section title={t.qiTopPatterns} hint={t.qiTopPatternsHint}>
          {data.insights.length === 0 ? <Empty>{t.qiNoPatterns}</Empty> : (
            <ul className="flex flex-col gap-2">
              {data.insights.slice(0, 6).map((x) => (
                <li key={x.insightKey} className="relative overflow-hidden rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2 ps-3">
                  <span aria-hidden className={`absolute inset-y-0 start-0 w-[3px] ${statAccent[stateTone(x.reviewState)]}`} />
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div>
                      <p className="text-xs st-faint">{kindLabel(t, x.kind)}</p>
                      <p className="font-semibold">{x.scopeLabel}</p>
                    </div>
                    <Pill tone={stateTone(x.reviewState)}>{reviewStateLabel(t, x.reviewState)}</Pill>
                  </div>
                  <p className="mt-1 text-xs st-mute">
                    {x.occurrenceCount}{x.denominator > 0 ? ` / ${x.denominator}` : ''}
                    {x.rate != null ? ` · ${pct(x.rate)}` : ''} · {x.affectedCases} {t.qiCases}
                  </p>
                  <button type="button" className="mt-1 inline-flex min-h-[44px] items-center text-xs font-semibold underline" onClick={() => inspect(x.insightKey)}>
                    {t.qiInspect}
                  </button>
                </li>
              ))}
            </ul>
          )}
        </Section>
        <Section title={t.qiTopSources} hint={t.qiTopSourcesHint}>
          <div className="flex flex-col gap-2 text-sm">
            <div>
              <p className="text-xs st-faint">{t.qiTopCriterion}</p>
              <p className="font-semibold">{data.criterionPatterns[0]?.item ?? '—'}</p>
              <p className="text-xs st-mute">
                {data.criterionPatterns[0] ? `${data.criterionPatterns[0].failed}/${data.criterionPatterns[0].applicable} · ${pct(data.criterionPatterns[0].failedRate.value)}` : t.qiNoData}
              </p>
            </div>
            <div>
              <p className="text-xs st-faint">{t.qiTopNcr}</p>
              <p className="font-semibold">{data.ncrPatterns[0]?.category ?? '—'}</p>
              <p className="text-xs st-mute">{data.ncrPatterns[0] ? `${data.ncrPatterns[0].count} ${t.qiNcrs}` : t.qiNoData}</p>
            </div>
            <ul className="mt-1 list-disc ps-4 text-xs st-mute">
              {data.limitations.slice(0, 4).map((x) => <li key={x}>{limitationLabel(t, x)}</li>)}
            </ul>
          </div>
        </Section>
      </div>
    </div>
  );
}

function PatternsPanel({ data, inspect }: { data: Report; inspect: (key: string) => void }) {
  const { t } = useLang();
  return (
    <Section title={t.qiPatternList} hint={t.qiPatternListHint}>
      {data.insights.length === 0 ? <Empty>{t.qiNoPatterns}</Empty> : (
        <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
          {data.insights.map((x) => (
            <div key={x.insightKey} className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 ps-4 shadow-[var(--shadow-1)]">
              <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${statAccent[stateTone(x.reviewState)]}`} />
              <div className="flex flex-wrap items-start justify-between gap-2">
                <Pill tone="info">{kindLabel(t, x.kind)}</Pill>
                <Pill tone={stateTone(x.reviewState)}>{reviewStateLabel(t, x.reviewState)}</Pill>
              </div>
              <p className="mt-2 font-semibold">{x.scopeLabel}</p>
              <p className="mt-1 text-xs st-mute">
                {t.qiOccurrences}: {x.occurrenceCount}
                {x.denominator > 0 ? ` / ${x.denominator}` : ''}
                {x.rate != null ? ` · ${pct(x.rate)}` : ''}
              </p>
              <p className="text-xs st-mute">{t.qiAffectedCases}: {x.affectedCases}</p>
              <p className="mt-1 text-xs st-faint">{x.evidence.length} {t.qiEvidence}{x.evidenceTruncated ? ' +' : ''}</p>
              <button type="button" className="mt-2 inline-flex min-h-[44px] items-center text-sm font-semibold underline" onClick={() => inspect(x.insightKey)}>
                {t.qiInspect}
              </button>
            </div>
          ))}
        </div>
      )}
      <p className="mt-2 text-xs st-mute">{t.qiNoCausation}</p>
    </Section>
  );
}

function SourceLink({ orgId, e }: { orgId: string; e: Evidence }) {
  const to = e.caseId ? `/org/${orgId}/cases/${e.caseId}` : `/org/${orgId}/quality-center`;
  return <Link className="underline" to={to}>{e.label}</Link>;
}

function EvidenceList({ orgId, evidence, lang }: { orgId: string; evidence: Evidence[]; lang: Lang }) {
  const { t } = useLang();
  if (evidence.length === 0) return <Empty>{t.qiNoEvidence}</Empty>;
  return (
    <ul className="flex flex-col gap-1 text-xs">
      {evidence.map((e) => (
        <li key={`${e.type}-${e.id}`} className="rounded-[var(--r-sm)] border border-[var(--border)] p-2">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <span className="font-semibold">{e.type} · <SourceLink orgId={orgId} e={e} /></span>
            <span className="tnum st-faint">{e.occurredAtUtc ? formatDateTime(e.occurredAtUtc, lang) : '—'}</span>
          </div>
          {e.caseNumber ? <p className="mt-0.5 text-xs st-faint">{e.caseNumber}</p> : null}
        </li>
      ))}
    </ul>
  );
}

function InspectionsPanel({ data, orgId, lang }: { data: Report; orgId: string; lang: Lang }) {
  const { t } = useLang();
  return (
    <div className="flex flex-col gap-4">
      <Section title={t.qiInspectionPatterns} hint={t.qiInspectionHint}>
        {data.criterionPatterns.length === 0 ? <Empty>{t.qiNoData}</Empty> : (
          <div className={tableWrap} role="region" tabIndex={0} aria-label={t.qiInspectionPatterns}>
            <table className="w-full min-w-[820px] text-sm">
              <thead><tr className={tableHeadRow}>
                <th className={tableHeadCell}>{t.qiItem}</th>
                <th className={tableHeadCell}>{t.qiRevision}</th>
                <th className={tableHeadCell}>{t.qiFailed} / {t.qiApplicable}</th>
                <th className={tableHeadCell}>{t.qiRate}</th>
                <th className={tableHeadCell}>{t.qiRange}</th>
                <th className={tableHeadCell}>{t.qiCases}</th>
                <th className={tableHeadCell}>{t.qiLast}</th>
                <th className={tableHeadCell}>{t.qiEvidence}</th>
              </tr></thead>
              <tbody>{data.criterionPatterns.map((p, i) => (
                <tr key={`${p.item}-${p.templateId}-${p.templateRevision}-${i}`} className="border-b border-[var(--border)] transition-colors hover:bg-[var(--surface-tint)]">
                  <td className="p-2 font-semibold">{p.item}</td>
                  <td className="p-2 tnum">{p.templateRevision ? `r${p.templateRevision}` : '—'}</td>
                  <td className="p-2 tnum">{p.failed} / {p.applicable}</td>
                  <td className="p-2 tnum">{pct(p.failedRate.value)}</td>
                  <td className="p-2 tnum">{rateRange(p.failedRate)}</td>
                  <td className="p-2 tnum">{p.distinctCases}</td>
                  <td className="p-2 tnum">{p.lastOccurredUtc ? formatDate(p.lastOccurredUtc, lang) : '—'}</td>
                  <td className="p-2">{p.evidence[0] ? <SourceLink orgId={orgId} e={p.evidence[0]} /> : '—'}</td>
                </tr>
              ))}</tbody>
            </table>
          </div>
        )}
        <p className="mt-2 text-xs st-mute">{t.qiObservationItemNote}</p>
      </Section>
      <Section title={t.qiRevisionComparison} hint={t.qiRevisionHint}>
        {data.revisions.length === 0 ? <Empty>{t.qiNoData}</Empty> : (
          <div className={tableWrap} role="region" tabIndex={0} aria-label={t.qiRevisionComparison}>
            <table className="w-full min-w-[640px] text-sm">
              <thead><tr className={tableHeadRow}>
                <th className={tableHeadCell}>{t.qiTemplate}</th>
                <th className={tableHeadCell}>{t.qiRevision}</th>
                <th className={tableHeadCell}>{t.qiInspections}</th>
                <th className={tableHeadCell}>{t.qiFailed}</th>
                <th className={tableHeadCell}>{t.qiRate}</th>
              </tr></thead>
              <tbody>{data.revisions.map((r) => (
                <tr key={`${r.templateId}-${r.revision}`} className="border-b border-[var(--border)] transition-colors hover:bg-[var(--surface-tint)]">
                  <td className="p-2 font-semibold">{r.templateTitle}</td>
                  <td className="p-2 tnum">r{r.revision}</td>
                  <td className="p-2 tnum">{r.inspections}</td>
                  <td className="p-2 tnum">{r.failed}</td>
                  <td className="p-2 tnum">{pct(r.failedRate.value)} <span className="st-faint">({rateRange(r.failedRate)})</span></td>
                </tr>
              ))}</tbody>
            </table>
          </div>
        )}
        <p className="mt-2 text-xs st-mute">{t.qiRevisionHint}</p>
      </Section>
    </div>
  );
}

function NcrsPanel({ data, orgId, lang }: { data: Report; orgId: string; lang: Lang }) {
  const { t } = useLang();
  return (
    <Section title={t.qiNcrPatterns} hint={t.qiNcrHint}>
      {data.ncrPatterns.length === 0 ? <Empty>{t.qiNoData}</Empty> : (
        <div className={tableWrap} role="region" tabIndex={0} aria-label={t.qiNcrPatterns}>
          <table className="w-full min-w-[900px] text-sm">
            <thead><tr className={tableHeadRow}>
              <th className="p-2 text-start">{t.qiCategory}</th>
              <th className="p-2 text-start">{t.qiCount}</th>
              <th className="p-2 text-start">{t.qiCases}</th>
              <th className="p-2 text-start">{t.qiOperations}</th>
              <th className="p-2 text-start">{t.qiOpenNcrs}</th>
              <th className="p-2 text-start">{t.qiReworkLinked}</th>
              <th className="p-2 text-start">{t.qiEquipmentLinked}</th>
              <th className="p-2 text-start">{t.qiMaterialLinked}</th>
              <th className="p-2 text-start">{t.qiLast}</th>
              <th className="p-2 text-start">{t.qiEvidence}</th>
            </tr></thead>
            <tbody>{data.ncrPatterns.map((p) => (
              <tr key={p.category} className="border-b border-[var(--border)] transition-colors hover:bg-[var(--surface-tint)]">
                <td className="p-2 font-semibold">{p.category}</td>
                <td className="p-2 tnum">{p.count}</td>
                <td className="p-2 tnum">{p.distinctCases}</td>
                <td className="p-2 tnum">{p.distinctOperations}</td>
                <td className="p-2 tnum">{p.open}</td>
                <td className="p-2 tnum">{p.reworkLinked}</td>
                <td className="p-2 tnum">{p.equipmentLinked}</td>
                <td className="p-2 tnum">{p.materialLinked}</td>
                <td className="p-2 tnum">{p.lastOccurredUtc ? formatDate(p.lastOccurredUtc, lang) : '—'}</td>
                <td className="p-2">{p.evidence[0] ? <SourceLink orgId={orgId} e={p.evidence[0]} /> : '—'}</td>
              </tr>
            ))}</tbody>
          </table>
        </div>
      )}
      <p className="mt-2 text-xs st-mute">{t.qiCategoryFreeTextNote}</p>
    </Section>
  );
}

function ReworkPanel({ data, orgId, lang }: { data: Report; orgId: string; lang: Lang }) {
  const { t } = useLang();
  return (
    <Section title={t.qiReworkPatterns} hint={t.qiReworkHint}>
      {data.reworkPatterns.length === 0 ? <Empty>{t.qiNoData}</Empty> : (
        <div className={tableWrap} role="region" tabIndex={0} aria-label={t.qiReworkPatterns}>
          <table className="w-full min-w-[640px] text-sm">
            <thead><tr className={tableHeadRow}>
              <th className="p-2 text-start">{t.qiGroup}</th>
              <th className="p-2 text-start">{t.qiCount}</th>
              <th className="p-2 text-start">{t.qiCases}</th>
              <th className="p-2 text-start">{t.qiLinked}</th>
              <th className="p-2 text-start">{t.qiUnlinked}</th>
              <th className="p-2 text-start">{t.qiLast}</th>
              <th className="p-2 text-start">{t.qiEvidence}</th>
            </tr></thead>
            <tbody>{data.reworkPatterns.map((p) => (
              <tr key={p.group} className="border-b border-[var(--border)] transition-colors hover:bg-[var(--surface-tint)]">
                <td className="p-2 font-semibold">{p.group}</td>
                <td className="p-2 tnum">{p.count}</td>
                <td className="p-2 tnum">{p.distinctCases}</td>
                <td className="p-2 tnum">{p.ncrLinked}</td>
                <td className="p-2 tnum">{p.unlinked}</td>
                <td className="p-2 tnum">{p.lastOccurredUtc ? formatDate(p.lastOccurredUtc, lang) : '—'}</td>
                <td className="p-2">{p.evidence[0] ? <SourceLink orgId={orgId} e={p.evidence[0]} /> : '—'}</td>
              </tr>
            ))}</tbody>
          </table>
        </div>
      )}
      <p className="mt-2 text-xs st-mute">{t.qiReworkNote}</p>
    </Section>
  );
}

function RelationshipsPanel({ data, orgId }: { data: Report; orgId: string }) {
  const { t } = useLang();
  return (
    <div className="flex flex-col gap-4">
      <Section title={t.qiWorkcellPatterns} hint={t.qiWorkcellHint}>
        {data.workcells.length === 0 ? <Empty>{t.qiNoData}</Empty> : (
          <div className={tableWrap} role="region" tabIndex={0} aria-label={t.qiWorkcellPatterns}>
            <table className="w-full min-w-[640px] text-sm">
              <thead><tr className={tableHeadRow}>
                <th className={tableHeadCell}>{t.qiWorkcell}</th>
                <th className={tableHeadCell}>{t.qiAssociated}</th>
                <th className={tableHeadCell}>{t.qiFailed}</th>
                <th className={tableHeadCell}>{t.qiRate}</th>
                <th className={tableHeadCell}>{t.qiCases}</th>
                <th className={tableHeadCell}>{t.qiEvidence}</th>
              </tr></thead>
              <tbody>{data.workcells.map((p) => (
                <tr key={p.workcellId} className="border-b border-[var(--border)] transition-colors hover:bg-[var(--surface-tint)]">
                  <td className="p-2 font-semibold">{p.name}</td>
                  <td className="p-2 tnum">{p.associatedInspections}</td>
                  <td className="p-2 tnum">{p.failed}</td>
                  <td className="p-2 tnum">{pct(p.failedRate.value)} <span className="st-faint">({rateRange(p.failedRate)})</span></td>
                  <td className="p-2 tnum">{p.distinctCases}</td>
                  <td className="p-2">{p.evidence[0] ? <SourceLink orgId={orgId} e={p.evidence[0]} /> : '—'}</td>
                </tr>
              ))}</tbody>
            </table>
          </div>
        )}
        <p className="mt-2 text-xs st-mute">{t.qiWorkcellNote}</p>
      </Section>

      <Section title={t.qiEquipmentPatterns} hint={t.qiEquipmentHint}>
        {data.equipment.length === 0 ? <Empty>{t.qiNoData}</Empty> : (
          <div className={tableWrap} role="region" tabIndex={0} aria-label={t.qiEquipmentPatterns}>
            <table className="w-full min-w-[720px] text-sm">
              <thead><tr className={tableHeadRow}>
                <th className={tableHeadCell}>{t.qiEquipment}</th>
                <th className={tableHeadCell}>{t.qiModel}</th>
                <th className={tableHeadCell}>{t.qiNcrs}</th>
                <th className={tableHeadCell}>{t.qiCases}</th>
                <th className={tableHeadCell}>{t.qiOperations}</th>
                <th className={tableHeadCell}>{t.qiNcrPerOperation}</th>
                <th className={tableHeadCell}>{t.qiEvidence}</th>
              </tr></thead>
              <tbody>{data.equipment.map((p) => (
                <tr key={p.equipmentId} className="border-b border-[var(--border)] transition-colors hover:bg-[var(--surface-tint)]">
                  <td className="p-2 font-semibold">{p.name}</td>
                  <td className="p-2">{p.model ?? '—'}</td>
                  <td className="p-2 tnum">{p.ncrCount}</td>
                  <td className="p-2 tnum">{p.distinctCases}</td>
                  <td className="p-2 tnum">{p.operationsUsingEquipment}</td>
                  <td className="p-2 tnum">{p.ncrPerOperation == null ? '—' : p.ncrPerOperation.toFixed(3)}</td>
                  <td className="p-2">{p.evidence[0] ? <SourceLink orgId={orgId} e={p.evidence[0]} /> : '—'}</td>
                </tr>
              ))}</tbody>
            </table>
          </div>
        )}
        <p className="mt-2 text-xs st-mute">{t.qiEquipmentNote}</p>
      </Section>

      <Section title={t.qiMaterialPatterns} hint={t.qiMaterialHint}>
        {data.materials.length === 0 ? <Empty>{t.qiNoData}</Empty> : (
          <div className={tableWrap} role="region" tabIndex={0} aria-label={t.qiMaterialPatterns}>
            <table className="w-full min-w-[640px] text-sm">
              <thead><tr className={tableHeadRow}>
                <th className={tableHeadCell}>{t.qiMaterialLot}</th>
                <th className={tableHeadCell}>{t.qiSku}</th>
                <th className={tableHeadCell}>{t.qiNcrs}</th>
                <th className={tableHeadCell}>{t.qiCases}</th>
                <th className={tableHeadCell}>{t.qiMovements}</th>
                <th className={tableHeadCell}>{t.qiEvidence}</th>
              </tr></thead>
              <tbody>{data.materials.map((p) => (
                <tr key={`${p.lot}-${p.itemSku}`} className="border-b border-[var(--border)] transition-colors hover:bg-[var(--surface-tint)]">
                  <td className="p-2 font-semibold">{p.lot}</td>
                  <td className="p-2">{p.itemSku ?? '—'}</td>
                  <td className="p-2 tnum">{p.ncrCount}</td>
                  <td className="p-2 tnum">{p.distinctCases}</td>
                  <td className="p-2 tnum">{p.recordedMovements}</td>
                  <td className="p-2">{p.evidence[0] ? <SourceLink orgId={orgId} e={p.evidence[0]} /> : '—'}</td>
                </tr>
              ))}</tbody>
            </table>
          </div>
        )}
        <p className="mt-2 text-xs st-mute">{t.qiMaterialNote}</p>
      </Section>
    </div>
  );
}

function TrendsPanel({ data, lang }: { data: Report; lang: Lang }) {
  const { t } = useLang();
  return (
    <div className="flex flex-col gap-4">
      <Section title={t.qiPChart} hint={t.qiPChartHint}>
        {!data.pChart.eligible ? (
          <div className="rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] p-4 text-sm">
            <p className="font-semibold">{t.qiPChartNotEligible}</p>
            <ul className="mt-1 list-disc ps-4 text-xs st-mute">
              {data.pChart.reasons.map((x) => <li key={x}>{limitationLabel(t, x)}</li>)}
            </ul>
          </div>
        ) : (
          <>
            <PChartSvg data={data.pChart} lang={lang} />
            <div className="mt-2 grid grid-cols-2 gap-2 md:grid-cols-3">
              <Stat label={t.qiCenter} value={pct(data.pChart.centerLine)} tone="mute" />
              <Stat label={t.qiSignals} value={String(data.pChart.signalCount)} tone={data.pChart.signalCount > 0 ? 'warn' : 'ok'} />
              <Stat label={t.qiMethod} value={data.pChart.methodVersion} tone="mute" />
            </div>
            <p className="mt-2 text-xs st-mute">{t.qiPChartNote}</p>
          </>
        )}
      </Section>

      <Section title={t.qiWeeklyTrend} hint={t.qiWeeklyTrendHint}>
        {data.trend.length === 0 ? <Empty>{t.qiNoData}</Empty> : (
          <div className={tableWrap} role="region" tabIndex={0} aria-label={t.qiWeeklyTrend}>
            <table className="w-full min-w-[640px] text-sm">
              <thead><tr className={tableHeadRow}>
                <th className={tableHeadCell}>{t.qiWeek}</th>
                <th className={tableHeadCell}>{t.qiInspections}</th>
                <th className={tableHeadCell}>{t.qiFailed}</th>
                <th className={tableHeadCell}>{t.qiFailedRate}</th>
                <th className={tableHeadCell}>{t.qiNcrs}</th>
                <th className={tableHeadCell}>{t.qiRework}</th>
              </tr></thead>
              <tbody>{data.trend.map((p) => (
                <tr key={p.weekStart} className="border-b border-[var(--border)] transition-colors hover:bg-[var(--surface-tint)]">
                  <td className="p-2 tnum">{formatDate(`${p.weekStart}T12:00:00Z`, lang)}</td>
                  <td className="p-2 tnum">{p.inspections}</td>
                  <td className="p-2 tnum">{p.failed}</td>
                  <td className="p-2 tnum">{pct(p.failedRate.value)} <span className="st-faint">({p.failedRate.numerator}/{p.failedRate.denominator})</span></td>
                  <td className="p-2 tnum">{p.ncrCount}</td>
                  <td className="p-2 tnum">{p.reworkCount}</td>
                </tr>
              ))}</tbody>
            </table>
          </div>
        )}
      </Section>
    </div>
  );
}

function PChartSvg({ data, lang }: { data: PChart; lang: Lang }) {
  const { t } = useLang();
  const width = 760, height = 260;
  const pad = { top: 18, right: 18, bottom: 34, left: 46 };
  const points = data.points;
  const max = Math.max(0.2, ...points.map((p) => Math.max(p.rate ?? 0, p.upperLimit ?? 0))) * 1.12;
  const x = (i: number) => pad.left + (i / Math.max(1, points.length - 1)) * (width - pad.left - pad.right);
  const y = (v: number) => height - pad.bottom - (v / max) * (height - pad.top - pad.bottom);
  const ticks = [0, 0.25, 0.5, 0.75, 1];
  const line = points.map((p, i) => `${x(i)},${y(p.rate ?? 0)}`).join(' ');
  const area = `${pad.left},${y(0)} ${line} ${x(points.length - 1)},${y(0)}`;
  const bandUpper = points.map((p, i) => `${x(i)},${y(p.upperLimit ?? p.rate ?? 0)}`);
  const bandLower = [...points].reverse().map((p, i) => `${x(points.length - 1 - i)},${y(p.lowerLimit ?? p.rate ?? 0)}`);
  return (
    <div dir="ltr" role="region" tabIndex={0} aria-label={`${t.qiPChart} · ${t.qiSignals}: ${data.signalCount}`} className="w-full overflow-x-auto overscroll-contain">
      <svg
        viewBox={`0 0 ${width} ${height}`}
        role="img"
        aria-label={`${t.qiPChart} · ${t.qiSignals}: ${data.signalCount}`}
        className="h-auto w-full min-w-[560px]"
      >
        <defs>
          <linearGradient id="qi-rate-area" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor="var(--accent)" stopOpacity="0.22" />
            <stop offset="100%" stopColor="var(--accent)" stopOpacity="0" />
          </linearGradient>
        </defs>
        {ticks.map((f) => (
          <g key={f}>
            <line
              x1={pad.left} x2={width - pad.right} y1={y(max * f)} y2={y(max * f)}
              stroke="var(--border)" strokeWidth={1} opacity={f === 0 ? 0.9 : 0.55}
            />
            <text
              x={pad.left - 8} y={y(max * f) + 3.5} textAnchor="end"
              fontSize="10" fill="var(--ink-3)" className="tnum"
            >{pct(max * f)}</text>
          </g>
        ))}
        {points.length > 1 ? (
          <>
            <polygon points={[...bandUpper, ...bandLower].join(' ')} fill="var(--warn)" opacity="0.08" />
            <polygon points={area} fill="url(#qi-rate-area)" />
            <polyline fill="none" stroke="var(--warn)" strokeWidth="1.25" strokeDasharray="5 4" opacity="0.85"
              strokeLinejoin="round" points={bandUpper.join(' ')} />
            <polyline fill="none" stroke="var(--warn)" strokeWidth="1.25" strokeDasharray="5 4" opacity="0.85"
              strokeLinejoin="round" points={bandLower.join(' ')} />
            <polyline fill="none" stroke="var(--ink-3)" strokeWidth="1" strokeDasharray="2 3" opacity="0.8"
              points={points.map((p, i) => `${x(i)},${y(p.centerLine ?? 0)}`).join(' ')} />
          </>
        ) : null}
        <polyline fill="none" stroke="var(--accent)" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round" points={line} />
        {points.map((p, i) => (
          <g key={p.weekStart}>
            {p.signal ? (
              <circle cx={x(i)} cy={y(p.rate ?? 0)} r={9} fill="var(--err)" opacity="0.16" />
            ) : null}
            <circle
              cx={x(i)} cy={y(p.rate ?? 0)} r={p.signal ? 5 : 3.4}
              fill={p.signal ? 'var(--err)' : 'var(--surface)'}
              stroke={p.signal ? 'var(--err)' : 'var(--accent)'} strokeWidth="2"
            >
              <title>{`${formatDate(`${p.weekStart}T12:00:00Z`, lang)} · ${pct(p.rate)} · n=${p.n}${p.signal ? ` · ${t.qiSignal}` : ''}`}</title>
            </circle>
          </g>
        ))}
        <text x={pad.left} y={height - 10} fontSize="10" fill="var(--ink-3)">{points[0]?.weekStart ? formatDate(`${points[0].weekStart}T12:00:00Z`, lang) : ''}</text>
        <text x={width - pad.right} y={height - 10} fontSize="10" fill="var(--ink-3)" textAnchor="end">{points.at(-1)?.weekStart ? formatDate(`${points.at(-1)!.weekStart}T12:00:00Z`, lang) : ''}</text>
      </svg>
      <div className="mt-2 flex flex-wrap items-center gap-1.5">
        <LegendChip swatch={<span className="inline-block h-0.5 w-4 rounded-full bg-[var(--accent)]" />}>{t.qiObservedRate}</LegendChip>
        <LegendChip swatch={<span className="inline-block h-0.5 w-4 border-t border-dashed border-[var(--ink-3)]" />}>{t.qiCenter}</LegendChip>
        <LegendChip swatch={<span className="inline-block h-0.5 w-4 border-t-2 border-dashed border-[var(--warn)]" />}>{t.qiControlLimits}</LegendChip>
        <LegendChip swatch={<span className="inline-block h-2 w-2 rounded-full bg-[var(--err)]" />}>{t.qiSignal}</LegendChip>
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

function InsightsPanel({
  data, selected, inspect, busy, review,
  reviewError, saved, orgId, lang,
}: {
  data: Report; selected: Insight | null; inspect: (key: string) => void; busy: boolean;
  review: (e: FormEvent, key: string, draft: ReviewDraft) => Promise<void>;
  reviewError: unknown; saved: boolean; orgId: string; lang: Lang;
}) {
  const { t } = useLang();
  if (data.insights.length === 0) {
    return <Section title={t.qiInvestigation} hint={t.qiInvestigationHint}><Empty>{t.qiNoPatterns}</Empty></Section>;
  }
  return (
    <div className="grid gap-3 lg:grid-cols-[1fr_1.25fr]">
      <Section title={t.qiPatternList} hint={t.qiPatternListHint}>
        <ul className="flex max-h-[55vh] flex-col gap-1 overflow-y-auto overscroll-contain pe-1 sm:max-h-[620px]">
          {data.insights.map((x) => (
            <li key={x.insightKey}>
              <button type="button" onClick={() => inspect(x.insightKey)}
                className={`min-h-[44px] w-full rounded-[var(--r-sm)] border p-2 text-start ${
                  selected?.insightKey === x.insightKey
                    ? 'border-[var(--accent)] bg-[var(--surface-tint)]' : 'border-[var(--border)]'
                }`}>
                <div className="flex flex-wrap items-center justify-between gap-1">
                  <span className="text-xs st-faint">{kindLabel(t, x.kind)}</span>
                  <Pill tone={stateTone(x.reviewState)}>{reviewStateLabel(t, x.reviewState)}</Pill>
                </div>
                <p className="text-sm font-semibold">{x.scopeLabel}</p>
                <p className="text-xs st-mute">{x.occurrenceCount}{x.denominator > 0 ? ` / ${x.denominator}` : ''} · {x.affectedCases} {t.qiCases}</p>
              </button>
            </li>
          ))}
        </ul>
      </Section>

      <div className="flex flex-col gap-3">
        {!selected ? <Empty>{t.qiSelectInsight}</Empty> : (
          <>
            <Section title={selected.scopeLabel} hint={kindLabel(t, selected.kind)}>
              <div className="grid grid-cols-2 gap-2 md:grid-cols-4">
                <Stat label={t.qiOccurrences} value={String(selected.occurrenceCount)} tone="info" />
                <Stat label={t.qiDenominator} value={String(selected.denominator)} tone="mute" />
                <Stat label={t.qiRate} value={pct(selected.rate)} tone="warn" />
                <Stat label={t.qiAffectedCases} value={String(selected.affectedCases)} tone="info" />
              </div>
              <p className="mt-2 text-xs st-mute">{t.qiEvidenceFor}: {selected.evidence.length}{selected.evidenceTruncated ? ' +' : ''}</p>
              <div className="mt-2"><EvidenceList orgId={orgId} evidence={selected.evidence} lang={lang} /></div>
              <p className="mt-2 text-xs st-mute">{t.qiNoCausation}</p>
              <p className="text-xs st-faint">{t.qiMethod}: {selected.methodVersion}</p>
            </Section>

            <Section title={t.qiReview} hint={t.qiReviewHint}>
              <InsightReviewForm
                key={selected.insightKey}
                insight={selected}
                data={data}
                busy={busy}
                review={review}
                reviewError={reviewError}
                saved={saved}
              />
              <p className="mt-2 text-xs st-mute">{t.qiReviewBoundary}</p>
            </Section>
          </>
        )}
      </div>
    </div>
  );
}

/** Review draft for exactly one insight. Mounted with `key={insightKey}` so a
 * changed selection (including the fallback when the selected key disappears
 * after a window change) starts from that row's saved review, never the
 * previous insight's draft. */
function InsightReviewForm({
  insight, data, busy, review, reviewError, saved,
}: {
  insight: Insight; data: Report; busy: boolean;
  review: (e: FormEvent, key: string, draft: ReviewDraft) => Promise<void>;
  reviewError: unknown; saved: boolean;
}) {
  const { t } = useLang();
  // Empty until the user (or an existing review) supplies a real state. Defaulting
  // to 'Reviewed' would present an unreviewed pattern as already reviewed and let a
  // save silently record a decision the user never made.
  const [state, setState] = useState(insight.reviewState ?? '');
  const [note, setNote] = useState(insight.note ?? '');
  const [linkedNcr, setLinkedNcr] = useState(insight.linkedNcrId ?? '');
  const [linkedAction, setLinkedAction] = useState(insight.linkedActionId ?? '');
  return (
    <form
      onSubmit={(e) => void review(e, insight.insightKey, { state, note, linkedNcr, linkedAction })}
      className="flex flex-col gap-2"
    >
      <Field label={t.qiReviewState}>
        <Select value={state} onChange={(e) => setState(e.target.value)}>
          <option value="" disabled>{t.qiNew}</option>
          <option value="Reviewed">{t.qiStateReviewed}</option>
          <option value="Investigating">{t.qiStateInvestigating}</option>
          <option value="Dismissed">{t.qiStateDismissed}</option>
        </Select>
      </Field>
      <Field label={t.qiNote}>
        <TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={2000} />
      </Field>
      <div className="grid gap-2 md:grid-cols-2">
        <Field label={t.qiLinkedNcr}>
          <Select value={linkedNcr} onChange={(e) => setLinkedNcr(e.target.value)}>
            <option value="">{t.qiNone}</option>
            {data.ncrOptions.map((x) => <option key={x.id} value={x.id}>{x.label}</option>)}
          </Select>
        </Field>
        <Field label={t.qiLinkedAction}>
          <Select value={linkedAction} onChange={(e) => setLinkedAction(e.target.value)}>
            <option value="">{t.qiNone}</option>
            {data.actionOptions.map((x) => <option key={x.id} value={x.id}>{x.label}</option>)}
          </Select>
        </Field>
      </div>
      {reviewError ? <ErrorBox error={reviewError} /> : null}
      {saved ? <p className="text-sm st-mute">{t.qiReviewSaved}</p> : null}
      <div><Button type="submit" disabled={busy || !state}>{t.qiSaveReview}</Button></div>
    </form>
  );
}

function DataQualityPanel({ data, metrics }: { data: Report; metrics: ReturnType<typeof useApi<MetricDef[]>> }) {
  const { t } = useLang();
  const c = data.coverage;
  return (
    <div className="flex flex-col gap-4">
      <Section title={t.qiCoverage} hint={t.qiCoverageHint}>
        <div className="grid grid-cols-2 gap-2 md:grid-cols-4">
          <Stat label={t.qiCoverageState} value={coverageLabel(t, c.state)} tone={c.state === 'MEASURABLE' ? 'ok' : c.state === 'MEASURABLE_WITH_LIMITATIONS' ? 'warn' : 'err'} />
          <Stat label={t.qiEligible} value={String(c.eligibleInspections)} tone="ok" />
          <Stat label={t.qiUsable} value={String(c.usableInspections)} tone={c.usableInspections === c.eligibleInspections ? 'ok' : 'warn'} />
          <Stat label={t.qiHistoricalDays} value={String(c.historicalDays)} tone="mute" />
          <Stat label={t.qiMissingTemplate} value={String(c.missingTemplateRevision)} tone={c.missingTemplateRevision > 0 ? 'warn' : 'ok'} />
          <Stat label={t.qiMissingTask} value={String(c.missingTaskLink)} tone={c.missingTaskLink > 0 ? 'warn' : 'ok'} />
          <Stat label={t.qiMissingResult} value={String(c.missingObservationResult)} tone={c.missingObservationResult > 0 ? 'warn' : 'ok'} />
          <Stat label={t.qiMissingEvidence} value={String(c.missingEvidence)} tone={c.missingEvidence > 0 ? 'warn' : 'ok'} />
          <Stat label={t.qiNcrMissingCategory} value={String(c.ncrMissingCategory)} tone={c.ncrMissingCategory > 0 ? 'warn' : 'ok'} />
          <Stat label={t.qiNcrMissingProcess} value={String(c.ncrMissingProcessLink)} tone={c.ncrMissingProcessLink > 0 ? 'warn' : 'ok'} />
          <Stat label={t.qiNcrMissingEquipment} value={String(c.ncrMissingEquipmentLink)} tone={c.ncrMissingEquipmentLink > 0 ? 'warn' : 'ok'} />
          <Stat label={t.qiNcrMissingMaterial} value={String(c.ncrMissingMaterialLink)} tone={c.ncrMissingMaterialLink > 0 ? 'warn' : 'ok'} />
          <Stat label={t.qiReworkUnlinked} value={String(c.reworkWithoutNcr)} tone={c.reworkWithoutNcr > 0 ? 'warn' : 'ok'} />
          <Stat label={t.qiRowCap} value={String(data.rowCap)} tone="mute" />
        </div>
        <p className="mt-2 text-xs st-mute">{c.observationRangeNote}</p>
        <ul className="mt-2 list-disc ps-4 text-xs st-mute">
          {data.limitations.map((x) => <li key={x}>{limitationLabel(t, x)}</li>)}
        </ul>
      </Section>

      <Section title={t.qiMetricCatalog} hint={t.qiMetricCatalogHint}>
        {metrics.loading && !metrics.data ? <Skeleton lines={3} /> : metrics.error ? (
          <ErrorBox error={metrics.error} onRetry={metrics.refresh} />
        ) : (
          <div className="flex flex-col gap-2">
            {(metrics.data ?? []).map((m) => (
              <div key={m.key} className="relative overflow-hidden rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2.5 ps-3.5">
                <span aria-hidden className="absolute inset-y-0 start-0 w-[3px] bg-[var(--info)]" />
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <p className="font-semibold">{m.name}</p>
                  <span className="tnum max-w-full break-words rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2 py-0.5 text-[10px] st-faint [overflow-wrap:anywhere]" dir="ltr">{m.key} · {m.unit}</span>
                </div>
                <p className="mt-0.5 text-xs st-mute">{m.formula}</p>
                <p className="text-xs st-faint">{t.qiNumerator}: {m.numerator} · {t.qiDenominator}: {m.denominator}</p>
                <p className="text-xs st-faint">{t.qiExclusions}: {m.exclusions} · {t.qiLimitations}: {m.limitations}</p>
              </div>
            ))}
          </div>
        )}
      </Section>
    </div>
  );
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

/** Pill segmented control with a sliding active indicator (RTL-safe). Wraps on
 *  narrow viewports instead of hiding trailing tabs in a scroll strip, so the
 *  indicator is measured in both axes. */
function SegmentedTabs<T extends string>({ ariaLabel, value, items, onChange }: {
  ariaLabel: string;
  value: T;
  items: { id: T; label: string }[];
  onChange: (next: T) => void;
}) {
  const trackRef = useRef<HTMLDivElement | null>(null);
  const activeRef = useRef<HTMLButtonElement | null>(null);
  const [box, setBox] = useState({ left: 0, top: 0, width: 0, height: 0 });

  // Measured after every render so label/font-width changes and wrapped rows
  // keep the pill aligned; state is guarded so re-measuring cannot loop.
  useLayoutEffect(() => {
    const measure = () => {
      const el = activeRef.current;
      const track = trackRef.current;
      if (!el || !track) return;
      const t = track.getBoundingClientRect();
      const r = el.getBoundingClientRect();
      const next = {
        left: r.left - t.left - track.clientLeft,
        top: r.top - t.top - track.clientTop,
        width: r.width,
        height: r.height,
      };
      setBox((prev) => (prev.left === next.left && prev.top === next.top
        && prev.width === next.width && prev.height === next.height ? prev : next));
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
      className="relative mb-4 flex flex-wrap gap-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-1 shadow-[var(--shadow-1)]"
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
      {box.height > 0 ? (
        <span
          aria-hidden
          className="pointer-events-none absolute rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)] transition-[left,top,width,height] duration-200 ease-[var(--ease-out)] motion-reduce:transition-none"
          style={{ left: box.left, top: box.top, width: box.width, height: box.height }}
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
