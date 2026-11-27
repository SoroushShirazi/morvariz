// Batch86: integration center — connector registry, exchange packages,
// job orchestration log, and a monitor over recorded evidence only.
// No live telemetry is displayed; every status derives from executed jobs.
// Server enforces all authorization; failures render as ordinary errors.

import { useState } from 'react';
import type { FormEvent } from 'react';
import { useParams } from 'react-router';
import { Activity, Package, Server, Terminal } from 'lucide-react';
import { api } from '../api/client';
import { tmLabel, useLang } from '../i18n/lang';
import { formatDateTime } from '../i18n/format';
import {
  Empty, ErrorBox, Field, Page, SecondaryButton, Section, Select,
  Skeleton, StatusText, TextInput, useMutation,
} from '../components/ui';
import { useApi } from '../components/useApi';

interface Connector {
  connectorId: string;
  name: string;
  vendor?: string | null;
  category: string;
  connectorKind: string;
  connectorVersion: string;
  capabilities: string[];
  configJson?: string | null;
  configVersion: number;
  authMethod: string;
  credentialRef?: string | null;
  equipmentId?: string | null;
  status: string;
  lastSuccessAtUtc?: string | null;
  lastFailureAtUtc?: string | null;
  lastError?: string | null;
  createdAtUtc: string;
}

interface Package {
  packageId: string;
  direction: string;
  caseId: string;
  caseNumber?: string | null;
  handoffId?: string | null;
  assetId: string;
  assetVersion: number;
  fileName: string;
  sha256: string;
  sizeBytes: number;
  manifestJson: string;
  packageVersion: string;
  connectorId?: string | null;
  passed?: boolean | null;
  createdByMembershipId: string;
  createdAtUtc: string;
}

interface Job {
  jobId: string;
  connectorId: string;
  connectorName: string;
  connectorKind: string;
  operation: string;
  status: string;
  attemptCount: number;
  lastError?: string | null;
  externalJobId?: string | null;
  resultSummary?: string | null;
  caseId?: string | null;
  packageId?: string | null;
  assetId?: string | null;
  handoffId?: string | null;
  createdAtUtc: string;
  startedAtUtc?: string | null;
  completedAtUtc?: string | null;
}

interface LiveStatus {
  connectorId: string;
  name: string;
  status: string;
  connectorKind: string;
  lastSuccessAtUtc?: string | null;
  lastFailureAtUtc?: string | null;
  lastError?: string | null;
  recentSucceeded: number;
  recentFailed: number;
}

const CATEGORIES = ['CadSoftware', 'CamSoftware', 'Scanner', 'Mill', 'Printer3D', 'WashCure', 'SinterFurnace', 'FileExchange', 'Other'];
const KINDS = ['FileBased', 'TestAdapter'];

function statusTone(status: string): 'ok' | 'warn' | 'info' | 'mute' {
  if (status === 'Enabled' || status === 'Succeeded' || status === 'Passed') return 'ok';
  if (status === 'Failed' || status === 'Disabled') return 'warn';
  if (status === 'Running' || status === 'Pending') return 'info';
  return 'mute';
}

const TONE_INK: Record<'ok' | 'warn' | 'info' | 'mute', string> = {
  ok: 'var(--ok)',
  warn: 'var(--err)',
  info: 'var(--info)',
  mute: 'var(--ink-3)',
};

/** Compact status chip: dot + label, readable in both themes without a
 * colored border per row. Connector/job states go through the shared status
 * map; `label` stays for chips whose text is a sentence (package pass/fail). */
function StatusChip({ status, label }: { status: string; label?: string }) {
  const ink = TONE_INK[statusTone(status)];
  return (
    <span className="inline-flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-0.5 text-[0.68rem] font-semibold"
      style={{ color: ink }}>
      <span aria-hidden className="size-1.5 rounded-full" style={{ backgroundColor: ink }} />
      {label ?? <StatusText code={status} />}
    </span>
  );
}

/** Read-only JSON panel with a terminal-style header. Bytes are never
 * reformatted beyond whitespace; invalid JSON falls back to the raw text. */
function CodeBlock({ title, fileName, body }: { title: string; fileName?: string; body: string }) {
  return (
    <div className="mt-2 overflow-hidden rounded-[var(--r-md)] border border-[var(--border-strong)] bg-[var(--bg-deep)]">
      <div className="flex items-center gap-2 border-b border-[var(--border-strong)] bg-[var(--surface-2)] px-3 py-1.5">
        <Terminal className="size-3.5 st-faint" aria-hidden />
        <span className="text-[0.68rem] font-semibold st-mute">{title}</span>
        {fileName ? <span className="truncate font-mono text-[0.65rem] st-faint" dir="ltr">{fileName}</span> : null}
        <span aria-hidden className="ms-auto flex gap-1">
          <span className="size-1.5 rounded-full bg-[var(--border-strong)]" />
          <span className="size-1.5 rounded-full bg-[var(--border-strong)]" />
          <span className="size-1.5 rounded-full bg-[var(--border-strong)]" />
        </span>
      </div>
      <pre dir="ltr" className="max-h-64 overflow-auto whitespace-pre-wrap break-words p-3 font-mono text-[11px] leading-relaxed">{body}</pre>
    </div>
  );
}

function prettyManifest(manifestJson: string): string {
  try {
    return JSON.stringify(JSON.parse(manifestJson), null, 2);
  } catch {
    return manifestJson;
  }
}

export function IntegrationsPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  const [tab, setTab] = useState<'connectors' | 'packages' | 'jobs' | 'monitor'>('connectors');
  const [selectedConnector, setSelectedConnector] = useState<string | null>(null);
  const [selectedJob, setSelectedJob] = useState<string | null>(null);

  return (
    <Page title={t.integrations} eyebrow={t.integrationsEyebrow} description={t.integrationsHint}>
      <div aria-label={t.integrations} role="tablist"
        className="mb-4 flex flex-wrap gap-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1 shadow-[var(--shadow-1)]">
        {(['connectors', 'packages', 'jobs', 'monitor'] as const).map((k) => (
          <button
            key={k}
            type="button"
            role="tab"
            aria-selected={tab === k}
            onClick={() => setTab(k)}
            className={`min-h-[44px] rounded-[var(--r-sm)] px-3.5 text-sm font-semibold transition-[background-color,color,box-shadow] duration-[var(--dur-std)] ${
              tab === k
                ? 'bg-[var(--accent)] text-[var(--on-accent)] shadow-[var(--shadow-1)]'
                : 'st-mute hover:bg-[var(--surface-tint)] hover:text-[var(--ink)]'
            }`}
          >
            {t[`ix_${k}` as keyof typeof t] as string}
          </button>
        ))}
      </div>
      {tab === 'connectors' ? (
        selectedConnector ? (
          <ConnectorDetail connectorId={selectedConnector} onBack={() => setSelectedConnector(null)} onOpenJob={(id) => { setSelectedJob(id); }} />
        ) : (
          <ConnectorList orgId={orgId ?? ''} onOpen={setSelectedConnector} />
        )
      ) : null}
      {tab === 'packages' ? <PackageSection orgId={orgId ?? ''} /> : null}
      {tab === 'jobs' ? (
        <JobSection orgId={orgId ?? ''} focusJobId={selectedJob} onClearFocus={() => setSelectedJob(null)} />
      ) : null}
      {tab === 'monitor' ? <MonitorSection orgId={orgId ?? ''} /> : null}
    </Page>
  );
}

function ConnectorList({ orgId, onOpen }: { orgId: string; onOpen: (id: string) => void }) {
  const { t } = useLang();
  const [q, setQ] = useState('');
  const [submitted, setSubmitted] = useState('');
  const list = useApi<Connector[]>(`/orgs/${orgId}/integration/connectors${submitted ? `?q=${encodeURIComponent(submitted)}` : ''}`);
  const mutation = useMutation();
  const [name, setName] = useState('');
  const [vendor, setVendor] = useState('');
  const [category, setCategory] = useState('FileExchange');
  const [kind, setKind] = useState('FileBased');

  async function create(event: FormEvent) {
    event.preventDefault();
    if (!name.trim()) return;
    await mutation.run(
      () =>
        api<{ connectorId: string }>(`/orgs/${orgId}/integration/connectors`, {
          method: 'POST',
          body: JSON.stringify({
            name: name.trim(), vendor: vendor.trim() || null, category, kind,
            configJson: null, authMethod: 'None', credentialRef: null, equipmentId: null,
          }),
        }).then((created) => { setName(''); setVendor(''); onOpen(created.connectorId); }),
      list.refresh,
    );
  }

  return (
    <Section title={t.ix_connectors} hint={list.data ? `${list.data.length}` : undefined}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <form
        className="mb-3 flex flex-col gap-1.5 sm:flex-row"
        onSubmit={(e) => { e.preventDefault(); setSubmitted(q.trim()); }}
      >
        <TextInput value={q} onChange={(e) => setQ(e.target.value)} placeholder={t.ix_searchPh} maxLength={100} aria-label={t.ix_searchPh} className="flex-1" />
        <SecondaryButton type="submit">{t.search}</SecondaryButton>
      </form>
      {list.loading && !list.data ? <Skeleton lines={3} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty>{t.ix_emptyConnectors}</Empty> : (
        <ul className="grid gap-2 md:grid-cols-2 xl:grid-cols-3">
          {list.data.map((c) => {
            const simulated = c.connectorKind === 'TestAdapter';
            return (
              <li key={c.connectorId}>
                <button type="button" onClick={() => onOpen(c.connectorId)}
                  className="group flex h-full w-full flex-col rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 text-start shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-[var(--dur-std)] hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
                  <span className="flex w-full items-start justify-between gap-2">
                    <span className="inline-flex size-9 shrink-0 items-center justify-center rounded-[var(--r-sm)] bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]">
                      <Server className="size-4" aria-hidden />
                    </span>
                    <StatusChip status={c.status} />
                  </span>
                  <span className="mt-2.5 block truncate text-sm font-semibold group-hover:text-[var(--accent-ink)] dark:group-hover:text-[var(--accent)]">{c.name}</span>
                  <span className="tnum mt-0.5 block truncate text-xs st-mute">{c.vendor ?? c.category}</span>
                  <span className="mt-2 flex flex-wrap gap-1">
                    <span className="rounded-full bg-[var(--surface-2)] px-2 py-0.5 text-[0.65rem] font-semibold st-mute">{c.category}</span>
                    {simulated ? (
                      <span className="rounded-full bg-[var(--warn-soft)] px-2 py-0.5 text-[0.65rem] font-semibold text-[var(--warn)]">{t.ix_simulated}</span>
                    ) : null}
                  </span>
                  <span className="mt-3 flex w-full items-center justify-between gap-2 border-t border-[var(--border)] pt-2 text-[0.68rem] st-faint">
                    <span className="inline-flex items-center gap-1.5">
                      <span aria-hidden className="size-1.5 rounded-full"
                        style={{ backgroundColor: c.lastSuccessAtUtc ? 'var(--ok)' : 'var(--border-strong)' }} />
                      {t.ix_lastOk}
                    </span>
                    <span className="tnum truncate" dir="ltr">{c.lastSuccessAtUtc ? c.lastSuccessAtUtc.slice(0, 10) : t.ix_neverExchanged}</span>
                  </span>
                </button>
              </li>
            );
          })}
        </ul>
      )}
      <form onSubmit={create} className="mt-3 grid gap-2 md:grid-cols-4">
        <Field label={t.ix_name}>
          <TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={200} required />
        </Field>
        <Field label={t.ix_vendor}>
          <TextInput value={vendor} onChange={(e) => setVendor(e.target.value)} maxLength={200} />
        </Field>
        <Field label={t.ix_category}>
          <Select value={category} onChange={(e) => setCategory(e.target.value)} aria-label={t.ix_category}>
            {CATEGORIES.map((c) => <option key={c} value={c}>{tmLabel(t, c)}</option>)}
          </Select>
        </Field>
        <Field label={t.ix_kind}>
          <Select value={kind} onChange={(e) => setKind(e.target.value)} aria-label={t.ix_kind}>
            {KINDS.map((k) => <option key={k} value={k}>{tmLabel(t, k)}{k === 'TestAdapter' ? ` (${t.ix_simulated})` : ''}</option>)}
          </Select>
        </Field>
        <div className="md:col-span-4"><SecondaryButton type="submit" disabled={!name.trim()}>{t.ix_addConnector}</SecondaryButton></div>
      </form>
    </Section>
  );
}

function ConnectorDetail({ connectorId, onBack, onOpenJob }: { connectorId: string; onBack: () => void; onOpenJob: (id: string) => void }) {
  const { t, lang } = useLang();
  const detail = useApi<Connector>(`/integration/connectors/${connectorId}`);
  const live = useApi<LiveStatus>(`/integration/connectors/${connectorId}/status`);
  const mutation = useMutation();
  const [testResult, setTestResult] = useState<string | null>(null);

  async function toggle() {
    if (!detail.data) return;
    await mutation.run(
      () =>
        api(`/integration/connectors/${connectorId}/status`, {
          method: 'POST',
          body: JSON.stringify({ enable: detail.data!.status !== 'Enabled' }),
        }).then(() => setTestResult(null)),
      () => { detail.refresh(); live.refresh(); },
    );
  }

  async function test() {
    setTestResult(null);
    await mutation.run(
      () =>
        api<Job>(`/integration/connectors/${connectorId}/test`, { method: 'POST' }).then((job) => {
          setTestResult(job.resultSummary ?? job.status);
          onOpenJob(job.jobId);
        }),
      () => { detail.refresh(); live.refresh(); },
    );
  }

  const d = detail.data;
  return (
    <Section
      title={d ? d.name : t.ix_connectorDetail}
      hint={d ? <>{tmLabel(t, d.connectorKind)} v{d.connectorVersion} · <StatusText code={d.status} /></> : undefined}
      action={<SecondaryButton type="button" onClick={onBack}>{t.ix_back}</SecondaryButton>}
    >
      {detail.loading && !d ? <Skeleton lines={4} /> : detail.error && !d ? <ErrorBox error={detail.error} onRetry={detail.refresh} /> : d ? (
        <>
          {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
          <div className="mb-3 flex flex-wrap items-center gap-2">
            <span className="inline-flex size-9 items-center justify-center rounded-[var(--r-sm)] bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]">
              <Server className="size-4" aria-hidden />
            </span>
            <span className="flex flex-wrap items-center gap-1.5">
              <StatusChip status={d.status} />
              <span className="rounded-full bg-[var(--surface-2)] px-2 py-0.5 text-[0.65rem] font-semibold st-mute">
                {tmLabel(t, d.connectorKind)} <span className="font-mono" dir="ltr">v{d.connectorVersion}</span>
              </span>
              {d.connectorKind === 'TestAdapter' ? (
                <span className="rounded-full bg-[var(--warn-soft)] px-2 py-0.5 text-[0.65rem] font-semibold text-[var(--warn)]">{t.ix_simulated}</span>
              ) : null}
            </span>
          </div>
          <dl className="tnum mb-3 grid gap-2 text-xs sm:grid-cols-2 xl:grid-cols-4">
            {[
              [t.ix_vendor, d.vendor ?? '—'],
              [t.ix_category, d.category],
              [t.ix_auth, d.authMethod],
              [t.ix_credRef, d.credentialRef ?? '—'],
              [t.ix_lastOk, d.lastSuccessAtUtc ? formatDateTime(d.lastSuccessAtUtc, lang) : t.ix_neverExchanged],
              [t.ix_lastFail, d.lastFailureAtUtc ? formatDateTime(d.lastFailureAtUtc, lang) : '—'],
            ].map(([label, value]) => (
              <div key={label} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2">
                <dt className="text-[0.62rem] font-bold uppercase tracking-[0.06em] st-faint">{label}</dt>
                <dd className="mt-0.5 truncate font-semibold">{value}</dd>
              </div>
            ))}
            <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2 sm:col-span-2 xl:col-span-2">
              <dt className="text-[0.62rem] font-bold uppercase tracking-[0.06em] st-faint">{t.ix_capabilities}</dt>
              <dd className="mt-1 flex flex-wrap gap-1">
                {d.capabilities.length === 0 ? '—' : d.capabilities.map((cap) => (
                  <span key={cap} className="rounded-full bg-[var(--surface-2)] px-2 py-0.5 font-mono text-[0.65rem] st-mute">{cap}</span>
                ))}
              </dd>
            </div>
            {d.lastError ? (
              <div className="rounded-[var(--r-sm)] border border-[var(--err)] bg-[var(--err-soft)] p-2 sm:col-span-2 xl:col-span-4">
                <dt className="text-[0.62rem] font-bold uppercase tracking-[0.06em]" style={{ color: 'var(--err)' }}>{t.ix_lastError}</dt>
                <dd className="mt-0.5 break-words text-[var(--err)]">{d.lastError}</dd>
              </div>
            ) : null}
          </dl>
          {d.connectorKind === 'TestAdapter' ? <p className="mb-3 rounded-[var(--r-sm)] border border-dashed border-[var(--border-strong)] px-2.5 py-1.5 text-xs st-mute">{t.ix_simulatedHint}</p> : null}
          <div className="mb-3 flex flex-wrap gap-1.5">
            <SecondaryButton type="button" onClick={toggle}>{d.status === 'Enabled' ? t.ix_disable : t.ix_enable}</SecondaryButton>
            <SecondaryButton type="button" onClick={test}>{t.ix_test}</SecondaryButton>
          </div>
          {testResult ? (
            <p className="tnum mb-3 flex items-start gap-2 rounded-[var(--r-sm)] border border-[var(--info)] bg-[var(--info-soft)] px-2.5 py-1.5 text-xs">
              <Activity className="mt-0.5 size-3.5 shrink-0" aria-hidden />
              <span className="break-words">{testResult}</span>
            </p>
          ) : null}
          <h3 className="mb-1 text-sm font-semibold">{t.ix_recentJobs} ({live.data ? live.data.recentSucceeded + live.data.recentFailed : '—'})</h3>
          <ConnectorJobs connectorId={connectorId} />
          {detail.error ? <div className="mt-1.5"><ErrorBox error={detail.error} onRetry={detail.refresh} /></div> : null}
        </>
      ) : null}
    </Section>
  );
}

function ConnectorJobs({ connectorId }: { connectorId: string }) {
  const { t } = useLang();
  const { orgId } = useParams();
  const list = useApi<Job[]>(`/orgs/${orgId}/integration/jobs?connectorId=${connectorId}`);
  return list.loading && !list.data ? <Skeleton lines={2} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? (
    <p className="text-xs st-mute">{t.ix_noJobs}</p>
  ) : (
    <ul className="flex flex-col gap-1">
      {list.data.slice(0, 5).map((j) => (
        <li key={j.jobId} className="tnum flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5 text-xs">
          <span className="flex min-w-0 items-center gap-2">
            <StatusChip status={j.status} />
            <span className="truncate font-semibold">{j.operation}</span>
          </span>
          <span className="font-mono text-[0.68rem] st-faint">×{j.attemptCount}</span>
        </li>
      ))}
    </ul>
  );
}

function PackageSection({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const [caseId, setCaseId] = useState('');
  const [submittedCase, setSubmittedCase] = useState<string | null>(null);
  const list = useApi<Package[]>(submittedCase ? `/orgs/${orgId}/integration/packages?caseId=${submittedCase}` : null);
  const mutation = useMutation();
  const [expCase, setExpCase] = useState('');
  const [expHandoff, setExpHandoff] = useState('');
  const [expConnector, setExpConnector] = useState('');
  const [valCase, setValCase] = useState('');
  const [valAsset, setValAsset] = useState('');
  const [detail, setDetail] = useState<Package | null>(null);

  async function createExport(event: FormEvent) {
    event.preventDefault();
    if (!expCase.trim() || !expHandoff.trim() || !expConnector.trim()) return;
    await mutation.run(
      () =>
        api<{ package: Package }>(`/orgs/${orgId}/integration/packages/export`, {
          method: 'POST',
          body: JSON.stringify({ caseId: expCase.trim(), handoffId: expHandoff.trim(), connectorId: expConnector.trim() }),
        }).then((created) => {
          setExpCase(''); setExpHandoff(''); setExpConnector('');
          setDetail(created.package);
        }),
      list.refresh,
    );
  }

  async function validateImport(event: FormEvent) {
    event.preventDefault();
    if (!valCase.trim() || !valAsset.trim()) return;
    await mutation.run(
      () =>
        api<{ package: Package }>(`/orgs/${orgId}/integration/packages/validate-import`, {
          method: 'POST',
          body: JSON.stringify({ caseId: valCase.trim(), assetId: valAsset.trim(), connectorId: null }),
        }).then((created) => {
          setValCase(''); setValAsset('');
          setDetail(created.package);
        }),
      list.refresh,
    );
  }

  return (
    <Section title={t.ix_packages} hint={t.ix_packagesHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <form
        className="mb-3 flex flex-col gap-1.5 sm:flex-row"
        onSubmit={(e) => { e.preventDefault(); setSubmittedCase(caseId.trim() || null); setDetail(null); }}
      >
        <TextInput value={caseId} onChange={(e) => setCaseId(e.target.value)} placeholder={t.ix_caseIdPh} dir="ltr" aria-label={t.ix_caseIdPh} className="tnum flex-1" />
        <SecondaryButton type="submit">{t.search}</SecondaryButton>
      </form>
      {!submittedCase ? <Empty>{t.ix_packagesEmpty}</Empty> : list.loading && !list.data ? <Skeleton lines={3} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty>{t.ix_noPackages}</Empty> : (
        <ul className="mb-3 flex flex-col gap-2">
          {list.data.map((p) => (
            <li key={p.packageId} className="overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
              <button type="button" onClick={() => setDetail(detail?.packageId === p.packageId ? null : p)} aria-expanded={detail?.packageId === p.packageId}
                className="flex w-full flex-col gap-2 p-3 text-start transition-colors hover:bg-[var(--surface-tint)]">
                <span className="flex w-full items-start justify-between gap-2">
                  <span className="flex min-w-0 items-center gap-2.5">
                    <span className="inline-flex size-8 shrink-0 items-center justify-center rounded-[var(--r-sm)] bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]">
                      <Package className="size-4" aria-hidden />
                    </span>
                    <span className="min-w-0">
                      <span className="tnum block truncate text-sm font-semibold">{p.fileName}</span>
                      <span className="tnum block truncate font-mono text-[0.68rem] st-faint" dir="ltr">
                        {p.caseNumber ?? p.caseId.slice(0, 8)} · {p.direction}
                      </span>
                    </span>
                  </span>
                  {p.passed == null ? null : (
                    <StatusChip status={p.passed ? 'Passed' : 'Failed'} label={p.passed ? t.ix_passed : t.ix_failed} />
                  )}
                </span>
                <span className="tnum flex flex-wrap gap-1 text-[0.65rem] st-mute">
                  <span className="rounded-full bg-[var(--surface-2)] px-2 py-0.5 font-semibold">v{p.assetVersion}</span>
                  <span className="rounded-full bg-[var(--surface-2)] px-2 py-0.5 font-mono" dir="ltr">sha256:{p.sha256.slice(0, 12)}…</span>
                  <span className="rounded-full bg-[var(--surface-2)] px-2 py-0.5" dir="ltr">{(p.sizeBytes / 1024).toFixed(1)} KB</span>
                  <span className="rounded-full bg-[var(--surface-2)] px-2 py-0.5" dir="ltr">{p.packageVersion}</span>
                </span>
              </button>
              {detail?.packageId === p.packageId ? (
                <div className="border-t border-[var(--border)] p-3">
                  <CodeBlock title={t.exportJson} fileName={p.fileName} body={prettyManifest(p.manifestJson)} />
                </div>
              ) : null}
            </li>
          ))}
        </ul>
      )}
      {detail && !list.data?.some((p) => p.packageId === detail.packageId) ? (
        <div className="mb-3 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <p className="flex min-w-0 items-center gap-2 text-sm font-semibold">
              <Package className="size-4 shrink-0 st-faint" aria-hidden />
              <span className="tnum truncate">{detail.fileName}</span>
            </p>
            <span className="tnum flex flex-wrap items-center gap-1.5 text-[0.65rem] st-faint">
              <span dir="ltr">{detail.direction}</span>
              <span className="rounded-full bg-[var(--surface-2)] px-2 py-0.5" dir="ltr">v{detail.assetVersion}</span>
            </span>
          </div>
          <CodeBlock title={t.exportJson} fileName={detail.fileName} body={prettyManifest(detail.manifestJson)} />
        </div>
      ) : null}
      <div className="grid gap-3 md:grid-cols-2">
        <form onSubmit={createExport} className="grid gap-2 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
          <p className="flex items-center gap-1.5 text-sm font-semibold">
            <Package className="size-4 st-faint" aria-hidden />
            {t.ix_exportTitle}
          </p>
          <Field label={t.ix_caseId}>
            <TextInput value={expCase} onChange={(e) => setExpCase(e.target.value)} dir="ltr" className="tnum" maxLength={64} />
          </Field>
          <Field label={t.ix_handoffId}>
            <TextInput value={expHandoff} onChange={(e) => setExpHandoff(e.target.value)} dir="ltr" className="tnum" maxLength={64} />
          </Field>
          <Field label={t.ix_connectorId}>
            <TextInput value={expConnector} onChange={(e) => setExpConnector(e.target.value)} dir="ltr" className="tnum" maxLength={64} />
          </Field>
          <div><SecondaryButton type="submit" disabled={!expCase.trim() || !expHandoff.trim() || !expConnector.trim()}>{t.ix_createExport}</SecondaryButton></div>
          <p className="text-xs st-faint">{t.ix_exportHint}</p>
        </form>
        <form onSubmit={validateImport} className="grid gap-2 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
          <p className="flex items-center gap-1.5 text-sm font-semibold">
            <Activity className="size-4 st-faint" aria-hidden />
            {t.ix_validateTitle}
          </p>
          <Field label={t.ix_caseId}>
            <TextInput value={valCase} onChange={(e) => setValCase(e.target.value)} dir="ltr" className="tnum" maxLength={64} />
          </Field>
          <Field label={t.ix_assetId}>
            <TextInput value={valAsset} onChange={(e) => setValAsset(e.target.value)} dir="ltr" className="tnum" maxLength={64} />
          </Field>
          <div><SecondaryButton type="submit" disabled={!valCase.trim() || !valAsset.trim()}>{t.ix_validate}</SecondaryButton></div>
          <p className="text-xs st-faint">{t.ix_validateHint}</p>
        </form>
      </div>
    </Section>
  );
}

function JobSection({ orgId, focusJobId, onClearFocus }: { orgId: string; focusJobId: string | null; onClearFocus: () => void }) {
  const { t } = useLang();
  const [connectorFilter, setConnectorFilter] = useState('');
  const [submittedFilter, setSubmittedFilter] = useState('');
  const list = useApi<Job[]>(`/orgs/${orgId}/integration/jobs${submittedFilter ? `?connectorId=${submittedFilter}` : ''}`);
  const mutation = useMutation();
  const [selected, setSelected] = useState<Job | null>(null);

  async function retry(job: Job) {
    await mutation.run(
      () => api(`/integration/jobs/${job.jobId}/retry`, { method: 'POST' }).then(() => setSelected(null)),
      list.refresh,
    );
  }

  const shown = focusJobId && list.data ? list.data.filter((j) => j.jobId === focusJobId) : list.data;
  return (
    <Section title={t.ix_jobs} hint={list.data ? `${list.data.length}` : undefined}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {focusJobId ? (
        <p className="mb-2 text-xs st-faint">
          {t.ix_focused} <SecondaryButton type="button" onClick={() => { onClearFocus(); setSelected(null); }}>{t.ix_clear}</SecondaryButton>
        </p>
      ) : (
        <form
          className="mb-3 flex flex-col gap-1.5 sm:flex-row"
          onSubmit={(e) => { e.preventDefault(); setSubmittedFilter(connectorFilter.trim()); }}
        >
          <TextInput value={connectorFilter} onChange={(e) => setConnectorFilter(e.target.value)} placeholder={t.ix_connectorIdPh} dir="ltr" aria-label={t.ix_connectorIdPh} className="tnum flex-1" />
          <SecondaryButton type="submit">{t.search}</SecondaryButton>
        </form>
      )}
      {list.loading && !list.data ? <Skeleton lines={3} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !shown || shown.length === 0 ? <Empty>{t.ix_noJobs}</Empty> : (
        <ul className="flex flex-col gap-2">
          {shown.map((j) => (
            <li key={j.jobId} className="overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
              <button type="button" onClick={() => setSelected(selected?.jobId === j.jobId ? null : j)} aria-expanded={selected?.jobId === j.jobId}
                className="flex w-full flex-col gap-1 p-3 text-start transition-colors hover:bg-[var(--surface-tint)]">
                <span className="flex flex-wrap items-center justify-between gap-2">
                  <span className="tnum min-w-0 truncate text-sm font-semibold">{j.operation}</span>
                  <StatusChip status={j.status} />
                </span>
                <span className="tnum flex flex-wrap items-center gap-x-2 gap-y-1 text-[0.68rem] st-faint">
                  <span className="truncate">{j.connectorName}</span>
                  <span aria-hidden className="size-1 rounded-full bg-[var(--border-strong)]" />
                  <span className="font-mono">×{j.attemptCount}</span>
                  {j.externalJobId ? <span className="font-mono" dir="ltr">ext:{j.externalJobId}</span> : null}
                </span>
              </button>
              {selected?.jobId === j.jobId ? (
                <div className="tnum border-t border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-xs">
                  {j.resultSummary ? <p className="break-words">{j.resultSummary}</p> : null}
                  {j.lastError ? <p className="mt-0.5 break-words text-[var(--err)]">{j.lastError}</p> : null}
                  {j.status === 'Failed' ? (
                    <span className="mt-1.5 block">
                      <SecondaryButton type="button" onClick={() => void retry(j)}>{t.ix_retry}</SecondaryButton>
                    </span>
                  ) : null}
                </div>
              ) : null}
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

function MonitorSection({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const connectors = useApi<Connector[]>(`/orgs/${orgId}/integration/connectors`);
  const jobs = useApi<Job[]>(`/orgs/${orgId}/integration/jobs`);
  const succeeded = (jobs.data ?? []).filter((j) => j.status === 'Succeeded').length;
  const failed = (jobs.data ?? []).filter((j) => j.status === 'Failed').length;
  return (
    <Section title={t.ix_monitor} hint={t.ix_monitorHint}>
      {connectors.error ? <div className="mb-2"><ErrorBox error={connectors.error} onRetry={connectors.refresh} /></div> : null}
      {jobs.error ? <div className="mb-2"><ErrorBox error={jobs.error} onRetry={jobs.refresh} /></div> : null}
      {connectors.loading && !connectors.data ? <Skeleton lines={2} /> : (
        <dl className="mb-4 grid gap-2 sm:grid-cols-3">
          {[
            { label: t.ix_connectors, value: connectors.data?.length ?? '—', Icon: Server, ink: 'var(--accent)' },
            { label: t.ix_jobsSucceeded, value: jobs.data ? succeeded : '—', Icon: Activity, ink: 'var(--ok)' },
            { label: t.ix_jobsFailed, value: jobs.data ? failed : '—', Icon: Terminal, ink: 'var(--err)' },
          ].map(({ label, value, Icon, ink }) => (
            <div key={label} className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
              <dt className="flex items-center gap-1.5 text-[0.65rem] font-bold uppercase tracking-[0.06em] st-faint">
                <span aria-hidden style={{ color: ink }}><Icon className="size-3.5" /></span>
                {label}
              </dt>
              <dd className="tnum mt-1 text-2xl font-bold leading-none">{value}</dd>
            </div>
          ))}
        </dl>
      )}
      <h3 className="mb-2 text-sm font-semibold">{t.ix_connectorStates}</h3>
      {(connectors.data ?? []).length === 0 ? <p className="mb-2 text-xs st-mute">{t.ix_emptyConnectors}</p> : (
        <ul className="mb-4 flex flex-col gap-1.5">
          {(connectors.data ?? []).map((c) => (
            <li key={c.connectorId} className="tnum flex flex-wrap items-center gap-x-2 gap-y-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5 text-xs">
              <span className="min-w-0 truncate font-semibold">{c.name}</span>
              <StatusChip status={c.status} />
              <span className="ms-auto flex flex-wrap items-center gap-x-2 gap-y-1 text-[0.68rem] st-faint">
                <span dir="ltr">
                  {t.ix_lastOk}: {c.lastSuccessAtUtc ? c.lastSuccessAtUtc.slice(0, 16).replace('T', ' ') : t.ix_neverExchanged}
                </span>
                {c.lastFailureAtUtc ? (
                  <span className="text-[var(--err)]" dir="ltr">
                    {t.ix_lastFail}: {c.lastFailureAtUtc.slice(0, 16).replace('T', ' ')}
                  </span>
                ) : null}
              </span>
            </li>
          ))}
        </ul>
      )}
      <div className="rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] p-3">
        <h3 className="mb-1 flex items-center gap-1.5 text-sm font-semibold">
          <Terminal className="size-4 st-faint" aria-hidden />
          {t.ix_blockedTitle}
        </h3>
        <p className="text-xs st-mute">{t.ix_blockedBody}</p>
      </div>
    </Section>
  );
}
