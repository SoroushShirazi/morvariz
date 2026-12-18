// Module 06: workforce overview — KPIs, capacity snapshot, alerts, coverage
// risk, recent activity and documented definitions. Read-only.

import { RefreshCw } from 'lucide-react';
import { useApi } from '../useApi';
import { SecondaryButton, Section, Skeleton, ErrorBox, Pill, Empty } from '../ui';
import { useLang } from '../../i18n/lang';
import { formatCount, formatDateTime } from '../../i18n/format';
import type { WorkforceOverviewView } from './workforceTypes';
import { MetricTile, StatusPill, SubHeading } from './workforceBits';
import { severityTone } from './workforceUi';

export function WorkforceOverviewTab({ orgId, onOpenTab }: {
  orgId: string;
  onOpenTab: (tab: 'people' | 'competencies' | 'certifications' | 'availability' | 'insights' | 'settings') => void;
}) {
  const { t, lang } = useLang();
  const overview = useApi<WorkforceOverviewView>(`/orgs/${orgId}/workforce/overview`);
  const data = overview.data;

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="text-xs st-mute tnum">
          {data?.generatedAtUtc ? t.wf_generatedAt.replace('{date}', formatDateTime(data.generatedAtUtc, lang)) : ''}
        </div>
        <SecondaryButton type="button" onClick={overview.refresh}>
          <RefreshCw size={14} aria-hidden="true" />{t.wf_refresh}
        </SecondaryButton>
      </div>

      {overview.loading && !data ? <Skeleton lines={6} /> : null}
      {overview.error ? <ErrorBox error={overview.error} onRetry={overview.refresh} /> : null}
      {data ? (
        <>
          <div className="grid min-w-0 grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-4">
            <MetricTile label={t.wf_ov_totalMembers} value={formatCount(data.totalMembers, lang)} />
            <MetricTile label={t.wf_ov_activeTechs} value={formatCount(data.activeTechnicians, lang)} />
            <MetricTile label={t.wf_ov_availableNow} value={formatCount(data.availableNow, lang)} />
            <MetricTile label={t.wf_ov_unavailableNow} value={formatCount(data.unavailableNow, lang)} />
            <MetricTile label={t.wf_ov_pendingDeclarations} value={formatCount(data.pendingDeclarations, lang)} />
            <MetricTile label={t.wf_ov_pendingAssessments} value={formatCount(data.pendingAssessments, lang)} />
            <MetricTile label={t.wf_ov_verifiedSkills} value={formatCount(data.verifiedCompetencies, lang)} />
            <MetricTile label={t.wf_ov_expiringCerts} value={formatCount(data.expiringCertifications, lang)} />
            <MetricTile label={t.wf_ov_expiredCerts} value={formatCount(data.expiredCertifications, lang)} />
            <MetricTile label={t.wf_ov_openRevalidations} value={formatCount(data.openRevalidations, lang)} />
            <MetricTile label={t.wf_ov_plans} value={formatCount(data.activeDevelopmentPlans, lang)} />
            <MetricTile label={t.wf_ov_overdueMilestones} value={formatCount(data.overdueDevelopmentMilestones, lang)} />
          </div>

          <div className="grid min-w-0 gap-4 lg:grid-cols-2">
            <Section
              title={t.wf_ov_capacity}
              hint={t.wf_ov_capacityHint}
              action={<button type="button" onClick={() => onOpenTab('insights')} className="min-h-[44px] rounded-[var(--r-sm)] px-2 text-xs font-semibold text-[var(--accent-ink)] underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">{t.wf_tab_insights}</button>}
            >
              <div className="grid min-w-0 grid-cols-2 gap-2 sm:grid-cols-3">
                <MetricTile label={t.wf_ov_available} value={<span className="tnum">{formatCount(data.capacity.availableMinutes, lang)}</span>} hint={t.wf_minutes} />
                <MetricTile label={t.wf_ov_planned} value={<span className="tnum">{formatCount(data.capacity.plannedMinutes, lang)}</span>} hint={t.wf_minutes} />
                <MetricTile label={t.wf_ov_actual} value={<span className="tnum">{formatCount(data.capacity.actualRecordedMinutes, lang)}</span>} hint={t.wf_minutes} />
                <MetricTile label={t.wf_ov_remaining} value={<span className="tnum">{formatCount(data.capacity.remainingMinutes, lang)}</span>} hint={t.wf_minutes} />
                <MetricTile label={t.wf_ov_overloaded} value={<span className="tnum">{formatCount(data.capacity.overloadedMinutes, lang)}</span>} hint={t.wf_minutes} />
                <MetricTile label={t.wf_cap_plannedUtil} value={<span className="tnum">{data.capacity.plannedUtilizationPercent == null ? '—' : `${Math.round(data.capacity.plannedUtilizationPercent)}%`}</span>} />
              </div>
              <p className="mt-2 text-xs st-mute">{t.wf_cap_note}</p>
            </Section>

            <Section
              title={t.wf_ov_coverage}
              action={<StatusPill code={data.overallCoverageRisk} />}
            >
              <div className="flex min-w-0 flex-col gap-3">
                <div className="min-w-0">
                  <SubHeading>{t.wf_ov_gaps}</SubHeading>
                  {data.coverageGaps.length === 0 ? (
                    <p className="text-sm st-mute">{t.wf_ov_noGaps}</p>
                  ) : (
                    <ul className="flex min-w-0 flex-col gap-2">
                      {data.coverageGaps.slice(0, 5).map((gap, i) => (
                        <li key={`${gap.code}-${i}`} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
                          <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                            <Pill tone={severityTone(gap.severity)}>{gap.severity}</Pill>
                            <StatusPill code={gap.riskCategory} />
                            <span className="break-words text-sm font-semibold" dir="auto">
                              {gap.skillName || gap.operationName || gap.requirementName || gap.code}
                            </span>
                          </div>
                          <p className="mt-1 break-words text-xs st-mute" dir="auto">{gap.reason}</p>
                        </li>
                      ))}
                    </ul>
                  )}
                </div>
                <div className="min-w-0">
                  <SubHeading>{t.wf_ov_operations}</SubHeading>
                  {data.operationCoverage.length === 0 ? (
                    <p className="text-sm st-mute">{t.wf_empty}</p>
                  ) : (
                    <ul className="flex min-w-0 flex-col gap-1.5">
                      {data.operationCoverage.slice(0, 5).map((op) => (
                        <li key={op.operationKey} className="flex min-w-0 flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-1.5 text-sm">
                          <span className="min-w-0 break-words font-semibold" dir="auto">{op.operationName}</span>
                          <span className="flex items-center gap-1.5">
                            <span className="text-xs st-mute tnum">{formatCount(op.availableTechnicianCount, lang)} / {formatCount(op.qualifiedTechnicianCount, lang)}</span>
                            <StatusPill code={op.coverageRisk} />
                          </span>
                        </li>
                      ))}
                    </ul>
                  )}
                </div>
              </div>
            </Section>
          </div>

          <Section title={t.wf_ov_alerts} action={<button type="button" onClick={() => onOpenTab('settings')} className="min-h-[44px] rounded-[var(--r-sm)] px-2 text-xs font-semibold text-[var(--accent-ink)] underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">{t.wf_tab_settings}</button>}>
            {data.alerts.length === 0 ? (
              <Empty>{t.wf_ov_noAlerts}</Empty>
            ) : (
              <ul className="flex min-w-0 flex-col gap-2">
                {data.alerts.map((alert, i) => (
                  <li key={`${alert.code}-${i}`} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                    <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                      <Pill tone={severityTone(alert.severity)}>{alert.severity}</Pill>
                      <span className="break-words text-sm font-semibold" dir="auto">{alert.title}</span>
                    </div>
                    <p className="mt-1 break-words text-xs st-mute" dir="auto">{alert.detail}</p>
                    {alert.suggestedAction ? (
                      <p className="mt-1 break-words text-xs" dir="auto">{alert.suggestedAction}</p>
                    ) : null}
                  </li>
                ))}
              </ul>
            )}
          </Section>

          {data.sourceWarnings.length > 0 ? (
            <Section title={t.wf_ov_sourceWarnings}>
              <ul className="flex min-w-0 flex-col gap-1.5 text-sm">
                {data.sourceWarnings.map((w, i) => (
                  <li key={i} className="min-w-0 break-words rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-1.5 [overflow-wrap:anywhere]" dir="auto">{w}</li>
                ))}
              </ul>
            </Section>
          ) : null}

          <div className="grid min-w-0 gap-4 lg:grid-cols-2">
            <Section title={t.wf_ov_recent}>
              {data.recentActivity.length === 0 ? (
                <p className="text-sm st-mute">{t.wf_ov_noActivity}</p>
              ) : (
                <ul className="flex min-w-0 flex-col gap-2">
                  {data.recentActivity.slice(0, 12).map((a, i) => (
                    <li key={i} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-2 text-sm">
                      <p className="break-words" dir="auto">{a.summary}</p>
                      <p className="mt-0.5 text-xs st-mute tnum">{formatDateTime(a.occurredAtUtc, lang)}</p>
                    </li>
                  ))}
                </ul>
              )}
            </Section>
            <Section title={t.wf_ov_definitions}>
              <ul className="flex min-w-0 flex-col gap-1.5 text-sm">
                {data.definitions.map((d, i) => (
                  <li key={i} className="min-w-0 break-words rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-1.5 [overflow-wrap:anywhere]" dir="auto">{d}</li>
                ))}
              </ul>
              <div className="mt-3 flex flex-wrap gap-2">
                <button type="button" onClick={() => onOpenTab('people')} className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border-strong)] px-3 text-xs font-semibold focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">{t.wf_tab_people}</button>
                <button type="button" onClick={() => onOpenTab('competencies')} className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border-strong)] px-3 text-xs font-semibold focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">{t.wf_tab_competencies}</button>
                <button type="button" onClick={() => onOpenTab('certifications')} className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border-strong)] px-3 text-xs font-semibold focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">{t.wf_tab_certifications}</button>
                <button type="button" onClick={() => onOpenTab('availability')} className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border-strong)] px-3 text-xs font-semibold focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">{t.wf_tab_availability}</button>
              </div>
            </Section>
          </div>
        </>
      ) : null}
    </div>
  );
}
