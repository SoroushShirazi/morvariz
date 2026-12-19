import { useState } from 'react';
import type { FormEvent } from 'react';
import { api, apiUrl, getAccessToken } from '../../api/client';
import { useLang } from '../../i18n/lang';
import {
  Button, Empty, ErrorBox, Field, Section, Select,
  Skeleton, TextArea, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import type {
  AdvancedLot, BatchRecall, BatchTrace, CaseTrace, ManufacturerLotTrace, ReceiptTrace, RecallImpact,
} from './types';
import {
  CheckField, MutationFeedback, ScopeTable, StatusPill, TD, TH, dateText, dateTimeText,
  movementLabel, num, qty, severityLabel, sourceLabel,
} from './shared';

function textOrNull(v: string): string | null { return v.trim() === '' ? null : v.trim(); }

type TraceKind = 'batch' | 'case' | 'mfg' | 'receipt';
type TraceResult =
  | { kind: 'batch'; data: BatchTrace }
  | { kind: 'case'; data: CaseTrace }
  | { kind: 'mfg'; data: ManufacturerLotTrace }
  | { kind: 'receipt'; data: ReceiptTrace };

export function TraceRecallPanel({ orgId, can }: { orgId: string; can: (p: string) => boolean }) {
  const { t, lang } = useLang();
  const canTrace = can('inventory.traceability.read');
  const canExport = can('inventory.export');
  const canRecallManage = can('inventory.recall.manage');
  const canRecallClose = can('inventory.recall.close');
  const [kind, setKind] = useState<TraceKind>('batch');
  const [identifier, setIdentifier] = useState('');
  const [result, setResult] = useState<TraceResult | null>(null);
  const [exportError, setExportError] = useState<string | null>(null);
  const lookup = useMutation();

  const lots = useApi<{ items: AdvancedLot[]; total: number }>(`/orgs/${orgId}/inventory-ops/batches?includeExpired=true&page=1&pageSize=100`);
  const recalls = useApi<{ items: BatchRecall[]; total: number }>(`/orgs/${orgId}/inventory-ops/recalls?page=1&pageSize=50`);
  const [selectedRecallId, setSelectedRecallId] = useState<string | null>(null);
  const impact = useApi<RecallImpact>(selectedRecallId && canTrace
    ? `/orgs/${orgId}/inventory-ops/recalls/${selectedRecallId}/impact` : null);
  const createMutation = useMutation();
  const [recallForm, setRecallForm] = useState({
    lotId: '', actionType: 'Recall', sourceType: 'Manual', sourceReference: '', reason: '',
    severity: 'High', requiredContainment: '', containImmediately: false,
  });

  if (!can('inventory.read')) return <Empty>{t.ai_forbidden}</Empty>;

  async function runLookup(e: FormEvent) {
    e.preventDefault();
    const value = identifier.trim();
    if (!value || lookup.busy) return;
    setExportError(null);
    let next: TraceResult | null = null;
    const ok = await lookup.run(async () => {
      if (kind === 'batch') {
        const data = await api<BatchTrace>(`/orgs/${orgId}/inventory-ops/traceability/batches/${encodeURIComponent(value)}`);
        next = { kind: 'batch', data };
      } else if (kind === 'case') {
        const data = await api<CaseTrace>(`/orgs/${orgId}/inventory-ops/traceability/cases/${encodeURIComponent(value)}`);
        next = { kind: 'case', data };
      } else if (kind === 'mfg') {
        const data = await api<ManufacturerLotTrace>(`/orgs/${orgId}/inventory-ops/traceability/manufacturer-lots/${encodeURIComponent(value)}`);
        next = { kind: 'mfg', data };
      } else {
        const data = await api<ReceiptTrace>(`/orgs/${orgId}/inventory-ops/traceability/receipts/${encodeURIComponent(value)}`);
        next = { kind: 'receipt', data };
      }
    });
    if (ok && next) setResult(next);
  }

  async function exportCsv(lotId: string) {
    setExportError(null);
    try {
      const res = await fetch(apiUrl(`/orgs/${orgId}/inventory-ops/traceability/export.csv?lotId=${lotId}`), {
        headers: { Authorization: `Bearer ${getAccessToken() ?? ''}` },
      });
      if (!res.ok) { setExportError(`${t.ai_trc_export} (${res.status})`); return; }
      const blob = await res.blob();
      const a = document.createElement('a');
      a.href = URL.createObjectURL(blob);
      a.download = `inventory-trace-${lotId}.csv`;
      document.body.appendChild(a); a.click(); a.remove();
      setTimeout(() => URL.revokeObjectURL(a.href), 1000);
    } catch (err) {
      setExportError(`${t.ai_trc_export} — ${err instanceof Error ? err.message : t.ai_notAvailable}`);
    }
  }

  async function createRecall(e: FormEvent) {
    e.preventDefault();
    if (createMutation.busy || !recallForm.lotId || recallForm.reason.trim().length < 3) return;
    const ok = await createMutation.run(() => api(`/orgs/${orgId}/inventory-ops/recalls`, {
      method: 'POST',
      body: JSON.stringify({
        reference: null, lotId: recallForm.lotId, actionType: recallForm.actionType,
        sourceType: recallForm.sourceType, sourceReference: textOrNull(recallForm.sourceReference),
        reason: recallForm.reason.trim(), severity: recallForm.severity,
        requiredContainment: textOrNull(recallForm.requiredContainment),
        linkedCapaActionId: null, linkedNonconformanceId: null, containImmediately: recallForm.containImmediately,
      }),
    }), () => { recalls.refresh(); lots.refresh(); });
    if (ok) setRecallForm((p) => ({ ...p, sourceReference: '', reason: '', requiredContainment: '', containImmediately: false }));
  }

  const selectedRecall = (recalls.data?.items ?? []).find((r) => r.recallId === selectedRecallId) ?? null;

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <Section title={t.ai_trc_title} hint={t.ai_trc_hint}>
        {!canTrace ? <Empty>{t.ai_forbidden}</Empty> : (
          <>
            <form className="grid grid-cols-1 gap-3 sm:grid-cols-[minmax(10rem,14rem)_1fr_auto]" onSubmit={(e) => void runLookup(e)}>
              <Field label={t.ai_trc_type}>
                <Select value={kind} onChange={(e) => { setKind(e.target.value as TraceKind); setResult(null); }}>
                  <option value="batch">{t.ai_trc_typeBatch}</option>
                  <option value="case">{t.ai_trc_typeCase}</option>
                  <option value="mfg">{t.ai_trc_typeMfg}</option>
                  <option value="receipt">{t.ai_trc_typeReceipt}</option>
                </Select>
              </Field>
              <Field label={kind === 'batch' ? t.ai_trc_batch : kind === 'case' ? t.ai_trc_case : kind === 'mfg' ? t.ai_trc_mfgLot : t.ai_trc_receiptId}>
                <TextInput required value={identifier} onChange={(e) => setIdentifier(e.target.value)} maxLength={100} placeholder={t.ai_trc_enterId} />
              </Field>
              <div className="flex items-end">
                <Button type="submit" className="w-full sm:w-auto" disabled={lookup.busy || identifier.trim() === ''}>{t.ai_trc_lookup}</Button>
              </div>
            </form>
            <div className="mt-2"><MutationFeedback mutation={lookup} /></div>
            {exportError ? <p role="alert" className="mt-2 break-words text-xs font-semibold text-[var(--err)]">{exportError}</p> : null}
            {result ? (
              <TraceResultView result={result} canExport={canExport} lang={lang} onExport={exportCsv} />
            ) : <p className="mt-3 text-sm st-mute">{t.ai_trc_enterId}</p>}
          </>
        )}
      </Section>

      <Section title={t.ai_rcl_title} hint={t.ai_rcl_hint}>
        {canRecallManage ? (
          <form className="mb-4 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3" onSubmit={(e) => void createRecall(e)}>
            <p className="mb-2 text-sm font-semibold">{t.ai_rcl_create}</p>
            <MutationFeedback mutation={createMutation} message={t.ai_saved} />
            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
              <Field label={t.ai_rcl_lot}>
                <Select required value={recallForm.lotId} onChange={(e) => setRecallForm((p) => ({ ...p, lotId: e.target.value }))}>
                  <option value="">{t.ai_select}</option>
                  {(lots.data?.items ?? []).map((l) => (
                    <option key={l.lotId} value={l.lotId}>{l.lotNumber} · {l.itemSku} · {l.status}</option>
                  ))}
                </Select>
              </Field>
              <Field label={t.ai_rcl_actionType}>
                <Select value={recallForm.actionType} onChange={(e) => setRecallForm((p) => ({ ...p, actionType: e.target.value }))}>
                  <option value="Recall">{t.ai_rcl_actionRecall}</option>
                  <option value="Withdrawal">{t.ai_rcl_actionWithdrawal}</option>
                </Select>
              </Field>
              <Field label={t.ai_rcl_severity}>
                <Select value={recallForm.severity} onChange={(e) => setRecallForm((p) => ({ ...p, severity: e.target.value }))}>
                  {['Low', 'Medium', 'High', 'Critical'].map((s) => <option key={s} value={s}>{severityLabel(t, s)}</option>)}
                </Select>
              </Field>
              <Field label={t.ai_rcl_sourceType}>
                <Select value={recallForm.sourceType} onChange={(e) => setRecallForm((p) => ({ ...p, sourceType: e.target.value }))}>
                  {['Manual', 'StorageDeviation'].map((s) => <option key={s} value={s}>{sourceLabel(t, s)}</option>)}
                </Select>
              </Field>
              <Field label={`${t.ai_rcl_sourceRef} (${t.ai_optional})`}>
                <TextInput value={recallForm.sourceReference} onChange={(e) => setRecallForm((p) => ({ ...p, sourceReference: e.target.value }))} maxLength={100} />
              </Field>
              <Field label={`${t.ai_rcl_requiredContainment} (${t.ai_optional})`}>
                <TextInput value={recallForm.requiredContainment} onChange={(e) => setRecallForm((p) => ({ ...p, requiredContainment: e.target.value }))} maxLength={500} />
              </Field>
              <div className="sm:col-span-2 lg:col-span-3">
                <Field label={t.ai_rcl_reason}>
                  <TextArea rows={2} required value={recallForm.reason} onChange={(e) => setRecallForm((p) => ({ ...p, reason: e.target.value }))} maxLength={1000} />
                </Field>
              </div>
              <CheckField label={t.ai_rcl_containImmediately} checked={recallForm.containImmediately}
                onChange={(v) => setRecallForm((p) => ({ ...p, containImmediately: v }))} />
            </div>
            <div className="mt-2 flex justify-end">
              <Button type="submit" disabled={createMutation.busy || !recallForm.lotId || recallForm.reason.trim().length < 3}>{t.ai_rcl_create}</Button>
            </div>
          </form>
        ) : null}
        {recalls.loading && !recalls.data ? <Skeleton lines={4} /> : null}
        {recalls.error ? <ErrorBox error={recalls.error} onRetry={recalls.refresh} /> : null}
        {recalls.data && recalls.data.items.length === 0 ? <Empty>{t.ai_rcl_noRecalls}</Empty> : null}
        <ul className="flex flex-col gap-2">
          {(recalls.data?.items ?? []).map((r) => (
            <li key={`${r.recallId}:${r.rowVersion ?? ''}`} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <button type="button" aria-expanded={selectedRecallId === r.recallId}
                  onClick={() => setSelectedRecallId(selectedRecallId === r.recallId ? null : r.recallId)}
                  className="min-h-[44px] min-w-0 grow text-start">
                  <span className="break-words text-sm font-semibold">
                    {r.reference} · <span className="font-mono" dir="ltr">{r.lotNumber}</span> · {r.itemSku} {r.itemName}
                  </span>
                  <span className="mt-1 block break-words text-xs st-mute">
                    {r.actionType} · {t.ai_rcl_severity}: {severityLabel(t, r.severity)} · {r.reason}
                  </span>
                  <span className="mt-1 block text-xs st-faint">{dateTimeText(r.initiatedAtUtc, lang)}{r.initiatedByName ? ` · ${r.initiatedByName}` : ''}</span>
                </button>
                <StatusPill code={r.status} />
              </div>
            </li>
          ))}
        </ul>
        {selectedRecall ? (
          <div className="mt-4 border-t border-[var(--border)] pt-4">
            <RecallDetail key={`${selectedRecall.recallId}:${selectedRecall.rowVersion ?? ''}`}
              orgId={orgId} row={selectedRecall} canManage={canRecallManage} canClose={canRecallClose}
              impact={impact} canTrace={canTrace}
              onChanged={() => { recalls.refresh(); impact.refresh(); lots.refresh(); }} />
          </div>
        ) : <p className="mt-2 text-sm st-mute">{t.ai_rcl_select}</p>}
      </Section>
    </div>
  );
}

function GapsNotes({ gaps, notes, noGapsText, notesText }: {
  gaps: string[]; notes: string[]; noGapsText: string; notesText: string;
}) {
  return (
    <div className="mt-2 flex flex-col gap-2">
      <div>
        <p className="text-xs font-semibold">{notesText}</p>
        {gaps.length === 0 ? <p className="text-xs st-mute">{noGapsText}</p> : (
          <ul className="list-disc space-y-1 ps-5 text-xs text-[var(--warn)]">{gaps.map((g, i) => <li key={i} className="break-words">{g}</li>)}</ul>
        )}
      </div>
      {notes.length > 0 ? (
        <ul className="list-disc space-y-1 ps-5 text-xs st-mute">{notes.map((n, i) => <li key={i} className="break-words">{n}</li>)}</ul>
      ) : null}
    </div>
  );
}

function CaseRows({ rows, title, evidenceLabel, confidenceLabel }: {
  rows: { caseId: string; caseNumber: string; caseStatus: string; confidence: string; evidence: string }[];
  title: string; evidenceLabel: string; confidenceLabel: string;
}) {
  if (rows.length === 0) return null;
  return (
    <div className="mt-3">
      <p className="mb-1 text-xs font-semibold">{title}</p>
      <ul className="flex flex-col gap-1 text-xs">
        {rows.map((c) => (
          <li key={`${c.caseId}:${c.confidence}`} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5">
            <span className="font-semibold">{c.caseNumber}</span> · {c.caseStatus} · {confidenceLabel}: {c.confidence}
            <span className="block break-words st-mute">{evidenceLabel}: {c.evidence}</span>
          </li>
        ))}
      </ul>
    </div>
  );
}

function MovementTable({ movements }: { movements: BatchTrace['movements'] }) {
  const { t, lang } = useLang();
  if (movements.length === 0) return <p className="mt-2 text-xs st-mute">{t.ai_none}</p>;
  return (
    <div className="mt-2">
      <ScopeTable label={t.ai_trc_movements}>
        <thead><tr>
          <th className={TH}>{t.ai_date}</th><th className={TH}>{t.ai_type}</th><th className={TH}>{t.ai_quantity}</th>
          <th className={TH}>{t.ai_location}</th><th className={TH}>{t.ai_trc_caseNumber}</th><th className={TH}>{t.ai_reference}</th><th className={TH}>{t.ai_reason}</th>
        </tr></thead>
        <tbody>
          {movements.map((m) => (
            <tr key={m.movementId}>
              <td className={TD}>{dateTimeText(m.createdAtUtc, lang)}</td>
              <td className={TD}>{movementLabel(t, m.type)}</td>
              <td className={`${TD} tnum`}>{qty(m.quantity, m.unit, lang)}</td>
              <td className={TD}>{m.locationName ?? '—'}</td>
              <td className={TD}>{m.caseNumber ?? '—'}</td>
              <td className={TD}>{m.reference ?? '—'}</td>
              <td className={TD}>{m.reason ?? '—'}</td>
            </tr>
          ))}
        </tbody>
      </ScopeTable>
    </div>
  );
}

function TraceResultView({ result, canExport, lang, onExport }: {
  result: TraceResult; canExport: boolean; lang: 'fa' | 'ar' | 'en' | 'de' | 'ru';
  onExport: (lotId: string) => Promise<void>;
}) {
  const { t } = useLang();
  if (result.kind === 'batch') {
    const d = result.data;
    return (
      <div className="mt-4 border-t border-[var(--border)] pt-3">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <p className="text-sm font-semibold">{t.ai_trc_batchResult} · <span className="font-mono" dir="ltr">{d.lot.lotNumber}</span></p>
          <div className="flex flex-wrap items-center gap-2">
            <StatusPill code={d.traceabilityStatus} />
            {canExport ? <Button type="button" onClick={() => void onExport(d.lot.lotId)}>{t.ai_trc_export}</Button> : null}
          </div>
        </div>
        {!canExport ? <p className="mt-1 text-xs st-mute">{t.ai_trc_csvNote}</p> : null}
        <p className="mt-1 text-xs st-mute">
          {d.lot.itemSku} · {d.lot.itemName} · {t.ai_rcl_onHand}: {qty(d.lot.onHand, d.lot.itemUnit, lang)} · {t.ai_lot_available}: {qty(d.lot.available, d.lot.itemUnit, lang)}
        </p>
        <GapsNotes gaps={d.gaps} notes={d.notes} noGapsText={t.ai_trc_noGaps} notesText={t.ai_trc_notes} />
        <CaseRows rows={d.cases} title={t.ai_trc_cases} evidenceLabel={t.ai_trc_evidence} confidenceLabel={t.ai_trc_confidence} />
        <p className="mt-3 text-xs font-semibold">{t.ai_trc_movements}</p>
        <MovementTable movements={d.movements} />
        {d.dispositions.length > 0 ? (
          <div className="mt-3">
            <p className="mb-1 text-xs font-semibold">{t.ai_trc_dispositions}</p>
            <ul className="flex flex-col gap-1 text-xs">
              {d.dispositions.map((x) => (
                <li key={x.transactionId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5">
                  {x.kind} · {qty(x.quantity, x.unit, lang)} · {x.reason}
                  {x.destinationLocationName ? ` · ${x.destinationLocationName}` : ''} · {dateTimeText(x.createdAtUtc, lang)}
                </li>
              ))}
            </ul>
          </div>
        ) : null}
      </div>
    );
  }
  if (result.kind === 'case') {
    const d = result.data;
    return (
      <div className="mt-4 border-t border-[var(--border)] pt-3">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <p className="text-sm font-semibold">{t.ai_trc_caseResult} · {d.caseNumber}</p>
          <StatusPill code={d.traceabilityStatus} />
        </div>
        <p className="mt-1 text-xs st-mute">{t.ai_status}: {d.caseStatus} · {t.ai_trc_case}: {d.caseId}</p>
        <GapsNotes gaps={d.gaps} notes={d.notes} noGapsText={t.ai_trc_noGaps} notesText={t.ai_trc_notes} />
        <div className="mt-3">
          <p className="mb-1 text-xs font-semibold">{t.ai_trc_materials}</p>
          {d.materials.length === 0 ? <p className="text-xs st-mute">{t.ai_none}</p> : (
            <ScopeTable label={t.ai_trc_materials}>
              <thead><tr>
                <th className={TH}>{t.ai_trc_item}</th><th className={TH}>{t.ai_trc_lot}</th>
                <th className={TH}>{t.ai_lot_manufacturerLot}</th><th className={TH}>{t.ai_lot_supplierLot}</th>
                <th className={TH}>{t.ai_quantity}</th><th className={TH}>{t.ai_trc_consumedQty}</th>
                <th className={TH}>{t.ai_trc_returnedQty}</th><th className={TH}>{t.ai_trc_wastedQty}</th>
                <th className={TH}>{t.ai_status}</th>
              </tr></thead>
              <tbody>
                {d.materials.map((m, i) => (
                  <tr key={`${m.itemId}:${m.lotId ?? 'legacy'}:${i}`}>
                    <td className={TD}><span className="font-mono" dir="ltr">{m.itemSku}</span><span className="block">{m.itemName}</span></td>
                    <td className={TD}><span className="font-mono" dir="ltr">{m.lotNumber ?? '—'}</span>{m.lotStatus ? <span className="block"><StatusPill code={m.lotStatus} /></span> : null}</td>
                    <td className={TD}><span className="font-mono" dir="ltr">{m.manufacturerLot ?? '—'}</span></td>
                    <td className={TD}><span className="font-mono" dir="ltr">{m.supplierLot ?? '—'}</span></td>
                    <td className={`${TD} tnum`}>{num(m.issuedQuantity, lang)}</td>
                    <td className={`${TD} tnum`}>{num(m.consumedQuantity, lang)}</td>
                    <td className={`${TD} tnum`}>{num(m.returnedQuantity, lang)}</td>
                    <td className={`${TD} tnum`}>{num(m.wastedQuantity, lang)}</td>
                    <td className={TD}>
                      <StatusPill code={m.traceabilityStatus} />
                      {m.legacyUntracked ? <span className="mt-1 block text-[var(--warn)]">{t.ai_trc_legacy}</span> : null}
                      {m.gaps.length > 0 ? <ul className="mt-1 list-disc ps-4 st-mute">{m.gaps.map((g, gi) => <li key={gi}>{g}</li>)}</ul> : null}
                    </td>
                  </tr>
                ))}
              </tbody>
            </ScopeTable>
          )}
        </div>
        <p className="mt-3 text-xs font-semibold">{t.ai_trc_movements}</p>
        <MovementTable movements={d.movements} />
        {d.dispatches.length > 0 ? (
          <div className="mt-3">
            <p className="mb-1 text-xs font-semibold">{t.ai_trc_dispatches}</p>
            <ul className="flex flex-col gap-1 text-xs">
              {d.dispatches.map((x) => (
                <li key={x.dispatchId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5">
                  {x.dispatchNumber} · {x.status} · {x.carrier ?? '—'} · {x.trackingNumber ?? '—'}
                </li>
              ))}
            </ul>
          </div>
        ) : null}
      </div>
    );
  }
  if (result.kind === 'mfg') {
    const d = result.data;
    return (
      <div className="mt-4 border-t border-[var(--border)] pt-3">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <p className="text-sm font-semibold">{t.ai_trc_mfgResult} · <span className="font-mono" dir="ltr">{d.manufacturerLot}</span></p>
          <StatusPill code={d.traceabilityStatus} />
        </div>
        <GapsNotes gaps={d.gaps} notes={d.notes} noGapsText={t.ai_trc_noGaps} notesText={t.ai_trc_notes} />
        <div className="mt-3">
          <p className="mb-1 text-xs font-semibold">{t.ai_trc_batches}</p>
          {d.lots.length === 0 ? <p className="text-xs st-mute">{t.ai_none}</p> : (
            <ul className="flex flex-col gap-1 text-xs">
              {d.lots.map((l) => (
                <li key={l.lotId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5">
                  <span><span className="font-mono font-semibold" dir="ltr">{l.lotNumber}</span> · {l.itemSku} {l.itemName}</span>
                  <span className="tnum st-mute">{qty(l.onHand, l.itemUnit, lang)} · {dateText(l.effectiveExpiryDate, lang)}</span>
                  <StatusPill code={l.status} />
                </li>
              ))}
            </ul>
          )}
        </div>
        <CaseRows rows={d.cases} title={t.ai_trc_cases} evidenceLabel={t.ai_trc_evidence} confidenceLabel={t.ai_trc_confidence} />
        {d.issues.length > 0 ? (
          <div className="mt-3">
            <p className="mb-1 text-xs font-semibold">{t.ai_trc_issues}</p>
            <ul className="flex flex-col gap-1 text-xs">
              {d.issues.map((x) => (
                <li key={x.issueId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5">
                  <span className="font-mono" dir="ltr">{x.lotNumber ?? '—'}</span> · {x.itemSku} · {x.caseNumber ?? '—'} · {qty(x.quantity, x.unit, lang)}
                </li>
              ))}
            </ul>
          </div>
        ) : null}
      </div>
    );
  }
  const d = result.data;
  return (
    <div className="mt-4 border-t border-[var(--border)] pt-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="text-sm font-semibold">{t.ai_trc_receiptResult} · <span className="font-mono" dir="ltr">{d.reference}</span></p>
        <StatusPill code={d.traceabilityStatus} />
      </div>
      <p className="mt-1 text-xs st-mute">{sourceLabel(t, d.sourceType)} · {d.status} · {d.sourceReference ?? '—'} · {d.supplierReference ?? '—'}</p>
      <GapsNotes gaps={d.gaps} notes={d.notes} noGapsText={t.ai_trc_noGaps} notesText={t.ai_trc_notes} />
      <div className="mt-3">
        <p className="mb-1 text-xs font-semibold">{t.ai_trc_batches}</p>
        {d.batches.length === 0 ? <p className="text-xs st-mute">{t.ai_none}</p> : (
          <ul className="flex flex-col gap-1 text-xs">
            {d.batches.map((b) => (
              <li key={b.lot.lotId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5">
                <span className="font-mono font-semibold" dir="ltr">{b.lot.lotNumber}</span> · {b.lot.itemSku} {b.lot.itemName} · {qty(b.lot.onHand, b.lot.itemUnit, lang)} · <StatusPill code={b.traceabilityStatus} />
              </li>
            ))}
          </ul>
        )}
      </div>
    </div>
  );
}

function RecallDetail({ orgId, row, canManage, canClose, impact, canTrace, onChanged }: {
  orgId: string; row: BatchRecall; canManage: boolean; canClose: boolean;
  impact: { data: RecallImpact | null; error: unknown; loading: boolean; refresh: () => void };
  canTrace: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [note, setNote] = useState('');
  const canContain = canManage && (row.status === 'Open' || row.status === 'Contained');
  const canReview = canManage && row.status === 'Contained';
  const canCloseNow = canClose && row.status === 'Reviewed';
  const noteOk = note.trim().length >= 3;

  async function act(path: string, requireNote: boolean) {
    if (mutation.busy || (requireNote && !noteOk)) return;
    const ok = await mutation.run(() => api(`/orgs/${orgId}/inventory-ops/recalls/${row.recallId}/${path}`, {
      method: 'POST', body: JSON.stringify({ note: textOrNull(note), expectedRowVersion: row.rowVersion ?? null }),
    }), onChanged);
    if (ok) setNote('');
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <div className="flex flex-wrap items-center gap-2">
        <span className="font-mono text-sm font-semibold" dir="ltr">{row.reference}</span>
        <span className="break-words text-sm">{row.lotNumber} · {row.itemSku} {row.itemName}</span>
        <StatusPill code={row.status} />
        <span className="text-xs st-mute">{severityLabel(t, row.severity)}</span>
      </div>
      <MutationFeedback mutation={mutation} message={t.ai_saved} />
      <div className="grid grid-cols-1 gap-1 text-xs st-mute sm:grid-cols-2">
        <span>{t.ai_rcl_actionType}: {row.actionType === 'Withdrawal' ? t.ai_rcl_actionWithdrawal : t.ai_rcl_actionRecall}</span>
        <span>{t.ai_rcl_sourceType}: {sourceLabel(t, row.sourceType)}{row.sourceReference ? ` · ${row.sourceReference}` : ''}</span>
        <span>{t.ai_rcl_reason}: {row.reason}</span>
        {row.requiredContainment ? <span>{t.ai_rcl_requiredContainment}: {row.requiredContainment}</span> : null}
        {row.linkedCapaActionId ? <span>CAPA: {row.linkedCapaActionId}</span> : null}
        {row.reviewedNote ? <span>{t.ai_rcl_review}: {row.reviewedNote}</span> : null}
        {row.closureNote ? <span>{t.ai_rcl_close}: {row.closureNote}</span> : null}
      </div>
      {row.actions.length > 0 ? (
        <div>
          <p className="mb-1 text-xs font-semibold">{t.ai_rcl_actions}</p>
          <ul className="flex flex-col gap-1 text-xs">
            {row.actions.map((a) => (
              <li key={a.actionId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5">
                {a.actionType} · {a.status} · {a.targetReference ?? '—'} · {dateTimeText(a.performedAtUtc, lang)}{a.performedByName ? ` · ${a.performedByName}` : ''}
              </li>
            ))}
          </ul>
        </div>
      ) : null}
      {canContain || canReview || canCloseNow ? (
        <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
          <Field label={`${t.ai_rcl_decisionNote}${canReview || canCloseNow ? '' : ` (${t.ai_optional})`}`}>
            <TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} />
          </Field>
          <div className="mt-2 flex flex-wrap gap-2">
            {canContain ? <Button type="button" disabled={mutation.busy} onClick={() => void act('contain', false)}>{t.ai_rcl_contain}</Button> : null}
            {canReview ? <Button type="button" disabled={mutation.busy || !noteOk} onClick={() => void act('review', true)}>{t.ai_rcl_review}</Button> : null}
            {canCloseNow ? <Button type="button" disabled={mutation.busy || !noteOk} onClick={() => void act('close', true)}>{t.ai_rcl_close}</Button> : null}
          </div>
        </div>
      ) : null}
      {canTrace ? (
        <div className="border-t border-[var(--border)] pt-3">
          <p className="text-sm font-semibold">{t.ai_rcl_impact}</p>
          {impact.loading && !impact.data ? <Skeleton lines={3} /> : null}
          {impact.error ? <ErrorBox error={impact.error} onRetry={impact.refresh} /> : null}
          {impact.data ? (
            <div className="mt-2 flex flex-col gap-2">
              <div className="grid grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-5">
                <Mini label={t.ai_rcl_onHand} value={qty(impact.data.onHand, impact.data.unit, lang)} />
                <Mini label={t.ai_rcl_reserved} value={qty(impact.data.reserved, impact.data.unit, lang)} />
                <Mini label={t.ai_rcl_quarantined} value={qty(impact.data.quarantined, impact.data.unit, lang)} />
                <Mini label={t.ai_rcl_available} value={qty(impact.data.available, impact.data.unit, lang)} />
                <Mini label={t.ai_rcl_issuedOutstanding} value={qty(impact.data.issuedOutstanding, impact.data.unit, lang)} />
                <Mini label={t.ai_rcl_consumed} value={qty(impact.data.consumed, impact.data.unit, lang)} />
                <Mini label={t.ai_rcl_returned} value={qty(impact.data.returned, impact.data.unit, lang)} />
                <Mini label={t.ai_rcl_wasted} value={qty(impact.data.wasted, impact.data.unit, lang)} />
                <Mini label={t.ai_rcl_disposed} value={qty(impact.data.disposed, impact.data.unit, lang)} />
                <Mini label={t.ai_rcl_activeReservations} value={num(impact.data.activeReservationIds.length, lang, 0)} />
              </div>
              {impact.data.stock.length > 0 ? (
                <ul className="flex flex-col gap-1 text-xs">
                  {impact.data.stock.map((s) => (
                    <li key={s.locationId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5">
                      {s.locationName} · {t.ai_rcl_onHand}: {num(s.quantity, lang)} · {t.ai_rcl_reserved}: {num(s.reserved, lang)} · {t.ai_rcl_available}: {num(s.available, lang)}
                    </li>
                  ))}
                </ul>
              ) : null}
              <CaseRows rows={impact.data.confirmedCases} title={t.ai_rcl_confirmed} evidenceLabel={t.ai_trc_evidence} confidenceLabel={t.ai_trc_confidence} />
              <CaseRows rows={impact.data.potentialCases} title={t.ai_rcl_potential} evidenceLabel={t.ai_trc_evidence} confidenceLabel={t.ai_trc_confidence} />
              {impact.data.issues.length > 0 ? (
                <div>
                  <p className="mb-1 text-xs font-semibold">{t.ai_trc_issues}</p>
                  <ul className="flex flex-col gap-1 text-xs">
                    {impact.data.issues.map((x) => (
                      <li key={x.issueId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5">
                        {x.caseNumber ?? x.caseId} · {t.ai_trc_issueQty}: {num(x.issuedQuantity, lang)} · {t.ai_trc_consumedQty}: {num(x.consumedQuantity, lang)} · {t.ai_trc_remainingQty}: {num(x.remainingQuantity, lang)} · {x.status}
                      </li>
                    ))}
                  </ul>
                </div>
              ) : null}
              {impact.data.unresolvedGaps.length > 0 ? (
                <div>
                  <p className="mb-1 text-xs font-semibold text-[var(--warn)]">{t.ai_rcl_unresolved}</p>
                  <ul className="list-disc space-y-1 ps-5 text-xs text-[var(--warn)]">
                    {impact.data.unresolvedGaps.map((g, i) => <li key={i} className="break-words">{g}</li>)}
                  </ul>
                </div>
              ) : null}
            </div>
          ) : null}
        </div>
      ) : <p className="text-xs st-mute">{t.ai_forbidden}</p>}
    </div>
  );
}

function Mini({ label, value }: { label: string; value: string }) {
  return (
    <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2">
      <div className="break-words text-xs st-mute">{label}</div>
      <div className="tnum mt-0.5 break-words text-sm font-bold">{value}</div>
    </div>
  );
}
