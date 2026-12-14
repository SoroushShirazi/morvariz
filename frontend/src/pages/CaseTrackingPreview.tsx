// Feature 37: internal customer-visible preview and source/visibility
// diagnostics. Staff see exactly what the clinic projection contains plus
// which source records are internal-only. This never grants portal authority.

import { CalendarDays, CheckCircle2, Clock, Eye, ShieldCheck } from 'lucide-react';
import { Empty, ErrorBox, Pill, Section, Skeleton } from '../components/ui';
import { useApi } from '../components/useApi';
import { formatCount, formatDateTime } from '../i18n/format';
import { useLang } from '../i18n/lang';

interface Diagnostic {
  source: string;
  eventType: string;
  visibility: string;
  occurredAtUtc: string;
  customerVisible: boolean;
  sourceId?: string | null;
}

interface Preview {
  customerView: {
    summary: {
      sourceStatus: string;
      customerStatus: string;
      statusDescriptionKey: string;
      currentMilestoneCode?: string | null;
      lastVerifiedAtUtc?: string | null;
      completedMilestones: number;
      applicableMilestones: number;
      estimate: {
        kind: string;
        plannedCompletionUtc?: string | null;
        unavailableReason?: string | null;
      };
      delay?: { active: boolean; category: string } | null;
    };
    milestones: { code: string; state: string }[];
  };
  sourceStatus: string;
  customerStatus: string;
  diagnostics: Diagnostic[];
}

function label(t: Record<string, string>, key: string): string {
  return t[key] ?? key;
}

export function CaseTrackingPreview({ orgId, caseId }: { orgId: string; caseId: string }) {
  const { t, lang } = useLang();
  const view = useApi<Preview>(orgId && caseId
    ? `/orgs/${orgId}/cases/${caseId}/tracking?pageSize=1`
    : null);

  if (view.loading && !view.data) return <Skeleton lines={2} />;
  if (!view.data) {
    // Null path (no case selected) yields no error: show empty, never a
    // bogus "unknown error" alert (ErrorBox falls back to errUnknown).
    if (!view.error) {
      return (
        <Section title={t.trkInternalPreview} anchor="case-tracking-preview">
          <Empty>{t.trkInternalNoDiagnostics}</Empty>
        </Section>
      );
    }
    return (
      <Section title={t.trkInternalPreview} anchor="case-tracking-preview">
        <ErrorBox error={view.error} onRetry={view.refresh} />
      </Section>
    );
  }
  const s = view.data.customerView.summary;
  const pct = s.applicableMilestones > 0
    ? Math.max(0, Math.min(100, Math.round((s.completedMilestones / s.applicableMilestones) * 100)))
    : 0;

  return (
    <Section title={t.trkInternalPreview} anchor="case-tracking-preview" hint={t.trkInternalDiagnostics}>
      {view.error ? <div className="mb-2"><ErrorBox error={view.error} onRetry={view.refresh} /></div> : null}
      <div className="flex flex-wrap items-center gap-1.5">
        <span className="inline-flex items-center gap-1 rounded-[var(--r-pill)] bg-[var(--bg)] px-2.5 py-1 text-[0.625rem] font-bold st-mute">
          <Eye aria-hidden className="h-3 w-3" />
          {t.trkInternalPreview}
        </span>
        <Pill tone="info">
          {t.trkInternalCustomerStatus}: {label(t as unknown as Record<string, string>, `trkSt${s.customerStatus}`)}
        </Pill>
        <Pill tone="mute">{t.trkInternalSourceStatus}: {s.sourceStatus}</Pill>
        {s.delay?.active ? <Pill tone="warn">{t.trkDelayTitle}</Pill> : null}
      </div>
      <p className="mt-2 text-xs st-mute">
        {label(t as unknown as Record<string, string>, s.statusDescriptionKey)}
      </p>
      <div className="mt-3 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
        <div className="flex items-center justify-between gap-2 text-xs">
          <span className="flex items-center gap-1.5 font-semibold st-mute">
            <ShieldCheck aria-hidden className="h-3.5 w-3.5" />
            {t.trkMilestonesTitle}
          </span>
          <span className="tnum font-bold">{s.completedMilestones}/{s.applicableMilestones}</span>
        </div>
        <div
          className="mt-2 h-1.5 overflow-hidden rounded-full bg-[var(--bg-deep)]"
          role="progressbar"
          aria-valuenow={pct}
          aria-valuemin={0}
          aria-valuemax={100}
          aria-label={t.trkMilestonesTitle}
        >
          <div
            className="h-full rounded-full bg-[var(--accent)] transition-[width] duration-[var(--dur-panel)] ease-[var(--ease-out)]"
            style={{ width: `${pct}%` }}
          />
        </div>
      </div>
      <dl className="mt-2 grid grid-cols-2 gap-2 text-xs sm:grid-cols-4">
        <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 shadow-[var(--shadow-1)]">
          <dt className="flex items-center gap-1 st-faint"><CheckCircle2 aria-hidden className="h-3 w-3" />{t.trkCurrentMilestone}</dt>
          <dd className="mt-0.5 truncate font-semibold">{s.currentMilestoneCode ?? t.trkNotAvailable}</dd>
        </div>
        <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 shadow-[var(--shadow-1)]">
          <dt className="flex items-center gap-1 st-faint"><ShieldCheck aria-hidden className="h-3 w-3" />{t.trkMilestonesTitle}</dt>
          <dd className="tnum mt-0.5 font-semibold">{s.completedMilestones}/{s.applicableMilestones}</dd>
        </div>
        <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 shadow-[var(--shadow-1)]">
          <dt className="flex items-center gap-1 st-faint"><CalendarDays aria-hidden className="h-3 w-3" />{t.trkPlannedCompletion}</dt>
          <dd className="tnum mt-0.5 font-semibold">
            {s.estimate.kind === 'planned' && s.estimate.plannedCompletionUtc
              ? formatDateTime(s.estimate.plannedCompletionUtc, lang)
              : s.estimate.kind === 'completed' ? t.trkEtaCompleted
              : t.trkNoPlannedCompletion}
          </dd>
        </div>
        <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 shadow-[var(--shadow-1)]">
          <dt className="flex items-center gap-1 st-faint"><Clock aria-hidden className="h-3 w-3" />{t.trkLastVerified}</dt>
          <dd className="tnum mt-0.5 font-semibold">
            {s.lastVerifiedAtUtc ? formatDateTime(s.lastVerifiedAtUtc, lang) : t.trkNotAvailable}
          </dd>
        </div>
      </dl>
      <ol className="mt-3 flex flex-wrap gap-1.5 text-[0.6875rem]">
        {view.data.customerView.milestones.map((m) => {
          const tone = m.state === 'completed' ? 'ok' : m.state === 'inProgress' ? 'info' : m.state === 'skipped' ? 'mute' : 'warn';
          return (
            <li key={m.code}>
              <Pill tone={tone}>
                {label(t as unknown as Record<string, string>, `trkMs${m.code[0].toUpperCase()}${m.code.slice(1)}`)}
                {' · '}
                {label(t as unknown as Record<string, string>, `trkMsState${m.state}`)}
              </Pill>
            </li>
          );
        })}
      </ol>
      <div className="mt-3">
        <p className="text-xs font-semibold">{t.trkInternalDiagnostics}</p>
        {view.data.diagnostics.length === 0 ? (
          <Empty>{t.trkInternalNoDiagnostics}</Empty>
        ) : (
          <>
          <ul tabIndex={0} role="region" aria-label={t.trkInternalDiagnostics} className="mt-1.5 flex max-h-64 flex-col gap-1 overflow-y-auto">
            {view.data.diagnostics.slice(0, 20).map((d, i) => (
              <li key={`${d.source}-${d.sourceId ?? i}`} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-[0.6875rem]">
                <span className="flex min-w-0 items-center gap-1.5">
                  <span aria-hidden className={`h-1.5 w-1.5 shrink-0 rounded-full ${d.customerVisible ? 'bg-[var(--ok)]' : 'bg-[var(--ink-3)]'}`} />
                  <span className="shrink-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-1.5 py-0.5 font-bold">{d.source}</span>
                  <span className="min-w-0 truncate st-mute">{d.eventType}</span>
                </span>
                <span className="flex shrink-0 items-center gap-1.5">
                  <span className="tnum st-faint">{formatDateTime(d.occurredAtUtc, lang)}</span>
                  <Pill tone={d.customerVisible ? 'ok' : 'mute'}>
                    {d.customerVisible ? t.trkInternalVisible : t.trkInternalHidden}
                  </Pill>
                </span>
              </li>
            ))}
          </ul>
            {view.data.diagnostics.length > 20 ? (
              <p className="tnum mt-1 text-[0.6875rem] st-faint">{formatCount(20, lang)} / {formatCount(view.data.diagnostics.length, lang)}</p>
            ) : null}
          </>
        )}
      </div>
    </Section>
  );
}
