// G50: release and support center (read-only, from live endpoints).
// Version from /api/v1/info; version changes + DB compatibility from the
// ops-health migration state (applied migrations are the real change record —
// no invented changelog); update status states the manual-installer reality;
// rollback guidance enforces the backup-first rule (P3106). Migration detail
// needs audit.read — without it the page degrades to version + guidance.

import { useParams } from 'react-router';
import { useState } from 'react';
import { useLang } from '../i18n/lang';
import { formatCount } from '../i18n/format';
import { Empty, ErrorBox, Page, Pill, SecondaryButton, Section, Skeleton } from '../components/ui';
import { useApi } from '../components/useApi';
import { displayVersion } from '../utils/version';

interface ServiceInfo {
  service: string;
  version: string;
  environment: string;
  framework: string;
  utcNow: string;
}

interface OpsHealth {
  database: { status: string; connected: boolean; appliedCount: number; applied: string[]; pending: string[]; note: string };
}

export function ReleasePage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const info = useApi<ServiceInfo>('/info');
  const health = useApi<OpsHealth>(`/orgs/${orgId}/ops/health`);
  const dbNote = health.data
    ? health.data.database.connected
      ? (t.opsDatabaseNote as string)
          .replace('{applied}', formatCount(health.data.database.appliedCount, lang))
          .replace('{pending}', formatCount(health.data.database.pending.length, lang))
      : t.opsDatabaseOfflineNote
    : '';

  return (
    <Page title={t.release} eyebrow={t.navGroupGovernance} description={t.releaseHint}>
      <div className="flex flex-col gap-4">
        <Section title={t.releaseVersion} hint={info.data ? displayVersion(info.data.version) : '—'}>
          {info.loading ? (
            <Skeleton lines={2} />
          ) : info.error ? (
            <ErrorBox error={info.error} onRetry={info.refresh} />
          ) : !info.data ? (
            <Empty />
          ) : (
            <div className="flex flex-col gap-3">
              <div className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-4">
                <span aria-hidden className="absolute inset-x-0 top-0 h-[3px] bg-[var(--accent)]" />
                <div className="flex flex-wrap items-end justify-between gap-3">
                  <div className="min-w-0">
                    <p className="tnum font-display break-all text-[1.65rem] font-bold leading-tight" dir="ltr">{displayVersion(info.data.version)}</p>
                    <p className="mt-0.5 text-xs st-faint">{info.data.service}</p>
                  </div>
                  <CopyButton value={displayVersion(info.data.version)} />
                </div>
              </div>
              <div className="flex flex-wrap gap-1.5">
                <Pill tone="mute"><span className="tnum" dir="ltr">{info.data.environment} · {info.data.framework}</span></Pill>
                <Pill tone="info"><span className="tnum" dir="ltr">{info.data.utcNow}</span></Pill>
              </div>
            </div>
          )}
        </Section>

        <Section title={t.releaseChanges} hint={t.releaseChangesHint}>
          {health.loading ? (
            <Skeleton lines={3} />
          ) : health.error ? (
            <ErrorBox error={health.error} onRetry={health.refresh} />
          ) : !health.data ? (
            <Empty />
          ) : (
            <>
              <div className="mb-3 flex flex-wrap items-end justify-between gap-2">
                <div className="grid flex-1 grid-cols-2 gap-2 sm:max-w-sm">
                  <div className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 ps-3.5">
                    <span aria-hidden className="absolute inset-y-0 start-0 w-[3px] bg-[var(--ok)]" />
                    <p className="text-[11px] font-semibold st-faint">{t.releaseApplied}</p>
                    <p className="tnum mt-0.5 text-2xl font-bold leading-none">{health.data.database.appliedCount}</p>
                  </div>
                  <div className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 ps-3.5">
                    <span aria-hidden className="absolute inset-y-0 start-0 w-[3px]" style={{ background: health.data.database.pending.length > 0 ? 'var(--warn)' : 'var(--border-strong)' }} />
                    <p className="text-[11px] font-semibold st-faint">{t.releasePending}</p>
                    <p className="tnum mt-0.5 text-2xl font-bold leading-none">{health.data.database.pending.length}</p>
                  </div>
                </div>
                <CopyButton value={health.data.database.applied.join('\n')} />
              </div>
              {health.data.database.applied.length === 0 ? (
                <Empty title={t.releaseApplied}>{dbNote}</Empty>
              ) : (
                <ol tabIndex={0} className="flex max-h-72 flex-col gap-0.5 overflow-auto overscroll-contain rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-1.5">
                  {health.data.database.applied.map((m) => (
                    <MigrationRow key={m} short={shortMigrationName(m)} full={m} />
                  ))}
                </ol>
              )}
              {health.data.database.pending.length > 0 ? (
                <ul className="mt-2 flex flex-col gap-1">
                  {health.data.database.pending.map((m) => (
                    <MigrationRow key={m} short={shortMigrationName(m)} full={m} pending />
                  ))}
                </ul>
              ) : null}
              <p className="mt-2 text-xs st-faint">{dbNote}</p>
            </>
          )}
        </Section>

        <Section title={t.releaseUpdate} hint={t.releaseUpdateHint}>
          <div className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 ps-3.5">
            <span aria-hidden className="absolute inset-y-0 start-0 w-[3px] bg-[var(--info)]" />
            <p className="text-xs st-mute">{t.releaseUpdateBody}</p>
          </div>
        </Section>

        <Section title={t.releaseRollback} hint={t.releaseRollbackHint}>
          <div className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 ps-3.5">
            <span aria-hidden className="absolute inset-y-0 start-0 w-[3px] bg-[var(--warn)]" />
            <p className="text-xs st-mute">{t.releaseRollbackBody}</p>
          </div>
        </Section>

        <Section title={t.releaseTroubleshoot} hint={t.releaseTroubleshootHint}>
          <div className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 ps-3.5">
            <span aria-hidden className="absolute inset-y-0 start-0 w-[3px] bg-[var(--craft)]" />
            <p className="tnum text-xs st-mute">{t.releaseTroubleshootBody}</p>
            <div className="mt-2 flex flex-wrap gap-1.5" dir="ltr">
              {['/health/live', '/health/ready'].map((path) => (
                <span
                  key={path}
                  className="tnum inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] py-0.5 ps-2.5 pe-0.5 font-mono text-xs font-semibold"
                >
                  {path}
                  <CopyButton value={path} compact />
                </span>
              ))}
            </div>
          </div>
        </Section>
      </div>
    </Page>
  );
}

function shortMigrationName(full: string): string {
  // Migration ids are `YYYYMMDDHHMMSS_Name`: the timestamp is sorting metadata,
  // not reading content. Display the human part only; the Copy button and the
  // row tooltip keep the full id for exact reference.
  return full.replace(/^\d+_/, '');
}

function MigrationRow({ short, full, pending = false }: { short: string; full: string; pending?: boolean }) {
  const { t } = useLang();
  return (
    <li
      title={full}
      aria-label={pending ? `${short} — ${t.releasePending}` : short}
      className={`tnum relative shrink-0 overflow-hidden rounded-[var(--r-sm)] px-2 py-1 text-xs ${pending ? 'border border-[var(--warn)] bg-[var(--warn-soft)] ps-2.5' : 'hover:bg-[var(--surface-tint)]'}`}
    >
      {pending ? <span aria-hidden className="absolute inset-y-0 start-0 w-[3px] bg-[var(--warn)]" /> : null}
      <span className="flex flex-wrap items-center justify-between gap-2">
        <span className="block min-w-0 flex-1 truncate">{short}</span>
        {pending ? <Pill tone="warn">{t.releasePending}</Pill> : null}
      </span>
    </li>
  );
}

function CopyButton({ value, compact = false }: { value: string; compact?: boolean }) {
  const { t } = useLang();
  const [done, setDone] = useState(false);
  return (
    <SecondaryButton
      type="button"
      onClick={() => {
        const mark = () => {
          setDone(true);
          window.setTimeout(() => setDone(false), 1600);
        };
        try {
          const result = navigator.clipboard?.writeText(value);
          if (result && typeof result.then === 'function') {
            void result.then(mark).catch(() => undefined);
          } else {
            mark();
          }
        } catch {
          /* clipboard unavailable: keep the value selectable instead */
        }
      }}
    >
      <span aria-live="polite" className={compact ? 'text-xs' : undefined}>{done ? t.copiedValue : t.copyValue}</span>
    </SecondaryButton>
  );
}
