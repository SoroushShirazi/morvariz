// Batch72 T9: Data Quality Center. Read-only hygiene checks over real records —
// nothing here writes, nothing auto-fixes. Every check reuses an existing list
// endpoint with the same permission gates as the owning page (a 403 on any one
// source degrades that check to "unavailable", never to fabricated green).
// Bounded: tasks scan caps at 200 (disclosed when the server reports more).

import type { ReactNode } from 'react';
import { ArrowUpRight, CheckCircle2, CircleAlert, LoaderCircle } from 'lucide-react';
import { Link, useParams } from 'react-router';
import { useLang } from '../i18n/lang';
import { formatDateTime } from '../i18n/format';
import {
  Empty,
  ErrorBox,
  Page,
  Skeleton,
  StatusText,
} from '../components/ui';
import { useApi } from '../components/useApi';

interface Invitation {
  invitationId: string;
  email: string;
  state: string;
  expiresAtUtc: string;
  createdAtUtc: string;
}

interface DQTask {
  taskId: string;
  caseId: string;
  title: string;
  status: string;
  assignedMembershipId?: string | null;
}

interface DQMember {
  membershipId: string;
  userName: string;
  status: string;
}

interface DQHealth {
  queues: {
    outboxDeadLetter: number;
    jobsDeadLetter: number;
  };
}

const TASK_SCAN_CAP = 200;

type CheckTone = 'ok' | 'warn' | 'err' | 'mute';

const TONE_CHROME: Record<CheckTone, { icon: string; chip: string }> = {
  ok: { icon: 'bg-[var(--ok-soft)] text-[var(--ok)]', chip: 'text-[var(--ok)]' },
  warn: { icon: 'bg-[var(--warn-soft)] text-[var(--warn)]', chip: 'text-[var(--warn)]' },
  err: { icon: 'bg-[var(--err-soft)] text-[var(--err)]', chip: 'text-[var(--err)]' },
  mute: { icon: 'bg-[var(--surface-tint)] st-faint', chip: 'st-faint' },
};

function CodeChip({ children }: { children: ReactNode }) {
  return (
    <code className="inline-flex items-center rounded-[4px] border border-[var(--border)] bg-[var(--surface-tint)] px-1.5 py-0.5 font-mono text-[0.625rem] font-semibold uppercase tracking-[0.06em] st-faint" dir="ltr">
      {children}
    </code>
  );
}

function ObservationRow({ to, title, detail, code }: {
  to?: string;
  title: ReactNode;
  detail: ReactNode;
  code?: ReactNode;
}) {
  const body = (
    <>
      <span className="min-w-0">
        <span className="flex items-center gap-1.5">
          {code ? <CodeChip>{code}</CodeChip> : null}
          <span className="truncate text-sm font-semibold">{title}</span>
        </span>
        <span className="tnum mt-0.5 block truncate text-xs st-faint">{detail}</span>
      </span>
      {to ? <ArrowUpRight aria-hidden className="size-3.5 shrink-0 st-faint" /> : null}
    </>
  );
  const cls =
    'flex min-h-[44px] items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 transition-colors hover:border-[var(--accent)] hover:bg-[var(--surface-tint)]';
  return to ? <Link to={to} className={cls}>{body}</Link> : <div className={cls}>{body}</div>;
}

function CheckCard({ code, title, hint, tone, loading, loaded, failed, onRetry, children }: {
  code: string;
  title: string;
  hint: string;
  tone: CheckTone;
  loading: boolean;
  /** True once the source payload exists: a failed refresh then keeps the rows. */
  loaded: boolean;
  failed: unknown;
  onRetry: () => void;
  children: ReactNode;
}) {
  const chrome = TONE_CHROME[failed ? 'err' : tone];
  return (
    <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
      <header className="flex flex-wrap items-center justify-between gap-2 border-b border-[var(--border)] px-4 py-3">
        <div className="flex min-w-0 items-center gap-2">
          <span className={`grid size-8 shrink-0 place-items-center rounded-full ${chrome.icon}`}>
            {loading && !loaded ? (
              <LoaderCircle aria-hidden className="size-4 animate-spin" />
            ) : failed || !loaded || tone === 'warn' || tone === 'err' ? (
              <CircleAlert aria-hidden className="size-4" />
            ) : (
              <CheckCircle2 aria-hidden className="size-4" />
            )}
          </span>
          <div className="min-w-0">
            <div className="flex flex-wrap items-center gap-1.5">
              <CodeChip>{code}</CodeChip>
              <h2 className="font-display truncate text-sm font-bold tracking-tight">{title}</h2>
            </div>
          </div>
        </div>
        <span className={`tnum rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-0.5 text-xs font-semibold ${chrome.chip}`}>
          {loading && !loaded ? '—' : hint}
        </span>
      </header>
      <div className="p-3 sm:p-4">
        {loading && !loaded ? (
          <Skeleton lines={2} />
        ) : failed && !loaded ? (
          <ErrorBox error={failed} onRetry={onRetry} />
        ) : (
          <>
            {/* Refresh failure with rows on screen: keep the real records and
                say they may be stale instead of replacing them. */}
            {failed ? <div className="mb-2"><ErrorBox error={failed} onRetry={onRetry} /></div> : null}
            {children}
          </>
        )}
      </div>
    </section>
  );
}

export function DataQualityPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const invites = useApi<Invitation[]>(`/orgs/${orgId}/invitations`);
  const tasks = useApi<{ items: DQTask[]; total: number }>(
    `/orgs/${orgId}/tasks?page=1&pageSize=${TASK_SCAN_CAP}`,
  );
  const roster = useApi<DQMember[]>(`/orgs/${orgId}/members`);
  const health = useApi<DQHealth>(`/orgs/${orgId}/ops/health`);

  const now = Date.now();
  const pending = (invites.data ?? []).filter((i) => i.state === 'Pending');
  const expired = pending.filter((i) => new Date(i.expiresAtUtc).getTime() < now);
  const byEmail = new Map<string, Invitation[]>();
  for (const inv of pending) {
    const key = inv.email.trim().toLowerCase();
    const list = byEmail.get(key) ?? [];
    list.push(inv);
    byEmail.set(key, list);
  }
  const duplicates = [...byEmail.entries()].filter(([, list]) => list.length > 1);

  const activeIds = new Set(
    (roster.data ?? []).filter((m) => m.status === 'Active').map((m) => m.membershipId),
  );
  // Only judge staleness when both sources are real: a missing roster would
  // otherwise mark every assigned task as orphaned.
  const staleTasks = roster.data && tasks.data
    ? (tasks.data.items ?? []).filter(
        (task) => task.assignedMembershipId && !activeIds.has(task.assignedMembershipId),
      )
    : [];
  const tasksTruncated = (tasks.data?.total ?? 0) > (tasks.data?.items.length ?? 0);

  const deadLetters = (health.data?.queues.outboxDeadLetter ?? 0) + (health.data?.queues.jobsDeadLetter ?? 0);

  const issueCount =
    expired.length +
    duplicates.length +
    (roster.data && tasks.data ? staleTasks.length : 0) +
    (health.data ? deadLetters : 0);

  const summary = [
    { code: 'DQ-INV-EXP', label: t.dqExpiredInvites, value: invites.data ? expired.length : '—', tone: expired.length > 0 ? 'warn' : 'mute' },
    { code: 'DQ-INV-DUP', label: t.dqDuplicateInvites, value: invites.data ? duplicates.length : '—', tone: duplicates.length > 0 ? 'warn' : 'mute' },
    { code: 'DQ-TASK-ORPHAN', label: t.dqStaleTasks, value: roster.data && tasks.data ? staleTasks.length : '—', tone: staleTasks.length > 0 ? 'warn' : 'mute' },
    { code: 'DQ-QUEUE-DLQ', label: t.dqDeadLetter, value: health.data ? deadLetters : '—', tone: deadLetters > 0 ? 'err' : 'mute' },
  ] as const;

  return (
    <Page title={t.dataQuality} description={t.dataQualityHint}>
      <div className="flex flex-col gap-4">
        <div className="grid gap-2.5 sm:grid-cols-2 xl:grid-cols-4" aria-label={t.dataQuality}>
          {summary.map((s) => (
            <div key={s.code} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
              <div className="flex items-center justify-between gap-2">
                <CodeChip>{s.code}</CodeChip>
                <span className={`tnum text-xl font-bold ${s.tone === 'warn' ? 'text-[var(--warn)]' : s.tone === 'err' ? 'text-[var(--err)]' : 'st-faint'}`}>
                  {s.value}
                </span>
              </div>
              <p className="mt-1.5 truncate text-xs font-semibold st-mute">{s.label}</p>
            </div>
          ))}
        </div>

        <div className="grid gap-3 xl:grid-cols-2">
          <CheckCard
            code="DQ-INV-EXP"
            title={t.dqExpiredInvites}
            hint={invites.data ? `${expired.length}` : t.unavailable}
            tone={!invites.data ? 'mute' : expired.length > 0 ? 'warn' : 'ok'}
            loading={invites.loading}
            loaded={!!invites.data}
            failed={invites.error}
            onRetry={invites.refresh}
          >
            {!invites.data ? (
              <p className="text-sm st-mute" role="status">{t.dqExpiredInvites}: {t.unavailable}</p>
            ) : expired.length === 0 ? <Empty>{t.dqNoIssues}</Empty> : (
              <ul className="flex flex-col gap-1.5">
                {expired.map((inv) => (
                  <li key={inv.invitationId}>
                    <ObservationRow
                      to={`/org/${orgId}/invitations?ivstate=Pending`}
                      title={<span dir="ltr">{inv.email}</span>}
                      detail={<span dir="ltr">{formatDateTime(inv.expiresAtUtc, lang)}</span>}
                      code="INV"
                    />
                  </li>
                ))}
              </ul>
            )}
          </CheckCard>

          <CheckCard
            code="DQ-INV-DUP"
            title={t.dqDuplicateInvites}
            hint={invites.data ? `${duplicates.length}` : t.unavailable}
            tone={!invites.data ? 'mute' : duplicates.length > 0 ? 'warn' : 'ok'}
            loading={invites.loading}
            loaded={!!invites.data}
            failed={invites.error}
            onRetry={invites.refresh}
          >
            {!invites.data ? (
              <p className="text-sm st-mute" role="status">{t.dqDuplicateInvites}: {t.unavailable}</p>
            ) : duplicates.length === 0 ? <Empty>{t.dqNoIssues}</Empty> : (
              <ul className="flex flex-col gap-1.5">
                {duplicates.map(([email, list]) => (
                  <li key={email}>
                    <ObservationRow
                      to={`/org/${orgId}/invitations?ivstate=Pending`}
                      title={<span dir="ltr">{email}</span>}
                      detail={<span className="tnum">{list.length}</span>}
                      code="DUP"
                    />
                  </li>
                ))}
              </ul>
            )}
          </CheckCard>

          <CheckCard
            code="DQ-TASK-ORPHAN"
            title={t.dqStaleTasks}
            hint={roster.data && tasks.data ? (tasksTruncated ? `${staleTasks.length}+` : `${staleTasks.length}`) : t.unavailable}
            tone={roster.data && tasks.data ? (staleTasks.length > 0 ? 'warn' : 'ok') : 'mute'}
            loading={tasks.loading || roster.loading}
            loaded={!!tasks.data && !!roster.data}
            failed={tasks.error ?? roster.error}
            onRetry={() => { tasks.refresh(); roster.refresh(); }}
          >
            {!tasks.data || !roster.data ? (
              <p className="text-sm st-mute" role="status">{t.dqStaleTasks}: {t.unavailable}</p>
            ) : staleTasks.length === 0 ? <Empty>{t.dqNoIssues}</Empty> : (
              <>
                <ul className="flex flex-col gap-1.5">
                  {staleTasks.map((task) => (
                    <li key={task.taskId}>
                      <ObservationRow
                        to={`/org/${orgId}/cases/${task.caseId}#task-${task.taskId}`}
                        title={task.title}
                        detail={<StatusText code={task.status} />}
                      />
                    </li>
                  ))}
                </ul>
                {tasksTruncated ? (
                  <p className="tnum mt-2 text-xs st-mute" role="status" dir="ltr">
                    {tasks.data?.items.length} / {tasks.data?.total}
                  </p>
                ) : null}
              </>
            )}
          </CheckCard>

          <CheckCard
            code="DQ-QUEUE-DLQ"
            title={t.dqDeadLetter}
            hint={health.data ? `${deadLetters}` : t.unavailable}
            tone={!health.data ? 'mute' : deadLetters > 0 ? 'err' : 'ok'}
            loading={health.loading}
            loaded={!!health.data}
            failed={health.error}
            onRetry={health.refresh}
          >
            {!health.data ? (
              // No queue payload is "not checked", never zero dead letters.
              <p className="text-sm st-mute" role="status">{t.dqDeadLetter}: {t.unavailable}</p>
            ) : deadLetters === 0 ? <Empty>{t.dqNoIssues}</Empty> : (
              <ul className="flex flex-col gap-1.5">
                <li>
                  <ObservationRow
                    to={`/org/${orgId}/ops`}
                    title="outbox"
                    detail={`${t.dqDeadLetter}: ${health.data.queues.outboxDeadLetter}`}
                    code="OUT"
                  />
                </li>
                <li>
                  <ObservationRow
                    to={`/org/${orgId}/ops`}
                    title="jobs"
                    detail={`${t.dqDeadLetter}: ${health.data.queues.jobsDeadLetter}`}
                    code="JOB"
                  />
                </li>
              </ul>
            )}
          </CheckCard>
        </div>

        {invites.data && tasks.data && roster.data && health.data &&
          !invites.loading && !tasks.loading && !roster.loading && !health.loading &&
          !invites.error && !tasks.error && !roster.error && !health.error && issueCount === 0 ? (
          <p className="text-sm st-mute" role="status">{t.dqNoIssues}</p>
        ) : null}
      </div>
    </Page>
  );
}
