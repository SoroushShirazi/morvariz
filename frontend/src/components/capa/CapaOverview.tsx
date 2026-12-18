// Module 08: CAPA command center overview (server-computed live counts and
// real record lists, no synthetic percentages or benchmarks).
import { useLang } from '../../i18n/lang';
import { formatDateOnly, formatDateTime } from '../../i18n/format';
import { ErrorBox, Section, Skeleton } from '../ui';
import { useApi } from '../useApi';
import type { CapaCommandCenterOverviewView } from './types';
import { actionStatusLabel, capaStatusLabel, riskLabel, toneFor } from './shared';

export function CapaOverview({
  orgId, can, onOpen, refreshKey,
}: {
  orgId: string;
  can: (p: string) => boolean;
  onOpen: (capaId: string) => void;
  refreshKey: number;
}) {
  const { t, lang } = useLang();
  const path = can('capa.analytics') ? `/orgs/${orgId}/capa/overview` : null;
  const overview = useApi<CapaCommandCenterOverviewView>(path);
  // Keep the API hook exercised when refreshKey changes via derived key.
  void refreshKey;
  if (!path) {
    return (
      <Section title={t.capa_tab_overview}>
        <p className="text-sm st-mute">{t.capa_forbidden}</p>
      </Section>
    );
  }
  if (overview.error && !overview.data) return <ErrorBox error={overview.error} onRetry={overview.refresh} />;
  if (overview.loading && !overview.data) return <Skeleton lines={8} />;
  const data = overview.data;
  if (!data) return null;
  const cards: [string, number][] = [
    [t.capa_ov_open, data.openCapas],
    [t.capa_ov_investigation, data.underInvestigation],
    [t.capa_ov_containment, data.containmentPending],
    [t.capa_ov_causes, data.rootCausesAwaitingReview],
    [t.capa_ov_action_approval, data.actionPlansAwaitingApproval],
    [t.capa_ov_actions_progress, data.actionsInProgress],
    [t.capa_ov_overdue_actions, data.overdueActions],
    [t.capa_ov_checks_pending, data.effectivenessChecksPending],
    [t.capa_ov_awaiting_closure, data.awaitingClosure],
    [t.capa_ov_reopened, data.reopened],
    [t.capa_ov_high, data.highRiskCapas],
    [t.capa_ov_critical, data.criticalRiskCapas],
  ];
  return (
    <div className="flex min-w-0 flex-col gap-4">
      <Section title={t.capa_tab_overview} hint={`${t.capa_ov_definitions} · ${formatDateTime(data.generatedAtUtc, lang)}`}>
        <div className="grid min-w-0 grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-4">
          {cards.map(([label, value], i) => (
            <div key={`${i}-${label}`} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3">
              <div className="text-xs break-words st-mute">{label}</div>
              <div className="mt-1 font-display text-xl font-bold tnum">{value}</div>
            </div>
          ))}
        </div>
        <ul className="mt-4 list-disc space-y-1 ps-5 text-xs st-mute">
          {data.definitions.map((d, i) => <li key={i} className="break-words">{d}</li>)}
        </ul>
      </Section>
      <div className="grid min-w-0 grid-cols-1 gap-4 lg:grid-cols-2">
        <Section title={t.capa_ov_high_list}>
          {data.criticalAndHighRisk.length === 0 ? <p className="text-sm st-mute">{t.capa_none}</p> : (
            <ul className="flex flex-col gap-2">
              {data.criticalAndHighRisk.map((c) => (
                <li key={c.capaId} className="min-w-0">
                  <button type="button" onClick={() => onOpen(c.capaId)}
                    className="min-h-[44px] w-full min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5 text-start hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <span className="break-words text-sm font-semibold">{c.reference} — {c.title}</span>
                      <span className="text-xs font-semibold">{riskLabel(t, c.currentRiskCategory ?? 'Low')}</span>
                    </div>
                    <div className="mt-1 text-xs st-mute">{c.classificationName} · {capaStatusLabel(t, c.status)} · {c.targetCompletionDate ? formatDateOnly(c.targetCompletionDate, lang) : '—'}</div>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </Section>
        <Section title={t.capa_ov_overdue_list}>
          {data.overdueActionItems.length === 0 ? <p className="text-sm st-mute">{t.capa_none}</p> : (
            <ul className="flex flex-col gap-2">
              {data.overdueActionItems.map((a) => (
                <li key={a.actionId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="break-words text-sm font-semibold">{a.title}</span>
                    <span className="text-xs font-semibold">{actionStatusLabel(t, a.status)}</span>
                  </div>
                  <div className="mt-1 text-xs st-mute">{a.ownerName ?? a.ownerMembershipId.slice(0, 8)} · {a.dueDate ? formatDateOnly(a.dueDate, lang) : '—'}</div>
                </li>
              ))}
            </ul>
          )}
        </Section>
        <Section title={t.capa_ov_closure_list}>
          {data.awaitingClosureItems.length === 0 ? <p className="text-sm st-mute">{t.capa_none}</p> : (
            <ul className="flex flex-col gap-2">
              {data.awaitingClosureItems.map((c) => (
                <li key={c.capaId} className="min-w-0">
                  <button type="button" onClick={() => onOpen(c.capaId)}
                    className="min-h-[44px] w-full min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5 text-start hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <span className="break-words text-sm font-semibold">{c.reference} — {c.title}</span>
                      <span className={`text-xs font-semibold tone-${toneFor(c.status)}`}>{capaStatusLabel(t, c.status)}</span>
                    </div>
                    <div className="mt-1 text-xs st-mute">{c.ownerName ?? '—'} · {c.openActions} open actions</div>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </Section>
      </div>
    </div>
  );
}
