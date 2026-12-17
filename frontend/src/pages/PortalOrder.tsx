// G06 dentist order wizard (Phase 45): clinic-scoped order creation through the
// portal. The clinic always comes from the server-side portal scope; the
// dentist is derived from the roster email match (or explicitly chosen only
// from the same clinic). Drafts autosave per step into a real Draft case, so
// files attach to something that cannot orphan, navigation never loses input,
// and resuming is just `?draft=<id>`.

import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Link, useSearchParams } from 'react-router';
import { Check, CheckCircle2, Download, FileText, Plus, Upload } from 'lucide-react';
import { api, apiDownload, apiUpload } from '../api/client';
import { useLang } from '../i18n/lang';
import { Empty, ErrorBox, Page, SecondaryButton, Section, Select, Skeleton, TextInput } from '../components/ui';
import { Field } from '../components/ui';
import { DateInput } from '../components/DateInput';
import { Button as PrimaryButton } from '@/components/ui/button';
import { useApi } from '../components/useApi';

interface PortalCatalogItem {
  itemId: string;
  code: string;
  name: string;
  category: string;
  unit: string;
}

interface DraftLine {
  catalogItemId: string;
  tooth: string;
  shade: string;
  shadeSystem: string;
  material: string;
  implantSystem: string;
  implantComponentRef: string;
  quantity: number;
}

interface PortalDraftDetail {
  caseId: string;
  caseNumber: string;
  status: string;
  patientRef: string;
  priority: string;
  dueDate?: string | null;
  notes?: string | null;
  lines: { caseLineId?: string; catalogItemId?: string; tooth: string; shade: string; shadeSystem?: string | null; material?: string | null; implantSystem?: string | null; implantComponentRef?: string | null; quantity: number; status: string }[];
}

interface PortalDraftFile {
  assetId: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  version?: number;
}

/** Horizontal step rail: numbered circles over a progress track. Circles sit
 * at 12.5 / 37.5 / 62.5 / 87.5% so the track can be filled in logical
 * direction without duplicating RTL logic. */
function StepRail({ labels, step }: { labels: string[]; step: number }) {
  const fill = ((step - 1) / Math.max(1, labels.length - 1)) * 75;
  return (
    <div className="relative py-1">
      <span aria-hidden className="absolute start-[12.5%] top-[1.125rem] h-0.5 w-[75%] rounded-full bg-[var(--border)]" />
      <span
        aria-hidden
        className="absolute start-[12.5%] top-[1.125rem] h-0.5 rounded-full bg-[var(--accent)] transition-[width] duration-[var(--dur-panel)] ease-[var(--ease-out)]"
        style={{ width: `${fill}%` }}
      />
      <ol className="relative grid grid-cols-4 gap-1" aria-label={labels.join(' · ')}>
        {labels.map((label, i) => {
          const n = i + 1;
          const done = step > n;
          const current = step === n;
          return (
            <li key={label} aria-current={current ? 'step' : undefined} className="flex min-w-0 flex-col items-center gap-1.5 text-center">
              <span
                aria-hidden
                className={`grid h-8 w-8 place-items-center rounded-full border-2 text-xs font-bold transition-colors duration-[var(--dur-std)] ${
                  done
                    ? 'border-[var(--accent)] bg-[var(--accent)] text-[var(--on-accent)]'
                    : current
                      ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)] shadow-[0_0_0_4px_var(--accent-soft)] dark:text-[var(--accent)]'
                      : 'border-[var(--border)] bg-[var(--surface)] st-faint'
                }`}
              >
                {done ? <Check className="h-4 w-4" strokeWidth={3} /> : n}
              </span>
              <span className={`line-clamp-2 text-[0.6875rem] leading-tight ${current ? 'font-bold text-[var(--ink)]' : 'st-mute'}`}>
                {label}
              </span>
            </li>
          );
        })}
      </ol>
    </div>
  );
}

/** Mobile-first action footer: sticks to the viewport bottom (safe-area aware)
 * while the step scrolls; becomes a normal card from `sm` up. */
function ActionBar({ children }: { children: ReactNode }) {
  return (
    <div className="sticky bottom-0 z-10 -mb-1 flex items-center gap-2 rounded-t-[var(--r-lg)] border-t border-[var(--border)] bg-[var(--surface)] px-1 pb-[max(0.75rem,env(safe-area-inset-bottom))] pt-3 shadow-[0_-12px_28px_-22px_rgb(0_0_0/0.5)] sm:static sm:rounded-[var(--r-lg)] sm:border sm:p-3 sm:shadow-[var(--shadow-1)]">
      {children}
    </div>
  );
}

function fileExt(fileName: string): string {
  const ext = fileName.includes('.') ? fileName.split('.').pop() ?? '' : '';
  return ext.slice(0, 4).toUpperCase() || 'FILE';
}

export function PortalOrderPage() {
  const { t } = useLang();
  const [params] = useSearchParams();
  const resumeId = params.get('draft');
  const [step, setStep] = useState(1);
  const [patientRef, setPatientRef] = useState('');
  const [priority, setPriority] = useState('Normal');
  const [dueDate, setDueDate] = useState('');
  const [notes, setNotes] = useState('');
  const [lines, setLines] = useState<DraftLine[]>([
    { catalogItemId: '', tooth: '', shade: '', shadeSystem: '', material: '', implantSystem: '', implantComponentRef: '', quantity: 1 },
  ]);
  const [draftId, setDraftId] = useState<string | null>(resumeId);
  const [caseNumber, setCaseNumber] = useState('');
  const [duplicates, setDuplicates] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState(false);
  // Resume prefill runs exactly once per ?draft= id: it must never clobber
  // in-progress input (in-place saves change draftId and refetch too).
  const prefilledFor = useRef<string | null>(null);

  const catalog = useApi<{ items: PortalCatalogItem[] }>('/portal/catalog/items');
  const draft = useApi<PortalDraftDetail>(draftId ? `/portal/cases/${draftId}` : null);
  const files = useApi<PortalDraftFile[]>(draftId ? `/portal/cases/${draftId}/files` : null);
  const account = useApi<{ clinicId: string; clinicName: string; accountStatus?: string; canRead?: boolean; canWrite?: boolean; CanRead?: boolean; CanWrite?: boolean }>(`/portal/account`);
  const accountCanRead = account.data ? (account.data.canRead ?? account.data.CanRead ?? true) : true;
  const accountCanWrite = account.data ? (account.data.canWrite ?? account.data.CanWrite ?? true) : true;
  const accountClosed = account.data ? (account.data.accountStatus === 'Closed' || !accountCanRead) : false;
  const gateUnknown = account.loading && !account.data;
  const writesBlocked = !accountCanWrite || accountClosed || gateUnknown;

  // Resume: prefill the wizard from an existing own-clinic draft.
  useEffect(() => {
    if (!resumeId || !draft.data || draft.data.status !== 'Draft' || prefilledFor.current === draft.data.caseId) return;
    prefilledFor.current = draft.data.caseId;
    setPatientRef(draft.data.patientRef);
    setPriority(draft.data.priority);
    setDueDate(draft.data.dueDate ?? '');
    setNotes(draft.data.notes ?? '');
    if (draft.data.lines.length > 0) {
      setLines(draft.data.lines.map((l) => ({
        catalogItemId: l.catalogItemId ?? '', tooth: l.tooth, shade: l.shade, shadeSystem: l.shadeSystem ?? '',
        material: l.material ?? '', implantSystem: l.implantSystem ?? '', implantComponentRef: l.implantComponentRef ?? '', quantity: l.quantity,
      })));
    }
    setCaseNumber(draft.data.caseNumber);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [draft.data?.caseId, resumeId]);

  function setLine(index: number, patch: Partial<DraftLine>) {
    setLines((prev) => prev.map((l, i) => (i === index ? { ...l, ...patch } : l)));
  }

  function rowErrors(l: DraftLine): string[] {
    const problems: string[] = [];
    if (!l.catalogItemId) problems.push(t.selectItem);
    if (!l.tooth.trim()) problems.push(t.pfInvalidTooth);
    if (!l.shade.trim()) problems.push(t.pfMissingShade);
    if (!(l.quantity >= 1)) problems.push(t.pfInvalidQuantity);
    return problems;
  }

  function validLines(): DraftLine[] {
    return lines
      .filter((l) => l.catalogItemId && l.tooth.trim() && l.shade.trim() && l.quantity >= 1)
      .map((l) => ({ ...l, tooth: l.tooth.trim(), shade: l.shade.trim(), quantity: Math.min(32, Math.max(1, Math.floor(l.quantity))) }));
  }

  async function saveDraft(goStep: number) {
    const clean = validLines();
    if (!patientRef.trim() || clean.length === 0 || busy) return;
    setBusy(true);
    setError(null);
    try {
      const body = {
        patientRef: patientRef.trim(),
        priority,
        dueDate: dueDate || null,
        notes: notes.trim() || null,
        dentistId: null,
        lines: clean.map((l) => ({ catalogItemId: l.catalogItemId, tooth: l.tooth, shade: l.shade, shadeSystem: l.shadeSystem || null, material: l.material || null, implantSystem: l.implantSystem || null, implantComponentRef: l.implantComponentRef || null, quantity: l.quantity })),
      };
      if (draftId) {
        await api(`/portal/orders/${draftId}`, { method: 'PUT', body: JSON.stringify(body) });
        setDuplicates([]);
      } else {
        const created = await api<{ caseId: string; duplicateWarnings: string[] }>(`/portal/orders`, {
          method: 'POST', body: JSON.stringify(body),
        });
        setDraftId(created.caseId);
        setDuplicates(created.duplicateWarnings ?? []);
        files.refresh();
      }
      setStep(goStep);
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function saveAndGo(goStep: number) {
    // Persist saveable step state before navigating so Back/Continue never
    // silently discard a draft that already exists server-side. When there is
    // nothing valid to save we simply move (same as before — no trap).
    if (!draftId || busy) { setStep(goStep); return; }
    if (!patientRef.trim() || validLines().length === 0) { setStep(goStep); return; }
    await saveDraft(goStep);
  }

  async function submit() {
    if (!draftId || busy) return;
    setBusy(true);
    setError(null);
    try {
      const res = await api<{ caseId: string }>(`/portal/orders/${draftId}/submit`, { method: 'POST' });
      setDone(true);
      setStep(4);
      // The submit response carries only the id; the promised case number
      // needs one fresh read. Failure here must not fail the submit itself.
      try {
        const detail = await api<{ caseNumber?: string }>(`/portal/cases/${res.caseId}`, {});
        if (detail.caseNumber) setCaseNumber(detail.caseNumber);
      } catch {
        /* number stays blank; the submission itself succeeded */
      }
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function uploadFiles(picked: FileList | File[] | null) {
    const list = picked ? Array.from(picked) : [];
    if (!draftId || list.length === 0 || busy) return;
    setBusy(true);
    setError(null);
    let firstError: unknown = null;
    try {
      for (const file of list) {
        try {
          const form = new FormData();
          form.append('file', file);
          await apiUpload(`/portal/cases/${draftId}/files`, form);
        } catch (err) {
          if (!firstError) firstError = err;
        }
      }
    } finally {
      files.refresh();
      setBusy(false);
    }
    if (firstError) setError(firstError);
  }

  async function downloadFile(assetId: string, fileName: string) {
    try {
      const blob = await apiDownload(`/portal/cases/${draftId}/files/${assetId}/content`);
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = fileName;
      // Detached-anchor clicks are ignored by some browsers; attaching first
      // makes the download work everywhere (notably Firefox).
      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();
      // Revoking synchronously can abort the download in some browsers
      // before the transfer hands off; defer by a tick instead.
      window.setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch (err) {
      setError(err);
    }
  }

  const stepLabel = [t.pOrderStep1, t.pOrderStep2, t.pOrderStep3, t.pOrderStep4][step - 1] ?? '';

  return (
    <Page
      title={t.pOrderNew}
      eyebrow={t.portal}
      description={caseNumber ? <span className="tnum">{caseNumber}</span> : undefined}
      actions={
        <Link to="/portal" className="inline-flex min-h-[44px] items-center text-sm underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)]">
          {t.portalBack}
        </Link>
      }
    >
      {writesBlocked ? (
        <div className="mb-3 rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] p-3" role="status">
          <p className="text-sm font-bold">{accountClosed ? t.pAcct_closedTitle : t.pAcct_readOnlyTitle}</p>
          <p className="mt-1 text-xs st-mute">{accountClosed ? t.pAcct_closedHint : t.pAcct_readOnlyHint}</p>
        </div>
      ) : null}
      {done ? (
        <Section title={t.pOrderSubmitted} hint={t.pOrderSubmittedHint}>
          <div className="flex flex-col items-center gap-2 px-2 py-8 text-center">
            <span aria-hidden className="grid h-14 w-14 place-items-center rounded-full bg-[var(--ok-soft)] text-[var(--ok)]">
              <CheckCircle2 className="h-7 w-7" />
            </span>
            <p className="mt-1 text-sm st-mute">{t.pOrderSubmitted}</p>
            <p className="tnum text-xl font-bold tracking-tight">{caseNumber}</p>
            <PrimaryButton asChild className="mt-2">
              <Link to={draftId ? `/portal/cases/${draftId}` : '/portal'}>{t.pOrderContinue}</Link>
            </PrimaryButton>
          </div>
        </Section>
      ) : (
        <div className="flex flex-col gap-4">
          <StepRail labels={[t.pOrderStep1, t.pOrderStep2, t.pOrderStep3, t.pOrderStep4]} step={step} />
          {error ? <ErrorBox error={error} /> : null}
          {step === 1 ? (
            <>
              <Section title={stepLabel} hint={t.pOrderStep1Hint}>
                <div className="grid max-w-2xl gap-3">
                  <Field label={t.patientRef}>
                    <TextInput value={patientRef} onChange={(e) => setPatientRef(e.target.value)} required maxLength={100} />
                  </Field>
                  <div className="grid gap-3 sm:grid-cols-2">
                    <Field label={t.priority}>
                      <Select value={priority} onChange={(e) => setPriority(e.target.value)}>
                        <option value="Normal">{t.normal}</option>
                        <option value="Rush">{t.rush}</option>
                      </Select>
                    </Field>
                    <Field label={t.dueDate}>
                      <DateInput  value={dueDate} onChange={(e) => setDueDate(e.target.value)} className="tnum" dir="ltr" />
                    </Field>
                  </div>
                  <Field label={t.note}>
                    <TextInput value={notes} onChange={(e) => setNotes(e.target.value)} maxLength={2000} />
                  </Field>
                </div>
              </Section>
              <ActionBar>
                <PrimaryButton
                  type="button"
                  disabled={busy || !patientRef.trim()}
                  onClick={() => void saveAndGo(2)}
                  className="min-h-[48px] flex-1"
                >
                  {t.pOrderContinue}
                </PrimaryButton>
              </ActionBar>
            </>
          ) : null}
          {step === 2 ? (
            <>
              <Section title={stepLabel} hint={`${t.portalLinesHint} · ${validLines().length}`}>
                {catalog.loading ? (
                  <Skeleton lines={2} />
                ) : catalog.error ? (
                  <ErrorBox error={catalog.error} onRetry={catalog.refresh} />
                ) : (
                  <div className="flex flex-col gap-3">
                    {(catalog.data?.items ?? []).length === 0 ? (
                      <Empty>{t.empty}</Empty>
                    ) : null}
                    {lines.map((l, i) => {
                      const problems = rowErrors(l);
                      return (
                      <div key={i} className={`grid gap-2 rounded-[var(--r-lg)] border bg-[var(--surface-tint)] p-3 shadow-[var(--shadow-1)] sm:grid-cols-2 lg:grid-cols-5 ${problems.length > 0 ? 'border-[var(--warn)]/60' : 'border-[var(--border)]'}`}>
                        <Field label={`${t.catalogItem} ${i + 1}`}>
                          <Select value={l.catalogItemId} onChange={(e) => setLine(i, { catalogItemId: e.target.value })}>
                            <option value="">—</option>
                            {(catalog.data?.items ?? []).map((c) => (
                              <option key={c.itemId} value={c.itemId}>{c.code} · {c.name}</option>
                            ))}
                          </Select>
                        </Field>
                        <Field label={t.tooth}>
                          <TextInput value={l.tooth} onChange={(e) => setLine(i, { tooth: e.target.value })} maxLength={8} placeholder="11" />
                        </Field>
                        <Field label={t.shade}>
                          <TextInput value={l.shade} onChange={(e) => setLine(i, { shade: e.target.value })} maxLength={50} placeholder="A2" />
                        </Field>
                        <Field label={t.shadeSystem}>
                          <TextInput value={l.shadeSystem} onChange={(e) => setLine(i, { shadeSystem: e.target.value })} maxLength={32} placeholder="Vita Classical" />
                        </Field>
                        <Field label={t.material}>
                          <TextInput value={l.material} onChange={(e) => setLine(i, { material: e.target.value })} maxLength={100} />
                        </Field>
                        <Field label={t.implantSystem}>
                          <TextInput value={l.implantSystem} onChange={(e) => setLine(i, { implantSystem: e.target.value })} maxLength={100} />
                        </Field>
                        <Field label={t.implantComponentRef}>
                          <TextInput value={l.implantComponentRef} onChange={(e) => setLine(i, { implantComponentRef: e.target.value })} maxLength={100} />
                        </Field>
                        <div className="flex items-end gap-2">
                          <Field label={t.quantity}>
                            <TextInput type="number" min={1} max={32} value={l.quantity} onChange={(e) => setLine(i, { quantity: Number(e.target.value) })} className="tnum" />
                          </Field>
                          {lines.length > 1 ? (
                            <SecondaryButton type="button" aria-label={`${t.remove} ${i + 1}`} onClick={() => setLines((prev) => prev.filter((_, j) => j !== i))}>
                              {t.remove}
                            </SecondaryButton>
                          ) : null}
                        </div>
                        {problems.length > 0 ? (
                          <ul aria-label={`${t.catalogItem} ${i + 1}`} className="text-xs st-err sm:col-span-2 lg:col-span-5">
                            {problems.map((p) => (
                              <li key={p}>· {p}</li>
                            ))}
                          </ul>
                        ) : null}
                      </div>
                      );
                    })}
                    <div>
                      <SecondaryButton
                        type="button"
                        onClick={() => setLines((prev) => [...prev, { catalogItemId: '', tooth: '', shade: '', shadeSystem: '', material: '', implantSystem: '', implantComponentRef: '', quantity: 1 }])}
                      >
                        <Plus aria-hidden className="h-4 w-4" />
                        {t.pOrderAddLine}
                      </SecondaryButton>
                    </div>
                  </div>
                )}
              </Section>
              <ActionBar>
                <PrimaryButton
                  type="button"
                  variant="secondary"
                  disabled={busy}
                  onClick={() => void saveAndGo(1)}
                  className="flex-1 sm:flex-none"
                >
                  {t.pOrderBack}
                </PrimaryButton>
                <PrimaryButton
                  type="button"
                  disabled={busy || writesBlocked || validLines().length === 0}
                  title={writesBlocked ? t.pAcct_readOnlyHint : undefined}
                  onClick={() => void saveDraft(3)}
                  className="min-h-[48px] flex-[2] sm:flex-1"
                >
                  {t.pOrderSaveContinue}
                </PrimaryButton>
              </ActionBar>
            </>
          ) : null}
          {step === 3 ? (
            <>
              <Section title={stepLabel} hint={t.portalFilesHint}>
                {draftId ? (
                  <p role="status" className="mb-2 inline-flex items-center gap-1.5 rounded-[var(--r-pill)] bg-[var(--ok-soft)] px-3 py-1 text-xs font-semibold st-ok">
                    <Check aria-hidden className="h-3.5 w-3.5" />
                    {t.pOrderDraftSaved} <span className="tnum">{caseNumber}</span>
                  </p>
                ) : null}
                {duplicates.length > 0 ? (
                  <p role="status" className="mb-2 rounded-[var(--r-md)] bg-[var(--warn-soft)] p-3 text-sm st-warn">
                    {t.pOrderDup} ({duplicates.join(', ')})
                  </p>
                ) : null}
                <div className="mb-2 rounded-[var(--r-lg)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)]">
                  <label className="flex min-h-[84px] cursor-pointer flex-col items-center justify-center gap-1.5 rounded-[var(--r-lg)] px-3 py-3 text-center text-sm font-semibold hover:text-[var(--accent-ink)]">
                    <input
                      type="file"
                      multiple
                      className="sr-only"
                      disabled={busy || !draftId}
                      onChange={(e) => {
                        const picked = Array.from(e.target.files ?? []);
                        e.target.value = '';
                        if (picked.length > 0) void uploadFiles(picked);
                      }}
                    />
                    <span aria-hidden className="grid h-9 w-9 place-items-center rounded-full bg-[var(--surface)] text-[var(--accent-ink)] shadow-[var(--shadow-1)]">
                      <Upload className="h-4 w-4" />
                    </span>
                    <span className="underline decoration-dotted underline-offset-4">
                      {busy ? t.portalUploading : t.portalAttach}
                    </span>
                  </label>
                </div>
                {files.loading ? (
                  <Skeleton lines={2} />
                ) : files.error ? (
                  <ErrorBox error={files.error} onRetry={files.refresh} />
                ) : !files.data || files.data.length === 0 ? (
                  <Empty>{t.portalNoFiles}</Empty>
                ) : (
                  <ul className="flex flex-col gap-2">
                    {files.data.map((f) => (
                      <li key={f.assetId} className="flex items-center gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-sm">
                        <span aria-hidden className="grid h-10 w-10 shrink-0 place-items-center rounded-[var(--r-md)] bg-[var(--accent-soft)] text-[var(--accent-ink)]">
                          <FileText className="h-5 w-5" />
                        </span>
                        <span className="min-w-0 flex-1">
                          <span className="flex min-w-0 items-center gap-1.5">
                            <span className="min-w-0 truncate font-medium">{f.fileName}</span>
                            <span className="tnum shrink-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-1.5 py-0.5 text-[0.625rem] font-bold st-mute">
                              {fileExt(f.fileName)}
                            </span>
                            {typeof f.version === 'number' ? (
                              <span className="tnum shrink-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg-deep)] px-1.5 py-0.5 text-[0.625rem] font-bold text-[var(--ink)]">
                                v{f.version}
                              </span>
                            ) : null}
                          </span>
                        </span>
                        <PrimaryButton
                          type="button"
                          variant="secondary"
                          size="icon"
                          aria-label={`${t.portalDownload} ${f.fileName}`}
                          title={t.portalDownload}
                          onClick={() => void downloadFile(f.assetId, f.fileName)}
                        >
                          <Download aria-hidden />
                        </PrimaryButton>
                      </li>
                    ))}
                  </ul>
                )}
              </Section>
              <ActionBar>
                <PrimaryButton
                  type="button"
                  variant="secondary"
                  disabled={busy}
                  onClick={() => void saveAndGo(2)}
                  className="flex-1 sm:flex-none"
                >
                  {t.pOrderBack}
                </PrimaryButton>
                <PrimaryButton
                  type="button"
                  disabled={busy || !draftId}
                  onClick={() => void saveAndGo(4)}
                  className="min-h-[48px] flex-[2] sm:flex-1"
                >
                  {t.pOrderContinue}
                </PrimaryButton>
              </ActionBar>
            </>
          ) : null}
          {step === 4 ? (
            <>
              <Section title={stepLabel} hint={t.pOrderStep4Hint}>
                <dl className="grid grid-cols-2 gap-2 text-sm">
                  <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                    <dt className="text-xs st-faint">{t.patientRef}</dt><dd className="tnum mt-0.5 font-semibold">{patientRef}</dd>
                  </div>
                  <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                    <dt className="text-xs st-faint">{t.priority}</dt><dd className="mt-0.5">{priority === 'Rush' ? t.rush : t.normal}</dd>
                  </div>
                  <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                    <dt className="text-xs st-faint">{t.dueDate}</dt><dd className="tnum mt-0.5">{dueDate || '—'}</dd>
                  </div>
                  <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                    <dt className="text-xs st-faint">{t.caseLines}</dt><dd className="tnum mt-0.5">{validLines().length}</dd>
                  </div>
                  <div className="col-span-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                    <dt className="text-xs st-faint">{t.note}</dt><dd className="mt-0.5" dir="auto">{notes.trim() || '—'}</dd>
                  </div>
                </dl>
                {validLines().length > 0 ? (
                  <ul className="mt-3 flex flex-col gap-1.5">
                    {validLines().map((l, i) => {
                      const item = catalog.data?.items.find((c) => c.itemId === l.catalogItemId);
                      return (
                        <li key={i} className="flex items-start gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-sm">
                          <span aria-hidden className="tnum grid h-9 w-9 shrink-0 place-items-center rounded-[var(--r-md)] bg-[var(--surface)] text-xs font-bold shadow-[var(--shadow-1)]">
                            {l.tooth}
                          </span>
                          <span className="min-w-0 flex-1">
                            <span className="tnum block truncate font-semibold">{item ? `${item.code} · ${item.name}` : l.catalogItemId}</span>
                            <span className="mt-0.5 flex flex-wrap items-center gap-x-1.5 gap-y-0.5 text-xs st-mute">
                              <span className="tnum rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-2 py-0.5 font-semibold">{l.shade}{l.shadeSystem?.trim() ? ` · ${l.shadeSystem}` : ''}</span>
                              {l.material ? <span className="truncate">{l.material}</span> : null}
                              {l.implantSystem?.trim() ? <span className="truncate">{l.implantSystem}{l.implantComponentRef?.trim() ? ` ${l.implantComponentRef}` : ''}</span> : null}
                            </span>
                          </span>
                          <span className="tnum shrink-0 rounded-[var(--r-sm)] bg-[var(--bg-deep)] px-2 py-0.5 text-xs font-bold">×{l.quantity}</span>
                        </li>
                      );
                    })}
                  </ul>
                ) : null}
                <p className="mt-2 flex flex-wrap items-center gap-1.5 text-xs st-faint">
                  <span>{t.portalFiles}:</span>
                  {(files.data ?? []).length === 0
                    ? <span>—</span>
                    : (files.data ?? []).map((f) => (
                      <span key={f.assetId} className="max-w-full truncate rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-0.5">{f.fileName}</span>
                    ))}
                </p>
                {duplicates.length > 0 ? (
                  <p role="status" className="mt-2 rounded-[var(--r-md)] bg-[var(--warn-soft)] p-3 text-sm st-warn">
                    {t.pOrderDup} ({duplicates.join(', ')})
                  </p>
                ) : null}
              </Section>
              <ActionBar>
                <PrimaryButton
                  type="button"
                  variant="secondary"
                  disabled={busy}
                  onClick={() => void saveAndGo(3)}
                  className="flex-1 sm:flex-none"
                >
                  {t.pOrderBack}
                </PrimaryButton>
                <PrimaryButton
                  type="button"
                  disabled={busy || writesBlocked || !draftId}
                  title={writesBlocked ? t.pAcct_readOnlyHint : undefined}
                  onClick={submit}
                  className="min-h-[48px] flex-[2] sm:flex-1"
                >
                  {t.pOrderSubmit}
                </PrimaryButton>
              </ActionBar>
            </>
          ) : null}
        </div>
      )}
    </Page>
  );
}

