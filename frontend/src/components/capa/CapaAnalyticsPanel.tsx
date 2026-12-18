// Module 08: CAPA analytics with explicit metric definitions and record
// drill-down identifiers. Every figure is server-computed from stored facts.
import { useMemo, useState } from 'react';
import { useLang } from '../../i18n/lang';
import { formatDateOnly, formatDateTime } from '../../i18n/format';
import { Button, ErrorBox, Field, Section, Skeleton, TextInput } from '../ui';
import { useApi } from '../useApi';
import type {
  CapaActionAnalyticsView, CapaAnalyticsOverviewView, CapaCountRowView,
  CapaDurationAnalyticsView, CapaEffectivenessAnalyticsView, CapaMetricView,
  CapaOverdueAnalyticsView, CapaRecurrenceAnalyticsView, CapaRootCauseAnalyticsView,
} from './types';
import { actionStatusLabel, capaStatusLabel, humanize, riskLabel, todayDate, toneFor } from './shared';

type SubTab = 'overview' | 'causes' | 'actions' | 'effectiveness' | 'recurrence' | 'durations' | 'overdue';

export function CapaAnalyticsPanel({
  orgId, can, onOpen,
}: { orgId: string; can: (p: string) => boolean; onOpen: (capaId: string) => void }) {
  const { t } = useLang();
  const [sub, setSub] = useState<SubTab>('overview');
  const [from, setFrom] = useState(todayDate(-30));
  const [to, setTo] = useState(todayDate());
  const [applied, setApplied] = useState({ from: todayDate(-30), to: todayDate() });
  const query = useMemo(() => {
    const f = new Date(`${applied.from}T00:00:00Z`);
    const e = new Date(`${applied.to}T23:59:59Z`);
    return `fromUtc=${encodeURIComponent(f.toISOString())}&toUtc=${encodeURIComponent(e.toISOString())}`;
  }, [applied]);

  if (!can('capa.analytics')) {
    return <Section title={t.capa_tab_analytics}><p className="text-sm st-mute">{t.capa_forbidden}</p></Section>;
  }
  const subs: { key: SubTab; label: string }[] = [
    { key: 'overview', label: t.capa_an_overview },
    { key: 'causes', label: t.capa_an_causes },
    { key: 'actions', label: t.capa_an_actions },
    { key: 'effectiveness', label: t.capa_an_effectiveness },
    { key: 'recurrence', label: t.capa_an_recurrence },
    { key: 'durations', label: t.capa_an_durations },
    { key: 'overdue', label: t.capa_an_overdue },
  ];
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <div className="min-w-0 overflow-x-auto">
        <div className="inline-flex min-w-full gap-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1">
          {subs.map((s) => (
            <button key={s.key} type="button" onClick={() => setSub(s.key)} aria-pressed={sub === s.key}
              className={`inline-flex min-h-[44px] items-center whitespace-nowrap rounded-[var(--r-sm)] px-3 py-2 text-sm font-semibold focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] ${sub === s.key ? 'bg-[var(--accent)] text-[var(--on-accent)]' : 'hover:bg-[var(--bg)]'}`}>
              {s.label}
            </button>
          ))}
        </div>
      </div>
      {sub === 'overview' ? (
        <div className="grid min-w-0 grid-cols-1 items-end gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 sm:grid-cols-3">
          <Field label={t.capa_an_from}><TextInput type="date" value={from} onChange={(e) => setFrom(e.target.value)} /></Field>
          <Field label={t.capa_an_to}><TextInput type="date" value={to} onChange={(e) => setTo(e.target.value)} /></Field>
          <div><Button type="button" onClick={() => setApplied({ from, to })}>{t.capa_an_apply}</Button></div>
        </div>
      ) : null}
      {sub === 'overview' ? <OverviewSub orgId={orgId} query={query} /> : null}
      {sub === 'causes' ? <CausesSub orgId={orgId} /> : null}
      {sub === 'actions' ? <ActionsSub orgId={orgId} /> : null}
      {sub === 'effectiveness' ? <EffectivenessSub orgId={orgId} /> : null}
      {sub === 'recurrence' ? <RecurrenceSub orgId={orgId} /> : null}
      {sub === 'durations' ? <DurationsSub orgId={orgId} /> : null}
      {sub === 'overdue' ? <OverdueSub orgId={orgId} onOpen={onOpen} /> : null}
    </div>
  );
}

function CountRows({ rows }: { rows: CapaCountRowView[] }) {
  const { t } = useLang();
  if (rows.length === 0) return <p className="text-sm st-mute">{t.capa_an_none}</p>;
  return (
    <div className="min-w-0 overflow-x-auto" tabIndex={0} role="region" aria-label={t.capa_an_key}>
      <table className="w-full min-w-[420px] border-collapse text-sm">
        <caption className="sr-only">{t.capa_an_key} / {t.capa_an_count}</caption>
        <thead>
          <tr className="border-b border-[var(--border)] text-start text-xs st-mute">
            <th scope="col" className="p-2 text-start">{t.capa_an_key}</th>
            <th scope="col" className="p-2 text-start">{t.capa_an_count}</th>
            <th scope="col" className="p-2 text-start">{t.capa_an_drilldown}</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((r) => (
            <tr key={r.key} className="border-b border-[var(--border)] align-top">
              <td className="p-2 break-words font-semibold">{r.label ?? r.key}</td>
              <td className="p-2 tnum">{r.count}</td>
              <td className="p-2 break-all font-mono text-xs" dir="ltr">{r.drilldownIds.slice(0, 6).join(', ')}{r.drilldownIds.length > 6 ? ` +${r.drilldownIds.length - 6}` : ''}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function Metrics({ metrics }: { metrics: CapaMetricView[] }) {
  const { t, lang } = useLang();
  return (
    <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2 lg:grid-cols-3">
      {metrics.map((m) => (
        <div key={m.code} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3">
          <div className="text-xs break-words st-mute">{humanize(m.code)}</div>
          <div className="mt-1 font-display text-xl font-bold tnum">{m.value} <span className="text-xs font-normal st-mute">{humanize(m.unitCode)}</span></div>
          <div className="mt-1 break-words text-xs st-mute">{m.definition}</div>
          <div className="mt-1 text-xs st-faint">{t.capa_an_window}: {humanize(m.window)} · {formatDateTime(new Date().toISOString(), lang)}</div>
        </div>
      ))}
    </div>
  );
}

function Definitions({ items }: { items: string[] }) {
  const { t } = useLang();
  return (
    <div className="mt-3 min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
      <h3 className="text-xs font-semibold st-mute">{t.capa_an_definitions}</h3>
      <ul className="mt-1 list-disc space-y-1 ps-5 text-xs st-mute">
        {items.map((d, i) => <li key={i} className="break-words">{d}</li>)}
      </ul>
    </div>
  );
}

function LoadState({ loading, error, retry, hasData }: { loading: boolean; error: unknown; retry: () => void; hasData: boolean }) {
  if (error && !hasData) return <ErrorBox error={error} onRetry={retry} />;
  if (loading && !hasData) return <Skeleton lines={6} />;
  return null;
}

function OverviewSub({ orgId, query }: { orgId: string; query: string }) {
  const { t } = useLang();
  const api = useApi<CapaAnalyticsOverviewView>(`/orgs/${orgId}/capa/analytics?${query}`);
  return (
    <Section title={t.capa_an_overview}>
      <LoadState loading={api.loading} error={api.error} retry={api.refresh} hasData={Boolean(api.data)} />
      {api.data ? (
        <div className="flex flex-col gap-4">
          <Metrics metrics={api.data.metrics} />
          <div className="grid min-w-0 grid-cols-1 gap-4 lg:grid-cols-3">
            <div><h3 className="mb-1 text-sm font-semibold">{t.capa_dir_status}</h3><CountRows rows={api.data.byStatus} /></div>
            <div><h3 className="mb-1 text-sm font-semibold">{t.capa_dir_risk}</h3><CountRows rows={api.data.byRisk} /></div>
            <div><h3 className="mb-1 text-sm font-semibold">{t.capa_dir_class}</h3><CountRows rows={api.data.byClassification} /></div>
          </div>
          <Definitions items={api.data.definitions} />
        </div>
      ) : null}
    </Section>
  );
}

function CausesSub({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const api = useApi<CapaRootCauseAnalyticsView>(`/orgs/${orgId}/capa/analytics/root-causes`);
  return (
    <Section title={t.capa_an_causes}>
      <LoadState loading={api.loading} error={api.error} retry={api.refresh} hasData={Boolean(api.data)} />
      {api.data ? (
        <div className="flex flex-col gap-4">
          <div><h3 className="mb-1 text-sm font-semibold">{t.capa_rc_approve}</h3><CountRows rows={api.data.verifiedByCategory} /></div>
          <div><h3 className="mb-1 text-sm font-semibold">{t.capa_rc_proposed}</h3><CountRows rows={api.data.proposedByCategory} /></div>
          <div><h3 className="mb-1 text-sm font-semibold">{t.capa_iv_factor_summary}</h3><CountRows rows={api.data.contributingFactorsByCategory} /></div>
          <div><h3 className="mb-1 text-sm font-semibold">{t.capa_iv_inconclusive}</h3><CountRows rows={api.data.inconclusiveInvestigations} /></div>
          <Definitions items={api.data.definitions} />
        </div>
      ) : null}
    </Section>
  );
}

function ActionsSub({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const api = useApi<CapaActionAnalyticsView>(`/orgs/${orgId}/capa/analytics/actions`);
  return (
    <Section title={t.capa_an_actions}>
      <LoadState loading={api.loading} error={api.error} retry={api.refresh} hasData={Boolean(api.data)} />
      {api.data ? (
        <div className="flex flex-col gap-4">
          <div><h3 className="mb-1 text-sm font-semibold">{t.capa_an_actions}</h3><CountRows rows={api.data.byTypeAndCategory} /></div>
          <div><h3 className="mb-1 text-sm font-semibold">{t.capa_dir_status}</h3><CountRows rows={api.data.byStatus} /></div>
          <div><h3 className="mb-1 text-sm font-semibold">{t.capa_notif_effectiveness_approved}</h3><CountRows rows={api.data.effectiveActions} /></div>
          <div><h3 className="mb-1 text-sm font-semibold">{t.capa_notif_effectiveness_failed}</h3><CountRows rows={api.data.failedEffectivenessActions} /></div>
          <div><h3 className="mb-1 text-sm font-semibold">{t.capa_at_extensions}</h3><CountRows rows={api.data.repeatedlyExtendedActions} /></div>
          <div><h3 className="mb-1 text-sm font-semibold">{t.capa_astatus_Reopened}</h3><CountRows rows={api.data.reopenedActions} /></div>
          <Definitions items={api.data.definitions} />
        </div>
      ) : null}
    </Section>
  );
}

function EffectivenessSub({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const api = useApi<CapaEffectivenessAnalyticsView>(`/orgs/${orgId}/capa/analytics/effectiveness`);
  return (
    <Section title={t.capa_an_effectiveness}>
      <LoadState loading={api.loading} error={api.error} retry={api.refresh} hasData={Boolean(api.data)} />
      {api.data ? (
        <div className="flex flex-col gap-4">
          <Metrics metrics={api.data.metrics} />
          <div><h3 className="mb-1 text-sm font-semibold">{t.capa_ef_result}</h3><CountRows rows={api.data.byResult} /></div>
          <div><h3 className="mb-1 text-sm font-semibold">{t.capa_at_type}</h3><CountRows rows={api.data.byResultAndActionType} /></div>
          <Definitions items={api.data.definitions} />
        </div>
      ) : null}
    </Section>
  );
}

function RecurrenceSub({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const api = useApi<CapaRecurrenceAnalyticsView>(`/orgs/${orgId}/capa/analytics/recurrence`);
  return (
    <Section title={t.capa_an_recurrence}>
      <LoadState loading={api.loading} error={api.error} retry={api.refresh} hasData={Boolean(api.data)} />
      {api.data ? (
        <div className="flex flex-col gap-4">
          <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-3">
            <div className="rounded border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.capa_src_confirmed_recurrence}</div><div className="mt-1 font-display text-xl font-bold tnum">{api.data.confirmedRecurrences}</div></div>
            <div className="rounded border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.capa_src_confirmed_shared}</div><div className="mt-1 font-display text-xl font-bold tnum">{api.data.confirmedSharedRootCauses}</div></div>
            <div className="rounded border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.capa_cl_monitors}</div><div className="mt-1 font-display text-xl font-bold tnum">{api.data.activeMonitors}</div></div>
          </div>
          <div><h3 className="mb-1 text-sm font-semibold">{t.capa_src_state}</h3><CountRows rows={api.data.byState} /></div>
          <div><h3 className="mb-1 text-sm font-semibold">{t.capa_src_type}</h3><CountRows rows={api.data.bySourceType} /></div>
          <div>
            <h3 className="mb-1 text-sm font-semibold">{t.capa_an_recurrence}</h3>
            {api.data.confirmedRows.length === 0 ? <p className="text-sm st-mute">{t.capa_an_none}</p> : (
              <ul className="flex flex-col gap-2">
                {api.data.confirmedRows.map((r) => (
                  <li key={r.relationId} className="rounded border border-[var(--border)] bg-[var(--bg)] p-2 text-sm">
                    <div className="flex flex-wrap justify-between gap-2">
                      <span className="font-semibold">{r.sourceReference} — {r.sourceTitle}</span>
                      <span className="text-xs">{humanize(r.state)}</span>
                    </div>
                    <div className="mt-1 break-words text-xs st-mute">{r.rationale}</div>
                    <div className="mt-1 text-xs st-faint">{r.reviewedByName ?? '—'} · {r.reviewedAtUtc ? formatDateTime(r.reviewedAtUtc, lang) : '—'}</div>
                  </li>
                ))}
              </ul>
            )}
          </div>
          <Definitions items={api.data.definitions} />
        </div>
      ) : null}
    </Section>
  );
}

function DurationsSub({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const api = useApi<CapaDurationAnalyticsView>(`/orgs/${orgId}/capa/analytics/durations`);
  return (
    <Section title={t.capa_an_durations}>
      <LoadState loading={api.loading} error={api.error} retry={api.refresh} hasData={Boolean(api.data)} />
      {api.data ? (
        <div className="flex flex-col gap-4">
          <Metrics metrics={api.data.metrics} />
          <div className="min-w-0 overflow-x-auto" tabIndex={0} role="region" aria-label={t.capa_an_durations}>
            <table className="w-full min-w-[420px] border-collapse text-sm">
              <caption className="sr-only">{t.capa_an_durations}</caption>
              <thead><tr className="border-b border-[var(--border)] text-xs st-mute"><th scope="col" className="p-2 text-start">{t.capa_dir_status}</th><th scope="col" className="p-2 text-start">{t.capa_an_average_hours}</th><th scope="col" className="p-2 text-start">{t.capa_an_samples}</th><th scope="col" className="p-2 text-start">{t.capa_an_drilldown}</th></tr></thead>
              <tbody>
                {api.data.timeInStatusHours.map((r) => (
                  <tr key={r.status} className="border-b border-[var(--border)] align-top">
                    <td className="p-2 font-semibold">{capaStatusLabel(t, r.status)}</td>
                    <td className="p-2 tnum">{r.averageHours}</td>
                    <td className="p-2 tnum">{r.samples}</td>
                    <td className="p-2 break-all font-mono text-xs" dir="ltr">{r.capaIds.slice(0, 5).join(', ')}{r.capaIds.length > 5 ? ` +${r.capaIds.length - 5}` : ''}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <div><h3 className="mb-1 text-sm font-semibold">{t.capa_at_extensions}</h3><CountRows rows={api.data.extensionReasons} /></div>
          <Definitions items={api.data.definitions} />
        </div>
      ) : null}
    </Section>
  );
}

function OverdueSub({ orgId, onOpen }: { orgId: string; onOpen: (capaId: string) => void }) {
  const { t, lang } = useLang();
  const api = useApi<CapaOverdueAnalyticsView>(`/orgs/${orgId}/capa/analytics/overdue`);
  return (
    <Section title={t.capa_an_overdue}>
      <LoadState loading={api.loading} error={api.error} retry={api.refresh} hasData={Boolean(api.data)} />
      {api.data ? (
        <div className="flex flex-col gap-4">
          <div>
            <h3 className="mb-1 text-sm font-semibold">{t.capa_an_overdue_capas}</h3>
            {api.data.overdueCapas.length === 0 ? <p className="text-sm st-mute">{t.capa_an_none}</p> : (
              <ul className="flex flex-col gap-2">
                {api.data.overdueCapas.map((c) => (
                  <li key={c.capaId}>
                    <button type="button" onClick={() => onOpen(c.capaId)}
                      className="min-h-[44px] w-full rounded border border-[var(--border)] bg-[var(--bg)] p-2 text-start text-sm hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
                      <span className="font-semibold">{c.reference} — {c.title}</span>
                      <span className="ms-2 text-xs st-mute">{c.targetCompletionDate ? formatDateOnly(c.targetCompletionDate, lang) : '—'}</span>
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </div>
          <div>
            <h3 className="mb-1 text-sm font-semibold">{t.capa_an_overdue_actions}</h3>
            {api.data.overdueActions.length === 0 ? <p className="text-sm st-mute">{t.capa_an_none}</p> : (
              <ul className="flex flex-col gap-1 text-sm">
                {api.data.overdueActions.map((a) => (
                  <li key={a.actionId} className="rounded border border-[var(--border)] bg-[var(--bg)] p-2">
                    <span className="font-semibold">{a.title}</span> · {actionStatusLabel(t, a.status)} · {a.dueDate ? formatDateOnly(a.dueDate, lang) : '—'}
                  </li>
                ))}
              </ul>
            )}
          </div>
          <div>
            <h3 className="mb-1 text-sm font-semibold">{t.capa_an_overdue_containment}</h3>
            {api.data.overdueContainments.length === 0 ? <p className="text-sm st-mute">{t.capa_an_none}</p> : (
              <ul className="flex flex-col gap-1 text-sm">
                {api.data.overdueContainments.map((c) => (
                  <li key={c.containmentId} className="rounded border border-[var(--border)] bg-[var(--bg)] p-2">
                    <span className="font-semibold">{c.reference}</span> · {humanize(c.status)} · {c.targetCompletionDate ? formatDateOnly(c.targetCompletionDate, lang) : '—'}
                  </li>
                ))}
              </ul>
            )}
          </div>
          <div>
            <h3 className="mb-1 text-sm font-semibold">{t.capa_an_pending_checks}</h3>
            {api.data.pendingChecks.length === 0 ? <p className="text-sm st-mute">{t.capa_an_none}</p> : (
              <ul className="flex flex-col gap-1 text-sm">
                {api.data.pendingChecks.map((c) => (
                  <li key={c.checkId} className="rounded border border-[var(--border)] bg-[var(--bg)] p-2">
                    {formatDateOnly(c.periodStart, lang)} → {formatDateOnly(c.periodEnd, lang)} · {humanize(c.status)}
                  </li>
                ))}
              </ul>
            )}
          </div>
          <Definitions items={api.data.definitions} />
        </div>
      ) : null}
    </Section>
  );
}

export const analyticsToneHelpers = { riskLabel, toneFor };
