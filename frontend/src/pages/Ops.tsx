// G48: reliability + recovery center (read-only ops over live state).
// Every figure comes from GET ops/health; backup is honestly reported as
// unverified (no mechanism exists — phase 509 NOT_STARTED), never green.

import { useParams } from 'react-router';
import type { ReactNode } from 'react';
import { useLang, tx } from '../i18n/lang';
import type { Dict } from '../i18n/strings';
import { formatCount, formatDateTime } from '../i18n/format';
import { serverText } from '../i18n/serverText';
import { Empty, ErrorBox, Page, Pill, Skeleton, StatusText } from '../components/ui';
import { useApi } from '../components/useApi';
import { displayVersion } from '../utils/version';

interface OpsFailure {
  kind: string;
  ref: string;
  message: string;
  at: string;
}

interface OpsHealth {
  orgId: string;
  overall: string;
  database: {
    status: string;
    connected: boolean;
    appliedCount: number;
    applied: string[];
    pending: string[];
    note: string;
    noteCode?: string | null;
  };
  queues: {
    status: string;
    outboxPending: number;
    outboxOverdue: number;
    outboxDeadLetter: number;
    jobsQueued: number;
    jobsRunning: number;
    jobsDeadLetter: number;
    note: string;
    noteCode?: string | null;
  };
  storage: { status: string; maxBytes: number; usedBytes: number; fileCount: number; note: string; noteCode?: string | null };
  service: { service: string; version: string; environment: string; framework: string; utcNow: string };
  deployment: { windowsServiceEnabled: boolean; frontendBundleConfigured: boolean };
  backup: { status: string; lastVerifiedUtc: string | null; mechanism: string; verificationPath: string; verificationPathCode?: string | null };
  recentFailures: OpsFailure[];
  truncated: boolean;
  asOfUtc: string;
}

function statusTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' | 'craft' {
  switch (status) {
    case 'available': return 'ok';
    case 'degraded': return 'warn';
    case 'unavailable': return 'err';
    case 'unverified': return 'mute';
    default: return 'info';
  }
}

function formatBytes(bytes: number): string {
  if (!Number.isFinite(bytes) || bytes < 0) return '—';
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  if (bytes < 1024 * 1024 * 1024) return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
  return `${(bytes / (1024 * 1024 * 1024)).toFixed(1)} GB`;
}

const TONE_COLOR: Record<ReturnType<typeof statusTone>, string> = {
  ok: 'var(--ok)',
  warn: 'var(--warn)',
  err: 'var(--err)',
  info: 'var(--info)',
  mute: 'var(--ink-3)',
  craft: 'var(--craft)',
};

/** QA-04: localized note from the server's stable code. Installed API builds
 *  that predate `noteCode` still send the old fixed English templates; those are
 *  recognized here so the note is localized without inventing new text. */
function opsNote(
  t: unknown,
  code: string | null | undefined,
  fallback: string,
  values: Record<string, string | number>,
): string {
  if (code) return serverText(t as Dict, code, fallback, values);
  const d = t as Record<string, string>;
  if (/^\d+ applied, \d+ pending\.$/.test(fallback)) return tx(d.srv_ops_note_databaseApplied ?? fallback, values);
  if (fallback === 'Database is not reachable; migration state could not be read.') return d.srv_ops_note_databaseUnreachable ?? fallback;
  if (fallback.startsWith('Live per-organization depths.')) return d.srv_ops_note_queues ?? fallback;
  if (/^Live bytes from stored file metadata/.test(fallback)) return tx(d.srv_ops_note_storage ?? fallback, values);
  if (fallback.startsWith('No backup mechanism exists yet')) return d.srv_ops_note_backupVerification ?? fallback;
  return fallback;
}

/** Tone-accent status card: the accent restates the section's real status,
 * never decorates a healthy surface as a warning. */
function OpsCard({ title, hint, tone, children, className = '' }: {
  title: string;
  hint?: ReactNode;
  tone: string;
  children: ReactNode;
  className?: string;
}) {
  return (
    <section className={`relative min-w-0 overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)] sm:p-5 ${className}`}>
      <span aria-hidden className="absolute inset-y-0 start-0 w-[3px]" style={{ background: tone }} />
      <div className="mb-3 flex flex-wrap items-center justify-between gap-2 ps-1">
        <h2 className="font-display text-[1rem] font-bold tracking-tight">{title}</h2>
        {hint ? <span className="tnum text-xs st-mute">{hint}</span> : null}
      </div>
      <div className="ps-1">{children}</div>
    </section>
  );
}

export function OpsPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const health = useApi<OpsHealth>(`/orgs/${orgId}/ops/health`);

  return (
    <Page title={t.ops} eyebrow={t.navGroupGovernance} description={t.opsHint}>
      <div className="flex flex-col gap-3">
        {health.loading ? (
          <Skeleton lines={4} />
        ) : health.error ? (
          <ErrorBox error={health.error} onRetry={health.refresh} />
        ) : !health.data ? (
          <Empty />
        ) : (
          <>
            <OpsCard title={t.opsOverall} hint={<>{t.asOf}: <span className="tnum" dir="ltr">{formatDateTime(health.data.asOfUtc, lang)}</span></>} tone={TONE_COLOR[statusTone(health.data.overall)]}>
              <div className="flex flex-wrap items-center gap-3">
                <Pill tone={statusTone(health.data.overall)}><StatusText code={health.data.overall} /></Pill>
                <span className="tnum text-xs st-faint" dir="ltr">
                  {displayVersion(health.data.service.version)} · {health.data.service.environment}
                </span>
              </div>
            </OpsCard>

            <div className="grid gap-3 lg:grid-cols-2">
              <OpsCard title={t.opsDatabase} hint={`${t.opsApplied}: ${formatCount(health.data.database.appliedCount, lang)}`} tone={TONE_COLOR[statusTone(health.data.database.status)]}>
                <div className="mb-2 flex flex-wrap gap-1.5">
                  <Pill tone={statusTone(health.data.database.status)}><StatusText code={health.data.database.status} /></Pill>
                  <Pill tone={health.data.database.connected ? 'ok' : 'err'}>
                    <span className="tnum">
                      {t.opsConnected}: {health.data.database.connected ? t.yes : t.no}
                    </span>
                  </Pill>
                  {health.data.database.pending.length > 0 ? (
                    <Pill tone="warn">
                      <span className="tnum">{t.opsPending}: {health.data.database.pending.length}</span>
                    </Pill>
                  ) : null}
                </div>
                <p className="text-xs st-faint">
                  {health.data.database.connected
                    ? opsNote(t, health.data.database.noteCode, health.data.database.note, {
                        applied: formatCount(health.data.database.appliedCount, lang),
                        pending: formatCount(health.data.database.pending.length, lang),
                      })
                    : t.opsDatabaseOfflineNote}
                </p>
                {health.data.database.pending.length > 0 ? (
                  <ul className="mt-2 flex flex-col gap-1">
                    {health.data.database.pending.map((m) => (
                      <li key={m} className="tnum truncate rounded-[var(--r-sm)] border border-[var(--warn)] bg-[var(--warn-soft)] px-2 py-1 text-xs st-mute">{m}</li>
                    ))}
                  </ul>
                ) : null}
              </OpsCard>

              <OpsCard title={t.opsQueues} hint={`${t.opsOutboxPending}: ${formatCount(health.data.queues.outboxPending, lang)}`} tone={TONE_COLOR[statusTone(health.data.queues.status)]}>
                <div className="mb-2 flex flex-wrap gap-1.5">
                  <Pill tone={statusTone(health.data.queues.status)}><StatusText code={health.data.queues.status} /></Pill>
                  <Pill tone={health.data.queues.outboxDeadLetter > 0 ? 'warn' : 'mute'}>
                    <span className="tnum">{t.opsOutboxDead}: {health.data.queues.outboxDeadLetter}</span>
                  </Pill>
                  <Pill tone={health.data.queues.jobsDeadLetter > 0 ? 'warn' : 'mute'}>
                    <span className="tnum">{t.opsJobsDead}: {health.data.queues.jobsDeadLetter}</span>
                  </Pill>
                  <Pill tone="info">
                    <span className="tnum">{t.opsOutboxPending}: {health.data.queues.outboxPending} · {t.opsJobsQueued}: {health.data.queues.jobsQueued}</span>
                  </Pill>
                </div>
                <p className="text-xs st-faint">{opsNote(t, health.data.queues.noteCode, health.data.queues.note, {})}</p>
              </OpsCard>

              <OpsCard title={t.opsStorage} hint={`${t.opsFiles}: ${formatCount(health.data.storage.fileCount, lang)}`} tone={TONE_COLOR[statusTone(health.data.storage.status)]}>
                <div className="mb-2 flex flex-wrap gap-1.5">
                  <Pill tone={statusTone(health.data.storage.status)}><StatusText code={health.data.storage.status} /></Pill>
                  <Pill tone="info">
                    <span className="tnum" dir="ltr">{formatBytes(health.data.storage.usedBytes)} / {formatBytes(health.data.storage.maxBytes)}</span>
                  </Pill>
                </div>
                <p className="text-xs st-faint">{opsNote(t, health.data.storage.noteCode, health.data.storage.note, {
                  files: formatCount(health.data.storage.fileCount, lang),
                })}</p>
              </OpsCard>

              <OpsCard title={t.opsVersion} hint={displayVersion(health.data.service.version)} tone="var(--border-strong)">
                <dl className="grid gap-2 text-xs sm:grid-cols-2">
                  <div>
                    <dt className="st-faint">{t.opsVersion}</dt>
                    <dd className="tnum mt-0.5 font-semibold break-words" dir="ltr">{health.data.service.service} · {health.data.service.environment} · {health.data.service.framework}</dd>
                  </div>
                  <div>
                    <dt className="st-faint">{t.opsWindowsService}</dt>
                    <dd className="tnum mt-0.5 font-semibold">{health.data.deployment.windowsServiceEnabled ? t.yes : t.no}</dd>
                  </div>
                  <div>
                    <dt className="st-faint">{t.opsFrontend}</dt>
                    <dd className="tnum mt-0.5 font-semibold">{health.data.deployment.frontendBundleConfigured ? t.yes : t.no}</dd>
                  </div>
                </dl>
              </OpsCard>

              <OpsCard title={t.opsBackup} hint={<StatusText code={health.data.backup.status} />} tone={TONE_COLOR[statusTone(health.data.backup.status)]}>
                <div className="mb-2">
                  <Pill tone={statusTone(health.data.backup.status)}><StatusText code={health.data.backup.status} /></Pill>
                </div>
                <p className="tnum break-all rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1.5 text-xs st-faint" dir="auto">
                  {health.data.backup.status === 'unverified'
                    ? opsNote(t, health.data.backup.verificationPathCode, health.data.backup.verificationPath, {})
                    : health.data.backup.verificationPath}
                </p>
              </OpsCard>

              <OpsCard title={t.opsFailures} hint={`${t.opsFailures}: ${formatCount(health.data.recentFailures.length, lang)}`} tone={health.data.recentFailures.length > 0 ? 'var(--err)' : 'var(--border-strong)'}>
                {health.data.recentFailures.length === 0 ? (
                  <Empty>{t.noFailures}</Empty>
                ) : (
                  <ul className="flex flex-col gap-1.5">
                    {health.data.recentFailures.map((f, i) => (
                      <li key={`${f.kind}-${i}`} className="relative overflow-hidden rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 ps-3 text-xs">
                        <span aria-hidden className="absolute inset-y-0 start-0 w-[3px] bg-[var(--err)]" />
                        <span className="tnum block truncate font-medium">{f.kind} · {f.ref}</span>
                        <span className="block truncate st-faint">{f.message}</span>
                      </li>
                    ))}
                  </ul>
                )}
              </OpsCard>
            </div>
          </>
        )}
      </div>
    </Page>
  );
}
