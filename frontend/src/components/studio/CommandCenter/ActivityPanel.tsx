// Command Center — activity panel (org audit + selected-case trail).
//
// Two honest sources, no synthesis: GET /orgs/{orgId}/audit (the org's real
// audit trail) and, once a queue row is selected, GET /cases/{caseId}/notes
// plus GET /cases/{caseId}/handoffs for that case. Notes show author, kind,
// and timestamp; handoffs pin the exact asset version. A 403 on any read
// renders the calm permission state for that block only — a denied case
// trail never hides the org audit.

import { Lock } from 'lucide-react';
import { useLang, tx } from '../../../i18n/lang';
import { formatCount, formatDateTime } from '../../../i18n/format';
import { useApi } from '../../useApi';
import { Empty, ErrorBox, Section, Skeleton, StatusText } from '../../ui';
import {
  isForbidden,
  memberShortName,
  type CommandAudit,
  type CommandHandoff,
  type CommandNote,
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

export function ActivityPanel({
  orgId,
  caseId,
  caseNumber,
  roster,
}: {
  orgId: string;
  caseId: string | null;
  caseNumber: string | null;
  roster: RosterMember[] | null;
}) {
  const { t, lang } = useLang();
  const audit = useApi<{ items: CommandAudit[]; total: number }>(
    `/orgs/${orgId}/audit?page=1&pageSize=5`,
  );
  const notes = useApi<CommandNote[]>(caseId ? `/cases/${caseId}/notes` : null);
  const handoffs = useApi<CommandHandoff[]>(caseId ? `/cases/${caseId}/handoffs` : null);
  const auditRows = audit.data?.items ?? [];
  const noteRows = notes.data ?? [];
  const handoffRows = handoffs.data ?? [];

  function refreshCase(): void {
    notes.refresh();
    handoffs.refresh();
  }
  const caseError = notes.error ?? handoffs.error;

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <Section
        title={t.recentActivity}
        hint={audit.data ? tx(t.totalCount, { count: formatCount(audit.data.total, lang) }) : undefined}
      >
        {audit.loading && auditRows.length === 0 ? (
          <Skeleton lines={3} />
        ) : audit.error ? (
          isForbidden(audit.error) ? (
            <PermissionState scope="audit.read" />
          ) : (
            <ErrorBox error={audit.error} onRetry={audit.refresh} />
          )
        ) : auditRows.length === 0 ? (
          <Empty>{t.empty}</Empty>
        ) : (
          <ol className="relative ms-1 flex flex-col gap-2.5 border-s border-[var(--border)] ps-4">
            {auditRows.map((a) => (
              <li key={a.id} className="tnum relative flex flex-wrap items-center justify-between gap-2 text-sm">
                <span
                  aria-hidden
                  className="absolute start-[-1.32rem] top-1.5 h-2 w-2 rounded-full bg-[var(--accent)] ring-2 ring-[var(--surface)]"
                />
                <span className="min-w-0 flex-1 truncate" dir="auto">{a.action}</span>
                <span className="shrink-0 text-xs st-faint">{formatDateTime(a.occurredAtUtc, lang)}</span>
              </li>
            ))}
          </ol>
        )}
      </Section>

      {caseId ? (
        <Section
          title={t.notes}
          hint={caseNumber ? <span className="tnum" dir="ltr">{caseNumber}</span> : undefined}
        >
          {((notes.loading && noteRows.length === 0) || (handoffs.loading && handoffRows.length === 0)) &&
          !caseError ? (
            <Skeleton lines={3} />
          ) : caseError ? (
            isForbidden(caseError) ? (
              <PermissionState scope="cases.read" />
            ) : (
              <ErrorBox error={caseError} onRetry={refreshCase} />
            )
          ) : noteRows.length === 0 && handoffRows.length === 0 ? (
            <Empty>{t.noNotes}</Empty>
          ) : (
            <div className="flex min-w-0 flex-col gap-3">
              {noteRows.length > 0 ? (
                <ul className="flex min-w-0 flex-col gap-1.5">
                  {noteRows.slice(-5).map((n) => (
                    <li
                      key={n.caseNoteId}
                      className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-xs"
                    >
                      <p className="tnum st-faint">
                        <bdi title={n.authorMembershipId}>
                          {memberShortName(roster, n.authorMembershipId, t.unassigned)}
                        </bdi>
                        {' · '}
                        {n.kind}
                        {' · '}
                        {formatDateTime(n.createdAtUtc, lang)}
                      </p>
                      <p className="mt-0.5 whitespace-pre-wrap break-words" dir="auto">{n.body}</p>
                    </li>
                  ))}
                </ul>
              ) : null}
              {handoffRows.length > 0 ? (
                <div className="min-w-0">
                  <h3 className="mb-1.5 text-[0.68rem] font-semibold st-faint">{t.qc_handoffs}</h3>
                  <ul className="flex min-w-0 flex-col gap-1.5">
                    {handoffRows.map((h) => (
                      <li
                        key={h.handoffId}
                        className="tnum rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-xs"
                      >
                        <p className="st-faint">
                          v{h.assetVersion} · <StatusText code={h.status} /> · {formatDateTime(h.createdAtUtc, lang)}
                        </p>
                        {h.note ? (
                          <p className="mt-0.5 whitespace-pre-wrap break-words" dir="auto">{h.note}</p>
                        ) : null}
                      </li>
                    ))}
                  </ul>
                </div>
              ) : null}
            </div>
          )}
        </Section>
      ) : null}
    </div>
  );
}
