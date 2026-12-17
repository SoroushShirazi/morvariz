// Batch92: governance records — evidence dashboard plus scope, risks, changes,
// controls, incidents, privacy, reviews. Labels only; no compliance claims.

import { useEffect, useRef, useState } from 'react';
import type { FormEvent, ReactNode } from 'react';
import { useParams, useSearchParams } from 'react-router';
import { api } from '../api/client';
import { formatDateTime } from '../i18n/format';
import { useLang } from '../i18n/lang';
import type { Dict } from '../i18n/strings';
import {
  Button, Empty, ErrorBox, Field, Page, Pill, Section, Select,
  Skeleton, StatusText, TextInput, useMutation,
} from '../components/ui';
import { useApi } from '../components/useApi';

type Tab = 'evidence' | 'risks' | 'changes' | 'incidents' | 'privacy' | 'reviews';

const TABS = ['evidence', 'risks', 'changes', 'incidents', 'privacy', 'reviews'] as const;

const EVIDENCE_LABEL_KEYS: Record<string, keyof Dict> = {
  documents: 'gov_evDocuments',
  nonconformances: 'gov_evNonconformances',
  risks: 'gov_evRisks',
  changes: 'gov_evChanges',
  incidents: 'gov_evIncidents',
  suppliers: 'gov_evSuppliers',
  equipment: 'gov_evEquipment',
  training: 'gov_evTraining',
  reviews: 'gov_evReviews',
  datarequests: 'gov_evDataRequests',
};

function evidenceLabel(t: Dict, key: string, fallback: string): string {
  const dictKey = EVIDENCE_LABEL_KEYS[key];
  return dictKey ? (t[dictKey] as string) : fallback;
}

function recordTone(code: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (code === 'Completed' || code === 'Approved' || code === 'Resolved' || code === 'Closed' || code === 'Pass' || code === 'Valid') return 'ok';
  if (code === 'Failed' || code === 'Rejected' || code === 'Blocked' || code === 'Quarantined') return 'err';
  if (code === 'InProgress' || code === 'InRework' || code === 'ActionRequired' || code === 'UnderInvestigation' || code === 'AwaitingVerification' || code === 'Partial') return 'warn';
  if (code === 'Open' || code === 'Submitted' || code === 'Accepted' || code === 'Review') return 'info';
  return 'mute';
}

function isTab(value: string | null): value is Tab {
  return (TABS as readonly string[]).includes(value ?? '');
}

/** Sliding pill tabs: one travelling surface under equal-width labels, so the
 * active state reads as motion (RTL-aware: the indicator is positioned with a
 * logical inset). Keyboard contract matches the shared segmented control. */
function PillTabs<T extends string>({
  label,
  options,
  value,
  onChange,
}: {
  label: string;
  options: { value: T; label: string }[];
  value: T;
  onChange: (value: T) => void;
}) {
  const { dir } = useLang();
  const refs = useRef<(HTMLButtonElement | null)[]>([]);
  const at = Math.max(0, options.findIndex((o) => o.value === value));

  function focusAt(index: number) {
    const next = (index + options.length) % options.length;
    refs.current[next]?.focus();
    const option = options[next];
    if (option && option.value !== value) onChange(option.value);
  }

  function onKeyDown(event: React.KeyboardEvent) {
    const rtl = dir === 'rtl';
    if (event.key === 'ArrowRight') { event.preventDefault(); focusAt(at + (rtl ? -1 : 1)); }
    else if (event.key === 'ArrowLeft') { event.preventDefault(); focusAt(at + (rtl ? 1 : -1)); }
    else if (event.key === 'Home') { event.preventDefault(); focusAt(0); }
    else if (event.key === 'End') { event.preventDefault(); focusAt(options.length - 1); }
  }

  // p-1 = 0.25rem on each side; the indicator lives inside that inset.
  const track = `(100% - 0.5rem) / ${options.length}`;

  return (
    <div className="scroll-fade-x -mx-1 overflow-x-auto px-1 py-0.5">
      <div
        role="tablist"
        aria-label={label}
        onKeyDown={onKeyDown}
        className="relative flex min-w-[28rem] rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] p-1"
      >
        <span
          aria-hidden
          className="pointer-events-none absolute inset-y-1 rounded-[var(--r-pill)] bg-[var(--surface)] shadow-[var(--shadow-1)] ring-1 ring-[color-mix(in_srgb,var(--border-strong)_60%,transparent)] transition-[inset-inline-start] duration-[var(--dur-std)] ease-[var(--ease-out)] motion-reduce:transition-none"
          style={{ insetInlineStart: `calc(0.25rem + ${at} * (${track}))`, width: `calc(${track})` }}
        />
        {options.map((option, i) => (
          <button
            key={option.value}
            ref={(el) => { refs.current[i] = el; }}
            type="button"
            role="tab"
            aria-selected={value === option.value}
            tabIndex={value === option.value ? 0 : -1}
            title={option.label}
            onClick={() => { if (option.value !== value) onChange(option.value); }}
            className={`relative z-[1] inline-flex min-h-[44px] min-w-0 flex-1 items-center justify-center rounded-[var(--r-pill)] px-1.5 text-xs font-semibold transition-colors duration-[var(--dur-std)] ${
              value === option.value ? 'text-[var(--accent-ink)]' : 'text-[var(--ink-2)] hover:text-[var(--ink)]'
            }`}
          >
            <span className="truncate">{option.label}</span>
          </button>
        ))}
      </div>
    </div>
  );
}

/** Shared record presentation for the governance tabs: a crisp table on
 * desktop (sticky blurred header) and the same data as cards on mobile. */
function RecordList({
  columns,
  rows,
}: {
  columns: { label: string; align?: 'end' }[];
  rows: { key: string; cells: ReactNode[] }[];
}) {
  return (
    <>
      <ul className="flex flex-col gap-2 md:hidden">
        {rows.map((row) => {
          const trailing = row.cells.length > 1 ? row.cells[row.cells.length - 1] : null;
          const middle = row.cells.slice(1, row.cells.length - 1);
          return (
            <li
              key={row.key}
              className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)] transition-colors duration-[var(--dur-micro)] hover:border-[var(--border-strong)]"
            >
              <div className="flex items-start justify-between gap-2">
                <div className="min-w-0 break-words text-sm font-semibold leading-6">{row.cells[0]}</div>
                {trailing ? <div className="shrink-0">{trailing}</div> : null}
              </div>
              {middle.length > 0 ? (
                <dl className="mt-2 flex flex-col gap-1">
                  {middle.map((cell, i) => (
                    <div key={i} className="flex items-baseline justify-between gap-3 text-xs">
                      <dt className="shrink-0 st-faint">{columns[i + 1]?.label}</dt>
                      <dd className="min-w-0 break-words text-end st-mute">{cell}</dd>
                    </div>
                  ))}
                </dl>
              ) : null}
            </li>
          );
        })}
      </ul>
      <div tabIndex={0} className="table-scroll hidden md:block">
        <table className="w-full text-sm">
          <thead>
            <tr>
              {columns.map((column) => (
                <th
                  key={column.label}
                  scope="col"
                  className={`bg-[color-mix(in_srgb,var(--surface-tint)_84%,transparent)]! px-3 py-2.5 backdrop-blur-md ${
                    column.align === 'end' ? 'text-end' : 'text-start'
                  }`}
                >
                  {column.label}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {rows.map((row) => (
              <tr key={row.key} className="align-middle transition-colors duration-[var(--dur-micro)]">
                {row.cells.map((cell, i) => (
                  <td
                    key={i}
                    className={`px-3 py-2.5 ${columns[i]?.align === 'end' ? 'text-end' : 'text-start'}`}
                  >
                    {cell}
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  );
}

/** Minimal input chrome used by every create form in this page: the shared
 * TextInput plus an error ring applied only after the field was touched. */
const INVALID_INPUT =
  'border-[var(--err)]! focus:border-[var(--err)]! focus:ring-[var(--err-soft)]!';

function InvalidNote({ id, show, children }: { id: string; show: boolean; children: ReactNode }) {
  return show ? (
    <p id={id} role="alert" className="mt-1.5 flex items-center gap-1.5 text-xs st-err">
      <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-current" />
      {children}
    </p>
  ) : null;
}

export function RecordsPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  // Active tab lives in the URL so refresh/share/back-forward keep the view.
  const [params, setParams] = useSearchParams();
  const tab: Tab = isTab(params.get('tab')) ? (params.get('tab') as Tab) : 'evidence';
  function selectTab(next: Tab) {
    setParams((prev) => {
      const keep = Object.fromEntries(prev);
      if (next === 'evidence') delete keep.tab;
      else keep.tab = next;
      return keep;
    });
  }
  return (
    <Page title={t.gov_records} eyebrow={t.governance} description={t.gov_recordsHint}>
      <PillTabs
        label={t.gov_records}
        value={tab}
        onChange={selectTab}
        options={TABS.map((k) => ({
          value: k,
          label: t[`gov_${k}` as keyof typeof t] as string,
        }))}
      />
      <div role="tabpanel" id="records-panel" aria-label={t.gov_records} className="mt-3 min-w-0">
      {tab === 'evidence' ? <EvidenceTab orgId={orgId ?? ''} /> : null}
      {tab === 'risks' ? <RisksTab orgId={orgId ?? ''} /> : null}
      {tab === 'changes' ? <ChangesTab orgId={orgId ?? ''} /> : null}
      {tab === 'incidents' ? <IncidentsTab orgId={orgId ?? ''} /> : null}
      {tab === 'privacy' ? <PrivacyTab orgId={orgId ?? ''} /> : null}
      {tab === 'reviews' ? <ReviewsTab orgId={orgId ?? ''} /> : null}
      </div>
    </Page>
  );
}

function EvidenceTab({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const ev = useApi<{ key: string; label: string; openCount: number; totalCount: number; state: string }[]>(`/orgs/${orgId}/governance/evidence`);
  const scope = useApi<{ operatingJurisdictions: string; destinationJurisdictions: string | null; manufacturingLocation: string | null; legalManufacturerStatus: string; legalManufacturerNote: string | null }>(`/orgs/${orgId}/governance/scope`);
  const mutation = useMutation();
  const [jurisdictions, setJurisdictions] = useState('');
  const [touched, setTouched] = useState(false);
  const [prefilled, setPrefilled] = useState(false);
  useEffect(() => {
    if (!prefilled && scope.data) {
      setJurisdictions(scope.data.operatingJurisdictions ?? '');
      setPrefilled(true);
    }
  }, [scope.data, prefilled]);
  const valid = jurisdictions.trim().length >= 2;
  const showError = touched && !valid;

  async function declare(event: FormEvent) {
    event.preventDefault();
    setTouched(true);
    if (!valid || mutation.busy) return;
    setTouched(false);
    await mutation.run(() =>
      api(`/orgs/${orgId}/governance/scope`, {
        method: 'POST',
        body: JSON.stringify({
          operatingJurisdictions: jurisdictions.trim(),
          destinationJurisdictions: scope.data?.destinationJurisdictions ?? null,
          manufacturingLocation: scope.data?.manufacturingLocation ?? null,
          legalManufacturerStatus: scope.data?.legalManufacturerStatus || 'Unassessed',
          legalManufacturerNote: scope.data?.legalManufacturerNote ?? null,
        }),
      }).then(() => scope.refresh()), ev.refresh);
  }

  return (
    <Section title={t.gov_evidence} hint={t.gov_evidenceHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <div className="mb-3">
      {ev.loading ? <Skeleton lines={3} /> : ev.error ? <ErrorBox error={ev.error} onRetry={ev.refresh} /> : !ev.data || ev.data.length === 0 ? <Empty /> : (
        <RecordList
          columns={[{ label: t.gov_evidence }, { label: t.total, align: 'end' }, { label: t.status, align: 'end' }]}
          rows={ev.data.map((s) => ({
            key: s.key,
            cells: [
              <span key="label" className="min-w-0 break-words font-medium leading-6">{evidenceLabel(t, s.key, s.label)}</span>,
              <span key="count" className="tnum whitespace-nowrap text-xs st-mute">
                {s.openCount}<span className="st-faint"> / {s.totalCount}</span>
              </span>,
              <Pill key="state" tone={recordTone(s.state)}><StatusText code={s.state} /></Pill>,
            ],
          }))}
        />
      )}
      </div>
      <form
        onSubmit={declare}
        noValidate
        className="flex max-w-lg flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:flex-row sm:items-start"
      >
        <div className="min-w-0 flex-1">
          <Field label={t.gov_jurisdictions}>
            <TextInput
              value={jurisdictions}
              onChange={(e) => setJurisdictions(e.target.value)}
              onBlur={() => setTouched(true)}
              maxLength={500}
              className={showError ? INVALID_INPUT : undefined}
              aria-invalid={showError ? true : undefined}
              aria-describedby={showError ? 'records-evidence-hint' : undefined}
            />
          </Field>
          <InvalidNote id="records-evidence-hint" show={showError}>{t.errValidation}</InvalidNote>
        </div>
        <Button type="submit" disabled={mutation.busy || !valid}>{t.save}</Button>
      </form>
    </Section>
  );
}

function RisksTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const list = useApi<{ riskId: string; identifier: string; title: string; status: string; owner: string | null; updatedAtUtc: string }[]>(`/orgs/${orgId}/governance/risks`);
  const mutation = useMutation();
  const [identifier, setIdentifier] = useState('');
  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [touched, setTouched] = useState(false);
  const valid = identifier.trim().length >= 2 && title.trim().length >= 3 && description.trim().length >= 10;
  const showError = touched && !valid;

  async function create(event: FormEvent) {
    event.preventDefault();
    setTouched(true);
    if (!valid || mutation.busy) return;
    setTouched(false);
    await mutation.run(() =>
      api(`/orgs/${orgId}/governance/risks`, {
        method: 'POST',
        body: JSON.stringify({ identifier: identifier.trim(), title: title.trim(), description, category: 'Operational' }),
      }).then(() => {
        setIdentifier('');
        setTitle('');
        setDescription('');
      }), list.refresh);
  }

  return (
    <Section title={t.gov_risks} hint={t.gov_risksHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <div className="mb-3">
      {list.loading ? <Skeleton lines={2} /> : list.error ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty>{t.gov_noRisks}</Empty> : (
        <RecordList
          columns={[{ label: t.gov_identifier }, { label: t.gov_riskTitle }, { label: t.ticketOwner }, { label: t.dwUpdated }, { label: t.status, align: 'end' }]}
          rows={list.data.map((r) => ({
            key: r.riskId,
            cells: [
              <span key="id" className="tnum break-all font-semibold" dir="ltr">{r.identifier}</span>,
              <span key="title" className="min-w-0 break-words leading-6 st-mute">{r.title}</span>,
              <span key="owner" className="min-w-0 break-words text-xs st-mute">{r.owner ?? t.unassigned}</span>,
              <span key="updated" className="tnum whitespace-nowrap text-xs st-mute">{formatDateTime(r.updatedAtUtc, lang)}</span>,
              <Pill key="status" tone={recordTone(r.status)}><StatusText code={r.status} /></Pill>,
            ],
          }))}
        />
      )}
      </div>
      <form onSubmit={create} noValidate className="grid max-w-2xl gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-3">
        <Field label={t.gov_identifier}>
          <TextInput
            value={identifier}
            onChange={(e) => setIdentifier(e.target.value)}
            onBlur={() => setTouched(true)}
            maxLength={64}
            dir="ltr"
            className={`tnum ${touched && !identifier.trim() ? INVALID_INPUT : ''}`}
            required
            aria-invalid={touched && !identifier.trim() ? true : undefined}
          />
        </Field>
        <Field label={t.gov_riskTitle}>
          <TextInput
            value={title}
            onChange={(e) => setTitle(e.target.value)}
            onBlur={() => setTouched(true)}
            maxLength={200}
            className={touched && !title.trim() ? INVALID_INPUT : undefined}
            required
            aria-invalid={touched && !title.trim() ? true : undefined}
          />
        </Field>
        <Field label={t.reason}>
          <TextInput value={description} onChange={(e) => setDescription(e.target.value)} onBlur={() => setTouched(true)} maxLength={2000} className={touched && description.trim().length < 10 ? INVALID_INPUT : undefined} required aria-invalid={touched && description.trim().length < 10 ? true : undefined} />
        </Field>
        <div className="sm:col-span-3">
          <Button type="submit" disabled={mutation.busy || !valid}>{t.create}</Button>
          <InvalidNote id="records-risks-hint" show={showError}>{t.errValidation}</InvalidNote>
        </div>
      </form>
    </Section>
  );
}

function ChangesTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const list = useApi<{ changeId: string; identifier: string; status: string; updatedAtUtc: string }[]>(`/orgs/${orgId}/governance/changes`);
  const mutation = useMutation();
  const [identifier, setIdentifier] = useState('');
  const [description, setDescription] = useState('');
  const [touched, setTouched] = useState(false);
  const valid = identifier.trim().length >= 2 && description.trim().length >= 10;
  const showError = touched && !valid;

  async function create(event: FormEvent) {
    event.preventDefault();
    setTouched(true);
    if (!valid || mutation.busy) return;
    setTouched(false);
    await mutation.run(() =>
      api(`/orgs/${orgId}/governance/changes`, {
        method: 'POST',
        body: JSON.stringify({ identifier: identifier.trim(), category: 'Operational', description: description.trim(), reason: description.trim() }),
      }).then(() => {
        setIdentifier('');
        setDescription('');
      }), list.refresh);
  }

  return (
    <Section title={t.gov_changes} hint={t.gov_changesHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <div className="mb-3">
      {list.loading ? <Skeleton lines={2} /> : list.error ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty>{t.gov_noChanges}</Empty> : (
        <RecordList
          columns={[{ label: t.gov_identifier }, { label: t.dwUpdated }, { label: t.status, align: 'end' }]}
          rows={list.data.map((c) => ({
            key: c.changeId,
            cells: [
              <span key="id" className="tnum break-all font-semibold" dir="ltr">{c.identifier}</span>,
              <span key="updated" className="tnum whitespace-nowrap text-xs st-mute">{formatDateTime(c.updatedAtUtc, lang)}</span>,
              <Pill key="status" tone={recordTone(c.status)}><StatusText code={c.status} /></Pill>,
            ],
          }))}
        />
      )}
      </div>
      <form onSubmit={create} noValidate className="grid max-w-2xl gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-2">
        <Field label={t.gov_identifier}>
          <TextInput
            value={identifier}
            onChange={(e) => setIdentifier(e.target.value)}
            onBlur={() => setTouched(true)}
            maxLength={64}
            dir="ltr"
            className={`tnum ${touched && identifier.trim().length < 2 ? INVALID_INPUT : ''}`}
            required
            aria-invalid={touched && identifier.trim().length < 2 ? true : undefined}
          />
        </Field>
        <Field label={t.reason}>
          <TextInput
            value={description}
            onChange={(e) => setDescription(e.target.value)}
            onBlur={() => setTouched(true)}
            maxLength={2000}
            className={touched && description.trim().length < 10 ? INVALID_INPUT : undefined}
            required
            aria-invalid={touched && description.trim().length < 10 ? true : undefined}
          />
        </Field>
        <div className="sm:col-span-2">
          <Button type="submit" disabled={mutation.busy || !valid}>{t.create}</Button>
          <InvalidNote id="records-changes-hint" show={showError}>{t.errValidation}</InvalidNote>
        </div>
      </form>
      <p className="tnum mt-1 text-xs st-faint">{t.gov_changeNote}</p>
    </Section>
  );
}

function IncidentsTab({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const list = useApi<{ incidentId: string; reference: string; category: string; status: string }[]>(`/orgs/${orgId}/governance/incidents`);
  const mutation = useMutation();
  const [reference, setReference] = useState('');
  const [category, setCategory] = useState('');
  const [touched, setTouched] = useState(false);
  const categories = [
    { value: 'InformationSecurity', label: t.navSecurity },
    { value: 'Privacy', label: t.gov_privacy },
    { value: 'Production', label: t.production },
    { value: 'Equipment', label: t.equipment },
    { value: 'Other', label: t.tm_Other },
  ];
  const categoryLabel = (value: string) => categories.find((c) => c.value === value)?.label ?? value;
  const referenceInvalid = touched && reference.trim().length < 2;
  const categoryInvalid = touched && !category;
  const valid = reference.trim().length >= 2 && category.length > 0;
  const showError = touched && !valid;

  async function report(event: FormEvent) {
    event.preventDefault();
    setTouched(true);
    if (!valid || mutation.busy) return;
    setTouched(false);
    await mutation.run(() =>
      api(`/orgs/${orgId}/governance/incidents`, {
        method: 'POST',
        body: JSON.stringify({ reference: reference.trim(), category }),
      }).then(() => {
        setReference('');
        setCategory('');
      }), list.refresh);
  }

  return (
    <Section title={t.gov_incidents} hint={t.gov_incidentsHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <div className="mb-3">
      {list.loading ? <Skeleton lines={2} /> : list.error ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty>{t.gov_noIncidents}</Empty> : (
        <RecordList
          columns={[{ label: t.gov_identifier }, { label: t.category }, { label: t.status, align: 'end' }]}
          rows={list.data.map((i) => ({
            key: i.incidentId,
            cells: [
              <span key="ref" className="tnum break-all font-semibold" dir="ltr">{i.reference}</span>,
              <span key="category" className="min-w-0 break-words leading-6 st-mute">{categoryLabel(i.category)}</span>,
              <Pill key="status" tone={recordTone(i.status)}><StatusText code={i.status} /></Pill>,
            ],
          }))}
        />
      )}
      </div>
      <form onSubmit={report} noValidate className="grid max-w-2xl gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-2">
        <div className="min-w-0">
          <Field label={t.gov_identifier}>
            <TextInput
              value={reference}
              onChange={(e) => setReference(e.target.value)}
              onBlur={() => setTouched(true)}
              maxLength={64}
              dir="ltr"
              className={`tnum ${referenceInvalid ? INVALID_INPUT : ''}`}
              required
              aria-invalid={referenceInvalid ? true : undefined}
              aria-describedby={showError ? 'records-incident-hint' : undefined}
            />
          </Field>
          <InvalidNote id="records-incident-hint" show={showError}>{t.errValidation}</InvalidNote>
        </div>
        <Field label={t.category}>
          <Select
            value={category}
            onChange={(e) => setCategory(e.target.value)}
            onBlur={() => setTouched(true)}
            className={categoryInvalid ? INVALID_INPUT : undefined}
            required
            aria-invalid={categoryInvalid ? true : undefined}
          >
            <option value="" disabled>{t.category}</option>
            {categories.map((c) => <option key={c.value} value={c.value}>{c.label}</option>)}
          </Select>
        </Field>
        <div className="sm:col-span-2">
          <Button type="submit" disabled={mutation.busy || !valid}>{t.create}</Button>
        </div>
      </form>
    </Section>
  );
}

function PrivacyTab({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const inv = useApi<{ itemId: string; category: string; purpose: string; sensitive: boolean }[]>(`/orgs/${orgId}/governance/privacy`);
  const mutation = useMutation();
  const [category, setCategory] = useState('');
  const [source, setSource] = useState('');
  const [purpose, setPurpose] = useState('');
  const [scope, setScope] = useState('');
  const [recipients, setRecipients] = useState('');
  const [location, setLocation] = useState('');
  const [sensitive, setSensitive] = useState(false);
  const [touched, setTouched] = useState(false);
  const valid = category.trim().length >= 2 && source.trim().length >= 2 && purpose.trim().length >= 3
    && scope.trim().length >= 2 && recipients.trim().length >= 2 && location.trim().length >= 2;
  const showError = touched && !valid;
  const invalid = (value: string, min: number) => (touched && value.trim().length < min ? INVALID_INPUT : undefined);

  async function record(event: FormEvent) {
    event.preventDefault();
    setTouched(true);
    if (!valid || mutation.busy) return;
    setTouched(false);
    await mutation.run(() =>
      api(`/orgs/${orgId}/governance/privacy`, {
        method: 'POST',
        body: JSON.stringify({
          category: category.trim(),
          source: source.trim(),
          purpose: purpose.trim(),
          scope: scope.trim(),
          recipients: recipients.trim(),
          location: location.trim(),
          sensitive,
        }),
      }).then(() => {
        setCategory('');
        setSource('');
        setPurpose('');
        setScope('');
        setRecipients('');
        setLocation('');
        setSensitive(false);
      }), inv.refresh);
  }

  return (
    <Section title={t.gov_privacy} hint={t.gov_privacyHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <div className="mb-3">
      {inv.loading ? <Skeleton lines={2} /> : inv.error ? <ErrorBox error={inv.error} onRetry={inv.refresh} /> : !inv.data || inv.data.length === 0 ? <Empty /> : (
        <RecordList
          columns={[{ label: t.category }, { label: t.reason }, { label: t.gov_sensitive, align: 'end' }]}
          rows={inv.data.map((p) => ({
            key: p.itemId,
            cells: [
              <span key="category" className="min-w-0 break-words font-semibold leading-6">{p.category}</span>,
              <span key="purpose" className="min-w-0 break-words leading-6 st-mute">{p.purpose}</span>,
              p.sensitive
                ? <Pill key="sensitive" tone="warn">{t.gov_sensitive}</Pill>
                : <span key="sensitive" aria-hidden className="text-xs st-faint">—</span>,
            ],
          }))}
        />
      )}
      </div>
      <form onSubmit={record} noValidate className="grid max-w-2xl gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-2">
        <div className="min-w-0">
          <Field label={t.gov_identifier}>
            <TextInput
              value={category}
              onChange={(e) => setCategory(e.target.value)}
              onBlur={() => setTouched(true)}
              maxLength={100}
              className={invalid(category, 2)}
              required
              aria-invalid={touched && category.trim().length < 2 ? true : undefined}
              aria-describedby={showError ? 'records-privacy-hint' : undefined}
            />
          </Field>
          <InvalidNote id="records-privacy-hint" show={showError}>{t.errValidation}</InvalidNote>
        </div>
        <Field label={t.docColSource}>
          <TextInput
            value={source}
            onChange={(e) => setSource(e.target.value)}
            onBlur={() => setTouched(true)}
            maxLength={200}
            className={invalid(source, 2)}
            required
            aria-invalid={touched && source.trim().length < 2 ? true : undefined}
          />
        </Field>
        <Field label={t.reason}>
          <TextInput
            value={purpose}
            onChange={(e) => setPurpose(e.target.value)}
            onBlur={() => setTouched(true)}
            maxLength={500}
            className={invalid(purpose, 3)}
            required
            aria-invalid={touched && purpose.trim().length < 3 ? true : undefined}
          />
        </Field>
        <Field label={t.autoRecipient}>
          <TextInput
            value={recipients}
            onChange={(e) => setRecipients(e.target.value)}
            onBlur={() => setTouched(true)}
            maxLength={500}
            className={invalid(recipients, 2)}
            required
            aria-invalid={touched && recipients.trim().length < 2 ? true : undefined}
          />
        </Field>
        <Field label={t.sa_scope}>
          <TextInput
            value={scope}
            onChange={(e) => setScope(e.target.value)}
            onBlur={() => setTouched(true)}
            maxLength={200}
            className={invalid(scope, 2)}
            required
            aria-invalid={touched && scope.trim().length < 2 ? true : undefined}
          />
        </Field>
        <Field label={t.location}>
          <TextInput
            value={location}
            onChange={(e) => setLocation(e.target.value)}
            onBlur={() => setTouched(true)}
            maxLength={300}
            className={invalid(location, 2)}
            required
            aria-invalid={touched && location.trim().length < 2 ? true : undefined}
          />
        </Field>
        <label className="flex min-h-[44px] items-center gap-2 text-sm sm:col-span-2">
          <input
            type="checkbox"
            checked={sensitive}
            onChange={(e) => setSensitive(e.target.checked)}
            className="h-4 w-4 accent-[var(--accent)]"
          />
          {t.gov_sensitive}
        </label>
        <div className="sm:col-span-2">
          <Button type="submit" disabled={mutation.busy || !valid}>{t.create}</Button>
        </div>
      </form>
    </Section>
  );
}

function ReviewsTab({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const list = useApi<{ reviewId: string; scope: string; status: string }[]>(`/orgs/${orgId}/governance/reviews`);
  return (
    <Section title={t.gov_reviews} hint={t.gov_reviewsHint}>
      <div className="mb-3">
      {list.loading ? <Skeleton lines={2} /> : list.error ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty /> : (
        <RecordList
          columns={[{ label: t.gov_reviews }, { label: t.status, align: 'end' }]}
          rows={list.data.map((r) => ({
            key: r.reviewId,
            cells: [
              <span key="scope" className="min-w-0 break-words font-semibold leading-6">{r.scope}</span>,
              <Pill key="status" tone={recordTone(r.status)}><StatusText code={r.status} /></Pill>,
            ],
          }))}
        />
      )}
      </div>
    </Section>
  );
}
