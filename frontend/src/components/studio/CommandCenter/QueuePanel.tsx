// Command Center — open-case queue panel (due-sorted, server-sliced).
//
// Rows are passed in from the page (single fetch shared with the default
// selection); this panel owns rendering + selection only. Overdue emphasis
// reuses the G05 detector output (overdue-cases group) — the server rule is
// the single source of truth, never client date math. Selecting a row loads
// it into the Files and Activity panels below; opening the case or the
// Studio renderer stays a plain reversible navigation.

import { Link } from 'react-router';
import { Lock } from 'lucide-react';
import { useLang } from '../../../i18n/lang';
import { formatDate } from '../../../i18n/format';
import { Empty, ErrorBox, Pill, SecondaryButton, Section, Skeleton, StatusText } from '../../ui';
import {
  caseTone,
  isForbidden,
  memberShortName,
  type CommandCaseRow,
  type RosterMember,
} from './types';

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

export function QueuePanel({
  orgId,
  rows,
  loading,
  error,
  refresh,
  overdueIds,
  roster,
  selectedCaseId,
  onSelectCase,
}: {
  orgId: string;
  rows: CommandCaseRow[];
  loading: boolean;
  error: unknown;
  refresh: () => void;
  overdueIds: Set<string>;
  roster: RosterMember[] | null;
  selectedCaseId: string | null;
  onSelectCase: (caseId: string) => void;
}) {
  const { t, lang } = useLang();

  return (
    <Section
      title={t.openCases}
      hint={t.queueHint}
      action={
        <Link
          to={`/org/${orgId}/queue`}
          className="inline-flex min-h-[44px] items-center text-xs font-semibold text-[var(--accent-ink)] underline underline-offset-4"
        >
          {t.viewAll}
        </Link>
      }
    >
      {loading && rows.length === 0 ? (
        <Skeleton lines={4} />
      ) : error ? (
        isForbidden(error) ? (
          <PermissionState scope="cases.read" />
        ) : (
          <ErrorBox error={error} onRetry={refresh} />
        )
      ) : rows.length === 0 ? (
        <Empty action={
          <Link
            to={`/org/${orgId}/queue`}
            className="inline-flex min-h-[44px] items-center text-xs font-semibold text-[var(--accent-ink)] underline underline-offset-4"
          >
            {t.viewAll}
          </Link>
        }>
          {t.empty}
        </Empty>
      ) : (
        <ul className="flex flex-col gap-2">
          {rows.map((row) => {
            const selected = row.caseId === selectedCaseId;
            const overdue = overdueIds.has(row.caseId);
            return (
              <li
                key={row.caseId}
                className={`rounded-[var(--r-md)] border bg-[var(--surface-tint)] px-3 py-2.5 shadow-[var(--shadow-1)] ${
                  selected ? 'border-[var(--accent)]' : 'border-[var(--border)]'
                }`}
              >
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <Link
                    to={`/org/${orgId}/cases/${row.caseId}`}
                    className="tnum inline-flex min-h-[44px] items-center text-sm font-bold text-[var(--accent-ink)] underline underline-offset-4"
                  >
                    {row.caseNumber}
                  </Link>
                  <Pill tone={overdue ? 'err' : caseTone(row.status)}>
                    <StatusText code={row.status} />
                  </Pill>
                </div>
                <p className="mt-0.5 truncate text-xs st-mute" dir="auto">
                  {row.patientRef} · {row.clinicName}
                </p>
                <p className="tnum mt-0.5 text-xs st-faint">
                  {row.dueDate ? formatDate(row.dueDate, lang) : '—'}
                  {' · '}
                  {memberShortName(roster, row.assignedMembershipId, t.unassigned)}
                </p>
                <div className="mt-1.5 flex flex-wrap items-center gap-2">
                  <SecondaryButton
                    type="button"
                    className="!min-h-[44px] !py-1 text-xs"
                    aria-pressed={selected}
                    onClick={() => onSelectCase(row.caseId)}
                  >
                    {t.details}
                  </SecondaryButton>
                  <Link
                    to={`/org/${orgId}/studio?caseId=${row.caseId}`}
                    className="inline-flex min-h-[44px] items-center px-1 text-xs font-semibold text-[var(--accent-ink)] underline underline-offset-4"
                  >
                    {t.openInStudio}
                  </Link>
                </div>
              </li>
            );
          })}
        </ul>
      )}
    </Section>
  );
}
