// G67: org-level Asset Library (read-only search over real persisted assets).
// Every row comes from GET /orgs/{id}/assets (server paginates, filters, and
// counts; the UI never loads the full file table). Detail, preview, download,
// and 3D handoff all reuse the authorized per-asset endpoints — no parallel
// storage, no public URLs, no secrets in the UI.

import { useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { api, apiDownload, apiUpload } from '../api/client';
import { useLang } from '../i18n/lang';
import { formatDateTime } from '../i18n/format';
import { ConfirmDialog, Empty, ErrorBox, Field, Page, SecondaryButton, Section, Select, Skeleton, TextInput, FilePreviewDialog, BackArrow, FwdArrow, PAGE_SIZES, parsePageSize, useMutation } from '../components/ui';
import { DateInput } from '../components/DateInput';
import { Button } from '../components/ui/button';
import { useApi } from '../components/useApi';
import { formatOf, isParsableModel } from '../studio/formats';

interface AssetRow {
  assetId: string;
  orgId: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  sha256: string;
  createdAtUtc: string;
  uploadedByMembershipId: string;
  version: number;
  supersedesAssetId?: string | null;
  caseIds: string[];
}

interface RosterMember {
  membershipId: string;
  userName: string;
}

const SERVER_TYPES = [
  'image/png',
  'image/jpeg',
  'application/pdf',
  'application/zip',
  'text/plain',
  'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
  'model/stl',
  'model/obj',
  'model/ply',
  'model/gltf-binary',
  'model/3mf',
];

/** Filter options read as "DOCX - Document", never as a raw MIME string: the
 * 70-character OpenXML type was the only readable text in that dropdown. */
const TYPE_EXT: Record<string, string> = {
  'image/png': 'PNG',
  'image/jpeg': 'JPG',
  'application/pdf': 'PDF',
  'application/zip': 'ZIP',
  'text/plain': 'TXT',
  'application/vnd.openxmlformats-officedocument.wordprocessingml.document': 'DOCX',
  'model/stl': 'STL',
  'model/obj': 'OBJ',
  'model/ply': 'PLY',
  'model/gltf-binary': 'GLB',
  'model/3mf': '3MF',
};
const SORTS = [
  { id: 'newest', sort: 'createdAtUtc', desc: true },
  { id: 'oldest', sort: 'createdAtUtc', desc: false },
  { id: 'name', sort: 'fileName', desc: false },
  { id: 'size', sort: 'sizeBytes', desc: true },
] as const;

type SortId = typeof SORTS[number]['id'];

/** Client preview cap mirrors the server default (FileStorage MaxBytes, 200 MiB);
 * the server remains authoritative — oversized picks fail honestly server-side too. */
const UPLOAD_PREVIEW_CAP = 200 * 1024 * 1024;

function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

function kindOf(contentType: string, t: { fTypeImage: string; fTypeDocument: string; fTypeModel: string; fTypeOther: string }): string {
  if (contentType.startsWith('image/')) return t.fTypeImage;
  if (contentType === 'application/pdf' || contentType === 'text/plain') return t.fTypeDocument;
  if (contentType.startsWith('model/')) return t.fTypeModel;
  return t.fTypeOther;
}

// ---- Modern asset-surface chrome (local to this page) ---------------------
const panelCls = 'rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3';
const cardCls =
  'min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)] transition-[border-color,box-shadow,transform] duration-[var(--dur-std)] ease-[var(--ease-out)]';
/** File type is the first thing a technician scans for: tint per family. */
const typeChip = (contentType: string) =>
  contentType.startsWith('model/')
    ? 'border-[var(--craft)] bg-[var(--craft-soft)] text-[var(--craft)]'
    : contentType.startsWith('image/')
      ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
      : 'border-[var(--border)] bg-[var(--bg)] st-mute';
/** Short uppercase family label for the grid thumbnail (no invented metadata). */
const extOf = (fileName: string, contentType: string): string => {
  const info = formatOf(fileName);
  if (info?.label) return info.label.toUpperCase();
  const fromName = fileName.includes('.') ? fileName.split('.').pop() ?? '' : '';
  if (fromName) return fromName.toUpperCase();
  const fromType = contentType.split('/').pop() ?? '';
  return fromType.slice(0, 6).toUpperCase();
};

export function AssetsPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  // URL-persisted filters (Cases/Queue/Desk pattern): refresh- and share-safe;
  // the form edits drafts until Apply commits them to the URL.
  const [q, setQ] = useState(() => params.get('q') ?? '');
  const [type, setType] = useState(() => params.get('type') ?? '');
  const [caseQ, setCaseQ] = useState(() => params.get('case') ?? '');
  const [from, setFrom] = useState(() => params.get('from') ?? '');
  const [to, setTo] = useState(() => params.get('to') ?? '');
  const [sort, setSort] = useState<SortId>(() => {
    const v = params.get('sort');
    return v === 'oldest' || v === 'name' || v === 'size' ? v : 'newest';
  });
  const [view, setView] = useState<'list' | 'grid'>(() => (params.get('view') === 'grid' ? 'grid' : 'list'));
  function persistView(next: 'list' | 'grid') {
    setView(next);
    const url = new URLSearchParams(params);
    if (next === 'grid') url.set('view', 'grid'); else url.delete('view');
    setParams(url, { replace: true });
  }
  const [size, setSize] = useState(() => parsePageSize(params.get('size')));
  const page = Math.max(1, Number(params.get('page') ?? 1) || 1);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [checked, setChecked] = useState<string[]>([]);
  const [previewFile, setPreviewFile] = useState<{ url: string; name: string; contentType: string } | null>(null);
  const mutation = useMutation();

  function commit(nextPage = 1, nextSize?: number) {
    const s = nextSize ?? size;
    const next = new URLSearchParams();
    if (q.trim()) next.set('q', q.trim());
    if (type) next.set('type', type);
    if (caseQ.trim()) next.set('case', caseQ.trim());
    if (from) next.set('from', from);
    if (to) next.set('to', to);
    if (sort !== 'newest') next.set('sort', sort);
    if (view !== 'list') next.set('view', 'grid');
    if (s !== 25) next.set('size', String(s));
    if (nextPage > 1) next.set('page', String(nextPage));
    setParams(next);
  }

  function commitPage(nextPage: number, nextSize?: number) {
    const s = nextSize ?? size;
    const next = new URLSearchParams(params);
    if (nextPage > 1) next.set('page', String(nextPage)); else next.delete('page');
    if (s !== 25) next.set('size', String(s)); else next.delete('size');
    setParams(next);
  }

  function applySize(next: number) {
    setSize(next);
    commitPage(1, next);
  }

  function clearAll() {
    setQ(''); setType(''); setCaseQ(''); setFrom(''); setTo('');
    setSort('newest'); setView('list');
    setChecked([]);
    setSelectedId(null);
    setParams(new URLSearchParams());
  }

  const sortSpec = SORTS.find((s) => s.id === sort) ?? SORTS[0];
  // Case filter resolves a case number to its id through the existing cases
  // search (one cheap call, only when the field is non-empty). A number that
  // matches nothing filters to nothing — never to everything.
  const caseLookup = useApi<{ items: { caseId: string }[]; total: number }>(
    params.get('case') ? `/orgs/${orgId}/cases?q=${encodeURIComponent(params.get('case')!)}&page=1&pageSize=1` : null,
  );
  const caseFilterActive = !!params.get('case');
  const caseFilterReady = !caseFilterActive || !!caseLookup.data;
  // An unmatched case number filters to an impossible id (never to everything).
  const caseFilterEmpty = caseFilterActive && !!caseLookup.data && caseLookup.data.items.length === 0;
  const resolvedCaseId = caseFilterEmpty
    ? '00000000-0000-0000-0000-000000000000'
    : caseLookup.data?.items[0]?.caseId;

  const query =
    `/orgs/${orgId}/assets?page=${page}&pageSize=${size}` +
    `&sort=${sortSpec.sort}&desc=${sortSpec.desc ? 'true' : 'false'}` +
    (params.get('q') ? `&q=${encodeURIComponent(params.get('q')!)}` : '') +
    (params.get('type') ? `&contentType=${encodeURIComponent(params.get('type')!)}` : '') +
    (params.get('from') ? `&from=${encodeURIComponent(params.get('from')!)}T00:00:00Z` : '') +
    (params.get('to') ? `&to=${encodeURIComponent(params.get('to')!)}T23:59:59Z` : '') +
    (resolvedCaseId ? `&caseId=${resolvedCaseId}` : '');
  const list = useApi<{ items: AssetRow[]; total: number }>(caseFilterReady ? query : null);

  const roster = useApi<RosterMember[]>(`/orgs/${orgId}/members`);
  const uploaderName = (id?: string | null) =>
    roster.data?.find((m) => m.membershipId === id)?.userName ?? (id ? id.slice(0, 8) : '—');

  const selected = (list.data?.items ?? []).find((a) => a.assetId === selectedId) ?? null;
  const pages = Math.max(1, Math.ceil((list.data?.total ?? 0) / size));
  const pageIds = (list.data?.items ?? []).map((row) => row.assetId);

  function toggleCheck(id: string) {
    setChecked((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]));
  }

  function togglePage(ids: string[]) {
    setChecked((prev) => {
      const all = ids.every((id) => prev.includes(id));
      return all ? prev.filter((id) => !ids.includes(id)) : [...new Set([...prev, ...ids])];
    });
  }

  async function downloadOne(assetId: string, fileName: string) {
    const blob = await apiDownload(`/files/${assetId}/content`);
    const url = URL.createObjectURL(blob);
    try {
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = fileName;
      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();
    } finally {
      window.setTimeout(() => URL.revokeObjectURL(url), 5000);
    }
  }

  const [bulkError, setBulkError] = useState<unknown>(null);
  const [downloading, setDownloading] = useState(false);

  async function downloadChecked() {
    if (checked.length === 0 || downloading) return;
    setDownloading(true);
    const byId = new Map((list.data?.items ?? []).map((a) => [a.assetId, a]));
    let firstError: unknown = null;
    for (const id of checked) {
      const row = byId.get(id);
      if (!row) continue;
      try {
        // Sequential, one anchor click per file: no invented bulk endpoint,
        // every file still passes per-file authorization.
        await downloadOne(row.assetId, row.fileName);
      } catch (err) {
        if (!firstError) firstError = err;
      }
    }
    if (firstError) setBulkError(firstError);
    else setChecked([]);
    setDownloading(false);
  }

  async function openPreview(row: AssetRow) {
    try {
      const blob = await apiDownload(`/files/${row.assetId}/content`);
      const url = URL.createObjectURL(blob);
      setPreviewFile({ url, name: row.fileName, contentType: row.contentType });
    } catch (err) {
      void mutation.run(() => Promise.reject(err));
    }
  }

  function closePreview() {
    if (previewFile) URL.revokeObjectURL(previewFile.url);
    setPreviewFile(null);
  }

  const [uploadBusy, setUploadBusy] = useState(false);
  const [uploadError, setUploadError] = useState<unknown>(null);
  const [pendingNames, setPendingNames] = useState<string[]>([]);
  const [dragOver, setDragOver] = useState(false);
  async function uploadPicked(picked: FileList | File[] | null) {
    const files = picked ? Array.from(picked) : [];
    if (files.length === 0 || uploadBusy) return;
    const tooBig = files.find((f) => f.size > UPLOAD_PREVIEW_CAP);
    if (tooBig) {
      setUploadError(new Error(`${t.fileTooLarge} (${tooBig.name})`));
      return;
    }
    setUploadBusy(true);
    setUploadError(null);
    setPendingNames(files.map((f) => f.name));
    let firstError: unknown = null;
    try {
      for (const file of files) {
        try {
          // Mesh types often arrive with an empty browser MIME (registry-dependent):
          // declare explicitly so the server allowlist + sniffing judge the real
          // bytes (same fixup as the case file section).
          const ext = file.name.split('.').pop()?.toLowerCase();
          const declared = ext === 'stl' ? 'model/stl' : ext === 'obj' ? 'model/obj' : ext === 'ply' ? 'model/ply' : ext === 'glb' ? 'model/gltf-binary' : ext === '3mf' ? 'model/3mf' : file.type;
          const upload = declared && declared !== file.type ? new File([file], file.name, { type: declared }) : file;
          const form = new FormData();
          form.append('file', upload);
          await apiUpload<{ assetId: string }>(`/orgs/${orgId}/files`, form);
        } catch (err) {
          if (!firstError) firstError = err;
        }
      }
      list.refresh();
    } finally {
      setUploadBusy(false);
      setPendingNames([]);
    }
    if (firstError) setUploadError(firstError);
  }

  return (
    <Page title={t.assetLibrary} eyebrow={t.navGroupDigital} description={t.assetLibraryHint}>
      <div className="flex flex-col gap-4">
        <Section title={t.filters} hint={t.filtersHint}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              setChecked([]);
              setSelectedId(null);
              commit(1);
            }}
            className={`grid max-w-3xl gap-2.5 sm:grid-cols-3 ${panelCls}`}
          >
            <Field label={t.search}>
              <TextInput value={q} onChange={(e) => setQ(e.target.value)} maxLength={100} placeholder={t.searchAssetsPh} aria-label={t.searchAssetsPh} />
            </Field>
            <Field label={t.files}>
              <Select value={type} onChange={(e) => setType(e.target.value)} aria-label={t.files}>
                <option value="">{t.allTypes}</option>
                {SERVER_TYPES.map((ct) => (
                  <option key={ct} value={ct}>{TYPE_EXT[ct] ?? ct.split('/').pop()?.toUpperCase().slice(0, 6)} - {kindOf(ct, t)}</option>
                ))}
              </Select>
            </Field>
            <Field label={t.cases}>
              <TextInput value={caseQ} onChange={(e) => setCaseQ(e.target.value)} maxLength={100} dir="ltr" className="tnum" aria-label={t.cases} />
            </Field>
            <Field label={t.fromDate}>
              <DateInput  value={from} onChange={(e) => setFrom(e.target.value)} dir="ltr" className="tnum" aria-label={t.fromDate} />
            </Field>
            <Field label={t.toDate}>
              <DateInput  value={to} onChange={(e) => setTo(e.target.value)} dir="ltr" className="tnum" aria-label={t.toDate} />
            </Field>
            <Field label={t.sortBy}>
              <Select
                value={sort}
                onChange={(e) => setSort(e.target.value as SortId)}
                aria-label={t.sortBy}
              >
                <option value="newest">{t.sortNewest}</option>
                <option value="oldest">{t.sortOldest}</option>
                <option value="name">{t.sortName}</option>
                <option value="size">{t.sortSize}</option>
              </Select>
            </Field>
            <div className="flex items-end gap-2">
              <Button type="submit" disabled={list.loading}>{t.apply}</Button>
              <SecondaryButton type="button" onClick={clearAll}>{t.clearFilters}</SecondaryButton>
            </div>
          </form>
          <form
            className={`mt-3 flex max-w-3xl flex-wrap items-end gap-2 rounded-[var(--r-md)] border border-dashed p-3 transition-colors duration-[var(--dur-std)] ${dragOver ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : 'border-[var(--border-strong)] bg-[var(--surface-tint)]'}`}
            onSubmit={(e) => e.preventDefault()}
            onDragOver={(e) => { e.preventDefault(); setDragOver(true); }}
            onDragLeave={() => setDragOver(false)}
            onDrop={(e) => {
              e.preventDefault();
              setDragOver(false);
              void uploadPicked(Array.from(e.dataTransfer.files ?? []));
            }}
          >
            <div className="min-w-0 flex-1">
              <Field label={t.uploadFile}>
                <input
                  type="file"
                  multiple
                  accept="image/png,image/jpeg,application/pdf,application/zip,text/plain,.stl,.obj,.ply,.glb,.3mf,.docx,model/stl,model/obj,model/ply,model/gltf-binary,model/3mf,application/vnd.openxmlformats-officedocument.wordprocessingml.document"
                  disabled={uploadBusy}
                  aria-label={t.uploadFile}
                  onChange={(e) => {
                    // Snapshot synchronously: the FileList is live and clearing
                    // the input below would otherwise empty it before upload.
                    const picked = e.target.files ? Array.from(e.target.files) : [];
                    e.target.value = '';
                    void uploadPicked(picked);
                  }}
                  className="min-h-[44px] w-full text-sm file:me-2 file:min-h-[36px] file:rounded-[var(--r-sm)] file:border file:border-[var(--border-strong)] file:bg-[var(--surface)] file:px-3 file:text-sm"
                />
              </Field>
            </div>
            {uploadBusy ? <p role="status" className="text-sm st-mute">{t.loading}{pendingNames.length > 0 ? `: ${pendingNames.join(', ')}` : ''}</p> : null}
            {dragOver ? (
              <p role="status" className="mt-2 max-w-3xl rounded-[var(--r-md)] border border-dashed border-[var(--accent)] bg-[var(--accent-soft)] p-3 text-sm font-semibold text-[var(--accent-ink)]">{t.dropFilesHere}</p>
            ) : null}
          </form>
          {uploadError ? <div className="mt-2 max-w-3xl"><ErrorBox error={uploadError} /></div> : null}
        </Section>

        <Section
          title={t.assets}
          hint={`${list.data?.total ?? '—'}`}
          action={
            <div className="flex items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] p-1" role="group" aria-label={t.assets}>
              <button
                type="button"
                aria-pressed={view === 'list'}
                onClick={() => persistView('list')}
                className={`inline-flex min-h-[36px] items-center rounded-[var(--r-pill)] px-3 text-xs font-semibold transition-colors ${view === 'list' ? 'bg-[var(--surface)] text-[var(--accent-ink)] shadow-[var(--shadow-1)]' : 'st-mute hover:text-[var(--ink)]'}`}
              >
                {t.viewList}
              </button>
              <button
                type="button"
                aria-pressed={view === 'grid'}
                onClick={() => persistView('grid')}
                className={`inline-flex min-h-[36px] items-center rounded-[var(--r-pill)] px-3 text-xs font-semibold transition-colors ${view === 'grid' ? 'bg-[var(--surface)] text-[var(--accent-ink)] shadow-[var(--shadow-1)]' : 'st-mute hover:text-[var(--ink)]'}`}
              >
                {t.gridLabel}
              </button>
            </div>
          }
        >
          {bulkError ? <div className="mb-2"><ErrorBox error={bulkError} /></div> : null}
          {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
          {caseLookup.error && params.get('case') ? (
            <div className="mb-2"><ErrorBox error={caseLookup.error} onRetry={caseLookup.refresh} /></div>
          ) : null}
          {list.loading && !list.data ? (
            <Skeleton lines={4} />
          ) : caseFilterActive && !caseFilterReady ? (
            <Skeleton lines={4} />
          ) : list.error && !list.data ? (
            <ErrorBox error={list.error} onRetry={list.refresh} />
          ) : !list.data || list.data.items.length === 0 ? (
            <>
              {list.error ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
              <Empty>{t.noAssets}</Empty>
            </>
          ) : (
            <>
              <div className="mb-2 flex flex-wrap items-center gap-2">
                <label className="flex min-h-[44px] cursor-pointer items-center gap-2 text-sm">
                  <input
                    type="checkbox"
                    className="h-5 w-5 accent-[var(--accent)]"
                    checked={pageIds.length > 0 && pageIds.every((id) => checked.includes(id))}
                    onChange={() => togglePage(pageIds)}
                    aria-label={t.selectAllPage}
                  />
                  <span className="st-mute">{t.selectAllPage}</span>
                </label>
                <span className="tnum text-xs st-faint" role="status">
                  {checked.length} · {t.selectedCount}
                </span>
                {checked.length > 0 ? (
                  <SecondaryButton type="button" disabled={downloading} onClick={() => void downloadChecked()}>
                    {downloading ? t.loading : `${t.bulkDownload} (${checked.length})`}
                  </SecondaryButton>
                ) : null}
              </div>
              {list.error ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
              {view === 'list' ? (
                <ul className="flex flex-col gap-1.5">
                  {list.data.items.map((a) => (
                    <AssetRow
                      key={a.assetId}
                      asset={a}
                      orgId={orgId ?? ''}
                      selected={selectedId === a.assetId}
                      checked={checked.includes(a.assetId)}
                      onToggle={() => toggleCheck(a.assetId)}
                      onSelect={() => setSelectedId(selectedId === a.assetId ? null : a.assetId)}
                      onPreview={() => void openPreview(a)}
                      onDownload={() => void downloadOne(a.assetId, a.fileName).catch((err) => { void mutation.run(() => Promise.reject(err)); })}
                    />
                  ))}
                </ul>
              ) : (
                <ul className="grid grid-cols-2 gap-2.5 sm:grid-cols-3 lg:grid-cols-4">
                  {list.data.items.map((a) => {
                    const ext = extOf(a.fileName, a.contentType);
                    const active = selectedId === a.assetId;
                    const model = isParsableModel(a.fileName);
                    return (
                      <li key={a.assetId} className="min-w-0">
                        <div
                          className={`group relative flex h-full flex-col overflow-hidden ${cardCls} ${active ? 'border-[var(--accent)] shadow-[var(--shadow-2)]' : 'hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)]'}`}
                        >
                          <div className="relative">
                            <button
                              type="button"
                              onClick={() => setSelectedId(active ? null : a.assetId)}
                              aria-pressed={active}
                              aria-label={a.fileName}
                              className="block w-full text-start"
                            >
                              <span
                                aria-hidden
                                className={`flex aspect-[4/3] w-full items-center justify-center border-b border-[var(--border)] ${active ? 'bg-[var(--accent-soft)]' : 'bg-[var(--surface-tint)]'}`}
                              >
                                <span className={`tnum inline-flex items-center rounded-[var(--r-sm)] border px-2.5 py-1 text-[0.6875rem] font-bold tracking-[0.12em] ${typeChip(a.contentType)}`}>
                                  {ext.slice(0, 8)}
                                </span>
                              </span>
                            </button>
                            <label className="absolute start-2 top-2 flex h-8 w-8 cursor-pointer items-center justify-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
                              <input
                                type="checkbox"
                                className="h-4 w-4 accent-[var(--accent)]"
                                aria-label={a.fileName}
                                checked={checked.includes(a.assetId)}
                                onChange={() => toggleCheck(a.assetId)}
                              />
                            </label>
                            {a.version > 1 ? (
                              <span className="tnum absolute end-2 top-2 inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-1.5 py-0.5 text-[0.625rem] font-bold shadow-[var(--shadow-1)]">
                                v{a.version}
                              </span>
                            ) : null}
                          </div>
                          <div className="flex min-w-0 flex-1 flex-col p-2.5 text-sm">
                            <button
                              type="button"
                              onClick={() => setSelectedId(active ? null : a.assetId)}
                              className="min-w-0 text-start"
                              aria-expanded={active}
                            >
                              <span className="block truncate font-semibold">{a.fileName}</span>
                            </button>
                            <span className="mt-1 flex flex-wrap items-center gap-1">
                              <span className={`inline-flex items-center rounded-[var(--r-pill)] border px-1.5 py-0.5 text-[0.6875rem] font-semibold ${typeChip(a.contentType)}`}>
                                {kindOf(a.contentType, t)}
                              </span>
                              <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5 text-[0.6875rem] st-mute">
                                {formatBytes(a.sizeBytes)}
                              </span>
                              {a.caseIds.length > 0 ? (
                                <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5 text-[0.6875rem] st-mute">
                                  {t.linkedCases}: {a.caseIds.length}
                                </span>
                              ) : null}
                            </span>
                            <span className="mt-auto flex items-center justify-between gap-1 pt-2">
                              {model ? (
                                <Link
                                  to={a.caseIds[0] ? `/org/${orgId}/studio?caseId=${a.caseIds[0]}&assetId=${a.assetId}` : `/org/${orgId}/studio?assetId=${a.assetId}`}
                                  className="inline-flex min-h-[28px] items-center text-[0.6875rem] font-semibold text-[var(--accent-ink)] underline-offset-4 hover:underline"
                                >
                                  {t.openInStudio}
                                </Link>
                              ) : <span />}
                              <span className="tnum text-[0.625rem] st-faint">{formatDateTime(a.createdAtUtc, lang)}</span>
                            </span>
                          </div>
                        </div>
                      </li>
                    );
                  })}
                </ul>
              )}
              <div className="mt-3 flex items-center justify-between gap-2 border-t border-[var(--border)] pt-2.5">
                <Button
                  variant="outline"
                  size="icon"
                  type="button"
                  disabled={page <= 1}
                  onClick={() => commitPage(page - 1)}
                  aria-label={t.prevPage}
                  title={t.prevPage}
                >
                  <BackArrow />
                </Button>
                <span className="flex items-center gap-2 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-1 text-xs">
                  <span className="tnum font-semibold">{page} / {pages}</span>
                  <label className="flex items-center gap-1">
                    <span className="sr-only">{t.pageSize}</span>
                    <Select
                      value={String(size)}
                      onChange={(e) => applySize(Number(e.target.value))}
                      aria-label={t.pageSize}
                      className="!min-h-[32px] !w-auto !py-0.5 text-xs"
                    >
                      {PAGE_SIZES.map((s) => (
                        <option key={s} value={s}>{s}</option>
                      ))}
                    </Select>
                  </label>
                </span>
                <Button
                  variant="outline"
                  size="icon"
                  type="button"
                  disabled={page >= pages}
                  onClick={() => commitPage(page + 1)}
                  aria-label={t.nextPage}
                  title={t.nextPage}
                >
                  <FwdArrow />
                </Button>
              </div>
            </>
          )}
        </Section>

        {selected ? (
          <AssetDetail
            orgId={orgId ?? ''}
            asset={selected}
            uploader={uploaderName(selected.uploadedByMembershipId)}
            onClose={() => setSelectedId(null)}
            onPreview={() => void openPreview(selected)}
            onDownload={() => void downloadOne(selected.assetId, selected.fileName).catch((err) => { void mutation.run(() => Promise.reject(err)); })}
            onDeleted={() => {
              const gone = selected.assetId;
              setSelectedId(null);
              setChecked((prev) => prev.filter((id) => id !== gone));
              list.refresh();
            }}
          />
        ) : null}
      </div>

      {previewFile ? <FilePreviewDialog file={previewFile} onClose={closePreview} /> : null}
    </Page>
  );
}

function AssetRow({ asset: a, orgId, selected, checked, onToggle, onSelect, onPreview, onDownload }: {
  asset: AssetRow;
  orgId: string;
  selected: boolean;
  checked: boolean;
  onToggle: () => void;
  onSelect: () => void;
  onPreview: () => void;
  onDownload: () => void;
}) {
  const { t, lang } = useLang();
  const previewable =
    a.contentType === 'image/png' || a.contentType === 'image/jpeg' || a.contentType === 'application/pdf';
  const model = isParsableModel(a.fileName);
  return (
    <li className={`${cardCls} flex flex-wrap items-center gap-2 p-2.5 text-sm ${selected ? 'border-[var(--accent)] shadow-[var(--shadow-2)]' : 'hover:border-[var(--accent)]'}`}>
      <span className="flex min-h-[44px] min-w-[44px] shrink-0 items-center justify-center">
        <input
          type="checkbox"
          className="h-5 w-5 accent-[var(--accent)]"
          aria-label={a.fileName}
          checked={checked}
          onChange={onToggle}
        />
      </span>
      <span
        aria-hidden
        title={a.contentType}
        className={`tnum hidden h-10 w-10 shrink-0 items-center justify-center rounded-[var(--r-sm)] border text-[0.625rem] font-bold sm:flex ${typeChip(a.contentType)}`}
      >
        {extOf(a.fileName, a.contentType).slice(0, 5)}
      </span>
      <button type="button" onClick={onSelect} aria-expanded={selected} className="min-w-0 flex-1 text-start">
        <span className="block truncate font-semibold">{a.fileName}</span>
        <span className="mt-1 flex flex-wrap items-center gap-1">
          <span className={`inline-flex items-center rounded-[var(--r-pill)] border px-1.5 py-0.5 text-[0.6875rem] font-semibold ${typeChip(a.contentType)}`}>
            {kindOf(a.contentType, t)}
          </span>
          <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5 text-[0.6875rem] st-mute">
            {formatBytes(a.sizeBytes)}
          </span>
          <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5 text-[0.6875rem] st-mute">
            {formatDateTime(a.createdAtUtc, lang)}
          </span>
          {a.caseIds.length > 0 ? (
            <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5 text-[0.6875rem] st-mute">
              {t.linkedCases}: {a.caseIds.length}
            </span>
          ) : null}
          {a.version > 1 ? (
            <span className="tnum inline-flex items-center rounded-[var(--r-pill)] bg-[var(--accent-soft)] px-1.5 py-0.5 text-[0.6875rem] font-bold text-[var(--accent-ink)]">
              v{a.version}
            </span>
          ) : null}
          <span className="tnum inline-flex items-center rounded-[var(--r-pill)] px-1.5 py-0.5 text-[0.625rem] st-faint" title={a.contentType}>
            {extOf(a.fileName, a.contentType).slice(0, 8)}
          </span>
        </span>
      </button>
      <span className="flex w-full min-w-0 flex-wrap items-center justify-end gap-1 sm:w-auto sm:shrink-0">
        {previewable ? (
          <Button variant="outline" size="sm" type="button" onClick={onPreview}>{t.preview}</Button>
        ) : null}
        {model ? (
          <>
            <Button asChild variant="outline" size="sm">
              <Link
                to={a.caseIds[0] ? `/org/${orgId}/studio?caseId=${a.caseIds[0]}&assetId=${a.assetId}` : `/org/${orgId}/studio?assetId=${a.assetId}`}
              >
                {t.openInStudio}
              </Link>
            </Button>
            <Button asChild variant="outline" size="sm">
              <Link to={`/org/${orgId}/assets/${a.assetId}/intelligence`}>{t.meshIntelligence}</Link>
            </Button>
            <Button asChild variant="outline" size="sm">
              <Link to={`/org/${orgId}/assets/${a.assetId}/compare`}>{t.mcTitle}</Link>
            </Button>
            {a.caseIds[0] ? (
              <Button asChild variant="outline" size="sm">
                <Link to={`/org/${orgId}/reviews/new?caseId=${a.caseIds[0]}&assetId=${a.assetId}`}>{t.rvTitle}</Link>
              </Button>
            ) : null}
          </>
        ) : null}
        <Button variant="secondary" size="sm" type="button" onClick={onDownload}>{t.download}</Button>
      </span>
    </li>
  );
}

function AssetDetail({ orgId, asset: a, uploader, onClose, onPreview, onDownload, onDeleted }: {
  orgId: string;
  asset: AssetRow;
  uploader: string;
  onClose: () => void;
  onPreview: () => void;
  onDownload: () => void;
  onDeleted: () => void;
}) {
  const { t, lang } = useLang();
  const del = useMutation();
  const [confirmDelete, setConfirmDelete] = useState(false);
  const previewable =
    a.contentType === 'image/png' || a.contentType === 'image/jpeg' || a.contentType === 'application/pdf';
  const model = isParsableModel(a.fileName);
  const predecessor = useApi<{ fileName: string; version?: number | null } | null>(
    a.supersedesAssetId ? `/files/${a.supersedesAssetId}` : null,
  );
  const caseName = useApi<{ items: { caseId: string; caseNumber: string }[]; total: number }>(
    a.caseIds.length > 0 ? `/orgs/${orgId}/cases?includeClosed=true&page=1&pageSize=200` : null,
  );
  const nameOf = (id: string) =>
    caseName.data?.items.find((c) => c.caseId === id)?.caseNumber ?? id.slice(0, 8);
  return (
    <Section
      title={t.modelInfo}
      hint={t.modelInfoHint}
      anchor="asset-detail"
      action={<SecondaryButton type="button" onClick={onClose}>{t.cancel}</SecondaryButton>}
    >
      <dl className="grid gap-2 text-sm sm:grid-cols-2">
        <div className="sm:col-span-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
          <dt className="text-[0.6875rem] font-semibold uppercase tracking-[0.06em] st-faint">{t.files}</dt>
          <dd className="tnum mt-1 break-all font-semibold" dir="ltr">{a.fileName}</dd>
        </div>
        <div className={`${cardCls} p-2.5`}>
          <dt className="text-[0.6875rem] font-semibold uppercase tracking-[0.06em] st-faint">{t.modelFormat}</dt>
          <dd className="mt-1"><span title={a.contentType} className={`tnum inline-flex items-center rounded-[var(--r-pill)] border px-2 py-0.5 text-xs font-semibold ${typeChip(a.contentType)}`}>{extOf(a.fileName, a.contentType).slice(0, 8)}</span></dd>
        </div>
        <div className={`${cardCls} p-2.5`}>
          <dt className="text-[0.6875rem] font-semibold uppercase tracking-[0.06em] st-faint">{t.geometry}</dt>
          <dd className="tnum mt-1 font-semibold">{formatBytes(a.sizeBytes)}</dd>
        </div>
        <div className="sm:col-span-2"><dt className="text-xs st-faint">SHA-256</dt><dd className="tnum break-all" dir="ltr">{a.sha256}</dd></div>
        <div><dt className="text-xs st-faint">{t.uploader}</dt><dd>{uploader}</dd></div>
        <div><dt className="text-xs st-faint">{t.createdOn}</dt><dd className="tnum">{formatDateTime(a.createdAtUtc, lang)}</dd></div>
        <div>
          <dt className="text-xs st-faint">{t.revisions}</dt>
          <dd className="tnum">
            <span className="inline-flex items-center rounded-[var(--r-pill)] bg-[var(--accent-soft)] px-2 py-0.5 text-xs font-bold text-[var(--accent-ink)]">v{a.version}</span>
            {predecessor.data ? (
              <span title={predecessor.data.fileName}> · {t.supersedes} v{predecessor.data.version ?? 1} {predecessor.data.fileName}</span>
            ) : a.supersedesAssetId ? (
              <> · …</>
            ) : null}
          </dd>
        </div>
        <div>
          <dt className="st-faint text-xs">{t.linkedCases}</dt>
          <dd>
            {a.caseIds.length === 0 ? (
              <span className="text-xs st-mute">—</span>
            ) : (
              <ul className="flex flex-col gap-1">
                {a.caseIds.map((id) => (
                  <li key={id}>
                    <Link to={`/org/${orgId}/cases/${id}`} className="tnum text-xs font-semibold underline decoration-dotted underline-offset-4 hover:text-[var(--accent-ink)]">
                      {nameOf(id)}
                    </Link>
                  </li>
                ))}
              </ul>
            )}
          </dd>
        </div>
      </dl>
      <div className="mt-3 flex flex-wrap items-center gap-1.5 border-t border-[var(--border)] pt-3">
        {previewable ? (
          <Button variant="outline" size="sm" type="button" onClick={onPreview}>{t.preview}</Button>
        ) : null}
        {model ? (
          <>
            <Button asChild variant="outline" size="sm">
              <Link
                to={a.caseIds[0] ? `/org/${orgId}/studio?caseId=${a.caseIds[0]}&assetId=${a.assetId}` : `/org/${orgId}/studio?assetId=${a.assetId}`}
              >
                {t.openInStudio}
              </Link>
            </Button>
            <Button asChild variant="outline" size="sm">
              <Link to={`/org/${orgId}/assets/${a.assetId}/intelligence`}>{t.meshIntelligence}</Link>
            </Button>
            <Button asChild variant="outline" size="sm">
              <Link to={`/org/${orgId}/assets/${a.assetId}/compare`}>{t.mcTitle}</Link>
            </Button>
            {a.caseIds[0] ? (
              <Button asChild variant="outline" size="sm">
                <Link to={`/org/${orgId}/reviews/new?caseId=${a.caseIds[0]}&assetId=${a.assetId}`}>{t.rvTitle}</Link>
              </Button>
            ) : null}
          </>
        ) : null}
        {!previewable && !model ? (
          <span className="text-xs st-mute">{t.previewNotAvailable}</span>
        ) : null}
        <Button variant="secondary" size="sm" type="button" onClick={onDownload}>{t.download}</Button>
        <Button variant="destructive" size="sm" type="button" disabled={del.busy} onClick={() => setConfirmDelete(true)}>{t.remove}</Button>
      </div>
      {del.error ? <div className="mt-2"><ErrorBox error={del.error} /></div> : null}
      {confirmDelete ? (
        <ConfirmDialog
          title={t.remove}
          body={<span className="tnum break-all font-medium">{a.fileName}</span>}
          confirmLabel={t.remove}
          cancelLabel={t.cancel}
          busy={del.busy}
          onConfirm={() =>
            void del.run(() => api(`/files/${a.assetId}`, { method: 'DELETE' }), onDeleted).then((ok) => {
              if (ok) setConfirmDelete(false);
            })
          }
          onCancel={() => setConfirmDelete(false)}
        />
      ) : null}
    </Section>
  );
}
