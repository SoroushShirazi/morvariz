// ITEM 01 — Studio Command Center: cross-case studio entry point, wired at
// /org/:orgId/studio-home (App.tsx) with smoke spec e2e/studio-home.spec.ts.

import { useEffect, useState } from 'react';
import { useParams } from 'react-router';
import { useLang } from '../i18n/lang';
import { useApi } from '../components/useApi';
import { Page } from '../components/ui';
import { OverviewCards } from '../components/studio/CommandCenter/OverviewCards';
import { ContinueRail } from '../components/studio/CommandCenter/ContinueRail';
import { QueuePanel } from '../components/studio/CommandCenter/QueuePanel';
import { FilesPanel } from '../components/studio/CommandCenter/FilesPanel';
import { ActivityPanel } from '../components/studio/CommandCenter/ActivityPanel';
import type {
  CommandCaseRow,
  RosterMember,
} from '../components/studio/CommandCenter/types';

export function StudioCommandCenterPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  const org = orgId ?? '';

  // Due-sorted open cases: the queue rows AND the default selection source.
  const queueList = useApi<{ items: CommandCaseRow[]; total: number }>(
    `/orgs/${org}/cases?includeClosed=false&sort=due&page=1&pageSize=8`,
  );
  // G05 detector output: the server rule for "overdue", never client date math.
  const exceptions = useApi<{ kind: string; items: { caseId?: string | null }[] }[]>(
    `/orgs/${org}/exceptions`,
  );
  // Assignee display names only; a 403/empty roster degrades to short ids.
  const roster = useApi<RosterMember[]>(`/orgs/${org}/members`);

  const rows = queueList.data?.items ?? [];
  const [selectedCaseId, setSelectedCaseId] = useState<string | null>(null);
  useEffect(() => {
    if (selectedCaseId === null && rows.length > 0) setSelectedCaseId(rows[0].caseId);
  }, [rows, selectedCaseId]);
  const selected = rows.find((r) => r.caseId === selectedCaseId) ?? null;

  const overdueIds = new Set(
    (exceptions.data ?? [])
      .filter((g) => g.kind === 'overdue-cases')
      .flatMap((g) => g.items.map((i) => i.caseId))
      .filter((id): id is string => !!id),
  );

  return (
    <Page title={t.studioHome} eyebrow={t.studio} description={t.queueHint}>
      <div className="flex min-w-0 flex-col gap-4">
        <OverviewCards orgId={org} />
        <div className="grid min-w-0 gap-4 xl:grid-cols-2">
          <ContinueRail orgId={org} />
          <QueuePanel
            orgId={org}
            rows={rows}
            loading={queueList.loading}
            error={queueList.error}
            refresh={queueList.refresh}
            overdueIds={overdueIds}
            roster={roster.data}
            selectedCaseId={selectedCaseId}
            onSelectCase={setSelectedCaseId}
          />
        </div>
        <div className="grid min-w-0 items-start gap-4 xl:grid-cols-2">
          <FilesPanel
            orgId={org}
            caseId={selectedCaseId}
            caseNumber={selected?.caseNumber ?? null}
          />
          <ActivityPanel
            orgId={org}
            caseId={selectedCaseId}
            caseNumber={selected?.caseNumber ?? null}
            roster={roster.data}
          />
        </div>
      </div>
    </Page>
  );
}
