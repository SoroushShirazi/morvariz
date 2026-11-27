// Feature 38: prescription history + clinic-side revision. History is the
// prescription's own durable record (submission/decision/revision events);
// revision creates a new immutable revision through the owning Case domain.

import { useState, type FormEvent } from 'react';
import { api } from '../api/client';
import { useLang } from '../i18n/lang';
import { formatCount, formatDateTime } from '../i18n/format';
import { Button, Empty, ErrorBox, Field, Pill, Section, Select, Skeleton, StatusText, TextInput } from '../components/ui';
import { DateInput } from '../components/DateInput';
import { useApi } from '../components/useApi';

interface PrescriptionEvent {
  action: string;
  occurredAtUtc: string;
  isMine: boolean;
}

interface PrescriptionRevision {
  revisionNumber: number;
  createdAtUtc: string;
  isMine: boolean;
  reason?: string | null;
}

interface PrescriptionHistory {
  caseId: string;
  caseNumber: string;
  status: string;
  submittedAtUtc?: string | null;
  decidedAtUtc?: string | null;
  events: PrescriptionEvent[];
  revisions: PrescriptionRevision[];
}

const EVENT_LABEL: Record<string, string> = {
  'case.created': 'pRxEvtCaseCreated',
  'case.submitted': 'pRxEvtSubmitted',
  'case.accepted': 'pRxEvtAccepted',
  'case.rejected': 'pRxEvtRejected',
  'case.revised': 'pRxEvtRevised',
  'case.intake-corrected': 'pRxEvtIntakeCorrected',
  'case.completed': 'pRxEvtCompleted',
  'case.cancelled': 'pRxEvtCancelled',
};

function statusTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (status === 'Accepted' || status === 'Completed') return 'ok';
  if (status === 'Rejected' || status === 'Cancelled') return 'err';
  if (status === 'Submitted') return 'info';
  if (status === 'Draft') return 'mute';
  return 'warn';
}

function eventTone(action: string): string {
  if (action === 'case.rejected' || action === 'case.cancelled') return 'bg-[var(--err)]';
  if (action === 'case.accepted' || action === 'case.completed') return 'bg-[var(--ok)]';
  if (action === 'case.revised' || action === 'case.intake-corrected') return 'bg-[var(--craft)]';
  return 'bg-[var(--accent)]';
}

export function PortalPrescriptionSection({ caseId, status, canWrite, onRevised }: {
  caseId: string; status: string; canWrite: boolean; onRevised: () => void;
}) {
  const { t, lang } = useLang();
  const history = useApi<PrescriptionHistory>(caseId ? `/portal/cases/${caseId}/prescription-history` : null);
  const [reason, setReason] = useState('');
  const [revNotes, setRevNotes] = useState('');
  const [revDueDate, setRevDueDate] = useState('');
  const [revPriority, setRevPriority] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [ok, setOk] = useState(false);
  const [reasonTouched, setReasonTouched] = useState(false);

  const revisable = (status === 'Submitted' || status === 'Accepted') && canWrite;
  const reasonInvalid = reason.trim().length < 3 && (reasonTouched || reason.trim().length > 0);

  async function submitRevision(e: FormEvent) {
    e.preventDefault();
    if (busy || reason.trim().length < 3) {
      setReasonTouched(true);
      return;
    }
    setBusy(true);
    setError(null);
    setOk(false);
    try {
      await api(`/portal/orders/${caseId}/revision`, {
        method: 'POST',
        body: JSON.stringify({
          reason: reason.trim(),
          notes: revNotes.trim() || null,
          dueDate: revDueDate || null,
          priority: revPriority || null,
        }),
      });
      setOk(true);
      setReason('');
      setRevNotes('');
      setRevDueDate('');
      setRevPriority('');
      setReasonTouched(false);
      history.refresh();
      onRevised();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="flex min-w-0 flex-col gap-4 pb-[max(0px,env(safe-area-inset-bottom))]">
      <Section
        title={t.pRxHistoryTitle}
        hint={t.pRxHistoryHint}
        action={<Pill tone={statusTone(status)}><StatusText code={status} /></Pill>}
      >
        {history.loading && !history.data ? (
          <Skeleton lines={2} />
        ) : !history.data ? (
          <ErrorBox error={history.error} onRetry={history.refresh} />
        ) : (
          <div className="flex min-w-0 flex-col gap-4">
            {history.error ? <div><ErrorBox error={history.error} onRetry={history.refresh} /></div> : null}
            <dl className="grid grid-cols-2 gap-x-3 gap-y-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
              <div className="min-w-0">
                <dt className="text-[10px] font-semibold uppercase tracking-wide st-faint">{t.pRxSubmittedAt}</dt>
                <dd className="tnum mt-0.5 text-xs font-semibold">
                  {history.data.submittedAtUtc ? formatDateTime(history.data.submittedAtUtc, lang) : '—'}
                </dd>
              </div>
              <div className="min-w-0">
                <dt className="text-[10px] font-semibold uppercase tracking-wide st-faint">{t.pRxDecidedAt}</dt>
                <dd className="tnum mt-0.5 text-xs font-semibold">
                  {history.data.decidedAtUtc ? formatDateTime(history.data.decidedAtUtc, lang) : '—'}
                </dd>
              </div>
            </dl>
            {history.data.events.length === 0 && history.data.revisions.length === 0 ? (
              <Empty>{t.pRxHistoryEmpty}</Empty>
            ) : (
              <>
                {history.data.events.length > 0 ? (
                  <ol className="border-s border-[var(--border)]">
                    {history.data.events.map((ev, i) => (
                      <li key={`${ev.action}-${i}`} className="relative ps-4 pb-3 last:pb-0">
                        <span
                          aria-hidden
                          className={`absolute -start-[4px] top-1.5 h-2 w-2 rounded-full ring-2 ring-[var(--surface)] ${eventTone(ev.action)}`}
                        />
                        <p className="break-words text-sm font-medium leading-snug">
                          {t[EVENT_LABEL[ev.action] as keyof typeof t] ?? ev.action}
                        </p>
                        <p className="tnum mt-0.5 text-[11px] st-faint">
                          {formatDateTime(ev.occurredAtUtc, lang)} · {ev.isMine ? t.pRxByYou : t.pRxByLab}
                        </p>
                      </li>
                    ))}
                  </ol>
                ) : null}
                {history.data.revisions.length > 0 ? (
                  <ul className="flex flex-col gap-2">
                    {history.data.revisions.map((r) => (
                      <li key={r.revisionNumber} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm shadow-[var(--shadow-1)]">
                        <div className="flex flex-wrap items-center justify-between gap-x-2 gap-y-0.5">
                          <span className="font-semibold">
                            {t.pRxRevisionRow.replace('{n}', formatCount(r.revisionNumber, lang))}
                          </span>
                          <span className="tnum text-[11px] st-faint">{formatDateTime(r.createdAtUtc, lang)}</span>
                        </div>
                        <p className="mt-1 whitespace-pre-wrap break-words text-xs" dir="auto">
                          {r.isMine ? (r.reason ?? '') : t.pRxReasonHidden}
                        </p>
                        <p className="mt-0.5 text-[11px] st-faint">{r.isMine ? t.pRxByYou : t.pRxByLab}</p>
                      </li>
                    ))}
                  </ul>
                ) : null}
              </>
            )}
          </div>
        )}
      </Section>
      <Section title={t.pRxRevisionTitle} hint={t.pRxRevisionHint}>
        {!revisable ? (
          <div className="flex items-start gap-2 rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] px-3 py-2.5">
            <span aria-hidden className="mt-0.5 text-sm st-faint">○</span>
            <p className="min-w-0 text-sm st-mute">{t.pRxRevisionLocked}</p>
          </div>
        ) : (
          <form onSubmit={submitRevision} className="flex w-full max-w-2xl flex-col gap-3" noValidate>
            {error ? <ErrorBox error={error} /> : null}
            {ok ? (
              <p role="status" className="flex items-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--ok)] bg-[var(--ok-soft)] px-3 py-2 text-sm st-ok">
                <span aria-hidden>✓</span>
                {t.pRxRevisionSuccess}
              </p>
            ) : null}
            <div>
              <Field label={t.pRxRevisionReason}>
                <TextInput
                  value={reason}
                  onChange={(e) => { setReason(e.target.value); setOk(false); }}
                  onBlur={() => setReasonTouched(true)}
                  placeholder={t.pRxRevisionReasonPh}
                  maxLength={500}
                  aria-invalid={reasonInvalid}
                  aria-describedby={reasonInvalid ? 'p-rx-reason-error' : undefined}
                />
              </Field>
              {reasonInvalid ? (
                <p id="p-rx-reason-error" role="alert" className="mt-1 text-xs st-warn">{t.reasonTooShort}</p>
              ) : null}
            </div>
            <Field label={t.pRxRevisionNotes}>
              <TextInput value={revNotes} onChange={(e) => setRevNotes(e.target.value)} maxLength={2000} placeholder={t.pRxRevisionNotes} />
            </Field>
            <div className="grid gap-3 sm:grid-cols-2">
              <Field label={t.pRxRevisionDueDate}>
                <DateInput  value={revDueDate} onChange={(e) => setRevDueDate(e.target.value)} className="tnum" dir="ltr" />
              </Field>
              <Field label={t.pRxRevisionPriority}>
                <Select value={revPriority} onChange={(e) => setRevPriority(e.target.value)}>
                  <option value="">—</option>
                  <option value="Normal">{t.normal}</option>
                  <option value="Rush">{t.rush}</option>
                </Select>
              </Field>
            </div>
            <div className="flex flex-wrap items-center gap-2 border-t border-[var(--border)] pt-3">
              <Button type="submit" disabled={busy || reason.trim().length < 3}>
                {t.pRxRevisionSubmit}
              </Button>
              <button
                type="button"
                onClick={history.refresh}
                className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm font-medium shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] hover:text-[var(--accent-ink)]"
              >
                {t.trkRefresh}
              </button>
            </div>
          </form>
        )}
      </Section>
    </div>
  );
}
