// ITEM 02 — Tooth Selection host page (integration lead wiring).
// Standalone verification surface: ?caseId= builds real case context from
// existing reads (lines + revision-requests); no Studio.tsx edits, no new backend.
import { useMemo } from 'react';
import { useParams, useSearchParams } from 'react-router';
import { useLang } from '../i18n/lang';
import { useApi } from '../components/useApi';
import { Page } from '../components/ui';
import { ToothArchMap } from '../components/studio/ToothSelection/ToothArchMap';
import { ToothInfoPanel } from '../components/studio/ToothSelection/ToothInfoPanel';
import {
  activeFdi,
  useToothSelection,
} from '../components/studio/ToothSelection/store';
import type { ToothCaseContext } from '../components/studio/ToothSelection/fdi';
import type { ToothSelectionStrings } from '../components/studio/ToothSelection/labels';

interface CaseLineDto {
  tooth?: string | null;
  unitRole?: string | null;
  status?: string | null;
}
interface RevisionDto {
  tooth?: string | null;
  status?: string | null;
}

export function ToothSelectionPage() {
  const { t } = useLang();
  const { orgId: _orgId } = useParams();
  void _orgId;
  const [params] = useSearchParams();
  const caseId = params.get('caseId') ?? '';
  const [selection, api] = useToothSelection({ activeCaseId: caseId || null });

  const lines = useApi<{ items?: CaseLineDto[] } | CaseLineDto[]>(
    caseId ? `/cases/${caseId}/lines` : null,
  );
  const revisions = useApi<{ items?: RevisionDto[] } | RevisionDto[]>(
    caseId ? `/cases/${caseId}/revision-requests` : null,
  );

  const ctx: ToothCaseContext = useMemo(() => {
    const inCase = new Set<string>();
    const restoration = new Set<string>();
    const pendingDesign = new Set<string>();
    const blocked = new Set<string>();
    const lineItems = Array.isArray(lines.data)
      ? lines.data
      : (lines.data?.items ?? []);
    for (const l of lineItems) {
      const code = (l.tooth ?? '').trim();
      if (!code) continue;
      inCase.add(code);
      if (l.unitRole) restoration.add(code);
      if ((l.status ?? '').toLowerCase() !== 'active') blocked.add(code);
    }
    const revItems = Array.isArray(revisions.data)
      ? revisions.data
      : (revisions.data?.items ?? []);
    for (const r of revItems) {
      const code = (r.tooth ?? '').trim();
      if (!code) continue;
      if ((r.status ?? '').toLowerCase() === 'open') pendingDesign.add(code);
    }
    return { inCase, restoration, pendingDesign, blocked };
  }, [lines.data, revisions.data]);

  const selectionStrings: ToothSelectionStrings = useMemo(() => ({
    anatomical: t.toothAnatomical,
    restoration: t.toothRestoration,
    pendingDesign: t.toothPendingDesign,
    blocked: t.toothBlocked,
    syncModelOnly: t.toothSyncModelOnly,
    noTreatment: t.toothNoTreatment,
    provenance: t.toothProvenance,
    selectHint: t.toothSelectHint,
    clearSelection: t.toothClearSelection,
    selectedCount: t.toothSelectedCount,
  }), [t]);

  const loading = lines.loading || revisions.loading;
  const viewState = !caseId
    ? 'empty'
    : loading
      ? 'loading'
      : lines.error || revisions.error
        ? 'error'
        : 'success';

  return (
    <Page title={t.studio} eyebrow={t.cases} description={t.queueHint}>
      <div className="grid min-w-0 gap-4 xl:grid-cols-2">
        <ToothArchMap
          dentition={selection.dentition}
          onDentitionChange={api.setDentition}
          caseContext={ctx}
          selected={selection.selected}
          focused={selection.focused}
          onSelect={(c) => api.select(c, 'map')}
          onFocusCode={api.setFocus}
          onHoverCode={api.setHover}
          viewState={viewState as 'loading' | 'empty' | 'error' | 'permission' | 'success'}
          strings={selectionStrings}
        />
        <ToothInfoPanel
          code={activeFdi(selection)}
          selected={selection.selected}
          caseContext={ctx}
          viewState={viewState as 'loading' | 'empty' | 'error' | 'permission' | 'success'}
          onClear={api.clear}
          strings={selectionStrings}
        />
      </div>
      {!caseId && (
        <p className="text-xs st-mute">{t.empty}</p>
      )}
    </Page>
  );
}
