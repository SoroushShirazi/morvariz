// Module 06: capacity, workload totals, work-center capacity and coverage /
// gap analysis. Planned and actual recorded minutes are shown separately.

import { useState } from 'react';
import { RefreshCw } from 'lucide-react';
import { useApi } from '../useApi';
import { Empty, ErrorBox, Pill, SecondaryButton, Section, Skeleton } from '../ui';
import { useLang } from '../../i18n/lang';
import { formatCount, formatDateTime } from '../../i18n/format';
import type {
  CapacityBySkillEnvelopeView, CapacityByWorkCenterEnvelopeView, SkillGapView,
  WorkforceCapacityView, WorkforceCoverageView,
} from './workforceTypes';
import { MetricTile, StatusPill, SubHeading } from './workforceBits';
import { formatMinutesShort, riskTone, severityTone } from './workforceUi';

export function WorkforceInsightsTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const base = `/orgs/${orgId}/workforce`;
  const capacity = useApi<WorkforceCapacityView>(`${base}/capacity`);
  const byWc = useApi<CapacityByWorkCenterEnvelopeView>(`${base}/capacity/by-work-center`);
  const bySkill = useApi<CapacityBySkillEnvelopeView>(`${base}/capacity/by-skill`);
  const coverage = useApi<WorkforceCoverageView>(`${base}/coverage`);
  const [notice] = useState('');

  const cap = capacity.data;
  const wc = byWc.data;
  const sk = bySkill.data;
  const cov = coverage.data;

  function mins(value: number) {
    return <span className="tnum" title={`${formatCount(value, lang)} ${t.wf_minutes}`}>{formatMinutesShort(value)}</span>;
  }

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="text-xs st-mute tnum">
          {cov?.generatedAtUtc ? t.wf_generatedAt.replace('{date}', formatDateTime(cov.generatedAtUtc, lang)) : ''}
        </div>
        <SecondaryButton type="button" onClick={() => { capacity.refresh(); byWc.refresh(); bySkill.refresh(); coverage.refresh(); }}>
          <RefreshCw size={14} aria-hidden="true" />{t.wf_refresh}
        </SecondaryButton>
      </div>
      {notice ? <p className="text-sm">{notice}</p> : null}

      <Section title={t.wf_cap_title} hint={t.wf_cap_hint}>
        {capacity.loading && !cap ? <Skeleton lines={4} /> : null}
        {capacity.error ? <ErrorBox error={capacity.error} onRetry={capacity.refresh} /> : null}
        {cap ? (
          <>
            <div className="grid min-w-0 grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-6">
              <MetricTile label={t.wf_ov_available} value={mins(cap.totals.availableMinutes)} />
              <MetricTile label={t.wf_ov_planned} value={mins(cap.totals.plannedMinutes)} />
              <MetricTile label={t.wf_cap_actual} value={mins(cap.totals.actualRecordedMinutes)} />
              <MetricTile label={t.wf_ov_remaining} value={mins(cap.totals.remainingMinutes)} />
              <MetricTile label={t.wf_ov_overloaded} value={mins(cap.totals.overloadedMinutes)} />
              <MetricTile label={t.wf_cap_plannedUtil}
                value={<span className="tnum">{cap.totals.plannedUtilizationPercent == null ? '—' : `${Math.round(cap.totals.plannedUtilizationPercent)}%`}</span>} />
            </div>
            <p className="mt-2 text-xs st-mute">{t.wf_cap_note}</p>
            {cap.warnings.length > 0 ? (
              <ul className="mt-2 flex list-disc flex-col gap-1 ps-5 text-xs st-mute">
                {cap.warnings.map((w, i) => <li key={i} className="break-words" dir="auto">{w}</li>)}
              </ul>
            ) : null}
            {cap.technicians.length === 0 ? (
              <div className="mt-3"><Empty>{t.wf_cap_empty}</Empty></div>
            ) : (
              <div className="mt-3 min-w-0 overflow-x-auto" role="group" tabIndex={0} aria-label={t.wf_cap_title}>
                <table className="w-full min-w-[56rem] text-start text-sm">
                  <caption className="sr-only">{t.wf_cap_title}</caption>
                  <thead>
                    <tr className="border-b border-[var(--border)] text-xs st-mute">
                      <th scope="col" className="px-2 py-2 text-start font-semibold">{t.wf_cap_tech}</th>
                      <th scope="col" className="px-2 py-2 text-start font-semibold">{t.wf_status}</th>
                      <th scope="col" className="px-2 py-2 text-start font-semibold">{t.wf_ov_available}</th>
                      <th scope="col" className="px-2 py-2 text-start font-semibold">{t.wf_ov_planned}</th>
                      <th scope="col" className="px-2 py-2 text-start font-semibold">{t.wf_cap_actual}</th>
                      <th scope="col" className="px-2 py-2 text-start font-semibold">{t.wf_ov_remaining}</th>
                      <th scope="col" className="px-2 py-2 text-start font-semibold">{t.wf_cap_plannedUtil}</th>
                      <th scope="col" className="px-2 py-2 text-start font-semibold">{t.wf_people_workload}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {cap.technicians.map((row) => (
                      <tr key={row.membershipId} className="border-b border-[var(--border)] align-top">
                        <td className="px-2 py-2">
                          <span className="break-words font-semibold" dir="auto">{row.displayName}</span>
                          {row.primaryWorkcellName ? <div className="text-xs st-mute" dir="auto">{row.primaryWorkcellName}</div> : null}
                        </td>
                        <td className="px-2 py-2">
                          <div className="flex flex-wrap gap-1">
                            <StatusPill code={row.operationalStatus} />
                            {!row.availableNow ? <StatusPill code="Unavailable" /> : null}
                          </div>
                        </td>
                        <td className="px-2 py-2 text-xs">{mins(row.availableMinutes)}</td>
                        <td className="px-2 py-2 text-xs">{mins(row.plannedMinutes)}</td>
                        <td className="px-2 py-2 text-xs">{mins(row.actualRecordedMinutes)}</td>
                        <td className="px-2 py-2 text-xs">{mins(row.remainingMinutes)}</td>
                        <td className="px-2 py-2 text-xs tnum">
                          {row.plannedUtilizationPercent == null ? '—' : `${Math.round(row.plannedUtilizationPercent)}%`}
                        </td>
                        <td className="px-2 py-2">
                          <StatusPill code={row.workloadIndicator} />
                          <div className="mt-1 break-words text-xs st-mute" dir="auto">{row.workloadReason}</div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </>
        ) : null}
      </Section>

      <div className="grid min-w-0 gap-4 lg:grid-cols-2">
        <Section title={t.wf_cap_byWorkcenter}>
          {byWc.loading && !wc ? <Skeleton lines={3} /> : null}
          {byWc.error ? <ErrorBox error={byWc.error} onRetry={byWc.refresh} /> : null}
          {wc && wc.workcells.length === 0 ? <Empty>{t.wf_cap_empty}</Empty> : null}
          {wc && wc.workcells.length > 0 ? (
            <ul className="flex min-w-0 flex-col gap-2">
              {wc.workcells.map((c) => (
                <li key={c.workcellId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
                  <div className="flex min-w-0 flex-wrap items-center justify-between gap-2">
                    <span className="break-words text-sm font-semibold" dir="auto">{c.name}</span>
                    <StatusPill code={c.coverageRisk} />
                  </div>
                  <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                    <span>{t.wf_cap_qualified}: <span className="tnum">{formatCount(c.qualifiedTechnicianCount, lang)}</span></span>
                    <span>{t.wf_cap_assigned}: <span className="tnum">{formatCount(c.assignedTechnicianCount, lang)}</span></span>
                    <span>{t.wf_cap_availableTechs}: <span className="tnum">{formatCount(c.availableTechnicians, lang)}</span></span>
                    <span>{t.wf_ov_available}: <span className="tnum">{formatMinutesShort(c.availableMinutes)}</span></span>
                    <span>{t.wf_ov_planned}: <span className="tnum">{formatMinutesShort(c.plannedMinutes)}</span></span>
                  </div>
                  {c.reasons.length > 0 ? (
                    <ul className="mt-1 list-disc ps-5 text-xs st-mute">
                      {c.reasons.map((r, i) => <li key={i} className="break-words" dir="auto">{r}</li>)}
                    </ul>
                  ) : null}
                </li>
              ))}
            </ul>
          ) : null}
        </Section>

        <Section title={t.wf_cov_skills}>
          {bySkill.loading && !sk ? <Skeleton lines={3} /> : null}
          {bySkill.error ? <ErrorBox error={bySkill.error} onRetry={bySkill.refresh} /> : null}
          {sk && sk.skills.length === 0 ? <Empty>{t.wf_cap_empty}</Empty> : null}
          {sk && sk.skills.length > 0 ? (
            <ul className="flex min-w-0 flex-col gap-2">
              {sk.skills.map((s) => (
                <li key={s.skillId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
                  <div className="flex min-w-0 flex-wrap items-center justify-between gap-2">
                    <span className="break-words text-sm font-semibold" dir="auto">{s.skillName}</span>
                    <StatusPill code={s.coverageRisk} />
                  </div>
                  <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                    <span>{t.wf_cap_qualified}: <span className="tnum">{formatCount(s.qualifiedTechnicianCount, lang)}</span></span>
                    <span>{t.wf_cov_verifiedValid}: <span className="tnum">{formatCount(s.verifiedValidCount, lang)}</span></span>
                    <span>{t.wf_ov_expiringCerts}: <span className="tnum">{formatCount(s.expiringCount, lang)}</span></span>
                    <span>{t.wf_cap_availableTechs}: <span className="tnum">{formatCount(s.availableTechnicians, lang)}</span></span>
                    <span>{t.wf_ov_planned}: <span className="tnum">{formatMinutesShort(s.plannedMinutes)}</span></span>
                  </div>
                  {s.reasons.length > 0 ? (
                    <ul className="mt-1 list-disc ps-5 text-xs st-mute">
                      {s.reasons.map((r, i) => <li key={i} className="break-words" dir="auto">{r}</li>)}
                    </ul>
                  ) : null}
                </li>
              ))}
            </ul>
          ) : null}
        </Section>
      </div>

      <Section title={t.wf_cov_title} hint={t.wf_cov_hint}
        action={cov ? (
          <div className="flex flex-wrap items-center gap-2">
            <span className="text-xs font-semibold st-mute">{t.wf_cov_overall}:</span>
            <StatusPill code={cov.overallRisk} tone={riskTone(cov.overallRisk)} />
          </div>
        ) : undefined}>
        {coverage.loading && !cov ? <Skeleton lines={4} /> : null}
        {coverage.error ? <ErrorBox error={coverage.error} onRetry={coverage.refresh} /> : null}
        {cov ? (
          <div className="flex min-w-0 flex-col gap-4">
            <div className="min-w-0">
              <SubHeading>{t.wf_cov_gaps}</SubHeading>
              {cov.gaps.length === 0 ? (
                <div className="flex items-center gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-3 py-2">
                  <Pill tone="ok">{t.wf_cov_noGaps}</Pill>
                </div>
              ) : (
                <ul className="flex min-w-0 flex-col gap-2">
                  {cov.gaps.map((gap: SkillGapView, i: number) => (
                    <li key={`${gap.code}-${i}`} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                      <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                        <Pill tone={severityTone(gap.severity)}>{gap.severity}</Pill>
                        <StatusPill code={gap.riskCategory} tone={riskTone(gap.riskCategory)} />
                        <span className="break-words text-sm font-bold" dir="auto">
                          {gap.skillName || gap.operationName || gap.requirementName || gap.code}
                        </span>
                        {gap.requiredMinLevelOrdinal > 0 ? (
                          <Pill tone="mute">{t.wf_cov_required}: {t.wf_level.replace('{number}', String(gap.requiredMinLevelOrdinal))}</Pill>
                        ) : null}
                      </div>
                      <p className="mt-1 break-words text-xs" dir="auto">{gap.reason}</p>
                      <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                        <span>{t.wf_cap_qualified}: <span className="tnum">{formatCount(gap.qualifiedTechnicianCount, lang)}</span></span>
                        <span>{t.wf_cov_holders}: <span className="tnum">{formatCount(gap.availableTechnicianCount, lang)}</span></span>
                        <span>{t.wf_cov_demandTasks.replace('{count}', formatCount(gap.demandTaskCount, lang))}</span>
                      </div>
                      {gap.suggestedActions.length > 0 ? (
                        <div className="mt-1.5">
                          <span className="text-[0.68rem] font-bold st-mute">{t.wf_cov_suggested}:</span>
                          <ul className="mt-1 flex list-disc flex-col gap-0.5 ps-5 text-xs">
                            {gap.suggestedActions.map((a, j) => <li key={j} className="break-words" dir="auto">{a}</li>)}
                          </ul>
                        </div>
                      ) : null}
                    </li>
                  ))}
                </ul>
              )}
            </div>

            <div className="grid min-w-0 gap-4 lg:grid-cols-2">
              <div className="min-w-0">
                <SubHeading>{t.wf_cov_operations}</SubHeading>
                {cov.operations.length === 0 ? <p className="text-sm st-mute">{t.wf_empty}</p> : (
                  <ul className="flex min-w-0 flex-col gap-2">
                    {cov.operations.map((op) => (
                      <li key={op.operationKey} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
                        <div className="flex min-w-0 flex-wrap items-center justify-between gap-2">
                          <span className="break-words text-sm font-semibold" dir="auto">{op.operationName}</span>
                          <StatusPill code={op.coverageRisk} tone={riskTone(op.coverageRisk)} />
                        </div>
                        <p className="mt-1 text-xs st-mute">
                          {t.wf_cap_qualified}: {formatCount(op.qualifiedTechnicianCount, lang)} · {t.wf_cap_availableTechs}: {formatCount(op.availableTechnicianCount, lang)}
                        </p>
                        {op.requiredSkillNames.length > 0 ? (
                          <div className="mt-1 flex flex-wrap gap-1">
                            {op.requiredSkillNames.map((n) => <Pill key={n} tone="mute">{n}</Pill>)}
                          </div>
                        ) : null}
                        {op.reasons.length > 0 ? (
                          <ul className="mt-1 list-disc ps-5 text-xs st-mute">
                            {op.reasons.map((r, i) => <li key={i} className="break-words" dir="auto">{r}</li>)}
                          </ul>
                        ) : null}
                      </li>
                    ))}
                  </ul>
                )}
              </div>

              <div className="min-w-0">
                <SubHeading>{t.wf_cov_workcenters}</SubHeading>
                {cov.workcenters.length === 0 ? <p className="text-sm st-mute">{t.wf_empty}</p> : (
                  <ul className="flex min-w-0 flex-col gap-2">
                    {cov.workcenters.map((w) => (
                      <li key={w.workcellId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
                        <div className="flex min-w-0 flex-wrap items-center justify-between gap-2">
                          <span className="break-words text-sm font-semibold" dir="auto">{w.name}</span>
                          <StatusPill code={w.coverageRisk} tone={riskTone(w.coverageRisk)} />
                        </div>
                        <p className="mt-1 text-xs st-mute">
                          {t.wf_cap_assigned}: {formatCount(w.assignedTechnicianCount, lang)} · {t.wf_cap_qualified}: {formatCount(w.qualifiedTechnicianCount, lang)} · {t.wf_cap_availableTechs}: {formatCount(w.availableTechnicianCount, lang)}
                        </p>
                        {w.reasons.length > 0 ? (
                          <ul className="mt-1 list-disc ps-5 text-xs st-mute">
                            {w.reasons.map((r, i) => <li key={i} className="break-words" dir="auto">{r}</li>)}
                          </ul>
                        ) : null}
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            </div>

            {cov.rules.length > 0 ? (
              <div className="min-w-0">
                <SubHeading>{t.wf_cov_rules}</SubHeading>
                <ul className="flex list-disc flex-col gap-1 ps-5 text-xs st-mute">
                  {cov.rules.map((r, i) => <li key={i} className="break-words" dir="auto">{r}</li>)}
                </ul>
              </div>
            ) : null}
          </div>
        ) : null}
      </Section>
    </div>
  );
}
