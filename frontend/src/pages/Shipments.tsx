// Shipments: manual dispatch lifecycle (G36). Every figure comes from the
// shipment endpoints; transitions refresh the list. Destructive/consequential
// steps explain their effect first (ConfirmDialog/ReasonDialog, never prompts).

import { useState } from 'react';
import type { FormEvent } from 'react';
import { ArrowUpRight, Check, MapPin } from 'lucide-react';
import { Link, useParams, useSearchParams } from 'react-router';
import { api } from '../api/client';
import { useLang } from '../i18n/lang';
import { formatCount, formatDateTime } from '../i18n/format';
import {
  BackArrow,
  Button,
  ConfirmDialog,
  Dialog,
  Empty,
  ErrorBox,
  Field,
  FwdArrow,
  Page,
  Pill,
  ReasonDialog,
  SecondaryButton,
  Section,
  Select,
  Skeleton,
  StatusText,
  TextInput,
  useMutation,
} from '../components/ui';
import { useApi } from '../components/useApi';

interface Shipment {
  shipmentId: string;
  shipmentNumber: string;
  caseId: string;
  caseNumber: string;
  clinicId: string;
  clinicName: string;
  status: string;
  method?: string | null;
  trackingRef?: string | null;
  addressSnapshot?: string | null;
  receiverName?: string | null;
  createdAtUtc: string;
}

const STATUSES = ['Draft', 'Ready', 'HandedOver', 'Delivered', 'Failed', 'Returned'];

// Delivery trail: the persisted status order is Draft → Ready → HandedOver →
// Delivered. Failed/Returned are terminal after handover, so they extend the
// trail instead of inventing earlier steps.
function ShipmentStepper({ status }: { status: string }) {
  const { t } = useLang();
  const steps = ['Draft', 'Ready', 'HandedOver', 'Delivered'];
  const terminal = status === 'Failed' || status === 'Returned' ? status : null;
  const current = terminal ? 2 : Math.max(0, steps.indexOf(status));
  const trail = terminal ? steps.slice(0, 3) : steps;
  return (
    <ol aria-label={t.status} className="flex flex-wrap items-center gap-y-1.5 text-[0.7rem]">
      {trail.map((s, i) => {
        const done = i < current || (i === current && (status === 'Delivered' || !!terminal));
        const here = i === current && !terminal;
        return (
          <li key={s} className="flex items-center">
            {i > 0 ? (
              <span
                aria-hidden
                className={`mx-1.5 h-px w-4 sm:w-6 ${i <= current ? 'bg-[var(--accent)]' : 'bg-[var(--border-strong)]'}`}
              />
            ) : null}
            <span
              aria-current={here ? 'step' : undefined}
              className={`inline-flex items-center gap-1.5 font-semibold ${
                here ? 'text-[var(--ink)]' : done ? 'text-[var(--ink-2)]' : 'st-faint'
              }`}
            >
              <span
                aria-hidden
                className={`grid size-4 shrink-0 place-items-center rounded-full border ${
                  done
                    ? 'border-[var(--accent)] bg-[var(--accent)] text-[var(--on-accent)]'
                    : here
                      ? 'border-[var(--accent)] bg-[var(--surface)] ring-2 ring-[var(--accent-soft)]'
                      : 'border-[var(--border-strong)] bg-[var(--surface)]'
                }`}
              >
                {done ? <Check className="size-2.5" strokeWidth={3} /> : here ? <span className="size-1.5 rounded-full bg-[var(--accent)]" /> : null}
              </span>
              <StatusText code={s} />
            </span>
          </li>
        );
      })}
      {terminal ? (
        <li className="flex items-center">
          <span aria-hidden className="mx-1.5 h-px w-4 bg-[var(--err)] sm:w-6" />
          <span className="inline-flex items-center gap-1.5 font-semibold text-[var(--err)]">
            <span aria-hidden className="grid size-4 shrink-0 place-items-center rounded-full border border-[var(--err)] bg-[var(--err-soft)]">
              <span className="size-1.5 rounded-full bg-[var(--err)]" />
            </span>
            <StatusText code={terminal} />
          </span>
        </li>
      ) : null}
    </ol>
  );
}

export function shipmentTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' | 'craft' {
  switch (status) {
    case 'Delivered': return 'ok';
    case 'Failed': return 'err';
    case 'Returned': return 'warn';
    case 'HandedOver': return 'craft';
    case 'Ready': return 'info';
    default: return 'mute';
  }
}

export function ShipmentsPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  const page = Math.max(1, Number(params.get('page') ?? 1) || 1);
  const status = params.get('status') ?? '';
  const q = params.get('q') ?? '';
  const [draft, setDraft] = useState(q);
  const mutation = useMutation();

  const query =
    `/orgs/${orgId}/shipments?page=${page}&pageSize=25` +
    (status ? `&status=${encodeURIComponent(status)}` : '') +
    (q ? `&q=${encodeURIComponent(q)}` : '');
  const list = useApi<{ items: Shipment[]; total: number }>(query);
  const total = list.data?.total ?? 0;
  const totalPages = Math.max(1, Math.ceil(total / 25));
  const atEnd = !list.data || list.data.items.length < 25 || page * 25 >= total;

  const [action, setAction] = useState<{ kind: string; shipment: Shipment } | null>(null);

  function gotoPage(next: number) {
    const nextParams = new URLSearchParams();
    if (status) nextParams.set('status', status);
    if (q) nextParams.set('q', q);
    if (next > 1) nextParams.set('page', String(next));
    setParams(nextParams);
  }

  function setStatus(next: string) {
    const nextParams = new URLSearchParams();
    if (next) nextParams.set('status', next);
    if (q) nextParams.set('q', q);
    setParams(nextParams);
  }

  function applySearch(event: FormEvent) {
    event.preventDefault();
    const nextParams = new URLSearchParams();
    if (status) nextParams.set('status', status);
    if (draft.trim()) nextParams.set('q', draft.trim());
    setParams(nextParams);
  }

  function runTransition(path: string, body?: unknown) {
    const id = action!.shipment.shipmentId;
    return mutation
      .run(() => api(`/shipments/${id}${path}`, { method: 'POST', body: body ? JSON.stringify(body) : undefined }), list.refresh)
      .then((ok) => {
        if (ok) setAction(null);
      });
  }

  const methodLabel = (m?: string | null) =>
    m === 'Pickup' ? t.methodPickup : m === 'HandDelivery' ? t.methodHandDelivery
      : m === 'CourierManual' ? t.methodCourierManual : '—';

  return (
    <Page title={t.shipments} eyebrow={t.navGroupProduction} description={t.shipmentsHint}>
      <div className="flex flex-col gap-4">
        {mutation.error ? <ErrorBox error={mutation.error} /> : null}
        <Section title={t.filters} hint={formatCount(total, lang)}>
          <div className="flex flex-col gap-3">
            <div className="-mx-1 flex gap-1.5 overflow-x-auto px-1 pb-0.5" role="group" aria-label={t.status}>
              {['', ...STATUSES].map((s) => {
                const active = status === s;
                return (
                  <button
                    key={s || 'all'}
                    type="button"
                    aria-pressed={active}
                    onClick={() => setStatus(s)}
                    className={`inline-flex min-h-[44px] shrink-0 items-center gap-1.5 rounded-[var(--r-pill)] border px-3 text-xs font-semibold transition-colors ${
                      active
                        ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                        : 'border-[var(--border)] bg-[var(--surface)] text-[var(--ink-2)] hover:border-[var(--accent)]'
                    }`}
                  >
                    {s ? <span aria-hidden className={`size-1.5 rounded-full ${active ? 'bg-[var(--accent)]' : 'bg-[var(--border-strong)]'}`} /> : null}
                    {s ? <StatusText code={s} /> : t.allStatuses}
                  </button>
                );
              })}
            </div>
            <form onSubmit={applySearch} className="flex flex-wrap items-end gap-2">
              <div className="min-w-[12rem] flex-1">
                <Field label={t.search}>
                  <TextInput value={draft} onChange={(e) => setDraft(e.target.value)} maxLength={100} type="search" placeholder={t.search} />
                </Field>
              </div>
              <Button type="submit">{t.apply}</Button>
            </form>
          </div>
        </Section>

        {list.loading ? (
          <Skeleton lines={4} />
        ) : list.error ? (
          <ErrorBox error={list.error} onRetry={list.refresh} />
        ) : !list.data || list.data.items.length === 0 ? (
          <Empty>{t.noShipments}</Empty>
        ) : (
          <>
            <ul className="flex flex-col gap-2.5">
              {list.data.items.map((s) => (
                <li
                  key={s.shipmentId}
                  className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 text-sm shadow-[var(--shadow-1)] transition-colors hover:border-[var(--border-strong)] sm:p-4"
                >
                  <div className="flex flex-wrap items-start justify-between gap-x-3 gap-y-2">
                    <div className="min-w-0">
                      <div className="flex flex-wrap items-center gap-x-2 gap-y-1">
                        <span className="tnum text-sm font-bold" dir="ltr">{s.shipmentNumber}</span>
                        <Link
                          to={`/org/${orgId}/cases/${s.caseId}`}
                          className="tnum inline-flex items-center gap-0.5 text-xs font-semibold text-[var(--accent-ink)] underline-offset-4 hover:underline dark:text-[var(--accent)]"
                        >
                          {s.caseNumber}
                          <ArrowUpRight aria-hidden className="size-3" />
                        </Link>
                      </div>
                      <p className="mt-0.5 truncate text-sm font-medium">{s.clinicName}</p>
                    </div>
                    <Pill tone={shipmentTone(s.status)}><StatusText code={s.status} /></Pill>
                  </div>

                  <div className="mt-3">
                    <ShipmentStepper status={s.status} />
                  </div>

                  <div className="mt-2.5 flex flex-wrap items-center gap-1.5">
                    <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-0.5 text-[0.7rem] font-medium st-mute">
                      {formatDateTime(s.createdAtUtc, lang)}
                    </span>
                    {s.method ? (
                      <span className="inline-flex items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-0.5 text-[0.7rem] font-medium st-mute">
                        {t.shipmentMethod}: <span className="font-semibold text-[var(--ink)]">{methodLabel(s.method)}</span>
                      </span>
                    ) : null}
                    {s.receiverName ? (
                      <span className="inline-flex items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-0.5 text-[0.7rem] font-medium st-mute">
                        {t.receiverName}: <span className="font-semibold text-[var(--ink)]">{s.receiverName}</span>
                      </span>
                    ) : null}
                    {s.trackingRef ? (
                      <span className="inline-flex min-w-0 max-w-full items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-0.5 text-[0.7rem] font-medium st-mute">
                        {t.trackingRef}: <span className="tnum min-w-0 break-all font-semibold text-[var(--ink)]" dir="ltr" title={s.trackingRef}>{s.trackingRef}</span>
                      </span>
                    ) : null}
                    {s.addressSnapshot ? (
                      <span className="inline-flex min-w-0 max-w-full items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-0.5 text-[0.7rem] font-medium st-mute">
                        <MapPin aria-hidden className="size-3 shrink-0" />
                        <span className="truncate" title={s.addressSnapshot}>{s.addressSnapshot}</span>
                      </span>
                    ) : null}
                  </div>

                  {s.status === 'Draft' || s.status === 'Ready' || s.status === 'HandedOver' || s.status === 'Failed' ? (
                    <div className="mt-3 flex flex-wrap items-center justify-end gap-1.5 border-t border-[var(--border)] pt-2.5">
                      {s.status === 'Draft' ? (
                        <SecondaryButton disabled={mutation.busy} onClick={() => setAction({ kind: 'ready', shipment: s })}>
                          {t.markReady}
                        </SecondaryButton>
                      ) : null}
                      {s.status === 'Ready' ? (
                        <SecondaryButton disabled={mutation.busy} onClick={() => setAction({ kind: 'handover', shipment: s })}>
                          {t.handOver}
                        </SecondaryButton>
                      ) : null}
                      {s.status === 'HandedOver' || s.status === 'Failed' ? (
                        <>
                          {s.status === 'HandedOver' ? (
                            <>
                              <SecondaryButton disabled={mutation.busy} onClick={() => setAction({ kind: 'deliver', shipment: s })}>
                                {t.markDelivered}
                              </SecondaryButton>
                              <SecondaryButton disabled={mutation.busy} onClick={() => setAction({ kind: 'fail', shipment: s })}>
                                {t.markFailed}
                              </SecondaryButton>
                            </>
                          ) : null}
                          <SecondaryButton disabled={mutation.busy} onClick={() => setAction({ kind: 'return', shipment: s })}>
                            {t.markReturned}
                          </SecondaryButton>
                        </>
                      ) : null}
                    </div>
                  ) : null}
                </li>
              ))}
            </ul>
            <div className="flex items-center justify-between gap-2">
              <button
                type="button"
                disabled={page <= 1}
                onClick={() => gotoPage(page - 1)}
                aria-label={t.prevPage}
                title={t.prevPage}
                className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border-strong)] px-3 text-sm disabled:opacity-50"
              >
                <BackArrow />
              </button>
              <span className="tnum text-xs st-mute">
                {formatCount(page, lang)} / {formatCount(totalPages, lang)}
              </span>
              <button
                type="button"
                disabled={atEnd}
                onClick={() => gotoPage(page + 1)}
                aria-label={t.nextPage}
                title={t.nextPage}
                className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border-strong)] px-3 text-sm disabled:opacity-50"
              >
                <FwdArrow />
              </button>
            </div>
          </>
        )}
      </div>

      {action?.kind === 'ready' ? (
        <ConfirmDialog
          title={t.markReady}
          body={<span className="tnum">{action.shipment.shipmentNumber} · {action.shipment.caseNumber}</span>}
          confirmLabel={t.markReady}
          cancelLabel={t.cancel}
          danger={false}
          busy={mutation.busy}
          onConfirm={() => void runTransition('/ready')}
          onCancel={() => setAction(null)}
        />
      ) : null}
      {action?.kind === 'handover' ? (
        <HandoverDialog
          shipmentNumber={action.shipment.shipmentNumber}
          busy={mutation.busy}
          onConfirm={(method, trackingRef) => void runTransition('/handover', { method, trackingRef: trackingRef || null })}
          onCancel={() => setAction(null)}
        />
      ) : null}
      {action?.kind === 'deliver' ? (
        <DeliverDialog
          shipmentNumber={action.shipment.shipmentNumber}
          busy={mutation.busy}
          onConfirm={(receiverName, proofNote) => void runTransition('/deliver', { receiverName, proofNote: proofNote || null })}
          onCancel={() => setAction(null)}
        />
      ) : null}
      {action?.kind === 'fail' ? (
        <FailReturnDialog
          title={t.markFailed}
          reasonLabel={t.failureReason}
          confirmLabel={t.markFailed}
          busy={mutation.busy}
          onConfirm={(reason) => void runTransition('/fail', { reason })}
          onCancel={() => setAction(null)}
        />
      ) : null}
      {action?.kind === 'return' ? (
        <FailReturnDialog
          title={t.markReturned}
          reasonLabel={t.returnReason}
          confirmLabel={t.markReturned}
          busy={mutation.busy}
          onConfirm={(reason) => void runTransition('/return', { reason })}
          onCancel={() => setAction(null)}
        />
      ) : null}
    </Page>
  );
}

export function HandoverDialog(props: {
  shipmentNumber: string;
  busy: boolean;
  onConfirm: (method: string, trackingRef: string) => void;
  onCancel: () => void;
}) {
  const { t } = useLang();
  const [method, setMethod] = useState('HandDelivery');
  const [trackingRef, setTrackingRef] = useState('');
  return (
    <Dialog title={t.handOver} onClose={props.onCancel}>
      <p className="tnum text-xs st-faint">{props.shipmentNumber}</p>
      <div className="mt-2 flex flex-col gap-2.5">
        <Field label={t.shipmentMethod}>
          <Select value={method} onChange={(e) => setMethod(e.target.value)}>
            <option value="Pickup">{t.methodPickup}</option>
            <option value="HandDelivery">{t.methodHandDelivery}</option>
            <option value="CourierManual">{t.methodCourierManual}</option>
          </Select>
        </Field>
        <Field label={t.trackingRef}>
          <TextInput value={trackingRef} onChange={(e) => setTrackingRef(e.target.value)} maxLength={100} dir="ltr" className="tnum" />
        </Field>
      </div>
      <div className="mt-4 flex flex-wrap justify-end gap-2">
        <SecondaryButton onClick={props.onCancel} disabled={props.busy}>
          {t.cancel}
        </SecondaryButton>
        <Button disabled={props.busy} onClick={() => props.onConfirm(method, trackingRef.trim())}>
          {t.handOver}
        </Button>
      </div>
    </Dialog>
  );
}

export function DeliverDialog(props: {
  shipmentNumber: string;
  busy: boolean;
  onConfirm: (receiverName: string, proofNote: string) => void;
  onCancel: () => void;
}) {
  const { t } = useLang();
  const [receiver, setReceiver] = useState('');
  const [note, setNote] = useState('');
  const valid = receiver.trim().length >= 2;
  return (
    <Dialog title={t.markDelivered} onClose={props.onCancel}>
      <p className="tnum text-xs st-faint">{props.shipmentNumber}</p>
      <div className="mt-2 flex flex-col gap-2.5">
        <Field label={t.receiverName}>
          <TextInput value={receiver} onChange={(e) => setReceiver(e.target.value)} maxLength={200} autoFocus />
        </Field>
        <Field label={t.proofNote}>
          <TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} />
        </Field>
      </div>
      {!valid ? (
        <p className="mt-1 text-xs st-faint" role="alert">{t.receiverNameHint}</p>
      ) : null}
      <div className="mt-4 flex flex-wrap justify-end gap-2">
        <SecondaryButton onClick={props.onCancel} disabled={props.busy}>
          {t.cancel}
        </SecondaryButton>
        <Button disabled={props.busy || !valid} onClick={() => props.onConfirm(receiver.trim(), note.trim())}>
          {t.markDelivered}
        </Button>
      </div>
    </Dialog>
  );
}

export function FailReturnDialog(props: {
  title: string;
  reasonLabel: string;
  confirmLabel: string;
  busy: boolean;
  onConfirm: (reason: string) => void;
  onCancel: () => void;
}) {
  const { t } = useLang();
  const [reason, setReason] = useState('');
  return (
    <ReasonDialog
      title={props.title}
      reasonLabel={props.reasonLabel}
      tooShortLabel={t.reasonTooShort}
      reason={reason}
      onReasonChange={setReason}
      confirmLabel={props.confirmLabel}
      cancelLabel={t.cancel}
      busy={props.busy}
      onConfirm={() => props.onConfirm(reason.trim())}
      onCancel={props.onCancel}
    />
  );
}
