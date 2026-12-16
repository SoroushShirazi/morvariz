// Batch85: knowledge center — manufacturer/product directory, controlled
// technical documents with revision history, verification queue, federated
// search, and a contextual linked-documents panel reused by inventory and
// equipment detail views. All authorization is server-side; failures render
// as ordinary error boxes (blind 404s preserved).

import { useState } from 'react';
import type { FormEvent, ReactNode } from 'react';
import { useParams, useSearchParams } from 'react-router';
import {
  BookOpen, ChevronRight, FileText, Factory, ListChecks, Lock, Package,
  ScrollText, Search, ShieldCheck, ShieldQuestion, ShieldX,
} from 'lucide-react';
import { api } from '../api/client';
import { tmLabel, tx, useLang } from '../i18n/lang';
import { formatCount, formatDateTime } from '../i18n/format';
import {
  Empty, ErrorBox, Field, Page, Pill, Section, Select,
  Skeleton, StatusText, TextInput, useMutation,
} from '../components/ui';
import { Button } from '@/components/ui/button';
import { useApi } from '../components/useApi';

interface Manufacturer {
  manufacturerId: string;
  name: string;
  tradingName?: string | null;
  country?: string | null;
  website?: string | null;
  supportChannel?: string | null;
  externalId?: string | null;
  isActive: boolean;
  createdAtUtc: string;
}

interface KnowledgeProduct {
  productId: string;
  manufacturerId: string;
  manufacturerName: string;
  name: string;
  family?: string | null;
  productCode?: string | null;
  catalogNumber?: string | null;
  category: string;
  description?: string | null;
  declaredForm?: string | null;
  declaredDimensions?: string | null;
  internalItemId?: string | null;
  isActive: boolean;
  createdAtUtc: string;
}

interface TechDocRow {
  docId: string;
  title: string;
  type: string;
  access: string;
  status: string;
  currentRevisionId?: string | null;
  currentRevisionNumber?: number | null;
  currentVerification?: string | null;
  supersedesDocId?: string | null;
  createdAtUtc: string;
}

interface TechDocRevision {
  revisionId: string;
  revisionNumber: number;
  title: string;
  assetId?: string | null;
  assetFileName?: string | null;
  assetSha256?: string | null;
  externalUrl?: string | null;
  sourceType: string;
  sourceUrl?: string | null;
  publicationDate?: string | null;
  language?: string | null;
  verification: string;
  verifiedAtUtc?: string | null;
  licenseNote?: string | null;
  reason?: string | null;
  createdAtUtc: string;
}

interface TechDocStep { stepId: string; position: number; text: string; }

interface TechDocLink {
  linkId: string;
  docId: string;
  targetKind: string;
  targetId: string;
  targetLabel: string;
  createdAtUtc: string;
}

interface TechDocFull {
  doc: TechDocRow;
  revisions: TechDocRevision[];
  currentSteps: TechDocStep[];
  links: TechDocLink[];
}

const DOC_TYPES = ['DataSheet', 'InstructionsForUse', 'SafetyDataSheet', 'Catalog', 'EquipmentManual', 'MaintenanceInstruction', 'CalibrationCertificate', 'HandlingInstruction', 'IntegrationGuide', 'Procedure', 'InspectionProcedure', 'Training', 'QualityTemplate', 'Other'];
const LINK_KINDS = ['InventoryItem', 'Equipment', 'CatalogItem', 'ProcedureDoc'];

/* ---------------- shared surface primitives (page-local) ---------------- */

type ChipTone = 'mute' | 'ok' | 'warn' | 'err' | 'accent' | 'info';

const CHIP_TONE: Record<ChipTone, string> = {
  mute: 'border-[var(--border)] bg-[var(--surface)] text-[var(--ink-2)]',
  ok: 'border-transparent bg-[var(--ok-soft)] text-[var(--ok)]',
  warn: 'border-transparent bg-[var(--warn-soft)] text-[var(--warn)]',
  err: 'border-transparent bg-[var(--err-soft)] text-[var(--err)]',
  accent: 'border-transparent bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]',
  info: 'border-transparent bg-[var(--info-soft)] text-[var(--info)]',
};

function Chip({ children, tone = 'mute', icon: Icon }: {
  children: ReactNode;
  tone?: ChipTone;
  icon?: typeof FileText;
}) {
  return (
    <span className={`inline-flex min-h-[1.5rem] max-w-full items-center gap-1 rounded-[var(--r-pill)] border px-2 text-[0.6875rem] font-semibold ${CHIP_TONE[tone]}`}>
      {Icon ? <Icon aria-hidden className="h-3 w-3 shrink-0" /> : null}
      <span className="truncate">{children}</span>
    </span>
  );
}

/** Quiet segmented pill tabs: one shared look for every knowledge view. */
function TabPills<T extends string>({ label, value, options, onChange }: {
  label: string;
  value: T;
  options: { value: T; label: string }[];
  onChange: (next: T) => void;
}) {
  return (
    <div
      role="tablist"
      aria-label={label}
      className="mb-4 flex max-w-full flex-wrap items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] p-1"
    >
      {options.map((option) => {
        const active = option.value === value;
        return (
          <button
            key={option.value}
            type="button"
            role="tab"
            aria-selected={active}
            onClick={() => onChange(option.value)}
            className={`min-h-[36px] rounded-[var(--r-pill)] px-3 text-xs font-semibold transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] ${
              active
                ? 'bg-[var(--surface)] text-[var(--accent-ink)] shadow-[var(--shadow-1)] dark:text-[var(--accent)]'
                : 'text-[var(--ink-2)] hover:text-[var(--ink)]'
            }`}
          >
            {option.label}
          </button>
        );
      })}
    </div>
  );
}

/** Search field with an inline leading icon (RTL-safe via logical padding). */
function SearchField({ value, onChange, placeholder, ariaLabel }: {
  value: string;
  onChange: (value: string) => void;
  placeholder: string;
  ariaLabel: string;
}) {
  return (
    <div className="relative min-w-0 flex-1">
      <Search aria-hidden className="pointer-events-none absolute start-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[var(--ink-3)]" />
      <TextInput
        value={value}
        onChange={(e) => onChange(e.target.value)}
        placeholder={placeholder}
        aria-label={ariaLabel}
        maxLength={100}
        className="ps-9"
        style={{ paddingInlineStart: '2.25rem' }}
      />
    </div>
  );
}

function statusTone(status: string): 'ok' | 'warn' | 'info' | 'mute' | 'err' {
  if (status === 'Released' || status === 'Approved' || status === 'Published') return 'ok';
  if (status === 'InReview' || status === 'Submitted') return 'warn';
  if (status === 'Draft') return 'info';
  if (status === 'Rejected') return 'err';
  return 'mute';
}

function docTypeIcon(type: string) {
  if (/Procedure|Instruction|Guide/.test(type)) return ScrollText;
  if (/Manual|Training|Catalog/.test(type)) return BookOpen;
  if (/Certificate|Template|Inspection/.test(type)) return ListChecks;
  return FileText;
}

/** Controlled-document lifecycle codes carry a dedicated catalogue
 * (`docStatus_*`) so the stored server vocabulary never changes while the
 * label localizes. A code the catalogue does not know yet falls back to the
 * shared status map, then to the raw code — readable, never blank. */
function DocStatus({ code }: { code: string }) {
  const { t } = useLang();
  const label = (t as unknown as Record<string, string>)[`docStatus_${code}`];
  return <>{label ?? <StatusText code={code} />}</>;
}

/** Document access (`docAccess_*`): Internal vs Restricted. */
function DocAccess({ code }: { code: string }) {
  const { t } = useLang();
  const label = (t as unknown as Record<string, string>)[`docAccess_${code}`];
  return <>{label ?? code}</>;
}

function initials(name: string) {
  return name.trim().split(/\s+/).slice(0, 2).map((part) => part.charAt(0).toUpperCase()).join('');
}

function VerificationChip({ state }: { state?: string | null }) {
  const { t } = useLang();
  if (!state) return null;
  const Icon = state === 'Verified' ? ShieldCheck : state === 'Rejected' ? ShieldX : ShieldQuestion;
  const tone: ChipTone = state === 'Verified' ? 'ok' : state === 'Rejected' ? 'err' : 'warn';
  const label = state === 'Verified' ? t.stVerified
    : state === 'Rejected' ? t.stRejected
    : state === 'PendingVerification' ? t.stAwaitingVerification
    : state === 'Unverified' ? t.stUnverified : state;
  return <Chip tone={tone} icon={Icon}>{label}</Chip>;
}

/** Shared quiet metadata strip used by document cards and the reader. */
function DocMeta({ doc }: { doc: TechDocRow }) {
  const { t } = useLang();
  return (
    <span className="flex flex-wrap items-center gap-1">
      <Chip icon={docTypeIcon(doc.type)}>{tmLabel(t, doc.type)}</Chip>
      <Pill tone={statusTone(doc.status)}><DocStatus code={doc.status} /></Pill>
      {doc.currentRevisionNumber != null
        ? <Chip icon={ListChecks}>r{doc.currentRevisionNumber}</Chip>
        : <Chip tone="warn">{t.kb_noRevision}</Chip>}
      <VerificationChip state={doc.currentVerification} />
      {doc.access === 'Restricted' ? <Chip icon={Lock}><DocAccess code={doc.access} /></Chip> : null}
    </span>
  );
}

/** Directory and search reads are server-capped (`Take(50)` / `Take(25)`) and
 *  return no total, so a full page must say it is the first N rows — never pass
 *  a cap off as the complete catalog. */
function CapNote({ shown, cap }: { shown: number; cap: number }) {
  const { t, lang } = useLang();
  if (shown < cap) return null;
  return (
    <p className="tnum mt-1.5 text-xs st-mute" role="status">
      {tx(t.an_showFirst, { count: formatCount(shown, lang) })}
    </p>
  );
}

export function KnowledgePage() {
  const { t } = useLang();
  const { orgId } = useParams();
  const [params] = useSearchParams();
  const initialDoc = params.get('doc');
  const [tab, setTab] = useState<'manufacturers' | 'products' | 'documents' | 'verification' | 'search'>(
    initialDoc ? 'documents' : 'manufacturers');
  const [selectedDocId, setSelectedDocId] = useState<string | null>(initialDoc);

  return (
    <Page title={t.knowledge} eyebrow={t.knowledgeEyebrow} description={t.knowledgeHint}>
      <TabPills
        label={t.knowledge}
        value={tab}
        onChange={(next) => setTab(next)}
        options={(['manufacturers', 'products', 'documents', 'verification', 'search'] as const).map((k) => ({
          value: k,
          label: t[`kb_${k}` as keyof typeof t] as string,
        }))}
      />
      {tab === 'manufacturers' ? <ManufacturerSection orgId={orgId ?? ''} /> : null}
      {tab === 'products' ? <ProductSection orgId={orgId ?? ''} /> : null}
      {tab === 'documents' ? (
        selectedDocId ? (
          <DocDetail docId={selectedDocId} onBack={() => setSelectedDocId(null)} />
        ) : (
          <DocList orgId={orgId ?? ''} onOpen={setSelectedDocId} />
        )
      ) : null}
      {tab === 'verification' ? <VerificationQueue onOpen={(id) => { setSelectedDocId(id); setTab('documents'); }} /> : null}
      {tab === 'search' ? <KnowledgeSearch orgId={orgId ?? ''} onOpen={(id) => { setSelectedDocId(id); setTab('documents'); }} /> : null}
    </Page>
  );
}

function ManufacturerSection({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const [q, setQ] = useState('');
  const [submitted, setSubmitted] = useState('');
  const list = useApi<Manufacturer[]>(`/orgs/${orgId}/knowledge/manufacturers${submitted ? `?q=${encodeURIComponent(submitted)}` : ''}`);
  const mutation = useMutation();
  const [name, setName] = useState('');
  const [country, setCountry] = useState('');
  const [website, setWebsite] = useState('');
  const [selected, setSelected] = useState<Manufacturer | null>(null);

  async function create(event: FormEvent) {
    event.preventDefault();
    if (!name.trim()) return;
    await mutation.run(
      () =>
        api(`/orgs/${orgId}/knowledge/manufacturers`, {
          method: 'POST',
          body: JSON.stringify({
            name: name.trim(), tradingName: null, country: country.trim() || null,
            website: website.trim() || null, supportChannel: null, externalId: null,
          }),
        }).then(() => { setName(''); setCountry(''); setWebsite(''); }),
      list.refresh,
    );
  }

  return (
    <Section title={t.kb_manufacturers} hint={list.data ? formatCount(list.data.length, lang) : undefined}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <form
        className="mb-3 flex flex-col gap-1.5 sm:flex-row"
        onSubmit={(e) => { e.preventDefault(); setSubmitted(q.trim()); }}
      >
        <SearchField value={q} onChange={setQ} placeholder={t.kb_searchPh} ariaLabel={t.kb_searchPh} />
        <Button type="submit" variant="secondary">{t.search}</Button>
      </form>
      {list.loading && !list.data ? <Skeleton lines={3} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty>{t.kb_emptyManufacturers}</Empty> : (
        <>
          {list.error ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
          <ul className="flex flex-col gap-2">
          {list.data.map((m) => {
            const open = selected?.manufacturerId === m.manufacturerId;
            return (
              <li key={m.manufacturerId} className="group overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)] transition-colors hover:border-[var(--border-strong)]">
                <button
                  type="button"
                  onClick={() => setSelected(open ? null : m)}
                  aria-expanded={open}
                  className="flex w-full items-start gap-3 px-3 py-3 text-start"
                >
                  <span aria-hidden className="grid h-9 w-9 shrink-0 place-items-center rounded-[var(--r-sm)] bg-[var(--accent-soft)] text-xs font-bold text-[var(--accent-ink)] dark:text-[var(--accent)]">
                    {initials(m.name) || <Factory className="h-4 w-4" />}
                  </span>
                  <span className="min-w-0 flex-1">
                    <span dir="auto" className="block truncate text-sm font-semibold">{m.name}</span>
                    <span dir="auto" className="mt-0.5 block truncate text-xs st-faint">
                      {[m.country, m.website].filter(Boolean).join(' · ') || '—'}
                    </span>
                    <span className="mt-1.5 flex flex-wrap gap-1">
                      {m.country ? <Chip>{m.country}</Chip> : null}
                      {!m.isActive ? <Chip tone="mute">{t.inactive}</Chip> : null}
                    </span>
                  </span>
                  <ChevronRight
                    aria-hidden
                    className={`mt-1 h-4 w-4 shrink-0 text-[var(--ink-3)] transition-transform ${open ? 'rotate-90 rtl:-rotate-90' : 'rtl:rotate-180 group-hover:text-[var(--accent-ink)]'}`}
                  />
                </button>
                {open ? <ManufacturerDetail manufacturer={m} onChanged={list.refresh} /> : null}
              </li>
            );
          })}
        </ul>
          <CapNote shown={list.data.length} cap={50} />
        </>
      )}
      <form onSubmit={create} className="mt-4 grid gap-2 rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] p-3 md:grid-cols-3">
        <Field label={t.kb_manufacturerName}>
          <TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={200} required />
        </Field>
        <Field label={t.kb_country}>
          <TextInput value={country} onChange={(e) => setCountry(e.target.value)} maxLength={100} />
        </Field>
        <Field label={t.kb_website}>
          <TextInput value={website} onChange={(e) => setWebsite(e.target.value)} maxLength={500} dir="ltr" placeholder="https://" />
        </Field>
        <div className="flex items-end md:col-span-3">
          <Button type="submit" size="sm" disabled={!name.trim()}>{t.kb_addManufacturer}</Button>
        </div>
      </form>
    </Section>
  );
}

function ManufacturerDetail({ manufacturer, onChanged }: { manufacturer: Manufacturer; onChanged: () => void }) {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [active, setActive] = useState(manufacturer.isActive);
  const mutation = useMutation();
  const products = useApi<KnowledgeProduct[]>(`/orgs/${orgId}/knowledge/manufacturers/${manufacturer.manufacturerId}/products`);

  async function save(event: FormEvent) {
    event.preventDefault();
    await mutation.run(
      () =>
        api(`/knowledge/manufacturers/${manufacturer.manufacturerId}`, {
          method: 'PUT',
          body: JSON.stringify({
            name: manufacturer.name, tradingName: manufacturer.tradingName ?? null,
            country: manufacturer.country ?? null, website: manufacturer.website ?? null,
            supportChannel: manufacturer.supportChannel ?? null, externalId: manufacturer.externalId ?? null,
            isActive: active,
          }),
        }),
      onChanged,
    );
  }

  return (
    <div className="border-t border-[var(--border)] bg-[var(--surface-tint)] px-3 py-3">
      <p dir="auto" className="text-xs st-faint">
        {manufacturer.tradingName ? `${manufacturer.tradingName} · ` : ''}{formatDateTime(manufacturer.createdAtUtc, lang)}
      </p>
      <form onSubmit={save} className="mt-2 flex flex-wrap items-center gap-2">
        <label className="inline-flex min-h-[36px] items-center gap-2 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-3 text-xs font-semibold">
          <input type="checkbox" checked={active} onChange={(e) => setActive(e.target.checked)} className="h-4 w-4 accent-[var(--accent)]" />
          {t.kb_active}
        </label>
        <Button type="submit" size="sm" variant="secondary">{t.save}</Button>
      </form>
      {mutation.error ? <div className="mt-2"><ErrorBox error={mutation.error} /></div> : null}
      <p className="mb-1.5 mt-3 flex items-center gap-1.5 text-[0.6875rem] font-bold uppercase tracking-wide st-mute">
        <Package aria-hidden className="h-3.5 w-3.5" />
        {t.kb_products} ({products.data ? formatCount(products.data.length, lang) : '—'})
      </p>
      {products.loading && !products.data ? <Skeleton lines={2} /> : products.error && !products.data ? <ErrorBox error={products.error} onRetry={products.refresh} /> : (products.data ?? []).length === 0 ? <p className="text-xs st-mute">{t.kb_emptyProducts}</p> : (
        <ul className="flex flex-col gap-1.5">
          {products.data!.map((p) => (
            <li key={p.productId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5 text-xs">
              <span dir="auto" className="block truncate font-semibold">{p.name}</span>
              <span className="mt-1 flex flex-wrap gap-1">
                {p.productCode ? <Chip tone="mute">{p.productCode}</Chip> : null}
                {p.catalogNumber ? <Chip tone="mute">{p.catalogNumber}</Chip> : null}
                <Chip tone="accent">{p.category}</Chip>
              </span>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function ProductSection({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const [q, setQ] = useState('');
  const [submitted, setSubmitted] = useState('');
  const list = useApi<KnowledgeProduct[]>(`/orgs/${orgId}/knowledge/products${submitted ? `?q=${encodeURIComponent(submitted)}` : ''}`);
  const makers = useApi<Manufacturer[]>(`/orgs/${orgId}/knowledge/manufacturers`);
  const mutation = useMutation();
  const [manufacturerId, setManufacturerId] = useState('');
  const [name, setName] = useState('');
  const [productCode, setProductCode] = useState('');

  async function create(event: FormEvent) {
    event.preventDefault();
    if (!manufacturerId || !name.trim()) return;
    await mutation.run(
      () =>
        api(`/orgs/${orgId}/knowledge/products`, {
          method: 'POST',
          body: JSON.stringify({
            manufacturerId, name: name.trim(), family: null,
            productCode: productCode.trim() || null, catalogNumber: null, category: 'General',
            description: null, declaredForm: null, declaredDimensions: null, internalItemId: null,
          }),
        }).then(() => { setName(''); setProductCode(''); }),
      list.refresh,
    );
  }

  return (
    <Section title={t.kb_products} hint={list.data ? formatCount(list.data.length, lang) : undefined}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <form
        className="mb-3 flex flex-col gap-1.5 sm:flex-row"
        onSubmit={(e) => { e.preventDefault(); setSubmitted(q.trim()); }}
      >
        <SearchField value={q} onChange={setQ} placeholder={t.kb_searchProductPh} ariaLabel={t.kb_searchProductPh} />
        <Button type="submit" variant="secondary">{t.search}</Button>
      </form>
      {list.loading && !list.data ? <Skeleton lines={3} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty>{t.kb_emptyProducts}</Empty> : (
        <>
          {list.error ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
          <ul className="grid gap-2 sm:grid-cols-2">
          {list.data.map((p) => (
            <li key={p.productId} className="flex min-w-0 flex-col rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)] transition-colors hover:border-[var(--border-strong)]">
              <span dir="auto" className="truncate text-sm font-semibold">{p.name}</span>
              <span dir="auto" className="mt-0.5 truncate text-xs st-faint">{p.manufacturerName}</span>
              <span className="mt-2 flex flex-wrap gap-1">
                <Chip tone="accent">{p.category}</Chip>
                {p.productCode ? <Chip tone="mute">{p.productCode}</Chip> : null}
                {p.catalogNumber ? <Chip tone="mute">{p.catalogNumber}</Chip> : null}
                {p.internalItemId ? <Chip tone="ok" icon={Package}>{t.kb_stocked}</Chip> : null}
                {!p.isActive ? <Chip tone="mute">{t.inactive}</Chip> : null}
              </span>
            </li>
          ))}
        </ul>
          <CapNote shown={list.data.length} cap={50} />
        </>
      )}
      <form onSubmit={create} className="mt-4 grid gap-2 rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] p-3 md:grid-cols-4">
        <Field label={t.kb_manufacturer}>
          <Select value={manufacturerId} onChange={(e) => setManufacturerId(e.target.value)} aria-label={t.kb_manufacturer}>
            <option value="">{t.kb_select}</option>
            {(makers.data ?? []).map((m) => (
              <option key={m.manufacturerId} value={m.manufacturerId}>{m.name}</option>
            ))}
          </Select>
        </Field>
        <Field label={t.kb_productName}>
          <TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={200} required />
        </Field>
        <Field label={t.kb_productCode}>
          <TextInput value={productCode} onChange={(e) => setProductCode(e.target.value)} maxLength={100} dir="ltr" />
        </Field>
        <div className="flex items-end">
          <Button type="submit" size="sm" disabled={!manufacturerId || !name.trim()}>{t.kb_addProduct}</Button>
        </div>
      </form>
    </Section>
  );
}

function DocList({ orgId, onOpen }: { orgId: string; onOpen: (id: string) => void }) {
  const { t, lang } = useLang();
  const [q, setQ] = useState('');
  const [submitted, setSubmitted] = useState('');
  const [type, setType] = useState('');
  const list = useApi<TechDocRow[]>(
    `/orgs/${orgId}/knowledge/documents?${new URLSearchParams({
      ...(submitted ? { q: submitted } : {}),
      ...(type ? { type } : {}),
    }).toString()}`,
  );
  const mutation = useMutation();
  const [title, setTitle] = useState('');
  const [docType, setDocType] = useState('Other');

  async function create(event: FormEvent) {
    event.preventDefault();
    if (!title.trim()) return;
    await mutation.run(
      () =>
        api<{ docId: string }>(`/orgs/${orgId}/knowledge/documents`, {
          method: 'POST',
          body: JSON.stringify({ title: title.trim(), type: docType, access: 'Internal', supersedesDocId: null }),
        }).then((created) => { setTitle(''); onOpen(created.docId); }),
      list.refresh,
    );
  }

  return (
    <Section title={t.kb_documents} hint={list.data ? formatCount(list.data.length, lang) : undefined}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <form
        className="mb-3 grid gap-1.5 sm:grid-cols-[1fr_auto_auto]"
        onSubmit={(e) => { e.preventDefault(); setSubmitted(q.trim()); }}
      >
        <SearchField value={q} onChange={setQ} placeholder={t.kb_searchDocPh} ariaLabel={t.kb_searchDocPh} />
        <Select value={type} onChange={(e) => setType(e.target.value)} aria-label={t.kb_docType} className="sm:w-48">
          <option value="">{t.kb_allTypes}</option>
          {DOC_TYPES.map((d) => <option key={d} value={d}>{tmLabel(t, d)}</option>)}
        </Select>
        <Button type="submit" variant="secondary">{t.search}</Button>
      </form>
      {list.loading && !list.data ? <Skeleton lines={3} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty>{t.kb_emptyDocs}</Empty> : (
        <>
          {list.error ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
          <ul className="flex flex-col gap-2">
          {list.data.map((d) => {
            const Icon = docTypeIcon(d.type);
            return (
              <li key={d.docId}>
                <button
                  type="button"
                  onClick={() => onOpen(d.docId)}
                  className="group flex w-full items-start gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-start shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                >
                  <span aria-hidden className="grid h-9 w-9 shrink-0 place-items-center rounded-[var(--r-sm)] bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]">
                    <Icon className="h-4 w-4" />
                  </span>
                  <span className="min-w-0 flex-1">
                    <span dir="auto" className="block truncate text-sm font-semibold">{d.title}</span>
                    <span className="mt-1.5 flex flex-wrap gap-1">
                      <DocMeta doc={d} />
                    </span>
                  </span>
                  <ChevronRight aria-hidden className="mt-2 h-4 w-4 shrink-0 text-[var(--ink-3)] transition-colors group-hover:text-[var(--accent-ink)] rtl:rotate-180" />
                </button>
              </li>
            );
          })}
        </ul>
          <CapNote shown={list.data.length} cap={50} />
        </>
      )}
      <form onSubmit={create} className="mt-4 grid gap-2 rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] p-3 md:grid-cols-[1fr_auto_auto]">
        <Field label={t.kb_docTitle}>
          <TextInput value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} required />
        </Field>
        <Field label={t.kb_docType}>
          <Select value={docType} onChange={(e) => setDocType(e.target.value)} aria-label={t.kb_docType}>
            {DOC_TYPES.map((d) => <option key={d} value={d}>{tmLabel(t, d)}</option>)}
          </Select>
        </Field>
        <div className="flex items-end">
          <Button type="submit" size="sm" disabled={!title.trim()}>{t.kb_addDoc}</Button>
        </div>
      </form>
    </Section>
  );
}

function DocDetail({ docId, onBack }: { docId: string; onBack: () => void }) {
  const { t, lang } = useLang();
  const detail = useApi<TechDocFull>(`/knowledge/documents/${docId}`);
  const mutation = useMutation();
  const [externalUrl, setExternalUrl] = useState('');
  const [assetId, setAssetId] = useState('');
  const [reason, setReason] = useState('');
  const [sourceType, setSourceType] = useState('Internal');
  const [stepsText, setStepsText] = useState('');
  const [linkKind, setLinkKind] = useState('InventoryItem');
  const [linkTarget, setLinkTarget] = useState('');
  const [supersedeId, setSupersedeId] = useState('');

  function refresh() { detail.refresh(); }

  async function act(path: string, body?: unknown) {
    await mutation.run(() => api(path, { method: 'POST', body: body ? JSON.stringify(body) : undefined }), refresh);
  }

  async function addRevision(event: FormEvent) {
    event.preventDefault();
    await mutation.run(
      () =>
        api(`/knowledge/documents/${docId}/revisions`, {
          method: 'POST',
          body: JSON.stringify({
            assetId: assetId.trim() || null,
            externalUrl: externalUrl.trim() || null,
            sourceType, sourceUrl: null, publicationDate: null, language: null,
            licenseNote: null, reason: reason.trim() || null,
          }),
        }).then(() => { setExternalUrl(''); setAssetId(''); setReason(''); }),
      refresh,
    );
  }

  async function saveSteps(event: FormEvent) {
    event.preventDefault();
    const lines = stepsText.split('\n').map((s) => s.trim()).filter(Boolean);
    if (lines.length === 0) return;
    const revId = detail.data?.doc.currentRevisionId;
    if (!revId) return;
    await mutation.run(
      () =>
        api(`/knowledge/revisions/${revId}/steps`, {
          method: 'PUT',
          body: JSON.stringify({ steps: lines }),
        }).then(() => setStepsText('')),
      refresh,
    );
  }

  async function addLink(event: FormEvent) {
    event.preventDefault();
    if (!linkTarget.trim()) return;
    await mutation.run(
      () =>
        api(`/knowledge/documents/${docId}/links`, {
          method: 'POST',
          body: JSON.stringify({ targetKind: linkKind, targetId: linkTarget.trim() }),
        }).then(() => setLinkTarget('')),
      refresh,
    );
  }

  const d = detail.data?.doc;
  const frozen = d && !['Draft', 'InReview'].includes(d.status);
  // Approved/Released documents still accept a new revision (the server
  // resets the document to Draft when one is added).
  const canAddRevision = d && !['Superseded', 'Archived'].includes(d.status);

  return (
    <Section
      title={d ? d.title : t.kb_docDetail}
      hint={d ? tmLabel(t, d.type) : undefined}
      action={<Button type="button" variant="ghost" size="sm" onClick={onBack}>{t.kb_back}</Button>}
    >
      {detail.loading && !detail.data ? <Skeleton lines={4} /> : detail.error && !detail.data ? <ErrorBox error={detail.error} onRetry={detail.refresh} /> : detail.data && d ? (
        <>
          {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}

          {/* Reader header: identity first, then quiet workflow actions. */}
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
            <div className="flex flex-wrap items-center gap-1.5">
              <span aria-hidden className="grid h-8 w-8 place-items-center rounded-[var(--r-sm)] bg-[var(--surface)] text-[var(--accent-ink)] dark:text-[var(--accent)]">
                {(() => { const Icon = docTypeIcon(d.type); return <Icon className="h-4 w-4" />; })()}
              </span>
              <DocMeta doc={d} />
              {d.access !== 'Restricted' ? <Chip tone="mute"><DocAccess code={d.access} /></Chip> : null}
              {d.supersedesDocId ? <Chip tone="warn">{t.kb_supersedes}: {d.supersedesDocId.slice(0, 8)}</Chip> : null}
            </div>
            <div className="mt-3 flex flex-wrap items-center gap-1.5 border-t border-[var(--border)] pt-2.5">
              {d.status === 'Draft' ? <Button type="button" size="sm" onClick={() => void act(`/knowledge/documents/${docId}/submit`, {})}>{t.kb_submit}</Button> : null}
              {d.status === 'InReview' ? (
                <>
                  <Button type="button" size="sm" onClick={() => void act(`/knowledge/documents/${docId}/approve`)}>{t.kb_approve}</Button>
                  <Button type="button" size="sm" variant="secondary" onClick={() => void act(`/knowledge/documents/${docId}/request-changes`)}>{t.kb_requestChanges}</Button>
                </>
              ) : null}
              {d.status === 'Approved' ? <Button type="button" size="sm" onClick={() => void act(`/knowledge/documents/${docId}/release`)}>{t.kb_release}</Button> : null}
              {d.status === 'Released' ? (
                <form
                  className="flex flex-wrap items-center gap-1.5"
                  onSubmit={(e) => { e.preventDefault(); if (supersedeId.trim()) void act(`/knowledge/documents/${docId}/supersede`, { supersedingDocId: supersedeId.trim() }); }}
                >
                  <TextInput value={supersedeId} onChange={(e) => setSupersedeId(e.target.value)} placeholder={t.kb_supersedingDocPh} aria-label={t.kb_supersedingDocPh} className="tnum min-h-[36px] w-44 max-w-full py-1 text-xs" />
                  <Button type="submit" size="sm" variant="secondary" disabled={!supersedeId.trim()}>{t.kb_supersede}</Button>
                </form>
              ) : null}
              {d.status !== 'Archived' ? (
                <Button type="button" size="sm" variant="ghost" className="text-[var(--err)]" onClick={() => void act(`/knowledge/documents/${docId}/archive`)}>{t.kb_archive}</Button>
              ) : null}
            </div>
          </div>

          {/* Revisions: revision rail with provenance and verification. */}
          <h3 className="mb-2 mt-4 flex items-center gap-1.5 text-sm font-semibold">
            <ListChecks aria-hidden className="h-4 w-4 text-[var(--ink-3)]" />
            {t.kb_revisions} ({formatCount(detail.data.revisions.length, lang)})
          </h3>
          {detail.data.revisions.length === 0 ? <p className="mb-2 text-xs st-mute">{t.kb_noRevisions}</p> : (
            <ul className="mb-4 flex flex-col gap-2">
              {detail.data.revisions.map((r) => (
                <li key={r.revisionId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-xs shadow-[var(--shadow-1)]">
                  <div className="flex flex-wrap items-center gap-1.5">
                    <Chip tone="accent">r{r.revisionNumber}</Chip>
                    <Chip tone="mute">{tmLabel(t, r.sourceType)}</Chip>
                    <VerificationChip state={r.verification} />
                    {r.revisionId === d.currentRevisionId ? <Chip tone="ok">{t.kb_current}</Chip> : null}
                  </div>
                  <p className="mt-2 break-words st-faint" dir="ltr">
                    {r.assetId ? `${r.assetFileName ?? r.assetId}${r.assetSha256 ? ` · sha256:${r.assetSha256.slice(0, 12)}…` : ''}` : r.externalUrl}
                  </p>
                  {r.reason ? <p dir="auto" className="mt-1 break-words">{r.reason}</p> : null}
                  <p className="mt-1 st-faint">{formatDateTime(r.createdAtUtc, lang)}</p>
                  {r.verification !== 'Verified' && r.verification !== 'Rejected' && !frozen ? (
                    <span className="mt-2 flex flex-wrap gap-1.5">
                      <Button type="button" size="sm" onClick={() => void act(`/knowledge/revisions/${r.revisionId}/verify`, { decision: 'Verified' })}>
                        {t.kb_verify}
                      </Button>
                      <Button type="button" size="sm" variant="secondary" onClick={() => void act(`/knowledge/revisions/${r.revisionId}/verify`, { decision: 'Rejected' })}>
                        {t.kb_reject}
                      </Button>
                    </span>
                  ) : null}
                </li>
              ))}
            </ul>
          )}

          {canAddRevision ? (
            <form onSubmit={addRevision} className="mb-4 grid gap-2 rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] p-3 md:grid-cols-2">
              <Field label={t.kb_assetId}>
                <TextInput value={assetId} onChange={(e) => setAssetId(e.target.value)} dir="ltr" className="tnum" placeholder={t.kb_assetIdPh} />
              </Field>
              <Field label={t.kb_externalUrl}>
                <TextInput value={externalUrl} onChange={(e) => setExternalUrl(e.target.value)} dir="ltr" className="tnum" placeholder="https://" maxLength={2000} />
              </Field>
              <Field label={t.kb_sourceType}>
                <Select value={sourceType} onChange={(e) => setSourceType(e.target.value)} aria-label={t.kb_sourceType}>
                  {['OfficialManufacturer', 'AuthorizedDistributor', 'Internal', 'UserUpload', 'PublicReference', 'Unverified'].map((s) => <option key={s} value={s}>{tmLabel(t, s)}</option>)}
                </Select>
              </Field>
              <Field label={t.kb_reason}>
                <TextInput value={reason} onChange={(e) => setReason(e.target.value)} maxLength={1000} />
              </Field>
              <div className="md:col-span-2">
                <Button type="submit" size="sm">{t.kb_addRevision}</Button>
                <p className="mt-1.5 text-xs st-faint">{t.kb_revisionHint}</p>
              </div>
            </form>
          ) : null}

          {/* Reading view: comfortable measure and calm typography. */}
          <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 sm:p-5">
            <h3 className="mb-3 flex items-center gap-1.5 font-display text-[0.9375rem] font-bold">
              <ScrollText aria-hidden className="h-4 w-4 text-[var(--ink-3)]" />
              {t.kb_steps} ({formatCount(detail.data.currentSteps.length, lang)})
            </h3>
            {detail.data.currentSteps.length > 0 ? (
              <ol className="mb-3 flex max-w-[68ch] flex-col gap-2.5">
                {detail.data.currentSteps.map((s, index) => (
                  <li key={s.stepId} className="flex gap-3">
                    <span aria-hidden className="tnum mt-0.5 grid h-6 w-6 shrink-0 place-items-center rounded-full bg-[var(--accent-soft)] text-[0.6875rem] font-bold text-[var(--accent-ink)] dark:text-[var(--accent)]">
                      {s.position || index + 1}
                    </span>
                    <p dir="auto" className="min-w-0 text-[0.9375rem] leading-7">{s.text}</p>
                  </li>
                ))}
              </ol>
            ) : <p className="mb-3 max-w-[68ch] text-sm st-mute">{t.kb_noSteps}</p>}
            {!frozen && d.currentRevisionId ? (
              <form onSubmit={saveSteps} className="flex flex-col gap-2">
                <textarea
                  value={stepsText}
                  onChange={(e) => setStepsText(e.target.value)}
                  placeholder={t.kb_stepsPh}
                  rows={3}
                  maxLength={200 * 100}
                  aria-label={t.kb_stepsPh}
                  className="w-full max-w-[68ch] rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 py-2 text-sm leading-6 focus:border-[var(--accent)] focus:outline-none focus:ring-2 focus:ring-[var(--accent-soft)]"
                />
                <div><Button type="submit" size="sm" variant="secondary" disabled={!stepsText.trim()}>{t.kb_saveSteps}</Button></div>
              </form>
            ) : null}
          </div>

          <h3 className="mb-2 mt-4 flex items-center gap-1.5 text-sm font-semibold">
            <Package aria-hidden className="h-4 w-4 text-[var(--ink-3)]" />
            {t.kb_links} ({formatCount(detail.data.links.length, lang)})
          </h3>
          {detail.data.links.length === 0 ? <p className="mb-2 text-xs st-mute">{t.kb_noLinks}</p> : (
            <ul className="mb-3 flex flex-col gap-1.5">
              {detail.data.links.map((l) => (
                <li key={l.linkId} className="flex items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5 text-xs">
                  <span className="flex min-w-0 flex-1 items-center gap-1.5">
                    <Chip tone="mute">{tmLabel(t, l.targetKind)}</Chip>
                    <span dir="auto" className="min-w-0 truncate">{l.targetLabel}</span>
                  </span>
                  {d.status !== 'Archived' ? (
                    <Button
                      type="button"
                      size="sm"
                      variant="ghost"
                      className="shrink-0 text-[var(--err)]"
                      onClick={() => void mutation.run(() => api(`/knowledge/documents/${docId}/links/${l.linkId}`, { method: 'DELETE' }), refresh)}
                    >
                      {t.remove}
                    </Button>
                  ) : null}
                </li>
              ))}
            </ul>
          )}
          {d.status !== 'Archived' ? (
            <form onSubmit={addLink} className="flex flex-col gap-1.5 sm:flex-row">
              <Select value={linkKind} onChange={(e) => setLinkKind(e.target.value)} aria-label={t.kb_linkKind} className="text-xs sm:w-44">
                {LINK_KINDS.map((k) => <option key={k} value={k}>{tmLabel(t, k)}</option>)}
              </Select>
              <TextInput value={linkTarget} onChange={(e) => setLinkTarget(e.target.value)} placeholder={t.kb_targetIdPh} dir="ltr" aria-label={t.kb_targetIdPh} className="tnum flex-1 text-xs" />
              <Button type="submit" size="sm" variant="secondary" disabled={!linkTarget.trim()}>{t.kb_addLink}</Button>
            </form>
          ) : null}
          {detail.error ? <div className="mt-2"><ErrorBox error={detail.error} onRetry={detail.refresh} /></div> : null}
        </>
      ) : null}
    </Section>
  );
}

function VerificationQueue({ onOpen }: { onOpen: (id: string) => void }) {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const list = useApi<TechDocRow[]>(`/orgs/${orgId}/knowledge/verification-queue`);
  return (
    <Section title={t.kb_verification} hint={list.data ? formatCount(list.data.length, lang) : undefined}>
      {list.loading && !list.data ? <Skeleton lines={3} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty>{t.kb_queueEmpty}</Empty> : (
        <>
          {list.error ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
          <ul className="flex flex-col gap-2">
          {list.data.map((d) => {
            const Icon = docTypeIcon(d.type);
            return (
              <li key={d.docId}>
                <button
                  type="button"
                  onClick={() => onOpen(d.docId)}
                  className="group flex w-full items-start gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-start shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                >
                  <span aria-hidden className="grid h-9 w-9 shrink-0 place-items-center rounded-[var(--r-sm)] bg-[var(--warn-soft)] text-[var(--warn)]">
                    <Icon className="h-4 w-4" />
                  </span>
                  <span className="min-w-0 flex-1">
                    <span dir="auto" className="block truncate text-sm font-semibold">{d.title}</span>
                    <span className="mt-1.5 flex flex-wrap gap-1">
                      <Chip icon={Icon}>{tmLabel(t, d.type)}</Chip>
                      {d.currentRevisionNumber != null ? <Chip icon={ListChecks}>r{d.currentRevisionNumber}</Chip> : null}
                      {d.currentVerification ? <VerificationChip state={d.currentVerification} /> : <Chip tone="mute">—</Chip>}
                    </span>
                  </span>
                  <ChevronRight aria-hidden className="mt-2 h-4 w-4 shrink-0 text-[var(--ink-3)] transition-colors group-hover:text-[var(--accent-ink)] rtl:rotate-180" />
                </button>
              </li>
            );
          })}
        </ul>
          <CapNote shown={list.data.length} cap={50} />
        </>
      )}
    </Section>
  );
}

interface FedSearch {
  manufacturers: Manufacturer[];
  products: KnowledgeProduct[];
  documents: TechDocRow[];
}

function SearchGroup({ title, count, children }: { title: string; count: number; children: ReactNode }) {
  const { lang } = useLang();
  return (
    <div className="mb-4">
      <h3 className="mb-1.5 flex items-center gap-1.5 text-xs font-bold uppercase tracking-wide st-mute">
        {title}
        <span className="tnum rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2 py-0.5 text-[0.6875rem]">{formatCount(count, lang)}</span>
      </h3>
      {children}
    </div>
  );
}

function KnowledgeSearch({ orgId, onOpen }: { orgId: string; onOpen: (id: string) => void }) {
  const { t } = useLang();
  const [q, setQ] = useState('');
  const [kind, setKind] = useState('all');
  const [submitted, setSubmitted] = useState<string | null>(null);
  const result = useApi<FedSearch>(
    submitted ? `/orgs/${orgId}/knowledge/search?${new URLSearchParams({ q: submitted, kind }).toString()}` : null,
  );
  return (
    <Section title={t.kb_search} hint={t.kb_searchHint}>
      <form
        className="mb-3 grid gap-1.5 sm:grid-cols-[1fr_auto_auto]"
        onSubmit={(e) => { e.preventDefault(); if (q.trim()) setSubmitted(q.trim()); }}
      >
        <SearchField value={q} onChange={setQ} placeholder={t.kb_searchAllPh} ariaLabel={t.kb_searchAllPh} />
        <Select value={kind} onChange={(e) => setKind(e.target.value)} aria-label={t.kb_kind} className="sm:w-44">
          {['all', 'manufacturer', 'product', 'document'].map((k) => <option key={k} value={k}>{k}</option>)}
        </Select>
        <Button type="submit" variant="secondary" disabled={!q.trim()}>{t.search}</Button>
      </form>
      {!submitted ? <Empty>{t.kb_searchEmpty}</Empty> : result.loading && !result.data ? <Skeleton lines={3} /> : result.error && !result.data ? <ErrorBox error={result.error} onRetry={result.refresh} /> : result.data ? (
        <>
          {result.error ? <div className="mb-2"><ErrorBox error={result.error} onRetry={result.refresh} /></div> : null}
          <SearchGroup title={t.kb_manufacturers} count={result.data.manufacturers.length}>
            {result.data.manufacturers.length === 0 ? <p className="text-xs st-mute">{t.kb_none}</p> : (
              <ul className="flex flex-col gap-1.5">
                {result.data.manufacturers.map((m) => (
                  <li key={m.manufacturerId} className="flex items-center gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 text-xs">
                    <span aria-hidden className="grid h-7 w-7 shrink-0 place-items-center rounded-[var(--r-sm)] bg-[var(--accent-soft)] text-[0.625rem] font-bold text-[var(--accent-ink)] dark:text-[var(--accent)]">
                      {initials(m.name)}
                    </span>
                    <span dir="auto" className="min-w-0 truncate font-semibold">{m.name}</span>
                  </li>
                ))}
              </ul>
            )}
            <CapNote shown={result.data.manufacturers.length} cap={25} />
          </SearchGroup>
          <SearchGroup title={t.kb_products} count={result.data.products.length}>
            {result.data.products.length === 0 ? <p className="text-xs st-mute">{t.kb_none}</p> : (
              <ul className="flex flex-col gap-1.5">
                {result.data.products.map((p) => (
                  <li key={p.productId} className="flex min-w-0 flex-col rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 text-xs">
                    <span dir="auto" className="truncate font-semibold">{p.name}</span>
                    <span dir="auto" className="mt-1 flex flex-wrap gap-1">
                      <Chip tone="mute">{p.manufacturerName}</Chip>
                      <Chip tone="accent">{p.category}</Chip>
                    </span>
                  </li>
                ))}
              </ul>
            )}
            <CapNote shown={result.data.products.length} cap={25} />
          </SearchGroup>
          <SearchGroup title={t.kb_documents} count={result.data.documents.length}>
            {result.data.documents.length === 0 ? <p className="text-xs st-mute">{t.kb_none}</p> : (
              <ul className="flex flex-col gap-1.5">
                {result.data.documents.map((d) => (
                  <li key={d.docId}>
                    <button
                      type="button"
                      onClick={() => onOpen(d.docId)}
                      className="group flex w-full items-start gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 text-start transition-colors hover:border-[var(--accent)]"
                    >
                      <span dir="auto" className="min-w-0 flex-1">
                        <span className="block truncate text-xs font-semibold">{d.title}</span>
                        <span className="mt-1 flex flex-wrap gap-1"><DocMeta doc={d} /></span>
                      </span>
                      <ChevronRight aria-hidden className="mt-1 h-4 w-4 shrink-0 text-[var(--ink-3)] rtl:rotate-180" />
                    </button>
                  </li>
                ))}
              </ul>
            )}
            <CapNote shown={result.data.documents.length} cap={50} />
          </SearchGroup>
        </>
      ) : null}
    </Section>
  );
}

interface LinkedDoc {
  docId: string;
  title: string;
  type: string;
  status: string;
  currentRevisionNumber?: number | null;
  currentVerification?: string | null;
}

interface KnowledgeContext {
  targetKind: string;
  targetId: string;
  targetLabel: string;
  linkedDocs: LinkedDoc[];
  notes: string[];
}

/** Contextual knowledge for any linked record (inventory item, equipment, ...).
 *  Read-only; deterministic server ordering (released + verified first). */
export function LinkedDocs({ targetKind, targetId }: { targetKind: string; targetId: string }) {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [open, setOpen] = useState(false);
  const ctx = useApi<KnowledgeContext>(
    open ? `/orgs/${orgId}/knowledge/context?${new URLSearchParams({ targetKind, targetId }).toString()}` : null,
  );
  const count = (ctx.data?.linkedDocs ?? []).length;
  return (
    <div className="mt-2 border-t border-[var(--border)] pt-2">
      <button
        type="button"
        onClick={() => setOpen((v) => !v)}
        aria-expanded={open}
        className="inline-flex min-h-[44px] items-center gap-1.5 text-xs font-semibold st-mute transition-colors hover:text-[var(--ink)]"
      >
        <BookOpen aria-hidden className="h-3.5 w-3.5" />
        {t.kb_linkedDocs}
        {count > 0 ? <Chip tone="accent">{formatCount(count, lang)}</Chip> : null}
        <ChevronRight aria-hidden className={`h-3.5 w-3.5 ${open ? 'rotate-90 rtl:-rotate-90' : 'rtl:rotate-180'}`} />
      </button>
      {open ? (
        ctx.loading && !ctx.data ? <Skeleton lines={2} /> : ctx.error && !ctx.data ? <ErrorBox error={ctx.error} onRetry={ctx.refresh} /> : (
          <>
            {ctx.error ? <div className="mb-1.5"><ErrorBox error={ctx.error} onRetry={ctx.refresh} /></div> : null}
            {count === 0 ? (
              <p className="mt-1 text-xs st-mute">{t.kb_noLinkedDocs}</p>
            ) : (
              <ul className="mt-1.5 flex flex-col gap-1.5">
                {ctx.data!.linkedDocs.map((d) => (
                  <li key={d.docId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-xs">
                    <span dir="auto" className="block truncate font-semibold">{d.title}</span>
                    <span className="mt-1 flex flex-wrap gap-1">
                      <Chip icon={docTypeIcon(d.type)}>{tmLabel(t, d.type)}</Chip>
                      <Pill tone={statusTone(d.status)}><DocStatus code={d.status} /></Pill>
                      {d.currentRevisionNumber != null ? <Chip icon={ListChecks}>r{d.currentRevisionNumber}</Chip> : null}
                      <VerificationChip state={d.currentVerification} />
                    </span>
                  </li>
                ))}
              </ul>
            )}
            {(ctx.data?.notes ?? []).map((n, i) => (
              <p key={i} dir="auto" className="mt-1 text-xs st-faint">{n}</p>
            ))}
          </>
        )
      ) : null}
    </div>
  );
}
