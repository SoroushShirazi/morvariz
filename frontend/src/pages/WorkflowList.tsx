// Workflow definitions: list, create, validate, publish. Published versions are
// immutable; running cases stay pinned to the version they started with.

import { useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useParams } from 'react-router';
import { api } from '../api/client';
import { useLang, tx } from '../i18n/lang';
import { Page, Section, Pill, Button, SecondaryButton, Dialog, Empty, ErrorBox, Skeleton, Field, TextInput, useMutation } from '../components/ui';
import { useApi } from '../components/useApi';
import { formatDateTime } from '../i18n/format';

interface WorkflowDefinition {
  workflowDefinitionId: string;
  name: string;
  description: string | null;
  category: string;
  isActive: boolean;
  publishedVersionId: string | null;
  publishedVersionNumber: number | null;
  draftVersionId: string | null;
  draftVersionNumber: number | null;
  versionCount: number;
  updatedAtUtc: string;
}

export function WorkflowListPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams<{ orgId: string }>();
  const base = `/org/${orgId}`;
  const [openCreate, setOpenCreate] = useState(false);
  const [defName, setDefName] = useState('');
  const [defDesc, setDefDesc] = useState('');
  const [defCategory, setDefCategory] = useState('General');

  const definitions = useApi<WorkflowDefinition[]>(orgId ? `/orgs/${orgId}/workflow-definitions` : null);
  const { run: runCreate, busy: busyCreate, error: createError } = useMutation();
  const { run: runPublish, busy: busyPublish, error: publishError } = useMutation();

  async function createDefinition(event: FormEvent) {
    event.preventDefault();
    const ok = await runCreate(async () => {
      await api(`/orgs/${orgId}/workflow-definitions`, {
        method: 'POST',
        body: JSON.stringify({ name: defName.trim(), description: defDesc.trim() || null, category: defCategory.trim() || 'General' }),
      });
      setDefName('');
      setDefDesc('');
      setDefCategory('General');
      definitions.refresh();
    });
    if (ok) setOpenCreate(false);
  }

  async function publishDefinition(id: string) {
    await runPublish(async () => {
      await api(`/orgs/${orgId}/workflow-definitions/${id}/publish`, { method: 'POST' });
      definitions.refresh();
    });
  }

  const list = definitions.data ?? [];

  if (definitions.loading && !definitions.data) return <Skeleton lines={4} />;
  if (definitions.error && !definitions.data) {
    return <ErrorBox error={definitions.error} onRetry={() => definitions.refresh()} />;
  }

  return (
    <Page title={t.wfeTitle} eyebrow={t.wfBuilder} description={t.wfListDesc}>
      {createError ? <div className="mb-3"><ErrorBox error={createError} onRetry={() => definitions.refresh()} /></div> : null}
      {publishError ? <div className="mb-3"><ErrorBox error={publishError} onRetry={() => definitions.refresh()} /></div> : null}
      <Section title={t.wfDefinitions} hint={t.wfListHint}>
        {list.length === 0 ? (
          <Empty>{t.wfNoDefs}</Empty>
        ) : (
          <div className="divide-y divide-[var(--border)]">
            {list.map((d) => (
              <div key={d.workflowDefinitionId} className="px-3 py-3">
                <div className="flex items-center justify-between gap-2 mb-1">
                  <span className="font-medium truncate flex-1">{d.name}</span>
                  <Pill tone={d.publishedVersionId ? 'ok' : 'mute'}>{d.publishedVersionId ? t.wfPublished : t.wfDraft}</Pill>
                </div>
                {d.description && <div className="text-xs st-mute truncate max-w-[40rem]">{d.description}</div>}
                <div className="mt-2 flex items-center gap-2 text-xs">
                  <span className="tnum text-[var(--ink-3)]">{tx(t.wfVersions, { count: d.versionCount })}</span>
                  <span className="tnum text-[var(--ink-3)]">{formatDateTime(d.updatedAtUtc, lang)}</span>
                </div>
                <div className="mt-3 flex flex-wrap items-center gap-2">
                  <Link
                    to={`${base}/workflows/${d.workflowDefinitionId}`}
                    className="inline-flex min-h-[44px] items-center justify-center gap-1.5 rounded-[var(--r-sm)] bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-[var(--on-accent)] shadow-[var(--shadow-1)] transition-colors hover:bg-[var(--accent-ink)]"
                  >
                    {t.comOpen}
                  </Link>
                  {d.draftVersionId ? (
                    <SecondaryButton onClick={() => publishDefinition(d.workflowDefinitionId)} disabled={busyPublish}>{t.wfPublish}</SecondaryButton>
                  ) : null}
                </div>
              </div>
            ))}
          </div>
        )}
        <div className="mt-4 flex items-center gap-2">
          <Button onClick={() => setOpenCreate(true)}>{t.wfCreate}</Button>
        </div>
      </Section>

      {openCreate && (
        <Dialog title={t.wfCreate} onClose={() => setOpenCreate(false)}>
          <form onSubmit={createDefinition} className="space-y-3">
            <Field label={t.wfName}>
              <TextInput value={defName} onChange={(e) => setDefName(e.target.value)} required />
            </Field>
            <Field label={t.wfDesc}>
              <TextInput value={defDesc} onChange={(e) => setDefDesc(e.target.value)} />
            </Field>
            <Field label={t.wfCategory}>
              <TextInput value={defCategory} onChange={(e) => setDefCategory(e.target.value)} dir="ltr" className="tnum" />
            </Field>
            <div className="mt-4 flex items-center justify-end gap-2">
              <SecondaryButton onClick={() => setOpenCreate(false)} type="button">{t.cancel}</SecondaryButton>
              <Button type="submit" disabled={busyCreate || !defName.trim()}>{t.wfCreate}</Button>
            </div>
          </form>
        </Dialog>
      )}
    </Page>
  );
}
