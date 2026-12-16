// Feature 41: Customer Success Intelligence workspace. One page, twelve
// canonical components, all numbers from the single authorized API
// (orgs/{id}/analytics/customer-success/*). No metric is computed in the
// browser; charts are accessible SVG bars over the returned trend points.

import { useMemo, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { useLang, type Lang } from '../i18n/lang';
import { formatCount, formatDate, formatDateOnly, formatDateTime } from '../i18n/format';
import { ApiError } from '../api/client';
import {
  Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Section, Select, Skeleton, TableCaption,
} from '../components/ui';
import { DateInput } from '../components/DateInput';
import { useApi } from '../components/useApi';

/** A 403 from a customer-success endpoint is a permission denial, never a
 *  generic fetch failure. Callers render the denied copy inside an Empty
 *  instead of an ErrorBox. */
function isForbidden(error: unknown): boolean {
  return error instanceof ApiError && error.problem.status === 403;
}

interface TrendPoint {
  periodStart: string; submitted: number; completed: number; complaints: number; feedback: number;
}
interface OrderTrendSummary {
  submitted: number; accepted: number; completed: number; delivered: number;
  rejected: number; cancelled: number; awaitingAcceptance: number; revised: number;
}
interface InteractionSummary {
  clinicMessages: number; labMessages: number; clinicTickets: number;
  openTickets: number; medianFirstResponseHours?: number | null;
  firstResponseSamples: number; missingResponseStampsExcluded: number;
}
interface SatisfactionSummary {
  feedbackCount: number; averageScore?: number | null; lowScoreCount: number;
  note?: string | null; insufficient: boolean;
}
interface ComplaintSummary {
  total: number; open: number; resolved: number; complaintCategory: number;
  resolutionRatePercent?: number | null; missingResolvedStamps: number;
}
interface QualitySummary {
  reworkTasks: number; completedCasesInWindow: number;
  onTimeCompletionPercent?: number | null; onTimeCompletionSamples: number;
  onTimeDeliveryPercent?: number | null; onTimeDeliverySamples: number;
  missingDueDateExcluded: number; note?: string | null;
}
interface DelaySummary {
  currentlyOverdue: number; completedLate: number; deliveredLate: number;
  averageLatenessDays?: number | null; latenessSamples: number; activeDelayClinics: number;
}
interface RetentionSummary {
  active: number; new: number; inactive: number; reactivated: number;
  atRisk: number; insufficientData: number;
}
interface SegmentCount { segment: string; count: number }
interface FollowUpItem {
  clinicId: string; clinicName: string; segment: string; rank: number; reasons: string[];
}
interface DataQualityStatus {
  lastSourceEventAtUtc?: string | null; computedAtUtc: string; metricVersion: number;
  clinicCapHit: number; caseCapHit: number; eventCapHit: number; noteCapHit: number;
  ticketCapHit: number; feedbackCapHit: number; shipmentCapHit: number;
  excludedMissingStamps: number; clockNote: string;
}
interface Overview {
  from: string; to: string; windowDays: number;
  orders: OrderTrendSummary; interactions: InteractionSummary;
  satisfaction: SatisfactionSummary; complaints: ComplaintSummary;
  quality: QualitySummary; delays: DelaySummary; retention: RetentionSummary;
  segments: SegmentCount[]; trend: TrendPoint[]; followUps: FollowUpItem[];
  dataQuality: DataQualityStatus;
}
interface ClinicRow {
  clinicId: string; clinicName: string; accountStatus?: string | null; segment: string;
  submittedInWindow: number; openComplaints: number; openTickets: number;
  lowFeedback: number; currentlyOverdue: number; daysSinceLastSubmission?: number | null;
  followUpRank: number; reasons: string[];
}
interface SegmentHistoryPoint { segment: string; evaluatedOn: string; reasonFlags: string }
interface ClinicDetail {
  summary: ClinicRow; trend: TrendPoint[];
  segmentHistory: SegmentHistoryPoint[]; contributingRecords: string[];
}

function isoDate(d: Date): string {
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, '0');
  const day = String(d.getDate()).padStart(2, '0');
  return `${y}-${m}-${day}`;
}

function defaultRange(): { from: string; to: string } {
  const to = new Date();
  const from = new Date();
  from.setDate(from.getDate() - 89);
  return { from: isoDate(from), to: isoDate(to) };
}

function segLabel(t: Record<string, string>, code: string): string {
  return t[`csSegment_${code}`] ?? code;
}

function reasonLabel(t: Record<string, string>, code: string): string {
  return t[`csReason_${code}`] ?? code;
}

function fmtPct(value: number | null | undefined, lang: Lang): string {
  if (value === null || value === undefined) return '—';
  return `${formatCount(Math.round(value), lang)}%`;
}

export function CustomerSuccessWorkspace() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [range, setRange] = useState(defaultRange);
  const [segment, setSegment] = useState('');

  const query = `/orgs/${orgId}/analytics/customer-success/overview?from=${range.from}&to=${range.to}`;
  const overview = useApi<Overview>(orgId ? query : null);
  const clinicsQuery =
    `/orgs/${orgId}/analytics/customer-success/clinics?from=${range.from}&to=${range.to}` +
    `${segment ? `&segment=${encodeURIComponent(segment)}` : ''}&page=1&pageSize=200`;
  const clinics = useApi<ClinicRow[]>(orgId ? clinicsQuery : null);
  // Clinic selection lives in the URL (Reports stmtClinic pattern):
  // refresh- and share-safe, and the analytics detail reloads from the same
  // address. State-only selection would break the back button and could not
  // be deep-linked.
  const [params, setParams] = useSearchParams();
  const selected = params.get('csClinic');
  function setSelected(next: string | null) {
    const draft = new URLSearchParams(params);
    if (next) draft.set('csClinic', next);
    else draft.delete('csClinic');
    setParams(draft);
  }
  const detail = useApi<ClinicDetail>(selected
    ? `/orgs/${orgId}/analytics/customer-success/clinics/${selected}?from=${range.from}&to=${range.to}`
    : null);

  const trendMax = useMemo(() => {
    const m = Math.max(1, ...(overview.data?.trend ?? []).map((p) =>
      Math.max(p.submitted, p.completed, p.complaints, p.feedback)));
    return m;
  }, [overview.data]);

  function resetFilters() {
    setRange(defaultRange());
    setSegment('');
    setSelected(null);
  }

  return (
    <Page title={t.csTitle} eyebrow={t.csEyebrow} description={t.csHint}>
      <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-end gap-2">
        <Field label={t.csFrom}>
          <DateInput  value={range.from} max={range.to} dir="ltr" className="tnum"
            onChange={(e) => setRange((r) => ({ ...r, from: e.target.value }))} aria-label={t.csFrom} />
        </Field>
        <Field label={t.csTo}>
          <DateInput  value={range.to} min={range.from} dir="ltr" className="tnum"
            onChange={(e) => setRange((r) => ({ ...r, to: e.target.value }))} aria-label={t.csTo} />
        </Field>
        <Field label={t.csSegment}>
          <Select value={segment} onChange={(e) => setSegment(e.target.value)} aria-label={t.csSegment} className="!w-auto">
            <option value="">{t.csAllSegments}</option>
            {(overview.data?.segments ?? []).map((s) => (
              <option key={s.segment} value={s.segment}>{segLabel(t as unknown as Record<string, string>, s.segment)}</option>
            ))}
          </Select>
        </Field>
        <SecondaryButton type="button" onClick={resetFilters}>{t.csReset}</SecondaryButton>
      </div>

      {overview.loading && !overview.data ? <Skeleton lines={6} /> : null}
      {overview.error && !overview.data ? (
        isForbidden(overview.error) ? (
          <Empty title={t.csTitle}>{t.errForbidden}</Empty>
        ) : (
          <ErrorBox error={overview.error} onRetry={overview.refresh} />
        )
      ) : null}
      {overview.data ? (
        <OverviewSections
          o={overview.data} trendMax={trendMax}
          onOpenClinic={(id) => setSelected(id)}
        />
      ) : null}

      <Section title={t.csClinics} hint={t.csWindowDays.replace('{days}', formatCount(overview.data?.windowDays ?? 90, lang))}>
        {clinics.loading && !clinics.data ? <Skeleton lines={3} /> : clinics.error && !clinics.data ? (
          isForbidden(clinics.error) ? (
            <Empty title={t.csClinics}>{t.errForbidden}</Empty>
          ) : (
            <ErrorBox error={clinics.error} onRetry={clinics.refresh} />
          )
        ) : !clinics.data || clinics.data.length === 0 ? <Empty title={t.csClinics}>{t.csClinicEmpty}</Empty> : (
          <div className="overflow-x-auto" role="region" tabIndex={0} aria-label={t.csClinics}>
            <table className="w-full border-collapse text-xs">
              <TableCaption>{t.csClinics}</TableCaption>
              <thead>
                <tr className="border-b border-[var(--border)] text-start">
                  <th scope="col" className="pe-2 py-1 text-start">{t.csClinic}</th>
                  <th scope="col" className="pe-2 py-1 text-start">{t.csClinicSegment}</th>
                  <th scope="col" className="pe-2 py-1 text-end">{t.csClinicSubmitted}</th>
                  <th scope="col" className="pe-2 py-1 text-end">{t.csClinicOpenComplaints}</th>
                  <th scope="col" className="pe-2 py-1 text-end">{t.csClinicOpenTickets}</th>
                  <th scope="col" className="pe-2 py-1 text-end">{t.csClinicLowFeedback}</th>
                  <th scope="col" className="pe-2 py-1 text-end">{t.csClinicOverdue}</th>
                  <th scope="col" className="pe-2 py-1 text-end">{t.csClinicDaysSince}</th>
                  <th scope="col" className="pe-2 py-1 text-end">{t.csClinicRank}</th>
                  <th scope="col" className="py-1 text-end">{t.csClinicReasons}</th>
                </tr>
              </thead>
              <tbody>
                {clinics.data.map((c) => (
                  <tr key={c.clinicId} className="border-b border-[var(--border)] align-top">
                    <td className="pe-2 py-1.5">
                      <button type="button" onClick={() => setSelected(c.clinicId)}
                        aria-expanded={selected === c.clinicId}
                        className="inline-flex min-h-[44px] items-center font-semibold underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)]">
                        {c.clinicName}
                      </button>
                    </td>
                    <td className="pe-2 py-1.5"><Pill tone={c.segment === 'at-risk' ? 'err' : c.segment === 'inactive' ? 'warn' : 'mute'}>{segLabel(t, c.segment)}</Pill></td>
                    <td className="tnum pe-2 py-1.5 text-end">{formatCount(c.submittedInWindow, lang)}</td>
                    <td className="tnum pe-2 py-1.5 text-end">{formatCount(c.openComplaints, lang)}</td>
                    <td className="tnum pe-2 py-1.5 text-end">{formatCount(c.openTickets, lang)}</td>
                    <td className="tnum pe-2 py-1.5 text-end">{formatCount(c.lowFeedback, lang)}</td>
                    <td className="tnum pe-2 py-1.5 text-end">{formatCount(c.currentlyOverdue, lang)}</td>
                    <td className="tnum pe-2 py-1.5 text-end">{c.daysSinceLastSubmission === null || c.daysSinceLastSubmission === undefined ? '—' : formatCount(c.daysSinceLastSubmission, lang)}</td>
                    <td className="tnum pe-2 py-1.5 text-end">{formatCount(c.followUpRank, lang)}</td>
                    <td className="py-1.5 text-end">{c.reasons.map((r) => reasonLabel(t, r)).join(' · ') || '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Section>

      {selected ? (
        <Section title={t.csClinicDetail} hint={t.csClinicDetailHint}>
          {detail.loading && !detail.data ? <Skeleton lines={3} /> : null}
          {detail.error && !detail.data ? (
            isForbidden(detail.error) ? (
              <Empty title={t.csClinicDetail}>{t.errForbidden}</Empty>
            ) : (
              <ErrorBox error={detail.error} onRetry={detail.refresh} />
            )
          ) : null}
          {detail.data ? (
            <div className="flex flex-col gap-3">
              <p className="text-sm">
                <Link to={`/org/${orgId}/clinics/${selected}`} className="font-semibold underline-offset-4 hover:underline">
                  {detail.data.summary.clinicName}
                </Link>
                {' · '}<Pill tone="info">{segLabel(t, detail.data.summary.segment)}</Pill>
              </p>
              <p className="text-xs st-mute">{t.csClinicContributing}: {
                detail.data.contributingRecords.map((r) => reasonLabel(t, r)).join(' · ') || '—'}</p>
              {detail.data.trend.length > 0 ? <MiniBars points={detail.data.trend} max={trendMax} /> : null}
              <p className="text-xs font-bold">{t.csClinicHistory}</p>
              {detail.data.segmentHistory.length === 0 ? <Empty title={t.csClinicHistory}>{t.csNoHistory}</Empty> : (
                <ul className="flex flex-col gap-1">
                  {detail.data.segmentHistory.map((h, i) => (
                    <li key={`${h.evaluatedOn}-${i}`} className="tnum flex items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-2 py-1 text-xs">
                      <Pill tone="mute">{segLabel(t, h.segment)}</Pill>
                      <span className="st-faint"><span dir="ltr">{formatDate(h.evaluatedOn, lang)}</span>{h.reasonFlags ? ` · ${h.reasonFlags.split(';').map((r) => reasonLabel(t, r.trim())).join(' · ')}` : ''}</span>
                    </li>
                  ))}
                </ul>
              )}
            </div>
          ) : null}
        </Section>
      ) : null}
      </div>
    </Page>
  );
}

function OverviewSections({ o, trendMax, onOpenClinic }: {
  o: Overview; trendMax: number; onOpenClinic: (id: string) => void;
}) {
  const { t, lang } = useLang();
  const tStr = t as unknown as Record<string, string>;
  return (
    <>
      <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
        <KpiSection title={t.csOrders}>
          <Kpi label={t.csOrdersSubmitted} value={formatCount(o.orders.submitted, lang)} />
          <Kpi label={t.csOrdersAccepted} value={formatCount(o.orders.accepted, lang)} />
          <Kpi label={t.csOrdersCompleted} value={formatCount(o.orders.completed, lang)} />
          <Kpi label={t.csOrdersDelivered} value={formatCount(o.orders.delivered, lang)} />
          <Kpi label={t.csOrdersRejected} value={formatCount(o.orders.rejected, lang)} />
          <Kpi label={t.csOrdersCancelled} value={formatCount(o.orders.cancelled, lang)} />
          <Kpi label={t.csOrdersAwaiting} value={formatCount(o.orders.awaitingAcceptance, lang)} />
          <Kpi label={t.csOrdersRevised} value={formatCount(o.orders.revised, lang)} />
        </KpiSection>
        <KpiSection title={t.csInteractions}>
          <Kpi label={t.csMsgClinic} value={formatCount(o.interactions.clinicMessages, lang)} />
          <Kpi label={t.csMsgLab} value={formatCount(o.interactions.labMessages, lang)} />
          <Kpi label={t.csTicketsClinic} value={formatCount(o.interactions.clinicTickets, lang)} />
          <Kpi label={t.csTicketsOpen} value={formatCount(o.interactions.openTickets, lang)} />
          <Kpi label={t.csMedianResponse}
            value={o.interactions.medianFirstResponseHours === null || o.interactions.medianFirstResponseHours === undefined
              ? '—' : `${formatCount(Math.round(o.interactions.medianFirstResponseHours * 10) / 10, lang)} ${t.csHours}`} />
        </KpiSection>
        <KpiSection title={t.csSatisfaction}>
          <Kpi label={t.csFeedbackCount} value={formatCount(o.satisfaction.feedbackCount, lang)} />
          <Kpi label={t.csAvgScore}
            value={o.satisfaction.averageScore === null || o.satisfaction.averageScore === undefined
              ? '—' : formatCount(Math.round(o.satisfaction.averageScore * 100) / 100, lang)} />
          <Kpi label={t.csLowScore} value={formatCount(o.satisfaction.lowScoreCount, lang)} />
          {o.satisfaction.note ? <p className="text-[11px] st-warn">{t.csSampleNote}</p> : null}
          {o.satisfaction.insufficient ? <p className="text-[11px] st-mute">{t.csNoFeedback}</p> : null}
        </KpiSection>
        <KpiSection title={t.csComplaints}>
          <Kpi label={t.csComplaintsTotal} value={formatCount(o.complaints.total, lang)} />
          <Kpi label={t.csComplaintsOpen} value={formatCount(o.complaints.open, lang)} />
          <Kpi label={t.csComplaintsResolved} value={formatCount(o.complaints.resolved, lang)} />
          <Kpi label={t.csResolutionRate} value={fmtPct(o.complaints.resolutionRatePercent, lang)} />
        </KpiSection>
        <KpiSection title={t.csQuality}>
          <Kpi label={t.csRework} value={formatCount(o.quality.reworkTasks, lang)} />
          <Kpi label={t.csOnTimeCompletion} value={fmtPct(o.quality.onTimeCompletionPercent, lang)}
            hint={o.quality.onTimeCompletionSamples > 0 ? `n=${formatCount(o.quality.onTimeCompletionSamples, lang)}` : undefined} />
          <Kpi label={t.csOnTimeDelivery} value={fmtPct(o.quality.onTimeDeliveryPercent, lang)}
            hint={o.quality.onTimeDeliverySamples > 0 ? `n=${formatCount(o.quality.onTimeDeliverySamples, lang)}` : undefined} />
          {o.quality.note ? <p className="text-[11px] st-faint">{t.csQualityNote}</p> : null}
        </KpiSection>
        <KpiSection title={t.csDelays}>
          <Kpi label={t.csOverdueNow} value={formatCount(o.delays.currentlyOverdue, lang)} tone="warn" />
          <Kpi label={t.csCompletedLate} value={formatCount(o.delays.completedLate, lang)} />
          <Kpi label={t.csDeliveredLate} value={formatCount(o.delays.deliveredLate, lang)} />
          <Kpi label={t.csAvgLateness}
            value={o.delays.averageLatenessDays === null || o.delays.averageLatenessDays === undefined
              ? '—' : formatCount(Math.round(o.delays.averageLatenessDays * 10) / 10, lang)} />
        </KpiSection>
        <KpiSection title={t.csRetention}>
          <Kpi label={t.csRetActive} value={formatCount(o.retention.active, lang)} />
          <Kpi label={t.csRetNew} value={formatCount(o.retention.new, lang)} />
          <Kpi label={t.csRetInactive} value={formatCount(o.retention.inactive, lang)} />
          <Kpi label={t.csRetReactivated} value={formatCount(o.retention.reactivated, lang)} />
          <Kpi label={t.csRetAtRisk} value={formatCount(o.retention.atRisk, lang)} tone="warn" />
          <Kpi label={t.csRetInsufficient} value={formatCount(o.retention.insufficientData, lang)} />
          <p className="text-[11px] st-faint">{t.csRetNote}</p>
        </KpiSection>
        <KpiSection title={t.csSegments}>
          {o.segments.map((s) => (
            <Kpi key={s.segment} label={segLabel(tStr, s.segment)} value={formatCount(s.count, lang)} />
          ))}
        </KpiSection>
        <KpiSection title={t.csDataQuality}>
          <Kpi label={t.csComputedAt} value={o.dataQuality.computedAtUtc
            ? formatDateTime(o.dataQuality.computedAtUtc, lang) : '—'} />
          <Kpi label={t.csLastSource} value={o.dataQuality.lastSourceEventAtUtc
            ? formatDateTime(o.dataQuality.lastSourceEventAtUtc, lang) : '—'} />
          <Kpi label={t.csMetricVersion} value={formatCount(o.dataQuality.metricVersion, lang)} />
          <Kpi label={t.csExcluded} value={formatCount(o.dataQuality.excludedMissingStamps, lang)} />
          <p className="text-[11px] st-faint">{t.csClockNote}</p>
        </KpiSection>
      </div>

      {o.trend.length > 0 ? (
        <Section title={t.csTrend} hint={t.csTrendHint}>
          <MiniBars points={o.trend} max={trendMax} />
        </Section>
      ) : (
        <Section title={t.csTrend} hint={t.csTrendHint}>
          <Empty title={t.csTrend}>{t.empty}</Empty>
        </Section>
      )}

      <Section title={t.csFollowUps} hint={t.csFollowUpsHint}>
        {o.followUps.length === 0 ? <Empty title={t.csFollowUps}>{t.csFollowUpEmpty}</Empty> : (
          <ul className="flex flex-col gap-2">
            {o.followUps.map((f) => (
              <li key={f.clinicId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-sm">
                <button type="button" onClick={() => onOpenClinic(f.clinicId)}
                  className="inline-flex min-h-[44px] min-w-0 items-center truncate font-semibold underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)]">
                  {f.clinicName}
                </button>
                <span className="flex flex-wrap items-center gap-1.5">
                  <Pill tone={f.segment === 'at-risk' ? 'err' : 'warn'}>{segLabel(tStr, f.segment)}</Pill>
                  {f.reasons.map((r) => <Pill key={r} tone="mute">{reasonLabel(tStr, r)}</Pill>)}
                </span>
              </li>
            ))}
          </ul>
        )}
      </Section>
    </>
  );
}

function KpiSection({ title, children }: { title: string; children: React.ReactNode }) {
  const { t } = useLang();
  return (
    <Section title={title} hint={t.csKpiHint}>
      <dl className="grid grid-cols-2 gap-1.5">{children}</dl>
    </Section>
  );
}

function Kpi({ label, value, hint, tone }: {
  label: string; value: string; hint?: string; tone?: 'warn' | 'ok' | 'err';
}) {
  return (
    <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-1.5">
      <dt className="text-[11px] st-mute">{label}{hint ? <span className="tnum ms-1 st-faint">{hint}</span> : null}</dt>
      <dd className={`tnum mt-0.5 text-sm font-bold ${
        tone === 'warn' ? 'st-warn' : tone === 'err' ? 'st-err' : tone === 'ok' ? 'st-ok' : ''}`}>{value}</dd>
    </div>
  );
}

function MiniBars({ points, max }: { points: TrendPoint[]; max: number }) {
  const { t, lang } = useLang();
  return (
    <div role="img" aria-label={t.csTrend}>
      <div className="flex flex-wrap items-end gap-x-3 gap-y-4">
        {points.map((p) => (
          <div key={p.periodStart} className="flex flex-col items-center gap-1" title={`${formatDateOnly(p.periodStart, lang)}: ${t.csTrendSubmitted} ${formatCount(p.submitted, lang)} · ${t.csTrendCompleted} ${formatCount(p.completed, lang)} · ${t.csTrendComplaints} ${formatCount(p.complaints, lang)} · ${t.csTrendFeedback} ${formatCount(p.feedback, lang)}`}>
            <div className="flex h-24 items-end gap-0.5">
              <Bar value={p.submitted} max={max} tone="accent" />
              <Bar value={p.completed} max={max} tone="ok" />
              <Bar value={p.complaints} max={max} tone="err" />
              <Bar value={p.feedback} max={max} tone="warn" />
            </div>
            <span className="tnum text-[10px] st-faint" dir="ltr">{formatCount(Number(p.periodStart.slice(5, 7)), lang)}/{formatCount(Number(p.periodStart.slice(8, 10)), lang)}</span>
          </div>
        ))}
      </div>
      <div className="mt-2 flex flex-wrap gap-3 text-[11px] st-mute">
        <span><i aria-hidden className="me-1 inline-block h-2 w-2 rounded-sm bg-[var(--accent)]" />{t.csTrendSubmitted}</span>
        <span><i aria-hidden className="me-1 inline-block h-2 w-2 rounded-sm bg-[var(--ok)]" />{t.csTrendCompleted}</span>
        <span><i aria-hidden className="me-1 inline-block h-2 w-2 rounded-sm bg-[var(--err)]" />{t.csTrendComplaints}</span>
        <span><i aria-hidden className="me-1 inline-block h-2 w-2 rounded-sm bg-[var(--warn)]" />{t.csTrendFeedback}</span>
      </div>
    </div>
  );
}

function Bar({ value, max, tone }: { value: number; max: number; tone: 'accent' | 'ok' | 'err' | 'warn' }) {
  const height = value <= 0 ? 2 : Math.max(3, Math.round((value / max) * 88));
  const cls = tone === 'ok' ? 'bg-[var(--ok)]' : tone === 'err' ? 'bg-[var(--err)]' : tone === 'warn' ? 'bg-[var(--warn)]' : 'bg-[var(--accent)]';
  return (
    <span aria-hidden className={`w-2.5 rounded-sm ${cls}`} style={{ height: `${height}px` }} />
  );
}
