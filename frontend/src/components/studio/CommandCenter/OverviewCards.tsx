// Command Center — overview strip (the "attention" row).
//
// Answers "what needs attention now?" in the first viewport: every number is
// a server-side total (pageSize=1, never counted from rendered rows) and every
// card links to its filtered queue so the metric definition stays visible.
// Sources: GET /orgs/{orgId}/cases (open / overdue / due-week / submitted)
// and GET /orgs/{orgId}/tasks (open / in-progress / blocked / unassigned /
// mine). One slow or failed query keeps the strip in skeleton/error instead of
// rendering silent zeros; a 403 renders the calm permission state.

import { Link } from 'react-router';
import { Lock } from 'lucide-react';
import { useLang } from '../../../i18n/lang';
import { formatCount } from '../../../i18n/format';
import { useApi } from '../../useApi';
import { Empty, ErrorBox, Section, Skeleton } from '../../ui';
import { isForbidden } from './types';

interface CardDef {
  label: string;
  to: string;
  scope: string;
  total: number | undefined;
  error: unknown;
}

function PermissionState({ scope }: { scope: string }) {
  const { t } = useLang();
  return (
    <div role="status" className="flex items-start gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
      <Lock aria-hidden className="mt-0.5 h-4 w-4 shrink-0 text-[var(--ink-3)]" />
      <div className="min-w-0">
        <p className="font-semibold">{t.ctNoAccess}</p>
        <p className="mt-0.5 text-xs st-mute">
          {t.ctScope}: <span className="tnum" dir="ltr">{scope}</span>
        </p>
      </div>
    </div>
  );
}

export function OverviewCards({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();

  const open = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/cases?includeClosed=false&sort=due&page=1&pageSize=1`,
  );
  const overdue = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/cases?includeClosed=false&sort=due&page=1&pageSize=1&due=overdue`,
  );
  const week = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/cases?includeClosed=false&sort=due&page=1&pageSize=1&due=week`,
  );
  const submitted = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/cases?includeClosed=false&status=Submitted&page=1&pageSize=1`,
  );
  const openTasks = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/tasks?status=Open&page=1&pageSize=1`,
  );
  const progTasks = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/tasks?status=InProgress&page=1&pageSize=1`,
  );
  const blockedTasks = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/tasks?status=Blocked&page=1&pageSize=1`,
  );
  const unassignedTasks = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/tasks?status=Open&assignedTo=unassigned&page=1&pageSize=1`,
  );
  const myTasks = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/tasks?assignedTo=me&page=1&pageSize=1`,
  );

  const cards: CardDef[] = [
    { label: t.openCases, to: `/org/${orgId}/queue`, scope: 'cases.read', total: open.data?.total, error: open.error },
    { label: t.overdue, to: `/org/${orgId}/queue?due=overdue`, scope: 'cases.read', total: overdue.data?.total, error: overdue.error },
    { label: t.dueSoon, to: `/org/${orgId}/queue?due=week`, scope: 'cases.read', total: week.data?.total, error: week.error },
    { label: t.submitted, to: `/org/${orgId}/queue?status=Submitted`, scope: 'cases.read', total: submitted.data?.total, error: submitted.error },
    { label: t.ex_openTasks, to: `/org/${orgId}/queue?view=tasks&taskStatus=Open`, scope: 'tasks.read', total: openTasks.data?.total, error: openTasks.error },
    { label: t.taskInProgress, to: `/org/${orgId}/queue?view=tasks&taskStatus=InProgress`, scope: 'tasks.read', total: progTasks.data?.total, error: progTasks.error },
    { label: t.ex_blocked, to: `/org/${orgId}/queue?view=tasks&taskStatus=Blocked`, scope: 'tasks.read', total: blockedTasks.data?.total, error: blockedTasks.error },
    { label: t.unassigned, to: `/org/${orgId}/queue?view=tasks&assignedTo=unassigned`, scope: 'tasks.read', total: unassignedTasks.data?.total, error: unassignedTasks.error },
    { label: t.assignedToMe, to: `/org/${orgId}/queue?view=tasks&assignedTo=me`, scope: 'tasks.read', total: myTasks.data?.total, error: myTasks.error },
  ];

  function refreshAll(): void {
    for (const q of [open, overdue, week, submitted, openTasks, progTasks, blockedTasks, unassignedTasks, myTasks]) q.refresh();
  }

  const pending = cards.some((c) => c.total === undefined && !c.error);
  const failed = cards.find((c) => c.error)?.error;

  return (
    <Section
      title={t.attention}
      action={
        <Link
          to={`/org/${orgId}/queue`}
          className="inline-flex min-h-[44px] items-center text-xs font-semibold text-[var(--accent-ink)] underline underline-offset-4"
        >
          {t.viewAll}
        </Link>
      }
    >
      {pending ? (
        <Skeleton lines={3} />
      ) : failed ? (
        isForbidden(failed) ? (
          <PermissionState scope={cards.find((c) => c.error === failed)?.scope ?? 'cases.read'} />
        ) : (
          <ErrorBox error={failed} onRetry={refreshAll} />
        )
      ) : cards.every((c) => (c.total ?? 0) === 0) ? (
        <Empty>{t.empty}</Empty>
      ) : (
        <ul className="grid grid-cols-2 gap-2 sm:grid-cols-3">
          {cards.map((c) => (
            <li key={c.label} className="min-w-0">
              <Link
                to={c.to}
                className="flex min-h-[76px] flex-col justify-center gap-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)]"
              >
                <span className="tnum text-xl font-bold leading-7">{formatCount(c.total ?? 0, lang)}</span>
                <span className="truncate text-xs st-mute">{c.label}</span>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}
