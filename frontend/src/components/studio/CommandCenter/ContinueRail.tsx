// Command Center — continue rail ("my work, resume where I left off").
//
// Source: GET /orgs/{orgId}/tasks?assignedTo=me&sort=due (real rows, not
// totals). Every row offers two reversible exits that never lose context:
// the case record and the single Studio renderer via ?caseId= deep-links
// (browser back returns here; no second viewer is embedded). A 403 renders
// the calm permission state, never a red error or a silent zero.

import { Link } from 'react-router';
import { Lock } from 'lucide-react';
import { useLang } from '../../../i18n/lang';
import { formatDate } from '../../../i18n/format';
import { useApi } from '../../useApi';
import { Empty, ErrorBox, Pill, Section, Skeleton, StatusText } from '../../ui';
import { isForbidden, taskTone, type CommandTaskRow } from './types';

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

export function ContinueRail({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const mine = useApi<{ items: CommandTaskRow[]; total: number }>(
    `/orgs/${orgId}/tasks?assignedTo=me&sort=due&page=1&pageSize=8`,
  );
  const rows = mine.data?.items ?? [];

  return (
    <Section
      title={t.myWork}
      action={
        <Link
          to={`/org/${orgId}/queue?view=tasks&assignedTo=me`}
          className="inline-flex min-h-[44px] items-center text-xs font-semibold text-[var(--accent-ink)] underline underline-offset-4"
        >
          {t.viewAll}
        </Link>
      }
    >
      {mine.loading && rows.length === 0 ? (
        <Skeleton lines={3} />
      ) : mine.error ? (
        isForbidden(mine.error) ? (
          <PermissionState scope="tasks.read" />
        ) : (
          <ErrorBox error={mine.error} onRetry={mine.refresh} />
        )
      ) : rows.length === 0 ? (
        <Empty>{t.noTasks}</Empty>
      ) : (
        <ul className="flex flex-col gap-2">
          {rows.map((row) => (
            <li
              key={row.taskId}
              className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 shadow-[var(--shadow-1)]"
            >
              <div className="flex flex-wrap items-center justify-between gap-2">
                <p className="min-w-0 flex-1 truncate text-sm font-semibold" dir="auto">
                  {row.title}
                </p>
                <Pill tone={taskTone(row.status)}>
                  <StatusText code={row.status} />
                </Pill>
              </div>
              {row.dueDate ? (
                <p className="tnum mt-1 text-xs st-mute">
                  {t.dueDate}: {formatDate(row.dueDate, lang)}
                </p>
              ) : null}
              {row.statusNote ? (
                <p className="mt-1 truncate text-xs st-faint" dir="auto">
                  {row.statusNote}
                </p>
              ) : null}
              <div className="mt-1.5 flex flex-wrap items-center gap-x-4 gap-y-1">
                <Link
                  to={`/org/${orgId}/cases/${row.caseId}`}
                  className="inline-flex min-h-[44px] items-center text-xs font-semibold text-[var(--accent-ink)] underline underline-offset-4"
                >
                  {t.openCase}
                </Link>
                <Link
                  to={`/org/${orgId}/studio?caseId=${row.caseId}`}
                  className="inline-flex min-h-[44px] items-center text-xs font-semibold text-[var(--accent-ink)] underline underline-offset-4"
                >
                  {t.openInStudio}
                </Link>
              </div>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}
