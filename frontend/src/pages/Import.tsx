// G44: catalog-item CSV import center (upload → column mapping → preview →
// explicit execute → row-level results). Preview never persists catalog records;
// execute revalidates live state and reports created/skipped/failed per row.
// File bytes never leave the browser except for the upload itself.

import { useState } from 'react';
import type { FormEvent } from 'react';
import { Check, CircleAlert, FileSpreadsheet, FileUp } from 'lucide-react';
import { Link, useParams } from 'react-router';
import { api, apiUpload } from '../api/client';
import { useLang } from '../i18n/lang';
import { formatDateTime } from '../i18n/format';
import { downloadCsvFile } from '../utils/csv';
import {
  Button,
  ConfirmDialog,
  Empty,
  ErrorBox,
  Page,
  Pill,
  SecondaryButton,
  Section,
  Select,
  Skeleton,
  StatusText,
  useMutation,
} from '../components/ui';
import { useApi } from '../components/useApi';

interface RowOutcome {
  row: number;
  code: string;
  outcome: string;
  error?: string | null;
}

interface ImportJob {
  jobId: string;
  entity: string;
  fileName: string;
  fileSize: number;
  status: string;
  totalRows: number;
  validRows: number;
  invalidRows: number;
  duplicateRows: number;
  createdCount: number;
  skippedCount: number;
  failedCount: number;
  preview: RowOutcome[];
  results: RowOutcome[];
  createdAtUtc: string;
  executedAtUtc?: string | null;
}

const FIELDS = ['code', 'name', 'category', 'unit', 'basePrice', 'currency', 'description'] as const;
const REQUIRED_FIELDS = ['code', 'name', 'category', 'unit', 'basePrice'];

function outcomeTone(outcome: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' | 'craft' {
  switch (outcome) {
    case 'created':
    case 'valid': return 'ok';
    case 'skipped-duplicate':
    case 'duplicate': return 'warn';
    case 'failed':
    case 'invalid': return 'err';
    default: return 'mute';
  }
}

// CSV-escape for the downloadable summary: shared builder (formula-injection
// guard for Excel), identical quoting semantics plus null/tab/CR hardening.

function ImportStepper({ step }: { step: 1 | 2 | 3 | 4 }) {
  const { t } = useLang();
  const steps = [t.uploadCsv, t.mapping, t.preview, t.executeImport];
  return (
    <ol className="flex flex-wrap items-center gap-y-2">
      {steps.map((label, i) => {
        const index = (i + 1) as 1 | 2 | 3 | 4;
        const done = index < step;
        const here = index === step;
        return (
          <li key={label} className="flex min-w-0 flex-1 items-center gap-2">
            <span
              aria-current={here ? 'step' : undefined}
              className={`grid size-6 shrink-0 place-items-center rounded-full border text-[0.7rem] font-bold ${
                done
                  ? 'border-[var(--accent)] bg-[var(--accent)] text-[var(--on-accent)]'
                  : here
                    ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                    : 'border-[var(--border-strong)] bg-[var(--surface)] st-faint'
              }`}
            >
              {done ? <Check aria-hidden className="size-3" strokeWidth={3} /> : index}
            </span>
            <span className={`min-w-0 truncate text-xs font-semibold ${here ? 'text-[var(--ink)]' : done ? 'st-mute' : 'st-faint'}`}>
              {label}
            </span>
            {i < steps.length - 1 ? (
              <span aria-hidden className={`mx-1 hidden h-px flex-1 sm:block ${done ? 'bg-[var(--accent)]' : 'bg-[var(--border-strong)]'}`} />
            ) : null}
          </li>
        );
      })}
    </ol>
  );
}

export function ImportPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const mutation = useMutation();
  const [file, setFile] = useState<File | null>(null);
  const [mapping, setMapping] = useState<Record<string, string>>({
    code: '0', name: '1', category: '2', unit: '3', basePrice: '4', currency: '5', description: '6',
  });
  const [jobId, setJobId] = useState<string | null>(null);
  const [confirmExecute, setConfirmExecute] = useState(false);
  const list = useApi<{ items: ImportJob[]; total: number }>(`/orgs/${orgId}/imports?page=1&pageSize=25`);
  const job = useApi<ImportJob>(jobId ? `/imports/${jobId}` : null);

  async function upload(event: FormEvent) {
    event.preventDefault();
    if (!file) return;
    await mutation.run(async () => {
      const map: Record<string, number> = {};
      for (const f of FIELDS) {
        const raw = mapping[f]?.trim();
        if (raw !== '') {
          const n = Number(raw);
          if (!Number.isInteger(n) || n < 0) {
            throw new Error(t.importBadMapping);
          }
          map[f] = n;
        }
      }
      const form = new FormData();
      form.append('file', file);
      form.append('mapping', JSON.stringify(map));
      const created = await apiUpload<ImportJob>(`/orgs/${orgId}/imports/catalog`, form);
      setJobId(created.jobId);
      list.refresh();
    });
  }

  async function execute() {
    if (!jobId) return;
    await mutation.run(async () => {
      await api(`/imports/${jobId}/execute`, { method: 'POST' });
      job.refresh();
      list.refresh();
    });
    setConfirmExecute(false);
  }

  function downloadTemplate() {
    downloadCsvFile(
      'catalog-template.csv',
      ['code', 'name', 'category', 'unit', 'basePrice', 'currency', 'description'],
      [['IMP-1', 'Zirconia Crown', 'Crown', 'unit', 10, 'USD', '']],
    );
  }

  function downloadSummary(target: ImportJob) {
    downloadCsvFile(
      `import-${target.fileName.replace(/\s+/g, '-')}-results.csv`,
      ['row', 'code', 'outcome', 'error'],
      target.results.map((r) => [r.row, r.code, r.outcome, r.error ?? '']),
    );
  }

  const active = job.data;
  const mappingValues = FIELDS.map((f) => (mapping[f] ?? '').trim()).filter((v) => v !== '');
  const mappingDup = new Set(mappingValues).size !== mappingValues.length;
  const mappingMissing = REQUIRED_FIELDS.some(
    (f) => (mapping[f] ?? '').trim() === '',
  );
  const mappingValid = !mappingDup && !mappingMissing;
  const step: 1 | 2 | 3 | 4 = active
    ? (active.status === 'Executed' || active.results.length > 0 ? 4 : 3)
    : file ? 2 : 1;
  const duplicateColumns = new Set(
    FIELDS.map((f) => (mapping[f] ?? '').trim()).filter((v) => v !== '')
      .filter((v, i, all) => all.indexOf(v) !== i),
  );

  return (
    <Page title={t.imports} eyebrow={t.navGroupGovernance} description={t.importHint}>
      <div className="flex flex-col gap-4">
        {mutation.error ? <ErrorBox error={mutation.error} /> : null}

        <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] px-4 py-3 shadow-[var(--shadow-1)]">
          <ImportStepper step={step} />
        </div>

        <Section title={t.uploadCsv} hint={t.catalogItem}>
          <form id="import-upload" onSubmit={upload} className="flex flex-col gap-3">
            <div className="flex flex-wrap items-center gap-2">
              <label className="group inline-flex min-h-[44px] flex-1 cursor-pointer items-center gap-3 rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] px-3 py-2.5 text-sm transition-colors hover:border-[var(--accent)] sm:min-w-[18rem]">
                <span className="grid size-9 shrink-0 place-items-center rounded-full bg-[var(--surface)] text-[var(--accent-ink)] shadow-[var(--shadow-1)] dark:text-[var(--accent)]">
                  <FileUp aria-hidden className="size-4" />
                </span>
                <span className="min-w-0">
                  <span className="block truncate font-semibold">{file ? file.name : t.uploadCsv}</span>
                  {file ? (
                    <span className="tnum block text-xs st-faint" dir="ltr">
                      {(file.size / 1024).toFixed(1)} KB
                    </span>
                  ) : null}
                </span>
                <input
                  type="file"
                  accept=".csv,text/csv"
                  aria-label={t.uploadCsv}
                  onChange={(e) => setFile(e.target.files?.[0] ?? null)}
                  className="sr-only"
                />
              </label>
              <SecondaryButton type="button" onClick={downloadTemplate}>
                <FileSpreadsheet aria-hidden className="size-4" />
                {t.templateCsv}
              </SecondaryButton>
            </div>
            <p className="text-xs st-faint">{t.importLimits}</p>
          </form>
        </Section>

        <Section title={t.mapping} hint={t.catalogItem}>
          <ul className="flex flex-col gap-1.5">
            {FIELDS.map((f) => {
              const required = REQUIRED_FIELDS.includes(f);
              const value = mapping[f] ?? '';
              const duplicate = value.trim() !== '' && duplicateColumns.has(value.trim());
              const missing = required && value.trim() === '';
              const invalid = duplicate || missing;
              return (
                <li
                  key={f}
                  className={`flex flex-wrap items-center gap-x-2 gap-y-1.5 rounded-[var(--r-sm)] border px-2.5 py-2 transition-colors ${
                    invalid
                      ? 'border-[var(--err)] bg-[var(--err-soft)]'
                      : 'border-[var(--border)] bg-[var(--surface)]'
                  }`}
                >
                  <code className="rounded-[4px] border border-[var(--border)] bg-[var(--surface-tint)] px-1.5 py-0.5 font-mono text-[0.65rem] font-semibold uppercase tracking-[0.06em]" dir="ltr">
                    {f}
                  </code>
                  {required ? <span aria-hidden className="text-xs font-bold text-[var(--err)]">*</span> : null}
                  <div className="ms-auto flex min-w-0 items-center gap-1.5">
                    {invalid ? (
                      <CircleAlert aria-hidden className="size-3.5 shrink-0 text-[var(--err)]" />
                    ) : value.trim() !== '' ? (
                      <Check aria-hidden className="size-3.5 shrink-0 text-[var(--ok)]" />
                    ) : null}
                    <Select
                      value={value}
                      onChange={(e) => setMapping((m) => ({ ...m, [f]: e.target.value }))}
                      aria-label={`${t.mapping}: ${f}`}
                      aria-invalid={invalid}
                      className={`tnum min-h-[36px] w-24 py-1 ${invalid ? 'border-[var(--err)]' : ''}`}
                      dir="ltr"
                    >
                      <option value="">—</option>
                      {Array.from({ length: 12 }, (_, col) => (
                        <option key={col} value={String(col)}>{col}</option>
                      ))}
                    </Select>
                  </div>
                </li>
              );
            })}
          </ul>
          {(mappingDup || mappingMissing) ? (
            <p className="mt-2 flex items-center gap-1.5 text-xs font-semibold text-[var(--err)]" role="alert">
              <CircleAlert aria-hidden className="size-3.5 shrink-0" />
              {t.errValidation}
            </p>
          ) : null}
          <div className="mt-3">
            <Button type="submit" form="import-upload" disabled={mutation.busy || !file || !mappingValid}>
              {t.preview}
            </Button>
          </div>
        </Section>

        {jobId && !active ? (
          <Section title={t.preview}>
            {job.loading ? (
              <Skeleton lines={4} />
            ) : job.error ? (
              <ErrorBox error={job.error} onRetry={job.refresh} />
            ) : (
              <Empty>{t.noImports}</Empty>
            )}
          </Section>
        ) : null}

        {active ? (
          <Section title={active.fileName} hint={<StatusText code={active.status} />}>
            {/* Reload failure with a persisted job still on screen: keep the real
                counts/rows and say the refresh failed instead of hiding the job. */}
            {job.error ? <div className="mb-2"><ErrorBox error={job.error} onRetry={job.refresh} /></div> : null}
            <div className="mb-3 grid gap-2 sm:grid-cols-3">
              {[
                { label: t.stValid, value: active.validRows, tone: 'ok' as const },
                { label: t.stInvalid, value: active.invalidRows, tone: 'err' as const },
                { label: t.stDuplicate, value: active.duplicateRows, tone: 'warn' as const },
              ].map((s) => (
                <div key={s.label} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                  <p className="truncate text-xs font-semibold st-mute">{s.label}</p>
                  <p className={`tnum mt-0.5 text-lg font-bold ${s.tone === 'ok' ? 'text-[var(--ok)]' : s.tone === 'err' ? 'text-[var(--err)]' : 'text-[var(--warn)]'}`}>
                    {s.value}
                  </p>
                </div>
              ))}
            </div>

            <div className="mb-3 flex flex-wrap items-center gap-1.5">
              <Pill tone={active.status === 'Executed' ? 'ok' : 'info'}>
                <span className="tnum"><StatusText code={active.status} />: {active.validRows}/{active.totalRows} ✓ · {active.invalidRows} ✗ · {active.duplicateRows} =</span>
              </Pill>
              {active.status === 'Previewed' ? (
                <SecondaryButton disabled={mutation.busy} onClick={() => setConfirmExecute(true)}>
                  {t.executeImport}
                </SecondaryButton>
              ) : null}
              {active.results.length > 0 ? (
                <SecondaryButton onClick={() => downloadSummary(active)}>
                  {t.exportCsv}
                </SecondaryButton>
              ) : null}
              <Link
                className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border)] px-2 text-xs font-semibold underline-offset-4 hover:border-[var(--accent)] hover:underline"
                to={`/org/${orgId}/catalog`}
              >
                {t.catalog}
              </Link>
            </div>

            {active.status === 'Executed' && active.results.length === 0 ? (
              <Empty>{t.noImports}</Empty>
            ) : (
              <RowResults
                rows={active.results.length > 0 ? active.results : active.preview}
                tone={active.results.length > 0 ? 'results' : 'preview'}
              />
            )}
          </Section>
        ) : null}

        <Section title={t.imports} hint={`${list.data?.total ?? '—'}`}>
          {list.loading ? (
            <Skeleton lines={3} />
          ) : list.error ? (
            <ErrorBox error={list.error} onRetry={list.refresh} />
          ) : !list.data || list.data.items.length === 0 ? (
            <Empty>{t.noImports}</Empty>
          ) : (
            <ul className="flex flex-col gap-1.5">
              {list.data.items.map((j) => (
                <li key={j.jobId}>
                  <button
                    type="button"
                    onClick={() => setJobId(j.jobId)}
                    className={`tnum flex min-h-[44px] w-full items-center justify-between gap-2 rounded-[var(--r-md)] border px-3 py-2 text-sm transition-colors hover:border-[var(--accent)] ${
                      jobId === j.jobId
                        ? 'border-[var(--accent)] bg-[var(--accent-soft)]'
                        : 'border-[var(--border)] bg-[var(--surface-tint)]'
                    }`}
                    aria-expanded={jobId === j.jobId}
                  >
                    <span className="flex min-w-0 items-center gap-2">
                      <FileSpreadsheet aria-hidden className="size-4 shrink-0 st-faint" />
                      <span className="min-w-0 truncate text-start font-semibold">{j.fileName}</span>
                    </span>
                    <span className="flex shrink-0 items-center gap-1.5">
                      <span className="tnum text-xs st-faint">{formatDateTime(j.createdAtUtc, lang)}</span>
                      <Pill tone={j.status === 'Executed' ? 'ok' : j.status === 'Failed' ? 'err' : 'info'}>
                        <StatusText code={j.status} />
                      </Pill>
                    </span>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </Section>
      </div>

      {confirmExecute ? (
        <ConfirmDialog
          title={t.executeImport}
          body={<span className="tnum">{active?.fileName} · {active?.validRows}/{active?.totalRows}</span>}
          confirmLabel={t.executeImport}
          cancelLabel={t.cancel}
          danger={false}
          busy={mutation.busy}
          onConfirm={() => void execute()}
          onCancel={() => setConfirmExecute(false)}
        />
      ) : null}
    </Page>
  );
}

function RowResults({ rows, tone }: { rows: RowOutcome[]; tone: 'preview' | 'results' }) {
  const { t } = useLang();
  if (rows.length === 0) return <Empty>{t.noImports}</Empty>;
  return (
    <ul className={`flex flex-col gap-1.5 ${tone === 'preview' ? 'max-h-72 overflow-auto pe-1' : ''}`}>
      {rows.map((r) => (
        <li
          key={`${r.row}-${r.code}`}
          className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 text-xs"
        >
          <span className="flex min-w-0 items-center gap-2">
            <span className="tnum rounded-[4px] border border-[var(--border)] bg-[var(--surface-tint)] px-1.5 py-0.5 font-mono font-semibold st-faint" dir="ltr">
              #{r.row}
            </span>
            <span className="tnum min-w-0">
              <span className="block truncate font-medium" dir="ltr">{r.code}</span>
              {r.error ? <span className="block break-words st-faint" title={r.error}>{r.error}</span> : null}
            </span>
          </span>
          <Pill tone={outcomeTone(r.outcome)}><StatusText code={r.outcome} /></Pill>
        </li>
      ))}
    </ul>
  );
}
